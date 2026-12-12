using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using Fabula.Incrementant.World;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Aba Produção do painel da colônia (REQ-150): o que a fundição e a forja produzem, para o ambiente inteiro. Cinco
    /// linhas de opções (fundição: metal da barra; fundição: conversão, REQ-151; forja: tipo; forja: metal; forja: conversão
    /// em areia), com até <see cref="ProductionColumns"/> botões cada (<see cref="ProductionLineCount"/>); a opção escolhida
    /// fica com o sprite de foco. As duas linhas da fundição são uma escolha só (<see cref="WorkshopProduction.Recipe"/>), e o
    /// tipo da forja e a areia também (<see cref="WorkshopProduction.ForgeSand"/>). Os rótulos são estáticos (localizados
    /// pela cena); o painel só troca o sprite e muda <see cref="AntColony.Production"/>. Guia: WorkshopGuide, "Escolha da produção".
    /// </summary>
    public sealed partial class ColonyPanel
    {
        /// <summary>Linhas da aba: fundição (barra), fundição (conversão), tipo da forja, metal da forja, forja (conversão).</summary>
        public const int ProductionLines = 5;
        /// <summary>Mais opções numa linha (automático e as três escolhas); a de conversão tem 2.</summary>
        public const int ProductionColumns = 4;
        /// <summary>Barras da fundição: as 4 primeiras receitas de <see cref="WorkshopProduction.Recipes"/>; as conversões vêm depois.</summary>
        const int BarRecipes = 4;

        static readonly int[] LineCounts = { BarRecipes, 2, 4, 4, 1 };

        /// <summary>Opções da linha.</summary>
        public static int ProductionLineCount(int line) => LineCounts[line];

        /// <summary>Índice do primeiro botão da linha.</summary>
        public static int ProductionLineStart(int line)
        {
            int start = 0;
            for (int l = 0; l < line; l++)
                start += LineCounts[l];
            return start;
        }

        public static int ProductionOptions => ProductionLineStart(ProductionLines);

        static void ProductionCell(int option, out int line, out int column)
        {
            line = 0;
            while (option >= LineCounts[line])
                option -= LineCounts[line++];
            column = option;
        }

        [Header("Produção: botões em ordem de linha (fundição: barra, conversão; forja: tipo, metal, conversão), ProductionLineCount por linha")]
        [SerializeField] Button _productionTab;
        [SerializeField] Image _productionTabImage;
        [SerializeField] GameObject _productionPage;
        [SerializeField] Button[] _productionOptions;
        [SerializeField] Image[] _productionOptionImages;

        [Header("Produção: cartões Fundição (0) e Forja (1), com o estado tirado dos avisos (REQ-206, etapa 6)")]
        [Tooltip("Marca vermelha na aba quando a fundição ou a forja está parada.")]
        [SerializeField] GameObject _productionTabAlert;
        [Tooltip("Selo do estado de cada cartão: fundo e texto.")]
        [SerializeField] Image[] _productionStateImages;
        [SerializeField] Text[] _productionStateLabels;
        [Tooltip("O que a escolha de agora faz (texto da dica da opção escolhida).")]
        [SerializeField] Text[] _productionChoiceTexts;
        [Tooltip("Avisos do ambiente (até 2, o pior primeiro), embaixo do cartão.")]
        [SerializeField] Text[] _productionStatusTexts;
        [Tooltip("Ação do pior aviso (VER, PINTAR...).")]
        [SerializeField] Button[] _productionActions;
        [SerializeField] Text[] _productionActionLabels;

        static readonly PaintRoom[] ProductionRooms = { PaintRoom.Smelter, PaintRoom.Forge };
        const int ProductionStatusLines = 2;
        const float ProductionAlertsSeconds = 1f;
        static readonly Color[] StateColors =
        {
            new Color32(0x3e, 0x7a, 0x1e, 0xff), new Color32(0xb9, 0xaa, 0x92, 0xff), new Color32(0xc0, 0x6a, 0x12, 0xff),
            new Color32(0xa8, 0x3a, 0x2a, 0xff), new Color32(0xb9, 0xaa, 0x92, 0xff),
        };

        UnityAction[] _productionHandlers;
        UnityAction[] _productionActionHandlers;
        readonly ColonyAlerts _productionAlerts = new ColonyAlerts();
        readonly System.Text.StringBuilder _productionText = new System.Text.StringBuilder(256);
        readonly AlertAction[] _productionAction = new AlertAction[2];
        readonly PaintRoom[] _productionTarget = new PaintRoom[2];
        readonly int[] _productionFocusVisits = new int[2];
        float _nextProductionAlerts;

        bool ProductionValid() =>
            _productionTab != null && _productionTabImage != null && _productionPage != null &&
            Has(_productionOptions, ProductionOptions) && Has(_productionOptionImages, ProductionOptions) &&
            _productionTabAlert != null && Has(_productionStateImages, 2) && Has(_productionStateLabels, 2) &&
            Has(_productionChoiceTexts, 2) && Has(_productionStatusTexts, 2) && Has(_productionActions, 2) &&
            Has(_productionActionLabels, 2);

        void InitProduction()
        {
            _productionHandlers = new UnityAction[ProductionOptions];
            for (int i = 0; i < ProductionOptions; i++)
            {
                int option = i;
                _productionHandlers[i] = () => ChooseProduction(option);
            }
            _productionActionHandlers = new UnityAction[2];
            for (int c = 0; c < 2; c++)
            {
                int card = c;
                _productionActionHandlers[c] = () => RunProductionAction(card);
            }
        }

        void BindProduction(bool bind)
        {
            Bind(_productionTab, ShowProduction, bind);
            for (int i = 0; i < ProductionOptions; i++)
                Bind(_productionOptions[i], _productionHandlers[i], bind);
            for (int c = 0; c < 2; c++)
                Bind(_productionActions[c], _productionActionHandlers[c], bind);
        }

        void AttachProductionTooltips(HudTooltips tooltips)
        {
            for (int i = 0; i < ProductionOptions; i++)
            {
                ProductionCell(i, out int line, out int column);
                string key = ProductionTipKey(line, column);
                tooltips.Attach(_productionOptions[i], () => Loc.T(key));
            }
        }

        void ShowProduction() => ShowPage(Page.Production);

        void ChooseProduction(int option)
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            ProductionCell(option, out int line, out int column);
            WorkshopProduction production = colony.Production;
            switch (line)
            {
                case 0: production.SetRecipe(WorkshopProduction.Recipes[column]); break;
                case 1: production.SetRecipe(WorkshopProduction.Recipes[BarRecipes + column]); break;
                case 2: production.SetForgeKind(WorkshopProduction.Kinds[column]); break;
                case 3: production.SetForgeMetal(WorkshopProduction.Metals[column]); break;
                default: production.SetForgeSand(); break;
            }
            _nextRefresh = 0f;
        }

        /// <summary>
        /// Marca a opção escolhida de cada linha (nas duas da fundição, só a da receita escolhida; no tipo da forja e na areia,
        /// só a que vale).
        /// </summary>
        void RefreshProduction(AntColony colony)
        {
            WorkshopProduction production = colony.Production;
            for (int i = 0; i < ProductionOptions; i++)
            {
                ProductionCell(i, out int line, out int column);
                bool chosen;
                switch (line)
                {
                    case 0: chosen = production.Recipe == WorkshopProduction.Recipes[column]; break;
                    case 1: chosen = production.Recipe == WorkshopProduction.Recipes[BarRecipes + column]; break;
                    case 2: chosen = !production.ForgeSand && production.ForgeKind == WorkshopProduction.Kinds[column]; break;
                    case 3: chosen = production.ForgeMetal == WorkshopProduction.Metals[column]; break;
                    default: chosen = production.ForgeSand; break;
                }
                _productionOptionImages[i].sprite = chosen ? _buttonActive : _buttonIdle;
                // Convertendo pedra em areia, o metal da forja não vale: a linha fica apagada.
                bool faded = line == 3 && production.ForgeSand;
                _productionOptionImages[i].color = faded ? FadedButton : Color.white;
                _productionOptions[i].interactable = !faded;
                if (chosen)
                    _productionChoiceTexts[line < 2 ? 0 : 1].text = line == 3 ? _productionChoiceTexts[1].text : Loc.T(ProductionTipKey(line, column));
            }
            RefreshProductionCards();
        }

        static readonly Color FadedButton = new Color(1f, 1f, 1f, 0.45f);

        /// <summary>Refaz os avisos (1x por segundo, com o painel aberto em qualquer aba) para a marca da aba e os cartões.</summary>
        void RefreshProductionAlerts(AntColony colony)
        {
            if (Time.unscaledTime < _nextProductionAlerts)
                return;
            _nextProductionAlerts = Time.unscaledTime + ProductionAlertsSeconds;
            _productionAlerts.Build(colony, _game.Grid);
            bool blocked = false;
            foreach (AlertGroup group in _productionAlerts.Rooms)
                if (group.HasRoom && System.Array.IndexOf(ProductionRooms, group.Room) >= 0 && group.Worst == AlertLevel.Blocked)
                    blocked = true;
            if (_productionTabAlert.activeSelf != blocked)
                _productionTabAlert.SetActive(blocked);
        }

        /// <summary>Selo, avisos e ação de cada cartão, a partir do grupo do ambiente nos avisos.</summary>
        void RefreshProductionCards()
        {
            AntColony colony = _game.Colony;
            for (int c = 0; c < 2; c++)
            {
                PaintRoom room = ProductionRooms[c];
                AlertGroup group = null;
                foreach (AlertGroup g in _productionAlerts.Rooms)
                    if (g.HasRoom && g.Room == room)
                        group = g;
                bool painted = colony.PaintBudget.Used(room) > 0;
                // 0 produzindo, 1 esperando (só dicas), 2 atenção, 3 parada, 4 sem sala.
                int state = !painted ? 4 : group == null ? 0 : group.Worst == AlertLevel.Blocked ? 3
                    : group.Worst == AlertLevel.Warning ? 2 : 1;
                _productionStateImages[c].color = StateColors[state];
                _productionStateLabels[c].color = state == 1 || state == 4 ? Ink : Color.white;
                _productionStateLabels[c].text = Loc.T(state == 0 ? "colony.prod.state.ok" : state == 1 ? "colony.prod.state.waiting"
                    : state == 2 ? "colony.prod.state.warning" : state == 3 ? "colony.prod.state.blocked" : "colony.prod.state.none");
                _productionText.Clear();
                AlertAction action = painted ? AlertAction.Focus : AlertAction.Paint;
                PaintRoom target = room;
                if (!painted)
                    _productionText.Append(Loc.T("colony.prod.noroom"));
                else if (group == null)
                    _productionText.Append(Loc.T("colony.prod.ok"));
                else
                {
                    // O pior primeiro: parado, atenção e só depois as dicas.
                    int shown = 0;
                    for (int level = (int)AlertLevel.Blocked; level >= 0 && shown < ProductionStatusLines; level--)
                        for (int i = 0; i < group.Lines.Count && shown < ProductionStatusLines; i++)
                        {
                            if ((int)group.Levels[i] != level)
                                continue;
                            if (shown == 0 && group.Actions[i] != AlertAction.None)
                            {
                                action = group.Actions[i];
                                target = group.Targets[i];
                            }
                            AppendStatus(group.Levels[i], group.Lines[i]);
                            shown++;
                        }
                }
                _productionStatusTexts[c].text = _productionText.ToString();
                _productionAction[c] = action;
                _productionTarget[c] = target;
                _productionActionLabels[c].text = AlertsPanel.ActionLabel(action);
            }
        }

        void AppendStatus(AlertLevel level, string line)
        {
            AlertsPanel.SplitSentence(line, out string main, out string detail);
            if (_productionText.Length > 0)
                _productionText.Append('\n');
            string color = level == AlertLevel.Blocked ? "#a83a2a" : level == AlertLevel.Warning ? "#b0600c" : "#8c7a64";
            _productionText.Append("<color=").Append(color).Append('>').Append(main).Append("</color>");
            if (detail.Length > 0)
                _productionText.Append("\n<size=12><color=#8c7a64>").Append(detail).Append("</color></size>");
        }

        /// <summary>VER (cada clique, outro trecho da sala) fica aqui; o resto vai ao HUD.</summary>
        void RunProductionAction(int card)
        {
            AlertAction action = _productionAction[card];
            PaintRoom room = _productionTarget[card];
            if (action == AlertAction.Focus)
            {
                Close();
                _game.FocusRoom(room, _productionFocusVisits[card]++, 0.6f);
                return;
            }
            if (action == AlertAction.Work || action == AlertAction.Depots || action == AlertAction.Routes || action == AlertAction.Production)
            {
                ShowTab(action);
                return;
            }
            ActionRequested?.Invoke(action, room);
        }

        // ---------------------------------------------------------------- chaves (literais: o teste de chaves lê os literais)

        /// <summary>
        /// Rótulo da opção: na linha 1, a conversão; nas outras, a coluna 0 é o automático e as demais, o metal (linhas 0 e 3)
        /// ou o tipo (linha 2).
        /// </summary>
        public static string ProductionOptionKey(int line, int column)
        {
            if (line == 1)
                return column == 0 ? "colony.prod.foodtodirt" : "colony.prod.dirttostone";
            if (line == 4)
                return "colony.prod.stonetosand";
            if (column == 0)
                return "colony.prod.auto";
            if (line == 2)
            {
                switch (WorkshopProduction.Kinds[column])
                {
                    case EquipKind.Tool: return "colony.prod.tool";
                    case EquipKind.Weapon: return "colony.prod.weapon";
                    default: return "colony.prod.armor";
                }
            }
            switch (column)
            {
                case 1: return "colony.prod.copper";
                case 2: return "colony.prod.iron";
                default: return "colony.prod.gold";
            }
        }

        /// <summary>Título da linha.</summary>
        public static string ProductionLineKey(int line)
        {
            switch (line)
            {
                case 0: return "colony.prod.smelter";
                case 1: return "colony.prod.convert";
                case 2: return "colony.prod.forgekind";
                case 3: return "colony.prod.forgemetal";
                default: return "colony.prod.forgeconvert";
            }
        }

        static string ProductionTipKey(int line, int column)
        {
            switch (line)
            {
                case 0: return column == 0 ? "tip.colony.prod.smelter.auto" : "tip.colony.prod.smelter.metal";
                case 1: return column == 0 ? "tip.colony.prod.foodtodirt" : "tip.colony.prod.dirttostone";
                case 2: return column == 0 ? "tip.colony.prod.kind.auto" : "tip.colony.prod.kind";
                case 3: return column == 0 ? "tip.colony.prod.metal.auto" : "tip.colony.prod.metal";
                default: return "tip.colony.prod.stonetosand";
            }
        }
    }
}
