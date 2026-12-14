using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Tutorial
{
    /// <summary>Etapas do tutorial guiado (REQ-182), na ordem em que o jogador as faz.</summary>
    public enum TutorialStep
    {
        Finger, Whip, Profession, Dig, Priority, LeafRoom, Collect, FirstNutrient, QueenRoom, Done,
    }

    /// <summary>
    /// Lógica do tutorial guiado, sem tela: diz em que etapa o jogador está, quando ela termina (sempre por uma ação dele ou
    /// das formigas, nunca pelo relógio), a contagem das etapas contadas e para onde o "Ver objetivo" leva a câmera. Lê a colônia e a grade;
    /// não muda nada na simulação. O <c>TutorialDirector</c> chama <see cref="Refresh"/> algumas vezes por segundo.
    /// Regras: <c>TutorialGuide.md</c>.
    /// </summary>
    public sealed class TutorialProgress
    {
        /// <summary>Blocos que o Dedo quebra na etapa do Dedo (decisão do desenvolvedor em 2026-12-10).</summary>
        public const int FingerBlocks = 3;
        /// <summary>
        /// Células escavadas e alcançáveis a mais desde o começo, contando as do Dedo, que também fecham a etapa Cavar sem marca
        /// (desde 2026-12-14 a etapa passa assim que o jogador marca a escavação).
        /// </summary>
        public const int DigCells = 40;
        /// <summary>Até onde, em volta do ninho, as salas e a grama são procuradas (células).</summary>
        public const int ScanHalfWidth = 140, ScanDepth = 140, ScanAbove = 12;

        static readonly byte LeafRoomKind = (byte)WasteMode.LeavesToNutrient;
        static readonly byte StoredLeaf = StoredItems.Of(CellMaterial.PlantLeaf);

        readonly PixelGrid _grid;
        readonly AntColony _colony;
        readonly Vector2Int _nest;
        readonly int _fingerStart, _usableStart, _nutrientsStart, _whipStart;
        // Ordem da aba Trabalho no começo: a etapa da prioridade termina quando ela muda (pedido de 2026-12-14).
        readonly WorkSection[] _jobOrderStart;

        public TutorialStep Step { get; private set; }

        /// <summary>Progresso da etapa (feito, meta) quando ela é contada; meta 0 nas etapas sem contagem.</summary>
        public int Done { get; private set; }
        public int Goal { get; private set; }

        // Resultado da última varredura: onde estão as salas (soma das células, para o centro) e o que há nelas.
        int _leafDug, _leafStored, _queenDug;
        Vector2Int _leafCell;
        Vector2 _leafSum, _queenSum;
        int _leafCount, _queenCount;
        Vector2Int _grass;
        bool _hasGrass;

        public TutorialProgress(PixelGrid grid, AntColony colony, Vector2Int nest)
        {
            _grid = grid;
            _colony = colony;
            _nest = nest;
            _fingerStart = colony.FingerBrokenBlocks;
            _usableStart = colony.UsableCells;
            _nutrientsStart = colony.TotalNutrients;
            _whipStart = colony.WhipHits;
            _jobOrderStart = (WorkSection[])colony.Work.JobOrder.Clone();
            Step = TutorialStep.Finger;
        }

        public bool Finished => Step == TutorialStep.Done;

        /// <summary>Uma célula já cavada da sala de folhas (da última varredura); false enquanto não há nenhuma.</summary>
        public bool TryGetLeafRoomCell(out Vector2Int cell)
        {
            cell = _leafCell;
            return _leafDug > 0;
        }

        /// <summary>
        /// Relê a colônia e avança as etapas já cumpridas (mais de uma de uma vez, se o jogador adiantou). Devolve true se a
        /// etapa mudou.
        /// </summary>
        public bool Refresh()
        {
            TutorialStep before = Step;
            Scan();
            while (Step != TutorialStep.Done && IsComplete(Step))
                Step++;
            UpdateHint();
            return Step != before;
        }

        bool IsComplete(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.Finger: return _colony.FingerBrokenBlocks - _fingerStart >= FingerBlocks;
                // Um clique do chicote que atingiu alguma formiga (pedido do desenvolvedor em 2026-12-14).
                case TutorialStep.Whip: return _colony.WhipHits > _whipStart;
                // A rainha ganha uma função (classe) no comportamento dela, em vez de ficar no ninho (pedido de 2026-12-10).
                case TutorialStep.Profession: return _colony.QueenJob != QueenJob.Nest;
                // Basta marcar a escavação; o tutorial não espera as formigas cavarem (pedido do desenvolvedor em 2026-12-14).
                case TutorialStep.Dig: return _grid.MarkedCount - _grid.CollectMarkedCount > 0 || _colony.UsableCells - _usableStart >= DigCells;
                case TutorialStep.LeafRoom: return _leafDug > 0;
                case TutorialStep.Collect: return _leafStored > 0 || _colony.LeavesToNutrients > 0 || FirstNutrientIn;
                case TutorialStep.FirstNutrient: return FirstNutrientIn;
                // Qualquer mudança na ordem da aba Trabalho (setas de prioridade, REQ-193; pedido de 2026-12-14).
                case TutorialStep.Priority: return JobOrderChanged;
                // Sem berçário (travado na árvore), a etapa termina com a sala da rainha cavada; os ovos ficam só no texto (2026-12-10).
                case TutorialStep.QueenRoom: return _queenDug > 0;
                default: return false;
            }
        }

        bool FirstNutrientIn => _colony.TotalNutrients > _nutrientsStart;

        bool JobOrderChanged
        {
            get
            {
                WorkSection[] order = _colony.Work.JobOrder;
                for (int i = 0; i < order.Length; i++)
                    if (order[i] != _jobOrderStart[i])
                        return true;
                return false;
            }
        }

        void UpdateHint()
        {
            Done = Goal = 0;
            switch (Step)
            {
                case TutorialStep.Finger:
                    Goal = FingerBlocks;
                    Done = Mathf.Clamp(_colony.FingerBrokenBlocks - _fingerStart, 0, Goal);
                    break;
            }
        }

        /// <summary>
        /// Onde o "Ver objetivo" leva a câmera na etapa atual: a sala pedida, se já foi pintada; a grama mais perto da entrada
        /// na coleta; a rainha no Dedo, no chicote (as operárias começam com ela) e na escolha da função dela; senão, o ninho.
        /// </summary>
        public Vector2 Objective()
        {
            switch (Step)
            {
                case TutorialStep.Finger:
                case TutorialStep.Whip:
                case TutorialStep.Profession:
                    return new Vector2(_colony.Queen.X, _colony.Queen.Y - 2);
                case TutorialStep.Collect:
                    return _hasGrass ? (Vector2)_grass : Center(_leafSum, _leafCount);
                case TutorialStep.LeafRoom:
                case TutorialStep.FirstNutrient:
                    return Center(_leafSum, _leafCount);
                case TutorialStep.QueenRoom:
                    return Center(_queenSum, _queenCount);
                default:
                    return _nest - new Vector2(0f, 4f);
            }
        }

        Vector2 Center(Vector2 sum, int count) => count > 0 ? sum / count : (Vector2)_nest - new Vector2(0f, 4f);

        /// <summary>Varre a vizinhança do ninho: salas do tutorial (células e centro), folhas na sala de folhas e a grama do chão.</summary>
        void Scan()
        {
            _leafDug = _leafStored = _queenDug = 0;
            _leafCount = _queenCount = 0;
            _leafSum = _queenSum = Vector2.zero;
            _hasGrass = false;
            int grassDistance = int.MaxValue;

            RectInt area = _grid.Active;
            int x0 = Mathf.Max(area.xMin, _nest.x - ScanHalfWidth), x1 = Mathf.Min(area.xMax, _nest.x + ScanHalfWidth + 1);
            int y0 = Mathf.Max(area.yMin, _nest.y - ScanDepth), y1 = Mathf.Min(area.yMax, _nest.y + ScanAbove + 1);
            // Também antes da coleta: a etapa pode chegar a ela nesta mesma rodada.
            bool wantGrass = Step <= TutorialStep.Collect;
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                var cell = new Vector2(x, y);
                if (_grid.IsWasteRoom(x, y) && _grid.GetWasteKind(x, y) == LeafRoomKind)
                {
                    _leafCount++;
                    _leafSum += cell;
                    if (!_grid.IsSolid(x, y) && _leafDug++ == 0)
                        _leafCell = new Vector2Int(x, y);
                    if (_grid.GetStored(x, y) == StoredLeaf)
                        _leafStored++;
                }
                else if (_grid.IsQueenRoom(x, y))
                {
                    _queenCount++;
                    _queenSum += cell;
                    if (!_grid.IsSolid(x, y))
                        _queenDug++;
                }
                if (wantGrass && _grid.Get(x, y) == CellMaterial.Grass)
                {
                    int d = Mathf.Abs(x - _nest.x) + Mathf.Abs(y - _nest.y);
                    if (d < grassDistance)
                    {
                        grassDistance = d;
                        _grass = new Vector2Int(x, y);
                        _hasGrass = true;
                    }
                }
            }
        }
    }
}
