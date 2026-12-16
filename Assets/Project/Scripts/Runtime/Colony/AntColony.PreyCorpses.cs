using System;
using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Corpos de presa (REQ-233, documento 56): lagarta e minhoca mortas ficam deitadas no chão, sem apodrecer.
    /// O corpo é recortado em blocos de uma célula (<see cref="PreyShape"/>). As formigas que retiram corpos
    /// (<see cref="AntRoles.ClearsCorpses"/>), pela seção <see cref="WorkSection.Prey"/> da fila do Trabalho, tiram um bloco por
    /// mordida, o mais perto delas, e o levam à rainha
    /// (<see cref="AntState.CarryingPreyPiece"/>), que o come e soma o valor ao saldo com os bônus de entrega. O campo até os
    /// corpos é próprio (<see cref="_preyField"/>), separado do campo do combate, para a seção Presas e a de desmembrar cupins
    /// serem independentes.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Distância (xadrez) da rainha em que a formiga larga o pedaço para ela comer.</summary>
        const int PreyQueenReach = 2;
        /// <summary>Distância (xadrez) até onde a rainha continua comendo o pedaço largado (ela anda pela sala).</summary>
        const int PreyEatReach = 6;
        /// <summary>
        /// Quantas células acima dos pés a formiga alcança um bloco do corpo, nas colunas vizinhas (a lagarta morta tem até 4
        /// células de altura; o corpo não ocupa a grade, e o ar sobre o chão não é caminhável).
        /// </summary>
        const int PreyReachUp = 3;

        readonly List<PreyCorpse> _preyCorpses = new List<PreyCorpse>();
        readonly List<PreyPiece> _preyPieces = new List<PreyPiece>();
        readonly List<int> _preySources = new List<int>();
        readonly HashSet<int> _preySourceSeen = new HashSet<int>();
        FlowField _preyField;
        // Blocos e pedaços soltos alcançáveis pela última rodada de campos, e formigas indo buscá-los.
        int _preyAvailable;
        int _preyTakers;

        /// <summary>Corpos de presa no chão, com os blocos que restam.</summary>
        public IReadOnlyList<PreyCorpse> PreyCorpses => _preyCorpses;

        /// <summary>Pedaços arrancados: na boca de uma formiga, no chão ou sendo comidos pela rainha.</summary>
        public IReadOnlyList<PreyPiece> PreyPieces => _preyPieces;

        /// <summary>Blocos ainda no corpo mais pedaços soltos esperando quem os leve (a demanda da seção Presas).</summary>
        public int PreyPiecesWaiting
        {
            get
            {
                int n = 0;
                foreach (PreyCorpse c in _preyCorpses)
                    n += c.Left;
                foreach (PreyPiece p in _preyPieces)
                {
                    if (p.Carrier == null && !p.Eating)
                        n++;
                }
                return n;
            }
        }

        /// <summary>Pedaços de presa que a rainha comeu desde o começo do mapa (não vai para o save).</summary>
        public int PreyPiecesEaten { get; private set; }

        /// <summary>Nutrientes que entraram no saldo pelos pedaços de presa (não vai para o save).</summary>
        public int NutrientsFromPrey { get; private set; }

        /// <summary>A rainha comeu um pedaço de presa: nutrientes creditados e onde ela está. Inscreva e remova de forma simétrica.</summary>
        public event Action<int, Vector2Int> PreyPieceEaten;

        /// <summary>
        /// Deita o corpo de uma presa morta: cada segmento cai até ter apoio (a lagarta morta na planta desce ao chão) e o corpo é
        /// recortado em blocos de uma célula na pose deitada (<see cref="PreyShape.Blocks"/>), sem os que caem dentro do
        /// terreno. As células são da cauda para a cabeça; <paramref name="facing"/> 0 = o lado da cabeça pela fila. Devolve o
        /// corpo, ou null sem bloco válido.
        /// </summary>
        public PreyCorpse LayPreyCorpse(PreyKind kind, IReadOnlyList<Vector2Int> segments, int blockValue, int facing = 0)
        {
            if (segments == null || segments.Count == 0)
                return null;
            var anchors = new List<Vector2Int>(segments.Count);
            foreach (Vector2Int cell in segments)
            {
                if (_grid.InBounds(cell.x, cell.y))
                    anchors.Add(Settle(cell.x, cell.y));
            }
            if (anchors.Count == 0)
                return null;
            if (facing == 0)
                facing = anchors[anchors.Count - 1].x >= anchors[0].x ? 1 : -1;
            PreyCorpse corpse = NewPreyCorpse(kind, new PreyPose(anchors.ToArray(), facing), blockValue, null);
            if (corpse == null)
                return null;
            _preyCorpses.Add(corpse);
            _raidDirty = true;
            return corpse;
        }

        /// <summary>
        /// Corpo na pose com os blocos dados (do save) ou, sem eles, todos os recortados da pose que ficam no ar ou na água.
        /// null sem nenhum bloco.
        /// </summary>
        PreyCorpse NewPreyCorpse(PreyKind kind, PreyPose pose, int blockValue, IReadOnlyList<Vector2Int> blocks)
        {
            var corpse = new PreyCorpse { Kind = kind, Pose = pose, BlockValue = Mathf.Max(0, blockValue) };
            if (blocks == null)
            {
                var cut = new List<Vector2Int>();
                PreyShape.Blocks(kind, pose, cut);
                foreach (Vector2Int cell in cut)
                {
                    if (_grid.InBounds(cell.x, cell.y) && !_grid.IsSolid(cell.x, cell.y))
                        corpse.Blocks.Add(cell);
                }
            }
            else
            {
                foreach (Vector2Int cell in blocks)
                {
                    if (_grid.InBounds(cell.x, cell.y))
                        corpse.Blocks.Add(cell);
                }
            }
            return corpse.Blocks.Count > 0 ? corpse : null;
        }

        /// <summary>Desce a célula enquanto a de baixo estiver vazia (o corpo e o pedaço solto caem como o corpo de formiga).</summary>
        Vector2Int Settle(int x, int y)
        {
            while (y > 0 && _grid.Get(x, y - 1) == CellMaterial.Empty)
                y--;
            return new Vector2Int(x, y);
        }

        // ---------------------------------------------------------------- campo

        /// <summary>
        /// Campo até os blocos que restam e os pedaços soltos (as células de onde a formiga os alcança). Sem nenhum, não custa nada.
        /// Chamado na rodada de campos dos ataques (<see cref="BuildRaidFields"/>).
        /// </summary>
        void BuildPreyField()
        {
            _preySources.Clear();
            _preySourceSeen.Clear();
            _preyAvailable = 0;
            foreach (PreyCorpse c in _preyCorpses)
            {
                foreach (Vector2Int block in c.Blocks)
                {
                    if (AddPreyStand(block, PreyReachUp))
                        _preyAvailable++;
                }
            }
            foreach (PreyPiece p in _preyPieces)
            {
                if (p.Carrier == null && !p.Eating && AddPreyStand(new Vector2Int(p.X, p.Y), 1))
                    _preyAvailable++;
            }
            if (_preySources.Count == 0)
            {
                _preyField?.Invalidate();
                _preyAvailable = 0;
                return;
            }
            _preyField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            _preyField.Build(_walkability, _preySources);
        }

        /// <summary>
        /// As células caminháveis de onde a formiga alcança a célula (<see cref="PreyReach"/>: colunas vizinhas, de uma acima a
        /// <paramref name="below"/> abaixo) viram origem do campo. <c>false</c> = nenhuma caminhável.
        /// </summary>
        bool AddPreyStand(Vector2Int cell, int below)
        {
            bool any = false;
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -below; dy <= 1; dy++)
            {
                int x = cell.x + dx, y = cell.y + dy;
                if (!_grid.InBounds(x, y) || !_walkability.IsWalkable(x, y))
                    continue;
                any = true;
                int i = _grid.ToIndex(x, y);
                if (_preySourceSeen.Add(i))
                    _preySources.Add(i);
            }
            return any;
        }

        // ---------------------------------------------------------------- trabalho

        /// <summary>
        /// Seção Presas: quem retira corpos vai tirar um bloco (ou buscar um pedaço solto) se ainda há algum sem formiga a
        /// caminho. Parado com cupim no chão (quem retira corpos está lutando) e com a rainha morta (ninguém come).
        /// </summary>
        bool TryStartPrey(Ant ant)
        {
            if (!AntRoles.ClearsCorpses(ant.TaskRole) || !SectionAllows(WorkSection.Prey, ant) || _groundTermites > 0 || QueenDown)
                return false;
            if (_preyAvailable <= _preyTakers || _preyField == null || _preyField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ant.State = AntState.CuttingPrey;
            ant.Biting = false;
            _preyTakers++;
            UpdateCuttingPrey(ant);
            return true;
        }

        /// <summary>
        /// Vai até o corpo pelo campo das presas. Encostada num pedaço solto, pega-o; ao alcance do corpo, morde
        /// <see cref="RaidSettings.DismemberSeconds"/> e tira o bloco mais perto dela.
        /// </summary>
        void UpdateCuttingPrey(Ant ant)
        {
            PreyCorpse corpse = NearestPreyBlock(ant.X, ant.Y, out int block);
            if (ant.Biting)
            {
                ant.Biting = false;
                if (corpse != null)
                {
                    TakePreyBlock(corpse, block, ant);
                    return;
                }
                ant.State = AntState.Idle;
                return;
            }
            PreyPiece loose = LoosePreyPieceNear(ant.X, ant.Y);
            if (loose != null)
            {
                CarryPreyPiece(loose, ant);
                return;
            }
            if (corpse != null)
            {
                Vector2Int target = corpse.Blocks[block];
                ant.Biting = true;
                ant.DigX = target.x;
                ant.DigY = target.y;
                if (target.x != ant.X)
                    ant.FacingX = target.x > ant.X ? 1 : -1;
                ant.Cooldown = RaidSettings.DismemberSeconds * (ant.Role == AntRole.Midden ? Effects.MiddenDismemberTime : 1f);
                return;
            }
            int d = _preyField != null && _preyAvailable > 0 ? _preyField.Get(ant.X, ant.Y) : FlowField.Unreachable;
            if (d != FlowField.Unreachable && d > 0 && StepDownhill(ant, _preyField))
                return;
            ant.State = AntState.Idle;
            Hold(ant);
        }

        /// <summary>A formiga em (x, y) alcança a célula: coluna vizinha, de uma abaixo a <see cref="PreyReachUp"/> acima dos pés.</summary>
        static bool PreyReach(Vector2Int cell, int x, int y) =>
            Mathf.Abs(cell.x - x) <= 1 && cell.y - y >= -1 && cell.y - y <= PreyReachUp;

        /// <summary>
        /// Bloco ao alcance mais perto da formiga, de qualquer corpo (os corpos são poucos: varredura simples); empate, o mais
        /// alto, para o corpo não ficar pendurado num fio. null = nenhum.
        /// </summary>
        PreyCorpse NearestPreyBlock(int x, int y, out int index)
        {
            PreyCorpse best = null;
            index = -1;
            int bestDistance = int.MaxValue, bestY = int.MinValue;
            foreach (PreyCorpse c in _preyCorpses)
            {
                for (int i = 0; i < c.Blocks.Count; i++)
                {
                    Vector2Int b = c.Blocks[i];
                    if (!PreyReach(b, x, y))
                        continue;
                    int distance = (b.x - x) * (b.x - x) + (b.y - y) * (b.y - y);
                    if (distance > bestDistance || distance == bestDistance && b.y <= bestY)
                        continue;
                    best = c;
                    index = i;
                    bestDistance = distance;
                    bestY = b.y;
                }
            }
            return best;
        }

        PreyPiece LoosePreyPieceNear(int x, int y)
        {
            foreach (PreyPiece p in _preyPieces)
            {
                if (p.Carrier == null && !p.Eating && Mathf.Abs(p.X - x) <= 1 && Mathf.Abs(p.Y - y) <= 1)
                    return p;
            }
            return null;
        }

        /// <summary>Tira o bloco do corpo e sai com ele rumo à rainha. O último tira o corpo do chão.</summary>
        void TakePreyBlock(PreyCorpse corpse, int index, Ant ant)
        {
            Vector2Int block = corpse.Blocks[index];
            var piece = new PreyPiece
            {
                Kind = corpse.Kind, Value = corpse.BlockValue, X = ant.X, Y = ant.Y, Pose = corpse.Pose, Block = block,
            };
            corpse.Blocks.RemoveAt(index);
            if (corpse.Left <= 0)
                _preyCorpses.Remove(corpse);
            _preyPieces.Add(piece);
            Emit(SfxId.Crumble, ant.X, ant.Y);
            CarryPreyPiece(piece, ant);
        }

        void CarryPreyPiece(PreyPiece piece, Ant ant)
        {
            piece.Carrier = ant;
            piece.X = ant.X;
            piece.Y = ant.Y;
            ant.CarriedPrey = piece;
            ant.TargetX = ant.TargetY = -1;
            ant.State = AntState.CarryingPreyPiece;
            _raidDirty = true;
        }

        /// <summary>Leva o pedaço pelo campo de casa e o larga junto da rainha. Sem caminho, larga-o onde está.</summary>
        void UpdateCarryingPreyPiece(Ant ant)
        {
            PreyPiece piece = ant.CarriedPrey;
            if (piece == null || !ReferenceEquals(piece.Carrier, ant))
            {
                ant.CarriedPrey = null;
                ant.State = AntState.Idle;
                return;
            }
            if (NearQueen(ant.X, ant.Y, PreyQueenReach) && !QueenAway && !QueenDown)
            {
                ant.CarriedPrey = null;
                ant.State = AntState.Idle;
                ant.Cooldown = _settings.DropSeconds;
                piece.Carrier = null;
                piece.X = ant.X;
                piece.Y = ant.Y;
                piece.Eating = true;
                if (piece.EatTimer <= 0f)
                    piece.EatTimer = RaidSettings.PreyEatSeconds;
                Emit(SfxId.Drop, ant.X, ant.Y);
                _raidDirty = true;
                return;
            }
            if (_homeField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                DropPreyPiece(ant);
                Hold(ant);
                return;
            }
            WalkHomeTowards(ant, Queen.X, Queen.Y);
        }

        /// <summary>Larga o pedaço onde a formiga está (morte, sem caminho); ele volta a esperar quem o leve.</summary>
        void DropPreyPiece(Ant ant)
        {
            PreyPiece piece = ant.CarriedPrey;
            if (piece == null)
                return;
            ant.CarriedPrey = null;
            if (ant.State == AntState.CarryingPreyPiece)
                ant.State = AntState.Idle;
            if (!ReferenceEquals(piece.Carrier, ant))
                return;
            piece.Carrier = null;
            Vector2Int cell = Settle(ant.X, ant.Y);
            piece.X = cell.x;
            piece.Y = cell.y;
            _raidDirty = true;
        }

        /// <summary>
        /// Depois das formigas: o pedaço na boca segue quem o leva (quem largou o trabalho para lutar o solta onde está); junto
        /// da rainha, ela o come e o saldo recebe o valor com os bônus de entrega. Se ela sair de perto, o pedaço volta a esperar.
        /// </summary>
        void TickPreyPieces(float deltaTime)
        {
            for (int i = _preyPieces.Count - 1; i >= 0; i--)
            {
                PreyPiece p = _preyPieces[i];
                Ant carrier = p.Carrier;
                if (carrier != null)
                {
                    if (carrier.State != AntState.CarryingPreyPiece || !ReferenceEquals(carrier.CarriedPrey, p))
                    {
                        if (ReferenceEquals(carrier.CarriedPrey, p))
                            carrier.CarriedPrey = null;
                        p.Carrier = null;
                        Vector2Int cell = Settle(carrier.X, carrier.Y);
                        p.X = cell.x;
                        p.Y = cell.y;
                        _raidDirty = true;
                    }
                    else
                    {
                        p.X = carrier.X;
                        p.Y = carrier.Y;
                    }
                    continue;
                }
                if (!p.Eating)
                    continue;
                if (QueenAway || QueenDown || !NearQueen(p.X, p.Y, PreyEatReach))
                {
                    p.Eating = false;
                    _raidDirty = true;
                    continue;
                }
                p.EatTimer -= deltaTime;
                if (p.EatTimer > 0f)
                    continue;
                int credited = CreditNutrientValue(p.Value);
                NutrientsFromPrey += credited;
                PreyPiecesEaten++;
                Emit(SfxId.Munch, Queen.X, Queen.Y);
                if (credited > 0)
                    PreyPieceEaten?.Invoke(credited, new Vector2Int(Queen.X, Queen.Y));
                _preyPieces.RemoveAt(i);
                _raidDirty = true;
            }
        }

        // ---------------------------------------------------------------- save

        /// <summary>Corpos de presa para o save (versão 68): a pose, o lado e os blocos que restam.</summary>
        public void ExportPreyCorpses(List<PreyCorpseRecord> result)
        {
            result.Clear();
            foreach (PreyCorpse c in _preyCorpses)
            {
                result.Add(new PreyCorpseRecord
                {
                    Kind = (byte)c.Kind, Value = c.BlockValue, Cells = Pairs(c.Pose.Anchors), Facing = c.Pose.Facing,
                    Blocks = Pairs(c.Blocks),
                });
            }
        }

        /// <summary>Pedaços para o save: o que estava na boca vai como pedaço no chão, onde a formiga estava.</summary>
        public void ExportPreyPieces(List<PreyPieceRecord> result)
        {
            result.Clear();
            foreach (PreyPiece p in _preyPieces)
            {
                result.Add(new PreyPieceRecord
                {
                    Kind = (byte)p.Kind, Value = p.Value, X = p.X, Y = p.Y,
                    Eating = p.Eating && p.Carrier == null, EatTimer = p.EatTimer,
                    Pose = p.Pose != null ? Pairs(p.Pose.Anchors) : null, Facing = p.Pose?.Facing ?? 1,
                    BlockX = p.Block.x, BlockY = p.Block.y,
                });
            }
        }

        static int[] Pairs(IReadOnlyList<Vector2Int> cells)
        {
            var values = new int[cells.Count * 2];
            for (int i = 0; i < cells.Count; i++)
            {
                values[i * 2] = cells[i].x;
                values[i * 2 + 1] = cells[i].y;
            }
            return values;
        }

        static List<Vector2Int> Cells(int[] pairs)
        {
            var cells = new List<Vector2Int>(pairs.Length / 2);
            for (int i = 0; i + 1 < pairs.Length; i += 2)
                cells.Add(new Vector2Int(pairs[i], pairs[i + 1]));
            return cells;
        }

        /// <summary>
        /// Põe de volta os corpos e os pedaços de presa de um save (antes da versão 66, nenhum). Corpo de save anterior à versão
        /// 68 (segmentos, sem blocos) é recortado de novo da pose, a <see cref="LegacyPreyBlockValue"/> por bloco.
        /// </summary>
        public void RestorePrey(IReadOnlyList<PreyCorpseRecord> corpses, IReadOnlyList<PreyPieceRecord> pieces)
        {
            foreach (Ant ant in _ants)
                ant.CarriedPrey = null;
            _preyCorpses.Clear();
            _preyPieces.Clear();
            if (corpses != null)
            {
                foreach (PreyCorpseRecord r in corpses)
                {
                    if (!Enum.IsDefined(typeof(PreyKind), (PreyKind)r.Kind) || r.Cells == null)
                        continue;
                    List<Vector2Int> anchors = Cells(r.Cells);
                    anchors.RemoveAll(c => !_grid.InBounds(c.x, c.y));
                    if (anchors.Count == 0)
                        continue;
                    int facing = r.Blocks != null ? r.Facing : anchors[anchors.Count - 1].x >= anchors[0].x ? 1 : -1;
                    int value = r.Blocks != null ? r.Value : LegacyPreyBlockValue;
                    PreyCorpse c = NewPreyCorpse((PreyKind)r.Kind, new PreyPose(anchors.ToArray(), facing), value,
                                                 r.Blocks != null ? Cells(r.Blocks) : null);
                    if (c != null)
                        _preyCorpses.Add(c);
                }
            }
            if (pieces != null)
            {
                foreach (PreyPieceRecord r in pieces)
                {
                    if (!Enum.IsDefined(typeof(PreyKind), (PreyKind)r.Kind) || !_grid.InBounds(r.X, r.Y))
                        continue;
                    _preyPieces.Add(new PreyPiece
                    {
                        Kind = (PreyKind)r.Kind, Value = Mathf.Max(0, r.Value), X = r.X, Y = r.Y,
                        Eating = r.Eating, EatTimer = r.EatTimer,
                        Pose = r.Pose != null && r.Pose.Length >= 2 ? new PreyPose(Cells(r.Pose).ToArray(), r.Facing) : null,
                        Block = new Vector2Int(r.BlockX, r.BlockY),
                    });
                }
            }
            _raidDirty = true;
        }

        /// <summary>Nutrientes por bloco de um corpo salvo antes da versão 68 (que guardava o valor por segmento).</summary>
        public const int LegacyPreyBlockValue = 1;
    }
}
