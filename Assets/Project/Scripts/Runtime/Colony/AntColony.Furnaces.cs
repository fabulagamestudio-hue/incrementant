using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>Lado da sala em que o forno ou a bigorna fica embutido. Vai para o save: não renumerar.</summary>
    public enum FurnaceSide : byte
    {
        /// <summary>No piso: o vão fica em cima.</summary>
        Floor = 0,
        /// <summary>Na parede da esquerda: o vão fica à direita.</summary>
        LeftWall = 1,
        /// <summary>Na parede da direita: o vão fica à esquerda.</summary>
        RightWall = 2,
        /// <summary>
        /// Solto no vão da sala, sobre a parede de fundo (pedido de 2026-12-05): mesma geometria do piso (vão em cima), mas as
        /// 6 células são vão da sala em vez de terreno sólido.
        /// </summary>
        Room = 3,
    }

    /// <summary>O que o forno pede agora (um item por vez).</summary>
    public enum FurnaceNeed : byte
    {
        None,
        /// <summary>Obra: pedra (item de rocha).</summary>
        Stone,
        /// <summary>Obra: areia.</summary>
        Sand,
        /// <summary>Obra: água.</summary>
        Water,
        /// <summary>Carga: serapilheira (o combustível).</summary>
        Fuel,
        /// <summary>Carga: minério de qualquer metal.</summary>
        Ore,
        /// <summary>Barra pronta na boca: alguém precisa tirá-la.</summary>
        Bar,
    }

    /// <summary>
    /// Forno da fundição (REQ-114, etapa 3 do documento 51): 3 × 2 células sólidas embutidas no piso ou numa parede da sala,
    /// com a boca (<see cref="MouthX"/>, <see cref="MouthY"/>) no meio da fileira da frente. As células continuam com o
    /// material delas; o forno é um dado da colônia por cima delas.
    /// </summary>
    public sealed class Furnace
    {
        /// <summary>Itens da obra (suposição do documento 51): 3 pedras, 2 areias e 1 água.</summary>
        public const int StoneCost = 3, SandCost = 2, WaterCost = 1;

        public int MouthX { get; internal set; }
        public int MouthY { get; internal set; }
        public FurnaceSide Side { get; internal set; }
        /// <summary>Itens da obra já entregues.</summary>
        public int Stone { get; internal set; }
        public int Sand { get; internal set; }
        public int Water { get; internal set; }
        /// <summary>Serapilheira posta (queima com o minério).</summary>
        public bool Fuel { get; internal set; }
        /// <summary>Minério na boca (<see cref="CellMaterial.Empty"/> = nenhum).</summary>
        public CellMaterial Ore { get; internal set; }
        /// <summary>Barra pronta na boca, esperando alguém tirá-la (<see cref="CellMaterial.Empty"/> = nenhuma).</summary>
        public CellMaterial Bar { get; internal set; }
        /// <summary>
        /// Quantos produtos de <see cref="Bar"/> ainda estão na boca: 1 barra, ou <see cref="WorkshopProduction.ConversionYield"/>
        /// terras ou pedras das conversões. Cada viagem tira um; o forno só acende de novo com a boca vazia.
        /// </summary>
        public int BarCount { get; internal set; }
        /// <summary>Segundos da fusão em curso (não vai para o save).</summary>
        public float Timer { get; internal set; }
        /// <summary>Formiga que está buscando ou levando algo para este forno neste passo (não vai para o save).</summary>
        internal Ant Claimant;

        public bool Built => Stone >= StoneCost && Sand >= SandCost && Water >= WaterCost;

        /// <summary>Aceso: pronto, com minério e serapilheira e sem barra na boca.</summary>
        public bool Lit => Built && Fuel && Ore != CellMaterial.Empty && Bar == CellMaterial.Empty;

        public FurnaceNeed Need
        {
            get
            {
                if (!Built)
                    return Stone < StoneCost ? FurnaceNeed.Stone : Sand < SandCost ? FurnaceNeed.Sand : FurnaceNeed.Water;
                if (Bar != CellMaterial.Empty)
                    return FurnaceNeed.Bar;
                if (!Fuel)
                    return FurnaceNeed.Fuel;
                return Ore == CellMaterial.Empty ? FurnaceNeed.Ore : FurnaceNeed.None;
            }
        }

        /// <summary>Do forno para o vão (a frente).</summary>
        public Vector2Int Normal => WorkshopSite.Normal(Side);

        /// <summary>Ao longo da fileira da frente.</summary>
        public Vector2Int Tangent => WorkshopSite.Tangent(Side);

        public Vector2Int Mouth => new Vector2Int(MouthX, MouthY);

        /// <summary>Célula do vão em frente à boca, de onde a formiga trabalha.</summary>
        public Vector2Int Access => Mouth + Normal;

        /// <summary>Célula <paramref name="k"/> (0 a 5) do forno: 0-2 a frente, 3-5 a de trás (a 4 é a chaminé).</summary>
        public Vector2Int Cell(int k) => WorkshopSite.Cell(Mouth, Side, k);

        /// <summary>Registro do save (versão 35).</summary>
        public AntColony.FurnaceRecord ToRecord() => new AntColony.FurnaceRecord
        {
            X = MouthX, Y = MouthY, Side = (byte)Side, Stone = (byte)Stone, Sand = (byte)Sand, Water = (byte)Water,
            Fuel = Fuel, Ore = (byte)Ore, Bar = (byte)Bar, BarCount = (byte)BarCount,
        };
    }

    /// <summary>Geometria dos lugares 3 × 2 da fundição e da forja (fornos e bigornas, documento 51).</summary>
    public static class WorkshopSite
    {
        /// <summary>Da estrutura para o vão (a frente).</summary>
        public static Vector2Int Normal(FurnaceSide side) =>
            IsUpright(side) ? Vector2Int.up : side == FurnaceSide.LeftWall ? Vector2Int.right : Vector2Int.left;

        /// <summary>Ao longo da fileira da frente.</summary>
        public static Vector2Int Tangent(FurnaceSide side) => IsUpright(side) ? Vector2Int.right : Vector2Int.up;

        /// <summary>De pé, com o vão em cima (no piso ou solto na sala): usa o desenho do piso.</summary>
        public static bool IsUpright(FurnaceSide side) => side == FurnaceSide.Floor || side == FurnaceSide.Room;

        /// <summary>Célula <paramref name="k"/> (0 a 5): 0-2 a frente (1 = boca), 3-5 a de trás.</summary>
        public static Vector2Int Cell(Vector2Int mouth, FurnaceSide side, int k) =>
            mouth + Tangent(side) * (k % 3 - 1) - (k >= 3 ? Normal(side) : Vector2Int.zero);
    }

    /// <summary>
    /// Fornos da fundição (REQ-114, etapa 3 do documento 51). Os lugares são trechos retos de 3 células sólidas da borda da
    /// fundição (piso e paredes, sem o teto) com mais 3 atrás, 1 a cada <see cref="CellsPerFurnace"/> células de vão. As
    /// formigas da obra levam 3 pedras, 2 areias e 1 água a cada lugar; pronto, o forno recebe 1 serapilheira e 1 minério pela
    /// boca e, depois de <see cref="SmeltSeconds"/>, deixa a barra na boca até alguém tirá-la. A fundidora tira a barra, carrega
    /// e constrói; sem fundidora, a comum carrega; a obra é de qualquer formiga da seção Fundição. Guia: <c>Colony/WorkshopGuide.md</c>.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Células de vão da fundição por forno (suposição do documento 51, igual a <c>CellsPerNurserySlot</c>).</summary>
        public const int CellsPerFurnace = 12;
        const int FurnaceNeedKinds = 6;

        readonly List<Furnace> _furnaces = new List<Furnace>();
        readonly Dictionary<int, Furnace> _furnaceAt = new Dictionary<int, Furnace>();
        readonly HashSet<int> _furnaceCells = new HashSet<int>();
        int _furnaceMarks = -1, _furnaceStructure = -1;
        bool _furnaceDirty = true;
        // Campo até a frente dos fornos com algum pedido e campos até os itens de cada pedido (pedra, areia, água, serapilheira, minério).
        FlowField _furnaceSiteField;
        bool _furnaceSiteIdle = true;
        readonly FlowField[] _furnaceItemFields = new FlowField[FurnaceNeedKinds];
        readonly bool[] _furnaceItemIdle = { true, true, true, true, true, true };
        readonly List<int>[] _furnaceItemSources =
            { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        readonly List<int> _furnaceSiteSources = new List<int>();
        // Varredura dos lugares: células do vão da fundição e candidatas de cada lado.
        readonly List<Vector2Int> _furnaceFronts = new List<Vector2Int>();

        /// <summary>Fornos e lugares de forno (prontos ou em obra).</summary>
        public IReadOnlyList<Furnace> Furnaces => _furnaces;

        /// <summary>Parte feita da fusão em curso (0 a 1), para a barra de progresso; 0 se o forno não está aceso.</summary>
        public float SmeltProgress(Furnace f) =>
            f.Lit ? Mathf.Clamp01(f.Timer / Mathf.Max(0.01f, SmeltSeconds * Effects.SmeltTime * WorkshopTimeScale)) : 0f;

        /// <summary>Fornos prontos.</summary>
        public int BuiltFurnaces
        {
            get
            {
                int n = 0;
                foreach (Furnace f in _furnaces)
                    n += f.Built ? 1 : 0;
                return n;
            }
        }

        /// <summary>Fornos terminados desde o começo do mapa (não vai para o save).</summary>
        public int FurnacesBuilt { get; private set; }

        /// <summary>Forno ou lugar de forno que ocupa a célula (null = nenhum).</summary>
        public Furnace FurnaceAt(int x, int y)
        {
            if (!_grid.InBounds(x, y) || !_furnaceCells.Contains(_grid.ToIndex(x, y)))
                return null;
            foreach (Furnace f in _furnaces)
                for (int k = 0; k < 6; k++)
                    if (f.Cell(k) == new Vector2Int(x, y))
                        return f;
            return null;
        }

        // ---------------------------------------------------------------- lugares

        /// <summary>
        /// Relê os lugares quando a pintura ou o terreno mudam. Forno pronto é fixo: só sai se uma das 6 células deixar de ser
        /// sólida, e devolve o material como item no chão. Lugar em obra sai quando deixa de valer (ou passa do limite) e
        /// devolve o que já recebeu. O resto da borda é cortado em lugares de 3: primeiro o piso, da esquerda para a direita, e
        /// depois as paredes, de baixo para cima.
        /// </summary>
        void CollectFurnaces()
        {
            if (_grid.MarkVersion == _furnaceMarks && _grid.StructureVersion == _furnaceStructure)
                return;
            _furnaceMarks = _grid.MarkVersion;
            _furnaceStructure = _grid.StructureVersion;

            int vaoCells = CollectRoomFronts(StorageKind.Smelter);
            int cap = vaoCells / CellsPerFurnace;
            int unbuiltKept = 0;
            for (int i = _furnaces.Count - 1; i >= 0; i--)
            {
                Furnace f = _furnaces[i];
                bool keep = f.Built ? StructureStands(f.Mouth, f.Side) : IsStructureSpot(f.Mouth, f.Side, StorageKind.Smelter, ignoreTaken: true);
                if (keep && !f.Built && BuiltFurnacesCountFast() + ++unbuiltKept > cap)
                    keep = false;
                if (!keep)
                    RemoveFurnace(i);
            }
            RebuildFurnaceCells();

            CutRoomSites(StorageKind.Smelter, _furnaces.Count, cap, AddFurnaceSite);
            _furnaceFronts.Clear();
        }

        int BuiltFurnacesCountFast()
        {
            int n = 0;
            foreach (Furnace f in _furnaces)
                n += f.Built ? 1 : 0;
            return n;
        }

        void AddFurnaceSite(Vector2Int mouth)
        {
            var f = new Furnace { MouthX = mouth.x, MouthY = mouth.y, Side = FurnaceSide.Room };
            if (PrebuiltWorkshops)
            {
                f.Stone = Furnace.StoneCost;
                f.Sand = Furnace.SandCost;
                f.Water = Furnace.WaterCost;
                FurnacesBuilt++;
            }
            AddFurnace(f);
            ClearStructureCells(mouth);
        }

        /// <summary>Conta o vão da sala (fundição ou forja) e guarda as células dele (para o corte dos lugares).</summary>
        int CollectRoomFronts(StorageKind room)
        {
            _furnaceFronts.Clear();
            if (room == NurseryRoomKind ? _grid.NurseryRoomCount == 0 : room == SchoolRoomKind ? _grid.SchoolRoomCount == 0
                : room == FarmRoomKind ? _grid.FarmRoomCount == 0 : !HasDepot(room))
                return 0;
            RectInt area = _grid.Active;
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if ((room == NurseryRoomKind ? _grid.GetChunkNurseryRoomCount(cx, cy)
                        : room == SchoolRoomKind ? _grid.GetChunkSchoolRoomCount(cx, cy)
                        : room == FarmRoomKind ? _grid.GetChunkFarmRoomCount(cx, cy) : _grid.GetChunkStorageRoomCount(cx, cy)) == 0)
                    continue;
                int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift), x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift), y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                    if (IsRoomVao(x, y, room))
                        _furnaceFronts.Add(new Vector2Int(x, y));
            }
            return _furnaceFronts.Count;
        }

        bool IsRoomVao(int x, int y, StorageKind room) =>
            _grid.InBounds(x, y) && !_grid.IsSolid(x, y) &&
            (room == NurseryRoomKind ? _grid.IsNurseryRoom(x, y) : room == SchoolRoomKind ? _grid.IsSchoolRoom(x, y)
                : room == FarmRoomKind ? _grid.IsFarmRoom(x, y) : _grid.GetStorageRoom(x, y) == room);

        /// <summary>
        /// Espalha lugares soltos no vão da sala (<see cref="FurnaceSide.Room"/>, pedido de 2026-12-05: as estruturas ocupam o
        /// meio da sala em vez das bordas). Os candidatos ficam numa grade de passo <see cref="RoomSitePitch"/> (3 células de
        /// bloco ou 2 de bloco e 1 da frente, mais 1 de folga), com o deslocamento que mais cabe na sala; dela sai um lugar por
        /// vez, até o limite, no de maior nota: longe das outras estruturas e com folga das bordas (<see cref="RoomSiteScore"/>).
        /// Devolve o número de estruturas depois do corte.
        /// </summary>
        int CutRoomSites(StorageKind room, int count, int cap, System.Action<Vector2Int> add)
        {
            if (count >= cap)
                return count;
            var valid = new List<Vector2Int>();
            foreach (Vector2Int mouth in _furnaceFronts)
                if (IsStructureSpot(mouth, FurnaceSide.Room, room, ignoreTaken: false))
                    valid.Add(mouth);
            if (valid.Count == 0)
                return count;
            // Na grade, dois candidatos nunca se encostam. Vale o deslocamento que comporta mais dos lugares que faltam e, no
            // empate, o que tem o candidato de maior nota (numa sala de 1 forno, o do meio).
            var perOffset = new int[RoomSitePitch * RoomSitePitch];
            var bestOf = new float[perOffset.Length];
            for (int o = 0; o < bestOf.Length; o++)
                bestOf[o] = float.MinValue;
            foreach (Vector2Int m in valid)
            {
                int o = m.y % RoomSitePitch * RoomSitePitch + m.x % RoomSitePitch;
                perOffset[o]++;
                bestOf[o] = Mathf.Max(bestOf[o], RoomSiteScore(m, room));
            }
            int need = cap - count, offset = 0;
            for (int o = 1; o < perOffset.Length; o++)
            {
                int n = Mathf.Min(perOffset[o], need), current = Mathf.Min(perOffset[offset], need);
                if (n > current || n == current && bestOf[o] > bestOf[offset])
                    offset = o;
            }
            var lattice = new List<Vector2Int>();
            foreach (Vector2Int m in valid)
                if (m.y % RoomSitePitch * RoomSitePitch + m.x % RoomSitePitch == offset)
                    lattice.Add(m);

            while (count < cap)
            {
                float best = float.MinValue;
                int pick = -1;
                for (int i = 0; i < lattice.Count; i++)
                {
                    if (!IsStructureSpot(lattice[i], FurnaceSide.Room, room, ignoreTaken: false))
                        continue;
                    float score = RoomSiteScore(lattice[i], room);
                    if (score > best)
                    {
                        best = score;
                        pick = i;
                    }
                }
                if (pick < 0)
                    break;
                add(lattice[pick]);
                lattice.RemoveAt(pick);
                count++;
            }
            return count;
        }

        /// <summary>Passo da grade dos lugares soltos na sala (bloco de 3 mais 1 de folga; na vertical, 2 + a frente + 1).</summary>
        const int RoomSitePitch = 4;

        /// <summary>Distância até a estrutura mais perto (até 12) mais 1,5 por célula de folga das bordas (até 3 por eixo).</summary>
        float RoomSiteScore(Vector2Int mouth, StorageKind room)
        {
            const float Far = 12f;
            float d = Far;
            foreach (Furnace f in _furnaces)
                d = Mathf.Min(d, Vector2Int.Distance(mouth, f.Mouth));
            foreach (Anvil a in _anvils)
                d = Mathf.Min(d, Vector2Int.Distance(mouth, a.Mouth));
            foreach (Stove s in _stoves)
                d = Mathf.Min(d, Vector2Int.Distance(mouth, s.Mouth));
            foreach (Bed b in _beds)
                d = Mathf.Min(d, Vector2Int.Distance(mouth, b.Mouth));
            foreach (Crib c in _cribs)
                d = Mathf.Min(d, Vector2Int.Distance(mouth, c.Mouth));
            foreach (Desk k in _desks)
                d = Mathf.Min(d, Vector2Int.Distance(mouth, k.Mouth));
            foreach (AphidStall s in _stallSites)
                d = Mathf.Min(d, Vector2Int.Distance(mouth, s.Mouth));
            int left = 0, right = 0, down = 0, up = 0;
            while (left < 3 && IsRoomVao(mouth.x - 2 - left, mouth.y, room) && IsRoomVao(mouth.x - 2 - left, mouth.y - 1, room))
                left++;
            while (right < 3 && IsRoomVao(mouth.x + 2 + right, mouth.y, room) && IsRoomVao(mouth.x + 2 + right, mouth.y - 1, room))
                right++;
            while (down < 3 && IsRoomVao(mouth.x, mouth.y - 2 - down, room))
                down++;
            while (up < 3 && IsRoomVao(mouth.x, mouth.y + 2 + up, room))
                up++;
            return d + 1.5f * (Mathf.Min(left, right) + Mathf.Min(down, up));
        }

        /// <summary>
        /// Lugar solto na sala: as 6 células e a da frente da boca são vão da sala. Sem <paramref name="ignoreTaken"/>, nenhuma
        /// estrutura pode estar no bloco nem na volta dele (1 célula de folga, contando a fileira da frente). Lugares em obra na
        /// borda (piso e paredes, de antes de 2026-12-05) não valem mais: saem e o corte os põe no vão.
        /// </summary>
        bool IsStructureSpot(Vector2Int mouth, FurnaceSide side, StorageKind room, bool ignoreTaken)
        {
            if (side != FurnaceSide.Room)
                return false;
            for (int k = 0; k < 6; k++)
            {
                Vector2Int c = WorkshopSite.Cell(mouth, side, k);
                if (!IsRoomVao(c.x, c.y, room))
                    return false;
            }
            if (!IsRoomVao(mouth.x, mouth.y + 1, room))
                return false;
            if (ignoreTaken)
                return true;
            for (int y = mouth.y - 2; y <= mouth.y + 2; y++)
            for (int x = mouth.x - 2; x <= mouth.x + 2; x++)
            {
                if (!_grid.InBounds(x, y))
                    continue;
                int i = _grid.ToIndex(x, y);
                if (_furnaceCells.Contains(i) || _anvilCells.Contains(i) || _stoveCells.Contains(i) || _bedCells.Contains(i) ||
                    _cribCells.Contains(i) || _deskCells.Contains(i) || _stallSiteCells.Contains(i))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Estrutura pronta continua de pé enquanto as 6 células ficarem como foram construídas: vão, se solta na sala; sólidas,
        /// se embutida na borda (saves de antes de 2026-12-05).
        /// </summary>
        bool StructureStands(Vector2Int mouth, FurnaceSide side)
        {
            bool solid = side != FurnaceSide.Room;
            for (int k = 0; k < 6; k++)
            {
                Vector2Int c = WorkshopSite.Cell(mouth, side, k);
                if (!_grid.InBounds(c.x, c.y) || _grid.IsSolid(c.x, c.y) != solid)
                    return false;
            }
            return true;
        }

        /// <summary>Célula de forno ou bigorna (as soltas na sala não guardam itens).</summary>
        bool IsWorkshopStructureCell(int index) =>
            _furnaceCells.Contains(index) || _anvilCells.Contains(index) || _stoveCells.Contains(index) || _bedCells.Contains(index) ||
            _cribCells.Contains(index) || _deskCells.Contains(index) || _stallSiteCells.Contains(index);


        /// <summary>Tira os itens guardados nas 6 células de um lugar novo e os larga perto (as células já estão marcadas).</summary>
        void ClearStructureCells(Vector2Int mouth)
        {
            Vector2Int at = mouth + Vector2Int.up;
            for (int k = 0; k < 6; k++)
            {
                Vector2Int c = WorkshopSite.Cell(mouth, FurnaceSide.Room, k);
                byte item = _grid.GetStored(c.x, c.y);
                if (item == StoredItems.None)
                    continue;
                byte shade = _grid.GetStoredShade(c.x, c.y);
                int amount = _grid.GetStoredAmount(c.x, c.y);
                _grid.ClearStored(c.x, c.y);
                for (int n = 0; n < amount; n++)
                    DropItemNear(at.x, at.y, item, shade);
            }
        }

        void AddFurnace(Furnace f)
        {
            _furnaces.Add(f);
            _furnaceAt[_grid.ToIndex(f.MouthX, f.MouthY)] = f;
            for (int k = 0; k < 6; k++)
            {
                Vector2Int c = f.Cell(k);
                if (_grid.InBounds(c.x, c.y))
                    _furnaceCells.Add(_grid.ToIndex(c.x, c.y));
            }
            _furnaceDirty = true;
        }

        void RebuildFurnaceCells()
        {
            _furnaceAt.Clear();
            _furnaceCells.Clear();
            foreach (Furnace f in _furnaces)
            {
                _furnaceAt[_grid.ToIndex(f.MouthX, f.MouthY)] = f;
                for (int k = 0; k < 6; k++)
                {
                    Vector2Int c = f.Cell(k);
                    if (_grid.InBounds(c.x, c.y))
                        _furnaceCells.Add(_grid.ToIndex(c.x, c.y));
                }
            }
        }

        /// <summary>Tira o forno da lista e devolve como item no chão o que ele tinha (material da obra, minério, serapilheira e barra).</summary>
        void RemoveFurnace(int index)
        {
            Furnace f = _furnaces[index];
            _furnaces.RemoveAt(index);
            Vector2Int at = f.Access;
            if (!_grid.InBounds(at.x, at.y))
                at = f.Mouth;
            if (PrebuiltWorkshops)
                f.Stone = f.Sand = f.Water = 0; // a obra veio pronta: não devolve material
            for (int i = 0; i < f.Stone; i++)
                DropItemNear(at.x, at.y, StoredItems.Of(CellMaterial.Rock), 128);
            for (int i = 0; i < f.Sand; i++)
                DropItemNear(at.x, at.y, StoredItems.Sand, 128);
            for (int i = 0; i < f.Water; i++)
                DropItemNear(at.x, at.y, StoredItems.Water, 128);
            if (f.Fuel)
                DropItemNear(at.x, at.y, StoredItems.Litter, 128);
            if (f.Ore != CellMaterial.Empty)
                DropItemNear(at.x, at.y, StoredItems.Of(f.Ore), 128);
            if (f.Bar != CellMaterial.Empty)
                for (int i = 0; i < f.BarCount; i++)
                    DropItemNear(at.x, at.y, StoredItems.Of(f.Bar), 128);
            _furnaceDirty = true;
        }

        // ---------------------------------------------------------------- transformação

        /// <summary>Forno aceso (pronto, com minério e serapilheira e sem barra na boca) funde sozinho: depois do tempo, a barra fica na boca.</summary>
        void TickFurnaces(float deltaTime)
        {
            if (_furnaces.Count == 0)
                return;
            foreach (Furnace f in _furnaces)
            {
                if (!f.Lit)
                    continue;
                Vector2Int at = f.Access;
                f.Timer += deltaTime * (_grid.InBounds(at.x, at.y) ? RoomRate(at.x, at.y) : 1f); // REQ-110: sala incompleta, no corte
                if (f.Timer < SmeltSeconds * Effects.SmeltTime * WorkshopTimeScale)
                    continue;
                // REQ-151: o produto depende da carga (barra, terra ou pedra), não da receita escolhida agora.
                f.Bar = WorkshopProduction.FurnaceOutputOf(f.Ore);
                f.BarCount = WorkshopProduction.FurnaceYieldOf(f.Ore) * YieldScale; // REQ-185: o Fácil rende o dobro
                f.Ore = CellMaterial.Empty;
                f.Timer = 0f;
                if (Equipment.IsBar(f.Bar))
                {
                    BarsSmelted++;
                    // UEC (Brasa guardada, REQ-114): chance de a serapilheira sobrar para a carga seguinte.
                    f.Fuel = Effects.FuelKeepChance > 0f && _rng.NextDouble() < Effects.FuelKeepChance;
                }
                else
                {
                    // REQ-151 (ajuste do desenvolvedor, 2026-12-07): nas conversões em terra e pedra a serapilheira dura;
                    // só a carga (planta ou terra) é consumida.
                    FurnaceConversions++;
                }
                _furnaceDirty = true;
                Emit(SfxId.Build, f.MouthX, f.MouthY);
            }
        }

        // ---------------------------------------------------------------- campos

        bool FurnaceStale => _furnaceDirty || _furnaceProductionVersion != Production.Version;

        /// <summary>Escolha da produção na última rodada dos campos: o campo do minério depende do metal escolhido (REQ-150).</summary>
        int _furnaceProductionVersion = -1;

        /// <summary>Campos dos fornos (etapa dos depósitos): até a frente dos fornos com pedido e até os itens de cada pedido.</summary>
        void BuildFurnaceFields()
        {
            CollectFurnaces();
            _furnaceDirty = false;
            _furnaceProductionVersion = Production.Version;
            _furnaceSiteSources.Clear();
            var wanted = new bool[FurnaceNeedKinds];
            foreach (Furnace f in _furnaces)
            {
                FurnaceNeed need = f.Need;
                if (need == FurnaceNeed.None)
                    continue;
                Vector2Int at = f.Access;
                if (!_grid.InBounds(at.x, at.y) || !_walkability.IsWalkable(at.x, at.y))
                    continue;
                _furnaceSiteSources.Add(_grid.ToIndex(at.x, at.y));
                if (need != FurnaceNeed.Bar)
                    wanted[(int)need] = true;
            }

            if (_furnaceSiteSources.Count == 0)
            {
                if (!_furnaceSiteIdle)
                {
                    _furnaceSiteField.Invalidate();
                    _furnaceSiteIdle = true;
                }
            }
            else
            {
                _furnaceSiteIdle = false;
                _furnaceSiteField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_furnaceSiteField, _furnaceSiteSources);
            }

            bool anyItem = false;
            for (int k = 1; k < FurnaceNeedKinds; k++)
            {
                _furnaceItemSources[k].Clear();
                anyItem |= wanted[k];
            }
            if (anyItem && !_furnaceSiteIdle)
            {
                CollectFurnaceItems(wanted);
                // A pedra e a areia do monte de fora também servem (pedido do desenvolvedor em 2026-12-12).
                AddPileSources(item =>
                {
                    FurnaceNeed n = FurnaceNeedOf(item);
                    return n == FurnaceNeed.None || n == FurnaceNeed.Bar ? -1 : (int)n;
                }, wanted, _furnaceItemSources);
            }
            for (int k = 1; k < FurnaceNeedKinds; k++)
            {
                List<int> sources = _furnaceItemSources[k];
                if (!wanted[k] || _furnaceSiteIdle || sources.Count == 0)
                {
                    if (!_furnaceItemIdle[k])
                    {
                        _furnaceItemFields[k].Invalidate();
                        _furnaceItemIdle[k] = true;
                    }
                    continue;
                }
                _furnaceItemIdle[k] = false;
                _furnaceItemFields[k] ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_furnaceItemFields[k], sources);
                sources.Clear();
            }
        }

        /// <summary>Itens guardados ou soltos que servem a cada pedido pedido (fora dos cochos e da conversão).</summary>
        void CollectFurnaceItems(bool[] wanted)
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
                    FurnaceNeed need = FurnaceNeedOf(item);
                    if (need != FurnaceNeed.None && wanted[(int)need] && TakesFarmItem(item, x, y))
                        _furnaceItemSources[(int)need].Add(_grid.ToIndex(x, y));
                }
            }
        }

        /// <summary>
        /// Pedido do forno que o item atende (None = nenhum). A carga segue a receita (<see cref="WorkshopProduction.FurnaceTakes"/>):
        /// o minério do metal escolhido (REQ-150), o pedaço de planta ou a terra (REQ-151).
        /// </summary>
        FurnaceNeed FurnaceNeedOf(byte item)
        {
            if (item == StoredItems.Water)
                return FurnaceNeed.Water;
            if (item == StoredItems.Sand)
                return FurnaceNeed.Sand;
            if (item == StoredItems.Litter)
                return FurnaceNeed.Fuel;
            CellMaterial m = StoredItems.MaterialOf(item);
            if (m == CellMaterial.Rock)
                return FurnaceNeed.Stone;
            return Production.FurnaceTakes(m) ? FurnaceNeed.Ore : FurnaceNeed.None;
        }

        /// <summary>
        /// Item que representa o pedido em <see cref="Ant.FarmItem"/> enquanto a formiga o busca: a carga da receita
        /// (<see cref="WorkshopProduction.FurnaceInput"/>; no automático, o cobre, que vale qualquer metal).
        /// </summary>
        byte FurnaceItemOf(FurnaceNeed need)
        {
            switch (need)
            {
                case FurnaceNeed.Stone: return StoredItems.Of(CellMaterial.Rock);
                case FurnaceNeed.Sand: return StoredItems.Sand;
                case FurnaceNeed.Water: return StoredItems.Water;
                case FurnaceNeed.Fuel: return StoredItems.Litter;
                case FurnaceNeed.Ore: return StoredItems.Of(Production.FurnaceInput);
                default: return StoredItems.None;
            }
        }

        FlowField FurnaceItemField(byte item)
        {
            int k = (int)FurnaceNeedOf(item);
            return k == 0 || _furnaceItemIdle[k] ? null : _furnaceItemFields[k];
        }

        // ---------------------------------------------------------------- contas do passo

        void ResetFurnaceCounts()
        {
            foreach (Furnace f in _furnaces)
                f.Claimant = null;
        }

        void CountFurnace(Ant ant)
        {
            if (ant.State != AntState.TendingFurnace && !(ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.Furnace))
                return;
            if (_grid.InBounds(ant.TargetX, ant.TargetY) && _furnaceAt.TryGetValue(_grid.ToIndex(ant.TargetX, ant.TargetY), out Furnace f))
                f.Claimant = ant;
        }

        /// <summary>A formiga busca ou leva material para um forno ainda em obra (conta na seção Fundição).</summary>
        bool IsFurnaceBuildTrip(Ant ant) =>
            _grid.InBounds(ant.TargetX, ant.TargetY) && _furnaceAt.TryGetValue(_grid.ToIndex(ant.TargetX, ant.TargetY), out Furnace f) &&
            !f.Built;

        // ---------------------------------------------------------------- trabalho

        /// <summary>
        /// Pega o pedido de forno sem dona mais perto entre os permitidos: tirar a barra e carregar (<paramref name="load"/>) e
        /// construir (<paramref name="build"/>, só com a seção Fundição liberada). A barra vem antes da carga, que vem antes da obra.
        /// </summary>
        bool TryStartFurnaceWork(Ant ant, bool load, bool build)
        {
            if (_furnaces.Count == 0 || _furnaceSiteIdle || Recalled || _furnaceSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            // Todo o trabalho do ambiente (obra, carga e operação) segue a seção dele (pedido do desenvolvedor em 2026-12-10).
            if (!SectionAllows(WorkSection.Furnace, ant))
                return false;
            Furnace best = null;
            int bestScore = int.MaxValue;
            foreach (Furnace f in _furnaces)
            {
                if (f.Claimant != null)
                    continue;
                FurnaceNeed need = f.Need;
                if (need == FurnaceNeed.None || (f.Built ? !load : !build))
                    continue;
                if (need != FurnaceNeed.Bar)
                {
                    FlowField items = FurnaceItemField(FurnaceItemOf(need));
                    if (items == null || items.Get(ant.X, ant.Y) == FlowField.Unreachable)
                        continue;
                }
                int priority = need == FurnaceNeed.Bar ? 0 : f.Built ? 1 : 2;
                int score = priority * 100000 + Mathf.Max(Mathf.Abs(f.MouthX - ant.X), Mathf.Abs(f.MouthY - ant.Y));
                if (score < bestScore)
                {
                    best = f;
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
            FurnaceNeed wanted = best.Need;
            if (wanted == FurnaceNeed.Bar)
            {
                ant.FarmItem = StoredItems.None;
                ant.State = AntState.TendingFurnace;
                UpdateTendingFurnace(ant);
                return true;
            }
            ant.FarmItem = FurnaceItemOf(wanted);
            ant.State = AntState.TakingStored;
            ant.StoreUse = StoreUse.Furnace;
            UpdateTaking(ant);
            return true;
        }

        /// <summary>Algum forno pede trabalho que ninguém pegou e há o que levar (a fundidora emprestada volta ao papel).</summary>
        bool FurnaceWorkWaiting
        {
            get
            {
                if (_furnaceSiteIdle)
                    return false;
                foreach (Furnace f in _furnaces)
                {
                    if (f.Claimant != null)
                        continue;
                    FurnaceNeed need = f.Need;
                    if (need == FurnaceNeed.Bar || need != FurnaceNeed.None && FurnaceItemField(FurnaceItemOf(need)) != null)
                        return true;
                }
                return false;
            }
        }

        /// <summary>Pega o item do pedido (<see cref="TryPickStored"/>): guardado ou solto, fora dos cochos e da conversão.</summary>
        bool TryPickFurnaceItem(Ant ant, int x, int y, byte item)
        {
            FurnaceNeed need = FurnaceNeedOf(item);
            if (need == FurnaceNeed.None || need != FurnaceNeedOf(ant.FarmItem) || !TakesFarmItem(item, x, y))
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
            ant.State = AntState.TendingFurnace;
            return true;
        }

        /// <summary>
        /// Leva o item ao forno reservado e o põe pela boca (ou, sem item, vai tirar a barra pronta). O forno que já não o
        /// quer troca por outro que queira; sem nenhum, o item segue o caminho de sempre.
        /// </summary>
        void UpdateTendingFurnace(Ant ant)
        {
            bool fetchBar = ant.FarmItem == StoredItems.None;
            _furnaceAt.TryGetValue(_grid.InBounds(ant.TargetX, ant.TargetY) ? _grid.ToIndex(ant.TargetX, ant.TargetY) : -1, out Furnace f);
            bool valid = f != null && (f.Claimant == null || f.Claimant == ant) &&
                         (fetchBar ? f.Bar != CellMaterial.Empty : f.Need == FurnaceNeedOf(ant.FarmItem));
            if (!valid)
            {
                f = fetchBar ? null : NearestFurnaceWanting(ant);
                if (f == null)
                {
                    PutBackFurnaceItem(ant);
                    return;
                }
                ant.TargetX = f.MouthX;
                ant.TargetY = f.MouthY;
            }
            f.Claimant = ant;
            if (NearCell(ant, f.Mouth))
            {
                if (f.MouthX != ant.X)
                    ant.FacingX = f.MouthX > ant.X ? 1 : -1;
                ant.Cooldown = _settings.DropSeconds;
                _furnaceDirty = true;
                if (fetchBar)
                {
                    // O produto sai na mão e segue como item retido ao depósito dele: a barra à forja; a terra e a pedra das
                    // conversões (REQ-151) ao de construção. Sem vaga, ao chão perto do forno. Das conversões, leva até a
                    // carga da formiga (terra pela carga de terra, com as melhorias; pedra é sempre 1, como ao escavar).
                    CellMaterial bar = f.Bar;
                    int mouth = _grid.ToIndex(f.MouthX, f.MouthY);
                    do
                    {
                        ant.PickUp(bar, 128, mouth);
                        f.BarCount--;
                    } while (f.BarCount > 0 && !Equipment.IsBar(bar) && ant.CarriedCount < LoadCapacity(ant));
                    if (f.BarCount <= 0)
                    {
                        f.Bar = CellMaterial.Empty;
                        f.BarCount = 0;
                    }
                    Emit(SfxId.Dig, f.MouthX, f.MouthY);
                    ReturnHeldItem(ant);
                    return;
                }
                PutIntoFurnace(f, ant);
                return;
            }
            if (_furnaceSiteIdle || _furnaceSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                PutBackFurnaceItem(ant);
                return;
            }
            WalkToCell(ant, f.Access, _furnaceSiteField);
        }

        void PutIntoFurnace(Furnace f, Ant ant)
        {
            byte item = ant.FarmItem;
            bool wasBuilt = f.Built;
            switch (FurnaceNeedOf(item))
            {
                case FurnaceNeed.Stone: f.Stone++; break;
                case FurnaceNeed.Sand: f.Sand++; break;
                case FurnaceNeed.Water: f.Water++; break;
                case FurnaceNeed.Fuel: f.Fuel = true; break;
                case FurnaceNeed.Ore: f.Ore = StoredItems.MaterialOf(item); f.Timer = 0f; break;
            }
            CellMaterial carried = ant.Carried;
            if (item != StoredItems.Water)
                ant.DropTop();
            ant.FarmItem = StoredItems.None;
            Emit(wasBuilt ? SfxId.Drop : SfxId.Build, f.MouthX, f.MouthY);
            if (!wasBuilt)
                EmitFx(FxId.Build, f.MouthX, f.MouthY, carried == CellMaterial.Empty ? CellMaterial.Rock : carried);
            if (!wasBuilt && f.Built)
                FurnacesBuilt++;
            // Sobrou algo na mão (carregadora com carga cheia): segue o caminho de sempre.
            if (ant.CarriedCount > 0)
                StartDelivery(ant);
            else
                ant.State = AntState.Idle;
        }

        /// <summary>Outro forno sem dona que pede o item na mão, o mais perto; null = nenhum.</summary>
        Furnace NearestFurnaceWanting(Ant ant)
        {
            FurnaceNeed need = FurnaceNeedOf(ant.FarmItem);
            Furnace best = null;
            int bestDistance = int.MaxValue;
            foreach (Furnace f in _furnaces)
            {
                if (f.Claimant != null && f.Claimant != ant || f.Need != need)
                    continue;
                int d = Mathf.Max(Mathf.Abs(f.MouthX - ant.X), Mathf.Abs(f.MouthY - ant.Y));
                if (d < bestDistance)
                {
                    best = f;
                    bestDistance = d;
                }
            }
            return best;
        }

        /// <summary>Nenhum forno quer o item: a água fica no chão perto dela; o resto segue o caminho de sempre.</summary>
        void PutBackFurnaceItem(Ant ant)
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

        /// <summary>Forno de um save (versão 35): boca, lado, obra entregue e o que está nele. O relógio não vai.</summary>
        public struct FurnaceRecord
        {
            public int X, Y;
            public byte Side, Stone, Sand, Water;
            public bool Fuel;
            public byte Ore, Bar;
            /// <summary>Versão 52: produtos na boca (0 = save antigo: 1, se houver produto).</summary>
            public byte BarCount;
        }

        public void ExportFurnaces(List<FurnaceRecord> records)
        {
            records.Clear();
            foreach (Furnace f in _furnaces)
                records.Add(f.ToRecord());
        }

        /// <summary>Fornos do save. Os lugares são relidos no passo seguinte: o pronto fica enquanto as células forem sólidas.</summary>
        public void RestoreFurnaces(IReadOnlyList<FurnaceRecord> records)
        {
            _furnaces.Clear();
            if (records != null)
            {
                foreach (FurnaceRecord r in records)
                {
                    if (r.Side > (byte)FurnaceSide.Room || !_grid.InBounds(r.X, r.Y))
                        continue;
                    var ore = (CellMaterial)r.Ore;
                    var bar = (CellMaterial)r.Bar;
                    _furnaces.Add(new Furnace
                    {
                        MouthX = r.X, MouthY = r.Y, Side = (FurnaceSide)r.Side,
                        Stone = Mathf.Min(r.Stone, Furnace.StoneCost), Sand = Mathf.Min(r.Sand, Furnace.SandCost),
                        Water = Mathf.Min(r.Water, Furnace.WaterCost), Fuel = r.Fuel,
                        Ore = WorkshopProduction.IsFurnaceInput(ore) ? ore : CellMaterial.Empty,
                        Bar = WorkshopProduction.IsFurnaceOutput(bar) ? bar : CellMaterial.Empty,
                        BarCount = WorkshopProduction.IsFurnaceOutput(bar)
                            ? Mathf.Clamp(r.BarCount, 1, WorkshopProduction.ConversionYield * YieldScale) : 0,
                    });
                }
            }
            RebuildFurnaceCells();
            _furnaceMarks = _furnaceStructure = -1;
            _furnaceDirty = true;
        }
    }
}
