using Fabula.Incrementant.Texts;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.Tutorial
{
    /// <summary>
    /// Tutorial guiado do Novo jogo (REQ-182): a colônia começa sem formigueiro e o jogador aprende fazendo, nesta ordem, o
    /// Dedo, o chicote, a função da rainha, cavar, a ordem da aba Trabalho, a sala de folhas em nutrientes, a coleta da grama, o
    /// primeiro nutriente e a sala da rainha. Cada etapa só avança pela ação (<see cref="TutorialProgress"/>); o
    /// pop-up lateral destaca o menu a usar e o botão "Ver objetivo" leva a câmera ao lugar da etapa. O jogo corre; só os
    /// ataques de cupins ficam desligados até o fim. Os pop-ups e botões vêm montados pelo setup do HUD
    /// (<c>Incrementant/Setup/Montar HUD da partida</c>); a moldura de destaque é criada aqui. Regras: <c>TutorialGuide.md</c>.
    /// </summary>
    public sealed class TutorialDirector : MonoBehaviour
    {
        [SerializeField] AntFarmGame _game;
        [SerializeField] AntFarmHud _hud;

        [Header("Pop-up central (boas-vindas e despedida)")]
        [SerializeField] GameObject _modal;
        [SerializeField] RectTransform _modalPanel;
        [SerializeField] Text _modalTitle;
        [SerializeField] Text _modalText;
        [SerializeField] Button _modalButton;
        [SerializeField] Text _modalButtonLabel;

        [Header("Pop-up lateral (etapa atual)")]
        [SerializeField] GameObject _side;
        [SerializeField] RectTransform _sidePanel;
        [SerializeField] Text _sideTitle;
        [SerializeField] Text _sideText;
        [SerializeField] Text _sideCounter;
        [SerializeField] Button _objectiveButton;
        [SerializeField] Text _objectiveLabel;

        [Header("Botão fixo")]
        [SerializeField] Button _skipButton;

        /// <summary>
        /// Uma etapa: o caminho de peças do HUD até a ferramenta (menu, submenu, botão), título e texto (chaves da tabela).
        /// O destaque vai na peça mais funda que está visível: o menu fechado, depois o submenu, depois o botão da ferramenta.
        /// </summary>
        readonly struct Stage
        {
            public readonly AntFarmHud.Spot[] Path;
            public readonly string Title, Text;

            public Stage(string title, string text, params AntFarmHud.Spot[] path)
            {
                Path = path;
                Title = title;
                Text = text;
            }
        }

        // Um por TutorialStep, na mesma ordem (menos Done, que é a despedida).
        static readonly Stage[] Stages =
        {
            new Stage("tutorial.finger.title", "tutorial.finger", AntFarmHud.Spot.PaintMenu, AntFarmHud.Spot.FingerBrush),
            new Stage("tutorial.whip.title", "tutorial.whip", AntFarmHud.Spot.PaintMenu, AntFarmHud.Spot.WhipBrush),
            new Stage("tutorial.profession.title", "tutorial.profession", AntFarmHud.Spot.QueenMenu,
                      AntFarmHud.Spot.QueenJobSelector, AntFarmHud.Spot.QueenWorkerJob),
            new Stage("tutorial.dig.title", "tutorial.dig", AntFarmHud.Spot.OrdersMenu, AntFarmHud.Spot.DigBrush),
            new Stage("tutorial.priority.title", "tutorial.priority", AntFarmHud.Spot.ColonyButton,
                      AntFarmHud.Spot.ColonyWorkTab, AntFarmHud.Spot.WorkPriorityUp),
            new Stage("tutorial.leafroom.title", "tutorial.leafroom",
                      AntFarmHud.Spot.EnvironmentMenu, AntFarmHud.Spot.WasteMenu, AntFarmHud.Spot.LeafNutrientBrush),
            new Stage("tutorial.collect.title", "tutorial.collect", AntFarmHud.Spot.OrdersMenu, AntFarmHud.Spot.CollectBrush),
            new Stage("tutorial.firstnutrient.title", "tutorial.firstnutrient", AntFarmHud.Spot.NutrientsCard),
            new Stage("tutorial.queenroom.title", "tutorial.queenroom", AntFarmHud.Spot.EnvironmentMenu, AntFarmHud.Spot.QueenRoomBrush),
        };

        const float CameraSeconds = 1.8f, ObjectiveSeconds = 0.8f, RefreshSeconds = 0.25f;
        const float SideWidth = 600f, ModalWidth = 900f, PopupGap = 28f, ScreenMargin = 20f, BottomBarClearance = 150f;
        // Borda direita da coluna do menu Colônia, em unidades do canvas a partir da esquerda (layout do setup do HUD).
        const float ColonyMenuRight = 300f;
        static readonly Color Gold = new Color(1f, 0.66f, 0.1f);

        bool _welcome;
        bool _begun;
        int _generation;
        bool _raidsWere;
        bool _stormsWere;
        bool _leafRoomReady;
        bool _nutrientGiven;
        const int FirstNutrientGift = 1;
        bool _inputLocked;
        float _nextRefresh;
        string _lastSideText, _lastModalText;
        TutorialProgress _progress;

        RectTransform _root;
        HighlightFrame _frame;
        readonly Vector3[] _corners = new Vector3[4];

        bool Farewell => _progress != null && _progress.Finished;

        /// <summary>O pop-up central está na tela: o ESC não abre o menu e o mundo fica travado.</summary>
        public bool ModalOpen => _begun && (_welcome || Farewell);

        /// <summary>A etapa atual pede um botão do menu Colônia: o HUD mantém a coluna aberta (ela fica recuada fora disso).</summary>
        public bool HoldsColonyMenu
        {
            get
            {
                if (!_begun || ModalOpen)
                    return false;
                AntFarmHud.Spot[] path = Stages[(int)_progress.Step].Path;
                AntFarmHud.Spot? spot = path.Length > 0 ? path[0] : (AntFarmHud.Spot?)null;
                return spot == AntFarmHud.Spot.PaintMenu || spot == AntFarmHud.Spot.OrdersMenu || spot == AntFarmHud.Spot.EnvironmentMenu || spot == AntFarmHud.Spot.ColonyButton;
            }
        }

        // ---------------------------------------------------------------- ciclo de vida

        void Awake()
        {
            if (_game == null || _hud == null || _modal == null || _modalPanel == null || _modalTitle == null || _modalText == null ||
                _modalButton == null || _modalButtonLabel == null || _side == null || _sidePanel == null || _sideTitle == null ||
                _sideText == null || _sideCounter == null || _objectiveButton == null || _objectiveLabel == null || _skipButton == null)
            {
                Debug.LogError($"{name}: TutorialDirector com referências faltando (rode Incrementant/Setup/Montar HUD da partida).", this);
                enabled = false;
                return;
            }
            _root = (RectTransform)transform;
            HideAll();
        }

        void OnEnable()
        {
            if (_modalButton == null)
                return;
            _modalButton.onClick.AddListener(CloseModal);
            _objectiveButton.onClick.AddListener(ShowObjective);
            _skipButton.onClick.AddListener(Finish);
        }

        void OnDisable()
        {
            if (_modalButton == null)
                return;
            _modalButton.onClick.RemoveListener(CloseModal);
            _objectiveButton.onClick.RemoveListener(ShowObjective);
            _skipButton.onClick.RemoveListener(Finish);
        }

        void Start()
        {
            // Só roda quando o jogador escolheu Jogar tutorial no Novo jogo do menu principal (escolha pedida em 2026-12-10)
            // e o mapa nasceu no começo do tutorial (sem formigueiro). Ficam sem: Pular tutorial, a vitrine do menu, a partida
            // continuada de um save e a cena AntFarm aberta direto no Editor.
            if (_game.Showcase || !_game.TutorialRequested || !_game.TutorialStart || _game.StartedFromSave || _game.Colony == null)
            {
                enabled = false;
                return;
            }
            _generation = _game.Generation;
            _frame = HighlightFrame.Create(_root, "Destaque");
            _progress = new TutorialProgress(_game.Grid, _game.Colony, _game.Layout.Nest);
            // Sem ataque durante o tutorial: o relógio dos cupins só volta a andar quando ele termina.
            _raidsWere = _game.Colony.RaidsEnabled;
            _game.Colony.RaidsEnabled = false;
            // Sem chuva também (pedido do desenvolvedor em 2026-12-10): o sorteio das chuvas volta no fim.
            _stormsWere = _game.AutomaticStorms;
            _game.AutomaticStorms = false;
            _game.ClearWeather();
            // Pausado só nas boas-vindas; as etapas precisam das formigas trabalhando.
            _game.SetPaused(true);
            // Abre pela vista mais ampla e desce até a rainha, na superfície; o pop-up fica na parte de cima da tela.
            Vector2Int nest = _game.Layout.Nest;
            _game.FrameCellsFromOverview(new Rect(nest.x - 20, nest.y - 12, 40, 22), CameraSeconds, 0.42f, new Vector2(0.5f, 0.3f));
            _begun = true;
            _welcome = true;
        }

        void HideAll()
        {
            _modal.SetActive(false);
            _side.SetActive(false);
            _skipButton.gameObject.SetActive(false);
        }

        void CloseModal()
        {
            if (Farewell)
            {
                Finish();
                return;
            }
            _welcome = false;
            _game.SetPaused(false);
            _nextRefresh = 0f;
        }

        void ShowObjective()
        {
            if (_begun && !ModalOpen)
                _game.FocusCell(_progress.Objective(), ObjectiveSeconds);
        }

        void Finish()
        {
            if (_begun)
            {
                if (_game.Colony != null && _generation == _game.Generation)
                {
                    _game.Colony.RaidsEnabled = _raidsWere;
                    _game.AutomaticStorms = _stormsWere;
                }
                _game.SetPaused(false);
            }
            SetInputLocked(false);
            HideAll();
            _frame?.Hide();
            _begun = false;
            enabled = false;
        }

        void SetInputLocked(bool locked)
        {
            if (_inputLocked == locked)
                return;
            _inputLocked = locked;
            _game.InputLocked = locked;
        }

        // ---------------------------------------------------------------- um quadro

        void Update()
        {
            if (!_begun)
                return;
            if (_game.Colony == null || _generation != _game.Generation)
            {
                // Mapa novo ou save carregado no meio do tutorial: ele termina (só volta no próximo Novo jogo).
                Finish();
                return;
            }

            if (!_welcome && !Farewell && Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + RefreshSeconds;
                bool advanced = _progress.Refresh();
                // Sem espera pelo primeiro nutriente (pedido do desenvolvedor em 2026-12-11): ao chegar à etapa, a rainha já o
                // recebe e o tutorial segue na mesma rodada para a sala da rainha.
                if (_progress.Step == TutorialStep.FirstNutrient && !_nutrientGiven)
                {
                    _nutrientGiven = true;
                    _game.Colony.GiveQueenNutrients(FirstNutrientGift);
                    advanced |= _progress.Refresh();
                }
                if (advanced)
                    GameAudio.Play(SfxId.UiConfirm);
                // A primeira sala de folhas já nasce pronta: paredes rebocadas na hora, produz a 100% (decisão de 2026-12-10).
                if (!_leafRoomReady && _progress.TryGetLeafRoomCell(out Vector2Int leafCell))
                {
                    _game.Colony.MakeRoomReady(leafCell.x, leafCell.y);
                    _leafRoomReady = true;
                }
            }

            bool modal = ModalOpen;
            SetInputLocked(modal);
            if (_modal.activeSelf != modal)
                _modal.SetActive(modal);
            if (_side.activeSelf == modal)
                _side.SetActive(!modal);
            bool skip = !Farewell; // na despedida, fechar já encerra o tutorial
            if (_skipButton.gameObject.activeSelf != skip)
                _skipButton.gameObject.SetActive(skip);

            RectTransform target = null;
            if (modal)
                ShowModal();
            else
            {
                Stage stage = Stages[(int)_progress.Step];
                // A tela de evolução cobre o HUD: a moldura não aponta para um botão escondido debaixo dela.
                if (!_hud.TreeOpen)
                    target = DeepestVisible(stage.Path);
                ShowSide(stage, stage.Path.Length > 0 ? _hud.SpotRect(stage.Path[0]) : null);
            }
            ShowHighlight(target);
        }

        /// <summary>A peça mais funda do caminho que está na tela (os botões dos submenus só aparecem com o menu aberto).</summary>
        RectTransform DeepestVisible(AntFarmHud.Spot[] path)
        {
            for (int i = path.Length - 1; i >= 0; i--)
            {
                RectTransform rect = _hud.SpotRect(path[i]);
                if (rect != null && rect.gameObject.activeInHierarchy)
                    return rect;
            }
            return null;
        }

        // ---------------------------------------------------------------- apresentação

        void ShowModal()
        {
            bool welcome = _welcome;
            string text = Loc.T(welcome ? "tutorial.welcome" : "tutorial.farewell");
            _modalTitle.text = Loc.T(welcome ? "tutorial.title.welcome" : "tutorial.title.farewell");
            if (_lastModalText != text)
            {
                _lastModalText = text;
                _modalText.text = text;
            }
            _modalButtonLabel.text = Loc.T(welcome ? "tutorial.start" : "tutorial.explore");
            // título (32 + folga), texto, botão (56 + folga) e margens.
            _modalPanel.sizeDelta = new Vector2(ModalWidth, 36f + 64f + TextHeight(_modalText, text) + 32f + 56f + 36f);
            _modalPanel.anchorMin = _modalPanel.anchorMax = _modalPanel.pivot = new Vector2(0.5f, 0.5f);
            // Parte de cima da tela: a câmera enquadra a rainha embaixo.
            _modalPanel.anchoredPosition = new Vector2(0f, _root.rect.height * 0.5f - _modalPanel.sizeDelta.y * 0.5f - 90f);
        }

        /// <param name="anchor">Primeira peça do caminho (o menu): o pop-up fica no lugar dela, sem pular quando o submenu abre.</param>
        void ShowSide(Stage stage, RectTransform anchor)
        {
            string text = Loc.T(stage.Text);
            string status = StatusText();
            if (!string.IsNullOrEmpty(status))
                text += "\n\n" + status;
            _sideTitle.text = Loc.T(stage.Title);
            if (_lastSideText != text)
            {
                _lastSideText = text;
                _sideText.text = text;
            }
            _sideCounter.text = $"{(int)_progress.Step + 1}/{Stages.Length}";
            _objectiveLabel.text = Loc.T("tutorial.objective");
            // título (24 + folga), texto, botão (48 + folga) e margens.
            float height = 28f + 40f + TextHeight(_sideText, text) + 24f + 48f + 28f;
            _sidePanel.sizeDelta = new Vector2(SideWidth, height);
            _sidePanel.anchorMin = _sidePanel.anchorMax = _sidePanel.pivot = new Vector2(0.5f, 0.5f);
            _sidePanel.anchoredPosition = SidePosition(_sidePanel.sizeDelta, anchor);
        }

        /// <summary>Linha de estado embaixo do texto: a contagem das etapas contadas (só o Dedo).</summary>
        string StatusText() =>
            _progress.Goal > 0 ? Loc.T("tutorial.status.count", _progress.Done, _progress.Goal) : null;

        float TextHeight(Text text, string content)
        {
            Vector2 size = text.rectTransform.rect.size;
            TextGenerationSettings settings = text.GetGenerationSettings(new Vector2(size.x, 0f));
            return text.cachedTextGenerator.GetPreferredHeight(content, settings) / text.pixelsPerUnit;
        }

        /// <summary>
        /// Onde o pop-up fica. Cartões do topo: embaixo do cartão. Botões da barra inferior: acima dela. Menu Colônia (no alto à
        /// esquerda) e paradas sem peça: na direita da tela, para não cobrir os submenus que o jogador abrir.
        /// </summary>
        Vector2 SidePosition(Vector2 size, RectTransform target)
        {
            Rect canvas = _root.rect;
            float x = canvas.xMax - ScreenMargin - size.x * 0.5f;
            float y = canvas.center.y;
            // Painel da colônia aberto: ele ocupa o meio da tela e o seletor da rainha fica embaixo à esquerda; o pop-up vai
            // para baixo à direita, por cima das barras de limite e acima da barra inferior.
            if (_hud.ColonyPanelOpen)
                y = canvas.yMin + BottomBarClearance + size.y * 0.5f;
            else if (target != null)
            {
                Rect t = LocalRectOf(target);
                if (t.center.y > canvas.yMax - 150f)
                {
                    // Nunca sobre a coluna do menu Colônia (esquerda, logo abaixo do cartão Nutrientes).
                    x = Mathf.Max(t.center.x, canvas.xMin + ColonyMenuRight + size.x * 0.5f);
                    y = t.yMin - PopupGap - size.y * 0.5f;
                }
                else if (t.center.y < canvas.yMin + 150f)
                {
                    x = t.xMin + size.x * 0.5f;
                    y = t.yMax + PopupGap + 40f + size.y * 0.5f;
                }
            }
            x = Mathf.Clamp(x, canvas.xMin + ScreenMargin + size.x * 0.5f, canvas.xMax - ScreenMargin - size.x * 0.5f);
            y = Mathf.Clamp(y, canvas.yMin + ScreenMargin + size.y * 0.5f, canvas.yMax - ScreenMargin - size.y * 0.5f);
            return new Vector2(x, y);
        }

        Rect LocalRectOf(RectTransform target)
        {
            target.GetWorldCorners(_corners);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, _corners[0], null, out Vector2 min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, _corners[2], null, out Vector2 max);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        void ShowHighlight(RectTransform target)
        {
            if (target == null)
            {
                _frame.Hide();
                return;
            }
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 6f);
            // Opaca e grossa: precisa se destacar até sobre a borda acesa dos botões.
            _frame.Show(LocalRectOf(target), 8f + 6f * pulse, new Color(Gold.r, Gold.g, Gold.b, 0.8f + 0.2f * pulse));
        }

        // ---------------------------------------------------------------- moldura de destaque

        /// <summary>Moldura pulsante de 4 barras, desenhada em volta de um retângulo do canvas.</summary>
        sealed class HighlightFrame
        {
            const float Thickness = 8f;
            RectTransform _rect;
            Image[] _bars;

            public static HighlightFrame Create(RectTransform parent, string objectName)
            {
                var go = new GameObject(objectName, typeof(RectTransform));
                go.layer = parent.gameObject.layer;
                go.transform.SetParent(parent, false);
                go.transform.SetAsFirstSibling(); // abaixo dos pop-ups do tutorial
                var frame = new HighlightFrame { _rect = (RectTransform)go.transform, _bars = new Image[4] };
                frame._rect.anchorMin = frame._rect.anchorMax = frame._rect.pivot = new Vector2(0.5f, 0.5f);
                for (int i = 0; i < 4; i++)
                {
                    var bar = new GameObject("Barra" + i, typeof(RectTransform), typeof(Image));
                    bar.layer = go.layer;
                    bar.transform.SetParent(go.transform, false);
                    Image image = bar.GetComponent<Image>();
                    image.raycastTarget = false;
                    RectTransform r = image.rectTransform;
                    // 0 topo, 1 base, 2 esquerda, 3 direita.
                    r.anchorMin = new Vector2(i == 3 ? 1f : 0f, i == 1 ? 0f : i == 0 ? 1f : 0f);
                    r.anchorMax = new Vector2(i == 2 ? 0f : 1f, i == 0 ? 1f : i == 1 ? 0f : 1f);
                    r.pivot = new Vector2(i == 3 ? 1f : i == 2 ? 0f : 0.5f, i == 0 ? 1f : i == 1 ? 0f : 0.5f);
                    r.sizeDelta = i < 2 ? new Vector2(0f, Thickness) : new Vector2(Thickness, 0f);
                    r.anchoredPosition = Vector2.zero;
                    frame._bars[i] = image;
                }
                go.SetActive(false);
                return frame;
            }

            public void Show(Rect local, float pad, Color color)
            {
                if (!_rect.gameObject.activeSelf)
                    _rect.gameObject.SetActive(true);
                _rect.anchoredPosition = local.center;
                _rect.sizeDelta = local.size + new Vector2(pad * 2f, pad * 2f);
                foreach (Image bar in _bars)
                    bar.color = color;
            }

            public void Hide()
            {
                if (_rect != null && _rect.gameObject.activeSelf)
                    _rect.gameObject.SetActive(false);
            }
        }
    }
}
