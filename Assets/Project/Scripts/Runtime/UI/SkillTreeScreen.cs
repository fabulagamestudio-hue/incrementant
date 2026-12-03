using Fabula.Incrementant.Texts;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Upgrades;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Tela Evolução: árvore radial arrastável (<see cref="TreeViewport"/>, pedido do desenvolvedor em 2026-10-26) com a
    /// Câmara real no centro, um anel por nível do formigueiro (os fechados cobertos de terra) e uma fatia por ramo, nas
    /// posições de <see cref="UpgradeRadialLayout"/>; os nós mostram só o ícone (o nome fica no detalhe). Nó com requisito faltando
    /// fica escondido, com as ligações que chegam nele (<see cref="Shown"/>); as ligações só aparecem com o nó delas selecionado. A compra vai para <see cref="AntColony.TryBuy"/> (nós da rainha com sistema) ou
    /// <see cref="AntColony.TryBuyUpgrade"/> (câmaras e galerias vivas); o resto mostra EM BREVE.
    /// Cobre a tela inteira; ESC ou VOLTAR a fecham. A hierarquia é montada pelo Editor
    /// (<c>Incrementant/Setup/Montar HUD da partida</c>), que liga as referências abaixo. Não pausa o jogo (regra em
    /// aberto no design, seção 34).
    /// </summary>
    public sealed class SkillTreeScreen : MonoBehaviour
    {
        /// <summary>
        /// Ligação de dependência desenhada pelos túneis do formigueiro: índices em <see cref="NodesOf"/>; <see cref="Parent"/>
        /// -1 = a Câmara real. <see cref="Cross"/>: requisito sem túnel (não é o pai do nó na árvore radial). Só aparece com o nó selecionado, junto
        /// do "Nv N" (<see cref="Label"/>) quando o requisito pede um nível.
        /// </summary>
        [Serializable]
        public struct Link
        {
            public TunnelPathGraphic Path;
            public int Parent;
            public int Child;
            public bool Cross;
            public Text Label;
        }

        /// <summary>Peças da árvore (montadas pelo setup na ordem de <see cref="NodesOf"/> e de <see cref="UpgradeRadialLayout.Branches"/>).</summary>
        [Serializable]
        public sealed class TreeView
        {
            public TreeViewport Viewport;
            public SkillNodeWidget Root;
            public SkillNodeWidget[] Nodes;
            public Link[] Links;
            /// <summary>
            /// Por nível do formigueiro (índice = nível): terra escura do anel fechado e rótulo deitado no anel ("NÍVEL N", mais a
            /// profundidade que o abre enquanto fechado).
            /// </summary>
            public Graphic[] TierShades;
            public Text[] TierLabels;
            /// <summary>Nó cujas ligações estão na frente (destacadas); -2 = nenhum ainda.</summary>
            [NonSerialized] public int Highlighted = -2;
        }

        [SerializeField] AntFarmGame _game;

        [Header("Formigueiro")]
        [SerializeField] TreeView _tree = new TreeView();

        [Header("Navegação (a árvore passa da tela)")]
        [Tooltip("Setas na borda da janela para os nós que dá para comprar fora da vista.")]
        [SerializeField] TreeEdgeMarkers _edgeMarkers;
        [Tooltip("Volta a vista para a fronteira (também a tecla C).")]
        [SerializeField] Button _recenterButton;

        [Header("Cabeçalho")]
        [SerializeField] Text _nutrients;
        [SerializeField] Text _depth;
        [SerializeField] Button _backButton;

        [Header("Sprites de estado")]
        [Tooltip("Nó completo: câmara comprada ou galeria no teto.")]
        [SerializeField] Sprite _diamondComplete;
        [Tooltip("Galeria com parte dos níveis: este losango sobe por cima do disponível, na fração comprada.")]
        [SerializeField] Sprite _diamondAcquired;
        [SerializeField] Sprite _diamondAvailable;
        [SerializeField] Sprite _diamondLocked;
        [SerializeField] Sprite _diamondRoot;
        [Header("Ligações (cores do miolo do traço)")]
        [Tooltip("Nó selecionado: requisito que o jogador já tem, que ainda falta e o que o nó libera. Pulsam de leve.")]
        [SerializeField] Color _linkMet = new Color32(0x6c, 0xe0, 0x5a, 0xff);
        [SerializeField] Color _linkMissing = new Color32(0xf0, 0x4e, 0x3e, 0xff);
        [SerializeField] Color _linkUnlocks = new Color32(0x5a, 0xb4, 0xff, 0xff);
        [SerializeField, Min(0f)] float _linkPulseSpeed = 2.5f;
        [SerializeField, Min(0f)] float _linkHighlightCore = 4f;
        [Tooltip("Ligações dos outros nós: pelo túnel (pai) e de outro ramo (mais apagada).")]
        [SerializeField] Color _linkIdle = new Color(0.86f, 0.78f, 0.62f, 0.55f);
        [SerializeField] Color _linkIdleCross = new Color(0.86f, 0.78f, 0.62f, 0.22f);
        [SerializeField, Min(0f)] float _linkIdleCore = 2f;
        [Tooltip("Amostras da legenda do rodapé, na ordem: tem o requisito, falta o requisito, o que libera.")]
        [SerializeField] TunnelPathGraphic[] _legendLines = Array.Empty<TunnelPathGraphic>();
        [SerializeField] Color _closedTier = new Color(0.08f, 0.05f, 0.03f, 0.78f);

        [Header("Detalhe")]
        [SerializeField] Text _title;
        [SerializeField] Text _effect;
        [SerializeField] Text _info;
        [SerializeField] Button _buyButton;
        [SerializeField] Image _buyImage;
        [SerializeField] Text _buyLabel;
        [Tooltip("Seletor ×1 / ×10 / MÁX das galerias (na ordem).")]
        [SerializeField] GameObject _amountRoot;
        [SerializeField] Button[] _amountButtons;
        [SerializeField] Image[] _amountImages;

        static readonly Color BuyEnabled = Color.white;
        static readonly Color BuyDisabled = new Color(0.45f, 0.45f, 0.45f);
        static readonly int[] Amounts = { 1, 10, 0 }; // 0 = MÁX
        const string MetColor = "#8CC759", MissingColor = "#D9775A";

        readonly UpgradeBoard _board = new UpgradeBoard();
        List<UpgradeDef> _defs;
        string _tierLanguage;
        // Anel fechado da última vez que o rótulo dele foi escrito.
        readonly bool[] _tierClosed = new bool[UpgradeCatalog.TierCount];
        static HashSet<string> _legacyHive;

        // Posição e altura do título, do efeito e do bloco de baixo como o setup os montou: o detalhe desce o que vem depois
        // quando o título ou o efeito ocupam mais linhas que a caixa (LayoutDetail).
        Vector2 _effectPos, _infoPos;
        float _titleHeight, _effectHeight;

        int _selected;
        int _amount;
        // Chave do aviso da última compra recusada (traduzida a cada quadro); vazio = sem aviso.
        string _message = "";
        UnityAction[] _nodeHandlers, _amountHandlers;
        UnityAction _recenterHandler;
        // Posição de cada nó na árvore (coordenadas do conteúdo), sem o balanço do idle.
        Vector2[] _positions;
        readonly List<Vector2> _buyable = new List<Vector2>();
        readonly StringBuilder _text = new StringBuilder(256);

        /// <summary>Nós desenhados (todos menos os da Câmara real), na ordem da tabela, que é a ordem dos widgets.</summary>
        public static List<UpgradeDef> NodesOf()
        {
            var list = new List<UpgradeDef>();
            foreach (UpgradeDef def in UpgradeCatalog.All)
                if (def.Domain != UpgradeDomain.Root)
                    list.Add(def);
            return list;
        }

        void Awake()
        {
            _defs = NodesOf();
            if (_game == null || !Valid(_tree, _defs.Count) || _buyButton == null ||
                _backButton == null || _title == null || _amountButtons == null || _amountButtons.Length != Amounts.Length)
            {
                Debug.LogError($"{name}: SkillTreeScreen com referências faltando (rode Incrementant/Setup/Montar HUD da partida).", this);
                enabled = false;
                return;
            }
            _titleHeight = _title.rectTransform.sizeDelta.y;
            _effectHeight = _effect.rectTransform.sizeDelta.y;
            _effectPos = _effect.rectTransform.anchoredPosition;
            _infoPos = _info.rectTransform.anchoredPosition;
            _selected = 0;
            _nodeHandlers = new UnityAction[_defs.Count];
            for (int i = 0; i < _defs.Count; i++)
            {
                int index = i;
                _nodeHandlers[i] = () => Select(index);
            }
            var layout = new UpgradeRadialLayout();
            _positions = new Vector2[_defs.Count];
            for (int i = 0; i < _defs.Count; i++)
                _positions[i] = layout.Positions[_defs[i].Id];
            _recenterHandler = () => FocusFrontier(false);
            _amountHandlers = new UnityAction[Amounts.Length];
            for (int i = 0; i < Amounts.Length; i++)
            {
                int index = i;
                _amountHandlers[i] = () => _amount = index;
            }
        }

        static bool Valid(TreeView view, int count)
        {
            int tiers = UpgradeCatalog.TierCount;
            return view != null && view.Viewport != null && view.Nodes != null && view.Nodes.Length == count && view.Links != null &&
                   view.TierShades != null && view.TierShades.Length == tiers && view.TierLabels != null &&
                   view.TierLabels.Length == tiers;
        }

        void OnEnable()
        {
            if (!enabled)
                return;
            _backButton.onClick.AddListener(Close);
            _buyButton.onClick.AddListener(Buy);
            for (int i = 0; i < _nodeHandlers.Length; i++)
                _tree.Nodes[i].Button.onClick.AddListener(_nodeHandlers[i]);
            for (int i = 0; i < _amountButtons.Length; i++)
                _amountButtons[i].onClick.AddListener(_amountHandlers[i]);
            if (_recenterButton != null)
                _recenterButton.onClick.AddListener(_recenterHandler);
            FocusFrontier(true);
        }

        /// <summary>
        /// Leva a vista, no zoom de leitura, à fronteira: o nó selecionado se dá para comprá-lo, senão o nó comprável mais perto
        /// da Câmara real, senão a Câmara real. A árvore não encolhe para caber na tela (pedido do desenvolvedor em
        /// 2026-12-03, no lugar do enquadramento de todos os anéis abertos de 2026-10-26): o resto se vê rolando, com as setas da
        /// borda. Toda abertura vai na hora; CENTRALIZAR (ou C) desliza.
        /// </summary>
        void FocusFrontier(bool instant)
        {
            AntColony colony = _game.Colony;
            if (colony == null)
            {
                _tree.Viewport.ResetView();
                return;
            }
            _board.Refresh(colony.Tree, colony.RaidsSurvived, colony.Ants.Count, colony.Galleries);
            Vector2 target = Vector2.zero;
            if (Buyable(_defs[_selected]))
                target = _positions[_selected];
            else
            {
                float best = float.MaxValue;
                for (int i = 0; i < _defs.Count; i++)
                {
                    if (!Buyable(_defs[i]))
                        continue;
                    float distance = _positions[i].sqrMagnitude;
                    if (distance < best)
                    {
                        best = distance;
                        target = _positions[i];
                    }
                }
            }
            _tree.Viewport.Focus(target, instant);
        }

        /// <summary>Nó à mostra que dá para comprar (ou subir de nível) agora, fora o saldo: o que as setas e a fronteira procuram.</summary>
        bool Buyable(UpgradeDef def) => Shown(def) && StateOf(def) == SkillNodeState.Available && Progress(def) < 1f;

        void OnDisable()
        {
            if (_nodeHandlers == null)
                return;
            _backButton.onClick.RemoveListener(Close);
            _buyButton.onClick.RemoveListener(Buy);
            for (int i = 0; i < _nodeHandlers.Length; i++)
                _tree.Nodes[i].Button.onClick.RemoveListener(_nodeHandlers[i]);
            for (int i = 0; i < _amountButtons.Length; i++)
                _amountButtons[i].onClick.RemoveListener(_amountHandlers[i]);
            if (_recenterButton != null)
                _recenterButton.onClick.RemoveListener(_recenterHandler);
        }

        void Close() => gameObject.SetActive(false);

        void Select(int index)
        {
            _selected = index;
            _message = "";
        }

        UpgradeDef Selected => _defs[_selected];

        void Buy()
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            UpgradeDef def = Selected;
            BuyBlock block;
            if (UpgradeBoard.HasSystem(def) && def.QueenNode.HasValue)
                block = colony.TryBuy(def.QueenNode.Value);
            else if (UpgradeBoard.HasSystem(def))
                block = colony.TryBuyUpgrade(def, Amounts[_amount], out _);
            else
                block = _board.Owns(def) && def.Kind == UpgradeKind.Chamber ? BuyBlock.Owned : BuyBlock.NotAvailableYet;
            _message = BlockKey(block);
            if (block != BuyBlock.None)
            {
                GameAudio.Play(SfxId.UiDeny);
                ButtonJuice.Deny(_buyButton.gameObject);
            }
        }

        static string BlockKey(BuyBlock block)
        {
            switch (block)
            {
                case BuyBlock.Owned: return "buy.owned";
                case BuyBlock.MissingRequirement: return "buy.missing";
                case BuyBlock.NotAvailableYet: return "buy.soon";
                case BuyBlock.InsufficientNutrients: return "buy.insufficient";
                case BuyBlock.NeedsFirstRaid: return "buy.raid";
                case BuyBlock.NeedsDepth: return "buy.depth";
                default: return "buy.done";
            }
        }

        void Update()
        {
            // O ESC que fecha esta tela é tratado pelo AntFarmHud (uma camada por ESC).
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            _board.Refresh(colony.Tree, colony.RaidsSurvived, colony.Ants.Count, colony.Galleries);
            _nutrients.text = Loc.T("hud.nutrients.value", colony.Nutrients);
            if (_depth != null)
                _depth.text = Loc.T("tree.depth", _board.Depth);
            RefreshTree(_tree, _defs, _selected);
            RefreshNavigation();
            RefreshDetail(colony, Selected);
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.cKey.wasPressedThisFrame)
                FocusFrontier(false);
        }

        // ---------------------------------------------------------------- árvore

        void RefreshTree(TreeView view, List<UpgradeDef> defs, int selected)
        {
            bool language = _tierLanguage != Loc.Code;
            _tierLanguage = Loc.Code;
            view.Root?.Apply(SkillNodeState.Acquired, false, 0f, _diamondComplete, _diamondAcquired, _diamondAvailable, _diamondLocked,
                             _diamondRoot);
            for (int i = 0; i < defs.Count; i++)
            {
                UpgradeDef def = defs[i];
                SkillNodeWidget widget = view.Nodes[i];
                bool shown = Shown(def);
                if (widget.gameObject.activeSelf != shown)
                    widget.gameObject.SetActive(shown);
                if (!shown)
                    continue;
                widget.Apply(StateOf(def), i == selected, Progress(def), _diamondComplete, _diamondAcquired, _diamondAvailable,
                             _diamondLocked, _diamondRoot);
                widget.SetBuried(!_board.TierOpen(def.Tier));
                if (def.Kind == UpgradeKind.Gallery)
                    widget.SetLevel(LevelText(def));
            }
            RefreshLinks(view, defs, selected);
            RefreshLegend();
            for (int tier = 0; tier < view.TierShades.Length; tier++)
            {
                bool closed = !_board.TierOpen(tier);
                view.TierShades[tier].enabled = closed;
                view.TierShades[tier].color = _closedTier;
                // O texto só é refeito quando o anel abre ou o idioma muda.
                if (!language && _tierClosed[tier] == closed)
                    continue;
                _tierClosed[tier] = closed;
                view.TierLabels[tier].text = tier == 0 ? Loc.T("tree.root.hive")
                    : closed ? Loc.T("tree.tier", tier) + "  ·  " + Loc.T("tree.depth", UpgradeCatalog.DepthToOpenTier(tier))
                    : Loc.T("tree.tier", tier);
            }
        }

        /// <summary>
        /// Todas as ligações dos nós à mostra ficam visíveis (pedido do desenvolvedor em 2026-10-26, de volta depois do radial):
        /// as do túnel numa cor discreta, as de outro ramo mais apagadas. As do nó selecionado ganham a cor do estado, pulsando
        /// de leve: verde no requisito que o jogador já tem, vermelho no que falta e azul no que o nó libera; vão para a frente
        /// das outras. O "Nv N" do requisito de nível só aparece no selecionado.
        /// </summary>
        void RefreshLinks(TreeView view, List<UpgradeDef> defs, int selected)
        {
            bool reorder = view.Highlighted != selected;
            view.Highlighted = selected;
            foreach (Link link in view.Links)
            {
                if (link.Path == null)
                    continue;
                UpgradeDef child = defs[link.Child];
                // O nó escondido (requisito faltando) leva junto as ligações que chegam nele.
                bool shown = Shown(child);
                bool mine = shown && (link.Child == selected || link.Parent == selected && selected >= 0);
                if (link.Path.enabled != shown)
                    link.Path.enabled = shown;
                if (link.Label != null && link.Label.enabled != mine)
                    link.Label.enabled = mine;
                if (!shown)
                    continue;
                if (mine)
                {
                    bool parentOk = link.Parent < 0 || ParentMet(defs[link.Parent], child);
                    link.Path.color = Pulse(link.Child == selected ? parentOk ? _linkMet : _linkMissing : _linkUnlocks);
                    link.Path.Core = _linkHighlightCore;
                    if (reorder)
                        link.Path.transform.SetAsLastSibling();
                }
                else
                {
                    link.Path.color = link.Cross ? _linkIdleCross : _linkIdle;
                    link.Path.Core = _linkIdleCore;
                }
            }
        }

        /// <summary>Cor pulsante de uma linha destacada (a mesma nas linhas e na legenda): varia pouco, sem piscar.</summary>
        Color Pulse(Color color)
        {
            float pulse = Vfx.Motion ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * _linkPulseSpeed) : 0.5f;
            Color result = Color.Lerp(color * 0.9f, Color.Lerp(color, Color.white, 0.12f), pulse);
            result.a = 1f;
            return result;
        }

        void RefreshLegend()
        {
            Color[] colors = { _linkMet, _linkMissing, _linkUnlocks };
            for (int i = 0; i < _legendLines.Length && i < colors.Length; i++)
            {
                if (_legendLines[i] == null)
                    continue;
                _legendLines[i].color = Pulse(colors[i]);
                _legendLines[i].Core = _linkHighlightCore;
            }
        }

        /// <summary>
        /// O nó aparece na árvore só quando o jogador pode mexer nele: já o tem ou todos os nós que ele pede já foram
        /// comprados (pedido do desenvolvedor em 2026-10-25). Nível fechado, condição de ataque e saldo não escondem.
        /// </summary>
        bool Shown(UpgradeDef def)
        {
            if (_board.Owns(def))
                return true;
            foreach (UpgradeRequirement r in def.Requires)
                if (!_board.Meets(r))
                    return false;
            return true;
        }

        bool ParentMet(UpgradeDef parent, UpgradeDef child)
        {
            foreach (UpgradeRequirement r in child.Requires)
                if (r.Id == parent.Id)
                    return _board.Meets(r);
            return _board.Owns(parent);
        }

        /// <summary>
        /// Quanto do nó o jogador já tem (pedido do desenvolvedor em 2026-10-25): câmara comprada 1; galeria com teto, os
        /// níveis sobre o teto; galeria sem teto com nível conta como parcial cheia (nunca fica completa).
        /// </summary>
        float Progress(UpgradeDef def)
        {
            if (def.Kind == UpgradeKind.Chamber)
                return _board.Owns(def) ? 1f : 0f;
            int level = _board.Level(def);
            if (!def.Capped)
                return level > 0 ? 0.999f : 0f;
            return Mathf.Clamp01(level / (float)def.Cap);
        }

        SkillNodeState StateOf(UpgradeDef def)
        {
            switch (_board.Status(def))
            {
                case UpgradeStatus.Owned: return SkillNodeState.Acquired;
                case UpgradeStatus.Available: return SkillNodeState.Available;
                default: return SkillNodeState.Locked;
            }
        }

        string LevelText(UpgradeDef def)
        {
            int level = _board.Level(def);
            return def.Capped ? Loc.T("tree.level", level, def.Cap) : Loc.T("tree.level.open", level);
        }

        /// <summary>Setas da borda: os nós compráveis fora da vista.</summary>
        void RefreshNavigation()
        {
            _buyable.Clear();
            for (int i = 0; i < _defs.Count; i++)
            {
                UpgradeDef def = _defs[i];
                if (Shown(def) && Buyable(def))
                    _buyable.Add(_positions[i]);
            }
            if (_edgeMarkers != null)
                _edgeMarkers.Refresh(_buyable);
        }

        // ---------------------------------------------------------------- detalhe

        void RefreshDetail(AntColony colony, UpgradeDef def)
        {
            string kind = Loc.T(def.Kind == UpgradeKind.Gallery ? "tree.kind.gallery" : "tree.kind.chamber");
            _title.text = $"{NameOf(def).ToUpperInvariant()} · {kind}";
            _effect.text = EffectOf(def).ToUpperInvariant();

            _text.Clear();
            if (def.Kind == UpgradeKind.Gallery)
                AppendGalleryLines(colony, def);
            AppendRequirements(def);
            if (def.Kind == UpgradeKind.Chamber && !def.Initial)
                _text.Append('\n').Append(Loc.T("tree.cost", def.Cost));
            if (_message.Length > 0)
                _text.Append('\n').Append(Loc.T(_message));
            _info.text = _text.ToString();
            LayoutDetail();

            bool gallery = def.Kind == UpgradeKind.Gallery;
            _amountRoot.SetActive(gallery);
            if (gallery)
                for (int i = 0; i < _amountImages.Length; i++)
                    _amountImages[i].color = i == _amount ? BuyEnabled : BuyDisabled;

            bool owned = def.Kind == UpgradeKind.Chamber && _board.Owns(def);
            if (gallery && UpgradeBoard.HasSystem(def))
            {
                int level = _board.Level(def);
                int bought;
                long cost = Amounts[_amount] == 0
                    ? UpgradeCatalog.MaxAffordable(def, level, colony.Nutrients, out bought)
                    : UpgradeCatalog.CostOfLevels(def, level, Amounts[_amount], out bought);
                bool full = !_board.CanLevel(def);
                _buyLabel.text = full ? Loc.T("tree.acquired") : Loc.T("tree.unlock.cost", cost);
                _buyImage.color = !full && bought > 0 && _board.Unlockable(def) && colony.Nutrients >= cost ? BuyEnabled : BuyDisabled;
            }
            else if (UpgradeBoard.HasSystem(def) && !def.QueenNode.HasValue)
            {
                _buyLabel.text = owned ? Loc.T("tree.acquired") : Loc.T("tree.unlock.cost", def.Cost);
                _buyImage.color = !owned && _board.Unlockable(def) && colony.Nutrients >= def.Cost ? BuyEnabled : BuyDisabled;
            }
            else if (UpgradeBoard.HasSystem(def))
            {
                _buyLabel.text = owned ? Loc.T("tree.acquired") : Loc.T("tree.unlock.cost", def.Cost);
                _buyImage.color = !owned && colony.CheckBuy(def.QueenNode.Value) == BuyBlock.None && colony.Nutrients >= def.Cost
                    ? BuyEnabled : BuyDisabled;
            }
            else
            {
                _buyLabel.text = owned ? Loc.T("tree.acquired") : Loc.T("tree.soon");
                _buyImage.color = BuyDisabled;
            }
        }

        /// <summary>
        /// Desce o efeito e o bloco de baixo (requisitos, custo, aviso) quando o título ou o efeito passam da altura da caixa
        /// montada pelo setup. Antes, um efeito de 4 linhas (a lixeira, W0) escrevia por cima dos requisitos (relato do
        /// desenvolvedor em 2026-10-21).
        /// </summary>
        void LayoutDetail()
        {
            float titleExtra = Mathf.Max(0f, _title.preferredHeight - _titleHeight);
            float effectHeight = Mathf.Max(_effectHeight, _effect.preferredHeight);
            RectTransform effect = _effect.rectTransform;
            effect.anchoredPosition = new Vector2(_effectPos.x, _effectPos.y - titleExtra);
            effect.sizeDelta = new Vector2(effect.sizeDelta.x, effectHeight);
            _info.rectTransform.anchoredPosition = new Vector2(_infoPos.x, _infoPos.y - titleExtra - (effectHeight - _effectHeight));
        }

        void AppendGalleryLines(AntColony colony, UpgradeDef def)
        {
            int level = _board.Level(def);
            bool full = def.Capped && level >= def.Cap;
            _text.Append(LevelText(def)).Append("  ·  ");
            _text.Append(full ? Loc.T("tree.value.full", Total(def, level))
                              : Loc.T("tree.value", Total(def, level), Total(def, level + 1)));
            int milestone = UpgradeCatalog.NextMilestone(def, level);
            if (milestone > 0)
                _text.Append("  ·  ").Append(Loc.T("tree.milestone", milestone));
            if (full)
                return;
            int bought;
            long cost = Amounts[_amount] == 0
                ? UpgradeCatalog.MaxAffordable(def, level, colony.Nutrients, out bought)
                : UpgradeCatalog.CostOfLevels(def, level, Amounts[_amount], out bought);
            _text.Append('\n').Append(Loc.T("tree.cost.levels", bought, cost));
        }

        void AppendRequirements(UpgradeDef def)
        {
            if (_text.Length > 0)
                _text.Append('\n');
            if (def.Requires.Count == 0 && def.Condition == UpgradeCondition.None)
            {
                _text.Append(Loc.T("tree.requires", Loc.T("tree.none")));
                return;
            }
            var parts = new StringBuilder();
            foreach (UpgradeRequirement r in def.Requires)
            {
                UpgradeDef target = UpgradeCatalog.Get(r.Id);
                if (parts.Length > 0)
                    parts.Append(", ");
                parts.Append("<color=").Append(_board.Meets(r) ? MetColor : MissingColor).Append('>').Append(NameOf(target));
                if (r.Level > 0)
                    parts.Append(' ').Append(Loc.T("tree.level.open", r.Level));
                if (target.Domain != def.Domain && target.Domain != UpgradeDomain.Root)
                    parts.Append(" (").Append(Loc.DomainName(target.Domain)).Append(')');
                parts.Append("</color>");
            }
            if (def.Condition != UpgradeCondition.None)
            {
                if (parts.Length > 0)
                    parts.Append(", ");
                parts.Append("<color=").Append(_board.ConditionMet(def.Condition) ? MetColor : MissingColor).Append('>')
                     .Append(Loc.T(ConditionKey(def.Condition))).Append("</color>");
            }
            if (!_board.TierOpen(def.Tier))
                parts.Append(", <color=").Append(MissingColor).Append('>')
                     .Append(Loc.T("tree.depth", UpgradeCatalog.DepthToOpenTier(def.Tier))).Append("</color>");
            _text.Append(Loc.T("tree.requires", parts.ToString()));
        }

        static string ConditionKey(UpgradeCondition condition)
        {
            switch (condition)
            {
                case UpgradeCondition.FirstRaid: return "tree.firstraid";
                case UpgradeCondition.FiveRaids: return "tree.fiveraids";
                default: return "tree.fiftyadults";
            }
        }

        /// <summary>
        /// Bônus acumulado da galeria no nível, no mesmo sentido do texto do efeito ("3% mais rápido" → 3%): o módulo do
        /// efeito por nível vezes o nível e o marco (modo %), ou a quantidade somada (modo absoluto, "+4").
        /// </summary>
        static string Total(UpgradeDef def, int level)
        {
            if (def.Capped)
                level = Math.Min(level, def.Cap);
            if (def.Additive)
                return "+" + (def.PerLevel * level).ToString("0.#", CultureInfo.InvariantCulture);
            float percent = Mathf.Abs(def.PerLevel) * level * UpgradeCatalog.MilestoneMultiplier(def, level) * 100f;
            return percent.ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        // ---------------------------------------------------------------- textos

        /// <summary>Nome do nó: os da rainha e do formigueiro que já existiam mantêm as chaves antigas.</summary>
        public static string NameOf(UpgradeDef def)
        {
            if (def.QueenNode.HasValue)
                return Loc.QueenName(def.QueenNode.Value);
            return IsLegacyHive(def.Id) ? Loc.HiveName(def.Id) : Loc.UpgradeName(def.Id);
        }

        public static string EffectOf(UpgradeDef def)
        {
            if (def.QueenNode.HasValue)
                return Loc.QueenEffect(def.QueenNode.Value);
            return IsLegacyHive(def.Id) ? Loc.HiveEffect(def.Id) : Loc.UpgradeEffect(def.Id);
        }

        static bool IsLegacyHive(string id)
        {
            if (_legacyHive == null)
            {
                _legacyHive = new HashSet<string>();
                foreach (HiveTreeInfo.Node node in HiveTreeInfo.All)
                    _legacyHive.Add(node.Id);
            }
            return _legacyHive.Contains(id);
        }
    }
}
