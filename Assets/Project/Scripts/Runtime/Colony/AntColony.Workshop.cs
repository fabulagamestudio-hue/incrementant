using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Fundição, forja e equipamento (documento 45, REQ-071). As duas salas são pintadas como depósitos
    /// (<see cref="StorageKind.Smelter"/>, <see cref="StorageKind.Forge"/>) e guardam um item por célula. Desde o REQ-114 só os
    /// fornos fundem (<c>AntColony.Furnaces.cs</c>, etapa 3) e só as bigornas forjam, com a ferreira ao lado
    /// (<c>AntColony.Anvils.cs</c>, etapa 4). As formigas fazem a logística: levam minério e serapilheira à fundição, as barras
    /// à forja e os equipamentos aos armazéns, e cada uma busca no armazém o equipamento do papel dela.
    /// Guia: <c>Colony/WorkshopGuide.md</c>.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Segundos de jogo para um forno fundir 1 minério com 1 serapilheira numa barra (suposição do agente).</summary>
        public const float SmeltSeconds = 20f;
        /// <summary>Segundos de jogo para forjar 2 barras do mesmo metal num equipamento (suposição do agente).</summary>
        public const float ForgeSeconds = 30f;

        /// <summary>O pincel da sala está liberado na árvore (documento 49).</summary>
        public bool RoomUnlocked(PaintRoom room) => Effects.RoomUnlocked(room);

        /// <summary>Pincéis do depósito de minério, da fundição, da forja e dos armazéns: só com a câmara comprada (MI, FU, FO, AF, AR).</summary>
        public bool OreStoreUnlocked => Effects.OreStoreUnlocked;
        public bool SmelterUnlocked => Effects.SmelterUnlocked;
        public bool ForgeUnlocked => Effects.ForgeUnlocked;
        public bool ArmoryUnlocked => Effects.ArmoryUnlocked;
        public bool WardrobeUnlocked => Effects.WardrobeUnlocked;

        /// <summary>O que a fundição e a forja produzem (REQ-150), para o ambiente inteiro. Vai para o save (versão 51).</summary>
        public WorkshopProduction Production { get; } = new WorkshopProduction();

        // Itens nas salas, relidos quando os itens guardados mudam (StoreVersion) ou a escolha da produção muda.
        int _workshopVersion = -1, _workshopProductionVersion = -1;
        readonly List<int> _smelterOre = new List<int>();
        readonly List<int> _smelterFuel = new List<int>();
        int _smelterCells;
        // A caminho da fundição neste passo (contados em CountWorkshop).
        int _smelterOreIncoming, _smelterFuelIncoming;
        // Equipamentos guardados por tipo, com o campo que leva a eles (o armazém de ferramentas e armas guarda dois tipos).
        readonly FlowField[] _equipFields = new FlowField[4];
        readonly int[] _equipStock = new int[4];
        readonly int[] _equipTakers = new int[4];
        readonly List<int> _equipSources = new List<int>();
        // Equipamentos ainda na forja (relidos com a sala) e na mão de quem os leva ao armazém (contados no passo).
        readonly int[] _forgeItems = new int[4];
        readonly int[] _equipInFlight = new int[4];

        /// <summary>Barras e equipamentos feitos desde o começo do mapa (não vão para o save).</summary>
        public int BarsSmelted { get; private set; }
        public int ItemsForged { get; private set; }
        /// <summary>Cargas convertidas pelos fornos em terra ou pedra, REQ-151 (não vai para o save).</summary>
        public int FurnaceConversions { get; private set; }
        /// <summary>Pedras quebradas em areia nas bigornas (não vai para o save).</summary>
        public int SandCrushed { get; private set; }

        bool SmelterWantsOre =>
            HasDepot(StorageKind.Smelter) && SmelterRoom &&
            _smelterOre.Count + _smelterOreIncoming < Mathf.Max(1, _smelterCells / 2);

        bool SmelterWantsFuel =>
            HasDepot(StorageKind.Smelter) && SmelterRoom &&
            _smelterFuel.Count + _smelterFuelIncoming < _smelterOre.Count + _smelterOreIncoming + 1;

        bool SmelterRoom => _storeFree[(int)StorageKind.Smelter] - _storeIncoming[(int)StorageKind.Smelter] > 0;

        /// <summary>
        /// Minérios que a fundição ainda aceita além do que está nela, a caminho e na mão de quem acabou de pegar o primeiro
        /// (a carga a mais da fundidora, UCG): o pedido de minério e as células livres.
        /// </summary>
        int SmelterOreRoomLeft =>
            Mathf.Min(Mathf.Max(1, _smelterCells / 2) - _smelterOre.Count - _smelterOreIncoming,
                      _storeFree[(int)StorageKind.Smelter] - _storeIncoming[(int)StorageKind.Smelter]) - 1;

        /// <summary>Minério e serapilheira dentro da fundição são a entrada dela: não são itens soltos.</summary>
        bool IsWorkshopInput(int x, int y, byte item)
        {
            if (_grid.GetStorageRoom(x, y) != StorageKind.Smelter)
                return false;
            CellMaterial m = StoredItems.MaterialOf(item);
            // Minério de outro metal que o escolhido (REQ-150) não é entrada: vira item solto e volta ao depósito de minério.
            return Production.SmeltsOre(m) || m == CellMaterial.Litter;
        }

        void ResetWorkshopCounts()
        {
            _smelterOreIncoming = _smelterFuelIncoming = 0;
            System.Array.Clear(_equipTakers, 0, _equipTakers.Length);
            System.Array.Clear(_equipInFlight, 0, _equipInFlight.Length);
        }

        void CountWorkshop(Ant ant)
        {
            if (ant.State == AntState.TakingStored)
            {
                EquipKind kind = EquipKindOf(ant.StoreUse);
                if (kind != EquipKind.None)
                    _equipTakers[(int)kind]++;
                return;
            }
            EquipKind carried = Equipment.KindOf(ant.Carried);
            if (carried != EquipKind.None)
                _equipInFlight[(int)carried] += ant.CarriedCount;
            if (ant.StoreTarget != StorageKind.Smelter)
                return;
            if (Production.SmeltsOre(ant.Carried))
                _smelterOreIncoming += LoadOf(ant);
            else if (ant.Carried == CellMaterial.Litter)
                _smelterFuelIncoming += LoadOf(ant);
        }

        // ---------------------------------------------------------------- transformação

        void TickWorkshops(float deltaTime)
        {
            // Fornos e bigornas (REQ-114, etapas 3 e 4) trabalham mesmo com a sala apagada: a estrutura pronta fica onde está.
            CollectFurnaces();
            TickFurnaces(deltaTime);
            CollectAnvils();
            TickAnvils(deltaTime);
            // Estações da cozinha (REQ-117), no mesmo molde.
            CollectStoves();
            TickStoves(deltaTime);
            // Camas do hospital (REQ-142): o tratamento das formigas deitadas.
            CollectBeds();
            TickBeds(deltaTime);
            if (HasDepot(StorageKind.Smelter) || HasDepot(StorageKind.Forge))
                ScanWorkshops();
        }

        void ScanWorkshops()
        {
            if (_workshopVersion == _grid.StoreVersion && _workshopProductionVersion == Production.Version)
                return;
            _workshopVersion = _grid.StoreVersion;
            _workshopProductionVersion = Production.Version;
            _smelterOre.Clear();
            _smelterFuel.Clear();
            _smelterCells = 0;
            System.Array.Clear(_forgeItems, 0, _forgeItems.Length);
            RectInt area = _grid.Active;
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if (_grid.GetChunkStorageRoomCount(cx, cy) == 0)
                    continue;
                int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift);
                int x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift);
                int y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    StorageKind room = _grid.GetStorageRoom(x, y);
                    if (room != StorageKind.Smelter && room != StorageKind.Forge)
                        continue;
                    CellMaterial item = StoredItems.MaterialOf(_grid.GetStored(x, y));
                    int index = _grid.ToIndex(x, y);
                    if (room == StorageKind.Smelter)
                    {
                        _smelterCells++;
                        if (Production.SmeltsOre(item))
                            _smelterOre.Add(index);
                        else if (item == CellMaterial.Litter)
                            _smelterFuel.Add(index);
                    }
                    else if (Equipment.IsItem(item))
                        _forgeItems[(int)Equipment.KindOf(item)]++;
                }
            }
        }

        /// <summary>Alguma formiga viva tem o papel (a fundidora e a ferreira mudam o que as outras fazem).</summary>
        bool HasRole(AntRole role) => RoleCensus(role) > 0;

        /// <summary>O tipo de equipamento com mais formigas sem ele, descontado o que já está guardado ou feito; None sem falta.</summary>
        EquipKind MostWantedEquip()
        {
            int needTools = 0, needWeapons = 0, needArmor = 0;
            foreach (Ant ant in _ants)
            {
                if (UsesEquip(ant.Role, EquipKind.Tool) && ant.Tool == CellMaterial.Empty) needTools++;
                if (UsesEquip(ant.Role, EquipKind.Weapon) && ant.Weapon == CellMaterial.Empty) needWeapons++;
                if (UsesEquip(ant.Role, EquipKind.Armor) && ant.Armor == CellMaterial.Empty) needArmor++;
            }
            needTools -= EquipAvailable(EquipKind.Tool);
            needWeapons -= EquipAvailable(EquipKind.Weapon);
            needArmor -= EquipAvailable(EquipKind.Armor);
            if (needTools <= 0 && needWeapons <= 0 && needArmor <= 0)
                return EquipKind.None;
            if (needTools >= needWeapons && needTools >= needArmor)
                return EquipKind.Tool;
            return needWeapons >= needArmor ? EquipKind.Weapon : EquipKind.Armor;
        }

        /// <summary>
        /// Tipo que as bigornas forjam agora (REQ-150): no automático, o que mais falta; com um tipo escolhido, ele, enquanto
        /// faltar para alguma formiga ou o armazém dele tiver vaga (descontado o que já vai para lá e o que está nas bigornas),
        /// para não forjar só para largar no chão. None = nada a forjar.
        /// </summary>
        EquipKind ForgeWanted()
        {
            EquipKind kind = Production.ForgeKind;
            if (kind == EquipKind.None)
                return MostWantedEquip();
            int missing = 0;
            foreach (Ant ant in _ants)
            {
                if (UsesEquip(ant.Role, kind) && EquipOf(ant, kind) == CellMaterial.Empty)
                    missing++;
            }
            if (missing - EquipAvailable(kind) > 0)
                return kind;
            StorageKind room = EquipRoomOf(kind);
            int onAnvils = room == StorageKind.Armory ? AnvilEquip(EquipKind.Tool) + AnvilEquip(EquipKind.Weapon) : AnvilEquip(EquipKind.Armor);
            int free = _storeFree[(int)room] - _storeIncoming[(int)room] - onAnvils;
            return free > 0 ? kind : EquipKind.None;
        }

        static CellMaterial EquipOf(Ant ant, EquipKind kind) =>
            kind == EquipKind.Tool ? ant.Tool : kind == EquipKind.Weapon ? ant.Weapon : ant.Armor;

        /// <summary>Equipamentos do tipo já feitos ou em forja: guardados no armazém, na forja, na bigorna ou na mão de quem os leva.</summary>
        int EquipAvailable(EquipKind kind) =>
            _equipStock[(int)kind] + _forgeItems[(int)kind] + _equipInFlight[(int)kind] + AnvilEquip(kind);

        // ---------------------------------------------------------------- logística

        /// <summary>
        /// A fundição busca minério no depósito de minério. Só no automático (REQ-150): a busca pega o minério mais perto, de
        /// qualquer metal, e o de outro metal voltaria ao depósito; com um metal escolhido, os fornos buscam o deles direto.
        /// Nas conversões do REQ-151 a sala não guarda carga: os fornos buscam o pedaço de planta ou a terra nos depósitos.
        /// </summary>
        bool SmelterSuppliesOre => SmelterWantsOre && Production.Recipe == SmeltRecipe.Auto;

        /// <summary>Comum e carregadora ociosas levam minério e serapilheira dos depósitos à fundição, se ela pede.</summary>
        bool TryStartWorkshopSupply(Ant ant)
        {
            if (!HasDepot(StorageKind.Smelter) || !SectionAllows(WorkSection.Furnace, ant))
                return false;
            ScanWorkshops();
            if (SmelterSuppliesOre && TryStartTake(ant, StoreUse.SmelterOre))
                return true;
            return SmelterWantsFuel && TryStartTake(ant, StoreUse.SmelterFuel);
        }

        /// <summary>
        /// Trabalho da fundidora (REQ-114, documento 51): tirar a barra pronta de um forno, carregar um forno vazio, construir um
        /// forno (<see cref="TryStartFurnaceWork"/>) e abastecer a fundição com o minério e a serapilheira dos depósitos. Sem nada
        /// disso, ela faz o trabalho da comum.
        /// </summary>
        bool TrySmelterWork(Ant ant) => TryStartFurnaceWork(ant, load: true, build: true) || TryStartWorkshopSupply(ant);

        /// <summary>
        /// Trabalho da ferreira (REQ-114, documento 51): forjar ao lado de uma bigorna carregada (<see cref="TryStartForging"/>),
        /// carregar uma bigorna com 2 barras do mesmo metal, levar o equipamento pronto ao armazém e construir uma bigorna
        /// (<see cref="TryStartAnvilWork"/>). Sem nada disso, ela faz o trabalho da comum.
        /// </summary>
        bool TrySmithWork(Ant ant) => TryStartForging(ant) || TryStartAnvilWork(ant, load: true, build: true);

        /// <summary>Um forno pede trabalho, ou a fundição pede minério ou serapilheira que o depósito tem: a fundidora emprestada volta ao papel.</summary>
        bool SmelterWorkWaiting
        {
            get
            {
                if (FurnaceWorkWaiting)
                    return true;
                if (!HasDepot(StorageKind.Smelter))
                    return false;
                ScanWorkshops();
                int ore = (int)StorageKind.Ore, litter = (int)StorageKind.Litter;
                return SmelterSuppliesOre && _storeStock[ore] - _storeOutgoing[ore] > 0 ||
                       SmelterWantsFuel && _storeStock[litter] - _storeOutgoing[litter] > 0;
            }
        }

        /// <summary>Destino do minério ou da serapilheira na mão: a fundição, se ela pede. Falso deixa o caminho de sempre.</summary>
        bool TryStartSmelterDelivery(Ant ant)
        {
            if (!HasDepot(StorageKind.Smelter))
                return false;
            ScanWorkshops();
            if (Production.SmeltsOre(ant.Carried) ? SmelterWantsOre : ant.Carried == CellMaterial.Litter && SmelterWantsFuel)
                return TryStartStock(ant, StorageKind.Smelter);
            return false;
        }

        // ---------------------------------------------------------------- equipamento

        /// <summary>Quem usa cada tipo (suposição do agente): ferramenta para escavadora e comum, arma e armadura para as guerreiras.</summary>
        public static bool UsesEquip(AntRole role, EquipKind kind)
        {
            switch (kind)
            {
                case EquipKind.Tool: return role == AntRole.Digger || role == AntRole.Worker;
                case EquipKind.Weapon:
                case EquipKind.Armor: return AntRoles.IsWarrior(role);
                default: return false;
            }
        }

        static EquipKind EquipKindOf(StoreUse use)
        {
            switch (use)
            {
                case StoreUse.EquipTool: return EquipKind.Tool;
                case StoreUse.EquipWeapon: return EquipKind.Weapon;
                case StoreUse.EquipArmor: return EquipKind.Armor;
                default: return EquipKind.None;
            }
        }

        static StoreUse EquipUseOf(EquipKind kind) =>
            kind == EquipKind.Tool ? StoreUse.EquipTool : kind == EquipKind.Weapon ? StoreUse.EquipWeapon : StoreUse.EquipArmor;

        static StorageKind EquipRoomOf(EquipKind kind) => kind == EquipKind.Armor ? StorageKind.Wardrobe : StorageKind.Armory;

        static CellMaterial Equipped(Ant ant, EquipKind kind) =>
            kind == EquipKind.Tool ? ant.Tool : kind == EquipKind.Weapon ? ant.Weapon : ant.Armor;

        /// <summary>Formiga sem o equipamento do papel dela vai buscá-lo no armazém, se há um que ninguém foi buscar.</summary>
        bool TryStartEquip(Ant ant)
        {
            for (EquipKind kind = EquipKind.Tool; kind <= EquipKind.Armor; kind++)
            {
                if (!UsesEquip(ant.Role, kind) || Equipped(ant, kind) != CellMaterial.Empty)
                    continue;
                int k = (int)kind;
                FlowField field = _equipFields[k];
                if (_equipStock[k] - _equipTakers[k] <= 0 || field == null || field.Get(ant.X, ant.Y) == FlowField.Unreachable)
                    continue;
                ReleaseDumpSide(ant);
                ant.State = AntState.TakingStored;
                ant.StoreUse = EquipUseOf(kind);
                ant.StoreTarget = StorageKind.None;
                _equipTakers[k]++;
                UpdateTaking(ant);
                return true;
            }
            return false;
        }

        FlowField EquipField(StoreUse use)
        {
            EquipKind kind = EquipKindOf(use);
            return kind == EquipKind.None ? null : _equipFields[(int)kind];
        }

        /// <summary>
        /// Campos até os equipamentos guardados de cada tipo. Roda logo depois de <see cref="BuildDepotFields"/>, na mesma
        /// rodada: o equipamento guardado no armazém dele é item do tipo do armazém (<see cref="StoredItems.KindOf"/>), então
        /// as origens são as de pegar do armazém filtradas pelo tipo, na mesma ordem da varredura completa de antes
        /// (PerformanceGuide 0.7).
        /// </summary>
        void BuildEquipFields()
        {
            int w = _grid.Width;
            for (EquipKind kind = EquipKind.Tool; kind <= EquipKind.Armor; kind++)
            {
                int k = (int)kind;
                _equipStock[k] = 0;
                StorageKind room = EquipRoomOf(kind);
                if (!HasDepot(room))
                {
                    _equipFields[k]?.Invalidate();
                    continue;
                }
                _equipSources.Clear();
                foreach (int cell in _depotTakeSources[(int)room])
                {
                    if (Equipment.KindOf(StoredItems.MaterialOf(_grid.GetStored(cell % w, cell / w))) == kind)
                        _equipSources.Add(cell);
                }
                _equipStock[k] = _equipSources.Count;
                _equipFields[k] ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_equipFields[k], _equipSources);
            }
            _equipSources.Clear();
        }

        /// <summary>Pega o equipamento do tipo ao lado e o veste. Falso se não há um ao alcance.</summary>
        bool TryPickEquip(Ant ant, int x, int y, byte item)
        {
            EquipKind kind = EquipKindOf(ant.StoreUse);
            CellMaterial material = StoredItems.MaterialOf(item);
            if (Equipment.KindOf(material) != kind || _grid.GetStorageRoom(x, y) != EquipRoomOf(kind))
                return false;
            _grid.SetStored(x, y, StoredItems.None);
            switch (kind)
            {
                case EquipKind.Tool: ant.Tool = material; break;
                case EquipKind.Weapon: ant.Weapon = material; break;
                default: ant.Armor = material; break;
            }
            Emit(SfxId.Equip, ant.X, ant.Y);
            if (x != ant.X)
                ant.FacingX = x > ant.X ? 1 : -1;
            ant.Cooldown = _settings.DropSeconds;
            ant.StoreUse = StoreUse.None;
            ant.State = AntState.Idle;
            return true;
        }

        float ToolFactor(Ant ant) =>
            ant.Tool == CellMaterial.Empty ? 1f : Equipment.ToolTimeFactor(Equipment.TierOf(ant.Tool)) * Effects.SharpToolTime;

        /// <summary>
        /// Fator sobre o tempo de quebrar rocha (pedido do desenvolvedor em 2026-12-07): a ferramenta encurta pelo metal, como na
        /// terra, e a linha ERO encurta mais. Quebrar rocha não gasta a ferramenta.
        /// </summary>
        float ToolRockFactor(Ant ant) =>
            ant.Tool == CellMaterial.Empty ? 1f : Equipment.ToolTimeFactor(Equipment.TierOf(ant.Tool)) * Effects.ToolRockTime;

        /// <summary>Roubo de vida (linha EVA): quem bateu com arma recupera parte do dano que causou.</summary>
        void StealLife(Ant ant, float dealt)
        {
            if (ant == null || ant.Wounds <= 0f || Effects.WeaponLifesteal <= 0f)
                return;
            ant.Wounds = Mathf.Max(0f, ant.Wounds - dealt * Effects.WeaponLifesteal);
        }

        // Equipamento não tem durabilidade (decisão do desenvolvedor em 2026-12-08): fica com a formiga até ela morrer.

        /// <summary>Dano da formiga com a arma.</summary>
        float WeaponFactor(Ant ant) =>
            ant.Weapon == CellMaterial.Empty
                ? 1f
                : Equipment.WeaponDamageFactor(Equipment.TierOf(ant.Weapon)) * Effects.WeaponDamageBoost;

        /// <summary>Dano que a formiga recebe com a armadura.</summary>
        float ArmorFactor(Ant ant) =>
            ant.Armor == CellMaterial.Empty
                ? 1f
                : Equipment.ArmorTakenFactor(Equipment.TierOf(ant.Armor)) * Effects.ArmorTakenBoost;

        /// <summary>A formiga que morre deixa no chão o que vestia.</summary>
        void DropEquipment(Ant ant)
        {
            foreach (CellMaterial item in new[] { ant.Tool, ant.Weapon, ant.Armor })
                if (item != CellMaterial.Empty)
                    DropItemNear(ant.X, ant.Y, StoredItems.Of(item), 128);
            ant.Tool = ant.Weapon = ant.Armor = CellMaterial.Empty;
        }
    }
}
