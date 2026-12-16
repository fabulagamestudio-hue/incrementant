using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using Fabula.Incrementant.World;

namespace Fabula.Incrementant.UI
{
    /// <summary>Gravidade de um aviso: dica (explica, não atrapalha), atenção (produz menos) e parado (não produz).</summary>
    public enum AlertLevel : byte { Hint, Warning, Blocked }

    /// <summary>Filtro da aba AMBIENTES (pedido do desenvolvedor em 2026-12-06, contra a poluição visual).</summary>
    public enum AlertRoomCategory : byte { Production, Storage, Waste, Lookout }

    /// <summary>
    /// Ação do botão de um aviso (REQ-206, etapa 6): levar a câmera ao ambiente, escolher o pincel de uma sala ou abrir a tela que
    /// resolve. Quem executa é o <see cref="AntFarmHud"/> (e o <see cref="AlertsPanel"/>, no VER).
    /// </summary>
    public enum AlertAction : byte { None, Focus, Paint, Work, Depots, Routes, Production, Queen, Evolution, EvolutionArea }

    /// <summary>Avisos de um assunto (um ambiente, uma classe, a rainha ou o geral), com a gravidade do pior deles.</summary>
    public sealed class AlertGroup
    {
        public string Title;
        public AlertLevel Worst;
        /// <summary>Categoria do ambiente (só na aba AMBIENTES).</summary>
        public AlertRoomCategory Category;
        public readonly List<AlertLevel> Levels = new List<AlertLevel>();
        public readonly List<string> Lines = new List<string>();
        /// <summary>Ação de cada linha (mesmo índice de <see cref="Lines"/>) e a sala dela (VER e PINTAR).</summary>
        public readonly List<AlertAction> Actions = new List<AlertAction>();
        public readonly List<PaintRoom> Targets = new List<PaintRoom>();
        /// <summary>Ambiente do grupo (só na aba AMBIENTES; <see cref="HasRoom"/> diz se vale).</summary>
        public PaintRoom Room;
        public bool HasRoom;
        internal int Order;

        internal void Clear()
        {
            Title = null;
            Worst = AlertLevel.Hint;
            Category = AlertRoomCategory.Production;
            Levels.Clear();
            Lines.Clear();
            Actions.Clear();
            Targets.Clear();
            HasRoom = false;
        }
    }

    /// <summary>
    /// Avisos da colônia (pedido do desenvolvedor em 2026-12-06): tudo que está incorreto, incompleto ou faltando em cada
    /// ambiente e em cada classe de formiga, para ver por que a forja, a fundição, a cozinha etc. não produzem. Lê o estado de
    /// agora (<see cref="AntColony"/>, inclusive as leituras de <c>AntColony.Alerts.cs</c>) e monta os textos; quem desenha é
    /// o <see cref="AlertsPanel"/>. Regras de cada aviso: <c>HudGuide.md</c>, "Janela de avisos".
    /// </summary>
    public sealed class ColonyAlerts
    {
        /// <summary>Aba AMBIENTES: um grupo por ambiente com aviso, o pior primeiro.</summary>
        public readonly List<AlertGroup> Rooms = new List<AlertGroup>();
        /// <summary>Aba FORMIGAS: geral, rainha e um grupo por classe com aviso, o pior primeiro.</summary>
        public readonly List<AlertGroup> Ants = new List<AlertGroup>();

        /// <summary>
        /// Regiões de marcas que nenhuma formiga alcança (REQ-180), a maior primeiro: um aviso de atenção cada, na aba AMBIENTES,
        /// fora dos grupos (cada uma tem o botão VER PROBLEMA no <see cref="AlertsPanel"/>). Contam em <see cref="RoomCounts"/>.
        /// </summary>
        public readonly List<UnreachableRegion> Unreachable = new List<UnreachableRegion>();

        /// <summary>Contagem por gravidade (índice = <see cref="AlertLevel"/>) de cada aba.</summary>
        public readonly int[] RoomCounts = new int[3], AntCounts = new int[3];

        /// <summary>Avisos de atenção e parados nas duas abas (as dicas não contam): o número do botão AVISOS.</summary>
        public int Problems =>
            RoomCounts[(int)AlertLevel.Warning] + RoomCounts[(int)AlertLevel.Blocked] +
            AntCounts[(int)AlertLevel.Warning] + AntCounts[(int)AlertLevel.Blocked];

        public bool AnyBlocked => RoomCounts[(int)AlertLevel.Blocked] + AntCounts[(int)AlertLevel.Blocked] > 0;

        /// <summary>Ordem dos ambientes na aba (o pior vem primeiro; no empate, esta ordem).</summary>
        static readonly PaintRoom[] RoomOrder =
        {
            PaintRoom.Queen, PaintRoom.Nursery, PaintRoom.Nutrient, PaintRoom.Dew, PaintRoom.Farm, PaintRoom.Kitchen,
            PaintRoom.Smelter, PaintRoom.Forge, PaintRoom.School, PaintRoom.Waste, PaintRoom.WasteLeaves, PaintRoom.WasteDirt,
            PaintRoom.WasteNutrient, PaintRoom.WasteSoil, PaintRoom.NutrientStore, PaintRoom.FoodStore, PaintRoom.BlockStore,
            PaintRoom.WaterStore, PaintRoom.SandStore, PaintRoom.MushroomStore, PaintRoom.LitterStore, PaintRoom.NectarStore,
            PaintRoom.OreStore, PaintRoom.Armory, PaintRoom.Wardrobe, PaintRoom.SoldierPost, PaintRoom.SpitterPost,
        };

        /// <summary>Categoria de um ambiente para o filtro da aba AMBIENTES.</summary>
        public static AlertRoomCategory CategoryOf(PaintRoom room)
        {
            switch (room)
            {
                case PaintRoom.Queen:
                case PaintRoom.Nursery:
                case PaintRoom.Nutrient:
                case PaintRoom.Dew:
                case PaintRoom.Farm:
                case PaintRoom.Kitchen:
                case PaintRoom.Smelter:
                case PaintRoom.Forge:
                case PaintRoom.School:
                    return AlertRoomCategory.Production;
                case PaintRoom.Waste:
                case PaintRoom.WasteLeaves:
                case PaintRoom.WasteDirt:
                case PaintRoom.WasteNutrient:
                case PaintRoom.WasteSoil:
                    return AlertRoomCategory.Waste;
                case PaintRoom.SoldierPost:
                case PaintRoom.SpitterPost:
                    return AlertRoomCategory.Lookout;
                default:
                    return AlertRoomCategory.Storage;
            }
        }

        static readonly WorkSection[] GeneralSections =
        {
            WorkSection.Dig, WorkSection.Build, WorkSection.Fortify, WorkSection.Repair, WorkSection.QueenFeed, WorkSection.Waste,
            WorkSection.Prey, WorkSection.PickItems, WorkSection.Hospital, // o hospital não tem bloco de avisos próprio
        };

        static readonly EquipKind[] EquipKinds = { EquipKind.Tool, EquipKind.Weapon, EquipKind.Armor };

        readonly List<AlertGroup> _pool = new List<AlertGroup>();
        readonly ColonyCensus _census = new ColonyCensus();
        readonly int[] _unfinished = new int[PaintBudget.RoomCount];
        readonly RoomIssue[] _issues = new RoomIssue[PaintBudget.RoomCount];
        readonly int[] _lining = new int[PaintBudget.RoomCount];
        // Formigas sem equipamento por classe e tipo (índice 0 ferramenta, 1 arma, 2 armadura).
        readonly int[,] _withoutEquip = new int[System.Enum.GetValues(typeof(AntRole)).Length, 3];
        readonly System.Text.StringBuilder _join = new System.Text.StringBuilder(128);

        AntColony _colony;
        PixelGrid _grid;
        AlertGroup _group;
        // Ação das linhas que não pedem outra (VER no ambiente pintado, nenhuma nas formigas).
        AlertAction _defaultAction;
        PaintRoom _defaultTarget;
        List<AlertGroup> _target;
        int[] _counts;

        /// <summary>Refaz as duas abas com o estado de agora.</summary>
        public void Build(AntColony colony, PixelGrid grid)
        {
            Recycle(Rooms);
            Recycle(Ants);
            Unreachable.Clear();
            System.Array.Clear(RoomCounts, 0, 3);
            System.Array.Clear(AntCounts, 0, 3);
            if (colony == null || grid == null)
                return;
            _colony = colony;
            _grid = grid;

            _target = Rooms;
            _counts = RoomCounts;
            // Aparece mesmo com o vermelho desligado nas configurações (decisão do desenvolvedor em 2026-12-10).
            Unreachable.Clear();
            foreach (UnreachableRegion region in colony.UnreachableRegions)
                Unreachable.Add(region);
            RoomCounts[(int)AlertLevel.Warning] += Unreachable.Count;
            colony.CountUnfinishedRooms(_unfinished, _issues, _lining);
            for (int i = 0; i < RoomOrder.Length; i++)
                BuildRoom(RoomOrder[i], i);
            Sort(Rooms);

            _target = Ants;
            _counts = AntCounts;
            BuildGeneral();
            BuildQueen();
            CountEquipment();
            AntRole[] roles = AntRoles.All;
            for (int i = 0; i < roles.Length; i++)
                BuildRole(roles[i], 2 + i);
            Sort(Ants);
            _colony = null;
            _grid = null;
        }

        // ------------------------------------------------------------------ grupos

        void Recycle(List<AlertGroup> list)
        {
            _pool.AddRange(list);
            list.Clear();
        }

        void Begin(string title, int order)
        {
            if (_pool.Count > 0)
            {
                _group = _pool[_pool.Count - 1];
                _pool.RemoveAt(_pool.Count - 1);
                _group.Clear();
            }
            else
                _group = new AlertGroup();
            _group.Title = title;
            _group.Order = order;
            _defaultAction = AlertAction.None;
            _defaultTarget = default;
        }

        /// <summary>Fecha o grupo: entra na aba só se tem algum aviso.</summary>
        void End()
        {
            if (_group.Lines.Count > 0)
                _target.Add(_group);
            else
                _pool.Add(_group);
            _group = null;
        }

        void Add(AlertLevel level, string text) => Add(level, text, _defaultAction, _defaultTarget);

        void Add(AlertLevel level, string text, AlertAction action) => Add(level, text, action, _defaultTarget);

        void Add(AlertLevel level, string text, AlertAction action, PaintRoom target)
        {
            if (string.IsNullOrEmpty(text))
                return;
            // PINTAR num ambiente sem área livre abriria um pincel que recusa: a saída é comprar a área daquele ambiente na
            // Evolução, que abre já no nó dela (EvolutionArea, REQ-206 etapa 7).
            if (action == AlertAction.Paint && _colony.PaintBudget.Available(target) <= 0)
                action = AlertAction.EvolutionArea;
            _group.Levels.Add(level);
            _group.Lines.Add(text);
            _group.Actions.Add(action);
            _group.Targets.Add(target);
            if (level > _group.Worst || _group.Lines.Count == 1)
                _group.Worst = level;
            _counts[(int)level]++;
        }

        static void Sort(List<AlertGroup> list) =>
            list.Sort((a, b) => a.Worst != b.Worst ? b.Worst.CompareTo(a.Worst) : a.Order.CompareTo(b.Order));

        // ------------------------------------------------------------------ ambientes

        void BuildRoom(PaintRoom room, int order)
        {
            AntColony colony = _colony;
            bool basic = room == PaintRoom.Queen || room == PaintRoom.Nursery || room == PaintRoom.Nutrient;
            bool painted = colony.PaintBudget.Used(room) > 0 || room == PaintRoom.Nutrient && _grid.NutrientCount > 0;
            if (!painted && !basic && !colony.RoomUnlocked(room))
                return;
            Begin(Loc.T(HudTooltipTexts.RoomNameKey(room)).ToUpperInvariant(), order);
            _group.Category = CategoryOf(room);
            _group.Room = room;
            _group.HasRoom = true;
            // Pintado: VER leva a câmera ao ambiente; sem pintura, PINTAR escolhe o pincel dele.
            _defaultAction = painted ? AlertAction.Focus : AlertAction.Paint;
            _defaultTarget = room;
            if (!painted)
            {
                switch (room)
                {
                    case PaintRoom.Queen: Add(AlertLevel.Blocked, Loc.T("tip.st.queen.paint")); break;
                    case PaintRoom.Nursery: Add(AlertLevel.Blocked, Loc.T("tip.st.nursery.paint")); break;
                    case PaintRoom.Nutrient: Add(AlertLevel.Blocked, Loc.T("tip.st.nutrient.paint")); break;
                    default: Add(AlertLevel.Hint, Loc.T("alerts.room.unpainted")); break;
                }
                End();
                return;
            }

            AddUnfinished(room);
            switch (room)
            {
                case PaintRoom.Queen: QueenRoom(); break;
                case PaintRoom.Nursery: Nursery(); break;
                case PaintRoom.Nutrient: NutrientRoom(); break;
                case PaintRoom.Dew: DewRoom(); break;
                case PaintRoom.Farm: Farm(); break;
                case PaintRoom.School: School(); break;
                case PaintRoom.Smelter: Smelter(); break;
                case PaintRoom.Forge: Forge(); break;
                case PaintRoom.Kitchen: Kitchen(); break;
                case PaintRoom.Waste: WasteArea(WasteMode.RemainsToLeaves, true); break;
                case PaintRoom.WasteLeaves: WasteArea(WasteMode.LeavesToWater, true); break;
                case PaintRoom.WasteDirt: WasteArea(WasteMode.DirtToWater, true); break;
                case PaintRoom.WasteNutrient: WasteArea(WasteMode.LeavesToNutrient, false); break;
                case PaintRoom.WasteSoil: WasteArea(WasteMode.SandWaterToSoil, false); break;
                case PaintRoom.SoldierPost: Post(AntRole.Soldier); break;
                case PaintRoom.SpitterPost: Post(AntRole.Spitter); break;
                default: Depot(PaintBudget.StorageOf(room)); break;
            }
            End();
        }

        /// <summary>Trechos incompletos (REQ-110): produção a 25% ou depósito sem o bônus, com o que falta.</summary>
        void AddUnfinished(PaintRoom room)
        {
            int parts = _unfinished[(int)room];
            if (parts == 0 || RoomLining.IsGuardPost(room) || _colony.UnfinishedRoomRate >= 1f)
                return;
            RoomIssue issues = _issues[(int)room];
            _join.Clear();
            AppendIssue(issues, RoomIssue.NotDug, Loc.T("tip.room.issue.dig"));
            AppendIssue(issues, RoomIssue.Digging, Loc.T("tip.room.issue.digging"));
            AppendIssue(issues, RoomIssue.Lining, Loc.T("tip.room.issue.lining", _lining[(int)room]));
            AppendIssue(issues, RoomIssue.WideEntrance, Loc.T("tip.room.issue.entrance", _colony.MaxEntranceWidth));
            string missing = _join.ToString();
            if (RoomLining.Produces(room))
                Add(AlertLevel.Warning, Loc.T("alerts.room.unfinished", parts,
                                               UnityEngine.Mathf.RoundToInt(_colony.UnfinishedRoomRate * 100f), missing));
            else
                Add(AlertLevel.Hint, Loc.T("alerts.room.unfinished.depot", parts, missing));
        }

        void AppendIssue(RoomIssue issues, RoomIssue flag, string text)
        {
            if ((issues & flag) == 0)
                return;
            if (_join.Length > 0)
                _join.Append("; ");
            _join.Append(text);
        }

        void SectionStopped(WorkSection section, AlertLevel level)
        {
            if (!_colony.Work.IsEnabled(section))
                Add(level, Loc.T("alerts.section.stopped", Loc.T(ColonyPanel.SectionKey(section))), SectionAction(section));
        }

        /// <summary>A seção fica na aba Trabalho ou na aba Depósitos do painel da colônia.</summary>
        static AlertAction SectionAction(WorkSection section) =>
            System.Array.IndexOf(WorkPolicy.Depots, section) >= 0 ? AlertAction.Depots : AlertAction.Work;

        void QueenRoom()
        {
            AntColony colony = _colony;
            if (colony.QueenRoomSize == 0)
                Add(AlertLevel.Blocked, Loc.T("tip.st.queen.dig"));
            else if (!colony.QueenInRoom && !colony.QueenCanReachRoom)
                Add(AlertLevel.Blocked, Loc.T("tip.st.queen.path"));
        }

        void Nursery()
        {
            AntColony colony = _colony;
            if (colony.NurseryNeedsCrib)
                Add(AlertLevel.Blocked, Loc.T("tip.st.nursery.crib", Crib.LeafCost, Crib.SoilCost));
            else if (colony.NurserySlots == 0)
                Add(AlertLevel.Blocked, Loc.T("tip.st.nursery.dig"));
            else if (colony.Breeding == BreedingState.WaitingNursery)
                Add(AlertLevel.Warning, Loc.T("tip.st.breed.nurseryfull"));
            SectionStopped(WorkSection.Nursery, AlertLevel.Blocked);
            if (AnyUnbuilt(colony.Cribs))
                SectionStopped(WorkSection.Cribs, AlertLevel.Blocked);
        }

        static bool AnyUnbuilt(IReadOnlyList<Crib> cribs)
        {
            foreach (Crib c in cribs)
                if (!c.Built)
                    return true;
            return false;
        }

        static bool AnyUnbuilt(IReadOnlyList<Desk> desks)
        {
            foreach (Desk d in desks)
                if (!d.Built)
                    return true;
            return false;
        }

        void NutrientRoom()
        {
            AntColony colony = _colony;
            if (_grid.BedCount == 0)
            {
                if (colony.BedSpots > 0)
                    Add(AlertLevel.Warning, Loc.T("tip.st.nutrient.nobeds", _grid.NutrientCount));
                else
                    Add(AlertLevel.Blocked, Loc.T("tip.st.nutrient.nospot", _grid.NutrientCount));
            }
            else if (colony.HarvestPaused)
                Add(AlertLevel.Hint, Loc.T("tip.st.nutrient.paused"));
            SectionStopped(WorkSection.Garden, AlertLevel.Blocked);
            SectionStopped(WorkSection.Harvest, AlertLevel.Warning);
        }

        void DewRoom()
        {
            AntColony colony = _colony;
            switch (colony.DewState)
            {
                case DewRoomState.Soil: Add(AlertLevel.Warning, Loc.T("tip.st.dew.soil", colony.DewSoilSpots)); break;
                case DewRoomState.Leaf: Add(AlertLevel.Warning, Loc.T("tip.st.dew.leaf", colony.DewLeafSpots)); break;
                case DewRoomState.Stale: Add(AlertLevel.Warning, Loc.T("tip.st.dew.stale", colony.DewStaleCount)); break;
                case DewRoomState.NoSpot: Add(AlertLevel.Blocked, Loc.T("tip.st.dew.nospot")); break;
                case DewRoomState.Full: Add(AlertLevel.Hint, Loc.T("tip.st.dew.full")); break;
            }
            SectionStopped(WorkSection.Dew, AlertLevel.Blocked);
        }

        void Farm()
        {
            AntColony colony = _colony;
            if (colony.StallSites.Count == 0)
                Add(AlertLevel.Blocked, Loc.T("tip.st.farm.nospot", AntColony.CellsPerStall));
            else if (colony.FarmNeedsStall)
                Add(AlertLevel.Blocked, Loc.T("tip.st.farm.stall", AphidStall.SandCost, AphidStall.WaterCost));
            else if (colony.Aphids.Count == 0)
                Add(AlertLevel.Hint, Loc.T("tip.st.farm.breeding", UnityEngine.Mathf.CeilToInt(UnityEngine.Mathf.Max(0f, colony.SecondsToNextAphid))));
            else if (colony.CountOf(AntRole.Farmer) == 0)
                Add(AlertLevel.Warning, Loc.T("tip.st.farm.nofarmer"), AlertAction.Queen);
            SectionStopped(WorkSection.Farm, AlertLevel.Blocked);
        }

        void School()
        {
            AntColony colony = _colony;
            if (colony.SchoolNeedsDesk)
                Add(AlertLevel.Blocked, Loc.T("tip.st.school.desk", Desk.StoneCost, Desk.LitterCost));
            else if (colony.SchoolSlots == 0)
                Add(AlertLevel.Blocked, Loc.T("tip.st.school.noslot"));
            else if (colony.SchoolBlocks > 0 && colony.SchoolTenders == 0)
                Add(AlertLevel.Blocked, Loc.T(colony.SchoolBlocks == 1 ? "tip.st.school.notender.one" : "tip.st.school.notender", colony.SchoolBlocks));
            if (AnyUnbuilt(colony.Desks))
                SectionStopped(WorkSection.Desks, AlertLevel.Blocked);
        }

        void WasteArea(WasteMode mode, bool hasSection)
        {
            if (_colony.WasteSpotsOf(mode) == 0)
                Add(AlertLevel.Warning, Loc.T("tip.st.waste.nospot"));
            if (hasSection)
                SectionStopped(WorkSection.WasteRoom, AlertLevel.Blocked);
            // Pontos de trabalho com seção própria na aba Trabalho (2026-12-10).
            if (mode == WasteMode.LeavesToNutrient)
                SectionStopped(WorkSection.LeafRoom, AlertLevel.Blocked);
            else if (mode == WasteMode.SandWaterToSoil)
                SectionStopped(WorkSection.SoilRoom, AlertLevel.Blocked);
        }

        void Post(AntRole role)
        {
            UpgradeEffectsReadiness(role, out bool ready, out string node);
            if (!ready)
                Add(AlertLevel.Warning, Loc.T("tip.post.noreadiness", Loc.UpgradeName(node)), AlertAction.Evolution);
        }

        void UpgradeEffectsReadiness(AntRole role, out bool ready, out string node)
        {
            ready = role == AntRole.Soldier ? _colony.Effects.SoldierReadiness : _colony.Effects.SpitterReadiness;
            node = role == AntRole.Soldier ? "SPT" : "KPT";
        }

        void Depot(StorageKind kind)
        {
            AntColony colony = _colony;
            int free = colony.DepotFree(kind), stock = colony.DepotStock(kind);
            if (free == 0 && stock == 0)
                Add(AlertLevel.Blocked, Loc.T("tip.st.depot.nospot"));
            else if (free == 0)
                Add(AlertLevel.Warning, Loc.T(_colony.PaintBudget.Available(_group.Room) > 0 ? "alerts.depot.full" : "alerts.depot.full.limit", stock),
                    AlertAction.Paint);
            if (WorkPolicy.TryGetDepotSection(kind, out WorkSection section))
                SectionStopped(section, AlertLevel.Warning);
        }

        // ------------------------------------------------------------------ fundição, forja e cozinha

        /// <summary>Nome do item pedido e de onde ele vem (a segunda frase do aviso de falta).</summary>
        static string ItemName(string item)
        {
            switch (item)
            {
                case "stone": return Loc.T("alerts.item.stone");
                case "sand": return Loc.T("alerts.item.sand");
                case "water": return Loc.T("alerts.item.water");
                case "litter": return Loc.T("alerts.item.litter");
                case "ore": return Loc.T("alerts.item.ore");
                case "food": return Loc.T("alerts.item.food");
                case "dirt": return Loc.T("alerts.item.dirt");
                default: return Loc.T("alerts.item.nutrient");
            }
        }

        string ItemHint(string item)
        {
            if (item == "stone" && !_colony.CanBreakRock(AntRole.Digger) && !_colony.CanBreakRock(AntRole.Worker))
                return Loc.T("alerts.item.stone.locked");
            switch (item)
            {
                case "stone": return Loc.T("alerts.item.stone.hint");
                case "sand": return Loc.T("alerts.item.sand.hint");
                case "water": return Loc.T("alerts.item.water.hint");
                case "litter": return Loc.T("alerts.item.litter.hint");
                case "ore": return Loc.T("alerts.item.ore.hint");
                case "food": return Loc.T("alerts.item.food.hint");
                case "dirt": return Loc.T("alerts.item.dirt.hint");
                default: return Loc.T("alerts.item.nutrient.hint");
            }
        }

        /// <summary>Carga que os fornos pedem na receita escolhida (REQ-151): minério, pedaço de planta ou terra.</summary>
        static string FurnaceLoadItem(SmeltRecipe recipe) =>
            recipe == SmeltRecipe.FoodToDirt ? "food" : recipe == SmeltRecipe.DirtToStone ? "dirt" : "ore";

        /// <summary>Lugares (obra) ou estruturas prontas (carga) pedindo um item que não existe ao alcance.</summary>
        void Missing(bool build, int count, string item)
        {
            if (count <= 0)
                return;
            Add(AlertLevel.Blocked, Loc.T(build ? "alerts.need.build" : "alerts.need.load", count, ItemName(item), ItemHint(item)));
        }

        /// <summary>Avisos comuns às três salas de estruturas: sem lugar, frente bloqueada e obra parada.</summary>
        void Structures(int sites, int built, int noAccess, string kindKey, int cellsPer, AntRole specialist, WorkSection section)
        {
            if (sites == 0)
            {
                Add(AlertLevel.Blocked, Loc.T("alerts.struct.nosite", Loc.T(kindKey), cellsPer));
                return;
            }
            if (noAccess > 0)
                Add(AlertLevel.Warning, Loc.T("alerts.struct.noaccess", noAccess));
            if (built < sites && !_colony.Work.IsEnabled(section) && _colony.CountOf(specialist) == 0)
                Add(AlertLevel.Blocked, Loc.T("alerts.struct.buildstopped", Loc.T(ColonyPanel.SectionKey(section)), Loc.T(AntFarmHud.RoleKey(specialist))),
                    AlertAction.Work);
        }

        void Smelter()
        {
            AntColony colony = _colony;
            int built = 0, noAccess = 0, stone = 0, sand = 0, water = 0, fuel = 0, ore = 0, bars = 0;
            foreach (Furnace f in colony.Furnaces)
            {
                built += f.Built ? 1 : 0;
                FurnaceNeed need = f.Need;
                // Com uma formiga já buscando o item (reservante), o pedido está sendo atendido: não é falta.
                if (need == FurnaceNeed.None || f.Claimant != null)
                    continue;
                if (!colony.CanStandAt(f.Access))
                {
                    noAccess++;
                    continue;
                }
                switch (need)
                {
                    case FurnaceNeed.Stone: stone++; break;
                    case FurnaceNeed.Sand: sand++; break;
                    case FurnaceNeed.Water: water++; break;
                    case FurnaceNeed.Fuel: fuel++; break;
                    case FurnaceNeed.Ore: ore++; break;
                    case FurnaceNeed.Bar: bars++; break;
                }
            }
            Structures(colony.Furnaces.Count, built, noAccess, "alerts.struct.furnace", AntColony.CellsPerFurnace, AntRole.Smelter, WorkSection.Furnace);
            if (!colony.FurnaceItemReachable(FurnaceNeed.Stone)) Missing(true, stone, "stone");
            if (!colony.FurnaceItemReachable(FurnaceNeed.Sand)) Missing(true, sand, "sand");
            if (!colony.FurnaceItemReachable(FurnaceNeed.Water)) Missing(true, water, "water");
            if (!colony.FurnaceItemReachable(FurnaceNeed.Fuel)) Missing(false, fuel, "litter");
            if (!colony.FurnaceItemReachable(FurnaceNeed.Ore)) Missing(false, ore, FurnaceLoadItem(colony.Production.Recipe));
            if (bars > 0 && colony.CountOf(AntRole.Smelter) == 0 && colony.CountOf(AntRole.Worker) == 0)
                Add(AlertLevel.Warning, Loc.T("alerts.furnace.bars", bars));
            if (built > 0 && colony.ForgeUnlocked && !colony.HasDepot(StorageKind.Forge))
                Add(AlertLevel.Warning, Loc.T("alerts.smelter.noforge"), AlertAction.Paint, PaintRoom.Forge);
            if (colony.Furnaces.Count > 0 && colony.CountOf(AntRole.Smelter) == 0)
                Add(AlertLevel.Hint, Loc.T("alerts.smelter.nosmelter"), AlertAction.Queen);
        }

        void Forge()
        {
            AntColony colony = _colony;
            int built = 0, noAccess = 0, stone = 0, ore = 0, water = 0, waitingBars = 0;
            bool barsReachable = false;
            foreach (Anvil a in colony.Anvils)
            {
                built += a.Built ? 1 : 0;
                AnvilNeed need = a.Need;
                // Com uma formiga já buscando o item (reservante), o pedido está sendo atendido: não é falta.
                if (need == AnvilNeed.None || a.Claimant != null)
                    continue;
                if (!colony.CanStandAt(a.Access))
                {
                    noAccess++;
                    continue;
                }
                switch (need)
                {
                    case AnvilNeed.Stone: stone++; break;
                    case AnvilNeed.Ore: ore++; break;
                    case AnvilNeed.Water: water++; break;
                    case AnvilNeed.Bar when colony.Production.ForgeSand && a.Bars == 0:
                        stone++; // conversão em areia: a carga é 1 pedra
                        break;
                    case AnvilNeed.Bar:
                        waitingBars++;
                        // A segunda barra tem de ser do metal da primeira; a primeira, de um metal com 2 ao alcance.
                        if (a.Bars > 0)
                            barsReachable |= colony.AnvilBarsReachable(Equipment.TierOf(a.BarMetal)) > 0;
                        else
                            for (int t = 0; t < Equipment.Tiers; t++)
                                barsReachable |= colony.AnvilBarsReachable(t) >= Anvil.BarsPerItem;
                        break;
                }
            }
            Structures(colony.Anvils.Count, built, noAccess, "alerts.struct.anvil", AntColony.CellsPerAnvil, AntRole.Smith, WorkSection.Anvil);
            if (!colony.AnvilItemReachable(AnvilNeed.Stone)) Missing(true, stone, "stone");
            if (!colony.AnvilItemReachable(AnvilNeed.Ore)) Missing(true, ore, "ore");
            if (!colony.AnvilItemReachable(AnvilNeed.Water)) Missing(true, water, "water");

            // Sem ferreira viva, ninguém carrega nem forja (a comum só constrói as bigornas).
            if (colony.CountOf(AntRole.Smith) == 0)
                Add(AlertLevel.Blocked, Loc.T("alerts.forge.nosmith") + " " + RoleFix(AntRole.Smith), RoleFixAction(AntRole.Smith));
            if (waitingBars > 0)
            {
                if (colony.WantedEquip == EquipKind.None)
                    Add(AlertLevel.Hint, Loc.T("alerts.forge.nowant"), AlertAction.Production);
                else if (!barsReachable)
                    Add(AlertLevel.Blocked, Loc.T("alerts.forge.nobars", colony.AnvilBarsReachable(0), colony.AnvilBarsReachable(1),
                                                  colony.AnvilBarsReachable(2)));
            }
            if (built > 0 && !colony.HasDepot(StorageKind.Armory))
                Add(AlertLevel.Warning, Loc.T("alerts.forge.nostore", Loc.T("brush.armory")), AlertAction.Paint, PaintRoom.Armory);
            if (built > 0 && !colony.HasDepot(StorageKind.Wardrobe))
                Add(AlertLevel.Warning, Loc.T("alerts.forge.nostore", Loc.T("brush.wardrobe")), AlertAction.Paint, PaintRoom.Wardrobe);
        }

        void Kitchen()
        {
            AntColony colony = _colony;
            int built = 0, noAccess = 0, stone = 0, buildSand = 0, buildWater = 0, sand = 0, water = 0, nutrient = 0;
            int sandOff = 0, waterOff = 0;
            foreach (Stove s in colony.Stoves)
            {
                built += s.Built ? 1 : 0;
                StoveNeed need = s.Need;
                if (need == StoveNeed.None || need == StoveNeed.Cook || s.Claimant != null)
                    continue;
                if (!colony.CanStandAt(s.Access))
                {
                    noAccess++;
                    continue;
                }
                bool allowed = colony.StoveNeedAllowed(need);
                switch (need)
                {
                    case StoveNeed.BuildStone: stone++; break;
                    case StoveNeed.BuildSand: buildSand++; break;
                    case StoveNeed.BuildWater: buildWater++; break;
                    case StoveNeed.Sand: if (allowed) sand++; else sandOff++; break;
                    case StoveNeed.Water: if (allowed) water++; else waterOff++; break;
                    case StoveNeed.Nutrient: nutrient++; break;
                }
            }
            Structures(colony.Stoves.Count, built, noAccess, "alerts.struct.stove", AntColony.CellsPerStove, AntRole.Cook, WorkSection.Kitchen);
            if (!colony.StoveItemReachable(StoveNeed.BuildStone)) Missing(true, stone, "stone");
            if (!colony.StoveItemReachable(StoveNeed.BuildSand)) Missing(true, buildSand, "sand");
            if (!colony.StoveItemReachable(StoveNeed.BuildWater)) Missing(true, buildWater, "water");

            // Destinos (aba DESTINOS do painel da colônia): sem a cozinha na lista, a estação não recebe o item.
            if (!colony.KitchenGetsNutrient)
                Add(AlertLevel.Blocked, Loc.T(colony.Routing.IsEnabled(RouteTarget.Kitchen) ? "alerts.kitchen.route.queen" : "alerts.kitchen.route.off"),
                    AlertAction.Routes);
            else if (!colony.StoveItemReachable(StoveNeed.Nutrient))
                Missing(false, nutrient, "nutrient");
            if (sandOff > 0)
                Add(AlertLevel.Blocked, Loc.T("alerts.kitchen.route.item", ItemName("sand")), AlertAction.Routes);
            if (waterOff > 0)
                Add(AlertLevel.Blocked, Loc.T("alerts.kitchen.route.item", ItemName("water")), AlertAction.Routes);
            if (!colony.StoveItemReachable(StoveNeed.Sand)) Missing(false, sand, "sand");
            if (!colony.StoveItemReachable(StoveNeed.Water)) Missing(false, water, "water");
            if (colony.Stoves.Count > 0 && colony.CountOf(AntRole.Cook) == 0)
                Add(AlertLevel.Hint, Loc.T("alerts.kitchen.nocook"), AlertAction.Queen);
        }

        /// <summary>Como conseguir uma formiga da classe: liberar na Evolução ou pedir à rainha.</summary>
        string RoleFix(AntRole role)
        {
            string name = Loc.T(AntFarmHud.RoleKey(role));
            if (!_colony.Tree.IsRoleUnlocked(role) && QueenTree.UnlockNodeOf(role) is QueenNode node)
                return Loc.T("alerts.role.unlock", name, node);
            return Loc.T("alerts.role.ask", name);
        }

        /// <summary>Botão do <see cref="RoleFix"/>: EVOLUÇÃO quando a classe ainda está travada, RAINHA quando é só pedir.</summary>
        AlertAction RoleFixAction(AntRole role) =>
            !_colony.Tree.IsRoleUnlocked(role) && QueenTree.UnlockNodeOf(role) is QueenNode ? AlertAction.Evolution : AlertAction.Queen;

        // ------------------------------------------------------------------ formigas

        void BuildGeneral()
        {
            AntColony colony = _colony;
            Begin(Loc.T("alerts.group.general"), 0);
            if (colony.Recalled)
                Add(AlertLevel.Blocked, Loc.T("alerts.ants.recalled"));
            // Só as seções sem ambiente próprio: as outras aparecem no bloco do ambiente, na aba AMBIENTES.
            foreach (WorkSection section in GeneralSections)
                if (!colony.Work.IsEnabled(section))
                    Add(AlertLevel.Warning, Loc.T("alerts.section.stopped", Loc.T(ColonyPanel.SectionKey(section))), SectionAction(section));
            if (colony.Ants.Count >= colony.AdultCapacity)
                Add(AlertLevel.Warning, Loc.T("alerts.ants.capacity", colony.Ants.Count, colony.AdultCapacity));
            colony.TakeCensus(_census);
            if (!colony.Recalled && _census.Idle > 0)
                Add(AlertLevel.Hint, Loc.T(_census.Idle == 1 ? "alerts.ants.idle.one" : "alerts.ants.idle", _census.Idle), AlertAction.Work);
            End();
        }

        void BuildQueen()
        {
            AntColony colony = _colony;
            Begin(Loc.T("alerts.group.queen"), 1);
            // Pausa, ocupação e postura ficam no submenu Rainha; sala e berçário, no pincel.
            _defaultAction = AlertAction.Queen;
            if (colony.QueenMode == QueenMode.Paused)
                Add(AlertLevel.Warning, Loc.T("tip.st.breed.paused"));
            if (QueenJobs.TryGetRole(colony.QueenJob, out AntRole job))
                Add(AlertLevel.Warning, Loc.T("alerts.queen.job", Loc.T(AntFarmHud.RoleKey(job))));
            switch (colony.Breeding)
            {
                case BreedingState.WaitingQueenRoom:
                    Add(AlertLevel.Blocked, Loc.T(colony.QueenRoomSize == 0 ? "tip.st.breed.noqueenroom" : "tip.st.breed.queenout"),
                        colony.QueenRoomSize == 0 ? AlertAction.Paint : AlertAction.Focus, PaintRoom.Queen);
                    break;
                case BreedingState.WaitingNursery:
                    if (colony.NurseryNeedsCrib)
                    {
                        Add(AlertLevel.Blocked, Loc.T("tip.st.breed.nocrib"), AlertAction.Focus, PaintRoom.Nursery);
                        break;
                    }
                    Add(colony.NurserySlots == 0 ? AlertLevel.Blocked : AlertLevel.Warning,
                        Loc.T(colony.NurserySlots == 0 ? "tip.st.breed.nonursery" : "tip.st.breed.nurseryfull"), AlertAction.Paint, PaintRoom.Nursery);
                    break;

                case BreedingState.WaitingResources:
                    Add(AlertLevel.Warning, Loc.T("tip.st.breed.resources", colony.MinNutrientReserve), AlertAction.None);
                    break;
            }
            End();
        }

        void CountEquipment()
        {
            System.Array.Clear(_withoutEquip, 0, _withoutEquip.Length);
            foreach (Ant ant in _colony.Ants)
                for (int k = 0; k < EquipKinds.Length; k++)
                    if (AntColony.UsesEquip(ant.Role, EquipKinds[k]) && EquippedWith(ant, EquipKinds[k]) == CellMaterial.Empty)
                        _withoutEquip[(int)ant.Role, k]++;
        }

        static CellMaterial EquippedWith(Ant ant, EquipKind kind) =>
            kind == EquipKind.Tool ? ant.Tool : kind == EquipKind.Weapon ? ant.Weapon : ant.Armor;

        void BuildRole(AntRole role, int order)
        {
            AntColony colony = _colony;
            int have = colony.CountOf(role), brood = colony.Brood.CountOf(role), need = colony.AutomaticNeed(role);
            bool unlocked = colony.Tree.IsRoleUnlocked(role);
            if (have == 0 && brood == 0 && need == 0)
                return;
            Begin(AntFarmHud.RoleLabel(role), order);
            if (need > 0 && !unlocked && have == 0)
            {
                // Sem ferreira, a forja não forja: é o único caso em que a classe trava a produção.
                AlertLevel level = role == AntRole.Smith ? AlertLevel.Blocked : AlertLevel.Warning;
                Add(level, Loc.T("alerts.role.needed", need) + " " + RoleFix(role), RoleFixAction(role));
            }
            else if (need > have + brood)
            {
                string text = Loc.T("alerts.role.short", have, need, brood);
                if (colony.QueenMode != QueenMode.Automatic)
                    text += " " + Loc.T("alerts.role.short.mode");
                Add(role == AntRole.Smith && have == 0 ? AlertLevel.Blocked : AlertLevel.Warning, text, AlertAction.Queen);
            }
            // Equipamento só existe com a forja liberada; sem ela, faltar ferramenta não é um aviso.
            if (colony.ForgeUnlocked)
            {
                int r = (int)role;
                if (_withoutEquip[r, 0] > 0) Add(AlertLevel.Hint, Loc.T("alerts.equip.tool", _withoutEquip[r, 0]), AlertAction.Production);
                if (_withoutEquip[r, 1] > 0) Add(AlertLevel.Hint, Loc.T("alerts.equip.weapon", _withoutEquip[r, 1]), AlertAction.Production);
                if (_withoutEquip[r, 2] > 0) Add(AlertLevel.Hint, Loc.T("alerts.equip.armor", _withoutEquip[r, 2]), AlertAction.Production);
            }
            End();
        }
    }
}
