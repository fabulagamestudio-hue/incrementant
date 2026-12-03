using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Setas na borda da janela da árvore apontando para os nós que dá para comprar e estão fora da tela (pedido do
    /// desenvolvedor em 2026-12-03, junto da árvore que passa da tela). Os nós de fora são juntados por direção (fatias de
    /// <see cref="Sectors"/>); cada fatia com nó ganha uma seta com a quantidade, e o clique desliza a vista até o nó mais
    /// perto dela. As setas são montadas pelo setup do HUD (<c>AntFarmHudSetup</c>) como filhos da janela; quem informa os
    /// alvos a cada quadro é o <see cref="SkillTreeScreen"/>.
    /// </summary>
    public sealed class TreeEdgeMarkers : MonoBehaviour
    {
        /// <summary>Uma seta: botão na borda, imagem que gira para apontar e o número de nós daquela direção.</summary>
        [System.Serializable]
        public struct Marker
        {
            public Button Button;
            public RectTransform Arrow;
            public Text Count;
        }

        [SerializeField] TreeViewport _viewport;
        [SerializeField] Marker[] _markers = System.Array.Empty<Marker>();
        [Tooltip("Distância das setas à borda da janela, em pixels de UI.")]
        [SerializeField, Min(0f)] float _inset = 56f;
        [Tooltip("Graus que a imagem da seta precisa girar para apontar para a direita (a seta do kit aponta para cima: -90).")]
        [SerializeField] float _arrowOffset = -90f;
        [Tooltip("Peças da tela por cima da janela (detalhe, CENTRALIZAR): a seta que cairia embaixo delas vai para o lado.")]
        [SerializeField] RectTransform[] _avoid = System.Array.Empty<RectTransform>();

        const int Sectors = 12;
        readonly int[] _count = new int[Sectors];
        readonly Vector2[] _nearest = new Vector2[Sectors];
        readonly float[] _nearestDistance = new float[Sectors];
        UnityAction[] _handlers;
        int[] _markerSector;

        static readonly string[] Numbers = new string[100];

        // Sem alocar a cada quadro: o número da seta vem de uma tabela.
        static string CountText(int n)
        {
            if (n >= Numbers.Length)
                return n.ToString();
            return Numbers[n] ??= n.ToString();
        }

        void Awake()
        {
            if (_viewport == null)
            {
                Debug.LogError($"{name}: TreeEdgeMarkers sem janela (rode Incrementant/Setup/Montar HUD da partida).", this);
                enabled = false;
                return;
            }
            _markerSector = new int[_markers.Length];
            _handlers = new UnityAction[_markers.Length];
            for (int i = 0; i < _markers.Length; i++)
            {
                int index = i;
                _handlers[i] = () => _viewport.GlideTo(_nearest[_markerSector[index]]);
            }
        }

        void OnEnable()
        {
            if (_handlers == null)
                return;
            for (int i = 0; i < _markers.Length; i++)
                if (_markers[i].Button != null)
                    _markers[i].Button.onClick.AddListener(_handlers[i]);
        }

        void OnDisable()
        {
            if (_handlers == null)
                return;
            for (int i = 0; i < _markers.Length; i++)
                if (_markers[i].Button != null)
                    _markers[i].Button.onClick.RemoveListener(_handlers[i]);
        }

        static readonly Vector3[] Corners = new Vector3[4];

        /// <summary>
        /// Tira a seta de baixo das peças em <see cref="_avoid"/>: ela anda pela borda até sair da peça, pelo lado mais perto
        /// (para a esquerda/direita ou para cima/baixo), entre os lados que ficam dentro da janela (<paramref name="half"/>):
        /// o detalhe encosta na borda direita, e sair pela direita dele jogava a seta para fora da tela.
        /// </summary>
        Vector2 Avoid(Vector2 position, Vector2 half)
        {
            var viewport = (RectTransform)_viewport.transform;
            foreach (RectTransform piece in _avoid)
            {
                if (piece == null || !piece.gameObject.activeInHierarchy)
                    continue;
                piece.GetWorldCorners(Corners);
                Vector2 min = viewport.InverseTransformPoint(Corners[0]), max = viewport.InverseTransformPoint(Corners[2]);
                Vector2 center = viewport.rect.center;
                min -= center + new Vector2(_inset, _inset);
                max -= center - new Vector2(_inset, _inset);
                if (position.x <= min.x || position.x >= max.x || position.y <= min.y || position.y >= max.y)
                    continue;
                float left = min.x >= -half.x ? position.x - min.x : float.MaxValue;
                float right = max.x <= half.x ? max.x - position.x : float.MaxValue;
                float down = min.y >= -half.y ? position.y - min.y : float.MaxValue;
                float up = max.y <= half.y ? max.y - position.y : float.MaxValue;
                float best = Mathf.Min(Mathf.Min(left, right), Mathf.Min(down, up));
                if (best == float.MaxValue)
                    continue;
                if (best == left) position.x = min.x;
                else if (best == right) position.x = max.x;
                else if (best == down) position.y = min.y;
                else position.y = max.y;
            }
            return position;
        }

        /// <summary>Atualiza as setas com os pontos (coordenadas da árvore) dos nós que dá para comprar.</summary>
        public void Refresh(List<Vector2> targets)
        {
            if (!enabled)
                return;
            for (int s = 0; s < Sectors; s++)
            {
                _count[s] = 0;
                _nearestDistance[s] = float.MaxValue;
            }
            Rect visible = _viewport.VisibleRect;
            // Um nó com a borda da janela encostando nele ainda conta como visto: a margem é a da seta, já no zoom atual.
            float margin = _inset / Mathf.Max(0.01f, _viewport.Zoom);
            Rect inner = new Rect(visible.xMin + margin, visible.yMin + margin, visible.width - 2f * margin, visible.height - 2f * margin);
            Vector2 center = visible.center;
            foreach (Vector2 p in targets)
            {
                if (inner.Contains(p))
                    continue;
                Vector2 d = p - center;
                float angle = Mathf.Atan2(d.y, d.x);
                int s = Mathf.FloorToInt((angle / (2f * Mathf.PI) + 1f) * Sectors + 0.5f) % Sectors;
                _count[s]++;
                float distance = d.sqrMagnitude;
                if (distance < _nearestDistance[s])
                {
                    _nearestDistance[s] = distance;
                    _nearest[s] = p;
                }
            }

            Vector2 half = ((RectTransform)_viewport.transform).rect.size * 0.5f - new Vector2(_inset, _inset);
            int used = 0;
            for (int s = 0; s < Sectors && used < _markers.Length; s++)
            {
                if (_count[s] == 0)
                    continue;
                // A seta fica onde a linha do meio até o nó mais perto cruza a borda (menos a margem).
                Vector2 dir = (_nearest[s] - center).normalized;
                float scale = Mathf.Min(Mathf.Abs(dir.x) > 1e-4f ? half.x / Mathf.Abs(dir.x) : float.MaxValue,
                                        Mathf.Abs(dir.y) > 1e-4f ? half.y / Mathf.Abs(dir.y) : float.MaxValue);
                Marker marker = _markers[used];
                _markerSector[used] = s;
                if (!marker.Button.gameObject.activeSelf)
                    marker.Button.gameObject.SetActive(true);
                ((RectTransform)marker.Button.transform).anchoredPosition = Avoid(dir * scale, half);
                marker.Arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + _arrowOffset);
                if (marker.Count != null)
                    marker.Count.text = _count[s] > 1 ? CountText(_count[s]) : "";
                used++;
            }
            for (int i = used; i < _markers.Length; i++)
                if (_markers[i].Button.gameObject.activeSelf)
                    _markers[i].Button.gameObject.SetActive(false);
        }
    }
}
