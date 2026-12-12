using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.Texts;
using Fabula.Incrementant.Upgrades;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Modos da tela Evolução (REQ-206, etapa 5, mockup aprovado em 2026-12-12): MELHORIAS, a lista rolável dos nós que dá
    /// para comprar agora (o mesmo <see cref="Buyable"/> da fronteira), do mais barato ao mais caro, com filtros pelo selo do
    /// efeito; e EXPLORAR, a árvore radial. As abas ficam na linha da busca e a tela abre em MELHORIAS. A linha só seleciona:
    /// a compra fica no detalhe, que no MELHORIAS ocupa a coluna da direita e ganha o VER NA ÁRVORE.
    /// </summary>
    public sealed partial class SkillTreeScreen
    {
        enum Mode { Upgrades, Explore }

        /// <summary>Filtros da lista MELHORIAS, na ordem dos botões montados pelo setup.</summary>
        enum Filter { All, New, Area, Speed, Load, Economy, Combat }

        const int FilterCount = 7;
        static readonly string[] FilterKeys =
        {
            "tree.filter.all", "tree.filter.new", "tree.filter.area", "tree.filter.speed", "tree.filter.load",
            "tree.filter.economy", "tree.filter.combat",
        };
        // Selos (nome do sprite sem "badge_") de cada filtro. NOVO também leva todas as câmaras; RAPIDEZ e ECONOMIA, só galerias.
        static readonly string[] SpeedBadges = { "ant_speed", "move_speed", "room_speed" };
        static readonly string[] LoadBadges = { "load", "capacity" };
        static readonly string[] EconomyBadges = { "yield", "save", "block_salvage", "cheap_egg" };
        static readonly string[] CombatBadges = { "damage", "defense", "health", "heal", "mirror" };
        const string BadgePrefix = "badge_";
        const string CountColor = "#8C7A64";

        [Header("Modos MELHORIAS e EXPLORAR (REQ-206, etapa 5)")]
        [SerializeField] Button _upgradesTab;
        [SerializeField] Button _exploreTab;
        [SerializeField] Text _upgradesTabLabel;
        [SerializeField] Text _exploreTabLabel;
        [SerializeField] Sprite _tabActive;
        [SerializeField] Sprite _tabInactive;
        [SerializeField] Color _tabTextActive = new Color(0.23f, 0.13f, 0.07f);
        [SerializeField] Color _tabTextInactive = new Color(0.61f, 0.55f, 0.45f);
        [Tooltip("Página da árvore (janela, setas da borda, CENTRALIZAR): só no EXPLORAR.")]
        [SerializeField] GameObject _explorePage;
        [Tooltip("Página MELHORIAS (filtros e lista): só no MELHORIAS.")]
        [SerializeField] GameObject _upgradesPage;
        [Tooltip("Painel do detalhe: no canto de baixo no EXPLORAR, a coluna inteira no MELHORIAS (o pivô fica embaixo).")]
        [SerializeField] RectTransform _detailPanel;
        [SerializeField] Vector2 _detailSizeExplore = new Vector2(640, 420);
        [SerializeField] Vector2 _detailSizeUpgrades = new Vector2(640, 814);
        [Tooltip("Troca para o EXPLORAR com o nó selecionado no centro (só no MELHORIAS).")]
        [SerializeField] Button _seeInTreeButton;
        [Tooltip("Altura do DESBLOQUEAR no MELHORIAS, em cima do VER NA ÁRVORE; no EXPLORAR fica a da montagem.")]
        [SerializeField] float _buyRaisedY = 96f;

        [Header("Lista MELHORIAS")]
        [Tooltip("TUDO, NOVO, ÁREA, RAPIDEZ, CARGA, ECONOMIA, COMBATE (nessa ordem).")]
        [SerializeField] Button[] _filterButtons;
        [SerializeField] Text[] _filterLabels;
        [SerializeField] Sprite _filterOn;
        [SerializeField] Sprite _filterOff;
        [SerializeField] ScrollRect _upgradeScroll;
        [Tooltip("Linha-modelo (desligada); o runtime clona uma por nó da lista.")]
        [SerializeField] SkillListRow _upgradeRowTemplate;
        [SerializeField] Text _upgradeEmpty;
        [SerializeField] Color _rowSelected = new Color(0.55f, 0.78f, 0.35f, 0.18f);
        [SerializeField] Color _costAffordable = new Color(0.55f, 0.78f, 0.35f);
        [SerializeField] Color _costShort = new Color(0.85f, 0.47f, 0.35f);

        Mode _mode;
        Filter _filter;
        // Escolher a primeira linha na próxima montagem da lista (abertura, filtro ou busca novos).
        bool _selectFirst;
        int _selectedRow;
        float _buyRestY;
        int[] _filterMask;
        long[] _nextCost;
        readonly int[] _filterCounts = new int[FilterCount];
        readonly List<int> _candidates = new List<int>();
        readonly List<int> _rows = new List<int>();
        readonly List<SkillListRow> _rowPool = new List<SkillListRow>();
        int _upgradesSignature;
        int _listTabCount = -1;
        string _listTabLanguage;
        UnityAction _upgradesTabHandler, _exploreTabHandler, _seeInTreeHandler;
        UnityAction[] _filterHandlers;
        System.Comparison<int> _byCostThenName;
        // Nome e efeito de cada nó no idioma de _namesLanguage (a lista e a busca reescrevem muitas linhas de uma vez).
        string[] _names, _effects;
        string _namesLanguage;

        bool ModesValid() =>
            _upgradesTab != null && _exploreTab != null && _upgradesTabLabel != null && _exploreTabLabel != null &&
            _explorePage != null && _upgradesPage != null && _detailPanel != null && _seeInTreeButton != null &&
            _filterButtons != null && _filterButtons.Length == FilterCount && _filterLabels != null &&
            _filterLabels.Length == FilterCount && _upgradeScroll != null && _upgradeRowTemplate != null && SearchListValid();

        void AwakeModes()
        {
            _filterMask = new int[_defs.Count];
            for (int i = 0; i < _defs.Count; i++)
                _filterMask[i] = MaskOf(_defs[i], _tree.Nodes[i].BadgeSprite);
            _nextCost = new long[_defs.Count];
            _buyRestY = ((RectTransform)_buyButton.transform).anchoredPosition.y;
            _upgradesTabHandler = () => SetMode(Mode.Upgrades);
            _exploreTabHandler = () => SetMode(Mode.Explore);
            _seeInTreeHandler = SeeInTree;
            _filterHandlers = new UnityAction[FilterCount];
            for (int f = 0; f < FilterCount; f++)
            {
                var filter = (Filter)f;
                _filterHandlers[f] = () => SetFilter(filter);
            }
            _byCostThenName = (a, b) =>
            {
                int cost = _nextCost[a].CompareTo(_nextCost[b]);
                return cost != 0 ? cost : CompareNames(_names[a], _names[b]);
            };
            _upgradeRowTemplate.gameObject.SetActive(false);
            AwakeSearchList();
        }

        /// <summary>Ordem alfabética sem diferença de acento e maiúsculas ("Área" junto de "Aproveitar", não depois do Z).</summary>
        static int CompareNames(string a, string b) =>
            System.Globalization.CultureInfo.InvariantCulture.CompareInfo.Compare(a, b,
                System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace);

        /// <summary>Filtros de que o nó faz parte (bit = <see cref="Filter"/>), pelo selo que o setup pôs no losango dele.</summary>
        static int MaskOf(UpgradeDef def, Sprite badgeSprite)
        {
            string badge = badgeSprite != null && badgeSprite.name.StartsWith(BadgePrefix) ? badgeSprite.name.Substring(BadgePrefix.Length) : "";
            bool gallery = def.Kind == UpgradeKind.Gallery;
            int mask = 1 << (int)Filter.All;
            if (!gallery || badge == "more_rooms")
                mask |= 1 << (int)Filter.New;
            if (badge == "area")
                mask |= 1 << (int)Filter.Area;
            if (gallery && System.Array.IndexOf(SpeedBadges, badge) >= 0)
                mask |= 1 << (int)Filter.Speed;
            if (System.Array.IndexOf(LoadBadges, badge) >= 0)
                mask |= 1 << (int)Filter.Load;
            if (gallery && System.Array.IndexOf(EconomyBadges, badge) >= 0)
                mask |= 1 << (int)Filter.Economy;
            if (System.Array.IndexOf(CombatBadges, badge) >= 0)
                mask |= 1 << (int)Filter.Combat;
            return mask;
        }

        void EnableModes()
        {
            _upgradesTab.onClick.AddListener(_upgradesTabHandler);
            _exploreTab.onClick.AddListener(_exploreTabHandler);
            _seeInTreeButton.onClick.AddListener(_seeInTreeHandler);
            for (int f = 0; f < FilterCount; f++)
                _filterButtons[f].onClick.AddListener(_filterHandlers[f]);
        }

        void DisableModes()
        {
            _upgradesTab.onClick.RemoveListener(_upgradesTabHandler);
            _exploreTab.onClick.RemoveListener(_exploreTabHandler);
            _seeInTreeButton.onClick.RemoveListener(_seeInTreeHandler);
            for (int f = 0; f < FilterCount; f++)
                _filterButtons[f].onClick.RemoveListener(_filterHandlers[f]);
        }

        /// <summary>
        /// A abertura volta ao último modo escolhido na partida (<see cref="AntColony.TreeListMode"/>; GRÁFICO na primeira vez
        /// de cada jogo, pedido do desenvolvedor em 2026-12-12). A LISTA abre em TUDO, no topo e na linha mais barata.
        /// </summary>
        void OpenLastMode()
        {
            _filter = Filter.All;
            _upgradeScroll.verticalNormalizedPosition = 1f;
            AntColony colony = _game.Colony;
            bool list = colony != null && colony.TreeListMode;
            _selectFirst = list;
            SetMode(list ? Mode.Upgrades : Mode.Explore);
        }

        /// <summary>
        /// Abre no GRÁFICO já no nó de área do ambiente (REQ-206 etapa 7: o EVOLUÇÃO de "depósito cheio no teto" e da ficha
        /// da sala): a primeira etapa da linha de área (<see cref="UpgradeCatalog.AreaLineOf"/>) que ainda não está completa e
        /// já aparece na árvore. Sem linha ou sem etapa à mostra, fica na fronteira. Não muda o modo guardado da partida.
        /// </summary>
        public void ShowAreaOf(PaintRoom room)
        {
            string line = UpgradeCatalog.AreaLineOf(room);
            if (line == null || _defs == null)
                return;
            int target = -1;
            for (int stage = 1; target < 0; stage++)
            {
                int index = _defs.FindIndex(d => d.Id == line + stage);
                if (index < 0)
                    break;
                if (Shown(_defs[index]) && Progress(_defs[index]) < 1f)
                    target = index;
            }
            if (target < 0)
                return;
            bool listMode = _game.Colony != null && _game.Colony.TreeListMode;
            Select(target);
            SetMode(Mode.Explore);
            if (_game.Colony != null)
                _game.Colony.TreeListMode = listMode;
            _tree.Viewport.Focus(_positions[target], true);
        }

        void SetMode(Mode mode)
        {
            _mode = mode;
            // A escolha vale para as próximas aberturas desta partida e vai para o save.
            if (_game.Colony != null)
                _game.Colony.TreeListMode = mode == Mode.Upgrades;
            bool explore = mode == Mode.Explore;
            if (_explorePage.activeSelf != explore)
                _explorePage.SetActive(explore);
            if (_upgradesPage.activeSelf == explore)
                _upgradesPage.SetActive(!explore);
            SetTab(_upgradesTab, _upgradesTabLabel, !explore);
            SetTab(_exploreTab, _exploreTabLabel, explore);
            _exploreTabLabel.text = Loc.T("tree.mode.explore");
            _detailPanel.sizeDelta = explore ? _detailSizeExplore : _detailSizeUpgrades;
            _seeInTreeButton.gameObject.SetActive(!explore);
            var buy = (RectTransform)_buyButton.transform;
            buy.anchoredPosition = new Vector2(buy.anchoredPosition.x, explore ? _buyRestY : _buyRaisedY);
            _upgradesSignature = 0;
            HideSearchList();
            // No EXPLORAR, a árvore vai na hora ao nó selecionado (o da lista, com VER NA ÁRVORE), ou à fronteira.
            if (explore)
            {
                if (Shown(Selected))
                    _tree.Viewport.Focus(_positions[_selected], true);
                else
                    FocusFrontier(true);
            }
        }

        void SetTab(Button tab, Text label, bool active)
        {
            if (tab.targetGraphic is Image image && _tabActive != null && _tabInactive != null)
                image.sprite = active ? _tabActive : _tabInactive;
            label.color = active ? _tabTextActive : _tabTextInactive;
        }

        void SetFilter(Filter filter)
        {
            _filter = filter;
            _selectFirst = true;
            _upgradesSignature = 0;
            _upgradeScroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>VER NA ÁRVORE: troca para o EXPLORAR com o nó selecionado no centro, sem a lista da busca por cima.</summary>
        void SeeInTree()
        {
            SetMode(Mode.Explore);
            _searchListClosed = true;
        }

        /// <summary>Custo do próximo nível (galeria) ou da câmara.</summary>
        long NextCost(UpgradeDef def) =>
            def.Kind == UpgradeKind.Gallery ? UpgradeCatalog.CostOfLevels(def, _board.Level(def), 1, out _) : def.Cost;

        void EnsureNames()
        {
            if (_names != null && _namesLanguage == Loc.Code)
                return;
            _namesLanguage = Loc.Code;
            _names ??= new string[_defs.Count];
            _effects ??= new string[_defs.Count];
            for (int i = 0; i < _defs.Count; i++)
            {
                _names[i] = NameOf(_defs[i]);
                _effects[i] = EffectOf(_defs[i]);
            }
        }

        /// <summary>
        /// Lista MELHORIAS: refeita só quando os compráveis, os níveis, o filtro, a busca ou o idioma mudam; a cada quadro só
        /// a seleção e a cor do custo (laranja sem saldo).
        /// </summary>
        void RefreshUpgrades(AntColony colony)
        {
            _candidates.Clear();
            int signature = 17;
            for (int i = 0; i < _defs.Count; i++)
            {
                UpgradeDef def = _defs[i];
                if (!Buyable(def))
                    continue;
                _candidates.Add(i);
                signature = unchecked(signature * 31 + i * 1009 + _board.Level(def));
            }
            signature = unchecked(((signature * 31 + (int)_filter) * 31 + _searchVersion) * 31 + (Loc.Code?.GetHashCode() ?? 0));
            if (signature == 0)
                signature = 1;
            if (signature != _upgradesSignature)
            {
                _upgradesSignature = signature;
                RebuildUpgrades();
            }
            for (int k = 0; k < _rows.Count; k++)
            {
                SkillListRow row = _rowPool[k];
                int node = _rows[k];
                row.Background.color = node == _selected ? _rowSelected : Color.clear;
                row.Cost.color = colony.Nutrients >= _nextCost[node] ? _costAffordable : _costShort;
                if (node == _selected)
                    _selectedRow = k;
            }
        }

        void RebuildUpgrades()
        {
            EnsureNames();
            System.Array.Clear(_filterCounts, 0, FilterCount);
            _rows.Clear();
            int filterBit = 1 << (int)_filter;
            foreach (int i in _candidates)
            {
                if (Searching && !_matches[i])
                    continue;
                int mask = _filterMask[i];
                for (int f = 0; f < FilterCount; f++)
                    if ((mask & (1 << f)) != 0)
                        _filterCounts[f]++;
                if ((mask & filterBit) == 0)
                    continue;
                _nextCost[i] = NextCost(_defs[i]);
                _rows.Add(i);
            }
            _rows.Sort(_byCostThenName);

            Transform parent = _upgradeScroll.content;
            for (int k = 0; k < _rows.Count; k++)
            {
                if (k == _rowPool.Count)
                    _rowPool.Add(NewRow(_upgradeRowTemplate, parent, _rowPool.Count, PickUpgradeRow));
                SkillListRow row = _rowPool[k];
                int node = _rows[k];
                UpgradeDef def = _defs[node];
                SkillNodeWidget widget = _tree.Nodes[node];
                row.SetNode(_diamondAvailable, widget.IconSprite, widget.BadgeSprite, false);
                row.Name.text = _names[node];
                row.Effect.text = _effects[node];
                row.Level.text = def.Kind == UpgradeKind.Gallery ? LevelText(def) : Loc.T("tree.row.new");
                row.Cost.text = Loc.T("hud.nutrients.value", _nextCost[node]);
                if (!row.gameObject.activeSelf)
                    row.gameObject.SetActive(true);
                row.transform.SetSiblingIndex(k);
            }
            for (int k = _rows.Count; k < _rowPool.Count; k++)
                if (_rowPool[k].gameObject.activeSelf)
                    _rowPool[k].gameObject.SetActive(false);
            if (_upgradeEmpty != null)
            {
                _upgradeEmpty.enabled = _rows.Count == 0;
                _upgradeEmpty.text = Loc.T("tree.upgrades.empty");
            }

            for (int f = 0; f < FilterCount; f++)
            {
                _filterLabels[f].text = $"{Loc.T(FilterKeys[f])} <color={CountColor}>{_filterCounts[f]}</color>";
                if (_filterButtons[f].targetGraphic is Image image && _filterOn != null && _filterOff != null)
                    image.sprite = f == (int)_filter ? _filterOn : _filterOff;
            }
            SetListTabCount(_candidates.Count);

            // A seleção acompanha a lista: a primeira linha quando pedida; se o nó saiu (câmara comprada, galeria no teto),
            // a linha que ficou no lugar dele.
            if (_rows.Count == 0)
                return;
            if (_selectFirst)
            {
                _selectFirst = false;
                Select(_rows[0]);
                _selectedRow = 0;
            }
            else if (!_rows.Contains(_selected))
            {
                _selectedRow = Mathf.Clamp(_selectedRow, 0, _rows.Count - 1);
                Select(_rows[_selectedRow]);
            }
        }

        /// <summary>
        /// Rótulo da aba LISTA com quantos nós dá para comprar. No GRÁFICO a lista não é montada, então a conta vem de
        /// <see cref="RefreshListTab"/>; o texto só é refeito quando a conta ou o idioma mudam.
        /// </summary>
        void SetListTabCount(int count)
        {
            if (count == _listTabCount && _listTabLanguage == Loc.Code)
                return;
            _listTabCount = count;
            _listTabLanguage = Loc.Code;
            _upgradesTabLabel.text = $"{Loc.T("tree.mode.upgrades")} <size=12>{count}</size>";
        }

        void RefreshListTab()
        {
            int count = 0;
            foreach (UpgradeDef def in _defs)
                if (Buyable(def))
                    count++;
            SetListTabCount(count);
        }

        void PickUpgradeRow(int row)
        {
            if (row < _rows.Count)
                Select(_rows[row]);
        }

        /// <summary>
        /// Clona a linha-modelo; o clique avisa o índice da linha. Sem o ButtonJuice que o HUD põe em todo botão: uma linha da
        /// largura da lista não flutua nem cresce no hover (passaria da máscara); o fundo tingido já marca a escolhida.
        /// </summary>
        static SkillListRow NewRow(SkillListRow template, Transform parent, int index, UnityAction<int> pick)
        {
            SkillListRow row = Instantiate(template, parent);
            row.name = template.name.Replace("Modelo", "") + index;
            if (row.TryGetComponent(out ButtonJuice juice))
                Destroy(juice);
            row.Button.onClick.AddListener(() => pick(index));
            return row;
        }
    }
}
