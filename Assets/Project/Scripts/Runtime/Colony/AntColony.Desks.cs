using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>O que a carteira em obra pede agora (um item por vez).</summary>
    public enum DeskNeed : byte
    {
        None,
        /// <summary>Obra: pedra (item de rocha).</summary>
        Stone,
        /// <summary>Obra: serapilheira.</summary>
        Litter,
    }

    /// <summary>
    /// Carteira da Escola (REQ-196, etapa 2; documento 53): 3 × 2 células soltas no vão da Escola, como o berço (<see cref="Crib"/>).
    /// Construída com <see cref="StoneCost"/> pedras e <see cref="LitterCost"/> serapilheira; só a pronta recebe aluna,
    /// <see cref="Capacity"/> por carteira (decisões do desenvolvedor em 2026-12-11).
    /// </summary>
    public sealed class Desk
    {
        /// <summary>Itens da obra e vagas (aprovados pelo desenvolvedor em 2026-12-11): 2 pedras, 1 serapilheira, 1 aluna.</summary>
        public const int StoneCost = 2, LitterCost = 1, Capacity = 1;

        public int MouthX { get; internal set; }
        public int MouthY { get; internal set; }
        /// <summary>Itens da obra já entregues.</summary>
        public int Stone { get; internal set; }
        public int Litter { get; internal set; }
        /// <summary>Formiga levando um item da obra para esta carteira (recontado a cada passo; não vai para o save).</summary>
        internal Ant Claimant;
        /// <summary>Aluna sentada ou indo a esta carteira (recontada a cada passo; não vai para o save).</summary>
        internal Ant Student;

        public bool Built => Stone >= StoneCost && Litter >= LitterCost;

        public DeskNeed Need => Built ? DeskNeed.None : Stone < StoneCost ? DeskNeed.Stone : DeskNeed.Litter;

        /// <summary>Tem aluna sentada ou a caminho (para o desenho).</summary>
        public bool Occupied => Student != null;

        public Vector2Int Mouth => new Vector2Int(MouthX, MouthY);

        /// <summary>Célula do vão acima da carteira: de onde a formiga trabalha na obra e onde a aluna fica na aula.</summary>
        public Vector2Int Access => Mouth + WorkshopSite.Normal(FurnaceSide.Room);

        /// <summary>Célula <paramref name="k"/> (0 a 5) da carteira: 0-2 a de cima (1 = boca), 3-5 a de baixo.</summary>
        public Vector2Int Cell(int k) => WorkshopSite.Cell(Mouth, FurnaceSide.Room, k);
    }

    /// <summary>
    /// Carteiras da Escola (REQ-196, etapa 2; documento 53). A Escola ganha um lugar de carteira a cada <see cref="CellsPerDesk"/>
    /// células de vão, cortado como os berços (<see cref="CutRoomSites"/>) e construído como eles, um item por vez em cada carteira
    /// e várias carteiras ao mesmo tempo, pela comum e pela cuidadora com a seção Berçário ligada (a mesma da aula). O posto é
    /// obrigatório: as vagas de aluna passam a ser o menor entre a conta da área e 1 por carteira pronta (<see cref="SchoolSlots"/>),
    /// e a aluna fica na carteira dela durante a aula. Pedra e serapilheira vêm guardadas ou soltas ou, no começo sem depósito,
    /// recém-cavadas, antes do depósito ou do despejo. Guia: <c>Colony/SchoolGuide.md</c>, seção "Carteiras".
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Células de vão da Escola por carteira (como os berços).</summary>
        public const int CellsPerDesk = 12;

        /// <summary>Marca da Escola para o corte dos lugares soltos (<see cref="IsRoomVao"/>), como <see cref="NurseryRoomKind"/>.</summary>
        const StorageKind SchoolRoomKind = (StorageKind)201;

        readonly List<Desk> _desks = new List<Desk>();
        readonly Dictionary<int, Desk> _deskAt = new Dictionary<int, Desk>();
        readonly HashSet<int> _deskCells = new HashSet<int>();
        int _deskMarks = -1, _deskStructure = -1;
        bool _deskDirty = true;
        // Obra: campo até a frente das carteiras em obra e campos até as pedras (0) e as serapilheiras (1) guardadas ou soltas.
        FlowField _deskSiteField;
        bool _deskSiteIdle = true;
        readonly List<int> _deskSiteSources = new List<int>();
        readonly FlowField[] _deskItemFields = new FlowField[2];
        readonly bool[] _deskItemIdle = { true, true };
        readonly List<int>[] _deskItemSources = { new List<int>(), new List<int>() };
        // Alguma carteira em obra pede pedra (0) ou serapilheira (1): a recém-cavada vai a ela antes do depósito ou do despejo.
        readonly bool[] _deskFreshWanted = new bool[2];

        /// <summary>Carteiras da Escola, prontas ou em obra.</summary>
        public IReadOnlyList<Desk> Desks => _desks;

        /// <summary>Carteiras prontas.</summary>
        public int BuiltDesks
        {
            get
            {
                int n = 0;
                foreach (Desk d in _desks)
                    n += d.Built ? 1 : 0;
                return n;
            }
        }

        /// <summary>Carteiras terminadas desde o começo do mapa (não vai para o save).</summary>
        public int DesksBuilt { get; private set; }

        /// <summary>A Escola tem área para aluna, mas nenhuma carteira pronta: nenhuma aluna nova é chamada.</summary>
        public bool SchoolNeedsDesk => SchoolAreaSlots > 0 && BuiltDesks == 0;

        // ---------------------------------------------------------------- lugares

        /// <summary>Relê as carteiras quando a pintura ou o terreno mudam, como <see cref="CollectCribs"/>.</summary>
        void CollectDesks()
        {
            if (_grid.MarkVersion == _deskMarks && _grid.StructureVersion == _deskStructure)
                return;
            _deskMarks = _grid.MarkVersion;
            _deskStructure = _grid.StructureVersion;

            int cap = CollectRoomFronts(SchoolRoomKind) / CellsPerDesk;
            int built = BuiltDesks, unbuiltKept = 0;
            for (int i = _desks.Count - 1; i >= 0; i--)
            {
                Desk d = _desks[i];
                bool keep = d.Built
                    ? StructureStands(d.Mouth, FurnaceSide.Room)
                    : IsStructureSpot(d.Mouth, FurnaceSide.Room, SchoolRoomKind, ignoreTaken: true);
                if (keep && !d.Built && built + ++unbuiltKept > cap)
                    keep = false;
                if (!keep)
                    RemoveDesk(i);
            }
            RebuildDeskCells();

            CutRoomSites(SchoolRoomKind, _desks.Count, cap, AddDeskSite);
            _furnaceFronts.Clear();
        }

        void AddDeskSite(Vector2Int mouth)
        {
            var d = new Desk { MouthX = mouth.x, MouthY = mouth.y };
            if (PrebuiltWorkshops)
            {
                d.Stone = Desk.StoneCost;
                d.Litter = Desk.LitterCost;
                DesksBuilt++;
            }
            _desks.Add(d);
            AddDeskCells(d);
            _deskDirty = true;
            ClearStructureCells(mouth);
        }

        void AddDeskCells(Desk d)
        {
            _deskAt[_grid.ToIndex(d.MouthX, d.MouthY)] = d;
            for (int k = 0; k < 6; k++)
            {
                Vector2Int cell = d.Cell(k);
                if (_grid.InBounds(cell.x, cell.y))
                    _deskCells.Add(_grid.ToIndex(cell.x, cell.y));
            }
        }

        void RebuildDeskCells()
        {
            _deskAt.Clear();
            _deskCells.Clear();
            foreach (Desk d in _desks)
                AddDeskCells(d);
        }

        /// <summary>Tira a carteira; a obra entregue volta ao chão. A aluna que estava nela volta a andar pela sala.</summary>
        void RemoveDesk(int index)
        {
            Desk d = _desks[index];
            _desks.RemoveAt(index);
            if (d.Student != null)
                d.Student.DeskMouth = 0;
            Vector2Int at = d.Access;
            if (!_grid.InBounds(at.x, at.y))
                at = d.Mouth;
            if (PrebuiltWorkshops)
                d.Stone = d.Litter = 0; // a obra veio pronta: não devolve material
            for (int i = 0; i < d.Stone; i++)
                DropItemNear(at.x, at.y, StoredItems.Of(CellMaterial.Rock), 128);
            for (int i = 0; i < d.Litter; i++)
                DropItemNear(at.x, at.y, StoredItems.Litter, 128);
            _deskDirty = true;
        }

        // ---------------------------------------------------------------- campos

        bool DeskStale => _deskDirty;

        /// <summary>Campos das carteiras (etapa dos depósitos): até a frente das em obra e até as pedras e serapilheiras que a obra pede.</summary>
        void BuildDeskFields()
        {
            CollectDesks();
            _deskDirty = false;
            _deskSiteSources.Clear();
            var wanted = new bool[2];
            foreach (Desk d in _desks)
            {
                if (d.Built)
                    continue;
                Vector2Int at = d.Access;
                if (!_grid.InBounds(at.x, at.y) || !_walkability.IsWalkable(at.x, at.y))
                    continue;
                _deskSiteSources.Add(_grid.ToIndex(at.x, at.y));
                wanted[0] |= d.Need == DeskNeed.Stone;
                wanted[1] |= d.Need == DeskNeed.Litter;
            }
            if (_deskSiteSources.Count == 0)
            {
                if (!_deskSiteIdle)
                {
                    _deskSiteField.Invalidate();
                    _deskSiteIdle = true;
                }
            }
            else
            {
                _deskSiteIdle = false;
                _deskSiteField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_deskSiteField, _deskSiteSources);
            }
            for (int k = 0; k < 2; k++)
                _deskItemSources[k].Clear();
            if (!_deskSiteIdle && (wanted[0] || wanted[1]))
            {
                CollectDeskItems(wanted);
                // A pedra do monte de fora também serve (pedido do desenvolvedor em 2026-12-12).
                AddPileSources(DeskItemIndex, wanted, _deskItemSources);
            }
            for (int k = 0; k < 2; k++)
            {
                _deskFreshWanted[k] = wanted[k] && !_deskSiteIdle;
                List<int> sources = _deskItemSources[k];
                if (!wanted[k] || _deskSiteIdle || sources.Count == 0)
                {
                    if (!_deskItemIdle[k])
                    {
                        _deskItemFields[k].Invalidate();
                        _deskItemIdle[k] = true;
                    }
                    continue;
                }
                _deskItemIdle[k] = false;
                _deskItemFields[k] ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_deskItemFields[k], sources);
                sources.Clear();
            }
        }

        /// <summary>Pedras e serapilheiras guardadas ou soltas para a obra (de qualquer lugar, como a obra do berço; fora dos cochos).</summary>
        void CollectDeskItems(bool[] wanted)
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
                    int k = DeskItemIndex(item);
                    if (k >= 0 && wanted[k] && TakesFarmItem(item, x, y))
                        _deskItemSources[k].Add(_grid.ToIndex(x, y));
                }
            }
        }

        /// <summary>Campo do item da obra (0 pedra, 1 serapilheira); -1 = não serve à carteira.</summary>
        static int DeskItemIndex(byte item) =>
            item == StoredItems.Of(CellMaterial.Rock) ? 0 : item == StoredItems.Litter ? 1 : -1;

        /// <summary>Campo até o item da obra (pedra ou serapilheira); null sem ele.</summary>
        FlowField DeskItemField(byte item)
        {
            int k = DeskItemIndex(item);
            return k < 0 || _deskItemIdle[k] ? null : _deskItemFields[k];
        }

        /// <summary>Item que a carteira em obra pede (None = pronta).</summary>
        static byte DeskItemOf(DeskNeed need)
        {
            switch (need)
            {
                case DeskNeed.Stone: return StoredItems.Of(CellMaterial.Rock);
                case DeskNeed.Litter: return StoredItems.Litter;
                default: return StoredItems.None;
            }
        }

        // ---------------------------------------------------------------- contas do passo

        void ResetDeskCounts()
        {
            foreach (Desk d in _desks)
            {
                d.Claimant = null;
                d.Student = null;
            }
        }

        /// <summary>
        /// Quem busca ou leva item da obra para uma carteira a reserva (a boca no alvo da formiga); a aluna na Escola reserva a
        /// carteira dela (<see cref="Ant.DeskMouth"/>).
        /// </summary>
        void CountDesk(Ant ant)
        {
            if (ant.State == AntState.Studying)
            {
                if (ant.DeskMouth > 0 && _deskAt.TryGetValue(ant.DeskMouth - 1, out Desk seat) && seat.Built && seat.Student == null)
                    seat.Student = ant;
                else
                    ant.DeskMouth = 0;
                return;
            }
            if (ant.State != AntState.TendingDesk && !(ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.SchoolDesk))
                return;
            if (!_grid.InBounds(ant.TargetX, ant.TargetY) || !_deskAt.TryGetValue(_grid.ToIndex(ant.TargetX, ant.TargetY), out Desk d))
                return;
            if (d.Claimant == null)
                d.Claimant = ant;
        }

        // ---------------------------------------------------------------- obra das carteiras

        /// <summary>
        /// A comum e a cuidadora constroem as carteiras (documento 53, regras iguais às dos berços): pega o pedido de uma carteira
        /// em obra sem dona, a mais adiantada e, no empate, a mais perto. Várias carteiras sobem ao mesmo tempo, cada uma com um
        /// item por vez. Pedra e serapilheira vêm guardadas ou soltas. Só com a seção Obra das carteiras liberada (REQ-231).
        /// </summary>
        bool TryStartDeskWork(Ant ant)
        {
            if (_desks.Count == 0 || _deskSiteIdle || Recalled || _deskSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable ||
                !SectionAllows(WorkSection.Desks, ant))
                return false;
            Desk best = null;
            int bestScore = int.MaxValue;
            foreach (Desk d in _desks)
            {
                if (d.Built || d.Claimant != null)
                    continue;
                FlowField items = DeskItemField(DeskItemOf(d.Need));
                if (items == null || items.Get(ant.X, ant.Y) == FlowField.Unreachable)
                    continue;
                int score = DeskScore(d, ant);
                if (score < bestScore)
                {
                    best = d;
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
            ant.FarmItem = DeskItemOf(best.Need);
            ant.Interacting = false;
            ant.State = AntState.TakingStored;
            ant.StoreUse = StoreUse.SchoolDesk;
            UpdateTaking(ant);
            return true;
        }

        /// <summary>Ordem da obra: primeiro a carteira mais adiantada (para terminar logo), depois a mais perto da formiga.</summary>
        static int DeskScore(Desk d, Ant ant) =>
            -(d.Stone + d.Litter) * 100000 + Mathf.Max(Mathf.Abs(d.MouthX - ant.X), Mathf.Abs(d.MouthY - ant.Y));

        /// <summary>
        /// A carteira sem dona que aceita o item na mão (<paramref name="need"/>), na ordem de <see cref="DeskScore"/>; a já
        /// reservada pela própria formiga também serve. null = nenhuma.
        /// </summary>
        Desk DeskWanting(Ant ant, DeskNeed need)
        {
            Desk best = null;
            int bestScore = int.MaxValue;
            foreach (Desk d in _desks)
            {
                if (d.Need != need || d.Claimant != null && d.Claimant != ant)
                    continue;
                int score = DeskScore(d, ant);
                if (score < bestScore)
                {
                    best = d;
                    bestScore = score;
                }
            }
            return best;
        }

        /// <summary>Alguma carteira em obra pede item que existe e ninguém o leva: a cuidadora emprestada volta ao papel e a seção pede gente.</summary>
        bool DeskWorkWaiting => DeskWorkCount > 0;

        /// <summary>Carteiras em obra sem dona cujo item existe (guardado ou solto): a demanda da seção.</summary>
        int DeskWorkCount
        {
            get
            {
                if (_deskSiteIdle)
                    return 0;
                int n = 0;
                foreach (Desk d in _desks)
                    if (!d.Built && d.Claimant == null && DeskItemField(DeskItemOf(d.Need)) != null)
                        n++;
                return n;
            }
        }

        /// <summary>
        /// Pedra ou serapilheira recém-cavada na mão (começo sem depósito, como a terra do berço): se uma carteira pede esse item e
        /// ninguém o leva, ele vai para ela antes do depósito ou do despejo.
        /// </summary>
        bool TryStartDeskFresh(Ant ant)
        {
            int k = ant.Carried == CellMaterial.Rock ? 0 : ant.Carried == CellMaterial.Litter ? 1 : -1;
            if (k < 0 || !_deskFreshWanted[k] || _deskSiteIdle || _deskSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable ||
                !SectionAllows(WorkSection.Desks, ant))
                return false;
            Desk d = DeskWanting(ant, k == 0 ? DeskNeed.Stone : DeskNeed.Litter);
            if (d == null)
                return false;
            ReleaseDumpSide(ant);
            StartDeskDelivery(ant, d, k == 0 ? StoredItems.Of(CellMaterial.Rock) : StoredItems.Litter);
            return true;
        }

        /// <summary>Com o item da obra já na mão: reserva a carteira e vai até ela (<see cref="UpdateTendingDesk"/>).</summary>
        void StartDeskDelivery(Ant ant, Desk d, byte item)
        {
            d.Claimant = ant;
            ant.TargetX = d.MouthX;
            ant.TargetY = d.MouthY;
            ant.StoreTarget = StorageKind.None;
            ant.StoreUse = StoreUse.None;
            ant.FarmItem = item;
            ant.Interacting = false;
            ant.ReturningSoil = false;
            ant.State = AntState.TendingDesk;
        }

        /// <summary>Pega a pedra ou a serapilheira do pedido (<see cref="TryPickStored"/>): guardada ou solta, fora dos cochos.</summary>
        bool TryPickDeskItem(Ant ant, int x, int y, byte item)
        {
            int k = DeskItemIndex(item);
            if (k < 0 || k != DeskItemIndex(ant.FarmItem) || !TakesFarmItem(item, x, y))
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
            ant.State = AntState.TendingDesk;
            return true;
        }

        /// <summary>
        /// Leva o item à carteira reservada e o põe na boca. A carteira que já não o quer troca por outra sem dona que queira; sem
        /// nenhuma, o item segue o caminho de sempre (depósito ou despejo).
        /// </summary>
        void UpdateTendingDesk(Ant ant)
        {
            _deskAt.TryGetValue(_grid.InBounds(ant.TargetX, ant.TargetY) ? _grid.ToIndex(ant.TargetX, ant.TargetY) : -1, out Desk d);
            bool valid = d != null && !d.Built && (d.Claimant == null || d.Claimant == ant) &&
                         DeskItemIndex(DeskItemOf(d.Need)) == DeskItemIndex(ant.FarmItem);
            if (!valid)
            {
                d = DeskWanting(ant, DeskItemIndex(ant.FarmItem) == 0 ? DeskNeed.Stone : DeskNeed.Litter);
                if (d == null)
                {
                    PutBackDeskItem(ant);
                    return;
                }
                ant.TargetX = d.MouthX;
                ant.TargetY = d.MouthY;
            }
            d.Claimant = ant;
            if (NearCell(ant, d.Mouth))
            {
                if (d.MouthX != ant.X)
                    ant.FacingX = d.MouthX > ant.X ? 1 : -1;
                ant.Cooldown = _settings.DropSeconds;
                PutIntoDesk(d, ant);
                return;
            }
            if (_deskSiteIdle || _deskSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                PutBackDeskItem(ant);
                return;
            }
            WalkToCell(ant, d.Access, _deskSiteField);
        }

        void PutIntoDesk(Desk d, Ant ant)
        {
            switch (d.Need)
            {
                case DeskNeed.Stone: d.Stone++; break;
                case DeskNeed.Litter: d.Litter++; break;
            }
            CellMaterial carried = ant.Carried;
            ant.DropTop();
            ant.FarmItem = StoredItems.None;
            d.Claimant = null;
            _deskDirty = true;
            Emit(SfxId.Build, d.MouthX, d.MouthY);
            EmitFx(FxId.Build, d.MouthX, d.MouthY, carried == CellMaterial.Empty ? CellMaterial.Rock : carried);
            if (d.Built)
                DesksBuilt++;
            // Sobrou algo na mão (carga cheia): segue o caminho de sempre.
            if (ant.CarriedCount > 0)
                StartDelivery(ant);
            else
                ant.State = AntState.Idle;
        }

        /// <summary>Nenhuma carteira quer o item: ele segue o caminho de sempre.</summary>
        void PutBackDeskItem(Ant ant)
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

        // ---------------------------------------------------------------- aluna na carteira

        /// <summary>
        /// Aluna dentro da Escola: fica na carteira dela (ou pega a pronta e livre mais perto) e vai até a frente dela, onde
        /// espera a aula. Sem carteira livre (alunas de saves de antes da carteira), devolve false e ela anda pela sala como antes.
        /// </summary>
        bool TrySitAtDesk(Ant ant)
        {
            Desk seat = null;
            if (ant.DeskMouth > 0 && _deskAt.TryGetValue(ant.DeskMouth - 1, out Desk own) && own.Built &&
                (own.Student == null || own.Student == ant))
                seat = own;
            if (seat == null)
            {
                int bestDistance = int.MaxValue;
                foreach (Desk d in _desks)
                {
                    if (!d.Built || d.Student != null)
                        continue;
                    int distance = Mathf.Max(Mathf.Abs(d.MouthX - ant.X), Mathf.Abs(d.MouthY - ant.Y));
                    if (distance < bestDistance)
                    {
                        seat = d;
                        bestDistance = distance;
                    }
                }
            }
            if (seat == null)
            {
                ant.DeskMouth = 0;
                return false;
            }
            seat.Student = ant;
            ant.DeskMouth = _grid.ToIndex(seat.MouthX, seat.MouthY) + 1;
            Vector2Int at = seat.Access;
            bool open = _walkability.IsWalkable(at.x, at.y);
            if (ant.X == at.x && ant.Y == at.y || !open && NearCell(ant, at))
            {
                // Sentada: espera a aula olhando para a carteira.
                ant.ClearWalk();
                ant.Cooldown = Mathf.Max(ant.Cooldown, 0.5f);
                return true;
            }
            WalkToCell(ant, at, _schoolField);
            return true;
        }

        // ---------------------------------------------------------------- save

        /// <summary>Carteira no save (versão 59): a boca e a obra entregue.</summary>
        public struct DeskRecord
        {
            public int X, Y;
            public byte Stone, Litter;

            /// <summary>Carteira pronta na boca (testes).</summary>
            public static DeskRecord Built(int x, int y) => new DeskRecord { X = x, Y = y, Stone = Desk.StoneCost, Litter = Desk.LitterCost };
        }

        public void ExportDesks(List<DeskRecord> records)
        {
            records.Clear();
            foreach (Desk d in _desks)
                records.Add(new DeskRecord { X = d.MouthX, Y = d.MouthY, Stone = (byte)d.Stone, Litter = (byte)d.Litter });
        }

        /// <summary>Carteiras do save. Os lugares são relidos no passo seguinte: a pronta fica enquanto as células forem vão.</summary>
        public void RestoreDesks(IReadOnlyList<DeskRecord> records)
        {
            _desks.Clear();
            if (records != null)
                foreach (DeskRecord r in records)
                    if (_grid.InBounds(r.X, r.Y))
                        _desks.Add(new Desk
                        {
                            MouthX = r.X, MouthY = r.Y, Stone = Mathf.Min(r.Stone, Desk.StoneCost), Litter = Mathf.Min(r.Litter, Desk.LitterCost),
                        });
            RebuildDeskCells();
            _deskMarks = _deskStructure = -1;
            _deskDirty = true;
        }
    }
}
