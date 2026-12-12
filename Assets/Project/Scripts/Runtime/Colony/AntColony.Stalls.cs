using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>O que a baia em obra pede agora (um item por vez).</summary>
    public enum StallNeed : byte
    {
        None,
        /// <summary>Obra: areia.</summary>
        Sand,
        /// <summary>Obra: água.</summary>
        Water,
    }

    /// <summary>
    /// Baia da fazenda de pulgões (REQ-196, etapa 3; documento 53, opção A): 3 × 2 células soltas no vão da fazenda, como o berço
    /// (<see cref="Crib"/>) e a carteira (<see cref="Desk"/>). Construída com <see cref="SandCost"/> areia e <see cref="WaterCost"/>
    /// água (decisão do desenvolvedor em 2026-12-11: sem pedra). Pronta, guarda os dois cochos na fileira de baixo (areia à
    /// esquerda, água à direita) e o lugar do pulgão no meio da fileira de cima (a boca). Só a pronta recebe pulgão.
    /// </summary>
    public sealed class AphidStall
    {
        /// <summary>Itens da obra (aprovados pelo desenvolvedor em 2026-12-11): 1 areia e 1 água.</summary>
        public const int SandCost = 1, WaterCost = 1;

        public int MouthX { get; internal set; }
        public int MouthY { get; internal set; }
        /// <summary>Itens da obra já entregues.</summary>
        public int Sand { get; internal set; }
        public int Water { get; internal set; }
        /// <summary>Formiga levando um item da obra para esta baia (recontado a cada passo; não vai para o save).</summary>
        internal Ant Claimant;

        public bool Built => Sand >= SandCost && Water >= WaterCost;

        public StallNeed Need => Built ? StallNeed.None : Sand < SandCost ? StallNeed.Sand : StallNeed.Water;

        public Vector2Int Mouth => new Vector2Int(MouthX, MouthY);

        /// <summary>Célula do vão acima da baia: de onde a formiga trabalha na obra.</summary>
        public Vector2Int Access => Mouth + WorkshopSite.Normal(FurnaceSide.Room);

        /// <summary>Célula <paramref name="k"/> (0 a 5) da baia: 0-2 a de cima (1 = boca, o lugar do pulgão), 3-5 a de baixo.</summary>
        public Vector2Int Cell(int k) => WorkshopSite.Cell(Mouth, FurnaceSide.Room, k);

        /// <summary>Cocho de areia (canto de baixo à esquerda).</summary>
        public Vector2Int SandTrough => Cell(3);

        /// <summary>Cocho de água (canto de baixo à direita).</summary>
        public Vector2Int WaterTrough => Cell(5);
    }

    /// <summary>
    /// Baias da fazenda de pulgões (REQ-196, etapa 3; documento 53). A fazenda ganha um lugar de baia a cada
    /// <see cref="CellsPerStall"/> células de vão, cortado como os berços e as carteiras (<see cref="CutRoomSites"/>) e construído
    /// como eles, um item por vez em cada baia e várias baias ao mesmo tempo, pela comum e pela fazendeira com a seção Fazenda de
    /// pulgões ligada. O posto é obrigatório: só a baia pronta entra nas baias da fazenda (<see cref="CollectStalls"/>), e sem
    /// ela o pulgão não nasce, não come nem é ordenhado. A areia vem guardada, solta, recém-cavada ou do monte de fora; a água,
    /// guardada ou solta e, sem nenhuma, da água do mapa (como os canteiros). Guia: <c>Colony/FarmGuide.md</c>, seção "Baias".
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Células de vão da fazenda por baia (como os berços e as carteiras).</summary>
        public const int CellsPerStall = 12;

        /// <summary>Marca da fazenda para o corte dos lugares soltos (<see cref="IsRoomVao"/>), como <see cref="NurseryRoomKind"/>.</summary>
        const StorageKind FarmRoomKind = (StorageKind)202;

        readonly List<AphidStall> _stallSites = new List<AphidStall>();
        readonly Dictionary<int, AphidStall> _stallSiteAt = new Dictionary<int, AphidStall>();
        // Baia pronta pelo índice do cocho de areia (o valor de Aphid.Stall).
        readonly Dictionary<int, AphidStall> _stallOfTrough = new Dictionary<int, AphidStall>();
        readonly HashSet<int> _stallSiteCells = new HashSet<int>();
        int _stallSiteMarks = -1, _stallSiteStructure = -1;
        // Sobe quando um lugar entra, sai ou fica pronto: as baias da fazenda (CollectStalls) são relidas.
        int _stallSitesVersion;
        bool _stallDirty = true;
        // Save de antes da baia construída (versão < 60): no primeiro corte, a baia mais perto de cada pulgão volta pronta.
        bool _legacyStalls;
        // Obra: campo até a frente das baias em obra e campos até as areias (0) e as águas (1) guardadas ou soltas.
        FlowField _stallSiteField;
        bool _stallSiteIdle = true;
        readonly List<int> _stallSiteSources = new List<int>();
        readonly FlowField[] _stallItemFields = new FlowField[2];
        readonly bool[] _stallItemIdle = { true, true };
        readonly List<int>[] _stallItemSources = { new List<int>(), new List<int>() };
        // Alguma baia em obra pede areia: a recém-cavada vai a ela antes do depósito ou do despejo.
        bool _stallFreshSand;
        // Alguma baia em obra pede água e não há água guardada nem solta: a obra chama a água do mapa (MapWaterWanted).
        bool _stallMapWater;

        /// <summary>Baias da fazenda, prontas ou em obra.</summary>
        public IReadOnlyList<AphidStall> StallSites => _stallSites;

        /// <summary>Baias terminadas desde o começo do mapa (não vai para o save).</summary>
        public int StallsBuilt { get; private set; }

        /// <summary>A fazenda tem lugar de baia, mas nenhuma pronta: nenhum pulgão nasce, come ou é ordenhado.</summary>
        public bool FarmNeedsStall => _stallSites.Count > 0 && _stalls.Count == 0;

        // ---------------------------------------------------------------- lugares

        /// <summary>Relê os lugares das baias quando a pintura ou o terreno mudam, como <see cref="CollectDesks"/>.</summary>
        void CollectStallSites()
        {
            if (_grid.MarkVersion == _stallSiteMarks && _grid.StructureVersion == _stallSiteStructure)
                return;
            _stallSiteMarks = _grid.MarkVersion;
            _stallSiteStructure = _grid.StructureVersion;

            int cap = CollectRoomFronts(FarmRoomKind) / CellsPerStall;
            int built = 0, unbuiltKept = 0;
            foreach (AphidStall s in _stallSites)
                built += s.Built ? 1 : 0;
            for (int i = _stallSites.Count - 1; i >= 0; i--)
            {
                AphidStall s = _stallSites[i];
                bool keep = s.Built
                    ? StructureStands(s.Mouth, FurnaceSide.Room) && IsRoomVao(s.MouthX, s.MouthY, FarmRoomKind)
                    : IsStructureSpot(s.Mouth, FurnaceSide.Room, FarmRoomKind, ignoreTaken: true);
                if (keep && !s.Built && built + ++unbuiltKept > cap)
                    keep = false;
                if (!keep)
                    RemoveStallSite(i);
            }
            RebuildStallSiteCells();

            CutRoomSites(FarmRoomKind, _stallSites.Count, cap, AddStallSite);
            _furnaceFronts.Clear();
            if (_legacyStalls)
            {
                _legacyStalls = false;
                BuildLegacyStalls();
            }
        }

        void AddStallSite(Vector2Int mouth)
        {
            var s = new AphidStall { MouthX = mouth.x, MouthY = mouth.y };
            if (PrebuiltWorkshops)
            {
                s.Sand = AphidStall.SandCost;
                s.Water = AphidStall.WaterCost;
                StallsBuilt++;
            }
            _stallSites.Add(s);
            AddStallSiteCells(s);
            _stallDirty = true;
            _stallSitesVersion++;
            ClearStructureCells(mouth);
        }

        void AddStallSiteCells(AphidStall s)
        {
            _stallSiteAt[_grid.ToIndex(s.MouthX, s.MouthY)] = s;
            for (int k = 0; k < 6; k++)
            {
                Vector2Int cell = s.Cell(k);
                if (_grid.InBounds(cell.x, cell.y))
                    _stallSiteCells.Add(_grid.ToIndex(cell.x, cell.y));
            }
        }

        void RebuildStallSiteCells()
        {
            _stallSiteAt.Clear();
            _stallSiteCells.Clear();
            foreach (AphidStall s in _stallSites)
                AddStallSiteCells(s);
        }

        /// <summary>Tira a baia; a obra entregue volta ao chão (o que estava nos cochos vira item solto em <see cref="CollectStalls"/>).</summary>
        void RemoveStallSite(int index)
        {
            AphidStall s = _stallSites[index];
            _stallSites.RemoveAt(index);
            Vector2Int at = s.Access;
            if (!_grid.InBounds(at.x, at.y))
                at = s.Mouth;
            if (PrebuiltWorkshops)
                s.Sand = s.Water = 0; // a obra veio pronta: não devolve material
            for (int i = 0; i < s.Sand; i++)
                DropItemNear(at.x, at.y, StoredItems.Sand, 128);
            for (int i = 0; i < s.Water; i++)
                DropItemNear(at.x, at.y, StoredItems.Water, 128);
            _stallDirty = true;
            _stallSitesVersion++;
        }

        /// <summary>
        /// Save de antes da baia construída (documento 53, "Saves antigos"): o lugar mais perto de cada pulgão volta pronto, um
        /// por pulgão, para a fazenda de quem já jogou não parar. Os outros ficam em obra. Sem lugar na fazenda (sala baixa
        /// demais), nada volta e o painel de avisos aponta a falta de lugar.
        /// </summary>
        void BuildLegacyStalls()
        {
            foreach (Aphid aphid in _aphids)
            {
                AphidStall best = null;
                int bestDistance = int.MaxValue;
                foreach (AphidStall s in _stallSites)
                {
                    if (s.Built)
                        continue;
                    int d = Mathf.Max(Mathf.Abs(s.MouthX - aphid.X), Mathf.Abs(s.MouthY - aphid.Y));
                    if (d < bestDistance)
                    {
                        best = s;
                        bestDistance = d;
                    }
                }
                if (best == null)
                    break;
                best.Sand = AphidStall.SandCost;
                best.Water = AphidStall.WaterCost;
                _stallSitesVersion++;
            }
            _stallDirty = true;
        }

        // ---------------------------------------------------------------- campos

        bool StallStale => _stallDirty;

        /// <summary>Campos das baias (etapa dos depósitos): até a frente das em obra e até as areias e águas que a obra pede.</summary>
        void BuildStallFields()
        {
            CollectStallSites();
            _stallDirty = false;
            _stallSiteSources.Clear();
            var wanted = new bool[2];
            foreach (AphidStall s in _stallSites)
            {
                if (s.Built)
                    continue;
                Vector2Int at = s.Access;
                if (!_grid.InBounds(at.x, at.y) || !_walkability.IsWalkable(at.x, at.y))
                    continue;
                _stallSiteSources.Add(_grid.ToIndex(at.x, at.y));
                wanted[0] |= s.Need == StallNeed.Sand;
                wanted[1] |= s.Need == StallNeed.Water;
            }
            if (_stallSiteSources.Count == 0)
            {
                if (!_stallSiteIdle)
                {
                    _stallSiteField.Invalidate();
                    _stallSiteIdle = true;
                }
            }
            else
            {
                _stallSiteIdle = false;
                _stallSiteField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_stallSiteField, _stallSiteSources);
            }
            for (int k = 0; k < 2; k++)
                _stallItemSources[k].Clear();
            if (!_stallSiteIdle && (wanted[0] || wanted[1]))
            {
                CollectStallItems(wanted);
                // A areia do monte de fora também serve (pedido do desenvolvedor em 2026-12-12).
                AddPileSources(StallItemIndex, wanted, _stallItemSources);
            }
            _stallFreshSand = wanted[0] && !_stallSiteIdle;
            // Sem água guardada nem solta, a obra chama a água do mapa (decisão do desenvolvedor em 2026-12-12).
            bool mapWater = wanted[1] && !_stallSiteIdle && _stallItemSources[1].Count == 0;
            if (mapWater && !_stallMapWater)
                _builtCollectMarkVersion = -1; // o campo da água do mapa é varrido de novo na próxima rodada
            _stallMapWater = mapWater;
            for (int k = 0; k < 2; k++)
            {
                List<int> sources = _stallItemSources[k];
                if (!wanted[k] || _stallSiteIdle || sources.Count == 0)
                {
                    if (!_stallItemIdle[k])
                    {
                        _stallItemFields[k].Invalidate();
                        _stallItemIdle[k] = true;
                    }
                    continue;
                }
                _stallItemIdle[k] = false;
                _stallItemFields[k] ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_stallItemFields[k], sources);
                sources.Clear();
            }
        }

        /// <summary>Areias e águas guardadas ou soltas para a obra (de qualquer lugar; fora dos cochos e da conversão dos resíduos).</summary>
        void CollectStallItems(bool[] wanted)
        {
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
                    int k = StallItemIndex(item);
                    if (k >= 0 && wanted[k] && TakesFarmItem(item, x, y))
                        _stallItemSources[k].Add(_grid.ToIndex(x, y));
                }
            }
        }

        /// <summary>Campo do item da obra (0 areia, 1 água); -1 = não serve à baia.</summary>
        static int StallItemIndex(byte item) => item == StoredItems.Sand ? 0 : item == StoredItems.Water ? 1 : -1;

        /// <summary>Campo até o item da obra (areia ou água); null sem ele.</summary>
        FlowField StallItemField(byte item)
        {
            int k = StallItemIndex(item);
            return k < 0 || _stallItemIdle[k] ? null : _stallItemFields[k];
        }

        /// <summary>Item que a baia em obra pede (None = pronta).</summary>
        static byte StallItemOf(StallNeed need)
        {
            switch (need)
            {
                case StallNeed.Sand: return StoredItems.Sand;
                case StallNeed.Water: return StoredItems.Water;
                default: return StoredItems.None;
            }
        }

        static StallNeed StallNeedOf(byte item) =>
            item == StoredItems.Sand ? StallNeed.Sand : item == StoredItems.Water ? StallNeed.Water : StallNeed.None;

        // ---------------------------------------------------------------- contas do passo

        void ResetStallCounts()
        {
            foreach (AphidStall s in _stallSites)
                s.Claimant = null;
        }

        /// <summary>Quem busca ou leva item da obra (ou vai à água do mapa) para uma baia a reserva (a boca no alvo da formiga).</summary>
        void CountStall(Ant ant)
        {
            if (ant.State != AntState.TendingStall && !(ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.FarmStall) &&
                !(ant.State == AntState.FetchingWater && ant.StallWaterJob))
                return;
            if (!_grid.InBounds(ant.TargetX, ant.TargetY) || !_stallSiteAt.TryGetValue(_grid.ToIndex(ant.TargetX, ant.TargetY), out AphidStall s))
                return;
            if (s.Claimant == null)
                s.Claimant = ant;
        }

        // ---------------------------------------------------------------- obra das baias

        /// <summary>
        /// A comum e a fazendeira constroem as baias (documento 53, regras iguais às dos berços e carteiras): pega o pedido de uma
        /// baia em obra sem dona, a mais adiantada e, no empate, a mais perto. Várias baias sobem ao mesmo tempo, cada uma com um
        /// item por vez. Areia e água vêm guardadas ou soltas; sem água nenhuma, a formiga vai à água do mapa
        /// (<see cref="TryStartStallWater"/>). Só com a seção Fazenda de pulgões liberada.
        /// </summary>
        bool TryStartStallWork(Ant ant)
        {
            if (_stallSites.Count == 0 || _stallSiteIdle || Recalled || _stallSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable ||
                !SectionAllows(WorkSection.Farm, ant))
                return false;
            AphidStall best = null;
            int bestScore = int.MaxValue;
            foreach (AphidStall s in _stallSites)
            {
                if (s.Built || s.Claimant != null)
                    continue;
                FlowField items = StallItemField(StallItemOf(s.Need));
                if (items == null || items.Get(ant.X, ant.Y) == FlowField.Unreachable)
                    continue;
                int score = StallScore(s, ant);
                if (score < bestScore)
                {
                    best = s;
                    bestScore = score;
                }
            }
            if (best == null)
                return TryStartStallWater(ant);
            ReleaseDumpSide(ant);
            best.Claimant = ant;
            ant.TargetX = best.MouthX;
            ant.TargetY = best.MouthY;
            ant.StoreTarget = StorageKind.None;
            ant.FarmItem = StallItemOf(best.Need);
            ant.Interacting = false;
            ant.State = AntState.TakingStored;
            ant.StoreUse = StoreUse.FarmStall;
            UpdateTaking(ant);
            return true;
        }

        /// <summary>
        /// Sem água guardada nem solta (começo sem depósito): reserva a baia que pede água e vai buscar um bloco de água do mapa,
        /// como quem rega os canteiros. Ao tirá-lo (<see cref="TakeWater"/>), segue para a baia com ele na boca.
        /// </summary>
        bool TryStartStallWater(Ant ant)
        {
            if (!_stallMapWater || _waterField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            AphidStall s = StallWanting(ant, StallNeed.Water);
            if (s == null || s.Claimant != null)
                return false;
            ReleaseDumpSide(ant);
            s.Claimant = ant;
            ant.TargetX = s.MouthX;
            ant.TargetY = s.MouthY;
            ant.StoreTarget = StorageKind.None;
            ant.StoreUse = StoreUse.None;
            ant.FarmItem = StoredItems.None;
            ant.Interacting = false;
            ant.StallWaterJob = true;
            ant.ClearSeek();
            ant.State = AntState.FetchingWater;
            UpdateFetchingWater(ant);
            return true;
        }

        /// <summary>Ordem da obra: primeiro a baia mais adiantada (para terminar logo), depois a mais perto da formiga.</summary>
        static int StallScore(AphidStall s, Ant ant) =>
            -(s.Sand + s.Water) * 100000 + Mathf.Max(Mathf.Abs(s.MouthX - ant.X), Mathf.Abs(s.MouthY - ant.Y));

        /// <summary>
        /// A baia sem dona que aceita o item na mão (<paramref name="need"/>), na ordem de <see cref="StallScore"/>; a já reservada
        /// pela própria formiga também serve. null = nenhuma.
        /// </summary>
        AphidStall StallWanting(Ant ant, StallNeed need)
        {
            AphidStall best = null;
            int bestScore = int.MaxValue;
            foreach (AphidStall s in _stallSites)
            {
                if (s.Need != need || s.Claimant != null && s.Claimant != ant)
                    continue;
                int score = StallScore(s, ant);
                if (score < bestScore)
                {
                    best = s;
                    bestScore = score;
                }
            }
            return best;
        }

        /// <summary>Baias em obra sem dona cujo item existe (guardado, solto ou na água do mapa): a demanda da seção.</summary>
        int StallWorkCount
        {
            get
            {
                if (_stallSiteIdle)
                    return 0;
                int n = 0;
                foreach (AphidStall s in _stallSites)
                {
                    if (s.Built || s.Claimant != null)
                        continue;
                    if (StallItemField(StallItemOf(s.Need)) != null || s.Need == StallNeed.Water && _stallMapWater)
                        n++;
                }
                return n;
            }
        }

        /// <summary>Alguma baia em obra pede item que existe e ninguém o leva: a fazendeira emprestada volta ao papel.</summary>
        bool StallWorkWaiting => StallWorkCount > 0;

        /// <summary>
        /// Areia recém-cavada na mão (começo sem depósito, como a pedra da carteira): se uma baia pede areia e ninguém a leva, ela
        /// vai para a baia antes do depósito ou do despejo.
        /// </summary>
        bool TryStartStallFresh(Ant ant)
        {
            if (ant.Carried != CellMaterial.Sand || !_stallFreshSand || _stallSiteIdle ||
                _stallSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable || !SectionAllows(WorkSection.Farm, ant))
                return false;
            AphidStall s = StallWanting(ant, StallNeed.Sand);
            if (s == null)
                return false;
            ReleaseDumpSide(ant);
            StartStallDelivery(ant, s, StoredItems.Sand);
            return true;
        }

        /// <summary>Com o item da obra já na mão: reserva a baia e vai até ela (<see cref="UpdateTendingStall"/>).</summary>
        void StartStallDelivery(Ant ant, AphidStall s, byte item)
        {
            s.Claimant = ant;
            ant.TargetX = s.MouthX;
            ant.TargetY = s.MouthY;
            ant.StoreTarget = StorageKind.None;
            ant.StoreUse = StoreUse.None;
            ant.FarmItem = item;
            ant.Interacting = false;
            ant.ReturningSoil = false;
            ant.State = AntState.TendingStall;
        }

        /// <summary>Pega a areia (na mão) ou a água (na boca) do pedido (<see cref="TryPickStored"/>): guardada ou solta, fora dos cochos.</summary>
        bool TryPickStallItem(Ant ant, int x, int y, byte item)
        {
            int k = StallItemIndex(item);
            if (k < 0 || k != StallItemIndex(ant.FarmItem) || !TakesFarmItem(item, x, y))
                return false;
            byte shade = _grid.GetStoredShade(x, y);
            _grid.SetStored(x, y, StoredItems.None);
            Emit(SfxId.Dig, x, y);
            if (x != ant.X)
                ant.FacingX = x > ant.X ? 1 : -1;
            ant.Cooldown = _settings.DropSeconds;
            ant.StoreUse = StoreUse.None;
            ant.FarmItem = item;
            // A água vai na boca, como a da fazendeira; a areia, na mão.
            if (item != StoredItems.Water)
                ant.PickUp(StoredItems.MaterialOf(item), shade, _grid.ToIndex(x, y));
            ant.ReturningSoil = false;
            ant.State = AntState.TendingStall;
            return true;
        }

        /// <summary>Tirou o bloco de água do mapa para a baia (<see cref="TakeWater"/>): segue para ela com a água na boca.</summary>
        void TakeStallWater(Ant ant)
        {
            ant.StallWaterJob = false;
            ant.WaterLoad = 0;
            ant.FarmItem = StoredItems.Water;
            ant.State = AntState.TendingStall;
        }

        /// <summary>
        /// Leva o item à baia reservada e o põe na boca. A baia que já não o quer troca por outra sem dona que queira; sem
        /// nenhuma, a areia segue o caminho de sempre e a água vai ao depósito de água ou ao chão.
        /// </summary>
        void UpdateTendingStall(Ant ant)
        {
            _stallSiteAt.TryGetValue(_grid.InBounds(ant.TargetX, ant.TargetY) ? _grid.ToIndex(ant.TargetX, ant.TargetY) : -1, out AphidStall s);
            StallNeed carrying = StallNeedOf(ant.FarmItem);
            bool valid = s != null && !s.Built && (s.Claimant == null || s.Claimant == ant) && s.Need == carrying;
            if (!valid)
            {
                s = carrying == StallNeed.None ? null : StallWanting(ant, carrying);
                if (s == null)
                {
                    PutBackStallItem(ant);
                    return;
                }
                ant.TargetX = s.MouthX;
                ant.TargetY = s.MouthY;
            }
            s.Claimant = ant;
            if (NearCell(ant, s.Mouth))
            {
                if (s.MouthX != ant.X)
                    ant.FacingX = s.MouthX > ant.X ? 1 : -1;
                ant.Cooldown = _settings.DropSeconds;
                PutIntoStall(s, ant);
                return;
            }
            if (_stallSiteIdle || _stallSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                PutBackStallItem(ant);
                return;
            }
            WalkToCell(ant, s.Access, _stallSiteField);
        }

        void PutIntoStall(AphidStall s, Ant ant)
        {
            bool water = ant.FarmItem == StoredItems.Water;
            CellMaterial carried = ant.Carried;
            switch (s.Need)
            {
                case StallNeed.Sand: s.Sand++; break;
                case StallNeed.Water: s.Water++; break;
            }
            if (!water)
                ant.DropTop();
            ant.FarmItem = StoredItems.None;
            s.Claimant = null;
            _stallDirty = true;
            Emit(SfxId.Build, s.MouthX, s.MouthY);
            EmitFx(FxId.Build, s.MouthX, s.MouthY, water || carried == CellMaterial.Empty ? CellMaterial.Sand : carried);
            if (s.Built)
            {
                StallsBuilt++;
                _stallSitesVersion++;
                _farmDirty = true;
            }
            // Sobrou algo na mão (carga cheia): segue o caminho de sempre.
            if (ant.CarriedCount > 0)
                StartDelivery(ant);
            else
                ant.State = AntState.Idle;
        }

        /// <summary>Nenhuma baia quer o item: a areia segue o caminho de sempre; a água vai ao depósito de água ou fica no chão.</summary>
        void PutBackStallItem(Ant ant)
        {
            byte item = ant.FarmItem;
            ant.FarmItem = StoredItems.None;
            ant.Interacting = false;
            if (item == StoredItems.Water)
            {
                ReturnWaterLoad(ant, 1);
                return;
            }
            if (ant.CarriedCount > 0)
            {
                StartDelivery(ant);
                return;
            }
            ant.State = AntState.Idle;
            ant.TargetX = ant.TargetY = -1;
            Hold(ant);
        }

        // ---------------------------------------------------------------- save

        /// <summary>Baia no save (versão 60): a boca e a obra entregue.</summary>
        public struct StallRecord
        {
            public int X, Y;
            public byte Sand, Water;

            /// <summary>Baia pronta na boca (testes).</summary>
            public static StallRecord Built(int x, int y) =>
                new StallRecord { X = x, Y = y, Sand = AphidStall.SandCost, Water = AphidStall.WaterCost };
        }

        public void ExportStalls(List<StallRecord> records)
        {
            records.Clear();
            foreach (AphidStall s in _stallSites)
                records.Add(new StallRecord { X = s.MouthX, Y = s.MouthY, Sand = (byte)s.Sand, Water = (byte)s.Water });
        }

        /// <summary>
        /// Baias do save. Os lugares são relidos no passo seguinte: a pronta fica enquanto as células forem vão. Com
        /// <paramref name="legacy"/> (save de antes da baia construída), o lugar mais perto de cada pulgão volta pronto no
        /// primeiro corte (<see cref="BuildLegacyStalls"/>).
        /// </summary>
        public void RestoreStalls(IReadOnlyList<StallRecord> records, bool legacy = false)
        {
            _stallSites.Clear();
            if (records != null)
                foreach (StallRecord r in records)
                    if (_grid.InBounds(r.X, r.Y))
                        _stallSites.Add(new AphidStall
                        {
                            MouthX = r.X, MouthY = r.Y,
                            Sand = Mathf.Min(r.Sand, AphidStall.SandCost), Water = Mathf.Min(r.Water, AphidStall.WaterCost),
                        });
            RebuildStallSiteCells();
            _legacyStalls = legacy;
            _stallSiteMarks = _stallSiteStructure = -1;
            _stallSitesVersion++;
            _stallDirty = true;
            _builtStallMarkVersion = -1;
        }
    }
}
