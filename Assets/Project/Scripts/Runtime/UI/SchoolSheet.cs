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
    /// Pedidos da Escola dentro da ficha da sala (<see cref="RoomSheet"/>, REQ-228; antes era a aba ESCOLA do painel da
    /// colônia, REQ-112). O jogador escolhe a classe de origem e a de destino numa lista suspensa e quantas, e o pedido entra
    /// na fila de <see cref="AntColony.SchoolOrders"/>; o jogo escolhe as formigas. Cada pedido da fila tem "-", "+", o que
    /// falta, as alunas chamadas com o progresso médio (texto e barra) e o X que cancela. A ficha liga este bloco só na escola.
    /// A hierarquia é montada por <c>Incrementant/Setup/Montar HUD da partida</c> (<c>AntFarmHudSetup.SchoolSheet</c>).
    /// Guia: SchoolGuide.md e HudGuide.md ("Ficha da sala").
    /// </summary>
    public sealed class SchoolSheet : MonoBehaviour
    {
        /// <summary>Linhas da fila à mostra; pedidos além delas aparecem só na contagem da linha de estado.</summary>
        public const int OrderRows = 4;

        /// <summary>Altura de cada opção da lista suspensa (botão e folga) e a margem em volta; o setup usa as mesmas medidas.</summary>
        public const float OptionStep = 42f, OptionHeight = 38f, ListPadding = 6f;

        const float RefreshSeconds = 0.25f;

        static readonly Color Ink = new Color(0.23f, 0.13f, 0.07f);
        static readonly Color InkOff = new Color(0.36f, 0.33f, 0.30f);

        [SerializeField] AntFarmGame _game;
        [SerializeField] Sprite _buttonIdle;
        [SerializeField] Sprite _buttonActive;
        [SerializeField] Text _state;
        [SerializeField] Button _from;
        [SerializeField] Text _fromLabel;
        [SerializeField] Image _fromIcon;
        [SerializeField] Button _to;
        [SerializeField] Text _toLabel;
        [SerializeField] Image _toIcon;
        [SerializeField] Button _countMinus;
        [SerializeField] Button _countPlus;
        [SerializeField] Text _count;
        [SerializeField] Button _add;
        [Tooltip("Cabeçalho PEDIDO/FALTAM da fila, escondido sem pedido.")]
        [SerializeField] GameObject _header;
        [Tooltip("Uma por linha da fila (OrderRows); a linha some quando não há pedido nela.")]
        [SerializeField] GameObject[] _rows;
        [SerializeField] Text[] _rowLabels;
        [SerializeField] Button[] _rowMinus;
        [SerializeField] Text[] _rowCounts;
        [SerializeField] Button[] _rowPlus;
        [SerializeField] Text[] _rowProgress;
        [Tooltip("Preenchimento da barra da aula de cada linha: esticado pela âncora até o progresso médio; a barra some enquanto ninguém estuda.")]
        [SerializeField] Image[] _rowBars;
        [SerializeField] Button[] _rowCancel;
        [Header("Lista suspensa das classes: filha da ficha (por cima de tudo), aberta sob a origem ou o destino")]
        [SerializeField] RectTransform _roleList;
        [Tooltip("Fundo transparente atrás da lista, do tamanho da ficha: clicar fora dela a fecha.")]
        [SerializeField] Button _roleBlocker;
        [Tooltip("Uma opção por AntRoles.All, com a arte da classe no filho Icone.")]
        [SerializeField] Button[] _roleOptions;
        [SerializeField] Image[] _roleImages;
        [SerializeField] Text[] _roleLabels;

        enum Pick { None, From, To }

        readonly ColonyCensus _census = new ColonyCensus();
        AntRole _fromRole = AntRole.Worker;
        AntRole _toRole = AntRole.Worker;
        int _amount = 1;
        Pick _pick;
        float _nextRefresh;
        bool _valid;
        // Ícone de cada classe, por valor de AntRole: a arte já posta na opção dela na lista (null sem opção).
        Image[] _roleIcon;
        readonly Vector3[] _corners = new Vector3[4];

        static bool Has<T>(T[] array, int length) where T : class
        {
            if (array == null || array.Length != length)
                return false;
            foreach (T item in array)
                if (item == null)
                    return false;
            return true;
        }

        void Awake()
        {
            int roles = AntRoles.All.Length;
            _valid = _game != null && _buttonIdle != null && _buttonActive != null && _state != null &&
                     _from != null && _fromLabel != null && _fromIcon != null && _to != null && _toLabel != null && _toIcon != null &&
                     _countMinus != null && _countPlus != null && _count != null && _add != null && _header != null &&
                     Has(_rows, OrderRows) && Has(_rowLabels, OrderRows) && Has(_rowMinus, OrderRows) && Has(_rowCounts, OrderRows) &&
                     Has(_rowPlus, OrderRows) && Has(_rowProgress, OrderRows) && Has(_rowBars, OrderRows) && Has(_rowCancel, OrderRows) &&
                     _roleList != null && _roleBlocker != null && Has(_roleOptions, roles) && Has(_roleImages, roles) && Has(_roleLabels, roles);
            if (!_valid)
            {
                Debug.LogError($"{name}: SchoolSheet com referências faltando; rode Incrementant/Setup/Montar HUD da partida.", this);
                enabled = false;
                return;
            }

            _from.onClick.AddListener(() => ToggleList(Pick.From));
            _to.onClick.AddListener(() => ToggleList(Pick.To));
            _roleBlocker.onClick.AddListener(CloseList);
            _countMinus.onClick.AddListener(LessAmount);
            _countPlus.onClick.AddListener(MoreAmount);
            _add.onClick.AddListener(AddOrder);
            for (int i = 0; i < OrderRows; i++)
            {
                int row = i;
                _rowMinus[i].onClick.AddListener(() => StepOrder(row, -1));
                _rowPlus[i].onClick.AddListener(() => StepOrder(row, +1));
                _rowCancel[i].onClick.AddListener(() => CancelOrder(row));
            }
            _roleIcon = new Image[Enum.GetValues(typeof(AntRole)).Length];
            for (int i = 0; i < roles; i++)
            {
                AntRole role = AntRoles.All[i];
                _roleOptions[i].onClick.AddListener(() => PickRole(role));
                Transform icon = _roleOptions[i].transform.Find("Icone");
                if (icon != null)
                    _roleIcon[(int)role] = icon.GetComponent<Image>();
            }
        }

        void OnEnable() => _nextRefresh = 0f;

        // A ficha fechou ou foi para outra sala: a lista (filha da ficha, fora deste bloco) fecha junto.
        void OnDisable()
        {
            if (_valid)
                CloseList();
        }

        /// <summary>Dicas dos controles (o <see cref="HudTooltips"/> é do HUD).</summary>
        public void AttachTooltips(HudTooltips tooltips)
        {
            if (!_valid)
                return;
            tooltips.Attach(_from, () => Loc.T("tip.colony.school.from"));
            tooltips.Attach(_to, () => Loc.T("tip.colony.school.to"));
            tooltips.Attach(_countMinus, () => Loc.T("tip.colony.school.count"));
            tooltips.Attach(_countPlus, () => Loc.T("tip.colony.school.count"));
            tooltips.Attach(_add, () => Loc.T("tip.colony.school.add"));
            for (int i = 0; i < OrderRows; i++)
            {
                tooltips.Attach(_rowMinus[i], () => Loc.T("tip.colony.school.minus"));
                tooltips.Attach(_rowCancel[i], () => Loc.T("tip.colony.school.cancel"));
            }
        }

        void Update()
        {
            AntColony colony = _game.Colony;
            if (colony == null || Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + RefreshSeconds;
            colony.TakeCensus(_census);
            Refresh(colony);
        }

        // ---------------------------------------------------------------- novo pedido

        /// <summary>Origem oferecida: classe com formigas adultas agora.</summary>
        bool OffersFrom(AntRole role) => _census.Roles[(int)role] > 0;

        /// <summary>Destino oferecido: classe liberada na árvore e diferente da origem.</summary>
        bool OffersTo(AntColony colony, AntRole role) => role != _fromRole && colony.Tree.IsRoleUnlocked(role);

        /// <summary>
        /// Abre a lista sob o seletor clicado, só com as classes oferecidas. Com a lista aberta, o fundo transparente cobre a
        /// ficha, então qualquer outro clique nela (inclusive no outro seletor) só a fecha.
        /// </summary>
        void ToggleList(Pick pick)
        {
            AntColony colony = _game.Colony;
            bool open = colony != null && !_roleList.gameObject.activeSelf && LayoutList(colony, pick) > 0;
            _pick = open ? pick : Pick.None;
            _roleBlocker.gameObject.SetActive(open);
            _roleList.gameObject.SetActive(open);
            if (open)
            {
                _roleBlocker.transform.SetAsLastSibling();
                _roleList.SetAsLastSibling();
            }
            _nextRefresh = 0f;
        }

        void CloseList()
        {
            _pick = Pick.None;
            _roleList.gameObject.SetActive(false);
            _roleBlocker.gameObject.SetActive(false);
        }

        /// <summary>
        /// Mostra e empilha as opções oferecidas (na origem, com quantas adultas há), põe a lista sob o seletor e devolve
        /// quantas opções são. Roda com a lista fechada, como a da rainha: o idle do <see cref="Juice.ButtonJuice"/> soma
        /// deslocamentos ao anchoredPosition.
        /// </summary>
        int LayoutList(AntColony colony, Pick pick)
        {
            colony.TakeCensus(_census);
            AntRole current = pick == Pick.From ? _fromRole : _toRole;
            int shown = 0;
            for (int i = 0; i < _roleOptions.Length; i++)
            {
                AntRole role = AntRoles.All[i];
                bool offered = pick == Pick.From ? OffersFrom(role) : OffersTo(colony, role);
                _roleOptions[i].gameObject.SetActive(offered);
                if (!offered)
                    continue;
                _roleLabels[i].text = pick == Pick.From
                    ? AntFarmHud.RoleLabel(role) + "  " + _census.Roles[(int)role]
                    : AntFarmHud.RoleLabel(role);
                _roleImages[i].sprite = role == current ? _buttonActive : _buttonIdle;
                var rect = (RectTransform)_roleOptions[i].transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -(ListPadding + shown * OptionStep));
                shown++;
            }
            _roleList.sizeDelta = new Vector2(_roleList.sizeDelta.x, ListHeight(shown));

            // Sob o seletor, no espaço do pai da lista (a ficha): a da origem sai pela esquerda dele e a do destino pela
            // direita, para não passar da borda da tela (a ficha fica encostada à direita e a lista é mais larga que o seletor).
            var selector = (RectTransform)(pick == Pick.From ? _from : _to).transform;
            selector.GetWorldCorners(_corners);
            var parent = (RectTransform)_roleList.parent;
            Vector2 left = parent.InverseTransformPoint(_corners[0]), right = parent.InverseTransformPoint(_corners[3]);
            float x = pick == Pick.From ? left.x - ListPadding : right.x + ListPadding - _roleList.sizeDelta.x;
            _roleList.localPosition = new Vector3(x, left.y - 4f, 0f);
            return shown;
        }

        /// <summary>Altura da lista com <paramref name="options"/> opções.</summary>
        public static float ListHeight(int options) => 2 * ListPadding + Mathf.Max(0, options - 1) * OptionStep + OptionHeight;

        void PickRole(AntRole role)
        {
            if (_pick == Pick.From)
            {
                _fromRole = role;
                _amount = 1;
            }
            else if (_pick == Pick.To)
                _toRole = role;
            CloseList();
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
            _amount = Mathf.Max(1, _amount - 1);
            _nextRefresh = 0f;
        }

        void MoreAmount()
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            _amount = Mathf.Min(_amount + 1, Mathf.Max(1, colony.SchoolFreeOf(_fromRole)));
            _nextRefresh = 0f;
        }

        void AddOrder()
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            colony.AddSchoolOrder(_fromRole, _toRole, _amount);
            _amount = 1;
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

        void Refresh(AntColony colony)
        {
            bool unlocked = colony.RoomUnlocked(PaintRoom.School);
            // Escolha de agora fora do que é oferecido (a classe acabou, o destino virou a origem): passa para a próxima.
            if (!OffersFrom(_fromRole))
                _fromRole = Next(_fromRole, OffersFrom);
            if (!OffersTo(colony, _toRole))
                _toRole = Next(_toRole, role => OffersTo(colony, role));
            bool validPair = OffersFrom(_fromRole) && OffersTo(colony, _toRole);
            int free = validPair ? colony.SchoolFreeOf(_fromRole) : 0;
            _amount = Mathf.Clamp(_amount, 1, Mathf.Max(1, free));

            ShowRole(_fromLabel, _fromIcon, _fromRole);
            ShowRole(_toLabel, _toIcon, _toRole);
            _toLabel.color = validPair ? Ink : InkOff;
            _count.text = free > 0 ? _amount + "/" + free : "0";
            _from.interactable = _to.interactable = unlocked;
            _countMinus.interactable = _countPlus.interactable = unlocked && free > 0;
            _add.interactable = unlocked && free > 0;

            // Vagas, carteiras e falta de carteira já estão no status e nos avisos da ficha: aqui só o que é da fila.
            var orders = colony.SchoolOrders;
            string state = !unlocked ? Loc.T("colony.school.locked")
                : orders.Count == 0 ? Loc.T("colony.school.empty")
                : orders.Count > OrderRows ? Loc.T("colony.school.more", orders.Count - OrderRows)
                : "";
            _state.text = state;
            _state.gameObject.SetActive(state.Length > 0);
            _header.SetActive(orders.Count > 0);

            for (int i = 0; i < OrderRows; i++)
            {
                bool shown = i < orders.Count;
                _rows[i].SetActive(shown);
                if (!shown)
                    continue;
                SchoolOrder order = orders[i];
                _rowLabels[i].text = AntFarmHud.RoleLabel(order.From) + " > " + AntFarmHud.RoleLabel(order.To);
                _rowCounts[i].text = order.Count.ToString();
                int enrolled = colony.EnrolledFor(order.From, order.To);
                float progress = enrolled > 0 ? Mathf.Clamp01(colony.SchoolProgressFor(order.From, order.To)) : 0f;
                _rowProgress[i].text = enrolled > 0
                    ? Loc.T(enrolled == 1 ? "colony.school.progress.one" : "colony.school.progress", enrolled, Mathf.FloorToInt(progress * 100f))
                    : Loc.T("colony.school.waiting");
                RectTransform bar = _rowBars[i].rectTransform;
                bar.parent.gameObject.SetActive(enrolled > 0);
                bar.anchorMax = new Vector2(progress, 1f);
                _rowPlus[i].interactable = colony.SchoolFreeOf(order.From) > 0;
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
