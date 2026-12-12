using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fabula.Incrementant.Upgrades
{
    /// <summary>
    /// Árvore radial da tela Evolução (pedido do desenvolvedor em 2026-10-26, depois do mockup aprovado): a Câmara real no
    /// centro e cada nível do formigueiro (<see cref="UpgradeDef.Tier"/>) num anel em volta dela, mais fundo quanto mais longe.
    /// Cada nó desce do primeiro requisito (o pai; os outros requisitos não têm túnel e só aparecem com o nó selecionado).
    /// Os filhos da raiz abrem os ramos, um por domínio (<see cref="BranchOrder"/>), e cada ramo ocupa uma fatia proporcional ao
    /// número de pontas (nós sem filhos) que tem; uma linha de etapas vira um raio. Um filho no mesmo nível do pai fica
    /// <see cref="SubStep"/> mais para fora. Coordenadas em pixels de UI, y para cima, centro em (0, 0); o primeiro ramo fica
    /// centrado no topo e os outros seguem no sentido horário.
    /// </summary>
    public sealed class UpgradeRadialLayout
    {
        /// <summary>Fatia de um ramo: o domínio do filho da raiz que a abre, os ângulos (radianos, de <see cref="Start"/> a <see cref="End"/>, com End &lt; Start) e os nós.</summary>
        public sealed class Branch
        {
            public UpgradeDomain Domain;
            public float Start, End;
            public readonly List<string> Members = new List<string>();
            public float Middle => (Start + End) * 0.5f;
        }

        /// <summary>
        /// Raio do nível 1 (o primeiro anel em volta da Câmara real). Cada linha nova é uma ponta a mais e estreita as fatias do
        /// primeiro anel: 300 → 350 com as linhas da cuidadora e da jardineira (2026-10-26), quando os losangos de OQF1, OQC1 e
        /// OQB1 se tocavam (UpgradeRadialLayoutTests.ClickDiamondsDoNotOverlap); 350 → 500 com as do soldado e da cuspideira
        /// (mesmo dia): no topo do anel os filhos da operária ficam a ~6,3° um do outro, quase lado a lado, e o espaço entre os
        /// losangos é ~0,11 × o raio (precisa de 52,5); 500 → 540 com as linhas de aproveitamento dos blocos (mesmo dia: OQC1 e
        /// OQB1 a 50 de 52,5). Em 2026-12-03, com a árvore rolável (REQ-098), nós maiores (×1,3) e tudo mais espaçado:
        /// <see cref="Spacing"/> multiplica raio, anel e degrau. 540 → 560 em 2026-12-05 com a fundidora e a ferreira (REQ-114:
        /// OQB1 e OCF1 a 76 de 77); 560 → 620 no mesmo dia com as linhas das duas (OQB1 e OCF1 a 73 de 77 com 580); 620 → 640
        /// com o depósito de nutrientes (REQ-115, câmara DU: OQB1 e OCF1 a 77,06 de 77,35); 640 → 660 com a cozinheira e as
        /// linhas dela (REQ-119: OQB1 e OCF1 a 75,12 de 77,35; a 660, 77,24); 680 → 800 com as 27 linhas de área (REQ-124:
        /// OQF1 e OQC1 a 73,7 de 77,35; a 720, OQC1 e OQB1 a 74,07; a 760, OQB1 e OCF1 a 73,83); 800 → 820 com a linha do
        /// dedo (DDN, 2026-12-07: um ramo novo da raiz, OQB1 e OCF1 a 77 de 77,35); 820 → 840 com a coluna do hospital
        /// (REQ-142, 2026-12-07: OQB1 e OCF1 a 77,12 de 77,35); 840 → 860 com as linhas da médica (REQ-144, 2026-12-07:
        /// OQB1 e OCF1 a 76,87 de 77,35); 860 → 900 com as 6 linhas de equipamento (2026-12-07: OQB1 e OCF1 a 74,79 de 77,35); 900 → 940 com as 5 linhas
        /// globais da rainha (REQ-152, 2026-12-07: OQB1 e OCF1 a 75 de 77,35).
        /// Em 2026-12-08 (REQ-164/165, o anel central estava vazio: 18 nós no anel 1, num círculo de 9449 px) os anéis passaram
        /// a se arrumar um a um (<see cref="Relax"/>): o raio do nível 1 é o menor (a partir de <see cref="MinFirstRadius"/>) em
        /// que os nós de cada anel cabem nele com folga, em vez de crescer a cada linha nova.
        /// Em 2026-12-09 (escolha do desenvolvedor "afastar só os anéis cheios": os anéis 3 e 4 estavam a 85% e os filhos saíam
        /// até 59° do pai) cada nível passou a ter o raio próprio (<see cref="SolveTierRadii"/>).
        /// </summary>
        public static float FirstRadius => TierRadius(1);

        static float[] _tierRadii;
        /// <summary>Menor raio do nível 1: o disco central ainda cabe a Câmara real e o círculo dos nós iniciais (<see cref="HubRadius"/>).</summary>
        public const float MinFirstRadius = 330f * Spacing;
        /// <summary>
        /// Parte do círculo que os nós de um anel podem ocupar: o resto é folga para cada nó ficar perto do pai. 0,85 até
        /// 2026-12-09: anel cheio assim escorregava inteiro e as linhas atravessavam a árvore na diagonal (até 59° do pai).
        /// </summary>
        const float RingFill = 0.7f;
        /// <summary>
        /// Arco que um nó pede no anel dele, de centro a centro com o vizinho: o losango (91 px na câmara, 77 na galeria) e o
        /// selo do canto, com folga para a caverna em volta.
        /// </summary>
        public static float NodeGap(UpgradeDef def) => def.Kind == UpgradeKind.Gallery ? 95f : 115f;
        /// <summary>Distância entre os anéis de dois níveis seguidos.</summary>
        public const float RingWidth = 220f * Spacing;
        /// <summary>
        /// Escala das distâncias da árvore (pedido do desenvolvedor em 2026-12-03, opção B do mockup): maior que o aumento das
        /// galerias (×1,47) para sobrar folga entre elas; a ×1,5 ficariam tão apertadas quanto antes.
        /// </summary>
        public const float Spacing = 1.6f;
        /// <summary>
        /// Quanto mais para fora fica um filho no mesmo nível do pai. 70 (62 até 2026-10-26): dois nós alinhados nunca se tocam,
        /// em qualquer ângulo; a 62, MI e FU se tocavam quando o ramo Depósitos ficava perto de um eixo.
        /// </summary>
        public const float SubStep = 70f * Spacing;
        /// <summary>Fração do anel antes do raio do nível (o resto fica depois, para os filhos do mesmo nível: o degrau 2, 140, cabe nos 65%).</summary>
        const float RingLead = 0.35f;
        /// <summary>Folga em volta do anel de fora: cabem os nomes dos nós e dos ramos.</summary>
        public const float Margin = 320f;
        /// <summary>
        /// Raio do círculo dos nós que já começam adquiridos (<see cref="UpgradeDef.Initial"/>), dentro do disco da Câmara real
        /// (pedido do desenvolvedor em 2026-12-03: no anel 1 eles pareciam uma compra a fazer). 30% do disco (~220): perto da
        /// coroa, dentro da caverna central, com uns 90 de folga entre os ícones (era metade do disco, fora da caverna).
        /// </summary>
        public static float HubRadius => Math.Max(RingInner(1) * 0.3f, MinHubRadius);
        /// <summary>
        /// Menor raio do círculo dos nós iniciais: com o nível 1 colado na Câmara real (2026-12-08, o disco central estava
        /// vazio), 30% do disco deixaria os ícones em cima do losango do centro.
        /// </summary>
        const float MinHubRadius = 160f;
        /// <summary>Distância angular entre dois nós iniciais sem filhos, a partir de baixo (radianos).</summary>
        const float HubStep = 0.7f;
        /// <summary>Pontos de cada túnel (curva de Bézier amostrada).</summary>
        public const int TunnelSamples = 16;

        /// <summary>Ordem dos ramos no sentido horário a partir do topo (domínio do filho da raiz); domínio fora da lista vem depois, na ordem de <see cref="UpgradeCatalog.Domains"/>.</summary>
        public static readonly UpgradeDomain[] BranchOrder =
        {
            UpgradeDomain.Common, UpgradeDomain.Queen, UpgradeDomain.Ants, UpgradeDomain.Nursery, UpgradeDomain.Dew,
            UpgradeDomain.Cultivation, UpgradeDomain.Storage, UpgradeDomain.Waste,
        };

        /// <summary>
        /// Grupo de galerias (pedido do desenvolvedor em 2026-10-26, com captura das linhas de aproveitamento em raios soltos):
        /// as galerias de uma mesma ilha (a câmara mais próxima acima delas, ou a Câmara real) que caem no mesmo nível dividem um
        /// buraco só. Só existe com 2 nós ou mais. Desde 2026-12-08 (REQ-166) cada galeria tem o túnel dela, do pai até ela: o
        /// túnel único até o centro do grupo fazia as linhas saírem de um ponto vazio.
        /// </summary>
        public sealed class Group
        {
            /// <summary>"ilha@nível" (ex.: "BL@2").</summary>
            public string Key;
            /// <summary>Câmara da ilha (ou a Câmara real).</summary>
            public string Anchor;
            public int Tier;
            /// <summary>Nós do grupo, pelo ângulo e depois pelo raio: o buraco passa por eles nessa ordem.</summary>
            public readonly List<string> Members = new List<string>();
            /// <summary>
            /// Pares de nós vizinhos (índices em <see cref="Members"/>), até <see cref="GroupReach"/> um do outro: o corredor
            /// da sala do grupo. Nós longe de todos ficam fora e viram uma mancha própria (REQ-167).
            /// </summary>
            public readonly List<Vector2Int> Edges = new List<Vector2Int>();
            /// <summary>Trios de nós vizinhos dois a dois (índices em <see cref="Members"/>): o miolo da sala, preenchido.</summary>
            public readonly List<Vector3Int> Triangles = new List<Vector3Int>();
        }

        /// <summary>
        /// Maior distância entre dois nós do grupo que ainda dividem a sala (REQ-167, 2026-12-09, escolha do desenvolvedor:
        /// "mancha lisa única"). Cobre o passo dos nós num anel (~95–115) e a diagonal de dois anéis vizinhos (~150), mas não
        /// junta nós de lados opostos do ramo.
        /// </summary>
        public const float GroupReach = 160f;

        readonly Dictionary<string, Group> _groupOf = new Dictionary<string, Group>();
        readonly List<Group> _groups = new List<Group>();

        public IReadOnlyList<Group> Groups => _groups;
        /// <summary>Grupo do nó, ou null (câmara, ou galeria sozinha no nível da ilha).</summary>
        public Group GroupOf(string id) => _groupOf.TryGetValue(id, out Group g) ? g : null;

        readonly Dictionary<string, Vector2> _positions = new Dictionary<string, Vector2>();
        readonly Dictionary<string, float> _angle = new Dictionary<string, float>();
        readonly Dictionary<string, float> _radius = new Dictionary<string, float>();
        readonly Dictionary<string, string> _parent = new Dictionary<string, string>();
        readonly Dictionary<string, List<string>> _children = new Dictionary<string, List<string>>();
        readonly Dictionary<string, int> _leaves = new Dictionary<string, int>();
        /// <summary>Fatia que o nó pede (<see cref="Weigh"/>): reparte o ângulo do pai entre os filhos.</summary>
        readonly Dictionary<string, float> _weight = new Dictionary<string, float>();
        readonly Dictionary<string, Branch> _branchOf = new Dictionary<string, Branch>();
        readonly List<Branch> _branches = new List<Branch>();

        public IReadOnlyDictionary<string, Vector2> Positions => _positions;
        public IReadOnlyList<Branch> Branches => _branches;
        /// <summary>Id da Câmara real (o nó da raiz no centro).</summary>
        public string RootId { get; }
        public Rect Bounds { get; }

        public float Angle(string id) => _angle[id];
        public float Radius(string id) => _radius[id];
        /// <summary>Pai do nó na árvore (o primeiro requisito); null na raiz.</summary>
        public string Parent(string id) => _parent.TryGetValue(id, out string p) ? p : null;
        /// <summary>Ramo do nó; null na raiz e nos nós iniciais (<see cref="IsHub"/>).</summary>
        public Branch BranchOf(string id) => _branchOf.TryGetValue(id, out Branch b) ? b : null;
        /// <summary>O requisito tem túnel (é o pai do nó); os outros só aparecem com o nó selecionado.</summary>
        public bool IsTunnel(string requirement, string id) => Parent(id) == requirement;

        /// <summary>
        /// Nó que já começa adquirido e fica dentro da Câmara real, fora dos ramos: não abre fatia própria (só os filhos dele
        /// contam) e não tem caverna (o disco central já é o salão).
        /// </summary>
        public static bool IsHub(UpgradeDef def) => def.Initial && def.Domain != UpgradeDomain.Root;
        public static bool IsHub(string id) => IsHub(UpgradeCatalog.Get(id));

        /// <summary>Raio do nível na árvore (o centro é o nível 0).</summary>
        public static float TierRadius(int tier)
        {
            if (tier <= 0)
                return 0f;
            _tierRadii ??= SolveTierRadii();
            return _tierRadii[Math.Min(tier, _tierRadii.Length - 1)];
        }

        /// <summary>
        /// Borda de dentro e de fora do anel do nível (o anel 0 é o disco central). Um anel começa onde acaba o de dentro: o que
        /// se afastou para ter folga (<see cref="SolveTierRadii"/>) ganha uma faixa mais larga antes dos nós.
        /// </summary>
        public static float RingInner(int tier) =>
            tier <= 0 ? 0f : tier == 1 ? TierRadius(1) - RingWidth * RingLead : RingOuter(tier - 1);
        public static float RingOuter(int tier) =>
            tier <= 0 ? RingInner(1)
            : TierRadius(tier) + RingWidth * (1f - RingLead) + (tier == UpgradeCatalog.TierCount - 1 ? LastRingExtra : 0f);

        static float _lastRingExtra = -1f;

        /// <summary>
        /// Quanto o anel de fora cresce além do normal (decisão do desenvolvedor em 2026-12-05, REQ-114): nos outros anéis cabem
        /// o nó e dois degraus para fora (<see cref="SubStep"/>), mas as linhas da ferreira só cabem no último nível, então ele
        /// estica um degrau por nó encadeado a mais. Não há anel depois dele para tocar.
        /// </summary>
        static float LastRingExtra
        {
            get
            {
                if (_lastRingExtra < 0f)
                {
                    int last = UpgradeCatalog.TierCount - 1, deepest = 0;
                    var memo = new Dictionary<string, int>();
                    foreach (UpgradeDef def in UpgradeCatalog.All)
                        if (def.Tier == last)
                            deepest = Math.Max(deepest, SubOf(def, memo));
                    _lastRingExtra = Math.Max(0, deepest - 2) * SubStep;
                }
                return _lastRingExtra;
            }
        }

        /// <summary>Degrau do nó no anel dele (o mesmo cálculo de <see cref="Place"/>): +1 por pai encadeado no mesmo nível.</summary>
        static int SubOf(UpgradeDef def, Dictionary<string, int> memo)
        {
            if (memo.TryGetValue(def.Id, out int known))
                return known;
            int sub = 0;
            if (def.Domain != UpgradeDomain.Root && def.Requires.Count > 0)
            {
                UpgradeDef parent = UpgradeCatalog.Get(def.Requires[0].Id);
                if (parent.Domain != UpgradeDomain.Root && !IsHub(parent) && parent.Tier == def.Tier)
                    sub = SubOf(parent, memo) + 1;
            }
            return memo[def.Id] = sub;
        }
        public static float OuterRadius => RingOuter(UpgradeCatalog.TierCount - 1);

        /// <summary>
        /// Fatia (em radianos) que o nó e o que vem embaixo dele pedem: o maior entre o arco do próprio nó (<see cref="NodeGap"/>
        /// no raio dele) e a soma das fatias dos filhos. A raiz e os nós iniciais não pedem arco (ficam no disco central). Dá só
        /// a proporção das fatias, o ângulo de partida de cada nó; <see cref="Relax"/> acerta o anel depois.
        /// </summary>
        float Weigh(string id, Dictionary<string, int> subs)
        {
            float sum = 0f;
            foreach (string child in Children(id))
                sum += Weigh(child, subs);
            UpgradeDef def = UpgradeCatalog.Get(id);
            float own = 0f;
            if (def.Domain != UpgradeDomain.Root && !IsHub(def))
                own = NodeGap(def) / (TierRadius(def.Tier) + SubOf(def, subs) * SubStep);
            return _weight[id] = Math.Max(own, sum);
        }

        /// <summary>
        /// Raio de cada nível, de dentro para fora: o menor que fica a pelo menos <see cref="RingWidth"/> do nível de dentro (o
        /// nível 1, a partir de <see cref="MinFirstRadius"/>) e em que, em cada anel do nível (degrau 0, 1, 2…), a soma dos arcos
        /// dos nós (<see cref="NodeGap"/>) ocupa no máximo <see cref="RingFill"/> do círculo. Assim só os anéis cheios se
        /// afastam, e o nível 1 continua colado na Câmara real.
        /// </summary>
        static float[] SolveTierRadii()
        {
            var demand = new Dictionary<(int tier, int sub), float>();
            var subs = new Dictionary<string, int>();
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                if (def.Domain == UpgradeDomain.Root || IsHub(def))
                    continue;
                var key = (def.Tier, SubOf(def, subs));
                demand.TryGetValue(key, out float sum);
                demand[key] = sum + NodeGap(def);
            }
            var radii = new float[Math.Max(2, UpgradeCatalog.TierCount)];
            for (int tier = 1; tier < radii.Length; tier++)
            {
                float r = tier == 1 ? MinFirstRadius : radii[tier - 1] + RingWidth;
                foreach (KeyValuePair<(int tier, int sub), float> pair in demand)
                    if (pair.Key.tier == tier)
                        r = Math.Max(r, pair.Value / (Mathf.PI * 2f * RingFill) - pair.Key.sub * SubStep);
                radii[tier] = Mathf.Ceil(r);
            }
            return radii;
        }

        /// <summary>
        /// Arruma os anéis um a um, de dentro para fora (pedido do desenvolvedor em 2026-12-08, REQ-164/165: os ramos deixam de
        /// ser fatias retas). Cada nó parte do ângulo da fatia dele, deslocado o quanto o pai se deslocou, e os nós do mesmo
        /// raio são empurrados para os lados, sem trocar de ordem, só o necessário para ficarem a <see cref="NodeGap"/> um do
        /// outro (regressão isotônica: o menor desvio total que respeita as distâncias).
        /// </summary>
        void Relax()
        {
            var start = new Dictionary<string, float>(_angle);
            var levels = new SortedDictionary<int, List<string>>();
            foreach (KeyValuePair<string, float> pair in _radius)
            {
                if (pair.Value <= 0f || IsHub(pair.Key))
                    continue;
                int key = Mathf.RoundToInt(pair.Value);
                if (!levels.TryGetValue(key, out List<string> list))
                    levels[key] = list = new List<string>();
                list.Add(pair.Key);
            }
            foreach (KeyValuePair<int, List<string>> level in levels)
            {
                List<string> ids = level.Value;
                float radius = level.Key;
                ids.Sort((a, b) => start[a].CompareTo(start[b]));
                int n = ids.Count;
                var target = new float[n];
                var sep = new float[n]; // sep[i]: de ids[i] até o seguinte (o último até o primeiro, dando a volta)
                for (int i = 0; i < n; i++)
                {
                    string parent = Parent(ids[i]);
                    bool moved = parent != null && parent != RootId && !IsHub(parent);
                    // O ângulo final do pai pode ter ganho uma volta inteira no corte do anel dele: só o desvio conta.
                    float shift = moved ? Mathf.Repeat(_angle[parent] - start[parent] + Mathf.PI, Mathf.PI * 2f) - Mathf.PI : 0f;
                    target[i] = start[ids[i]] + shift;
                    sep[i] = (NodeGap(UpgradeCatalog.Get(ids[i])) + NodeGap(UpgradeCatalog.Get(ids[(i + 1) % n]))) * 0.5f / radius;
                }
                // Corta o círculo onde sobra mais espaço entre dois vizinhos.
                int cut = n - 1;
                float best = float.MinValue;
                for (int i = 0; i < n; i++)
                {
                    float next = i == n - 1 ? target[0] + Mathf.PI * 2f : target[i + 1];
                    float slack = next - target[i] - sep[i];
                    if (slack > best)
                    {
                        best = slack;
                        cut = i;
                    }
                }
                var order = new int[n];
                var t = new float[n];
                var offset = new float[n];
                for (int k = 0; k < n; k++)
                {
                    int i = (cut + 1 + k) % n;
                    order[k] = i;
                    t[k] = target[i] + (i <= cut && cut < n - 1 ? Mathf.PI * 2f : 0f);
                    offset[k] = k == 0 ? 0f : offset[k - 1] + sep[order[k - 1]];
                }
                float[] x = Isotonic(t, offset);
                float wrap = x[0] + Mathf.PI * 2f - x[n - 1];
                if (n > 1 && wrap < sep[order[n - 1]])
                {
                    // Não deu a volta com folga: junta o anel inteiro em volta do meio dos alvos.
                    float mean = 0f, packed = 0f;
                    for (int k = 0; k < n; k++)
                    {
                        mean += t[k];
                        packed += offset[k];
                    }
                    float shift = (mean - packed) / n;
                    for (int k = 0; k < n; k++)
                        x[k] = offset[k] + shift;
                }
                for (int k = 0; k < n; k++)
                {
                    string id = ids[order[k]];
                    _angle[id] = x[k];
                    _positions[id] = Polar(x[k], radius);
                }
            }
        }

        /// <summary>
        /// Posições <c>x</c> mais perto de <paramref name="target"/> (mínimos quadrados) com <c>x[k+1] - x[k] ≥ offset[k+1] -
        /// offset[k]</c>: a regressão isotônica (blocos vizinhos que violam a ordem se juntam na média) de <c>target - offset</c>.
        /// </summary>
        static float[] Isotonic(float[] target, float[] offset)
        {
            int n = target.Length;
            var mean = new List<float>();
            var size = new List<int>();
            for (int k = 0; k < n; k++)
            {
                mean.Add(target[k] - offset[k]);
                size.Add(1);
                while (mean.Count > 1 && mean[mean.Count - 2] > mean[mean.Count - 1])
                {
                    int last = mean.Count - 1;
                    int total = size[last - 1] + size[last];
                    mean[last - 1] = (mean[last - 1] * size[last - 1] + mean[last] * size[last]) / total;
                    size[last - 1] = total;
                    mean.RemoveAt(last);
                    size.RemoveAt(last);
                }
            }
            var x = new float[n];
            int at = 0;
            for (int b = 0; b < mean.Count; b++)
                for (int j = 0; j < size[b]; j++, at++)
                    x[at] = mean[b] + offset[at];
            return x;
        }

        public UpgradeRadialLayout()
        {
            string root = null;
            foreach (UpgradeDef def in UpgradeCatalog.All)
                if (def.Domain == UpgradeDomain.Root)
                {
                    root = def.Id;
                    break;
                }
            RootId = root ?? throw new InvalidOperationException("Catálogo sem nó na raiz.");

            // Pai = primeiro requisito; os outros nós da raiz (se houver) ficam no centro com ela.
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                if (def.Domain == UpgradeDomain.Root)
                {
                    _positions[def.Id] = Vector2.zero;
                    _angle[def.Id] = Mathf.PI * 0.5f;
                    _radius[def.Id] = 0f;
                    continue;
                }
                string parent = def.Requires.Count > 0 ? def.Requires[0].Id : RootId;
                if (UpgradeCatalog.Get(parent).Domain == UpgradeDomain.Root)
                    parent = RootId;
                _parent[def.Id] = parent;
                if (!_children.TryGetValue(parent, out List<string> list))
                    _children[parent] = list = new List<string>();
                list.Add(def.Id);
            }
            // Filhos da raiz agrupados por ramo; nos outros, câmaras antes das galerias (na ordem da tabela).
            foreach (KeyValuePair<string, List<string>> pair in _children)
            {
                if (pair.Key == RootId)
                    StableSort(pair.Value, id => BranchRank(UpgradeCatalog.Get(id).Domain));
                else
                    StableSort(pair.Value, id => (int)UpgradeCatalog.Get(id).Kind);
            }
            CountLeaves(RootId);
            Weigh(RootId, new Dictionary<string, int>());

            // Fatias: o primeiro ramo centrado no topo, os outros em sentido horário.
            List<string> top = Children(RootId);
            float total = _weight[RootId];
            float firstSpan = 0f;
            if (top.Count > 0)
            {
                UpgradeDomain firstDomain = UpgradeCatalog.Get(top[0]).Domain;
                foreach (string id in top)
                    if (UpgradeCatalog.Get(id).Domain == firstDomain)
                        firstSpan += _weight[id];
            }
            float start = Mathf.PI * 0.5f + Mathf.PI * firstSpan / total;
            Place(RootId, start, start - Mathf.PI * 2f, 0, null);
            Relax();
            PlaceHub();
            BuildGroups();

            Bounds = new Rect(-OuterRadius - Margin, -OuterRadius - Margin, (OuterRadius + Margin) * 2f, (OuterRadius + Margin) * 2f);
        }

        List<string> Children(string id) => _children.TryGetValue(id, out List<string> list) ? list : new List<string>();

        int CountLeaves(string id)
        {
            int sum = 0;
            foreach (string child in Children(id))
                sum += CountLeaves(child);
            // Nó inicial sem filhos não ocupa fatia nos anéis (fica no disco central).
            return _leaves[id] = id != RootId && IsHub(id) ? sum : Math.Max(1, sum);
        }

        static int BranchRank(UpgradeDomain domain)
        {
            int i = Array.IndexOf(BranchOrder, domain);
            if (i >= 0)
                return i;
            UpgradeDomainDef[] domains = UpgradeCatalog.Domains;
            for (int c = 0; c < domains.Length; c++)
                if (domains[c].Domain == domain)
                    return BranchOrder.Length + c;
            return int.MaxValue;
        }

        static void StableSort(List<string> list, Func<string, int> key)
        {
            var order = new Dictionary<string, int>();
            for (int i = 0; i < list.Count; i++)
                order[list[i]] = i;
            list.Sort((a, b) => key(a) != key(b) ? key(a).CompareTo(key(b)) : order[a].CompareTo(order[b]));
        }

        // Reparte [from, to] entre os filhos na proporção das fatias que eles pedem (Weigh); o nó fica no meio da fatia dele.
        void Place(string id, float from, float to, int sub, Branch branch)
        {
            UpgradeDef def = UpgradeCatalog.Get(id);
            bool root = id == RootId, hub = !root && IsHub(def);
            if (hub)
                _angle[id] = (from + to) * 0.5f;
            else if (!root)
            {
                float angle = (from + to) * 0.5f;
                float radius = TierRadius(def.Tier) + sub * SubStep;
                _angle[id] = angle;
                _radius[id] = radius;
                _positions[id] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                _branchOf[id] = branch;
                branch.Members.Add(id);
            }
            float at = from;
            foreach (string child in Children(id))
            {
                float width = _weight[id] > 0f ? (to - from) * _weight[child] / _weight[id] : 0f;
                Branch childBranch = branch;
                // Os filhos da raiz e os de um nó inicial abrem os ramos (o nó inicial fica no centro, fora deles).
                if (IsHub(child))
                    childBranch = null;
                else if (root || hub)
                {
                    UpgradeDomain domain = UpgradeCatalog.Get(child).Domain;
                    childBranch = _branches.Find(b => b.Domain == domain);
                    if (childBranch == null)
                        _branches.Add(childBranch = new Branch { Domain = domain, Start = at });
                    childBranch.End = at + width;
                }
                int childSub = !root && !hub && UpgradeCatalog.Get(child).Tier == def.Tier ? sub + 1 : 0;
                Place(child, at, at + width, childSub, childBranch);
                at += width;
            }
        }

        /// <summary>
        /// Nós iniciais no círculo de <see cref="HubRadius"/>: quem tem filhos fica no ângulo da fatia deles (o túnel sai reto
        /// para o ramo); os sem filhos, a partir de baixo, alternando os lados.
        /// </summary>
        void PlaceHub()
        {
            int loose = 0;
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                if (!IsHub(def))
                    continue;
                float angle;
                if (_leaves[def.Id] > 0)
                    angle = _angle[def.Id];
                else
                {
                    int k = (loose + 1) / 2;
                    angle = -Mathf.PI * 0.5f + (loose % 2 == 1 ? -k : k) * HubStep;
                    loose++;
                }
                _angle[def.Id] = angle;
                _radius[def.Id] = HubRadius;
                _positions[def.Id] = Polar(angle, HubRadius);
            }
        }

        /// <summary>Câmara mais próxima acima do nó (a ilha dele), ou a Câmara real.</summary>
        public string AnchorOf(string id)
        {
            string p = Parent(id);
            while (p != RootId && UpgradeCatalog.Get(p).Kind != UpgradeKind.Chamber)
                p = Parent(p);
            return p;
        }

        void BuildGroups()
        {
            var byKey = new Dictionary<string, Group>();
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                if (def.Kind != UpgradeKind.Gallery || def.Domain == UpgradeDomain.Root)
                    continue;
                string anchor = AnchorOf(def.Id);
                string key = anchor + "@" + def.Tier;
                if (!byKey.TryGetValue(key, out Group g))
                    byKey[key] = g = new Group { Key = key, Anchor = anchor, Tier = def.Tier };
                g.Members.Add(def.Id);
            }
            foreach (Group g in byKey.Values)
            {
                if (g.Members.Count < 2)
                    continue;
                g.Members.Sort((a, b) => _angle[a] != _angle[b] ? _angle[a].CompareTo(_angle[b]) : _radius[a].CompareTo(_radius[b]));
                foreach (string id in g.Members)
                    _groupOf[id] = g;
                ConnectGroup(g);
                _groups.Add(g);
            }
        }

        void ConnectGroup(Group g)
        {
            int n = g.Members.Count;
            var near = new bool[n, n];
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                    if ((_positions[g.Members[i]] - _positions[g.Members[j]]).magnitude <= GroupReach)
                    {
                        near[i, j] = near[j, i] = true;
                        g.Edges.Add(new Vector2Int(i, j));
                    }
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                    if (near[i, j])
                        for (int k = j + 1; k < n; k++)
                            if (near[i, k] && near[j, k])
                                g.Triangles.Add(new Vector3Int(i, j, k));
        }

        /// <summary>
        /// Caminho da ligação do requisito ao nó: o túnel quando o requisito é o pai (nó a nó, também dentro dos grupos de
        /// galerias, REQ-166); a curva para dentro (<see cref="ChordPoints"/>) quando não é.
        /// </summary>
        public Vector2[] LinkPoints(string requirement, string id) =>
            IsTunnel(requirement, id) ? TunnelPoints(requirement, id) : ChordPoints(requirement, id);

        static Vector2 Polar(float angle, float radius) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

        /// <summary>
        /// Túnel do pai até o nó: uma curva que sai do pai na direção do raio dele e chega ao nó na direção do raio do nó
        /// (o mesmo desenho do mockup aprovado). Da raiz, parte do centro.
        /// </summary>
        public Vector2[] TunnelPoints(string parent, string child)
        {
            float a0 = _angle[parent], r0 = _radius[parent], a1 = _angle[child], r1 = _radius[child];
            if (parent == RootId)
                a0 = a1;
            float mid = (r0 + r1) * 0.5f;
            return Wobble(Bezier(Polar(a0, r0), Polar(a0, mid), Polar(a1, mid), Polar(a1, r1)));
        }

        /// <summary>
        /// Maior desvio lateral do serpentear dos túneis (REQ-099, 2026-12-03: túneis orgânicos, de formigueiro). A curva já
        /// sai serpenteando daqui, então a caverna e a linha tracejada, que usam os mesmos pontos, andam juntas.
        /// </summary>
        public const float TunnelWobble = 14f;

        /// <summary>
        /// Desvia os pontos de dentro da curva para os lados, em duas ondas com fase tirada das pontas: as pontas não mexem e
        /// o mesmo túnel sai igual em toda montagem. Um túnel longo faz mais ondas, não ondas mais largas.
        /// </summary>
        static Vector2[] Wobble(Vector2[] points)
        {
            int n = points.Length;
            if (n < 3)
                return points;
            float length = 0f;
            for (int i = 0; i + 1 < n; i++)
                length += (points[i + 1] - points[i]).magnitude;
            if (length < 1f)
                return points;
            Vector2 a = points[0], b = points[n - 1];
            float phase = Mathf.Repeat(Mathf.Sin(a.x * 12.9898f + a.y * 78.233f + b.x * 37.719f + b.y * 4.581f) * 43758.5453f, 1f) * 6.283f;
            float amplitude = Mathf.Min(TunnelWobble, length * 0.06f), waves = Mathf.Max(1f, length / 300f);
            var result = (Vector2[])points.Clone();
            for (int i = 1; i < n - 1; i++)
            {
                float t = i / (float)(n - 1);
                Vector2 tangent = (points[i + 1] - points[i - 1]).normalized;
                var normal = new Vector2(-tangent.y, tangent.x);
                float wave = Mathf.Sin(t * waves * 6.283f + phase) * 0.7f + Mathf.Sin(t * waves * 14f + phase * 1.9f) * 0.3f;
                result[i] = points[i] + normal * (wave * amplitude * Mathf.Sin(t * Mathf.PI));
            }
            return result;
        }

        /// <summary>Ligação de um requisito que não é o pai (outro ramo, em geral): uma curva puxada para o centro.</summary>
        public Vector2[] ChordPoints(string from, string to)
        {
            Vector2 a = _positions[from], b = _positions[to], control = (a + b) * 0.5f * 0.55f;
            return Bezier(a, Vector2.Lerp(a, control, 2f / 3f), Vector2.Lerp(b, control, 2f / 3f), b);
        }

        static Vector2[] Bezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3)
        {
            var points = new Vector2[TunnelSamples + 1];
            for (int i = 0; i <= TunnelSamples; i++)
            {
                float t = i / (float)TunnelSamples, u = 1f - t;
                points[i] = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
            }
            return points;
        }
    }
}
