using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.Menu;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Minhoca (REQ-235, documento 56; travessia pedida pelo desenvolvedor em 2026-12-16). Com <see cref="EarthwormMinAnts"/>
    /// adultas, a cada <see cref="EarthwormMinIntervalSeconds"/> a <see cref="EarthwormMaxIntervalSeconds"/> (pela dificuldade)
    /// uma minhoca atravessa o formigueiro: sai da terra de um lado de uma célula aberta sorteada, anda numa linha ondulada a
    /// <see cref="EarthwormSpeed"/> células por segundo cavando um túnel de <see cref="EarthwormTunnelRows"/> linhas a partir do chão do corpo (terra, rocha, reboco, parede de sala)
    /// e, atrás da cauda, as células por onde passou viram terra fofa (<see cref="CellMaterial.Spoil"/>), que cai e soterra o
    /// que estiver embaixo; itens guardados nelas se perdem. Não enche a célula da rainha nem a da cria. Depois de
    /// <see cref="EarthwormCrossSpan"/> células para cada lado ela afunda na terra e sai de cena. Toda formiga a até
    /// <see cref="EarthwormHuntReach"/> passos dela larga o trabalho e morde; soldado e cuspideira vêm de onde estiverem. Cada
    /// golpe arranca um pedaço de <see cref="EarthwormBlockValue"/> nutriente que cai no chão; morta, o resto vira corpo de
    /// presa deitado no túnel dela. Não é ameaça: aparece também no Aprendiz.
    /// </summary>
    public sealed partial class AntColony
    {
        public const int EarthwormMinAnts = 10;
        public const float EarthwormMinIntervalSeconds = 4f * 60f;
        public const float EarthwormMaxIntervalSeconds = 8f * 60f;
        public const int EarthwormHuntReach = 3;
        /// <summary>Nutrientes de cada bloco do corpo e de cada pedaço arrancado (decisão do desenvolvedor em 2026-12-16: 1).</summary>
        public const int EarthwormBlockValue = 1;
        /// <summary>
        /// Pedaços arrancados da vida cheia até a morte: um a cada esta fração da vida perdida, qualquer que seja a vida (pedido
        /// do desenvolvedor em 2026-12-16, depois que a vida do bicho-pau espalhou um pedaço por golpe pelo túnel).
        /// </summary>
        public const int EarthwormTornPieces = 40;
        /// <summary>Velocidade da travessia, em células por segundo (pedido do desenvolvedor em 2026-12-16: de 2 para 4).</summary>
        public const float EarthwormSpeed = 4f;
        /// <summary>Altura do túnel que ela cava, em linhas, do chão do corpo para cima (pedido do desenvolvedor em 2026-12-16: de 2 para 3).</summary>
        public const int EarthwormTunnelRows = 3;
        /// <summary>Quantas colunas ela cava para cada lado da célula sorteada.</summary>
        public const int EarthwormCrossSpan = 40;
        /// <summary>A linha sorteada fica a mais que isto da linha da rainha (a sala dela não é atravessada no meio).</summary>
        const int EarthwormQueenGap = 4;
        /// <summary>Altura (em células) e comprimento (em colunas) da onda da travessia.</summary>
        const float EarthwormWaveHeight = 1.5f;
        const float EarthwormWaveLength = 18f;
        /// <summary>Linhas de terra que ela deixa acima de si até a superfície.</summary>
        const int EarthwormSurfaceGap = 3;
        const float EarthwormHitFlashSeconds = 0.15f;
        const float EarthwormFieldSeconds = 0.5f;

        readonly List<Earthworm> _earthworms = new List<Earthworm>();
        float _earthwormTimer = -1f;
        System.Random _earthwormRng;
        System.Random EarthwormRng => _earthwormRng ??= new System.Random(_seed ^ 0x3A77 ^ System.Environment.TickCount);

        // Células à vista das minhocas neste passo (para mordida, cuspe, dedo e o campo da caça), de quem é cada uma, e o campo.
        readonly List<Vector2Int> _earthwormCells = new List<Vector2Int>();
        readonly List<Earthworm> _earthwormCellOwners = new List<Earthworm>();
        readonly HashSet<int> _earthwormCellSeen = new HashSet<int>();
        readonly List<int> _earthwormSources = new List<int>();
        FlowField _earthwormField;
        float _earthwormFieldTimer;
        bool _earthwormHunt;

        /// <summary>Minhocas atravessando o formigueiro. Mortas ou fora de cena saem da lista.</summary>
        public IReadOnlyList<Earthworm> Earthworms => _earthworms;

        /// <summary>Liga a minhoca. A partida liga; o fundo do menu e os testes que não tratam dela, não.</summary>
        public bool EarthwormsEnabled { get; set; }

        /// <summary>Há minhoca à vista (o aviso do HUD).</summary>
        public bool EarthwormInSight
        {
            get
            {
                foreach (Earthworm w in _earthworms)
                {
                    if (w.Visible)
                        return true;
                }
                return false;
            }
        }

        /// <summary>Segundos até a próxima minhoca (&lt; 0 = ainda não sorteado). Vai para o save.</summary>
        public float SecondsToEarthworm => _earthwormTimer;

        /// <summary>Minhocas mortas pelas formigas e pelo dedo (não vai para o save).</summary>
        public int EarthwormsKilled { get; private set; }

        /// <summary>Minhocas que atravessaram e saíram de cena (não vai para o save).</summary>
        public int EarthwormsEscaped { get; private set; }

        // ---------------------------------------------------------------- save

        /// <summary>
        /// Põe de volta o relógio e as minhocas de um save. Os registros da versão 69 (minhoca escondida) são descartados.
        /// </summary>
        public void RestoreEarthworms(float timer, IReadOnlyList<EarthwormRecord> records)
        {
            _earthworms.Clear();
            _earthwormTimer = timer < 0f ? -1f : timer;
            if (records == null)
                return;
            foreach (EarthwormRecord r in records)
            {
                if (r.State != (byte)EarthwormState.Crossing || r.Trail == null || r.Trail.Length < 4)
                    continue;
                float max = Mathf.Max(1f, r.MaxHealth);
                var w = new Earthworm
                {
                    Health = Mathf.Clamp(r.Health, 0.01f, max), MaxHealth = max, Direction = r.Direction >= 0 ? 1 : -1,
                    BaseRow = r.BaseRow, StartX = r.StartX, EndX = r.EndX,
                };
                for (int i = 0; i + 1 < r.Trail.Length; i += 2)
                    w.Trail.Add(new Vector2(r.Trail[i], r.Trail[i + 1]));
                RebuildPassed(w);
                _earthworms.Add(w);
            }
        }

        /// <summary>As minhocas para o save.</summary>
        public List<EarthwormRecord> ExportEarthworms()
        {
            var list = new List<EarthwormRecord>(_earthworms.Count);
            foreach (Earthworm w in _earthworms)
            {
                var trail = new float[w.Trail.Count * 2];
                for (int i = 0; i < w.Trail.Count; i++)
                {
                    trail[i * 2] = w.Trail[i].x;
                    trail[i * 2 + 1] = w.Trail[i].y;
                }
                list.Add(new EarthwormRecord
                {
                    State = (byte)w.State, Health = w.Health, MaxHealth = w.MaxHealth, Trail = trail,
                    Direction = w.Direction, BaseRow = w.BaseRow, StartX = w.StartX, EndX = w.EndX,
                });
            }
            return list;
        }

        /// <summary>Refaz, do corpo, as células que ainda viram terra fofa quando a cauda passar (o save não as guarda).</summary>
        void RebuildPassed(Earthworm w)
        {
            w.Passed.Clear();
            w.Crawled = Earthworm.Length + 2f;
            var seen = new HashSet<Vector2Int>();
            for (float back = Earthworm.Length; back >= -1e-3f; back -= 0.5f)
            {
                Vector2 p = w.PointFromHead(Mathf.Max(0f, back), out _);
                int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y + 0.01f);
                if (!WormDigs(w, x))
                    continue;
                for (int dy = 0; dy < EarthwormTunnelRows; dy++)
                {
                    var cell = new Vector2Int(x, y + dy);
                    if (seen.Add(cell))
                        w.Passed.Enqueue((cell, w.Crawled - back));
                }
            }
        }

        // ---------------------------------------------------------------- relógio e entrada

        float RollEarthwormInterval() =>
            Mathf.Lerp(EarthwormMinIntervalSeconds, EarthwormMaxIntervalSeconds, (float)EarthwormRng.NextDouble()) *
            Difficulty.PreyInterval();

        /// <summary>
        /// Relógio da minhoca: com <see cref="EarthwormMinAnts"/> adultas, sorteia o intervalo depois que a anterior sai ou morre.
        /// Parado com a rainha morta. Sem lugar para atravessar, sorteia de novo.
        /// </summary>
        void TickEarthwormClock(float deltaTime)
        {
            if (_earthworms.Count > 0 || QueenDown || _ants.Count < EarthwormMinAnts)
                return;
            if (_earthwormTimer < 0f)
                _earthwormTimer = RollEarthwormInterval();
            _earthwormTimer -= deltaTime;
            if (_earthwormTimer > 0f)
                return;
            _earthwormTimer = -1f;
            StartEarthwormCrossing(EarthwormRng);
        }

        /// <summary>
        /// Começa uma travessia: sorteia uma célula aberta do formigueiro (<see cref="WormCrossable"/>, a até
        /// <see cref="EarthwormSearchReach"/> da rainha) e o
        /// lado de entrada; a minhoca começa reta na terra, com a cabeça a <see cref="EarthwormCrossSpan"/> colunas antes dela.
        /// null sem lugar.
        /// </summary>
        public Earthworm StartEarthwormCrossing(System.Random rng)
        {
            RectInt area = _grid.Active;
            int cx = Queen != null ? Queen.X : area.xMin + area.width / 2;
            int cy = Queen != null ? Queen.Y : area.yMin + area.height / 2;
            _wormSpots.Clear();
            for (int x = Mathf.Max(area.xMin + 1, cx - EarthwormSearchReach); x < Mathf.Min(area.xMax - 1, cx + EarthwormSearchReach); x++)
            for (int y = Mathf.Max(area.yMin + 1, cy - EarthwormSearchReach); y < Mathf.Min(area.yMax - 1, cy + EarthwormSearchReach); y++)
            {
                if (WormCrossable(x, y))
                    _wormSpots.Add(new Vector2Int(x, y));
            }
            if (_wormSpots.Count == 0)
                return null;
            Vector2Int spot = _wormSpots[rng.Next(_wormSpots.Count)];
            return StartEarthwormCrossingAt(spot.x, spot.y, rng.Next(2) == 0 ? 1 : -1);
        }

        /// <summary>Distância (em células, para cada lado) da rainha em que o sorteio procura a célula da travessia.</summary>
        const int EarthwormSearchReach = 80;
        readonly List<Vector2Int> _wormSpots = new List<Vector2Int>();

        /// <summary>
        /// Travessia que passa pela célula (<paramref name="x"/>, <paramref name="y"/>) andando para <paramref name="direction"/>
        /// (testes e cheat). Os limites ficam dentro da área ativa.
        /// </summary>
        public Earthworm StartEarthwormCrossingAt(int x, int y, int direction)
        {
            direction = direction >= 0 ? 1 : -1;
            RectInt area = _grid.Active;
            int reach = Mathf.CeilToInt(Earthworm.Length) + 2;
            float start = Mathf.Clamp(x - direction * EarthwormCrossSpan, area.xMin + reach, area.xMax - 1 - reach) + 0.5f;
            float end = Mathf.Clamp(x + direction * EarthwormCrossSpan, area.xMin + 1, area.xMax - 2) + 0.5f;
            // A mesma vida do bicho-pau (pedido do desenvolvedor em 2026-12-16): acompanha as adultas, sem a dificuldade.
            float health = RaidSettings.StickInsectHealth(_ants.Count);
            var w = new Earthworm
            {
                Direction = direction, BaseRow = y, StartX = start, EndX = end, Health = health, MaxHealth = health,
            };
            int row = WormRow(w, Mathf.FloorToInt(start));
            for (float t = Earthworm.Length; t >= -1e-3f; t -= 1f)
                w.Trail.Add(new Vector2(start - direction * t, row));
            _earthworms.Add(w);
            return w;
        }

        // ---------------------------------------------------------------- travessia

        bool WormOpen(int x, int y) => _grid.InBounds(x, y) && _grid.Get(x, y) == CellMaterial.Empty && !_grid.HasWater(x, y);

        /// <summary>Célula aberta com chão embaixo (onde o corpo deita).</summary>
        bool WormFloor(int x, int y) => WormOpen(x, y) && (y == 0 || _grid.IsSolid(x, y - 1));

        /// <summary>
        /// Célula aberta por onde uma travessia pode passar: abaixo da superfície com folga e fora da linha da rainha (qualquer
        /// vão serve: poço, túnel ou sala).
        /// </summary>
        bool WormCrossable(int x, int y) =>
            WormOpen(x, y) && y + 1 <= WormCeiling(x) && (Queen == null || Mathf.Abs(y - Queen.Y) > EarthwormQueenGap);

        /// <summary>Linha mais alta da célula de baixo do corpo nesta coluna (terra acima até a superfície).</summary>
        int WormCeiling(int x) => _grid.GetSurfaceY(x) - EarthwormSurfaceGap - (EarthwormTunnelRows - 1);

        /// <summary>A coluna está entre o começo e o fim da travessia: ali ela cava.</summary>
        static bool WormDigs(Earthworm w, int x)
        {
            float c = x + 0.5f;
            return (c - w.StartX) * w.Direction >= -1e-3f && (w.EndX - c) * w.Direction >= -1e-3f;
        }

        /// <summary>Linha da onda na coluna, sem subir à superfície.</summary>
        int WormRow(Earthworm w, int x)
        {
            float wave = Mathf.Sin((x - w.StartX) * (2f * Mathf.PI / EarthwormWaveLength)) * EarthwormWaveHeight;
            return Mathf.Clamp(w.BaseRow + Mathf.RoundToInt(wave), 1, Mathf.Max(1, WormCeiling(x)));
        }

        /// <summary>Passo das minhocas: o relógio, a travessia, a terra fofa atrás da cauda e a saída; depois as células e o campo.</summary>
        void TickEarthworms(float deltaTime)
        {
            if (!EarthwormsEnabled)
            {
                _earthwormHunt = false;
                _earthwormCells.Clear();
                _earthwormCellOwners.Clear();
                return;
            }
            TickEarthwormClock(deltaTime);
            float step = EarthwormSpeed * deltaTime;
            for (int i = _earthworms.Count - 1; i >= 0; i--)
            {
                Earthworm w = _earthworms[i];
                w.HitTimer = Mathf.Max(0f, w.HitTimer - deltaTime);
                if (!CrawlEarthworm(w, step) || (w.TailPoint.x - w.EndX) * w.Direction > 0f)
                {
                    // Saiu de cena: o túnel que sobrou atrás dela vira terra fofa.
                    while (w.Passed.Count > 0)
                        FillWormCell(w.Passed.Dequeue().cell);
                    _earthworms.RemoveAt(i);
                    EarthwormsEscaped++;
                    continue;
                }
                while (w.Passed.Count > 0 && w.Crawled - w.Passed.Peek().crawled > Earthworm.Length + 1.5f)
                    FillWormCell(w.Passed.Dequeue().cell);
            }
            RefreshEarthwormCells(deltaTime);
        }

        /// <summary>Leva a cabeça <paramref name="step"/> células pela onda. <c>false</c> = chegou à borda da área.</summary>
        bool CrawlEarthworm(Earthworm w, float step)
        {
            for (int guard = 0; guard < 8 && step > 1e-5f; guard++)
            {
                if (!w.HasTarget && !NextWormTarget(w))
                    return false;
                float d = Vector2.Distance(w.HeadPoint, w.Target);
                if (w.MoveEnd(true, w.Target, step))
                    w.HasTarget = false;
                step -= d;
            }
            return true;
        }

        /// <summary>
        /// Próxima célula da cabeça: a coluna seguinte, até uma linha acima ou abaixo rumo à onda. Entre o começo e o fim, cava
        /// o túnel ali (a rocha-mãe fica e ela passa por cima ou por baixo).
        /// </summary>
        bool NextWormTarget(Earthworm w)
        {
            RectInt area = _grid.Active;
            Vector2 head = w.HeadPoint;
            int hx = Mathf.FloorToInt(head.x), hy = Mathf.FloorToInt(head.y + 0.01f);
            int nx = hx + w.Direction;
            if (nx <= area.xMin || nx >= area.xMax - 1)
                return false;
            int ny = hy + Mathf.Clamp(WormRow(w, nx) - hy, -1, 1);
            if (WormBlocked(nx, ny))
            {
                if (!WormBlocked(nx, ny + 1) && ny + 1 <= WormCeiling(nx))
                    ny++;
                else if (!WormBlocked(nx, ny - 1) && ny > 1)
                    ny--;
            }
            ny = Mathf.Clamp(ny, 1, Mathf.Max(1, WormCeiling(nx)));
            if (WormDigs(w, nx))
            {
                bool opened = false;
                for (int dy = 0; dy < EarthwormTunnelRows; dy++)
                {
                    opened |= DigWormCell(nx, ny + dy);
                    w.Passed.Enqueue((new Vector2Int(nx, ny + dy), w.Crawled));
                }
                if (opened && (nx & 3) == 0)
                    Emit(SfxId.Dig, nx, ny);
            }
            w.Target = new Vector2(nx + 0.5f, ny);
            w.HasTarget = true;
            return true;
        }

        bool WormBlocked(int x, int y) =>
            !_grid.InBounds(x, y) || !_grid.InBounds(x, y + 1) ||
            _grid.Get(x, y) == CellMaterial.Bedrock || _grid.Get(x, y + 1) == CellMaterial.Bedrock;

        /// <summary>Abre a célula sólida (menos a rocha-mãe); a água fica. <c>true</c> = abriu.</summary>
        bool DigWormCell(int x, int y)
        {
            if (!_grid.InBounds(x, y))
                return false;
            CellMaterial m = _grid.Get(x, y);
            if (m == CellMaterial.Empty || m == CellMaterial.Bedrock)
                return false;
            _grid.Set(x, y, CellMaterial.Empty, 0);
            _raidDirty = true;
            EmitFx(FxId.Dig, x, y, m);
            return true;
        }

        /// <summary>
        /// A cauda passou: a célula aberta vira terra fofa (cai se ficar sem apoio). Fica aberta a célula com água, a da rainha
        /// e a da cria; a formiga que estiver ali fica soterrada.
        /// </summary>
        void FillWormCell(Vector2Int cell)
        {
            int x = cell.x, y = cell.y;
            if (!WormOpen(x, y) || (Queen != null && Queen.X == x && Queen.Y == y))
                return;
            foreach (BroodRecord b in _brood.Brood)
            {
                if (TryGetBroodCell(b, out int bx, out int by) && bx == x && by == y)
                    return;
            }
            _grid.Set(x, y, CellMaterial.Spoil, _grid.GetShade(x, y));
            _raidDirty = true;
        }

        // ---------------------------------------------------------------- caça


        /// <summary>Células à vista (fora da terra) do corpo de cada minhoca, os segmentos desenhados e o campo até elas.</summary>
        void RefreshEarthwormCells(float deltaTime)
        {
            _earthwormCells.Clear();
            _earthwormCellOwners.Clear();
            _earthwormCellSeen.Clear();
            foreach (Earthworm w in _earthworms)
            {
                for (int i = 0; i < Earthworm.Segments; i++)
                    w.Shown[i] = false;
                for (int i = 0; i < Earthworm.Segments; i++)
                {
                    Vector2 p = w.SegmentPoint(i, out _);
                    int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y + 0.01f);
                    w.Shown[i] = WormOpen(x, y) || WormOpen(x, y + 1);
                }
                for (float back = 0f; back <= Earthworm.Length + 1e-3f; back += 0.5f)
                {
                    Vector2 p = w.PointFromHead(back, out _);
                    int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y + 0.01f);
                    for (int dy = 0; dy <= 1; dy++)
                    {
                        if (!WormOpen(x, y + dy) || !_earthwormCellSeen.Add(_grid.ToIndex(x, y + dy)))
                            continue;
                        _earthwormCells.Add(new Vector2Int(x, y + dy));
                        _earthwormCellOwners.Add(w);
                    }
                }
            }
            _earthwormHunt = _earthwormCells.Count > 0;
            if (!_earthwormHunt)
                return;
            _earthwormFieldTimer -= deltaTime;
            if (_earthwormFieldTimer > 0f && _earthwormField != null)
                return;
            _earthwormFieldTimer = EarthwormFieldSeconds;
            _earthwormSources.Clear();
            _preySourceSeen.Clear();
            foreach (Vector2Int cell in _earthwormCells)
            {
                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int x = cell.x + dx, y = cell.y + dy;
                    if (_grid.InBounds(x, y) && _walkability.IsWalkable(x, y) && _preySourceSeen.Add(_grid.ToIndex(x, y)))
                        _earthwormSources.Add(_grid.ToIndex(x, y));
                }
            }
            _earthwormField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            if (_earthwormSources.Count == 0)
                _earthwormField.Invalidate();
            else
                _earthwormField.Build(_walkability, _earthwormSources);
        }

        /// <summary>Célula à vista de alguma minhoca a até <paramref name="reach"/> (xadrez), a mais perto, e de quem é.</summary>
        bool EarthwormCellNear(int x, int y, int reach, out Vector2Int cell, out Earthworm owner)
        {
            cell = default;
            owner = null;
            int best = int.MaxValue;
            for (int i = 0; i < _earthwormCells.Count; i++)
            {
                Vector2Int c = _earthwormCells[i];
                int d = Mathf.Max(Mathf.Abs(c.x - x), Mathf.Abs(c.y - y));
                if (d > reach || d >= best)
                    continue;
                best = d;
                cell = c;
                owner = _earthwormCellOwners[i];
            }
            return best != int.MaxValue;
        }

        /// <summary>
        /// A minhoca chama esta formiga: qualquer uma a até <see cref="EarthwormHuntReach"/> passos dela pelo campo; soldado e
        /// cuspideira, de onde tiverem caminho.
        /// </summary>
        bool EarthwormCalls(Ant ant)
        {
            if (!_earthwormHunt || _earthwormField == null)
                return false;
            int d = _earthwormField.Get(ant.X, ant.Y);
            if (d == FlowField.Unreachable)
                return false;
            return AntRoles.IsWarrior(ant.Role) || d <= EarthwormHuntReach;
        }

        /// <summary>
        /// Caça à minhoca: a cuspideira cospe no corpo à vista; quem encosta morde com o dano e o ritmo da mordida no cupim; o
        /// resto desce o campo até ela.
        /// </summary>
        void FightEarthworm(Ant ant)
        {
            ant.CombatTarget = null;
            if (AntRoles.Spits(ant.Role) && TrySpitAtEarthworm(ant))
                return;
            if (EarthwormCellNear(ant.X, ant.Y, RaidSettings.AttackReach, out Vector2Int cell, out Earthworm owner))
            {
                ant.Biting = true;
                ant.DigX = cell.x;
                ant.DigY = cell.y;
                if (cell.x != ant.X)
                    ant.FacingX = cell.x > ant.X ? 1 : -1;
                float dealt = DamageOf(ant.Role) * WeaponFactor(ant) * RaidSettings.AttackSeconds;
                HitEarthworm(owner, dealt, cell);
                if (ant.Weapon != CellMaterial.Empty)
                    StealLife(ant, dealt);
                ant.Cooldown = RaidSettings.AttackSeconds;
                return;
            }
            int d = _earthwormField != null ? _earthwormField.Get(ant.X, ant.Y) : FlowField.Unreachable;
            if (d != FlowField.Unreachable && d > 0 && StepDownhill(ant, _earthwormField))
                return;
            if (EarthwormCellNear(ant.X, ant.Y, int.MaxValue, out Vector2Int near, out _) &&
                StepTowardsCell(ant, near.x, near.y, keepQueenRoom: false))
                return;
            Hold(ant);
        }

        bool TrySpitAtEarthworm(Ant ant)
        {
            int range = SpitRange, best = int.MaxValue;
            Vector2Int target = default;
            foreach (Vector2Int c in _earthwormCells)
            {
                int d = Mathf.Max(Mathf.Abs(c.x - ant.X), Mathf.Abs(c.y - ant.Y));
                if (d > range || d >= best || !ClearLine(ant.X, ant.Y, c.x, c.y))
                    continue;
                best = d;
                target = c;
            }
            if (best == int.MaxValue)
                return false;
            ant.Biting = true;
            ant.DigX = target.x;
            ant.DigY = target.y;
            if (target.x != ant.X)
                ant.FacingX = target.x > ant.X ? 1 : -1;
            float distance = Mathf.Sqrt((target.x - ant.X) * (target.x - ant.X) + (target.y - ant.Y) * (target.y - ant.Y));
            _spits.Add(new SpitShot(ant.X, ant.Y, target.x, target.y, distance / RaidSettings.SpitSpeed,
                                    WeaponFactor(ant) * Effects.SpitDamageFactor * Effects.GlobalDamageFactor, atEarthworm: true)
                       { ArmedShooter = ant.Weapon != CellMaterial.Empty ? ant : null });
            ant.Cooldown = RaidSettings.SpitSeconds * Effects.SpitTimeFactor;
            return true;
        }

        /// <summary>O cuspe chegou: fere a minhoca com corpo à vista a até uma célula do ponto (senão se perde).</summary>
        bool HitEarthwormNear(int x, int y, float damage)
        {
            if (!EarthwormCellNear(x, y, 1, out Vector2Int cell, out Earthworm owner))
                return false;
            HitEarthworm(owner, damage, cell);
            return true;
        }

        /// <summary>Clique do dedo na minhoca à vista (a até <see cref="RaidSettings.FingerReach"/> do corpo).</summary>
        public bool HitEarthwormAt(int x, int y)
        {
            if (!_earthwormHunt || !EarthwormCellNear(x, y, RaidSettings.FingerReach, out _, out Earthworm owner))
                return false;
            HitEarthworm(owner, FingerDamage, new Vector2Int(x, y));
            return true;
        }

        /// <summary>
        /// Dano: a cada 1/<see cref="EarthwormTornPieces"/> da vida perdida, o golpe arranca um pedaço de
        /// <see cref="EarthwormBlockValue"/> nutriente, que cai no chão junto do golpe (pedido do desenvolvedor em 2026-12-16); a
        /// vida em zero a mata.
        /// </summary>
        void HitEarthworm(Earthworm w, float damage, Vector2Int at)
        {
            if (w == null || w.Health <= 0f || !w.Visible)
                return;
            int tornBefore = TornEarthwormPieces(w);
            w.Health -= damage;
            w.HitTimer = EarthwormHitFlashSeconds;
            bool killed = w.Health <= 0f;
            EmitDamage(at.x, at.y, damage, toAnt: false, killed: killed);
            Emit(killed ? SfxId.TermiteKilled : SfxId.TermiteHit, at.x, at.y);
            EmitFx(killed ? FxId.TermiteKilled : FxId.TermiteHit, at.x, at.y);
            if (killed)
                KillEarthworm(w);
            else
            {
                for (int i = TornEarthwormPieces(w) - tornBefore; i > 0; i--)
                    TearEarthwormPiece(w, at);
            }
        }

        /// <summary>Pedaços que a vida perdida até agora já arrancou (conta pela vida, então o save não guarda nada a mais).</summary>
        static int TornEarthwormPieces(Earthworm w) =>
            w.MaxHealth <= 0f ? 0 : Mathf.FloorToInt((w.MaxHealth - w.Health) / w.MaxHealth * EarthwormTornPieces + 1e-4f);

        readonly List<Vector2Int> _wormCut = new List<Vector2Int>();

        /// <summary>
        /// Solta um pedaço do corpo na célula à vista mais perto do golpe: o recorte é o bloco do corpo deitado (na pose dos
        /// segmentos agora) mais perto dali, e o pedaço espera no chão quem o leve à rainha.
        /// </summary>
        void TearEarthwormPiece(Earthworm w, Vector2Int at)
        {
            if (!WormOpen(at.x, at.y) && !EarthwormCellNear(at.x, at.y, int.MaxValue, out at, out _))
                return;
            var anchors = new Vector2Int[Earthworm.Segments];
            for (int i = 0; i < Earthworm.Segments; i++)
            {
                Vector2 p = w.SegmentPoint(i, out _);
                anchors[i] = new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + 0.01f));
            }
            var pose = new PreyPose(anchors, w.Direction);
            _wormCut.Clear();
            PreyShape.Blocks(PreyKind.Earthworm, pose, _wormCut);
            if (_wormCut.Count == 0)
                return;
            Vector2Int block = _wormCut[0];
            int best = int.MaxValue;
            foreach (Vector2Int c in _wormCut)
            {
                int d = Mathf.Abs(c.x - at.x) + Mathf.Abs(c.y - at.y);
                if (d < best)
                {
                    best = d;
                    block = c;
                }
            }
            Vector2Int cell = Settle(at.x, at.y);
            _preyPieces.Add(new PreyPiece
            {
                Kind = PreyKind.Earthworm, Value = EarthwormBlockValue, X = cell.x, Y = cell.y, Pose = pose, Block = block,
            });
            _raidDirty = true;
        }

        void KillEarthworm(Earthworm w)
        {
            _earthworms.Remove(w);
            EarthwormsKilled++;
            // A cabeça está no túnel dela; se já afundou na terra (no fim da travessia), a célula à vista mais perto dela.
            Vector2 head = w.HeadPoint;
            var start = new Vector2Int(Mathf.FloorToInt(head.x), Mathf.FloorToInt(head.y + 0.01f));
            if (!WormOpen(start.x, start.y))
            {
                int best = int.MaxValue;
                for (int i = 0; i < _earthwormCells.Count; i++)
                {
                    if (_earthwormCellOwners[i] != w)
                        continue;
                    Vector2Int c = _earthwormCells[i];
                    int d = Mathf.Abs(c.x - start.x) + Mathf.Abs(c.y - start.y);
                    if (d < best)
                    {
                        best = d;
                        start = c;
                    }
                }
            }
            LayEarthwormCorpse(start, -w.Direction, headAtStart: true);
            RefreshEarthwormCells(0f);
        }

        /// <summary>
        /// Deita a minhoca morta no chão do túnel: a ponta que saiu em <paramref name="start"/> e o resto do corpo pelo chão, para
        /// o lado <paramref name="walk"/>, a cada <see cref="Earthworm.SegmentStep"/> células; onde o chão acaba, o corpo dobra
        /// para o outro lado. <paramref name="headAtStart"/>: a ponta em <paramref name="start"/> é a cabeça. Usado também pelo
        /// cheat. Devolve o corpo de presa (blocos de <see cref="EarthwormBlockValue"/> nutriente).
        /// </summary>
        public PreyCorpse LayEarthwormCorpse(Vector2Int start, int walk, bool headAtStart)
        {
            walk = walk >= 0 ? 1 : -1;
            Vector2Int pos = Settle(start.x, Mathf.Max(0, start.y));
            var anchors = new List<Vector2Int>(Earthworm.Segments) { pos };
            float walked = 0f;
            int folds = 0;
            while (anchors.Count < Earthworm.Segments)
            {
                if (!NextFloorCell(pos, walk, out Vector2Int next))
                {
                    if (++folds > 2)
                    {
                        anchors.Add(pos); // num poço sem chão para os lados: o resto fica amontoado
                        continue;
                    }
                    walk = -walk;
                    continue;
                }
                walked += 1f;
                pos = next;
                if (walked + 1e-3f >= Earthworm.SegmentStep * anchors.Count)
                    anchors.Add(pos);
            }
            // As âncoras vão da ponta que saiu para a outra; o corpo de presa quer da cauda para a cabeça.
            if (headAtStart)
                anchors.Reverse();
            int facing = anchors[anchors.Count - 1].x >= anchors[Mathf.Max(0, anchors.Count - 2)].x ? 1 : -1;
            return LayPreyCorpse(PreyKind.Earthworm, anchors, EarthwormBlockValue, facing);
        }

        /// <summary>Célula de chão na coluna ao lado, até 2 acima ou 3 abaixo, com passagem aberta. <c>false</c> = parede.</summary>
        bool NextFloorCell(Vector2Int from, int walk, out Vector2Int next)
        {
            next = from;
            int x = from.x + walk;
            for (int y = from.y + 2; y >= from.y - 3; y--)
            {
                if (!WormFloor(x, y))
                    continue;
                // Passagem: subindo, a coluna de cá aberta até a altura nova; descendo, a coluna nova aberta desde a de cá.
                bool clear = true;
                int column = y >= from.y ? from.x : x;
                for (int yy = Mathf.Min(y, from.y); yy <= Mathf.Max(y, from.y) && clear; yy++)
                    clear = WormOpen(column, yy);
                if (clear)
                {
                    next = new Vector2Int(x, y);
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Cheat F10: uma travessia que passa pela célula aberta mais perto de (<paramref name="x"/>, <paramref name="y"/>) fora
        /// da linha da rainha (como no relógio), para o lado do mapa com mais espaço. null sem célula aberta.
        /// </summary>
        public Earthworm SpawnEarthwormNear(int x, int y)
        {
            for (int r = 0; r < 40; r++)
            for (int dx = -r; dx <= r; dx++)
            for (int sy = -1; sy <= 1; sy += 2)
            {
                int cx = x + dx, cy = y + sy * (r - Mathf.Abs(dx));
                if (!WormCrossable(cx, cy))
                    continue;
                RectInt area = _grid.Active;
                int direction = cx - area.xMin >= area.xMax - cx ? 1 : -1;
                return StartEarthwormCrossingAt(cx, cy, direction);
            }
            return null;
        }
    }
}
