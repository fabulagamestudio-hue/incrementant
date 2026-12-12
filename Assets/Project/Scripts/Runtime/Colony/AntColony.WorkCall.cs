using System.Collections.Generic;
using Fabula.Incrementant.World;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// O trabalho chama a formiga ociosa (REQ-161, pedido do desenvolvedor em 2026-12-08). A busca longa por trabalho livre
    /// (<see cref="TrySeekFreeWork"/>) e a da cortadeira pela folha do chão (<see cref="TryGatherFallen"/>) partiam de cada
    /// formiga: com milhares de ociosas sem trabalho, eram ondas de dezenas de buscas de 40 mil células no mesmo passo
    /// (PerformanceGuide 0.13). Agora a formiga só se oferece (<see cref="WaitForWorkCall"/>), e no começo de cada passo
    /// <see cref="CallIdleAnts"/> lista os alvos marcados livres e, de cada um, busca a ociosa apta mais perto. O custo
    /// segue o número de alvos livres, não o de ociosas: sem alvo livre, ninguém espera e nada é buscado.
    /// Escolhas do desenvolvedor: começa por cavar e coletar; chama a ociosa mais perto pelo caminho que o papel e a seção
    /// deixam pegar o alvo; uma formiga por alvo (a reserva tira o alvo da lista); não chama formiga ocupada.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Tipo da espera em <see cref="Ant.WorkCall"/>: qualquer alvo do campo de escavação, ou só folha do chão.</summary>
        const byte CallFree = 1, CallLeaf = 2;

        /// <summary>
        /// Quanto a formiga espera ser chamada antes de seguir a lista (mutirão, corte, segunda função). Cobre o alvo livre
        /// que ela não alcança ou não pode pegar: ele entra no prazo de <see cref="CallRetryDelay"/> e a formiga segue.
        /// </summary>
        const float WorkCallPatience = 0.5f;

        /// <summary>Alvo livre cuja busca não achou ociosa apta: fica fora da lista por 1 a 2 vezes este tempo.</summary>
        const float CallRetryDelay = 1f;

        /// <summary>Células visitadas por passo a partir das quais nenhum alvo novo começa a busca (cada uma vai até <see cref="FreeWorkSearchLimit"/>).</summary>
        const int CallCellBudget = FreeWorkSearchLimit;

        // Quem se ofereceu neste passo (atendidas no próximo) e quem está sendo atendida agora.
        readonly List<Ant> _callers = new List<Ant>();
        readonly List<Ant> _calling = new List<Ant>();
        // Alvos marcados livres deste passo (índice da célula) e quantos deles são folha do chão.
        readonly List<int> _freeTargets = new List<int>();
        int _freeLeafTargets;
        // Alvo cuja última busca não achou ociosa: fora da lista até o tempo guardado.
        readonly Dictionary<int, float> _callRetryAt = new Dictionary<int, float>();
        int _callRotation;
        // Ociosas que esperam, por célula: cabeça da lista (índice em _calling) e o próximo de cada uma.
        int[] _callCellStamp, _callCellHead, _callNext = new int[64];
        int _callStamp;

        /// <summary>
        /// A formiga se oferece para ser chamada a um alvo do tipo <paramref name="kind"/> e vaga enquanto espera.
        /// <c>false</c> = nenhum alvo livre desse tipo ou a paciência acabou: ela segue a lista de tarefas.
        /// </summary>
        bool WaitForWorkCall(Ant ant, byte kind)
        {
            if ((kind == CallLeaf ? _freeLeafTargets : _freeTargets.Count) == 0)
                return false;
            if (ant.WorkCall != kind || ant.WorkCallTick != _seekTick - 1)
                ant.WorkCallSince = SimulationTime;
            else if (SimulationTime - ant.WorkCallSince > WorkCallPatience)
            {
                ant.WorkCall = 0;
                ant.FreeWorkRetryAt = SimulationTime + 1f + (float)_rng.NextDouble();
                return false;
            }
            ant.WorkCall = kind;
            ant.WorkCallTick = _seekTick;
            _callers.Add(ant);
            IdleStroll(ant);
            return true;
        }

        /// <summary>Começo do passo das formigas, depois de recontar as reservas: os alvos livres chamam quem se ofereceu no passo anterior.</summary>
        void CallIdleAnts()
        {
            _calling.Clear();
            _calling.AddRange(_callers);
            _callers.Clear();
            ScanFreeTargets();
            if (_calling.Count == 0 || _freeTargets.Count == 0)
                return;
            if (IndexCallers() == 0)
                return;
            int n = _freeTargets.Count;
            int first = (_callRotation++ & int.MaxValue) % n;
            int used = 0;
            for (int k = 0; k < n && used < CallCellBudget; k++)
            {
                int target = _freeTargets[(first + k) % n];
                // Uma chamada anterior deste passo pode ter reservado o alvo (a formiga escolhe entre os vizinhos da chegada).
                if (_seekOwner.ContainsKey(target) || _claimed.Contains(target))
                    continue;
                used += CallNearestIdle(target, out bool called);
                if (!called)
                    _callRetryAt[target] = SimulationTime + CallRetryDelay * (1f + (float)_rng.NextDouble());
            }
        }

        /// <summary>
        /// Lista os alvos marcados livres: sem reserva nem trava, fora do prazo de <see cref="_callRetryAt"/> e com uma
        /// célula caminhável ao lado de onde valem como alvo (<see cref="IsWorkTarget"/>, sem o mutirão).
        /// </summary>
        void ScanFreeTargets()
        {
            _freeTargets.Clear();
            _freeLeafTargets = 0;
            if (_grid.MarkedCount == 0)
            {
                _callRetryAt.Clear();
                return;
            }
            // Entradas de alvos que deixaram de existir não são mais consultadas; o teto evita que se acumulem.
            if (_callRetryAt.Count > 4096)
                _callRetryAt.Clear();
            int w = _grid.Width, h = _grid.Height;
            bool[] marked = _grid.MarkedRaw;
            bool savedAssist = _seekAssist, savedLeaf = _leafOnly;
            _seekAssist = false;
            _leafOnly = false;
            for (int cy = 0; cy < _grid.ChunkRows; cy++)
            for (int cx = 0; cx < _grid.ChunkColumns; cx++)
            {
                if (_grid.GetChunkMarkedCount(cx, cy) == 0)
                    continue;
                int x0 = cx << PixelGrid.ChunkShift, y0 = cy << PixelGrid.ChunkShift;
                int x1 = System.Math.Min(x0 + PixelGrid.ChunkSize, w), y1 = System.Math.Min(y0 + PixelGrid.ChunkSize, h);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    int i = y * w + x;
                    if (!marked[i] || _claimed.Contains(i) || _seekOwner.ContainsKey(i))
                        continue;
                    if (_callRetryAt.TryGetValue(i, out float until))
                    {
                        if (SimulationTime < until)
                            continue;
                        _callRetryAt.Remove(i);
                    }
                    if (!HasStandCell(x, y))
                        continue;
                    _freeTargets.Add(i);
                    if (IsLeafPickAt(x, y))
                        _freeLeafTargets++;
                }
            }
            _seekAssist = savedAssist;
            _leafOnly = savedLeaf;
        }

        /// <summary>Alguma célula caminhável ao lado de (<paramref name="x"/>, <paramref name="y"/>) de onde ele vale como alvo.</summary>
        bool HasStandCell(int x, int y)
        {
            for (int k = 0; k < 8; k++)
            {
                int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                if (_walkability.IsWalkable(nx, ny) && IsWorkTarget(x, y, nx, ny))
                    return true;
            }
            return false;
        }

        /// <summary>Monta o índice por célula das ociosas que se ofereceram no passo anterior e ainda podem ser chamadas. Devolve quantas.</summary>
        int IndexCallers()
        {
            int size = _grid.Width * _grid.Height;
            if (_callCellStamp == null)
            {
                _callCellStamp = new int[size];
                _callCellHead = new int[size];
            }
            if (_callNext.Length < _calling.Count)
                _callNext = new int[System.Math.Max(_calling.Count, _callNext.Length * 2)];
            _callStamp++;
            int count = 0;
            for (int k = _calling.Count - 1; k >= 0; k--)
            {
                Ant ant = _calling[k];
                if (!Callable(ant))
                    continue;
                int cell = _grid.ToIndex(ant.X, ant.Y);
                if (_callCellStamp[cell] != _callStamp)
                {
                    _callCellStamp[cell] = _callStamp;
                    _callCellHead[cell] = -1;
                }
                _callNext[k] = _callCellHead[cell];
                _callCellHead[cell] = k;
                count++;
            }
            return count;
        }

        /// <summary>Ociosa de mãos vazias, sem reserva, que se ofereceu no passo anterior (a que morreu ou foi chamada sai em <see cref="Ant.WorkCall"/>).</summary>
        bool Callable(Ant ant) =>
            ant.WorkCall != 0 && ant.WorkCallTick == _seekTick - 1 && ant.State == AntState.Idle && ant.CarriedCount == 0 &&
            ant.SeekTarget < 0;

        /// <summary>
        /// Busca em largura a partir do alvo (mesma caminhabilidade de <see cref="TracePathParents"/>) até a ociosa apta
        /// mais perto; achando, dá a ela o caminho e a reserva. Devolve as células visitadas.
        /// </summary>
        int CallNearestIdle(int target, out bool called)
        {
            called = false;
            int w = _grid.Width, h = _grid.Height;
            _pathParent ??= new int[w * h];
            bool[] walkable = _walkability.WalkableCells;
            int[] offsets = NeighborOffsets(w);
            int stamp = ++_floodCounter;
            int head = 0, tail = 0;
            _floodStamp[target] = stamp;
            _pathParent[target] = -1;
            _floodQueue[tail++] = target;
            while (head < tail)
            {
                int i = _floodQueue[head++];
                if (i != target && _callCellStamp[i] == _callStamp && TryCallAt(i, target))
                {
                    called = true;
                    return tail;
                }
                int x = i % w, y = i / w;
                bool interior = x > 0 && x < w - 1 && y > 0 && y < h - 1;
                for (int k = 0; k < 8; k++)
                {
                    int n;
                    if (interior)
                    {
                        n = i + offsets[k];
                        if (!walkable[n])
                            continue;
                    }
                    else
                    {
                        int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                        if (!_walkability.IsWalkable(nx, ny))
                            continue;
                        n = ny * w + nx;
                    }
                    if (_floodStamp[n] == stamp || tail >= FreeWorkSearchLimit)
                        continue;
                    _floodStamp[n] = stamp;
                    _pathParent[n] = i;
                    _floodQueue[tail++] = n;
                }
            }
            return tail;
        }

        /// <summary>
        /// Chama a primeira ociosa da célula <paramref name="cell"/> que pode pegar um alvo ao lado da chegada (a célula do
        /// caminho vizinha de <paramref name="target"/>): caminho guardado e reserva, como na busca dela fazia.
        /// </summary>
        bool TryCallAt(int cell, int target)
        {
            // Chegada: a última célula antes do alvo, seguindo os pais desde a formiga.
            int arrival = cell, length = 0;
            while (_pathParent[arrival] != target)
            {
                arrival = _pathParent[arrival];
                length++;
            }
            int ax = arrival % _grid.Width, ay = arrival / _grid.Width;
            bool savedAssist = _seekAssist, savedLeaf = _leafOnly;
            try
            {
                for (int k = _callCellHead[cell]; k >= 0; k = _callNext[k])
                {
                    Ant ant = _calling[k];
                    if (!Callable(ant))
                        continue;
                    _seekAssist = false;
                    _leafOnly = ant.WorkCall == CallLeaf;
                    int count = CollectSeekCandidates(ant, ax, ay, rock: false, length);
                    if (count == 0)
                        continue;
                    ant.BeginSeekPath();
                    for (int c = cell; c != arrival;)
                    {
                        c = _pathParent[c];
                        ant.AddSeekStep(c);
                    }
                    ReserveSeekCandidate(ant, ax, ay, count, rock: false);
                    ant.WorkCall = 0;
                    return true;
                }
                return false;
            }
            finally
            {
                _seekAssist = savedAssist;
                _leafOnly = savedLeaf;
            }
        }
    }
}
