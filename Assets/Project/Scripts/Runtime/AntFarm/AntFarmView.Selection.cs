using System.Collections.Generic;
using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Sala escolhida na ficha da sala (REQ-206 etapa 7): a borda do trecho pulsa devagar numa cor clara e o miolo ganha um
    /// tom leve, por cima de tudo menos do pincel. As células vêm de <see cref="AntFarmGame"/>, que as recalcula enquanto a
    /// ficha está aberta.
    /// </summary>
    public sealed partial class AntFarmView
    {
        readonly List<Vector2Int> _selectionEdge = new List<Vector2Int>();
        readonly List<Vector2Int> _selectionInside = new List<Vector2Int>();
        readonly HashSet<Vector2Int> _selectionSet = new HashSet<Vector2Int>();

        [Header("Sala escolhida (ficha da sala)")]
        [Tooltip("Cor da borda e do miolo da sala escolhida na ficha da sala.")]
        [SerializeField] Color32 _selectionColor = new Color32(255, 243, 176, 255);
        [Tooltip("Mistura da borda: mínima e máxima do pulso (0 = invisível, 1 = cor chapada).")]
        [SerializeField, Range(0f, 1f)] float _selectionEdgeMin = 0.45f, _selectionEdgeMax = 0.85f;
        [Tooltip("Mistura do miolo da sala escolhida.")]
        [SerializeField, Range(0f, 1f)] float _selectionInsideStrength = 0.12f;
        [Tooltip("Duração de um pulso da borda, em segundos (tempo real).")]
        [SerializeField, Range(0.2f, 4f)] float _selectionPulseSeconds = 1.2f;

        /// <summary>Troca a sala escolhida; vazio ou nulo apaga o destaque.</summary>
        public void SetSelection(IReadOnlyList<Vector2Int> cells)
        {
            _selectionEdge.Clear();
            _selectionInside.Clear();
            _selectionSet.Clear();
            if (cells == null)
                return;
            for (int i = 0; i < cells.Count; i++)
                _selectionSet.Add(cells[i]);
            for (int i = 0; i < cells.Count; i++)
            {
                Vector2Int c = cells[i];
                bool edge = !_selectionSet.Contains(new Vector2Int(c.x + 1, c.y)) || !_selectionSet.Contains(new Vector2Int(c.x - 1, c.y)) ||
                            !_selectionSet.Contains(new Vector2Int(c.x, c.y + 1)) || !_selectionSet.Contains(new Vector2Int(c.x, c.y - 1));
                (edge ? _selectionEdge : _selectionInside).Add(c);
            }
        }

        void DrawSelection()
        {
            if (_selectionEdge.Count == 0)
                return;
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI / Mathf.Max(0.2f, _selectionPulseSeconds));
            float edge = Juice.Vfx.Strong ? Mathf.Lerp(_selectionEdgeMin, _selectionEdgeMax, wave) : _selectionEdgeMax;
            for (int i = 0; i < _selectionInside.Count; i++)
                Blend(_selectionInside[i].x, _selectionInside[i].y, _selectionColor, _selectionInsideStrength);
            for (int i = 0; i < _selectionEdge.Count; i++)
                Blend(_selectionEdge[i].x, _selectionEdge[i].y, _selectionColor, edge);
        }
    }
}
