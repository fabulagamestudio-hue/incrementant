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
        /// <see cref="Spacing"/> multiplica raio, anel e degrau.
        /// </summary>
        public const float FirstRadius = 540f * Spacing;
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
        public static float HubRadius => RingInner(1) * 0.3f;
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
        /// buraco só, e um túnel só liga o buraco ao que vem antes, em vez de um túnel por linha. Só existe com 2 nós ou mais.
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
            /// <summary>Ponto no ângulo e no raio médios dos nós: onde chega o túnel do grupo.</summary>
            public Vector2 Center;
            public float Angle, Radius;
            /// <summary>De onde vêm os túneis do grupo: o id da câmara (ou de um nó solto) ou a <see cref="Key"/> do grupo de dentro.</summary>
            public readonly List<string> Sources = new List<string>();
        }

        readonly Dictionary<string, Group> _groupOf = new Dictionary<string, Group>();
        readonly Dictionary<string, Group> _groupByKey = new Dictionary<string, Group>();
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
        public static float TierRadius(int tier) => tier <= 0 ? 0f : FirstRadius + (tier - 1) * RingWidth;
        /// <summary>Borda de dentro e de fora do anel do nível (o anel 0 é o disco central).</summary>
        public static float RingInner(int tier) => tier <= 0 ? 0f : TierRadius(tier) - RingWidth * RingLead;
        public static float RingOuter(int tier) => tier <= 0 ? RingInner(1) : TierRadius(tier) + RingWidth * (1f - RingLead);
        public static float OuterRadius => RingOuter(UpgradeCatalog.TierCount - 1);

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

            // Fatias: o primeiro ramo centrado no topo, os outros em sentido horário.
            List<string> top = Children(RootId);
            float total = _leaves[RootId];
            float firstSpan = 0f;
            if (top.Count > 0)
            {
                UpgradeDomain firstDomain = UpgradeCatalog.Get(top[0]).Domain;
                foreach (string id in top)
                    if (UpgradeCatalog.Get(id).Domain == firstDomain)
                        firstSpan += _leaves[id];
            }
            float start = Mathf.PI * 0.5f + Mathf.PI * firstSpan / total;
            Place(RootId, start, start - Mathf.PI * 2f, 0, null);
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

        // Reparte [from, to] entre os filhos na proporção das pontas; o nó fica no meio da fatia dele.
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
                float width = _leaves[id] > 0 ? (to - from) * _leaves[child] / _leaves[id] : 0f;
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
                float angle = 0f, radius = 0f;
                foreach (string id in g.Members)
                {
                    angle += _angle[id];
                    radius += _radius[id];
                    _groupOf[id] = g;
                }
                g.Angle = angle / g.Members.Count;
                g.Radius = radius / g.Members.Count;
                g.Center = Polar(g.Angle, g.Radius);
                _groups.Add(g);
                _groupByKey[g.Key] = g;
            }
            foreach (Group g in _groups)
                foreach (string id in g.Members)
                {
                    string parent = Parent(id);
                    Group from = GroupOf(parent);
                    if (from == g)
                        continue;
                    string source = from != null ? from.Key : parent;
                    if (!g.Sources.Contains(source))
                        g.Sources.Add(source);
                }
        }

        /// <summary>
        /// Túnel único de <paramref name="source"/> (id de nó ou <see cref="Group.Key"/>) até o centro do grupo: a mesma curva de
        /// <see cref="TunnelPoints"/>, saindo na direção do raio da origem e chegando na do grupo.
        /// </summary>
        public Vector2[] GroupTunnel(Group group, string source)
        {
            float a0, r0;
            if (_groupByKey.TryGetValue(source, out Group from))
            {
                a0 = from.Angle;
                r0 = from.Radius;
            }
            else
            {
                a0 = source == RootId ? group.Angle : _angle[source];
                r0 = _radius[source];
            }
            float mid = (r0 + group.Radius) * 0.5f;
            return Wobble(Bezier(Polar(a0, r0), Polar(a0, mid), Polar(group.Angle, mid), Polar(group.Angle, group.Radius)));
        }

        /// <summary>
        /// Caminho da ligação do requisito ao nó: a curva para dentro (<see cref="ChordPoints"/>) quando o requisito não é o pai;
        /// o túnel quando é. No grupo, o túnel passa pelo buraco: do pai ao centro do grupo dele (se tiver), pelo túnel único dos
        /// grupos e do centro ao nó, então as linhas de uma ilha correm juntas entre os buracos.
        /// </summary>
        public Vector2[] LinkPoints(string requirement, string id)
        {
            if (!IsTunnel(requirement, id))
                return ChordPoints(requirement, id);
            Group group = GroupOf(id), from = GroupOf(requirement);
            if (group == null || from == group)
                return TunnelPoints(requirement, id);
            var points = new List<Vector2>();
            if (from != null)
                points.Add(_positions[requirement]);
            points.AddRange(GroupTunnel(group, from != null ? from.Key : requirement));
            points.Add(_positions[id]);
            return points.ToArray();
        }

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
