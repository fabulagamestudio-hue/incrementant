using System.Collections.Generic;
using System.Text;
using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Janela de avisos (botão AVISOS do menu Colônia; pedido do desenvolvedor em 2026-12-06): o que está incorreto, incompleto
    /// ou faltando, em duas abas, AMBIENTES (um bloco por ambiente) e FORMIGAS (geral, rainha e um bloco por classe). O conteúdo
    /// vem de <see cref="ColonyAlerts"/>; quem abre e fecha é o <see cref="AntFarmHud"/>. A hierarquia é montada por
    /// <c>Incrementant/Setup/Montar HUD da partida</c>. A aba AMBIENTES tem uma linha de filtros (2026-12-06, contra a poluição
    /// visual): TODOS ou uma categoria (<see cref="AlertRoomCategory"/>) e SEM DICAS, que esconde as linhas [DICA]. No topo da
    /// aba AMBIENTES, uma linha por região de marcas que nenhuma formiga alcança (REQ-180), com VER PROBLEMA, que fecha a janela
    /// e leva a câmera ao ponto médio da região. Cada aviso é uma linha (REQ-206, etapa 6): selo da gravidade, a primeira frase
    /// na tinta e o resto apagado embaixo, e um botão com a ação que resolve (<see cref="AlertAction"/>): VER leva a câmera ao
    /// ambiente aqui mesmo; as outras o <see cref="AntFarmHud"/> executa por <see cref="ActionRequested"/>.
    /// </summary>
    public sealed class AlertsPanel : MonoBehaviour
    {
        [SerializeField] AntFarmGame _game;
        [SerializeField] Button _close;

        [Header("Abas (o rótulo é escrito pelo código, com a contagem)")]
        [SerializeField] Button _roomsTab;
        [SerializeField] Image _roomsTabImage;
        [SerializeField] Text _roomsTabLabel;
        [SerializeField] Button _antsTab;
        [SerializeField] Image _antsTabImage;
        [SerializeField] Text _antsTabLabel;
        [SerializeField] Sprite _tabActive;
        [SerializeField] Sprite _tabInactive;

        [Header("Filtros da aba AMBIENTES (o rótulo das categorias é escrito pelo código, com a contagem)")]
        [Tooltip("Linha dos filtros; some na aba FORMIGAS.")]
        [SerializeField] GameObject _roomFilters;
        [Tooltip("TODOS e uma por AlertRoomCategory, na ordem do enum.")]
        [SerializeField] Button[] _filterButtons;
        [SerializeField] Image[] _filterImages;
        [SerializeField] Text[] _filterLabels;
        [SerializeField] Button _hintsToggle;
        [SerializeField] Image _hintsToggleImage;

        [Header("Conteúdo")]
        [Tooltip("Linha de cima: quantos parados, de atenção e dicas há na aba aberta.")]
        [SerializeField] Text _summary;
        [Tooltip("Mensagens soltas (aba vazia, filtro vazio, +N regiões), abaixo dos blocos.")]
        [SerializeField] Text _body;
        [Tooltip("Lista dos blocos (filho do conteúdo da rolagem), com os moldes escondidos do título e da linha.")]
        [SerializeField] RectTransform _blockList;
        [SerializeField] Text _groupTitleTemplate;
        [Tooltip("Molde de um aviso: Image \"Selo\" (com Text \"Texto\"), Text \"Texto\" e Button \"Acao\" (com Text \"Texto\").")]
        [SerializeField] GameObject _lineTemplate;
        [SerializeField] ScrollRect _scroll;

        [Header("Marcas inalcançáveis (REQ-180)")]
        [Tooltip("Lista das regiões, acima do texto dos blocos (filho do conteúdo da rolagem).")]
        [SerializeField] GameObject _regionList;
        [Tooltip("Molde de uma linha (escondido, filho da lista): Text \"Texto\" e Button \"VerProblema\".")]
        [SerializeField] GameObject _regionRowTemplate;

        const float RefreshSeconds = 0.25f;
        // Linhas de região no máximo (o resto vira "+N regiões" no texto) e duração do deslize da câmera.
        const int MaxRegionRows = 20;
        const float FocusSeconds = 0.6f;
        // Cores das gravidades no papel claro do painel (dica, atenção, parado) e do título dos blocos.
        static readonly string[] FilterKeys =
            { "alerts.filter.all", "alerts.filter.production", "alerts.filter.storage", "alerts.filter.waste", "alerts.filter.lookout" };
        static readonly string[] LevelColors = { "#5c544c", "#b0600c", "#a8201a" };
        // Fundo do selo de cada gravidade (dica, atenção, parado) e a tinta do texto nele.
        internal static readonly Color[] SealColors = { new Color32(0xb9, 0xaa, 0x92, 0xff), new Color32(0xc0, 0x6a, 0x12, 0xff), new Color32(0xa8, 0x3a, 0x2a, 0xff) };
        internal static readonly Color[] SealInk = { new Color32(0x3b, 0x21, 0x12, 0xff), Color.white, Color.white };
        static readonly Color TitleInk = new Color32(0x3b, 0x21, 0x12, 0xff);
        const string DetailColor = "#8c7a64";
        const int DetailSize = 12;

        /// <summary>Ação pedida por um botão (menos o VER, que a janela faz): o <see cref="AntFarmHud"/> fecha a janela e executa.</summary>
        public event System.Action<AlertAction, PaintRoom> ActionRequested;

        readonly ColonyAlerts _alerts = new ColonyAlerts();
        readonly StringBuilder _text = new StringBuilder(2048);
        readonly int[] _shownCounts = new int[3];
        readonly int[] _categoryProblems = new int[FilterKeys.Length];
        UnityAction[] _filterActions;
        readonly List<RegionRow> _regionRows = new List<RegionRow>();
        int _shownRegions;

        sealed class RegionRow
        {
            public GameObject Root;
            public Text Label;
            public Button Button;
            public UnityAction Action;
        }

        sealed class LineRow
        {
            public GameObject Root;
            public Image Seal;
            public Text SealLabel;
            public Text Label;
            public Button Button;
            public Text ButtonLabel;
            public AlertAction Action;
            public PaintRoom Target;
        }

        readonly List<Text> _titles = new List<Text>();
        readonly List<LineRow> _lines = new List<LineRow>();
        // Quantas vezes o VER de cada ambiente foi usado (cada clique vai a outro trecho da sala).
        readonly int[] _focusVisits = new int[System.Enum.GetValues(typeof(PaintRoom)).Length];
        bool _valid, _showAnts, _hideHints;
        // 0 = TODOS; 1 + AlertRoomCategory nas demais.
        int _filter;
        float _nextRefresh;

        void Awake()
        {
            _valid = _game != null && _close != null && _roomsTab != null && _roomsTabImage != null && _roomsTabLabel != null &&
                     _antsTab != null && _antsTabImage != null && _antsTabLabel != null && _summary != null && _body != null &&
                     _roomFilters != null && _hintsToggle != null && _hintsToggleImage != null && _filterButtons != null &&
                     _filterButtons.Length == FilterKeys.Length && _filterImages != null && _filterImages.Length == FilterKeys.Length &&
                     _filterLabels != null && _filterLabels.Length == FilterKeys.Length && _regionList != null &&
                     _regionRowTemplate != null && _regionRowTemplate.transform.Find("Texto") != null &&
                     _regionRowTemplate.transform.Find("VerProblema") != null && _blockList != null && _groupTitleTemplate != null &&
                     _lineTemplate != null && _lineTemplate.transform.Find("Selo/Texto") != null &&
                     _lineTemplate.transform.Find("Texto") != null && _lineTemplate.transform.Find("Acao/Texto") != null;
            if (!_valid)
            {
                Debug.LogError($"{name}: AlertsPanel com referências faltando (rode Incrementant/Setup/Montar HUD da partida).", this);
                enabled = false;
                return;
            }
            _regionRowTemplate.SetActive(false);
            _groupTitleTemplate.gameObject.SetActive(false);
            _lineTemplate.SetActive(false);
            _filterActions = new UnityAction[FilterKeys.Length];
            for (int i = 0; i < FilterKeys.Length; i++)
            {
                int filter = i;
                _filterActions[i] = () => SetFilter(filter);
            }
        }

        void OnEnable()
        {
            if (!_valid)
                return;
            _close.onClick.AddListener(Close);
            _roomsTab.onClick.AddListener(ShowRooms);
            _antsTab.onClick.AddListener(ShowAnts);
            for (int i = 0; i < _filterButtons.Length; i++)
                _filterButtons[i].onClick.AddListener(_filterActions[i]);
            _hintsToggle.onClick.AddListener(ToggleHints);
            foreach (RegionRow row in _regionRows)
                row.Button.onClick.AddListener(row.Action);
            RefreshFilterSprites();
            ShowTab(_showAnts);
        }

        void OnDisable()
        {
            if (!_valid)
                return;
            _close.onClick.RemoveListener(Close);
            _roomsTab.onClick.RemoveListener(ShowRooms);
            _antsTab.onClick.RemoveListener(ShowAnts);
            for (int i = 0; i < _filterButtons.Length; i++)
                _filterButtons[i].onClick.RemoveListener(_filterActions[i]);
            _hintsToggle.onClick.RemoveListener(ToggleHints);
            foreach (RegionRow row in _regionRows)
                row.Button.onClick.RemoveListener(row.Action);
        }

        public void Close() => gameObject.SetActive(false);

        void ShowRooms() => ShowTab(false);

        void ShowAnts() => ShowTab(true);

        void ShowTab(bool ants)
        {
            _showAnts = ants;
            if (_tabActive != null && _tabInactive != null)
            {
                _roomsTabImage.sprite = ants ? _tabInactive : _tabActive;
                _antsTabImage.sprite = ants ? _tabActive : _tabInactive;
            }
            _roomFilters.SetActive(!ants);
            ResetView();
        }

        void SetFilter(int filter)
        {
            _filter = filter;
            RefreshFilterSprites();
            ResetView();
        }

        void ToggleHints()
        {
            _hideHints = !_hideHints;
            RefreshFilterSprites();
            ResetView();
        }

        void ResetView()
        {
            if (_scroll != null)
                _scroll.verticalNormalizedPosition = 1f;
            _nextRefresh = 0f;
        }

        void RefreshFilterSprites()
        {
            if (_tabActive == null || _tabInactive == null)
                return;
            for (int i = 0; i < _filterImages.Length; i++)
                _filterImages[i].sprite = i == _filter ? _tabActive : _tabInactive;
            _hintsToggleImage.sprite = _hideHints ? _tabActive : _tabInactive;
        }

        void Update()
        {
            if (Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + RefreshSeconds;
            _alerts.Build(_game.Colony, _game.Grid);
            _roomsTabLabel.text = TabLabel(Loc.T("alerts.tab.rooms"), _alerts.RoomCounts);
            _antsTabLabel.text = TabLabel(Loc.T("alerts.tab.ants"), _alerts.AntCounts);
            if (!_showAnts)
                RefreshFilterLabels();
            RefreshRegions(!_showAnts);
            _body.text = Body(_showAnts ? _alerts.Ants : _alerts.Rooms, !_showAnts);
            _body.gameObject.SetActive(_body.text.Length > 0);
            // O resumo conta só o que está na lista (com os filtros aplicados).
            _summary.text = Loc.T("alerts.summary", _shownCounts[(int)AlertLevel.Blocked], _shownCounts[(int)AlertLevel.Warning],
                                  _shownCounts[(int)AlertLevel.Hint]);
        }

        /// <summary>Linhas das regiões inalcançáveis (só na aba AMBIENTES, com qualquer filtro): reaproveita as linhas já criadas.</summary>
        void RefreshRegions(bool show)
        {
            List<UnreachableRegion> regions = _alerts.Unreachable;
            _shownRegions = show ? Mathf.Min(regions.Count, MaxRegionRows) : 0;
            while (_regionRows.Count < _shownRegions)
                _regionRows.Add(CreateRegionRow(_regionRows.Count));
            string label = LevelLabel(AlertLevel.Warning);
            for (int i = 0; i < _regionRows.Count; i++)
            {
                RegionRow row = _regionRows[i];
                bool active = i < _shownRegions;
                if (row.Root.activeSelf != active)
                    row.Root.SetActive(active);
                if (active)
                    row.Label.text = $"<color={LevelColors[(int)AlertLevel.Warning]}>{label}</color> " +
                                     Loc.T(regions[i].Cells == 1 ? "alerts.reach.region.one" : "alerts.reach.region", regions[i].Cells);
            }
            if (_regionList.activeSelf != _shownRegions > 0)
                _regionList.SetActive(_shownRegions > 0);
        }

        RegionRow CreateRegionRow(int index)
        {
            GameObject root = Instantiate(_regionRowTemplate, _regionRowTemplate.transform.parent, false);
            root.name = "Regiao" + index;
            var row = new RegionRow
            {
                Root = root,
                Label = root.transform.Find("Texto").GetComponent<Text>(),
                Button = root.transform.Find("VerProblema").GetComponent<Button>(),
                Action = () => FocusRegion(index),
            };
            row.Button.onClick.AddListener(row.Action);
            return row;
        }

        /// <summary>VER PROBLEMA: fecha a janela (o mapa fica à vista) e desliza a câmera até o ponto médio da região.</summary>
        void FocusRegion(int index)
        {
            if (index >= _alerts.Unreachable.Count)
                return;
            Vector2 center = _alerts.Unreachable[index].Center;
            Close();
            _game.FocusCell(center, FocusSeconds);
        }

        /// <summary>Rótulo de cada categoria com os problemas dela (parados + atenção), como nas abas.</summary>
        void RefreshFilterLabels()
        {
            System.Array.Clear(_categoryProblems, 0, _categoryProblems.Length);
            foreach (AlertGroup group in _alerts.Rooms)
            foreach (AlertLevel level in group.Levels)
                if (level != AlertLevel.Hint)
                    _categoryProblems[1 + (int)group.Category]++;
            _filterLabels[0].text = Loc.T(FilterKeys[0]);
            for (int i = 1; i < FilterKeys.Length; i++)
                _filterLabels[i].text = _categoryProblems[i] > 0 ? $"{Loc.T(FilterKeys[i])} ({_categoryProblems[i]})" : Loc.T(FilterKeys[i]);
        }

        bool Passes(AlertGroup group, bool filtered) => !filtered || _filter == 0 || (int)group.Category == _filter - 1;

        /// <summary>Rótulo da aba com os problemas dela (parados + atenção) entre parênteses, mesmo zero.</summary>
        static string TabLabel(string name, int[] counts)
        {
            int problems = counts[(int)AlertLevel.Blocked] + counts[(int)AlertLevel.Warning];
            return $"{name} ({problems})"; // sempre com o número, mesmo 0 (REQ-206, etapa 6)
        }

        /// <summary>
        /// Blocos da aba em linhas (título e um aviso por linha); <paramref name="filtered"/> aplica a categoria e o SEM DICAS
        /// (aba AMBIENTES). Devolve as mensagens soltas: "+N regiões", aba vazia ou filtro vazio.
        /// </summary>
        string Body(List<AlertGroup> groups, bool filtered)
        {
            System.Array.Clear(_shownCounts, 0, 3);
            _shownCounts[(int)AlertLevel.Warning] += _shownRegions;
            _text.Clear();
            int hidden = filtered ? _alerts.Unreachable.Count - _shownRegions : 0;
            if (hidden > 0)
            {
                _shownCounts[(int)AlertLevel.Warning] += hidden;
                _text.Append("<color=").Append(LevelColors[(int)AlertLevel.Warning]).Append('>').Append(LevelLabel(AlertLevel.Warning))
                     .Append("</color> ").Append(Loc.T("alerts.reach.more", hidden));
            }
            int titles = 0, lines = 0, sibling = 0;
            bool hideHints = filtered && _hideHints;
            foreach (AlertGroup group in groups)
            {
                // Sem dicas, um bloco só de dicas some inteiro (o pior dele é dica).
                if (!Passes(group, filtered) || hideHints && group.Worst == AlertLevel.Hint)
                    continue;
                Text title = TitleAt(titles++);
                title.text = group.Title;
                title.color = group.Worst == AlertLevel.Hint ? TitleInk : SealColors[(int)group.Worst];
                title.transform.SetSiblingIndex(sibling++);
                for (int i = 0; i < group.Lines.Count; i++)
                {
                    AlertLevel level = group.Levels[i];
                    if (hideHints && level == AlertLevel.Hint)
                        continue;
                    _shownCounts[(int)level]++;
                    LineRow row = LineAt(lines++);
                    row.Root.transform.SetSiblingIndex(sibling++);
                    FillLine(row, level, group.Lines[i], group.Actions[i], group.Targets[i]);
                }
            }
            for (int i = titles; i < _titles.Count; i++)
                if (_titles[i].gameObject.activeSelf)
                    _titles[i].gameObject.SetActive(false);
            for (int i = lines; i < _lines.Count; i++)
                if (_lines[i].Root.activeSelf)
                    _lines[i].Root.SetActive(false);
            if (lines > 0 || _shownRegions > 0)
                return _text.ToString();
            if (_text.Length > 0)
                return _text.ToString();
            return groups.Count == 0 ? Loc.T("alerts.none") : Loc.T("alerts.filter.none");
        }

        Text TitleAt(int index)
        {
            while (_titles.Count <= index)
            {
                Text title = Instantiate(_groupTitleTemplate, _blockList, false);
                title.name = "Titulo" + _titles.Count;
                _titles.Add(title);
            }
            Text t = _titles[index];
            if (!t.gameObject.activeSelf)
                t.gameObject.SetActive(true);
            return t;
        }

        LineRow LineAt(int index)
        {
            while (_lines.Count <= index)
            {
                GameObject root = Instantiate(_lineTemplate, _blockList, false);
                root.name = "Aviso" + _lines.Count;
                var row = new LineRow
                {
                    Root = root,
                    Seal = root.transform.Find("Selo").GetComponent<Image>(),
                    SealLabel = root.transform.Find("Selo/Texto").GetComponent<Text>(),
                    Label = root.transform.Find("Texto").GetComponent<Text>(),
                    Button = root.transform.Find("Acao").GetComponent<Button>(),
                    ButtonLabel = root.transform.Find("Acao/Texto").GetComponent<Text>(),
                };
                row.Button.onClick.AddListener(() => RunAction(row.Action, row.Target));
                _lines.Add(row);
            }
            LineRow r = _lines[index];
            if (!r.Root.activeSelf)
                r.Root.SetActive(true);
            return r;
        }

        /// <summary>Selo, a primeira frase na tinta, o resto apagado e menor embaixo, e o botão da ação (some sem ação).</summary>
        void FillLine(LineRow row, AlertLevel level, string text, AlertAction action, PaintRoom target)
        {
            row.Seal.color = SealColors[(int)level];
            row.SealLabel.color = SealInk[(int)level];
            row.SealLabel.text = LevelLabel(level).Trim('[', ']');
            SplitSentence(text, out string main, out string detail);
            row.Label.text = detail.Length == 0 ? main
                : main + "\n<size=" + DetailSize + "><color=" + DetailColor + ">" + detail + "</color></size>";
            row.Action = action;
            row.Target = target;
            bool hasAction = action != AlertAction.None;
            if (row.Button.gameObject.activeSelf != hasAction)
                row.Button.gameObject.SetActive(hasAction);
            if (hasAction)
                row.ButtonLabel.text = ActionLabel(action);
        }

        /// <summary>Corta depois da primeira frase ("." seguido de espaço): o resto é a explicação.</summary>
        public static void SplitSentence(string text, out string main, out string detail)
        {
            int cut = text.IndexOf(". ", System.StringComparison.Ordinal);
            if (cut < 0 || cut + 2 >= text.Length)
            {
                main = text;
                detail = string.Empty;
                return;
            }
            main = text.Substring(0, cut + 1);
            detail = text.Substring(cut + 2).Trim();
        }

        public static string ActionLabel(AlertAction action)
        {
            switch (action)
            {
                case AlertAction.Focus: return Loc.T("alerts.act.focus");
                case AlertAction.Paint: return Loc.T("alerts.act.paint");
                case AlertAction.Work: return Loc.T("alerts.act.work");
                case AlertAction.Depots: return Loc.T("alerts.act.depots");
                case AlertAction.Routes: return Loc.T("alerts.act.routes");
                case AlertAction.Production: return Loc.T("alerts.act.production");
                case AlertAction.Queen: return Loc.T("alerts.act.queen");
                case AlertAction.Evolution:
                case AlertAction.EvolutionArea: return Loc.T("alerts.act.evolution");
                default: return string.Empty;
            }
        }

        /// <summary>VER: fecha e leva a câmera ao ambiente (cada clique, outro trecho). As demais ficam com o HUD.</summary>
        void RunAction(AlertAction action, PaintRoom target)
        {
            if (action == AlertAction.Focus)
            {
                int visit = _focusVisits[(int)target]++;
                Close();
                _game.FocusRoom(target, visit, FocusSeconds);
                return;
            }
            ActionRequested?.Invoke(action, target);
        }

        internal static string LevelLabel(AlertLevel level) =>
            level == AlertLevel.Blocked ? Loc.T("alerts.level.blocked")
            : level == AlertLevel.Warning ? Loc.T("alerts.level.warning") : Loc.T("alerts.level.hint");
    }
}
