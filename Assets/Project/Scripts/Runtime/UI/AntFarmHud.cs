using Fabula.Incrementant.Texts;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Glossary;
using Fabula.Incrementant.Juice;
using System;
using Fabula.Incrementant.Settings;
using Fabula.Incrementant.Tutorial;
using Fabula.Incrementant.World;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// HUD da partida (uGUI): cartões de nutrientes, formigas e rainha, menu Colônia com o submenu Pintar, e controles de
    /// velocidade. Só lê o estado de <see cref="AntFarmGame"/> e chama a API pública dele; a hierarquia é montada pelo
    /// Editor (<c>Incrementant/Setup/Montar HUD da partida</c>), que também liga as referências abaixo.
    /// </summary>
    public sealed class AntFarmHud : MonoBehaviour
    {
        [SerializeField] AntFarmGame _game;

        [Header("Cartões")]
        [SerializeField] Text _nutrientsValue;
        [SerializeField] Text _antsValue;
        [SerializeField] Text _hint;
        [Header("Alerta dos cupins")]
        [SerializeField] GameObject _raidAlert;
        [SerializeField] Text _raidAlertText;

        [Header("Aprendiz: botões de sandbox (REQ-189)")]
        [Tooltip("Painel abaixo do cartão de nutrientes, ligado só no Aprendiz. Opcional: cenas antigas não têm.")]
        [SerializeField] GameObject _sandboxPanel;
        [SerializeField] Button _sandboxNutrientsButton;
        [SerializeField] Button _sandboxTermitesButton;
        [SerializeField] Button _sandboxStickInsectButton;
        [SerializeField] Button _sandboxRainButton;
        [SerializeField] Button _sandboxStormButton;

        [Header("Canto: FPS e tempo jogado")]
        [SerializeField] Text _stats;

        [Header("Menu Colônia")]
        [SerializeField] Button _paintButton;
        [SerializeField] Image _paintButtonImage;
        [SerializeField] GameObject _paintPanel;
        [Tooltip("Menu ORDENS (2026-12-16): Cavar, Construir, Coletar, Reparar, Cogumelo luminoso e o botão FORTIFICAR.")]
        [SerializeField] Button _ordersButton;
        [SerializeField] Image _ordersButtonImage;
        [SerializeField] GameObject _ordersPanel;
        [Tooltip("Botão FORTIFICAR (última linha do Ordens) e o submenu dos materiais da fortificação (REQ-104), aberto ao lado dele.")]
        [SerializeField] Button _fortifyButton;
        [SerializeField] Image _fortifyButtonImage;
        [SerializeField] GameObject _fortifyPanel;
        [Tooltip("Todos os pincéis, na ordem de AntFarmGame; cada botão mora no painel Pintar ou no Ambientes.")]
        [SerializeField] Button[] _brushButtons;
        [SerializeField] Image[] _brushImages;
        [Tooltip("Preenchimento da barra de área livre de cada pincel de ambiente (KI-043), na ordem de AntFarmGame; vazio nos outros. Opcional: cenas antigas não têm.")]
        [SerializeField] Image[] _brushFills;
        [Tooltip("Sombra sobre o botão Chicote que recolhe durante a recarga (2 s). Opcional: cenas antigas não têm.")]
        [SerializeField] Image _whipCooldownFill;
        [Tooltip("Ícone do botão Chicote: pulsa a cada chicotada. Opcional.")]
        [SerializeField] Image _whipIcon;
        [Tooltip("Borda clara na ponta da sombra da recarga, que corre junto com ela. Opcional.")]
        [SerializeField] RectTransform _whipCooldownEdge;

        static readonly Color WhipShade = new Color(0.1f, 0.04f, 0.02f, 0.55f);
        static readonly Color WhipReadyFlash = new Color(1f, 0.93f, 0.7f, 0.6f);
        const float WhipReadySeconds = 0.3f;
        bool _whipCooling;
        float _whipReadyFlashStart = float.NegativeInfinity;

        [Header("Menu Ambientes (salas: rainha, nutrientes, berçário e resíduos)")]
        [SerializeField] Button _environmentButton;
        [SerializeField] Image _environmentButtonImage;
        [SerializeField] GameObject _environmentPanel;
        [Tooltip("Botão DEPÓSITO (última linha do Ambientes) e o submenu dos depósitos, aberto ao lado dele.")]
        [SerializeField] Button _depotButton;
        [SerializeField] Image _depotButtonImage;
        [SerializeField] GameObject _depotPanel;
        [Tooltip("Botão RESÍDUOS (linha acima do DEPÓSITO) e o submenu dos três modos da área de resíduos, aberto ao lado dele.")]
        [SerializeField] Button _wasteButton;
        [SerializeField] Image _wasteButtonImage;
        [SerializeField] GameObject _wastePanel;

        [Header("Menu Rainha (política: modo e tipo da próxima formiga)")]
        [SerializeField] Button _queenButton;
        [SerializeField] Image _queenButtonImage;
        [SerializeField] GameObject _queenPanel;
        [Tooltip("Seletores, grade de classes e próximo ovo do submenu (REQ-206).")]
        [SerializeField] QueenPanel _queenView;

        [Header("Menu Evolução (tela da árvore: SkillTreeScreen)")]
        [SerializeField] Button _treeButton;
        [SerializeField] Image _treeButtonImage;
        [SerializeField] GameObject _treePanel;

        [Header("Menu do ESC (pausa e configurações)")]
        [SerializeField] PauseMenu _pauseMenu;

        [Header("Tutorial (opcional: cenas antigas não têm)")]
        [SerializeField] TutorialDirector _tutorial;

        [Header("Canto inferior esquerdo")]
        [SerializeField] Button _pauseButton;
        [SerializeField] Image _pauseImage;
        [Tooltip("Sino: recolhe as formigas ao formigueiro e as manda de volta ao trabalho (opcional: cenas antigas não têm).")]
        [SerializeField] Button _recallButton;
        [SerializeField] Image _recallImage;
        [Tooltip("Botão ao lado da pausa: abre o painel da colônia (estatísticas e configurações). Opcional: cenas antigas não têm.")]
        [SerializeField] Button _colonyButton;
        [SerializeField] Image _colonyImage;
        [SerializeField] ColonyPanel _colonyPanel;
        [Tooltip("Botão AVISOS do menu Colônia, a contagem de problemas nele e a janela de avisos. Opcional: cenas antigas não têm.")]
        [SerializeField] Button _alertsButton;
        [SerializeField] Image _alertsButtonImage;
        [SerializeField] Text _alertsBadge;
        [SerializeField] AlertsPanel _alertsPanel;
        [Tooltip("Ficha da sala (REQ-206 etapa 7): abre quando o Dedo clica numa sala pintada.")]
        [SerializeField] RoomSheet _roomSheet;
        [Tooltip("Mostrar ambientes: liga e desliga a pintura das salas no terreno (GameSettingsData.ShowRooms). Opcional: cenas antigas não têm.")]
        [SerializeField] Button _roomsButton;
        [SerializeField] Image _roomsImage;
        [Tooltip("Botão ? da barra inferior e a janela do glossário (também aberta pelo menu do ESC). Opcional: cenas antigas não têm.")]
        [SerializeField] Button _glossaryButton;
        [SerializeField] GlossaryScreen _glossary;

        [Header("Sprites de estado")]
        [SerializeField] Sprite _buttonIdle;
        [SerializeField] Sprite _buttonActive;
        [SerializeField] Sprite _iconButtonIdle;
        [SerializeField] Sprite _iconButtonActive;

        [Header("Cursor do dedo")]
        [Tooltip("Cursor do sistema enquanto o pincel Dedo está ativo e o mouse está sobre o mapa (textura do tipo Cursor).")]
        [SerializeField] Texture2D _fingerCursor;
        [Tooltip("Ponta do dedo na textura, em pixels a partir do canto superior esquerdo.")]
        [SerializeField] Vector2 _fingerCursorHotspot = new Vector2(11, 1);

        bool _fingerCursorShown;
        HudTooltips _tooltips;
        ColonyMenuDrawer _menuDrawer;

        const float TextRefreshSeconds = 0.25f;

        /// <summary>Papéis que a rainha pode criar, na ordem dos botões de tipo.</summary>
        public static AntRole[] CreatableRoles => AntRoles.All;

        /// <summary>Nome do papel em maiúsculas, no idioma atual (o setup do HUD também chama isto, no Editor, para o rótulo estático).</summary>
        public static string RoleLabel(AntRole role) => Loc.T(RoleKey(role)).ToUpperInvariant();

        public static string StanceLabel(QueenStance stance) => Loc.T(StanceKey(stance));

        public static string ModeLabel(QueenMode mode) => Loc.T(ModeKey(mode));

        // Chaves da tabela de textos; o setup do HUD usa as mesmas para montar os rótulos estáticos.
        public static string RoleKey(AntRole role) => "role." + role.ToString().ToLowerInvariant();

        public static string StanceKey(QueenStance stance) =>
            stance == QueenStance.Offensive ? "queen.stance.offensive" : "queen.stance.defensive";

        public static string ModeKey(QueenMode mode) =>
            mode == QueenMode.Automatic ? "queen.mode.auto" : mode == QueenMode.Specific ? "queen.mode.specific" : "queen.mode.paused";

        public static string WasteModeKey(WasteMode mode) =>
            mode == WasteMode.LeavesToWater ? "waste.mode.leaves" : mode == WasteMode.DirtToWater ? "waste.mode.dirt"
                : mode == WasteMode.LeavesToNutrient ? "waste.mode.nutrient" : mode == WasteMode.SandWaterToSoil ? "waste.mode.soil"
                : "waste.mode.remains";

        enum Menu { None, Paint, Orders, Environment, Queen, Tree, Colony, Alerts }

        /// <summary>Peças do HUD que o tutorial destaca.</summary>
        public enum Spot
        {
            PaintMenu, EnvironmentMenu, EvolutionMenu, NutrientsCard, AntsCard, QueenCard, QueenMenu,
            PauseButton, ColonyButton, RecallButton, RoomsButton, GlossaryButton,
            // Dentro dos submenus: só visíveis com o menu (e o submenu RESÍDUOS) aberto.
            WasteMenu, FingerBrush, WhipBrush, DigBrush, CollectBrush, LeafNutrientBrush, QueenRoomBrush,
            // Aba Trabalho do painel da colônia; seletor da Ocupação do submenu Rainha e a opção Operária da lista dele.
            ColonyWorkTab, QueenJobSelector, QueenWorkerJob,
            // Seta de subir da segunda linha da aba Trabalho (só visível com a aba aberta).
            WorkPriorityUp,
            // Menu ORDENS (2026-12-16), no fim para não deslocar os valores anteriores.
            OrdersMenu,
        }

        public bool TreeOpen => _treePanel != null && _treePanel.activeSelf;
        public bool ColonyPanelOpen => _colonyPanel != null && _colonyPanel.gameObject.activeSelf;
        public bool AlertsPanelOpen => _alertsPanel != null && _alertsPanel.gameObject.activeSelf;
        bool HasAlerts => _alertsButton != null && _alertsPanel != null;

        /// <summary>Retângulo da peça; null se a cena não a tem (botões opcionais de cenas antigas).</summary>
        public RectTransform SpotRect(Spot spot)
        {
            Component c;
            switch (spot)
            {
                case Spot.PaintMenu: c = _paintButton; break;
                case Spot.OrdersMenu: c = _ordersButton; break;
                case Spot.EnvironmentMenu: c = _environmentButton; break;
                case Spot.EvolutionMenu: c = _treeButton; break;
                case Spot.QueenMenu: c = _queenButton; break;
                case Spot.NutrientsCard: return (RectTransform)_nutrientsValue.transform.parent;
                case Spot.AntsCard: return (RectTransform)_antsValue.transform.parent;
                case Spot.QueenCard: return null; // cartão removido em 2026-12-16; o valor fica para não deslocar o enum
                case Spot.PauseButton: c = _pauseButton; break;
                case Spot.ColonyButton: c = _colonyButton; break;
                case Spot.RecallButton: c = _recallButton; break;
                case Spot.GlossaryButton: c = _glossaryButton; break;
                case Spot.WasteMenu: c = _wasteButton; break;
                case Spot.FingerBrush: c = _brushButtons[AntFarmGame.FingerBrushIndex]; break;
                case Spot.WhipBrush: c = _brushButtons[AntFarmGame.WhipBrushIndex]; break;
                case Spot.DigBrush: c = _brushButtons[AntFarmGame.DigBrushIndex]; break;
                case Spot.CollectBrush: c = _brushButtons[AntFarmGame.CollectBrushIndex]; break;
                case Spot.LeafNutrientBrush: c = _brushButtons[AntFarmGame.LeafNutrientBrushIndex]; break;
                case Spot.QueenRoomBrush: c = _brushButtons[AntFarmGame.QueenRoomBrushIndex]; break;
                case Spot.ColonyWorkTab: return _colonyPanel != null ? _colonyPanel.WorkTabRect : null;
                case Spot.WorkPriorityUp: return _colonyPanel != null ? _colonyPanel.SecondJobUpRect : null;
                case Spot.QueenJobSelector: return _queenView != null ? _queenView.JobSelectorRect : null;
                case Spot.QueenWorkerJob: return _queenView != null ? _queenView.JobOptionRect(QueenJob.Worker) : null;
                default: c = _roomsButton; break;
            }
            return c != null ? (RectTransform)c.transform : null;
        }

        UnityAction[] _brushHandlers;
        float _nextTextRefresh;
        float _statsElapsed;
        int _statsFrames;
        Menu _menu;

        void Awake()
        {
            if (_game == null || _paintButton == null || _paintPanel == null || _pauseButton == null ||
                _ordersButton == null || _ordersButtonImage == null || _ordersPanel == null ||
                _brushButtons == null || _brushButtons.Length != AntFarmGame.BrushCount ||
                _queenButton == null || _queenPanel == null || _environmentButton == null || _environmentPanel == null ||
                _depotButton == null || _depotButtonImage == null || _depotPanel == null ||
                _wasteButton == null || _wasteButtonImage == null || _wastePanel == null ||
                _fortifyButton == null || _fortifyButtonImage == null || _fortifyPanel == null ||
                _queenView == null ||
                _treeButton == null || _treePanel == null || _pauseMenu == null || _raidAlert == null || _raidAlertText == null)
            {
                Debug.LogError($"{name}: AntFarmHud com referências faltando (rode Incrementant/Setup/Montar HUD da partida).", this);
                enabled = false;
                return;
            }
            _brushHandlers = new UnityAction[_brushButtons.Length];
            for (int i = 0; i < _brushHandlers.Length; i++)
            {
                int index = i;
                _brushHandlers[i] = () => _game.SetBrush(index);
            }
            _paintPanel.SetActive(false);
            _ordersPanel.SetActive(false);
            _environmentPanel.SetActive(false);
            _depotPanel.SetActive(false);
            _wastePanel.SetActive(false);
            _fortifyPanel.SetActive(false);
            _queenPanel.SetActive(false);
            _treePanel.SetActive(false);
            _pauseMenu.gameObject.SetActive(false);
            _raidAlert.SetActive(false);
            if (_colonyPanel != null)
            {
                _colonyPanel.gameObject.SetActive(false);
                PanelAnimator.Attach(_colonyPanel.gameObject, PanelAnimator.PanelStyle.Pop);
            }
            if (_alertsPanel != null)
            {
                _alertsPanel.gameObject.SetActive(false);
                PanelAnimator.Attach(_alertsPanel.gameObject, PanelAnimator.PanelStyle.Pop);
            }
            // Entrada dos painéis: submenus e alerta com pop; telas cheias só com fade (têm fundo que não pode se mover).
            PanelAnimator.Attach(_paintPanel, PanelAnimator.PanelStyle.Pop);
            PanelAnimator.Attach(_ordersPanel, PanelAnimator.PanelStyle.Pop);
            PanelAnimator.Attach(_environmentPanel, PanelAnimator.PanelStyle.Pop);
            PanelAnimator.Attach(_depotPanel, PanelAnimator.PanelStyle.Pop);
            PanelAnimator.Attach(_wastePanel, PanelAnimator.PanelStyle.Pop);
            PanelAnimator.Attach(_fortifyPanel, PanelAnimator.PanelStyle.Pop);
            PanelAnimator.Attach(_queenPanel, PanelAnimator.PanelStyle.Pop);
            PanelAnimator.Attach(_raidAlert, PanelAnimator.PanelStyle.Pop);
            PanelAnimator.Attach(_treePanel, PanelAnimator.PanelStyle.Fade);
            PanelAnimator.Attach(_pauseMenu.gameObject, PanelAnimator.PanelStyle.Fade);
            // Cliques de todos os botões da tela (painéis, menu do ESC, árvore, configurações).
            ButtonSfx.AttachAll(transform.root);
            ButtonJuice.AttachAll(transform.root);
            // A coluna do menu Colônia é o pai dos botões dela (sem campo próprio: cenas montadas antes da gaveta servem).
            _menuDrawer = new ColonyMenuDrawer((RectTransform)_paintButton.transform.parent);
            _tooltips = new HudTooltips(_raidAlertText.font);
            _floatingText = FloatingText.Create(_raidAlertText.font, _game.WorldCamera, GetComponentInParent<CanvasScaler>());
            AttachTooltips();
            if (_colonyPanel != null)
                _colonyPanel.AttachTooltips(_tooltips);
            if (_roomSheet != null)
                _roomSheet.AttachTooltips(_tooltips);
        }

        void OnDestroy()
        {
            _tooltips?.Dispose();
            if (_floatingText != null)
                Destroy(_floatingText.gameObject);
        }

        FloatingText _floatingText;

        /// <summary>
        /// A rainha recebeu nutrientes: o número sobe com o valor creditado no saldo (REQ-157). Antes cada efeito de ganho
        /// virava "+1", e dois nutrientes poderosos (5 cada) apareciam como "+2".
        /// </summary>
        void OnQueenNutrientsCredited(int amount, Vector2Int cell)
        {
            if (_floatingText != null)
                _floatingText.Gain(amount, _game.CellToWorld(cell));
        }

        /// <summary>A rainha comeu o corpo de uma formiga (REQ-141): os nutrientes recuperados sobem sobre ela.</summary>
        void OnAntCorpseEaten(int amount, Vector2Int cell)
        {
            if (_floatingText != null)
                _floatingText.Gain(amount, _game.CellToWorld(cell));
        }

        /// <summary>
        /// Golpe de combate (2026-10-26): o dano real sai como número na célula, claro no cupim, vermelho-terra na formiga e
        /// dourado no golpe que mata. Antes a formiga ferida mostrava "-1" por mordida, qualquer que fosse o dano.
        /// </summary>
        void OnColonyDamaged(DamageHit hit)
        {
            if (_floatingText != null)
                _floatingText.Damage(_game.CellToWorld(hit.Cell), hit.Cell, hit.Amount, hit.ToAnt, hit.Killed);
        }

        /// <summary>Gasto real (compra, ovo) vira "-N" logo abaixo do cartão de Nutrientes, somado numa janela.</summary>
        void OnNutrientsSpent(int amount)
        {
            if (_floatingText == null)
                return;
            Vector2 card = RectTransformUtility.WorldToScreenPoint(null, _nutrientsValue.rectTransform.position);
            Canvas canvas = _nutrientsValue.canvas;
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            _floatingText.Spent(amount, card + new Vector2(0f, -36f * scale));
        }

        /// <summary>Clique recusado no mundo (rainha sem vaga/nutrientes, dedo com o jogo pausado): "!" na célula.</summary>
        void OnWorldDenied(Vector2Int cell)
        {
            if (_floatingText != null)
                _floatingText.SpawnWorld(_game.CellToWorld(cell), "!", FloatingText.LossColor);
        }

        /// <summary>Dicas dos botões do menu Colônia, da velocidade e dos cartões; as das salas e dos cartões incluem o estado da produção.</summary>
        void AttachTooltips()
        {
            _tooltips.Attach(_paintButton, () => Loc.T("tip.menu.paint"));
            _tooltips.Attach(_ordersButton, () => Loc.T("tip.menu.orders"));
            _tooltips.Attach(_environmentButton, () => Loc.T("tip.menu.environments"));
            _tooltips.Attach(_depotButton, () => Loc.T("tip.menu.depots"));
            _tooltips.Attach(_wasteButton, () => Loc.T("tip.brush.waste"));
            _tooltips.Attach(_fortifyButton, () => _game.IsBrushUnlocked(AntFarmGame.FortifyBrushIndex)
                ? Loc.T("tip.menu.fortify") : Loc.T("tip.brush.locked", Loc.UpgradeName("FT")));
            _tooltips.Attach(_queenButton, () => Loc.T("tip.menu.queen"));
            _tooltips.Attach(_treeButton, () => Loc.T("tip.menu.evolution"));
            if (HasAlerts)
                _tooltips.Attach(_alertsButton, () => Loc.T("tip.menu.alerts"));
            if (_recallButton != null)
                _tooltips.Attach(_recallButton, () => Loc.T(_game.Colony != null && _game.Colony.Recalled ? "tip.recall.off" : "tip.recall.on"));
            if (_colonyButton != null)
                _tooltips.Attach(_colonyButton, () => Loc.T("tip.menu.colony"));
            if (_roomsButton != null)
                _tooltips.Attach(_roomsButton, () => GameSettings.Current.ShowRooms ? Loc.T("tip.rooms.hide") : null);
            if (_glossaryButton != null)
                _tooltips.Attach(_glossaryButton, () => Loc.T("tip.glossary"));
            for (int i = 0; i < _brushButtons.Length; i++)
            {
                int index = i;
                _tooltips.Attach(_brushButtons[i], () => HudTooltipTexts.Brush(_game, index));
            }
            _queenView.AttachTooltips(_tooltips);
            AttachCardTooltip(_nutrientsValue, () => HudTooltipTexts.NutrientsCard(_game.Colony, _game.Grid));
            AttachCardTooltip(_antsValue, () => HudTooltipTexts.AntsCard(_game.Colony));
            if (HasSandbox)
            {
                _tooltips.Attach(_sandboxNutrientsButton, () => Loc.T("sandbox.nutrients.tip"));
                _tooltips.Attach(_sandboxTermitesButton, () => Loc.T("sandbox.termites.tip"));
                _tooltips.Attach(_sandboxStickInsectButton, () => Loc.T("sandbox.stickinsect.tip"));
                _tooltips.Attach(_sandboxRainButton, () => Loc.T("sandbox.rain.tip"));
                _tooltips.Attach(_sandboxStormButton, () => Loc.T("sandbox.storm.tip"));
            }
            _tooltips.SetWorldSource(HoveredRoomKey, () => TryGetHoveredRoom(out PaintRoom room) ? HudTooltipTexts.PaintedRoom(_game, room) : null);
        }

        /// <summary>Ambiente pintado sob o mouse no mapa, só com a pintura dos ambientes à mostra (botão Mostrar ambientes).</summary>
        bool TryGetHoveredRoom(out PaintRoom room)
        {
            room = default;
            // A tela Evolução cobre o mapa: a dica da sala de baixo não fica por cima dela (REQ-206).
            if (TreeOpen || !GameSettings.Current.ShowRooms || !_game.PointerOverWorld || _game.Grid == null)
                return false;
            Vector2Int cell = _game.PointerCell;
            return PaintBudget.TryGetPaintedAt(_game.Grid, cell.x, cell.y, out room);
        }

        /// <summary>Chave da dica do mapa: o ambiente + 1, 0 = nenhum; trocar de ambiente recomeça a espera.</summary>
        int HoveredRoomKey() => TryGetHoveredRoom(out PaintRoom room) ? (int)room + 1 : 0;

        /// <summary>O cartão é o pai do texto do valor; ele precisa receber o raio do mouse para a dica aparecer.</summary>
        void AttachCardTooltip(Text value, Func<string> text)
        {
            Transform card = value.transform.parent;
            Graphic graphic = card.GetComponent<Graphic>();
            if (graphic != null)
                graphic.raycastTarget = true;
            _tooltips.Attach(card, text);
        }

        void OnEnable()
        {
            _game.ColonyQueenNutrientsCredited += OnQueenNutrientsCredited;
            _game.ColonyNutrientsSpent += OnNutrientsSpent;
            _game.ColonyDamaged += OnColonyDamaged;
            _game.ColonyAntCorpseEaten += OnAntCorpseEaten;
            _game.WorldDenied += OnWorldDenied;
            _paintButton.onClick.AddListener(TogglePaint);
            _ordersButton.onClick.AddListener(ToggleOrders);
            _pauseButton.onClick.AddListener(TogglePause);
            if (_recallButton != null)
                _recallButton.onClick.AddListener(ToggleRecall);
            if (_colonyButton != null && _colonyPanel != null)
                _colonyButton.onClick.AddListener(ToggleColony);
            if (_roomsButton != null)
                _roomsButton.onClick.AddListener(ToggleShowRooms);
            if (_glossaryButton != null && _glossary != null)
                _glossaryButton.onClick.AddListener(_glossary.Open);
            _environmentButton.onClick.AddListener(ToggleEnvironment);
            _depotButton.onClick.AddListener(ToggleDepot);
            _wasteButton.onClick.AddListener(ToggleWaste);
            _fortifyButton.onClick.AddListener(ToggleFortify);
            _queenButton.onClick.AddListener(ToggleQueen);
            _treeButton.onClick.AddListener(ToggleTree);
            if (HasAlerts)
            {
                _alertsButton.onClick.AddListener(ToggleAlerts);
                _alertsPanel.ActionRequested += RunAlertAction;
            }
            if (_colonyPanel != null)
                _colonyPanel.ActionRequested += RunAlertAction;
            if (_roomSheet != null)
            {
                _roomSheet.Hide();
                _roomSheet.ActionRequested += RunRoomSheetAction;
                _game.RoomInspected += ShowRoomSheet;
                _game.RoomInspectCleared += _roomSheet.Hide;
            }
            for (int i = 0; i < _brushButtons.Length; i++)
                _brushButtons[i].onClick.AddListener(_brushHandlers[i]);
            _game.Whipped += OnWhipped;
            _game.WhipStillCooling += OnWhipStillCooling;
            if (HasSandbox)
            {
                _sandboxNutrientsButton.onClick.AddListener(_game.SandboxAddNutrients);
                _sandboxTermitesButton.onClick.AddListener(_game.SandboxTermiteRaid);
                _sandboxStickInsectButton.onClick.AddListener(_game.SandboxStickInsect);
                _sandboxRainButton.onClick.AddListener(SummonRain);
                _sandboxStormButton.onClick.AddListener(SummonStorm);
            }
        }

        void OnDisable()
        {
            _game.ColonyQueenNutrientsCredited -= OnQueenNutrientsCredited;
            _game.ColonyNutrientsSpent -= OnNutrientsSpent;
            _game.ColonyDamaged -= OnColonyDamaged;
            _game.ColonyAntCorpseEaten -= OnAntCorpseEaten;
            _game.WorldDenied -= OnWorldDenied;
            SetFingerCursor(false);
            _paintButton.onClick.RemoveListener(TogglePaint);
            _ordersButton.onClick.RemoveListener(ToggleOrders);
            _pauseButton.onClick.RemoveListener(TogglePause);
            if (_recallButton != null)
                _recallButton.onClick.RemoveListener(ToggleRecall);
            if (_colonyButton != null && _colonyPanel != null)
                _colonyButton.onClick.RemoveListener(ToggleColony);
            if (_roomsButton != null)
                _roomsButton.onClick.RemoveListener(ToggleShowRooms);
            if (_glossaryButton != null && _glossary != null)
                _glossaryButton.onClick.RemoveListener(_glossary.Open);
            _environmentButton.onClick.RemoveListener(ToggleEnvironment);
            _depotButton.onClick.RemoveListener(ToggleDepot);
            _wasteButton.onClick.RemoveListener(ToggleWaste);
            _fortifyButton.onClick.RemoveListener(ToggleFortify);
            _queenButton.onClick.RemoveListener(ToggleQueen);
            _treeButton.onClick.RemoveListener(ToggleTree);
            if (HasAlerts)
            {
                _alertsButton.onClick.RemoveListener(ToggleAlerts);
                _alertsPanel.ActionRequested -= RunAlertAction;
            }
            if (_colonyPanel != null)
                _colonyPanel.ActionRequested -= RunAlertAction;
            if (_roomSheet != null)
            {
                _roomSheet.ActionRequested -= RunRoomSheetAction;
                _game.RoomInspected -= ShowRoomSheet;
                _game.RoomInspectCleared -= _roomSheet.Hide;
            }
            for (int i = 0; i < _brushButtons.Length; i++)
                _brushButtons[i].onClick.RemoveListener(_brushHandlers[i]);
            _game.Whipped -= OnWhipped;
            _game.WhipStillCooling -= OnWhipStillCooling;
            if (HasSandbox)
            {
                _sandboxNutrientsButton.onClick.RemoveListener(_game.SandboxAddNutrients);
                _sandboxTermitesButton.onClick.RemoveListener(_game.SandboxTermiteRaid);
                _sandboxStickInsectButton.onClick.RemoveListener(_game.SandboxStickInsect);
                _sandboxRainButton.onClick.RemoveListener(SummonRain);
                _sandboxStormButton.onClick.RemoveListener(SummonStorm);
            }
        }

        // ---------------------------------------------------------------- Aprendiz: sandbox (REQ-189)

        bool HasSandbox => _sandboxPanel != null && _sandboxNutrientsButton != null && _sandboxTermitesButton != null &&
                           _sandboxStickInsectButton != null && _sandboxRainButton != null && _sandboxStormButton != null;

        void SummonRain() => _game.SandboxWeather(Weather.LightRain);

        void SummonStorm() => _game.SandboxWeather(Weather.HeavyRain);

        /// <summary>Painel só no Aprendiz; cada ataque fica bloqueado enquanto o dele está acontecendo (do alerta ao fim).</summary>
        void RefreshSandbox()
        {
            if (!HasSandbox)
                return;
            bool show = _game.SandboxEnabled;
            if (_sandboxPanel.activeSelf != show)
                _sandboxPanel.SetActive(show);
            if (!show)
                return;
            SetSandboxInteractable(_sandboxTermitesButton, !_game.TermiteRaidUnderway);
            SetSandboxInteractable(_sandboxStickInsectButton, !_game.StickInsectUnderway);
        }

        /// <summary>Bloqueado, o botão troca para o sprite desabilitado e o texto e o ícone esmaecem.</summary>
        static void SetSandboxInteractable(Button button, bool interactable)
        {
            if (button.interactable == interactable)
                return;
            button.interactable = interactable;
            foreach (Graphic graphic in button.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic == button.targetGraphic)
                    continue;
                Color c = graphic.color;
                c.a = interactable ? 1f : 0.45f;
                graphic.color = c;
            }
        }

        void TogglePaint() => OpenMenu(_menu == Menu.Paint ? Menu.None : Menu.Paint);

        void ToggleOrders() => OpenMenu(_menu == Menu.Orders ? Menu.None : Menu.Orders);

        void ToggleEnvironment() => OpenMenu(_menu == Menu.Environment ? Menu.None : Menu.Environment);

        void ToggleQueen() => OpenMenu(_menu == Menu.Queen ? Menu.None : Menu.Queen);

        /// <summary>DEPÓSITO, dentro do Ambientes: abre ou fecha o submenu dos três depósitos ao lado.</summary>
        void ToggleDepot()
        {
            _depotOpen = !_depotOpen;
            _wasteOpen &= !_depotOpen;
            RefreshBrushSubmenus();
        }

        /// <summary>RESÍDUOS, dentro do Ambientes: abre ou fecha o submenu dos três modos da área de resíduos (um submenu por vez).</summary>
        void ToggleWaste()
        {
            _wasteOpen = !_wasteOpen;
            _depotOpen &= !_wasteOpen;
            RefreshBrushSubmenus();
        }

        /// <summary>FORTIFICAR, dentro do Ordens: abre ou fecha o submenu dos materiais (terra batida, pedra e placas).</summary>
        void ToggleFortify()
        {
            _fortifyOpen = !_fortifyOpen;
            RefreshBrushSubmenus();
        }

        // Submenus DEPÓSITO e RESÍDUOS abertos dentro do Ambientes (no máximo um). Ao abrir o Ambientes, volta aberto o do pincel atual.
        bool _depotOpen;
        bool _wasteOpen;
        // Submenu FORTIFICAR aberto dentro do Ordens; ao abrir o Ordens, volta aberto se o pincel atual é de fortificar.
        bool _fortifyOpen;

        void RefreshBrushSubmenus()
        {
            _depotPanel.SetActive(_menu == Menu.Environment && _depotOpen);
            _wastePanel.SetActive(_menu == Menu.Environment && _wasteOpen);
            _fortifyPanel.SetActive(_menu == Menu.Orders && _fortifyOpen);
        }

        /// <summary>O submenu FORTIFICAR está aberto.</summary>
        public bool FortifyMenuOpen => _menu == Menu.Orders && _fortifyOpen;

        /// <summary>O submenu dos depósitos está aberto (para o tutorial e as dicas).</summary>
        public bool DepotMenuOpen => _menu == Menu.Environment && _depotOpen;

        /// <summary>O submenu RESÍDUOS está aberto (para o tutorial e as dicas).</summary>
        public bool WasteMenuOpen => _menu == Menu.Environment && _wasteOpen;

        void ToggleTree() => OpenMenu(_menu == Menu.Tree ? Menu.None : Menu.Tree);

        void ToggleColony() => OpenMenu(_menu == Menu.Colony ? Menu.None : Menu.Colony);

        void ToggleAlerts() => OpenMenu(_menu == Menu.Alerts ? Menu.None : Menu.Alerts);

        /// <summary>
        /// Botão de um aviso (REQ-206, etapa 6), da janela de avisos ou do painel da colônia: PINTAR escolhe o pincel da sala e
        /// abre o menu Ambientes nele; as abas abrem o painel da colônia na página; RAINHA e EVOLUÇÃO abrem a tela delas.
        /// </summary>
        void ShowRoomSheet(PaintRoom room, Vector2Int cell) => _roomSheet.Show();

        /// <summary>Botão da ficha da sala: fecha a ficha (a tela ou o pincel aberto toma o lugar dela) e segue como nos Avisos.</summary>
        void RunRoomSheetAction(AlertAction action, PaintRoom target)
        {
            _game.ClearInspect();
            RunAlertAction(action, target);
        }

        void RunAlertAction(AlertAction action, PaintRoom target)
        {
            switch (action)
            {
                case AlertAction.Paint:
                    int brush = AntFarmGame.BrushIndexOf(target);
                    if (brush >= 0 && _game.IsBrushUnlocked(brush))
                    {
                        _game.SetBrush(brush);
                        OpenMenu(Menu.Environment);
                    }
                    else
                        OpenMenu(Menu.None);
                    break;
                case AlertAction.Work:
                case AlertAction.Depots:
                case AlertAction.Routes:
                case AlertAction.Production:
                    if (_colonyPanel == null)
                        break;
                    OpenMenu(Menu.Colony);
                    _colonyPanel.ShowTab(action);
                    break;
                case AlertAction.Queen:
                    OpenMenu(Menu.Queen);
                    break;
                case AlertAction.Evolution:
                    OpenMenu(Menu.Tree);
                    break;
                case AlertAction.EvolutionArea:
                    // A tela abre já no nó de área do ambiente (o próximo a completar), no GRÁFICO.
                    OpenMenu(Menu.Tree);
                    if (_treePanel.TryGetComponent(out SkillTreeScreen tree))
                        tree.ShowAreaOf(target);
                    break;
            }
        }

        /// <summary>Um submenu por vez, ao lado do menu Colônia (a árvore abre no centro da tela).</summary>
        void OpenMenu(Menu menu)
        {
            _menu = menu;
            _paintPanel.SetActive(menu == Menu.Paint);
            _ordersPanel.SetActive(menu == Menu.Orders);
            _environmentPanel.SetActive(menu == Menu.Environment);
            if (menu == Menu.Environment)
            {
                _depotOpen = AntFarmGame.IsDepotBrush(_game.BrushIndex);
                _wasteOpen = AntFarmGame.IsWasteBrush(_game.BrushIndex);
            }
            if (menu == Menu.Orders)
                _fortifyOpen = AntFarmGame.IsFortifyBrush(_game.BrushIndex);
            RefreshBrushSubmenus();
            _queenPanel.SetActive(menu == Menu.Queen);
            _treePanel.SetActive(menu == Menu.Tree);
            if (_colonyPanel != null)
                _colonyPanel.gameObject.SetActive(menu == Menu.Colony);
            if (_alertsPanel != null)
                _alertsPanel.gameObject.SetActive(menu == Menu.Alerts);
            _nextTextRefresh = 0f;
        }

        void TogglePause() => _game.SetPaused(!_game.Paused);

        void ToggleRecall()
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            colony.Recalled = !colony.Recalled;
            GameAudio.Play(SfxId.EmergencyBell);
        }

        /// <summary>
        /// Mostrar ambientes é uma preferência do jogador (vale para as próximas partidas), então grava o arquivo de
        /// configurações a cada clique; o <see cref="AntFarmGame"/> lê o valor e redesenha o terreno.
        /// </summary>
        void ToggleShowRooms()
        {
            GameSettings.Current.ShowRooms = !GameSettings.Current.ShowRooms;
            GameSettings.NotifyChanged();
            GameSettings.Save();
        }

        /// <summary>
        /// Um ESC fecha a camada de cima: glossário → configurações → menu → jogo; sem menu aberto, fecha a tela de evolução ou o
        /// submenu da colônia; sem nada aberto, abre o menu. Fica tudo aqui para duas telas não reagirem ao mesmo ESC.
        /// </summary>
        void HandleEscape()
        {
            if (_tutorial != null && _tutorial.ModalOpen)
                return; // o pop-up central do tutorial é modal
            if (VersionHistoryScreen.BlocksEscape)
                return; // o histórico de versões fecha sozinho
            if (_glossary != null && _glossary.IsOpen)
                _glossary.Close(); // aberto pelo menu do ESC, volta para ele
            else if (_pauseMenu.IsOpen)
                _pauseMenu.Back();
            else if (TreeOpen && _treePanel.TryGetComponent(out SkillTreeScreen tree) && tree.CloseSearchList())
                return; // a lista da busca da Evolução fecha antes da tela (REQ-206)
            else if (_menu != Menu.None || _treePanel.activeSelf || ColonyPanelOpen || AlertsPanelOpen)
                OpenMenu(Menu.None);
            else if (_game.Inspecting)
                _game.ClearInspect(); // a ficha da sala fecha antes de abrir o menu do ESC (REQ-206 etapa 7)
            else
                _pauseMenu.Open();
        }

        void SetFingerCursor(bool shown)
        {
            if (_fingerCursor == null || shown == _fingerCursorShown)
                return;
            _fingerCursorShown = shown;
            Cursor.SetCursor(shown ? _fingerCursor : null, shown ? _fingerCursorHotspot : Vector2.zero, CursorMode.Auto);
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                HandleEscape();

            SetFingerCursor(_game.FingerSelected && _game.PointerOverWorld);
            _tooltips.Tick();
            // Recuada até o cursor chegar perto; aberta enquanto um submenu dela está aberto ou o tutorial fala dela.
            bool submenuOpen = _menu == Menu.Paint || _menu == Menu.Orders || _menu == Menu.Environment || _menu == Menu.Queen;
            _menuDrawer.Tick(submenuOpen || (_tutorial != null && _tutorial.HoldsColonyMenu));

            // FPS médio entre duas atualizações do texto. O tempo é o da partida (MatchTimer, guardado no save; pedido do
            // desenvolvedor em 2026-12-16), não só o desta sessão.
            _statsFrames++;
            _statsElapsed += Time.unscaledDeltaTime;
            bool showStats = GameSettings.Current.ShowStats;
            if (_stats != null && _stats.enabled != showStats)
                _stats.enabled = showStats;
            if (_stats != null && _statsElapsed >= TextRefreshSeconds)
            {
                _stats.text = Loc.T("hud.stats", Mathf.RoundToInt(_statsFrames / _statsElapsed), FormatPlayTime(_game.Timer.Seconds));
                _statsFrames = 0;
                _statsElapsed = 0f;
            }

            AntColony colony = _game.Colony;
            if (colony == null)
                return;

            // A tela de evolução se fecha sozinha (ESC ou VOLTAR): o menu volta a ficar sem submenu aberto.
            if (_menu == Menu.Tree && !_treePanel.activeSelf)
                _menu = Menu.None;
            // O painel da colônia também fecha sozinho (botão X).
            if (_menu == Menu.Colony && !ColonyPanelOpen)
                _menu = Menu.None;
            if (_menu == Menu.Alerts && !AlertsPanelOpen)
                _menu = Menu.None;
            RefreshStates();
            RefreshSandbox();
            PlaceRaidAlert(TreeOpen);
            if (Time.unscaledTime < _nextTextRefresh)
                return;
            _nextTextRefresh = Time.unscaledTime + TextRefreshSeconds;
            RefreshTexts(colony);
            RefreshAlertsBadge(colony);
        }

        /// <summary>
        /// Número de problemas (parados + atenção) no botão AVISOS, vermelho com algo parado; some sem problema. Refeito a cada
        /// segundo de relógio: a conta passa por todos os ambientes e formigas.
        /// </summary>
        void RefreshAlertsBadge(AntColony colony)
        {
            if (_alertsBadge == null || Time.unscaledTime < _nextAlertsRefresh)
                return;
            _nextAlertsRefresh = Time.unscaledTime + AlertsRefreshSeconds;
            _alerts.Build(colony, _game.Grid);
            int problems = _alerts.Problems;
            _alertsBadge.text = problems > 0 ? problems.ToString() : "";
            _alertsBadge.color = _alerts.AnyBlocked ? AlertsBlockedColor : AlertsWarningColor;
        }

        readonly ColonyAlerts _alerts = new ColonyAlerts();
        float _nextAlertsRefresh;
        const float AlertsRefreshSeconds = 1f;
        static readonly Color AlertsBlockedColor = new Color(0.66f, 0.13f, 0.10f);
        static readonly Color AlertsWarningColor = new Color(0.69f, 0.38f, 0.05f);

        static string FormatPlayTime(double seconds)
        {
            long total = (long)seconds;
            return $"{total / 3600:00}:{total / 60 % 60:00}:{total % 60:00}";
        }

        void RefreshStates()
        {
            _paintButtonImage.sprite = _menu == Menu.Paint ? _buttonActive : _buttonIdle;
            _ordersButtonImage.sprite = _menu == Menu.Orders ? _buttonActive : _buttonIdle;
            _environmentButtonImage.sprite = _menu == Menu.Environment ? _buttonActive : _buttonIdle;
            _depotButtonImage.sprite = DepotMenuOpen || AntFarmGame.IsDepotBrush(_game.BrushIndex) ? _buttonActive : _buttonIdle;
            _wasteButtonImage.sprite = WasteMenuOpen || AntFarmGame.IsWasteBrush(_game.BrushIndex) ? _buttonActive : _buttonIdle;
            // A área de resíduos só abre depois do primeiro ataque de cupins; a sala de folhas está livre desde o começo.
            bool wasteUnlocked = _game.Colony != null;
            if (_wasteButton.interactable != wasteUnlocked)
                _wasteButton.interactable = wasteUnlocked;
            _fortifyButtonImage.sprite = FortifyMenuOpen || AntFarmGame.IsFortifyBrush(_game.BrushIndex) ? _buttonActive : _buttonIdle;
            // Sem a câmara FT o submenu inteiro fica travado (a dica diz qual câmara o libera).
            bool fortifyUnlocked = _game.IsBrushUnlocked(AntFarmGame.FortifyBrushIndex);
            if (_fortifyButton.interactable != fortifyUnlocked)
                _fortifyButton.interactable = fortifyUnlocked;
            _queenButtonImage.sprite = _menu == Menu.Queen ? _buttonActive : _buttonIdle;
            _treeButtonImage.sprite = _menu == Menu.Tree ? _buttonActive : _buttonIdle;
            if (_alertsButtonImage != null)
                _alertsButtonImage.sprite = _menu == Menu.Alerts ? _buttonActive : _buttonIdle;
            AntColony colony = _game.Colony;

            for (int i = 0; i < _brushImages.Length; i++)
            {
                _brushImages[i].sprite = i == _game.BrushIndex ? _buttonActive : _buttonIdle;
                // A área de resíduos só abre depois do primeiro ataque de cupins.
                bool unlocked = _game.IsBrushUnlocked(i);
                if (_brushButtons[i].interactable != unlocked)
                    _brushButtons[i].interactable = unlocked;
            }
            RefreshAreaBars(colony);
            RefreshWhipCooldown();
            _pauseImage.sprite = _game.Paused ? _iconButtonActive : _iconButtonIdle;
            if (_recallImage != null)
                _recallImage.sprite = colony.Recalled ? _iconButtonActive : _iconButtonIdle;
            if (_colonyImage != null)
                _colonyImage.sprite = _menu == Menu.Colony ? _buttonActive : _buttonIdle; // botão da coluna (REQ-206 etapa 7)
            if (_roomsImage != null)
                _roomsImage.sprite = GameSettings.Current.ShowRooms ? _iconButtonActive : _iconButtonIdle;
        }

        /// <summary>
        /// Recarga do chicote no botão: a sombra cobre a parte que falta e recolhe da direita para a esquerda, com a borda
        /// clara correndo na ponta. Quando acaba, um clarão rápido cobre o botão e o ícone pulsa: pronto de novo.
        /// </summary>
        void RefreshWhipCooldown()
        {
            if (_whipCooldownFill == null)
                return;
            GameObject shade = _whipCooldownFill.gameObject;
            float left = _game.WhipCooldown01;
            if (left > 0f)
            {
                _whipCooling = true;
                _whipReadyFlashStart = float.NegativeInfinity;
                SetActive(shade, true);
                _whipCooldownFill.color = WhipShade;
                _whipCooldownFill.fillAmount = left;
                if (_whipCooldownEdge != null)
                {
                    SetActive(_whipCooldownEdge.gameObject, true);
                    _whipCooldownEdge.anchorMin = new Vector2(left, 0f);
                    _whipCooldownEdge.anchorMax = new Vector2(left, 1f);
                }
                return;
            }
            if (_whipCooling)
            {
                _whipCooling = false;
                if (Vfx.Motion)
                    _whipReadyFlashStart = Time.unscaledTime;
                if (_whipIcon != null)
                    Pulse.Play(_whipIcon, Pulse.Gain, 1.25f);
            }
            float t = (Time.unscaledTime - _whipReadyFlashStart) / WhipReadySeconds;
            bool flash = t >= 0f && t < 1f;
            SetActive(shade, flash);
            if (_whipCooldownEdge != null)
                SetActive(_whipCooldownEdge.gameObject, false);
            if (!flash)
                return;
            Color c = WhipReadyFlash;
            c.a *= 1f - Easing.OutQuad(t);
            _whipCooldownFill.color = c;
            _whipCooldownFill.fillAmount = 1f;
        }

        static void SetActive(GameObject go, bool active)
        {
            if (go.activeSelf != active)
                go.SetActive(active);
        }

        /// <summary>Chicotada aceita: o ícone do botão pulsa na cor de perda (a formiga levou dano).</summary>
        void OnWhipped()
        {
            if (_whipIcon != null)
                Pulse.Play(_whipIcon, Pulse.Loss, 1.3f);
        }

        /// <summary>Clique durante a recarga: o botão do chicote dá a tremidinha de negado.</summary>
        void OnWhipStillCooling()
        {
            if (_brushButtons != null && AntFarmGame.WhipBrushIndex < _brushButtons.Length)
                ButtonJuice.Deny(_brushButtons[AntFarmGame.WhipBrushIndex].gameObject);
        }

        static readonly Color AreaFree = new Color(0.55f, 0.78f, 0.35f);
        static readonly Color AreaLow = new Color(0.93f, 0.64f, 0.22f);
        static readonly Color AreaTrack = new Color(0f, 0f, 0f, 0.35f);
        static readonly Color AreaFullTrack = new Color(0.75f, 0.2f, 0.15f, 0.75f);
        // Abaixo desta parte livre a barra fica laranja (aviso antes de acabar).
        const float AreaLowFraction = 0.2f;

        /// <summary>
        /// Barras de área livre dos pincéis de ambiente (KI-043): o preenchimento encolhe pela âncora conforme o limite é
        /// usado; sem área, o fundo fica vermelho e o pincel recusa pintar (o mesmo aviso da rainha sem nutrientes).
        /// </summary>
        void RefreshAreaBars(AntColony colony)
        {
            if (_brushFills == null || _menu != Menu.Environment)
                return;
            for (int i = 0; i < _brushFills.Length; i++)
            {
                Image fill = _brushFills[i];
                if (fill == null || !AntFarmGame.TryGetPaintRoom(i, out PaintRoom room))
                    continue;
                float free = colony.PaintBudget.AvailableFraction(room);
                RectTransform rect = fill.rectTransform;
                if (!Mathf.Approximately(rect.anchorMax.x, free))
                    rect.anchorMax = new Vector2(free, 1f);
                fill.color = free < AreaLowFraction ? AreaLow : AreaFree;
                if (fill.transform.parent.TryGetComponent(out Image track))
                    track.color = free <= 0f ? AreaFullTrack : AreaTrack;
            }
        }

        // Último valor mostrado, para pulsar o contador só quando ele muda (-1 = ainda sem leitura, não pulsa).
        int _shownNutrients = -1;
        int _shownAnts = -1;

        void PulseCounters(AntColony colony)
        {
            int nutrients = colony.Nutrients;
            if (_shownNutrients >= 0 && nutrients != _shownNutrients)
            {
                // Os números vêm dos fatos (ganho junto da rainha, gasto em OnNutrientsSpent); aqui só o contador reage.
                Pulse.Play(_nutrientsValue, nutrients > _shownNutrients ? Pulse.Gain : Pulse.Loss);
            }
            _shownNutrients = nutrients;

            int ants = colony.Ants.Count;
            if (_shownAnts >= 0 && ants > _shownAnts)
                Pulse.Play(_antsValue, Pulse.Gain);
            _shownAnts = ants;
        }

        void RefreshTexts(AntColony colony)
        {
            PulseCounters(colony);
            _nutrientsValue.text = Loc.T("hud.nutrients.value", colony.Nutrients);
            _antsValue.text = Loc.T("hud.ants.adults", colony.Ants.Count, colony.AdultCapacity);

            string status = _game.SaveStatus;
            _hint.text = status.ToUpperInvariant();
            RefreshRaidAlert(colony);
        }

        int _seenRaids = -1;
        float _raidOverUntil;
        bool _raidOverFirst;
        const float RaidOverSeconds = 6f;

        // A faixa fica acima das janelas (REQ-206). Na tela de evolução o topo é dela (título, saldo e busca): a faixa desce
        // para a tira livre sob a árvore, centrada à esquerda do painel de detalhe (que ocupa o canto inferior direito).
        static readonly Vector2 RaidAlertTreePosition = new Vector2(-340f, 10f);
        bool _raidAlertPlaced, _raidAlertInTree;
        Vector2 _raidAlertAnchorMin, _raidAlertAnchorMax, _raidAlertPivot, _raidAlertPosition;

        void PlaceRaidAlert(bool inTree)
        {
            var rect = (RectTransform)_raidAlert.transform;
            if (!_raidAlertPlaced)
            {
                _raidAlertAnchorMin = rect.anchorMin;
                _raidAlertAnchorMax = rect.anchorMax;
                _raidAlertPivot = rect.pivot;
                _raidAlertPosition = rect.anchoredPosition;
                _raidAlertPlaced = true;
            }
            else if (inTree == _raidAlertInTree)
                return;
            _raidAlertInTree = inTree;
            var bottom = new Vector2(0.5f, 0f);
            rect.anchorMin = inTree ? bottom : _raidAlertAnchorMin;
            rect.anchorMax = inTree ? bottom : _raidAlertAnchorMax;
            rect.pivot = inTree ? bottom : _raidAlertPivot;
            rect.anchoredPosition = inTree ? RaidAlertTreePosition : _raidAlertPosition;
        }

        /// <summary>Alerta no topo: ataque iminente (contagem), cupins atacando (quantos e o que fazem) e o fim do ataque.</summary>
        void RefreshRaidAlert(AntColony colony)
        {
            // Ataque que acabou de terminar: avisa por alguns segundos (o primeiro libera o soldado e a área de resíduos).
            if (_seenRaids >= 0 && colony.RaidsSurvived > _seenRaids)
            {
                _raidOverUntil = Time.unscaledTime + RaidOverSeconds;
                _raidOverFirst = _seenRaids == 0;
            }
            _seenRaids = colony.RaidsSurvived;

            // Cupins e bicho-pau têm relógios próprios (REQ-137): o alerta curto do bicho-pau passa na frente; depois, o
            // estado dos cupins; com os cupins calmos, a travessia.
            string text = null;
            if (colony.StickInsectWarning)
                text = Loc.T("stick.warning", Mathf.CeilToInt(colony.SecondsToStickInsect));
            else
            {
                switch (colony.RaidState)
                {
                    case RaidState.Warning:
                        text = colony.RaidHeldByStorm
                            ? Loc.T("raid.storm")
                            : Loc.T("raid.warning", Mathf.CeilToInt(colony.SecondsToNextRaid));
                        break;
                    case RaidState.Active:
                        text = Loc.T("raid.active", colony.LiveTermites, ObjectiveText(colony.RaidObjective));
                        break;
                    default:
                        if (colony.StickInsect != null)
                            text = Loc.T("stick.active");
                        else if (colony.EarthwormInSight)
                            text = Loc.T("worm.sight");
                        else if (Time.unscaledTime < _raidOverUntil)
                            text = Loc.T(_raidOverFirst ? "raid.over.first" : "raid.over");
                        break;
                }
            }
            bool show = text != null;
            if (_raidAlert.activeSelf != show)
                _raidAlert.SetActive(show);
            if (show)
                _raidAlertText.text = text;
        }

        static string ObjectiveText(RaidObjective objective)
        {
            switch (objective)
            {
                case RaidObjective.Brood: return Loc.T("raid.obj.brood");
                case RaidObjective.Aphids: return Loc.T("raid.obj.aphids");
                case RaidObjective.Farms: return Loc.T("raid.obj.farms");
                case RaidObjective.Sectors: return Loc.T("raid.obj.sectors");
                case RaidObjective.Walls: return Loc.T("raid.obj.walls");
                case RaidObjective.Queen: return Loc.T("raid.obj.queen");
                default: return Loc.T("raid.obj.leave");
            }
        }

        /// <summary>Estado da reprodução em palavras, sem sugerir defeito da rainha (seção 11 do design).</summary>
        internal static string BreedingText(AntColony colony)
        {
            switch (colony.Breeding)
            {
                case BreedingState.Paused:
                    return Loc.T("breed.paused");
                case BreedingState.WaitingQueenRoom:
                    return Loc.T(colony.QueenRoomSize == 0 ? "breed.noqueenroom" : "breed.queenout");
                case BreedingState.WaitingNursery:
                    if (colony.NurseryNeedsCrib)
                        return Loc.T("breed.nocrib");
                    return Loc.T(colony.NurserySlots == 0 ? "breed.nonursery" : "breed.nurseryfull");

                case BreedingState.WaitingExpansion:
                    return Loc.T("breed.expand");
                case BreedingState.WaitingResources:
                    return Loc.T("breed.resources", colony.MinNutrientReserve);
                default:
                    return Loc.T("breed.next", Mathf.CeilToInt(colony.Brood.SecondsToNextLay));
            }
        }
    }
}
