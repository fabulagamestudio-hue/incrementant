using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Visão do posto de vigia na ficha da sala (pedido do desenvolvedor em 2026-12-16): com um posto escolhido, uma faixa
    /// sobre a superfície mostra até onde ele enxerga (o bicho-pau ou um cupim dentro dela libera as guerreiras). Os dados vêm
    /// de <see cref="AntFarmGame"/>, que os refaz com a ficha.
    /// </summary>
    public sealed partial class AntFarmView
    {
        bool _sightOn;
        int _sightMinX, _sightMaxX;
        Color32 _sightColor;
        PixelGrid _sightGrid;

        [Header("Visão do posto de vigia (ficha da sala)")]
        [Tooltip("Altura, em células acima da superfície, da faixa que mostra até onde o posto enxerga.")]
        [SerializeField, Min(1)] int _guardSightHeight = 4;
        [Tooltip("Altura das linhas que fecham a faixa nas pontas.")]
        [SerializeField, Min(1)] int _guardSightEdgeHeight = 12;
        [Tooltip("Mistura da faixa (a cor é a do posto).")]
        [SerializeField, Range(0f, 1f)] float _guardSightStrength = 0.25f;
        [Tooltip("Mistura das linhas das pontas.")]
        [SerializeField, Range(0f, 1f)] float _guardSightEdgeStrength = 0.7f;

        /// <summary>Mostra a faixa que o posto (<paramref name="post"/>) vigia, de <paramref name="minX"/> a <paramref name="maxX"/>.</summary>
        public void SetGuardSight(PixelGrid grid, byte post, int minX, int maxX)
        {
            _sightOn = grid != null;
            _sightGrid = grid;
            _sightMinX = minX;
            _sightMaxX = maxX;
            _sightColor = PostColor(post);
        }

        /// <summary>Apaga a faixa do posto.</summary>
        public void ClearGuardSight()
        {
            _sightOn = false;
            _sightGrid = null;
        }

        void DrawGuardSight()
        {
            PixelGrid grid = _sightGrid;
            if (!_sightOn || grid == null)
                return;
            int x0 = Mathf.Max(0, _sightMinX), x1 = Mathf.Min(grid.Width - 1, _sightMaxX);
            for (int x = x0; x <= x1; x++)
            {
                int surface = grid.GetSurfaceY(x);
                bool edge = x == _sightMinX || x == _sightMaxX;
                int height = edge ? _guardSightEdgeHeight : _guardSightHeight;
                float strength = edge ? _guardSightEdgeStrength : _guardSightStrength;
                for (int dy = 1; dy <= height; dy++)
                    BlendOver(x, surface + dy, _sightColor, strength);
            }
        }
    }
}
