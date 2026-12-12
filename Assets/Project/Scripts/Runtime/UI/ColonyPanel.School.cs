using System;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Aba Escola do painel da colônia (REQ-112, etapa 3 do documento 50): o jogador escolhe a classe de origem e a de destino
    /// numa lista suspensa (pedido do desenvolvedor em 2026-12-05) e quantas, e o pedido entra na fila de <see cref="AntColony.SchoolOrders"/>; o jogo escolhe as formigas. Cada pedido da
    /// fila tem "-", "+", o que falta, as alunas chamadas com o progresso médio (texto e barra) e o X que cancela. Guia: SchoolGuide.md.
    /// </summary>
    public sealed partial class ColonyPanel
    {
        [Header("Escola: novo pedido (origem, destino, quantas) e uma linha por pedido da fila")]
        [SerializeField] Button _schoolTab;
        [SerializeField] Image _schoolTabImage;
        [SerializeField] GameObject _schoolPage;
        [SerializeField] Text _schoolState;
        [SerializeField] Button _schoolFrom;
        [SerializeField] Text _schoolFromLabel;
        [SerializeField] Image _schoolFromIcon;
        [SerializeField] Button _schoolTo;
        [SerializeField] Text _schoolToLabel;
        [SerializeField] Image _schoolToIcon;
        [SerializeField] Button _schoolCountMinus;
        [SerializeField] Button _schoolCountPlus;
        [SerializeField] Text _schoolCount;
        [SerializeField] Button _schoolAdd;
        [Tooltip("Uma por linha da fila (SchoolOrderRows); a linha some quando não há pedido nela.")]
        [SerializeField] GameObject[] _schoolRows;
        [SerializeField] Text[] _schoolRowLabels;
        [SerializeField] Button[] _schoolRowMinus;
        [SerializeField] Text[] _schoolRowCounts;
        [SerializeField] Button[] _schoolRowPlus;
        [SerializeField] Text[] _schoolRowProgress;
        [Tooltip("Preenchimento da barra da aula de cada linha: o painel o estica pela âncora até o progresso médio e esconde a barra enquanto ninguém estuda.")]
        [SerializeField] Image[] _schoolRowBars;
        [SerializeField] Button[] _schoolRowCancel;
        [Header("Escola: lista suspensa das classes, aberta sob a origem ou o destino; uma opção por AntRoles.All")]
        [SerializeField] RectTransform _schoolRoleList;
        [Tooltip("Fundo transparente atrás da lista: clicar fora dela a fecha.")]
        [SerializeField] Button _schoolRoleBlocker;
        [SerializeField] Button[] _schoolRoleOptions;
        [SerializeField] Image[] _schoolRoleImages;
        [SerializeField] Text[] _schoolRoleLabels;

        /// <summary>Linhas da fila à mostra; pedidos além delas aparecem só na contagem do estado.</summary>
        public const int SchoolOrderRows = 7;

        /// <summary>Largura dos seletores de origem e destino e posição x do destino na página (a origem fica em 0).</summary>
        public const float SchoolRoleWidth = 400f, SchoolToX = 460f;

        enum SchoolPick { None, From, To }

        AntRole _schoolFromRole = AntRole.Worker;
        AntRole _schoolToRole = AntRole.Worker;
        int _schoolAmount = 1;
        SchoolPick _schoolPick;
        UnityAction[] _schoolMinusHandlers, _schoolPlusHandlers, _schoolCancelHandlers, _schoolRoleHandlers;
        // Ícone de cada classe, por valor de AntRole: a arte já posta na opção dela na lista da escola (null sem opção).
        Image[] _roleIcon;

        bool SchoolValid() =>
            _schoolTab != null && _schoolTabImage != null && _schoolPage != null && _schoolState != null &&
            _schoolFrom != null && _schoolFromLabel != null && _schoolFromIcon != null &&
            _schoolTo != null && _schoolToLabel != null && _schoolToIcon != null &&
            _schoolCountMinus != null && _schoolCountPlus != null && _schoolCount != null && _schoolAdd != null &&
            Has(_schoolRows, SchoolOrderRows) && Has(_schoolRowLabels, SchoolOrderRows) && Has(_schoolRowMinus, SchoolOrderRows) &&
            Has(_schoolRowCounts, SchoolOrderRows) && Has(_schoolRowPlus, SchoolOrderRows) &&
            Has(_schoolRowProgress, SchoolOrderRows) && Has(_schoolRowBars, SchoolOrderRows) && Has(_schoolRowCancel, SchoolOrderRows) &&
            _schoolRoleList != null && _schoolRoleBlocker != null && Has(_schoolRoleOptions, AntRoles.All.Length) &&
            Has(_schoolRoleImages, AntRoles.All.Length) && Has(_schoolRoleLabels, AntRoles.All.Length);

        void InitSchool()
        {
            _schoolMinusHandlers = new UnityAction[SchoolOrderRows];
            _schoolPlusHandlers = new UnityAction[SchoolOrderRows];
            _schoolCancelHandlers = new UnityAction[SchoolOrderRows];
            for (int i = 0; i < SchoolOrderRows; i++)
            {
                int row = i;
                _schoolMinusHandlers[i] = () => StepOrder(row, -1);
                _schoolPlusHandlers[i] = () => StepOrder(row, +1);
                _schoolCancelHandlers[i] = () => CancelOrder(row);
            }
            _schoolRoleHandlers = new UnityAction[AntRoles.All.Length];
            for (int i = 0; i < _schoolRoleHandlers.Length; i++)
            {
                AntRole role = AntRoles.All[i];
                _schoolRoleHandlers[i] = () => PickSchoolRole(role);
            }
            _roleIcon = new Image[Enum.GetValues(typeof(AntRole)).Length];
            for (int i = 0; i < AntRoles.All.Length; i++)
            {
                Transform icon = _schoolRoleOptions[i].transform.Find("Icone");
                if (icon != null)
                    _roleIcon[(int)AntRoles.All[i]] = icon.GetComponent<Image>();
            }
        }

        void BindSchool(bool bind)
        {
            Bind(_schoolTab, ShowSchool, bind);
            Bind(_schoolFrom, ToggleFromList, bind);
            Bind(_schoolTo, ToggleToList, bind);
            Bind(_schoolRoleBlocker, CloseSchoolRoleList, bind);
            for (int i = 0; i < _schoolRoleOptions.Length; i++)
                Bind(_schoolRoleOptions[i], _schoolRoleHandlers[i], bind);
            Bind(_schoolCountMinus, LessAmount, bind);
            Bind(_schoolCountPlus, MoreAmount, bind);
            Bind(_schoolAdd, AddOrder, bind);
            for (int i = 0; i < SchoolOrderRows; i++)
            {
                Bind(_schoolRowMinus[i], _schoolMinusHandlers[i], bind);
                Bind(_schoolRowPlus[i], _schoolPlusHandlers[i], bind);
                Bind(_schoolRowCancel[i], _schoolCancelHandlers[i], bind);
            }
        }

        static void Bind(Button button, UnityAction action, bool bind)
        {
            if (bind)
                button.onClick.AddListener(action);
            else
                button.onClick.RemoveListener(action);
        }

        void AttachSchoolTooltips(HudTooltips tooltips)
        {
            tooltips.Attach(_schoolFrom, () => Loc.T("tip.colony.school.from"));
            tooltips.Attach(_schoolTo, () => Loc.T("tip.colony.school.to"));
            tooltips.Attach(_schoolCountMinus, () => Loc.T("tip.colony.school.count"));
            tooltips.Attach(_schoolCountPlus, () => Loc.T("tip.colony.school.count"));
            tooltips.Attach(_schoolAdd, () => Loc.T("tip.colony.school.add"));
            for (int i = 0; i < SchoolOrderRows; i++)
            {
                tooltips.Attach(_schoolRowMinus[i], () => Loc.T("tip.colony.school.minus"));
                tooltips.Attach(_schoolRowCancel[i], () => Loc.T("tip.colony.school.cancel"));
            }
        }

        // ---------------------------------------------------------------- novo pedido

        /// <summary>Origem oferecida: classe com formigas adultas agora.</summary>
        bool OffersFrom(AntRole role) => _census.Roles[(int)role] > 0;

        /// <summary>Destino oferecido: classe liberada na árvore e diferente da origem.</summary>
        bool OffersTo(AntColony colony, AntRole role) => role != _schoolFromRole && colony.Tree.IsRoleUnlocked(role);

        void ToggleFromList() => ToggleSchoolRoleList(SchoolPick.From);

        void ToggleToList() => ToggleSchoolRoleList(SchoolPick.To);

        /// <summary>
        /// Abre a lista sob o seletor clicado, só com as classes oferecidas. Com a lista aberta, o fundo transparente cobre a
        /// página, então qualquer outro clique (inclusive no outro seletor) só a fecha.
        /// </summary>
        void ToggleSchoolRoleList(SchoolPick pick)
        {
            AntColony colony = _game.Colony;
            bool open = colony != null && !_schoolRoleList.gameObject.activeSelf && LayoutSchoolRoleList(colony, pick) > 0;
            _schoolPick = open ? pick : SchoolPick.None;
            _schoolRoleList.gameObject.SetActive(open);
            _schoolRoleBlocker.gameObject.SetActive(open);
            _nextRefresh = 0f;
        }

        void CloseSchoolRoleList()
        {
            _schoolPick = SchoolPick.None;
            _schoolRoleList.gameObject.SetActive(false);
            _schoolRoleBlocker.gameObject.SetActive(false);
        }

        /// <summary>
        /// Mostra e empilha as opções oferecidas (na origem, com quantas adultas há) e devolve quantas são. Roda com a lista
        /// fechada, como a da rainha: o idle do <see cref="Juice.ButtonJuice"/> soma deslocamentos ao anchoredPosition.
        /// </summary>
        int LayoutSchoolRoleList(AntColony colony, SchoolPick pick)
        {
            AntRole current = pick == SchoolPick.From ? _schoolFromRole : _schoolToRole;
            int shown = 0;
            for (int i = 0; i < _schoolRoleOptions.Length; i++)
            {
                AntRole role = AntRoles.All[i];
                bool offered = pick == SchoolPick.From ? OffersFrom(role) : OffersTo(colony, role);
                _schoolRoleOptions[i].gameObject.SetActive(offered);
                if (!offered)
                    continue;
                _schoolRoleLabels[i].text = pick == SchoolPick.From
                    ? AntFarmHud.RoleLabel(role) + "  " + _census.Roles[(int)role]
                    : AntFarmHud.RoleLabel(role);
                _schoolRoleImages[i].sprite = role == current ? _buttonActive : _buttonIdle;
                var rect = (RectTransform)_schoolRoleOptions[i].transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -(QueenListPadding + shown * QueenOptionStep));
                shown++;
            }
            float x = (pick == SchoolPick.From ? 0f : SchoolToX) - QueenListPadding;
            _schoolRoleList.anchoredPosition = new Vector2(x, _schoolRoleList.anchoredPosition.y);
            _schoolRoleList.sizeDelta = new Vector2(_schoolRoleList.sizeDelta.x, QueenListHeight(shown));
            return shown;
        }

        void PickSchoolRole(AntRole role)
        {
            if (_schoolPick == SchoolPick.From)
            {
                _schoolFromRole = role;
                _schoolAmount = 1;
            }
            else if (_schoolPick == SchoolPick.To)
                _schoolToRole = role;
            CloseSchoolRoleList();
            _nextRefresh = 0f;
        }

        /// <summary>A próxima classe oferecida depois de <paramref name="current"/>, em volta de <see cref="AntRoles.All"/>.</summary>
        static AntRole Next(AntRole current, Func<AntRole, bool> offers)
        {
            AntRole[] all = AntRoles.All;
            int start = Array.IndexOf(all, current);
            for (int step = 1; step <= all.Length; step++)
            {
                AntRole role = all[(start + step + all.Length) % all.Length];
                if (offers(role))
                    return role;
            }
            return current;
        }

        void LessAmount()
        {
            _schoolAmount = Mathf.Max(1, _schoolAmount - 1);
            _nextRefresh = 0f;
        }

        void MoreAmount()
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            _schoolAmount = Mathf.Min(_schoolAmount + 1, Mathf.Max(1, colony.SchoolFreeOf(_schoolFromRole)));
            _nextRefresh = 0f;
        }

        void AddOrder()
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            colony.AddSchoolOrder(_schoolFromRole, _schoolToRole, _schoolAmount);
            _schoolAmount = 1;
            _nextRefresh = 0f;
        }

        // ---------------------------------------------------------------- fila

        void StepOrder(int row, int step)
        {
            AntColony colony = _game.Colony;
            if (colony == null || row >= colony.SchoolOrders.Count)
                return;
            SchoolOrder order = colony.SchoolOrders[row];
            if (step > 0)
                colony.AddSchoolOrder(order.From, order.To, 1);
            else
                colony.SetSchoolOrderCount(row, order.Count - 1);
            _nextRefresh = 0f;
        }

        void CancelOrder(int row)
        {
            AntColony colony = _game.Colony;
            if (colony == null || row >= colony.SchoolOrders.Count)
                return;
            colony.CancelSchoolOrder(row);
            _nextRefresh = 0f;
        }

        // ---------------------------------------------------------------- atualização

        void RefreshSchool(AntColony colony)
        {
            bool unlocked = colony.RoomUnlocked(PaintRoom.School);
            // Escolha de agora fora do que é oferecido (a classe acabou, o destino virou a origem): passa para a próxima.
            if (!OffersFrom(_schoolFromRole))
                _schoolFromRole = Next(_schoolFromRole, OffersFrom);
            if (!OffersTo(colony, _schoolToRole))
                _schoolToRole = Next(_schoolToRole, role => OffersTo(colony, role));
            bool validPair = OffersFrom(_schoolFromRole) && OffersTo(colony, _schoolToRole);
            int free = validPair ? colony.SchoolFreeOf(_schoolFromRole) : 0;
            _schoolAmount = Mathf.Clamp(_schoolAmount, 1, Mathf.Max(1, free));

            ShowRole(_schoolFromLabel, _schoolFromIcon, _schoolFromRole);
            ShowRole(_schoolToLabel, _schoolToIcon, _schoolToRole);
            _schoolToLabel.color = validPair ? Ink : InkOff;
            _schoolCount.text = free > 0 ? _schoolAmount + "/" + free : "0";
            _schoolFrom.interactable = _schoolTo.interactable = unlocked;
            _schoolCountMinus.interactable = _schoolCountPlus.interactable = unlocked && free > 0;
            _schoolAdd.interactable = unlocked && free > 0;

            var orders = colony.SchoolOrders;
            if (!unlocked)
                _schoolState.text = Loc.T("colony.school.locked");
            else
            {
                string state = Loc.T("colony.school.state", colony.SchoolStudents, colony.SchoolSlots, colony.SchoolBlocks, colony.SchoolTenders);
                if (colony.SchoolNeedsDesk)
                    state += "   " + Loc.T("colony.school.nodesk", Desk.StoneCost, Desk.LitterCost);
                else if (colony.SchoolSlots == 0)
                    state += "   " + Loc.T("colony.school.noroom");
                else if (orders.Count == 0)
                    state += "   " + Loc.T("colony.school.empty");
                else if (orders.Count > SchoolOrderRows)
                    state += "   " + Loc.T("colony.school.more", orders.Count - SchoolOrderRows);
                _schoolState.text = state;
            }

            for (int i = 0; i < SchoolOrderRows; i++)
            {
                bool shown = i < orders.Count;
                _schoolRows[i].SetActive(shown);
                if (!shown)
                    continue;
                SchoolOrder order = orders[i];
                _schoolRowLabels[i].text = AntFarmHud.RoleLabel(order.From) + " > " + AntFarmHud.RoleLabel(order.To);
                _schoolRowCounts[i].text = order.Count.ToString();
                int enrolled = colony.EnrolledFor(order.From, order.To);
                float progress = enrolled > 0 ? Mathf.Clamp01(colony.SchoolProgressFor(order.From, order.To)) : 0f;
                _schoolRowProgress[i].text = enrolled > 0
                    ? Loc.T(enrolled == 1 ? "colony.school.progress.one" : "colony.school.progress", enrolled, Mathf.FloorToInt(progress * 100f))
                    : Loc.T("colony.school.waiting");
                RectTransform bar = _schoolRowBars[i].rectTransform;
                bar.parent.gameObject.SetActive(enrolled > 0);
                bar.anchorMax = new Vector2(progress, 1f);
                _schoolRowPlus[i].interactable = colony.SchoolFreeOf(order.From) > 0;
            }
        }

        void ShowRole(Text label, Image icon, AntRole role)
        {
            label.text = AntFarmHud.RoleLabel(role);
            Image art = _roleIcon[(int)role];
            if (art == null)
                return;
            icon.sprite = art.sprite;
            icon.color = art.color;
        }
    }
}
