using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.EditorTools.UI
{
    /// <summary>Janela de avisos (botão AVISOS do menu Colônia): abas AMBIENTES e FORMIGAS. Ver <see cref="AlertsPanel"/>.</summary>
    public static partial class AntFarmHudSetup
    {
        static readonly Vector2 AlertsPanelSize = new Vector2(1440, 760);
        const float AlertsTabWidth = 320f;
        // Filtros da aba AMBIENTES: TODOS, as 4 categorias (cabem "PRODUCTION (12)") e SEM DICAS.
        const float AlertsFilterHeight = 40f, AlertsFilterGap = 8f;
        static readonly float[] AlertsFilterWidths = { 120f, 236f, 236f, 236f, 236f };
        const float AlertsHintsWidth = 200f;
        // Linha de região inalcançável (REQ-180): texto à esquerda e VER PROBLEMA à direita.
        const float AlertsRegionRowHeight = 44f;
        static readonly Vector2 AlertsRegionButtonSize = new Vector2(240, 40);
        // Linha de aviso (REQ-206, etapa 6): selo da gravidade, texto e botão da ação.
        const float AlertsSealWidth = 132f, AlertsSealHeight = 32f, AlertsLineIndent = 24f;
        static readonly Vector2 AlertsActionSize = new Vector2(220, 40);

        /// <summary>Contagem de problemas no canto direito do botão AVISOS (escrita pelo <see cref="AntFarmHud"/>).</summary>
        static Text BuildAlertsBadge(Transform button)
        {
            Text badge = BuildText(button, "Contagem", "", TextSmall, Ink, TextAnchor.MiddleRight);
            RectTransform rect = badge.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0.5f);
            rect.anchoredPosition = new Vector2(-12, 0);
            rect.sizeDelta = new Vector2(64, 28);
            return badge;
        }

        static AlertsPanel BuildAlertsPanel(Transform root, AntFarmGame game)
        {
            Image panel = BuildPanelWithHeader(root, "PainelAvisos", new Vector2(0.5f, 0.5f), Vector2.zero, AlertsPanelSize, "AVISOS");
            var screen = panel.gameObject.AddComponent<AlertsPanel>();
            var so = new SerializedObject(screen);
            SetObject(so, "_game", game);

            // Rótulos das abas vazios: o painel escreve o nome com a contagem de problemas.
            // Abas mais largas que as do painel da colônia: "ENVIRONMENTS (12)" tem 17 letras de 16 px.
            Button rooms = BuildTab(panel.transform, "AbaAmbientes", ColonyPageMargin, "", true, out Image roomsImage);
            Button ants = BuildTab(panel.transform, "AbaFormigas", ColonyPageMargin + AlertsTabWidth + 8, "", false, out Image antsImage);
            roomsImage.rectTransform.sizeDelta = antsImage.rectTransform.sizeDelta = new Vector2(AlertsTabWidth, 52);
            SetObject(so, "_roomsTab", rooms);
            SetObject(so, "_roomsTabImage", roomsImage);
            SetText(so, "_roomsTabLabel", rooms.transform.Find("Texto").GetComponent<Text>());
            SetObject(so, "_antsTab", ants);
            SetObject(so, "_antsTabImage", antsImage);
            SetText(so, "_antsTabLabel", ants.transform.Find("Texto").GetComponent<Text>());
            SetObject(so, "_tabActive", Load("tabs/tab_active"));
            SetObject(so, "_tabInactive", Load("tabs/tab_inactive"));
            SetObject(so, "_close", BuildSmallIconButton(panel.transform, "Fechar", "icons/close",
                                                         new Vector2(AlertsPanelSize.x - 40 - 56, 60)));

            // Página: filtros (só na aba AMBIENTES), resumo e a lista rolável dos blocos embaixo.
            RectTransform page = BuildColonyPage(panel.transform, "PaginaAvisos");
            float width = AlertsPanelSize.x - 2 * ColonyPageMargin;
            float height = AlertsPanelSize.y - ColonyPageTop - 24;
            BuildAlertsFilters(page, so, width);
            float top = AlertsFilterHeight + AlertsFilterGap;
            Text summary = BuildText(page, "Resumo", "", TextSmall, Ink, TextAnchor.MiddleLeft);
            Place(summary.rectTransform, new Vector2(0, -top), new Vector2(width, 28));
            SetText(so, "_summary", summary);

            top += 40;
            ScrollRect scroll = BuildVersionScroll(page, "Lista", new Vector2(0, -top), new Vector2(width, height - top), 16, out RectTransform content);
            BuildAlertsRegionList(content, so);
            BuildAlertsBlocks(content, so);
            Text body = BuildText(content, "Avisos", "", TextSmall, Ink, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.supportRichText = true;
            body.lineSpacing = 1.5f;
            SetText(so, "_body", body);
            SetObject(so, "_scroll", scroll);

            so.ApplyModifiedPropertiesWithoutUndo();
            panel.gameObject.SetActive(false);
            return screen;
        }

        /// <summary>
        /// Lista das regiões de marcas inalcançáveis (REQ-180), primeiro filho do conteúdo da rolagem: o painel clona o molde
        /// <c>Regiao</c> (escondido) uma vez por região.
        /// </summary>
        static void BuildAlertsRegionList(RectTransform content, SerializedObject so)
        {
            var list = new GameObject("Inalcancaveis", typeof(RectTransform), typeof(VerticalLayoutGroup));
            list.layer = LayerMask.NameToLayer("UI");
            list.transform.SetParent(content, false);
            var layout = list.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 6;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var row = new GameObject("Regiao", typeof(RectTransform), typeof(LayoutElement));
            row.layer = LayerMask.NameToLayer("UI");
            row.transform.SetParent(list.transform, false);
            row.GetComponent<LayoutElement>().preferredHeight = AlertsRegionRowHeight;

            Text label = BuildText(row.transform, "Texto", "", TextSmall, Ink, TextAnchor.MiddleLeft);
            label.supportRichText = true;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            Stretch(label.rectTransform);
            label.rectTransform.offsetMax = new Vector2(-AlertsRegionButtonSize.x - 16, 0);

            Button see = BuildActionButton(row.transform, "VerProblema", AlertsRegionButtonSize, TextSmall, out Text seeLabel);
            RectTransform seeRect = (RectTransform)see.transform;
            seeRect.anchorMin = seeRect.anchorMax = seeRect.pivot = new Vector2(1, 0.5f);
            seeRect.anchoredPosition = Vector2.zero;
            // Rótulo fixo: liga à chave alerts.reach.see pelo texto em português.
            Localization.LocalizationSetup.Bind(seeLabel, "VER PROBLEMA");

            row.SetActive(false);
            list.SetActive(false);
            SetObject(so, "_regionList", list);
            SetObject(so, "_regionRowTemplate", row);
        }

        /// <summary>
        /// Blocos da aba (REQ-206, etapa 6): lista vertical com os moldes escondidos do título do bloco e da linha de aviso
        /// (selo, texto e botão da ação); o <see cref="AlertsPanel"/> clona os dois conforme a lista.
        /// </summary>
        static void BuildAlertsBlocks(RectTransform content, SerializedObject so)
        {
            var list = new GameObject("Blocos", typeof(RectTransform), typeof(VerticalLayoutGroup));
            list.layer = LayerMask.NameToLayer("UI");
            list.transform.SetParent(content, false);
            var layout = list.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 6;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            Text title = BuildText(list.transform, "ModeloTitulo", "", TextSmall, Ink, TextAnchor.LowerLeft);
            title.gameObject.AddComponent<LayoutElement>().minHeight = 36; // respiro acima do título
            title.gameObject.SetActive(false);

            var row = new GameObject("ModeloAviso", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.layer = LayerMask.NameToLayer("UI");
            row.transform.SetParent(list.transform, false);
            var rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            rowLayout.padding = new RectOffset((int)AlertsLineIndent, 0, 2, 2);
            rowLayout.spacing = 16;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;

            Image seal = BuildPlain(row.transform, "Selo", Color.gray);
            var sealLayout = seal.gameObject.AddComponent<LayoutElement>();
            sealLayout.minWidth = sealLayout.preferredWidth = AlertsSealWidth;
            sealLayout.minHeight = sealLayout.preferredHeight = AlertsSealHeight;
            Text sealLabel = BuildText(seal.transform, "Texto", "", TextSmall, Color.white, TextAnchor.MiddleCenter);
            Stretch(sealLabel.rectTransform);
            sealLabel.fontSize = 12;

            Text label = BuildText(row.transform, "Texto", "", TextSmall, Ink, TextAnchor.MiddleLeft);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.supportRichText = true;
            label.lineSpacing = 1.3f;
            var labelLayout = label.gameObject.AddComponent<LayoutElement>();
            labelLayout.flexibleWidth = 1;
            labelLayout.minHeight = AlertsActionSize.y;

            Button action = BuildActionButton(row.transform, "Acao", AlertsActionSize, TextSmall, out _);
            var actionLayout = action.gameObject.AddComponent<LayoutElement>();
            actionLayout.minWidth = actionLayout.preferredWidth = AlertsActionSize.x;
            actionLayout.minHeight = actionLayout.preferredHeight = AlertsActionSize.y;
            row.SetActive(false);

            SetObject(so, "_blockList", list.transform);
            SetText(so, "_groupTitleTemplate", title);
            SetObject(so, "_lineTemplate", row);
        }

        /// <summary>Linha de filtros da aba AMBIENTES: botões com o sprite de aba (ativo = escolhido) e rótulo escrito pelo painel.</summary>
        static void BuildAlertsFilters(RectTransform page, SerializedObject so, float width)
        {
            var row = new GameObject("Filtros", typeof(RectTransform));
            row.layer = LayerMask.NameToLayer("UI");
            row.transform.SetParent(page, false);
            Place((RectTransform)row.transform, Vector2.zero, new Vector2(width, AlertsFilterHeight));

            int count = AlertsFilterWidths.Length;
            var buttons = new Button[count];
            var images = new Image[count];
            var labels = new Text[count];
            float x = 0f;
            for (int i = 0; i < count; i++)
            {
                buttons[i] = BuildAlertsChip(row.transform, "Filtro" + i, x, AlertsFilterWidths[i], "", i == 0, out images[i], out labels[i]);
                x += AlertsFilterWidths[i] + AlertsFilterGap;
            }
            // Rótulo fixo: BuildText o liga à chave alerts.filter.nohints pelo texto em português.
            Button hints = BuildAlertsChip(row.transform, "SemDicas", width - AlertsHintsWidth, AlertsHintsWidth, "SEM DICAS", false,
                                           out Image hintsImage, out _);

            SetObject(so, "_roomFilters", row);
            SetArray(so, "_filterButtons", buttons);
            SetArray(so, "_filterImages", images);
            SetArray(so, "_filterLabels", labels);
            SetObject(so, "_hintsToggle", hints);
            SetObject(so, "_hintsToggleImage", hintsImage);
        }

        static Button BuildAlertsChip(Transform row, string name, float x, float chipWidth, string text, bool active, out Image image,
                                      out Text label)
        {
            image = BuildSprite(row, name, active ? "tabs/tab_active" : "tabs/tab_inactive", new Vector2(0, 1), new Vector2(0, 1),
                                new Vector2(x, 0), new Vector2(chipWidth, AlertsFilterHeight));
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            label = BuildText(image.transform, "Texto", text, TextSmall, Ink, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            return button;
        }
    }
}
