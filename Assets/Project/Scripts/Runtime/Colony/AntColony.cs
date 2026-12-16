using System;
using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Diagnostics;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Formigas, navegação e economia da colônia. Ciclo: ociosa → vai até um pixel marcado → cava →
    /// carrega até uma faixa de despejo na superfície → solta o pixel (vira material granular) → ociosa.
    /// Cada abertura dos túneis na superfície (a entrada e as que o jogador cavar) ganha uma faixa de despejo de cada lado.
    /// A formiga leva o pixel para a abertura mais perto e, nela, para o lado com menos terra, para o monte crescer
    /// equilibrado.
    /// Modo construir (marcas de construção): a formiga pega um pixel da terra despejada fora do formigueiro, leva até
    /// uma célula marcada e a preenche. Vai do ponto mais fundo para o mais perto da saída (o inverso de cavar), então
    /// nunca fecha a própria saída.
    /// Rainha (<see cref="Queen"/>): o dobro do tamanho no desenho; anda como uma operária. Ociosa, fica na sala da rainha
    /// pintada pelo jogador (a maior, se houver várias); sem sala, vaga pelo formigueiro. As formigas ociosas vagam por
    /// toda a região do formigueiro ligada a ela.
    /// Nutrientes: quem corta (<see cref="AntRoles.Harvests"/>: cortadeira, e comum/carregadora sem outra tarefa; o campo e o
    /// alvo "garden" têm esse nome por história, a jardineira não corta) escolhem a planta-alvo entre as marcadas pela
    /// ferramenta Coletar (a mais perto da entrada que já cresceu o mínimo e, no empate, a maior), cortam a parte marcada de cima para baixo e levam cada pixel para um slot livre
    /// da sala de nutrientes (sem slot livre, ninguém colhe); de lá, qualquer formiga leva cada nutriente à rainha, que o
    /// consome e soma em <see cref="Nutrients"/>, a moeda das formigas novas.
    /// </summary>
    public sealed partial class AntColony
    {
        readonly PixelGrid _grid;
        readonly ColonySettings _settings;
        readonly TerrainLayout _layout;
        readonly System.Random _rng;
        // Sorteio do bloco que vem vazio, separado de _rng para não mudar as outras sequências de uma seed.
        readonly System.Random _breakRng;
        readonly int _seed;
        readonly List<Ant> _ants = new List<Ant>();
        readonly List<int> _sources = new List<int>();
        // Memória de trabalho que os campos dividem na correção incremental (um por campo custaria dezenas de MB).
        readonly FlowField.Scratch _fieldScratch;
        readonly FlowField _digField;
        readonly List<DumpSide> _dumpSides = new List<DumpSide>();
        readonly List<FlowField> _fieldPool = new List<FlowField>();
        // Aberturas como (x mínimo, x máximo), inclusivos: todas as encontradas e as que receberam faixa.
        readonly List<Vector2Int> _allOpenings = new List<Vector2Int>();
        readonly List<Vector2Int> _scannedOpenings = new List<Vector2Int>();
        readonly List<Vector2Int> _openings = new List<Vector2Int>();
        readonly List<Vector2Int> _dumpStrips = new List<Vector2Int>();
        RectInt _sidesArea;
        int _openingsLimit;
        readonly FlowField _homeField;
        // Construção: distância até a saída (superfície), até a terra solta lá fora e até onde dá para encaixar um pixel.
        readonly FlowField _exitField;
        readonly FlowField _pileField;
        readonly FlowField _buildField;
        readonly List<int> _buildSources = new List<int>();
        readonly FlowField _siteField;
        readonly List<int> _siteSources = new List<int>();
        readonly List<int> _reserved = new List<int>();
        // Profundidade de cada marca de construção para a ordem da obra (ver OrderDepth) e lista de limpeza.
        readonly Dictionary<int, int> _buildDepth = new Dictionary<int, int>();
        readonly List<int> _buildDepthStale = new List<int>();
        // Varredura limitada usada pela validação de passagem (carimbo evita limpar o array a cada uso).
        readonly int[] _floodStamp;
        readonly int[] _floodQueue;
        readonly int[] _ringX = new int[8];
        readonly int[] _ringY = new int[8];
        readonly int[] _ringRoot = new int[8];
        int _floodCounter;
        bool _hasBuildWork;
        bool _hasSite;
        int _activeBuilders;
        /// <summary>Blocos na mão das construtoras além do primeiro de cada (pontos da obra já cobertos). Recontado a cada Tick.</summary>
        int _buildExtraLoad;
        int _buildFieldsVersion = -1;
        readonly WalkabilityMap _walkability;
        readonly int[] _candidates = new int[8];

        // Rainha: a sala dela é o maior grupo conectado de células pintadas e caminháveis. Cada grupo achado ganha um
        // rótulo novo (nunca reaproveitado), então rótulos velhos nas células não precisam ser limpos.
        readonly int[] _roomLabel;
        readonly List<int> _roomCells = new List<int>();
        // Sala da rainha da rodada anterior, para o render redesenhar só os blocos onde ela mudou.
        readonly List<int> _previousRoomCells = new List<int>();
        readonly FlowField _queenRoomField;
        // Região do formigueiro (só túnel, sem atravessar marcas de construção) ligada à rainha: onde as ociosas vagam.
        readonly FlowField _colonyField;
        // Criação: o ciclo de ovo/larva/pupa e o espaço que o limita (recontado quando o formigueiro muda).
        readonly BroodCycle _brood;
        readonly List<BroodRecord> _born = new List<BroodRecord>();
        int _usableCells;
        int _nurseryCells;
        readonly List<Vector2Int> _nurseryFloor = new List<Vector2Int>();
        readonly List<Vector2Int> _nurserySpots = new List<Vector2Int>();
        // Pontos do chão do berçário (PickNurserySpots): depois dos berços, só para a cria de saves antigos (ComposeNurserySpots).
        readonly List<Vector2Int> _nurseryFloorSpots = new List<Vector2Int>();
        readonly HashSet<Vector2Int> _nurseryTaken = new HashSet<Vector2Int>();
        // Transporte do ovo: campo até os pontos do berçário menos ocupados (refeito quando a cria muda de lugar ou nasce).
        readonly FlowField _nurseryField;
        bool _nurseryDirty = true;
        int _nurseryMinLoad;
        int _labelCounter;
        int _queenLabel;
        int _homeAnchor = int.MinValue;

        // Nutrientes: campo até os canteiros que esperam planta (ver AntColony.Cultivation) e campo até os nutrientes prontos.
        readonly FlowField _storeField;
        readonly FlowField _nutrientField;

        // Quem corta: campo até a linha de cima da planta-alvo e a planta-alvo.
        // O alvo é escolhido sozinho (ver PickGardenTarget) e mantido até não restar o que cortar.
        readonly FlowField _gardenField;
        // Rocha marcada, alcançável só pela escavadora com E2 (a terra tem o próprio campo, _digField).
        readonly FlowField _rockField;
        bool _builtRockOpen;
        VegetationSimulation _vegetation;
        int _harvesters;
        // Escavadoras vivas: a rocha só entra nos campos quando alguma pode quebrá-la (E2).
        int _diggers;
        // Pixels de planta (em pé ou soltos) que alguma formiga está cortando/pegando: travados para as outras irem a outro.
        readonly HashSet<int> _claimed = new HashSet<int>();
        long _claimHash;
        long _builtClaimHash;
        int _gardenTarget = -1;
        int _gardenRow, _gardenMinX, _gardenMaxX;
        bool _gardenDirty;
        float _gardenRepickTimer;
        /// <summary>Intervalo (s) entre tentativas de escolher uma planta quando não há alvo.</summary>
        const float GardenRepickSeconds = 1f;
        bool _nutrientsReachQueen;
        int _plantsInFlight;
        // Pedaços de planta soltos (folha caída etc.) que alguma formiga já reservou ou está pegando: ocupam a vaga da planta
        // antes de chegar à mão, para a vaga de um pedaço não chamar todas as ociosas (relato de 2026-10-19).
        int _debrisClaims;
        // Formigas que atendem o pedido de planta sem tê-la na mão: indo cortar, esperando no pé ou cortando (Ant.Errand).
        int _cutters;
        int _fetchers;
        int _builtNutrientVersion = -1;
        (bool, bool, bool) _builtHarvestOpen;

        int _builtStructureVersion = -1;
        int _builtMarkVersion = -1;
        float _fieldTimer;

        public IReadOnlyList<Ant> Ants => _ants;

        /// <summary>Há formiga (ou a rainha) na célula. Varre a lista: para consultas raras, como a folha que volta a cobrir o chão.</summary>
        public bool IsAntAt(int x, int y)
        {
            if (Queen != null && Queen.X == x && Queen.Y == y)
                return true;
            for (int i = 0; i < _ants.Count; i++)
                if (_ants[i].X == x && _ants[i].Y == y)
                    return true;
            return false;
        }

        /// <summary>
        /// Quem roda vários passos num mesmo frame liga isto em todos menos no último: a rodada de campos de navegação (cara, e
        /// em tempo simulado) acontece no máximo uma vez por frame em vez de uma a cada 0,1 s simulado. Em x8, ou com o frame
        /// lento, isso evita que o custo dos campos cresça com o número de passos. A primeira rodada nunca é adiada.
        /// </summary>
        public bool DeferFieldRefresh { get; set; }

        /// <summary>Rodadas de campos já feitas (para testes e diagnóstico).</summary>
        public int FieldRounds { get; private set; }

        /// <summary>Tempo por etapa da simulação e da renderização, mostrado no painel de estatísticas (F11).</summary>
        public SimProfiler Profiler { get; } = new SimProfiler();

        /// <summary>Passos de formiga lentos (painel F11); <see cref="_stepMark"/> marca onde da decisão da ociosa o passo estava.</summary>
        public SlowStepLog SlowSteps { get; } = new SlowStepLog();
        int _stepMark;

        /// <summary>A rainha. Não entra em <see cref="Ants"/>: não cava, não carrega e não se afoga.</summary>
        public Ant Queen { get; }

        /// <summary>Células da sala em que a rainha fica (a maior sala pintada; 0 = nenhuma sala utilizável).</summary>
        public int QueenRoomSize => _roomCells.Count;

        /// <summary>A rainha já está dentro da sala dela.</summary>
        public bool QueenInRoom => _queenLabel != 0 && _roomLabel[_grid.ToIndex(Queen.X, Queen.Y)] == _queenLabel;

        /// <summary>
        /// A rainha saiu do formigueiro (está acima da superfície): as crias ficam paradas no tempo até ela voltar, mas
        /// seguem existindo e recebendo cuidado (pedido do desenvolvedor em 2026-10-26).
        /// </summary>
        public bool QueenAway => IsOutdoor(Queen.X, Queen.Y);

        /// <summary>Há caminho da rainha até a sala dela (fora dela e sem caminho, ela espera onde está).</summary>
        public bool QueenCanReachRoom => _queenRoomField.Get(Queen.X, Queen.Y) != FlowField.Unreachable;

        /// <summary>A célula faz parte da sala em que a rainha fica (recalculada com os campos de navegação).</summary>
        public bool IsQueenArea(int x, int y) =>
            _queenLabel != 0 && _grid.InBounds(x, y) && _roomLabel[_grid.ToIndex(x, y)] == _queenLabel;
        /// <summary>Terra despejada, guardada como estatística (desde os nutrientes, não é mais a moeda).</summary>
        public int StoredPixels { get; private set; }
        public int TotalDelivered { get; private set; }

        /// <summary>Nutrientes consumidos pela rainha e ainda não gastos: a moeda das formigas novas.</summary>
        public int Nutrients { get; private set; }

        /// <summary>Compras de evolução feitas desde que a colônia foi criada (não vai para o save; o auto-save usa como marco).</summary>
        public int Purchases { get; private set; }

        /// <summary>Nutrientes que a rainha consumiu desde o começo do mapa.</summary>
        public int TotalNutrients { get; private set; }

        /// <summary>Pixels de planta colhidos e plantados nos canteiros da sala de nutrientes desde o começo do mapa.</summary>
        public int HarvestedPixels { get; private set; }

        /// <summary>Segundos que um canteiro regado leva para brotar em nutrientes (ver <see cref="ColonySettings"/>).</summary>
        public float NutrientCureSeconds => _settings.NutrientCureSeconds * ProductionTimeScale;

        /// <summary>
        /// Dificuldade da colônia (REQ-185), dada pelo jogo ao criar a colônia; Normal não muda nenhum valor. O Aprendiz liga
        /// o modo sem restrições da árvore (<see cref="QueenTree.Unrestricted"/>) e já começa com todas as evoluções compradas
        /// (<see cref="GrantSandboxUpgrades"/>).
        /// </summary>
        public Menu.GameDifficulty Difficulty
        {
            get => _difficulty;
            set
            {
                _difficulty = value;
                Tree.Unrestricted = Menu.GameDifficultyScales.Unrestricted(value);
                GrantSandboxUpgrades();
            }
        }

        Menu.GameDifficulty _difficulty;

        /// <summary>
        /// Modo sem restrições (Aprendiz, pedido do desenvolvedor em 2026-12-11): forno, bigorna, fogão e cama já nascem
        /// construídos, e ao sair da sala não devolvem material de obra que ninguém levou.
        /// </summary>
        bool PrebuiltWorkshops => Tree.Unrestricted;

        /// <summary>
        /// Modo sem restrições (Aprendiz, pedido do desenvolvedor em 2026-12-11): todo nó com sistema já vem comprado, sem
        /// gastar nutrientes (o saldo segue o do Normal). Nós da rainha e câmaras comprados; galerias com teto no teto e as
        /// sem teto no nível 1 (subir mais custa nutrientes). Só acrescenta: nível já maior fica. Roda ao ligar o modo e
        /// depois de carregar o save (<see cref="RestoreGalleries"/>), para saves do Aprendiz anteriores à regra.
        /// </summary>
        void GrantSandboxUpgrades()
        {
            if (!Tree.Unrestricted)
                return;
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                if (!UpgradeBoard.HasSystem(def))
                    continue;
                if (def.QueenNode.HasValue)
                {
                    Tree.Grant(def.QueenNode.Value);
                    continue;
                }
                if (def.Initial)
                    continue;
                int target = def.Kind == UpgradeKind.Gallery && def.Capped ? def.Cap : 1;
                if (Galleries.Level(def.Id) < target)
                    Galleries.Set(def.Id, target);
            }
            Effects.Recompute(Galleries);
            Tree.FarmAvailable = Effects.FarmUnlocked;
            _grid.SetCapacityFactor(Effects.StorageCapacityFactor);
        }

        /// <summary>Escala dos tempos de produção (nutrientes, pulgões e crias) pela <see cref="Difficulty"/>.</summary>
        float ProductionTimeScale => Menu.GameDifficultyScales.ProductionTime(Difficulty);

        /// <summary>Tempo do forno, da bigorna, do fogão e da gota de orvalho: 1, ou instantâneo no Aprendiz.</summary>
        float WorkshopTimeScale => Menu.GameDifficultyScales.WorkshopTime(Difficulty);

        /// <summary>Aprendiz: a produção não espera formiga cuidando (<see cref="Menu.GameDifficultyScales.InstantProduction"/>).</summary>
        bool InstantProduction => Menu.GameDifficultyScales.InstantProduction(Difficulty);

        /// <summary>Passo que conclui qualquer tempo de produção de uma vez (inverso de <see cref="Menu.GameDifficultyScales.InstantTime"/>).</summary>
        const float InstantStep = 1f / Menu.GameDifficultyScales.InstantTime;

        /// <summary>Multiplicador do que cada conversão rende pela <see cref="Difficulty"/> (2 no Fácil, 1 nas outras).</summary>
        int YieldScale => Menu.GameDifficultyScales.ConversionYield(Difficulty);

        /// <summary>Há canteiro esperando mais um pixel de planta (contando os que já estão sendo colhidos ou levados).</summary>
        public bool CanHarvest => PlantSupplyDemand - _plantsInFlight - PlantsWaiting > 0;

        /// <summary>
        /// Os cortadores pararam porque nenhum canteiro espera planta e voltaram ao formigueiro. Só voltam a cortar quando
        /// mais da metade dos canteiros espera planta (histerese, para não alternar a cada canteiro que brota); com depósito
        /// de alimentos, com qualquer vaga (<see cref="UpdateHarvestPause"/>).
        /// </summary>
        public bool HarvestPaused => _harvestPaused;
        bool _harvestPaused;

        /// <summary>
        /// Vaga para mais um pixel de planta solto no chão (ele mesmo já está contado em <c>PlantDebrisCount</c>), descontados
        /// os que outras formigas já reservaram ou estão pegando (<see cref="_debrisClaims"/>).
        /// </summary>
        bool CanStoreDebris => DebrisRoom > 0;

        /// <summary>Pixels de planta soltos ao alcance das formigas, recontados a cada rodada de campos (<see cref="CountReachableDebris"/>).</summary>
        int _reachableDebris;

        /// <summary>Vaga da planta menos o que está na mão e o que já foi reservado no chão; negativa = reservou-se demais.</summary>
        int DebrisRoom => PlantSupplyDemand - _plantsInFlight - _debrisClaims;

        public TerrainLayout Layout => _layout;

        /// <summary>Faixas de despejo ativas (x mínimo e máximo, inclusivos). Mudam quando uma abertura surge ou fecha.</summary>
        public IReadOnlyList<Vector2Int> DumpStrips => _dumpStrips;

        /// <summary>Aberturas na superfície que recebem despejo (0 = nenhuma achada; valem a faixa configurada e o espelho).</summary>
        public int OpeningCount => _openings.Count;

        /// <summary>Tempo simulado acumulado (s). Referência para <see cref="Ant.MoveStart"/>.</summary>
        public float SimulationTime { get; private set; }

        /// <summary>Limite de formigas da colônia (<see cref="ColonySettings.MaxAnts"/>).</summary>
        public int MaxAnts => _settings.MaxAnts;

        /// <summary>O ciclo de criação: ovos, larvas e pupas reservados e o relógio da postura.</summary>
        public BroodCycle Brood => _brood;

        /// <summary>
        /// Vagas de adulta: área escavada e acessível do formigueiro dividida por <see cref="ColonySettings.CellsPerAdultSlot"/>
        /// (menos com VEF), vezes as vagas a mais por célula (VCC), limitada por <see cref="ColonySettings.MaxAnts"/>.
        /// </summary>
        /// <summary>Células escavadas e alcançáveis do formigueiro (a base das vagas de adulta), da última rodada de campos.</summary>
        public int UsableCells => _usableCells;

        public int AdultCapacity => Mathf.Min(_settings.MaxAnts,
            (int)(_usableCells * Effects.AdultCapacityFactor / Mathf.Max(1f, _settings.CellsPerAdultSlot * Effects.AdultSlotCellsFactor)));

        /// <summary>
        /// Vagas de cria: o menor entre a conta da área (<see cref="NurseryAreaSlots"/>) e as vagas dos berços prontos
        /// (<see cref="Crib.Capacity"/> por berço; REQ-196, o berço é obrigatório).
        /// </summary>
        public int NurserySlots => Mathf.Min(NurseryAreaSlots, _cribSpots);

        /// <summary>Vagas de cria pela área: células vazias e alcançáveis do berçário dividido por <see cref="ColonySettings.CellsPerNurserySlot"/>.</summary>
        public int NurseryAreaSlots =>
            (int)(_nurseryCells / Mathf.Max(1f, _settings.CellsPerNurserySlot * Effects.NurseryCellsFactor) * Effects.NurseryCapacityFactor);

        /// <summary>Largura (células) que cada cria ocupa no chão do berçário: a do sprite (18 px a 6 px por célula).</summary>
        public const int NurserySpotSpacing = 3;

        /// <summary>Altura (células) que cada cria ocupa no berçário: a do sprite (12 px a 6 px por célula).</summary>
        public const int NurserySpotHeight = 2;

        /// <summary>
        /// Células (chão do berçário alcançável) onde a cria é desenhada; <see cref="BroodRecord.Slot"/> indexa esta lista.
        /// Vazia sem berçário. Refeita quando o formigueiro muda.
        /// </summary>
        public IReadOnlyList<Vector2Int> NurserySpots => _nurserySpots;

        /// <summary>
        /// Reserva de nutrientes que a rainha preserva antes de pôr o próximo ovo: a menor entre a da cena e o custo desse ovo
        /// (REQ-077; a mesma conta de <see cref="BroodCycle"/>).
        /// </summary>
        public int MinNutrientReserve => Math.Min(_settings.MinNutrientReserve, CostOf(NextAntRole ?? AntRole.Worker));

        /// <summary>Por que a rainha está (ou não) pondo ovos agora.</summary>
        public BreedingState Breeding => _brood.State;

        /// <summary>A árvore da rainha: classes liberadas e melhorias compradas (ver <see cref="TryBuy"/>).</summary>
        public QueenTree Tree { get; } = new QueenTree();

        /// <summary>Níveis das galerias e câmaras do catálogo de melhorias (documento 39) que já têm sistema; vão no save.</summary>
        public UpgradeLevels Galleries { get; } = new UpgradeLevels();
        /// <summary>Números derivados dos níveis que os sistemas da colônia consultam (neutros sem compras).</summary>
        public UpgradeEffects Effects { get; } = new UpgradeEffects();
        readonly UpgradeBoard _gate = new UpgradeBoard();

        /// <summary>Limite de área do pincel por ambiente (KI-043): células e salas não conectadas. Só o pincel do jogador consulta.</summary>
        public PaintBudget PaintBudget { get; }

        public AntColony(PixelGrid grid, ColonySettings settings, TerrainLayout layout, int seed, int initialAnts = -1)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            PaintBudget = new PaintBudget(_grid, _settings, Effects);
            _layout = layout;
            _rng = new System.Random(seed);
            _breakRng = new System.Random(seed ^ 0x5EED);
            _seed = seed;
            _fieldScratch = new FlowField.Scratch(grid.Width, grid.Height);
            _digField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _homeField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _exitField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _pileField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _buildField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _siteField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _floodStamp = new int[grid.Width * grid.Height];
            _floodQueue = new int[grid.Width * grid.Height];
            _walkability = new WalkabilityMap(grid);
            _chunkSeen = new int[grid.ChunkColumns * grid.ChunkRows];
            Array.Fill(_chunkSeen, -1);
            _roomLabel = new int[grid.Width * grid.Height];
            _queenRoomField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _colonyField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _brood = new BroodCycle(settings, _rng);
            grid.UnfinishedRoomPenalty = settings.UnfinishedRoomRate < 1f; // REQ-110: depósito incompleto sem o bônus da árvore
            _nextRoleProvider = NextRole;
            _costProvider = CostOf;
            _nurserySlotRate = NurserySlotRate;
            _nurseryField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _storeField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _nutrientField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _gardenField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _rockField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _curingField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _bedSpotField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _waterBedField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _bedPlantField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _waterField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            _soilPileField = new FlowField(grid.Width, grid.Height, _fieldScratch);
            // Sem sorteio aqui: a rainha não muda a sequência aleatória das formigas.
            Queen = new Ant { X = layout.Nest.x, Y = layout.Nest.y, FacingX = 1 };
            PushOutOfSolid(Queen);
            SnapVisual(Queen);
            // Bocas que já existem ao nascer (poço do gerador, mapa desenhado, túnel de um save): as ligadas ao ninho.
            NoteConnectedOpenings();
            // As faixas já existem desde o começo (os campos delas vêm no primeiro Tick).
            UpdateDumpSides();

            // As iniciais são todas comuns: as classes só existem depois de compradas na árvore da rainha.
            // initialAnts < 0 usa o valor das configurações; o começo do tutorial passa o dele (ColonySettings.TutorialAnts).
            int startAnts = initialAnts >= 0 ? initialAnts : settings.InitialAnts;
            for (int i = 0; i < startAnts; i++)
                Spawn(AntRole.Worker);
        }

        /// <summary>Nova formiga do papel dado, nascida onde a rainha está.</summary>
        public Ant Spawn(AntRole role)
        {
            var ant = new Ant { X = Queen.X, Y = Queen.Y, FacingX = _rng.Next(2) == 0 ? -1 : 1, Role = role };
            PushOutOfSolid(ant);
            SnapVisual(ant);
            _ants.Add(ant);
            _roleCensus[(int)role]++;
            return ant;
        }

        /// <summary>Nova formiga do papel dado, nascida na célula (<paramref name="x"/>, <paramref name="y"/>) em vez de junto da rainha. Usada pela vitrine do menu principal.</summary>
        public Ant SpawnAt(AntRole role, int x, int y)
        {
            Ant ant = Spawn(role);
            ant.X = x;
            ant.Y = y;
            PushOutOfSolid(ant);
            SnapVisual(ant);
            return ant;
        }

        /// <summary>
        /// Papel da próxima formiga: o escolhido no modo específico; no automático, a especialista que mais falta para a
        /// necessidade do formigueiro (<see cref="AutomaticNeed"/>), com empate pela ordem de <see cref="AntRoles.All"/>; sem
        /// falta, a comum (pedido do desenvolvedor em 2026-12-03).
        /// </summary>
        AntRole NextRole()
        {
            // Só os papéis liberados na árvore; um alvo ainda bloqueado (save antigo, escolha anterior) cai no automático.
            if (QueenMode == QueenMode.Specific && Tree.IsRoleUnlocked(QueenTarget))
                return QueenTarget;
            AntRole best = AntRole.Worker;
            int bestDeficit = 0;
            foreach (AntRole role in AntRoles.All)
            {
                if (role == AntRole.Worker || !Tree.IsRoleUnlocked(role))
                    continue;
                // As crias já reservadas contam como adultas do papel delas, senão o automático repetiria o mesmo papel. A aluna
                // da Escola já conta como a classe nova (REQ-112).
                int deficit = AutomaticNeed(role) - PlannedCountOf(role) - _brood.CountOf(role);
                if (deficit > bestDeficit)
                {
                    best = role;
                    bestDeficit = deficit;
                }
            }
            return best;
        }

        /// <summary>
        /// Quantas formigas do papel o modo automático da rainha cria, pelo espaço que o formigueiro tem (pedido do
        /// desenvolvedor em 2026-12-03): cuidadoras para cobrir as vagas do berçário, jardineiras para a sala de nutrientes,
        /// uma fazendeira por pulgão e uma lixeira quando há área de resíduos. Carregadora, cortadeira, escavadora, soldado e
        /// cuspideira não têm necessidade automática: só nascem no modo específico. O resto é comum.
        /// </summary>
        public int AutomaticNeed(AntRole role)
        {
            switch (role)
            {
                case AntRole.Nurse:
                    return CeilDiv(NurserySlots, CareCapacity(AntRole.Nurse));
                case AntRole.Gardener:
                    return CeilDiv(_grid.NutrientRoomCount, Tree.GardenBlocks(AntRole.Gardener) * Mathf.Max(1, _settings.CellsPerGardenBlock));
                case AntRole.Farmer:
                    return _aphids.Count;
                case AntRole.Midden:
                    return _grid.WasteRoomCount > 0 ? 1 : 0;
                // REQ-114 (documento 51): uma fundidora com a fundição pintada (ela constrói os fornos) e mais uma a cada 3
                // fornos prontos; uma ferreira com a forja (ela constrói as bigornas) e uma por bigorna pronta.
                case AntRole.Smelter:
                    return HasDepot(StorageKind.Smelter) || BuiltFurnaces > 0 ? Mathf.Max(1, CeilDiv(BuiltFurnaces, 3)) : 0;
                case AntRole.Smith:
                    return HasDepot(StorageKind.Forge) || BuiltAnvils > 0 ? Mathf.Max(1, BuiltAnvils) : 0;
                // REQ-117: uma cozinheira com a cozinha pintada (ela constrói as estações) e uma por estação pronta.
                case AntRole.Cook:
                    return HasDepot(StorageKind.Kitchen) || BuiltStoves > 0 ? Mathf.Max(1, BuiltStoves) : 0;
                // REQ-143: uma médica com o hospital pintado e mais uma a cada 3 camas (suposição do agente).
                case AntRole.Medic:
                    return HasDepot(StorageKind.Hospital) ? Mathf.Max(1, CeilDiv(_beds.Count, 3)) : 0;
                default:
                    return 0;
            }
        }

        static int CeilDiv(int amount, int perAnt) => amount <= 0 ? 0 : (amount + Mathf.Max(1, perAnt) - 1) / Mathf.Max(1, perAnt);

        /// <summary>
        /// Por que o nó da árvore da rainha não pode ser comprado agora, sem olhar o saldo (<see cref="BuyBlock.None"/> = pode).
        /// Junta as regras da árvore (<see cref="QueenTree.Check"/>: já comprado, sistema, primeiro ataque, fazenda, pré-requisitos
        /// da rainha) às do formigueiro (documento 46, "Compra"): nível aberto, condição e requisitos do catálogo, inclusive os de
        /// outro domínio (Q2 exige B0). Um nó comprado num save antigo sem esses requisitos continua comprado.
        /// </summary>
        public BuyBlock CheckBuy(QueenNode node)
        {
            BuyBlock block = Tree.Check(node);
            if (block != BuyBlock.None)
                return block;
            // Documento 49: a tabela não tem os nós da rainha; fora dela, o nó não se compra.
            UpgradeDef def = UpgradeCatalog.Of(node);
            return def == null ? BuyBlock.NotAvailableYet : GateBlock(def);
        }

        /// <summary>Regra única do catálogo para qualquer nó: condição do mundo, nível do formigueiro aberto e requisitos.</summary>
        BuyBlock GateBlock(UpgradeDef def)
        {
            _gate.Refresh(Tree, RaidsSurvived, _ants.Count, Galleries);
            if (def.Condition == UpgradeCondition.FirstRaid && RaidsSurvived < 1 && !Tree.Unrestricted)
                return BuyBlock.NeedsFirstRaid;
            if (!_gate.TierOpen(def.Tier))
                return BuyBlock.NeedsDepth;
            return _gate.Unlockable(def) ? BuyBlock.None : BuyBlock.MissingRequirement;
        }

        /// <summary>
        /// Compra um nó da árvore da rainha com os nutrientes: sem saldo, sem pré-requisito, com o nível fechado, já comprado
        /// ou ainda sem sistema no jogo, nada é debitado nem aplicado (o motivo vai no retorno; regras em <see cref="CheckBuy"/>).
        /// </summary>
        public BuyBlock TryBuy(QueenNode node)
        {
            BuyBlock block = CheckBuy(node);
            if (block != BuyBlock.None)
                return block;
            int cost = UpgradeCatalog.Of(node).Cost; // CheckBuy já recusou o nó fora da tabela
            if (Nutrients < cost)
                return BuyBlock.InsufficientNutrients;
            Tree.Grant(node);
            Nutrients -= cost;
            Purchases++;
            EmitSpent(cost);
            Emit(SfxId.Buy);
            return BuyBlock.None;
        }

        /// <summary>
        /// Compra uma câmara ou níveis de uma galeria com sistema (<paramref name="count"/> níveis; 0 = quantos o saldo pagar;
        /// câmara = 1). Confere sistema, teto, nível do formigueiro, condição e requisitos do catálogo e o saldo; sem nenhum nível
        /// pago nada é debitado. Os nós da árvore da rainha vão por <see cref="TryBuy"/>, com a mesma regra do catálogo.
        /// </summary>
        public BuyBlock TryBuyUpgrade(UpgradeDef def, int count, out int bought)
        {
            bought = 0;
            if (def.QueenNode.HasValue || !UpgradeBoard.HasSystem(def))
                return BuyBlock.NotAvailableYet;
            bool gallery = def.Kind == UpgradeKind.Gallery;
            int level = Galleries.Level(def.Id);
            if (gallery ? def.Capped && level >= def.Cap : level > 0 || def.Initial)
                return BuyBlock.Owned;
            BuyBlock block = GateBlock(def);
            if (block != BuyBlock.None)
                return block;
            long cost;
            if (gallery)
                cost = count == 0
                    ? UpgradeCatalog.MaxAffordable(def, level, Nutrients, out bought)
                    : UpgradeCatalog.CostOfLevels(def, level, count, out bought);
            else
            {
                cost = def.Cost;
                bought = 1;
            }
            if (bought == 0 || cost > Nutrients)
            {
                bought = 0;
                return BuyBlock.InsufficientNutrients;
            }
            Galleries.Set(def.Id, level + bought);
            Effects.Recompute(Galleries);
            Tree.FarmAvailable = Effects.FarmUnlocked;
            _grid.SetCapacityFactor(Effects.StorageCapacityFactor);
            Nutrients -= (int)cost;
            Purchases++;
            EmitSpent((int)cost);
            Emit(SfxId.Buy);
            return BuyBlock.None;
        }

        /// <summary>Substitui os níveis das galerias e câmaras (carregar save) e reaplica os efeitos.</summary>
        public void RestoreGalleries(string[] ids, int[] levels)
        {
            Galleries.Restore(ids, levels);
            Effects.Recompute(Galleries);
            Tree.FarmAvailable = Effects.FarmUnlocked;
            _grid.SetCapacityFactor(Effects.StorageCapacityFactor);
            GrantSandboxUpgrades();
        }

        /// <summary>
        /// Custo (nutrientes) de criar uma formiga do papel dado (REQ-077, documento 47): o ovo da comum custa
        /// <see cref="ColonySettings.EggBaseCost"/> e encarece <see cref="ColonySettings.EggCostGrowth"/> por adulta acima das
        /// iniciais; as outras classes seguem a proporção do alimento por cria do design (÷ 18). Q+2, N3 e o ovo mais barato
        /// da classe (VO, VF...) baixam o total.
        /// </summary>
        public int CostOf(AntRole role)
        {
            int extra = Mathf.Max(0, _ants.Count - _settings.EggCostFreeAdults);
            float worker = _settings.EggBaseCost * Mathf.Pow(_settings.EggCostGrowth, extra);
            float ratio = AntRoles.FoodCost(role) / (float)AntRoles.FoodCost(AntRole.Worker);
            return Mathf.Max(1, Mathf.RoundToInt(worker * ratio * Effects.BroodCostFactor * Effects.EggCostFactor(role)));
        }

        // Censo por papel (PerformanceGuide B2): refeito no preparo de cada passo e ajustado quando uma formiga nasce, sai ou
        // se forma na escola, para a decisão das formigas não varrer a colônia inteira (O(N²) por passo).
        readonly int[] _roleCensus = new int[256];

        /// <summary>Formigas vivas do papel pelo censo do passo (só para a simulação; a interface usa <see cref="CountOf"/>).</summary>
        int RoleCensus(AntRole role) => _roleCensus[(int)role];

        void RecountCensus()
        {
            System.Array.Clear(_roleCensus, 0, _roleCensus.Length);
            _buriedCount = 0;
            foreach (Ant ant in _ants)
            {
                _roleCensus[(int)ant.Role]++;
                if (ant.Buried)
                    _buriedCount++;
            }
        }

        /// <summary>Quantas formigas vivas têm o papel dado.</summary>
        public int CountOf(AntRole role)
        {
            int count = 0;
            foreach (Ant a in _ants)
                count += a.Role == role ? 1 : 0;
            return count;
        }

        /// <summary>Como a rainha escolhe o papel das próximas formigas (política da rainha).</summary>
        public QueenMode QueenMode { get; private set; }

        /// <summary>Papel criado no modo <see cref="QueenMode.Specific"/>.</summary>
        public AntRole QueenTarget { get; private set; }

        /// <summary>Papel que a próxima formiga terá, ou <c>null</c> com a rainha pausada.</summary>
        public AntRole? NextAntRole => QueenMode == QueenMode.Paused ? (AntRole?)null : NextRole();

        /// <summary>Define a política da rainha. Não muda as formigas que já existem.</summary>
        public void SetQueenPolicy(QueenMode mode, AntRole target)
        {
            QueenMode = mode;
            QueenTarget = target;
        }
        /// <summary>Liga a vegetação de onde as jardineiras escolhem as plantas. Sem ela, ninguém colhe.</summary>
        public void AttachVegetation(VegetationSimulation vegetation)
        {
            _vegetation = vegetation;
            _gardenTarget = -1;
            _gardenDirty = true;
        }

        /// <summary>Planta (coluna da raiz) que as jardineiras estão colhendo; -1 = nenhuma.</summary>
        public int GardenTarget => _gardenTarget;

        /// <summary>
        /// Avança o ciclo de criação: debita o alimento de um ovo novo, desenvolve as crias e faz nascer as adultas prontas
        /// (no ponto do berçário onde estava a pupa). Pausada, a rainha não põe ovos novos, mas as crias existentes seguem.
        /// </summary>
        Func<AntRole> _nextRoleProvider;
        Func<AntRole, int> _costProvider;
        Func<int, float> _nurserySlotRate;

        /// <summary>Ritmo da cria no ponto do berçário (REQ-110): o da sala onde o ponto está.</summary>
        float NurserySlotRate(int slot) =>
            slot >= 0 && slot < _nurserySpots.Count ? RoomRate(_nurserySpots[slot].x, _nurserySpots[slot].y) : 1f;

        BroodContext BuildBroodContext()
        {
            AntRole role = NextAntRole ?? AntRole.Worker;
            float production = ProductionTimeScale;
            _brood.LayIntervalFactor = Tree.LayIntervalFactor * Effects.LayTime * production;
            _brood.LarvaTimeFactor = Effects.LarvaTime * production;
            _brood.PupaTimeFactor = Effects.PupaTime * production;
            _brood.EggTimeFactor = production;
            _brood.EggsPerLay = Tree.EggsPerLay;
            _brood.LarvaFeedings = Mathf.Max(1, _settings.LarvaFeedings - Effects.LarvaFeedingsCut);
            _brood.ExtraEggChance = Effects.ExtraEggChance;
            return new BroodContext
            {
                // Morta (à espera do sacrifício), a rainha não põe ovos: vale como a postura pausada.
                Mode = QueenDown ? QueenMode.Paused : QueenMode, Role = role, Cost = CostOf(role), Nutrients = Nutrients, Adults = _ants.Count,
                AdultCapacity = AdultCapacity, NurserySlots = NurserySlots, QueenX = Queen.X, QueenY = Queen.Y,
                // A cria que já está no berçário cresce com o berçário de pé, mesmo sem berço (saves de antes do REQ-196).
                NurseryOpen = NurseryAreaSlots > 0,
                QueenOutsideRoom = !QueenInRoom && !Effects.QueenLaysAnywhere,
                Frozen = QueenAway,
                RoleProvider = _nextRoleProvider, CostProvider = _costProvider,
                CareCapacity = _nursery.CapacityInside, Boosts = _boosts, Instant = InstantProduction,
                LayRate = LayRate, SlotRate = _nurserySlotRate,
            };
        }

        /// <summary>A célula está sobre a rainha (que ocupa o dobro do tamanho de uma formiga).</summary>
        public bool IsQueenAt(int x, int y) => Mathf.Abs(x - Queen.X) <= 1 && Mathf.Abs(y - Queen.Y) <= 1;

        /// <summary>
        /// Clique na rainha: põe um ovo já, sem esperar o intervalo e ignorando a reserva mínima de nutrientes. Ainda exige
        /// berçário com vaga, capacidade adulta e nutrientes para o custo da cria.
        /// </summary>
        public bool ForceLay()
        {
            if (GameOver || QueenDown)
                return false;
            BroodContext context = BuildBroodContext();
            int spent = _brood.ForceLay(context);
            Nutrients -= spent;
            EmitSpent(spent);
            if (spent > 0)
                Emit(SfxId.EggLaid, Queen.X, Queen.Y);
            return spent > 0;
        }

        void TickBrood(float deltaTime)
        {
            BroodContext context = BuildBroodContext();
            _born.Clear();
            int spent = _brood.Tick(deltaTime, context, _born);
            Nutrients -= spent;
            EmitSpent(spent);
            if (spent > 0)
                Emit(SfxId.EggLaid, Queen.X, Queen.Y);
            foreach (BroodRecord born in _born)
            {
                // A adulta sai da pupa, no ponto do berçário onde ela estava (a que uma cuidadora muda de ponto ainda guarda
                // o ponto de origem); sem ponto válido, junto da rainha.
                Ant newborn = born.Slot >= 0 && born.Slot < _nurserySpots.Count
                    ? SpawnAt(born.Role, _nurserySpots[born.Slot].x, _nurserySpots[born.Slot].y)
                    : Spawn(born.Role);
                Emit(SfxId.AntBorn, newborn.X, newborn.Y);
                EmitFx(FxId.Hatch, newborn.X, newborn.Y);
            }
            // Quem nasce libera o ponto do berçário que ocupava.
            _nurseryDirty |= _born.Count > 0;
        }

        /// <summary>Restaura a cria e o relógio da postura de um save. Ovos no chão ou no caminho voltam já no berçário.</summary>
        public void RestoreBrood(IEnumerable<BroodRecord> brood, float layTimer)
        {
            _brood.Restore(brood, layTimer);
            _nurseryDirty = true;
        }

        /// <summary>Recalcula o espaço útil (vagas de adulta) e o do berçário a partir da região alcançável do formigueiro.</summary>
        void RecountUsableSpace()
        {
            _usableCells = _colonyField.ReachedCount;
            _nurseryCells = 0;
            _nurseryFloor.Clear();
            _nurseryFloorSpots.Clear();
            if (_grid.NurseryRoomCount == 0)
            {
                ComposeNurserySpots();
                return;
            }
            RectInt area = _grid.Active;
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if (_grid.GetChunkNurseryRoomCount(cx, cy) == 0)
                    continue;
                int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift);
                int x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift);
                int y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    if (!_grid.IsNurseryRoom(x, y) || _colonyField.Get(x, y) == FlowField.Unreachable)
                        continue;
                    _nurseryCells++;
                    _nurseryFloor.Add(new Vector2Int(x, y));
                }
            }
            PickNurserySpots();
            ComposeNurserySpots();
        }

        /// <summary>
        /// Espalha os pontos onde a cria é desenhada por todo o berçário alcançável (chão, paredes e fundo, como as
        /// formigas andam), do mais baixo para o mais alto: cada ponto reserva a largura (<see cref="NurserySpotSpacing"/>)
        /// e a altura (<see cref="NurserySpotHeight"/>) do sprite, então as crias não se sobrepõem. Só vira ponto a célula
        /// em que o sprite inteiro cabe no vazio (<see cref="FitsBrood"/>).
        /// </summary>
        void PickNurserySpots()
        {
            _nurseryFloor.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            _nurseryTaken.Clear();
            foreach (Vector2Int cell in _nurseryFloor)
            {
                if (_nurseryTaken.Contains(cell) || !FitsBrood(cell))
                    continue;
                _nurseryFloorSpots.Add(cell);
                for (int dy = -(NurserySpotHeight - 1); dy < NurserySpotHeight; dy++)
                for (int dx = -(NurserySpotSpacing - 1); dx < NurserySpotSpacing; dx++)
                    _nurseryTaken.Add(new Vector2Int(cell.x + dx, cell.y + dy));
            }
        }

        /// <summary>
        /// O sprite da cria (<see cref="NurserySpotSpacing"/> de largura centrado na célula, <see cref="NurserySpotHeight"/>
        /// de altura a partir dela) só pega células vazias. A pintura do berçário aceita parede, e um pixel vazio solto
        /// na parede (buraco de um pixel no chão, quina do teto) é alcançável pela diagonal: sem isto ele virava ponto, a
        /// cria aparecia dentro da parede e as formigas entravam nela para buscá-la (relato de 2026-10-19).
        /// </summary>
        bool FitsBrood(Vector2Int cell)
        {
            int half = NurserySpotSpacing / 2;
            for (int dy = 0; dy < NurserySpotHeight; dy++)
            for (int dx = -half; dx <= half; dx++)
            {
                if (_grid.IsSolid(cell.x + dx, cell.y + dy))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Substitui formigas e economia pelas de um save. A grade já precisa estar restaurada. As formigas voltam sem
        /// faixa de despejo escolhida (quem carrega escolhe de novo no próximo passo) e sem animação em andamento.
        /// </summary>
        public void RestoreState(int storedPixels, int totalDelivered, float simulationTime, IEnumerable<Ant> ants)
        {
            _builtNutrientVersion = -1;
            // A grade foi trocada de uma vez: nenhum campo vale mais.
            _builtMarkVersion = -1;
            _dirtyUnderground = _dirtySurface = _dirtyStructure = _dirtyNearMarks = true;
            foreach (DumpSide side in _dumpSides)
                side.InFlight = 0;
            _ants.Clear();
            SimulationTime = simulationTime;
            Rates.Reset(simulationTime);
            StoredPixels = storedPixels;
            TotalDelivered = totalDelivered;
            foreach (Ant ant in ants)
            {
                // O transporte do ovo não vai para o save (o ovo volta já no berçário): a formiga volta a ficar ociosa.
                if (ant.State == AntState.FetchingEgg || ant.State == AntState.CarryingEgg ||
                    ant.State == AntState.Tending || ant.State == AntState.MovingBrood ||
                    ant.State == AntState.Gardening || ant.State == AntState.MovingNutrient ||
                    ant.State == AntState.Fighting || ant.State == AntState.Dismembering || ant.State == AntState.CarryingWaste ||
                    ant.State == AntState.TendingDew || ant.State == AntState.TakingStored || ant.State == AntState.Rescuing ||
                    ant.State == AntState.CarryingCorpse || ant.State == AntState.FeedingBrood || ant.State == AntState.TendingLeaves ||
                    ant.State == AntState.TendingCorpse || ant.State == AntState.Studying || ant.State == AntState.Teaching || ant.State == AntState.Forging ||
                    ant.State == AntState.Cooking || ant.State == AntState.CarryingAntCorpse || ant.State == AntState.Treating ||
                    ant.State == AntState.CuttingPrey || ant.State == AntState.CarryingPreyPiece)
                    ant.State = AntState.Idle;
                // A areia do reparo e o material da fortificação seguem como carga comum (depósito ou despejo).
                if (ant.State == AntState.Repairing || ant.State == AntState.Fortifying)
                    ant.State = AntState.Carrying;
                // O item do forno segue como carga comum; a água na boca e a ida à barra se perdem (a formiga volta ociosa).
                if (ant.State == AntState.TendingFurnace || ant.State == AntState.TendingAnvil || ant.State == AntState.TendingStove ||
                    ant.State == AntState.TendingBed || ant.State == AntState.TendingCrib || ant.State == AntState.TendingDesk ||
                    ant.State == AntState.TendingStall)
                    ant.State = ant.CarriedCount > 0 ? AntState.Carrying : AntState.Idle;
                // Fazendeira (REQ-158): o item do cocho (FarmItem) e a dona do pulgão não vão para o save. Restaurada no meio
                // da tarefa, ela ia "levando nada" a um cocho e ficava parada ao lado dele para sempre; a areia na mão segue
                // como carga comum e a ordenha recomeça do zero.
                if (ant.State == AntState.FeedingAphid || ant.State == AntState.TendingAphid)
                {
                    ant.State = ant.CarriedCount > 0 ? AntState.Carrying : AntState.Idle;
                    ant.FarmItem = 0;
                    ant.EggId = 0;
                    ant.Interacting = false;
                }
                ant.HoldsFood = false;
                ant.DumpSide = -1;
                ant.GuardGroup = -1;
                SnapVisual(ant);
                ant.MoveStart = simulationTime;
                _ants.Add(ant);
            }
            RecountCensus();
            _gardenTarget = -1;
            _gardenDirty = true;
            // O ataque em curso não vai para o save; os resíduos voltam a se decompor do começo.
            _termites.Clear();
            _corpseCells.Clear();
            _spits.Clear();
            RaidState = RaidState.Calm;
            _raidDirty = true;
            RescanWaste();
        }

        /// <summary>Restaura a economia de nutrientes de um save (depois de <see cref="RestoreState"/>).</summary>
        public void RestoreNutrients(int nutrients, int totalNutrients, int harvestedPixels)
        {
            Nutrients = nutrients;
            TotalNutrients = totalNutrients;
            HarvestedPixels = harvestedPixels;
        }

        /// <summary>Soma nutrientes ao saldo da rainha sem contar no total consumido (cheat F3 e testes).</summary>
        public void AddNutrients(int amount)
        {
            if (amount > 0)
                Nutrients += amount;
        }

        /// <summary>
        /// Entrega <paramref name="amount"/> nutrientes direto à rainha, como se uma formiga os trouxesse: soma no saldo e no
        /// total consumido e mostra o "+N" (<see cref="QueenNutrientsCredited"/>). Usado pelo tutorial (primeiro nutriente).
        /// </summary>
        public void GiveQueenNutrients(int amount)
        {
            if (amount <= 0)
                return;
            Nutrients += amount;
            TotalNutrients += amount;
            QueenNutrientsCredited?.Invoke(amount, new Vector2Int(Queen.X, Queen.Y));
        }

        /// <summary>Põe a rainha onde o save a deixou (depois de <see cref="RestoreState"/>).</summary>
        public void RestoreQueen(int x, int y, int facingX)
        {
            Queen.X = x;
            Queen.Y = y;
            Queen.FacingX = facingX >= 0 ? 1 : -1;
            Queen.Cooldown = 0f;
            Queen.State = AntState.Idle;
            PushOutOfSolid(Queen);
            SnapVisual(Queen);
            Queen.MoveStart = SimulationTime;
        }

        public void Tick(float deltaTime)
        {
            if (GameOver)
                return;
            long stageStart = SimProfiler.Now();
            SimulationTime += deltaTime;
            _seekTick++;
            _activeBuilders = 0;
            _buildExtraLoad = 0;
            _plantsInFlight = 0;
            _debrisClaims = 0;
            _cutters = 0;
            _soilCarriers = 0;
            _dewCarriers = 0;
            _pileFetchers = 0;
            _waterCarriers = 0;
            _fetchers = 0;
            _nutrientStockers = 0;
            _nutrientStockLoad = 0;
            _harvesters = 0;
            _diggers = 0;
            _dismemberers = 0;
            _preyTakers = 0;
            _corpseCarriers = 0;
            ResetWasteCounts();
            ResetStorageCounts();
            ResetFarmCounts();
            ResetRepairCounts();
            ResetFortifyCounts();
            ResetFurnaceCounts();
            ResetAnvilCounts();
            ResetStoveCounts();
            ResetBedCounts();
            ResetCribCounts();
            ResetDeskCounts();
            ResetStallCounts();
            ClearSectionCounts();
            ResetCare();
            _claimed.Clear();
            _seekOwner.Clear();
            _assistHelpers.Clear();
            _claimHash = 0;
            _waterClaims.Clear();
            _waterClaimHash = 0;
            _slotClaims.Clear();
            _slotClaimHash = 0;
            _looseClaims.Clear();
            _dewSoilClaims.Clear();
            _dewClaimHash = 0;
            _reserved.Clear();
            RecountCensus();
            foreach (Ant ant in _ants)
            {
                CountWork(ant);
                CountSection(ant);
            }
            // A rainha trabalhando (ou sozinha no berçário) reserva e pede como as formigas; fora das seções, não conta nelas.
            if (QueenWorks)
                CountWork(Queen);
            // Os canteiros só brotam com formiga trabalhando na sala; o ritmo da especialista vale só para o que ela toca.
            ApplyGardenBoosts(deltaTime);
            AdvanceBeds(deltaTime);
            UpdateHarvestPause();
            UpdateSectionWanted();
            // Relógio dos ataques, voo e pouso: antes dos campos, que precisam saber quantos cupins estão no chão.
            TickRaids(deltaTime);
            TickStickInsectClock(deltaTime);
            TickStickInsect(deltaTime);
            TickStickCorpse();
            TickCaterpillarClock(deltaTime);
            TickCaterpillar(deltaTime);
            TickEarthworms(deltaTime);
            Profiler.Add(ProfileStage.TickPrep, stageStart);
            RefreshFields(deltaTime);
            stageStart = SimProfiler.Now();
            // Os cupins não andam enquanto a rainha e as formigas agem: o índice deles vale até UpdateTermites.
            IndexTermites();
            UpdateQueen(deltaTime);
            Profiler.Add(ProfileStage.Queen, stageStart);
            stageStart = SimProfiler.Now();
            TickBrood(deltaTime);
            AdvanceSchool(deltaTime);
            Profiler.Add(ProfileStage.Brood, stageStart);
            stageStart = SimProfiler.Now();
            CallIdleAnts();
            for (int i = 0; i < _ants.Count; i++)
                UpdateAnt(_ants[i], deltaTime);
            _termiteIndex.Invalidate();
            Profiler.Add(ProfileStage.Ants, stageStart);
            stageStart = SimProfiler.Now();
            // Cupins depois das formigas: mordem quem ficou ao alcance, destroem e saem; as formigas mortas em combate saem aqui
            // (formigas só morrem em combate: KI-025, 2026-10-20).
            UpdateTermites(deltaTime);
            // Depois das mortes do combate: tira quem chegou ao corpo da rainha, repõe quem morreu no caminho e a traz de volta.
            TickQueenRevival();
            if (GameOver)
                return;
            TickAntCorpses(deltaTime);
            TickPreyPieces(deltaTime);
            HealAnts(deltaTime);
            TickWaste(deltaTime);
            TickDew(deltaTime);
            TickFarm(deltaTime);
            TickWorkshops(deltaTime);
            Profiler.Add(ProfileStage.Termites, stageStart);
            SampleRates();
        }

        /// <summary>Reservas, pedidos e contagens do passo de uma formiga (ou da rainha trabalhando), antes de todas agirem.</summary>
        void CountWork(Ant ant)
        {
            if (ant.State == AntState.Digging && ant.AssistOf != null)
            {
                _assistHelpers.TryGetValue(ant.AssistOf, out int helpers);
                _assistHelpers[ant.AssistOf] = helpers + 1;
            }
            if (ant.State == AntState.Digging)
            {
                ClaimTarget(ant);
                if (IsLeafPickAt(ant.DigX, ant.DigY))
                    _debrisClaims++;
            }
            // A reserva vale só para quem ainda está ociosa indo pegar o pixel; se mudou de estado, ela se desfaz.
            if (ant.SeekTarget >= 0)
            {
                if (ant.State == AntState.Idle)
                {
                    ReserveSeek(ant);
                    if (!ant.SeekRock)
                        CountAssistOnTheWay(ant);
                    if (!ant.SeekRock && IsDebrisAt(ant.SeekTarget))
                        _debrisClaims++;
                }
                else if (ant.State == AntState.FetchingWater || ant.State == AntState.CarryingWater)
                    ClaimWater(ant.SeekTarget);
                else if (ant.State == AntState.BringingSoil && ant.DewJob)
                    ClaimDewSoil(ant.SeekTarget);
                else
                    ant.ClearSeek();
            }
            if (AntRoles.Harvests(ant.Role))
                _harvesters++;
            // O pedido aceito só vale enquanto ela está ociosa indo atendê-lo; ao pegar o bloco, outro estado a conta.
            if (ant.State != AntState.Idle)
                ant.Errand = AntErrand.None;
            else if (ant.Errand == AntErrand.Cut)
                _cutters++;
            else if (ant.Errand == AntErrand.Build)
                _activeBuilders++;
            if (ant.State == AntState.Digging && CellMaterials.IsPlant(_grid.Get(ant.DigX, ant.DigY)))
                _cutters++;
            // Quem tira terra da pilha para fortificar conta na fortificação (CountFortify), não na obra.
            if (ant.State == AntState.Gathering && ant.StoreUse != StoreUse.FortifyItem || ant.State == AntState.Hauling ||
                ant.State == AntState.Placing)
            {
                _activeBuilders++;
                _buildExtraLoad += Mathf.Max(0, ant.CarriedCount - 1);
            }
            if (ant.State == AntState.Placing)
                _reserved.Add(_grid.ToIndex(ant.DigX, ant.DigY));
            // Com depósito de alimentos, a planta que saiu dele vai aos canteiros; a de fora, ao depósito.
            // A folha de corpo a caminho da área de restos ou de folhas em água não atende canteiro nenhum: não conta.
            if (IsHarvesting(ant) && !(ant.State == AntState.CarryingWaste && ant.WasteTarget != LeafNutrientMode))
            {
                if (ant.FromStore && FoodDepot)
                {
                    _plantsToBeds += ant.CarriedCount;
                    if (ant.GardenSupply)
                        _gardenPlants += ant.CarriedCount;
                }
                else
                    _plantsInFlight += ant.CarriedCount;
            }
            CountStorage(ant);
            CountSlotOrder(ant);
            CountFarm(ant);
            CountRepair(ant);
            CountFortify(ant);
            CountFurnace(ant);
            CountAnvil(ant);
            CountStove(ant);
            CountBed(ant);
            CountCrib(ant);
            CountDesk(ant);
            CountStall(ant);
            // Quem pode ir à rocha: a escavadora e, desde a linha de ferramentas, a operária comum com ferramenta.
            if (ant.Role == AntRole.Digger || ant.Role == AntRole.Worker && ant.Tool != CellMaterial.Empty)
                _diggers++;
            CountCare(ant);
            CountCultivation(ant);
            CountNutrientStock(ant);
            if (ant.State == AntState.Fetching && ant.StoreTarget != StorageKind.Nutrients)
                _fetchers++;
            else if (ant.State == AntState.Dismembering && !ant.BedTransfer)
                _dismemberers++;
            else if (ant.State == AntState.CuttingPrey)
                _preyTakers++;
            else if (ant.State == AntState.CarryingCorpse)
                _corpseCarriers++;
            CountWasteCarrier(ant);
            CountWasteDirtFetcher(ant);
            CountPileFetcher(ant);
        }

        /// <summary>Tira a formiga da colônia liberando o que ela reservava (faixa de despejo, ovo ou cria na boca).</summary>
        void RemoveAnt(int index)
        {
            Ant ant = _ants[index];
            DropEquipment(ant);
            SetBuried(ant, false);
            _roleCensus[(int)ant.Role]--;
            ReleaseRescue(ant);
            ReleaseDumpSide(ant);
            if (ant.State == AntState.FetchingEgg || ant.State == AntState.CarryingEgg || ant.State == AntState.MovingBrood)
                _brood.ReleaseEgg(ant.EggId, ant.X, ant.Y); // o ovo volta ao chão (ou a cria ao ponto de onde saiu)
            ReturnFood(ant);
            DropCorpse(ant); // o corpo inteiro na boca fica no chão
            DropAntCorpse(ant); // o corpo de formiga também
            DropPreyPiece(ant); // e o pedaço de presa
            ant.WorkCall = 0; // não é chamada pelo trabalho (CallIdleAnts) depois de sair
            _ants.RemoveAt(index);
        }

        /// <summary>
        /// Sem canteiro esperando planta, a colheita pausa; ela só reabre quando mais da metade dos canteiros espera planta
        /// (descontando os pixels já cortados ou a caminho). Com depósito de alimentos, reabre com qualquer vaga: a
        /// metade do depósito inteiro segurava as cortadeiras com a planta marcada e 17 vagas livres de 150 (relato do
        /// desenvolvedor em 2026-10-26). A planta só é colhida marcada, então quem decide cortar é o jogador.
        /// </summary>
        void UpdateHarvestPause()
        {
            if (!_harvestPaused)
                _harvestPaused = !CanHarvest;
            // As folhas dos berços em obra reabrem sozinhas: a metade dos canteiros não as deixaria passar.
            else if (StockOpen(StorageKind.Food) || _cribLeafDemand > 0 ? CanHarvest : (PlantSupplyDemand - _plantsInFlight - PlantsWaiting) * 2 > HarvestCapacity)

                _harvestPaused = false;
        }

        // ---------------------------------------------------------------- navegação

        void RefreshFields(float deltaTime)
        {
            _fieldTimer -= deltaTime;
            _waterFieldAge += deltaTime;
            ScanStructure();
            bool marksChanged = _grid.MarkVersion != _builtMarkVersion;
            // A rainha a caminho da sala muda a origem dos campos de casa (dentro da sala, a origem é a sala toda).
            bool queenMoved = HomeAnchor() != _homeAnchor;
            // A água que escorre só conta quando algum canteiro espera por ela (o campo da água é refeito).
            bool nutrientsChanged = _grid.NutrientVersion != _builtNutrientVersion || WaterFieldStale ||
                                    _grid.StoreVersion != _builtStoreVersion || _slotClaimHash != _builtSlotClaimHash ||
                                    // As vagas da área de resíduos saem na última etapa, depois do campo da pilha: quando a
                                    // área passa a pedir terra (ou deixa), outra rodada monta (ou para) o campo da pilha.
                                    WastePileWanted != _builtWastePileWanted;
            // Encheu (ou abriu vaga): as plantas marcadas saem (ou voltam) do campo de escavação.
            bool harvestChanged = (CanHarvest, CanStoreDebris, _harvestPaused) != _builtHarvestOpen || RockOpen != _builtRockOpen;
            // Alguém travou ou largou um pixel de planta: os campos precisam deixar de apontar para o travado.
            bool claimsChanged = _claimHash != _builtClaimHash;
            _gardenDirty |= GardenNeedsRefresh(deltaTime) || claimsChanged;

            bool firstBuild = _builtStructureVersion < 0;
            // Só a obra olha qualquer mudança de estrutura (a terra solta de fora é a origem do campo da pilha).
            // A marca que esperava formigas saírem de um bolsão é olhada de novo a cada BuildAntRetrySeconds.
            if (_buildWaitsForAnts)
                _buildAntRetry -= deltaTime;
            bool buildStructure = (_dirtyStructure || _buildWaitsForAnts && _buildAntRetry <= 0f) &&
                                  (_grid.BuildMarkedCount > 0 || _liningSlots.Count > 0);
            // Reboco posto ou desfeito (troca de sólido por sólido, que não muda a estrutura): slots e salas prontas mudam.
            bool liningChanged = _grid.LiningVersion != _liningGridVersion;
            if (!_dirtyUnderground && !_dirtySurface && !_dirtyNearMarks && !buildStructure && !marksChanged && !queenMoved
                && !nutrientsChanged && !harvestChanged && !_gardenDirty && !_nurseryDirty && !_raidDirty && !_dewDirty
                && !DewClaimsChanged && !_farmDirty && !liningChanged && !RepairStale && !FortifyStale && !FurnaceStale && !AnvilStale && !StoveStale && !BedStale && !CribStale && !DeskStale && !StallStale && !RoutingStale)
                return;
            // O intervalo limita o custo dos BFS.
            if (_fieldTimer > 0f && !firstBuild)
                return;
            // Vários passos no mesmo frame (velocidade alta ou frame lento): a rodada espera o último, para custar uma por frame.
            if (DeferFieldRefresh && !firstBuild)
                return;

            _fieldTimer = _settings.FieldRebuildInterval;
            Profiler.Count(ProfileCounter.FieldRebuilds);
            FieldRounds++;
            _pendingUnderground = _dirtyUnderground;
            _pendingMarks = marksChanged;
            _pendingQueenMoved = queenMoved;
            CountCauses(_dirtySurface, buildStructure, marksChanged, queenMoved, nutrientsChanged, harvestChanged, claimsChanged);
            // O que foi tratado nesta rodada sai da fila; o que mudar durante as etapas (ou pedir novo cálculo, como
            // TryStartPlace) dispara outra rodada.
            _dirtyUnderground = false;
            _dirtyNearMarks = false;
            _dirtyStructure = false;
            _dirtySurface = false;
            _builtStructureVersion = _grid.StructureVersion;
            _builtMarkVersion = _grid.MarkVersion;
            _builtNutrientVersion = _grid.NutrientVersion;
            _builtClaimHash = _claimHash;
            RunFieldStages();
        }

        void CountCauses(bool surface, bool build, bool marks, bool queen, bool nutrients, bool harvest, bool claims)
        {
            if (_dirtyUnderground) Profiler.Count(ProfileCounter.CauseUnderground);
            if (surface) Profiler.Count(ProfileCounter.CauseSurface);
            if (_dirtyNearMarks) Profiler.Count(ProfileCounter.CauseNearMarks);
            if (build) Profiler.Count(ProfileCounter.CauseBuild);
            if (marks) Profiler.Count(ProfileCounter.CauseMarks);
            if (queen) Profiler.Count(ProfileCounter.CauseQueen);
            if (nutrients) Profiler.Count(ProfileCounter.CauseNutrients);
            if (harvest) Profiler.Count(ProfileCounter.CauseHarvest);
            if (claims) Profiler.Count(ProfileCounter.CauseClaims);
            if (_gardenDirty) Profiler.Count(ProfileCounter.CauseGarden);
            if (_nurseryDirty) Profiler.Count(ProfileCounter.CauseNursery);
            if (_raidDirty) Profiler.Count(ProfileCounter.CauseRaid);
        }

        /// <summary>
        /// Quando a estrutura da grade muda, atualiza a caminhabilidade (só os blocos tocados) e anota o que mudou de fato:
        /// túnel, céu e blocos com marca de escavação por perto. As rodadas de campos usam essas anotações em vez de
        /// refazer tudo a cada grão que cai.
        /// </summary>
        void ScanStructure()
        {
            if (_grid.StructureVersion == _scannedStructureVersion)
                return;
            _scannedStructureVersion = _grid.StructureVersion;
            _dirtyStructure = true;
            _walkability.Refresh();
            _walkability.TakeChanges(out bool underground, out bool surface);
            _dirtyUnderground |= underground;
            _dirtySurface |= surface;
            for (int cy = 0; cy < _grid.ChunkRows; cy++)
            for (int cx = 0; cx < _grid.ChunkColumns; cx++)
            {
                int c = cy * _grid.ChunkColumns + cx;
                int version = _grid.GetChunkVersion(cx, cy);
                if (_chunkSeen[c] == version)
                    continue;
                _chunkSeen[c] = version;
                _dirtyNearMarks |= _grid.MarkedCount > 0 && HasMarksAround(cx, cy);
            }
        }

        // Etapas de uma rodada de campos, medidas à parte (painel F11). Rodam todas no mesmo passo: espalhá-las por vários
        // passos deixa campos velhos em uso e quebra testes de ordem de obra e de equilíbrio do despejo.
        const int FieldStageCount = 10;
        // O que mudou desde a última rodada (acumulado entre elas) e o que a rodada em curso trata.
        bool _dirtyUnderground = true, _dirtySurface = true, _dirtyStructure = true, _dirtyNearMarks = true;
        int _scannedStructureVersion = -1;
        readonly int[] _chunkSeen;
        bool _pendingUnderground, _pendingMarks, _pendingQueenMoved;

        void RunFieldStages()
        {
            long fieldsStart = SimProfiler.Now();
            for (int stage = 0; stage < FieldStageCount; stage++)
            {
                long stageStart = SimProfiler.Now();
                Profiler.Add(RunFieldStage(stage), stageStart);
            }
            // Marcas que ninguém alcança (REQ-178): lê o campo de casa já refeito; os túneis mudaram se houve mudança registrada.
            RefreshUnreachableMarks(_walkability.ChangedCells.Count > 0 || _walkability.ChangesOverflowed);
            // Todos os campos já refletem o estado atual: a lista de mudanças recomeça.
            _walkability.ClearChangedCells();
            Profiler.Add(ProfileStage.Fields, fieldsStart);
        }

        // Todas as etapas rodam em toda rodada: cada campo corrige só o que mudou desde a anterior (FlowField.Update), e para isso
        // precisa ver todas as mudanças de caminhabilidade registradas. Só o que não é campo (inundação da sala da rainha, região
        // do formigueiro) espera o túnel, as marcas ou a rainha mudarem.
        ProfileStage RunFieldStage(int stage)
        {
            switch (stage)
            {
                case 0:
                    _walkability.Refresh();
                    return ProfileStage.FieldWalkability;
                case 1:
                    if (_pendingUnderground || _pendingMarks)
                        UpdateQueenRoom();
                    UpdateField(_queenRoomField, _roomCells);
                    return ProfileStage.FieldQueenRoom;
                case 2:
                    BuildDumpField();
                    return ProfileStage.FieldDump;
                case 3:
                    BuildHomeField();
                    return ProfileStage.FieldHome;
                case 4:
                    // Depois do campo de casa: ele refaz os pontos do berçário (RecountUsableSpace).
                    BuildNurseryField();
                    BuildSchoolField();
                    return ProfileStage.FieldNursery;
                case 5:
                    // Depósitos antes do cultivo: os campos dos canteiros e da água olham as vagas e os itens guardados.
                    long partStart = SimProfiler.Now();
                    BuildStorageFields();
                    Profiler.Add(ProfileStage.FieldStorage, partStart);
                    // Fazenda depois dos depósitos: o que a fazenda segura (cochos, areia sem depósito) já sai dos itens soltos.
                    partStart = SimProfiler.Now();
                    BuildFarmFields();
                    Profiler.Add(ProfileStage.FieldFarm, partStart);
                    partStart = SimProfiler.Now();
                    // Reparo depois da fazenda: a areia que ela segura nos cochos já está fora.
                    BuildRepairFields();
                    // Fortificação depois do reparo: mesma etapa dos depósitos (terra, pedra e barra guardadas ou soltas).
                    BuildFortifyFields();
                    // Fornos da fundição (REQ-114): pedra, areia, água, serapilheira e minério guardados ou soltos.
                    BuildFurnaceFields();
                    // Bigornas da forja (REQ-114, etapa 4): pedra, minério, água e barras guardados ou soltos.
                    BuildAnvilFields();
                    // Estações da cozinha (REQ-117): pedra, areia e água guardadas ou soltas; o campo do nutriente vem com os nutrientes.
                    BuildStoveFields();
                    // Camas do hospital (REQ-142): até a frente das prontas e das em obra, e as pedras e areias da obra.
                    BuildBedFields();
                    // Berços do berçário (REQ-196): obra e pontos da cria (o campo do ovo é refeito na rodada seguinte).
                    BuildCribFields();
                    // Carteiras da Escola (REQ-196, etapa 2): obra, pedras e serapilheiras.
                    BuildDeskFields();
                    // Baias da fazenda de pulgões (REQ-196, etapa 3): obra, areias e águas.
                    BuildStallFields();
                    Profiler.Add(ProfileStage.FieldWorkshops, partStart);
                    partStart = SimProfiler.Now();
                    BuildNutrientFields();
                    Profiler.Add(ProfileStage.FieldNutrientList, partStart);
                    return ProfileStage.FieldNutrients;
                case 6:
                    BuildDigField();
                    return ProfileStage.FieldDig;
                case 7:
                    // Depois dos campos dos slots: o alvo só vale se a sala de nutrientes for alcançável de onde se corta.
                    BuildGardenField();
                    return ProfileStage.FieldGarden;
                case 8:
                    // Slots de reboco antes da obra: eles entram no campo dela.
                    RefreshRoomLining();
                    BuildConstructionFields();
                    return ProfileStage.FieldConstruction;
                default:
                    // Por último: o campo dos cupins usa os pontos do berçário e os canteiros já recontados.
                    BuildRaidFields();
                    return ProfileStage.FieldRaid;
            }
        }

        /// <summary>Corrige o campo no que mudou; conta as vezes em que teve de refazer do zero (painel F11).</summary>
        void UpdateField(FlowField field, List<int> sources)
        {
            long start = SimProfiler.Now();
            field.Update(_walkability, sources);
            field.UpdateTicks += SimProfiler.Now() - start;
            Profiler.Add(ProfileStage.FieldUpdate, start);
            field.UpdateCalls++;
            if (!field.LastUpdateWasIncremental)
                Profiler.Count(ProfileCounter.FieldFullBuilds);
        }

        void BuildDigField()
        {
            CountReachableDebris();
            // Escavação e rocha numa passada só (PerformanceGuide 0.8): as duas olham as mesmas células caminháveis perto
            // das marcas.
            _builtRockOpen = RockOpen;
            CollectMarkedSources(_builtRockOpen ? _rockSources : null);
            _builtHarvestOpen = (CanHarvest, CanStoreDebris, _harvestPaused);
            UpdateField(_digField, _sources);
            _digSpots = _sources.Count;
            UpdateField(_rockField, _rockSources);
        }

        readonly List<int> _rockSources = new List<int>();

        /// <summary>Há quem quebre rocha (escavadora, ou operária comum com ferramenta) e a colônia sabe quebrar: a rocha marcada entra no trabalho.</summary>
        bool RockOpen => _diggers > 0 && CanBreakRock(AntRole.Digger);

        /// <summary>Só a escavadora quebra rocha, com a câmara ER (2026-10-25) ou o E2 da árvore da rainha (saves da main).</summary>
        public bool CanBreakRock(AntRole role) => Tree.CanBreakRock(role) || role == AntRole.Digger && Effects.RockBreaking;

        /// <summary>
        /// Esta formiga quebra rocha: a função quebra, ou ela é operária comum com ferramenta e a colônia já quebra rocha
        /// (pedido do desenvolvedor em 2026-12-07).
        /// </summary>
        bool CanBreakRock(Ant ant) =>
            CanBreakRock(ant.Role) || ant.Role == AntRole.Worker && ant.Tool != CellMaterial.Empty && CanBreakRock(AntRole.Digger);

        /// <summary>Campo das jardineiras: a linha de cima da planta-alvo, sem os pixels que outra formiga já travou.</summary>
        void BuildGardenField()
        {
            _gardenDirty = false;
            if (_vegetation != null && _harvesters > 0 && _gardenTarget < 0)
                PickGardenTarget();
            _sources.Clear();
            if (_gardenTarget >= 0)
            {
                int w = _grid.Width;
                for (int x = _gardenMinX; x <= _gardenMaxX; x++)
                {
                    if (!IsPlantTarget(x, _gardenRow))
                        continue;
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = x + AntNavigation.Dx[k], ny = _gardenRow + AntNavigation.Dy[k];
                        if (_grid.InBounds(nx, ny) && _walkability.IsWalkableAt(ny * w + nx) &&
                            PlantDestinationReachable(nx, ny))
                            _sources.Add(ny * w + nx);
                    }
                }
            }
            UpdateField(_gardenField, _sources);
        }

        /// <summary>
        /// Origens das comuns = células caminháveis com algum vizinho marcado que dá para pegar: terra escavável ou
        /// pixel solto de planta (as jardineiras só cortam; quem recolhe os pixels são as comuns). Procura pelo lado caminhável (poucas
        /// células, só nos blocos com marca ou encostados neles), não pelo marcado (a área marcada costuma ser grande e
        /// quase toda maciça). A distância do BFS não depende da ordem das origens, então o campo é o mesmo.
        /// </summary>
        void CollectMarkedSources(List<int> rockSources)
        {
            _sources.Clear();
            _rockSources.Clear();
            if (_grid.MarkedCount == 0)
                return;
            int w = _grid.Width, h = _grid.Height;
            bool[] walkable = _walkability.WalkableCells;
            RectInt area = _grid.Active;
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            EnsureNearMarks();
            int chunkColumns = _grid.ChunkColumns;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if (!_chunkNearMarks[cy * chunkColumns + cx])
                    continue;
                int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift);
                int x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift);
                int y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    int cell = y * w + x;
                    if (!walkable[cell])
                        continue;
                    // Descarte barato (a maioria das células de um bloco com marca não encosta em nenhuma): sem marca em volta
                    // não há alvo. Na borda do mundo vale o teste exato abaixo.
                    if (x > 0 && x < w - 1 && y > 0 && y < h - 1 &&
                        !(_grid.IsMarkedAt(cell + 1) || _grid.IsMarkedAt(cell - 1) || _grid.IsMarkedAt(cell + w) ||
                          _grid.IsMarkedAt(cell - w) || _grid.IsMarkedAt(cell + w + 1) || _grid.IsMarkedAt(cell - w + 1) ||
                          _grid.IsMarkedAt(cell + w - 1) || _grid.IsMarkedAt(cell - w - 1)))
                        continue;
                    for (int k = 0; k < 8; k++)
                    {
                        int tx = x + AntNavigation.Dx[k], ty = y + AntNavigation.Dy[k];
                        if (!IsWorkTarget(tx, ty, x, y))
                            continue;
                        _sources.Add(cell);
                        break;
                    }
                    if (rockSources == null)
                        continue;
                    for (int k = 0; k < 8; k++)
                    {
                        int tx = x + AntNavigation.Dx[k], ty = y + AntNavigation.Dy[k];
                        if (!IsRockTarget(tx, ty))
                            continue;
                        rockSources.Add(cell);
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Pixel marcado que a comum em (<paramref name="standX"/>, <paramref name="standY"/>) pode pegar: terra escavável
        /// ou pixel solto de planta (colhido onde parou). O solto pede slot livre e sala de nutrientes alcançável de onde
        /// ela está, para não pegar o que ninguém guardará. Nenhum dos dois pode estar travado (reservado ou sendo cavado)
        /// por outra formiga.
        /// </summary>
        bool IsWorkTarget(int x, int y, int standX, int standY)
        {
            if (!_grid.IsMarked(x, y) || _claimed.Contains(_grid.ToIndex(x, y)) && !(_seekAssist && IsAssistableBlock(_grid.ToIndex(x, y))))
                return false;
            if (_leafOnly && !IsLeafPickAt(x, y))
                return false;
            CellMaterial material = _grid.Get(x, y);
            // Grama do topo marcada com Coletar: colhida como folha, só com lugar para a folha (como o pedaço solto).
            if (_grid.IsTurfCollectMarked(x, y))
                return CanStoreDebris && PlantDestinationReachable(standX, standY);
            if (CellMaterials.IsDiggable(material))
                return true;
            return CellMaterials.IsPlantDebris(material) && CanStoreDebris &&
                   PlantDestinationReachable(standX, standY);
        }

        /// <summary>
        /// Conta os pixels de planta soltos que alguma formiga pode pegar: marcados (só o marcado é colhido) e com um vizinho
        /// caminhável ligado à rainha pelo campo de casa. Roda a cada rodada de campos, depois do campo de casa; só visita os
        /// blocos que têm pixel solto.
        /// </summary>
        void CountReachableDebris()
        {
            _reachableDebris = 0;
            if (_grid.PlantDebrisCount == 0)
                return;
            int w = _grid.Width, h = _grid.Height;
            for (int cy = 0; cy < _grid.ChunkRows; cy++)
            for (int cx = 0; cx < _grid.ChunkColumns; cx++)
            {
                // Só o pixel marcado conta: bloco sem marca não tem o que contar (a maior parte das folhas soltas fica fora).
                if (_grid.GetChunkPlantDebrisCount(cx, cy) == 0 || _grid.GetChunkMarkedCount(cx, cy) == 0)
                    continue;
                int x1 = Mathf.Min(w, (cx + 1) << PixelGrid.ChunkShift), y1 = Mathf.Min(h, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = cy << PixelGrid.ChunkShift; y < y1; y++)
                for (int x = cx << PixelGrid.ChunkShift; x < x1; x++)
                {
                    if (!CellMaterials.IsPlantDebris(_grid.Get(x, y)) || !_grid.IsMarked(x, y))
                        continue;
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                        if (!_grid.InBounds(nx, ny) || !_walkability.IsWalkable(nx, ny) || _homeField.Get(nx, ny) == FlowField.Unreachable)
                            continue;
                        _reachableDebris++;
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// A célula de índice <paramref name="index"/> tem folha para pegar do chão: pixel de planta solto (folha caída, grama
        /// cortada...) ou a grama do topo marcada com Coletar. Os dois ocupam a vaga da planta ao serem reservados.
        /// </summary>
        bool IsDebrisAt(int index) => IsLeafPickAt(index % _grid.Width, index / _grid.Width);

        bool IsLeafPickAt(int x, int y) => CellMaterials.IsPlantDebris(_grid.Get(x, y)) || _grid.IsTurfCollectMarked(x, y);

        /// <summary>O material como o trabalho o vê: a grama do topo marcada com Coletar é cortada como folha de grama.</summary>
        CellMaterial WorkMaterialAt(int x, int y) =>
            _grid.IsTurfCollectMarked(x, y) ? CellMaterial.FallenGrass : _grid.Get(x, y);

        /// <summary>Rocha marcada que a escavadora pode quebrar, sem outra já quebrando a mesma.</summary>
        bool IsRockTarget(int x, int y) =>
            _grid.IsMarked(x, y) && _grid.Get(x, y) == CellMaterial.Rock && !_claimed.Contains(_grid.ToIndex(x, y));

        /// <summary>Trava o pixel que a formiga está cavando/cortando/pegando: terra, planta (em pé ou solta) ou rocha.</summary>
        void ClaimTarget(Ant ant)
        {
            CellMaterial material = _grid.Get(ant.DigX, ant.DigY);
            if (!CellMaterials.IsDiggable(material) && !CellMaterials.IsPlant(material) && !CellMaterials.IsPlantDebris(material) &&
                material != CellMaterial.Rock)
                return;
            Claim(_grid.ToIndex(ant.DigX, ant.DigY));
        }

        /// <summary>Trava a célula para as outras formigas; os campos deixam de apontar para ela na próxima rodada.</summary>
        void Claim(int index)
        {
            if (_claimed.Add(index))
                _claimHash += index * 2654435761L;
        }

        /// <summary>Pixel marcado para coletar da linha de cima da planta-alvo (corta-se sempre de cima para baixo).</summary>
        bool IsPlantTarget(int x, int y) =>
            _gardenTarget >= 0 && y == _gardenRow && x >= _gardenMinX && x <= _gardenMaxX && CanHarvest && !_harvestPaused &&
            VegetationSimulation.CanCollect(_grid, x, y) && !_claimed.Contains(_grid.ToIndex(x, y));

        /// <summary>
        /// A planta-alvo mudou de linha, acabou ou ainda não existe: o campo das jardineiras precisa ser refeito. Sem alvo,
        /// tenta escolher outro a cada <see cref="GardenRepickSeconds"/>.
        /// </summary>
        bool GardenNeedsRefresh(float deltaTime)
        {
            if (_vegetation == null || _harvesters == 0)
            {
                if (_gardenTarget < 0)
                    return false;
                _gardenTarget = -1;
                return true;
            }
            if (_gardenTarget >= 0)
            {
                if (_vegetation.TryGetHarvestRow(_grid, _gardenTarget, out int row, out int minX, out int maxX, markedOnly: true))
                {
                    if (row == _gardenRow && minX == _gardenMinX && maxX == _gardenMaxX)
                        return false;
                    _gardenRow = row;
                    _gardenMinX = minX;
                    _gardenMaxX = maxX;
                    return true;
                }
                _gardenTarget = -1; // nada mais a cortar: escolhe outra planta já
                return true;
            }
            _gardenRepickTimer -= deltaTime;
            if (_gardenRepickTimer > 0f)
                return false;
            _gardenRepickTimer = GardenRepickSeconds;
            return true;
        }

        readonly List<Vector3Int> _gardenCandidates = new List<Vector3Int>();

        /// <summary>
        /// Escolhe a planta-alvo: entre as que cresceram o mínimo (<see cref="VegetationSettings.MinHarvestGrowth"/>), têm
        /// pixel marcado pela ferramenta Coletar e caminho até a sala de nutrientes, a mais perto da entrada do formigueiro; no
        /// empate, a maior. Ela fica como alvo até não restar o que cortar da parte marcada. Planta sem marca nunca é alvo:
        /// as formigas não coletam da superfície sozinhas (pedido do desenvolvedor em 2026-10-25).
        /// </summary>
        void PickGardenTarget()
        {
            _gardenCandidates.Clear();
            foreach (int rootX in _vegetation.Plants)
            {
                if (_vegetation.IsHarvestable(_grid, rootX, out int rows, markedOnly: true))
                    _gardenCandidates.Add(new Vector3Int(rootX, rows, Mathf.Abs(rootX - _layout.EntranceX)));
            }
            _gardenCandidates.Sort((a, b) => a.z != b.z ? a.z.CompareTo(b.z) : a.y != b.y ? b.y.CompareTo(a.y) : a.x.CompareTo(b.x));
            foreach (Vector3Int c in _gardenCandidates)
            {
                if (!_vegetation.TryGetHarvestRow(_grid, c.x, out int row, out int minX, out int maxX, markedOnly: true) ||
                    !RowReachable(row, minX, maxX))
                    continue;
                _gardenTarget = c.x;
                _gardenRow = row;
                _gardenMinX = minX;
                _gardenMaxX = maxX;
                return;
            }
        }

        /// <summary>Algum pixel cortável da linha tem uma célula caminhável ao lado, de onde a sala de nutrientes se alcança.</summary>
        bool RowReachable(int row, int minX, int maxX)
        {
            int w = _grid.Width;
            for (int x = minX; x <= maxX; x++)
            {
                if (!VegetationSimulation.CanCollect(_grid, x, row))
                    continue;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + AntNavigation.Dx[k], ny = row + AntNavigation.Dy[k];
                    if (_grid.InBounds(nx, ny) && _walkability.IsWalkableAt(ny * w + nx) &&
                        PlantDestinationReachable(nx, ny))
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Quanto o papel encurta (ou não) o tempo de escavar, construir ou cortar a célula <paramref name="material"/>.
        /// Três tipos de bloco (REQ-080): folha em pé (cortar), folha coletável (o pedaço caído) e o resto (terra, bloco).
        /// </summary>
        float WorkTimeFactor(Ant ant, CellMaterial material) =>
            RoleWorkTimeFactor(ant.Role, material) * (CellMaterials.IsPlant(material) ? 1f : ToolFactor(ant)) * DigTimeScale;

        /// <summary>
        /// Aprendiz (pedido do desenvolvedor em 2026-12-11): cavar, quebrar rocha, cortar e pegar folha são instantâneos, como
        /// a produção; nos outros modos, 1. Fora da <see cref="RoleWorkTimeFactor"/>, que o painel da colônia mostra.
        /// </summary>
        float DigTimeScale => InstantProduction ? Menu.GameDifficultyScales.InstantTime : 1f;

        /// <summary>
        /// <see cref="WorkTimeFactor"/> sem a ferramenta da formiga: o fator do papel sobre o tempo de trabalhar a célula
        /// (menor = mais rápido). Também lido pela aba Atributos do painel da colônia.
        /// </summary>
        public float RoleWorkTimeFactor(AntRole role, CellMaterial material)
        {
            float factor = AntRoles.DigTimeFactor(role) * Tree.DigTimeFactor(role) * AntRoles.CutTimeFactor(role) *
                           Tree.CutTimeFactor(role);
            bool plant = CellMaterials.IsPlant(material);
            bool debris = CellMaterials.IsPlantDebris(material);
            if (!plant)
                factor *= Effects.AllDigTime;
            if (!plant && !debris)
                factor *= Effects.GlobalBreakTime; // REQ-152: quebra de bloco de todas as classes (RQB)
            switch (role)
            {
                case AntRole.Worker:
                    return factor * WorkerTimeFactor(plant ? Effects.WorkerCutTime : debris ? Effects.WorkerPickTime : Effects.WorkerDigTime);
                case AntRole.Cutter: return plant ? factor * Effects.CutterCutTime : debris ? factor * Effects.CutterPickTime : factor;
                case AntRole.Digger: return plant ? factor : factor * Effects.DiggerDigTime;
                default: return factor;
            }
        }

        /// <summary>Leva planta na mão (cada pixel ocupa um slot da sala de nutrientes até ser guardado). O pixel solto, no chão, reserva via PlantDebrisCount.</summary>
        bool IsHarvesting(Ant ant) => CellMaterials.IsPlant(ant.Carried);

        // ---------------------------------------------------------------- nutrientes

        /// <summary>Teto de formigas buscando nutrientes ao mesmo tempo (o resto continua cavando e colhendo).</summary>
        int MaxFetchers => Mathf.Max(1, _ants.Count / 2);

        /// <summary>
        /// Ociosa: com o depósito de nutrientes recebendo, guarda nele um nutriente de fora (REQ-115); senão, se houver
        /// nutriente com caminho até a rainha e ninguém indo buscá-lo, vai buscar para ela.
        /// </summary>
        bool TryStartFetch(Ant ant) => TryStartNutrientStock(ant) || TryStartQueenFeed(ant);

        bool TryStartQueenFeed(Ant ant)
        {
            if (!SectionAllows(WorkSection.QueenFeed, ant))
                return false;
            // A carregadora busca mesmo com o teto de buscadoras cheio: transportar é o trabalho dela.
            bool capped = _fetchers >= MaxFetchers && ant.Role != AntRole.Carrier;
            if (!_nutrientsReachQueen || _fetchers >= _queenNutrientCount || capped)
                return false;
            if (_nutrientField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ant.StoreTarget = StorageKind.None;
            ant.State = AntState.Fetching;
            _fetchers++;
            UpdateFetching(ant);
            return true;
        }

        void UpdateFetching(Ant ant)
        {
            FlowField field = NutrientFieldOf(ant);
            int d = field == null ? FlowField.Unreachable : field.Get(ant.X, ant.Y);
            if (d == 0)
            {
                if (TryPickNutrient(ant))
                    return;
                // Outra formiga levou este: volta a ficar ociosa e escolhe de novo.
                ant.State = AntState.Idle;
                Hold(ant);
                return;
            }
            if (d != FlowField.Unreachable && StepDownhill(ant, field))
                return;
            ant.State = AntState.Idle;
            Hold(ant);
        }

        bool TryPickNutrient(Ant ant)
        {
            if (!TakeNutrientNear(ant, out bool rich))
                return false;
            ant.State = AntState.Delivering;
            ant.NutrientLoad = 1;
            ant.RichLoad = rich ? 1 : 0;
            ant.Cooldown = _settings.DropSeconds;
            TakeMoreNutrients(ant);
            return true;
        }

        /// <summary>
        /// Depois do primeiro, a formiga recolhe os nutrientes prontos a até <see cref="TakeMoreReach"/> células dela, os mais
        /// perto primeiro, até a carga de planta do papel (pedido do desenvolvedor em 2026-12-05: nutriente em quantidade,
        /// como a planta e a água). Cada um a mais custa o tempo de mais uma pegada.
        /// </summary>
        void TakeMoreNutrients(Ant ant)
        {
            int extra = PlantCapacityOf(ant) - ant.NutrientLoad;
            for (int i = 0; i < TakeMoreOffsets.Length && extra > 0; i++)
            {
                int x = ant.X + TakeMoreOffsets[i].x, y = ant.Y + TakeMoreOffsets[i].y;
                if (!_grid.InBounds(x, y) || !_grid.HasNutrient(x, y) || !CanTakeNutrient(ant, x, y))
                    continue;
                if (_grid.IsRichNutrient(x, y))
                    ant.RichLoad++;
                _grid.SetNutrient(x, y, false);
                ant.NutrientLoad++;
                ant.Cooldown += _settings.DropSeconds;
                extra--;
            }
        }

        /// <summary>Tira da sala o nutriente na célula da formiga ou numa das 8 vizinhas (<paramref name="rich"/>: era o melhor, REQ-117).</summary>
        bool TakeNutrientNear(Ant ant, out bool rich)
        {
            rich = false;
            for (int k = -1; k < 8; k++)
            {
                int x = k < 0 ? ant.X : ant.X + AntNavigation.Dx[k];
                int y = k < 0 ? ant.Y : ant.Y + AntNavigation.Dy[k];
                if (!_grid.HasNutrient(x, y) || !CanTakeNutrient(ant, x, y))
                    continue;
                rich = _grid.IsRichNutrient(x, y);
                _grid.SetNutrient(x, y, false);
                return true;
            }
            return false;
        }

        float _nutrientRemainder;

        /// <summary>
        /// A rainha recebeu nutrientes: quanto entrou no saldo e onde ela está, um aviso por entrega (o nutriente poderoso
        /// já vem com o seu valor; REQ-157). Inscreva e remova de forma simétrica.
        /// </summary>
        public event Action<int, Vector2Int> QueenNutrientsCredited;

        /// <summary>
        /// Credita um nutriente entregue: vale 1, mais C3 (+20% por planta) e C+2 (+5% por nível); a fração que sobra fica para a
        /// próxima entrega, para o saldo continuar inteiro. O nutriente melhor da cozinha (<paramref name="rich"/>, REQ-117) vale
        /// <see cref="RichNutrientValue"/> vezes isso.
        /// </summary>
        int CreditNutrient(bool rich = false) => CreditNutrientValue(rich ? RichNutrientValue : 1);

        /// <summary>Credita <paramref name="value"/> nutrientes comuns, com os mesmos bônus (o cogumelo luminoso usa <see cref="MushroomNutrientValue"/>).</summary>
        int CreditNutrientValue(int value)
        {
            _nutrientRemainder += Effects.PlantYield * Effects.DeliveryValue * value;
            int whole = (int)_nutrientRemainder;
            _nutrientRemainder -= whole;
            Nutrients += whole;
            TotalNutrients += whole;
            return whole;
        }

        /// <summary>
        /// A própria rainha ociosa vai à sala de nutrientes e come o que está guardado (pedido do desenvolvedor em
        /// 2026-10-18). Desde 2026-10-19 só nos trabalhos COLETAR RECURSOS e COLETAR NUTRIENTE, ou sem nenhuma adulta na
        /// colônia; no ninho, as formigas entregam. Devolve true se o passo foi gasto nisso.
        /// </summary>
        bool TryQueenEatNutrient(Ant queen)
        {
            if (queen.State != AntState.Idle || _grid.NutrientCount <= 0 || !QueenFedAtAll)
                return false;
            int d = _nutrientField.Get(queen.X, queen.Y);
            if (d == FlowField.Unreachable)
                return false;
            if (d == 0)
            {
                if (!TakeNutrientNear(queen, out bool rich))
                    return false;
                int credited = CreditNutrient(rich);
                EmitFx(FxId.NutrientGain, queen.X, queen.Y);
                Emit(rich ? SfxId.NutrientGainRich : SfxId.NutrientGain, queen.X, queen.Y);
                if (credited > 0)
                    QueenNutrientsCredited?.Invoke(credited, new Vector2Int(queen.X, queen.Y));
                queen.Cooldown = _settings.DropSeconds;
                return true;
            }
            return StepDownhill(queen, _nutrientField);
        }

        /// <summary>
        /// Leva o nutriente até a rainha: desce o campo de casa (até a sala dela, ou até ela fora da sala) e, dentro da
        /// sala, chega perto dela. Encostou (8 vizinhas), ela consome: +1 nutriente.
        /// </summary>
        void UpdateDelivering(Ant ant)
        {
            // Guardando no depósito de nutrientes (REQ-115); sem vaga, a viagem vira entrega à rainha.
            if (ant.StoreTarget == StorageKind.Nutrients)
            {
                UpdateNutrientStocking(ant);
                if (ant.StoreTarget == StorageKind.Nutrients || ant.State != AntState.Delivering)
                    return;
            }
            if (Mathf.Abs(ant.X - Queen.X) <= 1 && Mathf.Abs(ant.Y - Queen.Y) <= 1)
            {
                // Um crédito e um efeito por nutriente da carga; o número flutuante sai uma vez com o total creditado (o
                // poderoso vale RichNutrientValue: dois juntos davam "+2" em vez de "+10", REQ-157).
                int credited = 0;
                bool anyRich = false;
                for (int n = Mathf.Max(1, ant.NutrientLoad); n > 0; n--)
                {
                    bool rich = TakeRichFromLoad(ant);
                    anyRich |= rich;
                    credited += CreditNutrient(rich);
                    EmitFx(FxId.NutrientGain, Queen.X, Queen.Y);
                }
                // Um som por entrega, não por nutriente da carga.
                Emit(anyRich ? SfxId.NutrientGainRich : SfxId.NutrientGain, Queen.X, Queen.Y);
                if (credited > 0)
                    QueenNutrientsCredited?.Invoke(credited, new Vector2Int(Queen.X, Queen.Y));
                ant.NutrientLoad = 0;
                ant.RichLoad = 0;
                ant.State = AntState.Idle;
                ant.Cooldown = _settings.DropSeconds;
                return;
            }
            WalkHomeTowards(ant, Queen.X, Queen.Y);
        }

        /// <summary>
        /// Um passo rumo à célula (<paramref name="x"/>, <paramref name="y"/>) perto da rainha: desce o campo de casa até a
        /// sala dela (ou até ela, fora da sala) e, dentro, aproxima-se da célula pelo tabuleiro.
        /// </summary>
        void WalkHomeTowards(Ant ant, int x, int y)
        {
            int d = _homeField.Get(ant.X, ant.Y);
            if (d != FlowField.Unreachable && d > 0 && StepDownhill(ant, _homeField))
                return;
            if (d == 0 && StepTowardsCell(ant, x, y))
                return;
            if (d == 0 && QueenInRoom)
            {
                Wander(ant, roomLabel: _queenLabel);
                return;
            }
            if (d == FlowField.Unreachable)
                Wander(ant);
            else
                Hold(ant);
        }

        // ---------------------------------------------------------------- ovo

        /// <summary>
        /// Ociosa (cuidadora; sem cuidadora na colônia, operária ou carregadora): se a rainha pôs um ovo que ninguém foi buscar e
        /// há berçário com ponto de chão alcançável, vai buscá-lo.
        /// </summary>
        bool TryStartEggFetch(Ant ant)
        {
            if (!SectionAllows(WorkSection.Nursery, ant) || _cribSpots == 0 || !_brood.HasEggToCarry || _homeField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            // Com cuidadora na colônia, levar o ovo da rainha ao berçário é trabalho dela (pedido do desenvolvedor em 2026-10-26).
            if (ant.Role != AntRole.Nurse && !ReferenceEquals(ant, Queen) && RoleCensus(AntRole.Nurse) > 0)
                return false;
            if (!_brood.TryClaimEgg(out int id))
                return false;
            ant.EggId = id;
            ant.State = AntState.FetchingEgg;
            UpdateFetchingEgg(ant);
            return true;
        }

        void UpdateFetchingEgg(Ant ant)
        {
            if (!_brood.TryGet(ant.EggId, out BroodRecord egg) || egg.Phase != EggPhase.Claimed)
            {
                ant.State = AntState.Idle;
                Hold(ant);
                return;
            }
            if (Mathf.Abs(ant.X - egg.LaidX) <= 1 && Mathf.Abs(ant.Y - egg.LaidY) <= 1)
            {
                _brood.PickUpEgg(ant.EggId);
                ant.State = AntState.CarryingEgg;
                ant.Cooldown = _settings.DropSeconds;
                return;
            }
            WalkHomeTowards(ant, egg.LaidX, egg.LaidY);
        }

        /// <summary>
        /// Leva o ovo até um dos pontos livres do berçário (<see cref="BuildNurseryField"/>) e o larga ali: a partir daí ele
        /// se desenvolve. Sem berçário alcançável, espera por perto com o ovo na boca.
        /// </summary>
        void UpdateCarryingEgg(Ant ant)
        {
            if (!_brood.TryGet(ant.EggId, out BroodRecord egg) || egg.Phase != EggPhase.Carried)
            {
                ant.State = AntState.Idle;
                Hold(ant);
                return;
            }
            int d = _nurseryField.Get(ant.X, ant.Y);
            if (d == 0)
            {
                int slot = SpotIndexAt(ant.X, ant.Y);
                // Outro ovo pode ter ocupado este ponto desde o último cálculo do campo: espera o campo apontar para outro.
                if (slot < 0 || _brood.PlacedAt(slot) > _nurseryMinLoad)
                {
                    _nurseryDirty = true;
                    Hold(ant);
                    return;
                }
                _brood.PlaceEgg(ant.EggId, slot);
                _nurseryDirty = true;
                ant.State = AntState.Idle;
                ant.Cooldown = _settings.DropSeconds;
                return;
            }
            if (d != FlowField.Unreachable && StepDownhill(ant, _nurseryField))
                return;
            WanderHome(ant);
        }

        int SpotIndexAt(int x, int y)
        {
            for (int i = 0; i < _nurserySpots.Count; i++)
            {
                if (_nurserySpots[i].x == x && _nurserySpots[i].y == y)
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// Campo até os pontos do berçário com menos crias (todos, se estiverem empatados): o ovo vai para um ponto livre e só
        /// divide ponto quando não há mais livre.
        /// </summary>
        void BuildNurseryField()
        {
            _nurseryDirty = false;
            _sources.Clear();
            _nurseryMinLoad = int.MaxValue;
            // Só os pontos dos berços recebem ovo (REQ-196); sem berço, o campo leva aos do chão, onde está a cria antiga.
            int targets = NurseryTargetSpots;
            for (int i = 0; i < targets; i++)
                _nurseryMinLoad = Mathf.Min(_nurseryMinLoad, _brood.PlacedAt(i));
            for (int i = 0; i < targets; i++)
            {
                if (_brood.PlacedAt(i) != _nurseryMinLoad)
                    continue;
                int index = _grid.ToIndex(_nurserySpots[i].x, _nurserySpots[i].y);
                if (_walkability.IsWalkableAt(index))
                    _sources.Add(index);
            }
            UpdateField(_nurseryField, _sources);
            _sources.Clear();
        }

        /// <summary>Um passo que aproxima da célula (distância de tabuleiro), sem sair da sala da rainha quando ela está nela.</summary>
        bool StepTowardsCell(Ant ant, int x, int y, bool keepQueenRoom = true)
        {
            int best = Mathf.Max(Mathf.Abs(ant.X - x), Mathf.Abs(ant.Y - y));
            int chosen = -1;
            for (int k = 0; k < 8; k++)
            {
                int nx = ant.X + AntNavigation.Dx[k];
                int ny = ant.Y + AntNavigation.Dy[k];
                if (!AntNavigation.IsWalkable(_grid, nx, ny) || keepQueenRoom && QueenInRoom && !IsQueenArea(nx, ny))
                    continue;
                int distance = Mathf.Max(Mathf.Abs(nx - x), Mathf.Abs(ny - y));
                if (distance < best)
                {
                    best = distance;
                    chosen = k;
                }
            }
            if (chosen < 0)
                return false;
            MoveTo(ant, chosen);
            return true;
        }

        // ---------------------------------------------------------------- construção

        void BuildConstructionFields()
        {
            _buildWaitsForAnts = false;
            _buildAntRetry = BuildAntRetrySeconds;
            _buildSources.Clear();
            _siteSources.Clear();
            _hasBuildWork = false;
            _hasSite = false;
            _liningReachable = 0;
            if (_grid.BuildMarkedCount == 0 && _liningSlots.Count == 0)
            {
                // Parados, os campos deixam de acompanhar as mudanças de caminhabilidade: refazem do zero quando voltar a obra.
                _exitField.Invalidate();
                _buildField.Invalidate();
                _siteField.Invalidate();
                _buildFieldsVersion = -1;
                _buildDepth.Clear();
                _mushroomSiteSources.Clear();
                UpdateMushroomSiteField(0);
                // Sem obra, a pilha de fora ainda serve à fortificação da etapa 1 sem terra guardada (REQ-106).
                if (FortifyNeedsPile)
                {
                    if (_pileOnlyVersion != _grid.StructureVersion)
                    {
                        BuildPileField();
                        _pileOnlyVersion = _grid.StructureVersion;
                    }
                }
                else
                {
                    _pileField.Invalidate();
                    _pileOnlyVersion = -1;
                }
                return;
            }
            _pileOnlyVersion = -1;
            DropStaleBuildDepths();

            // Saída e terra solta só mudam com a estrutura; as marcas e as reservas mudam o resto.
            if (_buildFieldsVersion != _grid.StructureVersion)
            {
                BuildExitField();
                BuildPileField();
                _buildFieldsVersion = _grid.StructureVersion;
            }

            int w = _grid.Width;
            RectInt area = _grid.Active;
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            _mushroomSiteSources.Clear();
            int mushroomSites = 0;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if (_grid.GetChunkBuildMarkedCount(cx, cy) == 0)
                    continue;
                int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift);
                int x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift);
                int y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    if (!_grid.IsBuildMarked(x, y) || _grid.IsSolid(x, y))
                        continue;
                    int d = _exitField.Get(x, y);
                    if (d == FlowField.Unreachable)
                        continue;
                    bool fillable = IsFillable(x, y, true);
                    // Marca de cogumelo: só quem leva cogumelo a preenche (campo próprio); a terra fica com as outras marcas.
                    // Sem a fabricação dos pulgões (MushroomFromSoil) a marca é como a de obra comum: a terra a preenche.
                    bool mushroom = NeedsMushroomItem(x, y);
                    if (mushroom && fillable)
                        mushroomSites++;
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = x + AntNavigation.Dx[k];
                        int ny = y + AntNavigation.Dy[k];
                        // A formiga encaixa de um ponto mais perto da saída, para ficar do lado de fora do que preencheu.
                        if (!_walkability.IsWalkable(nx, ny))
                            continue;
                        // Dentro: de um ponto mais perto da saída. Fora: de qualquer ponto ligado à superfície.
                        int nd = _exitField.Get(nx, ny);
                        if (IsOutdoor(x, y) ? nd == FlowField.Unreachable : nd >= d)
                            continue;
                        if (mushroom)
                        {
                            if (fillable && !_grid.IsBuildMarked(nx, ny))
                                _mushroomSiteSources.Add(ny * w + nx);
                            continue;
                        }
                        // Do lado de fora, não de cima de outra marca: parada nela, a formiga tampa o ponto de outra (que pode
                        // estar tampando o dela) e as duas esperam para sempre; a obra é de baixo para cima, sem atalho.
                        if (fillable && !(IsOutdoor(nx, ny) && _grid.IsBuildMarked(nx, ny)))
                            _buildSources.Add(ny * w + nx);
                        // Fila de espera: fora das marcas, para a formiga com terra não ficar em cima do que vai ser preenchido.
                        if (!_grid.IsBuildMarked(nx, ny))
                            _siteSources.Add(ny * w + nx);
                    }
                }
            }
            AddLiningSources();
            UpdateField(_buildField, _buildSources);
            UpdateField(_siteField, _siteSources);
            _hasBuildWork = _buildSources.Count > 0;
            _hasSite = _hasBuildWork || _siteSources.Count > 0;
            UpdateMushroomSiteField(mushroomSites);
        }

        /// <summary>Raio (em células) em que uma marca mais funda segura o preenchimento de uma mais rasa.</summary>
        const int BuildOrderRadius = 2;
        /// <summary>Quanto mais funda (distância até a saída) pode ser uma marca vizinha sem segurar a célula: dá vários pontos de trabalho de uma vez.</summary>
        const int BuildOrderSlack = 1;
        /// <summary>Teto de células da varredura de bolsão; acima disso o espaço conta como aberto.</summary>
        const int PocketScanLimit = 1500;
        /// <summary>De quanto em quanto tempo (s simulados) a obra olha de novo as marcas que esperam formigas saírem de um bolsão.</summary>
        const float BuildAntRetrySeconds = 1f;
        /// <summary>Alguma marca deixou de ser preenchida só porque fecharia formigas num bolsão (<see cref="PocketHasAnts"/>).</summary>
        bool _buildWaitsForAnts;
        float _buildAntRetry;

        /// <summary>
        /// Célula marcada que pode ser preenchida agora: alcançável pela saída; sem marca vizinha bem mais funda (o
        /// preenchimento vai do fundo para fora); sem outra formiga já indo para ela (<paramref name="respectReserved"/>);
        /// e sem fechar a passagem até outra marca de construção (<see cref="BlocksPassage"/>).
        /// </summary>
        bool IsFillable(int x, int y, bool respectReserved)
        {
            if (!_grid.IsBuildMarked(x, y) || _grid.IsSolid(x, y))
                return false;
            int d = _exitField.Get(x, y);
            if (d == FlowField.Unreachable)
                return false;
            if (respectReserved && _reserved.Contains(_grid.ToIndex(x, y)))
                return false;
            // Do lado de fora a obra cresce a partir do que já existe: a célula precisa encostar em algo sólido, então o
            // apoio vem de graça e a ordem de baixo para cima também. Na arte do cenário a célula vazia é caminhável sem
            // apoio (PixelGrid.IsBackdrop), por isso o encosto é conferido aqui e não só pelo campo. A regra de
            // profundidade vale só dentro do formigueiro.
            bool outdoor = IsOutdoor(x, y);
            if (outdoor && !AntNavigation.TouchesSolid(_grid, x, y))
                return false;
            // O encosto pode ser na diagonal; com a célula de baixo ainda marcada e vazia, espera por ela: dentro da obra,
            // de baixo para cima.
            if (outdoor && _grid.IsBuildMarked(x, y - 1) && !_grid.IsSolid(x, y - 1))
                return false;
            int depth = OrderDepth(x, y, d);
            for (int dy = -BuildOrderRadius; dy <= BuildOrderRadius && !outdoor; dy++)
            for (int dx = -BuildOrderRadius; dx <= BuildOrderRadius; dx++)
            {
                int nx = x + dx, ny = y + dy;
                if (!_grid.IsBuildMarked(nx, ny) || _grid.IsSolid(nx, ny) || IsOutdoor(nx, ny))
                    continue;
                // A marca de cogumelo espera o cogumelo (e a de terra, a terra): uma não segura a ordem da outra.
                if (NeedsMushroomItem(nx, ny) != NeedsMushroomItem(x, y))
                    continue;
                int nd = _exitField.Get(nx, ny);
                if (nd != FlowField.Unreachable && OrderDepth(nx, ny, nd) > depth + BuildOrderSlack)
                    return false;
            }
            return !BlocksPassage(x, y);
        }

        /// <summary>
        /// Profundidade da marca para a ordem da obra: a distância até a saída na primeira vez em que ela é vista, mantida
        /// depois. A distância de agora cresce conforme a obra fecha o túnel em volta (um vizinho preenchido obriga a
        /// contornar), e uma marca rasa passaria a parecer tão funda quanto as do fundo e seria preenchida antes delas.
        /// </summary>
        int OrderDepth(int x, int y, int exitDistance)
        {
            int index = _grid.ToIndex(x, y);
            if (_buildDepth.TryGetValue(index, out int depth))
                return depth;
            _buildDepth[index] = exitDistance;
            return exitDistance;
        }

        /// <summary>Esquece a profundidade das marcas que sumiram (preenchidas ou apagadas), para uma marca nova no lugar medir de novo.</summary>
        void DropStaleBuildDepths()
        {
            if (_buildDepth.Count <= _grid.BuildMarkedCount)
                return;
            _buildDepthStale.Clear();
            int w = _grid.Width;
            foreach (int index in _buildDepth.Keys)
            {
                int x = index % w, y = index / w;
                if (!_grid.IsBuildMarked(x, y) || _grid.IsSolid(x, y))
                    _buildDepthStale.Add(index);
            }
            foreach (int index in _buildDepthStale)
                _buildDepth.Remove(index);
        }

        /// <summary>
        /// Preencher (x, y) isolaria algum espaço que ainda tem marca de construção, formiga ou a rainha? Olha as 8
        /// vizinhas vazias: se ficarem em um grupo só (movimento em 8 direções), nada se isola. Se houver mais de um grupo,
        /// cada um que não é o da saída é varrido (limitado): se não achar caminho até o grupo da saída e tiver marca ou
        /// formiga dentro, bloqueia (KI-006: antes só a marca contava, e a obra trancava quem estava no fundo de um beco).
        /// </summary>
        bool BlocksPassage(int x, int y)
        {
            int n = 0;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + AntNavigation.Dx[k];
                int ny = y + AntNavigation.Dy[k];
                if (!_grid.InBounds(nx, ny) || _grid.IsSolid(nx, ny))
                    continue;
                _ringX[n] = nx;
                _ringY[n] = ny;
                _ringRoot[n] = n;
                n++;
            }
            if (n <= 1)
                return false;

            for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                if (Mathf.Abs(_ringX[i] - _ringX[j]) > 1 || Mathf.Abs(_ringY[i] - _ringY[j]) > 1)
                    continue;
                int a = RingRoot(i), b = RingRoot(j);
                if (a != b)
                    _ringRoot[b] = a;
            }

            int main = -1, mainDistance = FlowField.Unreachable;
            bool split = false;
            for (int i = 0; i < n; i++)
            {
                if (RingRoot(i) != RingRoot(0))
                    split = true;
                int d = _exitField.Get(_ringX[i], _ringY[i]);
                if (d < mainDistance)
                {
                    mainDistance = d;
                    main = i;
                }
            }
            if (!split)
                return false;
            if (main < 0)
                return true;

            int mainRoot = RingRoot(main);
            for (int i = 0; i < n; i++)
            {
                int root = RingRoot(i);
                if (root == mainRoot)
                    continue;
                // Só varre uma vez por grupo (a primeira célula dele).
                bool first = true;
                for (int j = 0; j < i; j++)
                    first &= RingRoot(j) != root;
                if (first && PocketMustStayOpen(x, y, i, mainRoot, n))
                    return true;
            }
            return false;
        }

        int RingRoot(int i)
        {
            while (_ringRoot[i] != i)
                i = _ringRoot[i];
            return i;
        }

        /// <summary>
        /// Varre o espaço vazio a partir da célula <paramref name="start"/> do anel, sem passar por (blockX, blockY).
        /// Devolve true se ficar preso sem chegar ao grupo da saída e houver marca de construção, formiga ou a rainha lá dentro.
        /// </summary>
        bool PocketMustStayOpen(int blockX, int blockY, int start, int mainRoot, int ringCount)
        {
            int w = _grid.Width;
            int stamp = ++_floodCounter;
            int head = 0, tail = 0;
            int blocked = blockY * w + blockX;
            int first = _ringY[start] * w + _ringX[start];
            _floodStamp[first] = stamp;
            _floodQueue[tail++] = first;
            bool marks = false;

            while (head < tail)
            {
                int i = _floodQueue[head++];
                int x = i % w, y = i / w;
                if (_grid.IsBuildMarked(x, y))
                    marks = true;
                for (int r = 0; r < ringCount; r++)
                {
                    if (RingRoot(r) == mainRoot && _ringX[r] == x && _ringY[r] == y)
                        return false; // ligado ao grupo da saída por outro caminho
                }
                if (tail >= PocketScanLimit)
                    return false; // espaço grande: conta como aberto
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + AntNavigation.Dx[k];
                    int ny = y + AntNavigation.Dy[k];
                    if (!_grid.InBounds(nx, ny) || _grid.IsSolid(nx, ny))
                        continue;
                    int ni = ny * w + nx;
                    if (ni == blocked || _floodStamp[ni] == stamp)
                        continue;
                    _floodStamp[ni] = stamp;
                    _floodQueue[tail++] = ni;
                }
            }
            if (marks)
                return true;
            if (!PocketHasAnts(stamp))
                return false;
            // As formigas andam sem mudar a estrutura: sem isto, a marca só seria olhada de novo na próxima mudança da grade.
            _buildWaitsForAnts = true;
            return true;
        }

        /// <summary>Alguma formiga (ou a rainha) está numa célula da última varredura (<paramref name="stamp"/>)? A soterrada não conta: ela está na terra.</summary>
        bool PocketHasAnts(int stamp)
        {
            int w = _grid.Width;
            if (!Queen.Buried && _grid.InBounds(Queen.X, Queen.Y) && _floodStamp[Queen.Y * w + Queen.X] == stamp)
                return true;
            foreach (Ant ant in _ants)
            {
                if (!ant.Buried && _grid.InBounds(ant.X, ant.Y) && _floodStamp[ant.Y * w + ant.X] == stamp)
                    return true;
            }
            return false;
        }

        /// <summary>Distância até a superfície: origens = a célula logo acima do solo de cada coluna (ou a da abertura).</summary>
        void BuildExitField()
        {
            _sources.Clear();
            RectInt area = _grid.Active;
            for (int x = area.xMin; x < area.xMax; x++)
            {
                int surface = _grid.GetSurfaceY(x);
                if (_walkability.IsWalkable(x, surface + 1))
                    _sources.Add(_grid.ToIndex(x, surface + 1));
                else if (_walkability.IsWalkable(x, surface))
                    _sources.Add(_grid.ToIndex(x, surface));
            }
            UpdateField(_exitField, _sources);
        }

        /// <summary>
        /// Origens = células caminháveis encostadas em terra solta acima do solo original (a pilha de fora). Por dentro da
        /// pilha também se anda (<see cref="AntNavigation.IsOutdoorWall"/>): a formiga pega o grão de onde estiver.
        /// </summary>
        void BuildPileField()
        {
            _sources.Clear();
            RectInt area = _grid.Active;
            int w = _grid.Width;
            for (int x = area.xMin; x < area.xMax; x++)
            {
                for (int y = Mathf.Max(area.yMin, _grid.GetSurfaceY(x) + 1); y < area.yMax && IsPileCell(x, y); y++)
                {
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = x + AntNavigation.Dx[k];
                        int ny = y + AntNavigation.Dy[k];
                        if (_walkability.IsWalkable(nx, ny))
                            _sources.Add(ny * w + nx);
                    }
                }
            }
            UpdateField(_pileField, _sources);
        }

        /// <summary>Acima do solo original da coluna: o céu, onde também se constrói.</summary>
        bool IsOutdoor(int x, int y) => y > _grid.GetSurfaceY(x);

        /// <summary>
        /// Terra solta que dá para pegar: grão solto (terra despejada, areia, lama) acima do solo original da coluna.
        /// A terra compactada fica de fora, senão as formigas desmontariam a obra de fora para construir.
        /// </summary>
        bool IsPileCell(int x, int y)
        {
            if (!IsOutdoor(x, y))
                return false;
            CellMaterial material = _grid.Get(x, y);
            return material == CellMaterial.Spoil || material == CellMaterial.Sand || material == CellMaterial.Mud;
        }

        bool AntAt(int x, int y)
        {
            if (Queen.X == x && Queen.Y == y)
                return true;
            foreach (Ant ant in _ants)
            {
                if (ant.X == x && ant.Y == y)
                    return true;
            }
            return false;
        }

        /// <summary>O bloco ou algum dos 8 vizinhos tem marca (uma célula caminhável nele pode encostar numa marca).</summary>
        // Blocos com marca de escavação em si ou num vizinho, recalculados só quando as marcas ou a estrutura mudam (varrer todos
        // os blocos com HasMarksAround a cada rodada custava ~1,6 ms por coleta, mesmo com 5 marcas no mapa).
        bool[] _chunkNearMarks;
        int _nearMarksMarkVersion = -1, _nearMarksStructureVersion = -1;

        void EnsureNearMarks()
        {
            if (_chunkNearMarks == null)
                _chunkNearMarks = new bool[_grid.ChunkColumns * _grid.ChunkRows];
            if (_nearMarksMarkVersion == _grid.MarkVersion && _nearMarksStructureVersion == _grid.StructureVersion)
                return;
            _nearMarksMarkVersion = _grid.MarkVersion;
            _nearMarksStructureVersion = _grid.StructureVersion;
            System.Array.Clear(_chunkNearMarks, 0, _chunkNearMarks.Length);
            int columns = _grid.ChunkColumns, rows = _grid.ChunkRows;
            for (int cy = 0; cy < rows; cy++)
            for (int cx = 0; cx < columns; cx++)
            {
                if (_grid.GetChunkMarkedCount(cx, cy) == 0)
                    continue;
                for (int ny = Mathf.Max(0, cy - 1); ny <= Mathf.Min(rows - 1, cy + 1); ny++)
                for (int nx = Mathf.Max(0, cx - 1); nx <= Mathf.Min(columns - 1, cx + 1); nx++)
                    _chunkNearMarks[ny * columns + nx] = true;
            }
        }

        bool HasMarksAround(int cx, int cy)
        {
            for (int y = Mathf.Max(0, cy - 1); y <= Mathf.Min(_grid.ChunkRows - 1, cy + 1); y++)
            for (int x = Mathf.Max(0, cx - 1); x <= Mathf.Min(_grid.ChunkColumns - 1, cx + 1); x++)
            {
                if (_grid.GetChunkMarkedCount(x, y) > 0)
                    return true;
            }
            return false;
        }

        void BuildDumpField()
        {
            bool sidesChanged = UpdateDumpSides();
            // A faixa é todo o céu caminhável das colunas dela (milhares de origens). Cada coluna guarda a própria parte e só é
            // lida de novo quando uma célula dela mudou de caminhável ou o solo original dela mudou (PerformanceGuide 0.6): a
            // pilha cresce em poucas colunas por rodada. A concatenação segue a ordem da varredura completa (coluna a coluna,
            // de baixo para cima), então as origens e o campo são os mesmos.
            List<int> changed = _walkability.ChangedCells;
            bool overflow = _walkability.ChangesOverflowed;
            bool walkabilityChanged = changed.Count > 0 || overflow;
            int w = _grid.Width, h = _grid.Height;
            bool[] walkable = _walkability.WalkableCells;
            foreach (DumpSide side in _dumpSides)
            {
                bool[] dirty = side.ColumnDirty;
                if (overflow)
                {
                    for (int i = 0; i < dirty.Length; i++)
                        dirty[i] = true;
                }
                else
                {
                    for (int n = 0; n < changed.Count; n++)
                    {
                        int i = changed[n] % w - side.MinX;
                        if ((uint)i < (uint)dirty.Length)
                            dirty[i] = true;
                    }
                }
                bool rescanned = false;
                for (int i = 0; i < dirty.Length; i++)
                {
                    int x = side.MinX + i;
                    int surface = _grid.GetSurfaceY(x);
                    if (!dirty[i] && surface == side.ColumnSurface[i])
                        continue;
                    dirty[i] = false;
                    side.ColumnSurface[i] = surface;
                    rescanned = true;
                    List<int> column = side.Columns[i];
                    column.Clear();
                    if ((uint)x >= (uint)w)
                        continue;
                    for (int y = Mathf.Max(0, surface + 1); y < h; y++)
                    {
                        int cell = y * w + x;
                        if (walkable[cell])
                            column.Add(cell);
                    }
                }
                if (rescanned)
                {
                    side.Sources.Clear();
                    foreach (List<int> column in side.Columns)
                        side.Sources.AddRange(column);
                }
                // Sem célula mudada nem origem nova, o campo já está certo.
                if (rescanned || walkabilityChanged)
                    UpdateField(side.Field, side.Sources);
            }

            // Faixas novas: quem já carregava escolhe de novo, agora com os campos prontos.
            if (sidesChanged)
            {
                foreach (Ant ant in _ants)
                {
                    if (ant.State == AntState.Carrying && !CellMaterials.IsPlant(ant.Carried))
                        AssignDumpSide(ant);
                }
            }
        }

        // ---------------------------------------------------------------- despejo

        /// <summary>
        /// Recalcula as faixas de despejo se as aberturas na superfície mudaram. Abertura = colunas vizinhas cuja célula
        /// do solo original (<see cref="PixelGrid.GetSurfaceY"/>) foi escavada: o túnel chega ao céu ali. Cada abertura
        /// ganha uma faixa de cada lado, com a mesma distância e largura que a faixa configurada tem da entrada; sem
        /// nenhuma abertura, valem a faixa configurada e o espelho dela. Devolve true se as faixas mudaram.
        /// </summary>
        bool UpdateDumpSides()
        {
            RectInt area = _grid.Active;
            ScanOpenings(area, _scannedOpenings);
            int maxOpenings = _settings.MaxDumpOpenings + Effects.DumpOpeningsBonus;
            if (_dumpSides.Count > 0 && area.xMin == _sidesArea.xMin && area.xMax == _sidesArea.xMax &&
                maxOpenings == _openingsLimit && SameOpenings(_scannedOpenings, _allOpenings))
                return false;
            _openingsLimit = maxOpenings; // T1 abre mais saídas: o limite novo força refazer as faixas

            // Os índices antigos deixam de valer; as faixas novas começam sem ninguém a caminho.
            foreach (Ant ant in _ants)
            {
                ant.DumpSide = -1;
            }
            _sidesArea = area;
            _allOpenings.Clear();
            _allOpenings.AddRange(_scannedOpenings);
            foreach (DumpSide side in _dumpSides)
                _fieldPool.Add(side.Field);
            _dumpSides.Clear();
            _dumpStrips.Clear();
            _openings.Clear();

            if (_scannedOpenings.Count == 0)
            {
                AddDumpSide(0, _layout.DumpMinX, _layout.DumpMaxX, area);
                if (_layout.TryGetMirrorDump(_grid.Width, out int mirrorMin, out int mirrorMax))
                    AddDumpSide(0, mirrorMin, mirrorMax, area);
                return true;
            }

            // Muitas aberturas = muitos campos de navegação: fica com as mais perto da entrada.
            _openings.AddRange(_scannedOpenings);
            int entrance = _layout.EntranceX;
            _openings.Sort((a, b) => Mathf.Abs(a.x + a.y - 2 * entrance).CompareTo(Mathf.Abs(b.x + b.y - 2 * entrance)));
            if (_openings.Count > maxOpenings)
                _openings.RemoveRange(maxOpenings, _openings.Count - maxOpenings);

            GetDumpOffsets(out int gap, out int length);
            for (int i = 0; i < _openings.Count; i++)
            {
                Vector2Int opening = _openings[i];
                int leftMin = opening.x - gap - length, leftMax = opening.x - gap;
                int rightMin = opening.y + gap, rightMax = opening.y + gap + length;
                // Não despeja em cima de outra abertura (nem das que ficaram sem faixa): a terra taparia o buraco.
                foreach (Vector2Int other in _allOpenings)
                {
                    if (other.y < opening.x)
                        leftMin = Mathf.Max(leftMin, other.y + OpeningClearance + 1);
                    else if (other.x > opening.y)
                        rightMax = Mathf.Min(rightMax, other.x - OpeningClearance - 1);
                }
                AddDumpSide(i, leftMin, leftMax, area);
                AddDumpSide(i, rightMin, rightMax, area);
            }
            return true;
        }

        const int OpeningClearance = 2;

        void ScanOpenings(RectInt area, List<Vector2Int> result)
        {
            result.Clear();
            int start = -1;
            for (int x = area.xMin; x <= area.xMax; x++)
            {
                bool open = x < area.xMax && IsOpenColumn(x, area);
                if (open && start < 0)
                {
                    start = x;
                }
                else if (!open && start >= 0)
                {
                    result.Add(new Vector2Int(start, x - 1));
                    start = -1;
                }
            }
        }

        /// <summary>
        /// Boca do formigueiro: a célula do solo original está vazia e foi aberta pela colônia ou pelo ataque a ela
        /// (<see cref="PixelGrid.IsColonyOpening"/>). A covinha que a água ou a areia abrem no chão não conta: antes ela
        /// ganhava faixas de despejo e recebia o pouso dos cupins longe do formigueiro (KI-111).
        /// </summary>
        bool IsOpenColumn(int x, RectInt area)
        {
            int y = _grid.GetSurfaceY(x);
            return y >= area.yMin && y < area.yMax && _grid.IsColonyOpening(x);
        }

        /// <summary>
        /// Para buracos que ninguém viu cavar (poço do gerador, mapa desenhado, save de antes da versão 64): vira boca do
        /// formigueiro a célula vazia do solo original ligada ao ninho, à rainha ou a uma formiga por células vazias no chão
        /// (no solo original ou abaixo dele). A covinha solta da água fica de fora; a colada num túnel continua contando.
        /// </summary>
        internal void NoteConnectedOpenings()
        {
            RectInt area = _grid.Active;
            int w = _grid.Width;
            var seen = new HashSet<int>();
            var stack = new List<int>();
            void Seed(int x, int y)
            {
                if (area.Contains(new Vector2Int(x, y)) && !_grid.IsSolid(x, y) && y <= _grid.GetSurfaceY(x) && seen.Add(y * w + x))
                    stack.Add(y * w + x);
            }
            Seed(_layout.Nest.x, _layout.Nest.y);
            if (Queen != null)
                Seed(Queen.X, Queen.Y);
            foreach (Ant ant in _ants)
                Seed(ant.X, ant.Y);
            while (stack.Count > 0)
            {
                int i = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                int x = i % w, y = i / w;
                if (y == _grid.GetSurfaceY(x))
                    _grid.NoteDug(x, y);
                Seed(x + 1, y);
                Seed(x - 1, y);
                Seed(x, y + 1);
                Seed(x, y - 1);
            }
        }

        static bool SameOpenings(List<Vector2Int> a, List<Vector2Int> b)
        {
            if (a.Count != b.Count)
                return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i])
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Distância da borda da abertura até a faixa e largura da faixa, tiradas da faixa configurada em relação à
        /// entrada (que tem 1 célula de cada lado do X dela). Para a entrada, a faixa da direita (ou da esquerda) é
        /// exatamente a configurada.
        /// </summary>
        void GetDumpOffsets(out int gap, out int length)
        {
            int entrance = _layout.EntranceX;
            int near, far;
            if (_layout.DumpMinX > entrance)
            {
                near = _layout.DumpMinX - entrance;
                far = _layout.DumpMaxX - entrance;
            }
            else if (_layout.DumpMaxX < entrance)
            {
                near = entrance - _layout.DumpMaxX;
                far = entrance - _layout.DumpMinX;
            }
            else
            {
                // Faixa configurada por cima da entrada: afasta do buraco e mantém o alcance.
                near = 3;
                far = Mathf.Max(near, Mathf.Max(_layout.DumpMaxX - entrance, entrance - _layout.DumpMinX));
            }
            gap = Mathf.Max(1, near - 1);
            length = far - near;
        }

        void AddDumpSide(int group, int minX, int maxX, RectInt area)
        {
            // Fora da moldura do mapa (a borda da área ativa é Bedrock no gerador).
            minX = Mathf.Max(minX, area.xMin + 1);
            maxX = Mathf.Min(maxX, area.xMax - 2);
            if (minX > maxX)
                return;

            FlowField field;
            if (_fieldPool.Count > 0)
            {
                field = _fieldPool[_fieldPool.Count - 1];
                _fieldPool.RemoveAt(_fieldPool.Count - 1);
                field.Invalidate();
            }
            else
            {
                field = new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            }
            _dumpSides.Add(new DumpSide(group, minX, maxX, field));
            _dumpStrips.Add(new Vector2Int(minX, maxX));
        }

        /// <summary>
        /// Terra já empilhada na faixa (células sólidas contíguas acima do solo original de cada coluna) mais os pixels
        /// a caminho dela. Mede o monte real, então conta também o que escorreu ou foi compactado pela chuva.
        /// </summary>
        int DumpLoad(DumpSide side)
        {
            int load = side.InFlight;
            for (int x = side.MinX; x <= side.MaxX; x++)
            for (int y = _grid.GetSurfaceY(x) + 1; y < _grid.Height && _grid.IsSolid(x, y); y++)
                load++;
            return load;
        }

        /// <summary>
        /// Escolhe a abertura mais perto (pelo caminho) e, nela, o lado com menos terra; empate é sorteado. Lados
        /// alcançáveis vêm antes; sem nenhum alcançável, a formiga fica com um lado qualquer e vaga até abrir caminho.
        /// </summary>
        void AssignDumpSide(Ant ant)
        {
            ReleaseDumpSide(ant);
            if (_dumpSides.Count == 0)
                return;

            int group = _dumpSides[0].Group;
            int bestDistance = int.MaxValue;
            foreach (DumpSide side in _dumpSides)
            {
                int d = side.Field.Get(ant.X, ant.Y);
                if (d != FlowField.Unreachable && d < bestDistance)
                {
                    bestDistance = d;
                    group = side.Group;
                }
            }

            int chosen = -1, bestLoad = int.MaxValue, ties = 0;
            bool chosenReachable = false;
            for (int i = 0; i < _dumpSides.Count; i++)
            {
                DumpSide side = _dumpSides[i];
                if (side.Group != group)
                    continue;
                bool reachable = side.Field.Get(ant.X, ant.Y) != FlowField.Unreachable;
                if (chosenReachable && !reachable)
                    continue;
                int load = DumpLoad(side);
                if (reachable && !chosenReachable || load < bestLoad)
                {
                    chosen = i;
                    bestLoad = load;
                    ties = 1;
                    chosenReachable = reachable;
                }
                else if (load == bestLoad && _rng.Next(++ties) == 0)
                {
                    chosen = i;
                }
            }

            DumpSide target = _dumpSides[chosen];
            ant.DumpSide = chosen;
            ant.DumpTargetX = _rng.Next(target.MinX, target.MaxX + 1);
            // Conta pixels, não formigas: as cargas variam (1 a 3+ pixels) e o monte precisa equilibrar o que chega.
            ant.DumpPixels = ant.CarriedCount;
            target.InFlight += ant.DumpPixels;
        }

        void ReleaseDumpSide(Ant ant)
        {
            if (ant.DumpSide >= 0)
                _dumpSides[ant.DumpSide].InFlight -= ant.DumpPixels;
            ant.DumpSide = -1;
            ant.DumpPixels = 0;
        }

        // ---------------------------------------------------------------- rainha

        /// <summary>
        /// Acha os grupos conectados (8 direções) de células pintadas como sala da rainha e caminháveis, e fica com o
        /// maior; no empate, com o que já tem a rainha, senão o primeiro achado. Monta o campo até essa sala.
        /// </summary>
        void UpdateQueenRoom()
        {
            _previousRoomCells.Clear();
            _previousRoomCells.AddRange(_roomCells);
            _roomCells.Clear();
            _queenLabel = 0;
            if (_grid.QueenRoomCount > 0)
            {
                int w = _grid.Width;
                int queenIndex = _grid.ToIndex(Queen.X, Queen.Y);
                int firstLabel = _labelCounter + 1;
                bool bestHasQueen = false;
                RectInt area = _grid.Active;
                int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
                int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
                for (int cy = cyMin; cy <= cyMax; cy++)
                for (int cx = cxMin; cx <= cxMax; cx++)
                {
                    if (_grid.GetChunkQueenRoomCount(cx, cy) == 0)
                        continue;
                    int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift);
                    int x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                    int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift);
                    int y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                    for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        int i = y * w + x;
                        if (_roomLabel[i] >= firstLabel || !IsRoomCell(x, y, i))
                            continue;
                        int label = ++_labelCounter;
                        int size = FloodRoom(i, label, firstLabel, queenIndex, out bool hasQueen);
                        if (size > _roomCells.Count || size == _roomCells.Count && hasQueen && !bestHasQueen)
                        {
                            _queenLabel = label;
                            bestHasQueen = hasQueen;
                            _roomCells.Clear();
                            for (int n = 0; n < size; n++)
                                _roomCells.Add(_floodQueue[n]);
                        }
                    }
                }
            }
            DirtyQueenRoomRender();
        }

        /// <summary>A sala da rainha é desenhada com mais força que as outras pinturas: o render refaz os blocos onde ela mudou.</summary>
        void DirtyQueenRoomRender()
        {
            bool same = _previousRoomCells.Count == _roomCells.Count;
            for (int i = 0; same && i < _roomCells.Count; i++)
                same = _previousRoomCells[i] == _roomCells[i];
            if (same)
                return;
            int w = _grid.Width;
            for (int i = 0; i < _previousRoomCells.Count; i++)
                _grid.DirtyRender(_previousRoomCells[i] % w, _previousRoomCells[i] / w);
            for (int i = 0; i < _roomCells.Count; i++)
                _grid.DirtyRender(_roomCells[i] % w, _roomCells[i] / w);
        }

        bool IsRoomCell(int x, int y, int index) => _grid.IsQueenRoom(x, y) && _walkability.IsWalkableAt(index);

        /// <summary>Rotula o grupo de células de sala a partir de <paramref name="start"/>; as células ficam em _floodQueue[0..tamanho).</summary>
        int FloodRoom(int start, int label, int firstLabel, int queenIndex, out bool hasQueen)
        {
            int w = _grid.Width;
            int head = 0, tail = 0;
            _roomLabel[start] = label;
            _floodQueue[tail++] = start;
            hasQueen = false;
            while (head < tail)
            {
                int i = _floodQueue[head++];
                hasQueen |= i == queenIndex;
                int x = i % w, y = i / w;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + AntNavigation.Dx[k];
                    int ny = y + AntNavigation.Dy[k];
                    if (!_grid.InBounds(nx, ny))
                        continue;
                    int ni = ny * w + nx;
                    if (_roomLabel[ni] >= firstLabel || !IsRoomCell(nx, ny, ni))
                        continue;
                    _roomLabel[ni] = label;
                    _floodQueue[tail++] = ni;
                }
            }
            return tail;
        }

        /// <summary>Origem dos campos de casa: a sala inteira quando a rainha está nela (estável), senão a célula dela.</summary>
        int HomeAnchor() => QueenInRoom ? -_queenLabel : _grid.ToIndex(Queen.X, Queen.Y);

        /// <summary>
        /// Campo de casa (por qualquer célula caminhável, para voltar de fora) e região do formigueiro ligada à rainha
        /// (só túnel e sem passar por marcas de construção: as ociosas não ficam em cima da obra nem atrás dela), os
        /// dois a partir da sala da rainha, ou da célula dela fora da sala.
        /// </summary>
        void BuildHomeField()
        {
            _sources.Clear();
            if (QueenInRoom)
            {
                _sources.AddRange(_roomCells);
            }
            else if (_walkability.IsWalkable(Queen.X, Queen.Y))
            {
                _sources.Add(_grid.ToIndex(Queen.X, Queen.Y));
            }
            else
            {
                for (int k = 0; k < 8; k++)
                {
                    int x = Queen.X + AntNavigation.Dx[k];
                    int y = Queen.Y + AntNavigation.Dy[k];
                    if (_walkability.IsWalkable(x, y))
                        _sources.Add(_grid.ToIndex(x, y));
                }
            }
            UpdateField(_homeField, _sources);
            // O céu não entra na região do formigueiro: ela só muda com o túnel, as marcas ou a rainha.
            if (_pendingUnderground || _pendingMarks || _pendingQueenMoved)
                BuildColonyRegion();
            _homeAnchor = HomeAnchor();
        }

        /// <summary>
        /// Bocas do formigueiro: a célula vazia na linha do solo original (o topo do túnel) que o campo de casa alcança, ou
        /// seja, aonde a rainha chega de onde está. Só para a região do formigueiro com a rainha fora dele e sem sala.
        /// </summary>
        void AddReachableOpenings(List<int> sources)
        {
            RectInt area = _grid.Active;
            for (int x = area.xMin; x < area.xMax; x++)
            {
                int y = _grid.GetSurfaceY(x);
                if (y < area.yMin || y >= area.yMax || !_grid.IsColonyOpening(x) || _grid.IsBuildMarked(x, y))
                    continue;
                if (_homeField.Get(x, y) != FlowField.Unreachable || _homeField.Get(x, y + 1) != FlowField.Unreachable)
                    sources.Add(_grid.ToIndex(x, y));
            }
        }

        void BuildColonyRegion()
        {
            int w = _grid.Width;
            for (int n = _sources.Count - 1; n >= 0; n--)
            {
                int i = _sources[n];
                if (i / w > _grid.GetSurfaceY(i % w) || _grid.IsBuildMarked(i % w, i / w))
                    _sources.RemoveAt(n);
            }
            if (_sources.Count == 0)
            {
                // A rainha saiu do formigueiro: a região continua sendo a da sala dela, senão as vagas de adulta e os pontos do
                // berçário iam a zero (o "X/0" e as crias que sumiam, pedido do desenvolvedor em 2026-10-26). Sem sala, a região
                // fica a de antes até ela voltar.
                foreach (int i in _roomCells)
                    if (i / w <= _grid.GetSurfaceY(i % w) && !_grid.IsBuildMarked(i % w, i / w))
                        _sources.Add(i);
                // Sem sala: as bocas de túnel que a rainha alcança daqui de fora (começo do tutorial, REQ-182: ela nasce na
                // superfície, sem formigueiro, e o túnel aberto pelo Dedo e pelas formigas precisa contar).
                if (_sources.Count == 0)
                    AddReachableOpenings(_sources);
                if (_sources.Count == 0 && _colonyField.ReachedCount > 0)
                    return;
            }
            _colonyField.Build(_walkability, _sources, anthillOnly: true);
            RecountUsableSpace();
        }

        /// <summary>
        /// Passo da rainha: caça (ofensiva), cria sozinha, o trabalho da classe escolhida e, sem nada disso, a ociosidade
        /// (<see cref="QueenIdle"/>).
        /// </summary>
        void UpdateQueen(float deltaTime)
        {
            Ant queen = Queen;
            // A IA das formigas lê o papel: trabalhando, a rainha tem o da classe escolhida (no ninho, o da comum).
            QueenJobs.TryGetRole(QueenJob, out AntRole role);
            queen.Role = role;
            if (UpdateSupport(queen, deltaTime))
                return;
            // Morta: o corpo fica onde caiu até o sacrifício terminar (AntColony.QueenRevival).
            if (QueenDown)
                return;
            queen.Cooldown -= deltaTime;
            if (queen.Cooldown > 0f)
                return;

            // Ofensiva, com invasor no formigueiro, sai da sala atrás dele (volta à sala depois, pelo caminho de sempre).
            if (QueenStance == QueenStance.Offensive && _nestIntruders > 0 && HuntIntruder(queen))
                return;

            if (TickLoneQueenBrood(queen))
                return;

            if (TickQueenWork(queen))
                return;

            // No ninho, quem leva o nutriente são as formigas (seção Alimentar a rainha); ir comer na sala de nutrientes é
            // o trabalho COLETAR NUTRIENTE (decisão do desenvolvedor em 2026-10-19). Só a rainha sem nenhuma adulta ainda
            // vai comer sozinha: senão ninguém traria nutriente e a colônia travaria.
            if (_ants.Count == 0 && TryQueenEatNutrient(queen))
                return;

            QueenIdle(queen);
        }

        /// <summary>
        /// Rainha ociosa (pedido do desenvolvedor em 2026-10-21): só fica parada na sala da rainha. Com sala alcançável, vai
        /// até ela pelo caminho e, dentro, anda só pelas células da sala, com paradas de vez em quando; sem sala (ou sem
        /// caminho até ela), anda pelo formigueiro como uma formiga ociosa. Nos dois casos, só onde o corpo cabe
        /// (<see cref="QueenWanderFitting"/>).
        /// </summary>
        void QueenIdle(Ant queen)
        {
            if (QueenInRoom)
            {
                if (_rng.NextDouble() < _settings.QueenRestChance)
                    queen.Cooldown = (float)_rng.NextDouble() * _settings.QueenRestSeconds;
                else
                    QueenWanderFitting(queen, _queenLabel);
                return;
            }
            int d = _queenRoomField.Get(queen.X, queen.Y);
            if (d != FlowField.Unreachable && d > 0 && StepDownhill(queen, _queenRoomField))
                return;
            // Sem sala, a casa das formigas é a própria rainha: do lado de fora, ela volta sozinha pela abertura mais perto.
            if (IsOutdoor(queen.X, queen.Y) && StepTowardsOpening(queen))
                return;
            if (_colonyField.Get(queen.X, queen.Y) != FlowField.Unreachable)
                QueenWanderFitting(queen, 0);
            else
                WanderHome(queen);
        }

        /// <summary>
        /// Rainha ociosa andando a esmo (pedido do desenvolvedor em 2026-12-05): o desenho dela (corpo de ~5 x 2,9 células)
        /// atravessava as paredes, porque ela anda célula a célula como uma operária. Ela só pisa onde cabe, sem parede, o
        /// espaço de <see cref="ColonySettings.QueenClearance"/> (o corpo, arredondado para cima) no sentido do passo. Num ponto apertado
        /// (a porta da sala, o túnel por onde chegou), vai pelo caminho até o lugar mais perto onde cabe; sem lugar assim,
        /// fica parada. <paramref name="roomLabel"/> ≠ 0 limita à sala; 0, à região do formigueiro ligada a ela.
        /// </summary>
        void QueenWanderFitting(Ant queen, int roomLabel)
        {
            if (!QueenFitsAnyWay(queen.X, queen.Y))
            {
                int toward = QueenStepToFit(queen.X, queen.Y, roomLabel);
                if (toward >= 0)
                    MoveTo(queen, toward);
                else
                    queen.Cooldown = _settings.QueenRestSeconds;
                return;
            }

            int any = 0, forward = 0;
            Span<int> forwardMoves = stackalloc int[8];
            for (int k = 0; k < 8; k++)
            {
                int dx = AntNavigation.Dx[k], dy = AntNavigation.Dy[k];
                int nx = queen.X + dx, ny = queen.Y + dy;
                if (!IsQueenStep(nx, ny, roomLabel))
                    continue;
                // De lado o corpo fica deitado; na vertical, em pé; na diagonal precisa dos dois.
                if ((dx != 0 && !QueenFits(nx, ny, horizontal: true)) || (dy != 0 && !QueenFits(nx, ny, horizontal: false)))
                    continue;
                _candidates[any++] = k;
                if (dx == queen.FacingX)
                    forwardMoves[forward++] = k;
            }
            if (any == 0)
            {
                queen.Cooldown = _settings.QueenRestSeconds;
                return;
            }
            MoveTo(queen, forward > 0 && _rng.NextDouble() < 0.85 ? forwardMoves[_rng.Next(forward)] : _candidates[_rng.Next(any)]);
        }

        bool IsQueenStep(int x, int y, int roomLabel) =>
            AntNavigation.IsWalkable(_grid, x, y) &&
            (roomLabel != 0 ? _roomLabel[_grid.ToIndex(x, y)] == roomLabel : _colonyField.Get(x, y) != FlowField.Unreachable);

        /// <summary>Teto da busca do lugar onde a rainha cabe (células visitadas por passo enquanto ela está apertada).</summary>
        const int QueenFitSearchLimit = 4000;

        int[] _queenSeen;
        int[] _queenFirst;
        int _queenStamp;
        readonly Queue<int> _queenQueue = new Queue<int>();

        /// <summary>
        /// Busca em largura, pelas células onde a rainha pode pisar, a mais perto onde o corpo cabe; devolve a direção do
        /// primeiro passo até ela, ou -1 sem nenhuma até <see cref="QueenFitSearchLimit"/>.
        /// </summary>
        int QueenStepToFit(int x, int y, int roomLabel)
        {
            int count = _grid.Width * _grid.Height;
            if (_queenSeen == null || _queenSeen.Length != count)
            {
                _queenSeen = new int[count];
                _queenFirst = new int[count];
                _queenStamp = 0;
            }
            if (++_queenStamp == int.MaxValue)
            {
                Array.Clear(_queenSeen, 0, count);
                _queenStamp = 1;
            }
            _queenQueue.Clear();
            int start = _grid.ToIndex(x, y);
            _queenSeen[start] = _queenStamp;
            _queenFirst[start] = -1;
            _queenQueue.Enqueue(start);
            int visited = 0;
            while (_queenQueue.Count > 0 && visited++ < QueenFitSearchLimit)
            {
                int index = _queenQueue.Dequeue();
                int cx = index % _grid.Width, cy = index / _grid.Width;
                if (index != start && QueenFitsAnyWay(cx, cy))
                    return _queenFirst[index];
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + AntNavigation.Dx[k], ny = cy + AntNavigation.Dy[k];
                    if (!IsQueenStep(nx, ny, roomLabel))
                        continue;
                    int next = _grid.ToIndex(nx, ny);
                    if (_queenSeen[next] == _queenStamp)
                        continue;
                    _queenSeen[next] = _queenStamp;
                    _queenFirst[next] = index == start ? k : _queenFirst[index];
                    _queenQueue.Enqueue(next);
                }
            }
            return -1;
        }

        bool QueenFitsAnyWay(int x, int y) => QueenFits(x, y, horizontal: true) || QueenFits(x, y, horizontal: false);

        /// <summary>O retângulo do espaço livre da rainha centrado em (x, y) não tem parede nem sai do mapa.</summary>
        bool QueenFits(int x, int y, bool horizontal)
        {
            Vector2Int size = _settings.QueenClearance;
            int w = horizontal ? size.x : size.y, h = horizontal ? size.y : size.x;
            int x0 = x - w / 2, y0 = y - h / 2;
            for (int cy = y0; cy < y0 + h; cy++)
            for (int cx = x0; cx < x0 + w; cx++)
                if (!_grid.InBounds(cx, cy) || _grid.IsSolid(cx, cy))
                    return false;
            return true;
        }

        /// <summary>Um passo rumo à abertura do formigueiro mais perto (o meio dela, na superfície); <c>false</c> sem abertura ou sem passo.</summary>
        bool StepTowardsOpening(Ant ant)
        {
            int bestX = -1, best = int.MaxValue;
            foreach (Vector2Int opening in _openings)
            {
                int x = (opening.x + opening.y) / 2;
                int distance = Mathf.Abs(x - ant.X);
                if (distance < best)
                {
                    best = distance;
                    bestX = x;
                }
            }
            return bestX >= 0 && StepTowardsCell(ant, bestX, _grid.GetSurfaceY(bestX), keepQueenRoom: false);
        }

        /// <summary>
        /// Rainha sozinha no formigueiro: leva o ovo que pôs ao berçário e cuida dele (pedido do desenvolvedor em 2026-10-18).
        /// Com formigas de volta, termina o que já carrega e deixa o cuidado para elas. Devolve true se o passo foi gasto nisso.
        /// </summary>
        bool TickLoneQueenBrood(Ant queen)
        {
            // Trabalhando como uma classe, com adultas na colônia, o berçário dela segue a IA do papel (TickQueenWork).
            if (QueenJob != QueenJob.Nest && _ants.Count > 0)
                return false;
            switch (queen.State)
            {
                case AntState.FetchingEgg:
                    UpdateFetchingEgg(queen);
                    return true;
                case AntState.CarryingEgg:
                    UpdateCarryingEgg(queen);
                    return true;
                case AntState.MovingBrood:
                    UpdateMovingBrood(queen);
                    return true;
                case AntState.FeedingBrood:
                    UpdateFeedingBrood(queen);
                    return true;
                case AntState.Treating:
                    UpdateTreating(queen);
                    return true;
                case AntState.Tending:
                    if (_ants.Count > 0)
                        Leave(queen, ref _nursery);
                    else if (!QuitStoppedSection(queen))
                        UpdateTending(queen);
                    return true;
            }
            if (_ants.Count > 0)
                return false;
            return TryStartEggFetch(queen) || TryStartCare(queen);
        }

        // ---------------------------------------------------------------- comportamento

        /// <summary>
        /// Soterrada, sobe até achar espaço; sem apoio, se agarra ou cai. Devolve true se o passo foi gasto nisso.
        /// </summary>
        bool UpdateSupport(Ant ant, float deltaTime)
        {
            // Material granular pode cair por cima da formiga: ela sobe até achar espaço.
            // (Planta marcada é sólida mas caminhável: a formiga fica dentro dela.)
            if (_grid.IsSolid(ant.X, ant.Y) && !AntNavigation.IsWalkable(_grid, ant.X, ant.Y))
            {
                // A rainha e o corpo dos cupins (velocidade própria) seguem sendo empurrados para cima; as formigas ficam presas sem colisão.
                if (ReferenceEquals(ant, Queen) || ant.SpeedOverride > 0f)
                {
                    PushOutOfSolid(ant);
                }
                else
                {
                    if (!ant.Buried)
                        Bury(ant);
                    return true;
                }
            }
            else if (ant.Buried)
            {
                SetBuried(ant, false); // o espaço em volta abriu: volta a andar
                ReleaseRescue(ant);
            }

            // Perdeu o apoio (ex.: cavou o próprio piso): agarra a superfície vizinha se houver;
            // só cai, uma célula por passo, quando não há nada ao alcance.
            if (AntNavigation.IsWalkable(_grid, ant.X, ant.Y))
                return false;
            if (TryCling(ant))
                return true;
            if (!_grid.IsSolid(ant.X, ant.Y - 1))
            {
                BeginMove(ant, deltaTime);
                ant.Y--;
            }
            return true;
        }

        void StepAnt(Ant ant, float deltaTime)
        {
            // Escolhida para o sacrifício da rainha: nada mais importa (nem a luta).
            if (ant.Sacrificing)
            {
                StepSacrifice(ant, deltaTime);
                return;
            }
            // Em cima do bicho-pau (REQ-132) ela está fora da grade: sem apoio, soterramento nem trabalho.
            if (ant.OnStickInsect)
            {
                UpdateStickInsectRider(ant, deltaTime);
                return;
            }
            if (UpdateSupport(ant, deltaTime))
                return;

            // Cupim no chão: as guerreiras (soldado, cuspideira) largam o trabalho na hora e vão caçá-lo; as demais seguem
            // trabalhando e só lutam quando um cupim as morde. Com cupim dentro do formigueiro, todas largam o trabalho e vão atrás dele (pedido do desenvolvedor
            // em 2026-10-18).
            if (ant.State != AntState.Fighting && !(ant.State == AntState.Studying && !IsUnderAttack(ant)) &&
                (_groundTermites > 0 && (AntRoles.IsWarrior(ant.Role) || _nestIntruders > 0 || IsUnderAttack(ant)) ||
                 PostingFor(ant.Role) || StickInsectCalls(ant) || CaterpillarCalls(ant) || EarthwormCalls(ant)))
                InterruptForCombat(ant);

            ant.Cooldown -= deltaTime * WhipRate(ant);
            if (ant.AssistOf != null && ant.State == AntState.Digging)
                UpdateAssist(ant, deltaTime);
            if (ant.HitCell >= 0)
                UpdateHits(ant);
            if (ant.Cooldown > 0f)
                return;

            // Seção desligada (ou acima do limite) no painel da colônia: quem só cuida sai na hora.
            if (QuitStoppedSection(ant))
                return;
            // Chamada para a Escola (REQ-112): o cuidado é largado na hora; o resto ela termina antes de ir.
            if (LeaveCareForSchool(ant))
                return;
            RunState(ant);
        }

        /// <summary>Um passo do estado da formiga (já com apoio e sem espera); ociosa, escolhe o que fazer.</summary>
        void RunState(Ant ant)
        {
            switch (ant.State)
            {
                case AntState.Fighting:
                    UpdateFighting(ant);
                    break;
                case AntState.Rescuing:
                    UpdateRescuing(ant);
                    break;
                case AntState.Dismembering:
                    UpdateDismembering(ant);
                    break;
                case AntState.CarryingWaste:
                    UpdateCarryingWaste(ant);
                    break;
                case AntState.CarryingCorpse:
                    UpdateCarryingCorpse(ant);
                    break;
                case AntState.CarryingAntCorpse:
                    UpdateCarryingAntCorpse(ant);
                    break;
                case AntState.CuttingPrey:
                    UpdateCuttingPrey(ant);
                    break;
                case AntState.CarryingPreyPiece:
                    UpdateCarryingPreyPiece(ant);
                    break;
                case AntState.TakingStored:
                    UpdateTaking(ant);
                    break;
                case AntState.Carrying:
                    if (ant.StoreTarget != StorageKind.None)
                        UpdateStocking(ant);
                    else if (CellMaterials.IsPlant(ant.Carried))
                        UpdateStoring(ant);
                    else
                        UpdateCarrying(ant);
                    break;
                case AntState.Fetching:
                    UpdateFetching(ant);
                    break;
                case AntState.Delivering:
                    UpdateDelivering(ant);
                    break;
                case AntState.FetchingEgg:
                    UpdateFetchingEgg(ant);
                    break;
                case AntState.CarryingEgg:
                    UpdateCarryingEgg(ant);
                    break;
                case AntState.Tending:
                    UpdateTending(ant);
                    break;
                case AntState.MovingBrood:
                    UpdateMovingBrood(ant);
                    break;
                case AntState.FeedingBrood:
                    UpdateFeedingBrood(ant);
                    break;
                case AntState.Treating:
                    UpdateTreating(ant);
                    break;
                case AntState.TendingLeaves:
                    UpdateTendingLeaves(ant);
                    break;
                case AntState.TendingCorpse:
                    UpdateTendingCorpse(ant);
                    break;
                case AntState.Studying:
                    UpdateStudying(ant);
                    break;
                case AntState.Teaching:
                    UpdateTeaching(ant);
                    break;
                case AntState.Gardening:
                    UpdateGardening(ant);
                    break;
                case AntState.TendingDew:
                    UpdateTendingDew(ant);
                    break;
                case AntState.FeedingAphid:
                    UpdateFeedingAphid(ant);
                    break;
                case AntState.Repairing:
                    UpdateRepairing(ant);
                    break;
                case AntState.Fortifying:
                    UpdateFortifying(ant);
                    break;
                case AntState.TendingFurnace:
                    UpdateTendingFurnace(ant);
                    break;
                case AntState.TendingAnvil:
                    UpdateTendingAnvil(ant);
                    break;
                case AntState.TendingStove:
                    UpdateTendingStove(ant);
                    break;
                case AntState.TendingBed:
                    UpdateTendingBed(ant);
                    break;
                case AntState.TendingCrib:
                    UpdateTendingCrib(ant);
                    break;
                case AntState.TendingDesk:
                    UpdateTendingDesk(ant);
                    break;
                case AntState.TendingStall:
                    UpdateTendingStall(ant);
                    break;
                case AntState.Cooking:
                    UpdateCooking(ant);
                    break;
                case AntState.Forging:
                    UpdateForging(ant);
                    break;
                case AntState.TendingAphid:
                    UpdateTendingAphid(ant);
                    break;
                case AntState.BringingSoil:
                    UpdateBringingSoil(ant);
                    break;
                case AntState.FetchingSoil:
                    UpdateFetchingSoil(ant);
                    break;
                case AntState.GatheringSoil:
                    FinishSoilGather(ant);
                    break;
                case AntState.FetchingWater:
                    UpdateFetchingWater(ant);
                    break;
                case AntState.CarryingWater:
                    if (ant.StoreTarget == StorageKind.Water)
                        UpdateStocking(ant);
                    else
                        UpdateCarryingWater(ant);
                    break;
                case AntState.Digging:
                    FinishDig(ant);
                    break;
                case AntState.Gathering:
                    FinishGather(ant);
                    break;
                case AntState.Hauling:
                    UpdateHauling(ant);
                    break;
                case AntState.Placing:
                    FinishPlace(ant);
                    break;
                default:
                    _seekKept = false;
                    _errandKept = false;
                    UpdateIdle(ant);
                    // Foi fazer outra coisa (ovo, cuidado, nutriente...): a reserva e o pedido ficam livres para as outras.
                    if (!_seekKept)
                        ant.ClearSeek();
                    if (!_errandKept)
                        ant.Errand = AntErrand.None;
                    break;
            }
        }

        /// <summary>Até onde (em passos do campo de escavação) uma formiga com a mão não cheia vai buscar mais um pixel antes de entregar.</summary>
        const int LoadedSeekRange = 4;
        // Com planta na mão: o pedaço cortado cai do alto da planta (REQ-079, teste de Costas fortes).
        const int LoadedPlantSeekRange = 12;

        /// <summary>
        /// Sino do HUD: "volte para o formigueiro". As formigas terminam o que têm nas mãos e depois só vagam pelo formigueiro,
        /// sem começar trabalho novo; a cuidadora segue no berçário e os soldados seguem lutando. Não vai para o save.
        /// </summary>
        public bool Recalled { get; set; }

        void UpdateIdle(Ant ant)
        {
            // Chamada para a Escola (REQ-112): de mãos vazias, vai antes de qualquer trabalho (o sino não a segura).
            if (TryGoToSchool(ant))
                return;

            if (Recalled && ant.CarriedCount == 0 && ant.Role != AntRole.Nurse)
            {
                ant.ActingAsWorker = false;
                _idleStroll = true;
                WanderHome(ant);
                _idleStroll = false;
                return;
            }

            // Mão com pixels e sem alvo ao alcance: procura mais um perto; senão entrega o que tem (seguindo o trabalho
            // em que pegou a carga, do papel ou da comum).
            if (ant.CarriedCount > 0)
            {
                UpdateLoadedIdle(ant);
                return;
            }

            // De mão vazia, decide de novo a cada passo, sempre começando pelo trabalho do próprio papel.
            ant.ActingAsWorker = false;
            ant.SecondFunction = -1;

            // A operária comum não tem trabalho "do papel": fora o resgate e o equipamento, ela segue a fila do Trabalho do
            // painel (REQ-193) e só depois a ordem fixa (o que a fila não cobre; nela, a fila dos Depósitos no lugar do
            // abastecimento).
            Mark(5);
            if (ant.Role == AntRole.Worker && (TryStartRescue(ant) || TryStartEquip(ant) || TrySecondFunction(ant)))
                return;

            Mark(1);
            if (TryTaskWork(ant))
                return;

            // Sem trabalho do papel (soldado sem combate, cortadeira sem corte...), faz o da comum (pedido do
            // desenvolvedor em 2026-10-19). Velocidade, carga, vida e ritmos continuam os do papel. Antes da ordem fixa da
            // comum, segue a fila do Trabalho do painel (KI-033; REQ-193).
            if (ant.Role != AntRole.Worker)
            {
                ant.ActingAsWorker = true;
                Mark(2);
                if (TrySecondFunction(ant))
                    return;
                Mark(3);
                if (TryTaskWork(ant))
                    return;
                ant.ActingAsWorker = false;
            }

            Mark(4);
            IdleStroll(ant);
        }

        /// <summary>Verdadeiro só durante o passo de quem vaga sem trabalho: <see cref="SpeedOf"/> aplica o ritmo ocioso.</summary>
        bool _idleStroll;

        /// <summary>Sem trabalho nenhum: vaga (a rainha, pela sala) mais devagar (<see cref="ColonySettings.IdleSpeedRate"/>, desde 2026-10-21).</summary>
        void IdleStroll(Ant ant)
        {
            _idleStroll = true;
            if (ant == Queen)
                QueenIdle(ant);
            else
                WanderHome(ant);
            _idleStroll = false;
        }

        /// <summary>
        /// Começa (ou segue) o trabalho que <see cref="Ant.TaskRole"/> faz, na ordem de prioridade dele. <c>false</c> = nada
        /// a fazer para esse papel agora. As seções desligadas ou cheias no painel da colônia ficam de fora (cada TryStart*
        /// confere a sua).
        /// </summary>
        bool TryTaskWork(Ant ant)
        {
            AntRole role = ant.TaskRole;

            // Soterrada por perto: com O3, a operária ociosa vai tirá-la antes de tudo.
            Mark(10);
            if (role == AntRole.Worker && TryStartRescue(ant))
                return true;

            // Sem o equipamento do papel, busca no armazém antes de trabalhar (documento 45).
            if (TryStartEquip(ant))
                return true;

            // As guerreiras só lutam: fora do ataque, tiram as partes dos cupins mortos.
            if (AntRoles.IsWarrior(role))
                return TryStartDismember(ant) || TryStartPrey(ant);

            // A lixeira vive dos resíduos: corpos de cupim, o cuidado dos pontos de decomposição (logo depois de desmontar,
            // senão ela nunca chega a eles numa colônia cheia; o limite de lixeiras por ponto deixa as demais carregando),
            // itens soltos (as folhas dos restos, a água e a areia que a área devolve) e a terra que a área de terra → água
            // pede. Sem nada disso, faz o trabalho da comum.
            Mark(11);
            if (role == AntRole.Midden)
                return TryStartDismember(ant) || TryStartPrey(ant) || TryStartCorpseCare(ant) || TryStartLoose(ant) || TryStartWasteRestock(ant) ||
                       TryStartLeafRoomSupply(ant) || TryStartSoilRoomSupply(ant) || TryStartCare(ant);

            // A fazendeira vive na fazenda de pulgões: enche os cochos e ordenha. Sem nada disso, faz o trabalho da comum.
            Mark(28);
            if (AntRoles.Farms(role))
                return TryFarmWork(ant);

            // Fundidora e ferreira (REQ-114): o trabalho delas está em AntColony.Workshop.cs. Sem nada disso, fazem o da comum.
            if (role == AntRole.Smelter)
                return TrySmelterWork(ant);
            if (role == AntRole.Smith)
                return TrySmithWork(ant);
            // Cozinheira (REQ-117): cozinha, carrega e constrói as estações da cozinha. Sem nada disso, faz o trabalho da comum.
            if (role == AntRole.Cook)
                return TryCookWork(ant);
            // Médica (REQ-143): dá as doses às formigas nas camas do hospital. Sem isso, faz o trabalho da comum (levar os
            // corpos ela faz como quem retira corpos, antes disto).
            if (role == AntRole.Medic)
                return TryMedicWork(ant);

            // A carregadora vive do estoque (pedido do desenvolvedor em 2026-10-21): primeiro abastece os depósitos, depois
            // entrega o que está neles. Sem nada disso, faz o trabalho da comum (segunda função).
            Mark(27);
            if (role == AntRole.Carrier)
                return TryStockWork(ant) || TryDeliverFromStock(ant);

            // A cortadeira corta e recolhe o pedaço caído (pedido do desenvolvedor em 2026-10-25): o pedaço no chão vem antes
            // de cortar outro, porque ele já conta como planta esperando (CutWanted). Buscar nutriente, cavar e construir são
            // das outras.
            Mark(12);
            if (AntRoles.CutsFirst(role))
            {
                if (TryGatherFallen(ant))
                    return true;
                Mark(8);
                return TryCutterWork(ant);
            }

            // Construção primeiro (pedido do desenvolvedor em 2026-10-22): a obra marcada e o reboco das salas pintadas são
            // escolhas pontuais do jogador; cuidado, ovo, rega, comida da rainha e o abastecimento automático vêm depois.
            // Só a comum (e quem age como ela): a escavadora cava antes de construir, cuidadora e jardineira ficam no papel.
            // O reparo dos blocos marcados vale tanto quanto a obra e vem logo antes dela (pedido do desenvolvedor em 2026-10-28).
            Mark(22);
            if (role == AntRole.Worker && TryStartRepairWork(ant))
                return true;
            // A fortificação (REQ-104) vem junto do reparo: as duas protegem o que já foi construído.
            if (role == AntRole.Worker && TryStartFortifyWork(ant))
                return true;
            if (role == AntRole.Worker && _hasSite && TryBuildWork(ant))
                return true;
            // A comum também constrói os fornos (obra) e, sem fundidora na colônia, tira as barras e carrega os fornos
            // (decisão do desenvolvedor em 2026-12-05, documento 51).
            if (role == AntRole.Worker && TryStartFurnaceWork(ant, load: !HasRole(AntRole.Smelter), build: true))
                return true;
            // A comum constrói as bigornas (obra); carregar, forjar e tirar o equipamento são só da ferreira (documento 51).
            if (role == AntRole.Worker && TryStartAnvilWork(ant, load: false, build: true))
                return true;
            // A comum também trabalha na cozinha (pedido do desenvolvedor em 2026-12-05): constrói, carrega e cozinha.
            if (role == AntRole.Worker && TryCookWork(ant))
                return true;
            // A comum constrói as camas do hospital (pedido do desenvolvedor em 2026-12-07), como as estações da cozinha.
            if (role == AntRole.Worker && TryStartBedWork(ant))
                return true;
            // E as baias da fazenda de pulgões (REQ-196, etapa 3), como as carteiras e os berços.
            if (role == AntRole.Worker && TryStartStallWork(ant))
                return true;
            // A comum também abastece a fundição com o minério e a serapilheira dos depósitos.
            if (role == AntRole.Worker && TryStartWorkshopSupply(ant))
                return true;

            // Ovo vem antes de tudo; a escavadora não leva ovo nem nutriente, ela prioriza as obras.
            // A especialista (cuidadora, jardineira) vai à região antes de tudo; a comum, logo depois do ovo e antes das obras.
            bool specialist = role == AntRole.Nurse || role == AntRole.Gardener;
            Mark(13);
            // A cuidadora busca o ovo da rainha antes de cuidar do berçário (pedido do desenvolvedor em 2026-10-26).
            if (role == AntRole.Nurse && TryStartEggFetch(ant))
                return true;
            if (specialist && TryStartCare(ant))
                return true;
            // A cuidadora constrói os berços (REQ-196) quando não há cria a cuidar.
            if (role == AntRole.Nurse && TryStartCribWork(ant))
                return true;
            // E as carteiras da Escola (REQ-196, etapa 2), depois dos berços.
            if (role == AntRole.Nurse && TryStartDeskWork(ant))
                return true;

            Mark(14);
            if (AntRoles.CarriesEggs(role) && TryStartEggFetch(ant))
                return true;
            // A comum também constrói os berços, logo depois do ovo: sem berço pronto a rainha não põe (REQ-196).
            if (role == AntRole.Worker && TryStartCribWork(ant))
                return true;
            if (role == AntRole.Worker && TryStartDeskWork(ant))
                return true;

            Mark(15);
            if (!specialist && TryStartCare(ant))
                return true;

            // A cuidadora vive no berçário: sem cria para cuidar nem ovo para levar, não tem trabalho do papel.
            if (role == AntRole.Nurse)
                return false;

            // Regar vem logo depois do cuidado: canteiro com planta parado sem água segura a produção. Com depósito, quem
            // trabalha na sala de nutrientes busca nele a água e a planta dos canteiros.
            Mark(16);
            if (TryStartGardenSupply(ant) || TryStartLeafRoomSupply(ant) || AntRoles.CarriesWater(role) && TryStartWaterFetch(ant))
                return true;

            // Com depósito de alimentos, a folha da sala Gotas de Orvalho vem de lá (a de fora vai ao depósito).
            Mark(17);
            if (TryStartPlantFromDepot(ant))
                return true;

            Mark(18);
            if (role == AntRole.Gardener)
            {
                if (_grid.NutrientCount > 0 && TryStartFetch(ant))
                    return true;
                if (TryStartWaterStock(ant))
                    return true;
                // Terra fofa da pilha de fora para os canteiros novos e o teto da sala Gotas de Orvalho e, depois dela, a
                // folha cortada da planta. Montar canteiro é da jardineira: sem isso ela ficava "sem trabalho do papel" com
                // canteiro esperando terra e ia cavar pela segunda função (relato de 2026-10-26).
                if (TryStartSoilFetch(ant))
                    return true;
                if (_dewLeafSpots > 0 && !_harvestPaused && TryCutWork(ant))
                    return true;
                // Sala pronta e sem mais o que fazer: fica ao lado da queda das gotas, acelerando-as.
                return TryStartDewCare(ant);
            }

            // Corpos de cupim: a comum e a carregadora os desmembram antes de buscar nutriente (as folhas viram planta).
            Mark(19);
            if (TryStartDismember(ant) || TryStartPrey(ant))
                return true;

            Mark(20);
            if (AntRoles.FetchesNutrients(role) && _grid.NutrientCount > 0 && TryStartFetch(ant))
                return true;
            // Cogumelo luminoso como nutriente, com a rainha ligada na lista do cogumelo (2026-12-09).
            if (AntRoles.FetchesNutrients(role) && TryStartMushroomFeed(ant))
                return true;

            // Bloco que o dedo quebrou: guardar o que já está solto vem antes de cavar outro (pedido de 2026-12-03).
            Mark(21);
            if (TryStartLooseBlock(ant))
                return true;
            // O campo de escavação leva a terra e também à folha solta e à grama marcadas; cada alvo pede a própria seção
            // (TargetSectionAllows): a Escavação no limite não impede a coleta (relato de 2026-10-25).
            if (_grid.MarkedCount > 0 && DigFieldSectionsAllow(ant))
            {
                // Rocha marcada: só a escavadora com E2, e ela vai à pedra antes da terra da mesma trilha (a que já
                // reservou terra termina de buscá-la antes).
                bool seekingSoil = ant.SeekTarget >= 0 && !ant.SeekRock;
                if (RockOpen && CanBreakRock(ant) &&!seekingSoil && SectionAllows(WorkSection.Dig, ant) &&
                    SeekWork(ant, _rockField, rock: true, FlowField.Unreachable))
                    return true;
                // Só bloco livre: o bloco que outra já solta (mutirão) fica para o fim da lista, depois das outras tarefas.
                // Quem já saiu para ajudar num bloco segue até ele.
                _seekAssist = ant.SeekTarget >= 0 && !ant.SeekRock && _claimed.Contains(ant.SeekTarget);
                bool seeking = SeekWork(ant, _digField, rock: false, FlowField.Unreachable);
                _seekAssist = true;
                if (seeking)
                    return true;
            }

            Mark(23);
            if (_hasSite && TryBuildWork(ant))
                return true;
            // Marca de cogumelo luminoso: o cogumelo vem dos pulgões (depósito de construção ou solto na fazenda).
            if (TryStartMushroomWork(ant))
                return true;
            // Marca do pincel Reparar: areia do depósito de areia (ou solta) para os blocos com dano.
            if (TryStartRepairWork(ant))
                return true;
            // Marca do pincel Fortificar: terra, pedra ou barra para as paredes marcadas.
            if (TryStartFortifyWork(ant))
                return true;

            // Abastecer os depósitos na prioridade da aba Depósitos (REQ-193: itens soltos do tipo, água do mapa, terra da
            // pilha, sala de resíduos e nutrientes) e, por último, os itens soltos sem linha na aba (forja, armazéns). Fica
            // aqui, depois da obra, e não logo depois da fila do Trabalho: no primeiro passo depois de surgir uma marca, a
            // demanda das seções ainda é a da rodada anterior, e a terra solta ia ao depósito em vez da parede marcada.
            Mark(24);
            if (TryDepotQueue(ant) || TryStartLoose(ant))
                return true;

            // Sem mais nada a fazer, a que também corta (comum, carregadora) vai à planta-alvo.
            // Sem terra cavada chegando, a terra fofa dos canteiros vem da pilha de fora (antes de cortar: sem canteiro, a
            // colheita fica pausada).
            // Depois do depósito de construção (que só chama formigas para as vagas dele): no modo terra → água, as demais
            // levam terra da pilha de fora para a área de resíduos.
            Mark(25);
            if (TryStartSoilFetch(ant) || TryStartPileRestock(ant) || TryStartSoilRoomSupply(ant))
                return true;

            Mark(26);
            if (AntRoles.Harvests(role) && TryCutWork(ant))
                return true;

            // Por último, com a frente de escavação mais perto lotada e nenhuma outra tarefa livre: o próximo alvo marcado
            // livre, mais longe (outra frente, folha solta, grama do chão).
            Mark(6);
            if (TrySeekFreeWork(ant))
                return true;

            // Nada livre em lugar nenhum: ajuda quem está soltando um bloco (mutirão).
            Mark(7);
            return _grid.MarkedCount > 0 && DigFieldSectionsAllow(ant) &&
                   SeekWork(ant, _digField, rock: false, FlowField.Unreachable);
        }

        /// <summary>A formiga pode pegar algum alvo do campo de escavação: terra pela Escavação ou folha pela Coleta.</summary>
        bool DigFieldSectionsAllow(Ant ant) => SectionAllows(WorkSection.Dig, ant) || SectionAllows(WorkSection.Harvest, ant);

        /// <summary>
        /// A seção do alvo do campo de escavação deixa a formiga pegá-lo: folha solta e grama do chão são da Coleta; terra,
        /// areia e o resto que se cava, da Escavação.
        /// </summary>
        bool TargetSectionAllows(Ant ant, int x, int y) =>
            SectionAllows(IsLeafPickAt(x, y) ? WorkSection.Harvest : WorkSection.Dig, ant);

        /// <summary>
        /// Uma formiga emprestada ao trabalho da comum (<see cref="Ant.ActingAsWorker"/>) presa num cuidado contínuo
        /// (berçário, sala de nutrientes) larga-o quando o próprio papel volta a ter trabalho. Só cobre os papéis cujo
        /// trabalho dá para ver sem tentar: o soldado sai pelo combate; a carregadora volta quando há estoque a abastecer ou a
        /// entregar aos canteiros.
        /// </summary>
        bool RoleWorkWaiting(Ant ant)
        {
            if (!ant.ActingAsWorker)
                return false;
            switch (ant.Role)
            {
                case AntRole.Cutter:
                    return _gardenTarget >= 0 && !_harvestPaused && CutWanted && Work.IsEnabled(WorkSection.Harvest);
                case AntRole.Digger:
                    return _grid.MarkedCount > 0 && Work.IsEnabled(WorkSection.Dig) || _hasSite && Work.IsEnabled(WorkSection.Build);
                case AntRole.Nurse:
                    return (_nursery.Blocks > 0 && _nursery.Specialists < Desired(_nursery.Blocks) ||
                            _school.Blocks > 0 && _school.Specialists < Desired(_school.Blocks)) && Work.IsEnabled(WorkSection.Nursery) ||
                           CribWorkWaiting && Work.IsEnabled(WorkSection.Cribs) || DeskWorkWaiting && Work.IsEnabled(WorkSection.Desks);

                case AntRole.Gardener:
                    return _garden.Blocks > 0 && _garden.Specialists < Desired(_garden.Blocks) && Work.IsEnabled(WorkSection.Garden);
                case AntRole.Midden:
                    return _leafCare.Blocks > 0 && _leafCare.Specialists < Desired(_leafCare.Blocks) && Work.IsEnabled(WorkSection.WasteRoom);
                case AntRole.Carrier:
                    return LooseWanted > 0 || BlockRestockWanted && PileHasRoom || GardenSupplyOpen || StoveLoadWaiting ||
                           (!_soilSandIdle || !_soilWaterIdle) && Work.IsEnabled(WorkSection.WasteRoom);
                case AntRole.Farmer:
                    return FarmWorkWaiting;
                case AntRole.Smelter:
                    return SmelterWorkWaiting;
                case AntRole.Smith:
                    return AnvilWorkWaiting;
                case AntRole.Cook:
                    return StoveWorkWaiting;
                case AntRole.Medic:
                    return MedicWorkWaiting;
                default:
                    return false;
            }
        }

        void UpdateLoadedIdle(Ant ant)
        {
            // Com planta na mão o alcance é maior: o pedaço cortado cai do alto da planta, mais longe que as 4 células da terra.
            int range = CellMaterials.IsPlant(ant.Carried) ? LoadedPlantSeekRange : LoadedSeekRange;
            if (ant.CarriedCount < LoadCapacity(ant) && ant.Carried != CellMaterial.Rock &&
                (SeekWork(ant, _digField, rock: false, range) && ResetLoadWait(ant) || TryCutMore(ant)))
                return;
            StartDelivery(ant);
        }

        /// <summary>
        /// Colhendo com a mão ainda não cheia: corta mais um pedaço da planta-alvo em vez de entregar (o pedaço cai e a formiga
        /// o pega no passo seguinte, pelo campo de escavação). Sem isto a viagem saía quase sempre com uma folha, porque cortar
        /// só acontecia com a mão vazia e o pedaço cortado cai longe dos outros (achado pelo teste de comportamento de Costas
        /// fortes, REQ-079). Só perto da planta e enquanto a colheita ainda pede planta; sem pedaço livre agora, espera um
        /// pouco na planta (<see cref="Ant.LoadWaitUntil"/>).
        /// </summary>
        bool TryCutMore(Ant ant)
        {
            if (!CellMaterials.IsPlant(ant.Carried) || _gardenTarget < 0 || _harvestPaused || !SectionAllows(WorkSection.Harvest, ant))
                return false;
            if (ant.Errand != AntErrand.Cut && !CutWanted)
                return false;
            // Em cima da própria planta o campo de corte não alcança a formiga; o corte só precisa do pixel encostado nela.
            if ((IsNearPlant(ant) || _gardenField.Get(ant.X, ant.Y) == 0) && TryStartDig(ant, cutting: true))
            {
                ant.LoadWaitUntil = 0f;
                TakeErrand(ant, AntErrand.Cut);
                return true;
            }
            int d = _gardenField.Get(ant.X, ant.Y);
            bool acted = d != FlowField.Unreachable && d > 0 && d <= LoadedPlantSeekRange && StepDownhill(ant, _gardenField);
            if (acted)
            {
                ant.LoadWaitUntil = 0f;
                TakeErrand(ant, AntErrand.Cut);
                return true;
            }
            // Na planta, sem pedaço livre agora (outra formiga reservou o único pixel da linha, ou o pedaço cortado ainda está
            // caindo): espera um pouco, no máximo o tempo de cortar dois pedaços, em vez de sair com a mão pela metade.
            if (!IsNearPlant(ant, LoadedPlantMargin))
                return false;
            if (ant.LoadWaitUntil <= 0f)
                ant.LoadWaitUntil = SimulationTime + 2f * PlantCutSeconds(ant);
            if (SimulationTime >= ant.LoadWaitUntil)
                return false;
            Hold(ant);
            TakeErrand(ant, AntErrand.Cut);
            return true;
        }

        static bool ResetLoadWait(Ant ant)
        {
            ant.LoadWaitUntil = 0f;
            return true;
        }

        /// <summary>Tempo que a formiga leva para cortar um pedaço da planta-alvo (o mesmo cálculo de <see cref="BeginDig"/>).</summary>
        float PlantCutSeconds(Ant ant) =>
            CellMaterials.DigSeconds(CellMaterial.PlantGrass) * _settings.DigTimeMultiplier * WorkTimeFactor(ant, CellMaterial.PlantGrass);

        // A formiga ociosa seguiu com o pedido aceito neste passo (UpdateAnt larga o de quem foi fazer outra coisa).
        bool _errandKept;

        /// <summary>
        /// Registra que a formiga atende <paramref name="errand"/>: na primeira vez, já conta para o pedido neste mesmo
        /// passo, para as formigas que decidem depois dela verem o pedido atendido.
        /// </summary>
        void TakeErrand(Ant ant, AntErrand errand)
        {
            _errandKept = true;
            if (ant.Errand == errand)
                return;
            ant.Errand = errand;
            if (errand == AntErrand.Cut)
                _cutters++;
            else if (errand == AntErrand.Build)
                _activeBuilders++;
            else if (errand == AntErrand.Fortify)
                _fortifyTakers++;
        }

        /// <summary>Ainda falta planta que ninguém está cortando, levando ou deixou solta no chão.</summary>
        bool CutWanted => PlantSupplyDemand - _plantsInFlight - PlantsWaiting - _cutters > 0;

        /// <summary>Limite de passos do caminho até um pixel reservado; mais longe, a formiga segue o campo sem reservar.</summary>
        const int MaxSeekPath = 4096;
        // A formiga ociosa usou a reserva neste passo (UpdateAnt larga a reserva de quem foi fazer outra coisa).
        bool _seekKept;

        /// <summary>
        /// Trabalho do campo de escavação (<paramref name="rock"/> = campo de rocha) com reserva: ao sair para buscar, a
        /// formiga traça o caminho pelo campo até a célula de onde pega um pixel, reserva esse pixel (<see cref="Ant.SeekTarget"/>)
        /// e segue o caminho guardado. O pixel reservado sai dos campos na próxima rodada, então as outras vão a outro pixel
        /// livre (ou a outro trabalho) em vez de correrem todas para o mesmo e voltarem quando ele é pego.
        /// <paramref name="maxDistance"/> limita a distância no campo. Sem pixel livre no fim do caminho (outra formiga
        /// o reservou e o campo ainda não foi refeito), devolve <c>false</c> e a formiga segue para o próximo trabalho em vez
        /// de esperar ali (relato de 2026-10-19: dezenas de ociosas paradas disputando o mesmo pixel).
        /// <c>true</c> = a formiga agiu (andou ou começou a cavar).
        /// </summary>
        bool SeekWork(Ant ant, FlowField field, bool rock, int maxDistance)
        {
            if (ant.SeekTarget >= 0 && ant.SeekRock == rock)
            {
                if (ContinueSeek(ant))
                    return true;
                ant.ClearSeek();
            }

            int d = field.Get(ant.X, ant.Y);
            if (d == FlowField.Unreachable || d > maxDistance)
                return false;
            // Só a busca sem teto de distância desvia pela borda até outro ponto (a rainha e a formiga carregada ficam perto).
            bool nearby = maxDistance == FlowField.Unreachable;
            if (d == 0)
            {
                // Na borda sem pixel livre ao lado, procura outro ponto perto (PlanSeek) em vez de largar o trabalho.
                if (TryStartDig(ant, rock: rock))
                    return true;
                if (!rock && _seekAssist && TryAssistDig(ant))
                    return true;
                if (!nearby)
                    return false;
            }
            // A última busca chegou e não achou pixel livre: não refaz o caminho inteiro a cada passo.
            if (SimulationTime < ant.SeekRetryAt)
                return false;
            if (!PlanSeek(ant, field, rock, nearby, out bool tooFar))
            {
                return tooFar && StepDownhill(ant, field);
            }
            return ContinueSeek(ant);
        }

        // Quem reservou cada pixel de escavação neste passo (reserva de quem ainda anda; quem já cava trava em _claimed).
        // Fora de _claimed de propósito: o pixel reservado continua no campo de escavação, e quem chega primeiro o toma
        // de quem ainda está longe (troca de função, pedido de 2026-10-21). Com StealDigReservations desligado, não é usado.
        readonly Dictionary<int, Ant> _seekOwner = new Dictionary<int, Ant>();

        /// <summary>Guarda a reserva da formiga ociosa: de escavação de terra no mapa de donos; as demais travam a célula.</summary>
        void ReserveSeek(Ant ant)
        {
            if (ant.SeekRock || !_settings.StealDigReservations)
                Claim(ant.SeekTarget);
            else
                _seekOwner[ant.SeekTarget] = ant;
        }

        /// <summary>O pixel marcado está livre ou reservado por quem ainda está mais longe dele que <paramref name="arrival"/> passos.</summary>
        bool FreeOrTakeable(Ant ant, int x, int y, int arrival)
        {
            if (!_settings.StealDigReservations || _seekOwner.Count == 0 || _claimed.Contains(_grid.ToIndex(x, y)))
                return true; // bloco já sendo solto por outra: a ajuda não disputa reserva (mutirão)
            if (!_seekOwner.TryGetValue(_grid.ToIndex(x, y), out Ant owner))
                return true;
            return !ReferenceEquals(owner, ant) && owner.State == AntState.Idle && owner.SeekTarget == _grid.ToIndex(x, y) &&
                   !owner.SeekArrived && owner.SeekRemaining > arrival;
        }

        /// <summary>Reserva o pixel para <paramref name="ant"/>; quem o tinha reservado larga a reserva e procura outro.</summary>
        void TakeSeek(Ant ant, int cell)
        {
            if (_seekOwner.TryGetValue(cell, out Ant owner) && !ReferenceEquals(owner, ant))
            {
                if (owner.State == AntState.Idle && owner.SeekTarget == cell)
                    owner.ClearSeek();
                owner.SeekRetryAt = 0f;
                // A reserva dele já estava nas contas do passo e a da formiga entra logo a seguir.
                if (IsDebrisAt(cell))
                    _debrisClaims--;
            }
            _seekOwner[cell] = ant;
        }

        /// <summary>
        /// Traça o caminho descendo o campo e, na célula de chegada, reserva um pixel livre vizinho. <c>false</c> sem pixel
        /// livre lá ou com caminho longo demais (<paramref name="tooFar"/>). Com <paramref name="nearby"/>, sem pixel livre na
        /// chegada, segue até o ponto mais perto dela que tenha um (<see cref="NearestSeekSpot"/>).
        /// </summary>
        bool PlanSeek(Ant ant, FlowField field, bool rock, bool nearby, out bool tooFar)
        {
            int[] dead = DeadCells(rock);
            _traceScratch.Clear();
            bool traced = TracePath(ant, field, out int x, out int y, out tooFar, dead, _traceScratch);
            if (!traced)
                return false;

            int count = CollectSeekCandidates(ant, x, y, rock, ant.SeekPathLength);
            if (count == 0)
            {
                // A descida do campo leva todas à mesma chegada, e o pixel reservado continua no campo (StealDigReservations):
                // sem pixel livre ali, segue pela borda até a célula mais perto que tenha (relato de 2026-10-21: ociosas
                // esperando a vez na mesma chegada com quase toda a face marcada livre).
                int spot = nearby ? NearestSeekSpot(ant, x, y, rock) : -1;
                if (spot < 0 || !AppendPathTo(ant, _grid.ToIndex(x, y), spot, SeekSpotLimit))
                {
                    ant.ClearSeek();
                    // Procurando só bloco livre (_seekAssist desligado), a falha não espera nem fecha o caminho: no fim da
                    // lista a mesma formiga ainda tenta o mutirão por ele.
                    if (!_seekAssist && !rock)
                        return false;
                    // Sem pixel livre perto da chegada: as células do caminho levam todas a ela, e as reservas só crescem no passo.
                    foreach (int cell in _traceScratch)
                        dead[cell] = _seekTick;
                    ant.SeekRetryAt = SimulationTime + SeekRetryDelay + (float)_rng.NextDouble() * SeekRetryDelay;
                    return false;
                }
                x = spot % _grid.Width;
                y = spot / _grid.Width;
                count = CollectSeekCandidates(ant, x, y, rock, ant.SeekPathLength);
            }
            ReserveSeekCandidate(ant, x, y, count, rock);
            return true;
        }

        /// <summary>Reserva um dos <paramref name="count"/> alvos candidatos em volta da chegada (<paramref name="x"/>, <paramref name="y"/>).</summary>
        void ReserveSeekCandidate(Ant ant, int x, int y, int count, bool rock)
        {
            int pick = _candidates[_rng.Next(count)];
            ant.SeekTarget = _grid.ToIndex(x + AntNavigation.Dx[pick], y + AntNavigation.Dy[pick]);
            ant.SeekRock = rock;
            if (rock || !_settings.StealDigReservations)
                Claim(ant.SeekTarget);
            else
                TakeSeek(ant, ant.SeekTarget);
            if (!rock)
                CountAssistOnTheWay(ant);
            // Já ocupa a vaga neste passo: as que decidem depois dela não saem atrás de um pedaço que não cabe.
            if (!rock && IsDebrisAt(ant.SeekTarget))
                _debrisClaims++;
        }

        /// <summary>
        /// A busca de escavação aceita o bloco que outra formiga já está soltando (mutirão). Desligada enquanto se procura
        /// trabalho livre, para a frente com todos os blocos com dona contar como lotada: aí a formiga vai às outras tarefas
        /// livres e só no fim da lista volta para ajudar (pedido do desenvolvedor em 2026-10-25).
        /// </summary>
        bool _seekAssist = true;

        /// <summary>Teto de células da busca de cada alvo livre pela ociosa que ele chama (<see cref="CallNearestIdle"/>).</summary>
        const int FreeWorkSearchLimit = 40000;

        /// <summary>
        /// A busca pelo campo de escavação leva sempre à frente mais perto; com ela lotada (todos os blocos com dona), a
        /// formiga voltava para lá e esperava a vez no mutirão, mesmo com outra frente, folha solta ou grama marcada livre mais
        /// longe (relato do desenvolvedor em 2026-10-25, auto-save com 1290 folhas no chão e 3 de 6 formigas paradas). Chamada
        /// só no fim da lista de tarefas, quando nenhuma outra está livre: com algum alvo marcado livre no mundo, a formiga se
        /// oferece e o alvo livre mais perto dela a chama (<see cref="WaitForWorkCall"/>, REQ-161; antes ela mesma buscava
        /// até 40 mil células). Sem alvo livre, ou sem ser chamada em <see cref="WorkCallPatience"/>, segue para o mutirão.
        /// </summary>
        bool TrySeekFreeWork(Ant ant)
        {
            if (_grid.MarkedCount == 0 || ant.SeekTarget >= 0 || SimulationTime < ant.FreeWorkRetryAt ||
                !DigFieldSectionsAllow(ant) || _digField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            return WaitForWorkCall(ant, CallFree);
        }

        /// <summary>Guarda em <c>_candidates</c> as direções de (<paramref name="x"/>, <paramref name="y"/>) com pixel que a formiga pode reservar chegando em <paramref name="arrival"/> passos.</summary>
        int CollectSeekCandidates(Ant ant, int x, int y, bool rock, int arrival)
        {
            int count = 0;
            for (int k = 0; k < 8; k++)
            {
                int tx = x + AntNavigation.Dx[k], ty = y + AntNavigation.Dy[k];
                if (rock ? IsRockTarget(tx, ty)
                         : IsWorkTarget(tx, ty, x, y) && FitsLoad(ant, tx, ty) && FreeOrTakeable(ant, tx, ty, arrival) && TargetSectionAllows(ant, tx, ty))
                    _candidates[count++] = k;
            }
            return count;
        }

        /// <summary>Teto de células da busca local por outro ponto de escavação a partir da chegada (<see cref="NearestSeekSpot"/>).</summary>
        const int SeekSpotLimit = 512;

        /// <summary>
        /// Célula caminhável mais perto de (<paramref name="x"/>, <paramref name="y"/>), fora ela, com pixel que a formiga pode
        /// reservar; -1 = nenhuma até <paramref name="limit"/> células (padrão <see cref="SeekSpotLimit"/>).
        /// </summary>
        int NearestSeekSpot(Ant ant, int x, int y, bool rock, int limit = SeekSpotLimit)
        {
            int w = _grid.Width, h = _grid.Height;
            // Laço quente (até 40 mil células por busca): lê os vetores crus. A checagem completa de alvo
            // (CollectSeekCandidates) só roda quando algum vizinho está marcado, o que a mantém exata; a ordem da busca é a
            // mesma das chamadas por célula. Nas bordas da grade, o caminho lento com checagem de limites.
            bool[] walkable = _walkability.WalkableCells;
            bool[] marked = _grid.MarkedRaw;
            int[] offsets = NeighborOffsets(w);
            int start = y * w + x;
            int stamp = ++_floodCounter;
            int head = 0, tail = 0;
            _floodStamp[start] = stamp;
            _floodQueue[tail++] = start;
            int depth = 0, levelEnd = tail;
            while (head < tail)
            {
                if (head == levelEnd)
                {
                    depth++;
                    levelEnd = tail;
                }
                int i = _floodQueue[head++];
                int cx = i % w, cy = i / w;
                bool interior = cx > 0 && cx < w - 1 && cy > 0 && cy < h - 1;
                if (i != start)
                {
                    bool anyMarked = !interior;
                    for (int k = 0; k < 8 && !anyMarked; k++)
                        anyMarked = marked[i + offsets[k]];
                    if (anyMarked && CollectSeekCandidates(ant, cx, cy, rock, ant.SeekPathLength + depth) > 0)
                        return i;
                }
                for (int k = 0; k < 8; k++)
                {
                    int n;
                    if (interior)
                    {
                        n = i + offsets[k];
                        if (!walkable[n])
                            continue;
                    }
                    else
                    {
                        int nx = cx + AntNavigation.Dx[k], ny = cy + AntNavigation.Dy[k];
                        if (!_walkability.IsWalkable(nx, ny))
                            continue;
                        n = ny * w + nx;
                    }
                    if (_floodStamp[n] == stamp || tail >= limit)
                        continue;
                    _floodStamp[n] = stamp;
                    _floodQueue[tail++] = n;
                }
            }
            return -1;
        }

        int[] _neighborOffsets;

        /// <summary>Deslocamento de índice de cada uma das 8 direções de <see cref="AntNavigation"/>, na mesma ordem.</summary>
        int[] NeighborOffsets(int w)
        {
            if (_neighborOffsets == null)
            {
                _neighborOffsets = new int[8];
                for (int k = 0; k < 8; k++)
                    _neighborOffsets[k] = AntNavigation.Dy[k] * w + AntNavigation.Dx[k];
            }
            return _neighborOffsets;
        }

        /// <summary>
        /// Guarda na formiga o caminho descendo <paramref name="field"/> até a distância 0 e devolve a célula de chegada.
        /// <c>false</c> sem campo ou descida dali, ou com caminho longo demais (<paramref name="tooFar"/>).
        /// </summary>
        bool TracePath(Ant ant, FlowField field, out int x, out int y, out bool tooFar, int[] dead = null, List<int> visited = null)
        {
            tooFar = false;
            ant.BeginSeekPath();
            x = ant.X;
            y = ant.Y;
            int d = field.Get(x, y);
            if (d == FlowField.Unreachable)
                return false;
            int previous = ant.LastMove;
            while (d > 0)
            {
                if (ant.SeekPathLength >= MaxSeekPath)
                {
                    tooFar = true;
                    ant.ClearSeek();
                    return false;
                }
                int k = DownhillDirection(x, y, field, previous);
                if (k < 0)
                {
                    ant.ClearSeek();
                    return false;
                }
                previous = k;
                x += AntNavigation.Dx[k];
                y += AntNavigation.Dy[k];
                d = field.Get(x, y);
                int cell = _grid.ToIndex(x, y);
                // Caminho que já se sabe sem pixel livre na chegada (outra formiga acabou de tentá-lo neste passo).
                if (dead != null && dead[cell] == _seekTick)
                {
                    foreach (int seen in visited)
                        dead[seen] = _seekTick;
                    ant.ClearSeek();
                    return false;
                }
                ant.AddSeekStep(cell);
                visited?.Add(cell);
            }
            return true;
        }

        /// <summary>Passo atual da simulação, para validar <see cref="DeadCells"/> (zera os descartes sem limpar o vetor).</summary>
        int _seekTick = 1;        const float SeekRetryDelay = 0.4f;
        readonly List<int> _traceScratch = new List<int>();
        int[] _deadSoil, _deadRock;

        /// <summary>Células por onde a busca de escavação neste passo já sabe que não há pixel livre na chegada.</summary>
        int[] DeadCells(bool rock)
        {
            int size = _grid.Width * _grid.Height;
            if (rock)
                return _deadRock ??= new int[size];
            return _deadSoil ??= new int[size];
        }

        int[] _pathParent;

        /// <summary>
        /// Acrescenta ao caminho guardado da formiga o trecho mais curto de <paramref name="from"/> (o fim do caminho atual,
        /// ou a posição dela) até a célula <paramref name="target"/>, por busca em largura a partir do alvo. Serve às ordens
        /// com destino certo (a vaga reservada do depósito), que o campo compartilhado não dá; só para trechos curtos (até
        /// <paramref name="limit"/> células visitadas). <c>false</c> = sem caminho (o caminho guardado fica como estava).
        /// </summary>
        bool AppendPathTo(Ant ant, int from, int target, int limit)
        {
            if (from == target)
                return true;
            if (!_walkability.IsWalkableAt(target) || !TracePathParents(from, target, limit))
                return false;
            for (int c = _pathParent[from]; c >= 0; c = _pathParent[c])
                ant.AddSeekStep(c);
            return true;
        }

        /// <summary>
        /// Busca em largura a partir de <paramref name="target"/> (que pode não ser caminhável: um cocho, o lugar de um corpo)
        /// por células caminháveis até <paramref name="from"/>, visitando até <paramref name="limit"/> células. Achando, o
        /// caminho sai de <c>_pathParent[from]</c> e segue os pais até -1 (o alvo).
        /// </summary>
        bool TracePathParents(int from, int target, int limit)
        {
            int w = _grid.Width;
            int start = from;
            if (start == target || !_walkability.IsWalkableAt(start))
                return false;
            _pathParent ??= new int[_grid.Width * _grid.Height];
            int stamp = ++_floodCounter;
            int head = 0, tail = 0;
            _floodStamp[target] = stamp;
            _pathParent[target] = -1;
            _floodQueue[tail++] = target;
            bool found = false;
            // Laço quente: vetor cru de caminhabilidade no interior da grade, checagem de limites só nas bordas (mesma ordem).
            bool[] walkable = _walkability.WalkableCells;
            int[] offsets = NeighborOffsets(w);
            int h = _grid.Height;
            while (head < tail && !found)
            {
                int i = _floodQueue[head++];
                int x = i % w, y = i / w;
                bool interior = x > 0 && x < w - 1 && y > 0 && y < h - 1;
                for (int k = 0; k < 8; k++)
                {
                    int n;
                    if (interior)
                    {
                        n = i + offsets[k];
                        if (!walkable[n])
                            continue;
                    }
                    else
                    {
                        int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                        if (!_walkability.IsWalkable(nx, ny))
                            continue;
                        n = ny * w + nx;
                    }
                    if (_floodStamp[n] == stamp)
                        continue;
                    _floodStamp[n] = stamp;
                    _pathParent[n] = i;
                    if (n == start)
                    {
                        found = true;
                        break;
                    }
                    if (tail >= limit)
                        return false;
                    _floodQueue[tail++] = n;
                }
            }
            return found;
        }

        /// <summary>
        /// Um passo no caminho guardado (<see cref="TracePath"/>): 1 = andou, 0 = já está no fim, -1 = caminho cortado
        /// (a formiga caiu ou a próxima célula fechou).
        /// </summary>
        int StepPath(Ant ant)
        {
            if (ant.SeekArrived)
                return 0;
            int w = _grid.Width;
            int nx = ant.SeekNext % w, ny = ant.SeekNext / w;
            int dx = nx - ant.X, dy = ny - ant.Y;
            if (dx < -1 || dx > 1 || dy < -1 || dy > 1 || dx == 0 && dy == 0 || !AntNavigation.IsWalkable(_grid, nx, ny))
                return -1;
            ant.AdvanceSeek();
            MoveTo(ant, DirectionOf(dx, dy));
            return 1;
        }

        /// <summary>
        /// Um passo no caminho até o pixel reservado, ou começa a cavá-lo ao chegar. <c>false</c> se o pixel deixou de
        /// valer (caiu, foi desmarcado) ou o caminho foi cortado (a formiga caiu ou a célula fechou): aí ela traça de novo.
        /// </summary>
        bool ContinueSeek(Ant ant)
        {
            int w = _grid.Width;
            int tx = ant.SeekTarget % w, ty = ant.SeekTarget / w;
            if (!_grid.IsMarked(tx, ty))
                return false;
            CellMaterial material = _grid.Get(tx, ty);
            // A reserva desta formiga já está em DebrisRoom, por isso o pedaço solto vale com vaga zero.
            bool valid = ant.SeekRock
                ? material == CellMaterial.Rock
                : CellMaterials.IsDiggable(material) || CellMaterials.IsPlantDebris(material) && DebrisRoom >= 0;
            if (!valid || !ant.SeekRock && !FitsLoad(ant, tx, ty))
                return false;

            int nx, ny;
            if (ant.SeekArrived)
            {
                nx = tx;
                ny = ty;
            }
            else
            {
                nx = ant.SeekNext % w;
                ny = ant.SeekNext / w;
            }
            int dx = nx - ant.X, dy = ny - ant.Y;
            if (dx < -1 || dx > 1 || dy < -1 || dy > 1 || dx == 0 && dy == 0)
                return false;
            _seekKept = true;
            if (ant.SeekArrived)
            {
                BeginDig(ant, tx, ty, ant.SeekRock);
                return true;
            }
            if (!AntNavigation.IsWalkable(_grid, nx, ny))
            {
                _seekKept = false;
                return false;
            }
            ant.AdvanceSeek();
            MoveTo(ant, DirectionOf(dx, dy));
            return true;
        }

        static int DirectionOf(int dx, int dy)
        {
            for (int k = 0; k < 8; k++)
            {
                if (AntNavigation.Dx[k] == dx && AntNavigation.Dy[k] == dy)
                    return k;
            }
            return -1;
        }

        /// <summary>Sem trabalho: vaga por toda a região do formigueiro ligada à rainha; de fora dela, volta pelo caminho.</summary>
        void WanderHome(Ant ant)
        {
            if (_colonyField.Get(ant.X, ant.Y) != FlowField.Unreachable)
            {
                Wander(ant, _colonyField);
                return;
            }
            if (_homeField.Get(ant.X, ant.Y) != FlowField.Unreachable && StepDownhill(ant, _homeField))
                return;
            Wander(ant);
        }

        /// <summary>
        /// Cortadeira ociosa: corta a planta-alvo. Sem alvo, com a sala de nutrientes cheia ou com o pedido de planta já
        /// atendido, não tem trabalho do papel (faz o da comum ou vaga pelo formigueiro).
        /// </summary>
        bool TryCutterWork(Ant ant) => _gardenTarget >= 0 && !_harvestPaused && TryCutWork(ant);

        /// <summary>Só a folha do chão (pedaço solto e grama marcada) vale como alvo da busca de escavação (<see cref="IsWorkTarget"/>).</summary>
        bool _leafOnly;

        /// <summary>
        /// A cortadeira recolhe a folha do chão (o pedaço que cai da planta que ela corta e a folha marcada para coletar) como trabalho do papel,
        /// antes das tarefas da comum. Antes ela só o pegava agindo como comum, depois de obra, ovo, cuidado, água e nutriente.
        /// Sem folha ao lado, se oferece e a folha livre mais perto a chama (<see cref="WaitForWorkCall"/>, REQ-161), sem
        /// limite de distância além do teto da busca do alvo (KI-072: com 1500 células, a que voltava da área de resíduos não
        /// achava as folhas da superfície e ia cavar).
        /// <c>false</c> = nenhuma folha livre, sem lugar para a folha, Coleta desligada ou não chamada a tempo.
        /// </summary>
        bool TryGatherFallen(Ant ant)
        {
            if (ant.SeekTarget >= 0 && !ant.SeekRock && IsDebrisAt(ant.SeekTarget))
            {
                if (ContinueSeek(ant))
                    return true;
                ant.ClearSeek();
            }
            if (_grid.PlantDebrisCount == 0 && _grid.MarkedCount == 0 || !CanStoreDebris || !SectionAllows(WorkSection.Harvest, ant) ||
                SimulationTime < ant.FreeWorkRetryAt)
                return false;
            _leafOnly = true;
            try
            {
                if (TryStartDig(ant))
                    return true;
            }
            finally
            {
                _leafOnly = false;
            }
            return WaitForWorkCall(ant, CallLeaf);
        }

        /// <summary>
        /// Vai à linha de cima da planta-alvo pelo campo de corte e corta. Se todos os pixels da linha estão travados por
        /// outras, espera ali por perto. Só sai para cortar quem ainda falta: o pedido de planta já atendido por quem está
        /// indo, esperando ou cortando (<see cref="CutWanted"/>) não chama mais ninguém. <c>false</c> = não há o que cortar
        /// para esta formiga (sem alvo, sala cheia, pedido atendido ou sem caminho).
        /// </summary>
        bool TryCutWork(Ant ant)
        {
            if (_gardenTarget < 0 || _harvestPaused || !SectionAllows(WorkSection.Harvest, ant))
                return false;
            if (ant.Errand != AntErrand.Cut && !CutWanted)
                return false;
            int d = _gardenField.Get(ant.X, ant.Y);
            if (d == 0 && TryStartDig(ant, cutting: true))
            {
                TakeErrand(ant, AntErrand.Cut);
                return true;
            }
            if (d != FlowField.Unreachable && d > 0 && StepDownhill(ant, _gardenField))
            {
                TakeErrand(ant, AntErrand.Cut);
                return true;
            }
            if (d != FlowField.Unreachable || IsNearPlant(ant))
            {
                Hold(ant);
                TakeErrand(ant, AntErrand.Cut);
                return true;
            }
            return false;
        }

        /// <summary>A formiga está na faixa de colunas da planta-alvo (espera ali em vez de ir embora).</summary>
        bool IsNearPlant(Ant ant, int margin = 2) => ant.X >= _gardenMinX - margin && ant.X <= _gardenMaxX + margin;

        // Com folha na mão, quem está até a 4 colunas da planta ainda espera nela: o pedaço caído rola para o lado e o campo de
        // corte some por um instante quando a linha muda (REQ-080).
        const int LoadedPlantMargin = 4;

        /// <param name="cutting">Corta a planta em pé (alvo de colheita) em vez de pegar o que está marcado.</param>
        /// <param name="rock">Quebra uma rocha marcada (só escavadora com E2).</param>
        bool TryStartDig(Ant ant, bool cutting = false, bool rock = false)
        {
            // Quem corta só começa se a sala de nutrientes é alcançável de onde está.
            if (cutting && !PlantDestinationReachable(ant.X, ant.Y))
                return false;
            int count = 0;
            for (int k = 0; k < 8; k++)
            {
                int nx = ant.X + AntNavigation.Dx[k];
                int ny = ant.Y + AntNavigation.Dy[k];
                bool target = cutting ? IsPlantTarget(nx, ny)
                    : rock ? IsRockTarget(nx, ny)
                    : IsWorkTarget(nx, ny, ant.X, ant.Y) && FitsLoad(ant, nx, ny) && TargetSectionAllows(ant, nx, ny);
                if (target)
                    _candidates[count++] = k;
            }
            if (count == 0)
                return false;

            int pick = _candidates[_rng.Next(count)];
            BeginDig(ant, ant.X + AntNavigation.Dx[pick], ant.Y + AntNavigation.Dy[pick], rock);
            return true;
        }

        /// <summary>Começa a cavar/cortar/quebrar o pixel vizinho (<paramref name="x"/>, <paramref name="y"/>) e o trava.</summary>
        void BeginDig(Ant ant, int x, int y, bool rock)
        {
            // Bloco que outra já está soltando: ajuda em vez de começar de novo (só a dona pega o pixel).
            if (!rock && JoinAssist(ant, _grid.ToIndex(x, y)))
                return;
            // O pedaço solto pego sem reserva (já ao lado) ocupa a vaga agora; o reservado já foi contado em PlanSeek.
            if (!rock && ant.SeekTarget != _grid.ToIndex(x, y) && IsLeafPickAt(x, y))
                _debrisClaims++;
            // Quem estava indo buscar este pixel perde a reserva (a formiga ao lado o cava antes dele chegar).
            if (!rock && _seekOwner.Count > 0 && _seekOwner.TryGetValue(_grid.ToIndex(x, y), out Ant displaced))
            {
                _seekOwner.Remove(_grid.ToIndex(x, y));
                if (!ReferenceEquals(displaced, ant))
                {
                    // Só a que ainda ia cavar o pixel: a que trocou de função aqui já segue outra ordem (água).
                    if (displaced.State == AntState.Idle && displaced.SeekTarget == _grid.ToIndex(x, y))
                        displaced.ClearSeek();
                    displaced.SeekRetryAt = 0f;
                    if (IsLeafPickAt(x, y))
                        _debrisClaims--;
                }
            }
            ant.ClearSeek();
            ant.AssistOf = null;
            ant.DigX = x;
            ant.DigY = y;
            if (ant.DigX != ant.X)
                ant.FacingX = ant.DigX > ant.X ? 1 : -1;
            ant.State = AntState.Digging;
            ClaimTarget(ant);
            // A grama do topo marcada com Coletar conta como folha: tempo, ferramenta e rachadura de folha, não de bloco.
            CellMaterial work = WorkMaterialAt(ant.DigX, ant.DigY);
            // A taxa de quebra da rocha (4 células/s) não muda com a velocidade de escavar.
            ant.Cooldown = rock
                ? _settings.RockBreakSeconds * Effects.RockBreakTime * _settings.DigTimeMultiplier * ToolRockFactor(ant) * DigTimeScale
                : CellMaterials.DigSeconds(work) * _settings.DigTimeMultiplier * WorkTimeFactor(ant, work);
            // Bloco inteiro racha com os golpes (REQ-072); planta em pé e pedaço de planta não, mas mostram a barra do corte.
            if (!CellMaterials.IsAnyPlant(work))
            {
                ant.CutTotal = 0f;
                StartHits(ant);
                if (!rock && ant.HitCell >= 0)
                    _digOwners[ant.HitCell] = ant;
            }
            else
            {
                ant.HitCell = -1;
                ant.CutTotal = ant.Cooldown;
            }
        }

        /// <summary>Com a mão cheia pela metade, só vale o que é do mesmo tipo do que já se leva (terra com terra, planta com planta).</summary>
        bool FitsLoad(Ant ant, int x, int y)
        {
            if (ant.CarriedCount == 0)
                return true;
            CellMaterial target = WorkMaterialAt(x, y);
            // Restos de cupim vão sozinhos; entulho só com entulho (os dois vão à área de resíduos, a terra não).
            if (ant.Carried == CellMaterial.TermiteRemains || ant.Carried == CellMaterial.Refuse || (ant.Carried == CellMaterial.Rubble) != (target == CellMaterial.Rubble))
                return false;
            // A pedra vai sozinha (uma por viagem): a pedra solta do despejo não entra numa carga de terra.
            if (ant.Carried == CellMaterial.Rock || target == CellMaterial.LooseRock)
                return false;
            // Com depósito de areia, areia só com areia: cada uma vai ao seu depósito. O cogumelo dos pulgões vai sozinho.
            if (SandDepot && IsSand(ant.Carried) != IsSand(target) || ant.Carried == CellMaterial.GlowMushroom ||
                ant.Carried == CellMaterial.Nectar || Equipment.IsMetalGood(ant.Carried))
                return false;
            // Com depósito de serapilheira, serapilheira só com serapilheira (REQ-070).
            if (LitterDepot && (ant.Carried == CellMaterial.Litter) != (target == CellMaterial.Litter))
                return false;
            // Minério só com minério do mesmo metal (documento 45).
            if ((CellMaterials.IsOre(ant.Carried) || CellMaterials.IsOre(target)) && ant.Carried != target)
                return false;
            return CellMaterials.IsPlant(ant.Carried) == CellMaterials.IsPlantDebris(target);
        }

        static bool IsSand(CellMaterial material) => material == CellMaterial.Sand || material == CellMaterial.PackedSand;

        /// <summary>Quantos pixels a formiga leva por viagem do que tem na mão (planta, terra ou rocha).</summary>
        int SoilCapacityOf(Ant ant) =>
            ant.Role == AntRole.Worker ? WorkerSoilLoad
            : ant.Role == AntRole.Carrier ? CarrierSoilLoad
            : ant.Role == AntRole.Digger ? DiggerSoilLoad
            : ant.Role == AntRole.Midden ? MiddenSoilLoad
            : Tree.SoilCapacity(ant.Role);

        int LoadCapacity(Ant ant)
        {
            if (CellMaterials.IsPlant(ant.Carried))
                return PlantCapacityOf(ant);
            return ant.Carried == CellMaterial.Rock ? 1 : SoilCapacityOf(ant);
        }

        /// <summary>Quantos pedaços de planta (e nutrientes, que valem a mesma carga) a formiga leva por viagem.</summary>
        int PlantCapacityOf(Ant ant) =>
            ant.Role == AntRole.Worker ? WorkerPlantLoad
            : ant.Role == AntRole.Carrier ? CarrierPlantLoad
            : ant.Role == AntRole.Midden ? MiddenPlantLoad : Tree.MaterialCapacity(ant.Role);

        /// <summary>Segue com o que tem na mão: planta vai à sala de nutrientes (UpdateStoring); o resto, ao despejo.</summary>
        void StartDelivery(Ant ant)
        {
            ant.LoadWaitUntil = 0f;
            ant.State = AntState.Carrying;
            ant.StoreTarget = StorageKind.None;
            // O bloco tirado vai primeiro a quem precisa dele agora e só depois ao depósito ou ao despejo (pedido do
            // desenvolvedor em 2026-10-25). A planta é a exceção (pedido de 2026-10-26): vai primeiro ao depósito de alimentos,
            // e de lá é repartida entre os canteiros e a sala de folhas em nutrientes pelo preenchimento (PlantGoesToLeafRoom);
            // com o depósito cheio, vai direto a quem pede; sem depósito, UpdateStoring faz a mesma repartição. Entulho e restos
            // de cupim vão à área de resíduos, se houver lugar. Terra: obra marcada, canteiro novo ou teto da sala Gotas de
            // Orvalho, depois o depósito de construção, depois o despejo.
            if (CellMaterials.IsPlant(ant.Carried))
            {
                if (FoodDepot && !ant.FromStore && !TryStartStock(ant, StorageKind.Food))
                    TrySendPlantToConsumer(ant);
                return;
            }
            // O cogumelo dos pulgões, o néctar das flores e o minério dos veios não são terra: vão ao depósito deles ou ficam no
            // chão como item solto (documentos 44 e 45).
            // Minério e serapilheira vão primeiro à fundição, se ela pede (documento 45).
            if (TryStartSmelterDelivery(ant))
                return;
            // A peça do bicho-pau (KI-090) também: só a fundição ou o depósito de serapilheira a querem (é o que libera o corpo),
            // e ela seguia a lista da terra, onde a obra vem antes do depósito, e virava bloco de obra.
            if (ant.Carried == CellMaterial.GlowMushroom || ant.Carried == CellMaterial.Nectar || CellMaterials.IsOre(ant.Carried) ||
                Equipment.IsMetalGood(ant.Carried) || ant.StickPiece >= 0)
            {
                ReturnHeldItem(ant);
                return;
            }
            if (TryStartWaste(ant))
                return;
            // Areia: primeiro o reparo dos blocos marcados com dano, se houver.
            if (TryStartRepairDelivery(ant))
                return;
            // Terra ou pedra recém-cavada: primeiro as paredes marcadas para fortificar, se pedem esse material.
            if (TryStartFortifyDelivery(ant))
                return;
            // Obra/canteiro, depósito de construção e sala TA na ordem que o jogador escolheu na aba Destinos (REQ-116); a
            // padrão é a de antes. Nenhum aceitou: despejo.
            if (TryRouteSoil(ant))
                return;
            AssignDumpSide(ant);
        }

        /// <summary>
        /// Planta cortada, com depósito de alimentos: antes de guardá-la, vê se alguém a pede agora. Canteiro esperando
        /// planta: vai a ele como quem busca no depósito (<see cref="Ant.GardenSupply"/>, contada em <c>_gardenPlants</c>,
        /// para a sala de nutrientes não buscar a mesma no depósito). Folha da sala Gotas de Orvalho: o campo de entrega
        /// (<c>_storeField</c>) já a prefere. <c>false</c> sem ninguém pedindo: vai ao depósito.
        /// </summary>
        bool TrySendPlantToConsumer(Ant ant)
        {
            int count = ant.CarriedCount;
            if (PlantGoesToLeafRoom && TryStartLeafRoom(ant))
            {
                _plantsInFlight = Mathf.Max(0, _plantsInFlight - count);
                return true;
            }
            bool toBed = _bedsAwaitingPlant - _gardenPlants > 0 && SectionAllows(WorkSection.Garden, ant) &&
                         _bedPlantField.Get(ant.X, ant.Y) != FlowField.Unreachable;
            bool toDew = !toBed && _dewLeafSpots - (_plantsToBeds - _gardenPlants) > 0 &&
                         _storeField.Get(ant.X, ant.Y) != FlowField.Unreachable;
            if (!toBed && !toDew)
                return false;
            // Mesma marca da planta que saiu do depósito: segue aos canteiros/folha, e as contas a tiram do que falta colher.
            ant.FromStore = true;
            ant.GardenSupply = toBed;
            _plantsToBeds += count;
            if (toBed)
                _gardenPlants += count;
            _plantsInFlight = Mathf.Max(0, _plantsInFlight - count);
            return true;
        }

        /// <summary>
        /// Terra (ou areia) cavada e obra marcada pelo jogador ainda sem quem a faça, alcançável: a formiga leva o bloco direto
        /// para lá, em vez de guardá-lo no depósito de construção para outra buscar depois. Segue como construtora
        /// (<see cref="UpdateHauling"/>), que devolve a sobra ao depósito ou ao despejo. Só o reboco das salas, sem marca, não
        /// chama: ele é contínuo e levaria toda a terra cavada antes dos canteiros, depósitos e áreas de resíduos.
        /// </summary>
        bool TryStartBuildDelivery(Ant ant)
        {
            if (_grid.BuildMarkedCount == 0 || !_hasBuildWork || _activeBuilders >= BuildWorkCount || !SectionAllows(WorkSection.Build, ant) ||
                !IsBuildMaterial(ant.Carried) || _buildField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ReleaseDumpSide(ant);
            ant.State = AntState.Hauling;
            ant.ReturningSoil = false;
            _activeBuilders++;
            return true;
        }

        /// <summary>O que a obra encaixa como bloco: a terra e a areia da pilha de fora (<see cref="IsPileCell"/>) e o que vira terra fofa.</summary>
        static bool IsBuildMaterial(CellMaterial material) => IsBlockItem(material) || IsSand(material);

        /// <summary>
        /// Colhe a grama do topo marcada com Coletar: a formiga leva uma folha de grama (como o pedaço solto colhido do chão)
        /// e o bloco fica terra, que a vegetação volta a cobrir de grama depois de um passo de crescimento.
        /// </summary>
        void CollectTurf(Ant ant)
        {
            byte shade = _grid.GetShade(ant.DigX, ant.DigY);
            ant.PickUp(CellMaterial.PlantGrass, shade, _grid.ToIndex(ant.DigX, ant.DigY));
            _grid.SetMarked(ant.DigX, ant.DigY, false);
            _grid.Set(ant.DigX, ant.DigY, CellMaterial.Dirt, shade);
            Emit(SfxId.Dig, ant.DigX, ant.DigY);
            EmitFx(FxId.Dig, ant.DigX, ant.DigY, CellMaterial.PlantGrass);
            if (ant.CarriedCount >= LoadCapacity(ant))
            {
                StartDelivery(ant);
                return;
            }
            TryStartDig(ant);
        }

        /// <summary>
        /// Sorteia se o bloco quebrado vem vazio: <see cref="ColonySettings.EmptyBreakChance"/> menos a linha de aproveitamento
        /// do bloco (<see cref="UpgradeEffects.EmptyBreakCut"/>). Material sem linha sempre rende.
        /// </summary>
        bool BreaksEmpty(CellMaterial material)
        {
            float chance = EmptyBreakChance(material);
            return chance > 0f && _breakRng.NextDouble() < chance;
        }

        /// <summary>Chance (0 a 1) de o bloco quebrado não render nada; 0 no material sem linha de aproveitamento.</summary>
        /// <summary>Chance de um bloco não render nada, antes das melhorias (base da aba Atributos).</summary>
        public float BaseEmptyBreakChance => _settings.EmptyBreakChance;

        public float EmptyBreakChance(CellMaterial material) =>
            UpgradeCatalog.BlockLineOf(material) == null
                ? 0f
                : Mathf.Clamp01(_settings.EmptyBreakChance - Effects.EmptyBreakCut(material));

        void FinishDig(Ant ant)
        {
            ant.State = AntState.Idle;
            if (ant.AssistOf != null)
            {
                // Ajudante: o bloco é da dona, que o pega no passo dela.
                ant.AssistOf = null;
                return;
            }
            if (ant.HitCell >= 0 && _digOwners.TryGetValue(ant.HitCell, out Ant owner) && ReferenceEquals(owner, ant))
                _digOwners.Remove(ant.HitCell);
            bool adjacent = Mathf.Abs(ant.DigX - ant.X) <= 1 && Mathf.Abs(ant.DigY - ant.Y) <= 1;
            if (adjacent && _grid.IsTurfCollectMarked(ant.DigX, ant.DigY))
            {
                CollectTurf(ant);
                return;
            }
            CellMaterial material = _grid.Get(ant.DigX, ant.DigY);
            // Outra formiga pode ter levado o pixel, ou ele caiu/foi desmarcado durante a escavação. A planta em pé precisa
            // continuar marcada pela ferramenta Coletar (o jogador pode desmarcar no meio do corte).
            bool plant = CellMaterials.IsPlant(material);
            bool debris = CellMaterials.IsPlantDebris(material);
            bool rock = material == CellMaterial.Rock && CanBreakRock(ant);
            if (!adjacent || !(plant ? VegetationSimulation.CanCollect(_grid, ant.DigX, ant.DigY)
                                     : _grid.IsMarked(ant.DigX, ant.DigY) && (debris || rock || CellMaterials.IsDiggable(material))))
            {
                // O alvo sumiu no meio da escavação: o que já está na mão segue para a entrega. Colhendo com a mão ainda não
                // cheia, fica ociosa com a carga e UpdateLoadedIdle decide (outro pedaço, esperar na planta ou entregar):
                // outra formiga levar o pixel da linha não encerra a viagem (REQ-080, teste da carga de folha).
                if (ant.CarriedCount > 0 && !(CellMaterials.IsPlant(ant.Carried) && ant.CarriedCount < LoadCapacity(ant)))
                    StartDelivery(ant);
                return;
            }

            if (plant)
            {
                // A formiga só solta o pixel: ele ganha a física granular, cai e mantém a marca de colheita. Passa por
                // Empty porque trocar planta por material não-planta guardaria a planta atrás da célula (PushBehindAt).
                byte shade = _grid.GetShade(ant.DigX, ant.DigY);
                _grid.Set(ant.DigX, ant.DigY, CellMaterial.Empty, 0);
                _grid.Set(ant.DigX, ant.DigY, CellMaterials.ToDebris(material), shade);
                _grid.SetMarked(ant.DigX, ant.DigY, true);
                VegetationSimulation.DropDisconnected(_grid, ant.DigX, ant.DigY);
                Emit(SfxId.Dig, ant.DigX, ant.DigY);
                EmitFx(FxId.Dig, ant.DigX, ant.DigY, material);
                return;
            }

            if (!debris && BreaksEmpty(material))
            {
                // O bloco não rendeu nada (pedido do desenvolvedor em 2026-10-26): a célula some e a mão fica como estava.
                _grid.Set(ant.DigX, ant.DigY, CellMaterial.Empty, 0);
                _grid.NoteDug(ant.DigX, ant.DigY);
                Emit(SfxId.Dig, ant.DigX, ant.DigY);
                EmitFx(FxId.Dig, ant.DigX, ant.DigY, material);
                TryStartDig(ant);
                return;
            }

            // Pixel solto de planta volta a ser planta na mão e vai para a sala de nutrientes (UpdateStoring).
            ant.PickUp(debris ? CellMaterials.FromDebris(material) : CellMaterials.ToCarried(material), _grid.GetShade(ant.DigX, ant.DigY), _grid.ToIndex(ant.DigX, ant.DigY));
            _grid.Set(ant.DigX, ant.DigY, CellMaterial.Empty, 0);
            _grid.NoteDug(ant.DigX, ant.DigY);
            Emit(SfxId.Dig, ant.DigX, ant.DigY);
            EmitFx(FxId.Dig, ant.DigX, ant.DigY, ant.Carried);
            // Mão não cheia e mais um pixel do mesmo tipo ao alcance: continua antes de entregar.
            if (ant.CarriedCount >= LoadCapacity(ant))
            {
                StartDelivery(ant);
                return;
            }
            // Sem alvo encostado, fica ociosa com a carga: UpdateLoadedIdle procura um perto ou entrega.
            TryStartDig(ant);
        }

        /// <summary>
        /// Sem terra na mão: vai até a pilha de fora buscar um pixel (só se ainda faltar quem construa). Quem já está indo
        /// à pilha conta como construtora (<see cref="AntErrand.Build"/>), para a obra não chamar a colônia inteira.
        /// </summary>
        bool TryBuildWork(Ant ant)
        {
            if (!SectionAllows(WorkSection.Build, ant))
                return false;
            // Quem pega terra entra na fila mesmo sem ponto livre agora: espera perto da obra em vez de voltar ocioso.
            if (ant.Errand != AntErrand.Build && _activeBuilders >= BuildWorkCount)
                return false;
            // O bloco solto (o do dedo) vem antes do depósito e da pilha de fora (pedido do desenvolvedor em 2026-12-03).
            if (TryStartTake(ant, StoreUse.Build, looseBlock: true))
                return true;
            // Com depósito de construção, a obra só usa o que está guardado nele.
            if (BlockDepot)
                return TryStartTake(ant, StoreUse.Build);
            int d = _pileField.Get(ant.X, ant.Y);
            if (d == FlowField.Unreachable)
                return false;
            if (d == 0)
                return TryStartGather(ant);
            if (!StepDownhill(ant, _pileField))
                return false;
            TakeErrand(ant, AntErrand.Build);
            return true;
        }

        bool TryStartGather(Ant ant, bool continuing = false)
        {
            int count = 0;
            for (int k = 0; k < 8; k++)
            {
                // Tirar o pixel de baixo desmonta o próprio apoio: só se não houver outro.
                if (k != 3 && IsPileCell(ant.X + AntNavigation.Dx[k], ant.Y + AntNavigation.Dy[k]))
                    _candidates[count++] = k;
            }
            if (count == 0 && IsPileCell(ant.X, ant.Y - 1))
                _candidates[count++] = 3;
            if (count == 0)
                return false;

            int pick = _candidates[_rng.Next(count)];
            ant.DigX = ant.X + AntNavigation.Dx[pick];
            ant.DigY = ant.Y + AntNavigation.Dy[pick];
            if (ant.DigX != ant.X)
                ant.FacingX = ant.DigX > ant.X ? 1 : -1;
            ant.State = AntState.Gathering;
            ant.Cooldown = CellMaterials.DigSeconds(_grid.Get(ant.DigX, ant.DigY)) * _settings.DigTimeMultiplier * WorkTimeFactor(ant, _grid.Get(ant.DigX, ant.DigY));
            StartHits(ant);
            // A terra para as paredes marcadas (REQ-106) não é da obra: segue marcada como material da fortificação.
            if (!continuing)
                ant.StoreUse = ant.Errand == AntErrand.Fortify ? StoreUse.FortifyItem : StoreUse.None;
            // Quem chegou com o pedido de obra (ou de fortificação) já foi contado ao aceitá-lo.
            if (!continuing && ant.Errand != AntErrand.Build && ant.Errand != AntErrand.Fortify)
                _activeBuilders++;
            return true;
        }

        void FinishGather(Ant ant)
        {
            ant.State = AntState.Idle;
            bool adjacent = Mathf.Abs(ant.DigX - ant.X) <= 1 && Mathf.Abs(ant.DigY - ant.Y) <= 1;
            if (!adjacent || !IsPileCell(ant.DigX, ant.DigY))
            {
                if (ant.CarriedCount > 0 && !TryCarryPileSoilToFortify(ant))
                    ant.State = AntState.Hauling;
                ant.StoreUse = StoreUse.None;
                return;
            }

            ant.PickUp(_grid.Get(ant.DigX, ant.DigY), _grid.GetShade(ant.DigX, ant.DigY), _grid.ToIndex(ant.DigX, ant.DigY));
            ant.ReturningSoil = false;
            _grid.Set(ant.DigX, ant.DigY, CellMaterial.Empty, 0);
            Emit(SfxId.Dig, ant.DigX, ant.DigY);
            EmitFx(FxId.Dig, ant.DigX, ant.DigY, ant.Carried);
            // Mão não cheia e mais terra solta ao alcance: pega mais antes de ir à obra.
            if (ant.CarriedCount < SoilCapacityOf(ant) && TryStartGather(ant, continuing: true))
                return;
            // Terra buscada para fortificar: vai às paredes marcadas; sem elas, segue o caminho da obra (ou do despejo).
            if (TryCarryPileSoilToFortify(ant))
                return;
            ant.State = AntState.Hauling;
        }

        void UpdateHauling(Ant ant)
        {
            if (ant.Carried == CellMaterial.GlowMushroom)
            {
                UpdateHaulingMushroom(ant);
                return;
            }
            // Primeiro, um ponto livre para encaixar; sem nenhum agora, espera na fila perto da obra.
            // Só devolve a terra ao despejo se não restar nenhum ponto de obra alcançável.
            if (_hasSite)
            {
                int d = _hasBuildWork ? _buildField.Get(ant.X, ant.Y) : FlowField.Unreachable;
                if (d == 0)
                {
                    if (!TryStartPlace(ant))
                        Hold(ant); // o ponto foi tomado por outra formiga: o próximo recálculo manda esta para outro
                    return;
                }
                if (d != FlowField.Unreachable && StepDownhill(ant, _buildField))
                    return;

                int s = _siteField.Get(ant.X, ant.Y);
                if (s == 0)
                {
                    Hold(ant);
                    return;
                }
                if (s != FlowField.Unreachable && StepDownhill(ant, _siteField))
                    return;
            }

            ant.ReturningSoil = true;
            ant.State = AntState.Carrying;
            // Sem obra: com depósito de construção, a terra volta para ele; senão, ao despejo.
            if (!(BlockDepotRouted && IsBlockDepotItem(ant.Carried) && TryStartStock(ant, StorageKind.Blocks)))
                AssignDumpSide(ant);
        }

        void Hold(Ant ant) => ant.Cooldown = 0.2f;

        bool TryStartPlace(Ant ant)
        {
            int count = 0;
            int antExit = _exitField.Get(ant.X, ant.Y);
            bool soil = ant.Carried != CellMaterial.GlowMushroom;
            for (int k = 0; k < 8; k++)
            {
                int nx = ant.X + AntNavigation.Dx[k];
                int ny = ant.Y + AntNavigation.Dy[k];
                if (IsFillable(nx, ny, true) && (IsOutdoor(nx, ny) || antExit < _exitField.Get(nx, ny)) && !AntAt(nx, ny) &&
                    NeedsMushroomItem(nx, ny) == !soil)
                    _candidates[count++] = k;
                // Reboco de sala: a célula já é sólida, então não fecha passagem nem pede a ordem da obra.
                else if (soil && IsLiningOpen(nx, ny))
                    _candidates[count++] = k;
            }
            if (count == 0)
                return false;

            int pick = _candidates[_rng.Next(count)];
            ant.DigX = ant.X + AntNavigation.Dx[pick];
            ant.DigY = ant.Y + AntNavigation.Dy[pick];
            if (ant.DigX != ant.X)
                ant.FacingX = ant.DigX > ant.X ? 1 : -1;
            ant.State = AntState.Placing;
            ant.Cooldown = _settings.DropSeconds;
            // Reserva o ponto e pede novo cálculo, para as outras formigas buscarem outro.
            _reserved.Add(_grid.ToIndex(ant.DigX, ant.DigY));
            _builtMarkVersion = -1;
            return true;
        }

        void FinishPlace(Ant ant)
        {
            // Se o alvo mudou no meio do caminho, continua com a terra na mão e procura outro.
            ant.State = AntState.Hauling;
            bool adjacent = Mathf.Abs(ant.DigX - ant.X) <= 1 && Mathf.Abs(ant.DigY - ant.Y) <= 1;
            if (!adjacent)
                return;
            // Sem marca de construção, o alvo era um slot de reboco de sala.
            if (!_grid.IsBuildMarked(ant.DigX, ant.DigY))
            {
                FinishLining(ant);
                return;
            }
            if (!IsFillable(ant.DigX, ant.DigY, false) || AntAt(ant.DigX, ant.DigY))
                return;

            // Terra solta voltaria a escorrer; encaixada, fica onde foi posta (e continua escavável). Na marca de cogumelo vai
            // o cogumelo colhido dos pulgões, que é permanente (pedido do desenvolvedor em 2026-10-22). Enquanto a colônia
            // não fabrica cogumelo (MushroomFromSoil), a terra serve de substrato, mas esse cogumelo some em 1 minuto.
            bool mushroom = _grid.IsGlowMushroomMarked(ant.DigX, ant.DigY);
            bool carriesMushroom = ant.Carried == CellMaterial.GlowMushroom;
            bool fleeting = mushroom && !carriesMushroom;
            if (mushroom ? fleeting && !_mushroomFromSoil : carriesMushroom)
                return;
            _grid.Set(ant.DigX, ant.DigY, mushroom ? CellMaterial.GlowMushroom : CellMaterials.ToPacked(ant.Carried),
                      mushroom ? (byte)128 : ant.CarriedShade);
            if (mushroom)
            {
                MushroomsPlanted++;
                if (fleeting)
                    _grid.SetFleetingGlow(ant.DigX, ant.DigY);
            }
            // Marca como obra: do lado de fora a formiga anda por dentro dela (AntNavigation.IsOutdoorBuilt).
            _grid.SetBuilt(ant.DigX, ant.DigY, true);
            Emit(SfxId.Build, ant.DigX, ant.DigY);
            EmitFx(FxId.Build, ant.DigX, ant.DigY, ant.Carried);
            ant.DropTop();
            // Sobrou terra na mão: segue para o próximo ponto da obra.
            ant.State = ant.CarriedCount > 0 ? AntState.Hauling : AntState.Idle;
        }

        void UpdateCarrying(Ant ant)
        {
            if (ant.DumpSide < 0)
                AssignDumpSide(ant);
            if (ant.DumpSide < 0)
            {
                Wander(ant);
                return;
            }
            FlowField field = _dumpSides[ant.DumpSide].Field;
            int d = field.Get(ant.X, ant.Y);
            if (d == FlowField.Unreachable && TrySwitchDumpSide(ant))
            {
                field = _dumpSides[ant.DumpSide].Field;
                d = field.Get(ant.X, ant.Y);
            }
            if (d == FlowField.Unreachable)
            {
                Wander(ant);
                return;
            }
            if (d > 0)
            {
                if (!StepDownhill(ant, field))
                    Wander(ant);
                return;
            }

            // Dentro da faixa de despejo: anda até o X sorteado para espalhar a pilha.
            if (ant.X != ant.DumpTargetX && StepTowardsDumpTarget(ant))
                return;
            if (!TryDrop(ant) && !ClimbToDrop(ant))
                Wander(ant);
        }

        /// <summary>
        /// Sem vazio logo acima para soltar o grão (está dentro do monte ou sob uma planta): sobe pela face do bloco, dentro da
        /// faixa de despejo, até chegar ao topo. Antes do monte ser caminhável por dentro, ela ficava presa na borda.
        /// </summary>
        bool ClimbToDrop(Ant ant)
        {
            FlowField field = _dumpSides[ant.DumpSide].Field;
            // Reto para cima primeiro; depois as diagonais de cima (índices de AntNavigation.Dx/Dy).
            foreach (int k in ClimbDirections)
            {
                int nx = ant.X + AntNavigation.Dx[k];
                int ny = ant.Y + AntNavigation.Dy[k];
                if (field.Get(nx, ny) != 0 || !AntNavigation.IsWalkable(_grid, nx, ny))
                    continue;
                MoveTo(ant, k);
                return true;
            }
            return false;
        }

        static readonly int[] ClimbDirections = { 2, 4, 6 };

        /// <summary>O lado escolhido ficou inalcançável (ex.: túnel desabou): escolhe de novo entre os alcançáveis, se houver.</summary>
        bool TrySwitchDumpSide(Ant ant)
        {
            bool anyReachable = false;
            foreach (DumpSide side in _dumpSides)
                anyReachable |= side.Field.Get(ant.X, ant.Y) != FlowField.Unreachable;
            if (!anyReachable)
                return false;
            AssignDumpSide(ant);
            return true;
        }

        bool StepTowardsDumpTarget(Ant ant)
        {
            FlowField field = _dumpSides[ant.DumpSide].Field;
            int bestK = -1;
            int bestDistance = Mathf.Abs(ant.X - ant.DumpTargetX);
            for (int k = 0; k < 8; k++)
            {
                int nx = ant.X + AntNavigation.Dx[k];
                int ny = ant.Y + AntNavigation.Dy[k];
                if (field.Get(nx, ny) != 0 || !AntNavigation.IsWalkable(_grid, nx, ny))
                    continue;
                int distance = Mathf.Abs(nx - ant.DumpTargetX);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestK = k;
                }
            }
            if (bestK < 0)
                return false;
            MoveTo(ant, bestK);
            return true;
        }

        bool TryDrop(Ant ant)
        {
            for (int i = 0; i < 3; i++)
            {
                int x = ant.X + (i == 0 ? 0 : i == 1 ? -1 : 1);
                int y = ant.Y + 1;
                if (!_grid.InBounds(x, y) || _grid.IsSolid(x, y))
                    continue;

                _grid.Set(x, y, CellMaterials.ToDumped(ant.Carried), ant.CarriedShade);
                _grid.SetRuin(x, y, true); // resto despejado: a água o desgasta (pedra solta → terra → areia → some, REQ-177)
                Emit(SfxId.Drop, x, y);
                EmitFx(FxId.Drop, x, y, ant.Carried);
                ant.DropTop();
                // O pixel solto já conta no monte (DumpLoad): sai dos que estão a caminho.
                if (ant.DumpSide >= 0 && ant.DumpPixels > 0)
                {
                    ant.DumpPixels--;
                    _dumpSides[ant.DumpSide].InFlight--;
                }
                ant.Cooldown = _settings.DropSeconds;
                // Terra que só voltou ao despejo (construção cancelada) não é entrega nova.
                if (!ant.ReturningSoil)
                {
                    StoredPixels++;
                    TotalDelivered++;
                }
                // Ainda tem carga: continua despejando, um pixel por vez, na mesma faixa.
                if (ant.CarriedCount > 0)
                    return true;
                ReleaseDumpSide(ant);
                ant.State = AntState.Idle;
                ant.ReturningSoil = false;
                return true;
            }
            return false;
        }

        /// <summary>Anda para o vizinho caminhável de menor distância no campo (desempate em <see cref="AntNavigation.Downhill"/>).</summary>
        bool StepDownhill(Ant ant, FlowField field)
        {
            int chosen = DownhillDirection(ant.X, ant.Y, field, ant.LastMove);
            if (chosen < 0)
                return false;
            MoveTo(ant, chosen);
            return true;
        }

        /// <summary>Direção do vizinho caminhável de menor distância; -1 = nenhum desce (ver <see cref="AntNavigation.Downhill"/>).</summary>
        int DownhillDirection(int x, int y, FlowField field, int previous) =>
            AntNavigation.Downhill(_grid, field, _rng, x, y, previous);

        /// <summary>
        /// Anda a esmo, preferindo seguir em frente. <paramref name="region"/> limita às células alcançadas por esse
        /// campo e <paramref name="roomLabel"/> às da sala com esse rótulo.
        /// </summary>
        void Wander(Ant ant, FlowField region = null, int roomLabel = 0)
        {
            int forward = 0;
            int any = 0;
            Span<int> forwardMoves = stackalloc int[8];
            for (int k = 0; k < 8; k++)
            {
                int nx = ant.X + AntNavigation.Dx[k];
                int ny = ant.Y + AntNavigation.Dy[k];
                if (!AntNavigation.IsWalkable(_grid, nx, ny))
                    continue;
                if (region != null && region.Get(nx, ny) == FlowField.Unreachable)
                    continue;
                if (roomLabel != 0 && _roomLabel[_grid.ToIndex(nx, ny)] != roomLabel)
                    continue;
                _candidates[any++] = k;
                if (AntNavigation.Dx[k] == ant.FacingX)
                    forwardMoves[forward++] = k;
            }

            if (any == 0)
            {
                // Presa fora da região (campo ainda não recalculado): anda sem o limite. A rainha nunca sai da sala.
                if (region != null)
                    Wander(ant);
                else
                    ant.Cooldown = 1f / SpeedOf(ant);
                return;
            }
            // Prefere seguir em frente; às vezes (ou sem saída à frente) muda de rumo.
            int pick = forward > 0 && _rng.NextDouble() < 0.85
                ? forwardMoves[_rng.Next(forward)]
                : _candidates[_rng.Next(any)];
            MoveTo(ant, pick);
        }

        void MoveTo(Ant ant, int direction)
        {
            int dx = AntNavigation.Dx[direction];
            int dy = AntNavigation.Dy[direction];
            float step = (dx != 0 && dy != 0 ? 1.4142f : 1f) / SpeedOf(ant);
            // O chicote acelera a contagem do Cooldown (StepAnt): o desenho do passo acompanha.
            BeginMove(ant, step / WhipRate(ant));
            ant.X += dx;
            ant.Y += dy;
            ant.LastMove = direction;
            if (dx != 0)
                ant.FacingX = dx;
            ant.Cooldown += step;
            if (ant.Cooldown < 0f)
                ant.Cooldown = 0f;
        }

        // ---- operária com teto (documento 49, frente C): a galeria melhora até o teto de ColonySettings e nunca piora o que
        // a cena já dá (com a cena sem penalidade, o teto abaixo de 1 não muda nada).

        /// <summary>Fator de velocidade da operária sobre <see cref="ColonySettings.AntSpeed"/>: penalidade da cena × Passo (OP), até o teto.</summary>
        public float WorkerSpeedFactor =>
            Mathf.Max(_settings.WorkerSpeedRate, Mathf.Min(_settings.WorkerSpeedRate * Effects.WorkerSpeedRate, _settings.WorkerMaxSpeedRate));

        /// <summary>
        /// Fator da operária sobre o tempo de um tipo de bloco: penalidade da cena × a linha de quebra dele (REQ-080), até o
        /// piso de <see cref="ColonySettings.WorkerMinDigTimeFactor"/> (o mesmo para folha, folha coletável e bloco).
        /// </summary>
        float WorkerTimeFactor(float line) =>
            Mathf.Min(_settings.WorkerTaskTimeFactor, Mathf.Max(_settings.WorkerTaskTimeFactor * line, _settings.WorkerMinDigTimeFactor));

        /// <summary>Fator sobre o tempo de a operária cortar folha em pé (OQF).</summary>
        public float WorkerCutTimeFactor => WorkerTimeFactor(Effects.WorkerCutTime);

        /// <summary>Fator sobre o tempo de a operária pegar folha coletável (OQC).</summary>
        public float WorkerPickTimeFactor => WorkerTimeFactor(Effects.WorkerPickTime);

        /// <summary>Fator sobre o tempo de a operária quebrar bloco (OQB).</summary>
        public float WorkerDigTimeFactor => WorkerTimeFactor(Effects.WorkerDigTime);

        // ---- carga (REQ-080): a carregadora é a especialista em folha e água, a escavadora em terra (2026-10-25); quem não é
        // especialista sobe até 1 abaixo dela e a operária nunca fica abaixo da carga de base.

        /// <summary>Pedaços de planta por viagem da carregadora: base da árvore da rainha + LCF.</summary>
        public int CarrierPlantLoad => Tree.MaterialCapacity(AntRole.Carrier) + Effects.CarrierLoadBonus;

        /// <summary>Blocos de água por viagem da carregadora: o mesmo de base da planta + LCA.</summary>
        public int CarrierWaterLoad => Tree.MaterialCapacity(AntRole.Carrier) + Effects.CarrierWaterBonus;

        /// <summary>Terra por viagem da escavadora: base da árvore da rainha + ECT.</summary>
        public int DiggerSoilLoad => Tree.SoilCapacity(AntRole.Digger) + Effects.DiggerSoilBonus;

        /// <summary>
        /// Terra por viagem da carregadora: base da árvore da rainha + LCT, até a escavadora − 1 (os 6 da árvore viram 5; cada
        /// etapa da LCT exige a mesma etapa da ECT, então o teto só segura a base).
        /// </summary>
        public int CarrierSoilLoad => Mathf.Min(Tree.SoilCapacity(AntRole.Carrier) + Effects.CarrierSoilBonus, DiggerSoilLoad - 1);

        /// <summary>Pedaços de planta por viagem da operária: base + OCF, até a carregadora − 1.</summary>
        public int WorkerPlantLoad => WorkerLoad(Tree.MaterialCapacity(AntRole.Worker), Effects.WorkerPlantBonus, CarrierPlantLoad - 1);

        /// <summary>Blocos de água por viagem da operária: 1 + OCA, até a carregadora − 1.</summary>
        public int WorkerWaterLoad => WorkerLoad(1, Effects.WorkerWaterBonus, CarrierWaterLoad - 1);

        /// <summary>Terra por viagem da operária: base + OCT, até a escavadora − 1.</summary>
        public int WorkerSoilLoad => WorkerLoad(Tree.SoilCapacity(AntRole.Worker), Effects.WorkerSoilBonus, DiggerSoilLoad - 1);

        // Lixeira (REQ-102): a WCR soma o mesmo +1 à folha, à água e à terra, e ela fica, como a operária, 1 abaixo da
        // carregadora (folha, água) e da escavadora (terra).

        /// <summary>Pedaços de planta por viagem da lixeira: base + WCR, até a carregadora − 1.</summary>
        public int MiddenPlantLoad => WorkerLoad(Tree.MaterialCapacity(AntRole.Midden), Effects.MiddenLoadBonus, CarrierPlantLoad - 1);

        /// <summary>Blocos de água por viagem da lixeira: 1 + WCR, até a carregadora − 1.</summary>
        public int MiddenWaterLoad => WorkerLoad(1, Effects.MiddenLoadBonus, CarrierWaterLoad - 1);

        /// <summary>Terra por viagem da lixeira: base + WCR, até a escavadora − 1.</summary>
        public int MiddenSoilLoad => WorkerLoad(Tree.SoilCapacity(AntRole.Midden), Effects.MiddenLoadBonus, DiggerSoilLoad - 1);

        static int WorkerLoad(int baseLoad, int bonus, int ceiling) => Mathf.Max(baseLoad, Mathf.Min(baseLoad + bonus, ceiling));

        /// <summary>
        /// Fator de velocidade do papel sobre <see cref="ColonySettings.AntSpeed"/>: design, árvore da rainha e galerias, sem
        /// a situação do momento (carga, batalha, trilha, exterior). Também lido pela aba Atributos do painel da colônia.
        /// </summary>
        public float RoleSpeedFactor(AntRole role) =>
            AntRoles.SpeedFactor(role) * Tree.SpeedFactor(role) * Effects.GlobalSpeedRate // REQ-152: RVL vale para todas
            * (role == AntRole.Worker ? WorkerSpeedFactor
               : role == AntRole.Carrier ? Effects.CarrierSpeedRate : role == AntRole.Farmer ? Effects.FarmerSpeedRate
               : role == AntRole.Smelter ? Effects.SmelterSpeedRate : role == AntRole.Smith ? Effects.SmithSpeedRate
               : role == AntRole.Cook ? Effects.CookSpeedRate : role == AntRole.Medic ? Effects.MedicSpeedRate : 1f);

        // A rainha anda como as formigas do papel dela (o da classe escolhida; no ninho, o da operária), desde 2026-10-21.
        float SpeedOf(Ant ant) =>
            ant.SpeedOverride > 0f ? ant.SpeedOverride
            : _settings.AntSpeed * RoleSpeedFactor(ant.Role)
              * SituationalSpeedRate(ant)
              * (_idleStroll ? _settings.IdleSpeedRate : 1f)
              * (ant.Y > _grid.GetSurfaceY(ant.X) ? Effects.OutdoorSpeedRate : Effects.TrailSpeedRate);

        void PushOutOfSolid(Ant ant)
        {
            int y = ant.Y;
            while (y < _grid.Height - 1 && _grid.IsSolid(ant.X, y))
                y++;
            if (y != ant.Y)
            {
                ant.Y = y;
                SnapVisual(ant);
            }
        }

        // Ordem de preferência ao se agarrar: descer encostado (diagonais de baixo), lados, baixo, diagonais de cima, cima.
        // Índices de AntNavigation.Dx/Dy; a versão "Left" espelha para quem está virado para a esquerda.
        static readonly int[] ClingOrderRight = { 5, 7, 0, 1, 3, 4, 6, 2 };
        static readonly int[] ClingOrderLeft = { 7, 5, 1, 0, 3, 6, 4, 2 };

        bool TryCling(Ant ant)
        {
            int[] order = ant.FacingX >= 0 ? ClingOrderRight : ClingOrderLeft;
            foreach (int k in order)
            {
                if (!AntNavigation.IsWalkable(_grid, ant.X + AntNavigation.Dx[k], ant.Y + AntNavigation.Dy[k]))
                    continue;
                MoveTo(ant, k);
                return true;
            }
            return false;
        }

        void BeginMove(Ant ant, float duration)
        {
            ant.FromX = ant.X;
            ant.FromY = ant.Y;
            ant.MoveStart = SimulationTime;
            ant.MoveDuration = duration;
        }

        static void SnapVisual(Ant ant)
        {
            ant.FromX = ant.X;
            ant.FromY = ant.Y;
            ant.MoveDuration = 0f;
        }

        sealed class DumpSide
        {
            /// <summary>Abertura a que a faixa pertence (os dois lados de uma abertura têm o mesmo grupo).</summary>
            public readonly int Group;
            public readonly int MinX;
            public readonly int MaxX;
            public readonly FlowField Field;
            /// <summary>Pixels a caminho desta faixa (na mão das formigas que a escolheram e ainda não os soltaram).</summary>
            public int InFlight;
            /// <summary>Origens do campo: o céu caminhável das colunas, na ordem das colunas.</summary>
            public readonly List<int> Sources = new List<int>();
            /// <summary>
            /// Parte de cada coluna nas origens, o solo original (<see cref="PixelGrid.GetSurfaceY"/>) com que foi lida e se uma
            /// célula dela mudou de caminhável desde então (<see cref="AntColony.BuildDumpField"/>).
            /// </summary>
            public readonly List<int>[] Columns;
            public readonly int[] ColumnSurface;
            public readonly bool[] ColumnDirty;

            public DumpSide(int group, int minX, int maxX, FlowField field)
            {
                Group = group;
                MinX = minX;
                MaxX = maxX;
                Field = field;
                int width = maxX - minX + 1;
                Columns = new List<int>[width];
                for (int i = 0; i < width; i++)
                    Columns[i] = new List<int>();
                ColumnSurface = new int[width];
                ColumnDirty = new bool[width];
                for (int i = 0; i < width; i++)
                    ColumnDirty[i] = true;
            }
        }
    }
}
