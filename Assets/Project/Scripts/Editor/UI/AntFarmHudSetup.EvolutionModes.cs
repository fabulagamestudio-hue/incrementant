using Fabula.Incrementant.EditorTools.Localization;
using Fabula.Incrementant.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.EditorTools.UI
{
    /// <summary>
    /// Modos da tela Evolução (REQ-206, etapa 5, mockup aprovado em 2026-12-12): abas MELHORIAS e EXPLORAR na linha da busca,
    /// página MELHORIAS (filtros pelo selo e lista rolável dos compráveis), VER NA ÁRVORE no detalhe e a lista da busca do
    /// EXPLORAR embaixo do campo. Quem preenche tudo é o <see cref="SkillTreeScreen"/> (partes Upgrades e SearchList).
    /// </summary>
    public static partial class AntFarmHudSetup
    {
        // Linha das abas e da busca (abaixo da régua do cabeçalho, acima da janela da árvore).
        const float ModeRowY = 128f, ModeTabHeight = 56f;
        const float UpgradesTabWidth = 240f, ExploreTabWidth = 240f, ModeTabGap = 10f;
        static readonly Vector2 SearchBoxTop = new Vector2(690, 132);
        static readonly Vector2 SearchBoxSize = new Vector2(520, 48);
        // Página MELHORIAS: filtros e lista à esquerda; o detalhe vira a coluna da direita (do topo dos filtros ao rodapé).
        const float UpgradesLeft = 40f, UpgradesWidth = 1190f, FilterTop = 222f, FilterHeight = 48f, FilterGap = 4f;
        const float UpgradeListTop = 284f, ScreenBottomMargin = 40f;
        const float UpgradeRowHeight = 76f;
        const int FilterFont = 12;
        // Detalhe no MELHORIAS: o mesmo painel, mais alto; DESBLOQUEAR sobe para o VER NA ÁRVORE caber embaixo.
        const float SeeInTreeHeight = 56f, DetailButtonGap = 12f, DetailButtonBottom = 24f;
        // Lista da busca do EXPLORAR, presa embaixo do campo.
        const float SearchListWidth = 540f, SearchListPad = 14f, SearchHeaderHeight = 24f, SearchRowHeight = 58f;
        const float SearchFooterHeight = 24f, SearchBlockGap = 8f;
        static readonly Color RowLine = new Color(0.91f, 0.86f, 0.75f, 0.10f);
        static readonly Color PaperMuted = new Color(0.36f, 0.33f, 0.30f);
        static readonly Color UpgradesDim = new Color(0.08f, 0.05f, 0.035f, 0.55f);

        /// <summary>Selo (sem "badge_") de cada filtro da lista, na ordem de SkillTreeScreen.Filter; TUDO sem selo.</summary>
        static readonly (string key, string badge)[] UpgradeFilters =
        {
            ("tree.filter.all", null), ("tree.filter.new", "new_class"), ("tree.filter.area", "area"),
            ("tree.filter.speed", "ant_speed"), ("tree.filter.load", "load"), ("tree.filter.economy", "yield"),
            ("tree.filter.combat", "damage"),
        };

        /// <summary>Abas MELHORIAS e EXPLORAR, à esquerda da busca. Os rótulos vêm do runtime (MELHORIAS leva a contagem).</summary>
        static void BuildTreeTabs(Transform screen, SerializedObject so)
        {
            Button upgrades = BuildModeTab(screen, "AbaLista", 70f, UpgradesTabWidth, false, out Text upgradesLabel);
            Button explore = BuildModeTab(screen, "AbaGrafico", 70f + UpgradesTabWidth + ModeTabGap, ExploreTabWidth, true,
                                          out Text exploreLabel);
            SetObject(so, "_upgradesTab", upgrades);
            SetObject(so, "_exploreTab", explore);
            SetText(so, "_upgradesTabLabel", upgradesLabel);
            SetText(so, "_exploreTabLabel", exploreLabel);
            SetObject(so, "_tabActive", Load("tabs/tab_active"));
            SetObject(so, "_tabInactive", Load("tabs/tab_inactive"));
        }

        static Button BuildModeTab(Transform screen, string name, float x, float width, bool active, out Text label)
        {
            Image image = BuildSprite(screen, name, active ? "tabs/tab_active" : "tabs/tab_inactive", new Vector2(0, 1), new Vector2(0, 1),
                                      Vector2.zero, Vector2.zero);
            PlaceTop(image.rectTransform, new Vector2(x, ModeRowY), new Vector2(width, ModeTabHeight));
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            label = BuildText(image.transform, "Texto", "", TextSmall, Ink, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(12, 12);
            label.rectTransform.offsetMax = new Vector2(-12, -12);
            return button;
        }

        /// <summary>
        /// Página MELHORIAS: escurece a terra, filtros pelo selo (largura fixa: o ButtonJuice desloca botões e um layout
        /// automático os empilharia de novo a cada contagem) e a lista rolável com a linha-modelo.
        /// </summary>
        static void BuildUpgradesPage(Transform screen, SerializedObject so)
        {
            Transform page = BuildPage(screen, "PaginaMelhorias");
            Image dim = BuildPlain(page, "Escurecer", UpgradesDim);
            PlaceTop(dim.rectTransform, new Vector2(0, 200), new Vector2(1920, 880));

            var filters = new Button[UpgradeFilters.Length];
            var labels = new Text[UpgradeFilters.Length];
            float x = UpgradesLeft;
            for (int f = 0; f < UpgradeFilters.Length; f++)
            {
                (string key, string badge) = UpgradeFilters[f];
                string pt = LocalizationCatalog.Pt(key);
                // Rótulo e contagem a 12 px, como no mockup aprovado (a 16 os sete não cabem na largura da lista): até 3
                // algarismos no TUDO e 2 nos outros, com o selo à esquerda.
                float width = 12f + FilterFont * (pt.Length + 1 + (f == 0 ? 3 : 2)) + 8f + (badge != null ? 26f : 0f);
                Image chip = BuildSprite(page, "Filtro" + f, "buttons/button_normal", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero,
                                         Vector2.zero);
                PlaceTop(chip.rectTransform, new Vector2(x, FilterTop), new Vector2(width, FilterHeight));
                var button = chip.gameObject.AddComponent<Button>();
                button.targetGraphic = chip;
                button.transition = Selectable.Transition.None;
                float textLeft = 12f;
                if (badge != null)
                {
                    Image icon = BuildSprite(chip.transform, "Selo", Badge(badge), new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                                             new Vector2(10, 0), new Vector2(22, 22));
                    icon.type = Image.Type.Simple;
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                    textLeft += 26f;
                }
                Text text = BuildText(chip.transform, "Texto", "", TextSmall, Ink, TextAnchor.MiddleLeft);
                text.fontSize = FilterFont;
                Stretch(text.rectTransform);
                text.rectTransform.offsetMin = new Vector2(textLeft, 0);
                text.rectTransform.offsetMax = new Vector2(-4, 0);
                filters[f] = button;
                labels[f] = text;
                x += width + FilterGap;
            }
            SetArray(so, "_filterButtons", filters);
            SetArray(so, "_filterLabels", labels);
            SetObject(so, "_filterOn", Load("buttons/button_focus"));
            SetObject(so, "_filterOff", Load("buttons/button_normal"));

            float listHeight = 1080f - ScreenBottomMargin - UpgradeListTop;
            Image frame = BuildKitImage(page, "Lista", "Panels/skill_details_panel", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero,
                                        PixelScale);
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1f / PixelScale;
            PlaceTop(frame.rectTransform, new Vector2(UpgradesLeft, UpgradeListTop), new Vector2(UpgradesWidth, listHeight));
            ScrollRect scroll = BuildVersionScroll(frame.transform, "Rolagem", new Vector2(14, -14),
                                                   new Vector2(UpgradesWidth - 28, listHeight - 28), 0, out RectTransform content);
            scroll.GetComponent<Image>().color = Color.clear;
            scroll.scrollSensitivity = UpgradeRowHeight;
            content.GetComponent<VerticalLayoutGroup>().spacing = 0;
            SkillListRow row = BuildNodeRow(content, "ModeloLinha", UpgradeRowHeight, false);
            Text empty = BuildText(frame.transform, "Vazio", "", TextSmall, Muted, TextAnchor.UpperLeft);
            Place(empty.rectTransform, new Vector2(30, -34), new Vector2(UpgradesWidth - 60, 30));
            SetObject(so, "_upgradesPage", page.gameObject);
            SetObject(so, "_upgradeScroll", scroll);
            SetObject(so, "_upgradeRowTemplate", row);
            SetText(so, "_upgradeEmpty", empty);
        }

        /// <summary>
        /// Detalhe nos dois modos: guarda o painel e as duas alturas, e põe o VER NA ÁRVORE embaixo do DESBLOQUEAR (só no
        /// MELHORIAS; o runtime liga e sobe o DESBLOQUEAR).
        /// </summary>
        static void BuildDetailModes(Image detail, SerializedObject so)
        {
            Button see = BuildKitButton(detail.transform, "VerNaArvore", "Buttons/button_back", Vector2.zero,
                                        new Vector2(592, SeeInTreeHeight), "VER NA ÁRVORE", Ink, TextSmall, out _);
            var rect = (RectTransform)see.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0);
            rect.pivot = new Vector2(0.5f, 0);
            rect.anchoredPosition = new Vector2(0, DetailButtonBottom);
            see.gameObject.SetActive(false);
            SetObject(so, "_seeInTreeButton", see);
            SetObject(so, "_detailPanel", detail.rectTransform);
            so.FindProperty("_detailSizeExplore").vector2Value = detail.rectTransform.sizeDelta;
            so.FindProperty("_detailSizeUpgrades").vector2Value =
                new Vector2(detail.rectTransform.sizeDelta.x, 1080f - ScreenBottomMargin - FilterTop);
            so.FindProperty("_buyRaisedY").floatValue = DetailButtonBottom + SeeInTreeHeight + DetailButtonGap;
        }

        /// <summary>
        /// Lista da busca do EXPLORAR: papel da dica preso embaixo do campo, com o cabeçalho (achados e compráveis), as
        /// linhas roláveis e o rodapé dos ocultos. O runtime acerta a altura pelas linhas.
        /// </summary>
        static void BuildTreeSearchList(Transform screen, SerializedObject so)
        {
            float scrollTop = SearchListPad + SearchHeaderHeight + SearchBlockGap;
            float footerTop = scrollTop + SearchRowHeight + SearchBlockGap;
            float height = footerTop + SearchFooterHeight + SearchListPad;
            Image panel = BuildSprite(screen, "ListaBusca", "panels/tooltip", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero,
                                      Vector2.zero);
            PlaceTop(panel.rectTransform, new Vector2(SearchBoxTop.x, SearchBoxTop.y + SearchBoxSize.y + 4), new Vector2(SearchListWidth, height));
            float inner = SearchListWidth - 2 * SearchListPad;
            Text header = BuildText(panel.transform, "Cabecalho", "", TextSmall, PaperMuted, TextAnchor.MiddleLeft);
            Place(header.rectTransform, new Vector2(SearchListPad + 4, -SearchListPad), new Vector2(inner - 8, SearchHeaderHeight));
            ScrollRect scroll = BuildVersionScroll(panel.transform, "Rolagem", new Vector2(SearchListPad, -scrollTop),
                                                   new Vector2(inner, SearchRowHeight), 0, out RectTransform content);
            scroll.GetComponent<Image>().color = Color.clear;
            scroll.scrollSensitivity = SearchRowHeight;
            content.GetComponent<VerticalLayoutGroup>().spacing = 0;
            SkillListRow row = BuildNodeRow(content, "ModeloAchado", SearchRowHeight, true);
            Text footer = BuildText(panel.transform, "Rodape", "", TextSmall, PaperMuted, TextAnchor.MiddleLeft);
            Place(footer.rectTransform, new Vector2(SearchListPad + 4, -footerTop), new Vector2(inner - 8, SearchFooterHeight));
            panel.gameObject.SetActive(false);
            SetObject(so, "_searchList", panel.rectTransform);
            SetText(so, "_searchHeader", header);
            SetText(so, "_searchFooter", footer);
            SetObject(so, "_searchScroll", scroll);
            SetObject(so, "_searchRowTemplate", row);
        }

        /// <summary>
        /// Linha-modelo de nó: fundo transparente clicável (tingido pelo runtime na escolhida), losango em miniatura com ícone
        /// e selo, nome e, na lista MELHORIAS, efeito numa linha, nível e custo; na da busca (<paramref name="compact"/>),
        /// só o nome e o custo ou o estado, em tinta sobre o papel.
        /// </summary>
        static SkillListRow BuildNodeRow(Transform content, string name, float height, bool compact)
        {
            Image background = BuildPlain(content, name, Color.clear);
            background.raycastTarget = true;
            background.rectTransform.sizeDelta = new Vector2(0, height);
            background.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            var button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            Transform t = background.transform;

            Image line = BuildPlain(t, "Divisa", compact ? new Color(Ink.r, Ink.g, Ink.b, 0.14f) : RowLine);
            RectTransform lineRect = line.rectTransform;
            lineRect.anchorMin = Vector2.zero;
            lineRect.anchorMax = new Vector2(1, 0);
            lineRect.pivot = new Vector2(0.5f, 0);
            lineRect.offsetMin = Vector2.zero;
            lineRect.offsetMax = new Vector2(0, 2);

            float node = compact ? 48f : 64f, nodeLeft = compact ? 6f : 10f;
            float icon = compact ? 24f : 32f, badge = compact ? 20f : 24f;
            Vector2 center = new Vector2(nodeLeft + node * 0.5f, 0);
            Image diamond = BuildKitImage(t, "Losango", "Nodes/diamond_available", new Vector2(0, 0.5f), new Vector2(0, 0.5f), center, 1f);
            diamond.rectTransform.sizeDelta = new Vector2(node, node);
            Image iconImage = RowPart(t, "Icone", SkillIcons + "owner_colony", center, icon);
            Vector2 badgeCenter = center + new Vector2(-node * 0.5f + badge * 0.5f, -node * 0.5f + badge * 0.5f);
            Image badgeBack = RowPart(t, "SeloFundo", BadgeBack, badgeCenter, badge);
            Image badgeIcon = RowPart(t, "Selo", Badge("area"), badgeCenter, badge * 0.7f);

            float textLeft = nodeLeft + node + 14f;
            Text nameText, effect = null, level = null, cost;
            if (compact)
            {
                nameText = BuildText(t, "Nome", "", TextSmall, Ink, TextAnchor.MiddleLeft);
                // Altura de uma linha a 16 px: o nome longo encolhe numa linha só, em vez de quebrar em duas espremidas.
                RowText(nameText, new Vector2(textLeft, -10), new Vector2(-148, 10), 12);
                cost = BuildText(t, "Custo", "", TextSmall, Ink, TextAnchor.MiddleRight);
                RightText(cost, -8f, 136f, 28f);
            }
            else
            {
                const float levelWidth = 130f, costWidth = 220f, gap = 24f;
                float right = -(levelWidth + costWidth + gap * 2);
                nameText = BuildText(t, "Nome", "", TextMedium, Cream, TextAnchor.MiddleLeft);
                RowText(nameText, new Vector2(textLeft, 2), new Vector2(right, 32), TextSmall);
                effect = BuildText(t, "Efeito", "", TextSmall, Muted, TextAnchor.MiddleLeft);
                RowText(effect, new Vector2(textLeft, -30), new Vector2(right, -6), TextSmall);
                level = BuildText(t, "Nivel", "", TextSmall, Muted, TextAnchor.MiddleRight);
                RightText(level, -(costWidth + gap), levelWidth, 28f);
                cost = BuildText(t, "Custo", "", TextMedium, Green, TextAnchor.MiddleRight);
                RightText(cost, -12f, costWidth, 32f);
            }

            var row = background.gameObject.AddComponent<SkillListRow>();
            var rowSo = new SerializedObject(row);
            SetObject(rowSo, "_button", button);
            SetObject(rowSo, "_background", background);
            SetObject(rowSo, "_diamond", diamond);
            SetObject(rowSo, "_icon", iconImage);
            SetObject(rowSo, "_badgeBack", badgeBack);
            SetObject(rowSo, "_badge", badgeIcon);
            SetText(rowSo, "_name", nameText);
            SetText(rowSo, "_effect", effect);
            SetText(rowSo, "_level", level);
            SetText(rowSo, "_cost", cost);
            rowSo.ApplyModifiedPropertiesWithoutUndo();
            return row;
        }

        static Image RowPart(Transform row, string name, string sprite, Vector2 center, float size)
        {
            Image image = BuildSprite(row, name, sprite, new Vector2(0, 0.5f), new Vector2(0, 0.5f), center, new Vector2(size, size));
            image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Texto de uma linha, esticado na largura (offsets a partir do meio da altura); encolhe até <paramref name="minSize"/>.</summary>
        static void RowText(Text text, Vector2 offsetMin, Vector2 offsetMax, int minSize)
        {
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0, 0.5f);
            rect.anchorMax = new Vector2(1, 0.5f);
            rect.pivot = new Vector2(0, 0.5f);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            // Uma linha só: o que não cabe quebra para uma segunda linha que o Truncate esconde; o nome antes encolhe.
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            if (minSize < text.fontSize)
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = minSize;
                text.resizeTextMaxSize = text.fontSize;
            }
        }

        static void RightText(Text text, float right, float width, float height)
        {
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0.5f);
            rect.pivot = new Vector2(1, 0.5f);
            rect.anchoredPosition = new Vector2(right, 0);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
