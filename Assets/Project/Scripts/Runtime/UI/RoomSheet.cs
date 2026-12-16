using System;
using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Ficha da sala (REQ-206 etapa 7): painel à direita que abre quando o Dedo clica numa sala pintada
    /// (<see cref="AntFarmGame.RoomInspected"/>), sem pausar e sem cobrir o mapa. Mostra o nome, um selo com o pior aviso, o
    /// status do ambiente, o acabamento do trecho clicado, a área usada com uma barra, até dois avisos do ambiente (os
    /// mesmos de <see cref="ColonyAlerts"/>) e até dois botões: a ação do aviso mais grave e a aba que cuida do ambiente.
    /// Os botões passam pelo mesmo caminho dos Avisos (<see cref="ActionRequested"/>). A hierarquia é montada por
    /// <c>Incrementant/Setup/Montar HUD da partida</c> (<c>AntFarmHudSetup.RoomSheet</c>). Na escola, a ficha fica mais larga
    /// e mostra os pedidos da Escola (<see cref="SchoolSheet"/>, REQ-228) logo abaixo da área; na fundição e na forja, com a
    /// mesma largura, mostra as escolhas da produção (<see cref="WorkshopSheet"/>, REQ-229).
    /// </summary>
    public sealed class RoomSheet : MonoBehaviour
    {
        const float RefreshSeconds = 0.5f, AlertsSeconds = 1f;
        const int MaxLines = 2, MaxActions = 2;

        /// <summary>Largura da ficha e a da ficha da escola, da fundição e da forja (com os controles); o setup usa as mesmas medidas.</summary>
        public const float Width = 470f, SchoolWidth = 580f;

        [SerializeField] AntFarmGame _game;
        [SerializeField] Image _icon;
        [SerializeField] Text _title;
        [SerializeField] Image _chip;
        [SerializeField] Text _chipText;
        [SerializeField] Button _close;
        [SerializeField] Text _status;
        [SerializeField] Text _finish;
        [SerializeField] Text _area;
        [SerializeField] RectTransform _areaFill;
        [SerializeField] Text _areaNote;
        [SerializeField] GameObject _rule;
        [SerializeField] GameObject[] _lineRows = new GameObject[MaxLines];
        [SerializeField] Image[] _lineSeals = new Image[MaxLines];
        [SerializeField] Text[] _lineSealTexts = new Text[MaxLines];
        [SerializeField] Text[] _lineTexts = new Text[MaxLines];
        [SerializeField] GameObject _actionsRow;
        [SerializeField] Button[] _actions = new Button[MaxActions];
        [SerializeField] Text[] _actionLabels = new Text[MaxActions];
        [Tooltip("Ícone de cada ambiente, na ordem dos pincéis (AntFarmGame.BrushLabels); vazio usa o do primeiro.")]
        [SerializeField] Sprite[] _brushIcons;
        [Tooltip("Pedidos da Escola, ligados só quando a sala inspecionada é a escola.")]
        [SerializeField] SchoolSheet _school;
        [Tooltip("Escolhas da produção, ligadas só quando a sala inspecionada é a fundição ou a forja.")]
        [SerializeField] WorkshopSheet _workshop;

        static readonly Color ChipOk = new Color32(0x3e, 0x7a, 0x1e, 0xff);
        static readonly Color AreaOk = new Color32(0x3e, 0x7a, 0x1e, 0xff), AreaFull = new Color32(0xa8, 0x3a, 0x2a, 0xff);

        readonly ColonyAlerts _alerts = new ColonyAlerts();
        readonly AlertAction[] _actionKinds = new AlertAction[MaxActions];
        readonly PaintRoom[] _actionTargets = new PaintRoom[MaxActions];
        float _nextRefresh, _nextAlerts;
        // Ambiente cujas linhas o bloco da produção mostra agora (null fora da fundição e da forja).
        PaintRoom? _workshopRoom;

        /// <summary>Botão da ficha: a ação e o ambiente alvo (o <see cref="AntFarmHud"/> executa, como nos Avisos).</summary>
        public event Action<AlertAction, PaintRoom> ActionRequested;

        public bool Open => gameObject.activeSelf;

        bool Valid =>
            _game != null && _icon != null && _title != null && _chip != null && _chipText != null && _close != null && _status != null &&
            _finish != null && _area != null && _areaFill != null && _areaNote != null && _rule != null && _actionsRow != null &&
            _school != null && _workshop != null;

        void Awake()
        {
            if (!Valid)
            {
                Debug.LogError($"{name}: RoomSheet com referências faltando; rode Incrementant/Setup/Montar HUD da partida.", this);
                enabled = false;
                return;
            }
            _close.onClick.AddListener(_game.ClearInspect);
            for (int i = 0; i < MaxActions; i++)
            {
                int index = i;
                if (_actions[i] != null)
                    _actions[i].onClick.AddListener(() => Run(index));
            }
        }

        void OnEnable()
        {
            _nextRefresh = _nextAlerts = 0f;
        }

        /// <summary>Abre (ou troca) a ficha para a sala escolhida e atualiza na hora.</summary>
        public void Show()
        {
            gameObject.SetActive(true);
            _nextRefresh = _nextAlerts = 0f;
            Refresh();
        }

        public void Hide() => gameObject.SetActive(false);

        /// <summary>Dicas dos pedidos da Escola e das escolhas da produção (o <see cref="HudTooltips"/> é do HUD).</summary>
        public void AttachTooltips(HudTooltips tooltips)
        {
            if (_school != null)
                _school.AttachTooltips(tooltips);
            if (_workshop != null)
                _workshop.AttachTooltips(tooltips);
        }

        void Update()
        {
            if (Time.unscaledTime >= _nextRefresh)
                Refresh();
        }

        void Refresh()
        {
            _nextRefresh = Time.unscaledTime + RefreshSeconds;
            AntColony colony = _game.Colony;
            if (colony == null || !_game.Inspecting)
                return;
            PaintRoom room = _game.InspectedRoom;
            Vector2Int cell = _game.InspectedCell;

            bool school = room == PaintRoom.School;
            if (_school.gameObject.activeSelf != school)
                _school.gameObject.SetActive(school);
            bool workshop = room == PaintRoom.Smelter || room == PaintRoom.Forge;
            if (_workshop.gameObject.activeSelf != workshop)
                _workshop.gameObject.SetActive(workshop);
            if (workshop && room != _workshopRoom)
                _workshop.Show(room == PaintRoom.Forge);
            _workshopRoom = workshop ? room : (PaintRoom?)null;
            var rect = (RectTransform)transform;
            float width = school || workshop ? SchoolWidth : Width;
            if (!Mathf.Approximately(rect.sizeDelta.x, width))
                rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);

            int brush = AntFarmGame.BrushIndexOf(room);
            if (_brushIcons != null && brush >= 0 && brush < _brushIcons.Length && _brushIcons[brush] != null)
                _icon.sprite = _brushIcons[brush];
            _title.text = Loc.T(HudTooltipTexts.RoomNameKey(room)).ToUpperInvariant();

            _status.text = HudTooltipTexts.RoomStatus(colony, _game.Grid, room) ?? "";
            string finish = HudTooltipTexts.RoomFinish(colony, _game.Grid, room, cell.x, cell.y);
            _finish.text = finish ?? "";
            _finish.gameObject.SetActive(!string.IsNullOrEmpty(finish));

            PaintBudget budget = colony.PaintBudget;
            int used = budget.Used(room), limit = budget.Limit(room);
            _area.text = HudTooltipTexts.RoomArea(colony, room);
            float fill = limit > 0 ? Mathf.Clamp01((float)used / limit) : 1f;
            _areaFill.anchorMax = new Vector2(fill, 1f);
            bool atLimit = budget.Available(room) <= 0;
            var fillImage = _areaFill.GetComponent<Image>();
            if (fillImage != null)
                fillImage.color = atLimit ? AreaFull : AreaOk;
            _areaNote.text = atLimit ? Loc.T("room.sheet.arealimit") : "";
            _areaNote.gameObject.SetActive(atLimit);

            if (Time.unscaledTime >= _nextAlerts)
            {
                _nextAlerts = Time.unscaledTime + AlertsSeconds;
                _alerts.Build(colony, _game.Grid);
            }
            FillAlerts(room);
        }

        void FillAlerts(PaintRoom room)
        {
            AlertGroup group = null;
            foreach (AlertGroup g in _alerts.Rooms)
                if (g.HasRoom && g.Room == room)
                {
                    group = g;
                    break;
                }

            // Linhas da mais grave para a mais leve, até duas; a primeira ação útil vira o primeiro botão.
            int shown = 0, actions = 0;
            int lines = group != null ? group.Lines.Count : 0;
            AlertLevel worst = AlertLevel.Hint;
            for (int level = (int)AlertLevel.Blocked; level >= (int)AlertLevel.Hint && shown < MaxLines; level--)
                for (int i = 0; i < lines && shown < MaxLines; i++)
                {
                    if ((int)group.Levels[i] != level)
                        continue;
                    if (shown == 0)
                        worst = group.Levels[i];
                    FillLine(shown++, group.Levels[i], group.Lines[i]);
                    AlertAction action = group.Actions[i];
                    if (actions == 0 && action != AlertAction.None && action != AlertAction.Focus)
                        AddAction(ref actions, action, group.Targets[i]);
                }
            for (int i = shown; i < MaxLines; i++)
                if (_lineRows[i] != null)
                    _lineRows[i].SetActive(false);

            AlertAction tab = TabFor(room);
            if (tab != AlertAction.None && (actions == 0 || _actionKinds[0] != tab))
                AddAction(ref actions, tab, room);
            for (int i = 0; i < MaxActions; i++)
                if (_actions[i] != null)
                    _actions[i].gameObject.SetActive(i < actions);

            _rule.SetActive(shown > 0 || actions > 0);
            _actionsRow.SetActive(actions > 0);
            if (shown == 0)
            {
                _chip.color = ChipOk;
                _chipText.color = Color.white;
                _chipText.text = Loc.T("room.sheet.ok");
            }
            else
            {
                _chip.color = AlertsPanel.SealColors[(int)worst];
                _chipText.color = AlertsPanel.SealInk[(int)worst];
                _chipText.text = AlertsPanel.LevelLabel(worst).Trim('[', ']');
            }
        }

        void FillLine(int row, AlertLevel level, string text)
        {
            if (_lineRows[row] == null)
                return;
            _lineRows[row].SetActive(true);
            _lineSeals[row].color = AlertsPanel.SealColors[(int)level];
            _lineSealTexts[row].color = AlertsPanel.SealInk[(int)level];
            _lineSealTexts[row].text = AlertsPanel.LevelLabel(level).Trim('[', ']');
            AlertsPanel.SplitSentence(text, out string main, out string detail);
            _lineTexts[row].text = string.IsNullOrEmpty(detail) ? main : main + "\n<size=12><color=#8c7a64>" + detail + "</color></size>";
        }

        void AddAction(ref int count, AlertAction action, PaintRoom target)
        {
            if (count >= MaxActions)
                return;
            _actionKinds[count] = action;
            _actionTargets[count] = target;
            if (_actionLabels[count] != null)
                _actionLabels[count].text = AlertsPanel.ActionLabel(action);
            count++;
        }

        /// <summary>
        /// Aba ou tela que cuida do ambiente: os depósitos que são destino de recurso (construção, nutrientes, areia, água) →
        /// Destinos; os outros depósitos com seção própria → Depósitos; rainha e berçário → Rainha. Fundição e forja têm as
        /// escolhas na própria ficha (REQ-229). Hospital, cozinha, armazéns e as demais salas não têm aba (nada a escolher lá).
        /// </summary>
        static AlertAction TabFor(PaintRoom room)
        {
            switch (room)
            {
                case PaintRoom.BlockStore:
                case PaintRoom.NutrientStore:
                case PaintRoom.SandStore:
                case PaintRoom.WaterStore:
                    return AlertAction.Routes;
                case PaintRoom.Queen:
                case PaintRoom.Nursery:
                    return AlertAction.Queen;
            }
            return ColonyAlerts.CategoryOf(room) == AlertRoomCategory.Storage &&
                   WorkPolicy.TryGetDepotSection(PaintBudget.StorageOf(room), out _) ? AlertAction.Depots : AlertAction.None;
        }

        void Run(int index) => ActionRequested?.Invoke(_actionKinds[index], _actionTargets[index]);
    }
}
