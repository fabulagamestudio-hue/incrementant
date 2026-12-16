using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.EditorTools.Localization;
using Fabula.Incrementant.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.EditorTools.UI
{
    /// <summary>
    /// Pedidos da Escola na ficha da sala (REQ-228): bloco em layout vertical logo abaixo da área (origem ▸ destino, quantas e
    /// ADICIONAR, linha de estado, cabeçalho e <see cref="SchoolSheet.OrderRows"/> pedidos) e, por último na ficha, a lista
    /// suspensa das classes com o fundo que a fecha. Ver <see cref="SchoolSheet"/>.
    /// </summary>
    public static partial class AntFarmHudSetup
    {
        const float SchoolRoleWidth = 250f, SchoolListWidth = 300f, SchoolRowHeight = 40f, SchoolSmallButton = 44f;
        const float SchoolCountWidth = 72f, SchoolLeftWidth = 48f, SchoolSpacing = 6f;
        const int SchoolFont = 13, SchoolNoteFont = 12;

        /// <summary>Bloco da Escola, filho do layout da ficha; a lista suspensa sai depois, em <see cref="BuildSchoolRoleList"/>.</summary>
        static SchoolSheet BuildSchoolSheet(Transform sheet, AntFarmGame game, out SerializedObject so)
        {
            var block = new GameObject("Escola", typeof(RectTransform), typeof(VerticalLayoutGroup));
            block.layer = LayerMask.NameToLayer("UI");
            block.transform.SetParent(sheet, false);
            var layout = block.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 8;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var school = block.AddComponent<SchoolSheet>();
            so = new SerializedObject(school);
            SetObject(so, "_game", game);
            SetObject(so, "_buttonIdle", Load("buttons/button_normal"));
            SetObject(so, "_buttonActive", Load("buttons/button_focus"));

            Image rule = BuildPlain(block.transform, "Filete", QueenRule);
            rule.gameObject.AddComponent<LayoutElement>().minHeight = 2;

            // Novo pedido: origem ▸ destino.
            RectTransform pair = BuildRow(block.transform, "Par", 4);
            Button from = SchoolRoleButton(pair, "Origem");
            Text arrow = BuildText(pair, "Seta", ">", TextSmall, Ink, TextAnchor.MiddleCenter);
            arrow.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Button to = SchoolRoleButton(pair, "Destino");
            SetObject(so, "_from", from);
            SetText(so, "_fromLabel", from.transform.Find("Texto").GetComponent<Text>());
            SetObject(so, "_fromIcon", from.transform.Find("Icone").GetComponent<Image>());
            SetObject(so, "_to", to);
            SetText(so, "_toLabel", to.transform.Find("Texto").GetComponent<Text>());
            SetObject(so, "_toIcon", to.transform.Find("Icone").GetComponent<Image>());

            // Quantas e ADICIONAR.
            RectTransform amount = BuildRow(block.transform, "Quantas", SchoolSpacing);
            SetObject(so, "_countMinus", SchoolIconButton(amount, "Menos", "icons/minus"));
            SetText(so, "_count", SchoolText(amount, "Quantas", SchoolFont, Ink, TextAnchor.MiddleCenter, SchoolCountWidth));
            SetObject(so, "_countPlus", SchoolIconButton(amount, "Mais", "icons/plus"));
            new GameObject("Folga", typeof(RectTransform), typeof(LayoutElement)).transform.SetParent(amount, false);
            amount.Find("Folga").GetComponent<LayoutElement>().flexibleWidth = 1;
            Button add = BuildButton(amount, "Adicionar", new Vector2(0, 1), Vector2.zero, new Vector2(210, SchoolRowHeight),
                                     "icons/plus", LocalizationCatalog.Pt("colony.school.add"), true, out _);
            Fixed(add.gameObject, 210, SchoolRowHeight);
            SetObject(so, "_add", add);

            Text state = SheetText(block.transform, "Estado", SchoolNoteFont, InkSoft);
            SetText(so, "_state", state);

            // Cabeçalho da fila: PEDIDO sobre o nome, FALTAM sobre "-", número e "+".
            RectTransform header = BuildRow(block.transform, "Cabecalho", SchoolSpacing);
            Text orderHeader = SchoolText(header, "Pedido", SchoolNoteFont, InkSoft, TextAnchor.MiddleLeft, 0, LocalizationCatalog.Pt("colony.school.col.order"));
            orderHeader.GetComponent<LayoutElement>().flexibleWidth = 1;
            SchoolText(header, "Faltam", SchoolNoteFont, InkSoft, TextAnchor.MiddleCenter,
                       2 * SchoolSmallButton + SchoolLeftWidth + 2 * SchoolSpacing, LocalizationCatalog.Pt("colony.school.col.left"));
            var spacer = new GameObject("Folga", typeof(RectTransform));
            spacer.transform.SetParent(header, false);
            Fixed(spacer, SchoolSmallButton, 16);
            header.gameObject.SetActive(false);
            SetObject(so, "_header", header.gameObject);

            int n = SchoolSheet.OrderRows;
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
                var row = new GameObject("Pedido" + i, typeof(RectTransform), typeof(VerticalLayoutGroup));
                row.layer = LayerMask.NameToLayer("UI");
                row.transform.SetParent(block.transform, false);
                var rowLayout = row.GetComponent<VerticalLayoutGroup>();
                rowLayout.spacing = 4;
                rowLayout.childControlWidth = rowLayout.childControlHeight = true;
                rowLayout.childForceExpandWidth = true;
                rowLayout.childForceExpandHeight = false;

                RectTransform line = BuildRow(row.transform, "Linha", SchoolSpacing);
                labels[i] = SchoolText(line, "Par", SchoolFont, Ink, TextAnchor.MiddleLeft, 0);
                labels[i].GetComponent<LayoutElement>().flexibleWidth = 1;
                minus[i] = SchoolIconButton(line, "Menos", "icons/minus");
                counts[i] = SchoolText(line, "Faltam", SchoolFont, Ink, TextAnchor.MiddleCenter, SchoolLeftWidth);
                plus[i] = SchoolIconButton(line, "Mais", "icons/plus");
                cancel[i] = SchoolIconButton(line, "Cancelar", "icons/close");

                // Aula: NA FILA ou alunas e progresso, com a barra fina à direita (trilho escondido enquanto ninguém estuda).
                RectTransform lesson = BuildRow(row.transform, "Aula", 10);
                progress[i] = SchoolText(lesson, "Texto", SchoolNoteFont, InkSoft, TextAnchor.MiddleLeft, 200);
                Image track = BuildPlain(lesson, "BarraAula", new Color(0f, 0f, 0f, 0.35f));
                track.raycastTarget = false;
                var trackElement = track.gameObject.AddComponent<LayoutElement>();
                trackElement.minHeight = trackElement.preferredHeight = 6;
                trackElement.flexibleWidth = 1;
                bars[i] = BuildPlain(track.transform, "Preenchimento", Green);
                bars[i].raycastTarget = false;
                bars[i].rectTransform.anchorMin = Vector2.zero;
                bars[i].rectTransform.anchorMax = new Vector2(0f, 1f);
                bars[i].rectTransform.offsetMin = Vector2.zero;
                bars[i].rectTransform.offsetMax = Vector2.zero;
                track.gameObject.SetActive(false);

                rows[i] = row;
                row.SetActive(false);
            }
            SetArray(so, "_rows", rows);
            SetArray(so, "_rowLabels", labels);
            SetArray(so, "_rowMinus", minus);
            SetArray(so, "_rowCounts", counts);
            SetArray(so, "_rowPlus", plus);
            SetArray(so, "_rowProgress", progress);
            SetArray(so, "_rowBars", bars);
            SetArray(so, "_rowCancel", cancel);

            block.SetActive(false);
            return school;
        }

        /// <summary>
        /// Lista suspensa da Escola, filha da ficha e fora do layout, desenhada por cima de tudo: o <see cref="SchoolSheet"/> a
        /// põe sob a origem ou o destino, esconde as classes não oferecidas e reempilha. Atrás dela, um fundo transparente do
        /// tamanho da ficha fecha-a ao clicar fora. Uma opção por <see cref="AntRoles.All"/> com a arte da classe.
        /// </summary>
        static void BuildSchoolRoleList(Transform sheet, SerializedObject so)
        {
            Image blocker = BuildPlain(sheet, "FecharListaEscola", Color.clear);
            blocker.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Stretch(blocker.rectTransform);
            blocker.raycastTarget = true;
            var blockerButton = blocker.gameObject.AddComponent<Button>();
            blockerButton.targetGraphic = blocker;
            blockerButton.transition = Selectable.Transition.None;
            blocker.gameObject.SetActive(false);
            SetObject(so, "_roleBlocker", blockerButton);

            const float pad = SchoolSheet.ListPadding, width = SchoolListWidth - 2 * SchoolSheet.ListPadding;
            AntRole[] roles = AntRoles.All;
            int n = roles.Length;
            Image list = BuildSprite(sheet, "ListaEscola", "panels/hud_card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                     Vector2.zero, new Vector2(SchoolListWidth, SchoolSheet.ListHeight(n)));
            list.rectTransform.pivot = new Vector2(0, 1);
            list.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var options = new Button[n];
            var images = new Image[n];
            var labels = new Text[n];
            for (int i = 0; i < n; i++)
            {
                AntRole role = roles[i];
                options[i] = BuildButton(list.transform, "Opcao" + i, new Vector2(0, 1),
                                         new Vector2(pad + width / 2, -(pad + i * SchoolSheet.OptionStep)),
                                         new Vector2(width, SchoolSheet.OptionHeight), "icons/ant",
                                         "", true, out images[i]); // texto vazio: sem localizador, o SchoolSheet escreve o rótulo
                labels[i] = options[i].transform.Find("Texto").GetComponent<Text>();
                labels[i].fontSize = SchoolFont;
                Image icon = options[i].transform.Find("Icone").GetComponent<Image>();
                Sprite roleArt = Setup.AntFarmSceneSetup.RoleIcon(role);
                icon.sprite = roleArt != null ? roleArt : Load("icons/ant");
                icon.color = roleArt != null ? Color.white : AntSwarmView.RoleColor(role);
            }
            list.gameObject.SetActive(false);
            SetObject(so, "_roleList", list.rectTransform);
            SetArray(so, "_roleOptions", options);
            SetArray(so, "_roleImages", images);
            SetArray(so, "_roleLabels", labels);
        }

        /// <summary>Seletor de classe com ícone, rótulo menor e seta de lista.</summary>
        static Button SchoolRoleButton(Transform parent, string name)
        {
            Button button = BuildButton(parent, name, new Vector2(0, 1), Vector2.zero, new Vector2(SchoolRoleWidth, SchoolRowHeight),
                                        "icons/ant", "", true, out Image image);
            Fixed(button.gameObject, SchoolRoleWidth, SchoolRowHeight);
            DropdownArrow(image);
            Text label = button.transform.Find("Texto").GetComponent<Text>();
            label.fontSize = SchoolFont;
            label.rectTransform.offsetMax = new Vector2(-34, 0);
            return button;
        }

        static Button SchoolIconButton(Transform parent, string name, string icon)
        {
            Button button = BuildSmallIconButton(parent, name, icon, Vector2.zero);
            Fixed(button.gameObject, SchoolSmallButton, SchoolRowHeight);
            return button;
        }

        /// <summary>Texto de uma linha no layout; largura 0 deixa a largura livre (o chamador dá o flexibleWidth).</summary>
        static Text SchoolText(Transform parent, string name, int size, Color color, TextAnchor alignment, float width, string label = "")
        {
            Text text = BuildText(parent, name, label, TextSmall, color, alignment);
            text.fontSize = size;
            var element = text.gameObject.AddComponent<LayoutElement>();
            if (width > 0)
                element.minWidth = element.preferredWidth = width;
            element.minHeight = element.preferredHeight = size == SchoolFont ? SchoolRowHeight : 16;
            return text;
        }
    }
}
