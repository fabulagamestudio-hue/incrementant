using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.EditorTools.Localization;
using Fabula.Incrementant.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.EditorTools.UI
{
    /// <summary>
    /// Escolhas da fundição e da forja na ficha da sala (REQ-229): bloco em layout vertical logo abaixo da área, com o título,
    /// uma linha por <see cref="WorkshopSheet.Lines"/> (rótulo em cima e os botões dividindo a largura) e o texto do que a escolha faz. A ficha
    /// liga as linhas do ambiente. Ver <see cref="WorkshopSheet"/>.
    /// </summary>
    public static partial class AntFarmHudSetup
    {
        const float WorkshopOptionHeight = 40f;

        static WorkshopSheet BuildWorkshopSheet(Transform sheet, AntFarmGame game)
        {
            var block = new GameObject("Producao", typeof(RectTransform), typeof(VerticalLayoutGroup));
            block.layer = LayerMask.NameToLayer("UI");
            block.transform.SetParent(sheet, false);
            var layout = block.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 8;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var workshop = block.AddComponent<WorkshopSheet>();
            var so = new SerializedObject(workshop);
            SetObject(so, "_game", game);
            SetObject(so, "_buttonIdle", Load("buttons/button_normal"));
            SetObject(so, "_buttonActive", Load("buttons/button_focus"));

            Image rule = BuildPlain(block.transform, "Filete", QueenRule);
            rule.gameObject.AddComponent<LayoutElement>().minHeight = 2;
            Text title = SheetText(block.transform, "Titulo", 12, InkSoft, LocalizationCatalog.Pt("room.sheet.smelter.title"));
            SetText(so, "_title", title);

            int n = WorkshopSheet.Options;
            var rows = new GameObject[WorkshopSheet.Lines];
            var options = new Button[n];
            var images = new Image[n];
            for (int line = 0; line < WorkshopSheet.Lines; line++)
            {
                // Rótulo em cima e os botões embaixo, dividindo a largura da ficha.
                var group = new GameObject("Linha" + line, typeof(RectTransform), typeof(VerticalLayoutGroup));
                group.layer = LayerMask.NameToLayer("UI");
                group.transform.SetParent(block.transform, false);
                var groupLayout = group.GetComponent<VerticalLayoutGroup>();
                groupLayout.spacing = 4;
                groupLayout.childControlWidth = groupLayout.childControlHeight = true;
                groupLayout.childForceExpandWidth = true;
                groupLayout.childForceExpandHeight = false;
                SheetText(group.transform, "Rotulo", 12, InkSoft, LocalizationCatalog.Pt(WorkshopSheet.LineKey(line)));
                RectTransform row = BuildRow(group.transform, "Botoes", 6);
                int count = WorkshopSheet.LineCount(line);
                for (int column = 0; column < count; column++)
                {
                    int i = WorkshopSheet.LineStart(line) + column;
                    options[i] = BuildButton(row, "Opcao" + column, new Vector2(0, 1), Vector2.zero, new Vector2(100, WorkshopOptionHeight),
                                             "icons/play", LocalizationCatalog.Pt(WorkshopSheet.OptionKey(line, column)), true, out images[i]);
                    // Sem ícone: o rótulo ocupa o botão inteiro, centrado.
                    Object.DestroyImmediate(options[i].transform.Find("Icone").gameObject);
                    Text optionLabel = options[i].transform.Find("Texto").GetComponent<Text>();
                    optionLabel.alignment = TextAnchor.MiddleCenter;
                    optionLabel.rectTransform.offsetMin = new Vector2(6, 0);
                    optionLabel.rectTransform.offsetMax = new Vector2(-6, 0);
                    optionLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
                    optionLabel.verticalOverflow = VerticalWrapMode.Truncate;
                    optionLabel.resizeTextForBestFit = true;
                    optionLabel.resizeTextMinSize = 10;
                    optionLabel.resizeTextMaxSize = 12;
                    var element = options[i].gameObject.AddComponent<LayoutElement>();
                    element.minHeight = element.preferredHeight = WorkshopOptionHeight;
                    element.flexibleWidth = 1;
                }
                // Um botão só (pedra em areia) fica com metade da largura.
                if (count == 1)
                {
                    var spacer = new GameObject("Folga", typeof(RectTransform), typeof(LayoutElement));
                    spacer.transform.SetParent(row, false);
                    spacer.GetComponent<LayoutElement>().flexibleWidth = 1;
                }
                rows[line] = group;
                group.SetActive(!WorkshopSheet.ForgeLine(line));
            }

            Text choice = SheetText(block.transform, "Escolha", 12, InkSoft);
            SetText(so, "_choice", choice);
            SetArray(so, "_lineRows", rows);
            SetArray(so, "_options", options);
            SetArray(so, "_optionImages", images);
            so.ApplyModifiedPropertiesWithoutUndo();
            block.SetActive(false);
            return workshop;
        }
    }
}
