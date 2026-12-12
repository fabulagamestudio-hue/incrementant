using Fabula.Incrementant.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.EditorTools.UI
{
    /// <summary>
    /// Botões de sandbox do Aprendiz (REQ-189) logo abaixo do cartão de nutrientes, no vão até o menu Colônia: +100 NUTRIENTES
    /// numa linha; CUPINS e BICHO-PAU (invocar o ataque) lado a lado; CHUVA e TEMPESTADE (chamar) lado a lado. A ação completa
    /// fica na dica do mouse (<see cref="AntFarmHud"/>). O painel nasce
    /// escondido; o <see cref="AntFarmHud"/> o liga só no Aprendiz.
    /// </summary>
    public static partial class AntFarmHudSetup
    {
        // O cartão de nutrientes vai de y -16 a -116 e o menu Colônia começa em -214: três linhas de 28 com 4 de folga cabem.
        const float SandboxTop = -120f, SandboxWidth = 380f, SandboxRowHeight = 28f, SandboxRowGap = 4f, SandboxColumnGap = 8f;

        static void BuildSandboxPanel(Transform root, SerializedObject refs)
        {
            var go = new GameObject("SandboxAprendiz", typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(root, false);
            var panel = (RectTransform)go.transform;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0, 1);
            panel.anchoredPosition = new Vector2(16, SandboxTop);
            panel.sizeDelta = new Vector2(SandboxWidth, 3 * SandboxRowHeight + 2 * SandboxRowGap);

            float half = (SandboxWidth - SandboxColumnGap) * 0.5f;
            SetObject(refs, "_sandboxNutrientsButton", BuildSandboxButton(panel, "MaisNutrientes", 0, 0, SandboxWidth, "icons/nutrient", "+100 NUTRIENTES"));
            SetObject(refs, "_sandboxTermitesButton", BuildSandboxButton(panel, "InvocarCupins", 1, 0, half, null, "CUPINS"));
            SetObject(refs, "_sandboxStickInsectButton", BuildSandboxButton(panel, "InvocarBichoPau", 1, half + SandboxColumnGap, half, null, "BICHO-PAU"));
            SetObject(refs, "_sandboxRainButton", BuildSandboxButton(panel, "ChamarChuva", 2, 0, half, null, "CHUVA"));
            SetObject(refs, "_sandboxStormButton", BuildSandboxButton(panel, "ChamarTempestade", 2, half + SandboxColumnGap, half, null, "TEMPESTADE"));

            go.SetActive(false);
            SetObject(refs, "_sandboxPanel", go);
        }

        /// <summary>Botão baixo do kit (sprites de botão normal/pressionado/desabilitado), ícone pequeno opcional e texto numa linha.</summary>
        static Button BuildSandboxButton(RectTransform panel, string name, int row, float x, float width, string icon, string label)
        {
            Image image = BuildSprite(panel, name, "buttons/button_normal", new Vector2(0, 1), new Vector2(0, 1),
                                      new Vector2(x, -row * (SandboxRowHeight + SandboxRowGap)), new Vector2(width, SandboxRowHeight));
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState { pressedSprite = Load("buttons/button_pressed"), disabledSprite = Load("buttons/button_disabled") };

            // Meia largura não cabe ícone e rótulo (o inglês é o mais longo): só a linha inteira leva ícone.
            if (icon != null)
            {
                Image iconImage = BuildSprite(image.transform, "Icone", icon, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                                              new Vector2(8, 0), new Vector2(20, 20));
                iconImage.type = Image.Type.Simple;
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
            }
            Text text = BuildText(image.transform, "Texto", label, TextSmall, Ink, TextAnchor.MiddleCenter);
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(icon != null ? 32 : 6, 0);
            rect.offsetMax = new Vector2(-6, 0);
            return button;
        }
    }
}
