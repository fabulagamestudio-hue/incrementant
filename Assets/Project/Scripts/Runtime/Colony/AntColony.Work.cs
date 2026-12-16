using System;
using Fabula.Incrementant.Diagnostics;
using Fabula.Incrementant.World;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Painel da colônia (pedido do desenvolvedor em 2026-10-19): seções de trabalho que o jogador liga, desliga e limita,
    /// o que a rainha faz (ninho ou o trabalho de uma classe), o retrato das formigas (por seção, papel e lugar) e o ritmo de produção.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Seções ativas e limites de formigas por seção. Vai para o save (versão 16).</summary>
        public WorkPolicy Work { get; } = new WorkPolicy();

        /// <summary>Ninho (põe ovos) ou o trabalho de uma das classes (<see cref="QueenJobs"/>). Vai para o save (versão 16).</summary>
        public QueenJob QueenJob { get; set; }

        /// <summary>
        /// Modo em que a tela Evolução abre: a última escolha do jogador nesta partida (REQ-206); false = GRÁFICO, o modo da
        /// primeira abertura de cada jogo. Vai para o save (versão 61).
        /// </summary>
        public bool TreeListMode { get; set; }

        /// <summary>Ritmo de produção (nutrientes, plantas, terra) por segundo de jogo.</summary>
        public ColonyRates Rates { get; } = new ColonyRates();

        // Formigas em cada seção, recontadas no começo do Tick e acertadas a cada formiga que muda de seção no passo.
        readonly int[] _sectionCounts = new int[WorkPolicy.Count];

        /// <summary>Formigas trabalhando na seção agora (a rainha trabalhando não conta).</summary>
        public int WorkersIn(WorkSection section) => _sectionCounts[(int)section];

        /// <summary>Seção do que a formiga está fazendo; <c>false</c> se ela está ociosa, vagando ou lutando.</summary>
        public bool TryGetSection(Ant ant, out WorkSection section)
        {
            int index = SectionIndex(ant);
            section = index >= 0 ? (WorkSection)index : default;
            return index >= 0;
        }

        /// <summary>Índice da seção do trabalho atual (-1 = nenhuma). Barato: é chamado duas vezes por formiga a cada passo.</summary>
        int SectionIndex(Ant ant)
        {
            // Levando algo a um depósito ou à área de resíduos, a seção é o destino (pedido do desenvolvedor em 2026-10-24),
            // venha de onde vier: terra cavada, planta cortada, item solto, água do mapa ou terra da pilha de fora.
            if (ant.StoreTarget != StorageKind.None && (IsStockTrip(ant.State) || IsNutrientStockTrip(ant)) &&
                WorkPolicy.TryGetDepotSection(ant.StoreTarget, out WorkSection depot))
                return (int)depot;
            if (ant.WasteDirtJob)
                return (int)WorkSection.WasteRoom;
            switch (ant.State)
            {
                case AntState.Dismembering:
                case AntState.CarryingAntCorpse:
                    return (int)WorkSection.Waste;
                case AntState.CuttingPrey:
                case AntState.CarryingPreyPiece:
                    return (int)WorkSection.Prey;
                case AntState.CarryingWaste:
                case AntState.CarryingCorpse:
                    return (int)WorkSection.WasteRoom;
                case AntState.TendingLeaves:
                    return (int)WorkSection.LeafRoom;
                case AntState.TendingCorpse:
                    return (int)WorkSection.CorpseCare;
                case AntState.Fetching:
                case AntState.Delivering:
                    return (int)WorkSection.QueenFeed;
                case AntState.FetchingEgg:
                case AntState.CarryingEgg:
                case AntState.Tending:
                case AntState.MovingBrood:
                case AntState.FeedingBrood:
                case AntState.Teaching:
                    return (int)WorkSection.Nursery;
                case AntState.TendingCrib:
                    return (int)WorkSection.Cribs;
                case AntState.TendingDesk:
                    return (int)WorkSection.Desks;
                case AntState.FetchingWater when ant.StallWaterJob:
                case AntState.TendingStall:
                case AntState.FeedingAphid:
                case AntState.TendingAphid:
                    return (int)WorkSection.Farm;
                case AntState.FetchingWater:
                case AntState.CarryingWater:
                    // Encher o depósito de água é da seção do depósito (acima), não do Jardim: com o Jardim no limite, ninguém
                    // enchia o depósito (2026-10-19). Só regar os canteiros conta aqui.
                    return (int)WorkSection.Garden;
                case AntState.Gardening:
                    return (int)WorkSection.Garden;
                case AntState.TakingStored:
                    // Indo buscar um item solto no chão (pedido do desenvolvedor em 2026-12-11).
                    if (ant.StoreUse == StoreUse.Loose)
                        return (int)WorkSection.PickItems;
                    // Planta e água do depósito para os canteiros: trabalho de quem cuida da sala de nutrientes.
                    if (ant.StoreUse == StoreUse.LeafRoomPlant)
                        return (int)WorkSection.LeafRoom;
                    if (ant.StoreUse == StoreUse.SoilRoom)
                        return (int)WorkSection.SoilRoom;
                    if (ant.StoreUse == StoreUse.RepairSand)
                        return (int)WorkSection.Repair;
                    if (ant.StoreUse == StoreUse.FortifyItem)
                        return (int)WorkSection.Fortify;
                    // Ambientes (2026-12-10): obra, carga e o abastecimento da fundição contam todos na seção do ambiente.
                    if (ant.StoreUse == StoreUse.Furnace || ant.StoreUse == StoreUse.SmelterOre || ant.StoreUse == StoreUse.SmelterFuel)
                        return (int)WorkSection.Furnace;
                    if (ant.StoreUse == StoreUse.Anvil)
                        return (int)WorkSection.Anvil;
                    if (ant.StoreUse == StoreUse.Stove)
                        return (int)WorkSection.Kitchen;
                    if (ant.StoreUse == StoreUse.HospitalBed)
                        return (int)WorkSection.Hospital;
                    if (ant.StoreUse == StoreUse.NurseryCrib)
                        return (int)WorkSection.Cribs;
                    if (ant.StoreUse == StoreUse.SchoolDesk)
                        return (int)WorkSection.Desks;
                    if (ant.StoreUse == StoreUse.FarmStall || ant.StoreUse == StoreUse.FarmSand || ant.StoreUse == StoreUse.FarmWater)
                        return (int)WorkSection.Farm;
                    return ant.StoreUse == StoreUse.BedPlant || ant.StoreUse == StoreUse.Water ? (int)WorkSection.Garden : -1;
                case AntState.TendingDew:
                    return (int)WorkSection.Dew;
                case AntState.BringingSoil:
                case AntState.FetchingSoil:
                case AntState.GatheringSoil:
                    return (int)(ant.CribJob ? WorkSection.Cribs : ant.DewJob ? WorkSection.Dew : WorkSection.Garden);

                case AntState.Gathering:
                    // Terra da pilha de fora para as paredes marcadas (TryFortifyFromPile) é da fortificação.
                    return (int)(ant.StoreUse == StoreUse.FortifyItem || ant.Errand == AntErrand.Fortify ? WorkSection.Fortify : WorkSection.Build);
                case AntState.Hauling:
                case AntState.Placing:
                    return (int)WorkSection.Build;
                case AntState.Repairing:
                    return (int)WorkSection.Repair;
                case AntState.Fortifying:
                    return (int)WorkSection.Fortify;
                // Ambientes (pedido do desenvolvedor em 2026-12-10): tudo o que se faz no lugar conta na seção dele, a obra,
                // a carga e a operação (fundir, forjar, cozinhar, tratar).
                case AntState.TendingFurnace:
                    return (int)WorkSection.Furnace;
                case AntState.TendingAnvil:
                case AntState.Forging:
                    return (int)WorkSection.Anvil;
                case AntState.TendingStove:
                case AntState.Cooking:
                    return (int)WorkSection.Kitchen;
                case AntState.TendingBed:
                case AntState.Treating:
                    return (int)WorkSection.Hospital;
                case AntState.Carrying:
                    if (CellMaterials.IsPlant(ant.Carried))
                        return (int)(ant.GardenSupply ? WorkSection.Garden : WorkSection.Harvest);
                    return (int)(ant.ReturningSoil ? WorkSection.Build : WorkSection.Dig);
                case AntState.Digging:
                    return (int)(IsPlantCell(ant.DigX, ant.DigY) ? WorkSection.Harvest : WorkSection.Dig);
                case AntState.Idle:
                    if (ant.Errand == AntErrand.Cut)
                        return (int)WorkSection.Harvest;
                    if (ant.Errand == AntErrand.Build)
                        return (int)WorkSection.Build;
                    if (ant.Errand == AntErrand.Fortify)
                        return (int)WorkSection.Fortify;
                    if (ant.SeekTarget < 0)
                        return -1;
                    // Indo pegar um pixel reservado: pedaço de planta cortada é coleta; terra e rocha, escavação.
                    return (int)(!ant.SeekRock && IsPlantCell(ant.SeekTarget % _grid.Width, ant.SeekTarget / _grid.Width)
                        ? WorkSection.Harvest : WorkSection.Dig);
                default:
                    return -1;
            }
        }

        /// <summary>Busca ou leva nutriente ao depósito de nutrientes (REQ-115).</summary>
        static bool IsNutrientStockTrip(Ant ant) =>
            ant.StoreTarget == StorageKind.Nutrients && (ant.State == AntState.Fetching || ant.State == AntState.Delivering);

        /// <summary>Estados em que <see cref="Ant.StoreTarget"/> é uma viagem para encher o depósito (ida à água ou à pilha, ou a volta carregada).</summary>
        static bool IsStockTrip(AntState state) =>
            state == AntState.Carrying || state == AntState.CarryingWater || state == AntState.FetchingWater ||
            state == AntState.FetchingSoil || state == AntState.GatheringSoil;

        /// <summary>
        /// Formigas que a seção ainda aceita além das que já estão nela (0 parada; <see cref="int.MaxValue"/> sem limite).
        /// Os itens soltos usam isso para não sair buscando o que o depósito no limite não vai receber.
        /// </summary>
        int SectionRoom(WorkSection section)
        {
            if (!Work.IsEnabled(section))
                return 0;
            int limit = Work.LimitOf(section);
            return limit == WorkPolicy.Unlimited ? int.MaxValue : UnityEngine.Mathf.Max(0, limit - _sectionCounts[(int)section]);
        }

        bool IsPlantCell(int x, int y)
        {
            CellMaterial material = _grid.Get(x, y);
            return CellMaterials.IsPlant(material) || CellMaterials.IsPlantDebris(material) || _grid.IsTurfCollectMarked(x, y);
        }

        /// <summary>
        /// A formiga pode começar (ou seguir em) um trabalho da seção: ela está ativa e ainda tem vaga, ou a formiga já é
        /// dela. A rainha respeita a seção parada, mas não os limites (ela não entra na contagem por seção; pedido do
        /// desenvolvedor em 2026-10-21).
        /// </summary>
        bool SectionAllows(WorkSection section, Ant ant)
        {
            if (!Work.IsEnabled(section))
                return false;
            if (ant == Queen)
                return true;
            return SectionIndex(ant) == (int)section || Work.HasRoom(section, _sectionCounts[(int)section]);
        }

        /// <summary>
        /// A seção tem onde trabalhar: o depósito dela pintado ou alguma área de resíduos (as seções de trabalho, sempre). O
        /// painel apaga a linha de quem ainda não tem sala.
        /// </summary>
        public bool HasSectionRoom(WorkSection section)
        {
            switch (section)
            {
                case WorkSection.WasteRoom: return _grid.WasteRoomCount > 0;
                case WorkSection.Furnace: return _furnaces.Count > 0;
                case WorkSection.Anvil: return _anvils.Count > 0;
                case WorkSection.Kitchen: return _stoves.Count > 0;
                case WorkSection.Hospital: return _beds.Count > 0;
                case WorkSection.Farm: return _grid.FarmRoomCount > 0;
                case WorkSection.Cribs: return _cribs.Count > 0;
                case WorkSection.Desks: return _desks.Count > 0;
                case WorkSection.LeafRoom: return _wasteRoomCells[LeafNutrientMode] > 0;
                case WorkSection.SoilRoom: return _wasteRoomCells[SoilMode] > 0;
                case WorkSection.CorpseCare: return _grid.WasteRoomCount > 0;
            }
            StorageKind kind = WorkPolicy.DepotOf(section);
            return kind == StorageKind.None || HasDepot(kind);
        }

        void ClearSectionCounts() => Array.Clear(_sectionCounts, 0, _sectionCounts.Length);

        /// <summary>Marcas de construção e revestimentos ao alcance: a demanda da Construção (aba Produção, REQ-231).</summary>
        public int BuildWork => BuildWorkCount;

        /// <summary>Pedras guardadas no depósito de construção (o resto do <see cref="DepotStock"/> dele é terra).</summary>
        public int BlockDepotRocks => _blockDepotRocks;

        // ---------------------------------------------------------------- segunda função (KI-033)

        // Formigas que cada seção poderia ocupar agora (a demanda dela), recontadas no começo do Tick.
        readonly int[] _sectionWanted = new int[WorkPolicy.Count];
        // Células de onde se cava alguma marca (origens do campo de escavação), da última rodada de campos.
        int _digSpots;

        /// <summary>Quantas formigas a seção poderia ocupar agora (para a necessidade da segunda função).</summary>
        public int SectionWanted(WorkSection section) => _sectionWanted[(int)section];

        /// <summary>
        /// Demanda de cada seção em formigas, com o que a colônia já conta: berçário (ovo esperando e blocos de cria),
        /// sala de nutrientes (canteiros esperando água, pontos de canteiro esperando terra e blocos que brotam), rainha (nutrientes prontos), escavação
        /// (pontos de onde cavar), obra (marcas), coleta (planta que os canteiros ou o depósito ainda pedem), gotas de orvalho
        /// (pontos de terra e de folha e, pronta e ligada, os blocos de cuidado), resíduos (partes de cupim no chão) e a
        /// sala de folhas em nutrientes (blocos de cuidado). A obra soma as paredes a fortificar e os blocos a reparar (REQ-106).
        /// </summary>
        void UpdateSectionWanted()
        {
            Array.Clear(_sectionWanted, 0, _sectionWanted.Length);
            _sectionWanted[(int)WorkSection.Nursery] = (_brood.HasEggToCarry ? 1 : 0) + Desired(_nursery.Blocks) + Desired(_school.Blocks);
            // Obra dos berços e das carteiras (REQ-231): como as baias, um pedido sem dona com o item à mão por formiga.
            _sectionWanted[(int)WorkSection.Cribs] = CribWorkCount;
            _sectionWanted[(int)WorkSection.Desks] = DeskWorkCount;
            _sectionWanted[(int)WorkSection.Garden] = _bedsAwaitingWater + (FoodDepot ? _bedsAwaitingPlant : 0) + Desired(_garden.Blocks) +
                                                      (_bedSpotCells.Count > 0 ? WantedSoilCarriers : 0);
            _sectionWanted[(int)WorkSection.QueenFeed] = UnityEngine.Mathf.Min(_grid.NutrientCount, MaxFetchers);
            _sectionWanted[(int)WorkSection.Dig] = _grid.MarkedCount > 0 ? _digSpots : 0;
            _sectionWanted[(int)WorkSection.Build] = BuildWorkCount;
            _sectionWanted[(int)WorkSection.Repair] = _repairSites;
            _sectionWanted[(int)WorkSection.Fortify] = _fortifySites;
            _sectionWanted[(int)WorkSection.Harvest] = _harvestPaused ? 0 : UnityEngine.Mathf.Max(0, PlantSupplyDemand - _plantsInFlight - PlantsWaiting);
            _sectionWanted[(int)WorkSection.Dew] = _dewSoilSpots + _dewLeafSpots + (DewDripping ? DewBlockCount : 0);
            _sectionWanted[(int)WorkSection.Waste] = _corpsePieces;
            _sectionWanted[(int)WorkSection.Prey] = _preyAvailable;
            _sectionWanted[(int)WorkSection.LeafRoom] = Desired(_leafCare.Blocks);
            // Fazenda de pulgões: a fila só dá à comum a obra das baias; encher cochos e ordenhar é da fazendeira.
            _sectionWanted[(int)WorkSection.Farm] = StallWorkCount;
            // Itens soltos que ainda cabem no destino, contando os que já têm formiga a caminho.
            _sectionWanted[(int)WorkSection.PickItems] = UnityEngine.Mathf.Max(0, LooseWanted + _looseTakers);
        }

        /// <summary>
        /// Seções da aba Trabalho sem demanda contada em <see cref="UpdateSectionWanted"/> (ambientes e cuidado dos corpos): a
        /// fila as tenta sempre que estão ligadas e com vaga, e o TryStart* delas recusa quando não há o que fazer.
        /// </summary>
        static bool HasWantedCount(WorkSection section) =>
            section != WorkSection.Furnace && section != WorkSection.Anvil && section != WorkSection.Kitchen &&
            section != WorkSection.Hospital && section != WorkSection.CorpseCare;

        /// <summary>
        /// Fila do Trabalho (REQ-193, prioridade rígida; substitui a divisão por igual do REQ-106): a formiga livre percorre
        /// <see cref="WorkPolicy.JobOrder"/> de cima para baixo e fica na primeira seção ligada, com vaga e com trabalho que
        /// ainda não tem todas as formigas de que precisa. A seção de cima recebe todas as que pedir antes da de baixo receber
        /// alguma. Quem aceita entra na contagem da seção no mesmo passo (<see cref="UpdateAnt"/>), então as que decidem
        /// depois já a veem. <c>false</c> = nenhuma seção da fila tinha trabalho para ela.
        /// </summary>
        bool TrySecondFunction(Ant ant)
        {
            // A formiga ociosa que já segue um trabalho (pedido aceito, pixel reservado) está na contagem da seção dele. A
            // comparação usa só as outras: contando-se, a seção dela parecia sempre uma formiga mais cheia e ela trocava de
            // seção a cada passo (vai e vem entre cavar e fortificar, 2026-12-03).
            int own = SectionIndex(ant);
            foreach (WorkSection section in Work.JobOrder)
            {
                int s = (int)section;
                int others = _sectionCounts[s] - (s == own ? 1 : 0);
                if (!Work.IsEnabled(section) || !Work.HasRoom(section, others))
                    continue;
                if (HasWantedCount(section) && others >= _sectionWanted[s])
                    continue;
                Mark(30 + s);
                if (TrySectionWork(ant, section))
                {
                    ant.SecondFunction = s;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Fila dos Depósitos (REQ-193): a formiga abastece os depósitos na ordem de <see cref="WorkPolicy.DepotOrder"/>. Roda
        /// no ponto de abastecer da ordem fixa (<see cref="TryTaskWork"/>, depois da obra) e no papel da carregadora
        /// (<see cref="TryStockWork"/>). <c>false</c> = nenhum depósito tinha o que receber dela.
        /// </summary>
        bool TryDepotQueue(Ant ant)
        {
            foreach (WorkSection section in Work.DepotOrder)
            {
                if (!Work.IsEnabled(section))
                    continue;
                Mark(30 + (int)section);
                if (TryDepotWork(ant, section))
                {
                    ant.SecondFunction = (int)section;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Abastece um depósito só: primeiro os itens soltos do tipo dele e depois a fonte de fora (água do mapa, terra da
        /// pilha para o depósito de construção ou para a sala de resíduos, nutriente para o depósito de nutrientes). Cada
        /// TryStart* confere papel, limite da seção e alcance.
        /// </summary>
        bool TryDepotWork(Ant ant, WorkSection section)
        {
            switch (section)
            {
                case WorkSection.WaterDepot:
                    return TryStartLooseOf(ant, StorageKind.Water) || TryStartWaterStock(ant);
                case WorkSection.BlockDepot:
                    return TryStartLooseOf(ant, StorageKind.Blocks) || TryStartRestock(ant);
                case WorkSection.WasteRoom:
                    return TryStartWasteRestock(ant);
                case WorkSection.NutrientDepot:
                    return TryStartNutrientStock(ant);
                default:
                    StorageKind kind = WorkPolicy.DepotOf(section);
                    return kind != StorageKind.None && TryStartLooseOf(ant, kind);
            }
        }

        /// <summary>
        /// Pegar itens na fila do Trabalho: os itens soltos na prioridade dos depósitos de destino e, por último, os que não
        /// têm linha na aba Depósitos (forja, armazéns), o mais perto primeiro.
        /// </summary>
        bool TryPickItemsWork(Ant ant)
        {
            if (LooseWanted <= 0)
                return false;
            foreach (WorkSection section in Work.DepotOrder)
            {
                StorageKind kind = WorkPolicy.DepotOf(section);
                if (kind != StorageKind.None && kind != StorageKind.Nutrients && Work.IsEnabled(section) && TryStartLooseOf(ant, kind))
                    return true;
            }
            return TryStartLoose(ant);
        }

        /// <summary>Tenta o trabalho de uma seção só (cada TryStart* confere papel, limite da seção e alcance).</summary>
        bool TrySectionWork(Ant ant, WorkSection section)
        {
            switch (section)
            {
                case WorkSection.Nursery:
                    return AntRoles.CarriesEggs(ant.TaskRole) && TryStartEggFetch(ant) || TryStartCare(ant);
                case WorkSection.Cribs:
                    return (ant.TaskRole == AntRole.Worker || ant.TaskRole == AntRole.Nurse) && TryStartCribWork(ant);
                case WorkSection.Desks:
                    return (ant.TaskRole == AntRole.Worker || ant.TaskRole == AntRole.Nurse) && TryStartDeskWork(ant);

                case WorkSection.Garden:
                    return TryStartGardenSupply(ant) || AntRoles.CarriesWater(ant.TaskRole) && TryStartWaterFetch(ant) ||
                           TryStartSoilFetch(ant) || TryStartCare(ant);
                case WorkSection.QueenFeed:
                    return AntRoles.FetchesNutrients(ant.TaskRole) && _grid.NutrientCount > 0 && TryStartFetch(ant);
                case WorkSection.Dig:
                    return _grid.MarkedCount > 0 && SectionAllows(WorkSection.Dig, ant) &&
                           SeekWork(ant, _digField, rock: false, FlowField.Unreachable);
                case WorkSection.Repair:
                    return TryStartRepairWork(ant);
                case WorkSection.Fortify:
                    return TryStartFortifyWork(ant);
                case WorkSection.Build:
                    return _hasSite && TryBuildWork(ant);
                // Ambientes: como na ordem fixa, a comum (e quem age como ela) constrói, carrega e opera; os papéis próprios
                // (fundidora, ferreira, cozinheira, médica) fazem o deles antes da fila.
                case WorkSection.Furnace:
                    return ant.TaskRole == AntRole.Worker &&
                           (TryStartFurnaceWork(ant, load: !HasRole(AntRole.Smelter), build: true) || TryStartWorkshopSupply(ant));
                case WorkSection.Anvil:
                    return ant.TaskRole == AntRole.Worker && TryStartAnvilWork(ant, load: false, build: true);
                case WorkSection.Kitchen:
                    return ant.TaskRole == AntRole.Worker && TryCookWork(ant);
                case WorkSection.Hospital:
                    return ant.TaskRole == AntRole.Worker && TryStartBedWork(ant);
                case WorkSection.Farm:
                    return (ant.TaskRole == AntRole.Worker || AntRoles.Farms(ant.TaskRole)) && TryStartStallWork(ant);
                case WorkSection.CorpseCare:
                    return TryStartCorpseCare(ant);
                case WorkSection.LeafRoom:
                    return TryStartLeafRoomSupply(ant) || AntRoles.TendsLeaves(ant.TaskRole) && TryStartCare(ant);
                case WorkSection.SoilRoom:
                    return TryStartSoilRoomSupply(ant);
                case WorkSection.PickItems:
                    return TryPickItemsWork(ant);
                case WorkSection.Harvest:
                    // A folha do chão (pedaço solto e grama marcada) também é da Coleta, e vem antes do corte, como na
                    // cortadeira. Antes só o corte da planta em pé contava aqui, e a grama marcada só saía pela busca da
                    // Escavação, com a prioridade dela (quicksave de 2026-12-13).
                    return AntRoles.Harvests(ant.TaskRole) && (TryGatherFallen(ant) || TryCutWork(ant));
                case WorkSection.Dew:
                    // O cuidado da sala pronta não é da operária comum (só a jardineira, e quem empresta o papel, acelera as gotas).
                    return TryStartSoilFetch(ant, dewOnly: true) || ant.Role != AntRole.Worker && TryStartDewCare(ant);
                case WorkSection.Waste:
                    return TryStartDismember(ant);
                case WorkSection.Prey:
                    return TryStartPrey(ant);
                default:
                    return false;
            }
        }

        void CountSection(Ant ant)
        {
            int index = SectionIndex(ant);
            if (index >= 0)
                _sectionCounts[index]++;
        }

        // Trecho da cascata da ociosa (benchmark): tempo desde a última marca, somado à marca que estava ativa.
        long _markStart;
        bool _measureMarks;
        // Trecho mais caro do passo medido (para o registro de passos lentos).
        long _worstSegment;
        int _worstSegmentMark;

        void NoteSegment(long elapsed)
        {
            Profiler.AddSegment(_stepMark, elapsed);
            if (elapsed <= _worstSegment)
                return;
            _worstSegment = elapsed;
            _worstSegmentMark = _stepMark;
        }

        /// <summary>Marca até onde a decisão da ociosa chegou; medindo, soma o trecho desde a marca anterior a ela.</summary>
        void Mark(int mark)
        {
            if (_measureMarks)
            {
                long now = SimProfiler.Now();
                NoteSegment(now - _markStart);
                _markStart = now;
            }
            _stepMark = mark;
        }

        /// <summary>Passo de uma formiga, mantendo a contagem por seção certa para as que decidem depois dela no mesmo passo.</summary>
        void UpdateAnt(Ant ant, float deltaTime)
        {
            int before = SectionIndex(ant);
            _stepMark = 0;
            if (Profiler.PerAntDetail)
                StepAntMeasured(ant, deltaTime);
            else
                StepAnt(ant, deltaTime);
            int after = SectionIndex(ant);
            if (before == after)
                return;
            if (before >= 0)
                _sectionCounts[before]--;
            if (after >= 0)
                _sectionCounts[after]++;
        }

        /// <summary>Passo com medição (painel F11, benchmark): tempo por estado, por marca de decisão e os passos lentos.</summary>
        void StepAntMeasured(Ant ant, float deltaTime)
        {
            int state = (int)ant.State;
            long start = SimProfiler.Now();
            _markStart = start;
            _measureMarks = state == (int)AntState.Idle;
            _worstSegment = 0;
            _worstSegmentMark = -1;
            StepAnt(ant, deltaTime);
            long elapsed = SimProfiler.Now() - start;
            if (_measureMarks)
                NoteSegment(start + elapsed - _markStart);
            _measureMarks = false;
            Profiler.AddState(state, start);
            if (state == (int)AntState.Idle)
                Profiler.AddMark(_stepMark, elapsed);
            float stepMs = SimProfiler.ToMs(elapsed);
            if (stepMs >= SlowStepLog.ThresholdMs)
                SlowSteps.Add(new SlowStep
                {
                    Ms = stepMs, Before = state, After = (int)ant.State, Role = (int)ant.Role, Task = (int)ant.TaskRole,
                    Second = ant.SecondFunction, Mark = _stepMark, Segment = _worstSegmentMark,
                    SegmentMs = SimProfiler.ToMs(_worstSegment), X = ant.X, Y = ant.Y, SimTime = SimulationTime,
                });
        }

        /// <summary>
        /// Quem só cuida (berçário, sala de nutrientes, gotas de orvalho) não tem o que terminar: com a seção desligada ou
        /// acima do limite, sai na hora. As demais terminam a viagem e só depois deixam de voltar à seção. A rainha sai só
        /// com a seção desligada (ela não segue os limites).
        /// </summary>
        bool QuitStoppedSection(Ant ant)
        {
            WorkSection section;
            switch (ant.State)
            {
                case AntState.Tending:
                case AntState.Teaching: section = WorkSection.Nursery; break;
                case AntState.Gardening: section = WorkSection.Garden; break;
                case AntState.TendingLeaves: section = WorkSection.LeafRoom; break;
                case AntState.TendingCorpse: section = WorkSection.CorpseCare; break;
                case AntState.TendingDew: section = WorkSection.Dew; break;
                default: return false;
            }
            // Ela própria já está na contagem: cabe se as outras (contagem - 1) ainda estão abaixo do limite.
            if (Work.IsEnabled(section) && (ant == Queen || Work.HasRoom(section, _sectionCounts[(int)section] - 1)))
                return false;
            if (ant.State == AntState.Teaching)
                Leave(ant, ref _school);
            else if (section == WorkSection.Nursery)
                Leave(ant, ref _nursery);
            else if (section == WorkSection.Garden)
                Leave(ant, ref _garden);
            else if (ant.State == AntState.TendingCorpse)
                LeaveCorpseCare(ant, hold: true);
            else
                LeaveDewCare(ant);
            return true;
        }

        // ---------------------------------------------------------------- rainha trabalhando

        /// <summary>A rainha trabalha neste passo (ou termina o que tem nas mãos) e entra nas contas do passo como uma formiga.</summary>
        bool QueenWorks => QueenJob != QueenJob.Nest || Queen.State != AntState.Idle || Queen.CarriedCount > 0;

        /// <summary>
        /// Rainha fora do ninho: faz o trabalho da classe escolhida com a mesma IA da formiga daquele papel (sem trabalho do
        /// papel, o da comum), respeitando as seções paradas do painel, mas não os limites. Ao voltar ao ninho (ou com o
        /// sino), termina o que tem nas mãos antes. Devolve true se o passo foi gasto nisso.
        /// </summary>
        bool TickQueenWork(Ant queen)
        {
            bool home = QueenJob == QueenJob.Nest || Recalled;
            // Cuidado não tem o que terminar: de volta ao ninho, ela sai na hora.
            if (home)
                LeaveQueenCare(queen);
            else if (QuitStoppedSection(queen))
                return true;
            bool busy = queen.State != AntState.Idle || queen.CarriedCount > 0;
            if (!busy && home)
            {
                queen.ActingAsWorker = false;
                queen.Errand = AntErrand.None;
                queen.ClearSeek();
                return false;
            }
            RunState(queen);
            return true;
        }

        void LeaveQueenCare(Ant queen)
        {
            switch (queen.State)
            {
                case AntState.Gardening: Leave(queen, ref _garden); break;
                case AntState.TendingDew: LeaveDewCare(queen); break;
                case AntState.TendingAphid: LeaveAphid(queen); break;
                case AntState.Teaching: Leave(queen, ref _school); break;
                // O berçário da rainha sozinha (sem adultas) segue no TickLoneQueenBrood.
                case AntState.Tending:
                    if (_ants.Count > 0)
                        Leave(queen, ref _nursery);
                    break;
            }
        }

        // ---------------------------------------------------------------- retrato

        /// <summary>Preenche <paramref name="census"/> com o retrato de agora (o painel chama algumas vezes por segundo).</summary>
        public void TakeCensus(ColonyCensus census)
        {
            census.Clear();
            foreach (Ant ant in _ants)
            {
                int section = SectionIndex(ant);
                if (section >= 0)
                    census.Sections[section]++;
                else if (ant.State == AntState.Fighting)
                    census.Fighting++;
                else
                    census.Idle++;
                census.Roles[(int)ant.Role]++;
                census.Places[(int)PlaceOf(ant.X, ant.Y)]++;
            }
        }

        ColonyPlace PlaceOf(int x, int y)
        {
            if (IsOutdoor(x, y))
                return ColonyPlace.Outdoor;
            if (IsQueenArea(x, y) || _grid.IsQueenRoom(x, y))
                return ColonyPlace.QueenRoom;
            if (_grid.IsNurseryRoom(x, y))
                return ColonyPlace.Nursery;
            if (_grid.IsNutrientRoom(x, y))
                return ColonyPlace.NutrientRoom;
            if (_grid.IsDewRoom(x, y))
                return ColonyPlace.DewRoom;
            if (_grid.IsWasteRoom(x, y))
                return ColonyPlace.WasteRoom;
            if (_grid.IsFarmRoom(x, y))
                return ColonyPlace.FarmRoom;
            if (_grid.IsSchoolRoom(x, y))
                return ColonyPlace.School;
            return ColonyPlace.Tunnels;
        }

        /// <summary>Onde a rainha está agora (para o painel).</summary>
        public ColonyPlace QueenPlace => PlaceOf(Queen.X, Queen.Y);

        void SampleRates() => Rates.Sample(SimulationTime, TotalNutrients, GrownNutrients, HarvestedPixels, TotalDelivered);
    }

    /// <summary>Lugar do mapa onde uma formiga está, para o retrato do painel.</summary>
    public enum ColonyPlace
    {
        Outdoor,
        Tunnels,
        QueenRoom,
        Nursery,
        NutrientRoom,
        DewRoom,
        WasteRoom,
        FarmRoom,
        School,
    }

    /// <summary>Retrato das formigas adultas: por seção de trabalho, sem trabalho, lutando, por papel e por lugar.</summary>
    public sealed class ColonyCensus
    {
        public readonly int[] Sections = new int[WorkPolicy.Count];
        public readonly int[] Roles = new int[Enum.GetValues(typeof(AntRole)).Length];
        public readonly int[] Places = new int[Enum.GetValues(typeof(ColonyPlace)).Length];
        /// <summary>Sem trabalho: vagando, esperando ou recolhidas pelo sino.</summary>
        public int Idle;
        public int Fighting;

        public void Clear()
        {
            Array.Clear(Sections, 0, Sections.Length);
            Array.Clear(Roles, 0, Roles.Length);
            Array.Clear(Places, 0, Places.Length);
            Idle = 0;
            Fighting = 0;
        }
    }
}
