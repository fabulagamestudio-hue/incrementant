using System;
using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>O que a cama em obra pede agora (um item por vez).</summary>
    public enum BedNeed : byte
    {
        None,
        /// <summary>Obra: pedra (item de rocha).</summary>
        Stone,
        /// <summary>Obra: areia.</summary>
        Sand,
        /// <summary>Obra: 1 nutriente do saldo da rainha, como a dose.</summary>
        Nutrient,
    }

    /// <summary>
    /// Cama do hospital (REQ-142): 3 × 2 células soltas no vão do hospital, como as estações da cozinha
    /// (<see cref="WorkshopSite"/>, <see cref="FurnaceSide.Room"/>). Construída como elas (pedido do desenvolvedor em
    /// 2026-12-07) com <see cref="StoneCost"/> pedras, <see cref="SandCost"/> areia e <see cref="NutrientCost"/> nutriente; só a
    /// pronta recebe corpo, que fica deitado na boca dela.
    /// </summary>
    public sealed class Bed
    {
        /// <summary>Itens da obra (aprovados pelo desenvolvedor em 2026-12-07): 3 pedras, 1 areia e 1 nutriente.</summary>
        public const int StoneCost = 3, SandCost = 1, NutrientCost = 1;

        public int MouthX { get; internal set; }
        public int MouthY { get; internal set; }
        /// <summary>Itens da obra já entregues.</summary>
        public int Stone { get; internal set; }
        public int Sand { get; internal set; }
        public int Nutrient { get; internal set; }
        /// <summary>Corpo deitado na cama; null = livre.</summary>
        public AntCorpse Patient { get; internal set; }
        /// <summary>
        /// Formiga levando um corpo, a dose ou um item da obra para esta cama (recontado a cada passo; não vai para o save).
        /// </summary>
        internal Ant Claimant;

        public bool Built => Stone >= StoneCost && Sand >= SandCost && Nutrient >= NutrientCost;

        public BedNeed Need =>
            Built ? BedNeed.None : Stone < StoneCost ? BedNeed.Stone : Sand < SandCost ? BedNeed.Sand : BedNeed.Nutrient;

        public Vector2Int Mouth => new Vector2Int(MouthX, MouthY);

        /// <summary>Célula do vão acima da cama, de onde a formiga trabalha.</summary>
        public Vector2Int Access => Mouth + WorkshopSite.Normal(FurnaceSide.Room);

        /// <summary>Célula <paramref name="k"/> (0 a 5) da cama: 0-2 a de cima (1 = boca), 3-5 a de baixo.</summary>
        public Vector2Int Cell(int k) => WorkshopSite.Cell(Mouth, FurnaceSide.Room, k);
    }

    /// <summary>
    /// Hospital e médica (REQ-142 e REQ-143, pedido do desenvolvedor em 2026-12-07). O hospital é pintado como a cozinha e
    /// ganha um lugar de cama a cada <see cref="CellsPerBed"/> células de vão, construído como as estações da cozinha (pedra,
    /// areia e 1 nutriente da rainha; a comum e a médica constroem). Com pelo menos uma cama pronta, o corpo da formiga morta em
    /// combate (<see cref="AntCorpse"/>) vai para uma cama livre em vez da rainha; com as camas cheias, fica no chão do
    /// hospital esperando (decisão do desenvolvedor em 2026-12-07) e volta a ser levado quando uma cama vaga. Na cama, o corpo
    /// é tratado como uma larva: recebe <see cref="RaidSettings.HospitalDoses"/> doses de 1 nutriente da rainha (começo, meio e
    /// fim, <see cref="BroodCycle.FeedPoint"/>), só da médica (<see cref="AntState.Treating"/>; sem médica, o corpo espera na
    /// cama), e entre as doses o tratamento anda <see cref="RaidSettings.HospitalTreatSeconds"/> × o ritmo da sala. Na última
    /// dose, a formiga volta viva, do mesmo papel, na frente da cama. Guia: <c>Colony/HospitalGuide.md</c>.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Células de vão do hospital por cama (suposição do agente, como as estações da cozinha).</summary>
        public const int CellsPerBed = 12;

        readonly List<Bed> _beds = new List<Bed>();
        readonly Dictionary<int, Bed> _bedAt = new Dictionary<int, Bed>();
        readonly HashSet<int> _bedCells = new HashSet<int>();
        int _bedMarks = -1, _bedStructure = -1;
        bool _bedDirty = true;
        // Campo até a frente de todas as camas (levar o corpo, levar a dose).
        FlowField _bedField;
        bool _bedFieldIdle = true;
        readonly List<int> _bedSources = new List<int>();
        // Obra: campo até a frente das camas em obra e campos até as pedras (0) e as areias (1) guardadas ou soltas.
        FlowField _bedSiteField;
        bool _bedSiteIdle = true;
        readonly List<int> _bedSiteSources = new List<int>();
        readonly FlowField[] _bedItemFields = new FlowField[2];
        readonly bool[] _bedItemIdle = { true, true };
        readonly List<int>[] _bedItemSources = { new List<int>(), new List<int>() };
        /// <summary><see cref="Ant.FarmItem"/> de quem leva o nutriente da obra (não é item da grade: vai na boca, da rainha).</summary>
        internal const byte BedNutrient = 253;

        /// <summary>Camas do hospital, prontas ou em obra.</summary>
        public IReadOnlyList<Bed> Beds => _beds;

        /// <summary>Camas prontas.</summary>
        public int BuiltBeds
        {
            get
            {
                int n = 0;
                foreach (Bed b in _beds)
                    n += b.Built ? 1 : 0;
                return n;
            }
        }

        /// <summary>Camas terminadas desde o começo do mapa (não vai para o save).</summary>
        public int BedsBuilt { get; private set; }

        /// <summary>Formigas que voltaram do hospital desde o começo do mapa (não vai para o save).</summary>
        public int AntsHealed { get; private set; }

        /// <summary>Uma formiga voltou viva do hospital: o papel e a célula. Inscreva e remova de forma simétrica.</summary>
        public event Action<AntRole, Vector2Int> AntHealed;

        /// <summary>Cama ou lugar de cama que ocupa a célula (null = nenhuma).</summary>
        public Bed BedAt(int x, int y)
        {
            if (!_grid.InBounds(x, y) || !_bedCells.Contains(_grid.ToIndex(x, y)))
                return null;
            foreach (Bed b in _beds)
                for (int k = 0; k < 6; k++)
                    if (b.Cell(k) == new Vector2Int(x, y))
                        return b;
            return null;
        }

        /// <summary>Parte feita do tratamento (0 a 1), para a barra de progresso.</summary>
        public float TreatProgress(AntCorpse c) => Mathf.Clamp01(c.Treated / Mathf.Max(0.01f, TreatDuration));

        /// <summary>Segundos de tratamento: <see cref="RaidSettings.HospitalTreatSeconds"/> × o Repouso (MRP, REQ-144).</summary>
        float TreatDuration => RaidSettings.HospitalTreatSeconds * Effects.TreatTime * WorkshopTimeScale;

        int HospitalDoses => Mathf.Max(1, RaidSettings.HospitalDoses);

        /// <summary>O corpo na cama chegou à próxima dose e espera a médica (o tratamento não anda até lá).</summary>
        public bool NeedsDose(AntCorpse c) =>
            c.Bed != null && c.Doses < HospitalDoses && TreatProgress(c) >= BroodCycle.FeedPoint(c.Doses, HospitalDoses) - 1e-4f;

        /// <summary>Há cama pronta alcançável: os corpos vão para o hospital em vez da rainha.</summary>
        bool HospitalOpen => _beds.Count > 0 && !_bedFieldIdle;

        /// <summary>Corpo deitado no chão do hospital, esperando cama (só enquanto o hospital tem cama).</summary>
        bool WaitsInHospital(AntCorpse c) =>
            c.Bed == null && HospitalOpen && _grid.GetStorageRoom(c.X, c.Y) == StorageKind.Hospital;

        /// <summary>Alguma cama está livre e sem ninguém trazendo corpo para ela.</summary>
        bool FreeBedOpen
        {
            get
            {
                foreach (Bed b in _beds)
                    if (b.Built && b.Patient == null && b.Claimant == null)
                        return true;
                return false;
            }
        }

        // ---------------------------------------------------------------- lugares

        /// <summary>
        /// Relê as camas quando a pintura ou o terreno mudam, como <see cref="CollectStoves"/>: a pronta fica enquanto as células
        /// forem vão (mesmo com o hospital apagado, como as outras estruturas); a em obra sai se deixar de caber ou passar da conta.
        /// </summary>
        void CollectBeds()
        {
            if (_grid.MarkVersion == _bedMarks && _grid.StructureVersion == _bedStructure)
                return;
            _bedMarks = _grid.MarkVersion;
            _bedStructure = _grid.StructureVersion;

            int cap = CollectRoomFronts(StorageKind.Hospital) / CellsPerBed;
            int built = BuiltBeds, unbuiltKept = 0;
            for (int i = _beds.Count - 1; i >= 0; i--)
            {
                Bed b = _beds[i];
                bool keep = b.Built
                    ? StructureStands(b.Mouth, FurnaceSide.Room)
                    : IsStructureSpot(b.Mouth, FurnaceSide.Room, StorageKind.Hospital, ignoreTaken: true);
                if (keep && !b.Built && built + ++unbuiltKept > cap)
                    keep = false;
                if (!keep)
                    RemoveBed(i);
            }
            RebuildBedCells();

            CutRoomSites(StorageKind.Hospital, _beds.Count, cap, AddBedSite);
            _furnaceFronts.Clear();
        }

        void AddBedSite(Vector2Int mouth)
        {
            var b = new Bed { MouthX = mouth.x, MouthY = mouth.y };
            if (PrebuiltWorkshops)
            {
                b.Stone = Bed.StoneCost;
                b.Sand = Bed.SandCost;
                b.Nutrient = Bed.NutrientCost;
                BedsBuilt++;
            }
            _beds.Add(b);
            AddBedCells(b);
            _bedDirty = true;
            ClearStructureCells(mouth);
        }

        void AddBedCells(Bed b)
        {
            _bedAt[_grid.ToIndex(b.MouthX, b.MouthY)] = b;
            for (int k = 0; k < 6; k++)
            {
                Vector2Int c = b.Cell(k);
                if (_grid.InBounds(c.x, c.y))
                    _bedCells.Add(_grid.ToIndex(c.x, c.y));
            }
        }

        void RebuildBedCells()
        {
            _bedAt.Clear();
            _bedCells.Clear();
            foreach (Bed b in _beds)
                AddBedCells(b);
        }

        /// <summary>
        /// Tira a cama; o corpo deitado nela cai no chão e guarda o tratamento feito. A obra entregue volta: pedra e areia no chão,
        /// o nutriente ao saldo da rainha (de onde saiu).
        /// </summary>
        void RemoveBed(int index)
        {
            Bed b = _beds[index];
            _beds.RemoveAt(index);
            Vector2Int at = b.Access;
            if (!_grid.InBounds(at.x, at.y))
                at = b.Mouth;
            if (PrebuiltWorkshops)
                b.Stone = b.Sand = b.Nutrient = 0; // a obra veio pronta: não devolve material
            for (int i = 0; i < b.Stone; i++)
                DropItemNear(at.x, at.y, StoredItems.Of(CellMaterial.Rock), 128);
            for (int i = 0; i < b.Sand; i++)
                DropItemNear(at.x, at.y, StoredItems.Sand, 128);
            Nutrients += b.Nutrient;
            if (b.Patient != null)
            {
                b.Patient.Bed = null;
                b.Patient = null;
                _raidDirty = true;
            }
            _bedDirty = true;
        }

        // ---------------------------------------------------------------- campos

        bool BedStale => _bedDirty;

        /// <summary>
        /// Campos das camas (etapa dos depósitos): até a frente das prontas (corpo e dose), até a frente das em obra e até as
        /// pedras e areias que a obra pede.
        /// </summary>
        void BuildBedFields()
        {
            CollectBeds();
            _bedDirty = false;
            _bedSources.Clear();
            _bedSiteSources.Clear();
            var wanted = new bool[2];
            foreach (Bed b in _beds)
            {
                Vector2Int at = b.Access;
                if (!_grid.InBounds(at.x, at.y) || !_walkability.IsWalkable(at.x, at.y))
                    continue;
                if (b.Built)
                {
                    _bedSources.Add(_grid.ToIndex(at.x, at.y));
                    continue;
                }
                _bedSiteSources.Add(_grid.ToIndex(at.x, at.y));
                wanted[0] |= b.Need == BedNeed.Stone;
                wanted[1] |= b.Need == BedNeed.Sand;
            }
            BuildBedSiteFields(wanted);
            if (_bedSources.Count == 0)
            {
                if (!_bedFieldIdle)
                {
                    _bedField.Invalidate();
                    _bedFieldIdle = true;
                    _raidDirty = true; // os corpos voltam a ir para a rainha
                }
                return;
            }
            if (_bedFieldIdle)
                _raidDirty = true;
            _bedFieldIdle = false;
            _bedField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            UpdateField(_bedField, _bedSources);
        }

        /// <summary>Campo até a frente das camas em obra e, com ele, os campos das pedras e das areias que elas pedem.</summary>
        void BuildBedSiteFields(bool[] wanted)
        {
            if (_bedSiteSources.Count == 0)
            {
                if (!_bedSiteIdle)
                {
                    _bedSiteField.Invalidate();
                    _bedSiteIdle = true;
                }
            }
            else
            {
                _bedSiteIdle = false;
                _bedSiteField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_bedSiteField, _bedSiteSources);
            }
            for (int k = 0; k < 2; k++)
                _bedItemSources[k].Clear();
            if (!_bedSiteIdle && (wanted[0] || wanted[1]))
            {
                CollectBedItems(wanted);
                // A pedra e a areia do monte de fora também servem (pedido do desenvolvedor em 2026-12-12).
                AddPileSources(BedItemIndex, wanted, _bedItemSources);
            }
            for (int k = 0; k < 2; k++)
            {
                List<int> sources = _bedItemSources[k];
                if (!wanted[k] || _bedSiteIdle || sources.Count == 0)
                {
                    if (!_bedItemIdle[k])
                    {
                        _bedItemFields[k].Invalidate();
                        _bedItemIdle[k] = true;
                    }
                    continue;
                }
                _bedItemIdle[k] = false;
                _bedItemFields[k] ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_bedItemFields[k], sources);
                sources.Clear();
            }
        }

        /// <summary>Pedras e areias guardadas ou soltas para a obra (de qualquer lugar, como a obra da estação; fora dos cochos).</summary>
        void CollectBedItems(bool[] wanted)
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
                    int k = BedItemIndex(item);
                    if (k >= 0 && wanted[k] && TakesFarmItem(item, x, y))
                        _bedItemSources[k].Add(_grid.ToIndex(x, y));
                }
            }
        }

        /// <summary>Campo do item da obra (0 pedra, 1 areia); -1 = não serve à cama.</summary>
        static int BedItemIndex(byte item)
        {
            if (item == StoredItems.Sand)
                return 1;
            return item != StoredItems.None && StoredItems.MaterialOf(item) == CellMaterial.Rock ? 0 : -1;
        }

        /// <summary>Campo até o item da obra (pedra ou areia); null sem ele.</summary>
        FlowField BedItemField(byte item)
        {
            int k = BedItemIndex(item);
            return k < 0 || _bedItemIdle[k] ? null : _bedItemFields[k];
        }

        /// <summary>Item que a cama em obra pede (<see cref="BedNutrient"/> para o nutriente; None = pronta).</summary>
        static byte BedItemOf(BedNeed need)
        {
            switch (need)
            {
                case BedNeed.Stone: return StoredItems.Of(CellMaterial.Rock);
                case BedNeed.Sand: return StoredItems.Sand;
                case BedNeed.Nutrient: return BedNutrient;
                default: return StoredItems.None;
            }
        }

        /// <summary>O hospital é alcançável a partir da célula.</summary>
        bool ReachesHospital(int x, int y) => HospitalOpen && _bedField.Get(x, y) != FlowField.Unreachable;

        // ---------------------------------------------------------------- contas do passo

        void ResetBedCounts()
        {
            foreach (Bed b in _beds)
                b.Claimant = null;
        }

        /// <summary>Quem leva corpo, dose ou item da obra para uma cama a reserva (a boca da cama no alvo da formiga).</summary>
        void CountBed(Ant ant)
        {
            if (ant.State != AntState.Treating && ant.State != AntState.CarryingAntCorpse && ant.State != AntState.TendingBed &&
                !(ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.HospitalBed) &&
                !(ant.State == AntState.Dismembering && ant.BedTransfer))
                return;
            if (!_grid.InBounds(ant.TargetX, ant.TargetY) || !_bedAt.TryGetValue(_grid.ToIndex(ant.TargetX, ant.TargetY), out Bed b))
                return;
            if (b.Claimant == null)
                b.Claimant = ant;
        }

        // ---------------------------------------------------------------- levar o corpo

        /// <summary>
        /// Leva o corpo à cama livre mais perto. Sem cama livre, entra no hospital e larga o corpo no chão dele, onde espera uma
        /// cama vagar. Devolve false quando o hospital não serve (sem cama ou sem caminho): o corpo segue para a rainha.
        /// </summary>
        bool CarryAntCorpseToHospital(Ant ant, AntCorpse corpse)
        {
            if (!ReachesHospital(ant.X, ant.Y))
                return false;
            Bed bed = TargetBed(ant);
            if (bed == null)
            {
                ant.TargetX = ant.TargetY = -1;
                if (_grid.GetStorageRoom(ant.X, ant.Y) == StorageKind.Hospital || _bedField.Get(ant.X, ant.Y) == 0)
                {
                    DropAntCorpse(ant);
                    ant.Cooldown = _settings.DropSeconds;
                    Emit(SfxId.Drop, ant.X, ant.Y);
                    return true;
                }
                StepDownhillOrWander(ant, _bedField);
                return true;
            }
            bed.Claimant = ant;
            ant.TargetX = bed.MouthX;
            ant.TargetY = bed.MouthY;
            if (!NearCell(ant, bed.Mouth))
            {
                WalkToCell(ant, bed.Access, _bedField);
                return true;
            }
            LayInBed(ant, corpse, bed);
            return true;
        }

        /// <summary>A cama pronta que a formiga já escolheu, se ainda está livre para ela; senão, a livre mais perto sem dona.</summary>
        Bed TargetBed(Ant ant)
        {
            if (_grid.InBounds(ant.TargetX, ant.TargetY) && _bedAt.TryGetValue(_grid.ToIndex(ant.TargetX, ant.TargetY), out Bed mine) &&
                mine.Built && mine.Patient == null && (mine.Claimant == null || mine.Claimant == ant))
                return mine;
            Bed best = null;
            int bestDistance = int.MaxValue;
            foreach (Bed b in _beds)
            {
                if (!b.Built || b.Patient != null || b.Claimant != null && b.Claimant != ant)
                    continue;
                int d = Mathf.Max(Mathf.Abs(b.MouthX - ant.X), Mathf.Abs(b.MouthY - ant.Y));
                if (d < bestDistance)
                {
                    best = b;
                    bestDistance = d;
                }
            }
            return best;
        }

        void StepDownhillOrWander(Ant ant, FlowField field)
        {
            if (!StepDownhill(ant, field))
                Wander(ant);
        }

        /// <summary>Deita o corpo na cama: ele fica na boca dela até a formiga voltar.</summary>
        void LayInBed(Ant ant, AntCorpse corpse, Bed bed)
        {
            ant.CarriedAntCorpse = null;
            ant.State = AntState.Idle;
            ant.TargetX = ant.TargetY = -1;
            ant.Cooldown = _settings.DropSeconds;
            if (bed.MouthX != ant.X)
                ant.FacingX = bed.MouthX > ant.X ? 1 : -1;
            corpse.Carrier = null;
            corpse.Bed = bed;
            bed.Patient = corpse;
            bed.Claimant = null;
            corpse.Body.X = bed.MouthX;
            corpse.Body.Y = bed.MouthY;
            SnapVisual(corpse.Body);
            Emit(SfxId.Drop, bed.MouthX, bed.MouthY);
            _raidDirty = true;
        }

        // ---------------------------------------------------------------- do chão para a cama (KI-099)

        /// <summary>
        /// Quem retira corpos, com uma cama livre sem dona e um corpo esperando no chão do hospital: reserva a cama e vai buscar
        /// o corpo por um caminho próprio (<see cref="Ant.BedTransfer"/>), uma formiga por cama. Os corpos do chão ficam fora do
        /// campo do combate; antes, cada cama que vagava virava a fila inteira para o hospital e a seguinte ocupada a virava de
        /// volta (relato do desenvolvedor em 2026-12-10, quicksave com 230 corpos no chão).
        /// </summary>
        bool TryStartBedTransfer(Ant ant)
        {
            if (!HospitalOpen || _bedField.Get(ant.X, ant.Y) == FlowField.Unreachable || !FreeBedOpen)
                return false;
            if (WaitingCorpseNearest(ant.X, ant.Y) == null)
                return false;
            Bed bed = TargetBed(ant);
            if (bed == null)
                return false;
            bed.Claimant = ant;
            ant.TargetX = bed.MouthX;
            ant.TargetY = bed.MouthY;
            ant.State = AntState.Dismembering;
            ant.Biting = false;
            ant.BedTransfer = true;
            UpdateBedTransfer(ant);
            return true;
        }

        /// <summary>Vai ao corpo que espera mais perto, morde como no desmembramento e o leva à cama reservada.</summary>
        void UpdateBedTransfer(Ant ant)
        {
            _bedAt.TryGetValue(_grid.InBounds(ant.TargetX, ant.TargetY) ? _grid.ToIndex(ant.TargetX, ant.TargetY) : -1, out Bed b);
            AntCorpse corpse = WaitingCorpseNearest(ant.X, ant.Y);
            if (b == null || !b.Built || b.Patient != null || b.Claimant != null && b.Claimant != ant || corpse == null ||
                _bedField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                LeaveBedTransfer(ant);
                return;
            }
            b.Claimant = ant;
            bool near = Mathf.Abs(corpse.X - ant.X) <= 1 && Mathf.Abs(corpse.Y - ant.Y) <= 1;
            if (ant.Biting)
            {
                ant.Biting = false;
                if (near)
                {
                    // A cama segue no alvo: CarryAntCorpseToHospital a reconhece como dela (TargetBed).
                    ant.BedTransfer = false;
                    corpse.Carrier = ant;
                    ant.CarriedAntCorpse = corpse;
                    ant.State = AntState.CarryingAntCorpse;
                    _raidDirty = true;
                    return;
                }
            }
            if (near)
            {
                ant.Biting = true;
                ant.DigX = corpse.X;
                ant.DigY = corpse.Y;
                if (corpse.X != ant.X)
                    ant.FacingX = corpse.X > ant.X ? 1 : -1;
                ant.Cooldown = RaidSettings.DismemberSeconds;
                return;
            }
            WalkToCell(ant, new Vector2Int(corpse.X, corpse.Y), _bedField);
        }

        void LeaveBedTransfer(Ant ant)
        {
            ant.BedTransfer = false;
            ant.Biting = false;
            ant.State = AntState.Idle;
            ant.TargetX = ant.TargetY = -1;
            Hold(ant);
        }

        /// <summary>O corpo no chão do hospital, sem ninguém levando, mais perto da célula (xadrez); null se não há.</summary>
        AntCorpse WaitingCorpseNearest(int x, int y)
        {
            AntCorpse best = null;
            int bestDistance = int.MaxValue;
            foreach (AntCorpse c in _antCorpses)
            {
                if (c.Carrier != null || c.Eating || !WaitsInHospital(c))
                    continue;
                int d = Mathf.Max(Mathf.Abs(c.X - x), Mathf.Abs(c.Y - y));
                if (d < bestDistance)
                {
                    best = c;
                    bestDistance = d;
                }
            }
            return best;
        }

        // ---------------------------------------------------------------- tratamento

        /// <summary>
        /// Depois das formigas: o corpo na cama que não espera dose anda no tratamento; com todas as doses e o tempo cheio, a
        /// formiga volta viva, do mesmo papel, na frente da cama.
        /// </summary>
        void TickBeds(float deltaTime)
        {
            foreach (Bed b in _beds)
            {
                AntCorpse c = b.Patient;
                if (c == null)
                    continue;
                if (c.Body.X != b.MouthX || c.Body.Y != b.MouthY)
                {
                    c.Body.X = b.MouthX;
                    c.Body.Y = b.MouthY;
                    SnapVisual(c.Body);
                }
                if (NeedsDose(c))
                    continue;
                if (c.Doses >= HospitalDoses && TreatProgress(c) >= 1f)
                {
                    Heal(b);
                    continue;
                }
                Vector2Int at = b.Access;
                c.Treated += deltaTime * (_grid.InBounds(at.x, at.y) ? RoomRate(at.x, at.y) : 1f); // REQ-110: sala incompleta
            }
        }

        /// <summary>A formiga da cama volta viva: sai da cama na célula da frente e a cama vaga (os corpos que esperam são levados).</summary>
        void Heal(Bed b)
        {
            AntCorpse c = b.Patient;
            b.Patient = null;
            c.Bed = null;
            _antCorpses.Remove(c);
            Vector2Int at = b.Access;
            if (!_grid.InBounds(at.x, at.y))
                at = b.Mouth;
            Ant ant = SpawnAt(c.Role, at.x, at.y);
            ant.FacingX = c.Body.FacingX;
            AntsHealed++;
            Emit(SfxId.Build, b.MouthX, b.MouthY);
            AntHealed?.Invoke(c.Role, at);
            _raidDirty = true;
        }

        /// <summary>A médica vai dar a dose ao corpo que espera, o mais perto, sem outra médica indo (<see cref="AntState.Treating"/>).</summary>
        bool TryStartTreating(Ant ant)
        {
            if (_beds.Count == 0 || _bedFieldIdle || Recalled || _bedField.Get(ant.X, ant.Y) == FlowField.Unreachable ||
                !SectionAllows(WorkSection.Hospital, ant))
                return false;
            Bed best = null;
            int bestDistance = int.MaxValue;
            foreach (Bed b in _beds)
            {
                if (b.Claimant != null || b.Patient == null || !NeedsDose(b.Patient))
                    continue;
                int d = Mathf.Max(Mathf.Abs(b.MouthX - ant.X), Mathf.Abs(b.MouthY - ant.Y));
                if (d < bestDistance)
                {
                    best = b;
                    bestDistance = d;
                }
            }
            if (best == null)
                return false;
            ReleaseDumpSide(ant);
            best.Claimant = ant;
            ant.TargetX = best.MouthX;
            ant.TargetY = best.MouthY;
            ant.HoldsFood = false;
            ant.Interacting = false;
            ant.State = AntState.Treating;
            UpdateTreating(ant);
            return true;
        }

        /// <summary>
        /// Levando a dose (como a mamada da larva, <see cref="UpdateFeedingBrood"/>): vai até a rainha e pega 1 nutriente do
        /// saldo, leva até a cama e dá a dose. Corpo que saiu da cama ou já não espera dose: o nutriente volta à rainha.
        /// </summary>
        void UpdateTreating(Ant ant)
        {
            _bedAt.TryGetValue(_grid.InBounds(ant.TargetX, ant.TargetY) ? _grid.ToIndex(ant.TargetX, ant.TargetY) : -1, out Bed b);
            if (b == null || b.Patient == null || !NeedsDose(b.Patient) || b.Claimant != null && b.Claimant != ant || Recalled)
            {
                LeaveTreating(ant);
                return;
            }
            b.Claimant = ant;
            if (!ant.HoldsFood)
            {
                if (!ReferenceEquals(ant, Queen) && (Mathf.Abs(ant.X - Queen.X) > 2 || Mathf.Abs(ant.Y - Queen.Y) > 2))
                {
                    ant.Interacting = false;
                    WalkHomeTowards(ant, Queen.X, Queen.Y);
                    return;
                }
                if (Nutrients < 1)
                {
                    Hold(ant); // espera ao lado da rainha até ela ter nutriente
                    return;
                }
                Nutrients -= 1;
                EmitSpent(1);
                ant.HoldsFood = true;
                ant.Cooldown = _settings.DropSeconds;
                return;
            }
            if (!NearCell(ant, b.Mouth))
            {
                ant.Interacting = false;
                if (_bedFieldIdle || _bedField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                {
                    LeaveTreating(ant);
                    return;
                }
                WalkToCell(ant, b.Access, _bedField);
                return;
            }
            b.Patient.Doses++;
            ant.HoldsFood = false;
            // REQ-144: a dose econômica (MDE) sai de graça; o nutriente volta ao saldo da rainha na entrega, para que a
            // dose abandonada no caminho (ReturnFood) não crie nutriente.
            if (Effects.FreeDoseChance > 0f && _rng.NextDouble() < Effects.FreeDoseChance)
                Nutrients += 1;
            if (b.MouthX != ant.X)
                ant.FacingX = b.MouthX > ant.X ? 1 : -1;
            ant.Interacting = false;
            ant.State = AntState.Idle;
            ant.TargetX = ant.TargetY = -1;
            ant.Cooldown = _settings.CarePauseSeconds;
            b.Claimant = null;
            Emit(SfxId.Drop, b.MouthX, b.MouthY);
        }

        void LeaveTreating(Ant ant)
        {
            ReturnFood(ant);
            ant.Interacting = false;
            ant.State = AntState.Idle;
            ant.TargetX = ant.TargetY = -1;
            Hold(ant);
        }

        /// <summary>
        /// Trabalho da médica: dar as doses e construir as camas (<see cref="TryStartBedWork"/>). Levar os corpos ela faz como
        /// quem retira corpos (<see cref="AntRoles.ClearsCorpses"/>).
        /// </summary>
        bool TryMedicWork(Ant ant) => TryStartTreating(ant) || TryStartBedWork(ant);

        /// <summary>Algum corpo na cama espera dose sem médica indo, ou uma cama em obra pede item: a médica emprestada volta ao papel.</summary>
        bool MedicWorkWaiting
        {
            get
            {
                if (!_bedFieldIdle)
                    foreach (Bed b in _beds)
                        if (b.Claimant == null && b.Patient != null && NeedsDose(b.Patient))
                            return true;
                return BedWorkWaiting;
            }
        }

        /// <summary>Corpos na cama esperando a médica (o aviso sem médica).</summary>
        public int PatientsWaitingDose
        {
            get
            {
                int n = 0;
                foreach (Bed b in _beds)
                    if (b.Patient != null && NeedsDose(b.Patient))
                        n++;
                return n;
            }
        }

        /// <summary>Corpos no chão do hospital esperando cama.</summary>
        public int PatientsWaitingBed
        {
            get
            {
                int n = 0;
                foreach (AntCorpse c in _antCorpses)
                    if (c.Carrier == null && WaitsInHospital(c))
                        n++;
                return n;
            }
        }

        // ---------------------------------------------------------------- obra das camas

        /// <summary>
        /// A comum e a médica constroem as camas (pedido do desenvolvedor em 2026-12-07: "as camas precisam ser construídas igual
        /// os outros recursos"): pega o pedido de uma cama em obra sem dona, a mais adiantada e, no empate, a mais perto. Pedra e
        /// areia vêm guardadas ou soltas; o nutriente sai do saldo da rainha, como a dose. Só com a seção Hospital liberada.
        /// Várias camas sobem ao mesmo tempo, cada uma com um item por vez (decisão do desenvolvedor em 2026-12-12, no lugar da
        /// de 2026-12-07 de uma por vez).
        /// </summary>
        bool TryStartBedWork(Ant ant)
        {
            if (_beds.Count == 0 || _bedSiteIdle || Recalled || _bedSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable ||
                !SectionAllows(WorkSection.Hospital, ant))
                return false;
            Bed best = null;
            int bestScore = int.MaxValue;
            foreach (Bed b in _beds)
            {
                if (b.Built || b.Claimant != null || !BedItemReachable(ant, BedItemOf(b.Need)))
                    continue;
                int score = BedScore(b, ant);
                if (score < bestScore)
                {
                    best = b;
                    bestScore = score;
                }
            }
            if (best == null)
                return false;
            byte bestItem = BedItemOf(best.Need);
            ReleaseDumpSide(ant);
            best.Claimant = ant;
            ant.TargetX = best.MouthX;
            ant.TargetY = best.MouthY;
            ant.StoreTarget = StorageKind.None;
            ant.FarmItem = bestItem;
            ant.Interacting = false;
            if (bestItem == BedNutrient)
            {
                ant.HoldsFood = false;
                ant.State = AntState.TendingBed;
                UpdateTendingBed(ant);
                return true;
            }
            ant.State = AntState.TakingStored;
            ant.StoreUse = StoreUse.HospitalBed;
            UpdateTaking(ant);
            return true;
        }

        /// <summary>Ordem da obra: primeiro a cama mais adiantada (para terminar logo), depois a mais perto da formiga.</summary>
        static int BedScore(Bed b, Ant ant) =>
            -(b.Stone + b.Sand + b.Nutrient) * 100000 + Mathf.Max(Mathf.Abs(b.MouthX - ant.X), Mathf.Abs(b.MouthY - ant.Y));

        /// <summary>O item da obra está ao alcance: pedra e areia pelo campo delas; o nutriente, com saldo na rainha.</summary>
        bool BedItemReachable(Ant ant, byte item)
        {
            if (item == BedNutrient)
                return Nutrients >= 1;
            FlowField field = BedItemField(item);
            return field != null && field.Get(ant.X, ant.Y) != FlowField.Unreachable;
        }

        /// <summary>Alguma cama em obra pede item que existe: a médica emprestada volta ao papel.</summary>
        bool BedWorkWaiting
        {
            get
            {
                if (_bedSiteIdle)
                    return false;
                foreach (Bed b in _beds)
                {
                    if (b.Built || b.Claimant != null)
                        continue;
                    byte item = BedItemOf(b.Need);
                    if (item == BedNutrient ? Nutrients >= 1 : BedItemField(item) != null)
                        return true;
                }
                return false;
            }
        }

        /// <summary>A formiga busca ou leva item para uma cama em obra (conta na seção Hospital).</summary>
        bool IsBedBuildTrip(Ant ant) =>
            _grid.InBounds(ant.TargetX, ant.TargetY) && _bedAt.TryGetValue(_grid.ToIndex(ant.TargetX, ant.TargetY), out Bed b) &&
            !b.Built;

        /// <summary>Pega a pedra ou a areia do pedido (<see cref="TryPickStored"/>): guardada ou solta, fora dos cochos.</summary>
        bool TryPickBedItem(Ant ant, int x, int y, byte item)
        {
            int k = BedItemIndex(item);
            if (k < 0 || k != BedItemIndex(ant.FarmItem) || !TakesFarmItem(item, x, y))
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
            ant.State = AntState.TendingBed;
            return true;
        }

        /// <summary>
        /// Leva o item à cama reservada e o põe na boca. Com <see cref="BedNutrient"/> e a boca vazia, antes vai à rainha e tira
        /// 1 do saldo (como a médica, <see cref="UpdateTreating"/>). A cama que já não o quer troca por outra que queira; sem
        /// nenhuma, o nutriente volta à rainha e o resto segue o caminho de sempre.
        /// </summary>
        void UpdateTendingBed(Ant ant)
        {
            _bedAt.TryGetValue(_grid.InBounds(ant.TargetX, ant.TargetY) ? _grid.ToIndex(ant.TargetX, ant.TargetY) : -1, out Bed b);
            bool valid = b != null && !b.Built && (b.Claimant == null || b.Claimant == ant) && BedItemOf(b.Need) == ant.FarmItem;
            if (!valid)
            {
                b = NearestBedWanting(ant);
                if (b == null)
                {
                    PutBackBedItem(ant);
                    return;
                }
                ant.TargetX = b.MouthX;
                ant.TargetY = b.MouthY;
            }
            b.Claimant = ant;
            if (ant.FarmItem == BedNutrient && !ant.HoldsFood)
            {
                if (!ReferenceEquals(ant, Queen) && (Mathf.Abs(ant.X - Queen.X) > 2 || Mathf.Abs(ant.Y - Queen.Y) > 2))
                {
                    WalkHomeTowards(ant, Queen.X, Queen.Y);
                    return;
                }
                if (Nutrients < 1)
                {
                    PutBackBedItem(ant); // a rainha ficou sem saldo: escolhe outro trabalho
                    return;
                }
                Nutrients -= 1;
                EmitSpent(1);
                ant.HoldsFood = true;
                ant.Cooldown = _settings.DropSeconds;
                return;
            }
            if (NearCell(ant, b.Mouth))
            {
                if (b.MouthX != ant.X)
                    ant.FacingX = b.MouthX > ant.X ? 1 : -1;
                ant.Cooldown = _settings.DropSeconds;
                PutIntoBed(b, ant);
                return;
            }
            if (_bedSiteIdle || _bedSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                PutBackBedItem(ant);
                return;
            }
            WalkToCell(ant, b.Access, _bedSiteField);
        }

        void PutIntoBed(Bed b, Ant ant)
        {
            switch (b.Need)
            {
                case BedNeed.Stone: b.Stone++; break;
                case BedNeed.Sand: b.Sand++; break;
                case BedNeed.Nutrient: b.Nutrient++; break;
            }
            CellMaterial carried = ant.Carried;
            if (ant.FarmItem == BedNutrient)
                ant.HoldsFood = false;
            else
                ant.DropTop();
            ant.FarmItem = StoredItems.None;
            b.Claimant = null;
            _bedDirty = true;
            Emit(SfxId.Build, b.MouthX, b.MouthY);
            EmitFx(FxId.Build, b.MouthX, b.MouthY, carried == CellMaterial.Empty ? CellMaterial.Rock : carried);
            if (b.Built)
            {
                BedsBuilt++;
                _raidDirty = true; // a cama pronta passa a receber os corpos
            }
            // Sobrou algo na mão (carregadora com carga cheia): segue o caminho de sempre.
            if (ant.CarriedCount > 0)
                StartDelivery(ant);
            else
                ant.State = AntState.Idle;
        }

        /// <summary>A cama sem outra dona que pede o item na mão, na ordem de <see cref="BedScore"/>; null = nenhuma.</summary>
        Bed NearestBedWanting(Ant ant)
        {
            Bed best = null;
            int bestScore = int.MaxValue;
            foreach (Bed b in _beds)
            {
                if (b.Built || b.Claimant != null && b.Claimant != ant || BedItemOf(b.Need) != ant.FarmItem)
                    continue;
                int score = BedScore(b, ant);
                if (score < bestScore)
                {
                    best = b;
                    bestScore = score;
                }
            }
            return best;
        }


        /// <summary>Nenhuma cama quer o item: o nutriente volta à rainha; a pedra e a areia seguem o caminho de sempre.</summary>
        void PutBackBedItem(Ant ant)
        {
            ant.FarmItem = StoredItems.None;
            ReturnFood(ant);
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

        /// <summary>
        /// Cama no save: a boca (versão 48) e a obra entregue (versão 49); o corpo deitado vai com os corpos de formiga. A cama
        /// da versão 48 não tinha obra: volta pronta (<see cref="Built"/>).
        /// </summary>
        public struct HospitalBedRecord
        {
            public int X, Y;
            public byte Stone, Sand, Nutrient;

            /// <summary>Cama pronta na boca (saves sem obra e testes).</summary>
            public static HospitalBedRecord Built(int x, int y) => new HospitalBedRecord
            {
                X = x, Y = y, Stone = Bed.StoneCost, Sand = Bed.SandCost, Nutrient = Bed.NutrientCost,
            };
        }

        public void ExportBeds(List<HospitalBedRecord> records)
        {
            records.Clear();
            foreach (Bed b in _beds)
                records.Add(new HospitalBedRecord
                {
                    X = b.MouthX, Y = b.MouthY, Stone = (byte)b.Stone, Sand = (byte)b.Sand, Nutrient = (byte)b.Nutrient,
                });
        }

        /// <summary>Camas do save. Os lugares são relidos no passo seguinte: a pronta fica enquanto as células forem vão.</summary>
        public void RestoreBeds(IReadOnlyList<HospitalBedRecord> records)
        {
            _beds.Clear();
            if (records != null)
                foreach (HospitalBedRecord r in records)
                    if (_grid.InBounds(r.X, r.Y))
                        _beds.Add(new Bed
                        {
                            MouthX = r.X, MouthY = r.Y, Stone = Mathf.Min(r.Stone, Bed.StoneCost),
                            Sand = Mathf.Min(r.Sand, Bed.SandCost), Nutrient = Mathf.Min(r.Nutrient, Bed.NutrientCost),
                        });
            RebuildBedCells();
            _bedMarks = _bedStructure = -1;
            _bedDirty = true;
        }

        /// <summary>Deita de novo o corpo do save na cama cuja boca é a célula dele (null se não há cama livre ali).</summary>
        Bed BedForRestoredCorpse(int x, int y)
        {
            if (!_grid.InBounds(x, y) || !_bedAt.TryGetValue(_grid.ToIndex(x, y), out Bed b) || !b.Built || b.Patient != null)
                return null;
            return b;
        }
    }
}
