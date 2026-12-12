using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Pincel Fortificar (REQ-104, regras do desenvolvedor em 2026-12-03): a marca guarda o material escolhido no pincel
    /// (<see cref="PixelGrid.GetFortifyTarget"/>). Toda parede de terra do formigueiro que a água amolece
    /// (<see cref="Fortification.CanFortify"/>), marcada, encostada num vão caminhável, sem marca de cavar e ainda sem o
    /// material da marca, é um alvo. Qualquer formiga ociosa leva esse material até o lado dela e o encaixa
    /// (<see cref="PixelGrid.SetFortify"/>): terra (etapa 1, câmara FT), pedra (etapa 2, FP) ou barra de cobre, ferro ou ouro
    /// (etapa 3, FM). Melhorando ou piorando a parede, a marca some e o material que estava encaixado sai como item solto. A
    /// parede continua cavável; cavada, o material volta como item solto (<see cref="PixelGrid.Set"/>). Seção Construção.
    /// <para>
    /// A cada rodada de campos sai um material só (<see cref="_fortifyValue"/>): o mais alto pedido por alguma marca e com item
    /// guardado, solto ou na mão; sem nenhum, a terra (da pilha de fora) ou a pedra (recém-cavada), se alguma marca pede. Os
    /// lugares e o material da rodada são os desse material.
    /// </para>
    /// </summary>
    public sealed partial class AntColony
    {
        // Lugares de onde fortificar (vizinhos caminháveis dos alvos da etapa) e o material da etapa, montados na etapa dos depósitos.
        readonly List<int> _fortifySiteSources = new List<int>();
        readonly HashSet<int> _fortifySourceSet = new HashSet<int>();
        FlowField _fortifySiteField;
        FlowField _fortifyItemField;
        bool _fortifySiteIdle = true;
        bool _fortifyItemIdle = true;
        int _builtFortifyVersion = -1, _builtFortifyUnlocked = -1;
        // Material da rodada (valor de Fortification; 0 = nada a fazer), alvos e itens dele ao alcance, e quem está buscando ou
        // levando (contados no passo).
        int _fortifyValue;
        readonly bool[] _fortifyWanted = new bool[Fortification.MaxValue + 1];
        int _fortifySites, _fortifyItems;
        int _fortifyTakers, _fortifyHaulers;
        bool _skipFortifyDelivery;

        /// <summary>Paredes fortificadas pelas formigas desde o começo do mapa (não vai para o save).</summary>
        public int FortifiedWalls { get; private set; }

        /// <summary>Paredes marcadas esperando o material da rodada (última rodada de campos).</summary>
        public int FortifySites => _fortifySites;

        /// <summary>Material que as formigas estão levando agora (valor de <see cref="Fortification"/>; 0 nenhum).</summary>
        public int FortifyValue => _fortifyValue;

        /// <summary>Marca mudou, parede fortificada ou desfeita, ou etapa nova liberada desde a última rodada de campos.</summary>
        bool FortifyStale => _grid.FortifyVersion != _builtFortifyVersion || Effects.FortifyTier != _builtFortifyUnlocked;

        int FortifyOpen => _fortifySites - _fortifyHaulers - _fortifyTakers;

        /// <summary>A terra batida tem parede esperando e nenhuma terra guardada ou solta: a terra vem da pilha de fora (<see cref="TryFortifyFromPile"/>).</summary>
        bool FortifyNeedsPile => _fortifyValue == Fortification.Earth && _fortifyItems == 0 && _fortifySites > 0;

        // Versão da estrutura em que o campo da pilha foi montado só para a fortificação (-1 = não montado assim).
        int _pileOnlyVersion = -1;

        /// <summary>
        /// Parede de terra do formigueiro marcada para o material <paramref name="value"/> (com a etapa dele liberada), sem marca
        /// de cavar e ainda sem esse material (quem chama confere o vão caminhável ao lado).
        /// </summary>
        bool IsFortifyTarget(int x, int y, int value) =>
            value != 0 && _grid.GetFortifyTarget(x, y) == value && Fortification.TierOf((byte)value) <= Effects.FortifyTier &&
            y <= _grid.GetSurfaceY(x) && !_grid.IsMarked(x, y) &&
            Fortification.CanFortify(_grid.Get(x, y)) && _grid.GetFortify(x, y) != value;

        void ResetFortifyCounts()
        {
            _fortifyTakers = 0;
            _fortifyHaulers = 0;
        }

        void CountFortify(Ant ant)
        {
            // Indo à pilha de fora ou tirando a terra dela também é buscar material (TryFortifyFromPile).
            if (ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.FortifyItem ||
                ant.State == AntState.Gathering && ant.StoreUse == StoreUse.FortifyItem ||
                ant.State == AntState.Idle && ant.Errand == AntErrand.Fortify)
                _fortifyTakers++;
            else if (ant.State == AntState.Fortifying)
                _fortifyHaulers++;
        }

        // ---------------------------------------------------------------- campos

        /// <summary>
        /// Campos da fortificação, na etapa dos depósitos: escolhe o material da rodada, monta o campo até os lugares ao lado das
        /// paredes marcadas para ele e o campo até os itens dele. Sem marca ou sem etapa liberada, não custam nada.
        /// </summary>
        void BuildFortifyFields()
        {
            _builtFortifyVersion = _grid.FortifyVersion;
            _builtFortifyUnlocked = Effects.FortifyTier;
            _fortifyValue = 0;
            _fortifySites = 0;
            _fortifyItems = 0;
            _fortifySiteSources.Clear();
            _fortifySourceSet.Clear();
            _sources.Clear();

            if (Effects.FortifyTier > 0 && _grid.FortifyMarkedCount > 0)
            {
                // Quais materiais as marcas alcançáveis pedem.
                System.Array.Clear(_fortifyWanted, 0, _fortifyWanted.Length);
                bool any = false;
                foreach (int cell in _grid.FortifyMarkedCells)
                {
                    int x = cell % _grid.Width, y = cell / _grid.Width;
                    int value = _grid.GetFortifyTarget(x, y);
                    if (!_fortifyWanted[value] && IsFortifyTarget(x, y, value) && HasFortifySite(x, y))
                        any = _fortifyWanted[value] = true;
                }
                if (any)
                {
                    for (int v = Fortification.MaxValue; v > 0 && _fortifyValue == 0; v--)
                    {
                        if (!_fortifyWanted[v])
                            continue;
                        CollectFortifyItems(v, _sources);
                        int stored = _sources.Count;
                        // O monte de fora também serve (pedido do desenvolvedor em 2026-12-12; AntColony.PileItems.cs).
                        int value = v;
                        int fromPile = AddPileSources(m => Fortification.ValueOf(CellMaterials.ToCarried(m)) == value, _sources);
                        // O material já na boca conta: sem isso, quem pegou o último item ficava sem destino.
                        if (stored + fromPile > 0 || FortifyInHands(v))
                        {
                            _fortifyValue = v;
                            _fortifyItems = stored + fromPile;
                        }
                    }
                    // Sem nada guardado: a terra (da pilha de fora) ou a pedra (recém-cavada), que saem da escavação.
                    if (_fortifyValue == 0)
                        _fortifyValue = _fortifyWanted[Fortification.Earth] ? Fortification.Earth
                            : _fortifyWanted[Fortification.Stone] ? Fortification.Stone : 0;
                }
            }

            if (_fortifyValue > 0)
            {
                foreach (int cell in _grid.FortifyMarkedCells)
                {
                    int x = cell % _grid.Width, y = cell / _grid.Width;
                    if (IsFortifyTarget(x, y, _fortifyValue) && AddFortifySites(x, y))
                        _fortifySites++;
                }
            }

            if (_fortifySiteSources.Count == 0)
            {
                if (!_fortifySiteIdle)
                {
                    _fortifySiteField.Invalidate();
                    _fortifySiteIdle = true;
                }
            }
            else
            {
                _fortifySiteIdle = false;
                _fortifySiteField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_fortifySiteField, _fortifySiteSources);
            }

            if (_fortifySites == 0 || _fortifyItems == 0)
            {
                _fortifyItems = 0;
                if (!_fortifyItemIdle)
                {
                    _fortifyItemField.Invalidate();
                    _fortifyItemIdle = true;
                }
            }
            else
            {
                _fortifyItemIdle = false;
                _fortifyItemField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_fortifyItemField, _sources);
            }
            _sources.Clear();
        }

        /// <summary>Alguma formiga está levando o material <paramref name="value"/> para fortificar.</summary>
        bool FortifyInHands(int value)
        {
            foreach (Ant ant in _ants)
                if (ant.State == AntState.Fortifying && ant.CarriedCount > 0 && Fortification.ValueOf(ant.Carried) == value)
                    return true;
            return false;
        }

        /// <summary>A parede tem um vizinho caminhável (8 direções) de onde a formiga a alcança.</summary>
        bool HasFortifySite(int x, int y)
        {
            for (int k = 0; k < 8; k++)
            {
                int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                if (_grid.InBounds(nx, ny) && _walkability.IsWalkableAt(_grid.ToIndex(nx, ny)))
                    return true;
            }
            return false;
        }

        /// <summary>Põe os vizinhos caminháveis da parede entre as origens do campo dos lugares; devolve se havia algum.</summary>
        bool AddFortifySites(int x, int y)
        {
            bool reachable = false;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                if (!_grid.InBounds(nx, ny))
                    continue;
                int n = _grid.ToIndex(nx, ny);
                if (!_walkability.IsWalkableAt(n))
                    continue;
                reachable = true;
                if (_fortifySourceSet.Add(n))
                    _fortifySiteSources.Add(n);
            }
            return reachable;
        }

        /// <summary>Itens guardados ou soltos do material <paramref name="value"/> que a formiga pode pegar (fora dos cochos e da conversão).</summary>
        void CollectFortifyItems(int value, List<int> result)
        {
            result.Clear();
            RectInt area = _grid.Active;
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if (_grid.GetChunkStoredCount(cx, cy) == 0)
                    continue;
                int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift), x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift), y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    byte item = _grid.GetStored(x, y);
                    if (item != StoredItems.None && item != StoredItems.Water &&
                        Fortification.ValueOf(StoredItems.MaterialOf(item)) == value && TakesFarmItem(item, x, y))
                        result.Add(_grid.ToIndex(x, y));
                }
            }
        }

        // ---------------------------------------------------------------- trabalho

        /// <summary>
        /// Formiga ociosa: há parede esperando material que ninguém foi buscar; vai pegar o material da etapa guardado ou solto
        /// e, na etapa 1 sem terra guardada, a terra da pilha de fora (<see cref="TryFortifyFromPile"/>).
        /// </summary>
        bool TryStartFortifyWork(Ant ant)
        {
            if (FortifyOpen <= 0 || _fortifySiteIdle || !SectionAllows(WorkSection.Fortify, ant) ||
                _fortifySiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            if (_fortifyItems - _fortifyTakers <= 0 || _fortifyItemIdle || _fortifyItemField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return TryFortifyFromPile(ant);
            ReleaseDumpSide(ant);
            ant.State = AntState.TakingStored;
            ant.StoreUse = StoreUse.FortifyItem;
            ant.StoreTarget = StorageKind.None;
            _fortifyTakers++;
            UpdateTaking(ant);
            return true;
        }

        /// <summary>
        /// Etapa 1 sem terra guardada nem solta: a terra cavada que já está na pilha de fora serve (REQ-106, 2026-12-03). Antes,
        /// sem marca de cavar, ninguém levava terra às paredes. A formiga vai à pilha como a da obra, com o pedido
        /// <see cref="AntErrand.Fortify"/>, e ao encher a mão leva a terra à parede (<see cref="FinishGather"/>).
        /// </summary>
        bool TryFortifyFromPile(Ant ant)
        {
            if (_fortifyValue != Fortification.Earth || _fortifyItems > 0)
                return false;
            int d = _pileField.Get(ant.X, ant.Y);
            if (d == FlowField.Unreachable)
                return false;
            if (d == 0)
            {
                TakeErrand(ant, AntErrand.Fortify);
                return TryStartGather(ant);
            }
            if (!StepDownhill(ant, _pileField))
                return false;
            TakeErrand(ant, AntErrand.Fortify);
            return true;
        }

        /// <summary>
        /// Acabou de tirar terra da pilha para fortificar (<see cref="StoreUse.FortifyItem"/>): leva-a à parede. Ela já conta
        /// como quem busca material, então passa direto a levar, como quem pegou o item guardado (sem conferir
        /// <see cref="FortifyOpen"/>, que já a inclui). <c>false</c> = não era para fortificar ou a etapa mudou.
        /// </summary>
        bool TryCarryPileSoilToFortify(Ant ant)
        {
            bool fortify = ant.StoreUse == StoreUse.FortifyItem;
            ant.StoreUse = StoreUse.None;
            if (!fortify || ant.CarriedCount == 0 || _fortifySiteIdle || Fortification.ValueOf(ant.Carried) != _fortifyValue)
                return false;
            _fortifyTakers--;
            _fortifyHaulers++;
            ant.ReturningSoil = false;
            ant.State = AntState.Fortifying;
            return true;
        }

        /// <summary>Terra ou pedra recém-cavada na mão, do material da rodada: vai à parede marcada antes do depósito ou do despejo.</summary>
        bool TryStartFortifyDelivery(Ant ant)
        {
            if (_skipFortifyDelivery || _fortifyValue == 0 || Fortification.ValueOf(ant.Carried) != _fortifyValue ||
                FortifyOpen <= 0 || _fortifySiteIdle || !SectionAllows(WorkSection.Fortify, ant) ||
                _fortifySiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ReleaseDumpSide(ant);
            ant.State = AntState.Fortifying;
            ant.ReturningSoil = false;
            _fortifyHaulers++;
            return true;
        }

        /// <summary>Pega o item do material da rodada (<see cref="TryPickStored"/>): guardado ou solto, fora dos cochos.</summary>
        bool TryPickFortifyItem(Ant ant, int x, int y, byte item)
        {
            if (item == StoredItems.Water)
                return false;
            CellMaterial material = StoredItems.MaterialOf(item);
            if (Fortification.ValueOf(material) != _fortifyValue || !TakesFarmItem(item, x, y))
                return false;
            byte shade = _grid.GetStoredShade(x, y);
            _grid.SetStored(x, y, StoredItems.None);
            Emit(SfxId.Dig, x, y);
            if (x != ant.X)
                ant.FacingX = x > ant.X ? 1 : -1;
            ant.Cooldown = _settings.DropSeconds;
            ant.StoreUse = StoreUse.None;
            ant.PickUp(material, shade, _grid.ToIndex(x, y));
            ant.ReturningSoil = false;
            ant.State = AntState.Fortifying;
            return true;
        }

        /// <summary>
        /// Com o material na mão: ao lado de uma parede marcada para ele, encaixa-o; senão desce o campo dos lugares. Sem
        /// parede ao alcance (ou o material da rodada mudou), o material segue o caminho de sempre.
        /// </summary>
        void UpdateFortifying(Ant ant)
        {
            if (ant.CarriedCount == 0)
            {
                ant.State = AntState.Idle;
                return;
            }
            if (TryFortifyAdjacent(ant))
                return;
            bool current = Fortification.ValueOf(ant.Carried) == _fortifyValue;
            int d = _fortifySiteIdle || !current ? FlowField.Unreachable : _fortifySiteField.Get(ant.X, ant.Y);
            if (d != FlowField.Unreachable && d > 0 && StepDownhill(ant, _fortifySiteField))
                return;
            if (d == 0)
            {
                // No lugar, mas a parede daqui já foi fortificada: espera a próxima rodada de campos apontar outra.
                Hold(ant);
                return;
            }
            _fortifyHaulers--;
            _skipFortifyDelivery = true;
            StartDelivery(ant);
            _skipFortifyDelivery = false;
        }

        bool TryFortifyAdjacent(Ant ant)
        {
            byte value = Fortification.ValueOf(ant.Carried);
            if (value == 0)
                return false;
            for (int k = 0; k < 8; k++)
            {
                int x = ant.X + AntNavigation.Dx[k], y = ant.Y + AntNavigation.Dy[k];
                if (!IsFortifyTarget(x, y, value))
                    continue;
                CellMaterial carried = ant.Carried;
                byte previous = _grid.GetFortify(x, y);
                _grid.SetFortify(x, y, value);
                // Pedido atendido (melhorando ou piorando a parede): a marca some. O material que estava encaixado sai como
                // item solto perto da formiga, como ao cavar a parede.
                _grid.SetFortifyTarget(x, y, 0);
                if (previous != 0)
                    DropItemNear(ant.X, ant.Y, StoredItems.Of(Fortification.ItemOf(previous)), 128);
                FortifiedWalls++;
                Emit(SfxId.Build, x, y);
                EmitFx(FxId.Build, x, y, carried);
                if (x != ant.X)
                    ant.FacingX = x > ant.X ? 1 : -1;
                ant.DropTop();
                ant.Cooldown = _settings.DropSeconds;
                // Sobrou material na mão (carregadora, escavadora): segue para a próxima parede.
                if (ant.CarriedCount == 0)
                    ant.State = AntState.Idle;
                return true;
            }
            return false;
        }
    }
}
