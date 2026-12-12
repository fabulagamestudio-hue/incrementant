using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using Fabula.Incrementant.Upgrades;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Lista da busca do modo EXPLORAR (REQ-206, etapa 5): digitar abre, embaixo do campo, os nós achados que estão à
    /// mostra (os compráveis primeiro, com o custo; os comprados apagados) e a contagem dos ocultos por requisito, sem os
    /// nomes. Clicar numa linha (ou Enter na destacada; ↑/↓ andam) fecha a lista, desliza a árvore até o nó e o seleciona.
    /// ESC fecha a lista antes da tela (<see cref="CloseSearchList"/>, chamado pelo <see cref="AntFarmHud"/>).
    /// </summary>
    public sealed partial class SkillTreeScreen
    {
        [Header("Lista da busca (EXPLORAR)")]
        [Tooltip("Painel da lista, preso pelo topo embaixo do campo de busca; a altura acompanha as linhas.")]
        [SerializeField] RectTransform _searchList;
        [SerializeField] Text _searchHeader;
        [SerializeField] Text _searchFooter;
        [SerializeField] ScrollRect _searchScroll;
        [Tooltip("Linha-modelo (desligada); o runtime clona uma por achado.")]
        [SerializeField] SkillListRow _searchRowTemplate;
        [SerializeField, Min(1)] int _searchVisibleRows = 7;
        [SerializeField] Color _searchHighlight = new Color(0.42f, 0.64f, 0.2f, 0.22f);
        [SerializeField] Color _searchBuyable = new Color32(0x3e, 0x7a, 0x1e, 0xff);
        [SerializeField] Color _searchOther = new Color(0.55f, 0.48f, 0.39f);
        [SerializeField] Color _searchNameDone = new Color(0.55f, 0.48f, 0.39f);
        [SerializeField] Color _searchName = new Color(0.23f, 0.13f, 0.07f);

        // Grupo de cada achado na ordem da lista: dá para comprar, à mostra mas fechado (nível, condição), já completo.
        const int GroupBuyable = 0, GroupLocked = 1, GroupDone = 2;

        bool _searchListClosed;
        // A lista estava aberta no último quadro: o ESC que chega neste quadro a fecha (o campo pode ter limpado a busca antes).
        bool _searchListShown;
        int _searchCursor;
        int _searchSignature;
        float _searchRowHeight, _searchScrollTop, _searchFooterGap, _searchBottomPad;
        int[] _searchGroup;
        readonly List<int> _found = new List<int>();
        readonly List<SkillListRow> _searchPool = new List<SkillListRow>();
        System.Comparison<int> _byGroupCostName;

        bool SearchListValid() =>
            _searchList != null && _searchHeader != null && _searchFooter != null && _searchScroll != null && _searchRowTemplate != null;

        void AwakeSearchList()
        {
            _searchGroup = new int[_defs.Count];
            _searchRowHeight = ((RectTransform)_searchRowTemplate.transform).sizeDelta.y;
            var scroll = (RectTransform)_searchScroll.transform;
            _searchScrollTop = scroll.anchoredPosition.y;
            var footer = _searchFooter.rectTransform;
            // Medidas da montagem: o rodapé fica logo abaixo da rolagem e o painel termina logo abaixo do rodapé.
            _searchFooterGap = (scroll.anchoredPosition.y - scroll.sizeDelta.y) - footer.anchoredPosition.y;
            _searchBottomPad = _searchList.sizeDelta.y + footer.anchoredPosition.y - footer.sizeDelta.y;
            _byGroupCostName = (a, b) =>
            {
                int group = _searchGroup[a].CompareTo(_searchGroup[b]);
                if (group != 0)
                    return group;
                if (_searchGroup[a] == GroupBuyable)
                {
                    int cost = _nextCost[a].CompareTo(_nextCost[b]);
                    if (cost != 0)
                        return cost;
                }
                return CompareNames(_names[a], _names[b]);
            };
            _searchRowTemplate.gameObject.SetActive(false);
            _searchList.gameObject.SetActive(false);
        }

        /// <summary>Nova busca digitada: a lista reabre no primeiro achado e o MELHORIAS volta para a primeira linha.</summary>
        void SearchChanged()
        {
            _searchListClosed = false;
            _searchCursor = 0;
            _searchSignature = 0;
            _selectFirst = true;
        }

        /// <summary>ESC com a lista aberta: fecha só a lista. Devolve se havia lista para fechar.</summary>
        public bool CloseSearchList()
        {
            if (!isActiveAndEnabled || !_searchListShown)
                return false;
            _searchListClosed = true;
            HideSearchList();
            return true;
        }

        void HideSearchList()
        {
            _searchListShown = false;
            if (_searchList != null && _searchList.gameObject.activeSelf)
                _searchList.gameObject.SetActive(false);
        }

        /// <summary>Enter no campo: no EXPLORAR vai ao achado destacado; no MELHORIAS, à primeira linha da lista.</summary>
        void SubmitSearch()
        {
            if (_mode == Mode.Explore)
            {
                if (_searchListShown && _found.Count > 0)
                    PickSearchRow(_searchCursor);
            }
            else if (_rows.Count > 0)
                Select(_rows[0]);
        }

        void RefreshSearchList(AntColony colony)
        {
            bool show = Searching && !_searchListClosed;
            if (!show)
            {
                HideSearchList();
                return;
            }
            if (!_searchList.gameObject.activeSelf)
                _searchList.gameObject.SetActive(true);
            _searchListShown = true;

            int signature = 17, hidden = 0;
            for (int i = 0; i < _defs.Count; i++)
            {
                if (!_matches[i])
                    continue;
                UpgradeDef def = _defs[i];
                if (!Shown(def))
                {
                    hidden++;
                    continue;
                }
                _searchGroup[i] = Buyable(def) ? GroupBuyable : Progress(def) >= 1f ? GroupDone : GroupLocked;
                signature = unchecked(signature * 31 + i * 7 + _searchGroup[i] * 1009 + _board.Level(def));
            }
            signature = unchecked((signature * 31 + _searchVersion) * 31 + (Loc.Code?.GetHashCode() ?? 0));
            if (signature == 0)
                signature = 1;
            if (signature != _searchSignature)
            {
                _searchSignature = signature;
                RebuildSearchList(hidden);
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && _found.Count > 0)
            {
                int move = (keyboard.downArrowKey.wasPressedThisFrame ? 1 : 0) - (keyboard.upArrowKey.wasPressedThisFrame ? 1 : 0);
                if (move != 0)
                {
                    _searchCursor = Mathf.Clamp(_searchCursor + move, 0, _found.Count - 1);
                    KeepCursorVisible();
                }
                // Enter com o campo sem foco (o do campo chega por SubmitSearch).
                if (!Typing && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                {
                    PickSearchRow(_searchCursor);
                    return;
                }
            }
            for (int k = 0; k < _found.Count; k++)
            {
                SkillListRow row = _searchPool[k];
                row.Background.color = k == _searchCursor ? _searchHighlight : Color.clear;
                if (_searchGroup[_found[k]] == GroupBuyable)
                    row.Cost.color = colony.Nutrients >= _nextCost[_found[k]] ? _searchBuyable : _costShort;
            }
        }

        void RebuildSearchList(int hidden)
        {
            EnsureNames();
            _found.Clear();
            int buyable = 0;
            for (int i = 0; i < _defs.Count; i++)
            {
                if (!_matches[i] || !Shown(_defs[i]))
                    continue;
                if (_searchGroup[i] == GroupBuyable)
                {
                    _nextCost[i] = NextCost(_defs[i]);
                    buyable++;
                }
                _found.Add(i);
            }
            _found.Sort(_byGroupCostName);
            _searchCursor = Mathf.Clamp(_searchCursor, 0, Mathf.Max(0, _found.Count - 1));

            _searchHeader.text = _found.Count == 0 ? Loc.T("tree.search.none") : Loc.T("tree.search.header", _found.Count, buyable);
            _searchFooter.enabled = hidden > 0;
            _searchFooter.text = hidden > 0 ? Loc.T("tree.search.hidden", hidden) : "";

            Transform parent = _searchScroll.content;
            for (int k = 0; k < _found.Count; k++)
            {
                if (k == _searchPool.Count)
                    _searchPool.Add(NewRow(_searchRowTemplate, parent, _searchPool.Count, PickSearchRow));
                SkillListRow row = _searchPool[k];
                int node = _found[k];
                int group = _searchGroup[node];
                SkillNodeWidget widget = _tree.Nodes[node];
                Sprite diamond = group == GroupBuyable ? _diamondAvailable : group == GroupDone ? _diamondComplete : _diamondLocked;
                row.SetNode(diamond, widget.IconSprite, widget.BadgeSprite, group == GroupDone);
                row.Name.text = _names[node];
                row.Name.color = group == GroupDone ? _searchNameDone : _searchName;
                row.Cost.text = group == GroupBuyable ? Loc.T("hud.nutrients.value", _nextCost[node])
                    : Loc.T(group == GroupDone ? "tree.search.bought" : "tree.search.locked");
                row.Cost.color = group == GroupBuyable ? _searchBuyable : _searchOther;
                if (!row.gameObject.activeSelf)
                    row.gameObject.SetActive(true);
                row.transform.SetSiblingIndex(k);
            }
            for (int k = _found.Count; k < _searchPool.Count; k++)
                if (_searchPool[k].gameObject.activeSelf)
                    _searchPool[k].gameObject.SetActive(false);

            // A rolagem mostra até _searchVisibleRows linhas; o rodapé e o painel seguem a altura dela.
            float rows = Mathf.Min(_found.Count, _searchVisibleRows) * _searchRowHeight;
            var scroll = (RectTransform)_searchScroll.transform;
            scroll.sizeDelta = new Vector2(scroll.sizeDelta.x, rows);
            RectTransform footer = _searchFooter.rectTransform;
            float footerY = _searchScrollTop - rows - (hidden > 0 ? _searchFooterGap : 0f);
            footer.anchoredPosition = new Vector2(footer.anchoredPosition.x, footerY);
            float bottom = hidden > 0 ? footerY - footer.sizeDelta.y : _searchScrollTop - rows;
            _searchList.sizeDelta = new Vector2(_searchList.sizeDelta.x, -bottom + _searchBottomPad);
            _searchScroll.verticalNormalizedPosition = 1f;
            KeepCursorVisible();
        }

        /// <summary>Rola a lista o mínimo para a linha destacada aparecer.</summary>
        void KeepCursorVisible()
        {
            float content = _found.Count * _searchRowHeight;
            float view = Mathf.Min(_found.Count, _searchVisibleRows) * _searchRowHeight;
            if (content <= view + 0.5f)
                return;
            float range = content - view;
            float offset = (1f - _searchScroll.verticalNormalizedPosition) * range;
            float top = _searchCursor * _searchRowHeight;
            if (top < offset)
                offset = top;
            else if (top + _searchRowHeight > offset + view)
                offset = top + _searchRowHeight - view;
            _searchScroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(offset / range);
        }

        /// <summary>Vai ao achado: fecha a lista, seleciona o nó e desliza a árvore até ele.</summary>
        void PickSearchRow(int row)
        {
            if (row < 0 || row >= _found.Count)
                return;
            int node = _found[row];
            _searchCursor = row;
            _searchListClosed = true;
            HideSearchList();
            Select(node);
            _tree.Viewport.Focus(_positions[node], false);
            EventSystem events = EventSystem.current;
            if (events != null && _search != null && events.currentSelectedGameObject == _search.gameObject)
                events.SetSelectedGameObject(null);
        }
    }
}
