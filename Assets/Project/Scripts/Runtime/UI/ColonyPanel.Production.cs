using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using Fabula.Incrementant.World;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Aba Produção do painel da colônia (REQ-231, mockup aprovado no REQ-230): uma linha por seção da fila do Trabalho, na
    /// mesma ordem (<see cref="WorkPolicy.JobOrder"/>), com as setas e o interruptor da aba Trabalho, o que a seção faz agora,
    /// o que pede, as formigas e o selo. Seções sem pedido ficam escondidas atrás de MOSTRAR, e as setas pulam as escondidas.
    /// À direita, a ficha da seção escolhida, com cada estrutura. Os dados vêm do <see cref="ProductionReport"/>; a escolha da
    /// fundição e da forja fica na ficha da sala (<see cref="WorkshopSheet"/>). Guia: HudGuide, "Produção".
    /// </summary>
    public sealed partial class ColonyPanel
    {
        [Header("Produção")]
        [SerializeField] Button _productionTab;
        [SerializeField] Image _productionTabImage;
        [SerializeField] GameObject _productionPage;
        [Tooltip("Marca vermelha na aba quando alguma seção com pedido está PARADA.")]
        [SerializeField] GameObject _productionTabAlert;
        [SerializeField] Button _productionReset;

        [Header("Produção: uma linha por seção, na ordem de WorkPolicy.Jobs")]
        [SerializeField] RectTransform[] _productionRows;
        [Tooltip("Fundo da linha: clicar escolhe a seção da ficha; a cor marca a escolhida.")]
        [SerializeField] Button[] _productionSelect;
        [SerializeField] Image[] _productionSelectImages;
        [SerializeField] Button[] _productionUp;
        [SerializeField] Button[] _productionDown;
        [SerializeField] Button[] _productionToggles;
        [SerializeField] Image[] _productionToggleImages;
        [SerializeField] Text[] _productionNames;
        [SerializeField] Text[] _productionNow;
        [SerializeField] Text[] _productionNeeds;
        [SerializeField] Text[] _productionAnts;
        [SerializeField] Image[] _productionStateImages;
        [SerializeField] Text[] _productionStateLabels;

        [Header("Produção: linha das seções escondidas (a última da lista)")]
        [SerializeField] RectTransform _productionHiddenRow;
        [SerializeField] Text _productionHiddenText;
        [SerializeField] Button _productionShow;
        [SerializeField] Text _productionShowLabel;

        [Header("Produção: ficha da seção escolhida")]
        [SerializeField] Text _productionCardTitle;
        [SerializeField] Image _productionCardState;
        [SerializeField] Text _productionCardStateLabel;
        [Tooltip("O que a escolha da fundição ou da forja faz (vazio nas outras seções).")]
        [SerializeField] Text _productionCardChoice;
        [SerializeField] Text[] _productionDetailNames;
        [SerializeField] Text[] _productionDetailTexts;
        [Tooltip("Fundo da barra de progresso de cada linha da ficha; o preenchimento é o filho, esticado até a parte feita.")]
        [SerializeField] Image[] _productionDetailBars;
        [SerializeField] Image[] _productionDetailFills;
        [Tooltip("Estruturas além das linhas e os avisos do ambiente da seção.")]
        [SerializeField] Text _productionCardAlerts;
        [SerializeField] Button _productionCardView;

        /// <summary>Linhas da ficha; o setup do HUD monta este número.</summary>
        public const int ProductionDetailRows = 7;
        const int ProductionAlertLines = 2;
        const float ProductionAlertsSeconds = 1f;
        static readonly Color[] StateColors =
        {
            new Color32(0x3e, 0x7a, 0x1e, 0xff), new Color32(0xb9, 0xaa, 0x92, 0xff), new Color32(0xc0, 0x6a, 0x12, 0xff),
            new Color32(0xa8, 0x3a, 0x2a, 0xff), new Color32(0xb9, 0xaa, 0x92, 0xff),
        };
        static readonly Color SelectedRow = new Color32(0x6a, 0xa2, 0x32, 0x40);

        int ProductionCount => WorkPolicy.Jobs.Length;

        UnityAction[] _productionSelectHandlers, _productionUpHandlers, _productionDownHandlers, _productionToggleHandlers;
        readonly ColonyAlerts _productionAlerts = new ColonyAlerts();
        readonly ProductionReport _productionReport = new ProductionReport();
        readonly List<ProductionDetail> _productionDetails = new List<ProductionDetail>(16);
        readonly System.Text.StringBuilder _productionText = new System.Text.StringBuilder(256);
        WorkSection _productionSelected = WorkPolicy.Jobs[0];
        bool _productionShowAll;
        // Sem escolha do jogador, a ficha abre na primeira seção visível da lista.
        bool _productionPicked;
        int _productionFocusVisits;
        float _nextProductionAlerts;

        bool ProductionValid()
        {
            int n = ProductionCount, d = ProductionDetailRows;
            return _productionTab != null && _productionTabImage != null && _productionPage != null && _productionTabAlert != null &&
                   _productionReset != null && Has(_productionRows, n) && Has(_productionSelect, n) && Has(_productionSelectImages, n) &&
                   Has(_productionUp, n) && Has(_productionDown, n) && Has(_productionToggles, n) && Has(_productionToggleImages, n) &&
                   Has(_productionNames, n) && Has(_productionNow, n) && Has(_productionNeeds, n) && Has(_productionAnts, n) &&
                   Has(_productionStateImages, n) && Has(_productionStateLabels, n) && _productionHiddenRow != null &&
                   _productionHiddenText != null && _productionShow != null && _productionShowLabel != null &&
                   _productionCardTitle != null && _productionCardState != null && _productionCardStateLabel != null &&
                   _productionCardChoice != null && Has(_productionDetailNames, d) && Has(_productionDetailTexts, d) &&
                   Has(_productionDetailBars, d) && Has(_productionDetailFills, d) && _productionCardAlerts != null &&
                   _productionCardView != null;
        }

        void InitProduction()
        {
            int n = ProductionCount;
            _productionSelectHandlers = new UnityAction[n];
            _productionUpHandlers = new UnityAction[n];
            _productionDownHandlers = new UnityAction[n];
            _productionToggleHandlers = new UnityAction[n];
            for (int i = 0; i < n; i++)
            {
                WorkSection section = WorkPolicy.Jobs[i];
                _productionSelectHandlers[i] = () => SelectProduction(section);
                _productionUpHandlers[i] = () => MoveProduction(section, -1);
                _productionDownHandlers[i] = () => MoveProduction(section, +1);
                _productionToggleHandlers[i] = () => Toggle(section);
            }
        }

        void BindProduction(bool bind)
        {
            Bind(_productionTab, ShowProduction, bind);
            Bind(_productionReset, ResetProductionOrder, bind);
            Bind(_productionShow, ToggleShowAll, bind);
            Bind(_productionCardView, ViewProduction, bind);
            for (int i = 0; i < ProductionCount; i++)
            {
                Bind(_productionSelect[i], _productionSelectHandlers[i], bind);
                Bind(_productionUp[i], _productionUpHandlers[i], bind);
                Bind(_productionDown[i], _productionDownHandlers[i], bind);
                Bind(_productionToggles[i], _productionToggleHandlers[i], bind);
            }
        }

        void AttachProductionTooltips(HudTooltips tooltips)
        {
            for (int i = 0; i < ProductionCount; i++)
            {
                WorkSection section = WorkPolicy.Jobs[i];
                tooltips.Attach(_productionToggles[i], () => Loc.T(SectionTipKey(section)) + "\n" + Loc.T("tip.colony.toggle"));
                tooltips.Attach(_productionUp[i], () => Loc.T("tip.colony.up"));
                tooltips.Attach(_productionDown[i], () => Loc.T("tip.colony.down"));
            }
            tooltips.Attach(_productionReset, () => Loc.T("tip.colony.prod.reset"));
        }

        void ShowProduction() => ShowPage(Page.Production);

        void SelectProduction(WorkSection section)
        {
            _productionSelected = section;
            _productionPicked = true;
            _nextRefresh = 0f;
        }

        void ToggleShowAll()
        {
            _productionShowAll = !_productionShowAll;
            _nextRefresh = 0f;
        }

        void ResetProductionOrder()
        {
            _game.Colony?.Work.ResetJobOrder();
            _nextRefresh = 0f;
        }

        bool ProductionVisible(WorkSection section) => _productionShowAll || _productionReport.Rows[(int)section].HasRequest;

        /// <summary>
        /// Setas da aba Produção: trocam de lugar com a seção visível de cima (ou de baixo), passando pelas escondidas no
        /// caminho; mexem na mesma fila da aba Trabalho.
        /// </summary>
        void MoveProduction(WorkSection section, int delta)
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            WorkSection[] order = colony.Work.JobOrder;
            int from = System.Array.IndexOf(order, section), to = from + delta;
            while (to >= 0 && to < order.Length && !ProductionVisible(order[to]))
                to += delta;
            if (from < 0 || to < 0 || to >= order.Length)
                return;
            for (int step = 0; step < Mathf.Abs(to - from); step++)
                colony.Work.Move(section, delta);
            _nextRefresh = 0f;
        }

        /// <summary>Avisos (1x por segundo, com o painel aberto em qualquer aba): marca da aba e o texto da ficha.</summary>
        void RefreshProductionAlerts(AntColony colony)
        {
            if (Time.unscaledTime < _nextProductionAlerts)
                return;
            _nextProductionAlerts = Time.unscaledTime + ProductionAlertsSeconds;
            _productionAlerts.Build(colony, _game.Grid);
            _productionReport.Build(colony, _game.Grid);
            bool blocked = false;
            foreach (WorkSection section in WorkPolicy.Jobs)
            {
                ProductionRow row = _productionReport.Rows[(int)section];
                blocked |= row.HasRequest && row.State == ProductionState.Blocked;
            }
            if (_productionTabAlert.activeSelf != blocked)
                _productionTabAlert.SetActive(blocked);
        }

        void RefreshProduction(AntColony colony)
        {
            _productionReport.Build(colony, _game.Grid);
            WorkPolicy work = colony.Work;
            WorkSection[] order = work.JobOrder;
            int hidden = 0, sibling = 0, firstVisible = -1, lastVisible = -1;
            for (int rank = 0; rank < order.Length; rank++)
            {
                if (!ProductionVisible(order[rank]))
                    continue;
                firstVisible = firstVisible < 0 ? rank : firstVisible;
                lastVisible = rank;
            }
            bool selectedVisible = false;
            for (int rank = 0; rank < order.Length; rank++)
            {
                WorkSection section = order[rank];
                int i = System.Array.IndexOf(WorkPolicy.Jobs, section);
                ProductionRow row = _productionReport.Rows[(int)section];
                bool visible = ProductionVisible(section);
                if (!row.HasRequest)
                    hidden++;
                GameObject line = _productionRows[i].gameObject;
                if (line.activeSelf != visible)
                    line.SetActive(visible);
                if (!visible)
                    continue;
                _productionRows[i].SetSiblingIndex(sibling++);
                selectedVisible |= section == _productionSelected;
                bool on = work.IsEnabled(section);
                _productionToggleImages[i].sprite = on ? _toggleOn : _toggleOff;
                _productionUp[i].interactable = rank > firstVisible;
                _productionDown[i].interactable = rank < lastVisible;
                _productionNames[i].text = Loc.T(SectionKey(section));
                _productionNames[i].color = on ? Ink : InkOff;
                _productionNow[i].text = row.Now;
                _productionNeeds[i].text = row.Needs;
                _productionAnts[i].text = row.Ants;
                SetState(_productionStateImages[i], _productionStateLabels[i], row.State);
                _productionSelectImages[i].color = section == _productionSelected ? SelectedRow : Color.clear;
            }
            _productionHiddenRow.SetSiblingIndex(sibling);
            bool hiddenLine = hidden > 0;
            if (_productionHiddenRow.gameObject.activeSelf != hiddenLine)
                _productionHiddenRow.gameObject.SetActive(hiddenLine);
            _productionHiddenText.text = Loc.T(hidden == 1 ? "colony.prod.hidden.one" : "colony.prod.hidden", hidden);
            _productionShowLabel.text = Loc.T(_productionShowAll ? "colony.prod.hide" : "colony.prod.show");
            if ((!selectedVisible || !_productionPicked) && firstVisible >= 0 && _productionSelected != order[firstVisible])
            {
                _productionSelectImages[System.Array.IndexOf(WorkPolicy.Jobs, _productionSelected)].color = Color.clear;
                _productionSelected = order[firstVisible];
                _productionSelectImages[System.Array.IndexOf(WorkPolicy.Jobs, _productionSelected)].color = SelectedRow;
            }
            RefreshProductionCard(colony);
        }

        static void SetState(Image image, Text label, ProductionState state)
        {
            int s = (int)state;
            image.color = StateColors[s];
            label.color = state == ProductionState.Waiting || state == ProductionState.Off ? Ink : Color.white;
            label.text = Loc.T(StateKey(state));
        }

        static string StateKey(ProductionState state)
        {
            switch (state)
            {
                case ProductionState.Working: return "colony.prod.state.ok";
                case ProductionState.Waiting: return "colony.prod.state.waiting";
                case ProductionState.Warning: return "colony.prod.state.warning";
                case ProductionState.Blocked: return "colony.prod.state.blocked";
                default: return "colony.prod.state.off";
            }
        }

        /// <summary>Ficha da seção escolhida: estruturas (ou os dados da seção), o que passou das linhas e os avisos do ambiente.</summary>
        void RefreshProductionCard(AntColony colony)
        {
            WorkSection section = _productionSelected;
            ProductionRow row = _productionReport.Rows[(int)section];
            _productionCardTitle.text = Loc.T(SectionKey(section));
            SetState(_productionCardState, _productionCardStateLabel, row.State);
            _productionCardChoice.text = ChoiceText(colony, section);

            if (!_productionReport.Details(colony, _game.Grid, section, _productionDetails))
            {
                _productionDetails.Add(new ProductionDetail { Name = Loc.T("colony.prod.col.now"), Text = row.Now, Progress = -1f });
                if (row.Needs.Length > 0)
                    _productionDetails.Add(new ProductionDetail { Name = Loc.T("colony.prod.col.needs"), Text = row.Needs, Progress = -1f });
                _productionDetails.Add(new ProductionDetail { Name = Loc.T("colony.prod.col.ants"), Text = row.Ants, Progress = -1f });
            }
            for (int k = 0; k < ProductionDetailRows; k++)
            {
                bool used = k < _productionDetails.Count;
                ProductionDetail detail = used ? _productionDetails[k] : default;
                _productionDetailNames[k].text = used ? detail.Name : "";
                _productionDetailTexts[k].text = used ? detail.Text : "";
                _productionDetailTexts[k].color = detail.Red ? (Color)new Color32(0xa8, 0x3a, 0x2a, 0xff) : Ink;
                bool bar = used && detail.Progress >= 0f;
                if (_productionDetailBars[k].gameObject.activeSelf != bar)
                    _productionDetailBars[k].gameObject.SetActive(bar);
                if (bar)
                    _productionDetailFills[k].rectTransform.anchorMax = new Vector2(Mathf.Clamp01(detail.Progress), 1f);
            }

            _productionText.Clear();
            if (_productionDetails.Count > ProductionDetailRows)
                _productionText.Append("<color=#8c7a64>").Append(Loc.T("colony.prod.more", _productionDetails.Count - ProductionDetailRows))
                               .Append("</color>");
            bool hasRoom = ProductionReport.TryGetRoom(section, out PaintRoom room);
            if (hasRoom)
                AppendRoomAlerts(room);
            _productionCardAlerts.text = _productionText.ToString();
            bool view = hasRoom && colony.PaintBudget.Used(room) > 0;
            if (_productionCardView.gameObject.activeSelf != view)
                _productionCardView.gameObject.SetActive(view);
        }

        /// <summary>O que a escolha da fundição ou da forja faz (a dica da opção escolhida); vazio nas outras seções.</summary>
        static string ChoiceText(AntColony colony, WorkSection section)
        {
            WorkshopProduction production = colony.Production;
            if (section == WorkSection.Furnace)
            {
                int recipe = System.Array.IndexOf(WorkshopProduction.Recipes, production.Recipe);
                return Loc.T(recipe <= 0 ? "tip.colony.prod.smelter.auto"
                    : recipe < 4 ? "tip.colony.prod.smelter.metal" : recipe == 4 ? "tip.colony.prod.foodtodirt" : "tip.colony.prod.dirttostone");
            }
            if (section == WorkSection.Anvil)
                return Loc.T(production.ForgeSand ? "tip.colony.prod.stonetosand"
                    : production.ForgeKind == EquipKind.None ? "tip.colony.prod.kind.auto" : "tip.colony.prod.kind");
            return "";
        }

        /// <summary>Os piores avisos do ambiente da seção (parado e atenção; as dicas ficam na janela de avisos).</summary>
        void AppendRoomAlerts(PaintRoom room)
        {
            foreach (AlertGroup group in _productionAlerts.Rooms)
            {
                if (!group.HasRoom || group.Room != room)
                    continue;
                int shown = 0;
                for (int level = (int)AlertLevel.Blocked; level > (int)AlertLevel.Hint && shown < ProductionAlertLines; level--)
                    for (int i = 0; i < group.Lines.Count && shown < ProductionAlertLines; i++)
                    {
                        if ((int)group.Levels[i] != level)
                            continue;
                        AlertsPanel.SplitSentence(group.Lines[i], out string main, out _);
                        if (_productionText.Length > 0)
                            _productionText.Append('\n');
                        _productionText.Append("<color=").Append(level == (int)AlertLevel.Blocked ? "#a83a2a" : "#b0600c").Append('>')
                                       .Append(main).Append("</color>");
                        shown++;
                    }
            }
        }

        /// <summary>VER: fecha o painel e leva a câmera à sala da seção (cada clique, outro trecho).</summary>
        void ViewProduction()
        {
            if (!ProductionReport.TryGetRoom(_productionSelected, out PaintRoom room))
                return;
            Close();
            _game.FocusRoom(room, _productionFocusVisits++, 0.6f);
        }
    }
}
