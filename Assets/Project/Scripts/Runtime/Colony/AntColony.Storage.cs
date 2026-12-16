using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>Para que a formiga foi pegar um item guardado (<see cref="AntState.TakingStored"/>). Não vai para o save.</summary>
    public enum StoreUse : byte
    {
        None,
        /// <summary>Pedaço de planta do depósito de alimentos para um canteiro ou para a folha da sala Gotas de Orvalho.</summary>
        Plant,
        /// <summary>Bloco do depósito de construção para um canteiro novo ou para o teto da sala Gotas de Orvalho (<see cref="Ant.DewJob"/>).</summary>
        Soil,
        /// <summary>Bloco do depósito de construção para a obra.</summary>
        Build,
        /// <summary>Bloco de água do depósito de água para um canteiro com planta.</summary>
        Water,
        /// <summary>Item solto fora do depósito dele (depósito apagado, folha do resto de cupim): vai ao destino de sempre.</summary>
        Loose,
        /// <summary>Pedaço de planta do depósito de alimentos que quem trabalha na sala de nutrientes leva a um canteiro.</summary>
        BedPlant,
        /// <summary>Areia (do depósito de areia ou solta) que a fazendeira leva ao cocho de um pulgão.</summary>
        FarmSand,
        /// <summary>Água (do depósito de água ou solta) que a fazendeira leva ao cocho de um pulgão.</summary>
        FarmWater,
        /// <summary>Cogumelo luminoso (do depósito de construção ou solto) para uma marca do pincel Cogumelo luminoso.</summary>
        Mushroom,
        /// <summary>Minério do depósito de minério para a fundição (documento 45).</summary>
        SmelterOre,
        /// <summary>Serapilheira do depósito de serapilheira para a fundição, o combustível.</summary>
        SmelterFuel,
        /// <summary>Ferramenta do armazém de ferramentas e armas para vestir.</summary>
        EquipTool,
        /// <summary>Arma do armazém de ferramentas e armas para vestir.</summary>
        EquipWeapon,
        /// <summary>Armadura do armazém de roupas e armaduras para vestir.</summary>
        EquipArmor,
        /// <summary>Pedaço de planta do depósito de alimentos para a sala de folhas em nutrientes (2026-10-26).</summary>
        LeafRoomPlant,
        /// <summary>Areia (do depósito de areia ou solta) para um bloco com dano na marca do pincel Reparar (2026-10-26).</summary>
        RepairSand,
        /// <summary>Terra, pedra ou barra (guardada ou solta) para uma parede na marca do pincel Fortificar (REQ-104).</summary>
        FortifyItem,
        /// <summary>Pedra, areia, água, serapilheira ou minério (guardado ou solto) para um forno da fundição (<see cref="Ant.FarmItem"/>; REQ-114).</summary>
        Furnace,
        /// <summary>Pedra, minério, água ou barra (guardado ou solto) para uma bigorna da forja (<see cref="Ant.FarmItem"/>; REQ-114).</summary>
        Anvil,
        /// <summary>Pedra, areia ou água (guardada ou solta) para uma estação da cozinha (<see cref="Ant.FarmItem"/>; REQ-117).</summary>
        Stove,
        /// <summary>Areia ou água (guardada ou solta) para a área de areia e água em terra fofa (<see cref="Ant.FarmItem"/>; REQ-120).</summary>
        SoilRoom,
        /// <summary>Pedra ou areia (guardada ou solta) para a obra de uma cama do hospital (<see cref="Ant.FarmItem"/>; REQ-142).</summary>
        HospitalBed,
        /// <summary>Folha ou terra fofa (guardada ou solta) para a obra de um berço do berçário (<see cref="Ant.FarmItem"/>; REQ-196).</summary>
        NurseryCrib,
        /// <summary>Pedra ou serapilheira (guardada ou solta) para a obra de uma carteira da Escola (<see cref="Ant.FarmItem"/>; REQ-196).</summary>
        SchoolDesk,
        /// <summary>Areia ou água (guardada ou solta) para a obra de uma baia da fazenda de pulgões (<see cref="Ant.FarmItem"/>; REQ-196 etapa 3).</summary>
        FarmStall,
    }

    /// <summary>
    /// Depósitos de alimentos, de construção e de água (pedido do desenvolvedor em 2026-10-19). O que as formigas trazem de
    /// fora (planta cortada, terra cavada, água do mapa) vai primeiro para o depósito do tipo, onde fica como item guardado
    /// (<see cref="PixelGrid.GetStored"/>: não bloqueia a passagem); quem consome (canteiros, sala Gotas de Orvalho, obra)
    /// pega do depósito. Só sem o depósito do tipo o consumo usa o que está do lado de fora, como antes.
    /// </summary>
    public sealed partial class AntColony
    {
        // Índice = StorageKind (0 sem uso; Waste nunca é pintado, fica parado).
        const int KindSlots = 17; // até StorageKind.Hospital (REQ-142)
        // Por tipo (índice = StorageKind; 0 sem uso): campo até as células livres do depósito e até os itens guardados nele.
        readonly FlowField[] _putFields = new FlowField[KindSlots];
        readonly FlowField[] _takeFields = new FlowField[KindSlots];
        readonly bool[] _storeFieldIdle = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Repeat(true, KindSlots));
        // Vagas livres e itens guardados (da última rodada de campos), e formigas levando ou indo buscar (recontadas a cada Tick).
        readonly int[] _storeFree = new int[KindSlots];
        readonly int[] _storeStock = new int[KindSlots];
        readonly int[] _storeIncoming = new int[KindSlots];
        readonly int[] _storeOutgoing = new int[KindSlots];
        // Itens soltos (fora do depósito do tipo deles) que têm para onde ir, e quem está indo buscá-los.
        FlowField _looseField;
        bool _looseFieldIdle = true;
        int _looseCount;
        int _loosePlants;
        // Só os blocos de terra e pedra soltos (os do dedo, REQ-103): vêm antes do depósito e da pilha de fora para a obra e os
        // canteiros, e antes de cavar outro bloco para guardar (TakeLooseBlock).
        FlowField _looseBlockField;
        bool _looseBlockFieldIdle = true;
        int _looseBlockItems, _looseBlockTakers;
        readonly System.Collections.Generic.List<int> _looseBlockSources = new System.Collections.Generic.List<int>();
        // Vagas dos depósitos com dona (Ant.OrderSlot), refeitas a cada passo; o hash pede uma rodada de campos quando mudam.
        readonly System.Collections.Generic.HashSet<int> _slotClaims = new System.Collections.Generic.HashSet<int>();
        // Itens soltos com dona (Ant.LooseItem), refeitos a cada passo: uma formiga por item (relato de 2026-12-11: todas as
        // livres corriam para o mesmo item que a fazenda soltava).
        readonly System.Collections.Generic.HashSet<int> _looseClaims = new System.Collections.Generic.HashSet<int>();
        // Passo (_seekTick) em que a reserva de item solto do tipo falhou (índice KindSlots = qualquer tipo).
        readonly int[] _looseFailTick = new int[KindSlots + 1];
        long _slotClaimHash, _builtSlotClaimHash;
        // Itens soltos com destino, por tipo (planta, água, o resto), da última rodada: a vaga de quem vai buscá-los é limitada
        // pelo que o destino ainda aceita (LooseRoom), não pelo número de itens (relato de 2026-10-19).
        // _looseHeldItems: néctar e minério soltos com destino (IsHeldUntilDepot), limitados pelas vagas dos depósitos deles.
        int _looseFoodItems, _looseWaterItems, _looseHeldItems, _looseOtherItems;
        int _looseTakers;
        // Itens soltos por tipo de depósito (prioridade dos depósitos na aba Trabalho, REQ-193): origens da última rodada e o campo de cada
        // tipo, refeito só quando alguma formiga o pede (LooseKindField), e quem já foi buscar um do tipo.
        readonly System.Collections.Generic.List<int>[] _looseKindSources = NewSourceLists(KindSlots);
        readonly FlowField[] _looseKindFields = new FlowField[KindSlots];
        readonly bool[] _looseKindDirty = new bool[KindSlots];
        readonly int[] _looseKindTakers = new int[KindSlots];
        int _builtStoreVersion = -1;
        // Planta na mão a caminho dos canteiros vinda do depósito de alimentos (com o depósito, a de fora vai para ele).
        int _plantsToBeds;
        // Parte de _plantsToBeds buscada por quem trabalha na sala de nutrientes (StoreUse.BedPlant): vai só aos canteiros.
        int _gardenPlants;

        /// <summary>Existe depósito pintado do tipo.</summary>
        public bool HasDepot(StorageKind kind) => _grid.StorageRoomCount(kind) > 0;

        /// <summary>Vagas livres no depósito do tipo (células vazias e alcançáveis, contadas na última rodada de campos).</summary>
        public int DepotFree(StorageKind kind) => _storeFree[(int)kind];

        /// <summary>Itens guardados dentro do depósito do tipo (contados na última rodada de campos).</summary>
        public int DepotStock(StorageKind kind) =>
            _storeStock[(int)kind] + (kind == StorageKind.Blocks ? _blockDepotRocks : 0);

        /// <summary>Pedras guardadas no depósito de construção: fora do estoque da obra, mas aparecem no HUD.</summary>
        int _blockDepotRocks;

        /// <summary>Itens soltos fora do depósito deles, esperando uma formiga levá-los.</summary>
        public int LooseItems => _looseCount;

        bool FoodDepot => HasDepot(StorageKind.Food);
        bool BlockDepot => HasDepot(StorageKind.Blocks);
        bool WaterDepot => HasDepot(StorageKind.Water);
        bool LitterDepot => HasDepot(StorageKind.Litter);
        bool NectarDepot => HasDepot(StorageKind.Nectar);
        bool OreDepot => HasDepot(StorageKind.Ore);

        /// <summary>
        /// O depósito existe e a seção dele no painel está ativa (pedido do desenvolvedor em 2026-10-24). Parado, ninguém o
        /// enche: o que viria para ele segue o caminho de quando não há depósito (ou ele está cheio). Quem consome continua
        /// pegando o que está guardado. O depósito de areia ou de água desligado na aba Destinos vale o mesmo (DepotRoutedOff).
        /// </summary>
        bool StockOpen(StorageKind kind) =>
            HasDepot(kind) && !DepotRoutedOff(kind) && (!WorkPolicy.TryGetDepotSection(kind, out WorkSection section) || Work.IsEnabled(section));

        /// <summary>Formigas que a seção do depósito ainda aceita (sem seção: sem limite).</summary>
        int StockSectionRoom(StorageKind kind) =>
            WorkPolicy.TryGetDepotSection(kind, out WorkSection section) ? SectionRoom(section) : int.MaxValue;

        /// <summary>
        /// Itens que só saem do chão para o depósito do tipo deles, com vaga (néctar, minério, barras e equipamentos): sem
        /// destino, ficam onde estão.
        /// </summary>
        static bool IsHeldUntilDepot(StorageKind kind) =>
            kind == StorageKind.Nectar || kind == StorageKind.Ore || kind == StorageKind.Forge || kind == StorageKind.Armory ||
            kind == StorageKind.Wardrobe;

        /// <summary>Quanto de planta a colheita ainda pode trazer: vagas do depósito de alimentos ou, sem ele, o que os canteiros pedem.</summary>
        int PlantSupplyDemand => (StockOpen(StorageKind.Food) ? _storeFree[(int)StorageKind.Food] : PlantDemand) + LeafRoomSpots;

        /// <summary>
        /// A planta cortada tem para onde ir a partir da célula: o depósito de alimentos (com vaga) ou, sem ele, os canteiros
        /// e a folha da sala Gotas de Orvalho. Quem corta e quem recolhe o pedaço solto só saem com isso.
        /// </summary>
        bool PlantDestinationReachable(int x, int y)
        {
            const int k = (int)StorageKind.Food;
            if (LeafRoomReachable(x, y))
                return true;
            if (!StockOpen(StorageKind.Food))
                return _storeField.Get(x, y) != FlowField.Unreachable;
            return !_storeFieldIdle[k] && _putFields[k].Get(x, y) != FlowField.Unreachable;
        }

        /// <summary>
        /// Pedaços de planta já fora da planta esperando quem os leve: soltos no chão ao alcance das formigas
        /// (<see cref="_reachableDebris"/>) e soltos fora de depósito. O pixel solto que caiu num bolsão fechado não conta,
        /// senão ocuparia uma vaga para sempre e pararia o corte (KI-011).
        /// </summary>
        int PlantsWaiting => _reachableDebris + _loosePlants;

        /// <summary>Capacidade de referência da histerese da colheita sem depósito de alimentos: os canteiros.</summary>
        int HarvestCapacity => _activeBeds;

        /// <summary>
        /// Bloco de terra que a obra e o canteiro usam: terra que vira terra fofa (não areia, rocha, planta nem resíduo). No
        /// depósito de construção vira terra fofa (<see cref="StockItemOf"/>).
        /// </summary>
        static bool IsBlockItem(CellMaterial material) =>
            material != CellMaterial.Empty && material != CellMaterial.Rock && !CellMaterials.IsPlant(material) &&
            material != CellMaterial.TermiteRemains && material != CellMaterial.Refuse && material != CellMaterial.Nectar &&
            !CellMaterials.IsOre(material) && !Equipment.IsMetalGood(material) &&
            CellMaterials.ToDumped(material) == CellMaterial.Spoil;

        /// <summary>
        /// O que o depósito de construção guarda: o bloco de terra e a pedra, que fica pedra (pedido do desenvolvedor em
        /// 2026-12-04). A pedra guardada não serve à obra nem ao canteiro (<see cref="IsRockItem"/>); só à parede de pedra.
        /// </summary>
        static bool IsBlockDepotItem(CellMaterial material) => IsBlockItem(material) || material == CellMaterial.Rock;

        /// <summary>Item de pedra (guardado ou solto): bloco do depósito de construção que a obra e o canteiro não pegam.</summary>
        static bool IsRockItem(byte item) => item == StoredItems.Of(CellMaterial.Rock);

        void ResetStorageCounts()
        {
            System.Array.Clear(_storeIncoming, 0, KindSlots);
            System.Array.Clear(_storeOutgoing, 0, KindSlots);
            ResetWorkshopCounts();
            _looseTakers = 0;
            System.Array.Clear(_looseKindTakers, 0, KindSlots);
            _looseBlockTakers = 0;
            _plantsToBeds = 0;
            _gardenPlants = 0;
            _leafRoomTakers = 0;
        }

        /// <summary>Conta quem leva ou busca itens dos depósitos (no começo do Tick, junto das outras contagens).</summary>
        void CountStorage(Ant ant)
        {
            CountWorkshop(ant);
            if (ant.LooseItem >= 0)
            {
                if (ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.Loose && !ant.TakeLooseBlock)
                    _looseClaims.Add(ant.LooseItem);
                else
                    ant.LooseItem = -1;
            }
            // Mão vazia fora de uma viagem de água ou de terra da pilha: nada a levar; limpa o destino velho.
            if (ant.CarriedCount == 0 && ant.State != AntState.FetchingWater && ant.State != AntState.CarryingWater &&
                ant.State != AntState.FetchingSoil && ant.State != AntState.GatheringSoil && ant.State != AntState.TakingStored &&
                // A viagem ao depósito de nutrientes (REQ-115) leva o nutriente na boca, não na mão.
                !(ant.StoreTarget == StorageKind.Nutrients && (ant.State == AntState.Fetching || ant.State == AntState.Delivering)))
            {
                ant.StoreTarget = StorageKind.None;
                ant.FromStore = false;
                ant.GardenSupply = false;
            }
            if (ant.State == AntState.TakingStored && TakesLooseBlock(ant))
            {
                // Bloco solto: não sai do depósito; conta como item solto tomado (e a obra, como construtora).
                _looseTakers++;
                _looseBlockTakers++;
                if (ant.StoreUse == StoreUse.Build)
                {
                    _activeBuilders++;
                    _buildExtraLoad += ant.CarriedCount;
                }
                return;
            }
            if (ant.State == AntState.TakingStored)
            {
                switch (ant.StoreUse)
                {
                    case StoreUse.Loose:
                        _looseTakers++;
                        _looseKindTakers[(int)ant.LooseKind]++;
                        break;
                    case StoreUse.Plant: _storeOutgoing[(int)StorageKind.Food]++; _plantsToBeds++; break;
                    case StoreUse.BedPlant: _storeOutgoing[(int)StorageKind.Food]++; _plantsToBeds++; _gardenPlants++; break;
                    case StoreUse.LeafRoomPlant: _storeOutgoing[(int)StorageKind.Food]++; _leafRoomTakers++; break;
                    case StoreUse.Water: _storeOutgoing[(int)StorageKind.Water]++; _waterCarriers++; break;
                    case StoreUse.Build:
                        _storeOutgoing[(int)StorageKind.Blocks]++;
                        _activeBuilders++;
                        _buildExtraLoad += ant.CarriedCount; // completando a carga: os da mão mais o que vai pegar
                        break;
                    case StoreUse.FarmSand:
                    case StoreUse.FarmWater:
                    case StoreUse.Mushroom: break; // a fazenda conta os seus (CountFarm)
                    case StoreUse.Furnace: break; // CountFurnace marca o forno reservado
                    case StoreUse.Anvil: break; // CountAnvil marca a bigorna reservada
                    case StoreUse.Stove: break; // CountStove marca a estação reservada
                    case StoreUse.HospitalBed: break; // CountBed marca a cama reservada
                    case StoreUse.NurseryCrib: break; // CountCrib marca o berço reservado
                    case StoreUse.SchoolDesk: break; // CountDesk marca a carteira reservada
                    case StoreUse.FarmStall: break; // CountStall marca a baia reservada
                    case StoreUse.SoilRoom: break; // CountWasteCarrier conta a areia e a água a caminho
                    case StoreUse.SmelterOre: _storeOutgoing[(int)StorageKind.Ore]++; break;
                    case StoreUse.SmelterFuel: _storeOutgoing[(int)StorageKind.Litter]++; break;
                    case StoreUse.EquipTool:
                    case StoreUse.EquipWeapon:
                    case StoreUse.EquipArmor: break; // CountWorkshop conta quem vai vestir
                    default: _storeOutgoing[(int)StorageKind.Blocks]++; break; // terra fofa: CountCultivation conta o destino
                }
                return;
            }
            if (ant.StoreTarget != StorageKind.None)
                _storeIncoming[(int)ant.StoreTarget] += LoadOf(ant);
        }

        /// <summary>Itens que a formiga leva agora: os blocos de água na boca ou os pixels na mão (no mínimo 1).</summary>
        static int LoadOf(Ant ant) =>
            ant.State == AntState.CarryingWater ? Mathf.Max(1, ant.WaterLoad) : Mathf.Max(1, ant.CarriedCount);

        // ---------------------------------------------------------------- campos

        /// <summary>
        /// Campos dos depósitos: até as vagas livres (levar) e até os itens guardados (pegar), um par por tipo, e até os itens
        /// soltos que têm para onde ir. Roda antes dos campos do cultivo e da escavação, que usam as vagas e os itens.
        /// </summary>
        void BuildStorageFields()
        {
            _builtStoreVersion = _grid.StoreVersion;
            _builtSlotClaimHash = _slotClaimHash;
            _builtRoutingVersion = Routing.Version;
            BuildDepotFields();
            BuildEquipFields();
            BuildLooseField();
        }

        // Origens de cada tipo de depósito na rodada: vagas livres (levar) e itens guardados (pegar).
        readonly List<int>[] _depotPutSources = NewSourceLists(KindSlots);
        readonly List<int>[] _depotTakeSources = NewSourceLists(KindSlots);
        readonly int[] _depotReservedFree = new int[KindSlots];

        static List<int>[] NewSourceLists(int count)
        {
            var lists = new List<int>[count];
            for (int i = 0; i < count; i++)
                lists[i] = new List<int>();
            return lists;
        }

        /// <summary>
        /// Campos de todos os tipos de depósito. As origens saem por bloco de um cache (<see cref="DepotChunk"/>), refeito só
        /// no bloco em que alguma entrada da varredura mudou (PerformanceGuide 0.5); a concatenação segue a ordem dos blocos
        /// da varredura completa, então as listas, as contagens e os campos são os mesmos de antes. Os campos são
        /// atualizados na mesma ordem (por tipo, levar e depois pegar).
        /// </summary>
        void BuildDepotFields()
        {
            bool any = false;
            for (int k = 1; k < KindSlots; k++)
            {
                var kind = (StorageKind)k;
                _storeFree[k] = 0;
                _storeStock[k] = 0;
                _depotReservedFree[k] = 0;
                _depotPutSources[k].Clear();
                _depotTakeSources[k].Clear();
                if (kind == StorageKind.Blocks)
                    _blockDepotRocks = 0;
                if (_grid.StorageRoomCount(kind) == 0)
                {
                    if (!_storeFieldIdle[k])
                    {
                        _putFields[k].Invalidate();
                        _takeFields[k].Invalidate();
                        _storeFieldIdle[k] = true;
                    }
                    continue;
                }
                any = true;
                _storeFieldIdle[k] = false;
                _putFields[k] ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                _takeFields[k] ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            }
            if (!any)
                return;
            PrepareDepotChunks();
            int rocks = 0;
            RectInt area = _grid.Active;
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            int columns = _grid.ChunkColumns;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if (_grid.GetChunkStorageRoomCount(cx, cy) == 0)
                    continue;
                int c = cy * columns + cx;
                DepotChunk chunk = _depotChunks[c] ??= new DepotChunk();
                int version = _grid.GetChunkVersion(cx, cy), store = _grid.GetChunkStoreVersion(cx, cy);
                long overlay = _depotOverlay[c];
                if (chunk.Epoch != _depotEpoch || chunk.Version != version || chunk.StoreVersion != store ||
                    chunk.Overlay != overlay || _depotWalkDirty[c])
                {
                    ScanDepotChunk(chunk, cx, cy, area);
                    chunk.Epoch = _depotEpoch;
                    chunk.Version = version;
                    chunk.StoreVersion = store;
                    chunk.Overlay = overlay;
                    DepotChunkScans++;
                }
                // As células de um tipo só existem com o tipo pintado, então nenhum resultado em cache é de tipo parado.
                List<int> cells = chunk.Cells;
                List<byte> tags = chunk.Tags;
                for (int n = 0; n < cells.Count; n++)
                {
                    int tag = tags[n];
                    if ((tag & DepotTakeTag) != 0)
                        _depotTakeSources[tag & DepotKindMask].Add(cells[n]);
                    else
                        _depotPutSources[tag].Add(cells[n]);
                }
                for (int k = 1; k < KindSlots; k++)
                {
                    _storeFree[k] += chunk.Free[k];
                    _storeStock[k] += chunk.Stock[k];
                    _depotReservedFree[k] += chunk.Reserved[k];
                }
                rocks += chunk.Rocks;
            }
            _blockDepotRocks = rocks;
            for (int k = 1; k < KindSlots; k++)
            {
                if (_storeFieldIdle[k])
                    continue;
                _storeFree[k] += _depotReservedFree[k];
                UpdateField(_putFields[k], _depotPutSources[k]);
                UpdateField(_takeFields[k], _depotTakeSources[k]);
            }
        }

        /// <summary>
        /// Resultado da varredura de um bloco com depósito: as origens na ordem das células (marca de pegar ou de levar, por
        /// tipo) e as contagens do bloco. Vale enquanto as entradas da varredura nele não mudarem: estrutura
        /// (<see cref="PixelGrid.GetChunkVersion"/>), item, pintura, nutriente, água e sala pronta
        /// (<see cref="PixelGrid.GetChunkStoreVersion"/>), caminhabilidade (<see cref="WalkabilityMap.ChangedCells"/>),
        /// reservas de vaga e células de oficina (<see cref="_depotOverlay"/>) e o que vale para todos (<see cref="_depotEpoch"/>).
        /// </summary>
        sealed class DepotChunk
        {
            public int Epoch = -1, Version, StoreVersion;
            public long Overlay;
            public readonly List<int> Cells = new List<int>();
            public readonly List<byte> Tags = new List<byte>();
            public readonly int[] Free = new int[KindSlots], Stock = new int[KindSlots], Reserved = new int[KindSlots];
            public int Rocks;
        }

        const int DepotTakeTag = 0x80, DepotKindMask = 0x7F;
        DepotChunk[] _depotChunks;
        // Resumo por bloco das reservas de vaga e das células de oficina (conjuntos pequenos, refeitos a cada rodada).
        long[] _depotOverlay;
        readonly List<int> _depotOverlayTouched = new List<int>();
        bool[] _depotWalkDirty;
        readonly List<int> _depotWalkTouched = new List<int>();
        // Muda o que vale para todos os blocos: área ativa, capacidade dos depósitos, penalidade de sala inacabada, registro
        // de caminhabilidade estourado.
        int _depotEpoch;
        RectInt _depotArea;
        int _depotCapacityVersion = -1;
        bool _depotPenalty;

        /// <summary>Blocos de depósito varridos de novo (o resto veio do cache). Diagnóstico do benchmark.</summary>
        internal int DepotChunkScans;

        /// <summary>Acerta, antes da passada pelos blocos, o que invalida o cache: o geral, a caminhabilidade e as reservas.</summary>
        void PrepareDepotChunks()
        {
            int chunks = _grid.ChunkColumns * _grid.ChunkRows;
            if (_depotChunks == null)
            {
                _depotChunks = new DepotChunk[chunks];
                _depotOverlay = new long[chunks];
                _depotWalkDirty = new bool[chunks];
            }
            if (_grid.Active != _depotArea || _grid.StoreCapacityVersion != _depotCapacityVersion ||
                _grid.UnfinishedRoomPenalty != _depotPenalty || _walkability.ChangesOverflowed)
            {
                _depotArea = _grid.Active;
                _depotCapacityVersion = _grid.StoreCapacityVersion;
                _depotPenalty = _grid.UnfinishedRoomPenalty;
                _depotEpoch++;
            }

            foreach (int c in _depotWalkTouched)
                _depotWalkDirty[c] = false;
            _depotWalkTouched.Clear();
            // A lista vem desde a última rodada (a etapa dos depósitos roda depois da caminhabilidade e antes de ela ser limpa).
            foreach (int cell in _walkability.ChangedCells)
            {
                int c = ChunkIndexOf(cell);
                if (_depotWalkDirty[c])
                    continue;
                _depotWalkDirty[c] = true;
                _depotWalkTouched.Add(c);
            }

            foreach (int c in _depotOverlayTouched)
                _depotOverlay[c] = 0;
            _depotOverlayTouched.Clear();
            AddDepotOverlay(_slotClaims, 0x1L);
            AddDepotOverlay(_furnaceCells, 0x2L);
            AddDepotOverlay(_anvilCells, 0x3L);
            AddDepotOverlay(_stoveCells, 0x4L);
            AddDepotOverlay(_bedCells, 0x5L);
            AddDepotOverlay(_cribCells, 0x6L);
            AddDepotOverlay(_deskCells, 0x7L);
            AddDepotOverlay(_stallSiteCells, 0x8L);
        }

        void AddDepotOverlay(HashSet<int> cells, long salt)
        {
            foreach (int cell in cells)
            {
                int c = ChunkIndexOf(cell);
                if (_depotOverlay[c] == 0)
                    _depotOverlayTouched.Add(c);
                // Soma de valores bem espalhados: independe da ordem do conjunto e muda quando qualquer célula entra ou sai.
                ulong z = (ulong)(((long)cell << 3) | salt) + 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                _depotOverlay[c] += (long)(z | 1UL);
            }
        }

        int ChunkIndexOf(int cell)
        {
            int w = _grid.Width;
            return (cell / w >> PixelGrid.ChunkShift) * _grid.ChunkColumns + (cell % w >> PixelGrid.ChunkShift);
        }

        /// <summary>Varre as células de depósito do bloco (a mesma regra da varredura completa de antes) e guarda o resultado.</summary>
        void ScanDepotChunk(DepotChunk chunk, int cx, int cy, RectInt area)
        {
            chunk.Cells.Clear();
            chunk.Tags.Clear();
            System.Array.Clear(chunk.Free, 0, KindSlots);
            System.Array.Clear(chunk.Stock, 0, KindSlots);
            System.Array.Clear(chunk.Reserved, 0, KindSlots);
            chunk.Rocks = 0;
            byte[] rooms = _grid.StorageRoomRaw;
            bool[] walkable = _walkability.WalkableCells;
            int w = _grid.Width;
            int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift);
            int x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
            int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift);
            int y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                // Vetores crus: a maior parte das células dos blocos com depósito não é depósito (ou não é caminhável).
                int index = y * w + x;
                int k = rooms[index];
                if (k <= 0 || k >= KindSlots || !walkable[index])
                    continue;
                var kind = (StorageKind)k;
                byte item = _grid.GetStored(x, y);
                // O depósito de nutrientes (REQ-115) guarda o nutriente na camada dele, não como item.
                if (kind == StorageKind.Nutrients && _grid.HasNutrient(x, y))
                {
                    chunk.Cells.Add(index);
                    chunk.Tags.Add((byte)(k | DepotTakeTag));
                    chunk.Stock[k]++;
                }
                // A pedra guardada no depósito de construção não conta como estoque para a obra e o canteiro.
                else if (kind == StorageKind.Blocks && IsRockItem(item))
                    chunk.Rocks += _grid.GetStoredAmount(x, y);
                else if (item != StoredItems.None && StoredItems.KindOf(item) == kind)
                {
                    chunk.Cells.Add(index);
                    chunk.Tags.Add((byte)(k | DepotTakeTag));
                    chunk.Stock[k] += _grid.GetStoredAmount(x, y);
                }
                // Com pilha (REQ-072), a célula com item ainda pode ter vaga para mais um igual: conta o que falta nela.
                if (IsPutSpot(x, y, kind))
                {
                    int room = _grid.CellCapacity(x, y, kind) - (item == StoredItems.None ? 0 : _grid.GetStoredAmount(x, y));
                    // A vaga reservada por uma ordem conta como livre (quem vai a ela está em _storeIncoming), mas sai do
                    // campo: as outras formigas descem para outra.
                    if (_slotClaims.Contains(index))
                        chunk.Reserved[k] += room;
                    else
                    {
                        chunk.Cells.Add(index);
                        chunk.Tags.Add((byte)k);
                        chunk.Free[k] += room;
                    }
                }
            }
        }

        /// <summary>
        /// Vaga livre do depósito: célula dele sem material, nutriente nem água, caminhável, livre ou com uma pilha de item
        /// do tipo que ainda não a enche (REQ-072). Não diz qual item cabe: só itens iguais dividem a célula
        /// (<see cref="IsPutSpotFor"/>).
        /// </summary>
        bool IsPutSpot(int x, int y, StorageKind kind)
        {
            if (_grid.GetStorageRoom(x, y) != kind || _grid.IsSolid(x, y) || _grid.HasNutrient(x, y) || _grid.HasWater(x, y) ||
                !_walkability.IsWalkable(x, y) || IsWorkshopStructureCell(_grid.ToIndex(x, y)))
                return false;
            byte item = _grid.GetStored(x, y);
            return item == StoredItems.None || StoredItems.KindOf(item) == kind && _grid.HasStoredRoom(x, y);
        }

        /// <summary>Vaga do depósito em que o item cabe: livre, ou com uma pilha do mesmo item que ainda não a enche.</summary>
        bool IsPutSpotFor(int x, int y, StorageKind kind, byte item) =>
            IsPutSpot(x, y, kind) && _grid.StoredRoomFor(x, y, item) > 0;

        /// <summary>O item que a formiga guarda no depósito do tipo: água, areia, terra fofa ou o que tem na mão.</summary>
        static byte StockItemOf(Ant ant, StorageKind kind) =>
            kind == StorageKind.Water ? StoredItems.Water
            : kind == StorageKind.Sand ? StoredItems.Sand
            : StoredItems.Of(kind == StorageKind.Blocks && ant.Carried != CellMaterial.Rock ? CellMaterial.Spoil : ant.Carried);

        /// <summary>
        /// Item solto: fora do depósito do tipo dele (e fora da área de resíduos, se for resíduo, que se decompõe onde está).
        /// Só entra no campo se tem destino agora: planta com depósito de alimentos com vaga ou canteiro esperando; terra
        /// sempre (depósito ou despejo); água com depósito de água com vaga ou canteiro esperando.
        /// </summary>
        void BuildLooseField()
        {
            _looseCount = 0;
            _loosePlants = 0;
            _looseFoodItems = _looseWaterItems = _looseHeldItems = _looseOtherItems = 0;
            _looseBlockItems = 0;
            _looseBlockSources.Clear();
            for (int k = 0; k < KindSlots; k++)
            {
                _looseKindSources[k].Clear();
                _looseKindDirty[k] = true;
            }
            if (_grid.StoredCount(StorageKind.Food) + _grid.StoredCount(StorageKind.Blocks) + _grid.StoredCount(StorageKind.Water) +
                _grid.StoredCount(StorageKind.Sand) + _grid.StoredCount(StorageKind.Mushroom) +
                _grid.StoredCount(StorageKind.Litter) + _grid.StoredCount(StorageKind.Nectar) + _grid.StoredCount(StorageKind.Ore) +
                _grid.StoredCount(StorageKind.Forge) + _grid.StoredCount(StorageKind.Armory) + _grid.StoredCount(StorageKind.Wardrobe) == 0)
            {
                if (!_looseFieldIdle)
                {
                    _looseField.Invalidate();
                    _looseFieldIdle = true;
                }
                UpdateLooseBlockField();
                return;
            }
            _sources.Clear();
            RectInt area = _grid.Active;
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if (_grid.GetChunkStoredCount(cx, cy) == 0)
                    continue;
                int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift);
                int x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift);
                int y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    if (!IsLooseItem(x, y, out StorageKind kind))
                        continue;
                    if (kind == StorageKind.Food)
                        _loosePlants++;
                    if (!LooseHasDestination(kind) || !_walkability.IsWalkable(x, y))
                        continue;
                    _sources.Add(_grid.ToIndex(x, y));
                    _looseKindSources[(int)kind].Add(_grid.ToIndex(x, y));
                    if (kind == StorageKind.Food)
                        _looseFoodItems++;
                    else if (kind == StorageKind.Water)
                        _looseWaterItems++;
                    else if (IsHeldUntilDepot(kind))
                        _looseHeldItems++;
                    else
                        _looseOtherItems++;
                    // A pedra solta segue pelo campo dos itens soltos (depósito ou despejo), não pelo dos blocos da obra.
                    if (kind == StorageKind.Blocks && !IsRockItem(_grid.GetStored(x, y)))
                        _looseBlockSources.Add(_grid.ToIndex(x, y));
                }
            }
            _looseCount = _sources.Count;
            UpdateLooseBlockField();
            if (_looseCount == 0 && _looseFieldIdle)
                return;
            _looseFieldIdle = false;
            _looseField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            UpdateField(_looseField, _sources);
            _sources.Clear();
        }

        /// <summary>
        /// Campo até os itens soltos de um tipo só (REQ-193), refeito na primeira vez em que alguma formiga o pede depois da
        /// rodada de campos (<see cref="BuildLooseField"/> guarda as origens). <c>null</c> = nenhum item do tipo com destino.
        /// </summary>
        FlowField LooseKindField(StorageKind kind)
        {
            int k = (int)kind;
            List<int> sources = _looseKindSources[k];
            if (_looseKindDirty[k])
            {
                _looseKindDirty[k] = false;
                if (sources.Count > 0)
                {
                    _looseKindFields[k] ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                    UpdateField(_looseKindFields[k], sources);
                }
            }
            return sources.Count > 0 ? _looseKindFields[k] : null;
        }

        /// <summary>Itens soltos do tipo que o destino ainda aceita, menos as formigas que já saíram para buscar um dele.</summary>
        int LooseKindWanted(StorageKind kind)
        {
            int k = (int)kind;
            return Mathf.Clamp(LooseRoom(kind), 0, _looseKindSources[k].Count) - _looseKindTakers[k];
        }

        /// <summary>
        /// Busca um item solto que vai ao depósito do tipo (a linha dele na prioridade da aba Depósitos, REQ-193), nas mesmas
        /// regras de <see cref="TryStartLoose"/>.
        /// </summary>
        bool TryStartLooseOf(Ant ant, StorageKind kind) =>
            (ant.TaskRole == AntRole.Worker || ant.TaskRole == AntRole.Carrier || ant.TaskRole == AntRole.Midden) &&
            _looseKindSources[(int)kind].Count > 0 && SectionAllows(WorkSection.PickItems, ant) && LooseKindWanted(kind) > 0 &&
            TryStartTake(ant, StoreUse.Loose, looseKind: kind);

        /// <summary>Refaz o campo até os blocos de terra e pedra soltos (<see cref="_looseBlockSources"/>, já contados).</summary>
        void UpdateLooseBlockField()
        {
            _looseBlockItems = _looseBlockSources.Count;
            if (_looseBlockItems == 0)
            {
                if (!_looseBlockFieldIdle)
                {
                    _looseBlockField.Invalidate();
                    _looseBlockFieldIdle = true;
                }
                return;
            }
            _looseBlockFieldIdle = false;
            _looseBlockField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            UpdateField(_looseBlockField, _looseBlockSources);
            _looseBlockSources.Clear();
        }

        /// <summary>Usos em que a formiga pode ir a um bloco solto (<see cref="Ant.TakeLooseBlock"/>).</summary>
        static bool IsLooseBlockUse(StoreUse use) => use == StoreUse.Loose || use == StoreUse.Build || use == StoreUse.Soil;

        static bool TakesLooseBlock(Ant ant) => ant.TakeLooseBlock && IsLooseBlockUse(ant.StoreUse);

        /// <summary>Há bloco solto a até <see cref="RefillReach"/> passos da formiga.</summary>
        bool LooseBlockNear(Ant ant)
        {
            if (_looseBlockFieldIdle)
                return false;
            int d = _looseBlockField.Get(ant.X, ant.Y);
            return d != FlowField.Unreachable && d <= RefillReach;
        }

        bool IsLooseItem(int x, int y, out StorageKind kind)
        {
            byte item = _grid.GetStored(x, y);
            kind = StoredItems.KindOf(item);
            // A folha ou a terra que a área de resíduos está convertendo fica onde está (modo da área, ver WasteMode), e o que
            // a fazenda segura (cochos, areia sem depósito de areia, cogumelo sem depósito de cogumelos) também. A gota de
            // néctar só sai do pé da flor (e o minério, de onde ficou) para um depósito do tipo com vaga.
            return kind != StorageKind.None && kind != StorageKind.Waste && _grid.GetStorageRoom(x, y) != kind &&
                   !IsConversionInput(x, y, item) && !IsFarmHeld(x, y, item) && !IsWorkshopInput(x, y, item) &&
                   (!IsHeldUntilDepot(kind) || StockOpen(kind) && _storeFree[(int)kind] > 0);
        }

        bool LooseHasDestination(StorageKind kind)
        {
            switch (kind)
            {
                case StorageKind.Food: return StockOpen(StorageKind.Food) ? _storeFree[(int)StorageKind.Food] > 0 : PlantDemand > 0;
                case StorageKind.Water: return StockOpen(StorageKind.Water) ? _storeFree[(int)StorageKind.Water] > 0 : _bedsAwaitingWater > 0;
                default: return !IsHeldUntilDepot(kind) || StockOpen(kind) && _storeFree[(int)kind] > 0;
            }
        }

        /// <summary>
        /// Quantos itens soltos do tipo o destino ainda aceita, descontado o que já está a caminho: vagas do depósito menos as
        /// formigas indo para ele, ou o pedido dos canteiros (e das folhas da sala Gotas de Orvalho) menos o que já está na mão
        /// ou reservado no chão. Terra não tem limite (o despejo aceita tudo). Para um depósito, também o que o limite da
        /// seção dele ainda aceita: no limite, ninguém sai buscando o que não vai poder guardar.
        /// </summary>
        int LooseRoom(StorageKind kind)
        {
            const int food = (int)StorageKind.Food, water = (int)StorageKind.Water;
            switch (kind)
            {
                case StorageKind.Food:
                    return StockOpen(StorageKind.Food)
                        ? Mathf.Min(_storeFree[food] - _storeIncoming[food], StockSectionRoom(kind))
                        : PlantDemand - _plantsInFlight - _plantsToBeds - _debrisClaims;
                case StorageKind.Water:
                    return StockOpen(StorageKind.Water)
                        ? Mathf.Min(_storeFree[water] - _storeIncoming[water], StockSectionRoom(kind))
                        : _bedsAwaitingWater - _waterCarriers;
                default:
                    if (!IsHeldUntilDepot(kind))
                        return int.MaxValue;
                    return StockOpen(kind) ? Mathf.Min(_storeFree[(int)kind] - _storeIncoming[(int)kind], StockSectionRoom(kind)) : 0;
            }
        }

        /// <summary>Itens soltos que ainda cabem no destino deles, menos as formigas que já saíram para buscar algum.</summary>
        int LooseWanted =>
            Mathf.Clamp(LooseRoom(StorageKind.Food), 0, _looseFoodItems) + Mathf.Clamp(LooseRoom(StorageKind.Water), 0, _looseWaterItems) +
            Mathf.Clamp(HeldLooseRoom, 0, _looseHeldItems) + _looseOtherItems - _looseTakers;

        int HeldLooseRoom =>
            Mathf.Max(0, LooseRoom(StorageKind.Nectar)) + Mathf.Max(0, LooseRoom(StorageKind.Ore)) + Mathf.Max(0, LooseRoom(StorageKind.Forge)) +
            Mathf.Max(0, LooseRoom(StorageKind.Armory)) + Mathf.Max(0, LooseRoom(StorageKind.Wardrobe));

        // ---------------------------------------------------------------- levar ao depósito

        /// <summary>
        /// Com o que tem na mão (ou a água na boca), vai guardar no depósito do tipo, se ele tem vaga sem ninguém a caminho e
        /// é alcançável de onde a formiga está. O estado não muda (<see cref="AntState.Carrying"/> ou
        /// <see cref="AntState.CarryingWater"/>): <see cref="Ant.StoreTarget"/> desvia a entrega para <see cref="UpdateStocking"/>.
        /// </summary>
        bool TryStartStock(Ant ant, StorageKind kind)
        {
            int k = (int)kind;
            FlowField field = _putFields[k];
            if (!HasDepot(kind) || !DepotSectionAllows(kind, ant) || field == null || _storeFieldIdle[k] || _storeFree[k] - _storeIncoming[k] <= 0 ||
                field.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ReleaseDumpSide(ant);
            ant.StoreTarget = kind;
            _storeIncoming[k] += LoadOf(ant);
            return true;
        }

        /// <summary>A seção do depósito (se ele tem uma) aceita a formiga: ativa e com vaga no limite, ou ela já é dela.</summary>
        bool DepotSectionAllows(StorageKind kind, Ant ant) =>
            !DepotRoutedOff(kind) && (!WorkPolicy.TryGetDepotSection(kind, out WorkSection section) || SectionAllows(section, ant));

        /// <summary>
        /// Leva o item à vaga reservada da ordem (<see cref="Ant.OrderSlot"/>) pelo caminho guardado e o guarda nela. Sem vaga
        /// reservada, reserva a mais perto pelo campo das vagas; se a vaga deixar de servir no caminho, reserva outra na hora,
        /// em vez de seguir o campo com o item na mão. Sem vaga nem caminho, desiste do depósito.
        /// </summary>
        void UpdateStocking(Ant ant)
        {
            StorageKind kind = ant.StoreTarget;
            FlowField field = _putFields[(int)kind];
            int d = field != null && HasDepot(kind) && !_storeFieldIdle[(int)kind] ? field.Get(ant.X, ant.Y) : FlowField.Unreachable;
            int w = _grid.Width;
            if (ant.OrderSlot >= 0 && !IsPutSpotFor(ant.OrderSlot % w, ant.OrderSlot / w, kind, StockItemOf(ant, kind)))
                ReleaseSlot(ant);
            if (ant.OrderSlot < 0)
            {
                if (d == FlowField.Unreachable)
                {
                    AbandonStock(ant);
                    return;
                }
                if (!ReserveSlot(ant, kind, field))
                {
                    // Todas as vagas perto já têm dona: espera o campo ser refeito sem elas.
                    Hold(ant);
                    return;
                }
            }
            int sx = ant.OrderSlot % w, sy = ant.OrderSlot / w;
            if (Mathf.Abs(sx - ant.X) <= 1 && Mathf.Abs(sy - ant.Y) <= 1 && TryPutStored(ant, kind))
                return;
            if (StepPath(ant) > 0)
                return;
            // Sem caminho (acabou de pegar a água: a vaga foi travada antes de sair) ou caminho cortado: troca a vaga pela
            // livre mais perto de onde está, com caminho novo. Uma busca longa até a vaga antiga, repetida a cada passo
            // enquanto falhasse, pesava demais com centenas de formigas.
            ReleaseSlot(ant);
            if (d == FlowField.Unreachable || !ReserveSlot(ant, kind, field))
            {
                Hold(ant);
                return;
            }
            StepPath(ant);
        }

        /// <summary>
        /// Reserva a vaga livre mais perto pelo campo das vagas (sem dona) e guarda o caminho até ela. A célula de chegada do
        /// campo pode já ter sido reservada neste mesmo passo (o campo é de antes): aí vale uma vizinha livre dela.
        /// </summary>
        bool ReserveSlot(Ant ant, StorageKind kind, FlowField field)
        {
            if (!TracePath(ant, field, out int x, out int y, out _))
                return false;
            byte item = StockItemOf(ant, kind);
            for (int k = -1; k < 8; k++)
            {
                int tx = k < 0 ? x : x + AntNavigation.Dx[k], ty = k < 0 ? y : y + AntNavigation.Dy[k];
                if (!_grid.InBounds(tx, ty) || !IsPutSpotFor(tx, ty, kind, item) || _slotClaims.Contains(_grid.ToIndex(tx, ty)))
                    continue;
                ant.OrderSlot = _grid.ToIndex(tx, ty);
                ClaimSlot(ant.OrderSlot);
                return true;
            }
            // Várias chegaram juntas ao mesmo ponto do campo (de antes das reservas): a vaga livre mais perto dali.
            int slot = NearestFreeSlot(x, y, kind, item);
            int end = ant.SeekLast >= 0 ? ant.SeekLast : _grid.ToIndex(ant.X, ant.Y);
            if (slot < 0 || !AppendPathTo(ant, end, slot, SlotSearchLimit))
            {
                ant.ClearSeek();
                return false;
            }
            ant.OrderSlot = slot;
            ClaimSlot(slot);
            return true;
        }

        /// <summary>Teto de células da busca local de vaga livre (<see cref="NearestFreeSlot"/>).</summary>
        const int SlotSearchLimit = 4000;

        /// <summary>
        /// Vaga livre e sem dona em que <paramref name="item"/> cabe, mais perto de (<paramref name="x"/>, <paramref name="y"/>)
        /// andando pelas células caminháveis; -1 = nenhuma.
        /// </summary>
        int NearestFreeSlot(int x, int y, StorageKind kind, byte item)
        {
            int w = _grid.Width;
            int start = y * w + x;
            if (!_walkability.IsWalkableAt(start))
                return -1;
            int stamp = ++_floodCounter;
            int head = 0, tail = 0;
            _floodStamp[start] = stamp;
            _floodQueue[tail++] = start;
            while (head < tail)
            {
                int i = _floodQueue[head++];
                int cx = i % w, cy = i / w;
                if (IsPutSpotFor(cx, cy, kind, item) && !_slotClaims.Contains(i))
                    return i;
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + AntNavigation.Dx[k], ny = cy + AntNavigation.Dy[k];
                    if (!_walkability.IsWalkable(nx, ny))
                        continue;
                    int n = ny * w + nx;
                    if (_floodStamp[n] == stamp || tail >= SlotSearchLimit)
                        continue;
                    _floodStamp[n] = stamp;
                    _floodQueue[tail++] = n;
                }
            }
            return -1;
        }

        /// <summary>
        /// Vaga livre e sem dona mais perto de (<paramref name="x"/>, <paramref name="y"/>) pelo campo das vagas, sem guardar
        /// caminho (a formiga ainda vai buscar o item). -1 = nenhuma.
        /// </summary>
        int FindFreeSlot(StorageKind kind, int x, int y, byte item)
        {
            FlowField field = _putFields[(int)kind];
            if (field == null || _storeFieldIdle[(int)kind])
                return -1;
            int d = field.Get(x, y), previous = -1, steps = 0;
            if (d == FlowField.Unreachable)
                return -1;
            while (d > 0 && steps++ < MaxSeekPath)
            {
                int k = DownhillDirection(x, y, field, previous);
                if (k < 0)
                    return -1;
                previous = k;
                x += AntNavigation.Dx[k];
                y += AntNavigation.Dy[k];
                d = field.Get(x, y);
            }
            for (int k = -1; k < 8; k++)
            {
                int tx = k < 0 ? x : x + AntNavigation.Dx[k], ty = k < 0 ? y : y + AntNavigation.Dy[k];
                if (_grid.InBounds(tx, ty) && IsPutSpotFor(tx, ty, kind, item) && !_slotClaims.Contains(_grid.ToIndex(tx, ty)))
                    return _grid.ToIndex(tx, ty);
            }
            return NearestFreeSlot(x, y, kind, item);
        }

        /// <summary>Trava a vaga do depósito para a ordem de uma formiga; o campo das vagas a tira na próxima rodada.</summary>
        void ClaimSlot(int index)
        {
            if (_slotClaims.Add(index))
                _slotClaimHash += index * 2654435761L;
        }

        /// <summary>Larga a vaga reservada (e o caminho até ela).</summary>
        void ReleaseSlot(Ant ant)
        {
            if (ant.OrderSlot >= 0 && _slotClaims.Remove(ant.OrderSlot))
                _slotClaimHash -= ant.OrderSlot * 2654435761L;
            ant.OrderSlot = -1;
            ant.ClearSeek();
        }

        /// <summary>
        /// Refaz a trava da vaga a cada passo, como as outras reservas: vale enquanto a formiga leva (ou vai buscar) algo para
        /// o depósito; fora disso a ordem acabou e a vaga se solta.
        /// </summary>
        void CountSlotOrder(Ant ant)
        {
            if (ant.OrderSlot < 0)
                return;
            bool onOrder = ant.StoreTarget != StorageKind.None &&
                           (ant.State == AntState.Carrying || ant.State == AntState.CarryingWater || ant.State == AntState.FetchingWater);
            if (onOrder)
                ClaimSlot(ant.OrderSlot);
            else
                ant.OrderSlot = -1;
        }

        bool TryPutStored(Ant ant, StorageKind kind)
        {
            byte item = StockItemOf(ant, kind);
            for (int k = -1; k < 8; k++)
            {
                int x = k < 0 ? ant.X : ant.X + AntNavigation.Dx[k];
                int y = k < 0 ? ant.Y : ant.Y + AntNavigation.Dy[k];
                if (!_grid.InBounds(x, y) || !IsPutSpotFor(x, y, kind, item))
                    continue;
                // Com ordem, só a vaga dela; sem ordem, nunca a vaga de outra.
                int index = _grid.ToIndex(x, y);
                if (ant.OrderSlot >= 0 ? index != ant.OrderSlot : _slotClaims.Contains(index))
                    continue;
                _grid.SetStored(x, y, item, kind == StorageKind.Water ? (byte)128 : ant.CarriedShade);
                Emit(SfxId.Drop, x, y);
                StoredItemsTotal++;
                if (x != ant.X)
                    ant.FacingX = x > ant.X ? 1 : -1;
                ant.Cooldown = _settings.DropSeconds;
                ReleaseSlot(ant);
                if (kind == StorageKind.Water)
                {
                    // Com mais água na boca (carregadora), segue para outra vaga: UpdateStocking reserva a próxima.
                    if (ant.WaterLoad > 1)
                    {
                        ant.WaterLoad--;
                        return true;
                    }
                    ant.WaterLoad = 0;
                    ant.StoreTarget = StorageKind.None;
                    EndWaterTrip(ant);
                    return true;
                }
                ant.DropTop();
                if (ant.CarriedCount == 0)
                {
                    ant.StoreTarget = StorageKind.None;
                    ant.State = AntState.Idle;
                }
                return true;
            }
            return false;
        }

        /// <summary>O depósito deixou de ter vaga ou caminho: entrega o que leva pelo caminho de sempre.</summary>
        void AbandonStock(Ant ant)
        {
            ReleaseSlot(ant);
            StorageKind kind = ant.StoreTarget;
            ant.StoreTarget = StorageKind.None;
            if (kind == StorageKind.Water)
                return; // segue em CarryingWater: canteiro esperando, senão a água volta ao mapa
            if (kind == StorageKind.Food)
            {
                ant.FromStore = true; // não tenta o depósito de novo: vai aos canteiros
                ant.State = AntState.Carrying;
                return;
            }
            if (ant.Carried == CellMaterial.GlowMushroom || ant.Carried == CellMaterial.Nectar || CellMaterials.IsOre(ant.Carried) ||
                Equipment.IsMetalGood(ant.Carried))
            {
                ReturnHeldItem(ant); // cogumelo, néctar, minério, barra e equipamento não vão ao despejo: ficam no chão como item solto
                return;
            }
            ant.State = AntState.Carrying;
            AssignDumpSide(ant);
        }

        /// <summary>Itens que as formigas guardaram nos depósitos desde o começo do mapa (não vai para o save).</summary>
        public int StoredItemsTotal { get; private set; }

        // ---------------------------------------------------------------- pegar do depósito

        /// <summary>
        /// Vai pegar um item guardado para <paramref name="use"/>: do depósito do tipo (ou um item solto, em
        /// <see cref="StoreUse.Loose"/>), se há item que ninguém foi buscar e caminho até ele. Com
        /// <paramref name="looseBlock"/> (obra, canteiro ou guardar), só um bloco de terra ou pedra solto.
        /// </summary>
        bool TryStartTake(Ant ant, StoreUse use, bool looseBlock = false, StorageKind looseKind = StorageKind.None)
        {
            FlowField field;
            if (looseKind != StorageKind.None)
            {
                field = LooseKindField(looseKind);
                if (LooseWanted <= 0)
                    return false;
            }
            else if (looseBlock)
            {
                field = _looseBlockFieldIdle ? null : _looseBlockField;
                if (_looseBlockItems - _looseBlockTakers <= 0)
                    return false;
            }
            else if (use == StoreUse.Loose)
            {
                field = _looseFieldIdle ? null : _looseField;
                if (LooseWanted <= 0)
                    return false;
            }
            else
            {
                int k = (int)KindOf(use);
                field = _storeFieldIdle[k] ? null : _takeFields[k];
                if (_storeStock[k] - _storeOutgoing[k] <= 0)
                    return false;
            }
            if (field == null || field.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            // Item solto: reserva um item que ninguém pegou, com o caminho até ele (uma formiga por item).
            if (use == StoreUse.Loose && !looseBlock && !ReserveLooseItem(ant, field, looseKind))
                return false;
            ReleaseDumpSide(ant);
            ant.State = AntState.TakingStored;
            ant.StoreUse = use;
            ant.StoreTarget = StorageKind.None;
            ant.TakeLooseBlock = looseBlock;
            ant.LooseKind = looseKind;
            // Conta já neste passo, para as formigas que decidem depois verem o item tomado.
            if (looseBlock)
            {
                _looseTakers++;
                _looseBlockTakers++;
                if (use == StoreUse.Build)
                    _activeBuilders++;
                else if (use == StoreUse.Soil)
                {
                    if (ant.DewJob)
                        _dewCarriers++;
                    else
                        _soilCarriers++;
                }
                UpdateTaking(ant);
                return true;
            }
            switch (use)
            {
                case StoreUse.Loose: _looseTakers++; _looseKindTakers[(int)looseKind]++; break;
                case StoreUse.Plant: _storeOutgoing[(int)StorageKind.Food]++; _plantsToBeds++; break;
                case StoreUse.BedPlant: _storeOutgoing[(int)StorageKind.Food]++; _plantsToBeds++; _gardenPlants++; break;
                case StoreUse.LeafRoomPlant: _storeOutgoing[(int)StorageKind.Food]++; _leafRoomTakers++; break;
                case StoreUse.Water: _storeOutgoing[(int)StorageKind.Water]++; _waterCarriers++; break;
                case StoreUse.Build: _storeOutgoing[(int)StorageKind.Blocks]++; _activeBuilders++; break;
                case StoreUse.SmelterOre: _storeOutgoing[(int)StorageKind.Ore]++; break;
                case StoreUse.SmelterFuel: _storeOutgoing[(int)StorageKind.Litter]++; break;
                default:
                    _storeOutgoing[(int)StorageKind.Blocks]++;
                    if (ant.DewJob)
                        _dewCarriers++;
                    else
                        _soilCarriers++;
                    break;
            }
            UpdateTaking(ant);
            return true;
        }

        /// <summary>Teto de células da busca local de item solto sem dona (<see cref="NearestFreeLoose"/>).</summary>
        const int LooseSearchLimit = 4000;

        /// <summary>
        /// Reserva o item solto sem dona mais perto pelo campo (<see cref="Ant.LooseItem"/>) e guarda o caminho até ele. O campo
        /// é de antes das reservas: chegando a um item que já tem dona, vale o livre mais perto dali (como
        /// <see cref="ReserveSlot"/>). <c>false</c> = nenhum item livre ao alcance; a formiga não sai.
        /// </summary>
        bool ReserveLooseItem(Ant ant, FlowField field, StorageKind kind)
        {
            ant.LooseItem = -1;
            // Uma busca sem item livre neste passo vale para as outras formigas do mesmo tipo: sem ela, cada ociosa refazia
            // a busca local inteira a cada passo.
            int slot = kind == StorageKind.None ? KindSlots : (int)kind;
            if (_looseFailTick[slot] == _seekTick)
                return false;
            if (!TracePath(ant, field, out int x, out int y, out _))
                return false;
            int item = NearestFreeLoose(x, y, kind);
            int end = ant.SeekLast >= 0 ? ant.SeekLast : _grid.ToIndex(ant.X, ant.Y);
            if (item < 0 || !AppendPathTo(ant, end, item, LooseSearchLimit))
            {
                ant.ClearSeek();
                _looseFailTick[slot] = _seekTick;
                return false;
            }
            ant.LooseItem = item;
            _looseClaims.Add(item);
            return true;
        }

        /// <summary>
        /// Célula caminhável com item solto que tem destino, do tipo pedido (<see cref="StorageKind.None"/> = qualquer) e sem
        /// dona, mais perto de (<paramref name="x"/>, <paramref name="y"/>) andando pelas células caminháveis; -1 = nenhuma.
        /// </summary>
        int NearestFreeLoose(int x, int y, StorageKind kind)
        {
            int w = _grid.Width;
            int start = y * w + x;
            if (!_walkability.IsWalkableAt(start))
                return -1;
            int stamp = ++_floodCounter;
            int head = 0, tail = 0;
            _floodStamp[start] = stamp;
            _floodQueue[tail++] = start;
            while (head < tail)
            {
                int i = _floodQueue[head++];
                if (IsFreeLooseItem(i, kind))
                    return i;
                int cx = i % w, cy = i / w;
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + AntNavigation.Dx[k], ny = cy + AntNavigation.Dy[k];
                    if (!_walkability.IsWalkable(nx, ny))
                        continue;
                    int n = ny * w + nx;
                    if (_floodStamp[n] == stamp || tail >= LooseSearchLimit)
                        continue;
                    _floodStamp[n] = stamp;
                    _floodQueue[tail++] = n;
                }
            }
            return -1;
        }

        /// <summary>Item solto que vai a algum lugar, do tipo pedido, e que nenhuma formiga reservou.</summary>
        bool IsFreeLooseItem(int index, StorageKind kind)
        {
            int w = _grid.Width;
            int x = index % w, y = index / w;
            return !_looseClaims.Contains(index) && IsLooseItem(x, y, out StorageKind found) && LooseHasDestination(found) &&
                   (kind == StorageKind.None || found == kind);
        }

        /// <summary>
        /// Um passo de quem vai buscar o item solto que reservou: pega ao chegar ao lado dele; sumido o item (outra o levou) ou
        /// cortado o caminho, reserva outro a partir de onde está.
        /// </summary>
        void UpdateLooseTaking(Ant ant, FlowField field)
        {
            int w = _grid.Width;
            int tx = ant.LooseItem % w, ty = ant.LooseItem / w;
            bool valid = IsLooseItem(tx, ty, out StorageKind found) && LooseHasDestination(found) &&
                         (ant.LooseKind == StorageKind.None || found == ant.LooseKind);
            if (valid && Mathf.Abs(tx - ant.X) <= 1 && Mathf.Abs(ty - ant.Y) <= 1 && TryPickStored(ant))
                return;
            if (valid && StepPath(ant) > 0)
                return;
            _looseClaims.Remove(ant.LooseItem);
            if (field != null && field.Get(ant.X, ant.Y) != FlowField.Unreachable && ReserveLooseItem(ant, field, ant.LooseKind) &&
                StepPath(ant) >= 0)
                return;
            ant.LooseItem = -1;
            ant.ClearSeek();
            ant.StoreUse = StoreUse.None;
            ant.State = AntState.Idle;
            Hold(ant);
        }

        /// <summary>Com reserva, só o item dela; sem reserva, nunca o item reservado por outra.</summary>
        bool MayTakeLoose(Ant ant, int index) =>
            ant.LooseItem >= 0 ? index == ant.LooseItem : !_looseClaims.Contains(index);

        /// <summary>Campo que a formiga que busca item solto segue: o do tipo pedido ou o de todos.</summary>
        FlowField LooseFieldOf(Ant ant) =>
            ant.LooseKind != StorageKind.None ? LooseKindField(ant.LooseKind) : _looseFieldIdle ? null : _looseField;

        static StorageKind KindOf(StoreUse use)
        {
            switch (use)
            {
                case StoreUse.Plant:
                case StoreUse.BedPlant:
                case StoreUse.LeafRoomPlant:
                    return StorageKind.Food;
                case StoreUse.Water: return StorageKind.Water;
                case StoreUse.SmelterOre: return StorageKind.Ore;
                case StoreUse.SmelterFuel: return StorageKind.Litter;
                default: return StorageKind.Blocks;
            }
        }

        void UpdateTaking(Ant ant)
        {
            FlowField field = TakesLooseBlock(ant) ? (_looseBlockFieldIdle ? null : _looseBlockField)
                : ant.StoreUse == StoreUse.RepairSand ? (_repairSandIdle ? null : _repairSandField)
                : ant.StoreUse == StoreUse.FortifyItem ? (_fortifyItemIdle ? null : _fortifyItemField)
                : ant.StoreUse == StoreUse.Furnace ? FurnaceItemField(ant.FarmItem)
                : ant.StoreUse == StoreUse.Anvil ? AnvilItemField(ant.FarmItem)
                : ant.StoreUse == StoreUse.Stove ? StoveItemField(ant.FarmItem)
                : ant.StoreUse == StoreUse.HospitalBed ? BedItemField(ant.FarmItem)
                : ant.StoreUse == StoreUse.NurseryCrib ? CribItemField(ant.FarmItem)
                : ant.StoreUse == StoreUse.SchoolDesk ? DeskItemField(ant.FarmItem)
                : ant.StoreUse == StoreUse.FarmStall ? StallItemField(ant.FarmItem)
                : ant.StoreUse == StoreUse.SoilRoom ? SoilItemField(ant.FarmItem)
                : IsFarmUse(ant.StoreUse) ? FarmTakeField(ant.StoreUse)
                : EquipKindOf(ant.StoreUse) != EquipKind.None ? EquipField(ant.StoreUse)
                : ant.StoreUse == StoreUse.Loose ? LooseFieldOf(ant)
                : _storeFieldIdle[(int)KindOf(ant.StoreUse)] ? null : _takeFields[(int)KindOf(ant.StoreUse)];
            if (ant.StoreUse == StoreUse.Loose && ant.LooseItem >= 0 && !ant.TakeLooseBlock)
            {
                UpdateLooseTaking(ant, field);
                return;
            }
            // Acabou de cavar a célula do monte de fora para a obra: leva o material.
            if (ant.PileDig >= 0 && FinishPileDig(ant))
                return;
            int d = field != null ? field.Get(ant.X, ant.Y) : FlowField.Unreachable;
            if (d != FlowField.Unreachable && d <= 1 && (TryPickStored(ant) || TryStartPileDig(ant)))
                return;
            if (d != FlowField.Unreachable && d > 0 && StepDownhill(ant, field))
                return;
            bool refilling = ant.StoreUse == StoreUse.Build && ant.CarriedCount > 0;
            ant.StoreUse = StoreUse.None;
            ant.TakeLooseBlock = false;
            // Completando a carga da obra e o bloco seguinte sumiu: segue para a obra com o que já tem.
            if (refilling)
            {
                ant.ReturningSoil = false;
                ant.State = AntState.Hauling;
                return;
            }
            // Sem caminho, ou o item foi levado por outra: espera o campo ser refeito.
            ant.State = AntState.Idle;
            Hold(ant);
        }

        /// <summary>Distância máxima (pelo campo de pegar) que a construtora anda no depósito para completar a carga.</summary>
        const int RefillReach = 4;

        /// <summary>Há item guardado do tipo a até <see cref="RefillReach"/> passos da formiga.</summary>
        bool StoredNear(Ant ant, StorageKind kind)
        {
            if (_storeFieldIdle[(int)kind])
                return false;
            int d = _takeFields[(int)kind].Get(ant.X, ant.Y);
            return d != FlowField.Unreachable && d <= RefillReach;
        }

        bool TryPickStored(Ant ant)
        {
            for (int k = -1; k < 8; k++)
            {
                int x = k < 0 ? ant.X : ant.X + AntNavigation.Dx[k];
                int y = k < 0 ? ant.Y : ant.Y + AntNavigation.Dy[k];
                byte item = _grid.GetStored(x, y);
                if (item == StoredItems.None)
                    continue;
                if (ant.StoreUse == StoreUse.FortifyItem)
                {
                    if (TryPickFortifyItem(ant, x, y, item))
                        return true;
                    continue;
                }
                if (ant.StoreUse == StoreUse.Furnace)
                {
                    if (TryPickFurnaceItem(ant, x, y, item))
                        return true;
                    continue;
                }
                if (ant.StoreUse == StoreUse.Anvil)
                {
                    if (TryPickAnvilItem(ant, x, y, item))
                        return true;
                    continue;
                }
                if (ant.StoreUse == StoreUse.Stove)
                {
                    if (TryPickStoveItem(ant, x, y, item))
                        return true;
                    continue;
                }
                if (ant.StoreUse == StoreUse.HospitalBed)
                {
                    if (TryPickBedItem(ant, x, y, item))
                        return true;
                    continue;
                }
                if (ant.StoreUse == StoreUse.NurseryCrib)
                {
                    if (TryPickCribItem(ant, x, y, item))
                        return true;
                    continue;
                }
                if (ant.StoreUse == StoreUse.SchoolDesk)
                {
                    if (TryPickDeskItem(ant, x, y, item))
                        return true;
                    continue;
                }
                if (ant.StoreUse == StoreUse.FarmStall)
                {
                    if (TryPickStallItem(ant, x, y, item))
                        return true;
                    continue;
                }

                if (ant.StoreUse == StoreUse.SoilRoom)
                {
                    if (TryPickSoilRoomItem(ant, x, y, item))
                        return true;
                    continue;
                }
                bool repair = ant.StoreUse == StoreUse.RepairSand;
                if (repair || IsFarmUse(ant.StoreUse))
                {
                    // Areia e água para o cocho, cogumelo para a marca, areia para o reparo: de qualquer lugar (depósito ou
                    // solto), fora dos cochos.
                    if (item != (repair ? StoredItems.Sand : ItemOf(ant.StoreUse)) || !TakesFarmItem(item, x, y))
                        continue;
                    byte farmShade = _grid.GetStoredShade(x, y);
                    _grid.SetStored(x, y, StoredItems.None);
                    Emit(SfxId.Dig, x, y);
                    if (x != ant.X)
                        ant.FacingX = x > ant.X ? 1 : -1;
                    ant.Cooldown = _settings.DropSeconds;
                    ant.StoreUse = StoreUse.None;
                    if (repair)
                        PickRepairSand(ant, farmShade, _grid.ToIndex(x, y));
                    else
                        PickFarmItem(ant, item, farmShade, _grid.ToIndex(x, y));
                    return true;
                }
                if (EquipKindOf(ant.StoreUse) != EquipKind.None)
                {
                    if (TryPickEquip(ant, x, y, item))
                        return true;
                    continue;
                }
                StorageKind kind = StoredItems.KindOf(item);
                bool looseBlock = TakesLooseBlock(ant);
                if (looseBlock ? kind != StorageKind.Blocks || IsRockItem(item) || !IsLooseItem(x, y, out _)
                    : ant.StoreUse == StoreUse.Loose ? !IsLooseItem(x, y, out _) || !LooseHasDestination(kind) ||
                                                       ant.LooseKind != StorageKind.None && kind != ant.LooseKind ||
                                                       !MayTakeLoose(ant, _grid.ToIndex(x, y))
                    : kind != KindOf(ant.StoreUse) || _grid.GetStorageRoom(x, y) != kind || IsRockItem(item))
                    continue;
                byte shade = _grid.GetStoredShade(x, y);
                _grid.SetStored(x, y, StoredItems.None);
                Emit(SfxId.Dig, x, y);
                if (x != ant.X)
                    ant.FacingX = x > ant.X ? 1 : -1;
                ant.Cooldown = _settings.DropSeconds;
                StoreUse use = ant.StoreUse;
                ant.StoreUse = StoreUse.None;
                if (kind == StorageKind.Water)
                {
                    ant.State = AntState.CarryingWater;
                    ant.WaterLoad = 1;
                    ant.ClearSeek();
                    if (ant.Role == AntRole.Carrier)
                        TakeMoreStored(ant, use, kind, item, x, y, looseBlock);
                    // Solto e com depósito de água com vaga: vai para o depósito; senão rega um canteiro.
                    if (use == StoreUse.Loose && TryStartStock(ant, StorageKind.Water))
                        return true;
                    PlanWaterDelivery(ant);
                    return true;
                }
                ant.PickUp(StoredItems.MaterialOf(item), shade, _grid.ToIndex(x, y));
                if (ant.Role == AntRole.Carrier || TakesFullLoad(use, kind) ||
                    use == StoreUse.SmelterOre && ant.Role == AntRole.Smelter && Effects.SmelterOreBonus > 0)
                    TakeMoreStored(ant, use, kind, item, x, y, looseBlock);
                switch (use)
                {
                    case StoreUse.Plant:
                    case StoreUse.BedPlant:
                        ant.FromStore = true;
                        ant.GardenSupply = use == StoreUse.BedPlant;
                        ant.State = AntState.Carrying;
                        break;
                    case StoreUse.LeafRoomPlant:
                        // A sala pode ter enchido no caminho: sem vaga, a planta segue o caminho de sempre (UpdateStoring).
                        ant.FromStore = true;
                        ant.GardenSupply = false;
                        if (!TryStartLeafRoom(ant))
                            ant.State = AntState.Carrying;
                        break;
                    case StoreUse.Soil:
                        ant.State = AntState.BringingSoil;
                        break;
                    case StoreUse.Build:
                        ant.ReturningSoil = false;
                        // Mão não cheia, a obra ainda pede e há bloco guardado perto: pega mais antes de ir, como ao escavar.
                        if (ant.CarriedCount < LoadCapacity(ant) && ExtraWanted(use, kind) > 0 &&
                            (looseBlock ? LooseBlockNear(ant) : StoredNear(ant, kind)))
                        {
                            ant.State = AntState.TakingStored;
                            ant.StoreUse = use;
                            break;
                        }
                        ant.State = AntState.Hauling;
                        break;
                    default:
                        StartDelivery(ant);
                        break;
                }
                return true;
            }
            return false;
        }

        /// <summary>
        /// A carregadora leva mais de cada item (pedido do desenvolvedor em 2026-10-21): depois do primeiro, recolhe os iguais
        /// da mesma pilha (<paramref name="firstX"/>, <paramref name="firstY"/>, REQ-072) e depois os de até
        /// <see cref="TakeMoreReach"/> células dela (encostada só no primeiro, os outros ficam a 2), até a carga do papel e só o
        /// que o destino ainda pede, para não voltar com sobra. Os mais perto vêm primeiro; cada item a mais custa o tempo de
        /// mais uma pegada.
        /// </summary>
        void TakeMoreStored(Ant ant, StoreUse use, StorageKind kind, byte item, int firstX, int firstY, bool looseBlock = false)
        {
            bool water = kind == StorageKind.Water;
            // UCG (Carga dupla, REQ-114): só a fundidora leva minério a mais à fundição, até a vaga que a sala ainda pede.
            int extra = use == StoreUse.SmelterOre
                ? (ant.Role == AntRole.Smelter ? Mathf.Min(Effects.SmelterOreBonus, SmelterOreRoomLeft) : 0)
                : water ? Mathf.Min(WaterCapacity(ant) - 1, ExtraWanted(use, kind))
                : Mathf.Min(LoadCapacity(ant) - ant.CarriedCount, ExtraWanted(use, kind));
            int taken = 0;
            for (int i = -1; i < TakeMoreOffsets.Length && extra > 0; i++)
            {
                int x = i < 0 ? firstX : ant.X + TakeMoreOffsets[i].x, y = i < 0 ? firstY : ant.Y + TakeMoreOffsets[i].y;
                if (!_grid.InBounds(x, y) || _grid.GetStored(x, y) != item)
                    continue;
                if (use == StoreUse.Loose || looseBlock ? !IsLooseItem(x, y, out _) : _grid.GetStorageRoom(x, y) != kind)
                    continue;
                // O item solto reservado por outra formiga fica para ela.
                if ((use == StoreUse.Loose || looseBlock) && i >= 0 && ant.LooseItem != _grid.ToIndex(x, y) &&
                    _looseClaims.Contains(_grid.ToIndex(x, y)))
                    continue;
                byte shade = _grid.GetStoredShade(x, y);
                while (extra > 0 && _grid.GetStored(x, y) == item)
                {
                    _grid.SetStored(x, y, StoredItems.None);
                    taken++;
                    if (water)
                        ant.WaterLoad++;
                    else
                        ant.PickUp(StoredItems.MaterialOf(item), shade, _grid.ToIndex(x, y));
                    ant.Cooldown += _settings.DropSeconds;
                    extra--;
                }
            }
            // Água para os canteiros: as a mais já contam como levadas, para as outras não buscarem a mesma rega.
            if (water && use == StoreUse.Water)
                _waterCarriers += ant.WaterLoad - 1;
            // Blocos para a obra: os a mais já cobrem pontos dela, para as outras construtoras não trazerem os mesmos.
            if (use == StoreUse.Build)
                _buildExtraLoad += taken;
        }

        /// <summary>
        /// Transporte de bloco em que toda formiga enche a mão até a carga de terra do papel (<see cref="LoadCapacity"/>, com as
        /// melhorias e a escavadora 1 acima de carregadora e operária), como ao escavar (pedido do desenvolvedor em
        /// 2026-10-26): a obra e o bloco solto levado ao depósito de construção. Planta e água seguem um item por viagem fora
        /// da carregadora.
        /// </summary>
        static bool TakesFullLoad(StoreUse use, StorageKind kind) =>
            use == StoreUse.Build || use == StoreUse.Loose && kind == StorageKind.Blocks;

        const int TakeMoreReach = 2;

        /// <summary>Células em volta da formiga até <see cref="TakeMoreReach"/>, das mais perto às mais longe (xadrez, depois reta).</summary>
        static readonly Vector2Int[] TakeMoreOffsets = BuildTakeMoreOffsets();

        static Vector2Int[] BuildTakeMoreOffsets()
        {
            var list = new System.Collections.Generic.List<Vector2Int>();
            for (int dy = -TakeMoreReach; dy <= TakeMoreReach; dy++)
            for (int dx = -TakeMoreReach; dx <= TakeMoreReach; dx++)
                if (dx != 0 || dy != 0)
                    list.Add(new Vector2Int(dx, dy));
            list.Sort((a, b) =>
            {
                int ca = Mathf.Max(Mathf.Abs(a.x), Mathf.Abs(a.y)), cb = Mathf.Max(Mathf.Abs(b.x), Mathf.Abs(b.y));
                return ca != cb ? ca.CompareTo(cb) : (Mathf.Abs(a.x) + Mathf.Abs(a.y)).CompareTo(Mathf.Abs(b.x) + Mathf.Abs(b.y));
            });
            return list.ToArray();
        }

        /// <summary>Quantos itens além do primeiro o destino de <paramref name="use"/> ainda aceita (o primeiro já foi contado).</summary>
        int ExtraWanted(StoreUse use, StorageKind kind)
        {
            switch (use)
            {
                case StoreUse.BedPlant: return _bedsAwaitingPlant - _gardenPlants;
                case StoreUse.LeafRoomPlant: return LeafRoomWanted;
                case StoreUse.Water: return _bedsAwaitingWater - _waterCarriers;
                case StoreUse.Plant: return _dewLeafSpots - (_plantsToBeds - _gardenPlants);
                case StoreUse.Build: return BuildWorkCount - _activeBuilders - _buildExtraLoad;
                case StoreUse.Loose: return kind == StorageKind.Food || kind == StorageKind.Water ? LooseRoom(kind) : int.MaxValue;
                default: return 0; // terra para canteiro e teto da sala de orvalho: um bloco por pedido
            }
        }

        // ---------------------------------------------------------------- pedidos

        /// <summary>
        /// Com depósito de alimentos: folha da sala Gotas de Orvalho esperando planta que ninguém traz. Os canteiros da sala
        /// de nutrientes não entram aqui: quem trabalha na sala busca a planta deles (<see cref="TryStartGardenSupply"/>).
        /// </summary>
        bool TryStartPlantFromDepot(Ant ant) =>
            FoodDepot && (AntRoles.Harvests(ant.TaskRole) || ant.TaskRole == AntRole.Gardener) &&
            SectionAllows(WorkSection.Harvest, ant) && _dewLeafSpots - (_plantsToBeds - _gardenPlants) > 0 &&
            _storeField.Get(ant.X, ant.Y) != FlowField.Unreachable && TryStartTake(ant, StoreUse.Plant);

        /// <summary>
        /// Abastecimento da sala de nutrientes pelos depósitos (pedido do desenvolvedor em 2026-10-21): quem trabalha na sala
        /// (<see cref="AntRoles.Gardens"/>: jardineira e comum) e a carregadora buscam no depósito de água a água dos canteiros com planta e,
        /// no de alimentos, a planta dos canteiros só com terra. Sem o depósito do tipo nada muda: a água vem do mapa
        /// (<see cref="TryStartWaterFetch"/>) e a planta, de quem corta.
        /// </summary>
        bool TryStartGardenSupply(Ant ant)
        {
            // A carregadora também entrega do estoque aos canteiros (pedido do desenvolvedor em 2026-10-21).
            if (!AntRoles.Gardens(ant.TaskRole) && ant.TaskRole != AntRole.Carrier || !SectionAllows(WorkSection.Garden, ant))
                return false;
            if (WaterDepot && _bedsAwaitingWater - _waterCarriers > 0 && _waterBedField.Get(ant.X, ant.Y) != FlowField.Unreachable &&
                TryStartTake(ant, StoreUse.Water))
                return true;
            // A planta vai ao ambiente menos cheio (pedido do desenvolvedor em 2026-10-26): com a sala de folhas mais vazia,
            // ela fica para quem abastece a sala (TryStartLeafRoomSupply).
            return FoodDepot && _bedsAwaitingPlant - _gardenPlants > 0 && !PlantGoesToLeafRoom &&
                   _bedPlantField.Get(ant.X, ant.Y) != FlowField.Unreachable && TryStartTake(ant, StoreUse.BedPlant);
        }

        /// <summary>Há canteiro esperando planta ou água que um depósito pode abastecer e que ninguém foi buscar.</summary>
        bool GardenSupplyOpen
        {
            get
            {
                const int food = (int)StorageKind.Food, water = (int)StorageKind.Water;
                return WaterDepot && _bedsAwaitingWater - _waterCarriers > 0 && _storeStock[water] - _storeOutgoing[water] > 0 ||
                       FoodDepot && _bedsAwaitingPlant - _gardenPlants > 0 && _storeStock[food] - _storeOutgoing[food] > 0;
            }
        }

        /// <summary>
        /// Enche o depósito de água com a água do mapa (laguinho, poças, sala Gotas de Orvalho): vai buscar um bloco se o
        /// depósito tem vaga sem ninguém a caminho.
        /// </summary>
        bool TryStartWaterStock(Ant ant)
        {
            const int k = (int)StorageKind.Water;
            // Seção do depósito de água, não do Jardim: o limite do Jardim não segura o depósito (ver SectionIndex).
            if (!WaterDepot || DepotRoutedOff(StorageKind.Water) || !AntRoles.CarriesWater(ant.TaskRole) ||
                !SectionAllows(WorkSection.WaterDepot, ant) ||
                _storeFree[k] - _storeIncoming[k] <= 0 || _waterField.Get(ant.X, ant.Y) == FlowField.Unreachable ||
                _putFields[k] == null || _putFields[k].Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            // Água do mapa toda reservada, ou outra formiga já não achou bloco livre neste passo (o campo da água é o mesmo):
            // nem tenta. Sem isso, com pouca água e depósito grande, centenas de formigas saíam e refaziam o caminho a cada
            // passo atrás de um bloco que não havia (relato de 2026-10-20: 605 formigas buscando 454 células de água).
            if (_grid.WaterCount - _waterClaims.Count <= 0 || _waterStockFailedAt == SimulationTime)
                return false;
            // A ordem nasce com as duas pontas travadas: a vaga do depósito e o bloco de água.
            int slot = FindFreeSlot(StorageKind.Water, ant.X, ant.Y, StoredItems.Water);
            if (slot < 0)
            {
                // Sem vaga livre (as do depósito já têm dona): a busca desce o campo e varre as vizinhas, e a das outras
                // formigas neste passo dá no mesmo (medido em 2026-10-21: ~560 µs por ociosa, ~850 ociosas por tick).
                _waterStockFailedAt = SimulationTime;
                return false;
            }
            ant.ClearSeek();
            if (!PlanWaterFetch(ant))
            {
                ant.ClearSeek();
                _waterStockFailedAt = SimulationTime;
                return false;
            }
            ant.State = AntState.FetchingWater;
            ant.StoreTarget = StorageKind.Water;
            _storeIncoming[k]++;
            ant.OrderSlot = slot;
            ClaimSlot(slot);
            UpdateFetchingWater(ant);
            return true;
        }

        // Tempo simulado do passo em que uma formiga não achou bloco de água livre para uma ordem de depósito.
        float _waterStockFailedAt = -1f;

        /// <summary>Depósito de construção com vaga livre que ninguém está indo encher.</summary>
        bool BlockRestockWanted
        {
            get
            {
                const int k = (int)StorageKind.Blocks;
                return BlockDepot && _storeFree[k] - _storeIncoming[k] > 0;
            }
        }

        /// <summary>
        /// Depósito de construção com vaga: a ociosa busca terra solta da pilha de fora (inclusive a despejada antes de o
        /// depósito existir) e a guarda no depósito, de onde os consumidores pegam.
        /// </summary>
        bool TryStartRestock(Ant ant)
        {
            if (!BlockRestockWanted || !Routing.IsEnabled(RouteTarget.BlockDepot) || !SectionAllows(WorkSection.BlockDepot, ant) || _builtSoilPileVersion < 0 ||
                !PileHasRoom || _soilPileField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ant.DewJob = false;
            ant.WasteDirtJob = false;
            ant.CribJob = false;
            ant.State = AntState.FetchingSoil;

            _pileFetchers++;
            ant.StoreTarget = StorageKind.Blocks;
            _storeIncoming[(int)StorageKind.Blocks]++;
            UpdateFetchingSoil(ant);
            return true;
        }

        /// <summary>
        /// Trabalho da carregadora que enche os depósitos: a fila dos Depósitos do painel (REQ-193; itens soltos do tipo e a
        /// fonte de fora de cada depósito, na prioridade do jogador), os itens soltos sem depósito na aba (forja, armazéns) e
        /// o abastecimento da fundição.
        /// </summary>
        bool TryStockWork(Ant ant) => TryDepotQueue(ant) || TryStartLoose(ant) || TryStartWorkshopSupply(ant);

        /// <summary>
        /// Trabalho da carregadora que esvazia os depósitos para quem consome: planta e água aos canteiros, folha da sala Gotas
        /// de Orvalho, a carga das estações da cozinha (areia, água e nutriente) e a areia e a água da área de terra fofa (pedido
        /// do desenvolvedor em 2026-12-07: com carga cheia, ver <see cref="TakeMoreStoveItems"/> e <see cref="TakeMoreSoilItems"/>)
        /// e, com depósito de construção, terra para canteiro novo, teto da sala de orvalho e obra.
        /// </summary>
        bool TryDeliverFromStock(Ant ant) =>
            TryStartGardenSupply(ant) || TryStartLeafRoomSupply(ant) || TryStartPlantFromDepot(ant) ||
            TryStartStoveWork(ant, load: true, build: false) || TryStartSoilRoomSupply(ant) ||
            BlockDepot && (TryStartSoilFetch(ant) || _hasSite && TryBuildWork(ant));

        /// <summary>
        /// Sobra de água na boca de quem abastecia uma estação ou a área de terra fofa (pedido do desenvolvedor em 2026-12-07):
        /// volta ao depósito de água, se há vaga e caminho; senão os blocos ficam no chão perto dela, como itens soltos.
        /// </summary>
        void ReturnWaterLoad(Ant ant, int left)
        {
            ant.FarmItem = StoredItems.None;
            ant.ClearSeek();
            ant.State = AntState.CarryingWater;
            ant.WaterLoad = Mathf.Max(1, left);
            if (TryStartStock(ant, StorageKind.Water))
                return;
            for (left = ant.WaterLoad; left > 0; left--)
                DropItemNear(ant.X, ant.Y, StoredItems.Water, 128);
            ant.WaterLoad = 0;
            ant.State = AntState.Idle;
            Hold(ant);
        }

        /// <summary>Formiga de transporte ociosa (comum, carregadora, lixeira) leva um item solto ao destino dele (depósito do tipo ou o de sempre).</summary>
        bool TryStartLoose(Ant ant) =>
            (ant.TaskRole == AntRole.Worker || ant.TaskRole == AntRole.Carrier || ant.TaskRole == AntRole.Midden) &&
            SectionAllows(WorkSection.PickItems, ant) &&
            TryStartTake(ant, StoreUse.Loose);

        /// <summary>
        /// Como <see cref="TryStartLoose"/>, só para um bloco de terra ou pedra solto (o que o dedo quebra): vai ao depósito de
        /// construção ou ao despejo. A comum faz isso antes de cavar outro bloco (pedido do desenvolvedor em 2026-12-03).
        /// </summary>
        bool TryStartLooseBlock(Ant ant) =>
            (ant.TaskRole == AntRole.Worker || ant.TaskRole == AntRole.Carrier || ant.TaskRole == AntRole.Midden) &&
            SectionAllows(WorkSection.PickItems, ant) &&
            TryStartTake(ant, StoreUse.Loose, looseBlock: true);
    }
}
