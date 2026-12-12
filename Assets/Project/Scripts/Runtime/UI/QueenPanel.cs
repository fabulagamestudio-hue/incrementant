using System;
using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Submenu Rainha (REQ-206, etapa 4): três seletores (Ocupação, Reprodução e Postura), a grade de classes só no
    /// Tipo específico, o próximo ovo com a barra do ciclo e a conta das vagas (adultas + crias). Só lê e muda
    /// <see cref="AntColony"/>; quem abre e fecha é o <see cref="AntFarmHud"/>. A hierarquia e as medidas vêm do setup do HUD
    /// (<c>Incrementant/Setup/Montar HUD da partida</c>), que usa as constantes daqui.
    /// </summary>
    public sealed class QueenPanel : MonoBehaviour
    {
        /// <summary>Seletor: botão com a escolha de agora, descrição embaixo e a lista que abre por cima do painel.</summary>
        [Serializable]
        public sealed class Picker
        {
            public Button Toggle;
            public Text Label;
            public Image Icon;
            public Text Description;
            public RectTransform List;
            public Button[] Options;
            public Image[] OptionImages;
            public Text[] OptionLabels;
            public Image[] OptionIcons;

            public bool Valid(int n) =>
                Toggle != null && Label != null && Icon != null && Description != null && List != null &&
                Has(Options, n) && Has(OptionImages, n) && Has(OptionLabels, n) && Has(OptionIcons, n);
        }

        [SerializeField] AntFarmGame _game;
        [Tooltip("Uma opção por valor de QueenJobs.All.")]
        [SerializeField] Picker _job = new Picker();
        [Tooltip("Uma opção por QueenMode, na ordem do enum.")]
        [SerializeField] Picker _mode = new Picker();
        [Tooltip("Uma opção por QueenStance, na ordem do enum.")]
        [SerializeField] Picker _stance = new Picker();
        [Tooltip("Fundo transparente atrás das listas: clicar fora fecha a lista aberta.")]
        [SerializeField] Button _blocker;

        [Header("Grade de classes (só no Tipo específico), uma por AntFarmHud.CreatableRoles")]
        [SerializeField] GameObject _typeGrid;
        [SerializeField] Button[] _typeButtons;
        [SerializeField] Image[] _typeImages;
        [SerializeField] Text[] _typeLabels;

        [Header("Parte de baixo (Postura, próximo ovo e colônia): desce quando a grade aparece")]
        [SerializeField] RectTransform _lower;
        [SerializeField] Text _nextRole;
        [SerializeField] Text _nextCost;
        [SerializeField] RectTransform _nextBar;
        [SerializeField] Text _breeding;
        [SerializeField] Text _slotsInline;
        [SerializeField] GameObject _colonyBlock;
        [SerializeField] Text _slots;
        [SerializeField] Text _slotsSplit;
        [SerializeField] Text[] _brood;
        [SerializeField] Text _nursery;

        [SerializeField] Sprite _buttonIdle;
        [SerializeField] Sprite _buttonActive;

        // ---------------------------------------------------------------- medidas (o setup do HUD usa as mesmas)

        public const float Width = 560f, LabelX = 16f, LabelWidth = 156f, FieldX = 176f, FieldWidth = 368f, FieldHeight = 42f;
        public const float JobTop = 56f, ModeTop = 136f, GridTop = 216f, TypeWidth = 258f, TypeStep = 46f;
        public const float DescriptionGap = 2f, DescriptionHeight = 32f;
        /// <summary>Topo da parte de baixo, relativo a ela: seletor da Postura, próximo ovo e colônia.</summary>
        public const float StanceTop = 0f, NextHeaderTop = 76f, NextRowTop = 106f, BarTop = 136f, BreedingTop = 150f,
                           InlineTop = 172f, ColonyHeaderTop = 182f, SlotsTop = 212f, SplitTop = 240f, BroodTop = 264f, NurseryTop = 290f;
        const float InlineBottom = 194f, ColonyBottom = 316f, BottomPadding = 16f;
        /// <summary>Opções da lista: altura de uma linha (Ocupação) e de duas (Reprodução e Postura, com a descrição).</summary>
        public const float OptionHeight = 42f, TallOptionHeight = 66f, OptionGap = 4f, ListPadding = 8f;

        public static int TypeRows => (AntFarmHud.CreatableRoles.Length + 1) / 2;
        static float GridHeight => TypeRows * TypeStep;

        /// <summary>Altura do painel sem a grade (Automático, Pausado) e com ela (Tipo específico).</summary>
        public static float ShortHeight => GridTop + ColonyBottom + BottomPadding;
        public static float TallHeight => GridTop + GridHeight + InlineBottom + BottomPadding;

        public static float ListHeight(int options, float optionHeight) =>
            2 * ListPadding + options * optionHeight + Mathf.Max(0, options - 1) * OptionGap;

        const string MutedHex = "#8C7A64", InkHex = "#3B2112", BadHex = "#A83A2A";
        const float RefreshSeconds = 0.25f;
        static readonly Color BlockedTint = new Color(0.62f, 0.62f, 0.62f);

        static readonly QueenMode[] Modes = { QueenMode.Automatic, QueenMode.Specific, QueenMode.Paused };
        static readonly QueenStance[] Stances = { QueenStance.Defensive, QueenStance.Offensive };

        UnityAction[] _jobHandlers, _modeHandlers, _stanceHandlers, _typeHandlers;
        UnityAction _jobToggle, _modeToggle, _stanceToggle;
        Picker _open;
        bool _valid;
        bool? _gridShown;
        float _nextRefresh;

        void Awake()
        {
            int roles = AntFarmHud.CreatableRoles.Length;
            _valid = _game != null && _blocker != null && _typeGrid != null && _lower != null && _nextRole != null && _nextCost != null &&
                     _nextBar != null && _breeding != null && _slotsInline != null && _colonyBlock != null && _slots != null &&
                     _slotsSplit != null && Has(_brood, 3) && _nursery != null && _job != null && _job.Valid(QueenJobs.All.Length) &&
                     _mode != null && _mode.Valid(Modes.Length) && _stance != null && _stance.Valid(Stances.Length) &&
                     Has(_typeButtons, roles) && Has(_typeImages, roles) && Has(_typeLabels, roles);
            if (!_valid)
            {
                Debug.LogError($"{name}: QueenPanel com referências faltando (rode Incrementant/Setup/Montar HUD da partida).", this);
                enabled = false;
                return;
            }
            _jobHandlers = new UnityAction[QueenJobs.All.Length];
            for (int i = 0; i < _jobHandlers.Length; i++)
            {
                QueenJob job = QueenJobs.All[i];
                _jobHandlers[i] = () => SetJob(job);
            }
            _modeHandlers = new UnityAction[Modes.Length];
            for (int i = 0; i < _modeHandlers.Length; i++)
            {
                QueenMode mode = Modes[i];
                _modeHandlers[i] = () => SetMode(mode);
            }
            _stanceHandlers = new UnityAction[Stances.Length];
            for (int i = 0; i < _stanceHandlers.Length; i++)
            {
                QueenStance stance = Stances[i];
                _stanceHandlers[i] = () => SetStance(stance);
            }
            _typeHandlers = new UnityAction[roles];
            for (int i = 0; i < roles; i++)
            {
                AntRole role = AntFarmHud.CreatableRoles[i];
                _typeHandlers[i] = () => ChooseType(role);
            }
            _jobToggle = () => ToggleList(_job);
            _modeToggle = () => ToggleList(_mode);
            _stanceToggle = () => ToggleList(_stance);
        }

        static bool Has<T>(T[] array, int length) where T : class
        {
            if (array == null || array.Length != length)
                return false;
            foreach (T item in array)
            {
                if (item == null)
                    return false;
            }
            return true;
        }

        void OnEnable()
        {
            if (!_valid)
                return;
            Bind(_job, _jobToggle, _jobHandlers, true);
            Bind(_mode, _modeToggle, _modeHandlers, true);
            Bind(_stance, _stanceToggle, _stanceHandlers, true);
            for (int i = 0; i < _typeButtons.Length; i++)
                _typeButtons[i].onClick.AddListener(_typeHandlers[i]);
            _blocker.onClick.AddListener(CloseList);
            CloseList();
            _gridShown = null;
            _nextRefresh = 0f;
        }

        void OnDisable()
        {
            if (!_valid)
                return;
            Bind(_job, _jobToggle, _jobHandlers, false);
            Bind(_mode, _modeToggle, _modeHandlers, false);
            Bind(_stance, _stanceToggle, _stanceHandlers, false);
            for (int i = 0; i < _typeButtons.Length; i++)
                _typeButtons[i].onClick.RemoveListener(_typeHandlers[i]);
            _blocker.onClick.RemoveListener(CloseList);
            CloseList();
        }

        static void Bind(Picker picker, UnityAction toggle, UnityAction[] handlers, bool bind)
        {
            if (bind)
                picker.Toggle.onClick.AddListener(toggle);
            else
                picker.Toggle.onClick.RemoveListener(toggle);
            for (int i = 0; i < handlers.Length; i++)
            {
                if (bind)
                    picker.Options[i].onClick.AddListener(handlers[i]);
                else
                    picker.Options[i].onClick.RemoveListener(handlers[i]);
            }
        }

        /// <summary>Dicas dos seletores, das opções e da grade (o <see cref="HudTooltips"/> é do HUD).</summary>
        public void AttachTooltips(HudTooltips tooltips)
        {
            if (!_valid)
                return;
            tooltips.Attach(_job.Toggle, () => Loc.T("tip.colony.queen.choose"));
            for (int i = 0; i < _job.Options.Length; i++)
            {
                QueenJob job = QueenJobs.All[i];
                tooltips.Attach(_job.Options[i], () => JobTip(job));
            }
            tooltips.Attach(_mode.Toggle, () => _game.Colony != null ? HudTooltipTexts.Mode(_game.Colony.QueenMode) : null);
            for (int i = 0; i < _mode.Options.Length; i++)
            {
                QueenMode mode = Modes[i];
                tooltips.Attach(_mode.Options[i], () => HudTooltipTexts.Mode(mode));
            }
            tooltips.Attach(_stance.Toggle, () => _game.Colony != null ? HudTooltipTexts.Stance(_game.Colony.QueenStance) : null);
            for (int i = 0; i < _stance.Options.Length; i++)
            {
                QueenStance stance = Stances[i];
                tooltips.Attach(_stance.Options[i], () => HudTooltipTexts.Stance(stance));
            }
            for (int i = 0; i < _typeButtons.Length; i++)
            {
                AntRole role = AntFarmHud.CreatableRoles[i];
                tooltips.Attach(_typeButtons[i], () => HudTooltipTexts.Role(_game.Colony, role));
            }
        }

        /// <summary>Peças que o tutorial guiado destaca (REQ-182): o seletor da Ocupação e uma opção da lista dele.</summary>
        public RectTransform JobSelectorRect => (RectTransform)_job.Toggle.transform;
        public RectTransform JobOptionRect(QueenJob job) => (RectTransform)_job.Options[Array.IndexOf(QueenJobs.All, job)].transform;

        // ---------------------------------------------------------------- escolhas

        void SetJob(QueenJob job)
        {
            if (_game.Colony != null)
                _game.Colony.QueenJob = job;
            CloseList();
        }

        void SetMode(QueenMode mode)
        {
            AntColony colony = _game.Colony;
            if (colony != null)
                colony.SetQueenPolicy(mode, colony.QueenTarget);
            CloseList();
        }

        void SetStance(QueenStance stance)
        {
            if (_game.Colony != null)
                _game.Colony.QueenStance = stance;
            CloseList();
        }

        /// <summary>Escolher um tipo já põe a rainha no modo específico.</summary>
        void ChooseType(AntRole role)
        {
            AntColony colony = _game.Colony;
            if (colony != null && colony.Tree.IsRoleUnlocked(role))
                colony.SetQueenPolicy(QueenMode.Specific, role);
            _nextRefresh = 0f;
        }

        // ---------------------------------------------------------------- listas

        void ToggleList(Picker picker)
        {
            bool open = _open != picker;
            CloseList();
            AntColony colony = _game.Colony;
            if (!open || colony == null)
                return;
            int shown = 0;
            float height = picker == _job ? OptionHeight : TallOptionHeight;
            for (int i = 0; i < picker.Options.Length; i++)
            {
                bool offered = picker != _job || Offers(colony, QueenJobs.All[i]);
                picker.Options[i].gameObject.SetActive(offered);
                if (!offered)
                    continue;
                // Empilha com a lista fechada: o idle do ButtonJuice soma deslocamentos ao anchoredPosition.
                var rect = (RectTransform)picker.Options[i].transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -(ListPadding + shown * (height + OptionGap)));
                shown++;
            }
            picker.List.sizeDelta = new Vector2(picker.List.sizeDelta.x, ListHeight(shown, height));
            // A lista é filha do painel (desenhada por cima de tudo); abre logo abaixo do seletor, que pode ter descido com a grade.
            var toggle = (RectTransform)picker.Toggle.transform;
            var panel = (RectTransform)transform;
            Vector3 bottomLeft = panel.InverseTransformPoint(toggle.TransformPoint(new Vector3(toggle.rect.xMin, toggle.rect.yMin)));
            picker.List.anchoredPosition = new Vector2(bottomLeft.x - ListPadding, bottomLeft.y + ListPadding - 2f);
            picker.List.gameObject.SetActive(true);
            _blocker.gameObject.SetActive(true);
            _open = picker;
            _nextRefresh = 0f;
        }

        void CloseList()
        {
            if (!_valid)
                return;
            _job.List.gameObject.SetActive(false);
            _mode.List.gameObject.SetActive(false);
            _stance.List.gameObject.SetActive(false);
            _blocker.gameObject.SetActive(false);
            _open = null;
            _nextRefresh = 0f;
        }

        /// <summary>A opção aparece na lista: o ninho, as classes já liberadas e a que a rainha já faz.</summary>
        static bool Offers(AntColony colony, QueenJob job) =>
            !QueenJobs.TryGetRole(job, out AntRole role) || colony.Tree.IsRoleUnlocked(role) || job == colony.QueenJob;

        // ---------------------------------------------------------------- atualização

        void Update()
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            // A barra do ovo anda todo quadro; os textos, a cada RefreshSeconds.
            bool laying = colony.Breeding == BreedingState.Available;
            _nextBar.anchorMax = new Vector2(laying ? colony.Brood.LayProgress : 0f, 1f);
            if (Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + RefreshSeconds;
            Refresh(colony);
        }

        void Refresh(AntColony colony)
        {
            bool specific = colony.QueenMode == QueenMode.Specific;
            if (_gridShown != specific)
                Layout(specific);

            int job = Array.IndexOf(QueenJobs.All, colony.QueenJob);
            ShowChoice(_job, job);
            _job.Description.text = QueenJobs.TryGetRole(colony.QueenJob, out AntRole jobRole)
                ? Loc.T("queen.job.desc.role", ColonyPanel.RoleName(jobRole)) + " " + Tint(BadHex, Loc.T("queen.job.desc.away"))
                : Loc.T("queen.job.desc.nest");
            for (int i = 0; i < _job.Options.Length; i++)
                _job.OptionLabels[i].text = JobLabel(QueenJobs.All[i]);

            ShowChoice(_mode, Array.IndexOf(Modes, colony.QueenMode));
            _mode.Description.text = Loc.T(ModeDescriptionKey(colony.QueenMode));
            for (int i = 0; i < Modes.Length; i++)
                _mode.OptionLabels[i].text = TwoLines(AntFarmHud.ModeLabel(Modes[i]), Loc.T(ModeDescriptionKey(Modes[i])));

            ShowChoice(_stance, Array.IndexOf(Stances, colony.QueenStance));
            _stance.Description.text = Loc.T(StanceDescriptionKey(colony.QueenStance));
            for (int i = 0; i < Stances.Length; i++)
                _stance.OptionLabels[i].text = TwoLines(AntFarmHud.StanceLabel(Stances[i]), Loc.T(StanceDescriptionKey(Stances[i])));

            if (specific)
                RefreshTypes(colony);

            AntRole? next = colony.NextAntRole;
            _nextRole.text = next.HasValue ? RoleName(next.Value) : Loc.T("queen.next.none");
            _nextCost.text = next.HasValue ? Loc.T("hud.nutrients.value", colony.CostOf(next.Value)) : "";
            _breeding.text = AntFarmHud.BreedingText(colony);

            int adults = colony.Ants.Count, brood = colony.Brood.Count;
            if (specific)
                _slotsInline.text = Loc.T("queen.slots.inline", Ink(adults), Ink(brood), Ink(adults + brood), Ink(colony.AdultCapacity));
            else
            {
                _slots.text = $"{adults + brood}/{colony.AdultCapacity}";
                _slotsSplit.text = Loc.T("queen.slots.split", Ink(adults), Ink(brood));
                _brood[0].text = colony.Brood.Eggs.ToString();
                _brood[1].text = colony.Brood.Larvae.ToString();
                _brood[2].text = colony.Brood.Pupae.ToString();
                _nursery.text = $"{brood}/{colony.NurserySlots}";
            }
        }

        /// <summary>A grade só existe no Tipo específico: a parte de baixo desce e o painel cresce; a colônia vira uma linha.</summary>
        void Layout(bool specific)
        {
            // Com a grade mudando, a lista aberta ficaria fora do lugar; na primeira arrumação (painel recém-aberto) não há o que fechar.
            if (_gridShown.HasValue)
                CloseList();
            _gridShown = specific;
            _typeGrid.SetActive(specific);
            _lower.anchoredPosition = new Vector2(_lower.anchoredPosition.x, -(GridTop + (specific ? GridHeight : 0f)));
            _colonyBlock.SetActive(!specific);
            _slotsInline.gameObject.SetActive(specific);
            var panel = (RectTransform)transform;
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, specific ? TallHeight : ShortHeight);
        }

        void ShowChoice(Picker picker, int current)
        {
            if (current < 0)
                return;
            picker.Label.text = picker == _job ? JobLabel(QueenJobs.All[current]) : picker == _mode
                ? AntFarmHud.ModeLabel(Modes[current]) : AntFarmHud.StanceLabel(Stances[current]);
            picker.Icon.sprite = picker.OptionIcons[current].sprite;
            picker.Icon.color = picker.OptionIcons[current].color;
            for (int i = 0; i < picker.OptionImages.Length; i++)
                picker.OptionImages[i].sprite = i == current ? _buttonActive : _buttonIdle;
        }

        /// <summary>Nome em cima; embaixo as adultas da classe e o custo, apagados, ou o nó que a libera.</summary>
        void RefreshTypes(AntColony colony)
        {
            for (int i = 0; i < _typeLabels.Length; i++)
            {
                AntRole role = AntFarmHud.CreatableRoles[i];
                bool unlocked = colony.Tree.IsRoleUnlocked(role);
                _typeImages[i].sprite = unlocked && colony.QueenTarget == role ? _buttonActive : _buttonIdle;
                _typeImages[i].color = unlocked ? Color.white : BlockedTint;
                string detail = unlocked
                    ? Loc.T("hud.type.count", Ink(colony.CountOf(role)), colony.CostOf(role))
                    : Loc.T("hud.type.locked", QueenTree.UnlockNodeOf(role).Value);
                _typeLabels[i].text = RoleName(role) + "\n" + Tint(MutedHex, detail);
            }
        }

        // ---------------------------------------------------------------- textos

        static string RoleName(AntRole role) => Loc.T(AntFarmHud.RoleKey(role));

        static string JobLabel(QueenJob job) =>
            QueenJobs.TryGetRole(job, out AntRole role) ? RoleName(role) : Loc.T("colony.queen.nest");

        static string JobTip(QueenJob job) =>
            QueenJobs.TryGetRole(job, out AntRole role) ? Loc.T("tip.colony.queen.role", ColonyPanel.RoleName(role)) : Loc.T("tip.colony.queen.nest");

        static string TwoLines(string name, string description) =>
            name + "\n<size=11>" + Tint(MutedHex, description) + "</size>";

        static string Tint(string hex, string text) => "<color=" + hex + ">" + text + "</color>";

        static string Ink(int value) => Tint(InkHex, value.ToString());

        public static string ModeDescriptionKey(QueenMode mode) =>
            mode == QueenMode.Automatic ? "queen.mode.desc.auto" : mode == QueenMode.Specific ? "queen.mode.desc.specific" : "queen.mode.desc.paused";

        public static string StanceDescriptionKey(QueenStance stance) =>
            stance == QueenStance.Offensive ? "queen.stance.desc.offensive" : "queen.stance.desc.defensive";
    }
}
