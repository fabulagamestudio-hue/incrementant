using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Câmera da árvore da tela Evolução: arrastar, WASD/setas movem o conteúdo; a roda do mouse (em torno do ponteiro) e Q/E
    /// (em torno do meio) aproximam ou afastam. O conteúdo (<see cref="_content"/>) é ancorado no centro desta janela e usa as
    /// coordenadas da árvore (<c>UpgradeRadialLayout</c>); a posição fica presa para o meio da janela nunca sair de
    /// <see cref="_contentBounds"/>. Abre no zoom de leitura (<see cref="ReadZoom"/>), não enquadrando tudo: o resto da árvore
    /// fica fora da tela e se chega a ele rolando (pedido do desenvolvedor em 2026-12-03).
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
        [Tooltip("Zoom de leitura: o da abertura e o de CENTRALIZAR (nós grandes, a árvore passa da tela).")]
        [SerializeField, Range(0.1f, 2f)] float _readZoom = 0.8f;
        [Tooltip("Fator por clique da roda.")]
        [SerializeField, Range(1.01f, 1.5f)] float _zoomStep = 1.12f;
        [Tooltip("WASD/setas: pixels de tela por segundo.")]
        [SerializeField, Min(0f)] float _keyPanSpeed = 1100f;
        [Tooltip("Q/E: fator de zoom por segundo segurando a tecla.")]
        [SerializeField, Range(1.1f, 8f)] float _keyZoomSpeed = 2.5f;
        [Tooltip("Rapidez do deslizar até um ponto (CENTRALIZAR, setas da borda): maior chega antes.")]
        [SerializeField, Min(1f)] float _glideSharpness = 10f;

        RectTransform _rect;
        Canvas _canvas;
        float _zoom = 1f;
        bool _gliding;
        Vector2 _glidePoint;
        float _glideZoom;

        public float Zoom => _zoom;
        public float ReadZoom => _readZoom;
        public bool Dragging { get; private set; }
        public RectTransform Content => _content;
        public Rect ContentBounds => _contentBounds;

        /// <summary>Ponto do conteúdo (coordenadas da árvore) no meio da janela.</summary>
        public Vector2 ViewCenter => _content != null ? -_content.anchoredPosition / _zoom : Vector2.zero;

        /// <summary>Parte do conteúdo (coordenadas da árvore) que aparece na janela.</summary>
        public Rect VisibleRect
        {
            get
            {
                Vector2 size = Rect.rect.size / _zoom;
                return new Rect(ViewCenter - size * 0.5f, size);
            }
        }

        RectTransform Rect => _rect != null ? _rect : _rect = (RectTransform)transform;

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

        void OnDisable()
        {
            _gliding = false;
            Dragging = false;
        }

        /// <summary>Volta ao enquadramento inicial: <see cref="_startPoint"/> no meio da janela, zoom de abertura.</summary>
        public void ResetView()
        {
            SetZoom(_startZoom);
            CenterOn(_startPoint);
        }

        /// <summary>Põe o ponto no meio da janela no zoom de leitura: na hora ou deslizando até ele.</summary>
        public void Focus(Vector2 contentPoint, bool instant)
        {
            if (_content == null)
                return;
            if (instant)
            {
                _gliding = false;
                SetZoom(_readZoom);
                CenterOn(contentPoint);
                return;
            }
            GlideTo(contentPoint, Mathf.Max(_zoom, _readZoom));
        }

        /// <summary>Desliza até o ponto, sem mudar o zoom (setas da borda).</summary>
        public void GlideTo(Vector2 contentPoint) => GlideTo(contentPoint, _zoom);

        void GlideTo(Vector2 contentPoint, float zoom)
        {
            _glidePoint = contentPoint;
            _glideZoom = Mathf.Clamp(zoom, _minZoom, _maxZoom);
            _gliding = true;
        }

        /// <summary>Põe o ponto do conteúdo (coordenadas da árvore, y para cima) no meio da janela.</summary>
        public void CenterOn(Vector2 contentPoint)
        {
            if (_content == null)
                return;
            _content.anchoredPosition = -contentPoint * _zoom;
            Clamp();
        }

        void Update()
        {
            if (_content == null)
                return;
            float dt = Time.unscaledDeltaTime;
            KeyboardInput(dt);
            if (!_gliding)
                return;
            float t = 1f - Mathf.Exp(-_glideSharpness * dt);
            Vector2 center = Vector2.Lerp(ViewCenter, _glidePoint, t);
            SetZoom(Mathf.Lerp(_zoom, _glideZoom, t));
            CenterOn(center);
            if ((ViewCenter - _glidePoint).sqrMagnitude * _zoom * _zoom < 0.25f && Mathf.Abs(_zoom - _glideZoom) < 0.002f)
            {
                SetZoom(_glideZoom);
                CenterOn(_glidePoint);
                _gliding = false;
            }
        }

        void KeyboardInput(float dt)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || SkillTreeScreen.Typing) // as letras vão para a busca
                return;
            Vector2 dir = Vector2.zero;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) dir.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) dir.x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) dir.y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) dir.y += 1f;
            float zoom = 0f;
            if (keyboard.qKey.isPressed) zoom -= 1f;
            if (keyboard.eKey.isPressed) zoom += 1f;
            if (dir == Vector2.zero && zoom == 0f)
                return;
            _gliding = false;
            if (zoom != 0f)
            {
                // Em torno do meio da janela: o ponto do meio continua no meio.
                Vector2 center = ViewCenter;
                SetZoom(_zoom * Mathf.Pow(_keyZoomSpeed, zoom * dt));
                CenterOn(center);
            }
            if (dir != Vector2.zero)
            {
                // A vista anda na direção da tecla: o conteúdo anda ao contrário.
                _content.anchoredPosition -= dir.normalized * (_keyPanSpeed * dt / ScaleFactor());
                Clamp();
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            Dragging = eventData.button == PointerEventData.InputButton.Left;
            if (Dragging)
                _gliding = false;
        }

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
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Rect, eventData.position, eventData.pressEventCamera,
                                                                         out Vector2 local))
                return;
            _gliding = false;
            // O ponto do conteúdo sob o ponteiro continua sob o ponteiro depois do zoom.
            Vector2 offset = local - Rect.rect.center;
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
