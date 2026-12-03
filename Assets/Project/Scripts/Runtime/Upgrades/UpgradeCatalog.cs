using System;
using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;

namespace Fabula.Incrementant.Upgrades
{
    /// <summary>Aba da tela Evolução em que o nó aparece.</summary>
    public enum UpgradeTab
    {
        Hive,
        Queen,
    }

    /// <summary>
    /// Coluna do formigueiro do documento 46: a sala e as classes que trabalham nela. A ordem das colunas na tela é a de
    /// <see cref="UpgradeCatalog.Domains"/>, não a deste enum (domínio novo entra no fim).
    /// </summary>
    public enum UpgradeDomain
    {
        Root,
        Farm,
        Foraging,
        Cultivation,
        Dew,
        Nursery,
        Queen,
        Ants,
        Common,
        Works,
        Digging,
        Storage,
        Waste,
        Guard,
        Ores,
        Forge,
        /// <summary>Cuspideira (2026-10-26): o soldado fica em <see cref="Guard"/>.</summary>
        Spit,
        /// <summary>Aproveitamento dos blocos quebrados (2026-10-26): as linhas que tiram a chance de o bloco não render nada.</summary>
        Blocks,
    }

    /// <summary>Domínio e o nível do formigueiro em que fica o salão dele (documento 46, "Domínios").</summary>
    public readonly struct UpgradeDomainDef
    {
        public readonly UpgradeDomain Domain;
        public readonly int OriginTier;

        public UpgradeDomainDef(UpgradeDomain domain, int originTier)
        {
            Domain = domain;
            OriginTier = originTier;
        }
    }

    /// <summary>Câmara = compra única; galeria = melhoria com nível (documento 39 do design).</summary>
    public enum UpgradeKind
    {
        Chamber,
        Gallery,
    }

    /// <summary>Tipo de galeria: decide o crescimento do custo, o teto e o marco de multiplicador.</summary>
    public enum GalleryType
    {
        Physical,
        Economy,
        Combat,
    }

    /// <summary>Condição do mundo exigida além dos nós (selo no nó).</summary>
    public enum UpgradeCondition
    {
        None,
        FirstRaid,
        FiveRaids,
        FiftyAdults,
    }

    /// <summary>Requisito: outro nó comprado (<see cref="Level"/> 0) ou uma galeria num nível mínimo.</summary>
    public readonly struct UpgradeRequirement
    {
        public readonly string Id;
        public readonly int Level;

        public UpgradeRequirement(string id, int level)
        {
            Id = id;
            Level = level;
        }

        public override string ToString() => Level > 0 ? $"{Id} Nv {Level}" : Id;
    }

    /// <summary>
    /// Um nó das duas abas da tela Evolução. Os números vêm de <c>Docs/04_Data/39_Melhorias_incrementais_valores.xlsx</c>
    /// (aprovados em 2026-10-19); textos ficam na tabela de localização (<see cref="Texts.Loc"/>).
    /// </summary>
    public sealed class UpgradeDef
    {
        public string Id { get; }
        public UpgradeTab Tab { get; }
        /// <summary>Ramo (direção do túnel) dentro da aba: índice em <see cref="UpgradeCatalog.Branches"/>.</summary>
        public int Branch { get; }
        /// <summary>0 = câmara central; 1 a 4 = anéis A1 a A4.</summary>
        public int Ring { get; }
        /// <summary>Coluna do formigueiro do documento 46 (tabela de posição de <see cref="UpgradeCatalog"/>).</summary>
        public UpgradeDomain Domain { get; internal set; }
        /// <summary>
        /// Nível do formigueiro do documento 46 (0 = Câmara real, desce com o progresso). Chama-se Tier para não
        /// confundir com o nível da galeria. Nunca acima dos requisitos: o túnel só desce.
        /// </summary>
        public int Tier { get; internal set; } = -1;
        public bool Placed => Tier >= 0;
        public UpgradeKind Kind { get; }
        /// <summary>Custo da câmara ou do nível 1 da galeria, em nutrientes, como está na tabela (documento 49).</summary>
        public int BaseCost { get; }
        /// <summary>Custo da câmara ou do nível 1 da galeria, em nutrientes (desde o documento 49 é o da tabela, sem fator).</summary>
        public int Cost => BaseCost;
        /// <summary>Sala cujo pincel a câmara libera (documento 49), ou null.</summary>
        public PaintRoom? Unlocks { get; }
        public IReadOnlyList<UpgradeRequirement> Requires { get; }
        public UpgradeCondition Condition { get; }
        public GalleryType Type { get; }
        /// <summary>Nível máximo da galeria; 0 = sem teto.</summary>
        public int Cap { get; }
        /// <summary>Valor do atributo antes da galeria (já com as câmaras que o trocam).</summary>
        public float Base { get; }
        /// <summary>Efeito por nível: fração (modo %) ou unidade somada (modo absoluto).</summary>
        public float PerLevel { get; }
        public bool Additive { get; }
        /// <summary>Nó da árvore da rainha que já existe no jogo, ou null.</summary>
        public QueenNode? QueenNode { get; }
        /// <summary>Nó que já vem adquirido (centro, ou pincel que hoje é livre).</summary>
        public bool Initial { get; }
        /// <summary>Nó novo do documento 39 (não existe nas seções 17 a 28).</summary>
        public bool IsNew { get; }

        public bool IsCenter => Ring == 0;
        public bool Capped => Cap > 0;

        internal UpgradeDef(string id, UpgradeTab tab, int branch, int ring, UpgradeKind kind, int cost, UpgradeRequirement[] requires,
                            UpgradeCondition condition, GalleryType type, int cap, float baseValue, float perLevel, bool additive,
                            QueenNode? queenNode, bool initial, bool isNew, PaintRoom? unlocks = null)
        {
            Unlocks = unlocks;
            Id = id;
            Tab = tab;
            Branch = branch;
            Ring = ring;
            Kind = kind;
            BaseCost = cost;
            Requires = requires;
            Condition = condition;
            Type = type;
            Cap = cap;
            Base = baseValue;
            PerLevel = perLevel;
            Additive = additive;
            QueenNode = queenNode;
            Initial = initial;
            IsNew = isNew;
        }
    }

    /// <summary>
    /// Tabela dos nós da árvore e as fórmulas de custo, marco e profundidade. Desde o experimento do documento 49 (REQ-079,
    /// branch <c>experimento/arvore-habilidades</c>) a tabela do documento 39 foi apagada: o jogo começa com a sala da rainha
    /// e a de folhas em nutrientes, e cada outra sala é uma câmara que libera o pincel dela (<see cref="UpgradeDef.Unlocks"/>).
    /// A árvore da rainha (<see cref="QueenTree"/>) segue no código, mas nenhum nó dela está na tabela: as classes ficam
    /// travadas. Os efeitos antigos em <see cref="UpgradeEffects"/> ficam neutros (id fora da tabela).
    /// </summary>
    public static class UpgradeCatalog
    {
        // Parâmetros da planilha (aba Parametros).
        public const float GrowthPhysical = 1.35f;
        public const float GrowthEconomy = 1.15f;
        public const float GrowthCombat = 1.22f;
        // Crescimento por nível no jogo (REQ-077, documento 47): mais suave que o da planilha, para a compra seguinte estar
        // sempre perto. A planilha continua nas constantes acima e em BaseLevelCost.
        public const float LevelGrowthPhysical = 1.15f;
        public const float LevelGrowthEconomy = 1.12f;
        public const float LevelGrowthCombat = 1.15f;
        public const int MilestoneInterval = 10;
        public const float MilestoneFactor = 1.5f;
        public const int QualitativeMilestone = 25;
        public const int PointsPerChamber = 1;
        public const int PointsPerLevel = 1;
        public const int PointsPerCompletedGallery = 3;
        static readonly int[] RingDepth = { 0, 0, 5, 20, 50, 100 };

        /// <summary>
        /// Profundidade que abre cada nível do formigueiro (documento 49): câmaras compradas (sem as iniciais), níveis das
        /// galerias e +3 por galeria completa. Com as linhas em 5 etapas (REQ-080) o nível 1 dá até ~40, o 2 mais ~80, o 3 ~55,
        /// o 4 ~50: cada nível abre com cerca de dois terços do que os de cima permitem (25, 80, 130, 180). Suposição.
        /// </summary>
        static readonly int[] TierDepth = { 0, 0, 25, 80, 130, 180 };

        public static int TierCount => TierDepth.Length;
        /// <summary>Nós por câmara lateral (domínio + nível) antes de ela precisar se dividir (documento 46, regra 6).</summary>
        public const int MaxNodesPerSideChamber = 8;

        /// <summary>Colunas do formigueiro, da esquerda para a direita; a raiz fica no topo, fora delas.</summary>
        public static readonly UpgradeDomainDef[] Domains =
        {
            new UpgradeDomainDef(UpgradeDomain.Farm, 2),
            new UpgradeDomainDef(UpgradeDomain.Foraging, 2),
            new UpgradeDomainDef(UpgradeDomain.Cultivation, 1),
            new UpgradeDomainDef(UpgradeDomain.Dew, 1),
            new UpgradeDomainDef(UpgradeDomain.Nursery, 1),
            new UpgradeDomainDef(UpgradeDomain.Queen, 0),
            new UpgradeDomainDef(UpgradeDomain.Common, 0),
            new UpgradeDomainDef(UpgradeDomain.Ants, 2),
            new UpgradeDomainDef(UpgradeDomain.Guard, 3),
            new UpgradeDomainDef(UpgradeDomain.Spit, 3),
            new UpgradeDomainDef(UpgradeDomain.Digging, 2),
            new UpgradeDomainDef(UpgradeDomain.Blocks, 1),
            new UpgradeDomainDef(UpgradeDomain.Storage, 1),
            new UpgradeDomainDef(UpgradeDomain.Waste, 1),
            new UpgradeDomainDef(UpgradeDomain.Ores, 4),
            new UpgradeDomainDef(UpgradeDomain.Forge, 5),
        };

        /// <summary>Chave do texto do ramo, por aba (a ordem é a direção do túnel na tela).</summary>
        public static readonly string[][] Branches =
        {
            new[]
            {
                "tree.branch.hive.cultivation", "tree.branch.hive.nursery", "tree.branch.hive.storage", "tree.branch.hive.waste",
                "tree.branch.hive.dew", "tree.branch.hive.works", "tree.branch.hive.outside", "tree.branch.hive.defense",
            },
            new[]
            {
                "tree.branch.queen", "tree.branch.common", "tree.branch.carrier", "tree.branch.cutter",
                "tree.branch.digger", "tree.branch.gardener", "tree.branch.nurse", "tree.branch.soldier",
            },
        };

        const int Cultivo = 0, Bercario = 1, Deposito = 2, Residuos = 3, Orvalho = 4, Obra = 5, Exterior = 6, Defesa = 7;
        const int Rainha = 0, Comum = 1, Carregadora = 2, Cortadeira = 3, Escavadora = 4, Jardineira = 5, Cuidadora = 6, Soldado = 7;

        static readonly List<UpgradeDef> Defs = new List<UpgradeDef>();
        static readonly Dictionary<string, UpgradeDef> ById = new Dictionary<string, UpgradeDef>();

        public static IReadOnlyList<UpgradeDef> All => Defs;

        static UpgradeCatalog()
        {
            const UpgradeTab H = UpgradeTab.Hive;
            // Documento 49 (REQ-079), frente B: só as salas. Cada câmara libera o pincel de uma sala; a da rainha e a de folhas em
            // nutrientes (a fonte de nutriente do começo: 1 folha → 1 nutriente) já vêm adquiridas. Custos assumidos na faixa do
            // documento 47 (N1 2 a 6 N, N2 6 a 30, N3 30 a 125, N4 125 a 780, N5 780 a 2400). Ids de duas letras, sem dígito,
            // para não colidir com os do catálogo antigo num save.
            Center(H, "P0", Obra);
            Room("QR", Obra, 1, 0, "P0", PaintRoom.Queen, initial: true);
            Room("FN", Residuos, 1, 0, "P0", PaintRoom.WasteNutrient, initial: true);
            Room("NU", Cultivo, 1, 3, "P0", PaintRoom.Nutrient);
            Room("BE", Bercario, 1, 4, "P0", PaintRoom.Nursery);
            Room("DA", Deposito, 1, 5, "NU", PaintRoom.FoodStore);
            Room("DC", Deposito, 1, 6, "P0", PaintRoom.BlockStore);
            Room("OR", Orvalho, 1, 6, "P0", PaintRoom.Dew);
            Room("DW", Deposito, 2, 12, "OR", PaintRoom.WaterStore);
            Room("RF", Residuos, 2, 10, "FN", PaintRoom.Waste);
            Room("FA", Residuos, 2, 14, "RF", PaintRoom.WasteLeaves);
            Room("TA", Residuos, 2, 16, "RF", PaintRoom.WasteDirt);
            Room("DS", Deposito, 2, 15, "TA", PaintRoom.SandStore);
            Room("PU", Exterior, 2, 25, "BE", PaintRoom.Farm);
            Room("DM", Deposito, 3, 40, "DA", PaintRoom.MushroomStore);
            Room("DL", Deposito, 3, 45, "DA", PaintRoom.LitterStore);
            Room("DN", Deposito, 3, 50, "DA", PaintRoom.NectarStore);
            Room("MI", Deposito, 4, 150, "DC", PaintRoom.OreStore);
            Room("FU", Deposito, 4, 220, "MI", PaintRoom.Smelter);
            Room("FO", Deposito, 5, 800, "FU", PaintRoom.Forge);
            Room("AF", Deposito, 5, 900, "FO", PaintRoom.Armory);
            Room("AR", Deposito, 5, 900, "FO", PaintRoom.Wardrobe);
            // Postos de vigia (pedido do desenvolvedor em 2026-10-26): pintados na superfície, cada um pela classe que espera nele.
            Room("GS", Defesa, 3, 50, "S0", PaintRoom.SoldierPost);
            Room("GK", Defesa, 3, 55, "K0", PaintRoom.SpitterPost);

            // Frente C: galerias da operária comum, cada uma até um teto que a deixa a mais fraca do formigueiro (os tetos de
            // verdade ficam em ColonySettings e limitam o efeito; aqui só o passo por nível e quantos níveis cabem).
            // Passo: velocidade +2,5% por nível (cena: 0,8 → 0,9 da velocidade base em 5 níveis). Base 24 = a do design.
            Gallery(UpgradeTab.Queen, "OP", Comum, 1, 2, "P0", GalleryType.Physical, 5, 24f, 0.025f);
            Live("OP");

            // REQ-080: classes, cada uma pela sala onde trabalha (a árvore da rainha guarda a compra; custo daqui).
            Queen("F0", Cortadeira, 2, 12, "NU", Colony.QueenNode.F0);
            Queen("J0", Jardineira, 2, 14, "NU", Colony.QueenNode.J0);
            Queen("L0", Carregadora, 2, 12, "DA", Colony.QueenNode.L0);
            Queen("E0", Escavadora, 2, 15, "DC", Colony.QueenNode.E0);
            Queen("N0", Cuidadora, 2, 15, "BE", Colony.QueenNode.N0);
            Queen("W0", Comum, 3, 40, "RF", Colony.QueenNode.W0, UpgradeCondition.FirstRaid);
            Queen("S0", Soldado, 3, 45, "P0", Colony.QueenNode.S0, UpgradeCondition.FirstRaid);
            Queen("K0", Soldado, 3, 50, "S0", Colony.QueenNode.K0, UpgradeCondition.FirstRaid);
            Queen("Z0", Jardineira, 3, 45, "PU", Colony.QueenNode.Z0);

            // REQ-080: linhas de 5 etapas, uma por nível do formigueiro (carregadora e cortadeira: as duas primeiras no nível 2,
            // onde elas abrem). Etapa de velocidade = galeria de 2 níveis; de carga = 1 nível (+1). Cada etapa exige a anterior
            // completa. Custos na faixa de cada nível (documento 47); assumidos.
            int[] workerTiers = { 1, 2, 3, 4, 5 }, classTiers = { 2, 2, 3, 4, 5 };
            int[] speedCosts = { 3, 10, 40, 150, 800 }, loadCosts = { 5, 15, 60, 250, 1000 }, classCosts = { 8, 20, 60, 250, 1000 };
            // Ilhas (pedido do desenvolvedor em 2026-10-26): as linhas da operária e as dos blocos saíam todas da Câmara real e
            // o anel 1 virava um leque de raios. Cada grupo agora sai de uma câmara de entrada barata, sem efeito próprio, como
            // as linhas das classes saem do nó da classe: OQ (quebra), OL (carga) e BL (aproveitamento dos blocos).
            Chamber("OQ", Comum, 1, 2, "P0");
            Chamber("OL", Comum, 1, 2, "P0");
            Chamber("BL", Escavadora, 1, 2, "P0");
            Place(UpgradeDomain.Common, 1, "OQ,OL");
            Place(UpgradeDomain.Blocks, 1, "BL");
            // Operária: quebra de folha (cortar a planta em pé), de folha coletável (pegar o pedaço caído) e de bloco (terra),
            // −4% no tempo por nível até o piso de ColonySettings.WorkerMinDigTimeFactor.
            SpeedLine(UpgradeDomain.Common, Comum, "OQF", workerTiers, speedCosts, -0.04f, "OQ");
            SpeedLine(UpgradeDomain.Common, Comum, "OQC", workerTiers, speedCosts, -0.04f, "OQ");
            SpeedLine(UpgradeDomain.Common, Comum, "OQB", workerTiers, speedCosts, -0.04f, "OQ");
            // Carga da operária: +1 por etapa, até 1 abaixo da carregadora (folha, água) e da escavadora (terra). A etapa que só
            // vale com a carregadora melhor exige a etapa dela: folha 2 + k precisa da carregadora com 4 + (k − 1).
            LoadLine(UpgradeDomain.Common, Comum, "OCF", workerTiers, loadCosts, 2f, "OL", k => k >= 2 ? "LCF" + (k - 1) : null);
            LoadLine(UpgradeDomain.Common, Comum, "OCA", workerTiers, loadCosts, 1f, "OL", k => k >= 3 ? "LCA" + (k - 2) : null);
            // Terra: até a escavadora − 1, então da etapa 3 em diante (3 + k > 5) exige a carga da escavadora k − 2.
            LoadLine(UpgradeDomain.Common, Comum, "OCT", workerTiers, loadCosts, 3f, "OL", k => k >= 3 ? "ECT" + (k - 2) : null);
            // Carregadora: a especialista em folha e água (4), +1 por etapa. Na terra fica um abaixo da escavadora (5 contra
            // 6), e cada etapa exige a mesma etapa da escavadora (pedido do desenvolvedor em 2026-10-25).
            LoadLine(UpgradeDomain.Storage, Carregadora, "LCF", classTiers, classCosts, 4f, "L0", k => null);
            LoadLine(UpgradeDomain.Storage, Carregadora, "LCA", classTiers, classCosts, 4f, "L0", k => null);
            LoadLine(UpgradeDomain.Storage, Carregadora, "LCT", classTiers, classCosts, 5f, "L0", k => "ECT" + k);
            // Cortadeira: cortar folha e pegar folha coletável, −5% no tempo por nível (0,5 → ~0,3 do tempo da comum sem penalidade).
            SpeedLine(UpgradeDomain.Foraging, Cortadeira, "FQF", classTiers, classCosts, -0.05f, "F0");
            SpeedLine(UpgradeDomain.Foraging, Cortadeira, "FQC", classTiers, classCosts, -0.05f, "F0");
            // Escavadora, a especialista em terra (pedido do desenvolvedor em 2026-10-25), na coluna Escavação: quebrar bloco
            // −5% no tempo por nível (0,5 → ~0,3 do tempo da comum sem penalidade), carga de terra 6 → 11 e a quebra de rocha
            // (câmara no nível 3, depois a linha curta do tempo de quebrar rocha, −8% por nível). Valores e custos assumidos.
            SpeedLine(UpgradeDomain.Digging, Escavadora, "EQB", classTiers, classCosts, -0.05f, "E0");
            LoadLine(UpgradeDomain.Digging, Escavadora, "ECT", classTiers, classCosts, 6f, "E0", k => null);
            Chamber("ER", Escavadora, 3, 60, "E0");
            Place(UpgradeDomain.Digging, 3, "ER");
            SpeedLine(UpgradeDomain.Digging, Escavadora, "ERQ", new[] { 3, 4, 5 }, new[] { 80, 300, 1000 }, -0.08f, "ER");

            // Ovos (pedido do desenvolvedor em 2026-10-25): ovo mais barato de cada classe que a rainha já põe, −6% por nível
            // em 5 níveis (0,7 do custo), cada um pelo nó que libera a classe. Custos assumidos (documento 47).
            EggCost("VO", Comum, 1, 6, "BE");
            EggCost("VF", Cortadeira, 2, 20, "F0");
            EggCost("VL", Carregadora, 2, 20, "L0");
            EggCost("VE", Escavadora, 2, 22, "E0");
            EggCost("VJ", Jardineira, 2, 22, "J0");
            EggCost("VN", Cuidadora, 2, 22, "N0");
            // Vagas de adulta (área útil ÷ células por formiga): mais vagas por célula (+5% por nível) e menos espaço por
            // formiga (−4% por nível), cada uma em 5 etapas de 2 níveis pelo berçário. Juntas, ~2,4× as vagas. Assumido.
            SpeedLine(UpgradeDomain.Nursery, Bercario, "VCC", workerTiers, speedCosts, 0.05f, "BE");
            SpeedLine(UpgradeDomain.Nursery, Bercario, "VEF", workerTiers, speedCosts, -0.04f, "BE");

            // Cuidadora (pedido do desenvolvedor em 2026-10-26), no berçário: crias por cuidadora (1 → 6), cuidado mais rápido
            // (−5% no tempo de 5 s por nível, ~0,6 com tudo), chance de ovo a mais na postura (+5% por etapa, até 25%) e larva
            // econômica (cada etapa tira uma mamada: as do meio, depois a do começo; a do fim fica). Os níveis do formigueiro
            // repartem as etapas para nenhuma câmara lateral passar de 8 nós. Custos assumidos (documento 47).
            LoadLine(UpgradeDomain.Nursery, Cuidadora, "NCR", new[] { 2, 3, 3, 4, 5 }, new[] { 20, 60, 80, 250, 1000 }, 1f, "N0", k => null);
            SpeedLine(UpgradeDomain.Nursery, Cuidadora, "NQC", new[] { 3, 3, 4, 4, 5 }, new[] { 60, 80, 250, 320, 1000 }, -0.05f, "N0");
            LoadLine(UpgradeDomain.Nursery, Cuidadora, "NOV", new[] { 3, 4, 4, 5, 5 }, new[] { 60, 250, 320, 1000, 1300 }, 0f, "N0", k => null);
            LoadLine(UpgradeDomain.Nursery, Cuidadora, "NAL", new[] { 3, 4, 5 }, new[] { 70, 280, 1100 }, 0f, "N0", k => null);

            // Jardineira (pedido do desenvolvedor em 2026-10-26), todas pelo J0. No Cultivo: rendimento do canteiro (JNR, +1
            // nutriente por etapa, 2 → 4), raiz firme (JPL, +10% por etapa de chance de a planta ficar no canteiro depois de
            // brotar) e mãos verdes (JQC, −5% por nível no tempo do canteiro que a jardineira cuida). No Orvalho: gota dupla (JAG,
            // +10% por etapa de chance de a folha render o dobro de água) e ritmo do orvalho (JQO, +10% por nível no quanto a
            // jardineira acelera a gota). Valores e custos assumidos (documento 47).
            LoadLine(UpgradeDomain.Cultivation, Jardineira, "JNR", new[] { 3, 4 }, new[] { 60, 250 }, 2f, "J0", k => null);
            LoadLine(UpgradeDomain.Cultivation, Jardineira, "JPL", new[] { 2, 3, 3, 4, 5 }, new[] { 22, 60, 80, 250, 1000 }, 0f, "J0", k => null);
            SpeedLine(UpgradeDomain.Cultivation, Jardineira, "JQC", new[] { 2, 2, 3, 4, 5 }, new[] { 20, 30, 60, 250, 1000 }, -0.05f, "J0");
            LoadLine(UpgradeDomain.Dew, Jardineira, "JAG", new[] { 2, 3, 3, 4, 5 }, new[] { 22, 60, 80, 250, 1000 }, 0f, "J0", k => null);
            SpeedLine(UpgradeDomain.Dew, Jardineira, "JQO", new[] { 2, 2, 3, 4, 5 }, new[] { 20, 30, 60, 250, 1000 }, 0.1f, "J0");

            // Soldado (pedido do desenvolvedor em 2026-10-26), na coluna Guarda, todas pelo S0. Etapas de 2 níveis; dano, vida,
            // recuperação e investida somam por nível (UpgradeEffects.LineGain): +10% de dano e de vida por nível (3 → 6 de dano,
            // 18 → 36 de vida), −10% na espera para curar (10 s → 4 s) e +5% de velocidade em batalha (+30%). A prontidão (SPT)
            // manda o soldado ao posto de vigia dele no aviso e no ataque. Valores e custos assumidos (documento 47).
            Chamber("SPT", Soldado, 3, 70, "S0,GS");
            Place(UpgradeDomain.Guard, 3, "SPT");
            SpeedLine(UpgradeDomain.Guard, Soldado, "SDN", new[] { 3, 3, 4, 4, 5 }, new[] { 60, 80, 250, 320, 1000 }, 0.1f, "S0");
            SpeedLine(UpgradeDomain.Guard, Soldado, "SVD", new[] { 3, 4, 4, 5, 5 }, new[] { 60, 250, 320, 1000, 1300 }, 0.1f, "S0");
            SpeedLine(UpgradeDomain.Guard, Soldado, "SRG", new[] { 4, 4, 5 }, new[] { 250, 320, 1000 }, -0.1f, "S0");
            SpeedLine(UpgradeDomain.Guard, Soldado, "SVB", new[] { 4, 5, 5 }, new[] { 280, 1000, 1300 }, 0.05f, "S0");
            EggCost("VS", Soldado, 3, 60, "S0", UpgradeDomain.Guard);
            // Cuspideira (mesmo pedido), na coluna Cuspideira, todas pelo K0: dano do cuspe +10% por nível somado (2 → 4),
            // cadência −5% por nível no intervalo entre cuspes (multiplica: 1,5 s → ~0,9 s), alcance +1 célula por etapa (8 → 13)
            // e vida +10% por nível (multiplica: 8 → ~14). A prontidão (KPT) faz o mesmo que a do soldado. Nenhuma linha tem duas
            // etapas no nível 3: o K0 já é filho do S0 nesse nível e o terceiro degrau sairia do anel da árvore radial.
            Chamber("KPT", Soldado, 3, 75, "K0,GK");
            Place(UpgradeDomain.Spit, 3, "KPT");
            SpeedLine(UpgradeDomain.Spit, Soldado, "KDN", new[] { 3, 4, 4, 5, 5 }, new[] { 60, 250, 320, 1000, 1300 }, 0.1f, "K0");
            SpeedLine(UpgradeDomain.Spit, Soldado, "KCD", new[] { 3, 4, 4, 5, 5 }, new[] { 60, 250, 320, 1000, 1300 }, -0.05f, "K0");
            LoadLine(UpgradeDomain.Spit, Soldado, "KAL", new[] { 3, 4, 4, 5, 5 }, new[] { 70, 280, 350, 1100, 1400 }, 8f, "K0", k => null);
            SpeedLine(UpgradeDomain.Spit, Soldado, "KVD", new[] { 4, 5, 5 }, new[] { 250, 1000, 1300 }, 0.1f, "K0");
            EggCost("VK", Soldado, 3, 60, "K0", UpgradeDomain.Spit);

            // Aproveitamento dos blocos (pedido do desenvolvedor em 2026-10-26): quebrar um bloco tem 80% de chance de não render
            // nada (ColonySettings.EmptyBreakChance); cada bloco tem a sua linha, 5 etapas de 2 níveis com −6 pontos por nível,
            // até 20%. Terra, terra solta, grama, areia e terra adubada desde o nível 1, pela câmara BL; serapilheira pelo depósito dela, rocha pela
            // Quebra de rocha e os minérios pelo depósito de minério. Custos assumidos (documento 47).
            int[] lateTiers = { 3, 4, 4, 5, 5 }, lateCosts = { 60, 250, 320, 1000, 1300 };
            int[] oreTiers = { 4, 4, 5, 5, 5 }, oreCosts = { 200, 300, 900, 1200, 1500 };
            SpeedLine(UpgradeDomain.Blocks, Escavadora, "BTE", workerTiers, speedCosts, -EmptyBreakCutPerLevel, "BL");
            SpeedLine(UpgradeDomain.Blocks, Escavadora, "BTS", workerTiers, speedCosts, -EmptyBreakCutPerLevel, "BL");
            SpeedLine(UpgradeDomain.Blocks, Escavadora, "BGR", workerTiers, speedCosts, -EmptyBreakCutPerLevel, "BL");
            SpeedLine(UpgradeDomain.Blocks, Escavadora, "BAR", workerTiers, speedCosts, -EmptyBreakCutPerLevel, "BL");
            SpeedLine(UpgradeDomain.Blocks, Escavadora, "BAD", workerTiers, speedCosts, -EmptyBreakCutPerLevel, "BL");
            SpeedLine(UpgradeDomain.Blocks, Escavadora, "BSE", lateTiers, lateCosts, -EmptyBreakCutPerLevel, "DL");
            SpeedLine(UpgradeDomain.Blocks, Escavadora, "BRO", lateTiers, lateCosts, -EmptyBreakCutPerLevel, "ER");
            SpeedLine(UpgradeDomain.Blocks, Escavadora, "BCO", oreTiers, oreCosts, -EmptyBreakCutPerLevel, "MI");
            SpeedLine(UpgradeDomain.Blocks, Escavadora, "BFE", oreTiers, oreCosts, -EmptyBreakCutPerLevel, "MI");
            SpeedLine(UpgradeDomain.Blocks, Escavadora, "BOU", oreTiers, oreCosts, -EmptyBreakCutPerLevel, "MI");

            // ---------------- posição no formigueiro (domínio, nível); o nível é o anel da tabela acima.
            Place(UpgradeDomain.Root, 0, "P0");
            Place(UpgradeDomain.Queen, 1, "QR");
            Place(UpgradeDomain.Common, 1, "OP");
            Place(UpgradeDomain.Ants, 2, "F0,J0,L0,E0,N0");
            Place(UpgradeDomain.Ants, 3, "W0,S0,K0,Z0");
            Place(UpgradeDomain.Cultivation, 1, "NU");
            Place(UpgradeDomain.Nursery, 1, "BE");
            Place(UpgradeDomain.Dew, 1, "OR");
            Place(UpgradeDomain.Storage, 1, "DA,DC");
            Place(UpgradeDomain.Storage, 2, "DW,DS");
            Place(UpgradeDomain.Storage, 3, "DM,DL,DN");
            Place(UpgradeDomain.Waste, 1, "FN");
            Place(UpgradeDomain.Waste, 2, "RF,FA,TA");
            Place(UpgradeDomain.Farm, 2, "PU");
            Place(UpgradeDomain.Ores, 4, "MI,FU");
            Place(UpgradeDomain.Forge, 5, "FO,AF,AR");
            Place(UpgradeDomain.Guard, 3, "GS");
            Place(UpgradeDomain.Spit, 3, "GK");
        }

        // ---------------------------------------------------------------- consulta

        public static UpgradeDef Find(string id) => id != null && ById.TryGetValue(id, out UpgradeDef def) ? def : null;

        public static UpgradeDef Get(string id) =>
            Find(id) ?? throw new ArgumentException($"Nó de evolução desconhecido: '{id}'.", nameof(id));

        /// <summary>Nós da aba, na ordem da tabela (é a ordem dos widgets montados pelo setup).</summary>
        public static List<UpgradeDef> OfTab(UpgradeTab tab)
        {
            var list = new List<UpgradeDef>();
            foreach (UpgradeDef def in Defs)
                if (def.Tab == tab)
                    list.Add(def);
            return list;
        }

        /// <summary>O nó do catálogo que corresponde a um nó da árvore da rainha, ou null (documento 49: nenhum está na tabela).</summary>
        public static UpgradeDef Of(QueenNode node) => Find(node.ToString());

        /// <summary>Galerias que já têm sistema no jogo (as câmaras de sala sempre têm; ver <see cref="UpgradeBoard.HasSystem"/>).</summary>
        static readonly HashSet<string> LiveIds = new HashSet<string>();

        public static bool IsLive(string id) => LiveIds.Contains(id);

        /// <summary>Linha de etapas do nó ("OQF" para "OQF3"), ou null se o nó não é etapa de uma linha (REQ-080).</summary>
        public static string LineOf(string id) =>
            id != null && id.Length == 4 && char.IsDigit(id[3]) && char.IsLetter(id[0]) && char.IsLetter(id[2]) ? id.Substring(0, 3) : null;

        /// <summary>Pontos que cada nível de uma linha de aproveitamento tira da chance de o bloco não render nada.</summary>
        public const float EmptyBreakCutPerLevel = 0.06f;

        /// <summary>
        /// Linha de aproveitamento do bloco quebrado ("BTE" para a terra), ou null se o material não é bloco com chance de vir
        /// vazio: planta, folha solta, entulho (o jogador quer que suma) e cogumelo luminoso (item que o jogador pôs) ficam de fora.
        /// As variantes compactadas e a terra mole contam como o bloco de origem.
        /// </summary>
        public static string BlockLineOf(CellMaterial material)
        {
            switch (material)
            {
                case CellMaterial.Dirt:
                case CellMaterial.Mud: return "BTE";
                case CellMaterial.Spoil:
                case CellMaterial.PackedSpoil: return "BTS";
                case CellMaterial.Grass: return "BGR";
                case CellMaterial.Sand:
                case CellMaterial.PackedSand: return "BAR";
                case CellMaterial.Compost: return "BAD";
                case CellMaterial.Litter: return "BSE";
                case CellMaterial.Rock: return "BRO";
                case CellMaterial.CopperOre: return "BCO";
                case CellMaterial.IronOre: return "BFE";
                case CellMaterial.GoldOre: return "BOU";
                default: return null;
            }
        }

        /// <summary>A câmara que libera o pincel da sala, ou null se nenhuma libera (pincel livre).</summary>
        public static UpgradeDef UnlockerOf(PaintRoom room)
        {
            foreach (UpgradeDef def in Defs)
                if (def.Unlocks == room)
                    return def;
            return null;
        }

        /// <summary>Nós da coluna, na ordem da tabela.</summary>
        public static List<UpgradeDef> OfDomain(UpgradeDomain domain)
        {
            var list = new List<UpgradeDef>();
            foreach (UpgradeDef def in Defs)
                if (def.Domain == domain && def.Placed)
                    list.Add(def);
            return list;
        }

        /// <summary>Nível do salão da coluna (a raiz fica no 0).</summary>
        public static int OriginTier(UpgradeDomain domain)
        {
            foreach (UpgradeDomainDef d in Domains)
                if (d.Domain == domain)
                    return d.OriginTier;
            return 0;
        }

        /// <summary>Profundidade exigida para o nível do formigueiro abrir (0 nos níveis 0 e 1).</summary>
        public static int DepthToOpenTier(int tier) => TierDepth[Math.Max(0, Math.Min(tier, TierDepth.Length - 1))];

        /// <summary>Profundidade exigida para o anel abrir (0 no centro e em A1).</summary>
        public static int DepthToOpen(int ring) => RingDepth[Math.Max(0, Math.Min(ring, RingDepth.Length - 1))];

        // ---------------------------------------------------------------- fórmulas (documento 39, "Fórmulas")

        /// <summary>Crescimento por nível da planilha (documento 39); só <see cref="BaseLevelCost"/> usa.</summary>
        public static float Growth(GalleryType type) =>
            type == GalleryType.Physical ? GrowthPhysical : type == GalleryType.Economy ? GrowthEconomy : GrowthCombat;

        /// <summary>Crescimento por nível no jogo (documento 47).</summary>
        public static float LevelGrowth(GalleryType type) =>
            type == GalleryType.Physical ? LevelGrowthPhysical : type == GalleryType.Economy ? LevelGrowthEconomy : LevelGrowthCombat;

        /// <summary>Custo do nível <paramref name="level"/> (o próximo a comprar, a partir de 1): custo base × r^(n−1).</summary>
        public static int LevelCost(UpgradeDef def, int level)
        {
            if (def.Kind == UpgradeKind.Chamber)
                return def.Cost;
            if (level < 1 || (def.Capped && level > def.Cap))
                return 0;
            return (int)Math.Round(def.Cost * Math.Pow(LevelGrowth(def.Type), level - 1), MidpointRounding.AwayFromZero);
        }

        /// <summary>Custo do nível na planilha, sem o fator do nível do formigueiro (os testes que travam o documento 39 usam este).</summary>
        public static int BaseLevelCost(UpgradeDef def, int level)
        {
            if (def.Kind == UpgradeKind.Chamber)
                return def.BaseCost;
            if (level < 1 || (def.Capped && level > def.Cap))
                return 0;
            return (int)Math.Round(def.BaseCost * Math.Pow(Growth(def.Type), level - 1), MidpointRounding.AwayFromZero);
        }

        /// <summary>Custo de comprar <paramref name="count"/> níveis a partir do nível atual (para no teto).</summary>
        public static long CostOfLevels(UpgradeDef def, int currentLevel, int count, out int bought)
        {
            long total = 0;
            bought = 0;
            for (int n = currentLevel + 1; bought < count && (!def.Capped || n <= def.Cap); n++, bought++)
                total += LevelCost(def, n);
            return total;
        }

        /// <summary>Quantos níveis o saldo paga a partir do nível atual (botão MÁX), e o custo deles.</summary>
        public static long MaxAffordable(UpgradeDef def, int currentLevel, long budget, out int bought)
        {
            long total = 0;
            bought = 0;
            for (int n = currentLevel + 1; !def.Capped || n <= def.Cap; n++)
            {
                int cost = LevelCost(def, n);
                if (total + cost > budget)
                    break;
                total += cost;
                bought++;
            }
            return total;
        }

        /// <summary>Multiplicador do marco: 1,5 a cada 10 níveis nas galerias de economia e combate; 1 nas físicas.</summary>
        public static float MilestoneMultiplier(UpgradeDef def, int level) =>
            def.Type == GalleryType.Physical ? 1f : (float)Math.Pow(MilestoneFactor, level / MilestoneInterval);

        /// <summary>Valor do atributo no nível dado (modo %: base × (1 + efeito × n × marco); absoluto: base + efeito × n).</summary>
        public static float ValueAt(UpgradeDef def, int level)
        {
            if (def.Capped)
                level = Math.Min(level, def.Cap);
            return def.Additive ? def.Base + def.PerLevel * level : def.Base * (1f + def.PerLevel * level * MilestoneMultiplier(def, level));
        }

        /// <summary>Próximo nível com marco (multiplicador ou o qualitativo do nível 25), ou 0 se a galeria não tem marco.</summary>
        public static int NextMilestone(UpgradeDef def, int level)
        {
            if (def.Kind != UpgradeKind.Gallery || def.Type == GalleryType.Physical)
                return 0;
            int next = (level / MilestoneInterval + 1) * MilestoneInterval;
            return level < QualitativeMilestone && QualitativeMilestone < next ? QualitativeMilestone : next;
        }

        // ---------------------------------------------------------------- montagem da tabela

        static void Center(UpgradeTab tab, string id, int branch, QueenNode? queen = null) =>
            Add(new UpgradeDef(id, tab, branch, 0, UpgradeKind.Chamber, 0, Array.Empty<UpgradeRequirement>(), UpgradeCondition.None,
                               GalleryType.Physical, 0, 0, 0, false, queen, initial: true, isNew: false));

        static void Live(string id) => LiveIds.Add(id);

        /// <summary>Nó que libera uma classe (REQ-080): a compra é da árvore da rainha; o custo e o lugar são daqui.</summary>
        static void Queen(string id, int branch, int ring, int cost, string requires, QueenNode node,
                          UpgradeCondition condition = UpgradeCondition.None) =>
            Add(new UpgradeDef(id, UpgradeTab.Queen, branch, ring, UpgradeKind.Chamber, cost, Parse(requires), condition,
                               GalleryType.Physical, 0, 0, 0, false, node, QueenTree.Def(node).Initial, isNew: false));

        /// <summary>Câmara de compra única com sistema na aba da rainha (habilidade de classe, não sala nem nó da QueenTree).</summary>
        static void Chamber(string id, int branch, int ring, int cost, string requires)
        {
            Add(new UpgradeDef(id, UpgradeTab.Queen, branch, ring, UpgradeKind.Chamber, cost, Parse(requires), UpgradeCondition.None,
                               GalleryType.Physical, 0, 0, 0, false, null, initial: false, isNew: true));
            Live(id);
        }

        /// <summary>Linha de velocidade em 5 etapas: galerias de 2 níveis com <paramref name="perLevel"/> no tempo, em sequência.</summary>
        static void SpeedLine(UpgradeDomain domain, int branch, string line, int[] tiers, int[] costs, float perLevel, string first)
        {
            for (int k = 1; k <= tiers.Length; k++)
            {
                string id = line + k;
                Gallery(UpgradeTab.Queen, id, branch, tiers[k - 1], costs[k - 1], k == 1 ? first : line + (k - 1) + ":2",
                        GalleryType.Physical, 2, 1f, perLevel);
                Place(domain, tiers[k - 1], id);
                Live(id);
            }
        }

        /// <summary>
        /// Ovo mais barato de uma classe: galeria de 5 níveis, −6% no custo por nível, no berçário (ou na coluna da classe,
        /// quando o berçário já tem as câmaras laterais cheias).
        /// </summary>
        static void EggCost(string id, int branch, int tier, int cost, string requires, UpgradeDomain domain = UpgradeDomain.Nursery)
        {
            Gallery(UpgradeTab.Queen, id, branch, tier, cost, requires, GalleryType.Physical, 5, 1f, -0.06f);
            Place(domain, tier, id);
            Live(id);
        }

        /// <summary>
        /// Linha de carga em 5 etapas: galerias de 1 nível que somam +1 à carga de <paramref name="baseLoad"/>. <paramref name="extra"/>
        /// dá o requisito a mais da etapa k (ou null); só as <paramref name="liveStages"/> primeiras têm sistema.
        /// </summary>
        static void LoadLine(UpgradeDomain domain, int branch, string line, int[] tiers, int[] costs, float baseLoad, string first,
                             Func<int, string> extra, int liveStages = 5)
        {
            for (int k = 1; k <= tiers.Length; k++)
            {
                string id = line + k;
                string requires = k == 1 ? first : line + (k - 1) + ":1";
                if (extra(k) is string more)
                    requires += "," + more + ":1";
                Gallery(UpgradeTab.Queen, id, branch, tiers[k - 1], costs[k - 1], requires, GalleryType.Physical, 1,
                        baseLoad + k - 1, 1f, additive: true);
                Place(domain, tiers[k - 1], id);
                if (k <= liveStages)
                    Live(id);
            }
        }

        /// <summary>Câmara que libera o pincel de uma sala (documento 49).</summary>
        static void Room(string id, int branch, int ring, int cost, string requires, PaintRoom room, bool initial = false) =>
            Add(new UpgradeDef(id, UpgradeTab.Hive, branch, ring, UpgradeKind.Chamber, cost, Parse(requires), UpgradeCondition.None,
                               GalleryType.Physical, 0, 0, 0, false, null, initial, isNew: true, unlocks: room));

        static void Gallery(UpgradeTab tab, string id, int branch, int ring, int cost, string requires, GalleryType type, int cap,
                            float baseValue, float perLevel, bool additive = false, UpgradeCondition condition = UpgradeCondition.None) =>
            Add(new UpgradeDef(id, tab, branch, ring, UpgradeKind.Gallery, cost, Parse(requires), condition, type, cap, baseValue,
                               perLevel, additive, null, initial: false, isNew: true));

        static void Add(UpgradeDef def)
        {
            Defs.Add(def);
            ById.Add(def.Id, def);
        }

        /// <summary>Põe os nós "a,b,c" na câmara lateral (domínio, nível). Id desconhecido ou repetido é erro da tabela.</summary>
        static void Place(UpgradeDomain domain, int tier, string ids)
        {
            foreach (string raw in ids.Split(','))
            {
                UpgradeDef def = Get(raw.Trim());
                if (def.Placed)
                    throw new InvalidOperationException($"Nó de evolução '{def.Id}' posicionado duas vezes no formigueiro.");
                def.Domain = domain;
                def.Tier = tier;
            }
        }

        /// <summary>"C4,J+1:10" → C4 comprado e J+1 no nível 10.</summary>
        static UpgradeRequirement[] Parse(string requires)
        {
            string[] parts = requires.Split(',');
            var result = new UpgradeRequirement[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                string[] pair = parts[i].Trim().Split(':');
                result[i] = new UpgradeRequirement(pair[0], pair.Length > 1 ? int.Parse(pair[1]) : 0);
            }
            return result;
        }
    }
}
