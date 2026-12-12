using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Linha de nó da tela Evolução (REQ-206, etapa 5): a lista MELHORIAS e a lista da busca do modo EXPLORAR clonam um
    /// modelo montado pelo Editor (<c>AntFarmHudSetup</c>). Só guarda as peças; quem as preenche é o <see cref="SkillTreeScreen"/>.
    /// </summary>
    public sealed class SkillListRow : MonoBehaviour
    {
        [SerializeField] Button _button;
        [Tooltip("Fundo da linha: transparente, tingido na linha selecionada ou destacada.")]
        [SerializeField] Image _background;
        [Header("Losango em miniatura (como na árvore)")]
        [SerializeField] Image _diamond;
        [SerializeField] Image _icon;
        [SerializeField] Image _badgeBack;
        [SerializeField] Image _badge;
        [Header("Textos (Effect e Level podem faltar na lista da busca)")]
        [SerializeField] Text _name;
        [SerializeField] Text _effect;
        [SerializeField] Text _level;
        [SerializeField] Text _cost;

        public Button Button => _button;
        public Image Background => _background;
        public Text Name => _name;
        public Text Effect => _effect;
        public Text Level => _level;
        public Text Cost => _cost;

        /// <summary>Losango, ícone do dono e selo do efeito (sem selo, o círculo some).</summary>
        public void SetNode(Sprite diamond, Sprite icon, Sprite badge, bool dim)
        {
            Color tint = dim ? new Color(1f, 1f, 1f, 0.55f) : Color.white;
            _diamond.sprite = diamond;
            _diamond.color = tint;
            _icon.sprite = icon;
            _icon.color = tint;
            bool hasBadge = badge != null;
            if (_badge.enabled != hasBadge)
                _badge.enabled = hasBadge;
            if (_badgeBack.enabled != hasBadge)
                _badgeBack.enabled = hasBadge;
            _badge.sprite = badge;
            _badge.color = tint;
            _badgeBack.color = tint;
        }
    }
}
