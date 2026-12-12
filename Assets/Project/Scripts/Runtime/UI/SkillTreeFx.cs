using Fabula.Incrementant.Juice;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Dopamina da compra na tela Evolução: faíscas quadradas (pixel) que espirram de um ponto e um anel que se abre e some.
    /// Camada própria por cima da tela inteira, criada em runtime por <see cref="SkillTreeScreen"/> (sobrevive à remontagem do
    /// HUD), com pool fixo e sem alvo de raio. As posições chegam em coordenadas de mundo do Canvas e não seguem o arraste da
    /// árvore (o efeito dura menos de 1 s). Tempo real (a tela não pausa o jogo). Reduzido = metade das faíscas e sem anel;
    /// Desligado = nada. Fechar a tela apaga tudo.
    /// </summary>
    public sealed class SkillTreeFx : MonoBehaviour
    {
        // Valores provisórios (dopamina da árvore, 2026-12-12): ajustar no playtest.
        const int SparkCapacity = 96, RingCapacity = 6;
        const float SparkLifeMin = 0.45f, SparkLifeMax = 0.8f, SparkDrag = 3.2f, SparkGravity = 520f, SparkHold = 0.55f;
        const float RingLife = 0.42f, RingWidthStart = 10f, RingWidthEnd = 2f;
        // Lados possíveis da faísca, em unidades do Canvas de referência (1920x1080): múltiplos de 4 para ler como pixel.
        static readonly float[] SparkSizes = { 8f, 8f, 12f, 16f };
        static readonly Color Cream = new Color32(255, 243, 214, 255);

        struct Spark
        {
            public RectTransform Rect;
            public Image Image;
            public bool Active;
            public Vector2 Position, Velocity;
            public float Age, Life, Delay, Size;
            public Color Color;
        }

        struct Ring
        {
            public RingGraphic Graphic;
            public bool Active;
            public Vector2 Position;
            public float Age, Delay, Radius;
            public Color Color;
        }

        readonly Spark[] _sparks = new Spark[SparkCapacity];
        readonly Ring[] _rings = new Ring[RingCapacity];
        int _nextSpark, _nextRing;
        RectTransform _rect;

        /// <summary>Cria a camada esticada sobre <paramref name="parent"/>, por cima dos irmãos.</summary>
        public static SkillTreeFx Create(RectTransform parent)
        {
            var go = new GameObject("PurchaseFx", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var fx = go.AddComponent<SkillTreeFx>();
            fx.Build();
            return fx;
        }

        void Build()
        {
            _rect = (RectTransform)transform;
            for (int i = 0; i < SparkCapacity; i++)
            {
                var go = new GameObject("Spark", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var rect = (RectTransform)go.transform;
                rect.SetParent(_rect, false);
                var image = go.GetComponent<Image>();
                image.raycastTarget = false;
                go.SetActive(false);
                _sparks[i] = new Spark { Rect = rect, Image = image };
            }
            for (int i = 0; i < RingCapacity; i++)
            {
                var go = new GameObject("Ring", typeof(RectTransform), typeof(CanvasRenderer), typeof(RingGraphic));
                var rect = (RectTransform)go.transform;
                rect.SetParent(_rect, false);
                rect.sizeDelta = Vector2.zero;
                var ring = go.GetComponent<RingGraphic>();
                ring.raycastTarget = false;
                go.SetActive(false);
                _rings[i] = new Ring { Graphic = ring };
            }
        }

        /// <summary>
        /// Espirra <paramref name="count"/> faíscas (antes do nível de efeitos) de <paramref name="world"/>, na cor dada
        /// misturada com creme; <paramref name="speed"/> em unidades por segundo; <paramref name="delay"/> em segundos.
        /// </summary>
        public void Burst(Vector3 world, Color color, int count, float speed, float delay = 0f)
        {
            count = Vfx.Scale(count);
            if (count <= 0)
                return;
            transform.SetAsLastSibling();
            Vector2 origin = _rect.InverseTransformPoint(world);
            // Ângulo de partida sorteado e passo fixo: as faíscas saem em leque cheio, sem buracos grandes.
            float start = Random.value * Mathf.PI * 2f, step = Mathf.PI * 2f / count;
            for (int k = 0; k < count; k++)
            {
                float angle = start + step * k + Random.Range(-0.35f, 0.35f) * step;
                ref Spark s = ref _sparks[_nextSpark];
                _nextSpark = (_nextSpark + 1) % SparkCapacity;
                s.Active = true;
                s.Position = origin;
                s.Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed * Random.Range(0.55f, 1f);
                s.Age = 0f;
                s.Life = Random.Range(SparkLifeMin, SparkLifeMax);
                s.Delay = delay;
                s.Size = SparkSizes[Random.Range(0, SparkSizes.Length)];
                s.Color = Color.Lerp(color, Cream, Random.value < 0.3f ? 0.6f : 0f);
                s.Image.color = s.Color;
                s.Rect.sizeDelta = new Vector2(s.Size, s.Size);
                s.Rect.anchoredPosition = origin;
                // Antes do atraso a faísca fica escondida (ativada no Update).
                if (s.Rect.gameObject.activeSelf != (delay <= 0f))
                    s.Rect.gameObject.SetActive(delay <= 0f);
            }
        }

        /// <summary>Anel que se abre até <paramref name="radius"/> e some (só com efeitos completos).</summary>
        public void RingAt(Vector3 world, Color color, float radius, float delay = 0f)
        {
            if (!Vfx.Strong)
                return;
            transform.SetAsLastSibling();
            ref Ring r = ref _rings[_nextRing];
            _nextRing = (_nextRing + 1) % RingCapacity;
            r.Active = true;
            r.Position = _rect.InverseTransformPoint(world);
            r.Age = 0f;
            r.Delay = delay;
            r.Radius = radius;
            r.Color = color;
            r.Graphic.rectTransform.anchoredPosition = r.Position;
            r.Graphic.gameObject.SetActive(false);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < SparkCapacity; i++)
            {
                ref Spark s = ref _sparks[i];
                if (!s.Active)
                    continue;
                if (s.Delay > 0f)
                {
                    s.Delay -= dt;
                    if (s.Delay > 0f)
                        continue;
                    s.Rect.gameObject.SetActive(true);
                }
                s.Age += dt;
                if (s.Age >= s.Life)
                {
                    s.Active = false;
                    s.Rect.gameObject.SetActive(false);
                    continue;
                }
                s.Velocity *= Mathf.Exp(-SparkDrag * dt);
                s.Velocity.y -= SparkGravity * dt;
                s.Position += s.Velocity * dt;
                float t = s.Age / s.Life;
                // Cheia até SparkHold da vida; depois encolhe em degraus de 4 e some.
                float fade = t < SparkHold ? 1f : 1f - (t - SparkHold) / (1f - SparkHold);
                float size = Mathf.Max(4f, Mathf.Round(s.Size * Mathf.Lerp(0.5f, 1f, fade) / 4f) * 4f);
                s.Rect.sizeDelta = new Vector2(size, size);
                s.Rect.anchoredPosition = new Vector2(Mathf.Round(s.Position.x), Mathf.Round(s.Position.y));
                Color c = s.Color;
                c.a = fade;
                s.Image.color = c;
            }
            for (int i = 0; i < RingCapacity; i++)
            {
                ref Ring r = ref _rings[i];
                if (!r.Active)
                    continue;
                if (r.Delay > 0f)
                {
                    r.Delay -= dt;
                    if (r.Delay > 0f)
                        continue;
                }
                if (!r.Graphic.gameObject.activeSelf)
                    r.Graphic.gameObject.SetActive(true);
                r.Age += dt;
                float t = r.Age / RingLife;
                if (t >= 1f)
                {
                    r.Active = false;
                    r.Graphic.gameObject.SetActive(false);
                    continue;
                }
                float outer = Mathf.Lerp(r.Radius * 0.35f, r.Radius, Easing.OutCubic(t));
                float width = Mathf.Lerp(RingWidthStart, RingWidthEnd, t);
                r.Graphic.Set(Mathf.Max(0f, outer - width), outer, 48);
                Color c = r.Color;
                c.a = 1f - Easing.InQuad(t);
                r.Graphic.color = c;
            }
        }

        void OnDisable()
        {
            for (int i = 0; i < SparkCapacity; i++)
                if (_sparks[i].Rect != null)
                {
                    _sparks[i].Active = false;
                    _sparks[i].Rect.gameObject.SetActive(false);
                }
            for (int i = 0; i < RingCapacity; i++)
                if (_rings[i].Graphic != null)
                {
                    _rings[i].Active = false;
                    _rings[i].Graphic.gameObject.SetActive(false);
                }
        }
    }
}
