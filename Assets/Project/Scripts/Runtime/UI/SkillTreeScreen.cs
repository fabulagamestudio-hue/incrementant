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
using UnityEngine.EventSystems;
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
    /// Dois modos (REQ-206, etapa 5): MELHORIAS, a lista do que dá para comprar (<c>SkillTreeScreen.Upgrades.cs</c>), e EXPLORAR,
    /// a árvore, com a lista da busca (<c>SkillTreeScreen.SearchList.cs</c>). Na interface os modos se chamam LISTA e GRÁFICO; a tela abre no último
    /// escolhido na partida (<see cref="AntColony.TreeListMode"/>, no save), e no GRÁFICO na primeira vez. Comprar é sempre um nível.
    /// Cobre a tela inteira; ESC ou VOLTAR a fecham. A hierarquia é montada pelo Editor
    /// (<c>Incrementant/Setup/Montar HUD da partida</c>), que liga as referências abaixo. Não pausa o jogo (regra em
    /// aberto no design, seção 34).
    /// </summary>
    public sealed partial class SkillTreeScreen : MonoBehaviour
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
            /// <summary>
            /// Pedaços da caverna (por ramo: túneis finos, túneis e câmaras, grupos) que acendem o caminho comprado (opção C,
            /// REQ-101). Vazio = a caverna não acende.
            /// </summary>
            public CaveGraphic[] Caves;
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

        [Header("Busca (pedido do desenvolvedor em 2026-12-05)")]
        [Tooltip("Campo de busca: filtra a lista MELHORIAS; no EXPLORAR, destaca os nós e abre a lista dos achados.")]
        [SerializeField] InputField _search;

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
        [SerializeField] Color _closedTier = new Color(0.08f, 0.05f, 0.03f, 0.78f);

        [Header("Detalhe")]
        [SerializeField] Text _title;
        [SerializeField] Text _effect;
        [SerializeField] Text _info;
        [SerializeField] Button _buyButton;
        [SerializeField] Image _buyImage;
        [SerializeField] Text _buyLabel;

        static readonly Color BuyEnabled = Color.white;
        static readonly Color BuyDisabled = new Color(0.45f, 0.45f, 0.45f);
        const string MetColor = "#8CC759", MissingColor = "#D9775A";

        readonly UpgradeBoard _board = new UpgradeBoard();
        List<UpgradeDef> _defs;
        string _tierLanguage;
        // Anel fechado da última vez que o rótulo dele foi escrito.
        readonly bool[] _tierClosed = new bool[UpgradeCatalog.TierCount];
        static HashSet<string> _legacyHive;

        // Posição e altura do título, do efeito e do bloco de baixo como o setup os montou: o detalhe desce o que vem depois
        // ou sobe o que vem depois conforme a altura real do título e do efeito (LayoutDetail).
        Vector2 _titlePos, _effectPos, _infoPos;
        float _titleHeight;

        int _selected;
        // Chave do aviso da última compra recusada (traduzida a cada quadro); vazio = sem aviso.
        string _message = "";
        UnityAction[] _nodeHandlers;
        UnityAction _recenterHandler;
        // Posição de cada nó na árvore (coordenadas do conteúdo), sem o balanço do idle.
        Vector2[] _positions;
        // Luzes da caverna (CaveGraphic.SetLights): uma por nó (na ordem de _defs) e, depois, uma por grupo de galerias
        // (na ordem de UpgradeRadialLayout.Groups), acesa com qualquer galeria dele. O setup grava os mesmos índices.
        bool[] _caveLights;
        int[][] _groupMembers;
        readonly List<Vector2> _buyable = new List<Vector2>();
        // Dopamina da compra: camada de faíscas e anéis (criada no Awake) e os nós à mostra antes da compra, para achar os que
        // ela revelou.
        SkillTreeFx _fx;
        bool[] _shownBefore;
        readonly StringBuilder _text = new StringBuilder(256);
        // Busca: palavras do texto buscado (sem acento, minúsculas), nome + efeito de cada nó no idioma de _searchLanguage e
        // os nós que batem. Sem palavras, a busca está desligada.
        string[] _searchWords = Array.Empty<string>();
        // Sobe a cada busca digitada: as listas se refazem quando muda.
        int _searchVersion;
        string[] _searchTexts;
        string _searchLanguage;
        bool[] _matches;
        UnityAction<string> _searchHandler, _submitHandler;

        bool Searching => _searchWords.Length > 0;

        /// <summary>
        /// Um campo de texto do HUD está com o foco (a busca da Evolução): as teclas vão para o texto, não para os atalhos do
        /// jogo (R gera outro mapa, P pausa) nem para o WASD/QE da árvore.
        /// </summary>
        public static bool Typing
        {
            get
            {
                EventSystem events = EventSystem.current;
                GameObject selected = events != null ? events.currentSelectedGameObject : null;
                return selected != null && selected.TryGetComponent(out InputField field) && field.isFocused;
            }
        }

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
                _backButton == null || _title == null || !ModesValid())
            {
                Debug.LogError($"{name}: SkillTreeScreen com referências faltando (rode Incrementant/Setup/Montar HUD da partida).", this);
                enabled = false;
                return;
            }
            _titleHeight = _title.rectTransform.sizeDelta.y;
            _titlePos = _title.rectTransform.anchoredPosition;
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
            var nodeIndex = new Dictionary<string, int>();
            for (int i = 0; i < _defs.Count; i++)
                nodeIndex[_defs[i].Id] = i;
            _groupMembers = new int[layout.Groups.Count][];
            for (int g = 0; g < _groupMembers.Length; g++)
            {
                List<string> members = layout.Groups[g].Members;
                _groupMembers[g] = new int[members.Count];
                for (int m = 0; m < members.Count; m++)
                    _groupMembers[g][m] = nodeIndex[members[m]];
            }
            _caveLights = new bool[_defs.Count + _groupMembers.Length];
            _matches = new bool[_defs.Count];
            _shownBefore = new bool[_defs.Count];
            _fx = SkillTreeFx.Create((RectTransform)transform);
            _searchHandler = SetSearch;
            _submitHandler = _ => SubmitSearch();
            _recenterHandler = () => FocusFrontier(false);
            AwakeModes();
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
            if (_recenterButton != null)
                _recenterButton.onClick.AddListener(_recenterHandler);
            if (_search != null)
            {
                _search.onValueChanged.AddListener(_searchHandler);
                _search.onSubmit.AddListener(_submitHandler);
            }
            EnableModes();
            FocusFrontier(true);
            // A tela abre no último modo escolhido na partida (a árvore já fica na fronteira para o GRÁFICO).
            OpenLastMode();
        }

        /// <summary>
        /// Leva a vista, no zoom de leitura, à fronteira: o nó selecionado se dá para comprá-lo, senão o nó comprável mais perto
        /// da Câmara real (que passa a ser o selecionado), senão a Câmara real. A árvore não encolhe para caber na tela (pedido do desenvolvedor em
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
                int nearest = -1;
                float best = float.MaxValue;
                for (int i = 0; i < _defs.Count; i++)
                {
                    if (!Buyable(_defs[i]))
                        continue;
                    float distance = _positions[i].sqrMagnitude;
                    if (distance < best)
                    {
                        best = distance;
                        nearest = i;
                    }
                }
                // A seleção acompanha a câmera (REQ-206): o painel de detalhe mostra o nó que está no centro da tela.
                if (nearest >= 0)
                {
                    Select(nearest);
                    target = _positions[nearest];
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
            if (_recenterButton != null)
                _recenterButton.onClick.RemoveListener(_recenterHandler);
            DisableModes();
            if (_search != null)
            {
                _search.onValueChanged.RemoveListener(_searchHandler);
                _search.onSubmit.RemoveListener(_submitHandler);
                // Cada abertura começa sem busca.
                _search.SetTextWithoutNotify("");
                SetSearch("");
            }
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
            int levelBefore = _board.Level(def);
            for (int i = 0; i < _defs.Count; i++)
                _shownBefore[i] = Shown(_defs[i]);
            BuyBlock block;
            if (UpgradeBoard.HasSystem(def) && def.QueenNode.HasValue)
                block = colony.TryBuy(def.QueenNode.Value);
            else if (UpgradeBoard.HasSystem(def))
                block = colony.TryBuyUpgrade(def, 1, out _); // sempre um nível (REQ-206: o seletor ×1/×10/MÁX saiu)
            else
                block = _board.Owns(def) && def.Kind == UpgradeKind.Chamber ? BuyBlock.Owned : BuyBlock.NotAvailableYet;
            _message = BlockKey(block);
            if (block != BuyBlock.None)
            {
                GameAudio.Play(SfxId.UiDeny);
                ButtonJuice.Deny(_buyButton.gameObject);
                return;
            }
            CelebrateBuy(colony, def, levelBefore);
        }

        // Dopamina da compra (2026-12-12, valores provisórios): cores e quantidades.
        static readonly Color BuyGold = new Color32(232, 214, 92, 255);
        const int ButtonSparks = 10, NodeSparks = 16, BigNodeSparks = 30, RevealSparks = 10;
        const float ButtonSparkSpeed = 520f, NodeSparkSpeed = 640f, BigNodeSparkSpeed = 820f, RevealSparkSpeed = 420f;
        const float NodeRing = 80f, BigNodeRing = 130f, RevealDelay = 0.22f, RevealStagger = 0.09f;

        /// <summary>
        /// Resposta à compra que deu certo (o som Buy e o "-N" já saem da colônia). Nos dois modos: faíscas douradas no botão,
        /// pulso do saldo e do título. Na árvore: o nó estoura com faíscas e um anel (mais forte na câmara, no nó que fica
        /// completo e no marco de galeria) e os nós que a compra revelou entram crescendo, um depois do outro, com faíscas
        /// azuis (a cor de "o que o nó libera").
        /// </summary>
        void CelebrateBuy(AntColony colony, UpgradeDef def, int levelBefore)
        {
            _board.Refresh(colony.Tree, colony.RaidsSurvived, colony.Ants.Count, colony.Galleries);
            int level = _board.Level(def);
            int milestone = UpgradeCatalog.NextMilestone(def, levelBefore);
            bool big = def.Kind == UpgradeKind.Chamber || Progress(def) >= 1f || milestone > 0 && level >= milestone;

            var button = (RectTransform)_buyButton.transform;
            _fx.Burst(button.TransformPoint(button.rect.center), BuyGold, ButtonSparks, ButtonSparkSpeed);
            Juice.Pulse.Play(_nutrients, Juice.Pulse.Loss);
            Juice.Pulse.Play(_title, Juice.Pulse.Gain, 1.06f);

            bool tree = _mode == Mode.Explore;
            if (tree)
            {
                SkillNodeWidget node = _tree.Nodes[_selected];
                node.Celebrate(big);
                Vector3 at = node.transform.position;
                _fx.Burst(at, BuyGold, big ? BigNodeSparks : NodeSparks, big ? BigNodeSparkSpeed : NodeSparkSpeed);
                _fx.RingAt(at, BuyGold, big ? BigNodeRing : NodeRing);
                if (big)
                    _fx.RingAt(at, Color.white, BigNodeRing * 0.7f, 0.08f);
            }
            int revealed = 0;
            Rect visible = _tree.Viewport.VisibleRect;
            for (int i = 0; i < _defs.Count; i++)
            {
                if (_shownBefore[i] || !Shown(_defs[i]))
                    continue;
                float delay = RevealDelay + revealed * RevealStagger;
                revealed++;
                SkillNodeWidget node = _tree.Nodes[i];
                node.Reveal(delay);
                // O widget ainda está desativado (o RefreshTree o liga neste quadro), mas o transform já está no lugar.
                if (tree && visible.Contains(_positions[i]))
                    _fx.Burst(node.transform.position, _linkUnlocks, RevealSparks, RevealSparkSpeed, delay);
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
            if (_mode == Mode.Explore)
            {
                RefreshTree(_tree, _defs, _selected);
                RefreshNavigation();
                RefreshSearchList(colony);
                RefreshListTab();
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null && keyboard.cKey.wasPressedThisFrame && !Typing)
                    FocusFrontier(false);
            }
            else
                RefreshUpgrades(colony);
            RefreshDetail(colony, Selected);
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
                widget.SetSearch(Searching, _matches[i]);
                if (def.Kind == UpgradeKind.Gallery)
                    widget.SetLevel(LevelText(def));
            }
            RefreshCaves(view, defs);
            RefreshLinks(view, defs, selected);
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
        /// Caminho aceso (opção C, REQ-101, sobre as cores por tema): o túnel e a câmara de cada nó que o jogador já tem (câmara
        /// comprada, galeria com nível) ficam no tom vivo do ramo; o resto segue no vão apagado. Corredor e túnel de um grupo de
        /// galerias acendem com qualquer galeria dele.
        /// </summary>
        void RefreshCaves(TreeView view, List<UpgradeDef> defs)
        {
            if (view.Caves == null || view.Caves.Length == 0)
                return;
            for (int i = 0; i < defs.Count; i++)
                _caveLights[i] = Progress(defs[i]) > 0f;
            for (int g = 0; g < _groupMembers.Length; g++)
            {
                bool any = false;
                foreach (int m in _groupMembers[g])
                    any |= _caveLights[m];
                _caveLights[defs.Count + g] = any;
            }
            foreach (CaveGraphic cave in view.Caves)
                if (cave != null)
                    cave.SetLights(_caveLights);
        }

        /// <summary>
        /// As ligações do túnel dos nós à mostra ficam visíveis numa cor discreta (pedido do desenvolvedor em 2026-10-26, de volta
        /// depois do radial); as cruzadas, de outro ramo, só com uma das pontas selecionada. As do nó selecionado ganham a cor do estado, pulsando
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
                // A ligação cruzada (requisito de outro ramo) só aparece com uma das pontas selecionada: solta, ela
                // atravessa a árvore inteira (pedido do desenvolvedor em 2026-12-08).
                if (link.Cross && !mine)
                    shown = false;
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

        /// <summary>Cor pulsante de uma linha destacada: varia pouco, sem piscar.</summary>
        Color Pulse(Color color)
        {
            float pulse = Vfx.Motion ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * _linkPulseSpeed) : 0.5f;
            Color result = Color.Lerp(color * 0.9f, Color.Lerp(color, Color.white, 0.12f), pulse);
            result.a = 1f;
            return result;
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

        /// <summary>
        /// Setas da borda: só com uma busca, apontando os nós achados à mostra fora da vista (REQ-206: sem busca, a árvore fica
        /// limpa; o CENTRALIZAR leva à fronteira).
        /// </summary>
        void RefreshNavigation()
        {
            _buyable.Clear();
            if (Searching)
                for (int i = 0; i < _defs.Count; i++)
                    if (_matches[i] && Shown(_defs[i]))
                        _buyable.Add(_positions[i]);
            if (_edgeMarkers != null)
                _edgeMarkers.Refresh(_buyable);
        }

        // ---------------------------------------------------------------- busca

        /// <summary>
        /// Busca da tela (pedido do desenvolvedor em 2026-12-05, depois de não achar o Depósito de areia): o nó bate quando o
        /// nome ou o efeito, no idioma do jogo, contêm todas as palavras buscadas, sem diferença de maiúsculas e acentos.
        /// Os que batem ganham a marca da busca, os outros ficam apagados e as setas da borda apontam os achados; a lista
        /// MELHORIAS só mostra os que batem e o EXPLORAR abre a lista dos achados.
        /// </summary>
        void SetSearch(string query)
        {
            string folded = Fold(query ?? "");
            _searchWords = folded.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            _searchVersion++;
            SearchChanged();
            if (_searchTexts == null || _searchLanguage != Loc.Code)
            {
                _searchLanguage = Loc.Code;
                _searchTexts = new string[_defs.Count];
                for (int i = 0; i < _defs.Count; i++)
                    _searchTexts[i] = Fold(NameOf(_defs[i]) + " " + EffectOf(_defs[i]));
            }
            for (int i = 0; i < _defs.Count; i++)
            {
                bool match = Searching;
                foreach (string word in _searchWords)
                    match &= _searchTexts[i].Contains(word);
                _matches[i] = match;
            }
        }

        /// <summary>Minúsculas sem acento (Normalization D sem as marcas): "Depósito" e "deposito" batem.</summary>
        static string Fold(string text)
        {
            string decomposed = text.Normalize(NormalizationForm.FormD);
            var result = new StringBuilder(decomposed.Length);
            foreach (char c in decomposed)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    result.Append(char.ToLowerInvariant(c));
            return result.ToString();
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
            bool owned = def.Kind == UpgradeKind.Chamber && _board.Owns(def);
            if (gallery && UpgradeBoard.HasSystem(def))
            {
                long cost = UpgradeCatalog.CostOfLevels(def, _board.Level(def), 1, out int bought);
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
        /// Empilha título, efeito e o bloco de baixo (requisitos, custo, aviso) pela altura real de cada texto, com um vão fixo
        /// entre eles. Antes, um efeito de 4 linhas (a lixeira, W0) escrevia por cima dos requisitos
        /// (relato do desenvolvedor em 2026-10-21); depois, a altura mínima da caixa deixava uma linha em branco antes de
        /// "REQUISITO" quando o texto era mais curto que ela (2026-12-06).
        /// </summary>
        void LayoutDetail()
        {
            // Meia linha de respiro entre os blocos: menos que isso o "REQUISITO" parece continuação do efeito.
            const float BlockGap = 16f;
            RectTransform title = _title.rectTransform;
            float titleHeight = _title.preferredHeight;
            float effectHeight = _effect.preferredHeight;
            title.sizeDelta = new Vector2(title.sizeDelta.x, Mathf.Max(_titleHeight, titleHeight));
            float effectY = _titlePos.y - titleHeight - BlockGap;
            RectTransform effect = _effect.rectTransform;
            effect.anchoredPosition = new Vector2(_effectPos.x, effectY);
            effect.sizeDelta = new Vector2(effect.sizeDelta.x, Mathf.Max(1f, effectHeight));
            _info.rectTransform.anchoredPosition = new Vector2(_infoPos.x, effectY - effectHeight - BlockGap);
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
            long cost = UpgradeCatalog.CostOfLevels(def, level, 1, out int bought);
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
