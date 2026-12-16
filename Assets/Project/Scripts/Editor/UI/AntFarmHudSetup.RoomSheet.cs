using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.EditorTools.Localization;
using Fabula.Incrementant.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.EditorTools.UI
{
    /// <summary>
    /// Ficha da sala (REQ-206 etapa 7): painel à direita, abaixo do cartão da rainha, que cresce com o conteúdo
    /// (layout vertical). Na escola, traz os pedidos da Escola (<see cref="BuildSchoolSheet"/>); na fundição e na forja, as escolhas da
    /// produção (<see cref="BuildWorkshopSheet"/>). Ver <see cref="RoomSheet"/>.
    /// </summary>
    public static partial class AntFarmHudSetup
    {
        const float RoomSheetWidth = RoomSheet.Width, RoomSheetTop = 186f, RoomSheetSealWidth = 104f;
        static readonly Vector2 RoomSheetActionSize = new Vector2(200, 40);

        static RoomSheet BuildRoomSheet(Transform root, AntFarmGame game, string[] brushIcons)
        {
            Image panel = BuildSprite(root, "FichaSala", "panels/panel_plain", new Vector2(1, 1), new Vector2(1, 1),
                                      new Vector2(-20, -RoomSheetTop), new Vector2(RoomSheetWidth, 300));
            panel.rectTransform.pivot = new Vector2(1, 1);
            var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 22, 22);
            layout.spacing = 8;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sheet = panel.gameObject.AddComponent<RoomSheet>();
            var so = new SerializedObject(sheet);
            SetObject(so, "_game", game);

            // Cabeçalho: ícone, nome, selo e fechar.
            RectTransform header = BuildRow(panel.transform, "Cabecalho", 12);
            header.gameObject.AddComponent<LayoutElement>().minHeight = 48;
            Image icon = BuildSprite(header, "Icone", "icons/nutrient", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            Fixed(icon.gameObject, 40, 40);
            Text title = BuildText(header, "Nome", "", TextSmall, Ink, TextAnchor.MiddleLeft);
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.fontSize = 14;
            title.lineSpacing = 1.4f; // nomes longos quebram em duas linhas sem encostar
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Image chip = BuildPlain(header, "Selo", Color.gray);
            Fixed(chip.gameObject, 104, 28);
            Text chipText = BuildText(chip.transform, "Texto", "", TextSmall, Color.white, TextAnchor.MiddleCenter);
            chipText.fontSize = 12;
            Stretch(chipText.rectTransform);
            Button close = BuildSmallIconButton(header, "Fechar", "icons/close", Vector2.zero);
            Fixed(close.gameObject, 48, 44);

            Text status = SheetText(panel.transform, "Status", 13, Ink);
            Text finish = SheetText(panel.transform, "Acabamento", 12, InkSoft);
            Text area = SheetText(panel.transform, "Area", 13, Ink);

            Image meter = BuildPlain(panel.transform, "BarraArea", new Color(0.23f, 0.13f, 0.07f, 0.15f));
            meter.gameObject.AddComponent<LayoutElement>().minHeight = 14;
            Image fill = BuildPlain(meter.transform, "Preenchido", Color.green);
            RectTransform fillRect = fill.rectTransform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            Text areaNote = SheetText(panel.transform, "NotaArea", 12, InkSoft);
            SchoolSheet school = BuildSchoolSheet(panel.transform, game, out SerializedObject schoolSo);
            WorkshopSheet workshop = BuildWorkshopSheet(panel.transform, game);

            Image rule = BuildPlain(panel.transform, "Filete", QueenRule);
            rule.gameObject.AddComponent<LayoutElement>().minHeight = 2;

            var rows = new GameObject[2];
            var seals = new Image[2];
            var sealTexts = new Text[2];
            var lineTexts = new Text[2];
            for (int i = 0; i < 2; i++)
            {
                RectTransform row = BuildRow(panel.transform, "Aviso" + i, 10);
                row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
                seals[i] = BuildPlain(row, "Selo", Color.gray);
                Fixed(seals[i].gameObject, RoomSheetSealWidth, 26);
                sealTexts[i] = BuildText(seals[i].transform, "Texto", "", TextSmall, Color.white, TextAnchor.MiddleCenter);
                sealTexts[i].fontSize = 11;
                Stretch(sealTexts[i].rectTransform);
                lineTexts[i] = BuildText(row, "Texto", "", TextSmall, Ink, TextAnchor.UpperLeft);
                lineTexts[i].fontSize = 13;
                lineTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                lineTexts[i].supportRichText = true;
                lineTexts[i].lineSpacing = 1.3f;
                lineTexts[i].gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                rows[i] = row.gameObject;
            }

            RectTransform actionsRow = BuildRow(panel.transform, "Botoes", 10);
            var actions = new Button[2];
            var actionLabels = new Text[2];
            for (int i = 0; i < 2; i++)
            {
                actions[i] = BuildActionButton(actionsRow, "Acao" + i, RoomSheetActionSize, 12, out actionLabels[i]);
                Fixed(actions[i].gameObject, RoomSheetActionSize.x, RoomSheetActionSize.y);
            }

            var icons = new Sprite[brushIcons.Length];
            for (int i = 0; i < brushIcons.Length; i++)
                icons[i] = brushIcons[i] != null ? Load(brushIcons[i]) : null;

            SetObject(so, "_icon", icon);
            SetText(so, "_title", title);
            SetObject(so, "_chip", chip);
            SetText(so, "_chipText", chipText);
            SetObject(so, "_close", close);
            SetText(so, "_status", status);
            SetText(so, "_finish", finish);
            SetText(so, "_area", area);
            SetObject(so, "_areaFill", fillRect);
            SetText(so, "_areaNote", areaNote);
            SetObject(so, "_rule", rule.gameObject);
            SetArray(so, "_lineRows", rows);
            SetArray(so, "_lineSeals", seals);
            SetArray(so, "_lineSealTexts", sealTexts);
            SetArray(so, "_lineTexts", lineTexts);
            SetObject(so, "_actionsRow", actionsRow.gameObject);
            SetArray(so, "_actions", actions);
            SetArray(so, "_actionLabels", actionLabels);
            SetArray(so, "_brushIcons", icons);
            SetObject(so, "_school", school);
            SetObject(so, "_workshop", workshop);
            so.ApplyModifiedPropertiesWithoutUndo();
            // Por último na ficha, para ficar por cima de avisos e botões.
            BuildSchoolRoleList(panel.transform, schoolSo);
            schoolSo.ApplyModifiedPropertiesWithoutUndo();
            panel.gameObject.SetActive(false);
            return sheet;
        }

        static RectTransform BuildRow(Transform parent, string name, float spacing)
        {
            var row = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.layer = LayerMask.NameToLayer("UI");
            row.transform.SetParent(parent, false);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            return (RectTransform)row.transform;
        }

        static void Fixed(GameObject target, float width, float height)
        {
            var element = target.AddComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = width;
            element.minHeight = element.preferredHeight = height;
        }

        static Text SheetText(Transform parent, string name, int size, Color color, string label = "")
        {
            Text text = BuildText(parent, name, label, TextSmall, color, TextAnchor.UpperLeft);
            text.fontSize = size;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.lineSpacing = 1.3f;
            return text;
        }
    }
}
