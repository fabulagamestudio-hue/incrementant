using System.Linq;
using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.EditorTools.Localization;
using Fabula.Incrementant.EditorTools.Setup;
using Fabula.Incrementant.Glossary;
using Fabula.Incrementant.Tutorial;
using Fabula.Incrementant.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Fabula.Incrementant.EditorTools.UI
{
    /// <summary>
    /// Monta o HUD da partida (referência <c>Refs de Telas/05-hud-partida.png</c>) na cena do AntFarm, com os sprites 9-slice
    /// de <c>Art/UI/Sprites</c>. Idempotente: o objeto <c>HUD</c> é descartado e recriado do zero a cada execução, então
    /// ajustes manuais dentro dele não sobrevivem; mexa no layout aqui. O canvas usa 1920x1080 de referência (`ReferenceResolution`); mude lá para escalar o HUD todo.
    /// </summary>
    public static partial class AntFarmHudSetup
    {
        const string HudName = "HUD";
        const string MenuMusicPath = "Assets/Project/Audio/Music/Music_Menu.mp3";
        const string GameMusicPath = "Assets/Project/Audio/Music/Music_Gameplay.mp3";
        // Faixas do pack sorteadas na música de vez em quando, no menu e na partida. "Lost in the Jungle" com ambiência fica
        // de fora por ser a mesma da versão sem ambiência.
        static readonly string[] ExtraMusicPaths =
        {
            "Assets/Tribal Jungle Music Free Pack/Lost in the Jungle no ambience.ogg",
            "Assets/Tribal Jungle Music Free Pack/Primal.ogg",
            "Assets/Tribal Jungle Music Free Pack/Primal Lands 32_48_Tempo_112.ogg",
            "Assets/Tribal Jungle Music Free Pack/The Jungle God Awakens.ogg",
            "Assets/Tribal Jungle Music Free Pack/Tribal Victory.ogg",
            "Assets/Tribal Jungle Music Free Pack/Loop 1 Primal Combat.ogg",
        };
        const string Sprites = UiSpriteImporter.SpritesFolder;

        // Coluna única de navegação (REQ-206 etapa 7): largura, três grupos (FERRAMENTAS, ORDENS e AMBIENTES · COLÔNIA, RAINHA
        // e EVOLUÇÃO · AVISOS) com um filete entre eles, e o X dos submenus logo à direita dela.
        const float MenuWidth = 280f, MenuEntryStep = 50f, MenuTop = 24f, MenuGroupGap = 14f;
        static readonly int[] MenuGroupStarts = { 3, 6 };
        const float MenuHeight = MenuTop + 6 * MenuEntryStep + 2 * MenuGroupGap + 42f + 22f;
        const float SubmenuX = 16f + MenuWidth + 10f;

        static float MenuEntryY(int entry)
        {
            float y = MenuTop + entry * MenuEntryStep;
            foreach (int start in MenuGroupStarts)
                if (entry >= start)
                    y += MenuGroupGap;
            return y;
        }

        static readonly Color Ink = new Color(0.23f, 0.13f, 0.07f);
        static readonly Color InkDisabled = new Color(0.36f, 0.33f, 0.30f);
        static readonly Color Cream = new Color(1f, 0.96f, 0.84f);

        // Quanto maior a resolução de referência, menor o HUD na tela. 1920x1080 deixa 1 pixel de sprite = 1 pixel em tela cheia.
        static readonly Vector2 ReferenceResolution = new Vector2(1920, 1080);

        // Press Start 2P (Art/UI/Fontes/PressStart2P) é desenhada numa grade de 8 px: só múltiplos de 8 saem com pixels
        // inteiros (16 = 2 px por pixel da fonte, 24 = 3, 32 = 4, 48 = 6). É monoespaçada: cada letra ocupa o próprio
        // tamanho de largura (16 px por letra em 16). Todo texto do HUD usa um destes tamanhos (BuildText ajusta).
        const int TextSmall = 16, TextMedium = 24, TextLarge = 32, TextTitle = 48;
        static Font _font;

        [MenuItem("Incrementant/Setup/Montar HUD da partida")]
        public static void CreateOrUpdate()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(AntFarmSceneSetup.ScenePath) == null)
            {
                Debug.LogError("[AntFarmHudSetup] Cena do AntFarm não existe: rode Incrementant/Setup/Criar cena AntFarm.");
                return;
            }
            Scene scene = EditorSceneManager.OpenScene(AntFarmSceneSetup.ScenePath, OpenSceneMode.Single);
            if (!Build(scene))
                return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, AntFarmSceneSetup.ScenePath);
            Debug.Log("[AntFarmHudSetup] HUD montado na cena do AntFarm.");
        }

        /// <summary>
        /// Põe no objeto o <see cref="SceneMusic"/> com a faixa da cena e as extras do sorteio (o crossfade entre cenas é do
        /// <see cref="MusicPlayer"/>).
        /// </summary>
        static void AddSceneMusic(GameObject target, string clipPath)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            if (clip == null)
                Debug.LogError($"[AntFarmHudSetup] Música ausente: {clipPath}");
            var music = new SerializedObject(target.AddComponent<SceneMusic>());
            music.FindProperty("_track").objectReferenceValue = clip;
            AssignExtraMusic(music);
            music.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Preenche <c>_extraTracks</c> com <see cref="ExtraMusicPaths"/>, importadas em Streaming para não descomprimir faixas longas na memória.</summary>
        static void AssignExtraMusic(SerializedObject music)
        {
            SerializedProperty extras = music.FindProperty("_extraTracks");
            extras.arraySize = 0;
            foreach (string path in ExtraMusicPaths)
            {
                if (AssetImporter.GetAtPath(path) is AudioImporter importer)
                {
                    AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                    if (settings.loadType != AudioClipLoadType.Streaming)
                    {
                        settings.loadType = AudioClipLoadType.Streaming;
                        importer.defaultSampleSettings = settings;
                        importer.SaveAndReimport();
                    }
                }
                var extra = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (extra == null)
                {
                    Debug.LogError($"[AntFarmHudSetup] Música extra ausente: {path}");
                    continue;
                }
                extras.InsertArrayElementAtIndex(extras.arraySize);
                extras.GetArrayElementAtIndex(extras.arraySize - 1).objectReferenceValue = extra;
            }
        }

        /// <summary>Atualiza as extras do sorteio nos <see cref="SceneMusic"/> das cenas abertas, sem remontar menu e HUD.</summary>
        [MenuItem("Incrementant/Setup/Atualizar músicas extras")]
        static void UpdateExtraMusicInOpenScenes()
        {
            foreach (SceneMusic sceneMusic in Object.FindObjectsByType<SceneMusic>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var music = new SerializedObject(sceneMusic);
                AssignExtraMusic(music);
                music.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(sceneMusic.gameObject.scene);
                Debug.Log($"[AntFarmHudSetup] Músicas extras atualizadas em {sceneMusic.gameObject.scene.name}/{sceneMusic.name}.");
            }
        }

        /// <summary>Reaplica os importadores de sprites e fontes de UI e carrega a fonte do HUD. Usado também pelo menu principal.</summary>
        static void PrepareAssets()
        {
            // Tabela de textos pronta antes de qualquer rótulo ser montado (cada BuildText liga o seu a ela).
            LocalizationSetup.Prepare(force: true);
            UiSpriteImporter.Apply();
            SkillTreeSpriteImporter.Apply();
            UiFontImporter.Apply();
            _font = UiFontImporter.Load();
            if (_font == null)
            {
                Debug.LogError("[AntFarmHudSetup] Fontes de Art/UI/Fontes ausentes: usando a fonte padrão da Unity.");
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
        }

        /// <summary>Recria o HUD na cena dada (sem salvar). Chamado também pelo setup da cena.</summary>
        public static bool Build(Scene scene)
        {
            AntFarmGame game = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<AntFarmGame>(true)).FirstOrDefault();
            if (game == null)
            {
                Debug.LogError("[AntFarmHudSetup] AntFarmGame não encontrado na cena.");
                return false;
            }
            PrepareAssets();

            foreach (GameObject old in scene.GetRootGameObjects().Where(g => g.name == HudName).ToArray())
                Object.DestroyImmediate(old);

            var canvasObject = new GameObject(HudName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(canvasObject, scene);
            canvasObject.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            EnsureEventSystem(scene);

            AddSceneMusic(canvasObject, GameMusicPath);
            var hud = canvasObject.AddComponent<AntFarmHud>();
            var refs = new SerializedObject(hud);
            refs.FindProperty("_game").objectReferenceValue = game;
            Transform root = canvasObject.transform;

            // --- cartões do topo (pedido do desenvolvedor em 2026-12-16: sem consumidos, sem título e crias nas formigas,
            // sem cartão da rainha; o detalhe continua na dica de cada cartão)
            BuildCard(root, "CardNutrientes", new Vector2(0, 1), new Vector2(16, -16), new Vector2(380, CardHeight),
                      "icons/nutrient", "NUTRIENTES", out Text nv);
            BuildCard(root, "CardFormigas", new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(380, CardHeight),
                      "icons/ant", null, out Text av);
            SetText(refs, "_nutrientsValue", nv);
            SetText(refs, "_antsValue", av);

            // --- FPS e tempo jogado (canto superior direito)
            Text stats = BuildText(root, "FpsTempo", "", TextSmall, Cream, TextAnchor.UpperRight);
            stats.lineSpacing = 1.5f;
            var statsRect = stats.rectTransform;
            statsRect.anchorMin = statsRect.anchorMax = statsRect.pivot = new Vector2(1, 1);
            statsRect.anchoredPosition = new Vector2(-20, -20);
            statsRect.sizeDelta = new Vector2(360, 56);
            stats.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -1);
            SetText(refs, "_stats", stats);

            // --- menu (esquerda): a coluna única de navegação (REQ-206 etapa 7). Sem título: tudo o que abre uma tela mora aqui,
            // em três grupos separados por um filete (construir · colônia · avisos); a barra de baixo guarda só os controles.
            Image menu = BuildSprite(root, "MenuColonia", "panels/panel_header", new Vector2(0, 1), new Vector2(0, 1),
                                     new Vector2(16, -214), new Vector2(MenuWidth, MenuHeight));
            // ORDENS (pedido do desenvolvedor em 2026-12-16): o que as formigas fazem sai do FERRAMENTAS, que fica com o Dedo e o
            // Chicote; a pá passa para o ORDENS e o FERRAMENTAS leva a mão do Dedo.
            string[] entries = { "FERRAMENTAS", "ORDENS", "AMBIENTES", "COLÔNIA", "RAINHA", "EVOLUÇÃO", "AVISOS" };
            string[] entryIcons = { "icons/hand_index_up", "icons/shovel", "icons/mushroom", "icons/ant", "icons/crown", "icons/leaf", "icons/warning" };
            for (int i = 0; i < entries.Length; i++)
            {
                Button b = BuildButton(menu.transform, entries[i], new Vector2(0.5f, 1), new Vector2(0, -MenuEntryY(i)),
                                       new Vector2(MenuWidth - 32, 42), entryIcons[i], entries[i], interactable: true, out Image image);
                switch (i)
                {
                    case 0:
                        SetObject(refs, "_paintButton", b);
                        SetObject(refs, "_paintButtonImage", image);
                        break;
                    case 1:
                        SetObject(refs, "_ordersButton", b);
                        SetObject(refs, "_ordersButtonImage", image);
                        break;
                    case 2:
                        SetObject(refs, "_environmentButton", b);
                        SetObject(refs, "_environmentButtonImage", image);
                        break;
                    case 3:
                        SetObject(refs, "_colonyButton", b);
                        SetObject(refs, "_colonyImage", image);
                        break;
                    case 4:
                        SetObject(refs, "_queenButton", b);
                        SetObject(refs, "_queenButtonImage", image);
                        break;
                    case 5:
                        SetObject(refs, "_treeButton", b);
                        SetObject(refs, "_treeButtonImage", image);
                        break;
                    default:
                        // Janela de avisos (2026-12-06): o número de problemas fica no canto direito do botão.
                        SetObject(refs, "_alertsButton", b);
                        SetObject(refs, "_alertsButtonImage", image);
                        SetText(refs, "_alertsBadge", BuildAlertsBadge(image.transform));
                        break;
                }
            }
            for (int g = 0; g < MenuGroupStarts.Length; g++)
            {
                Image rule = BuildPlain(menu.transform, "Filete" + g, QueenRule);
                RectTransform rr = rule.rectTransform;
                rr.anchorMin = rr.anchorMax = new Vector2(0.5f, 1);
                rr.pivot = new Vector2(0.5f, 0.5f);
                rr.anchoredPosition = new Vector2(0, -(MenuEntryY(MenuGroupStarts[g]) - MenuGroupGap / 2f));
                rr.sizeDelta = new Vector2(MenuWidth - 48, 2);
                rule.raycastTarget = false;
            }

            // --- submenus de pincéis (ao lado do menu; escondidos até clicar em Pintar ou Ambientes). Os botões ficam num
            // vetor único na ordem de AntFarmGame.BrushLabels; cada grupo só decide em qual painel o botão mora.
            int brushCount = AntFarmGame.BrushCount;
            string[] brushIcons =
            {
                "icons/shovel", "icons/crate", "icons/crown", "icons/nutrient", "icons/egg", "icons/leaf", "icons/hand_index_up", "icons/leaf",
                "icons/leaf", "icons/crate", "icons/arrow_down", "icons/mushroom", "icons/ant", "icons/crate", "icons/mushroom",
                "icons/leaf", "icons/crate", "icons/equip_ore", "icons/equip_smelter", "icons/equip_forge", "icons/equip_armory", "icons/equip_wardrobe",
                "icons/arrow_down", "icons/shovel", "icons/leaf", "icons/leaf", "icons/warning", "icons/warning", "icons/plus",
                // Fortificar (REQ-104): o recorte da linha de cada material no atlas (Art/UI/Source~/fortify_icons.py).
                "icons/fortify_earth", "icons/fortify_stone", "icons/fortify_copper", "icons/fortify_iron", "icons/fortify_gold",
                // Escola (REQ-112).
                "icons/ant",
                // Depósito de nutrientes (REQ-115).
                "icons/nutrient",
                // Cozinha (REQ-117): provisório até a arte do REQ-118.
                "icons/nutrient",
                // Areia e água em terra fofa (REQ-120): a pá, como a terra em areia e água.
                "icons/shovel",
                // Hospital (REQ-142): a cama com a cruz (REQ-145, Art/UI/Source~/hud_equip_icons.py).
                "icons/hospital",
                // Chicote (2026-12-14, Art/UI/Source~/whip_icon.py).
                "icons/whip",
            };
            // FERRAMENTAS: Dedo e Chicote, o que o jogador faz com a própria mão.
            int[] paintBrushes = { 6, AntFarmGame.WhipBrushIndex };
            // ORDENS (2026-12-16): Cavar, Construir, Coletar, Reparar, Cogumelo luminoso; a última linha, FORTIFICAR, abre o
            // submenu dos materiais.
            int[] ordersBrushes = { 0, 1, 25, 28, 11 };
            // Terra batida, pedra e placas de cobre, ferro e ouro (submenu FORTIFICAR, REQ-104)
            int[] fortifyBrushes = { 29, 30, 31, 32, 33 };
            // Sala da rainha, Sala de nutrientes, Berçário, Gotas de orvalho, Fazenda de pulgões, Fundição, Forja e os postos de
            // vigia do soldado e da cuspideira (2026-10-26, pintados na superfície), a Escola (REQ-112, logo depois do berçário)
            // e a Cozinha (REQ-117, logo depois da fazenda) e o Hospital (REQ-142, logo depois da Escola)
            int[] environmentBrushes = { 2, 3, 4, 34, 38, 7, 12, 36, 18, 19, 26, 27 };
            // Restos em folhas, folhas em água, terra em areia e água, folhas em nutrientes e areia e água em terra fofa (REQ-120)
            // (submenu RESÍDUOS, cada um com a própria área)
            int[] wasteBrushes = { 5, 22, 23, 24, 37 };
            // Depósitos de alimentos, construção, nutrientes (REQ-115), água, areia, cogumelos, serapilheira, néctar e minério e
            // os armazéns de ferramentas e armas e de roupas e armaduras (submenu DEPÓSITO)
            int[] depotBrushes = { 8, 9, 35, 10, 13, 14, 15, 16, 17, 20, 21 };
            var brushButtons = new Button[brushCount];
            var brushImages = new Image[brushCount];
            var brushFills = new Image[brushCount];
            Image paint = BuildBrushPanel(root, "SubmenuFerramenta", "FERRAMENTAS", paintBrushes, brushIcons, brushButtons, brushImages, brushFills);
            Image orders = BuildBrushPanel(root, "SubmenuOrdens", "ORDENS", ordersBrushes, brushIcons, brushButtons, brushImages, brushFills,
                                           extraRows: 1);
            // Mesmo ícone do pincel de terra batida (decisão do desenvolvedor em 2026-12-03).
            Button fortifyButton = BuildButton(orders.transform, "Fortificar", new Vector2(0.5f, 1),
                                               new Vector2(0, -56 - ordersBrushes.Length * 50), new Vector2(368, 42), "icons/fortify_earth",
                                               "FORTIFICAR", interactable: true, out Image fortifyImage);
            Image fortify = BuildBrushPanel(root, "SubmenuFortificar", "FORTIFICAR", fortifyBrushes, brushIcons, brushButtons, brushImages,
                                            brushFills);
            fortify.rectTransform.anchoredPosition = new Vector2(696, FitTop(-214 - ordersBrushes.Length * 50, fortify));
            Image environment = BuildBrushPanel(root, "SubmenuAmbientes", "AMBIENTES", environmentBrushes, brushIcons, brushButtons, brushImages,
                                                brushFills, extraRows: 2);
            // Últimas linhas do Ambientes: RESÍDUOS e DEPÓSITO abrem os submenus, à direita do painel (um por vez).
            Button wasteButton = BuildButton(environment.transform, "Residuos", new Vector2(0.5f, 1),
                                             new Vector2(0, -56 - environmentBrushes.Length * 50), new Vector2(368, 42), "icons/leaf",
                                             "RESÍDUOS", interactable: true, out Image wasteImage);
            Button depotButton = BuildButton(environment.transform, "Deposito", new Vector2(0.5f, 1),
                                             new Vector2(0, -56 - (environmentBrushes.Length + 1) * 50), new Vector2(368, 42), "icons/crate",
                                             "DEPÓSITO", interactable: true, out Image depotImage);
            // Mais largo: "DEPÓSITO DE CONSTRUÇÃO" tem 22 letras de 16 px e "AREIA E ÁGUA EM TERRA FOFA" (REQ-120), 26.
            Image waste = BuildBrushPanel(root, "SubmenuResiduos", "RESÍDUOS", wasteBrushes, brushIcons, brushButtons, brushImages,
                                          brushFills, width: 536);
            waste.rectTransform.anchoredPosition = new Vector2(696, FitTop(-214 - environmentBrushes.Length * 50, waste));
            Image depot = BuildBrushPanel(root, "SubmenuDeposito", "DEPÓSITO", depotBrushes, brushIcons, brushButtons, brushImages,
                                          brushFills, width: 456);
            depot.rectTransform.anchoredPosition = new Vector2(696, FitTop(-214 - (environmentBrushes.Length + 1) * 50, depot));
            SetObject(refs, "_paintPanel", paint.gameObject);
            SetObject(refs, "_ordersPanel", orders.gameObject);
            SetObject(refs, "_fortifyButton", fortifyButton);
            SetObject(refs, "_fortifyButtonImage", fortifyImage);
            SetObject(refs, "_fortifyPanel", fortify.gameObject);
            SetObject(refs, "_environmentPanel", environment.gameObject);
            SetObject(refs, "_wasteButton", wasteButton);
            SetObject(refs, "_wasteButtonImage", wasteImage);
            SetObject(refs, "_wastePanel", waste.gameObject);
            SetObject(refs, "_depotButton", depotButton);
            SetObject(refs, "_depotButtonImage", depotImage);
            SetObject(refs, "_depotPanel", depot.gameObject);
            SetArray(refs, "_brushButtons", brushButtons);
            SetArray(refs, "_brushImages", brushImages);
            BuildWhipCooldown(refs, brushButtons[AntFarmGame.WhipBrushIndex]);
            SetArray(refs, "_brushFills", brushFills);

            BuildQueenPanel(root, refs, game);
            BuildSandboxPanel(root, refs);

            // --- canto inferior esquerdo, num cartão só (controles, não telas; o painel da colônia foi para a coluna): pausa, sino (recolhe as formigas
            // ao formigueiro / manda de volta ao trabalho), mostrar ambientes e glossário. Sem botões de acelerar o tempo (as teclas
            // 1/2/3 são só cheat de teste).
            Image bottomBar = BuildSprite(root, "BarraInferior", "panels/hud_card", new Vector2(0, 0), new Vector2(0, 0),
                                          new Vector2(16, 16), new Vector2(14 + 4 * 64 - 8 + 14, 76));
            Sprite iconIdle = Load("buttons/icon_button");
            Button pause = BuildIconButton(bottomBar.transform, "Pausa", 0, "icons/pause", null, out Image pauseImage);
            SetObject(refs, "_pauseButton", pause);
            SetObject(refs, "_pauseImage", pauseImage);

            Button recall = BuildIconButton(bottomBar.transform, "Sino", 1, "icons/bell", null, out Image recallImage);
            SetObject(refs, "_recallButton", recall);
            SetObject(refs, "_recallImage", recallImage);
            // Olho (REQ-206 etapa 7; antes o cogumelo do menu AMBIENTES): aceso enquanto a pintura das salas aparece no terreno.
            Button rooms = BuildIconButton(bottomBar.transform, "MostrarSalas", 2, "icons/eye", null, out Image roomsImage);
            SetObject(refs, "_roomsButton", rooms);
            SetObject(refs, "_roomsImage", roomsImage);
            // Glossário: sem ícone de livro no kit, o botão leva um "?" na fonte do HUD.
            Button glossaryButton = BuildIconButton(bottomBar.transform, "Glossario", 3, null, "?", out _);
            SetObject(refs, "_glossaryButton", glossaryButton);

            // --- dica no rodapé
            Text hint = BuildText(root, "Dica", "", TextSmall, Cream, TextAnchor.MiddleCenter);
            var hintRect = hint.rectTransform;
            hintRect.anchorMin = new Vector2(0, 0);
            hintRect.anchorMax = new Vector2(1, 0);
            hintRect.pivot = new Vector2(0.5f, 0);
            hintRect.offsetMin = new Vector2(384, 28);
            hintRect.offsetMax = new Vector2(-384, 60);
            hint.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -1);
            SetText(refs, "_hint", hint);

            // Ficha da sala (REQ-206 etapa 7): sob os painéis centrais, que a cobrem quando abrem.
            SetObject(refs, "_roomSheet", BuildRoomSheet(root, game, brushIcons));
            // O painel da colônia fica sob a tela de evolução, o tutorial e o menu do ESC.
            SetObject(refs, "_colonyPanel", BuildColonyPanel(root, game));
            SetObject(refs, "_alertsPanel", BuildAlertsPanel(root, game));
            // A tela de evolução vai por último: cobre o resto do HUD e fica escondida até o botão EVOLUÇÃO.
            SetObject(refs, "_treePanel", BuildTreeScreen(root, game));
            // O alerta dos cupins fica acima dos painéis e da tela de evolução (REQ-206: um ataque não pode passar
            // despercebido com uma janela aberta), mas abaixo do tutorial, do game over e do menu do ESC.
            BuildRaidAlert(root, refs);
            // O tutorial fica acima da tela de evolução (ele a explica) e abaixo do menu do ESC.
            SetObject(refs, "_tutorial", BuildTutorial(root, game, hud));
            // O game over cobre o HUD inteiro, mas o menu do ESC ainda abre por cima dele.
            BuildGameOverScreen(root, game);
            // O menu do ESC fica acima de tudo, inclusive da tela de evolução e do tutorial; só o glossário, que ele também
            // abre, fica por cima dele.
            GlossaryScreen glossary = BuildGlossary(root, game);
            SetObject(refs, "_glossary", glossary);
            SetObject(refs, "_pauseMenu", BuildPauseMenu(root, game, glossary));
            glossary.transform.SetAsLastSibling();

            SetObject(refs, "_fingerCursor", AssetDatabase.LoadAssetAtPath<Texture2D>(UiCursorImporter.CursorsFolder + "/cursor_finger.png"));
            SetObject(refs, "_buttonIdle", Load("buttons/button_normal"));
            SetObject(refs, "_buttonActive", Load("buttons/button_focus"));
            SetObject(refs, "_iconButtonIdle", iconIdle);
            SetObject(refs, "_iconButtonActive", Load("buttons/icon_button_focus"));
            refs.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        // ---------------------------------------------------------------- blocos

        /// <summary>
        /// Alerta dos ataques de cupins: faixa no centro do topo, logo abaixo do cartão Formigas e acima do título dos painéis
        /// (que começam em y 163). Escondida fora do ataque; não bloqueia o pincel (sem raycast). Com a tela de evolução aberta,
        /// o <see cref="AntFarmHud"/> a desce para baixo da árvore.
        /// </summary>
        static void BuildRaidAlert(Transform root, SerializedObject refs)
        {
            Image panel = BuildSprite(root, "AlertaCupins", "panels/notification", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                                      new Vector2(0, -16 - CardHeight), new Vector2(1000, 52));
            panel.raycastTarget = false;
            Image icon = BuildSprite(panel.transform, "Icone", "icons/warning", new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                                     new Vector2(18, 0), new Vector2(36, 36));
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            Text text = BuildText(panel.transform, "Texto", "", TextSmall, Ink, TextAnchor.MiddleCenter);
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(64, 0);
            rect.offsetMax = new Vector2(-16, 0);
            panel.gameObject.SetActive(false);
            SetObject(refs, "_raidAlert", panel.gameObject);
            SetText(refs, "_raidAlertText", text);
        }

        /// <summary>
        /// Topo do submenu ao lado do botão que o abre, subido o quanto for preciso para o painel inteiro caber na tela de
        /// referência (1080 de altura, 16 de margem): com os postos de vigia no AMBIENTES, o DEPÓSITO passava do pé da tela.
        /// </summary>
        // 72 de folga no pé (16 até 2026-12-05): o submenu DEPÓSITO, com o de nutrientes (REQ-115), descia até a linha de
        // dicas de controle no pé da tela.
        static float FitTop(float top, Image panel) => Mathf.Max(top, -1080f + 72f + panel.rectTransform.sizeDelta.y);

        /// <summary>Painel de pincéis ao lado do menu Colônia, com um botão por índice de <paramref name="brushes"/>; começa escondido.</summary>
        /// <param name="extraRows">Linhas a mais no fim do painel para botões que não são pincel (quem chama os põe).</param>
        /// <param name="fills">Recebe, nos pincéis de ambiente (com limite de área, KI-043), o preenchimento da barra de área livre.</param>
        static Image BuildBrushPanel(Transform root, string name, string title, int[] brushes, string[] icons, Button[] buttons, Image[] images,
                                     Image[] fills, int extraRows = 0, int width = 400)
        {
            Image panel = BuildPanelWithHeader(root, name, new Vector2(0, 1), new Vector2(SubmenuX, -214),
                                               new Vector2(width, 62 + (brushes.Length + extraRows) * 50 + 12), title);
            for (int row = 0; row < brushes.Length; row++)
            {
                int brush = brushes[row];
                buttons[brush] = BuildButton(panel.transform, "Pincel" + brush, new Vector2(0.5f, 1), new Vector2(0, -56 - row * 50),
                                             new Vector2(width - 32, 42), icons[brush % icons.Length],
                                             AntFarmGame.BrushLabel(brush).ToUpperInvariant(), interactable: true, out images[brush]);
                if (AntFarmGame.TryGetPaintRoom(brush, out _))
                    fills[brush] = BuildAreaBar(buttons[brush].transform);
            }
            panel.gameObject.SetActive(false);
            return panel;
        }

        /// <summary>
        /// Barra horizontal fina no pé do botão do ambiente: quanto do limite de área ainda dá para pintar (KI-043). O HUD
        /// encolhe o preenchimento pela âncora; sem raycast, para o clique continuar no botão.
        /// </summary>
        static Image BuildAreaBar(Transform button)
        {
            Image track = BuildPlain(button, "AreaLivre", new Color(0f, 0f, 0f, 0.35f));
            RectTransform rect = track.rectTransform;
            rect.anchorMin = new Vector2(0, 0);
            rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(0.5f, 0);
            rect.offsetMin = new Vector2(50, 5);
            rect.offsetMax = new Vector2(-12, 10);
            Image fill = BuildPlain(track.transform, "Preenchimento", Green);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;
            return fill;
        }

        // Rótulos apagados (mesmo tom do painel da colônia, REQ-206) e o traço sob os cabeçalhos do submenu Rainha.
        static readonly Color QueenMuted = new Color(0.549f, 0.478f, 0.392f);
        static readonly Color QueenRule = new Color(0.23f, 0.13f, 0.07f, 0.22f);

        /// <summary>
        /// Submenu da rainha (REQ-206, etapa 4): Ocupação, Reprodução e Postura como seletores, a grade de classes (só no
        /// Tipo específico) e, embaixo, o próximo ovo e a conta das vagas. Medidas em <see cref="QueenPanel"/>; quem mostra,
        /// esconde e reposiciona é ele.
        /// </summary>
        static void BuildQueenPanel(Transform root, SerializedObject refs, AntFarmGame game)
        {
            Image panel = BuildPanelWithHeader(root, "SubmenuRainha", new Vector2(0, 1), new Vector2(SubmenuX, -214),
                                               new Vector2(QueenPanel.Width, QueenPanel.ShortHeight), "RAINHA");
            var view = panel.gameObject.AddComponent<QueenPanel>();
            var so = new SerializedObject(view);
            SetObject(so, "_game", game);
            SetObject(so, "_buttonIdle", Load("buttons/button_normal"));
            SetObject(so, "_buttonActive", Load("buttons/button_focus"));

            BuildQueenField(panel.transform, so, "_job", "queen.field.job", QueenPanel.JobTop);
            BuildQueenField(panel.transform, so, "_mode", "queen.field.mode", QueenPanel.ModeTop);

            // Grade em duas colunas (KI-084); o QueenPanel a esconde fora do Tipo específico.
            RectTransform grid = BuildQueenGroup(panel.transform, "GradeClasses", QueenPanel.GridTop, QueenPanel.TypeRows * QueenPanel.TypeStep);
            AntRole[] roles = AntFarmHud.CreatableRoles;
            var typeButtons = new Button[roles.Length];
            var typeImages = new Image[roles.Length];
            var typeLabels = new Text[roles.Length];
            const float inner = QueenPanel.Width - 2 * QueenPanel.LabelX;
            for (int i = 0; i < roles.Length; i++)
            {
                float x = QueenPanel.LabelX + (i % 2 == 0 ? QueenPanel.TypeWidth / 2 : inner - QueenPanel.TypeWidth / 2);
                typeButtons[i] = BuildButton(grid, "Tipo" + i, new Vector2(0, 1), new Vector2(x, -(i / 2) * QueenPanel.TypeStep),
                                             new Vector2(QueenPanel.TypeWidth, 42), "icons/ant", "", true, out typeImages[i]);
                // O ícone é a própria arte da classe (já colorida); sem ela, cai no ícone genérico tingido.
                Image roleIcon = typeImages[i].transform.Find("Icone").GetComponent<Image>();
                Sprite roleArt = Setup.AntFarmSceneSetup.RoleIcon(roles[i]);
                if (roleArt != null)
                    roleIcon.sprite = roleArt;
                roleIcon.color = roleArt != null ? Color.white : AntSwarmView.RoleColor(roles[i]);
                // Duas linhas: o nome em cima e, apagado, "adultas · custo" ou "Bloq. (nó)"; número grande encolhe até 10.
                typeLabels[i] = typeButtons[i].transform.Find("Texto").GetComponent<Text>();
                typeLabels[i].fontSize = 12;
                typeLabels[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                typeLabels[i].verticalOverflow = VerticalWrapMode.Truncate;
                typeLabels[i].lineSpacing = 1.4f;
                typeLabels[i].resizeTextForBestFit = true;
                typeLabels[i].resizeTextMinSize = 10;
                typeLabels[i].resizeTextMaxSize = 12;
            }
            grid.gameObject.SetActive(false);
            SetObject(so, "_typeGrid", grid.gameObject);
            SetArray(so, "_typeButtons", typeButtons);
            SetArray(so, "_typeImages", typeImages);
            SetArray(so, "_typeLabels", typeLabels);

            // Parte de baixo: desce com a grade.
            RectTransform lower = BuildQueenGroup(panel.transform, "Baixo", QueenPanel.GridTop, QueenPanel.NurseryTop + 26);
            SetObject(so, "_lower", lower);
            BuildQueenField(lower, so, "_stance", "queen.field.stance", QueenPanel.StanceTop);

            BuildQueenHeader(lower, "queen.section.next", QueenPanel.NextHeaderTop);
            SetText(so, "_nextRole", BuildQueenText(lower, "ProximoTipo", QueenPanel.NextRowTop, 26, TextAnchor.MiddleLeft, QueenMuted));
            SetText(so, "_nextCost", BuildQueenText(lower, "ProximoCusto", QueenPanel.NextRowTop, 26, TextAnchor.MiddleRight, Ink));
            Image track = BuildPlain(lower, "BarraOvo", new Color(0.23f, 0.13f, 0.07f, 0.15f));
            Place(track.rectTransform, new Vector2(QueenPanel.LabelX, -QueenPanel.BarTop), new Vector2(inner, 10));
            Image fill = BuildPlain(track.transform, "Preenchimento", Green);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0, 1);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            SetObject(so, "_nextBar", fill.rectTransform);
            Text breeding = BuildQueenText(lower, "EstadoReproducao", QueenPanel.BreedingTop, 22, TextAnchor.MiddleRight, QueenMuted);
            breeding.fontSize = 12;
            SetText(so, "_breeding", breeding);
            Text inline = BuildQueenText(lower, "VagasResumo", QueenPanel.InlineTop, 22, TextAnchor.MiddleRight, QueenMuted);
            inline.fontSize = 12;
            inline.gameObject.SetActive(false);
            SetText(so, "_slotsInline", inline);

            // Colônia (fora do Tipo específico): vagas, adultas + crias, crias por fase e berçário.
            RectTransform colony = BuildQueenGroup(lower, "Colonia", 0, QueenPanel.NurseryTop + 26);
            BuildQueenHeader(colony, "ui.colony", QueenPanel.ColonyHeaderTop);
            BuildQueenRowLabel(colony, "queen.slots", QueenPanel.SlotsTop);
            Text slots = BuildQueenText(colony, "Vagas", QueenPanel.SlotsTop, 28, TextAnchor.MiddleRight, Ink);
            slots.fontSize = TextMedium;
            SetText(so, "_slots", slots);
            Text split = BuildQueenText(colony, "AdultasMaisCrias", QueenPanel.SplitTop, 22, TextAnchor.MiddleRight, QueenMuted);
            split.fontSize = 12;
            SetText(so, "_slotsSplit", split);
            BuildQueenRowLabel(colony, "colony.stats.brood", QueenPanel.BroodTop);
            string[] broodIcons = { "icons/egg", "icons/larva", "icons/pupa" };
            var brood = new Text[broodIcons.Length];
            for (int i = 0; i < broodIcons.Length; i++)
            {
                float x = QueenPanel.Width - QueenPanel.LabelX - (broodIcons.Length - i) * 72;
                Image icon = BuildSprite(colony, "IconeCria" + i, broodIcons[i], new Vector2(0, 1), new Vector2(0, 1),
                                         new Vector2(x, -(QueenPanel.BroodTop + 4)), new Vector2(18, 18));
                icon.type = Image.Type.Simple;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                brood[i] = BuildText(colony, "Cria" + i, "", TextSmall, Ink, TextAnchor.MiddleLeft);
                Place(brood[i].rectTransform, new Vector2(x + 24, -QueenPanel.BroodTop), new Vector2(46, 26));
            }
            SetArray(so, "_brood", brood);
            BuildQueenRowLabel(colony, "brush.nursery", QueenPanel.NurseryTop);
            SetText(so, "_nursery", BuildQueenText(colony, "Bercario", QueenPanel.NurseryTop, 26, TextAnchor.MiddleRight, Ink));
            SetObject(so, "_colonyBlock", colony.gameObject);

            // Por último: o fundo que fecha as listas e as listas, desenhadas por cima de tudo.
            Image blocker = BuildPlain(panel.transform, "FecharListas", Color.clear);
            Stretch(blocker.rectTransform);
            blocker.raycastTarget = true;
            var blockerButton = blocker.gameObject.AddComponent<Button>();
            blockerButton.targetGraphic = blocker;
            blockerButton.transition = Selectable.Transition.None;
            blocker.gameObject.SetActive(false);
            SetObject(so, "_blocker", blockerButton);

            int jobs = QueenJobs.All.Length;
            var jobIcons = new string[jobs];
            var jobArt = new Sprite[jobs];
            var jobTint = new Color[jobs];
            for (int i = 0; i < jobs; i++)
            {
                jobIcons[i] = "icons/egg";
                jobTint[i] = Color.white;
                if (!QueenJobs.TryGetRole(QueenJobs.All[i], out AntRole role))
                    continue;
                jobIcons[i] = "icons/ant";
                jobArt[i] = Setup.AntFarmSceneSetup.RoleIcon(role);
                jobTint[i] = jobArt[i] != null ? Color.white : AntSwarmView.RoleColor(role);
            }
            BuildQueenList(panel.transform, so, "_job", "ListaOcupacao", jobIcons, jobArt, jobTint, QueenPanel.OptionHeight);
            BuildQueenList(panel.transform, so, "_mode", "ListaReproducao", new[] { "icons/gear", "icons/ant", "icons/pause" },
                           null, null, QueenPanel.TallOptionHeight);
            BuildQueenList(panel.transform, so, "_stance", "ListaPostura", new[] { "icons/lock", "icons/warning" },
                           null, null, QueenPanel.TallOptionHeight);

            so.ApplyModifiedPropertiesWithoutUndo();
            panel.gameObject.SetActive(false);
            SetObject(refs, "_queenPanel", panel.gameObject);
            SetObject(refs, "_queenView", view);
        }

        /// <summary>Grupo vazio pelo canto superior esquerdo do pai, com a largura do painel.</summary>
        static RectTransform BuildQueenGroup(Transform parent, string name, float top, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            Place(rect, new Vector2(0, -top), new Vector2(QueenPanel.Width, height));
            return rect;
        }

        /// <summary>Rótulo apagado à esquerda, seletor (escolha de agora e seta) e a descrição embaixo dele.</summary>
        static void BuildQueenField(Transform parent, SerializedObject so, string picker, string labelKey, float top)
        {
            Text label = BuildText(parent, "Rotulo", LocalizationCatalog.Pt(labelKey), TextSmall, QueenMuted, TextAnchor.MiddleLeft);
            label.fontSize = 14;
            Place(label.rectTransform, new Vector2(QueenPanel.LabelX, -top), new Vector2(QueenPanel.LabelWidth, QueenPanel.FieldHeight));
            Button toggle = BuildButton(parent, "Seletor", new Vector2(0, 1), new Vector2(QueenPanel.FieldX + QueenPanel.FieldWidth / 2, -top),
                                        new Vector2(QueenPanel.FieldWidth, QueenPanel.FieldHeight), "icons/egg", "", true, out Image image);
            Image arrow = BuildSprite(image.transform, "Seta", "icons/arrow_down", new Vector2(1, 0.5f), new Vector2(1, 0.5f),
                                      new Vector2(-12, 0), new Vector2(18, 18));
            arrow.type = Image.Type.Simple;
            arrow.preserveAspect = true;
            arrow.raycastTarget = false;
            arrow.rectTransform.pivot = new Vector2(1, 0.5f);
            Text value = toggle.transform.Find("Texto").GetComponent<Text>();
            value.rectTransform.offsetMax = new Vector2(-36, 0);
            value.horizontalOverflow = HorizontalWrapMode.Wrap;
            value.verticalOverflow = VerticalWrapMode.Truncate;
            value.resizeTextForBestFit = true;
            value.resizeTextMinSize = 10;
            value.resizeTextMaxSize = TextSmall;
            Text description = BuildText(parent, "Descricao", "", TextSmall, QueenMuted, TextAnchor.UpperLeft);
            description.fontSize = 12;
            description.lineSpacing = 1.3f;
            description.horizontalOverflow = HorizontalWrapMode.Wrap;
            description.verticalOverflow = VerticalWrapMode.Truncate;
            description.resizeTextForBestFit = true;
            description.resizeTextMinSize = 8;
            description.resizeTextMaxSize = 12;
            Place(description.rectTransform, new Vector2(QueenPanel.FieldX, -(top + QueenPanel.FieldHeight + QueenPanel.DescriptionGap)),
                  new Vector2(QueenPanel.FieldWidth, QueenPanel.DescriptionHeight));
            SetObject(so, picker + ".Toggle", toggle);
            SetText(so, picker + ".Label", value);
            SetObject(so, picker + ".Icon", toggle.transform.Find("Icone").GetComponent<Image>());
            SetText(so, picker + ".Description", description);
        }

        /// <summary>Lista do seletor, fechada; o <see cref="QueenPanel"/> a põe logo abaixo do seletor ao abrir.</summary>
        static void BuildQueenList(Transform panel, SerializedObject so, string picker, string name, string[] icons, Sprite[] art,
                                   Color[] tint, float optionHeight)
        {
            int n = icons.Length;
            const float pad = QueenPanel.ListPadding;
            Image list = BuildSprite(panel, name, "panels/hud_card", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero,
                                     new Vector2(QueenPanel.FieldWidth + 2 * pad, QueenPanel.ListHeight(n, optionHeight)));
            list.rectTransform.pivot = new Vector2(0, 1);
            var options = new Button[n];
            var images = new Image[n];
            var labels = new Text[n];
            var optionIcons = new Image[n];
            for (int i = 0; i < n; i++)
            {
                options[i] = BuildButton(list.transform, "Opcao" + i, new Vector2(0, 1),
                                         new Vector2(pad + QueenPanel.FieldWidth / 2, -(pad + i * (optionHeight + QueenPanel.OptionGap))),
                                         new Vector2(QueenPanel.FieldWidth, optionHeight), icons[i], "", true, out images[i]);
                labels[i] = options[i].transform.Find("Texto").GetComponent<Text>();
                // Nas listas de duas linhas, a descrição (menor) quebra dentro do botão em vez de vazar.
                labels[i].lineSpacing = 1.15f;
                labels[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                optionIcons[i] = options[i].transform.Find("Icone").GetComponent<Image>();
                if (art != null && art[i] != null)
                    optionIcons[i].sprite = art[i];
                if (tint != null)
                    optionIcons[i].color = tint[i];
            }
            list.gameObject.SetActive(false);
            SetObject(so, picker + ".List", list.rectTransform);
            SetArray(so, picker + ".Options", options);
            SetArray(so, picker + ".OptionImages", images);
            SetArray(so, picker + ".OptionLabels", labels);
            SetArray(so, picker + ".OptionIcons", optionIcons);
        }

        /// <summary>Cabeçalho de seção em caixa alta com o traço embaixo.</summary>
        static void BuildQueenHeader(Transform parent, string key, float top)
        {
            Text header = BuildText(parent, "Cabecalho", LocalizationCatalog.Pt(key), TextSmall, Ink, TextAnchor.MiddleLeft);
            Place(header.rectTransform, new Vector2(QueenPanel.LabelX, -top), new Vector2(QueenPanel.Width - 2 * QueenPanel.LabelX, 24));
            Image rule = BuildPlain(parent, "Traco", QueenRule);
            Place(rule.rectTransform, new Vector2(QueenPanel.LabelX, -(top + 24)), new Vector2(QueenPanel.Width - 2 * QueenPanel.LabelX, 2));
        }

        static void BuildQueenRowLabel(Transform parent, string key, float top)
        {
            Text label = BuildText(parent, "Rotulo", LocalizationCatalog.Pt(key), TextSmall, QueenMuted, TextAnchor.MiddleLeft);
            Place(label.rectTransform, new Vector2(QueenPanel.LabelX, -top), new Vector2(200, 26));
        }

        /// <summary>Texto da largura útil do painel (preenchido pelo <see cref="QueenPanel"/>).</summary>
        static Text BuildQueenText(Transform parent, string name, float top, float height, TextAnchor alignment, Color color)
        {
            Text text = BuildText(parent, name, "", TextSmall, color, alignment);
            Place(text.rectTransform, new Vector2(QueenPanel.LabelX, -top), new Vector2(QueenPanel.Width - 2 * QueenPanel.LabelX, height));
            return text;
        }


        // ---------------------------------------------------------------- tutorial

        /// <summary>
        /// Pop-ups do tutorial guiado do Novo jogo (REQ-182): central (boas-vindas e despedida, com fundo que bloqueia
        /// cliques), lateral (título, texto, contador e o botão Ver objetivo, sem fundo: o HUD segue clicável) e o botão
        /// "Pular tutorial". Tudo começa escondido; o <see cref="TutorialDirector"/> posiciona, preenche e liga conforme o
        /// etapa. A moldura de destaque o diretor cria em código.
        /// </summary>
        const int TutorialSortingOrder = 500;

        static TutorialDirector BuildTutorial(Transform root, AntFarmGame game, AntFarmHud hud)
        {
            var go = new GameObject("Tutorial", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(TutorialDirector));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(root, false);
            Stretch((RectTransform)go.transform);
            // Canvas próprio acima do HUD e das telas dele (submenus, painéis, glossário), abaixo só das dicas (1000):
            // a moldura de destaque e os pop-ups do tutorial nunca ficam escondidos (REQ-182).
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = TutorialSortingOrder;
            var so = new SerializedObject(go.GetComponent<TutorialDirector>());
            SetObject(so, "_game", game);
            SetObject(so, "_hud", hud);

            // --- pop-up central
            Image backdrop = BuildPlain(go.transform, "PopupCentral", new Color(0.05f, 0.03f, 0.02f, 0.45f));
            backdrop.raycastTarget = true;
            Stretch(backdrop.rectTransform);
            Image modalPanel = BuildSprite(backdrop.transform, "Painel", "panels/panel_moss", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                           Vector2.zero, new Vector2(900, 340));
            modalPanel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            Text modalTitle = BuildText(modalPanel.transform, "Titulo", "", TextLarge, Ink, TextAnchor.UpperCenter);
            PlaceStretchTop(modalTitle.rectTransform, 36, 40, 56);
            Text modalText = BuildText(modalPanel.transform, "Texto", "", TextMedium, Ink, TextAnchor.UpperLeft);
            modalText.horizontalOverflow = HorizontalWrapMode.Wrap;
            modalText.lineSpacing = 1.4f;
            PlaceStretchTop(modalText.rectTransform, 100, 400, 56);
            Button modalButton = BuildActionButton(modalPanel.transform, "Botao", new Vector2(360, 56), TextMedium, out Text modalLabel);
            SetBottomCenter((RectTransform)modalButton.transform, 36f);
            backdrop.gameObject.SetActive(false);
            SetObject(so, "_modal", backdrop.gameObject);
            SetObject(so, "_modalPanel", modalPanel.rectTransform);
            SetText(so, "_modalTitle", modalTitle);
            SetText(so, "_modalText", modalText);
            SetObject(so, "_modalButton", modalButton);
            SetText(so, "_modalButtonLabel", modalLabel);

            // --- pop-up lateral: título e contador na primeira linha, texto e o botão Ver objetivo embaixo (REQ-182).
            Image sidePanel = BuildSprite(go.transform, "PopupLateral", "panels/panel_plain", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                          Vector2.zero, new Vector2(600, 260));
            sidePanel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            Text sideTitle = BuildText(sidePanel.transform, "Titulo", "", TextMedium, Ink, TextAnchor.UpperLeft);
            PlaceStretchTop(sideTitle.rectTransform, 28, 32, 28);
            Text counter = BuildText(sidePanel.transform, "Contador", "", TextSmall, Ink, TextAnchor.UpperRight);
            PlaceStretchTop(counter.rectTransform, 32, 24, 28);
            Text sideText = BuildText(sidePanel.transform, "Texto", "", TextSmall, Ink, TextAnchor.UpperLeft);
            sideText.horizontalOverflow = HorizontalWrapMode.Wrap;
            sideText.lineSpacing = 1.5f;
            PlaceStretchTop(sideText.rectTransform, 68, 400, 28);
            Button objective = BuildActionButton(sidePanel.transform, "VerObjetivo", new Vector2(260, 48), TextSmall, out Text objectiveLabel);
            var objectiveRect = (RectTransform)objective.transform;
            objectiveRect.anchorMin = objectiveRect.anchorMax = objectiveRect.pivot = new Vector2(1f, 0f);
            objectiveRect.anchoredPosition = new Vector2(-28f, 28f);
            sidePanel.gameObject.SetActive(false);
            SetObject(so, "_side", sidePanel.gameObject);
            SetObject(so, "_sidePanel", sidePanel.rectTransform);
            SetText(so, "_sideTitle", sideTitle);
            SetText(so, "_sideText", sideText);
            SetText(so, "_sideCounter", counter);
            SetObject(so, "_objectiveButton", objective);
            SetText(so, "_objectiveLabel", objectiveLabel);

            // --- "Pular tutorial" (canto inferior direito)
            Image skipImage = BuildSprite(go.transform, "Pular", "buttons/button_normal", new Vector2(1, 0), new Vector2(1, 0),
                                          new Vector2(-16, 16), new Vector2(330, 44));
            skipImage.rectTransform.pivot = new Vector2(1, 0);
            var skip = skipImage.gameObject.AddComponent<Button>();
            skip.targetGraphic = skipImage;
            Text skipLabel = BuildText(skipImage.transform, "Texto", "Pular tutorial", TextSmall, Ink, TextAnchor.MiddleCenter);
            Stretch(skipLabel.rectTransform);
            skipImage.gameObject.SetActive(false);
            SetObject(so, "_skipButton", skip);

            so.ApplyModifiedPropertiesWithoutUndo();
            return go.GetComponent<TutorialDirector>();
        }

        /// <summary>Botão verde de ação (sprite <c>button_action</c>) com o texto creme, tamanho fixo.</summary>
        static Button BuildActionButton(Transform parent, string name, Vector2 size, int fontSize, out Text label)
        {
            Image image = BuildSprite(parent, name, "buttons/button_action", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            label = BuildText(image.transform, "Texto", "", fontSize, Cream, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            label.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
            return button;
        }

        /// <summary>Faixa na largura do pai, <paramref name="top"/> abaixo do topo, com <paramref name="side"/> de margem.</summary>
        static void PlaceStretchTop(RectTransform rect, float top, float height, float side)
        {
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.offsetMin = new Vector2(side, -top - height);
            rect.offsetMax = new Vector2(-side, -top);
        }

        static void SetBottomCenter(RectTransform rect, float bottom)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, bottom);
        }

        // ---------------------------------------------------------------- game over

        /// <summary>
        /// Tela de game over: fundo escurecido em tela cheia (bloqueia cliques no mundo e no HUD), título, motivo com o tempo
        /// de partida e os botões carregar o último save / novo mapa. O objeto fica ativo e o <see cref="GameOverScreen"/>
        /// liga e desliga o fundo conforme <c>AntColony.GameOver</c>.
        /// </summary>
        static void BuildGameOverScreen(Transform root, AntFarmGame game)
        {
            var go = new GameObject("GameOver", typeof(RectTransform), typeof(GameOverScreen));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(root, false);
            Stretch((RectTransform)go.transform);

            Image backdrop = BuildPlain(go.transform, "Fundo", new Color(0.05f, 0.03f, 0.02f, 0.7f));
            backdrop.raycastTarget = true;
            Stretch(backdrop.rectTransform);

            const float width = 700f, height = 380f;
            Image panel = BuildPanelWithHeader(backdrop.transform, "PainelGameOver", new Vector2(0.5f, 0.5f), Vector2.zero,
                                               new Vector2(width, height), "");
            panel.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            Text title = BuildText(panel.transform, "Titulo", "GAME OVER", TextTitle, Ink, TextAnchor.MiddleCenter);
            PlaceStretchTop(title.rectTransform, 64, 56, 16);
            Text body = BuildText(panel.transform, "Motivo", "", TextSmall, Ink, TextAnchor.UpperCenter);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.5f;
            PlaceStretchTop(body.rectTransform, 140, 56, 16);

            Button load = BuildButton(panel.transform, "Carregar", new Vector2(0.5f, 1), new Vector2(0, -216), new Vector2(width - 48, 46),
                                      "icons/arrow_up", "Carregar o último save", true, out _);
            Button newMap = BuildButton(panel.transform, "NovoMapa", new Vector2(0.5f, 1), new Vector2(0, -272), new Vector2(width - 48, 46),
                                        "icons/play", "Novo mapa", true, out _);
            Text status = BuildText(panel.transform, "Aviso", "", TextSmall, Ink, TextAnchor.MiddleCenter);
            Place(status.rectTransform, new Vector2(16, -330), new Vector2(width - 32, 32));

            var so = new SerializedObject(go.GetComponent<GameOverScreen>());
            SetObject(so, "_game", game);
            SetObject(so, "_panel", backdrop.gameObject);
            SetText(so, "_body", body);
            SetObject(so, "_load", load);
            SetObject(so, "_newMap", newMap);
            SetText(so, "_status", status);
            so.ApplyModifiedPropertiesWithoutUndo();
            backdrop.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- menu do ESC e configurações

        /// <summary>
        /// Menu do ESC: fundo escurecido em tela cheia (bloqueia cliques no mundo e no HUD), o painel do menu no centro e a
        /// tela de configurações, que troca de lugar com ele. Começa escondido; o <see cref="AntFarmHud"/> abre no ESC.
        /// </summary>
        static PauseMenu BuildPauseMenu(Transform root, AntFarmGame game, GlossaryScreen glossary)
        {
            var go = new GameObject("MenuPausa", typeof(RectTransform), typeof(Image), typeof(PauseMenu));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(root, false);
            Stretch((RectTransform)go.transform);
            var backdrop = go.GetComponent<Image>();
            backdrop.color = new Color(0.05f, 0.03f, 0.02f, 0.6f);
            backdrop.raycastTarget = true;

            string[] labels = { "CONTINUAR", "CONFIGURAÇÕES", "GLOSSÁRIO", "SALVAR PARTIDA", "CARREGAR PARTIDA", "MENU PRINCIPAL", "SAIR DO JOGO" };
            // Sem ícone de livro no kit: o glossário usa a folha, como os itens de lista do histórico de versões.
            string[] icons = { "icons/play", "icons/gear", "icons/leaf", "icons/arrow_down", "icons/arrow_up", "icons/arrow_left", "icons/close" };
            const float width = 520f;
            Image panel = BuildPanelWithHeader(go.transform, "PainelMenu", new Vector2(0.5f, 0.5f), Vector2.zero,
                                               new Vector2(width, 62 + labels.Length * 56 + 52), "MENU");
            panel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var buttons = new Button[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                buttons[i] = BuildButton(panel.transform, "Botao" + i, new Vector2(0.5f, 1), new Vector2(0, -56 - i * 56),
                                         new Vector2(width - 48, 46), icons[i], labels[i], true, out Image image);
                if (i == labels.Length - 1)
                    image.sprite = Load("buttons/button_danger");
            }
            Text status = BuildText(panel.transform, "Aviso", "", TextSmall, Ink, TextAnchor.MiddleCenter);
            Place(status.rectTransform, new Vector2(16, -56 - labels.Length * 56 - 4), new Vector2(width - 32, 32));

            SettingsScreen settings = BuildSettingsScreen(go.transform);

            var so = new SerializedObject(go.GetComponent<PauseMenu>());
            SetObject(so, "_game", game);
            SetObject(so, "_mainPanel", panel.gameObject);
            SetObject(so, "_settings", settings);
            SetObject(so, "_resume", buttons[0]);
            SetObject(so, "_settingsButton", buttons[1]);
            SetObject(so, "_glossaryButton", buttons[2]);
            SetObject(so, "_glossary", glossary);
            SetObject(so, "_save", buttons[3]);
            SetObject(so, "_load", buttons[4]);
            SetObject(so, "_mainMenu", buttons[5]);
            SetObject(so, "_quit", buttons[6]);
            SetText(so, "_status", status);
            so.ApplyModifiedPropertiesWithoutUndo();
            go.SetActive(false);
            return go.GetComponent<PauseMenu>();
        }

        // Tela de configurações: uma linha por opção, rótulo à esquerda e controle à direita.
        const float SettingsWidth = 980f, SettingsRow = 64f, SettingsTop = 64f, SettingsControlX = 500f;

        static SettingsScreen BuildSettingsScreen(Transform parent)
        {
            string[] rows =
            {
                "VOLUME GERAL", "MÚSICA", "EFEITOS SONOROS", "EFEITOS VISUAIS", "BRILHO (BLOOM)", "TELA CHEIA", "RESOLUÇÃO", "VSYNC",
                "LIMITE DE FPS", "MOSTRAR FPS E TEMPO",
                "IDIOMA", "BLOQUEAR OBRA EM SALAS", "DESTACAR INALCANÇÁVEIS",
            };
            Image panel = BuildPanelWithHeader(parent, "TelaConfiguracoes", new Vector2(0.5f, 0.5f), Vector2.zero,
                                               new Vector2(SettingsWidth, SettingsTop + rows.Length * SettingsRow + 84), "CONFIGURAÇÕES");
            panel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var screen = panel.gameObject.AddComponent<SettingsScreen>();
            var so = new SerializedObject(screen);
            Transform t = panel.transform;

            for (int i = 0; i < rows.Length; i++)
            {
                Text label = BuildText(t, "Rotulo" + i, rows[i], TextSmall, Ink, TextAnchor.MiddleLeft);
                Place(label.rectTransform, new Vector2(40, -RowTop(i)), new Vector2(440, SettingsRow));
                if (i > 0)
                {
                    Image line = BuildPlain(t, "Divisoria" + i, new Color(0.23f, 0.13f, 0.07f, 0.15f));
                    Place(line.rectTransform, new Vector2(32, -RowTop(i)), new Vector2(SettingsWidth - 64, 2));
                }
            }

            BuildSliderRow(t, 0, so, "_master", "_masterValue");
            BuildSliderRow(t, 1, so, "_music", "_musicValue");
            BuildSliderRow(t, 2, so, "_sfx", "_sfxValue");
            BuildCyclerRow(t, 3, so, "_vfxPrevious", "_vfxNext", "_vfxValue");
            BuildToggleRow(t, 4, so, "_bloom", "_bloomImage");
            BuildToggleRow(t, 5, so, "_fullscreen", "_fullscreenImage");
            BuildCyclerRow(t, 6, so, "_resolutionPrevious", "_resolutionNext", "_resolutionValue");
            BuildToggleRow(t, 7, so, "_vsync", "_vsyncImage");
            BuildCyclerRow(t, 8, so, "_fpsPrevious", "_fpsNext", "_fpsValue");
            BuildToggleRow(t, 9, so, "_showStats", "_showStatsImage");
            BuildCyclerRow(t, 10, so, "_languagePrevious", "_languageNext", "_languageValue");
            BuildToggleRow(t, 11, so, "_blockBuild", "_blockBuildImage");
            BuildToggleRow(t, 12, so, "_showUnreachable", "_showUnreachableImage");

            float footer = RowTop(rows.Length) + 16;
            Button defaults = BuildButton(t, "Padrao", new Vector2(0.5f, 1), new Vector2(-150, -footer), new Vector2(280, 48),
                                          "icons/gear", "PADRÃO", true, out _);
            Button back = BuildButton(t, "Voltar", new Vector2(0.5f, 1), new Vector2(150, -footer), new Vector2(280, 48),
                                      "icons/arrow_left", "VOLTAR", true, out Image backImage);
            backImage.sprite = Load("buttons/button_action");
            SetObject(so, "_defaults", defaults);
            SetObject(so, "_back", back);
            SetObject(so, "_toggleOn", Load("controls/toggle_on"));
            SetObject(so, "_toggleOff", Load("controls/toggle_off"));
            so.ApplyModifiedPropertiesWithoutUndo();
            panel.gameObject.SetActive(false);
            return screen;
        }

        static float RowTop(int row) => SettingsTop + row * SettingsRow;

        /// <summary>Centro vertical da linha, a partir do topo do painel (y para baixo).</summary>
        static float RowCenter(int row) => RowTop(row) + SettingsRow * 0.5f;

        /// <summary>Slider de 0 a 1 em escala 2 (trilho, preenchimento e alça do kit) e o valor em % à direita.</summary>
        static void BuildSliderRow(Transform panel, int row, SerializedObject so, string sliderField, string valueField)
        {
            const float width = 330f;
            Slider slider = BuildSlider(panel, "Slider" + row, new Vector2(SettingsControlX, RowCenter(row)), width);
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.value = 1f;

            Text value = BuildText(panel, "Valor" + row, "100%", TextSmall, Ink, TextAnchor.MiddleRight);
            float valueX = SettingsControlX + width + 8;
            Place(value.rectTransform, new Vector2(valueX, -RowTop(row)), new Vector2(SettingsWidth - 40 - valueX, SettingsRow));
            SetObject(so, sliderField, slider);
            SetText(so, valueField, value);
        }

        /// <summary>
        /// Slider do kit em escala 2 (trilho, preenchimento e alça), 56 px de altura; <paramref name="leftCenter"/> é a borda
        /// esquerda e o centro vertical a partir do canto superior esquerdo do pai (y para baixo). Faixa e valor ficam com quem chama.
        /// </summary>
        static Slider BuildSlider(Transform parent, string name, Vector2 leftCenter, float width)
        {
            const float scale = 2f, halfHandle = 9f * scale;
            var go = new GameObject(name, typeof(RectTransform), typeof(Slider));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 0.5f);
            rect.anchoredPosition = new Vector2(leftCenter.x, -leftCenter.y);
            rect.sizeDelta = new Vector2(width, 56);

            Image track = BuildScaledSprite(go.transform, "Trilho", "sliders/slider_track", scale);
            var trackRect = track.rectTransform;
            trackRect.anchorMin = new Vector2(0, 0.5f);
            trackRect.anchorMax = new Vector2(1, 0.5f);
            trackRect.sizeDelta = new Vector2(0, 12 * scale);
            track.raycastTarget = true; // clicar no trilho também move o valor

            var fillArea = new GameObject("AreaPreenchimento", typeof(RectTransform));
            fillArea.layer = go.layer;
            fillArea.transform.SetParent(go.transform, false);
            var fillAreaRect = (RectTransform)fillArea.transform;
            fillAreaRect.anchorMin = new Vector2(0, 0.5f);
            fillAreaRect.anchorMax = new Vector2(1, 0.5f);
            // A alça percorre só [halfHandle, width - halfHandle]. A área do preenchimento tem o mesmo curso
            // (encolhida uma alça à direita) e o preenchimento passa meia alça além da âncora: assim ele começa
            // no início do trilho e termina sempre no centro da alça.
            fillAreaRect.offsetMin = new Vector2(0, -6 * scale);
            fillAreaRect.offsetMax = new Vector2(-2 * halfHandle, 6 * scale);
            Image fill = BuildScaledSprite(fillArea.transform, "Preenchimento", "sliders/slider_fill", scale);
            Stretch(fill.rectTransform);
            fill.rectTransform.offsetMax = new Vector2(halfHandle, 0); // o Slider só mexe nas âncoras do preenchimento

            var handleArea = new GameObject("AreaAlca", typeof(RectTransform));
            handleArea.layer = go.layer;
            handleArea.transform.SetParent(go.transform, false);
            var handleAreaRect = (RectTransform)handleArea.transform;
            handleAreaRect.anchorMin = Vector2.zero;
            handleAreaRect.anchorMax = Vector2.one;
            handleAreaRect.offsetMin = new Vector2(halfHandle, 0); // meia alça de folga: ela não sai do trilho nos extremos
            handleAreaRect.offsetMax = new Vector2(-halfHandle, 0);
            Image handle = BuildScaledSprite(handleArea.transform, "Alca", "sliders/slider_handle", scale);
            handle.type = Image.Type.Simple;
            handle.raycastTarget = true;
            // O Slider estica a alça na altura da área (56 = 28 px do sprite em escala 2): só a largura vai no sizeDelta.
            handle.rectTransform.sizeDelta = new Vector2(2 * halfHandle, 0);

            var slider = go.GetComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.transition = Selectable.Transition.None;
            slider.direction = Slider.Direction.LeftToRight;
            return slider;
        }

        /// <summary>Seletor com duas setas e o valor escolhido no meio.</summary>
        static void BuildCyclerRow(Transform panel, int row, SerializedObject so, string previousField, string nextField, string valueField)
        {
            const float arrow = 52f, span = 440f;
            Button previous = BuildArrowButton(panel, "Anterior" + row, "icons/arrow_left", new Vector2(SettingsControlX, -RowCenter(row)), arrow);
            Button next = BuildArrowButton(panel, "Proximo" + row, "icons/arrow_right",
                                           new Vector2(SettingsControlX + span - arrow, -RowCenter(row)), arrow);
            Text value = BuildText(panel, "Valor" + row, "", TextSmall, Ink, TextAnchor.MiddleCenter);
            Place(value.rectTransform, new Vector2(SettingsControlX + arrow, -RowTop(row)), new Vector2(span - 2 * arrow, SettingsRow));
            SetObject(so, previousField, previous);
            SetObject(so, nextField, next);
            SetText(so, valueField, value);
        }

        static Button BuildArrowButton(Transform panel, string name, string icon, Vector2 position, float size)
        {
            Image image = BuildSprite(panel, name, "buttons/icon_button", new Vector2(0, 1), new Vector2(0, 1), position, new Vector2(size, size));
            image.rectTransform.pivot = new Vector2(0, 0.5f);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                pressedSprite = Load("buttons/icon_button_focus"),
                disabledSprite = Load("buttons/icon_button_disabled"),
            };
            Image iconImage = BuildSprite(image.transform, "Icone", icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                          Vector2.zero, new Vector2(28, 22));
            iconImage.type = Image.Type.Simple;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            iconImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            return button;
        }

        /// <summary>Interruptor liga/desliga (sprites <c>controls/toggle_*</c> em escala 2); a tela troca o sprite.</summary>
        static void BuildToggleRow(Transform panel, int row, SerializedObject so, string buttonField, string imageField)
        {
            Image image = BuildScaledSprite(panel, "Interruptor" + row, "controls/toggle_on", 2f);
            image.type = Image.Type.Simple;
            image.raycastTarget = true;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 0.5f);
            rect.anchoredPosition = new Vector2(SettingsControlX, -RowCenter(row));
            rect.sizeDelta = new Vector2(50 * 2, 26 * 2);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            SetObject(so, buttonField, button);
            SetObject(so, imageField, image);
        }

        /// <summary>Sprite do kit geral desenhado a <paramref name="scale"/> pixels de canvas por pixel de sprite (9-slice incluso).</summary>
        static Image BuildScaledSprite(Transform parent, string name, string key, float scale)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = Load(key);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f / scale;
            image.raycastTarget = false;
            return image;
        }

        // ---------------------------------------------------------------- tela de evolução (árvore)

        const string Kit = SkillTreeSpriteImporter.Folder;
        // O kit é pixel art: 1 pixel do sprite = 2 pixels do canvas (1920x1080), então tudo sai crisp.
        const float PixelScale = 2f;
        /// <summary>Meia diagonal do losango visível nos sprites <c>Nodes/diamond_*</c> (56 px, losango de 35 px).</summary>
        const float NodeHalfDiagonal = 17.5f;

        static readonly Color Green = new Color(0.55f, 0.78f, 0.35f);
        static readonly Color Muted = new Color(0.72f, 0.66f, 0.55f);

        static Sprite LoadKit(string key)
        {
            string path = $"{Kit}/{key}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                Debug.LogError($"[AntFarmHudSetup] Sprite da árvore ausente: {path}");
            return sprite;
        }

        /// <summary>
        /// Tela de evolução em tela cheia: fundo de terra, título, nutrientes, VOLTAR, o formigueiro em níveis (documento 46),
        /// painel de detalhe e legenda. Fica por último sob o canvas para cobrir o resto do HUD. Os nós seguem a ordem de
        /// <see cref="SkillTreeScreen.NodesOf"/>, que é o que o <see cref="SkillTreeScreen"/> espera.
        /// </summary>
        static GameObject BuildTreeScreen(Transform root, AntFarmGame game)
        {
            var go = new GameObject("TelaEvolucao", typeof(RectTransform), typeof(Image), typeof(SkillTreeScreen));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(root, false);
            Stretch((RectTransform)go.transform);
            var background = go.GetComponent<Image>();
            // Fundo desfocado e mais escuro (pedido do desenvolvedor em 2026-10-26): a terra não se mistura com os nós e as linhas.
            background.sprite = LoadKit("Backgrounds/skill_tree_earth_1920x1080_blur");
            background.type = Image.Type.Simple;
            background.raycastTarget = true;
            Transform screen = go.transform;
            var so = new SerializedObject(go.GetComponent<SkillTreeScreen>());
            SetObject(so, "_game", game);

            // --- cabeçalho
            Text title = BuildText(screen, "Titulo", "EVOLUÇÃO DA COLÔNIA", TextTitle, Cream, TextAnchor.UpperLeft);
            PlaceTop(title.rectTransform, new Vector2(70, 34), new Vector2(980, 60));
            title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3, -3);
            Image leaf = BuildKitImage(screen, "IconeFolha", "UI/icon_leaf", new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, 1f);
            PlaceTop(leaf.rectTransform, new Vector2(1160, 40), new Vector2(48, 48));
            Text nutrients = BuildText(screen, "Nutrientes", "", TextLarge, Cream, TextAnchor.MiddleLeft);
            PlaceTop(nutrients.rectTransform, new Vector2(1224, 40), new Vector2(280, 48));
            SetText(so, "_nutrients", nutrients);
            Text depth = BuildText(screen, "Profundidade", "", TextMedium, Green, TextAnchor.MiddleLeft);
            PlaceTop(depth.rectTransform, new Vector2(1240, 136), new Vector2(560, 36));
            SetText(so, "_depth", depth);
            BuildTreeTabs(screen, so);
            BuildTreeSearch(screen, so);
            Button back = BuildKitButton(screen, "Voltar", "Buttons/button_back", new Vector2(1920 - 70 - 270, 34), new Vector2(270, 64),
                                         "VOLTAR", Ink, TextSmall, out _);
            SetObject(so, "_backButton", back);
            Image rule = BuildPlain(screen, "Linha", new Color(0.45f, 0.36f, 0.26f, 0.9f));
            PlaceTop(rule.rectTransform, new Vector2(70, 118), new Vector2(1780, 2));

            // --- EXPLORAR: o formigueiro (documento 46); MELHORIAS: filtros e lista dos compráveis (REQ-206, etapa 5)
            Transform page = BuildPage(screen, "PaginaFormigueiro");
            BuildAnthillPage(page, so, "_tree");
            SetObject(so, "_explorePage", page.gameObject);
            BuildUpgradesPage(screen, so);

            // --- detalhe do nó escolhido (canto inferior direito)
            Image detail = BuildKitImage(screen, "Detalhe", "Panels/skill_details_panel", new Vector2(1, 0), new Vector2(1, 0),
                                         new Vector2(-40, 40), PixelScale);
            detail.type = Image.Type.Sliced;
            detail.pixelsPerUnitMultiplier = 1f / PixelScale;
            detail.rectTransform.pivot = new Vector2(1, 0);
            detail.rectTransform.sizeDelta = new Vector2(640, 420);
            Text nodeTitle = BuildText(detail.transform, "NoTitulo", "", TextMedium, Cream, TextAnchor.UpperLeft);
            nodeTitle.horizontalOverflow = HorizontalWrapMode.Wrap; // nomes longos quebram em duas linhas
            nodeTitle.lineSpacing = 1.4f; // a fonte tem altura de linha igual ao corpo: sem folga as linhas se tocam
            Place(nodeTitle.rectTransform, new Vector2(24, -16), new Vector2(592, 66));
            Text effect = BuildText(detail.transform, "NoEfeito", "", TextSmall, Green, TextAnchor.UpperLeft);
            effect.horizontalOverflow = HorizontalWrapMode.Wrap;
            effect.lineSpacing = 1.5f;
            Place(effect.rectTransform, new Vector2(24, -90), new Vector2(592, 66));
            Text info = BuildText(detail.transform, "NoInfo", "", TextSmall, Muted, TextAnchor.UpperLeft);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            info.lineSpacing = 1.5f;
            Place(info.rectTransform, new Vector2(24, -162), new Vector2(592, 120));
            Button buy = BuildKitButton(detail.transform, "Comprar", "Buttons/button_unlock", new Vector2(0, 0), new Vector2(592, 60),
                                        "DESBLOQUEAR", Cream, TextMedium, out Image buyImage);
            var buyRect = (RectTransform)buy.transform;
            buyRect.anchorMin = buyRect.anchorMax = new Vector2(0.5f, 0);
            buyRect.pivot = new Vector2(0.5f, 0);
            buyRect.anchoredPosition = new Vector2(0, 24);
            SetText(so, "_title", nodeTitle);
            SetText(so, "_effect", effect);
            SetText(so, "_info", info);
            SetObject(so, "_buyButton", buy);
            SetObject(so, "_buyImage", buyImage);
            SetText(so, "_buyLabel", buy.transform.Find("Texto").GetComponent<Text>());

            // Sem o seletor ×1 / ×10 / MÁX desde a etapa 5 do REQ-206: comprar é sempre um nível.
            BuildDetailModes(detail, so);

            AvoidWithEdgeMarkers(page.GetComponentInChildren<TreeEdgeMarkers>(true), detail.rectTransform);
            // A lista da busca fica por cima de tudo (árvore e detalhe).
            BuildTreeSearchList(screen, so);

            SetObject(so, "_diamondComplete", LoadKit("Nodes/diamond_complete"));
            SetObject(so, "_diamondAcquired", LoadKit("Nodes/diamond_acquired"));
            SetObject(so, "_diamondAvailable", LoadKit("Nodes/diamond_available"));
            SetObject(so, "_diamondLocked", LoadKit("Nodes/diamond_locked"));
            SetObject(so, "_diamondRoot", LoadKit("Nodes/diamond_root"));
            so.ApplyModifiedPropertiesWithoutUndo();
            go.SetActive(false);
            return go;
        }

        // ---------------------------------------------------------------- peças

        /// <summary>
        /// Nó em camadas (losango, ícone, cadeado, anel de seleção, rótulo) com o botão num filho transparente de 76x76.
        /// <paramref name="position"/> está no sistema da tela (origem no canto superior esquerdo, y para baixo).
        /// </summary>
        static readonly Color SearchMarkColor = new Color(1f, 0.82f, 0.3f, 1f);

        /// <summary>
        /// Busca da tela Evolução (pedido do desenvolvedor em 2026-12-05): campo à direita das abas MELHORIAS e EXPLORAR
        /// (REQ-206, etapa 5); a contagem dos achados virou o cabeçalho da lista da busca. InputField legado, como o resto do
        /// HUD (Text com a Press Start 2P).
        /// </summary>
        static void BuildTreeSearch(Transform screen, SerializedObject so)
        {
            Image box = BuildSprite(screen, "Busca", "panels/panel_plain", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero,
                                    SearchBoxSize);
            PlaceTop(box.rectTransform, SearchBoxTop, SearchBoxSize);
            var field = box.gameObject.AddComponent<InputField>();
            field.targetGraphic = box;
            field.transition = Selectable.Transition.None;
            Text placeholder = BuildText(box.transform, "Dica", "BUSCAR: NOME OU EFEITO", TextSmall, Muted, TextAnchor.MiddleLeft);
            Text typed = BuildText(box.transform, "Texto", "", TextSmall, Ink, TextAnchor.MiddleLeft);
            typed.supportRichText = false;
            foreach (Text t in new[] { placeholder, typed })
            {
                RectTransform r = t.rectTransform;
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = new Vector2(16, 4);
                r.offsetMax = new Vector2(-16, -4);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            field.textComponent = typed;
            field.placeholder = placeholder;
            field.lineType = InputField.LineType.SingleLine;
            field.characterLimit = 32;
            field.caretColor = Ink;
            field.customCaretColor = true;
            field.caretWidth = 2;
            field.selectionColor = new Color(0.55f, 0.75f, 0.35f, 0.6f);
            SetObject(so, "_search", field);
        }

        static SkillNodeWidget BuildNode(Transform parent, string name, string label, Vector2 position, string icon, string iconLocked,
                                         float iconSize, bool isRoot, out Button button, bool kitIcon = false, string badge = null)
        {
            var go = new GameObject("No" + name, typeof(RectTransform), typeof(SkillNodeWidget));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            PlaceCentered(rect, position, new Vector2(56 * PixelScale, 56 * PixelScale));

            Image diamond = BuildKitImage(go.transform, "Losango", "Nodes/diamond_locked", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                          Vector2.zero, PixelScale);
            diamond.rectTransform.sizeDelta = rect.sizeDelta;
            // Níveis comprados de uma galeria: o losango adquirido sobe de baixo para cima por cima do de base.
            Image fill = BuildKitImage(go.transform, "Preenchimento", "Nodes/diamond_acquired", new Vector2(0.5f, 0.5f),
                                       new Vector2(0.5f, 0.5f), Vector2.zero, PixelScale);
            fill.rectTransform.sizeDelta = rect.sizeDelta;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Vertical;
            fill.fillOrigin = (int)Image.OriginVertical.Bottom;
            fill.fillAmount = 0f;
            fill.raycastTarget = false;
            fill.enabled = false;
            Image iconImage = kitIcon
                ? BuildKitImage(go.transform, "Icone", icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, 1f)
                : BuildSprite(go.transform, "Icone", icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one);
            iconImage.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
            iconImage.type = Image.Type.Simple;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            iconImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            Image padlock = BuildKitImage(go.transform, "Cadeado", "UI/icon_lock_small", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                          new Vector2(34, -26), PixelScale);
            padlock.enabled = !isRoot; // o centro nunca é bloqueado
            // Selo do tipo de efeito (REQ-162): círculo escuro com anel claro e o desenho do selo, no canto inferior esquerdo.
            Image badgeBack = null, badgeIcon = null;
            if (badge != null)
            {
                badgeBack = BuildSprite(go.transform, "SeloFundo", BadgeBack, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                        BadgeOffset, Vector2.one);
                badgeIcon = BuildSprite(go.transform, "Selo", badge, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                        BadgeOffset, Vector2.one);
                foreach (Image part in new[] { badgeBack, badgeIcon })
                {
                    part.type = Image.Type.Simple;
                    part.raycastTarget = false;
                    part.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    part.rectTransform.sizeDelta = part.sprite != null ? part.sprite.rect.size * PixelScale : Vector2.zero;
                }
            }
            Image ring = BuildKitImage(go.transform, "Selecao", "Effects/selection_ring", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                       Vector2.zero, PixelScale);
            ring.rectTransform.sizeDelta = rect.sizeDelta;
            ring.enabled = false;
            // O anel fica atrás do selo: a quina inferior esquerda cobria o selo do nó selecionado.
            if (badgeBack != null)
                ring.transform.SetSiblingIndex(badgeBack.transform.GetSiblingIndex());
            // Marca da busca da tela Evolução: o anel de seleção maior e dourado, atrás do losango.
            Image searchMark = null;
            if (!isRoot)
            {
                searchMark = BuildKitImage(go.transform, "Busca", "Effects/selection_ring", new Vector2(0.5f, 0.5f),
                                           new Vector2(0.5f, 0.5f), Vector2.zero, PixelScale);
                searchMark.rectTransform.sizeDelta = rect.sizeDelta * 1.35f;
                searchMark.color = SearchMarkColor;
                searchMark.raycastTarget = false;
                searchMark.enabled = false;
                searchMark.transform.SetAsFirstSibling();
            }
            Text text = null;
            if (!string.IsNullOrEmpty(label))
            {
                // O centro leva o rótulo ao lado; os demais nós, embaixo.
                text = BuildText(go.transform, "Rotulo", label, TextMedium, isRoot ? Muted : Cream,
                                 isRoot ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
                PlaceCentered(text.rectTransform, isRoot ? new Vector2(170, 0) : new Vector2(0, -58), new Vector2(isRoot ? 200 : 160, 32), relative: true);
                text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
            }

            var hit = new GameObject("Clique", typeof(RectTransform), typeof(Image), typeof(Button));
            hit.layer = LayerMask.NameToLayer("UI");
            hit.transform.SetParent(go.transform, false);
            var hitRect = (RectTransform)hit.transform;
            hitRect.anchorMin = hitRect.anchorMax = hitRect.pivot = new Vector2(0.5f, 0.5f);
            hitRect.anchoredPosition = Vector2.zero;
            hitRect.sizeDelta = new Vector2(76, 76);
            var hitImage = hit.GetComponent<Image>();
            hitImage.color = new Color(1, 1, 1, 0);
            button = hit.GetComponent<Button>();
            button.targetGraphic = hitImage;
            button.transition = Selectable.Transition.None;

            var widget = go.GetComponent<SkillNodeWidget>();
            // Só o losango visível recebe o clique, sem crescer com o pulso da seleção: o vizinho coberto pelo nó selecionado
            // continua clicável (relato do desenvolvedor em 2026-10-26).
            var hitSo = new SerializedObject(hit.AddComponent<DiamondHitArea>());
            hitSo.FindProperty("_halfDiagonal").floatValue = NodeHalfDiagonal * PixelScale;
            SetObject(hitSo, "_widget", widget);
            hitSo.ApplyModifiedPropertiesWithoutUndo();
            var so = new SerializedObject(widget);
            SetObject(so, "_button", button);
            SetObject(so, "_diamond", diamond);
            SetObject(so, "_fill", fill);
            SetObject(so, "_icon", iconImage);
            SetObject(so, "_ring", ring);
            SetObject(so, "_searchMark", searchMark);
            SetObject(so, "_lock", padlock);
            SetObject(so, "_badge", badgeIcon);
            SetObject(so, "_badgeBack", badgeBack);
            SetObject(so, "_label", text);
            SetObject(so, "_iconNormal", iconImage.sprite);
            SetObject(so, "_iconLocked", iconLocked == null ? null : LoadKit(iconLocked));
            so.FindProperty("_root").boolValue = isRoot;
            so.ApplyModifiedPropertiesWithoutUndo();
            return widget;
        }

        static void WriteLinks(SerializedObject so, string field,
                               System.Collections.Generic.List<(TunnelPathGraphic path, int parent, int child, bool cross, Text label)> links)
        {
            SerializedProperty list = so.FindProperty(field);
            list.arraySize = links.Count;
            for (int i = 0; i < links.Count; i++)
            {
                SerializedProperty element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Path").objectReferenceValue = links[i].path;
                element.FindPropertyRelative("Parent").intValue = links[i].parent;
                element.FindPropertyRelative("Child").intValue = links[i].child;
                element.FindPropertyRelative("Cross").boolValue = links[i].cross;
                element.FindPropertyRelative("Label").objectReferenceValue = links[i].label;
            }
        }

        static Transform BuildPage(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            return go.transform;
        }

        static Image BuildKitImage(Transform parent, string name, string kitKey, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, float scale)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            var image = go.GetComponent<Image>();
            image.sprite = LoadKit(kitKey);
            image.type = Image.Type.Simple;
            image.raycastTarget = false;
            rect.sizeDelta = image.sprite != null ? image.sprite.rect.size * scale : Vector2.zero;
            return image;
        }

        /// <summary>
        /// Sombra da recarga do Chicote: escura, por cima do botão inteiro, recolhendo da direita para a esquerda enquanto a
        /// recarga corre (o HUD mexe no fillAmount). Sem raycast, para o clique continuar no botão.
        /// </summary>
        static void BuildWhipCooldown(SerializedObject refs, Button whip)
        {
            Image shade = BuildPlain(whip.transform, "Recarga", new Color(0.1f, 0.04f, 0.02f, 0.55f));
            RectTransform rect = shade.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(4, 4);
            rect.offsetMax = new Vector2(-4, -4);
            shade.type = Image.Type.Filled;
            shade.fillMethod = Image.FillMethod.Horizontal;
            shade.fillOrigin = (int)Image.OriginHorizontal.Left;
            shade.fillAmount = 0f;
            // Borda clara na ponta da sombra: o HUD move as âncoras dela junto com o fillAmount.
            Image edge = BuildPlain(shade.transform, "Borda", new Color(1f, 0.9f, 0.62f, 0.9f));
            RectTransform edgeRect = edge.rectTransform;
            edgeRect.anchorMin = new Vector2(1, 0);
            edgeRect.anchorMax = new Vector2(1, 1);
            edgeRect.pivot = new Vector2(0.5f, 0.5f);
            edgeRect.sizeDelta = new Vector2(4, 0);
            edgeRect.anchoredPosition = Vector2.zero;
            shade.gameObject.SetActive(false);
            SetObject(refs, "_whipCooldownFill", shade);
            SetObject(refs, "_whipCooldownEdge", edgeRect);
            SetObject(refs, "_whipIcon", whip.transform.Find("Icone").GetComponent<Image>());
        }

        static Image BuildPlain(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Botão de 9-slice do kit (borda em escala 2), com o texto por cima, posicionado pelo canto superior esquerdo da tela.</summary>
        static Button BuildKitButton(Transform parent, string name, string kitKey, Vector2 position, Vector2 size, string label,
                                     Color textColor, int fontSize, out Image image)
        {
            image = BuildKitImage(parent, name, kitKey, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, 1f);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f / PixelScale;
            image.raycastTarget = true;
            var rect = image.rectTransform;
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(position.x, -position.y);
            rect.sizeDelta = size;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            Text text = BuildText(image.transform, "Texto", label, fontSize, textColor, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            if (textColor == Cream)
                text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
            return button;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>Posiciona pelo canto superior esquerdo da tela (y para baixo).</summary>
        static void PlaceTop(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(position.x, -position.y);
            rect.sizeDelta = size;
        }

        /// <summary>
        /// Centraliza no ponto dado, no sistema da tela (y para baixo); com <paramref name="relative"/>, o ponto é um
        /// deslocamento do centro do pai (y para cima, como o anchoredPosition).
        /// </summary>
        static void PlaceCentered(RectTransform rect, Vector2 position, Vector2 size, bool relative = false)
        {
            if (relative)
            {
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = position;
            }
            else
            {
                rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(position.x, -position.y);
            }
            rect.sizeDelta = size;
        }

        /// <summary>Altura dos cartões do topo: título e valor (a linha de detalhe saiu em 2026-12-16).</summary>
        const float CardHeight = 80;

        /// <summary>Cartão do topo. Sem título (null), o valor fica centrado na altura do cartão.</summary>
        static void BuildCard(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, string icon, string title,
                              out Text value)
        {
            Image card = BuildSprite(parent, name, "panels/hud_card", anchor, anchor, position, size);
            Image iconImage = BuildSprite(card.transform, "Icone", icon, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                                          new Vector2(22, 0), new Vector2(44, 48));
            iconImage.type = Image.Type.Simple;
            iconImage.preserveAspect = true;
            if (title != null)
            {
                Text header = BuildText(card.transform, "Titulo", title, TextSmall, Ink, TextAnchor.UpperLeft);
                Place(header.rectTransform, new Vector2(78, -16), new Vector2(size.x - 92, 20));
            }
            if (title != null)
            {
                value = BuildText(card.transform, "Valor", "", TextMedium, Ink, TextAnchor.UpperLeft);
                Place(value.rectTransform, new Vector2(78, -40), new Vector2(size.x - 92, 28));
                return;
            }

            // Sem título: o cartão acompanha a largura do valor (pedido do desenvolvedor em 2026-12-16, "4000 / 4000"),
            // a partir da largura dada, crescendo para os dois lados a partir da âncora.
            value = BuildText(card.transform, "Valor", "", TextMedium, Ink, TextAnchor.MiddleLeft);
            value.horizontalOverflow = HorizontalWrapMode.Overflow;
            const int padLeft = 22, gap = 12, padRight = 24;
            var layout = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(padLeft, padRight, 0, 0);
            layout.spacing = gap;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var iconLayout = iconImage.gameObject.AddComponent<LayoutElement>();
            iconLayout.preferredWidth = 44;
            iconLayout.preferredHeight = 48;
            var valueLayout = value.gameObject.AddComponent<LayoutElement>();
            valueLayout.minWidth = size.x - padLeft - 44 - gap - padRight;
            valueLayout.preferredHeight = 28;
            card.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        static Image BuildPanelWithHeader(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, string title)
        {
            Image panel = BuildSprite(parent, name, "panels/panel_header", anchor, anchor, position, size);
            Text header = BuildText(panel.transform, "Titulo", title, TextSmall, Ink, TextAnchor.MiddleCenter);
            // A barra de madeira do sprite é fina (15 px): o título fica logo abaixo dela, no papel.
            var rect = header.rectTransform;
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.offsetMin = new Vector2(8, -42);
            rect.offsetMax = new Vector2(-8, -18);
            return panel;
        }

        static Button BuildButton(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, string icon, string label,
                                  bool interactable, out Image image)
        {
            image = BuildSprite(parent, name, "buttons/button_normal", anchor, anchor, position, size);
            image.rectTransform.pivot = new Vector2(0.5f, 1);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState { pressedSprite = Load("buttons/button_pressed"), disabledSprite = Load("buttons/button_disabled") };
            button.interactable = interactable;

            Image iconImage = BuildSprite(image.transform, "Icone", icon, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                                          new Vector2(12, 0), new Vector2(28, 28));
            iconImage.type = Image.Type.Simple;
            iconImage.preserveAspect = true;
            iconImage.color = interactable ? Color.white : new Color(1, 1, 1, 0.45f);
            Text text = BuildText(image.transform, "Texto", label, TextSmall, interactable ? Ink : InkDisabled, TextAnchor.MiddleLeft);
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(50, 0);
            rect.offsetMax = new Vector2(-8, 0);
            return button;
        }

        static Button BuildIconButton(Transform parent, string name, int slot, string icon, string label, out Image image)
        {
            image = BuildSprite(parent, name, "buttons/icon_button", new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                                new Vector2(14 + slot * 64, 0), new Vector2(56, 52));
            image.rectTransform.pivot = new Vector2(0, 0.5f);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            if (icon != null)
            {
                Image iconImage = BuildSprite(image.transform, "Icone", icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                              Vector2.zero, new Vector2(24, 28));
                iconImage.type = Image.Type.Simple;
                iconImage.preserveAspect = true;
            }
            else
            {
                Text text = BuildText(image.transform, "Texto", label, TextMedium, Ink, TextAnchor.MiddleCenter);
                var rect = text.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            return button;
        }

        // ---------------------------------------------------------------- primitivas

        static Image BuildSprite(Transform parent, string name, string spriteKey, Vector2 anchorMin, Vector2 anchorMax,
                                 Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(anchorMin.x, anchorMin.y);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = Load(spriteKey);
            image.type = Image.Type.Sliced;
            image.raycastTarget = true;
            return image;
        }

        /// <summary>Ajusta um tamanho pedido ao múltiplo de 8 em uso: até 20 vira 16, até 28 vira 24, até 40 vira 32, acima disso 48.</summary>
        static int SnapTextSize(int size) => size <= 20 ? TextSmall : size <= 28 ? TextMedium : size <= 40 ? TextLarge : TextTitle;

        static Text BuildText(Transform parent, string name, string content, int size, Color color, TextAnchor alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            size = SnapTextSize(size);
            text.font = _font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Normal; // o peso vem do arquivo (Bold ou Regular), sem negrito sintético
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = content;
            // Rótulo estático: o texto vem da tabela de strings e acompanha o idioma (vazio = preenchido por código).
            LocalizationSetup.Bind(text, content);
            return text;
        }

        /// <summary>Posiciona um filho pelo canto superior esquerdo do pai.</summary>
        static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        static Sprite Load(string key)
        {
            string path = $"{Sprites}/{key}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                Debug.LogError($"[AntFarmHudSetup] Sprite ausente: {path}");
            return sprite;
        }

        static void EnsureEventSystem(Scene scene)
        {
            EventSystem existing = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EventSystem>(true)).FirstOrDefault();
            GameObject go;
            if (existing != null)
                go = existing.gameObject;
            else
            {
                go = new GameObject("EventSystem", typeof(EventSystem));
                SceneManager.MoveGameObjectToScene(go, scene);
            }
            // Input System ativo: o módulo antigo (StandaloneInputModule) não funciona.
            foreach (StandaloneInputModule old in go.GetComponents<StandaloneInputModule>())
                Object.DestroyImmediate(old);
            if (!go.TryGetComponent(out InputSystemUIInputModule _))
                go.AddComponent<InputSystemUIInputModule>();
        }

        static void SetText(SerializedObject o, string field, Text value) => SetObject(o, field, value);

        static void SetObject(SerializedObject o, string field, Object value) =>
            o.FindProperty(field).objectReferenceValue = value;

        static void SetArray<T>(SerializedObject o, string field, T[] values) where T : Object
        {
            SerializedProperty list = o.FindProperty(field);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
