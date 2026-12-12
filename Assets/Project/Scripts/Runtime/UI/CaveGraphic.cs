using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Trecho escavado de um ramo da tela Evolução (KI-046): salões (câmaras de formigueiro, mais largas que altas e de piso
    /// plano) ligados por túneis finos e sinuosos, numa só malha de cor opaca, o que dá o corte de um formigueiro sem sprite.
    /// O centro do RectTransform é a origem das coordenadas do conteúdo da árvore. <see cref="_grow"/> engorda tudo por igual:
    /// uma cópia maior e mais clara por baixo vira a parede.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CaveGraphic : MaskableGraphic
    {
        [SerializeField] Vector4[] _chambers = System.Array.Empty<Vector4>(); // x, y do centro; meia largura, meia altura
        [SerializeField] Vector4[] _tunnels = System.Array.Empty<Vector4>();  // x1, y1, x2, y2; ponta igual = buraco redondo
        [Tooltip("Miolo preenchido das salas de grupo (REQ-167): 3 pontos por triângulo.")]
        [SerializeField] Vector2[] _triangles = System.Array.Empty<Vector2>();
        [SerializeField, Min(1f)] float _tunnelWidth = 34f;
        [SerializeField, Min(0f)] float _grow;
        [SerializeField, Range(16, 96)] int _segments = 64;
        [Tooltip("Quanto o túnel serpenteia para os lados. 0 na árvore radial: lá cada túnel já é uma curva em trechos curtos.")]
        [SerializeField, Min(0f)] float _sway = TunnelSway;
        [Tooltip("Quanto o túnel alarga e estreita (fração da largura) quando não serpenteia: o ruído sai da posição, então trechos vizinhos casam na emenda.")]
        [SerializeField, Range(0f, 0.5f)] float _swell;
        [Tooltip("Junta redonda nas pontas de cada túnel. Desligada na sala de grupo (REQ-167): lá cada nó já tem o buraco redondo dele (túnel de ponta igual), e um disco por ponta de corredor estourava o limite de vértices da malha.")]
        [SerializeField] bool _roundEnds = true;
        [Header("Caminho aceso (REQ-101)")]
        [Tooltip("Cor dos trechos acesos; alfa 0 = o trecho nunca acende.")]
        [SerializeField] Color _litColor = Color.clear;
        [Tooltip("Luz de cada salão e de cada túnel (índice em SetLights; -1 = nunca acende).")]
        [SerializeField] int[] _chamberLights = System.Array.Empty<int>();
        [SerializeField] int[] _tunnelLights = System.Array.Empty<int>();
        [SerializeField] int[] _triangleLights = System.Array.Empty<int>();

        // Cópia das luzes da última malha: só refaz a malha quando uma luz usada aqui muda.
        bool[] _lights = System.Array.Empty<bool>();

        /// <summary>Define a cor acesa e a luz de cada salão e túnel (na ordem de <see cref="Set"/>).</summary>
        public void SetLighting(Color litColor, int[] chamberLights, int[] tunnelLights)
        {
            _litColor = litColor;
            _chamberLights = chamberLights;
            _tunnelLights = tunnelLights;
            SetVerticesDirty();
        }

        /// <summary>
        /// Acende os trechos cuja luz está ligada (pela tela, a cada quadro). Só refaz a malha quando muda alguma luz que este
        /// pedaço usa.
        /// </summary>
        public void SetLights(bool[] lights)
        {
            if (_litColor.a <= 0f)
                return;
            if (_lights.Length != lights.Length)
                _lights = new bool[lights.Length];
            else if (!Changed(_chamberLights, lights) && !Changed(_tunnelLights, lights) && !Changed(_triangleLights, lights))
                return;
            System.Array.Copy(lights, _lights, lights.Length);
            SetVerticesDirty();
        }

        bool Changed(int[] owners, bool[] lights)
        {
            foreach (int o in owners)
                if (o >= 0 && o < lights.Length && lights[o] != _lights[o])
                    return true;
            return false;
        }

        bool Lit(int[] owners, int i) =>
            _litColor.a > 0f && i < owners.Length && owners[i] >= 0 && owners[i] < _lights.Length && _lights[owners[i]];

        /// <summary>Muda o serpentear dos túneis (0 = trechos retos, para curvas já amostradas em pontos).</summary>
        public void SetSway(float sway)
        {
            _sway = sway;
            SetVerticesDirty();
        }

        /// <summary>Liga ou desliga a junta redonda nas pontas dos túneis.</summary>
        public void SetRoundEnds(bool round)
        {
            _roundEnds = round;
            SetVerticesDirty();
        }

        /// <summary>Alarga e estreita os túneis de trechos retos (fração da largura; 0 = largura fixa).</summary>
        public void SetSwell(float swell)
        {
            _swell = swell;
            SetVerticesDirty();
        }

        /// <summary>Triângulos preenchidos (3 pontos cada) e a luz de cada um (índice em <see cref="SetLights"/>).</summary>
        public void SetTriangles(Vector2[] points, int[] lights)
        {
            _triangles = points;
            _triangleLights = lights;
            SetVerticesDirty();
        }

        public void Set(Vector4[] chambers, Vector4[] tunnels, float tunnelWidth, float grow)
        {
            _chambers = chambers;
            _tunnels = tunnels;
            _tunnelWidth = tunnelWidth;
            _grow = grow;
            SetVerticesDirty();
        }

        // Irregularidade: a borda do salão ondula de leve e o túnel serpenteia e alarga/estreita. O ruído sai só da posição,
        // então a parede (cópia engordada, noutro objeto) e o vão de cada ramo coincidem.
        const float TunnelPiece = 24f, TunnelSway = 30f;
        // Salão: superelipse com o piso cortado reto nesta fração da meia altura, como as câmaras de um formigueiro em corte.
        // Expoente 2,6 (4 até 2026-12-03, quase um retângulo): mais cúpula, pedido de túneis orgânicos (REQ-099).
        const float ChamberPower = 2.6f, FloorFraction = 0.8f;

        static float Hash(float x, float y) => Mathf.Repeat(Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f, 1f);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Vector2 origin = new Vector2((0.5f - rectTransform.pivot.x) * rectTransform.rect.width,
                                         (0.5f - rectTransform.pivot.y) * rectTransform.rect.height);
            // Apagados antes, acesos por cima: o trecho aceso nunca fica embaixo de um escuro deste pedaço.
            Color32 dark = color, lit = _litColor;
            AddTriangles(vh, origin, dark, false);
            AddTunnels(vh, origin, dark, false);
            AddChambers(vh, origin, dark, false);
            AddTriangles(vh, origin, lit, true);
            AddTunnels(vh, origin, lit, true);
            AddChambers(vh, origin, lit, true);
        }

        void AddTriangles(VertexHelper vh, Vector2 origin, Color32 c, bool litPass)
        {
            for (int n = 0; n + 2 < _triangles.Length; n += 3)
            {
                if (Lit(_triangleLights, n / 3) != litPass)
                    continue;
                // _grow empurra cada canto para fora do centro do triângulo, como a parede dos túneis.
                Vector2 a = _triangles[n], b = _triangles[n + 1], d = _triangles[n + 2], center = (a + b + d) / 3f;
                int first = vh.currentVertCount;
                foreach (Vector2 p in new[] { a, b, d })
                {
                    Vector2 away = p - center;
                    float length = away.magnitude;
                    vh.AddVert(origin + p + (length > 0.01f ? away / length * _grow : Vector2.zero), c, Vector4.zero);
                }
                vh.AddTriangle(first, first + 1, first + 2);
            }
        }

        void AddChambers(VertexHelper vh, Vector2 origin, Color32 c, bool litPass)
        {
            for (int n = 0; n < _chambers.Length; n++)
            {
                if (Lit(_chamberLights, n) != litPass)
                    continue;
                Vector4 ch = _chambers[n];
                float a = ch.z + _grow, b = ch.w + _grow, floor = ch.w * FloorFraction + _grow;
                float p1 = Hash(ch.x, ch.y) * 6.283f, p2 = Hash(ch.y, ch.x + 3f) * 6.283f;
                Vector2 center = origin + new Vector2(ch.x, ch.y);
                int first = vh.currentVertCount;
                vh.AddVert(center, c, Vector4.zero);
                for (int i = 0; i < _segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / _segments;
                    float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                    // Superelipse: |x/a|^n + |y/b|^n = 1 na direção do ângulo.
                    float r = Mathf.Pow(Mathf.Pow(Mathf.Abs(cos) / a, ChamberPower) + Mathf.Pow(Mathf.Abs(sin) / b, ChamberPower), -1f / ChamberPower);
                    r *= 1f + 0.07f * Mathf.Sin(3f * angle + p1) + 0.04f * Mathf.Sin(7f * angle + p2);
                    Vector2 p = new Vector2(cos * r, sin * r);
                    if (p.y < -floor) // piso plano, com calombos de terra pequenos
                        p.y = -floor + 3f * Mathf.Sin(p.x * 0.09f + p1);
                    vh.AddVert(center + p, c, Vector4.zero);
                }
                for (int i = 0; i < _segments; i++)
                    vh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % _segments);
            }
        }

        /// <summary>Quantos trechos retos formam um túnel deste comprimento (a malha e as linhas usam os mesmos).</summary>
        public static int TunnelPieces(float length) => Mathf.Max(2, Mathf.CeilToInt(length / TunnelPiece));

        /// <summary>
        /// Ponto do eixo do túnel <paramref name="t"/> (x1, y1, x2, y2) na fração <paramref name="u"/>, nas coordenadas do
        /// conteúdo: a mesma curva da malha, para as linhas de dependência andarem dentro do túnel.
        /// </summary>
        public static Vector2 TunnelPoint(Vector4 t, float u) => TunnelPoint(t, u, TunnelSway);

        static Vector2 TunnelPoint(Vector4 t, float u, float swayWidth)
        {
            Vector2 a = new Vector2(t.x, t.y), b = new Vector2(t.z, t.w);
            Vector2 delta = b - a;
            float length = delta.magnitude;
            if (length < 0.1f)
                return a;
            Vector2 normal = new Vector2(-delta.y, delta.x) / length;
            float phase = TunnelPhase(t), waves = TunnelWaves(length);
            float ends = Mathf.Sin(u * Mathf.PI); // 0 nas pontas: o túnel encosta nos salões sem desvio
            float sway = (Mathf.Sin(u * waves * 6.283f + phase) * 0.7f + Mathf.Sin(u * waves * 15f + phase * 2f) * 0.3f) * swayWidth * ends;
            return a + delta * u + normal * sway;
        }

        static float TunnelPhase(Vector4 t) => Hash(t.x, t.y) * 6.283f + Hash(t.z, t.w) * 3f;

        // Ondas proporcionais ao comprimento: um túnel longo faz mais curvas, não curvas mais largas.
        static float TunnelWaves(float length) => Mathf.Max(1f, length / 260f);

        // Entre -1 e 1, suave no plano: depende só do ponto, então a ponta de um trecho e o começo do seguinte têm a mesma largura.
        static float PositionSwell(Vector2 p) =>
            Mathf.Sin(p.x * 0.021f + p.y * 0.013f) * 0.6f + Mathf.Sin(p.x * -0.009f + p.y * 0.031f + 1.7f) * 0.4f;

        void AddTunnels(VertexHelper vh, Vector2 origin, Color32 c, bool litPass)
        {
            // Fim do último túnel desenhado nesta passada: o trecho seguinte de um caminho começa ali e não repete o disco.
            Vector2 lastEnd = new Vector2(float.NaN, float.NaN);
            for (int n = 0; n < _tunnels.Length; n++)
            {
                if (Lit(_tunnelLights, n) != litPass)
                    continue;
                Vector4 t = _tunnels[n];
                bool joined = t.x == lastEnd.x && t.y == lastEnd.y;
                lastEnd = new Vector2(t.z, t.w);
                Vector2 delta = new Vector2(t.z - t.x, t.w - t.y);
                float length = delta.magnitude;
                if (length < 0.1f)
                {
                    // Ponta igual: só o buraco redondo (nó da sala de grupo sem vizinho perto, REQ-167).
                    Vector2 at = new Vector2(t.x, t.y);
                    AddDisc(vh, origin + at, _tunnelWidth * 0.5f * (1f + _swell * PositionSwell(at)) + _grow, c);
                    continue;
                }
                Vector2 normal = new Vector2(-delta.y, delta.x) / length;
                float phase = TunnelPhase(t), waves = TunnelWaves(length);
                // Sem serpentear nem alargar, o túnel é um retângulo: um trecho só basta.
                int pieces = _sway <= 0f && _swell <= 0f ? 1 : TunnelPieces(length);
                int previous = -1;
                for (int k = 0; k <= pieces; k++)
                {
                    float u = k / (float)pieces;
                    float ends = Mathf.Sin(u * Mathf.PI);
                    Vector2 axis = TunnelPoint(t, u, _sway);
                    float swell = _sway > 0f ? 0.3f * Mathf.Sin(u * waves * 9f + phase * 1.7f) * ends : _swell * PositionSwell(axis);
                    float half = _tunnelWidth * 0.5f * (1f + swell) + _grow;
                    Vector2 mid = origin + axis;
                    int v = vh.currentVertCount;
                    vh.AddVert(mid - normal * half, c, Vector4.zero);
                    vh.AddVert(mid + normal * half, c, Vector4.zero);
                    if (previous >= 0)
                    {
                        vh.AddTriangle(previous, previous + 1, v + 1);
                        vh.AddTriangle(previous, v + 1, v);
                    }
                    previous = v;
                    // Junta redonda nas pontas: trechos vizinhos em ângulo abriam uma cunha do lado de fora da curva (frestas
                    // que a parede escondia até ela sair, 2026-12-03). Nas pontas o serpentear é 0 e a largura só depende da
                    // posição, então o disco tem o mesmo raio dos dois trechos que se encontram ali.
                    if (_roundEnds && ((k == 0 && !joined) || k == pieces))
                        AddDisc(vh, mid, half, c);
                }
            }
        }

        // Lados do disco: menos nos discos pequenos (túnel fino), que somam milhares por ramo e estouravam o limite de 65 mil
        // vértices da malha (2026-12-09, um túnel por galeria desde o REQ-166).
        static int DiscSegments(float radius) => Mathf.Clamp(Mathf.CeilToInt(radius * 0.6f), 6, 16);

        static void AddDisc(VertexHelper vh, Vector2 center, float radius, Color32 c)
        {
            int first = vh.currentVertCount, segments = DiscSegments(radius);
            vh.AddVert(center, c, Vector4.zero);
            radius /= Mathf.Cos(Mathf.PI / segments); // polígono por fora do círculo: as quinas da cunha ficam cobertas
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                vh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, c, Vector4.zero);
            }
            for (int i = 0; i < segments; i++)
                vh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % segments);
        }
    }
}
