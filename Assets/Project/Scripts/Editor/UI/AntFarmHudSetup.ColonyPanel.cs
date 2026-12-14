using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.EditorTools.Localization;
using Fabula.Incrementant.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.EditorTools.UI
{
    /// <summary>Painel da colônia (botão à esquerda do sino): abas Estatísticas, Trabalho, Depósitos, Atributos, Escola, Destinos e Produção. Ver <see cref="ColonyPanel"/>.</summary>
    public static partial class AntFarmHudSetup
    {
        // 1652 de largura: sete abas de 204 px (passo 212) e o X à direita (REQ-150 pôs a aba Produção).
        static readonly Vector2 ColonyPanelSize = new Vector2(1652, 760);
        // Tinta apagada (rótulos e explicações) e mais apagada (divisores) dos cartões da Produção e dos Destinos (REQ-206, etapa 6).
        static readonly Color InkSoft = new Color32(0x8c, 0x7a, 0x64, 0xff), InkFaintSetup = new Color32(0xb9, 0xaa, 0x92, 0xff);
        // Área das páginas dentro do painel: abaixo das abas, com margem.
        const float ColonyPageTop = 124f, ColonyPageMargin = 40f;
        const float ColonyRowTop = ColonyPanel.SectionRowTop, ColonyRowStep = ColonyPanel.SectionRowStep, ColonyRowHeight = 52f;
        // Linhas visíveis da aba Trabalho; as demais seções ficam na rolagem (pedido do desenvolvedor em 2026-12-10).
        const int ColonyJobsVisibleRows = 8;
        // Aba Depósitos: com 10 depósitos o TUDO ATIVO saía da página; 9 linhas e rolagem deixam o botão dentro (REQ-206).
        const int ColonyDepotsVisibleRows = 9;

        /// <summary>
        /// Altura da lista de seções na página. Com rolagem, a última linha visível fica cortada pela metade, para o jogador
        /// ver que a lista continua (pedido do desenvolvedor em 2026-12-14).
        /// </summary>
        static float ColonyListHeight(int sections, int visibleRows) =>
            visibleRows > 0 && sections > visibleRows ? (visibleRows - 0.5f) * ColonyRowStep : sections * ColonyRowStep;
        // Setas de prioridade à esquerda da linha (REQ-193); o resto da linha começa depois delas.
        const float ColonyUpX = 0f, ColonyDownX = 60f, ColonyRowX = 128f;
        // Controles do limite na linha: "-", slider, "+" e o texto do limite (página com 1572 px de largura).
        const float ColonyMinusX = ColonyRowX + 680f, ColonySliderX = ColonyRowX + 748f, ColonySliderWidth = 304f, ColonyPlusX = ColonyRowX + 1064f;
        const float ColonyLimitX = ColonyRowX + 1132f, ColonyLimitWidth = 228f;
        const float ColonyTabWidth = 204f, ColonyTabStep = 212f;

        static float ColonyTabX(int tab) => ColonyPageMargin + tab * ColonyTabStep;

        static ColonyPanel BuildColonyPanel(Transform root, AntFarmGame game)
        {
            Image panel = BuildPanelWithHeader(root, "PainelColonia", new Vector2(0.5f, 0.5f), Vector2.zero, ColonyPanelSize,
                                               LocalizationCatalog.Pt("colony.title"));
            var screen = panel.gameObject.AddComponent<ColonyPanel>();
            var so = new SerializedObject(screen);
            SetObject(so, "_game", game);

            // --- abas e fechar
            // Sete abas de 204 px (cabe ESTATÍSTICAS, 12 letras de 16 px) entre a margem e o X.
            Button statsTab = BuildTab(panel.transform, "AbaEstatisticas", ColonyTabX(0), LocalizationCatalog.Pt("colony.tab.stats"), true, out Image statsImage);
            Button settingsTab = BuildTab(panel.transform, "AbaConfiguracoes", ColonyTabX(1), LocalizationCatalog.Pt("colony.tab.work"), false, out Image settingsImage);
            Button depotsTab = BuildTab(panel.transform, "AbaDepositos", ColonyTabX(2), LocalizationCatalog.Pt("colony.tab.depots"), false, out Image depotsImage);
            Button attributesTab = BuildTab(panel.transform, "AbaAtributos", ColonyTabX(3), LocalizationCatalog.Pt("colony.tab.attributes"), false, out Image attributesImage);
            Button schoolTab = BuildTab(panel.transform, "AbaEscola", ColonyTabX(4), LocalizationCatalog.Pt("colony.tab.school"), false, out Image schoolImage);
            Button routesTab = BuildTab(panel.transform, "AbaDestinos", ColonyTabX(5), LocalizationCatalog.Pt("colony.tab.routes"), false, out Image routesImage);
            Button productionTab = BuildTab(panel.transform, "AbaProducao", ColonyTabX(6), LocalizationCatalog.Pt("colony.tab.production"), false, out Image productionImage);
            SetObject(so, "_productionTab", productionTab);
            SetObject(so, "_productionTabImage", productionImage);
            SetObject(so, "_routesTab", routesTab);
            SetObject(so, "_routesTabImage", routesImage);
            SetObject(so, "_schoolTab", schoolTab);
            SetObject(so, "_schoolTabImage", schoolImage);
            SetObject(so, "_statsTab", statsTab);
            SetObject(so, "_statsTabImage", statsImage);
            SetObject(so, "_settingsTab", settingsTab);
            SetObject(so, "_settingsTabImage", settingsImage);
            SetObject(so, "_depotsTab", depotsTab);
            SetObject(so, "_depotsTabImage", depotsImage);
            SetObject(so, "_attributesTab", attributesTab);
            SetObject(so, "_attributesTabImage", attributesImage);
            SetObject(so, "_tabActive", Load("tabs/tab_active"));
            SetObject(so, "_tabInactive", Load("tabs/tab_inactive"));
            SetObject(so, "_close", BuildSmallIconButton(panel.transform, "Fechar", "icons/close",
                                                         new Vector2(ColonyPanelSize.x - 40 - 56, 60)));

            // --- página Estatísticas: três colunas de texto (27 letras de 16 px cada)
            RectTransform stats = BuildColonyPage(panel.transform, "PaginaEstatisticas");
            string[] columns = { "_antsColumn", "_workColumn", "_placesColumn" };
            for (int i = 0; i < columns.Length; i++)
            {
                Text column = BuildText(stats, "Coluna" + i, "", TextSmall, Ink, TextAnchor.UpperLeft);
                column.lineSpacing = 1.5f;
                Place(column.rectTransform, new Vector2(i * 456, 0), new Vector2(432, 600));
                SetText(so, columns[i], column);
            }
            SetObject(so, "_statsPage", stats.gameObject);

            // --- página Atributos: três colunas de texto, como Estatísticas
            RectTransform attributes = BuildColonyPage(panel.transform, "PaginaAtributos");
            var attributeColumns = new Text[ColonyPanel.AttributeColumnCount];
            for (int i = 0; i < attributeColumns.Length; i++)
            {
                attributeColumns[i] = BuildText(attributes, "Coluna" + i, "", TextSmall, Ink, TextAnchor.UpperLeft);
                attributeColumns[i].lineSpacing = 1.5f;
                Place(attributeColumns[i].rectTransform, new Vector2(i * 456, 0), new Vector2(432, 600));
            }
            SetArray(so, "_attributeColumns", attributeColumns);
            SetObject(so, "_attributesPage", attributes.gameObject);
            attributes.gameObject.SetActive(false);

            // --- páginas Trabalho e Depósitos: uma linha por seção do grupo (índice = valor da seção nos arrays)
            RectTransform settings = BuildColonyPage(panel.transform, "PaginaConfiguracoes");
            RectTransform depots = BuildColonyPage(panel.transform, "PaginaDepositos");
            int n = WorkPolicy.Count;
            var rows = new ColonyRows(n);
            BuildColonySectionRows(settings, "colony.col.section", WorkPolicy.Jobs, rows, ColonyJobsVisibleRows);
            BuildColonySectionRows(depots, "colony.col.depot", WorkPolicy.Depots, rows, ColonyDepotsVisibleRows);
            Button[] toggles = rows.Toggles;
            Image[] toggleImages = rows.ToggleImages;
            Text[] labels = rows.Labels, now = rows.Now, limits = rows.Limits;
            Button[] minus = rows.Minus, plus = rows.Plus;
            Slider[] sliders = rows.Sliders;
            SetArray(so, "_toggles", toggles);
            SetArray(so, "_toggleImages", toggleImages);
            SetArray(so, "_sectionLabels", labels);
            SetArray(so, "_sectionNow", now);
            SetArray(so, "_minus", minus);
            SetArray(so, "_plus", plus);
            SetArray(so, "_limitSliders", sliders);
            SetArray(so, "_limits", limits);
            SetArray(so, "_sectionRows", rows.Lines);
            SetArray(so, "_moveUp", rows.Up);
            SetArray(so, "_moveDown", rows.Down);
            SetObject(so, "_toggleOn", Load("controls/toggle_on"));
            SetObject(so, "_toggleOff", Load("controls/toggle_off"));

            // TUDO ATIVO no mesmo lugar de antes; a ocupação da rainha que ficava ao lado foi para o submenu Rainha (REQ-206).
            float resetTop = ColonyRowTop + ColonyListHeight(WorkPolicy.Jobs.Length, ColonyJobsVisibleRows) + 16 + 32;
            SetObject(so, "_reset", BuildButton(settings, "TudoAtivo", new Vector2(0, 1), new Vector2(1210, -resetTop),
                                                new Vector2(300, 42), "icons/play", LocalizationCatalog.Pt("colony.reset"), true, out _));
            SetObject(so, "_buttonIdle", Load("buttons/button_normal"));
            SetObject(so, "_buttonActive", Load("buttons/button_focus"));
            SetObject(so, "_settingsPage", settings.gameObject);
            settings.gameObject.SetActive(false);

            float depotsResetTop = ColonyRowTop + ColonyListHeight(WorkPolicy.Depots.Length, ColonyDepotsVisibleRows) + 8 + 21;
            SetObject(so, "_depotsReset", BuildButton(depots, "TudoAtivo", new Vector2(0, 1), new Vector2(1210, -depotsResetTop),
                                                      new Vector2(300, 42), "icons/play", LocalizationCatalog.Pt("colony.reset"), true, out _));
            SetObject(so, "_depotsPage", depots.gameObject);
            depots.gameObject.SetActive(false);

            RectTransform school = BuildColonyPage(panel.transform, "PaginaEscola");
            BuildSchoolPage(school, so);
            SetObject(so, "_schoolPage", school.gameObject);
            school.gameObject.SetActive(false);

            RectTransform routes = BuildColonyPage(panel.transform, "PaginaDestinos");
            BuildRoutesPage(routes, so);
            SetObject(so, "_routesPage", routes.gameObject);
            routes.gameObject.SetActive(false);

            RectTransform production = BuildColonyPage(panel.transform, "PaginaProducao");
            BuildProductionPage(production, so);
            SetObject(so, "_productionPage", production.gameObject);
            production.gameObject.SetActive(false);

            so.ApplyModifiedPropertiesWithoutUndo();
            panel.gameObject.SetActive(false);
            return screen;
        }

        /// <summary>
        /// Aba Escola (REQ-112): linha de estado; o novo pedido (origem e destino abrem uma lista suspensa, "-"/"+" da quantidade e
        /// ADICIONAR); cabeçalhos; <see cref="ColonyPanel.SchoolOrderRows"/> linhas da fila, cada uma num objeto próprio que o
        /// <see cref="ColonyPanel"/> esconde quando não há pedido nela; e, por último (desenhada por cima), a lista das classes.
        /// Os ícones dos seletores vêm da própria lista das classes.
        /// </summary>
        static void BuildSchoolPage(RectTransform page, SerializedObject so)
        {
            Text state = BuildText(page, "Estado", "", TextSmall, Ink, TextAnchor.MiddleLeft);
            Place(state.rectTransform, Vector2.zero, new Vector2(ColonyPanelSize.x - 2 * ColonyPageMargin, 28));
            SetText(so, "_schoolState", state);

            const float orderTop = 52f, roleWidth = ColonyPanel.SchoolRoleWidth;
            Button from = BuildButton(page, "Origem", new Vector2(0, 1), new Vector2(roleWidth / 2, -orderTop), new Vector2(roleWidth, 52),
                                      "icons/ant", "", true, out Image fromImage);
            Text arrow = BuildText(page, "Seta", ">", TextMedium, Ink, TextAnchor.MiddleCenter);
            Place(arrow.rectTransform, new Vector2(roleWidth, -orderTop), new Vector2(ColonyPanel.SchoolToX - roleWidth, 52));
            Button to = BuildButton(page, "Destino", new Vector2(0, 1), new Vector2(ColonyPanel.SchoolToX + roleWidth / 2, -orderTop),
                                    new Vector2(roleWidth, 52), "icons/ant", "", true, out Image toImage);
            DropdownArrow(fromImage);
            DropdownArrow(toImage);
            SetObject(so, "_schoolFrom", from);
            SetText(so, "_schoolFromLabel", from.transform.Find("Texto").GetComponent<Text>());
            SetObject(so, "_schoolFromIcon", from.transform.Find("Icone").GetComponent<Image>());
            SetObject(so, "_schoolTo", to);
            SetText(so, "_schoolToLabel", to.transform.Find("Texto").GetComponent<Text>());
            SetObject(so, "_schoolToIcon", to.transform.Find("Icone").GetComponent<Image>());
            SetObject(so, "_schoolCountMinus", BuildSmallIconButton(page, "MenosQuantas", "icons/minus", new Vector2(880, orderTop)));
            SetText(so, "_schoolCount", ColonyRowText(page, "Quantas", 944, orderTop, 112, TextAnchor.MiddleCenter));
            SetObject(so, "_schoolCountPlus", BuildSmallIconButton(page, "MaisQuantas", "icons/plus", new Vector2(1064, orderTop)));
            SetObject(so, "_schoolAdd", BuildButton(page, "Adicionar", new Vector2(0, 1), new Vector2(1250, -orderTop), new Vector2(220, 52),
                                                    "icons/plus", LocalizationCatalog.Pt("colony.school.add"), true, out _));

            const float headerTop = 136f, rowTop = 176f;
            ColonyHeader(page, "colony.school.col.order", 0, 440, TextAnchor.MiddleLeft, headerTop);
            ColonyHeader(page, "colony.school.col.left", 460, 232, TextAnchor.MiddleCenter, headerTop);
            ColonyHeader(page, "colony.school.col.class", 712, 540, TextAnchor.MiddleLeft, headerTop);
            int n = ColonyPanel.SchoolOrderRows;
            var rows = new GameObject[n];
            var labels = new Text[n];
            var minus = new Button[n];
            var counts = new Text[n];
            var plus = new Button[n];
            var progress = new Text[n];
            var bars = new Image[n];
            var cancel = new Button[n];
            for (int i = 0; i < n; i++)
            {
                var row = new GameObject("Pedido" + i, typeof(RectTransform));
                row.layer = LayerMask.NameToLayer("UI");
                row.transform.SetParent(page, false);
                var rect = (RectTransform)row.transform;
                Place(rect, new Vector2(0, -(rowTop + i * ColonyRowStep)), new Vector2(ColonyPanelSize.x - 2 * ColonyPageMargin, 52));
                labels[i] = ColonyRowText(rect, "Par", 0, 0, 440, TextAnchor.MiddleLeft);
                minus[i] = BuildSmallIconButton(rect, "Menos", "icons/minus", new Vector2(460, 0));
                counts[i] = ColonyRowText(rect, "Faltam", 524, 0, 104, TextAnchor.MiddleCenter);
                plus[i] = BuildSmallIconButton(rect, "Mais", "icons/plus", new Vector2(636, 0));
                progress[i] = ColonyRowText(rect, "Aula", 712, 0, 540, TextAnchor.MiddleLeft);
                // Barra da aula sob o texto: trilho escuro e preenchimento esticado pela âncora (como a área livre dos pincéis).
                Image track = BuildPlain(rect, "BarraAula", new Color(0f, 0f, 0f, 0.35f));
                track.raycastTarget = false;
                Place(track.rectTransform, new Vector2(712, -44), new Vector2(520, 6));
                bars[i] = BuildPlain(track.transform, "Preenchimento", Green);
                bars[i].raycastTarget = false;
                bars[i].rectTransform.anchorMin = Vector2.zero;
                bars[i].rectTransform.anchorMax = new Vector2(0f, 1f);
                bars[i].rectTransform.offsetMin = Vector2.zero;
                bars[i].rectTransform.offsetMax = Vector2.zero;
                track.gameObject.SetActive(false);
                cancel[i] = BuildSmallIconButton(rect, "Cancelar", "icons/close", new Vector2(1280, 0));
                rows[i] = row;
                row.SetActive(false);
            }
            SetArray(so, "_schoolRows", rows);
            SetArray(so, "_schoolRowLabels", labels);
            SetArray(so, "_schoolRowMinus", minus);
            SetArray(so, "_schoolRowCounts", counts);
            SetArray(so, "_schoolRowPlus", plus);
            SetArray(so, "_schoolRowProgress", progress);
            SetArray(so, "_schoolRowBars", bars);
            SetArray(so, "_schoolRowCancel", cancel);

            BuildSchoolRoleList(page, so, orderTop + 26 + 4);
        }

        /// <summary>
        /// Aba Destinos (REQ-116; grade de cartões desde o REQ-206, etapa 6): a explicação curta no topo e um cartão por recurso
        /// de <see cref="ResourceRouting.Resources"/> numa grade 3×2, com o ícone, o nome e <see cref="ResourceRouting.MaxTargets"/>
        /// linhas (fundo verde de quem recebe agora, posição, interruptor, nome com a etiqueta SEM SALA ou CHEIO, subir e
        /// descer), cada uma num objeto próprio que o <see cref="ColonyPanel"/> esconde quando a lista do recurso é mais curta.
        /// No rodapé, ORDEM PADRÃO e, com um depósito cheio, o nome dele e PINTAR.
        /// </summary>
        static void BuildRoutesPage(RectTransform page, SerializedObject so)
        {
            float width = ColonyPanelSize.x - 2 * ColonyPageMargin;
            Text intro = BuildText(page, "Explicacao", LocalizationCatalog.Pt("colony.route.intro"), TextSmall, InkSoft, TextAnchor.UpperLeft);
            Place(intro.rectTransform, Vector2.zero, new Vector2(width, 28));

            int resources = ResourceRouting.Resources.Length, per = ResourceRouting.MaxTargets, n = ColonyPanel.RouteRows;
            var headers = new Text[resources];
            var rows = new GameObject[n];
            var ranks = new Text[n];
            var toggles = new Button[n];
            var toggleImages = new Image[n];
            var labels = new Text[n];
            var up = new Button[n];
            var down = new Button[n];
            var current = new Image[n];
            const int columns = 3;
            const float gridTop = 40f, gap = 24f, rowGap = 16f, headerHeight = 44f, rowHeight = 44f, rowStep = 48f, pad = 10f;
            float cardWidth = (width - (columns - 1) * gap) / columns;
            float cardHeight = headerHeight + per * rowStep + pad;
            for (int r = 0; r < resources; r++)
            {
                RouteResource resource = ResourceRouting.Resources[r];
                float left = r % columns * (cardWidth + gap), top = gridTop + r / columns * (cardHeight + rowGap);
                Image card = BuildPlain(page, "Cartao" + r, new Color(0.23f, 0.13f, 0.07f, 0.06f));
                Place(card.rectTransform, new Vector2(left, -top), new Vector2(cardWidth, cardHeight));
                Image icon = BuildSprite(card.transform, "Icone", RouteResourceIcon(resource), new Vector2(0, 1), new Vector2(0, 1),
                                         new Vector2(pad, -8), new Vector2(28, 28));
                icon.type = Image.Type.Simple;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                headers[r] = BuildText(card.transform, "Recurso" + r, "", TextSmall, Ink, TextAnchor.MiddleLeft);
                Place(headers[r].rectTransform, new Vector2(pad + 38, -8), new Vector2(cardWidth - pad - 48, 28));
                for (int k = 0; k < per; k++)
                {
                    int i = r * per + k;
                    var row = new GameObject("Destino" + i, typeof(RectTransform));
                    row.layer = LayerMask.NameToLayer("UI");
                    row.transform.SetParent(card.transform, false);
                    var rect = (RectTransform)row.transform;
                    float rowWidth = cardWidth - 2 * pad;
                    Place(rect, new Vector2(pad, -(headerHeight + k * rowStep)), new Vector2(rowWidth, rowHeight));
                    current[i] = BuildPlain(rect, "Recebendo", new Color32(0x6a, 0xa2, 0x32, 0x48));
                    Stretch(current[i].rectTransform);
                    current[i].enabled = false;
                    ranks[i] = BuildText(rect, "Posicao", "", TextSmall, Ink, TextAnchor.MiddleLeft);
                    Place(ranks[i].rectTransform, new Vector2(8, 0), new Vector2(24, rowHeight));
                    Image toggle = BuildScaledSprite(rect, "Interruptor", "controls/toggle_on", 2f);
                    toggle.type = Image.Type.Simple;
                    toggle.raycastTarget = true;
                    Place(toggle.rectTransform, new Vector2(32, -5), new Vector2(64, 34));
                    toggles[i] = toggle.gameObject.AddComponent<Button>();
                    toggles[i].targetGraphic = toggle;
                    toggles[i].transition = Selectable.Transition.None;
                    toggleImages[i] = toggle;
                    const float nameX = 106f, arrow = 44f;
                    labels[i] = BuildText(rect, "Nome", "", TextSmall, Ink, TextAnchor.MiddleLeft);
                    Place(labels[i].rectTransform, new Vector2(nameX, 0), new Vector2(rowWidth - nameX - 2 * (arrow + 4) - 4, rowHeight));
                    labels[i].supportRichText = true;
                    // Nome curto em caixa normal; a etiqueta SEM SALA ou CHEIO vai numa segunda linha menor, sem quebrar o nome.
                    labels[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                    labels[i].verticalOverflow = VerticalWrapMode.Truncate;
                    labels[i].lineSpacing = 1.1f;
                    labels[i].resizeTextForBestFit = true;
                    labels[i].resizeTextMinSize = 12;
                    labels[i].resizeTextMaxSize = TextSmall;
                    up[i] = BuildSmallIconButton(rect, "Subir", "icons/arrow_up", new Vector2(rowWidth - 2 * arrow - 4, 2));
                    down[i] = BuildSmallIconButton(rect, "Descer", "icons/arrow_down", new Vector2(rowWidth - arrow, 2));
                    ((RectTransform)up[i].transform).sizeDelta = ((RectTransform)down[i].transform).sizeDelta = new Vector2(arrow, 40);
                    up[i].transform.Find("Icone").GetComponent<RectTransform>().sizeDelta = new Vector2(18, 22);
                    down[i].transform.Find("Icone").GetComponent<RectTransform>().sizeDelta = new Vector2(18, 22);
                    rows[i] = row;
                }
            }
            SetArray(so, "_routeHeaders", headers);
            SetArray(so, "_routeRows", rows);
            SetArray(so, "_routeRanks", ranks);
            SetArray(so, "_routeToggles", toggles);
            SetArray(so, "_routeToggleImages", toggleImages);
            SetArray(so, "_routeLabels", labels);
            SetArray(so, "_routeUp", up);
            SetArray(so, "_routeDown", down);
            SetArray(so, "_routeCurrent", current);

            // Rodapé, embaixo da grade: ORDEM PADRÃO à esquerda (a posição é o centro do botão de 300), o depósito cheio à direita.
            int gridRows = (resources + columns - 1) / columns;
            float footerTop = gridTop + gridRows * (cardHeight + rowGap) + 8;
            SetObject(so, "_routesReset", BuildButton(page, "OrdemPadrao", new Vector2(0, 1), new Vector2(150, -footerTop),
                                                      new Vector2(300, 42), "icons/play", LocalizationCatalog.Pt("colony.route.reset"), true, out _));
            Text full = BuildText(page, "DepositoCheio", "", TextSmall, InkSoft, TextAnchor.MiddleRight);
            Place(full.rectTransform, new Vector2(width - AlertsActionSize.x - 16 - 700, -footerTop), new Vector2(700, 42));
            SetText(so, "_routesFullText", full);
            Button paint = BuildActionButton(page, "Pintar", AlertsActionSize, TextSmall, out Text paintLabel);
            RectTransform paintRect = (RectTransform)paint.transform;
            paintRect.anchorMin = paintRect.anchorMax = paintRect.pivot = new Vector2(1, 1);
            paintRect.anchoredPosition = new Vector2(0, -footerTop - 1);
            Localization.LocalizationSetup.Bind(paintLabel, LocalizationCatalog.Pt("alerts.act.paint"));
            paintLabel.text = LocalizationCatalog.Pt("alerts.act.paint");
            SetObject(so, "_routesPaint", paint);
        }

        static string RouteResourceIcon(RouteResource resource)
        {
            switch (resource)
            {
                case RouteResource.Soil: return SkillIcons + "room_TF";
                case RouteResource.Sand: return SkillIcons + "room_DS";
                case RouteResource.Water: return SkillIcons + "room_FA";
                case RouteResource.RichNutrient: return SkillIcons + "room_FN";
                case RouteResource.Mushroom: return "icons/mushroom";
                default: return "icons/nutrient";
            }
        }

        /// <summary>
        /// Aba Produção (REQ-150; cartões desde o REQ-206, etapa 6): a explicação curta no topo e dois cartões, FUNDIÇÃO e FORJA.
        /// Em cada um, as escolhas (a conversão no mesmo bloco, depois de "ou converter", porque é a mesma escolha), o que a
        /// escolha faz, um selo do estado e os avisos do ambiente com o botão da ação. Os botões seguem a ordem de linha de
        /// <see cref="ColonyPanel.ProductionLineStart"/> (fundição: barra, conversão; forja: tipo, metal, conversão).
        /// </summary>
        static void BuildProductionPage(RectTransform page, SerializedObject so)
        {
            float width = ColonyPanelSize.x - 2 * ColonyPageMargin;
            float height = ColonyPanelSize.y - ColonyPageTop - 24;
            Text intro = BuildText(page, "Explicacao", LocalizationCatalog.Pt("colony.prod.intro"), TextSmall, InkSoft, TextAnchor.UpperLeft);
            Place(intro.rectTransform, Vector2.zero, new Vector2(width, 28));

            const float cardsTop = 40f, cardGap = 24f, pad = 16f, optionHeight = 42f, optionGap = 8f;
            float cardWidth = (width - cardGap) / 2, inner = cardWidth - 2 * pad;
            float optionWidth = (inner - 3 * optionGap) / 4;
            int n = ColonyPanel.ProductionOptions;
            var options = new Button[n];
            var images = new Image[n];
            var stateImages = new Image[2];
            var stateLabels = new Text[2];
            var choices = new Text[2];
            var statuses = new Text[2];
            var actions = new Button[2];
            var actionLabels = new Text[2];
            for (int c = 0; c < 2; c++)
            {
                bool forge = c == 1;
                Image card = BuildPlain(page, forge ? "CartaoForja" : "CartaoFundicao", new Color(0.23f, 0.13f, 0.07f, 0.06f));
                Place(card.rectTransform, new Vector2(c * (cardWidth + cardGap), -cardsTop), new Vector2(cardWidth, height - cardsTop));
                Transform t = card.transform;

                Image icon = BuildSprite(t, "Icone", forge ? "icons/equip_forge" : "icons/equip_smelter", new Vector2(0, 1), new Vector2(0, 1),
                                         new Vector2(pad, -pad), new Vector2(40, 40));
                icon.type = Image.Type.Simple;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                Text title = BuildText(t, "Titulo", LocalizationCatalog.Pt(forge ? "colony.prod.card.forge" : "colony.prod.card.smelter"),
                                       TextMedium, Ink, TextAnchor.MiddleLeft);
                Place(title.rectTransform, new Vector2(pad + 52, -pad), new Vector2(360, 40));
                stateImages[c] = BuildPlain(t, "Estado", Color.gray);
                Place(stateImages[c].rectTransform, new Vector2(cardWidth - pad - 200, -pad - 4), new Vector2(200, 32));
                stateLabels[c] = BuildText(stateImages[c].transform, "Texto", "", TextSmall, Color.white, TextAnchor.MiddleCenter);
                Stretch(stateLabels[c].rectTransform);

                float y = pad + 56;
                // Linhas do cartão: rótulo + botões; a conversão vem depois do divisor "ou converter".
                int[] lines = forge ? new[] { 2, 4, 3 } : new[] { 0, 1 };
                foreach (int line in lines)
                {
                    bool convert = line == 1 || line == 4;
                    if (convert)
                    {
                        ProductionDivider(t, pad, y, inner);
                        y += 30;
                    }
                    else
                    {
                        string key = line == 0 ? "colony.prod.bar" : line == 2 ? "colony.prod.make" : "colony.prod.metal";
                        Text label = BuildText(t, "Rotulo" + line, LocalizationCatalog.Pt(key), TextSmall, InkSoft, TextAnchor.MiddleLeft);
                        Place(label.rectTransform, new Vector2(pad, -y), new Vector2(inner, 28));
                        y += 32;
                    }
                    int count = ColonyPanel.ProductionLineCount(line);
                    float w = convert ? 2 * optionWidth + optionGap : optionWidth;
                    for (int column = 0; column < count; column++)
                    {
                        int i = ColonyPanel.ProductionLineStart(line) + column;
                        float centerX = pad + column * (w + optionGap) + w / 2;
                        options[i] = BuildButton(t, "Opcao" + i, new Vector2(0, 1), new Vector2(centerX, -y), new Vector2(w, optionHeight),
                                                 "icons/play", LocalizationCatalog.Pt(ColonyPanel.ProductionOptionKey(line, column)), true,
                                                 out images[i]);
                        // Sem ícone: o rótulo ocupa o botão inteiro, centrado.
                        Object.DestroyImmediate(options[i].transform.Find("Icone").gameObject);
                        Text optionLabel = options[i].transform.Find("Texto").GetComponent<Text>();
                        optionLabel.alignment = TextAnchor.MiddleCenter;
                        optionLabel.rectTransform.offsetMin = new Vector2(8, 0);
                        optionLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
                        optionLabel.verticalOverflow = VerticalWrapMode.Truncate;
                        optionLabel.resizeTextForBestFit = true;
                        optionLabel.resizeTextMinSize = 12;
                        optionLabel.resizeTextMaxSize = TextSmall;
                    }
                    y += optionHeight + 8;
                }

                // O que a escolha de agora faz (dica da opção escolhida).
                choices[c] = BuildText(t, "Escolha", "", TextSmall, InkSoft, TextAnchor.UpperLeft);
                choices[c].horizontalOverflow = HorizontalWrapMode.Wrap;
                choices[c].verticalOverflow = VerticalWrapMode.Truncate;
                choices[c].lineSpacing = 1.3f;
                choices[c].fontSize = 14;
                Place(choices[c].rectTransform, new Vector2(pad, -(y + 4)), new Vector2(inner, 50));

                // Avisos do ambiente embaixo de um traço, com o botão da ação à direita.
                const float statusTop = 388f;
                Image rule = BuildPlain(t, "Traco", new Color(0.23f, 0.13f, 0.07f, 0.22f));
                Place(rule.rectTransform, new Vector2(pad, -(statusTop - 12)), new Vector2(inner, 2));
                statuses[c] = BuildText(t, "Avisos", "", TextSmall, Ink, TextAnchor.UpperLeft);
                statuses[c].horizontalOverflow = HorizontalWrapMode.Wrap;
                statuses[c].verticalOverflow = VerticalWrapMode.Truncate;
                statuses[c].supportRichText = true;
                statuses[c].lineSpacing = 1.3f;
                statuses[c].fontSize = 14;
                Place(statuses[c].rectTransform, new Vector2(pad, -statusTop), new Vector2(inner, height - cardsTop - statusTop - pad - AlertsActionSize.y - 8));
                actions[c] = BuildActionButton(t, "Acao", AlertsActionSize, TextSmall, out actionLabels[c]);
                RectTransform actionRect = (RectTransform)actions[c].transform;
                // Embaixo à direita do cartão, para o texto dos avisos usar a largura toda.
                actionRect.anchorMin = actionRect.anchorMax = actionRect.pivot = new Vector2(1, 0);
                actionRect.anchoredPosition = new Vector2(-pad, pad);
            }
            SetArray(so, "_productionOptions", options);
            SetArray(so, "_productionOptionImages", images);
            SetArray(so, "_productionStateImages", stateImages);
            SetArray(so, "_productionStateLabels", stateLabels);
            SetArray(so, "_productionChoiceTexts", choices);
            SetArray(so, "_productionStatusTexts", statuses);
            SetArray(so, "_productionActions", actions);
            SetArray(so, "_productionActionLabels", actionLabels);

            // Marca vermelha no canto da aba quando a fundição ou a forja está parada.
            Transform tab = page.parent.Find("AbaProducao");
            Image dot = BuildPlain(tab, "Alerta", new Color32(0xa8, 0x3a, 0x2a, 0xff));
            RectTransform dotRect = dot.rectTransform;
            dotRect.anchorMin = dotRect.anchorMax = dotRect.pivot = new Vector2(1, 1);
            dotRect.anchoredPosition = new Vector2(-6, -6);
            dotRect.sizeDelta = new Vector2(12, 12);
            dot.gameObject.SetActive(false);
            SetObject(so, "_productionTabAlert", dot.gameObject);
        }

        /// <summary>Traço, "ou converter" e traço: a conversão é a mesma escolha da linha de cima.</summary>
        static void ProductionDivider(Transform card, float x, float y, float width)
        {
            const float labelWidth = 200f;
            float side = (width - labelWidth) / 2 - 8;
            var faint = new Color(0.23f, 0.13f, 0.07f, 0.22f);
            Image left = BuildPlain(card, "TracoOu", faint);
            Place(left.rectTransform, new Vector2(x, -(y + 13)), new Vector2(side, 2));
            Image right = BuildPlain(card, "TracoOu", faint);
            Place(right.rectTransform, new Vector2(x + width - side, -(y + 13)), new Vector2(side, 2));
            Text or = BuildText(card, "Ou", LocalizationCatalog.Pt("colony.prod.or"), TextSmall, InkFaintSetup, TextAnchor.MiddleCenter);
            or.fontSize = 12;
            Place(or.rectTransform, new Vector2(x + side + 8, -y), new Vector2(labelWidth, 28));
        }

        /// <summary>Seta para baixo à direita de um seletor que abre lista.</summary>
        static void DropdownArrow(Image button)
        {
            Image arrow = BuildSprite(button.transform, "SetaLista", "icons/arrow_down", new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                                      new Vector2(-14, 0), new Vector2(20, 20));
            arrow.type = Image.Type.Simple;
            arrow.preserveAspect = true;
            arrow.raycastTarget = false;
            arrow.rectTransform.pivot = new Vector2(1, 0.5f);
        }

        /// <summary>
        /// Lista suspensa da Escola: abre para baixo sob a origem ou o destino (o <see cref="ColonyPanel"/> move o x, esconde as
        /// classes não oferecidas e reempilha), uma opção por <see cref="AntRoles.All"/> com a arte da classe. Atrás dela, um
        /// fundo transparente do tamanho da página fecha-a ao clicar fora. Mesmas medidas da lista da rainha.
        /// </summary>
        static void BuildSchoolRoleList(RectTransform page, SerializedObject so, float top)
        {
            Image blocker = BuildPlain(page, "FecharListaEscola", Color.clear);
            Stretch(blocker.rectTransform);
            blocker.rectTransform.offsetMin = new Vector2(-ColonyPageMargin, -24);
            blocker.rectTransform.offsetMax = new Vector2(ColonyPageMargin, ColonyPageTop);
            blocker.raycastTarget = true;
            var blockerButton = blocker.gameObject.AddComponent<Button>();
            blockerButton.targetGraphic = blocker;
            blockerButton.transition = Selectable.Transition.None;
            blocker.gameObject.SetActive(false);
            SetObject(so, "_schoolRoleBlocker", blockerButton);

            const float width = ColonyPanel.SchoolRoleWidth;
            AntRole[] roles = AntRoles.All;
            int n = roles.Length;
            Image list = BuildSprite(page, "ListaEscola", "panels/hud_card", new Vector2(0, 1), new Vector2(0, 1),
                                     new Vector2(-ColonyPanel.QueenListPadding, -top),
                                     new Vector2(width + 2 * ColonyPanel.QueenListPadding, ColonyPanel.QueenListHeight(n)));
            list.rectTransform.pivot = new Vector2(0, 1);
            var options = new Button[n];
            var images = new Image[n];
            var labels = new Text[n];
            for (int i = 0; i < n; i++)
            {
                AntRole role = roles[i];
                options[i] = BuildButton(list.transform, "Opcao" + i, new Vector2(0, 1),
                                         new Vector2(ColonyPanel.QueenListPadding + width / 2, -(ColonyPanel.QueenListPadding + i * ColonyPanel.QueenOptionStep)),
                                         new Vector2(width, ColonyPanel.QueenOptionHeight), "icons/ant",
                                         "", true, out images[i]); // texto vazio: sem localizador, o ColonyPanel escreve o rótulo
                labels[i] = options[i].transform.Find("Texto").GetComponent<Text>();
                Image icon = options[i].transform.Find("Icone").GetComponent<Image>();
                Sprite roleArt = Setup.AntFarmSceneSetup.RoleIcon(role);
                icon.sprite = roleArt != null ? roleArt : Load("icons/ant");
                icon.color = roleArt != null ? Color.white : AntSwarmView.RoleColor(role);
            }
            list.gameObject.SetActive(false);
            SetObject(so, "_schoolRoleList", list.rectTransform);
            SetArray(so, "_schoolRoleOptions", options);
            SetArray(so, "_schoolRoleImages", images);
            SetArray(so, "_schoolRoleLabels", labels);
        }

        /// <summary>Controles de cada linha das abas Trabalho e Depósitos, indexados pelo valor da seção.</summary>
        sealed class ColonyRows
        {
            public readonly Button[] Toggles, Minus, Plus, Up, Down;
            public readonly Image[] ToggleImages;
            public readonly Text[] Labels, Now, Limits;
            public readonly Slider[] Sliders;
            public readonly RectTransform[] Lines;

            public ColonyRows(int n)
            {
                Up = new Button[n];
                Down = new Button[n];
                Lines = new RectTransform[n];
                Toggles = new Button[n];
                Minus = new Button[n];
                Plus = new Button[n];
                ToggleImages = new Image[n];
                Labels = new Text[n];
                Now = new Text[n];
                Limits = new Text[n];
                Sliders = new Slider[n];
            }
        }

        /// <summary>
        /// Cabeçalho e uma linha por seção (setas de prioridade, interruptor, nome, agora, "-", slider, "+" e limite) na
        /// página, cada uma num objeto <c>Linha{seção}</c> que o <see cref="ColonyPanel"/> reordena pela prioridade. Com
        /// <paramref name="visibleRows"/> e mais seções do que isso, as linhas vão numa rolagem desse tamanho (cabeçalho fixo).
        /// </summary>
        static void BuildColonySectionRows(RectTransform page, string firstHeader, WorkSection[] sections, ColonyRows rows, int visibleRows = 0)
        {
            ColonyHeader(page, "colony.col.priority", ColonyUpX, ColonyRowX - 8, TextAnchor.MiddleLeft);
            ColonyHeader(page, firstHeader, ColonyRowX + 120, 380, TextAnchor.MiddleLeft);
            ColonyHeader(page, "colony.col.now", ColonyRowX + 520, 140, TextAnchor.MiddleLeft);
            ColonyHeader(page, "colony.col.limit", ColonyMinusX, ColonyLimitX + ColonyLimitWidth - ColonyMinusX, TextAnchor.MiddleCenter);
            RectTransform content = null;
            if (visibleRows > 0 && sections.Length > visibleRows)
            {
                ScrollRect scroll = BuildVersionScroll(page, "ListaSecoes", new Vector2(0, -ColonyRowTop),
                                                       new Vector2(ColonyPanelSize.x - 2 * ColonyPageMargin, ColonyListHeight(sections.Length, visibleRows)), 0, out content);
                scroll.GetComponent<Image>().color = Color.clear; // sem o fundo das listas: a página fica igual, só rola
                scroll.scrollSensitivity = ColonyRowStep;
                content.GetComponent<VerticalLayoutGroup>().spacing = ColonyRowStep - ColonyRowHeight;
            }
            for (int row = 0; row < sections.Length; row++)
            {
                int i = (int)sections[row];
                // Uma linha por seção: na rolagem, o VerticalLayoutGroup a posiciona; fora dela, a linha fica no topo da sua
                // vez (o ColonyPanel move a linha quando a prioridade muda).
                var line = new GameObject("Linha" + i, typeof(RectTransform), typeof(LayoutElement));
                line.layer = LayerMask.NameToLayer("UI");
                line.transform.SetParent(content != null ? content : page, false);
                line.GetComponent<LayoutElement>().preferredHeight = ColonyRowHeight;
                var lineRect = (RectTransform)line.transform;
                if (content == null)
                    Place(lineRect, new Vector2(0, -(ColonyRowTop + row * ColonyRowStep)), new Vector2(ColonyPanelSize.x - 2 * ColonyPageMargin, ColonyRowHeight));
                rows.Lines[i] = lineRect;
                Transform parent = line.transform;
                const float top = 0f;
                rows.Up[i] = BuildSmallIconButton(parent, "Subir" + i, "icons/arrow_up", new Vector2(ColonyUpX, top));
                rows.Down[i] = BuildSmallIconButton(parent, "Descer" + i, "icons/arrow_down", new Vector2(ColonyDownX, top));
                Image toggle = BuildScaledSprite(parent, "Interruptor" + i, "controls/toggle_on", 2f);
                toggle.type = Image.Type.Simple;
                toggle.raycastTarget = true;
                Place(toggle.rectTransform, new Vector2(ColonyRowX, -top), new Vector2(100, ColonyRowHeight));
                rows.Toggles[i] = toggle.gameObject.AddComponent<Button>();
                rows.Toggles[i].targetGraphic = toggle;
                rows.Toggles[i].transition = Selectable.Transition.None;
                rows.ToggleImages[i] = toggle;

                rows.Labels[i] = ColonyRowText(parent, "Secao" + i, ColonyRowX + 120, top, 380, TextAnchor.MiddleLeft);
                rows.Now[i] = ColonyRowText(parent, "Agora" + i, ColonyRowX + 520, top, 140, TextAnchor.MiddleLeft);
                rows.Minus[i] = BuildSmallIconButton(parent, "Menos" + i, "icons/minus", new Vector2(ColonyMinusX, top));
                // Faixa e valor são do ColonyPanel (dependem do total de formigas); aqui fica só a forma.
                rows.Sliders[i] = BuildSlider(parent, "Slider" + i, new Vector2(ColonySliderX, top + ColonyRowHeight / 2), ColonySliderWidth);
                rows.Sliders[i].wholeNumbers = true;
                rows.Plus[i] = BuildSmallIconButton(parent, "Mais" + i, "icons/plus", new Vector2(ColonyPlusX, top));
                rows.Limits[i] = ColonyRowText(parent, "Limite" + i, ColonyLimitX, top, ColonyLimitWidth, TextAnchor.MiddleCenter);
            }
        }

        static RectTransform BuildColonyPage(Transform panel, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(panel, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0, 1);
            rect.offsetMin = new Vector2(ColonyPageMargin, 24);
            rect.offsetMax = new Vector2(-ColonyPageMargin, -ColonyPageTop);
            return rect;
        }

        /// <summary>Aba (sprite <c>tabs/tab_*</c>) com o rótulo, na linha logo abaixo do título do painel.</summary>
        static Button BuildTab(Transform panel, string name, float x, string label, bool active, out Image image)
        {
            image = BuildSprite(panel, name, active ? "tabs/tab_active" : "tabs/tab_inactive", new Vector2(0, 1), new Vector2(0, 1),
                                new Vector2(x, -56), new Vector2(ColonyTabWidth, 52));
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            Text text = BuildText(image.transform, "Texto", label, TextSmall, Ink, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            // Margem da moldura: ESTATÍSTICAS (12 letras de 16 px) encostava nas bordas da aba e encolhe um pouco (REQ-206).
            // O best fit só age com quebra de linha; a altura de 28 cabe uma linha só, então ele encolhe em vez de quebrar.
            text.rectTransform.offsetMin = new Vector2(10, 12);
            text.rectTransform.offsetMax = new Vector2(-10, -12);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = TextSmall;
            return button;
        }

        /// <summary>Botão quadrado com ícone (56x52), posicionado pelo canto superior esquerdo do pai (y para baixo).</summary>
        static Button BuildSmallIconButton(Transform parent, string name, string icon, Vector2 position)
        {
            Image image = BuildSprite(parent, name, "buttons/icon_button", new Vector2(0, 1), new Vector2(0, 1),
                                      new Vector2(position.x, -position.y), new Vector2(56, 52));
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState { pressedSprite = Load("buttons/icon_button_focus"), disabledSprite = Load("buttons/icon_button_disabled") };
            Image iconImage = BuildSprite(image.transform, "Icone", icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                          Vector2.zero, new Vector2(24, 28));
            iconImage.type = Image.Type.Simple;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            return button;
        }

        static void ColonyHeader(Transform page, string key, float x, float width, TextAnchor alignment, float top = 0f)
        {
            Text text = BuildText(page, "Cabecalho", LocalizationCatalog.Pt(key), TextSmall, Ink, alignment);
            Place(text.rectTransform, new Vector2(x, -top), new Vector2(width, 28));
        }

        static Text ColonyRowText(Transform page, string name, float x, float top, float width, TextAnchor alignment)
        {
            Text text = BuildText(page, name, "", TextSmall, Ink, alignment);
            Place(text.rectTransform, new Vector2(x, -top), new Vector2(width, 52));
            return text;
        }
    }
}
