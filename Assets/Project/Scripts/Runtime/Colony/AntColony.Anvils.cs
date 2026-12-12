using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>O que a bigorna pede agora (um item ou trabalho por vez).</summary>
    public enum AnvilNeed : byte
    {
        None,
        /// <summary>Obra: pedra (item de rocha).</summary>
        Stone,
        /// <summary>Obra: minério de qualquer metal (o "mineral" do pedido; define o nível da bigorna).</summary>
        Ore,
        /// <summary>Obra: água.</summary>
        Water,
        /// <summary>Carga: barra (as duas do mesmo metal) ou, na conversão em areia, 1 pedra.</summary>
        Bar,
        /// <summary>Carregada: espera a ferreira forjar ao lado dela.</summary>
        Forge,
        /// <summary>Equipamento pronto na boca: alguém precisa levá-lo ao armazém.</summary>
        Item,
    }

    /// <summary>
    /// Bigorna da forja (REQ-114, etapa 4 do documento 51): 3 × 2 células sólidas embutidas no piso ou numa parede da forja,
    /// como o forno (<see cref="WorkshopSite"/>). O minério da obra define o nível: cobre no tempo base, ferro ×0,85 e ouro
    /// ×0,7. As células continuam com o material delas; a bigorna é um dado da colônia por cima delas.
    /// </summary>
    public sealed class Anvil
    {
        /// <summary>Itens da obra (suposição do documento 51): 3 pedras, 1 minério e 1 água.</summary>
        public const int StoneCost = 3, WaterCost = 1;
        /// <summary>Barras por equipamento.</summary>
        public const int BarsPerItem = 2;

        static readonly float[] TierTime = { 1f, 0.85f, 0.7f };

        public int MouthX { get; internal set; }
        public int MouthY { get; internal set; }
        public FurnaceSide Side { get; internal set; }
        /// <summary>Itens da obra já entregues.</summary>
        public int Stone { get; internal set; }
        public int Water { get; internal set; }
        /// <summary>Minério da obra (<see cref="CellMaterial.Empty"/> = ainda não entregue): o metal é o nível da bigorna.</summary>
        public CellMaterial Metal { get; internal set; }
        /// <summary>
        /// Carga na boca, toda de <see cref="BarMetal"/>: barras (com <see cref="Making"/>, a segunda já foi gasta) ou 1 pedra
        /// (<see cref="CellMaterial.Rock"/>) da conversão em areia.
        /// </summary>
        public int Bars { get; internal set; }
        public CellMaterial BarMetal { get; internal set; }
        /// <summary>Equipamento em forja (<see cref="EquipKind.None"/> = parada): escolhido quando a ferreira começa.</summary>
        public EquipKind Making { get; internal set; }
        /// <summary>A ferreira está quebrando a pedra da carga em areia (pedido do desenvolvedor em 2026-12-07).</summary>
        public bool Crushing { get; internal set; }
        /// <summary>Produto pronto na boca: equipamento ou areia (<see cref="CellMaterial.Empty"/> = nenhum).</summary>
        public CellMaterial Item { get; internal set; }
        /// <summary>Quantos de <see cref="Item"/> ainda estão na boca: 1 equipamento ou as areias da conversão; um por viagem.</summary>
        public int ItemCount { get; internal set; }
        /// <summary>Segundos da forja em curso (não vai para o save: a forja recomeça do zero).</summary>
        public float Timer { get; internal set; }
        /// <summary>Formiga que está buscando ou levando algo para esta bigorna, ou indo tirar o equipamento (não vai para o save).</summary>
        internal Ant Claimant;
        /// <summary>Ferreira que forja nesta bigorna neste passo (não vai para o save).</summary>
        internal Ant Smith;

        public bool Built => Stone >= StoneCost && Metal != CellMaterial.Empty && Water >= WaterCost;

        /// <summary>Nível da bigorna: 0 cobre, 1 ferro, 2 ouro (-1 = em obra sem o minério).</summary>
        public int Tier => Equipment.TierOf(Metal);

        /// <summary>Fator do tempo de forja pelo metal da bigorna (decisão do desenvolvedor em 2026-12-05).</summary>
        public float TimeFactor => Tier >= 0 ? TierTime[Tier] : 1f;

        /// <summary>Carregada com pedra (a conversão em areia), não com barras.</summary>
        public bool HoldsStone => BarMetal == CellMaterial.Rock && Bars > 0;

        /// <summary>Carga que a forja pede: 1 pedra na conversão em areia, 2 barras no equipamento.</summary>
        public int LoadSize => HoldsStone ? 1 : BarsPerItem;

        /// <summary>A ferreira está martelando (a segunda barra já foi gasta, ou a pedra está sendo quebrada).</summary>
        public bool Hot => Making != EquipKind.None || Crushing;

        /// <summary>A forja anda agora: a ferreira dela está ao lado, batendo (a faísca do desenho).</summary>
        public bool Hammering => Hot && Smith != null && Smith.State == AntState.Forging && Smith.Interacting;

        public AnvilNeed Need
        {
            get
            {
                if (!Built)
                    return Stone < StoneCost ? AnvilNeed.Stone : Metal == CellMaterial.Empty ? AnvilNeed.Ore : AnvilNeed.Water;
                if (Item != CellMaterial.Empty)
                    return AnvilNeed.Item;
                if (Hot || Bars >= LoadSize)
                    return AnvilNeed.Forge;
                return AnvilNeed.Bar;
            }
        }

        public Vector2Int Normal => WorkshopSite.Normal(Side);
        public Vector2Int Mouth => new Vector2Int(MouthX, MouthY);

        /// <summary>Célula do vão em frente à boca, de onde a formiga trabalha.</summary>
        public Vector2Int Access => Mouth + Normal;

        /// <summary>Célula <paramref name="k"/> (0 a 5) da bigorna: 0-2 a frente, 3-5 a de trás.</summary>
        public Vector2Int Cell(int k) => WorkshopSite.Cell(Mouth, Side, k);

        /// <summary>Registro do save (versão 36).</summary>
        public AntColony.AnvilRecord ToRecord() => new AntColony.AnvilRecord
        {
            X = MouthX, Y = MouthY, Side = (byte)Side, Stone = (byte)Stone, Water = (byte)Water, Metal = (byte)Metal,
            Bars = (byte)Bars, BarMetal = (byte)BarMetal, Making = (byte)Making, Item = (byte)Item,
            ItemCount = (byte)ItemCount, Crushing = Crushing,
        };
    }

    /// <summary>
    /// Bigornas da forja (REQ-114, etapa 4 do documento 51). Os lugares seguem os dos fornos (<c>AntColony.Furnaces.cs</c>):
    /// trechos de 3 células sólidas da borda da forja com mais 3 atrás, 1 a cada <see cref="CellsPerAnvil"/> células de vão. As
    /// formigas da obra levam 3 pedras, 1 minério e 1 água; pronta, a bigorna recebe 2 barras do mesmo metal e só forja com a
    /// ferreira ao lado (<see cref="AntState.Forging"/>), em <see cref="ForgeSeconds"/> × o nível. O equipamento fica na boca até
    /// ir ao armazém. Sem ferreira, ninguém carrega nem forja. Guia: <c>Colony/WorkshopGuide.md</c>.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Células de vão da forja por bigorna (suposição do documento 51, igual a <see cref="CellsPerFurnace"/>).</summary>
        public const int CellsPerAnvil = 12;
        // Campos dos itens: 0 pedra, 1 minério, 2 água, 3-5 barra de cobre, ferro e ouro.
        const int AnvilItemKinds = 3 + Equipment.Tiers;

        readonly List<Anvil> _anvils = new List<Anvil>();
        readonly Dictionary<int, Anvil> _anvilAt = new Dictionary<int, Anvil>();
        readonly HashSet<int> _anvilCells = new HashSet<int>();
        int _anvilMarks = -1, _anvilStructure = -1;
        bool _anvilDirty = true;
        FlowField _anvilSiteField;
        bool _anvilSiteIdle = true;
        readonly FlowField[] _anvilItemFields = new FlowField[AnvilItemKinds];
        readonly bool[] _anvilItemIdle = { true, true, true, true, true, true };
        readonly List<int>[] _anvilItemSources =
            { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        readonly List<int> _anvilSiteSources = new List<int>();
        // Barras guardadas ou soltas de cada metal na última leitura dos campos (a primeira barra só sai de um metal com 2).
        readonly int[] _anvilBarStock = new int[Equipment.Tiers];

        /// <summary>Bigornas e lugares de bigorna (prontas ou em obra).</summary>
        public IReadOnlyList<Anvil> Anvils => _anvils;

        /// <summary>Parte feita da forja em curso (0 a 1), para a barra de progresso; 0 se a bigorna não está forjando.</summary>
        public float ForgeProgress(Anvil a) =>
            a.Hot ? Mathf.Clamp01(a.Timer / Mathf.Max(0.01f, ForgeSeconds * Effects.ForgeTime * a.TimeFactor * WorkshopTimeScale)) : 0f;

        /// <summary>Bigornas prontas.</summary>
        public int BuiltAnvils
        {
            get
            {
                int n = 0;
                foreach (Anvil a in _anvils)
                    n += a.Built ? 1 : 0;
                return n;
            }
        }

        /// <summary>Bigornas terminadas desde o começo do mapa (não vai para o save).</summary>
        public int AnvilsBuilt { get; private set; }

        /// <summary>Bigorna ou lugar de bigorna que ocupa a célula (null = nenhuma).</summary>
        public Anvil AnvilAt(int x, int y)
        {
            if (!_grid.InBounds(x, y) || !_anvilCells.Contains(_grid.ToIndex(x, y)))
                return null;
            foreach (Anvil a in _anvils)
                for (int k = 0; k < 6; k++)
                    if (a.Cell(k) == new Vector2Int(x, y))
                        return a;
            return null;
        }

        // ---------------------------------------------------------------- lugares

        /// <summary>
        /// Relê os lugares quando a pintura ou o terreno mudam, como <see cref="CollectFurnaces"/>: bigorna pronta é fixa e só
        /// sai se uma das 6 células deixar de ser sólida; lugar em obra sai quando deixa de valer ou passa do limite.
        /// </summary>
        void CollectAnvils()
        {
            if (_grid.MarkVersion == _anvilMarks && _grid.StructureVersion == _anvilStructure)
                return;
            _anvilMarks = _grid.MarkVersion;
            _anvilStructure = _grid.StructureVersion;

            int cap = CollectRoomFronts(StorageKind.Forge) / CellsPerAnvil;
            int built = BuiltAnvils, unbuiltKept = 0;
            for (int i = _anvils.Count - 1; i >= 0; i--)
            {
                Anvil a = _anvils[i];
                bool keep = a.Built ? StructureStands(a.Mouth, a.Side) : IsStructureSpot(a.Mouth, a.Side, StorageKind.Forge, ignoreTaken: true);
                if (keep && !a.Built && built + ++unbuiltKept > cap)
                    keep = false;
                if (!keep)
                    RemoveAnvil(i);
            }
            RebuildAnvilCells();

            CutRoomSites(StorageKind.Forge, _anvils.Count, cap, AddAnvilSite);
            _furnaceFronts.Clear();
        }

        void AddAnvilSite(Vector2Int mouth)
        {
            var a = new Anvil { MouthX = mouth.x, MouthY = mouth.y, Side = FurnaceSide.Room };
            if (PrebuiltWorkshops)
            {
                a.Stone = Anvil.StoneCost;
                a.Water = Anvil.WaterCost;
                a.Metal = CellMaterial.GoldOre; // nível mais alto da bigorna
                AnvilsBuilt++;
            }
            _anvils.Add(a);
            _anvilAt[_grid.ToIndex(mouth.x, mouth.y)] = a;
            for (int k = 0; k < 6; k++)
            {
                Vector2Int c = a.Cell(k);
                if (_grid.InBounds(c.x, c.y))
                    _anvilCells.Add(_grid.ToIndex(c.x, c.y));
            }
            _anvilDirty = true;
            ClearStructureCells(mouth);
        }

        void RebuildAnvilCells()
        {
            _anvilAt.Clear();
            _anvilCells.Clear();
            foreach (Anvil a in _anvils)
            {
                _anvilAt[_grid.ToIndex(a.MouthX, a.MouthY)] = a;
                for (int k = 0; k < 6; k++)
                {
                    Vector2Int c = a.Cell(k);
                    if (_grid.InBounds(c.x, c.y))
                        _anvilCells.Add(_grid.ToIndex(c.x, c.y));
                }
            }
        }

        /// <summary>Tira a bigorna da lista e devolve como item no chão o que ela tinha (obra, barras e equipamento).</summary>
        void RemoveAnvil(int index)
        {
            Anvil a = _anvils[index];
            _anvils.RemoveAt(index);
            Vector2Int at = a.Access;
            if (!_grid.InBounds(at.x, at.y))
                at = a.Mouth;
            if (PrebuiltWorkshops)
            {
                a.Stone = a.Water = 0; // a obra veio pronta: não devolve material
                a.Metal = CellMaterial.Empty;
            }
            for (int i = 0; i < a.Stone; i++)
                DropItemNear(at.x, at.y, StoredItems.Of(CellMaterial.Rock), 128);
            for (int i = 0; i < a.Water; i++)
                DropItemNear(at.x, at.y, StoredItems.Water, 128);
            if (a.Metal != CellMaterial.Empty)
                DropItemNear(at.x, at.y, StoredItems.Of(a.Metal), 128);
            for (int i = 0; i < a.Bars; i++)
                DropItemNear(at.x, at.y, StoredItems.Of(a.BarMetal), 128);
            if (a.Item != CellMaterial.Empty)
                for (int i = 0; i < a.ItemCount; i++)
                    DropItemNear(at.x, at.y, StoredItems.Of(a.Item), 128);
            _anvilDirty = true;
        }

        // ---------------------------------------------------------------- forja

        /// <summary>
        /// A bigorna em forja só avança com a ferreira dela ao lado (<see cref="AntState.Forging"/>, como a ordenha): depois de
        /// <see cref="ForgeSeconds"/> × <c>Effects.ForgeTime</c> × o nível × o ritmo da sala, a barra vira o equipamento na boca.
        /// </summary>
        void TickAnvils(float deltaTime)
        {
            foreach (Anvil a in _anvils)
            {
                Ant smith = a.Smith;
                if (!a.Hot || smith == null || smith.State != AntState.Forging || !smith.Interacting)
                    continue;
                Vector2Int at = a.Access;
                a.Timer += deltaTime * (_grid.InBounds(at.x, at.y) ? RoomRate(at.x, at.y) : 1f); // REQ-110: sala incompleta, no corte
                if (a.Timer < ForgeSeconds * Effects.ForgeTime * a.TimeFactor * WorkshopTimeScale)
                    continue;
                if (a.Crushing)
                {
                    // Conversão da forja (pedido do desenvolvedor em 2026-12-07): 1 pedra vira 5 areias na boca.
                    a.Item = CellMaterial.Sand;
                    a.ItemCount = WorkshopProduction.ConversionYield * YieldScale; // REQ-185: o Fácil rende o dobro
                    a.Crushing = false;
                    SandCrushed++;
                }
                else
                {
                    a.Item = Equipment.ItemOf(a.Making, Mathf.Max(0, Equipment.TierOf(a.BarMetal)));
                    a.ItemCount = YieldScale; // REQ-185: no Fácil, as 2 barras rendem 2 equipamentos
                    a.Making = EquipKind.None;
                    ItemsForged++;
                }
                a.Bars = 0;
                a.BarMetal = CellMaterial.Empty;
                a.Timer = 0f;
                _anvilDirty = true;
                Emit(SfxId.Build, a.MouthX, a.MouthY);
                smith.Interacting = false;
                smith.State = AntState.Idle;
            }
        }

        /// <summary>Equipamentos do tipo na boca das bigornas ou em forja (já contam como feitos para o que falta).</summary>
        int AnvilEquip(EquipKind kind)
        {
            int n = 0;
            foreach (Anvil a in _anvils)
                if (Equipment.KindOf(a.Item) == kind)
                    n += Mathf.Max(1, a.ItemCount);
                else if (a.Making == kind)
                    n += YieldScale;
            return n;
        }

        // ---------------------------------------------------------------- campos

        bool AnvilStale => _anvilDirty;

        /// <summary>Campos das bigornas (etapa dos depósitos): até a frente das bigornas com pedido e até os itens de cada pedido.</summary>
        void BuildAnvilFields()
        {
            CollectAnvils();
            _anvilDirty = false;
            _anvilSiteSources.Clear();
            var wanted = new bool[AnvilItemKinds];
            foreach (Anvil a in _anvils)
            {
                AnvilNeed need = a.Need;
                if (need == AnvilNeed.None)
                    continue;
                Vector2Int at = a.Access;
                if (!_grid.InBounds(at.x, at.y) || !_walkability.IsWalkable(at.x, at.y))
                    continue;
                _anvilSiteSources.Add(_grid.ToIndex(at.x, at.y));
                switch (need)
                {
                    case AnvilNeed.Stone: wanted[0] = true; break;
                    case AnvilNeed.Ore: wanted[1] = true; break;
                    case AnvilNeed.Water: wanted[2] = true; break;
                    case AnvilNeed.Bar:
                        if (a.HoldsStone || a.Bars == 0 && Production.ForgeSand)
                            wanted[0] = true;
                        else if (a.Bars > 0)
                            wanted[3 + Mathf.Max(0, Equipment.TierOf(a.BarMetal))] = true;
                        else
                            wanted[3] = wanted[4] = wanted[5] = true;
                        break;
                }
            }

            if (_anvilSiteSources.Count == 0)
            {
                if (!_anvilSiteIdle)
                {
                    _anvilSiteField.Invalidate();
                    _anvilSiteIdle = true;
                }
            }
            else
            {
                _anvilSiteIdle = false;
                _anvilSiteField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_anvilSiteField, _anvilSiteSources);
            }

            bool anyItem = false;
            for (int k = 0; k < AnvilItemKinds; k++)
            {
                _anvilItemSources[k].Clear();
                anyItem |= wanted[k];
            }
            if (anyItem && !_anvilSiteIdle)
            {
                CollectAnvilItems(wanted);
                // A pedra do monte de fora também serve (pedido do desenvolvedor em 2026-12-12); as barras seguem só guardadas.
                AddPileSources(item => AnvilItemIndex(item) == 0 ? 0 : -1, wanted, _anvilItemSources);
            }
            for (int t = 0; t < Equipment.Tiers; t++)
                _anvilBarStock[t] = _anvilItemSources[3 + t].Count;
            for (int k = 0; k < AnvilItemKinds; k++)
            {
                List<int> sources = _anvilItemSources[k];
                if (!wanted[k] || _anvilSiteIdle || sources.Count == 0)
                {
                    if (!_anvilItemIdle[k])
                    {
                        _anvilItemFields[k].Invalidate();
                        _anvilItemIdle[k] = true;
                    }
                    continue;
                }
                _anvilItemIdle[k] = false;
                _anvilItemFields[k] ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_anvilItemFields[k], sources);
                sources.Clear();
            }
        }

        /// <summary>Itens guardados ou soltos que servem a cada pedido (fora dos cochos e da conversão).</summary>
        void CollectAnvilItems(bool[] wanted)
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
                    if (item == StoredItems.None)
                        continue;
                    int k = AnvilItemIndex(item);
                    if (k >= 0 && wanted[k] && TakesFarmItem(item, x, y))
                        _anvilItemSources[k].Add(_grid.ToIndex(x, y));
                }
            }
        }

        /// <summary>Campo do item (0 pedra, 1 minério, 2 água, 3-5 barra por metal); -1 = não serve à bigorna.</summary>
        static int AnvilItemIndex(byte item)
        {
            if (item == StoredItems.Water)
                return 2;
            CellMaterial m = StoredItems.MaterialOf(item);
            if (m == CellMaterial.Rock)
                return 0;
            if (CellMaterials.IsOre(m))
                return 1;
            return Equipment.IsBar(m) ? 3 + Equipment.TierOf(m) : -1;
        }

        FlowField AnvilItemField(byte item)
        {
            int k = AnvilItemIndex(item);
            return k < 0 || _anvilItemIdle[k] ? null : _anvilItemFields[k];
        }

        /// <summary>
        /// Item que a bigorna pede agora (None = nenhum ou sem item ao alcance). O minério da obra vale qualquer metal; a
        /// primeira barra sai do metal escolhido (REQ-150) ou, no automático, do melhor metal, sempre com pelo menos 2 barras ao
        /// alcance, e a segunda tem de ser do mesmo metal.
        /// </summary>
        byte AnvilItemOf(Anvil a)
        {
            switch (a.Need)
            {
                case AnvilNeed.Stone: return StoredItems.Of(CellMaterial.Rock);
                case AnvilNeed.Ore: return StoredItems.Of(CellMaterial.CopperOre);
                case AnvilNeed.Water: return StoredItems.Water;
                case AnvilNeed.Bar:
                    if (a.Bars > 0)
                        return StoredItems.Of(a.BarMetal);
                    if (Production.ForgeSand)
                        return StoredItems.Of(CellMaterial.Rock);
                    int chosen = Production.ForgeMetal;
                    for (int t = Equipment.Tiers - 1; t >= 0; t--)
                        if ((chosen < 0 || t == chosen) && _anvilBarStock[t] >= Anvil.BarsPerItem)
                            return StoredItems.Of(Equipment.BarOf(t));
                    return StoredItems.None;
                default: return StoredItems.None;
            }
        }

        // ---------------------------------------------------------------- contas do passo

        void ResetAnvilCounts()
        {
            foreach (Anvil a in _anvils)
            {
                a.Claimant = null;
                a.Smith = null;
            }
        }

        void CountAnvil(Ant ant)
        {
            bool forging = ant.State == AntState.Forging;
            if (!forging && ant.State != AntState.TendingAnvil && !(ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.Anvil))
                return;
            if (!_grid.InBounds(ant.TargetX, ant.TargetY) || !_anvilAt.TryGetValue(_grid.ToIndex(ant.TargetX, ant.TargetY), out Anvil a))
                return;
            if (!forging)
            {
                a.Claimant = ant;
                return;
            }
            // Duas ferreiras na mesma bigorna (escolhida no mesmo passo): a segunda procura outro trabalho.
            if (a.Smith == null)
            {
                a.Smith = ant;
            }
            else
            {
                ant.Interacting = false;
                ant.State = AntState.Idle;
            }
        }

        /// <summary>A formiga busca ou leva material para uma bigorna ainda em obra (conta na seção Forja).</summary>
        bool IsAnvilBuildTrip(Ant ant) =>
            _grid.InBounds(ant.TargetX, ant.TargetY) && _anvilAt.TryGetValue(_grid.ToIndex(ant.TargetX, ant.TargetY), out Anvil a) &&
            !a.Built;

        // ---------------------------------------------------------------- trabalho

        /// <summary>
        /// A bigorna carregada vale o trabalho da ferreira: em forja, com a pedra da conversão em areia, ou com 2 barras e algum
        /// equipamento faltando.
        /// </summary>
        static bool ForgeReady(Anvil a, EquipKind wanted) =>
            a.Need == AnvilNeed.Forge && (a.Hot || a.HoldsStone || wanted != EquipKind.None);

        /// <summary>A bigorna vazia deve receber carga: na conversão em areia, sempre; no equipamento, se algum falta.</summary>
        bool AnvilLoadWanted => Production.ForgeSand || ForgeWanted() != EquipKind.None;

        /// <summary>A ferreira vai forjar na bigorna carregada sem ferreira mais perto (<see cref="AntState.Forging"/>).</summary>
        bool TryStartForging(Ant ant)
        {
            if (_anvils.Count == 0 || _anvilSiteIdle || Recalled || _anvilSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            // Todo o trabalho do ambiente (obra, carga e operação) segue a seção dele (pedido do desenvolvedor em 2026-12-10).
            if (!SectionAllows(WorkSection.Anvil, ant))
                return false;
            EquipKind wanted = ForgeWanted();
            Anvil best = null;
            int bestDistance = int.MaxValue;
            foreach (Anvil a in _anvils)
            {
                if (a.Smith != null || a.Claimant != null || !ForgeReady(a, wanted))
                    continue;
                int d = Mathf.Max(Mathf.Abs(a.MouthX - ant.X), Mathf.Abs(a.MouthY - ant.Y));
                if (d < bestDistance)
                {
                    best = a;
                    bestDistance = d;
                }
            }
            if (best == null)
                return false;
            ReleaseDumpSide(ant);
            best.Smith = ant;
            ant.TargetX = best.MouthX;
            ant.TargetY = best.MouthY;
            ant.StoreTarget = StorageKind.None;
            ant.FarmItem = StoredItems.None;
            ant.Interacting = false;
            ant.State = AntState.Forging;
            UpdateForging(ant);
            return true;
        }

        /// <summary>
        /// Vai até a bigorna e fica ao lado martelando (<see cref="Ant.Interacting"/>): ao chegar, escolhe o equipamento que
        /// mais falta e gasta a segunda barra. Sai se a bigorna some ou já não pede forja, ou quando o sino toca; o trabalho
        /// fica parado onde estava.
        /// </summary>
        void UpdateForging(Ant ant)
        {
            _anvilAt.TryGetValue(_grid.InBounds(ant.TargetX, ant.TargetY) ? _grid.ToIndex(ant.TargetX, ant.TargetY) : -1, out Anvil a);
            if (a == null || a.Smith != null && a.Smith != ant || a.Need != AnvilNeed.Forge || Recalled)
            {
                LeaveAnvil(ant);
                return;
            }
            a.Smith = ant;
            if (!NearCell(ant, a.Mouth))
            {
                ant.Interacting = false;
                if (_anvilSiteIdle || _anvilSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                {
                    LeaveAnvil(ant);
                    return;
                }
                WalkToCell(ant, a.Access, _anvilSiteField);
                return;
            }
            if (!a.Hot && a.HoldsStone)
            {
                // A pedra vira areia na boca; nada sobra nem é gasto antes do fim.
                a.Crushing = true;
                a.Timer = 0f;
                _anvilDirty = true;
                Emit(SfxId.Dig, a.MouthX, a.MouthY);
            }
            else if (!a.Hot)
            {
                EquipKind wanted = ForgeWanted();
                if (wanted == EquipKind.None)
                {
                    LeaveAnvil(ant);
                    return;
                }
                // A segunda barra é gasta quando a ferreira começa (documento 51); a primeira vira o equipamento.
                a.Making = wanted;
                a.Bars = 1;
                a.Timer = 0f;
                _anvilDirty = true;
                Emit(SfxId.Dig, a.MouthX, a.MouthY);
                // HAP (Aproveitamento, REQ-114): chance de a segunda barra sobrar; ela sai no chão em frente à bigorna.
                if (Effects.BarReturnChance > 0f && _rng.NextDouble() < Effects.BarReturnChance)
                    DropItemNear(a.Access.x, a.Access.y, StoredItems.Of(a.BarMetal), 128);
            }
            ant.Interacting = true;
            if (a.MouthX != ant.X)
                ant.FacingX = a.MouthX > ant.X ? 1 : -1;
            ant.Cooldown = _settings.CarePauseSeconds;
        }

        void LeaveAnvil(Ant ant)
        {
            ant.Interacting = false;
            ant.State = AntState.Idle;
            Hold(ant);
        }

        /// <summary>
        /// Pega o pedido de bigorna sem dona mais perto entre os permitidos: carregar e tirar o equipamento
        /// (<paramref name="load"/>) e construir (<paramref name="build"/>, só com a seção Forja liberada). Carregar vem antes de
        /// tirar o equipamento, que vem antes da obra (ordem do documento 51).
        /// </summary>
        bool TryStartAnvilWork(Ant ant, bool load, bool build)
        {
            if (_anvils.Count == 0 || _anvilSiteIdle || Recalled || _anvilSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            // Todo o trabalho do ambiente (obra, carga e operação) segue a seção dele (pedido do desenvolvedor em 2026-12-10).
            if (!SectionAllows(WorkSection.Anvil, ant))
                return false;
            // A primeira barra só entra quando falta algum equipamento: barra parada na bigorna não serve à fortificação. Na
            // conversão em areia, a pedra entra sempre.
            bool barsWanted = load && AnvilLoadWanted;
            Anvil best = null;
            byte bestItem = StoredItems.None;
            int bestScore = int.MaxValue;
            foreach (Anvil a in _anvils)
            {
                if (a.Claimant != null || a.Smith != null)
                    continue;
                AnvilNeed need = a.Need;
                if (need == AnvilNeed.None || need == AnvilNeed.Forge || (a.Built ? !load : !build))
                    continue;
                byte item = StoredItems.None;
                if (need != AnvilNeed.Item)
                {
                    if (need == AnvilNeed.Bar && a.Bars == 0 && !barsWanted)
                        continue;
                    item = AnvilItemOf(a);
                    FlowField items = item == StoredItems.None ? null : AnvilItemField(item);
                    if (items == null || items.Get(ant.X, ant.Y) == FlowField.Unreachable)
                        continue;
                }
                int priority = need == AnvilNeed.Bar ? 0 : need == AnvilNeed.Item ? 1 : 2;
                int score = priority * 100000 + Mathf.Max(Mathf.Abs(a.MouthX - ant.X), Mathf.Abs(a.MouthY - ant.Y));
                if (score < bestScore)
                {
                    best = a;
                    bestItem = item;
                    bestScore = score;
                }
            }
            if (best == null)
                return false;
            ReleaseDumpSide(ant);
            best.Claimant = ant;
            ant.TargetX = best.MouthX;
            ant.TargetY = best.MouthY;
            ant.StoreTarget = StorageKind.None;
            ant.FarmItem = bestItem;
            if (bestItem == StoredItems.None)
            {
                ant.State = AntState.TendingAnvil;
                UpdateTendingAnvil(ant);
                return true;
            }
            ant.State = AntState.TakingStored;
            ant.StoreUse = StoreUse.Anvil;
            UpdateTaking(ant);
            return true;
        }

        /// <summary>Alguma bigorna pede a ferreira (forjar, carregar com o que há, tirar o equipamento): a ferreira emprestada volta ao papel.</summary>
        bool AnvilWorkWaiting
        {
            get
            {
                if (_anvilSiteIdle)
                    return false;
                EquipKind wanted = ForgeWanted();
                foreach (Anvil a in _anvils)
                {
                    if (a.Claimant != null || a.Smith != null || !a.Built)
                        continue;
                    switch (a.Need)
                    {
                        case AnvilNeed.Item:
                            return true;
                        case AnvilNeed.Forge:
                            if (ForgeReady(a, wanted))
                                return true;
                            break;
                        case AnvilNeed.Bar:
                            byte item = AnvilItemOf(a);
                            if ((a.Bars > 0 || wanted != EquipKind.None || Production.ForgeSand) && item != StoredItems.None &&
                                AnvilItemField(item) != null)
                                return true;
                            break;
                    }
                }
                return false;
            }
        }

        /// <summary>Pega o item do pedido (<see cref="TryPickStored"/>): guardado ou solto, fora dos cochos e da conversão.</summary>
        bool TryPickAnvilItem(Ant ant, int x, int y, byte item)
        {
            int k = AnvilItemIndex(item);
            // A barra tem de ser do metal pedido; o minério da obra vale qualquer metal.
            if (k < 0 || k != AnvilItemIndex(ant.FarmItem) || k >= 3 && item != ant.FarmItem || !TakesFarmItem(item, x, y))
                return false;
            byte shade = _grid.GetStoredShade(x, y);
            _grid.SetStored(x, y, StoredItems.None);
            Emit(SfxId.Dig, x, y);
            if (x != ant.X)
                ant.FacingX = x > ant.X ? 1 : -1;
            ant.Cooldown = _settings.DropSeconds;
            ant.StoreUse = StoreUse.None;
            ant.FarmItem = item;
            // A água vai na boca, como a da fazendeira; o resto vai na mão.
            if (item != StoredItems.Water)
                ant.PickUp(StoredItems.MaterialOf(item), shade, _grid.ToIndex(x, y));
            ant.ReturningSoil = false;
            ant.State = AntState.TendingAnvil;
            return true;
        }

        /// <summary>
        /// A bigorna aceita o item na mão agora (o pedido dela; na barra, o mesmo metal; na conversão em areia, a pedra na
        /// bigorna vazia).
        /// </summary>
        bool AnvilTakes(Anvil a, byte item)
        {
            int k = AnvilItemIndex(item);
            switch (a.Need)
            {
                case AnvilNeed.Stone: return k == 0;
                case AnvilNeed.Ore: return k == 1;
                case AnvilNeed.Water: return k == 2;
                case AnvilNeed.Bar:
                    if (a.Bars == 0)
                        return Production.ForgeSand ? k == 0 : k >= 3;
                    return StoredItems.Of(a.BarMetal) == item;
                default: return false;
            }
        }

        /// <summary>
        /// Leva o item à bigorna reservada e o põe pela boca (ou, sem item, vai tirar o equipamento pronto). A bigorna que já
        /// não o quer troca por outra que queira; sem nenhuma, o item segue o caminho de sempre.
        /// </summary>
        void UpdateTendingAnvil(Ant ant)
        {
            bool fetchItem = ant.FarmItem == StoredItems.None;
            _anvilAt.TryGetValue(_grid.InBounds(ant.TargetX, ant.TargetY) ? _grid.ToIndex(ant.TargetX, ant.TargetY) : -1, out Anvil a);
            bool valid = a != null && (a.Claimant == null || a.Claimant == ant) && a.Smith == null &&
                         (fetchItem ? a.Item != CellMaterial.Empty : AnvilTakes(a, ant.FarmItem));
            if (!valid)
            {
                a = fetchItem ? null : NearestAnvilWanting(ant);
                if (a == null)
                {
                    PutBackAnvilItem(ant);
                    return;
                }
                ant.TargetX = a.MouthX;
                ant.TargetY = a.MouthY;
            }
            a.Claimant = ant;
            if (NearCell(ant, a.Mouth))
            {
                if (a.MouthX != ant.X)
                    ant.FacingX = a.MouthX > ant.X ? 1 : -1;
                ant.Cooldown = _settings.DropSeconds;
                _anvilDirty = true;
                if (fetchItem)
                {
                    // O produto sai na mão e segue como item retido: o equipamento ao armazém do tipo, a areia ao depósito
                    // dela; sem vaga, ao chão perto da bigorna. A areia vai até a carga de terra da formiga (com as
                    // melhorias de carga, pedido do desenvolvedor em 2026-12-07); o equipamento é sempre 1.
                    CellMaterial equip = a.Item;
                    int mouth = _grid.ToIndex(a.MouthX, a.MouthY);
                    do
                    {
                        ant.PickUp(equip, 128, mouth);
                        a.ItemCount--;
                    } while (a.ItemCount > 0 && !Equipment.IsItem(equip) && ant.CarriedCount < LoadCapacity(ant));
                    if (a.ItemCount <= 0)
                    {
                        a.Item = CellMaterial.Empty;
                        a.ItemCount = 0;
                    }
                    Emit(SfxId.Dig, a.MouthX, a.MouthY);
                    ReturnHeldItem(ant);
                    return;
                }
                PutIntoAnvil(a, ant);
                return;
            }
            if (_anvilSiteIdle || _anvilSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                PutBackAnvilItem(ant);
                return;
            }
            WalkToCell(ant, a.Access, _anvilSiteField);
        }

        void PutIntoAnvil(Anvil a, Ant ant)
        {
            byte item = ant.FarmItem;
            bool wasBuilt = a.Built;
            CellMaterial m = StoredItems.MaterialOf(item);
            int k = AnvilItemIndex(item);
            if (k == 0 && wasBuilt)
                k = 3; // pedra da conversão em areia: entra como carga, não como obra
            switch (k)
            {
                case 0: a.Stone++; break;
                case 1: a.Metal = m; break;
                case 2: a.Water++; break;
                default:
                    a.BarMetal = m;
                    a.Bars++;
                    break;
            }
            CellMaterial carried = ant.Carried;
            if (item != StoredItems.Water)
                ant.DropTop();
            ant.FarmItem = StoredItems.None;
            Emit(wasBuilt ? SfxId.Drop : SfxId.Build, a.MouthX, a.MouthY);
            if (!wasBuilt)
                EmitFx(FxId.Build, a.MouthX, a.MouthY, carried == CellMaterial.Empty ? CellMaterial.Rock : carried);
            if (!wasBuilt && a.Built)
                AnvilsBuilt++;
            // Sobrou algo na mão (carregadora com carga cheia): segue o caminho de sempre.
            if (ant.CarriedCount > 0)
                StartDelivery(ant);
            else
                ant.State = AntState.Idle;
        }

        /// <summary>Outra bigorna sem dona que aceita o item na mão, a mais perto; null = nenhuma.</summary>
        Anvil NearestAnvilWanting(Ant ant)
        {
            Anvil best = null;
            int bestDistance = int.MaxValue;
            foreach (Anvil a in _anvils)
            {
                if (a.Claimant != null && a.Claimant != ant || a.Smith != null || !AnvilTakes(a, ant.FarmItem))
                    continue;
                int d = Mathf.Max(Mathf.Abs(a.MouthX - ant.X), Mathf.Abs(a.MouthY - ant.Y));
                if (d < bestDistance)
                {
                    best = a;
                    bestDistance = d;
                }
            }
            return best;
        }

        /// <summary>Nenhuma bigorna quer o item: a água fica no chão perto dela; o resto segue o caminho de sempre.</summary>
        void PutBackAnvilItem(Ant ant)
        {
            byte item = ant.FarmItem;
            ant.FarmItem = StoredItems.None;
            if (item == StoredItems.Water)
            {
                ant.State = AntState.Idle;
                DropItemNear(ant.X, ant.Y, item, 128);
                Hold(ant);
                return;
            }
            if (ant.CarriedCount > 0)
            {
                StartDelivery(ant);
                return;
            }
            ant.State = AntState.Idle;
            Hold(ant);
        }

        // ---------------------------------------------------------------- save

        /// <summary>Bigorna de um save (versão 36): boca, lado, obra entregue, barras, forja em curso e equipamento. O relógio não vai.</summary>
        public struct AnvilRecord
        {
            public int X, Y;
            public byte Side, Stone, Water, Metal, Bars, BarMetal, Making, Item;
            /// <summary>Versão 52: produtos na boca (0 = save antigo: 1, se houver produto) e pedra sendo quebrada em areia.</summary>
            public byte ItemCount;
            public bool Crushing;
        }

        public void ExportAnvils(List<AnvilRecord> records)
        {
            records.Clear();
            foreach (Anvil a in _anvils)
                records.Add(a.ToRecord());
        }

        /// <summary>Bigornas do save. Os lugares são relidos no passo seguinte: a pronta fica enquanto as células forem sólidas.</summary>
        public void RestoreAnvils(IReadOnlyList<AnvilRecord> records)
        {
            _anvils.Clear();
            if (records != null)
            {
                foreach (AnvilRecord r in records)
                {
                    if (r.Side > (byte)FurnaceSide.Room || !_grid.InBounds(r.X, r.Y))
                        continue;
                    var metal = (CellMaterial)r.Metal;
                    var barMetal = (CellMaterial)r.BarMetal;
                    var item = (CellMaterial)r.Item;
                    var making = (EquipKind)r.Making;
                    bool stone = barMetal == CellMaterial.Rock && r.Bars > 0;
                    bool bars = Equipment.IsBar(barMetal) && r.Bars > 0;
                    bool product = Equipment.IsItem(item) || item == CellMaterial.Sand;
                    _anvils.Add(new Anvil
                    {
                        MouthX = r.X, MouthY = r.Y, Side = (FurnaceSide)r.Side,
                        Stone = Mathf.Min(r.Stone, Anvil.StoneCost), Water = Mathf.Min(r.Water, Anvil.WaterCost),
                        Metal = CellMaterials.IsOre(metal) ? metal : CellMaterial.Empty,
                        Bars = stone ? 1 : bars ? Mathf.Min(r.Bars, Anvil.BarsPerItem) : 0,
                        BarMetal = stone || bars ? barMetal : CellMaterial.Empty,
                        Making = bars && making >= EquipKind.Tool && making <= EquipKind.Armor ? making : EquipKind.None,
                        Crushing = stone && r.Crushing,
                        Item = product ? item : CellMaterial.Empty,
                        ItemCount = !product ? 0 : item == CellMaterial.Sand
                            ? Mathf.Clamp(r.ItemCount, 1, WorkshopProduction.ConversionYield * YieldScale)
                            : Mathf.Clamp(r.ItemCount, 1, YieldScale),
                    });
                }
            }
            RebuildAnvilCells();
            _anvilMarks = _anvilStructure = -1;
            _anvilDirty = true;
        }
    }
}
