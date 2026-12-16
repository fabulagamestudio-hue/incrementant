using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>O que o berço em obra pede agora (um item por vez).</summary>
    public enum CribNeed : byte
    {
        None,
        /// <summary>Obra: folha (qualquer pedaço de planta guardado ou solto).</summary>
        Leaf,
        /// <summary>Obra: terra fofa.</summary>
        Soil,
    }

    /// <summary>
    /// Berço do berçário (REQ-196, etapa 1; documento 53): 3 × 2 células soltas no vão do berçário, como as camas do hospital
    /// (<see cref="Bed"/>). Construído com <see cref="LeafCost"/> folhas e <see cref="SoilCost"/> terra fofa; só o pronto recebe
    /// cria, <see cref="Capacity"/> por berço (decisões do desenvolvedor em 2026-12-11).
    /// </summary>
    public sealed class Crib
    {
        /// <summary>Itens da obra e vagas (aprovados pelo desenvolvedor em 2026-12-11): 2 folhas, 1 terra fofa, 2 crias.</summary>
        public const int LeafCost = 2, SoilCost = 1, Capacity = 2;

        public int MouthX { get; internal set; }
        public int MouthY { get; internal set; }
        /// <summary>Itens da obra já entregues.</summary>
        public int Leaf { get; internal set; }
        public int Soil { get; internal set; }
        /// <summary>Formiga levando um item da obra para este berço (recontado a cada passo; não vai para o save).</summary>
        internal Ant Claimant;

        public bool Built => Leaf >= LeafCost && Soil >= SoilCost;

        public CribNeed Need => Built ? CribNeed.None : Leaf < LeafCost ? CribNeed.Leaf : CribNeed.Soil;

        public Vector2Int Mouth => new Vector2Int(MouthX, MouthY);

        /// <summary>Célula do vão acima do berço, de onde a formiga trabalha na obra.</summary>
        public Vector2Int Access => Mouth + WorkshopSite.Normal(FurnaceSide.Room);

        /// <summary>Célula <paramref name="k"/> (0 a 5) do berço: 0-2 a de cima (1 = boca), 3-5 a de baixo.</summary>
        public Vector2Int Cell(int k) => WorkshopSite.Cell(Mouth, FurnaceSide.Room, k);

        /// <summary>Ponto da cria <paramref name="k"/> (0 ou 1): as pontas da fileira de baixo.</summary>
        public Vector2Int Spot(int k) => Cell(k == 0 ? 3 : 5);
    }

    /// <summary>
    /// Berços do berçário (REQ-196, etapa 1; documento 53). O berçário ganha um lugar de berço a cada <see cref="CellsPerCrib"/>
    /// células de vão, cortado como as camas do hospital (<see cref="CutRoomSites"/>) e construído como elas, um item por vez em cada
    /// berço e vários berços ao mesmo tempo, pela comum e pela cuidadora com a seção Berçário ligada. O posto é obrigatório (decisão do
    /// desenvolvedor em 2026-12-11): as vagas de cria passam a ser o menor entre a conta da área e 2 por berço pronto
    /// (<see cref="NurserySlots"/>), então a rainha só põe ovo com berço pronto e com vaga, e o ovo vai para um ponto de berço.
    /// Guia: <c>AntFarm/AntFarmGuide.md</c>, seção "Berçário".
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Células de vão do berçário por berço (como as camas do hospital).</summary>
        public const int CellsPerCrib = 12;

        /// <summary>
        /// Marca do berçário para o corte dos lugares soltos (<see cref="IsRoomVao"/>): o berçário é uma camada própria da
        /// grade, não um depósito, e este valor fica fora de <see cref="StorageKind"/>.
        /// </summary>
        const StorageKind NurseryRoomKind = (StorageKind)200;

        readonly List<Crib> _cribs = new List<Crib>();
        readonly Dictionary<int, Crib> _cribAt = new Dictionary<int, Crib>();
        readonly HashSet<int> _cribCells = new HashSet<int>();
        int _cribMarks = -1, _cribStructure = -1;
        bool _cribDirty = true;
        // Berços prontos na última composição dos pontos do berçário (muda: os pontos são refeitos).
        int _cribsComposed = -1;
        // Obra: campo até a frente dos berços em obra e campos até as folhas (0) e as terras fofas (1) guardadas ou soltas.
        FlowField _cribSiteField;
        bool _cribSiteIdle = true;
        readonly List<int> _cribSiteSources = new List<int>();
        readonly FlowField[] _cribItemFields = new FlowField[2];
        readonly bool[] _cribItemIdle = { true, true };
        readonly List<int>[] _cribItemSources = { new List<int>(), new List<int>() };
        // Berços em obra pedindo folha sem nenhuma guardada ou solta (a colheita as traz, PlantDemand) e algum pedindo terra
        // fofa (a que sai da escavação ou da pilha de fora, como os canteiros). Decisão do desenvolvedor em 2026-12-11.
        int _cribLeafDemand;
        bool _cribSoilWanted;

        /// <summary>Berços do berçário, prontos ou em obra.</summary>
        public IReadOnlyList<Crib> Cribs => _cribs;

        /// <summary>Berços prontos.</summary>
        public int BuiltCribs
        {
            get
            {
                int n = 0;
                foreach (Crib c in _cribs)
                    n += c.Built ? 1 : 0;
                return n;
            }
        }

        /// <summary>Berços terminados desde o começo do mapa (não vai para o save).</summary>
        public int CribsBuilt { get; private set; }

        /// <summary>O berçário tem área para cria, mas nenhum berço pronto: a rainha espera o primeiro berço.</summary>
        public bool NurseryNeedsCrib => NurseryAreaSlots > 0 && BuiltCribs == 0;

        // ---------------------------------------------------------------- lugares

        /// <summary>Relê os berços quando a pintura ou o terreno mudam, como <see cref="CollectBeds"/>.</summary>
        void CollectCribs()
        {
            if (_grid.MarkVersion == _cribMarks && _grid.StructureVersion == _cribStructure)
                return;
            _cribMarks = _grid.MarkVersion;
            _cribStructure = _grid.StructureVersion;

            int cap = CollectRoomFronts(NurseryRoomKind) / CellsPerCrib;
            int built = BuiltCribs, unbuiltKept = 0;
            for (int i = _cribs.Count - 1; i >= 0; i--)
            {
                Crib c = _cribs[i];
                bool keep = c.Built
                    ? StructureStands(c.Mouth, FurnaceSide.Room)
                    : IsStructureSpot(c.Mouth, FurnaceSide.Room, NurseryRoomKind, ignoreTaken: true);
                if (keep && !c.Built && built + ++unbuiltKept > cap)
                    keep = false;
                if (!keep)
                    RemoveCrib(i);
            }
            RebuildCribCells();

            CutRoomSites(NurseryRoomKind, _cribs.Count, cap, AddCribSite);
            _furnaceFronts.Clear();
        }

        void AddCribSite(Vector2Int mouth)
        {
            var c = new Crib { MouthX = mouth.x, MouthY = mouth.y };
            if (PrebuiltWorkshops)
            {
                c.Leaf = Crib.LeafCost;
                c.Soil = Crib.SoilCost;
                CribsBuilt++;
            }
            _cribs.Add(c);
            AddCribCells(c);
            _cribDirty = true;
            ClearStructureCells(mouth);
        }

        void AddCribCells(Crib c)
        {
            _cribAt[_grid.ToIndex(c.MouthX, c.MouthY)] = c;
            for (int k = 0; k < 6; k++)
            {
                Vector2Int cell = c.Cell(k);
                if (_grid.InBounds(cell.x, cell.y))
                    _cribCells.Add(_grid.ToIndex(cell.x, cell.y));
            }
        }

        void RebuildCribCells()
        {
            _cribAt.Clear();
            _cribCells.Clear();
            foreach (Crib c in _cribs)
                AddCribCells(c);
        }

        /// <summary>
        /// Tira o berço; a obra entregue volta ao chão. A cria que estava nele continua no ponto (o berço some, ela fica até
        /// a cuidadora a levar a outro berço ou nascer).
        /// </summary>
        void RemoveCrib(int index)
        {
            Crib c = _cribs[index];
            _cribs.RemoveAt(index);
            Vector2Int at = c.Access;
            if (!_grid.InBounds(at.x, at.y))
                at = c.Mouth;
            if (PrebuiltWorkshops)
                c.Leaf = c.Soil = 0; // a obra veio pronta: não devolve material
            for (int i = 0; i < c.Leaf; i++)
                DropItemNear(at.x, at.y, StoredItems.Of(CellMaterial.PlantLeaf), 128);
            for (int i = 0; i < c.Soil; i++)
                DropItemNear(at.x, at.y, StoredItems.Of(CellMaterial.Spoil), 128);
            _cribDirty = true;
        }

        // ---------------------------------------------------------------- pontos da cria

        /// <summary>
        /// Monta os pontos da cria (<see cref="NurserySpots"/>): primeiro os dos berços prontos (2 por berço), depois os do chão
        /// do berçário (<see cref="PickNurserySpots"/>), que só servem à cria que já estava no chão (saves de antes do berço):
        /// o ovo novo e a cria mudada de ponto vão só para os berços (<see cref="CribSpotCount"/>).
        /// </summary>
        void ComposeNurserySpots()
        {
            _nurserySpots.Clear();
            int built = 0;
            foreach (Crib c in _cribs)
            {
                if (!c.Built)
                    continue;
                built++;
                for (int k = 0; k < Crib.Capacity; k++)
                    _nurserySpots.Add(c.Spot(k));
            }
            _cribSpots = _nurserySpots.Count;
            _cribsComposed = built;
            foreach (Vector2Int spot in _nurseryFloorSpots)
                if (!InBuiltCrib(spot))
                    _nurserySpots.Add(spot);
            _nurseryDirty = true;
        }

        bool InBuiltCrib(Vector2Int cell)
        {
            if (!_grid.InBounds(cell.x, cell.y) || !_cribCells.Contains(_grid.ToIndex(cell.x, cell.y)))
                return false;
            foreach (Crib c in _cribs)
                if (c.Built && Mathf.Abs(cell.x - c.MouthX) <= 1 && (cell.y == c.MouthY || cell.y == c.MouthY - 1))
                    return true;
            return false;
        }

        int _cribSpots;


        /// <summary>Pontos de berço no começo de <see cref="NurserySpots"/>; os demais são do chão (cria de saves antigos).</summary>
        public int CribSpotCount => _cribSpots;

        /// <summary>Pontos que recebem ovo e cria mudada de ponto: os dos berços; sem berço, todos (só a cria antiga usa).</summary>
        int NurseryTargetSpots => _cribSpots > 0 ? _cribSpots : _nurserySpots.Count;

        // ---------------------------------------------------------------- campos

        bool CribStale => _cribDirty;

        /// <summary>Campos dos berços (etapa dos depósitos): até a frente dos em obra e até as folhas e terras que a obra pede.</summary>
        void BuildCribFields()
        {
            CollectCribs();
            _cribDirty = false;
            if (BuiltCribs != _cribsComposed)
                ComposeNurserySpots();
            _cribSiteSources.Clear();
            var wanted = new bool[2];
            foreach (Crib c in _cribs)
            {
                if (c.Built)
                    continue;
                Vector2Int at = c.Access;
                if (!_grid.InBounds(at.x, at.y) || !_walkability.IsWalkable(at.x, at.y))
                    continue;
                _cribSiteSources.Add(_grid.ToIndex(at.x, at.y));
                wanted[0] |= c.Need == CribNeed.Leaf;
                wanted[1] |= c.Need == CribNeed.Soil;
            }
            if (_cribSiteSources.Count == 0)
            {
                if (!_cribSiteIdle)
                {
                    _cribSiteField.Invalidate();
                    _cribSiteIdle = true;
                }
            }
            else
            {
                _cribSiteIdle = false;
                _cribSiteField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_cribSiteField, _cribSiteSources);
            }
            for (int k = 0; k < 2; k++)
                _cribItemSources[k].Clear();
            if (!_cribSiteIdle && (wanted[0] || wanted[1]))
                CollectCribItems(wanted);
            for (int k = 0; k < 2; k++)
            {
                List<int> sources = _cribItemSources[k];
                if (!wanted[k] || _cribSiteIdle || sources.Count == 0)
                {
                    if (!_cribItemIdle[k])
                    {
                        _cribItemFields[k].Invalidate();
                        _cribItemIdle[k] = true;
                    }
                    continue;
                }
                _cribItemIdle[k] = false;
                _cribItemFields[k] ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_cribItemFields[k], sources);
                sources.Clear();
            }
            _cribLeafDemand = 0;
            _cribSoilWanted = false;
            if (_cribSiteIdle)
                return;
            foreach (Crib c in _cribs)
            {
                _cribLeafDemand += c.Need == CribNeed.Leaf && _cribItemIdle[0] ? 1 : 0;
                _cribSoilWanted |= c.Need == CribNeed.Soil;
            }
        }

        /// <summary>Folhas e terras fofas guardadas ou soltas para a obra (de qualquer lugar, como a obra da cama; fora dos cochos).</summary>
        void CollectCribItems(bool[] wanted)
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
                    int k = CribItemIndex(item);
                    if (k >= 0 && wanted[k] && TakesFarmItem(item, x, y))
                        _cribItemSources[k].Add(_grid.ToIndex(x, y));
                }
            }
        }

        /// <summary>Campo do item da obra (0 folha: qualquer pedaço de planta; 1 terra fofa); -1 = não serve ao berço.</summary>
        static int CribItemIndex(byte item)
        {
            if (item == StoredItems.None || item == StoredItems.Water)
                return -1;
            CellMaterial m = StoredItems.MaterialOf(item);
            return CellMaterials.IsPlant(m) ? 0 : m == CellMaterial.Spoil ? 1 : -1;
        }

        /// <summary>Campo até o item da obra (folha ou terra fofa); null sem ele.</summary>
        FlowField CribItemField(byte item)
        {
            int k = CribItemIndex(item);
            return k < 0 || _cribItemIdle[k] ? null : _cribItemFields[k];
        }

        /// <summary>Item que o berço em obra pede (None = pronto).</summary>
        static byte CribItemOf(CribNeed need)
        {
            switch (need)
            {
                case CribNeed.Leaf: return StoredItems.Of(CellMaterial.PlantLeaf);
                case CribNeed.Soil: return StoredItems.Of(CellMaterial.Spoil);
                default: return StoredItems.None;
            }
        }

        // ---------------------------------------------------------------- contas do passo

        void ResetCribCounts()
        {
            foreach (Crib c in _cribs)
                c.Claimant = null;
        }

        /// <summary>Quem busca ou leva item da obra para um berço o reserva (a boca do berço no alvo da formiga).</summary>
        void CountCrib(Ant ant)
        {
            // Terra da pilha de fora para o berço também reserva (a boca no alvo, como as outras).
            bool fromPile = ant.CribJob && (ant.State == AntState.FetchingSoil || ant.State == AntState.GatheringSoil);
            if (!fromPile && ant.State != AntState.TendingCrib && !(ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.NurseryCrib))
                return;
            if (!_grid.InBounds(ant.TargetX, ant.TargetY) || !_cribAt.TryGetValue(_grid.ToIndex(ant.TargetX, ant.TargetY), out Crib c))
                return;
            if (c.Claimant == null)
                c.Claimant = ant;
        }

        // ---------------------------------------------------------------- obra dos berços

        /// <summary>
        /// A comum e a cuidadora constroem os berços (documento 53, regras iguais às das camas): pega o pedido de um berço em obra
        /// sem dona, o mais adiantado e, no empate, o mais perto. Vários berços sobem ao mesmo tempo, cada um com um item por
        /// vez (decisão do desenvolvedor em 2026-12-12, como os fornos). Folha e terra fofa vêm guardadas ou soltas; sem
        /// depósito de construção, a terra pode vir da pilha de fora. Só com a seção Obra dos berços liberada (REQ-231).
        /// </summary>
        bool TryStartCribWork(Ant ant)
        {
            if (_cribs.Count == 0 || _cribSiteIdle || Recalled || _cribSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable ||
                !SectionAllows(WorkSection.Cribs, ant))
                return false;
            bool pileOpen = CribPileOpen && _soilPileField.Get(ant.X, ant.Y) != FlowField.Unreachable;
            Crib best = null;
            bool bestFromPile = false;
            int bestScore = int.MaxValue;
            foreach (Crib c in _cribs)
            {
                if (c.Built || c.Claimant != null)
                    continue;
                FlowField items = CribItemField(CribItemOf(c.Need));
                bool stored = items != null && items.Get(ant.X, ant.Y) != FlowField.Unreachable;
                if (!stored && !(c.Need == CribNeed.Soil && pileOpen))
                    continue;
                int score = CribScore(c, ant);
                if (score < bestScore)
                {
                    best = c;
                    bestFromPile = !stored;
                    bestScore = score;
                }
            }
            if (best == null)
                return false;
            if (bestFromPile)
                return TryStartCribPileFetch(ant, best);
            byte item = CribItemOf(best.Need);
            ReleaseDumpSide(ant);
            best.Claimant = ant;
            ant.TargetX = best.MouthX;
            ant.TargetY = best.MouthY;
            ant.StoreTarget = StorageKind.None;
            ant.FarmItem = item;
            ant.Interacting = false;
            ant.State = AntState.TakingStored;
            ant.StoreUse = StoreUse.NurseryCrib;
            UpdateTaking(ant);
            return true;
        }

        /// <summary>Ordem da obra: primeiro o berço mais adiantado (para terminar logo), depois o mais perto da formiga.</summary>
        static int CribScore(Crib c, Ant ant) =>
            -(c.Leaf + c.Soil) * 100000 + Mathf.Max(Mathf.Abs(c.MouthX - ant.X), Mathf.Abs(c.MouthY - ant.Y));

        /// <summary>
        /// O berço sem dona que aceita o item na mão (<paramref name="need"/>), na ordem de <see cref="CribScore"/>; o já reservado
        /// pela própria formiga também serve. null = nenhum.
        /// </summary>
        Crib CribWanting(Ant ant, CribNeed need)
        {
            Crib best = null;
            int bestScore = int.MaxValue;
            foreach (Crib c in _cribs)
            {
                if (c.Need != need || c.Claimant != null && c.Claimant != ant)
                    continue;
                int score = CribScore(c, ant);
                if (score < bestScore)
                {
                    best = c;
                    bestScore = score;
                }
            }
            return best;
        }

        /// <summary>Algum berço em obra pede item que existe e ninguém o leva: a cuidadora emprestada volta ao papel e a seção pede gente.</summary>
        bool CribWorkWaiting => CribWorkCount > 0;

        /// <summary>Berços em obra sem dona cujo item existe (guardado, solto ou, para a terra, na pilha de fora): a demanda da seção.</summary>
        int CribWorkCount
        {
            get
            {
                if (_cribSiteIdle)
                    return 0;
                int n = 0;
                foreach (Crib c in _cribs)
                    if (!c.Built && c.Claimant == null &&
                        (CribItemField(CribItemOf(c.Need)) != null || c.Need == CribNeed.Soil && CribPileOpen))
                        n++;
                return n;
            }
        }

        /// <summary>Sem depósito de construção, a terra fofa do berço pode vir da pilha de fora (ainda com bloco livre).</summary>
        bool CribPileOpen => !BlockDepot && _builtSoilPileVersion >= 0 && PileHasRoom;

        /// <summary>
        /// Terra fofa sem guardada nem solta: a comum ou a cuidadora busca um bloco na pilha de fora para o berço da vez, como a
        /// terra dos canteiros (<see cref="TryStartSoilFetch"/>). Com depósito de construção, a terra sai dele.
        /// </summary>
        bool TryStartCribPileFetch(Ant ant, Crib c)
        {
            if (!CribPileOpen || _soilPileField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ReleaseDumpSide(ant);
            c.Claimant = ant;
            ant.TargetX = c.MouthX;
            ant.TargetY = c.MouthY;
            ant.DewJob = false;
            ant.WasteDirtJob = false;
            ant.StoreTarget = StorageKind.None;
            ant.CribJob = true;
            ant.State = AntState.FetchingSoil;
            _pileFetchers++;
            UpdateFetchingSoil(ant);
            return true;
        }

        /// <summary>
        /// Saindo para entregar terra cavada (ou com o bloco da pilha de fora): se um berço pede terra fofa e ninguém a leva
        /// (ou é o que a formiga já reservou), a terra vai para ele, antes dos canteiros. Só a terra que vira terra fofa serve
        /// (areia e restos não).
        /// </summary>
        bool TryStartCribSoil(Ant ant, bool fromPile = false)
        {
            if (!_cribSoilWanted || ant.Carried == CellMaterial.TermiteRemains || ant.Carried == CellMaterial.Refuse ||
                CellMaterials.ToDumped(ant.Carried) != CellMaterial.Spoil || _cribSiteIdle ||
                _cribSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable || !SectionAllows(WorkSection.Cribs, ant))
                return false;
            Crib c = null;
            // Da pilha: primeiro o berço reservado na saída.
            if (fromPile && _grid.InBounds(ant.TargetX, ant.TargetY) && _cribAt.TryGetValue(_grid.ToIndex(ant.TargetX, ant.TargetY), out Crib own) &&
                own.Need == CribNeed.Soil && (own.Claimant == null || own.Claimant == ant))
                c = own;
            c ??= CribWanting(ant, CribNeed.Soil);
            if (c == null)
                return false;
            ReleaseDumpSide(ant);
            StartCribDelivery(ant, c, StoredItems.Of(CellMaterial.Spoil));
            return true;
        }

        /// <summary>
        /// Planta colhida (não a que saiu do depósito) com berço pedindo folha sem nenhuma guardada: ela vai para o berço sem
        /// dona, antes dos canteiros. A colheita é chamada por essas folhas (<see cref="PlantDemand"/>).
        /// </summary>
        bool TryStartCribLeaf(Ant ant)
        {
            if (_cribLeafDemand == 0 || ant.FromStore || !CellMaterials.IsPlant(ant.Carried) || _cribSiteIdle ||
                _cribSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable || !SectionAllows(WorkSection.Cribs, ant))
                return false;
            Crib c = CribWanting(ant, CribNeed.Leaf);
            if (c == null)
                return false;
            StartCribDelivery(ant, c, StoredItems.Of(CellMaterial.PlantLeaf));
            return true;
        }

        /// <summary>Com o item da obra já na mão: reserva o berço e vai até ele (<see cref="UpdateTendingCrib"/>).</summary>
        void StartCribDelivery(Ant ant, Crib c, byte item)
        {
            c.Claimant = ant;
            ant.TargetX = c.MouthX;
            ant.TargetY = c.MouthY;
            ant.StoreTarget = StorageKind.None;
            ant.StoreUse = StoreUse.None;
            ant.FarmItem = item;
            ant.Interacting = false;
            ant.ReturningSoil = false;
            ant.State = AntState.TendingCrib;
        }


        /// <summary>Pega a folha ou a terra fofa do pedido (<see cref="TryPickStored"/>): guardada ou solta, fora dos cochos.</summary>
        bool TryPickCribItem(Ant ant, int x, int y, byte item)
        {
            int k = CribItemIndex(item);
            if (k < 0 || k != CribItemIndex(ant.FarmItem) || !TakesFarmItem(item, x, y))
                return false;
            byte shade = _grid.GetStoredShade(x, y);
            _grid.SetStored(x, y, StoredItems.None);
            Emit(SfxId.Dig, x, y);
            if (x != ant.X)
                ant.FacingX = x > ant.X ? 1 : -1;
            ant.Cooldown = _settings.DropSeconds;
            ant.StoreUse = StoreUse.None;
            ant.FarmItem = item;
            ant.PickUp(StoredItems.MaterialOf(item), shade, _grid.ToIndex(x, y));
            ant.ReturningSoil = false;
            ant.State = AntState.TendingCrib;
            return true;
        }

        /// <summary>
        /// Leva o item ao berço reservado e o põe na boca. O berço que já não o quer troca por outro sem dona que queira; sem
        /// nenhum, o item segue o caminho de sempre (depósito ou despejo).
        /// </summary>
        void UpdateTendingCrib(Ant ant)
        {
            _cribAt.TryGetValue(_grid.InBounds(ant.TargetX, ant.TargetY) ? _grid.ToIndex(ant.TargetX, ant.TargetY) : -1, out Crib c);
            bool valid = c != null && !c.Built && (c.Claimant == null || c.Claimant == ant) &&
                         CribItemIndex(CribItemOf(c.Need)) == CribItemIndex(ant.FarmItem);
            if (!valid)
            {
                c = CribWanting(ant, CribItemIndex(ant.FarmItem) == 0 ? CribNeed.Leaf : CribNeed.Soil);
                if (c == null)
                {

                    PutBackCribItem(ant);
                    return;
                }
                ant.TargetX = c.MouthX;
                ant.TargetY = c.MouthY;
            }
            c.Claimant = ant;
            if (NearCell(ant, c.Mouth))
            {
                if (c.MouthX != ant.X)
                    ant.FacingX = c.MouthX > ant.X ? 1 : -1;
                ant.Cooldown = _settings.DropSeconds;
                PutIntoCrib(c, ant);
                return;
            }
            if (_cribSiteIdle || _cribSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                PutBackCribItem(ant);
                return;
            }
            WalkToCell(ant, c.Access, _cribSiteField);
        }

        void PutIntoCrib(Crib c, Ant ant)
        {
            switch (c.Need)
            {
                case CribNeed.Leaf: c.Leaf++; break;
                case CribNeed.Soil: c.Soil++; break;
            }
            CellMaterial carried = ant.Carried;
            ant.DropTop();
            ant.FarmItem = StoredItems.None;
            c.Claimant = null;
            _cribDirty = true;
            Emit(SfxId.Build, c.MouthX, c.MouthY);
            EmitFx(FxId.Build, c.MouthX, c.MouthY, carried == CellMaterial.Empty ? CellMaterial.PlantLeaf : carried);
            if (c.Built)
                CribsBuilt++; // os pontos da cria são refeitos na próxima rodada dos campos (BuildCribFields)
            // Sobrou algo na mão (carregadora com carga cheia): segue o caminho de sempre.
            if (ant.CarriedCount > 0)
                StartDelivery(ant);
            else
                ant.State = AntState.Idle;
        }

        /// <summary>Nenhum berço quer o item: ele segue o caminho de sempre.</summary>
        void PutBackCribItem(Ant ant)
        {
            ant.FarmItem = StoredItems.None;
            ant.Interacting = false;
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

        /// <summary>Berço no save (versão 58): a boca e a obra entregue.</summary>
        public struct CribRecord
        {
            public int X, Y;
            public byte Leaf, Soil;

            /// <summary>Berço pronto na boca (testes).</summary>
            public static CribRecord Built(int x, int y) => new CribRecord { X = x, Y = y, Leaf = Crib.LeafCost, Soil = Crib.SoilCost };
        }

        public void ExportCribs(List<CribRecord> records)
        {
            records.Clear();
            foreach (Crib c in _cribs)
                records.Add(new CribRecord { X = c.MouthX, Y = c.MouthY, Leaf = (byte)c.Leaf, Soil = (byte)c.Soil });
        }

        /// <summary>
        /// Berços do save. Os lugares são relidos no passo seguinte: o pronto fica enquanto as células forem vão. Chame antes de
        /// <see cref="RestoreBrood"/>: a cria volta aos pontos dos berços, na ordem da lista.
        /// </summary>
        public void RestoreCribs(IReadOnlyList<CribRecord> records)
        {
            _cribs.Clear();
            if (records != null)
                foreach (CribRecord r in records)
                    if (_grid.InBounds(r.X, r.Y))
                        _cribs.Add(new Crib
                        {
                            MouthX = r.X, MouthY = r.Y, Leaf = Mathf.Min(r.Leaf, Crib.LeafCost), Soil = Mathf.Min(r.Soil, Crib.SoilCost),
                        });
            RebuildCribCells();
            _cribMarks = _cribStructure = -1;
            _cribDirty = true;
            ComposeNurserySpots();
        }
    }
}
