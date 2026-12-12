using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Ações dos avisos (REQ-206, etapa 6): VER leva a câmera até um ambiente pintado e PINTAR escolhe o pincel dele.
    /// </summary>
    public sealed partial class AntFarmGame
    {
        readonly List<RoomPatch> _roomPatches = new List<RoomPatch>();
        readonly Queue<int> _roomFill = new Queue<int>();
        bool[] _roomSeen;

        struct RoomPatch
        {
            public int Cells;
            public Vector2 Center;
        }

        /// <summary>Pincel que pinta o ambiente; -1 se nenhum pinta.</summary>
        public static int BrushIndexOf(PaintRoom room)
        {
            for (int i = 0; i < BrushLabels.Length; i++)
                if (TryGetPaintRoom(i, out PaintRoom r) && r == room)
                    return i;
            return -1;
        }

        /// <summary>
        /// Desliza a câmera até um trecho pintado do ambiente, o maior primeiro: <paramref name="visit"/> = 1 vai ao segundo
        /// maior e assim por diante (em volta). O ponto é a célula do trecho mais perto do centro dele, para a câmera não parar
        /// fora da sala num trecho em L. <c>false</c> se o ambiente não tem nenhuma célula pintada.
        /// </summary>
        public bool FocusRoom(PaintRoom room, int visit, float seconds)
        {
            PixelGrid grid = _grid;
            if (grid == null)
                return false;
            int w = grid.Width, h = grid.Height, n = w * h;
            if (_roomSeen == null || _roomSeen.Length != n)
                _roomSeen = new bool[n];
            else
                System.Array.Clear(_roomSeen, 0, n);
            _roomPatches.Clear();
            var cells = new List<int>(256);
            for (int start = 0; start < n; start++)
            {
                if (_roomSeen[start] || !PaintBudget.IsRoom(grid, room, start % w, start / w))
                    continue;
                // Um trecho = células da sala ligadas pelos 4 vizinhos.
                cells.Clear();
                _roomSeen[start] = true;
                _roomFill.Enqueue(start);
                long sumX = 0, sumY = 0;
                while (_roomFill.Count > 0)
                {
                    int c = _roomFill.Dequeue();
                    int x = c % w, y = c / w;
                    cells.Add(c);
                    sumX += x;
                    sumY += y;
                    Visit(grid, room, x + 1, y, w, h);
                    Visit(grid, room, x - 1, y, w, h);
                    Visit(grid, room, x, y + 1, w, h);
                    Visit(grid, room, x, y - 1, w, h);
                }
                float cx = (float)sumX / cells.Count, cy = (float)sumY / cells.Count;
                int best = cells[0];
                float bestDistance = float.MaxValue;
                foreach (int c in cells)
                {
                    float dx = c % w - cx, dy = c / w - cy, d = dx * dx + dy * dy;
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = c;
                    }
                }
                _roomPatches.Add(new RoomPatch { Cells = cells.Count, Center = new Vector2(best % w, best / w) });
            }
            if (_roomPatches.Count == 0)
                return false;
            _roomPatches.Sort((a, b) => b.Cells.CompareTo(a.Cells));
            int index = ((visit % _roomPatches.Count) + _roomPatches.Count) % _roomPatches.Count;
            FocusCell(_roomPatches[index].Center, seconds);
            return true;
        }

        void Visit(PixelGrid grid, PaintRoom room, int x, int y, int w, int h)
        {
            if (x < 0 || y < 0 || x >= w || y >= h)
                return;
            int c = y * w + x;
            if (_roomSeen[c] || !PaintBudget.IsRoom(grid, room, x, y))
                return;
            _roomSeen[c] = true;
            _roomFill.Enqueue(c);
        }
    }
}
