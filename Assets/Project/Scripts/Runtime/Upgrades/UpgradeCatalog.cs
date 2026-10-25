using System;
using System.Collections.Generic;
using Fabula.Incrementant.Colony;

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
        /// galerias e +3 por galeria completa. O nível 1 dá até 26 (5 salas e as três galerias da operária completas), então
        /// N2 abre com 5, N3 com 14, N4 com 24 e N5 com 30: os mais fundos pedem as salas dos níveis de cima. Suposição.
        /// </summary>
        static readonly int[] TierDepth = { 0, 0, 5, 14, 24, 30 };

        public static int TierCount => TierDepth.Length;
        /// <summary>Nós por câmara lateral (domínio + nível) antes de ela precisar se dividir (documento 46, regra 6).</summary>
        public const int MaxNodesPerSideChamber = 8;

        /// <summary>Colunas do formigueiro, da esquerda para a direita; a raiz fica no topo, fora delas.</summary>
        public static readonly UpgradeDomainDef[] Domains =
        {
            new UpgradeDomainDef(UpgradeDomain.Farm, 2),
            new UpgradeDomainDef(UpgradeDomain.Cultivation, 1),
            new UpgradeDomainDef(UpgradeDomain.Dew, 1),
            new UpgradeDomainDef(UpgradeDomain.Nursery, 1),
            new UpgradeDomainDef(UpgradeDomain.Queen, 0),
            new UpgradeDomainDef(UpgradeDomain.Common, 0),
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

            // Frente C: galerias da operária comum, cada uma até um teto que a deixa a mais fraca do formigueiro (os tetos de
            // verdade ficam em ColonySettings e limitam o efeito; aqui só o passo por nível e quantos níveis cabem).
            // Passo: velocidade +2,5% por nível (cena: 0,8 → 0,9 da velocidade base em 5 níveis). Base 24 = a do design.
            Gallery(UpgradeTab.Queen, "OP", Comum, 1, 2, "P0", GalleryType.Physical, 5, 24f, 0.025f);
            // Mandíbula: tempo de quebrar bloco −7% por nível (cena: 1,67 → piso 1,1 do tempo do material em 5 níveis).
            Gallery(UpgradeTab.Queen, "OM", Comum, 1, 3, "P0", GalleryType.Physical, 5, 1f, -0.07f);
            // Carga: +1 por nível; terra 3 → 5, planta 2 → 3 (o teto da planta chega no primeiro nível).
            Gallery(UpgradeTab.Queen, "OC", Comum, 1, 5, "P0", GalleryType.Physical, 2, 3f, 1f, additive: true);

            // ---------------- posição no formigueiro (domínio, nível); o nível é o anel da tabela acima.
            Place(UpgradeDomain.Root, 0, "P0");
            Place(UpgradeDomain.Queen, 1, "QR");
            Place(UpgradeDomain.Common, 1, "OP,OM,OC");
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
