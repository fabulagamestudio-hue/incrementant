using System.Collections.Generic;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>Região de marcas de trabalho ligadas (8 direções) que nenhuma formiga alcança.</summary>
    public readonly struct UnreachableRegion
    {
        /// <summary>Quantas células marcadas a região tem.</summary>
        public readonly int Cells;

        /// <summary>Ponto médio das células da região, em coordenadas de célula (para a câmera ir até ela).</summary>
        public readonly Vector2 Center;

        /// <summary>Célula da região mais perto do ponto médio (sempre uma célula marcada).</summary>
        public readonly Vector2Int Anchor;

        public UnreachableRegion(int cells, Vector2 center, Vector2Int anchor)
        {
            Cells = cells;
            Center = center;
            Anchor = anchor;
        }
    }

    /// <summary>
    /// Marcas inalcançáveis (REQ-178, pedido do desenvolvedor em 2026-12-10): as marcas de todos os pincéis de trabalho
    /// (<see cref="PixelGrid.HasWorkMark"/>) se juntam em regiões ligadas nas 8 direções. Uma região é alcançável se alguma
    /// célula dela é caminhável e ligada à rainha, ou encosta numa assim (as formigas trabalham da célula vizinha, como em
    /// <c>CollectMarkedSources</c>). Com água ou sem: a formiga anda pelo fundo do lago e de lá cava ou pega a água marcada
    /// (pedido do desenvolvedor em 2026-12-10; o campo da água aceita a célula molhada ao lado da água marcada). A região inteira conta porque cavar a beirada abre caminho para o resto, e a água do
    /// miolo marcada escorre para a beirada esvaziada. Só a geometria entra: falta de formiga, de vaga ou de seção liberada
    /// não torna uma marca inalcançável. Refeito no fim da rodada de campos: na hora quando uma marca é posta, e no máximo a cada 0,5 s de jogo quando marcas saem ou túneis, água ou a rainha mudam. Percorre só as células marcadas (<see cref="PixelGrid.GetWorkMarkCells"/>, REQ-181).
    /// </summary>
    public sealed partial class AntColony
    {
        // Seguro para mudança que não passa pelos contadores (ex.: a rainha anda): refaz pelo menos a cada tanto de jogo.
        const float UnreachableRefreshSeconds = 5f;
        const float UnreachableMinInterval = 0.5f;

        readonly List<UnreachableRegion> _unreachableRegions = new List<UnreachableRegion>();
        readonly List<int> _unreachableCells = new List<int>();
        readonly List<int> _reachQueue = new List<int>();
        readonly List<int> _reachRegion = new List<int>();
        // Células com marca (da grade) e as visitadas nesta varredura (para limpar só elas no fim).
        readonly List<int> _reachMarks = new List<int>();
        readonly List<int> _reachTouched = new List<int>();
        bool[] _unreachable;
        byte[] _reachSeen;
        int _reachMarkAddVersion = -1, _reachMarkVersion = -1, _reachFortifyVersion = -1, _reachWaterVersion = -1, _reachRepairCount = -1,
            _reachHomeCount = -1;
        float _reachRefreshedAt = float.NegativeInfinity;
        bool _reachWorldDirty;

        /// <summary>Regiões de marcas que nenhuma formiga alcança, da última varredura (a maior primeiro).</summary>
        public IReadOnlyList<UnreachableRegion> UnreachableRegions => _unreachableRegions;

        /// <summary>Muda quando o conjunto de marcas inalcançáveis muda (o desenho e os avisos refazem o que mostram).</summary>
        public int UnreachableVersion { get; private set; }

        /// <summary>Células (índice da grade) de todas as regiões inalcançáveis, da última varredura.</summary>
        public IReadOnlyList<int> UnreachableCells => _unreachableCells;

        /// <summary>A célula tem marca de trabalho numa região que nenhuma formiga alcança (última varredura).</summary>
        public bool IsUnreachableMark(int x, int y) => _unreachable != null && _grid.InBounds(x, y) && _unreachable[_grid.ToIndex(x, y)];

        /// <summary>Refaz as regiões inalcançáveis se algo que as muda mudou. Chamado no fim da rodada de campos.</summary>
        void RefreshUnreachableMarks(bool walkabilityChanged)
        {
            int repairCount = _grid.RepairMarkedCount, homeCount = _homeField.ReachedCount;
            float since = SimulationTime - _reachRefreshedAt;
            // Marca posta: refaz já (o jogador acabou de pintar). O resto refaz no máximo a cada UnreachableMinInterval de jogo:
            // túnel, água e rainha mudam quase todo passo (escavação, chuva), e marca tirada também, porque cada célula marcada
            // que as formigas cavam ou constroem tira uma (REQ-181: no quicksave do desenvolvedor era uma varredura a cada 4 passos).
            bool marksAdded = _reachMarkAddVersion != _grid.WorkMarkAddVersion;
            // Acumula: a lista de mudanças dos túneis recomeça a cada rodada, e a mudança não pode se perder na espera.
            _reachWorldDirty |= walkabilityChanged || _reachHomeCount != homeCount ||
                                _grid.CollectMarkedCount > 0 && _reachWaterVersion != _grid.WaterVersion ||
                                _reachMarkVersion != _grid.MarkVersion || _reachFortifyVersion != _grid.FortifyVersion ||
                                _reachRepairCount != repairCount;
            if (!marksAdded && !(_reachWorldDirty && since >= UnreachableMinInterval) && since < UnreachableRefreshSeconds)
                return;
            _reachWorldDirty = false;
            _reachMarkAddVersion = _grid.WorkMarkAddVersion;
            _reachMarkVersion = _grid.MarkVersion;
            _reachFortifyVersion = _grid.FortifyVersion;
            _reachWaterVersion = _grid.WaterVersion;
            _reachRepairCount = repairCount;
            _reachHomeCount = homeCount;
            _reachRefreshedAt = SimulationTime;
            ScanUnreachableMarks();
        }

        void ScanUnreachableMarks()
        {
            int previousCount = _unreachableCells.Count;
            long previousHash = HashCells(_unreachableCells);
            foreach (int i in _unreachableCells)
                _unreachable[i] = false;
            _unreachableCells.Clear();
            _unreachableRegions.Clear();

            // Sem marca, ou sem nenhuma célula ligada à rainha (rainha fora do mapa, colônia vazia): nada a avisar.
            if (_grid.AnyWorkMarks && _homeField.ReachedCount > 0)
            {
                int w = _grid.Width;
                if (_unreachable == null)
                {
                    _unreachable = new bool[w * _grid.Height];
                    _reachSeen = new byte[w * _grid.Height];
                }
                // Só as células marcadas, em ordem de índice (REQ-181: varrer a área ativa inteira custava ~190 ms).
                _grid.GetWorkMarkCells(_reachMarks);
                foreach (int i in _reachMarks)
                {
                    if (_reachSeen[i] != 0 || !_grid.HasWorkMark(i % w, i / w))
                        continue;
                    if (!FloodMarkRegion(i, out bool reachable) || reachable)
                        continue;
                    AddUnreachableRegion();
                }
                // Limpa as visitadas para a próxima varredura (só elas, nunca o mapa inteiro).
                foreach (int i in _reachTouched)
                    _reachSeen[i] = 0;
                _reachTouched.Clear();
            }

            if (_unreachableCells.Count != previousCount || HashCells(_unreachableCells) != previousHash)
                UnreachableVersion++;
        }

        // Junta a região ligada à célula (só por células marcadas) e diz se alguma delas é alcançável.
        bool FloodMarkRegion(int start, out bool reachable)
        {
            int w = _grid.Width, h = _grid.Height;
            reachable = false;
            _reachRegion.Clear();
            _reachQueue.Clear();
            _reachQueue.Add(start);
            _reachSeen[start] = 1;
            _reachTouched.Add(start);
            for (int head = 0; head < _reachQueue.Count; head++)
            {
                int i = _reachQueue[head];
                _reachRegion.Add(i);
                int x = i % w, y = i / w;
                if (!reachable && TouchesReachedCell(x, y))
                    reachable = true;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                    if ((uint)nx >= (uint)w || (uint)ny >= (uint)h)
                        continue;
                    int n = ny * w + nx;
                    if (_reachSeen[n] != 0 || !_grid.HasWorkMark(nx, ny))
                        continue;
                    _reachSeen[n] = 1;
                    _reachTouched.Add(n);
                    _reachQueue.Add(n);
                }
            }
            return _reachRegion.Count > 0;
        }

        // A célula, ou uma das 8 vizinhas, é um lugar onde a formiga para: caminhável e ligado à rainha pelo campo de casa,
        // com água ou sem (o fundo do lago conta; a água solta no meio do lago, sem chão nem parede ao lado, não é caminhável).
        bool TouchesReachedCell(int x, int y)
        {
            if (IsReachedStand(x, y))
                return true;
            for (int k = 0; k < 8; k++)
                if (IsReachedStand(x + AntNavigation.Dx[k], y + AntNavigation.Dy[k]))
                    return true;
            return false;
        }

        bool IsReachedStand(int x, int y) => _homeField.Get(x, y) != FlowField.Unreachable;

        void AddUnreachableRegion()
        {
            int w = _grid.Width;
            long sx = 0, sy = 0;
            foreach (int i in _reachRegion)
            {
                _unreachable[i] = true;
                _unreachableCells.Add(i);
                sx += i % w;
                sy += i / w;
            }
            int count = _reachRegion.Count;
            var center = new Vector2(sx / (float)count, sy / (float)count);
            int best = _reachRegion[0];
            float bestDistance = float.MaxValue;
            foreach (int i in _reachRegion)
            {
                float d = (new Vector2(i % w, i / w) - center).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            var region = new UnreachableRegion(count, center, new Vector2Int(best % w, best / w));
            int at = 0;
            while (at < _unreachableRegions.Count && _unreachableRegions[at].Cells >= count)
                at++;
            _unreachableRegions.Insert(at, region);
        }

        static long HashCells(List<int> cells)
        {
            long hash = 17;
            foreach (int i in cells)
                hash = hash * 31 + i;
            return hash;
        }
    }
}
