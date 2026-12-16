using System;
using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Ficha da sala (REQ-206 etapa 7): o clique do Dedo numa célula aberta de ambiente pintado escolhe aquele trecho da sala.
    /// O trecho (células da sala ligadas pelos 4 vizinhos) fica destacado no mapa e é recalculado a cada segundo enquanto a
    /// ficha está aberta; se a célula deixa de ser sala, a escolha se desfaz. O HUD mostra a ficha pelos eventos.
    /// Pincel de ambiente na mão (pedido do desenvolvedor em 2026-12-14): sem ficha aberta, todas as salas pintadas daquele
    /// ambiente ganham o mesmo destaque, como se cada uma tivesse sido clicada com o Dedo, refeito a cada segundo.
    /// Escolher o pincel de ambiente com uma sala escolhida fecha a ficha (<see cref="SetBrush"/>).
    /// </summary>
    public sealed partial class AntFarmGame
    {
        const int MaxInspectCells = 8192;
        const float InspectRefreshSeconds = 1f;

        readonly List<Vector2Int> _inspectCells = new List<Vector2Int>();
        readonly HashSet<Vector2Int> _inspectSeen = new HashSet<Vector2Int>();
        readonly Queue<Vector2Int> _inspectQueue = new Queue<Vector2Int>();
        bool _inspecting;
        PaintRoom _inspectRoom;
        Vector2Int _inspectCell;
        float _inspectRefreshAt;

        // Destaque do pincel de ambiente: o ambiente destacado (-1 = nenhum) e quando refazer.
        const int MaxBrushHighlightCells = 65536;
        readonly List<Vector2Int> _brushHighlightCells = new List<Vector2Int>();
        int _brushHighlightRoom = -1;
        float _brushHighlightRefreshAt;

        /// <summary>O Dedo escolheu um trecho de sala (ambiente e célula clicada).</summary>
        public event Action<PaintRoom, Vector2Int> RoomInspected;

        /// <summary>A escolha se desfez: clique fora de sala, sala apagada ou <see cref="ClearInspect"/>.</summary>
        public event Action RoomInspectCleared;

        public bool Inspecting => _inspecting;
        public PaintRoom InspectedRoom => _inspectRoom;
        public Vector2Int InspectedCell => _inspectCell;

        /// <summary>Células do trecho escolhido (vazio sem escolha).</summary>
        public IReadOnlyList<Vector2Int> InspectedCells => _inspectCells;

        /// <summary>
        /// Clique do Dedo: célula aberta de sala pintada escolhe o trecho e devolve <c>true</c>; qualquer outra célula desfaz
        /// a escolha (se houver) e devolve <c>false</c>, para o clique seguir com o que fazia antes.
        /// </summary>
        bool TryInspectAt(int x, int y)
        {
            if (_grid != null && !_grid.IsSolid(x, y) && PaintBudget.TryGetPaintedAt(_grid, x, y, out PaintRoom room))
            {
                _inspecting = true;
                _inspectRoom = room;
                _inspectCell = new Vector2Int(x, y);
                RefreshInspect();
                RoomInspected?.Invoke(room, _inspectCell);
                return true;
            }
            ClearInspect();
            return false;
        }

        /// <summary>Desfaz a escolha da sala e apaga o destaque (o HUD chama ao fechar a ficha).</summary>
        public void ClearInspect()
        {
            if (!_inspecting)
                return;
            _inspecting = false;
            _inspectCells.Clear();
            if (_view != null)
            {
                _view.SetSelection(null);
                _view.ClearGuardSight();
            }
            _brushHighlightRoom = -1; // o destaque do pincel, se houver, volta no próximo frame
            RoomInspectCleared?.Invoke();
        }

        /// <summary>Uma vez por segundo (tempo real): refaz o trecho, que muda quando se pinta ou se apaga.</summary>
        void TickInspect()
        {
            TickBrushHighlight();
            if (!_inspecting || Time.unscaledTime < _inspectRefreshAt)
                return;
            if (_grid == null || !PaintBudget.IsRoom(_grid, _inspectRoom, _inspectCell.x, _inspectCell.y))
            {
                ClearInspect();
                return;
            }
            RefreshInspect();
        }

        void RefreshInspect()
        {
            _inspectRefreshAt = Time.unscaledTime + InspectRefreshSeconds;
            _inspectCells.Clear();
            _inspectSeen.Clear();
            _inspectQueue.Clear();
            PixelGrid grid = _grid;
            _inspectSeen.Add(_inspectCell);
            _inspectQueue.Enqueue(_inspectCell);
            while (_inspectQueue.Count > 0 && _inspectCells.Count < MaxInspectCells)
            {
                Vector2Int c = _inspectQueue.Dequeue();
                _inspectCells.Add(c);
                for (int k = 0; k < 4; k++)
                {
                    var n = new Vector2Int(c.x + (k == 0 ? 1 : k == 1 ? -1 : 0), c.y + (k == 2 ? 1 : k == 3 ? -1 : 0));
                    if (!grid.InBounds(n.x, n.y) || _inspectSeen.Contains(n) || !PaintBudget.IsRoom(grid, _inspectRoom, n.x, n.y))
                        continue;
                    _inspectSeen.Add(n);
                    _inspectQueue.Enqueue(n);
                }
            }
            if (_view != null)
            {
                _view.SetSelection(_inspectCells);
                RefreshGuardSight();
            }
        }

        /// <summary>
        /// Posto de vigia escolhido (pedido do desenvolvedor em 2026-12-16): a faixa que ele vigia, para o jogador ver até onde
        /// o posto enxerga.
        /// </summary>
        void RefreshGuardSight()
        {
            _view.ClearGuardSight();
            byte post = _inspectRoom == PaintRoom.SoldierPost ? GuardPosts.Soldier :
                        _inspectRoom == PaintRoom.SpitterPost ? GuardPosts.Spitter : GuardPosts.None;
            if (post == GuardPosts.None || _colony == null || !_colony.TryGetGuardSight(post, out int minX, out int maxX))
                return;
            _view.SetGuardSight(_grid, post, minX, maxX);
        }
    
        /// <summary>
        /// Com um pincel de ambiente na mão e sem ficha aberta, destaca todas as salas pintadas dele (a troca de pincel
        /// redesenha na hora; depois, uma vez por segundo, para acompanhar o que se pinta ou apaga). Trocar para um pincel
        /// que não é de ambiente apaga o destaque.
        /// </summary>
        void TickBrushHighlight()
        {
            if (_inspecting)
                return;
            int room = _grid != null && !_showcase && TryGetPaintRoom((int)_brushMode, out PaintRoom r) ? (int)r : -1;
            if (room == _brushHighlightRoom && (room < 0 || Time.unscaledTime < _brushHighlightRefreshAt))
                return;
            bool changed = room != _brushHighlightRoom;
            _brushHighlightRoom = room;
            _brushHighlightRefreshAt = Time.unscaledTime + InspectRefreshSeconds;
            if (room < 0)
            {
                if (changed && _view != null)
                    _view.SetSelection(null);
                return;
            }
            _brushHighlightCells.Clear();
            PixelGrid grid = _grid;
            int w = grid.Width, h = grid.Height;
            for (int y = 0; y < h && _brushHighlightCells.Count < MaxBrushHighlightCells; y++)
            for (int x = 0; x < w; x++)
                if (PaintBudget.IsRoom(grid, (PaintRoom)room, x, y))
                    _brushHighlightCells.Add(new Vector2Int(x, y));
            if (_view != null)
                _view.SetSelection(_brushHighlightCells);
        }
}
}
