using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.Menu;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Lagarta (REQ-234, documento 56): liberada quando a colônia chega a <see cref="CaterpillarMinAnts"/> formigas adultas pela
    /// primeira vez, vem pelo relógio próprio (uma de cada vez; para com a chuva e com a rainha morta), entra andando por uma
    /// borda da área ativa sobre o solo original, sobe na planta mais perto e come uma célula a cada
    /// <see cref="CaterpillarEatSeconds"/>, de cima para baixo. Comidas <see cref="CaterpillarMeal"/> células, sai pela borda
    /// mais perto. Mordida, corre a <see cref="CaterpillarFleeSpeed"/> por <see cref="CaterpillarFleeSeconds"/> e larga a
    /// planta pela próxima. O soldado e a cuspideira a caçam (o cupim no chão vem antes); sem nenhum na colônia, a cortadeira
    /// que encostar nela morde. Morta, vira corpo de presa (<see cref="LayPreyCorpse"/>) deitado no chão, recortado em
    /// blocos de uma célula de <see cref="CaterpillarBlockValue"/> nutriente. Não é ameaça: não tem alerta e aparece também
    /// no Aprendiz.
    /// </summary>
    public sealed partial class AntColony
    {
        // Números aprovados no documento 56 (Normal).
        public const int CaterpillarMinAnts = 10;
        public const float CaterpillarMinIntervalSeconds = 3f * 60f;
        public const float CaterpillarMaxIntervalSeconds = 8f * 60f;
        public const float CaterpillarSpeed = 3f;
        public const float CaterpillarFleeSpeed = 5f;
        public const float CaterpillarFleeSeconds = 3f;
        public const float CaterpillarEatSeconds = 4f;
        public const int CaterpillarMeal = 25;
        public const float CaterpillarHealth = 30f;
        /// <summary>Nutrientes de cada bloco do corpo morto (decisão do desenvolvedor em 2026-12-16; antes, 6 segmentos de 2).</summary>
        public const int CaterpillarBlockValue = 1;
        const float CaterpillarHitFlashSeconds = 0.15f;
        /// <summary>Rastro guardado além do corpo, em células: o que ela pode recuar pelo caule abaixo.</summary>
        const float CaterpillarTrailSpare = 24f;
        const float CaterpillarFieldSeconds = 0.5f;

        /// <summary>A lagarta no mapa (null = nenhuma).</summary>
        public Caterpillar Caterpillar { get; private set; }

        /// <summary>
        /// A lagarta pode vir (a colônia já teve <see cref="CaterpillarMinAnts"/> adultas). Fica liberada para sempre; vai para o
        /// save.
        /// </summary>
        public bool CaterpillarUnlocked { get; private set; }

        /// <summary>
        /// Liga o relógio da lagarta. A partida liga; os testes que não tratam dela deixam desligado para nenhuma aparecer no
        /// meio de outra conta.
        /// </summary>
        public bool CaterpillarsEnabled { get; set; }

        /// <summary>Segundos até a próxima lagarta; &lt; 0 = ainda não sorteado. Vai para o save.</summary>
        public float SecondsToCaterpillar => _caterpillarTimer;

        /// <summary>Lagartas mortas pelas formigas e pelo dedo (não vai para o save).</summary>
        public int CaterpillarsKilled { get; private set; }

        /// <summary>Células de planta comidas pelas lagartas (não vai para o save).</summary>
        public int PlantCellsEatenByCaterpillars { get; private set; }

        float _caterpillarTimer = -1f;
        System.Random _caterpillarRng;
        System.Random CaterpillarRng => _caterpillarRng ??= new System.Random(_seed ^ 0x1A6A7 ^ System.Environment.TickCount);

        // Células do corpo neste passo (para mordida, cuspe, dedo e o campo da caça) e o campo até elas.
        readonly List<Vector2Int> _caterpillarCells = new List<Vector2Int>();
        readonly HashSet<int> _caterpillarCellSeen = new HashSet<int>();
        readonly List<int> _caterpillarSources = new List<int>();
        FlowField _caterpillarField;
        float _caterpillarFieldTimer;
        bool _caterpillarHunt;
        bool _colonyHasWarrior;

        /// <summary>
        /// Põe a lagarta fora da borda da área ativa, deitada no chão: <paramref name="direction"/> +1 entra pela esquerda; -1,
        /// pela direita. Não faz nada se já houver uma.
        /// </summary>
        public Caterpillar SpawnCaterpillar(int direction)
        {
            if (Caterpillar != null)
                return Caterpillar;
            direction = direction >= 0 ? 1 : -1;
            RectInt area = _grid.Active;
            float health = CaterpillarHealth * Difficulty.PreyHealth();
            float x = direction > 0 ? area.xMin - 1f : area.xMax + 1f;
            Caterpillar = new Caterpillar { Direction = direction, Health = health, MaxHealth = health };
            LayCaterpillarOnGround(Caterpillar, x);
            return Caterpillar;
        }

        /// <summary>Põe de volta a liberação, o relógio e a lagarta de um save (antes da versão 67: nada, relógio parado).</summary>
        public void RestoreCaterpillar(bool unlocked, float timer, CaterpillarRecord record)
        {
            CaterpillarUnlocked = unlocked;
            _caterpillarTimer = timer;
            Caterpillar = null;
            if (!record.Present)
                return;
            float max = Mathf.Max(1f, record.MaxHealth);
            Caterpillar = new Caterpillar
            {
                Direction = record.Direction >= 0 ? 1 : -1,
                Health = Mathf.Clamp(record.Health, 0.01f, max),
                MaxHealth = max,
                Eaten = Mathf.Max(0, record.Eaten),
                Leaving = record.Leaving,
            };
            LayCaterpillarOnGround(Caterpillar, record.HeadX);
        }

        /// <summary>A lagarta para o save.</summary>
        public CaterpillarRecord ExportCaterpillar()
        {
            Caterpillar c = Caterpillar;
            if (c == null)
                return default;
            return new CaterpillarRecord
            {
                Present = true, HeadX = c.Head.x, Direction = c.Direction, Health = c.Health, MaxHealth = c.MaxHealth,
                Eaten = c.Eaten, Leaving = c.Leaving,
            };
        }

        // ---------------------------------------------------------------- relógio

        float RollCaterpillarInterval() =>
            Mathf.Lerp(CaterpillarMinIntervalSeconds, CaterpillarMaxIntervalSeconds, (float)CaterpillarRng.NextDouble()) *
            Difficulty.PreyInterval();

        /// <summary>
        /// Libera a lagarta com <see cref="CaterpillarMinAnts"/> adultas e conta o intervalo dela, sorteado depois que a anterior
        /// sai ou morre. Parado com a chuva e com a rainha morta. Sem planta para comer na área, sorteia de novo.
        /// </summary>
        void TickCaterpillarClock(float deltaTime)
        {
            if (!CaterpillarUnlocked && _ants.Count >= CaterpillarMinAnts)
                CaterpillarUnlocked = true;
            if (!CaterpillarsEnabled || !CaterpillarUnlocked || Caterpillar != null || Raining || QueenDown)
                return;
            if (_caterpillarTimer < 0f)
                _caterpillarTimer = RollCaterpillarInterval();
            _caterpillarTimer -= deltaTime;
            if (_caterpillarTimer > 0f)
                return;
            _caterpillarTimer = -1f;
            int direction = CaterpillarEntrySide(CaterpillarRng.Next(2) == 0 ? 1 : -1);
            if (direction != 0)
                SpawnCaterpillar(direction);
        }

        /// <summary>
        /// Borda de entrada: <paramref name="preferred"/> (+1 esquerda, -1 direita) ou, se dali nenhuma planta é alcançável sem
        /// cruzar água, a outra. 0 = nenhuma serve.
        /// </summary>
        public int CaterpillarEntrySide(int preferred)
        {
            preferred = preferred >= 0 ? 1 : -1;
            if (NearestCaterpillarPlant(CaterpillarEntryX(preferred), -1) >= 0)
                return preferred;
            return NearestCaterpillarPlant(CaterpillarEntryX(-preferred), -1) >= 0 ? -preferred : 0;
        }

        float CaterpillarEntryX(int direction) => direction > 0 ? _grid.Active.xMin - 1f : _grid.Active.xMax + 1f;

        /// <summary>
        /// O chão entre as duas posições está seco: ela não entra em lago nem poça (a água fica sobre o solo original, onde
        /// ela anda). Fora da área ativa conta a coluna da borda.
        /// </summary>
        bool CaterpillarDryPath(float fromX, float toX)
        {
            RectInt area = _grid.Active;
            int a = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(fromX, toX)), area.xMin, area.xMax - 1);
            int b = Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(fromX, toX)), area.xMin, area.xMax - 1);
            for (int x = a; x <= b; x++)
                if (_grid.HasWater(x, TerrainTop(x) + 1))
                    return false;
            return true;
        }

        // ---------------------------------------------------------------- andar e comer

        /// <summary>Buraco mais fundo que isto, a partir do solo original, ela atravessa por cima (o poço, a boca do túnel).</summary>
        const int CaterpillarHoleDepth = 3;

        /// <summary>
        /// Célula de chão mais alta da coluna perto do solo original: sobe pelo monte de terra despejada, desce num buraco raso
        /// e passa por cima de um fundo. Planta em pé não é chão.
        /// </summary>
        int TerrainTop(int column)
        {
            column = Mathf.Clamp(column, 0, _grid.Width - 1);
            int surface = _grid.GetSurfaceY(column), y = surface;
            if (IsCaterpillarGround(column, y))
            {
                while (y + 1 < _grid.Height && IsCaterpillarGround(column, y + 1))
                    y++;
                return y;
            }
            for (int k = 0; k < CaterpillarHoleDepth && y > 0; k++)
                if (IsCaterpillarGround(column, --y))
                    return y;
            return surface;
        }

        bool IsCaterpillarGround(int x, int y)
        {
            CellMaterial m = _grid.Get(x, y);
            return m != CellMaterial.Empty && !CellMaterials.IsPlant(m);
        }

        /// <summary>Colunas que a rampa da linha dos pés alcança antes de um degrau (inclinação de até 45°).</summary>
        const int CaterpillarRampReach = 4;

        /// <summary>
        /// Linha dos pés no chão: o alto do terreno, pelo maior de cada coluna com as vizinhas (cobre buraco estreito), com
        /// rampa de no máximo 45° antes e depois de cada degrau (ela encosta o corpo no monte para subir) e ligada de um meio
        /// de coluna ao outro. Por coluna, a escada de degraus dobrava o corpo de pé e soltava a cabeça (relato do
        /// desenvolvedor em 2026-12-16). Nunca fica abaixo do terreno.
        /// </summary>
        float GroundLine(float x)
        {
            float u = x - 0.5f;
            int column = Mathf.FloorToInt(u);
            return Mathf.Lerp(RampTop(column), RampTop(column + 1), u - column) + 1f;
        }

        int RampTop(int column)
        {
            int best = int.MinValue;
            for (int k = -CaterpillarRampReach; k <= CaterpillarRampReach; k++)
                best = Mathf.Max(best, SmoothedTop(column + k) - Mathf.Abs(k));
            return best;
        }

        int SmoothedTop(int column) =>
            Mathf.Max(TerrainTop(column - 1), Mathf.Max(TerrainTop(column), TerrainTop(column + 1)));

        /// <summary>
        /// Deita o corpo reto no chão atrás da cabeça, em <paramref name="headX"/>, olhando para <see cref="Caterpillar.Direction"/>.
        /// <paramref name="forgetPlant"/>: a planta é escolhida de novo (entrada, save); a meia-volta a mantém.
        /// </summary>
        void LayCaterpillarOnGround(Caterpillar c, float headX, bool forgetPlant = true)
        {
            c.Trail.Clear();
            int steps = Mathf.CeilToInt(Caterpillar.Length) + 2;
            for (int k = steps; k >= 0; k--)
            {
                float x = headX - c.Direction * k;
                c.Trail.Add(new Vector2(x, GroundLine(x)));
            }
            c.Head = c.Trail[c.Trail.Count - 1];
            if (forgetPlant)
                c.PlantX = -1;
            c.ClimbPlant = -1;
            c.ClimbLength = 0f;
            c.Descent.Clear();
            c.DescentIndex = 0;
            c.Eating = false;
            _caterpillarFieldTimer = 0f;
        }

        bool CaterpillarOnGround(Caterpillar c) => c.Head.y <= GroundLine(c.Head.x) + 0.05f;

        // ---------------------------------------------------------------- caminho pela planta

        /// <summary>Quanto a cabeça pode estar fora do caminho pela planta e ainda seguir nele, em células.</summary>
        const float CaterpillarPathSlack = 0.6f;
        /// <summary>Raio da média que alisa o caminho célula a célula (a escada da grade), em pontos.</summary>
        const int CaterpillarPathSmoothing = 3;

        readonly List<Vector2> _climbRaw = new List<Vector2>();
        readonly List<Vector2> _climbPath = new List<Vector2>();
        readonly Dictionary<int, int> _climbPrevious = new Dictionary<int, int>();
        readonly Queue<int> _climbQueue = new Queue<int>();
        float _climbLength;

        /// <summary>
        /// Caminho pela planta da raiz até a célula (<paramref name="goalX"/>, <paramref name="goalY"/>): começa no chão ao pé
        /// da raiz e passa pelo meio das células de planta (o mais curto entre vizinhas, alisado), seguindo a folha inclinada
        /// ou o galho. Antes ela ia em linha reta até a ponta e subia pelo ar (relato do desenvolvedor em 2026-12-16).
        /// <c>false</c> = a célula não se liga à raiz.
        /// </summary>
        bool BuildCaterpillarClimbPath(int rootX, int goalX, int goalY)
        {
            _climbPath.Clear();
            _climbRaw.Clear();
            _climbPrevious.Clear();
            _climbQueue.Clear();
            if (!CaterpillarPlantFoot(rootX, out int footX, out int rootY))
                return false;
            int w = _grid.Width;
            int start = rootY * w + footX, goal = goalY * w + goalX;
            _climbPrevious[start] = -1;
            _climbQueue.Enqueue(start);
            bool found = false;
            while (_climbQueue.Count > 0)
            {
                int cell = _climbQueue.Dequeue();
                if (cell == goal)
                {
                    found = true;
                    break;
                }
                int cx = cell % w, cy = cell / w;
                // Lados antes das diagonais: o caminho fica no meio da folha em vez de cortar as quinas.
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + ClimbDx[k], ny = cy + ClimbDy[k];
                    if (!_grid.InBounds(nx, ny) || ny < rootY || !CellMaterials.IsPlant(_grid.Get(nx, ny)))
                        continue;
                    int next = ny * w + nx;
                    if (_climbPrevious.ContainsKey(next))
                        continue;
                    _climbPrevious[next] = cell;
                    _climbQueue.Enqueue(next);
                }
            }
            if (!found)
                return false;
            for (int cell = goal; cell >= 0; cell = _climbPrevious[cell])
                _climbRaw.Add(new Vector2(cell % w + 0.5f, cell / w + 0.5f));
            _climbRaw.Add(new Vector2(footX + 0.5f, GroundLine(footX + 0.5f)));
            _climbRaw.Reverse();
            // Média móvel, com as pontas fixas (o pé da raiz e a célula que ela come).
            int n = _climbRaw.Count;
            for (int i = 0; i < n; i++)
            {
                int r = Mathf.Min(CaterpillarPathSmoothing, Mathf.Min(i, n - 1 - i));
                Vector2 sum = Vector2.zero;
                for (int j = i - r; j <= i + r; j++)
                    sum += _climbRaw[j];
                _climbPath.Add(sum / (2 * r + 1));
            }
            _climbLength = 0f;
            for (int i = 1; i < n; i++)
                _climbLength += Vector2.Distance(_climbPath[i - 1], _climbPath[i]);
            return true;
        }

        /// <summary>
        /// Célula de planta junto ao chão por onde ela começa a subir: a mais perto da coluna da raiz (o desenho da planta
        /// nem sempre tem célula na própria coluna da raiz). <c>false</c> = nenhuma perto.
        /// </summary>
        bool CaterpillarPlantFoot(int rootX, out int footX, out int footY)
        {
            for (int dx = 0; dx <= CaterpillarFootSearch; dx++)
            for (int side = 0; side < (dx == 0 ? 1 : 2); side++)
            {
                int x = side == 0 ? rootX + dx : rootX - dx;
                if (x < 0 || x >= _grid.Width)
                    continue;
                int ground = _grid.GetSurfaceY(x) + 1;
                for (int y = ground; y < ground + 3; y++)
                {
                    if (_grid.InBounds(x, y) && CellMaterials.IsPlant(_grid.Get(x, y)))
                    {
                        footX = x;
                        footY = y;
                        return true;
                    }
                }
            }
            footX = rootX;
            footY = 0;
            return false;
        }

        const int CaterpillarFootSearch = 6;

        static readonly int[] ClimbDx = { 0, -1, 1, 0, -1, 1, -1, 1 };
        static readonly int[] ClimbDy = { 1, 0, 0, -1, 1, 1, -1, -1 };

        /// <summary>Ponto do caminho pela planta a <paramref name="along"/> células da raiz.</summary>
        Vector2 CaterpillarClimbPoint(float along)
        {
            for (int i = 1; i < _climbPath.Count; i++)
            {
                float length = Vector2.Distance(_climbPath[i - 1], _climbPath[i]);
                if (along <= length)
                    return length < 1e-5f ? _climbPath[i] : Vector2.Lerp(_climbPath[i - 1], _climbPath[i], along / length);
                along -= length;
            }
            return _climbPath[_climbPath.Count - 1];
        }

        /// <summary>Distância ao longo do caminho do ponto dele mais perto de <paramref name="p"/>, e quão longe <paramref name="p"/> está.</summary>
        float ProjectOnCaterpillarClimb(Vector2 p, out float off)
        {
            float best = float.MaxValue, bestAlong = 0f, walked = 0f;
            for (int i = 1; i < _climbPath.Count; i++)
            {
                Vector2 a = _climbPath[i - 1], b = _climbPath[i];
                Vector2 ab = b - a;
                float length = ab.magnitude;
                float t = length < 1e-5f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / (length * length));
                float d = Vector2.Distance(p, a + ab * t);
                if (d < best)
                {
                    best = d;
                    bestAlong = walked + t * length;
                }
                walked += length;
            }
            off = best;
            return bestAlong;
        }

        /// <summary>Avança a cabeça (o corpo segue pelo rastro) e corta o rastro velho.</summary>
        void PushCaterpillarHead(Caterpillar c, Vector2 head)
        {
            c.Crawled += Vector2.Distance(c.Head, head);
            c.Head = head;
            c.Trail.Add(head);
            // Na planta, guarda a subida inteira: é por ela que desce de ré.
            float keep = Caterpillar.Length + CaterpillarTrailSpare + c.ClimbLength * 1.5f, total = 0f;
            for (int i = c.Trail.Count - 1; i > 0; i--)
            {
                total += Vector2.Distance(c.Trail[i - 1], c.Trail[i]);
                if (total > keep)
                {
                    c.Trail.RemoveRange(0, i - 1);
                    break;
                }
            }
        }

        /// <summary>
        /// Desce da planta de cabeça para baixo (pedido do desenvolvedor em 2026-12-16; antes descia de ré): no começo vira para
        /// o lado de <paramref name="targetX"/> (o corpo passa para a outra face da folha) e a cabeça refaz a subida ao
        /// contrário, guardada do rastro em <see cref="Caterpillar.Descent"/>; o corpo vem atrás numa curva em U em volta da
        /// folha. <c>true</c> = no chão (ou não estava na planta).
        /// </summary>
        bool DescendCaterpillar(Caterpillar c, float targetX, float step)
        {
            if (c.ClimbPlant < 0)
                return true;
            if (c.Descent.Count == 0)
            {
                for (int i = c.Trail.Count - 2; i >= 0; i--)
                {
                    Vector2 p = c.Trail[i];
                    c.Descent.Add(p);
                    if (p.y <= GroundLine(p.x) + 0.05f)
                        break;
                }
                c.DescentIndex = 0;
                c.Direction = targetX >= c.Head.x ? 1 : -1;
            }
            float left = step;
            while (left > 1e-5f && c.DescentIndex < c.Descent.Count)
            {
                Vector2 target = c.Descent[c.DescentIndex];
                float d = Vector2.Distance(c.Head, target);
                if (d <= left)
                {
                    if (d > 1e-5f)
                        PushCaterpillarHead(c, target);
                    left -= d;
                    c.DescentIndex++;
                }
                else
                {
                    PushCaterpillarHead(c, Vector2.MoveTowards(c.Head, target, left));
                    left = 0f;
                }
            }
            if (c.DescentIndex < c.Descent.Count)
                return false;
            c.Descent.Clear();
            c.DescentIndex = 0;
            c.ClimbPlant = -1;
            c.ClimbLength = 0f;
            return true;
        }

        /// <summary>Recua a cabeça pelo próprio rastro (desce o caule de ré). <c>false</c> = rastro acabou.</summary>
        bool RetreatCaterpillarHead(Caterpillar c, float distance)
        {
            while (distance > 1e-5f)
            {
                if (c.Trail.Count < 2)
                    return false;
                Vector2 head = c.Trail[c.Trail.Count - 1], previous = c.Trail[c.Trail.Count - 2];
                float length = Vector2.Distance(head, previous);
                if (length <= distance)
                {
                    c.Trail.RemoveAt(c.Trail.Count - 1);
                    distance -= length;
                    c.Crawled += length;
                    c.Head = previous;
                    continue;
                }
                c.Head = head + (previous - head) / length * distance;
                c.Trail[c.Trail.Count - 1] = c.Head;
                c.Crawled += distance;
                distance = 0f;
            }
            return true;
        }

        /// <summary>Anda no chão até <paramref name="targetX"/>; virada para o outro lado, dá meia-volta ali mesmo. <c>true</c> = chegou.</summary>
        bool WalkCaterpillar(Caterpillar c, float targetX, float distance)
        {
            float dx = targetX - c.Head.x;
            if (Mathf.Abs(dx) < 1e-3f)
                return true;
            int side = dx > 0f ? 1 : -1;
            if (side != c.Direction)
            {
                c.Direction = side;
                LayCaterpillarOnGround(c, c.Head.x, forgetPlant: false);
            }
            float x = c.Head.x + side * Mathf.Min(distance, Mathf.Abs(dx));
            PushCaterpillarHead(c, new Vector2(x, GroundLine(x)));
            return Mathf.Abs(targetX - x) < 1e-3f;
        }

        /// <summary>
        /// A planta com folhas para comer mais perto de <paramref name="x"/> na área ativa e alcançável por chão seco, sem
        /// <paramref name="avoid"/> se houver outra. -1 = nenhuma.
        /// </summary>
        int NearestCaterpillarPlant(float x, int avoid)
        {
            if (_vegetation == null)
                return -1;
            RectInt area = _grid.Active;
            int best = -1, avoided = -1;
            float bestDistance = float.MaxValue;
            foreach (int rootX in _vegetation.Plants)
            {
                if (rootX < area.xMin || rootX >= area.xMax || !_vegetation.IsHarvestable(_grid, rootX, out _) ||
                    !CaterpillarDryPath(x, rootX + 0.5f))
                    continue;
                if (rootX == avoid)
                {
                    avoided = rootX;
                    continue;
                }
                float distance = Mathf.Abs(rootX + 0.5f - x);
                if (distance < bestDistance)
                {
                    best = rootX;
                    bestDistance = distance;
                }
            }
            return best >= 0 ? best : avoided;
        }

        /// <summary>A célula de planta que ela come agora: a da linha mais alta, a mais perto do caule.</summary>
        bool CaterpillarBite(int rootX, out int cellX, out int cellY)
        {
            cellX = cellY = 0;
            if (_vegetation == null || !_vegetation.TryGetHarvestRow(_grid, rootX, out int row, out int minX, out int maxX))
                return false;
            int best = int.MaxValue;
            for (int x = minX; x <= maxX; x++)
            {
                if (!VegetationSimulation.CanHarvest(_grid, x, row) || Mathf.Abs(x - rootX) >= best)
                    continue;
                best = Mathf.Abs(x - rootX);
                cellX = x;
                cellY = row;
            }
            return best != int.MaxValue;
        }

        /// <summary>Passo da lagarta: anda, sobe, come, recua pelo caule ou sai; depois as células do corpo e o campo da caça.</summary>
        void TickCaterpillar(float deltaTime)
        {
            Caterpillar c = Caterpillar;
            if (c == null)
            {
                _caterpillarHunt = false;
                _caterpillarCells.Clear();
                return;
            }
            c.HitTimer = Mathf.Max(0f, c.HitTimer - deltaTime);
            float speed = c.FleeTimer > 0f ? CaterpillarFleeSpeed : CaterpillarSpeed;
            c.FleeTimer = Mathf.Max(0f, c.FleeTimer - deltaTime);
            float step = speed * deltaTime;
            c.Eating = false;
            RectInt area = _grid.Active;

            if (!c.Leaving && c.PlantX >= 0 && !_vegetation.IsHarvestable(_grid, c.PlantX, out _))
                c.PlantX = -1;
            if (!c.Leaving && c.PlantX < 0)
            {
                c.PlantX = NearestCaterpillarPlant(c.Head.x, c.FledPlant);
                c.FledPlant = -1;
                if (c.PlantX < 0)
                    c.Leaving = true;
            }

            bool onGround = CaterpillarOnGround(c);
            if (c.Leaving)
            {
                // A borda mais perto, a não ser que só a outra tenha chão seco até ela.
                float left = area.xMin - Caterpillar.Length - 2f, right = area.xMax + Caterpillar.Length + 2f;
                bool nearLeft = c.Head.x - area.xMin < area.xMax - c.Head.x;
                float exit = nearLeft ? left : right, other = nearLeft ? right : left;
                if (!CaterpillarDryPath(c.Head.x, exit) && CaterpillarDryPath(c.Head.x, other))
                    exit = other;
                // Na planta, desce de cabeça para baixo antes de ir embora.
                if (DescendCaterpillar(c, exit, step))
                {
                    if (WalkCaterpillar(c, exit, step))
                    {
                        Caterpillar = null; // saiu: o relógio sorteia a próxima
                        _caterpillarHunt = false;
                        _caterpillarCells.Clear();
                        return;
                    }
                }
            }
            else
            {
                // Começou a subir (chegou à face do caule), segue subindo até largar a planta, mesmo que um passo caia
                // rente ao chão numa coluna mais alta: decidir pelo "no chão" a cada passo a fazia ir e voltar na base.
                if (c.ClimbPlant >= 0 && c.ClimbPlant != c.PlantX)
                {
                    // Na planta largada: desce de cabeça para baixo, virada para a próxima.
                    float next = c.PlantX >= 0 && CaterpillarPlantFoot(c.PlantX, out int nextX, out _) ? nextX + 0.5f : c.Head.x;
                    if (DescendCaterpillar(c, next, step) && !CaterpillarOnGround(c))
                        LayCaterpillarOnGround(c, c.Head.x, forgetPlant: false); // rastro curto demais: volta ao chão
                }
                else if (c.ClimbPlant < 0 && !onGround)
                {
                    // Sem subida em curso fora do chão (não deve acontecer): volta ao chão.
                    LayCaterpillarOnGround(c, c.Head.x, forgetPlant: false);
                }
                else if (c.ClimbPlant < 0)
                {
                    float foot = CaterpillarPlantFoot(c.PlantX, out int footX, out _) ? footX + 0.5f : c.PlantX + 0.5f;
                    if (WalkCaterpillar(c, foot, step))
                        c.ClimbPlant = c.PlantX;
                }
                else if (!CaterpillarBite(c.PlantX, out int bx, out int by) || !BuildCaterpillarClimbPath(c.PlantX, bx, by))
                {
                    c.PlantX = -1; // a ponta se soltou do caule: desce e escolhe de novo
                }
                else
                {
                    c.Descent.Clear(); // voltou para a mesma planta no meio da descida: sobe de novo
                    c.DescentIndex = 0;
                    // Sobe pelas células da planta (o caminho pela folha, da raiz à célula que come), com o corpo atrás pelo
                    // rastro. Fora do caminho (comeu a linha de cima, ou a ponta mudou de galho), recua pelo próprio rastro,
                    // que é a subida, até voltar a ele.
                    c.ClimbLength = _climbLength;
                    float along = ProjectOnCaterpillarClimb(c.Head, out float off);
                    if (off > CaterpillarPathSlack)
                    {
                        if (!RetreatCaterpillarHead(c, step))
                            PushCaterpillarHead(c, Vector2.MoveTowards(c.Head, CaterpillarClimbPoint(along), step));
                    }
                    else if (along < _climbLength - 1e-3f)
                    {
                        PushCaterpillarHead(c, CaterpillarClimbPoint(Mathf.Min(_climbLength, along + step)));
                    }
                    else
                    {
                        c.Eating = true;
                        c.EatTimer += deltaTime;
                        if (c.EatTimer >= CaterpillarEatSeconds)
                        {
                            c.EatTimer = 0f;
                            _grid.Set(bx, by, CellMaterial.Empty, 0);
                            VegetationSimulation.DropDisconnected(_grid, bx, by);
                            c.Eaten++;
                            PlantCellsEatenByCaterpillars++;
                            Emit(SfxId.Munch, bx, by);
                            if (c.Eaten >= CaterpillarMeal)
                            {
                                c.Leaving = true;
                                c.PlantX = -1;
                            }
                        }
                    }
                }
            }
            RefreshCaterpillarCells(c, deltaTime);
        }

        // ---------------------------------------------------------------- corpo, caça e dano

        /// <summary>Células cobertas pelo corpo (perto dos pés e no meio da altura de cada segmento) e o campo até elas.</summary>
        void RefreshCaterpillarCells(Caterpillar c, float deltaTime)
        {
            _caterpillarCells.Clear();
            _caterpillarCellSeen.Clear();
            RectInt area = _grid.Active;
            bool inside = false;
            for (int i = 0; i < Caterpillar.Segments; i++)
            {
                Vector2 p = c.SegmentPoint(i, out Vector2 tangent);
                Vector2 n = c.BodyNormal(tangent);
                for (int k = 0; k < 2; k++)
                {
                    Vector2 q = p + n * (0.5f + k * 1.2f);
                    int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y);
                    if (!_grid.InBounds(x, y) || !_caterpillarCellSeen.Add(_grid.ToIndex(x, y)))
                        continue;
                    _caterpillarCells.Add(new Vector2Int(x, y));
                    inside |= x >= area.xMin && x < area.xMax;
                }
            }
            _colonyHasWarrior = false;
            foreach (Ant ant in _ants)
            {
                if (AntRoles.IsWarrior(ant.Role))
                {
                    _colonyHasWarrior = true;
                    break;
                }
            }
            _caterpillarHunt = inside;
            if (!inside)
                return;
            _caterpillarFieldTimer -= deltaTime;
            if (_caterpillarFieldTimer > 0f && _caterpillarField != null)
                return;
            _caterpillarFieldTimer = CaterpillarFieldSeconds;
            _caterpillarSources.Clear();
            _preySourceSeen.Clear();
            foreach (Vector2Int cell in _caterpillarCells)
            {
                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int x = cell.x + dx, y = cell.y + dy;
                    if (_grid.InBounds(x, y) && _walkability.IsWalkable(x, y) && _preySourceSeen.Add(_grid.ToIndex(x, y)))
                        _caterpillarSources.Add(_grid.ToIndex(x, y));
                }
            }
            _caterpillarField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            if (_caterpillarSources.Count == 0)
                _caterpillarField.Invalidate();
            else
                _caterpillarField.Build(_walkability, _caterpillarSources);
        }

        /// <summary>Célula do corpo a até <paramref name="reach"/> (xadrez) de (<paramref name="x"/>, <paramref name="y"/>), a mais perto.</summary>
        bool CaterpillarCellNear(int x, int y, int reach, out Vector2Int cell)
        {
            cell = default;
            int best = int.MaxValue;
            foreach (Vector2Int c in _caterpillarCells)
            {
                int d = Mathf.Max(Mathf.Abs(c.x - x), Mathf.Abs(c.y - y));
                if (d > reach || d >= best)
                    continue;
                best = d;
                cell = c;
            }
            return best != int.MaxValue;
        }

        /// <summary>
        /// A lagarta chama esta formiga para a caça: o soldado e a cuspideira que têm caminho até ela; sem nenhum na colônia, a
        /// cortadeira encostada nela.
        /// </summary>
        bool CaterpillarCalls(Ant ant)
        {
            if (!_caterpillarHunt || Caterpillar == null)
                return false;
            if (AntRoles.IsWarrior(ant.Role))
                return _caterpillarField != null && _caterpillarField.Get(ant.X, ant.Y) != FlowField.Unreachable;
            return ant.Role == AntRole.Cutter && !_colonyHasWarrior &&
                   CaterpillarCellNear(ant.X, ant.Y, RaidSettings.AttackReach, out _);
        }

        /// <summary>
        /// Caça à lagarta (sem cupim no chão): a cuspideira cospe no corpo à vista; quem encosta morde com o dano e o ritmo da
        /// mordida no cupim; o resto desce o campo até ela. A cortadeira só morde o que está ao alcance.
        /// </summary>
        void FightCaterpillar(Ant ant)
        {
            ant.CombatTarget = null;
            if (AntRoles.Spits(ant.Role) && TrySpitAtCaterpillar(ant))
                return;
            if (CaterpillarCellNear(ant.X, ant.Y, RaidSettings.AttackReach, out Vector2Int cell))
            {
                ant.Biting = true;
                ant.DigX = cell.x;
                ant.DigY = cell.y;
                if (cell.x != ant.X)
                    ant.FacingX = cell.x > ant.X ? 1 : -1;
                float dealt = DamageOf(ant.Role) * WeaponFactor(ant) * RaidSettings.AttackSeconds;
                HitCaterpillar(dealt, new Vector2(cell.x + 0.5f, cell.y + 0.5f));
                if (ant.Weapon != CellMaterial.Empty)
                    StealLife(ant, dealt);
                ant.Cooldown = RaidSettings.AttackSeconds;
                return;
            }
            if (!AntRoles.IsWarrior(ant.Role))
            {
                ant.State = AntState.Idle;
                return;
            }
            int d = _caterpillarField != null ? _caterpillarField.Get(ant.X, ant.Y) : FlowField.Unreachable;
            if (d != FlowField.Unreachable && d > 0 && StepDownhill(ant, _caterpillarField))
                return;
            // Na origem de um campo feito antes de ela andar mais: segue a pé até a célula mais perto.
            if (CaterpillarCellNear(ant.X, ant.Y, int.MaxValue, out Vector2Int near) &&
                StepTowardsCell(ant, near.x, near.y, keepQueenRoom: false))
                return;
            Hold(ant);
        }

        /// <summary>Cospe na célula do corpo mais perto, dentro do alcance e à vista. <c>false</c> = nenhuma.</summary>
        bool TrySpitAtCaterpillar(Ant ant)
        {
            int range = SpitRange, best = int.MaxValue;
            Vector2Int target = default;
            foreach (Vector2Int c in _caterpillarCells)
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
                                    WeaponFactor(ant) * Effects.SpitDamageFactor * Effects.GlobalDamageFactor, atCaterpillar: true)
                       { ArmedShooter = ant.Weapon != CellMaterial.Empty ? ant : null });
            ant.Cooldown = RaidSettings.SpitSeconds * Effects.SpitTimeFactor;
            return true;
        }

        /// <summary>Clique do dedo na lagarta (a até <see cref="RaidSettings.FingerReach"/> do corpo): o dano do dedo no cupim.</summary>
        public bool HitCaterpillarAt(int x, int y)
        {
            if (Caterpillar == null || !CaterpillarCellNear(x, y, RaidSettings.FingerReach, out _))
                return false;
            HitCaterpillar(FingerDamage, new Vector2(x + 0.5f, y + 0.5f));
            return true;
        }

        /// <summary>Dano na lagarta: ela corre e larga a planta pela próxima; a vida em zero a mata.</summary>
        void HitCaterpillar(float damage, Vector2 at)
        {
            Caterpillar c = Caterpillar;
            if (c == null || c.Health <= 0f)
                return;
            c.Health -= damage;
            c.HitTimer = CaterpillarHitFlashSeconds;
            c.FleeTimer = CaterpillarFleeSeconds;
            if (!c.Leaving && c.PlantX >= 0)
            {
                c.FledPlant = c.PlantX;
                c.PlantX = -1;
            }
            int x = Mathf.FloorToInt(at.x), y = Mathf.FloorToInt(at.y);
            bool killed = c.Health <= 0f;
            EmitDamage(x, y, damage, toAnt: false, killed: killed);
            Emit(killed ? SfxId.TermiteKilled : SfxId.TermiteHit, x, y);
            EmitFx(killed ? FxId.TermiteKilled : FxId.TermiteHit, x, y);
            if (killed)
                KillCaterpillar();
        }

        /// <summary>Morte: o corpo fica deitado no chão onde ela estava (<see cref="LayCaterpillarCorpse"/>).</summary>
        void KillCaterpillar()
        {
            Caterpillar c = Caterpillar;
            Caterpillar = null;
            _caterpillarHunt = false;
            _caterpillarCells.Clear();
            CaterpillarsKilled++;
            LayCaterpillarCorpse(c.Head.x, c.Direction);
        }

        /// <summary>
        /// Deita uma lagarta morta reta da cabeça (<paramref name="headX"/>, virada para <paramref name="direction"/>) para trás,
        /// com os segmentos a cada <see cref="Caterpillar.SegmentStep"/> como viva, sobre o terreno e dentro da área ativa; o
        /// corpo é recortado em blocos (<see cref="LayPreyCorpse"/>). Na planta, deita a partir da coluna onde a cabeça estava.
        /// Usado também pelo cheat F7.
        /// </summary>
        public PreyCorpse LayCaterpillarCorpse(float headX, int direction)
        {
            RectInt area = _grid.Active;
            int dir = direction >= 0 ? 1 : -1;
            float tailX = headX - dir * Caterpillar.Length;
            float shift = Mathf.Max(0f, area.xMin - Mathf.Min(headX, tailX)) - Mathf.Max(0f, Mathf.Max(headX, tailX) + 1f - area.xMax);
            var cells = new List<Vector2Int>(Caterpillar.Segments);
            for (int i = 0; i < Caterpillar.Segments; i++)
            {
                float x = headX + shift - dir * (Caterpillar.Segments - 1 - i) * Caterpillar.SegmentStep;
                int column = Mathf.Clamp(Mathf.FloorToInt(x), area.xMin, area.xMax - 1);
                cells.Add(new Vector2Int(column, Mathf.Min(_grid.Height - 1, TerrainTop(column) + 1)));
            }
            return LayPreyCorpse(PreyKind.Caterpillar, cells, CaterpillarBlockValue, dir);
        }
    }
}
