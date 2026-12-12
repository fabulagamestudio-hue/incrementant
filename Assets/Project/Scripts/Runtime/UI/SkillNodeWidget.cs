using Fabula.Incrementant.Juice;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>Estado visual de um nó da árvore (a seleção é à parte: não apaga o estado).</summary>
    public enum SkillNodeState
    {
        Acquired,
        Available,
        Locked,
    }

    /// <summary>
    /// Um nó da tela de evolução, em camadas independentes: losango (estado), preenchimento dos níveis, ícone (quem ganha a
    /// melhoria), selo (tipo de efeito), anel de seleção, cadeado e rótulo.
    /// O botão fica num filho transparente menor que o sprite, para os nós vizinhos não se cobrirem no clique.
    /// Montado pelo Editor (<c>AntFarmHudSetup</c>) e comandado por <see cref="SkillTreeScreen"/>.
    /// </summary>
    public sealed class SkillNodeWidget : MonoBehaviour
    {
        [SerializeField] Button _button;
        [SerializeField] Image _diamond;
        [Tooltip("Losango adquirido por cima do losango de base, preenchido de baixo para cima pela fração dos níveis comprados.")]
        [SerializeField] Image _fill;
        [SerializeField] Image _icon;
        [SerializeField] Image _ring;
        [SerializeField] Image _lock;
        [Tooltip("Selo do tipo de efeito no canto inferior esquerdo (REQ-162); vazio no centro e nas entradas de grupo.")]
        [SerializeField] Image _badge;
        [Tooltip("Círculo escuro com anel claro atrás do selo.")]
        [SerializeField] Image _badgeBack;
        [SerializeField] Text _label;
        [SerializeField] Sprite _iconNormal;
        [Tooltip("Variante apagada do ícone; vazia = o ícone normal escurecido.")]
        [SerializeField] Sprite _iconLocked;
        [Tooltip("O nó central da árvore usa o losango da raiz e não muda de estado.")]
        [SerializeField] bool _root;
        [Tooltip("Selo de nível das galerias (\"NV 3/10\"); vazio nas câmaras.")]
        [SerializeField] Text _level;
        [Tooltip("Apaga o nó inteiro quando ele está num anel ainda fechado.")]
        [SerializeField] CanvasGroup _group;
        [Tooltip("Anel dourado atrás do losango, aceso quando o nó bate com a busca da tela Evolução.")]
        [SerializeField] Image _searchMark;

        static readonly Color Dim = new Color(0.55f, 0.55f, 0.55f, 0.85f);
        const float BuriedAlpha = 0.45f;
        // Busca ativa: o nó que não bate fica bem apagado; a marca do que bate pulsa de leve.
        const float SearchMissAlpha = 0.25f, SearchPulseSpeed = 4f;
        // Nó selecionado pulsa de leve entre estes fatores da escala montada, para se destacar dos vizinhos.
        const float SelectedScaleMin = 1.2f, SelectedScaleMax = 1.28f, SelectedPulseSpeed = 2.5f;
        // Idle do nó disponível para compra (pedido do desenvolvedor em 2026-10-26): flutua e gira de leve, com fase e período
        // próprios. Desde 2026-12-12 (REQ-206) só o nó selecionado flutua, para a árvore não ficar toda em movimento.
        const float FloatPixels = 4f, FloatDegrees = 4f, FloatPeriodMin = 1.6f, FloatPeriodMax = 2.6f, FloatFade = 0.3f;
        // Dopamina da compra (2026-12-12, valores provisórios): o nó comprado estoura e volta; o nó que a compra revela entra
        // crescendo do zero com OutBack. Metade da força no Reduzido; nada no Desligado.
        const float PopSeconds = 0.38f, PopPeak = 0.35f, PopBigPeak = 0.6f, PopRise = 0.3f, RevealSeconds = 0.42f;

        Vector3 _baseScale;
        Vector2 _basePosition;
        bool _hasBase;
        bool _wasSelected;
        bool _buried, _searchMiss;
        float _floatWeight, _floatPhase, _floatPeriod = 2f;
        float _popT = 1f, _popPeak, _revealT = 1f, _revealDelay;

        public Button Button => _button;
        /// <summary>Ícone do dono e selo do efeito (null sem selo): as linhas da tela Evolução repetem o losango do nó.</summary>
        public Sprite IconSprite => _iconNormal;
        public Sprite BadgeSprite => _badge != null ? _badge.sprite : null;
        /// <summary>
        /// Fator do pulso da seleção (e do estouro da compra) sobre a escala montada (1 parado); o clique o desconta
        /// (<see cref="DiamondHitArea"/>).
        /// </summary>
        public float SelectionScale { get; private set; } = 1f;

        /// <summary>Compra deste nó: estoura e volta (<paramref name="big"/>: câmara, nó completo ou marco de galeria).</summary>
        public void Celebrate(bool big)
        {
            if (!Vfx.Motion)
                return;
            _popT = 0f;
            _popPeak = (big ? PopBigPeak : PopPeak) * (Vfx.Strong ? 1f : 0.5f);
        }

        /// <summary>Nó que uma compra acabou de mostrar: entra crescendo depois de <paramref name="delay"/> segundos.</summary>
        public void Reveal(float delay)
        {
            if (!Vfx.Motion)
                return;
            _revealT = 0f;
            _revealDelay = delay;
        }

        /// <summary>Fator de escala do estouro e da entrada (1 parado). Avança no tempo real a cada <see cref="Apply"/>.</summary>
        float PurchaseScale()
        {
            float dt = Time.unscaledDeltaTime, factor = 1f;
            if (_revealT < 1f)
            {
                if (_revealDelay > 0f)
                {
                    _revealDelay -= dt;
                    factor = 0.05f; // escondido até a vez dele (não zero: o clique divide pelo fator)
                }
                else
                {
                    _revealT = Mathf.Min(1f, _revealT + dt / RevealSeconds);
                    factor = Mathf.Max(0.05f, Easing.OutBack(_revealT));
                }
            }
            if (_popT < 1f)
            {
                _popT = Mathf.Min(1f, _popT + dt / PopSeconds);
                float shape = _popT < PopRise ? Easing.OutQuad(_popT / PopRise) : 1f - Easing.OutCubic((_popT - PopRise) / (1f - PopRise));
                factor *= 1f + _popPeak * shape;
            }
            return factor;
        }

        void OnDisable()
        {
            // Fechar a tela no meio do efeito: a próxima abertura começa no tamanho montado.
            _popT = 1f;
            _revealT = 1f;
        }

        /// <summary>Texto do selo de nível (só galerias).</summary>
        public void SetLevel(string text)
        {
            if (_level != null)
                _level.text = text;
        }

        /// <summary>Nó dentro de um anel fechado (terra ainda não escavada) fica apagado, mas continua clicável.</summary>
        public void SetBuried(bool buried)
        {
            _buried = buried;
            ApplyAlpha();
        }

        /// <summary>
        /// Busca da tela Evolução: com ela ativa, o nó que bate acende a marca (pulsando de leve, parada com efeitos
        /// desligados) e o que não bate fica apagado; sem busca, nada muda.
        /// </summary>
        public void SetSearch(bool searching, bool match)
        {
            _searchMiss = searching && !match;
            ApplyAlpha();
            if (_searchMark == null)
                return;
            bool lit = searching && match;
            if (_searchMark.enabled != lit)
                _searchMark.enabled = lit;
            if (!lit)
                return;
            float pulse = Vfx.Motion ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * SearchPulseSpeed) : 1f;
            Color color = _searchMark.color;
            color.a = Mathf.Lerp(0.55f, 1f, pulse);
            _searchMark.color = color;
        }

        void ApplyAlpha()
        {
            if (_group != null)
                _group.alpha = (_buried ? BuriedAlpha : 1f) * (_searchMiss ? SearchMissAlpha : 1f);
        }

        /// <summary>
        /// <paramref name="progress"/>: fração dos níveis comprados (0 a 1; câmara comprada = 1). Completo leva o losango
        /// <paramref name="complete"/>; com parte dos níveis, o losango disponível com o adquirido subindo por cima.
        /// </summary>
        public void Apply(SkillNodeState state, bool selected, float progress, Sprite complete, Sprite acquired, Sprite available,
                          Sprite locked, Sprite root)
        {
            if (_root)
            {
                _diamond.sprite = root;
                _icon.sprite = _iconNormal;
                _icon.color = Color.white;
                _lock.enabled = false;
                _ring.enabled = selected;
                if (_fill != null)
                    _fill.enabled = false;
                return;
            }
            bool full = progress >= 1f, partial = progress > 0f && !full;
            _diamond.sprite = full ? complete : partial ? available
                            : state == SkillNodeState.Acquired ? acquired : state == SkillNodeState.Available ? available : locked;
            if (_fill != null)
            {
                _fill.enabled = partial;
                _fill.sprite = acquired;
                _fill.fillAmount = progress;
            }
            bool dim = state == SkillNodeState.Locked;
            _icon.sprite = dim && _iconLocked != null ? _iconLocked : _iconNormal;
            _icon.color = dim && _iconLocked == null ? Dim : Color.white;
            _lock.enabled = dim;
            if (_badge != null)
                _badge.color = dim ? Dim : Color.white;
            if (_badgeBack != null)
                _badgeBack.color = dim ? Dim : Color.white;
            _ring.enabled = selected;
            CaptureBase();
            PulseSelection(selected);
            // Só o nó selecionado se mexe (REQ-206): os disponíveis parados deixam a árvore legível; o estado já aparece no losango.
            Float(selected && state == SkillNodeState.Available && progress < 1f);
        }

        void CaptureBase()
        {
            if (_hasBase)
                return;
            _baseScale = transform.localScale;
            _basePosition = ((RectTransform)transform).anchoredPosition;
            // Os ids de instância são quase sequenciais: embaralha com a razão áurea, como o ButtonJuice.
            int id = Mathf.Abs(GetInstanceID());
            _floatPhase = Fraction(id * 0.6180339887f);
            _floatPeriod = Mathf.Lerp(FloatPeriodMin, FloatPeriodMax, Fraction(id * 0.7548776662f + 0.3f));
            _hasBase = true;
        }

        static float Fraction(float v) => v - Mathf.Floor(v);

        /// <summary>Flutua e balança o nó que dá para comprar; entra e sai do idle aos poucos. Parado com efeitos desligados.</summary>
        void Float(bool floating)
        {
            _floatWeight = Mathf.MoveTowards(_floatWeight, floating && Vfx.Motion ? 1f : 0f, Time.unscaledDeltaTime / FloatFade);
            var rect = (RectTransform)transform;
            if (_floatWeight <= 0f)
            {
                rect.anchoredPosition = _basePosition;
                rect.localRotation = Quaternion.identity;
                return;
            }
            float t = (Time.unscaledTime / _floatPeriod + _floatPhase) * 2f * Mathf.PI;
            rect.anchoredPosition = _basePosition + new Vector2(0f, Mathf.Sin(t) * FloatPixels * _floatWeight);
            // O balanço vai a meio passo do sobe e desce, para o nó não só subir e descer.
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.5f + 1.3f) * FloatDegrees * _floatWeight);
        }

        void PulseSelection(bool selected)
        {
            if (selected && !_wasSelected)
                transform.SetAsLastSibling(); // aumentado, fica por cima dos vizinhos
            _wasSelected = selected;
            float factor = 1f;
            if (selected)
            {
                // Sem movimento (efeitos desligados), fica parado no meio do pulso.
                float pulse = Vfx.Motion ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * SelectedPulseSpeed) : 0.5f;
                factor = Mathf.Lerp(SelectedScaleMin, SelectedScaleMax, pulse);
            }
            factor *= PurchaseScale();
            SelectionScale = factor;
            transform.localScale = _baseScale * factor;
        }
    }
}
