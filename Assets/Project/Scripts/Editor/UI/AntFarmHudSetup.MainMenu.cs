using System.Linq;
using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.EditorTools.Setup;
using Fabula.Incrementant.Menu;
using Fabula.Incrementant.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Fabula.Incrementant.EditorTools.UI
{
    // Menu principal (referência: o print do menu no pedido do REQ do menu). Parcial do montador do HUD para reaproveitar os
    // primitivos de uGUI (painéis, botões do kit, tela de configurações); a cena e o que há nela é montado aqui.
    public static partial class AntFarmHudSetup
    {
        public const string MenuScenePath = "Assets/Project/Scenes/MainMenu.unity";
        const string MenuName = "MenuPrincipal";
        const string LogoPath = "Assets/Project/Art/UI/Logo_Fabula_branco.png";
        const string GameLogoPath = "Assets/Project/Art/UI/logoIncrementant.png";
        /// <summary>Retratos da escolha de dificuldade (640x360, <c>Art/UI/Difficulty/Source~/difficulty_portraits.py</c>).</summary>
        const string DifficultyArtFolder = "Assets/Project/Art/UI/Difficulty/";

        /// <summary>Semente do mapa de fundo do menu: fixa, para o fundo ser sempre o mesmo.</summary>
        const int MenuSeed = 1234;

        static readonly Color MenuGold = new Color(0.91f, 0.64f, 0.23f);
        static readonly Color MenuTitle = new Color(1f, 0.69f, 0.12f);
        static readonly Color MenuTitleOutline = new Color(0.42f, 0.2f, 0.03f);
        static readonly Color MenuFooter = new Color(0.78f, 0.66f, 0.47f);
        static readonly Color MenuLocked = new Color(0.45f, 0.45f, 0.47f);

        [MenuItem("Incrementant/Setup/Criar cena MainMenu")]
        public static void CreateMainMenuScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Scene scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath) != null
                ? EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            AntFarmGame game = AntFarmSceneSetup.BuildWorld(scene);
            ConfigureShowcase(game);
            BuildMainMenu(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, MenuScenePath);
            EnsureMenuInBuildSettings();
            Debug.Log($"[AntFarmHudSetup] Cena do menu principal pronta em {MenuScenePath}.");
        }

        /// <summary>Liga a vitrine: mapa fixo, sem ataques de cupins e sem a morte das formigas (só a colônia trabalhando).</summary>
        static void ConfigureShowcase(AntFarmGame game)
        {
            var so = new SerializedObject(game);
            so.FindProperty("_showcase").boolValue = true;
            so.FindProperty("_mapSource").enumValueIndex = (int)MapSource.Procedural;
            so.FindProperty("_randomizeSeed").boolValue = false;
            so.FindProperty("_seed").intValue = MenuSeed;
            so.FindProperty("_termiteRaids").boolValue = false;
            so.FindProperty("_showDebugHud").boolValue = false;
            so.FindProperty("_showcaseHalfHeight").floatValue = 76f;
            so.FindProperty("_showcaseNestOnScreen").vector2Value = new Vector2(0.70f, 0.45f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Menu principal logo depois do splash (ou primeiro, sem ele) no build; a partida e a cena de template seguem na ordem em que já estavam.</summary>
        static void EnsureMenuInBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != MenuScenePath).ToList();
            // O splash, quando existe, continua sendo a primeira cena; o menu vem logo depois.
            int first = scenes.Count > 0 && scenes[0].path == SplashSceneSetup.ScenePath ? 1 : 0;
            scenes.Insert(first, new EditorBuildSettingsScene(MenuScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static void BuildMainMenu(Scene scene)
        {
            PrepareAssets();

            foreach (GameObject old in scene.GetRootGameObjects().Where(g => g.name == MenuName).ToArray())
                Object.DestroyImmediate(old);

            var canvasObject = new GameObject(MenuName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(canvasObject, scene);
            canvasObject.layer = LayerMask.NameToLayer("UI");
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            // Casa a altura: a coluna de botões é ancorada no topo e vai até y ~1040, então em tela larga (21:9, 32:9) a altura
            // do canvas não pode encolher (com 0,5 ela encolhe e o rodapé sai da tela). Só a largura cresce.
            scaler.matchWidthOrHeight = 1f;
            EnsureEventSystem(scene);

            AddSceneMusic(canvasObject, MenuMusicPath);
            var menu = canvasObject.AddComponent<MainMenu>();
            var refs = new SerializedObject(menu);
            Transform root = canvasObject.transform;

            // --- logotipo do jogo (esquerda, abaixo da superfície)
            // PNG 3:1 no lugar do texto; preserveAspect mantém a proporção dentro do retângulo.
            Image title = new GameObject("Titulo", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            title.gameObject.layer = LayerMask.NameToLayer("UI");
            title.transform.SetParent(root, false);
            title.sprite = LoadLogo(GameLogoPath);
            title.preserveAspect = true;
            title.raycastTarget = false;
            Place(title.rectTransform, new Vector2(132, -330), new Vector2(600, 200));

            // --- coluna de botões
            var column = new GameObject("Botoes", typeof(RectTransform));
            column.layer = LayerMask.NameToLayer("UI");
            column.transform.SetParent(root, false);
            Stretch((RectTransform)column.transform);

            const float x = 140f, width = 503f, height = 48f, firstY = 656f, step = 74f;
            Button newGame = BuildMenuButton(column.transform, "IniciarNovaColonia", "decor/seedling", "INICIAR NOVA COLÔNIA",
                                             MenuButtonStyle.Primary, x, firstY, width, height, 38f, true, out _, out _);
            Button cont = BuildMenuButton(column.transform, "Continuar", "icons/lock", "CONTINUAR",
                                          MenuButtonStyle.Normal, x, firstY + step, width, height, 30f, false,
                                          out Image continueIcon, out Text continueLabel);
            Button settingsButton = BuildMenuButton(column.transform, "Configuracoes", "icons/gear", "CONFIGURAÇÕES",
                                                    MenuButtonStyle.Normal, x, firstY + step * 2, width, height, 36f, true, out _, out _);
            Button about = BuildMenuButton(column.transform, "SobreOJogo", "icons/leaf", "SOBRE O JOGO",
                                           MenuButtonStyle.Normal, x, firstY + step * 3, width, height, 36f, true, out _, out _);
            Button quit = BuildMenuButton(column.transform, "Sair", "icons/arrow_left", "SAIR",
                                          MenuButtonStyle.Normal, x, firstY + step * 4, width, height, 30f, true, out _, out _);

            Text footer = MenuText(column.transform, "Rodape", "", 16, MenuFooter, TextAnchor.UpperLeft);
            Place(footer.rectTransform, new Vector2(142, -1018), new Vector2(700, 24));

            // --- logo da Fábula (canto inferior direito): o logotipo oficial em branco, com fundo transparente
            Sprite logoSprite = LoadLogo(LogoPath);
            var logo = new GameObject("LogoFabula", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            logo.gameObject.layer = LayerMask.NameToLayer("UI");
            logo.transform.SetParent(root, false);
            logo.sprite = logoSprite;
            logo.preserveAspect = true;
            logo.raycastTarget = false;
            var logoRect = logo.rectTransform;
            logoRect.anchorMin = logoRect.anchorMax = logoRect.pivot = new Vector2(1, 0);
            logoRect.anchoredPosition = new Vector2(-48, 40);
            logoRect.sizeDelta = new Vector2(330, 146);

            // --- troca rápida de idioma (canto superior direito); o nome do idioma atual é escrito pelo MainMenu
            Button language = BuildMenuButton(root, "Idioma", "icons/leaf", "", MenuButtonStyle.Normal, 1920 - 48 - 280, 64, 280, 48, 30f, true,
                                              out _, out Text languageLabel);
            languageLabel.alignment = TextAnchor.MiddleCenter;
            // Canto superior direito de verdade: com o canvas mais largo que 1920 a posição absoluta ficaria no meio da tela.
            var languageRect = (RectTransform)language.transform;
            languageRect.anchorMin = languageRect.anchorMax = new Vector2(1, 1);
            languageRect.pivot = new Vector2(1, 0.5f);
            languageRect.anchoredPosition = new Vector2(-48, -64);

            // --- configurações (a mesma tela do menu do ESC) e sobre o jogo, cada uma com o fundo escurecido atrás
            SettingsScreen settings = BuildSettingsScreen(root);
            AddDimmer(settings.transform);
            GameObject aboutPanel = BuildAboutPanel(root, out Button aboutClose);
            GameObject difficultyPanel = BuildDifficultyPanel(root, out Button apprentice, out Button easy, out Button normal, out Button hard, out Button difficultyBack,
                                                               out Button[] difficultyInfo, out GameObject[] difficultyInfoPanels, out Button[] difficultyInfoBack);
            GameObject tutorialPanel = BuildTutorialChoicePanel(root, out Button playTutorial, out Button skipTutorial, out Button tutorialBack);

            SetObject(refs, "_buttonsPanel", column);
            SetObject(refs, "_newGame", newGame);
            SetObject(refs, "_continue", cont);
            SetObject(refs, "_settingsButton", settingsButton);
            SetObject(refs, "_about", about);
            SetObject(refs, "_quit", quit);
            SetText(refs, "_footer", footer);
            SetObject(refs, "_language", language);
            SetText(refs, "_languageLabel", languageLabel);
            SetObject(refs, "_continueIcon", continueIcon);
            SetText(refs, "_continueLabel", continueLabel);
            SetObject(refs, "_continueUnlockedIcon", Load("icons/play"));
            SetObject(refs, "_continueLockedIcon", Load("icons/lock"));
            SetObject(refs, "_settings", settings);
            SetObject(refs, "_aboutPanel", aboutPanel);
            SetObject(refs, "_aboutClose", aboutClose);
            SetObject(refs, "_tutorialPanel", tutorialPanel);
            SetObject(refs, "_playTutorial", playTutorial);
            SetObject(refs, "_skipTutorial", skipTutorial);
            SetObject(refs, "_tutorialBack", tutorialBack);
            SetObject(refs, "_difficultyPanel", difficultyPanel);
            SetObject(refs, "_apprentice", apprentice);
            SetObject(refs, "_easy", easy);
            SetObject(refs, "_normal", normal);
            SetObject(refs, "_hard", hard);
            SetObject(refs, "_difficultyBack", difficultyBack);
            SetArray(refs, "_difficultyInfo", difficultyInfo);
            SetArray(refs, "_difficultyInfoPanels", difficultyInfoPanels);
            SetArray(refs, "_difficultyInfoBack", difficultyInfoBack);
            refs.FindProperty("_gameScene").stringValue = GameLaunch.GameSceneName;
            refs.ApplyModifiedPropertiesWithoutUndo();
        }

        enum MenuButtonStyle { Primary, Normal }

        /// <summary>
        /// Botão do menu: o sprite 9-slice do kit (verde para a ação principal, creme para o resto), o ícone à esquerda e o texto
        /// logo depois. Quando não está interativo, o sprite e o texto passam para o estado desativado (cinza).
        /// </summary>
        static Button BuildMenuButton(Transform parent, string name, string icon, string label, MenuButtonStyle style,
                                      float x, float y, float width, float height, float iconSize, bool interactable,
                                      out Image iconImage, out Text text)
        {
            string key = style == MenuButtonStyle.Primary ? "buttons/button_action" : "buttons/button_normal";
            Image image = BuildSprite(parent, name, key, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(width, height));
            image.pixelsPerUnitMultiplier = 0.6f; // moldura mais grossa que a do HUD: o botão do menu é maior
            image.rectTransform.pivot = new Vector2(0, 0.5f);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                pressedSprite = Load("buttons/button_pressed"),
                highlightedSprite = style == MenuButtonStyle.Normal ? Load("buttons/button_focus") : null,
                selectedSprite = null,
                disabledSprite = Load("buttons/button_disabled"),
            };

            iconImage = BuildSprite(image.transform, "Icone", icon, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                                          new Vector2(18, 0), new Vector2(iconSize, iconSize));
            iconImage.type = Image.Type.Simple;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            iconImage.rectTransform.pivot = new Vector2(0, 0.5f);

            bool primary = style == MenuButtonStyle.Primary;
            text = MenuText(image.transform, "Texto", label, 16, primary ? Color.white : Ink, TextAnchor.MiddleLeft);
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(18 + iconSize + 16, 0);
            rect.offsetMax = new Vector2(-12, 0);
            if (primary)
                text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
            // Desativado (Continuar sem save): a cena guarda o visual de bloqueado e o MainMenu liga ao achar um save.
            button.interactable = interactable;
            if (!interactable)
                text.color = MenuLocked;
            return button;
        }

        /// <summary>Fundo escuro de tela cheia atrás de um painel central (filho do painel, desenhado primeiro).</summary>
        static void AddDimmer(Transform panel)
        {
            Image dim = BuildPlain(panel, "Escurecer", new Color(0.05f, 0.03f, 0.02f, 0.7f));
            dim.raycastTarget = true;
            var rect = dim.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(6000, 4000);
            rect.SetAsFirstSibling();
        }

        static GameObject BuildAboutPanel(Transform parent, out Button close)
        {
            const float width = 860f, height = 560f;
            Image panel = BuildPanelWithHeader(parent, "SobreOJogo", new Vector2(0.5f, 0.5f), Vector2.zero,
                                               new Vector2(width, height), "SOBRE O JOGO");
            panel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            Transform t = panel.transform;

            // Textos com quebra de linha e margem lateral: sem isso a frase mais longa (e a versão en) vaza pela moldura.
            const float textWidth = width - 2 * 72f;
            Text name = BuildText(t, "Nome", "INCREMENTANT", TextLarge, Ink, TextAnchor.UpperCenter);
            Place(name.rectTransform, new Vector2(0, -92), new Vector2(textWidth, 48));
            Text tagline = BuildText(t, "Frase", "Um formigueiro que cresce pelo que você cava.", TextSmall, Ink, TextAnchor.UpperCenter);
            tagline.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(tagline.rectTransform, new Vector2(0, -150), new Vector2(textWidth, 56));
            Text body = BuildText(t, "Texto",
                                  "Marque onde cavar e o que cada sala vai ser. As formigas fazem o resto.",
                                  TextSmall, Ink, TextAnchor.UpperCenter);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.6f;
            Place(body.rectTransform, new Vector2(0, -214), new Vector2(textWidth, 240));

            close = BuildButton(t, "Voltar", new Vector2(0.5f, 1), new Vector2(0, -(height - 84)), new Vector2(300, 48),
                                "icons/arrow_left", "VOLTAR", true, out Image closeImage);
            closeImage.sprite = Load("buttons/button_action");
            AddDimmer(t);
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        /// <summary>
        /// Escolha do Novo jogo (pedido de 2026-12-10): jogar o tutorial, que começa a colônia do zero, ou pulá-lo e abrir a
        /// colônia padrão. Fundo escurecido como o Sobre o jogo; ESC ou Voltar devolvem a coluna de botões.
        /// </summary>
        static GameObject BuildTutorialChoicePanel(Transform parent, out Button play, out Button skip, out Button back)
        {
            const float width = 760f, height = 420f;
            Image panel = BuildPanelWithHeader(parent, "EscolhaTutorial", new Vector2(0.5f, 0.5f), Vector2.zero,
                                               new Vector2(width, height), "NOVA COLÔNIA");
            panel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            Transform t = panel.transform;

            Text ask = BuildText(t, "Pergunta", "Quer aprender o básico antes de começar?", TextSmall, Ink, TextAnchor.UpperCenter);
            Place(ask.rectTransform, new Vector2(0, -92), new Vector2(width, 28));
            Text hint = BuildText(t, "Dica", "O tutorial começa a colônia do zero.", TextSmall, Ink, TextAnchor.UpperCenter);
            Place(hint.rectTransform, new Vector2(0, -132), new Vector2(width, 28));

            play = BuildButton(t, "JogarTutorial", new Vector2(0.5f, 1), new Vector2(0, -188), new Vector2(420, 48),
                               "decor/seedling", "JOGAR TUTORIAL", true, out Image playImage);
            playImage.sprite = Load("buttons/button_action");
            skip = BuildButton(t, "PularTutorial", new Vector2(0.5f, 1), new Vector2(0, -252), new Vector2(420, 48),
                               "icons/play", "PULAR TUTORIAL", true, out _);
            back = BuildButton(t, "Voltar", new Vector2(0.5f, 1), new Vector2(0, -(height - 84)), new Vector2(300, 48),
                               "icons/arrow_left", "VOLTAR", true, out _);
            AddDimmer(t);
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        /// <summary>
        /// Escolha da dificuldade do Novo jogo (pedido de 2026-12-10), antes da pergunta do tutorial: quatro cartões clicáveis com
        /// retrato, nome e o que o jogador encontra. Ovo = Aprendiz (sandbox, pedido de 2026-12-11), larva = Fácil, rainha = Normal e
        /// bicho-pau = Difícil. Cada cartão tem um botão "I" no canto superior esquerdo que abre a diferença daquele modo para o
        /// Normal (pedido de 2026-12-11; o selo MODO PREVISTO do Normal saiu no mesmo pedido). Fundo escurecido como o Sobre o
        /// jogo; ESC ou Voltar devolvem a coluna de botões.
        /// </summary>
        static GameObject BuildDifficultyPanel(Transform parent, out Button apprentice, out Button easy, out Button normal, out Button hard, out Button back,
                                               out Button[] infoButtons, out GameObject[] infoPanels, out Button[] infoCloses)
        {
            const float width = 1760f, height = 760f, cardWidth = 400f, gap = 24f;
            Image panel = BuildPanelWithHeader(parent, "EscolhaDificuldade", new Vector2(0.5f, 0.5f), Vector2.zero,
                                               new Vector2(width, height), "NOVA COLÔNIA");
            panel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            Transform t = panel.transform;

            Text ask = BuildText(t, "Pergunta", "Escolha a dificuldade da colônia.", TextSmall, Ink, TextAnchor.UpperCenter);
            Place(ask.rectTransform, new Vector2(0, -92), new Vector2(width, 28));

            infoButtons = new Button[4];
            float left = (width - 4 * cardWidth - 3 * gap) / 2f;
            apprentice = BuildDifficultyCard(t, "Aprendiz", left, "Apprentice", "APRENDIZ",
                                             "Sem restrições: nenhum ataque, produção instantânea e todas as evoluções já compradas para experimentar.",
                                             out infoButtons[0]);
            left += cardWidth + gap;
            easy = BuildDifficultyCard(t, "Facil", left, "Easy", "FÁCIL",
                                       "Ataques mais espaçados e com metade dos cupins; produção mais rápida e rendendo o dobro.",
                                       out infoButtons[1]);
            normal = BuildDifficultyCard(t, "Normal", left + cardWidth + gap, "Normal", "NORMAL",
                                         "Ataques e produção no ritmo padrão.", out infoButtons[2]);
            hard = BuildDifficultyCard(t, "Dificil", left + 2 * (cardWidth + gap), "Hard", "DIFÍCIL",
                                       "Ataques duas vezes mais frequentes, com o dobro de cupins, e produção mais lenta.",
                                       out infoButtons[3]);

            back = BuildButton(t, "Voltar", new Vector2(0.5f, 1), new Vector2(0, -(height - 84)), new Vector2(300, 48),
                               "icons/arrow_left", "VOLTAR", true, out _);
            AddDimmer(t);

            // Diferenças para o Normal (+ e - na velocidade, no intervalo e na quantidade; o que é igual ao Normal não aparece, pedido de 2026-12-11). Os valores
            // saem de GameDifficultyScales: produção ÷1,5 = +50% de velocidade, ×1,5 = -33%. Verde ajuda o jogador, vermelho atrapalha.
            infoPanels = new GameObject[4];
            infoCloses = new Button[4];
            infoPanels[0] = BuildDifficultyInfo(t, "InfoAprendiz", "APRENDIZ", "Diferenças para o modo Normal.", new[]
            {
                Row("Intervalo entre ataques", "SEM ATAQUES", 1),
                Row("Cupins por ataque", "SEM ATAQUES", 1),
                Row("Velocidade da produção", "INSTANTÂNEA", 1),
                Row("Velocidade das oficinas", "INSTANTÂNEA", 1),
                Row("Velocidade de escavação", "INSTANTÂNEA", 1),
                Row("Exige sala pronta", "NÃO", 1),
                Row("Dedo arrasta e muda de tamanho", "SIM", 1),
                Row("Dedo quebra qualquer bloco", "SIM", 1),
                Row("Evoluções já compradas", "TODAS", 1),
                Row("Oficinas já construídas", "SIM", 1),
                Row("Botões de sandbox", "SIM", 1),
            }, out infoCloses[0]);
            infoPanels[1] = BuildDifficultyInfo(t, "InfoFacil", "FÁCIL", "Diferenças para o modo Normal.", new[]
            {
                Row("Intervalo entre ataques", "+50%", 1),
                Row("Cupins por ataque", "-50%", 1),
                Row("Velocidade da produção", "+50%", 1),
                Row("Velocidade das oficinas", "+50%", 1),
                Row("Rendimento das conversões", "+100%", 1),
                Row("Exige sala pronta", "NÃO", 1),
                Row("Dedo arrasta e muda de tamanho", "SIM", 1),
            }, out infoCloses[1]);
            infoPanels[2] = BuildDifficultyInfo(t, "InfoNormal", "NORMAL", "Modo de referência: os outros são comparados com ele.",
                                                new (string, string, int)[0], out infoCloses[2]);
            infoPanels[3] = BuildDifficultyInfo(t, "InfoDificil", "DIFÍCIL", "Diferenças para o modo Normal.", new[]
            {
                Row("Intervalo entre ataques", "-50%", -1),
                Row("Cupins por ataque", "+100%", -1),
                Row("Velocidade da produção", "-33%", -1),
            }, out infoCloses[3]);

            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        /// <summary>Verde: a diferença ajuda o jogador. Vermelho: atrapalha. Escuros o bastante para o papel creme do painel.</summary>
        static readonly Color InfoGood = new Color(0.18f, 0.45f, 0.10f);
        static readonly Color InfoBad = new Color(0.68f, 0.14f, 0.08f);

        static (string label, string value, int tone) Row(string label, string value, int tone) => (label, value, tone);

        /// <summary>
        /// Painel de diferenças de um modo (aberto pelo "I" do cartão), sobre os cartões e com o próprio fundo escurecido: uma
        /// linha por item, rótulo à esquerda e valor à direita. Começa desligado; o MainMenu abre e fecha.
        /// </summary>
        static GameObject BuildDifficultyInfo(Transform parent, string name, string title, string subtitle,
                                              (string label, string value, int tone)[] rows, out Button close)
        {
            const float width = 1000f, rowHeight = 40f, top = 150f, margin = 56f;
            float height = top + rows.Length * rowHeight + 120f;
            Image panel = BuildPanelWithHeader(parent, name, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height), title);
            panel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            Transform t = panel.transform;

            Text sub = BuildText(t, "Subtitulo", subtitle, TextSmall, Ink, TextAnchor.UpperCenter);
            Place(sub.rectTransform, new Vector2(0, -92), new Vector2(width, 28));

            for (int i = 0; i < rows.Length; i++)
            {
                float y = -(top + i * rowHeight);
                Text label = BuildText(t, $"Rotulo{i}", rows[i].label, TextSmall, Ink, TextAnchor.MiddleLeft);
                Place(label.rectTransform, new Vector2(margin, y), new Vector2(width * 0.62f, rowHeight));
                Color tone = rows[i].tone > 0 ? InfoGood : rows[i].tone < 0 ? InfoBad : Ink;
                Text value = BuildText(t, $"Valor{i}", rows[i].value, TextSmall, tone, TextAnchor.MiddleRight);
                Place(value.rectTransform, new Vector2(width * 0.62f, y), new Vector2(width * 0.38f - margin, rowHeight));
            }

            close = BuildButton(t, "Voltar", new Vector2(0.5f, 1), new Vector2(0, -(height - 84)), new Vector2(300, 48),
                                "icons/arrow_left", "VOLTAR", true, out Image closeImage);
            closeImage.sprite = Load("buttons/button_action");
            AddDimmer(t);
            panel.gameObject.SetActive(false);
            return panel.gameObject;
        }

        /// <summary>
        /// Cartão de uma dificuldade: o cartão inteiro é o botão (creme, destaque ao passar o mouse). O "I" do canto superior
        /// esquerdo é um botão filho, sobre o retrato, que recebe o clique antes do cartão.
        /// </summary>
        static Button BuildDifficultyCard(Transform panel, string name, float x, string art, string title, string description,
                                          out Button info)
        {
            const float cardWidth = 400f, cardHeight = 480f;
            Image card = BuildSprite(panel, name, "buttons/button_normal", new Vector2(0, 1), new Vector2(0, 1),
                                     new Vector2(x, -136), new Vector2(cardWidth, cardHeight));
            card.pixelsPerUnitMultiplier = 0.6f; // a mesma moldura grossa dos botões do menu
            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = card;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                pressedSprite = Load("buttons/button_pressed"),
                highlightedSprite = Load("buttons/button_focus"),
                disabledSprite = Load("buttons/button_disabled"),
            };
            Transform c = card.transform;

            var portrait = new GameObject("Imagem", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            portrait.gameObject.layer = LayerMask.NameToLayer("UI");
            portrait.transform.SetParent(c, false);
            portrait.sprite = LoadLogo(DifficultyArtFolder + art + ".png");
            portrait.raycastTarget = false;
            Place(portrait.rectTransform, new Vector2(24, -24), new Vector2(cardWidth - 48, (cardWidth - 48) * 9f / 16f));

            Text titleText = BuildText(c, "Titulo", title, TextLarge, Ink, TextAnchor.UpperCenter);
            Place(titleText.rectTransform, new Vector2(0, -238), new Vector2(cardWidth, 36));
            Text body = BuildText(c, "Descricao", description, TextSmall, Ink, TextAnchor.UpperCenter);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.4f;
            Place(body.rectTransform, new Vector2(28, -290), new Vector2(cardWidth - 56, 120));

            // "I" de informação: botão verde (o mesmo do Voltar dos painéis) sobre o canto do retrato.
            Image infoImage = BuildSprite(c, "Info", "buttons/button_action", new Vector2(0, 1), new Vector2(0, 1),
                                          new Vector2(12, -12), new Vector2(52, 52));
            infoImage.pixelsPerUnitMultiplier = 1.5f; // moldura fina: o botão é pequeno
            info = infoImage.gameObject.AddComponent<Button>();
            info.targetGraphic = infoImage;
            info.transition = Selectable.Transition.SpriteSwap;
            info.spriteState = new SpriteState { pressedSprite = Load("buttons/button_pressed") };
            Text infoLabel = BuildText(infoImage.transform, "Texto", "I", TextMedium, Color.white, TextAnchor.MiddleCenter);
            var infoRect = infoLabel.rectTransform;
            infoRect.anchorMin = Vector2.zero;
            infoRect.anchorMax = Vector2.one;
            infoRect.offsetMin = infoRect.offsetMax = Vector2.zero;
            infoLabel.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
            return button;
        }

        /// <summary>Logotipo (da Fábula ou do jogo, PNGs em Art/UI), importado como sprite.</summary>
        static Sprite LoadLogo(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
                (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                Debug.LogError($"[AntFarmHudSetup] Logo ausente: {path}");
            return sprite;
        }


        /// <summary>Texto do menu principal: a mesma fonte do HUD (Press Start 2P, só múltiplos de 8 saem com pixels inteiros).</summary>
        static Text MenuText(Transform parent, string name, string content, int size, Color color, TextAnchor alignment)
        {
            Text text = BuildText(parent, name, content, TextSmall, color, alignment);
            text.fontSize = size;
            return text;
        }
    }
}
