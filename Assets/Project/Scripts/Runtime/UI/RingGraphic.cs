using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Anel (coroa circular) de cor lisa da árvore radial da tela Evolução: o fundo de cada nível, a terra escura do nível
    /// fechado e as linhas entre os níveis. Raio interno 0 = disco. O centro do RectTransform é o centro do anel.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RingGraphic : MaskableGraphic
    {
        [SerializeField, Min(0f)] float _inner;
        [SerializeField, Min(0f)] float _outer = 100f;
        [SerializeField, Range(24, 512)] int _segments = 180;

        public void Set(float inner, float outer, int segments = 180)
        {
            _inner = inner;
            _outer = Mathf.Max(inner, outer);
            _segments = Mathf.Clamp(segments, 24, 512);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Vector2 origin = new Vector2((0.5f - rectTransform.pivot.x) * rectTransform.rect.width,
                                         (0.5f - rectTransform.pivot.y) * rectTransform.rect.height);
            Color32 c = color;
            for (int i = 0; i <= _segments; i++)
            {
                float a = i / (float)_segments * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                vh.AddVert(origin + dir * _inner, c, Vector4.zero);
                vh.AddVert(origin + dir * _outer, c, Vector4.zero);
            }
            for (int i = 0; i < _segments; i++)
            {
                int k = i * 2;
                vh.AddTriangle(k, k + 1, k + 3);
                vh.AddTriangle(k, k + 3, k + 2);
            }
        }
    }
}
