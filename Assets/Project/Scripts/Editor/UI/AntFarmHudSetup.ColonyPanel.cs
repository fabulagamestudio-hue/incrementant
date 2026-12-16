using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.EditorTools.Localization;
using Fabula.Incrementant.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.EditorTools.UI
{
    /// <summary>Painel da colônia (botão à esquerda do sino): abas Estatísticas, Trabalho (com os depósitos), Atributos, Destinos e Produção; os pedidos da Escola ficam na ficha da sala. Ver <see cref="ColonyPanel"/>.</summary>
    public static partial class AntFarmHudSetup
    {
        // 1652 de largura: sete abas de 204 px (passo 212) e o X à direita (REQ-150 pôs a aba Produção).
        static readonly Vector2 ColonyPanelSize = new Vector2(1652, 760);
        // Tinta apagada (rótulos e explicações) e mais apagada (divisores) dos cartões da Produção e dos Destinos (REQ-206, etapa 6).
        static readonly Color InkSoft = new Color32(0x8c, 0x7a, 0x64, 0xff);
        // Área das páginas dentro do painel: abaixo das abas, com margem.
        const float ColonyPageTop = 124f, ColonyPageMargin = 40f;
        const float ColonyRowTop = ColonyPanel.SectionRowTop, ColonyRowStep = ColonyPanel.SectionRowStep, ColonyRowHeight = 52f;
        // Altura da lista da aba Trabalho: do topo das linhas ao pé da página (sem o TUDO ATIVO, pedido do desenvolvedor em
        // 2026-12-16). A última linha visível sai cortada, mostrando que a lista continua.
        static float ColonyWorkListHeight => ColonyPanelSize.y - ColonyPageTop - 24f - ColonyRowTop;
        // Setas de prioridade à esquerda da linha (REQ-193); o resto da linha começa depois delas, com espaço para o título
        // PRIORIDADE (10 letras de 16 px) caber só sobre as setas (2026-12-16).
        const float ColonyUpX = 0f, ColonyDownX = 60f, ColonyRowX = 176f;
        // Nome da seção e quantas trabalham nela, a partir de ColonyRowX (TRABALHANDO tem 11 letras de 16 px).
        const float ColonyLabelX = ColonyRowX + 120f, ColonyLabelWidth = 340f, ColonyNowX = ColonyRowX + 480f, ColonyNowWidth = 176f;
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
            // Cinco abas de 204 px (cabe ESTATÍSTICAS, 12 letras de 16 px) entre a margem e o X. DEPÓSITOS virou a segunda
            // parte da aba Trabalho e a ESCOLA foi para a ficha da sala (pedidos do desenvolvedor em 2026-12-16).
            Button statsTab = BuildTab(panel.transform, "AbaEstatisticas", ColonyTabX(0), LocalizationCatalog.Pt("colony.tab.stats"), true, out Image statsImage);
            Button settingsTab = BuildTab(panel.transform, "AbaConfiguracoes", ColonyTabX(1), LocalizationCatalog.Pt("colony.tab.work"), false, out Image settingsImage);
            Button attributesTab = BuildTab(panel.transform, "AbaAtributos", ColonyTabX(2), LocalizationCatalog.Pt("colony.tab.attributes"), false, out Image attributesImage);
            Button routesTab = BuildTab(panel.transform, "AbaDestinos", ColonyTabX(3), LocalizationCatalog.Pt("colony.tab.routes"), false, out Image routesImage);
            Button productionTab = BuildTab(panel.transform, "AbaProducao", ColonyTabX(4), LocalizationCatalog.Pt("colony.tab.production"), false, out Image productionImage);
            SetObject(so, "_productionTab", productionTab);
            SetObject(so, "_productionTabImage", productionImage);
            SetObject(so, "_routesTab", routesTab);
            SetObject(so, "_routesTabImage", routesImage);
            SetObject(so, "_statsTab", statsTab);
            SetObject(so, "_statsTabImage", statsImage);
            SetObject(so, "_settingsTab", settingsTab);
            SetObject(so, "_settingsTabImage", settingsImage);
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

            // --- página Trabalho: uma linha por seção (índice = valor da seção nos arrays); as seções de trabalho em cima e os
            // depósitos logo abaixo, na mesma lista (2026-12-16).
            RectTransform settings = BuildColonyPage(panel.transform, "PaginaConfiguracoes");
            int n = WorkPolicy.Count;
            var rows = new ColonyRows(n);
            BuildColonySectionRows(settings, rows);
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

            // Sem TUDO ATIVO desde 2026-12-16 (pedido do desenvolvedor): a lista ocupa a página até embaixo.
            SetObject(so, "_buttonIdle", Load("buttons/button_normal"));
            SetObject(so, "_buttonActive", Load("buttons/button_focus"));
            SetObject(so, "_settingsPage", settings.gameObject);
            settings.gameObject.SetActive(false);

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

        // Aba Produção (REQ-231): lista à esquerda e ficha à direita. Colunas da linha a partir da esquerda da lista.
        const float ProdListWidth = 1060f, ProdRowHeight = 44f, ProdRowStep = 48f, ProdTop = 44f;
        const float ProdUpX = 0f, ProdDownX = 46f, ProdToggleX = 96f, ProdNameX = 170f, ProdNameWidth = 180f;
        const float ProdNowX = 358f, ProdNowWidth = 280f, ProdNeedsX = 644f, ProdNeedsWidth = 180f;
        const float ProdAntsX = 828f, ProdAntsWidth = 92f, ProdStateX = 922f, ProdStateWidth = 118f;

        /// <summary>
        /// Aba Produção (REQ-231, mockup aprovado no REQ-230): explicação e ORDEM PADRÃO no topo; à esquerda, a lista com uma
        /// linha por seção de <see cref="WorkPolicy.Jobs"/> (setas, interruptor, seção, AGORA, PRECISA, FORMIGAS e o selo) e, no
        /// fim, a linha das seções sem pedido com MOSTRAR; à direita, a ficha da seção escolhida. O <see cref="ColonyPanel"/>
        /// reordena as linhas pela fila do Trabalho e esconde as sem pedido.
        /// </summary>
        static void BuildProductionPage(RectTransform page, SerializedObject so)
        {
            float width = ColonyPanelSize.x - 2 * ColonyPageMargin;
            float height = ColonyPanelSize.y - ColonyPageTop - 24;
            Text intro = BuildText(page, "Explicacao", LocalizationCatalog.Pt("colony.prod.intro"), TextSmall, InkSoft, TextAnchor.MiddleLeft);
            intro.fontSize = 12;
            intro.horizontalOverflow = HorizontalWrapMode.Wrap;
            intro.lineSpacing = 1.2f;
            Place(intro.rectTransform, Vector2.zero, new Vector2(ProdListWidth - 320, 36));
            SetObject(so, "_productionReset", BuildButton(page, "OrdemPadrao", new Vector2(0, 1), new Vector2(ProdListWidth - 150, 0),
                                                          new Vector2(300, 36), "icons/play", LocalizationCatalog.Pt("colony.route.reset"), true, out _));

            // Faixa dos títulos e a rolagem com as linhas.
            Image band = BuildPlain(page, "FaixaTitulos", new Color(Ink.r, Ink.g, Ink.b, 0.08f));
            Place(band.rectTransform, new Vector2(0, -ProdTop), new Vector2(ProdListWidth, 28));
            ProdHeader(page, "colony.prod.col.section", ProdNameX, ProdNameWidth, TextAnchor.MiddleLeft);
            ProdHeader(page, "colony.prod.col.now", ProdNowX, ProdNowWidth, TextAnchor.MiddleLeft);
            ProdHeader(page, "colony.prod.col.needs", ProdNeedsX, ProdNeedsWidth, TextAnchor.MiddleLeft);
            ProdHeader(page, "colony.prod.col.ants", ProdAntsX, ProdAntsWidth, TextAnchor.MiddleCenter);
            ScrollRect scroll = BuildVersionScroll(page, "ListaProducao", new Vector2(0, -(ProdTop + 32)),
                                                   new Vector2(ProdListWidth, height - ProdTop - 32), 0, out RectTransform content);
            scroll.GetComponent<Image>().color = Color.clear;
            scroll.scrollSensitivity = ProdRowStep;
            content.GetComponent<VerticalLayoutGroup>().spacing = ProdRowStep - ProdRowHeight;

            int n = WorkPolicy.Jobs.Length;
            var lines = new RectTransform[n];
            var select = new Button[n];
            var selectImages = new Image[n];
            var up = new Button[n];
            var down = new Button[n];
            var toggles = new Button[n];
            var toggleImages = new Image[n];
            var names = new Text[n];
            var now = new Text[n];
            var needs = new Text[n];
            var ants = new Text[n];
            var states = new Image[n];
            var stateLabels = new Text[n];
            for (int i = 0; i < n; i++)
            {
                var line = new GameObject("Linha" + (int)WorkPolicy.Jobs[i], typeof(RectTransform), typeof(LayoutElement));
                line.layer = LayerMask.NameToLayer("UI");
                line.transform.SetParent(content, false);
                line.GetComponent<LayoutElement>().preferredHeight = ProdRowHeight;
                lines[i] = (RectTransform)line.transform;
                Transform row = line.transform;
                // Fundo clicável primeiro, para os controles ficarem por cima.
                selectImages[i] = BuildPlain(row, "Escolher", Color.clear);
                selectImages[i].raycastTarget = true;
                Stretch(selectImages[i].rectTransform);
                select[i] = selectImages[i].gameObject.AddComponent<Button>();
                select[i].targetGraphic = selectImages[i];
                select[i].transition = Selectable.Transition.None;
                up[i] = BuildSmallIconButton(row, "Subir", "icons/arrow_up", new Vector2(ProdUpX, 2));
                down[i] = BuildSmallIconButton(row, "Descer", "icons/arrow_down", new Vector2(ProdDownX, 2));
                foreach (Button arrow in new[] { up[i], down[i] })
                {
                    ((RectTransform)arrow.transform).sizeDelta = new Vector2(42, 40);
                    arrow.transform.Find("Icone").GetComponent<RectTransform>().sizeDelta = new Vector2(18, 22);
                }
                Image toggle = BuildScaledSprite(row, "Interruptor", "controls/toggle_on", 2f);
                toggle.type = Image.Type.Simple;
                toggle.raycastTarget = true;
                Place(toggle.rectTransform, new Vector2(ProdToggleX, -5), new Vector2(64, 34));
                toggles[i] = toggle.gameObject.AddComponent<Button>();
                toggles[i].targetGraphic = toggle;
                toggles[i].transition = Selectable.Transition.None;
                toggleImages[i] = toggle;
                names[i] = ProdCell(row, "Secao", ProdNameX, ProdNameWidth, 14, TextAnchor.MiddleLeft);
                now[i] = ProdCell(row, "Agora", ProdNowX, ProdNowWidth, 12, TextAnchor.MiddleLeft);
                needs[i] = ProdCell(row, "Precisa", ProdNeedsX, ProdNeedsWidth, 12, TextAnchor.MiddleLeft);
                needs[i].supportRichText = true;
                ants[i] = ProdCell(row, "Formigas", ProdAntsX, ProdAntsWidth, 13, TextAnchor.MiddleCenter);
                states[i] = BuildPlain(row, "Estado", Color.gray);
                Place(states[i].rectTransform, new Vector2(ProdStateX, -8), new Vector2(ProdStateWidth, 28));
                stateLabels[i] = BuildText(states[i].transform, "Texto", "", TextSmall, Color.white, TextAnchor.MiddleCenter);
                stateLabels[i].fontSize = 11;
                Stretch(stateLabels[i].rectTransform);
            }
            SetArray(so, "_productionRows", lines);
            SetArray(so, "_productionSelect", select);
            SetArray(so, "_productionSelectImages", selectImages);
            SetArray(so, "_productionUp", up);
            SetArray(so, "_productionDown", down);
            SetArray(so, "_productionToggles", toggles);
            SetArray(so, "_productionToggleImages", toggleImages);
            SetArray(so, "_productionNames", names);
            SetArray(so, "_productionNow", now);
            SetArray(so, "_productionNeeds", needs);
            SetArray(so, "_productionAnts", ants);
            SetArray(so, "_productionStateImages", states);
            SetArray(so, "_productionStateLabels", stateLabels);

            // Última linha: quantas seções estão sem pedido e MOSTRAR (ESCONDER com a lista inteira aberta).
            var hidden = new GameObject("SemPedido", typeof(RectTransform), typeof(LayoutElement));
            hidden.layer = LayerMask.NameToLayer("UI");
            hidden.transform.SetParent(content, false);
            hidden.GetComponent<LayoutElement>().preferredHeight = ProdRowHeight;
            Text hiddenText = ProdCell(hidden.transform, "Texto", ProdNameX, 480, 14, TextAnchor.MiddleLeft);
            hiddenText.color = InkSoft;
            Button show = BuildButton(hidden.transform, "Mostrar", new Vector2(0, 1), new Vector2(ProdNameX + 480 + 110, -2),
                                      new Vector2(220, 40), "icons/arrow_down", "", true, out _);
            SetObject(so, "_productionHiddenRow", hidden.transform);
            SetText(so, "_productionHiddenText", hiddenText);
            SetObject(so, "_productionShow", show);
            SetText(so, "_productionShowLabel", show.transform.Find("Texto").GetComponent<Text>());

            BuildProductionCard(page, so, ProdListWidth + 24, width - ProdListWidth - 24, height - ProdTop);

            // Marca vermelha no canto da aba quando alguma seção com pedido está PARADA.
            Transform tab = page.parent.Find("AbaProducao");
            Image dot = BuildPlain(tab, "Alerta", new Color32(0xa8, 0x3a, 0x2a, 0xff));
            RectTransform dotRect = dot.rectTransform;
            dotRect.anchorMin = dotRect.anchorMax = dotRect.pivot = new Vector2(1, 1);
            dotRect.anchoredPosition = new Vector2(-6, -6);
            dotRect.sizeDelta = new Vector2(12, 12);
            dot.gameObject.SetActive(false);
            SetObject(so, "_productionTabAlert", dot.gameObject);
        }

        /// <summary>Ficha da seção escolhida: título, selo, a escolha da sala, as linhas das estruturas, os avisos e VER.</summary>
        static void BuildProductionCard(RectTransform page, SerializedObject so, float left, float cardWidth, float cardHeight)
        {
            const float pad = 16f, rowsTop = 96f, rowStep = 56f, nameHeight = 18f, barWidth = 96f;
            Image card = BuildPlain(page, "Ficha", new Color(0.23f, 0.13f, 0.07f, 0.06f));
            Place(card.rectTransform, new Vector2(left, -ProdTop), new Vector2(cardWidth, cardHeight));
            Transform t = card.transform;
            float inner = cardWidth - 2 * pad;

            Text title = BuildText(t, "Titulo", "", TextSmall, Ink, TextAnchor.MiddleLeft);
            Place(title.rectTransform, new Vector2(pad, -pad), new Vector2(inner - 140, 32));
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 12;
            title.resizeTextMaxSize = 20;
            SetText(so, "_productionCardTitle", title);
            Image state = BuildPlain(t, "Estado", Color.gray);
            Place(state.rectTransform, new Vector2(cardWidth - pad - 130, -pad - 2), new Vector2(130, 28));
            Text stateLabel = BuildText(state.transform, "Texto", "", TextSmall, Color.white, TextAnchor.MiddleCenter);
            stateLabel.fontSize = 11;
            Stretch(stateLabel.rectTransform);
            SetObject(so, "_productionCardState", state);
            SetText(so, "_productionCardStateLabel", stateLabel);

            Text choice = BuildText(t, "Escolha", "", TextSmall, InkSoft, TextAnchor.UpperLeft);
            choice.fontSize = 12;
            choice.horizontalOverflow = HorizontalWrapMode.Wrap;
            choice.verticalOverflow = VerticalWrapMode.Truncate;
            choice.lineSpacing = 1.2f;
            Place(choice.rectTransform, new Vector2(pad, -(pad + 40)), new Vector2(inner, rowsTop - pad - 44));
            SetText(so, "_productionCardChoice", choice);

            int d = ColonyPanel.ProductionDetailRows;
            var names = new Text[d];
            var texts = new Text[d];
            var bars = new Image[d];
            var fills = new Image[d];
            for (int k = 0; k < d; k++)
            {
                float top = rowsTop + k * rowStep;
                Image rule = BuildPlain(t, "Traco" + k, new Color(0.23f, 0.13f, 0.07f, 0.12f));
                Place(rule.rectTransform, new Vector2(pad, -(top - 4)), new Vector2(inner, 1));
                names[k] = BuildText(t, "Nome" + k, "", TextSmall, Ink, TextAnchor.MiddleLeft);
                names[k].fontSize = 13;
                Place(names[k].rectTransform, new Vector2(pad, -top), new Vector2(inner - barWidth - 8, nameHeight));
                texts[k] = BuildText(t, "Texto" + k, "", TextSmall, Ink, TextAnchor.UpperLeft);
                texts[k].fontSize = 12;
                texts[k].supportRichText = true;
                texts[k].horizontalOverflow = HorizontalWrapMode.Wrap;
                texts[k].verticalOverflow = VerticalWrapMode.Truncate;
                texts[k].lineSpacing = 1.1f;
                Place(texts[k].rectTransform, new Vector2(pad, -(top + nameHeight + 2)), new Vector2(inner, rowStep - nameHeight - 8));
                bars[k] = BuildPlain(t, "Barra" + k, new Color(0.23f, 0.13f, 0.07f, 0.15f));
                Place(bars[k].rectTransform, new Vector2(cardWidth - pad - barWidth, -(top + 4)), new Vector2(barWidth, 10));
                fills[k] = BuildPlain(bars[k].transform, "Feito", new Color32(0x3e, 0x7a, 0x1e, 0xff));
                // O ColonyPanel estica o preenchimento até a parte feita (anchorMax.x), como a barra de área da ficha da sala.
                Stretch(fills[k].rectTransform);
                bars[k].gameObject.SetActive(false);
            }
            SetArray(so, "_productionDetailNames", names);
            SetArray(so, "_productionDetailTexts", texts);
            SetArray(so, "_productionDetailBars", bars);
            SetArray(so, "_productionDetailFills", fills);

            const float viewWidth = 120f, viewHeight = 40f;
            Text alerts = BuildText(t, "Avisos", "", TextSmall, Ink, TextAnchor.UpperLeft);
            alerts.fontSize = 12;
            alerts.supportRichText = true;
            alerts.horizontalOverflow = HorizontalWrapMode.Wrap;
            alerts.verticalOverflow = VerticalWrapMode.Truncate;
            alerts.lineSpacing = 1.1f;
            float alertsTop = rowsTop + d * rowStep;
            Place(alerts.rectTransform, new Vector2(pad, -alertsTop), new Vector2(inner - viewWidth - 12, cardHeight - alertsTop - pad));
            SetText(so, "_productionCardAlerts", alerts);
            Button view = BuildActionButton(t, "Ver", new Vector2(viewWidth, viewHeight), TextSmall, out Text viewLabel);
            RectTransform viewRect = (RectTransform)view.transform;
            viewRect.anchorMin = viewRect.anchorMax = viewRect.pivot = new Vector2(1, 0);
            viewRect.anchoredPosition = new Vector2(-pad, pad);
            Localization.LocalizationSetup.Bind(viewLabel, LocalizationCatalog.Pt("alerts.act.focus"));
            viewLabel.text = LocalizationCatalog.Pt("alerts.act.focus");
            SetObject(so, "_productionCardView", view);
        }

        static void ProdHeader(Transform page, string key, float x, float width, TextAnchor alignment)
        {
            Text text = BuildText(page, "Cabecalho", LocalizationCatalog.Pt(key), TextSmall, Ink, alignment);
            text.fontSize = 12;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 9;
            text.resizeTextMaxSize = 12;
            Place(text.rectTransform, new Vector2(x, -ProdTop), new Vector2(width, 28));
        }

        /// <summary>Célula de texto da linha da Produção: quebra em até duas linhas e encolhe se ainda não couber.</summary>
        static Text ProdCell(Transform row, string name, float x, float width, int size, TextAnchor alignment)
        {
            Text text = BuildText(row, name, "", TextSmall, Ink, alignment);
            text.fontSize = size;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.lineSpacing = 1.1f;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 9;
            text.resizeTextMaxSize = size;
            Place(text.rectTransform, new Vector2(x, 0), new Vector2(width, ProdRowHeight));
            return text;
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
        /// Cabeçalho e uma linha por seção (setas de prioridade, interruptor, nome, trabalhando, "-", slider, "+" e limite)
        /// numa rolagem só: as seções de trabalho e, logo abaixo, os depósitos. Cada linha fica num objeto <c>Linha{seção}</c>
        /// que o <see cref="ColonyPanel"/> reordena pela prioridade dentro do seu grupo. Os títulos ficam numa faixa e as colunas
        /// são separadas por filetes verticais que descem pela lista (pedido do desenvolvedor em 2026-12-16).
        /// </summary>
        static void BuildColonySectionRows(RectTransform page, ColonyRows rows)
        {
            float listHeight = ColonyWorkListHeight;
            float width = ColonyPanelSize.x - 2 * ColonyPageMargin;
            // Faixa dos títulos e filetes antes da rolagem, para ficarem por baixo das linhas.
            Image band = BuildPlain(page, "FaixaTitulos", new Color(Ink.r, Ink.g, Ink.b, 0.08f));
            band.raycastTarget = false;
            Place(band.rectTransform, new Vector2(0, 0), new Vector2(width, 28));
            Image underline = BuildPlain(page, "FileteTitulos", QueenRule);
            underline.raycastTarget = false;
            Place(underline.rectTransform, new Vector2(0, -28), new Vector2(width, 2));
            float[] dividers = { ColonyRowX - 8, ColonyLabelX - 10, ColonyNowX - 10, ColonyMinusX - 12 };
            for (int d = 0; d < dividers.Length; d++)
            {
                Image divider = BuildPlain(page, "Coluna" + d, QueenRule);
                divider.raycastTarget = false;
                Place(divider.rectTransform, new Vector2(dividers[d] - 1, 0), new Vector2(2, ColonyRowTop + listHeight));
            }
            ColonyHeader(page, "colony.col.priority", ColonyUpX, ColonyRowX - 8, TextAnchor.MiddleCenter);
            ColonyHeader(page, "colony.col.active", ColonyRowX, 100, TextAnchor.MiddleCenter);
            ColonyHeader(page, "colony.col.section", ColonyLabelX, ColonyLabelWidth, TextAnchor.MiddleLeft);
            ColonyHeader(page, "colony.col.now", ColonyNowX, ColonyNowWidth, TextAnchor.MiddleLeft);
            ColonyHeader(page, "colony.col.limit", ColonyMinusX, ColonyLimitX + ColonyLimitWidth - ColonyMinusX, TextAnchor.MiddleCenter);
            ScrollRect scroll = BuildVersionScroll(page, "ListaSecoes", new Vector2(0, -ColonyRowTop), new Vector2(width, listHeight), 0,
                                                   out RectTransform content);
            scroll.GetComponent<Image>().color = Color.clear; // sem o fundo das listas: a página fica igual, só rola
            scroll.scrollSensitivity = ColonyRowStep;
            content.GetComponent<VerticalLayoutGroup>().spacing = ColonyRowStep - ColonyRowHeight;

            BuildColonyRows(content, WorkPolicy.Jobs, rows);
            BuildColonyRows(content, WorkPolicy.Depots, rows);
        }

        static void BuildColonyRows(RectTransform content, WorkSection[] sections, ColonyRows rows)
        {
            for (int row = 0; row < sections.Length; row++)
            {
                int i = (int)sections[row];
                // Uma linha por seção; o VerticalLayoutGroup a posiciona (o ColonyPanel troca a ordem quando a prioridade muda).
                var line = new GameObject("Linha" + i, typeof(RectTransform), typeof(LayoutElement));
                line.layer = LayerMask.NameToLayer("UI");
                line.transform.SetParent(content, false);
                line.GetComponent<LayoutElement>().preferredHeight = ColonyRowHeight;
                rows.Lines[i] = (RectTransform)line.transform;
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

                rows.Labels[i] = ColonyRowText(parent, "Secao" + i, ColonyLabelX, top, ColonyLabelWidth, TextAnchor.MiddleLeft);
                rows.Now[i] = ColonyRowText(parent, "Agora" + i, ColonyNowX, top, ColonyNowWidth, TextAnchor.MiddleLeft);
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
