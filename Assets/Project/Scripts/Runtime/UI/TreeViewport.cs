using UnityEngine;
using UnityEngine.EventSystems;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Janela arrastável da árvore da tela Evolução: arrastar move o conteúdo, a roda do mouse aproxima ou afasta em torno
    /// do ponteiro. O conteúdo (<see cref="_content"/>) é ancorado no centro desta janela e usa as coordenadas do
    /// árvore (<c>UpgradeRadialLayout</c>); a posição fica presa para o meio da janela nunca sair de <see cref="_contentBounds"/>.
    /// Os botões dos nós não tratam arrasto, então o arrasto que começa num nó chega aqui (e o EventSystem cancela o clique).
    /// </summary>
    public sealed class TreeViewport : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        [SerializeField] RectTransform _content;
        [Tooltip("Retângulo da árvore em pixels de UI (UpgradeRadialLayout.Bounds): o meio da janela não sai dele.")]
        [SerializeField] Rect _contentBounds = new Rect(-2000f, -2000f, 4000f, 4000f);
        [Tooltip("Ponto do conteúdo que fica no meio da janela ao abrir a tela.")]
        [SerializeField] Vector2 _startPoint;
        [SerializeField, Range(0.05f, 1f)] float _minZoom = 0.3f;
        [SerializeField, Range(0.5f, 3f)] float _maxZoom = 1.25f;
        [SerializeField, Range(0.1f, 2f)] float _startZoom = 0.6f;
        [Tooltip("Fator por clique da roda.")]
        [SerializeField, Range(1.01f, 1.5f)] float _zoomStep = 1.12f;

        RectTransform _rect;
        Canvas _canvas;
        float _zoom = 1f;

        public float Zoom => _zoom;
        public bool Dragging { get; private set; }
        public RectTransform Content => _content;

        void Awake()
        {
            _rect = (RectTransform)transform;
            if (_content == null)
            {
                Debug.LogError($"{name}: TreeViewport sem conteúdo (rode Incrementant/Setup/Montar HUD da partida).", this);
                enabled = false;
                return;
            }
            _zoom = _content.localScale.x;
        }

        /// <summary>Volta ao enquadramento inicial: <see cref="_startPoint"/> no meio da janela, zoom de abertura.</summary>
        public void ResetView()
        {
            SetZoom(_startZoom);
            CenterOn(_startPoint);
        }

        /// <summary>
        /// Enquadra o círculo de raio <paramref name="radius"/> em volta de <paramref name="center"/> (coordenadas da árvore):
        /// ele cabe na janela, dentro dos limites de zoom.
        /// </summary>
        public void Frame(Vector2 center, float radius)
        {
            if (_content == null)
                return;
            if (_rect == null)
                _rect = (RectTransform)transform;
            Vector2 size = _rect.rect.size;
            SetZoom(radius > 0f && size.x > 0f && size.y > 0f ? Mathf.Min(size.x, size.y) / (2f * radius) : _startZoom);
            CenterOn(center);
        }

        /// <summary>Põe o ponto do conteúdo (coordenadas da árvore, y para cima) no meio da janela.</summary>
        public void CenterOn(Vector2 contentPoint)
        {
            if (_content == null)
                return;
            _content.anchoredPosition = -contentPoint * _zoom;
            Clamp();
        }

        public void OnBeginDrag(PointerEventData eventData) => Dragging = eventData.button == PointerEventData.InputButton.Left;

        public void OnDrag(PointerEventData eventData)
        {
            if (!Dragging || _content == null)
                return;
            _content.anchoredPosition += eventData.delta / ScaleFactor();
            Clamp();
        }

        public void OnEndDrag(PointerEventData eventData) => Dragging = false;

        public void OnScroll(PointerEventData eventData)
        {
            if (_content == null || Mathf.Approximately(eventData.scrollDelta.y, 0f))
                return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, eventData.position, eventData.pressEventCamera,
                                                                         out Vector2 local))
                return;
            // O ponto do conteúdo sob o ponteiro continua sob o ponteiro depois do zoom.
            Vector2 offset = local - _rect.rect.center;
            Vector2 contentPoint = (offset - _content.anchoredPosition) / _zoom;
            SetZoom(_zoom * Mathf.Pow(_zoomStep, Mathf.Sign(eventData.scrollDelta.y)));
            _content.anchoredPosition = offset - contentPoint * _zoom;
            Clamp();
        }

        void SetZoom(float zoom)
        {
            _zoom = Mathf.Clamp(zoom, _minZoom, _maxZoom);
            _content.localScale = new Vector3(_zoom, _zoom, 1f);
        }

        void Clamp()
        {
            // O ponto do conteúdo no meio da janela é -posição / zoom; ele fica dentro do retângulo do formigueiro.
            Vector2 p = _content.anchoredPosition;
            _content.anchoredPosition = new Vector2(Mathf.Clamp(p.x, -_contentBounds.xMax * _zoom, -_contentBounds.xMin * _zoom),
                                                    Mathf.Clamp(p.y, -_contentBounds.yMax * _zoom, -_contentBounds.yMin * _zoom));
        }

        float ScaleFactor()
        {
            if (_canvas == null)
                _canvas = GetComponentInParent<Canvas>();
            return _canvas != null ? Mathf.Max(0.01f, _canvas.rootCanvas.scaleFactor) : 1f;
        }
    }
}
