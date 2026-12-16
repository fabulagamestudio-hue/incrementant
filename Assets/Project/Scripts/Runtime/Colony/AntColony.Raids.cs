using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using System.Collections.Generic;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Ataques de cupins (pedido do desenvolvedor em 2026-10-18). Depois de a colônia chegar a <see cref="RaidSettings.MinAnts"/>
    /// formigas, a cada 1 a 5 minutos vem um alerta e, no fim dele, um bando de cupins (40% das formigas) desce voando em
    /// pontos sorteados do mapa, perde as asas e vai ao formigueiro: destrói as crias, depois os canteiros, depois duas
    /// camadas de parede em volta dos setores (menos a sala da rainha) e sai pelas laterais do mapa. Enquanto há cupim no
    /// chão, as formigas largam o trabalho e vão mordê-los. O cupim morto vira um corpo que as formigas desmembram em folhas
    /// (para os canteiros) e restos (para a área de resíduos, ver <c>AntColony.Waste</c>). Depois do primeiro ataque, o
    /// soldado e a área de resíduos ficam liberados. Cupins vivos e o ataque em curso não vão para o save; os corpos vão
    /// (<c>AntColony.Corpses</c>, pedido do desenvolvedor em 2026-10-26).
    /// </summary>
    public sealed partial class AntColony
    {
        readonly List<Termite> _termites = new List<Termite>();
        readonly List<SpitShot> _spits = new List<SpitShot>();
        // Índices espaciais das buscas de alcance (sem eles, cada cupim varria todas as formigas e cada formiga em combate
        // todos os cupins: ~50 ms por frame com 500 cupins e 1300 formigas, print de 2026-10-20). Valem só enquanto o lado
        // indexado está parado: os cupins durante a rainha e as formigas, as formigas durante UpdateTermites.
        readonly PointIndex _termiteIndex = new PointIndex();
        readonly PointIndex _antIndex = new PointIndex();
        readonly List<int> _raidSources = new List<int>();
        readonly HashSet<int> _raidSourceSeen = new HashSet<int>();
        readonly HashSet<int> _wallTargets = new HashSet<int>();
        readonly List<int> _wallStale = new List<int>();
        // Criados só no primeiro uso: cada campo custa memória do tamanho da grade.
        FlowField _raidField;
        FlowField _combatField;
        // Até o bicho-pau enquanto há cupim no chão (o campo do combate aponta para os cupins): quem não caça cupim vai a ele.
        FlowField _stickInsectField;
        System.Random _raidRng;
        float _raidTimer;
        bool _forcedRaid;
        float _stallTimer;
        float _leaveTimer;
        bool _raidDirty;
        // Algum cupim avançou no passo anterior (voando, pousando, descendo o campo do objetivo, destruindo ou lutando).
        bool _raidProgress;
        bool _raidFieldsIdle = true;
        int _groundTermites;
        // Cupins vivos já dentro do formigueiro (abaixo da superfície): todas as formigas vão atrás deles.
        int _nestIntruders;
        int _corpsePieces;
        int _dismemberers;
        // Cupins vivos no ataque (voando, no chão ou indo embora): os postos de guarda esperam enquanto houver algum.
        int _liveTermites;
        // Existe cupim elegível ainda sem o teto de atacantes: os já saturados são ignorados pelas caçadoras (KI-041).
        bool _freeTermiteExists;
        // Quais cupins estão no teto de atacantes mudou: o campo do combate precisa de outras origens.
        int _saturationSignature;
        // Prontidão (SPT e KPT, 2026-10-26; substitui o M2 e o KI-030): no aviso e no ataque, o soldado e a cuspideira esperam no
        // posto de vigia pintado da classe. Índice = GuardPosts (1 soldado, 2 cuspideira); o 0 fica sem uso.
        readonly bool[] _postingActive = new bool[PixelGrid.GuardPostKinds];
        readonly bool[] _postTriggered = new bool[PixelGrid.GuardPostKinds];
        readonly int[] _postMinX = new int[PixelGrid.GuardPostKinds];
        readonly int[] _postMaxX = new int[PixelGrid.GuardPostKinds];
        readonly int[] _postMinY = new int[PixelGrid.GuardPostKinds];
        readonly int[] _postMaxY = new int[PixelGrid.GuardPostKinds];
        // Lugares já dados em cada posto: a próxima guerreira recebe o seguinte de uma sequência que espalha por igual
        // (proporção áurea sobre os lugares em ordem de X), em vez de um sorteio que juntava várias no mesmo trecho.
        readonly int[] _postSlotCounter = new int[PixelGrid.GuardPostKinds];
        // Caminho até o lugar quando o passo direto trava (degrau, buraco): busca em largura no entorno do posto.
        int[] _guardPathDist = new int[0];
        readonly Queue<int> _guardPathQueue = new Queue<int>();
        const int GuardPathMargin = 8;
        // Células caminháveis de cada posto: a origem do campo e os lugares onde cada formiga espera (espalhadas, não na borda).
        readonly List<int>[] _postSpots = { null, new List<int>(), new List<int>() };
        readonly FlowField[] _postFields = new FlowField[PixelGrid.GuardPostKinds];
        bool _postFieldsIdle = true;

        /// <summary>Números do ataque e do combate. <see cref="AntFarmGame"/> passa os do Inspector.</summary>
        public RaidSettings RaidSettings { get; set; } = new RaidSettings();

        /// <summary>
        /// Os ataques acontecem (o jogo liga; desligado nos testes que não tratam deles, para não mudar o resto da simulação).
        /// </summary>
        public bool RaidsEnabled { get; set; }

        /// <summary>A colônia já chegou ao mínimo de formigas: o relógio dos ataques corre (vai para o save).</summary>
        public bool RaidsUnlocked { get; private set; }

        /// <summary>Ataques que terminaram (todos os cupins mortos ou idos). O primeiro libera o soldado.</summary>
        public int RaidsSurvived { get; private set; }

        /// <summary>O pincel da área de resíduos (restos em folhas) está liberado: desde o documento 49, a câmara RF na árvore, não o primeiro ataque.</summary>
        public bool WasteUnlocked => RoomUnlocked(PaintRoom.Waste);

        public RaidState RaidState { get; private set; }

        /// <summary>Como a rainha trata os cupins ao alcance (vai para o save).</summary>
        public QueenStance QueenStance { get; set; }

        /// <summary>
        /// A rainha morreu sem formigas bastantes para o sacrifício que a traz de volta (<c>AntColony.QueenRevival</c>), ou elas
        /// acabaram no meio dele: a simulação para (não vai para o save).
        /// </summary>
        public bool GameOver { get; private set; }

        float _queenBiteTimer;

        /// <summary>O que os cupins destroem agora.</summary>
        public RaidObjective RaidObjective { get; private set; }

        /// <summary>
        /// Multiplicador de velocidade do jogo (1, 3, 8), posto pelo <see cref="AntFarm.AntFarmGame"/>. O relógio entre ataques
        /// (<see cref="RaidSettings.MinIntervalMinutes"/>) corre em minutos de jogo, em tempo real a 1x: cada tick desconta
        /// <c>deltaTime / GameSpeed</c>, então 3x e 8x não encurtam o intervalo.
        /// </summary>
        public float GameSpeed { get; set; } = 1f;

        /// <summary>No alerta, segundos até os cupins chegarem; sem ataque, até o próximo alerta (se os ataques já começaram).</summary>
        public float SecondsToNextRaid => _raidTimer;

        /// <summary>Chuva forte no mapa (o jogo atualiza a cada passo): mata os cupins vivos e segura os ataques novos.</summary>
        public bool Raining { get; set; }

        /// <summary>O alerta zerou mas os cupins esperam a chuva passar (ataque forçado pelo F4 não espera).</summary>
        public bool RaidHeldByStorm => RaidState == RaidState.Warning && _raidTimer <= 0f && Raining && !_forcedRaid;

        /// <summary>Cupins do ataque em curso, vivos e mortos (corpos).</summary>
        public IReadOnlyList<Termite> Termites => _termites;

        /// <summary>Cuspes das cuspideiras ainda no ar (desenho; não vão para o save).</summary>
        public IReadOnlyList<SpitShot> Spits => _spits;

        /// <summary>Cupins vivos (voando ou no chão).</summary>
        public int LiveTermites
        {
            get
            {
                int n = 0;
                foreach (Termite t in _termites)
                    n += t.Alive ? 1 : 0;
                return n;
            }
        }

        /// <summary>Teto de cupins por formiga para o próximo ataque (cresce a cada ataque que termina).</summary>
        public float TermiteCap => RaidSettings.TermiteCap(RaidsSurvived);

        /// <summary>Cupins por formiga sorteados no último ataque (0 = nenhum ainda; não vai para o save).</summary>
        public float LastRaidShare { get; private set; }

        public int TermitesKilled { get; private set; }
        public int TermitesEscaped { get; private set; }
        public int AntsKilledInCombat { get; private set; }
        public int BroodDestroyed { get; private set; }
        public int BedsDestroyed { get; private set; }
        public int WallsDestroyed { get; private set; }

        /// <summary>Células de terra que os cupins cavaram para chegar a um objetivo sem caminho livre.</summary>
        public int TunnelCellsDug { get; private set; }

        /// <summary>Células de parede que ainda faltam derrubar na etapa das paredes (diagnóstico e testes).</summary>
        public int WallTargetsLeft => _wallTargets.Count;

        /// <summary>Blocos dentro da área pintada dos setores que ainda faltam derrubar (diagnóstico e testes).</summary>
        public int SectorTargetsLeft => _sectorTargets.Count;

        /// <summary>Blocos de dentro dos setores que os cupins derrubaram.</summary>
        public int SectorCellsDestroyed { get; private set; }

        readonly HashSet<int> _sectorTargets = new HashSet<int>();
        bool _sectorsCollected;

        /// <summary>Restaura o estado dos ataques de um save (o ataque em curso não é salvo: volta sem cupins).</summary>
        public void RestoreRaids(bool raidsUnlocked, int raidsSurvived, float secondsToNextRaid)
        {
            RaidsUnlocked = raidsUnlocked;
            RaidsSurvived = Mathf.Max(0, raidsSurvived);
            Tree.SoldiersAvailable = RaidsSurvived > 0;
            _raidTimer = Mathf.Max(0f, secondsToNextRaid);
            _termites.Clear();
            _corpseCells.Clear();
            _spits.Clear();
            RaidState = RaidState.Calm;
            _raidDirty = true;
        }

        /// <summary>
        /// Começa um ataque agora, mesmo antes do mínimo de formigas (cheat F4 e testes). Sem
        /// <paramref name="skipWarning"/>, passa pelo alerta antes.
        /// </summary>
        public void ForceRaid(bool skipWarning = false)
        {
            if (RaidState == RaidState.Active)
                return;
            if (skipWarning)
            {
                LaunchRaid();
                return;
            }
            RaidState = RaidState.Warning;
            _raidTimer = RaidSettings.WarningSeconds + Effects.WarningBonusSeconds;
            _forcedRaid = true;
            Emit(SfxId.RaidWarning);
        }

        /// <summary>Um cupim já pousado na célula (testes e depuração). Abre um ataque se não houver um.</summary>
        public Termite SpawnTermite(int x, int y)
        {
            if (RaidState != RaidState.Active)
                BeginRaid();
            Termite t = NewTermite(x, y);
            t.Phase = TermitePhase.Raiding;
            _termites.Add(t);
            return t;
        }

        System.Random RaidRng => _raidRng ??= new System.Random(_seed ^ 0x5EED7E);

        float RollRaidInterval() =>
            Mathf.Lerp(RaidSettings.MinIntervalSeconds, RaidSettings.MaxIntervalSeconds, (float)RaidRng.NextDouble())
            * Menu.GameDifficultyScales.ThreatInterval(Difficulty);

        // ---------------------------------------------------------------- relógio e chegada

        /// <summary>Relógio do próximo ataque, alerta, voo e pouso. Roda no começo do Tick.</summary>
        void TickRaids(float deltaTime)
        {
            if (Raining)
                DrownTermites();

            // Cupim não ataca na chuva forte: o alerta e a chegada esperam o tempo abrir (ataque forçado pelo F4 não espera).
            // O bicho-pau tem relógio próprio (TickStickInsectClock) e não liga para a chuva.
            bool stormHold = Raining && !_forcedRaid;

            if (RaidsEnabled && !RaidsUnlocked && _ants.Count >= RaidSettings.MinAnts)
            {
                RaidsUnlocked = true;
                // Um ataque forçado (F4) já pode estar no alerta: o relógio dele não é trocado pelo do próximo.
                if (RaidState == RaidState.Calm)
                    _raidTimer = RollRaidInterval();
            }

            // Colônia abaixo do mínimo de formigas não é atacada: o relógio e o alerta param até ela voltar ao mínimo
            // (um ataque forçado pelo F4 ignora isso).
            bool belowMinimum = _ants.Count < RaidSettings.MinAnts;

            switch (RaidState)
            {
                case RaidState.Calm:
                    // O bicho-pau atravessando não segura mais os cupins (pedido do desenvolvedor em 2026-12-06: a travessia
                    // é longa e travava os ataques); cada um tem o seu relógio.
                    // Com a rainha morta (à espera do sacrifício), o relógio para: nenhum ataque novo até ela voltar.
                    if (!RaidsEnabled || !RaidsUnlocked || belowMinimum || QueenDown)
                        break;
                    _raidTimer -= deltaTime / Mathf.Max(1f, GameSpeed);
                    if (_raidTimer <= 0f && !stormHold)
                    {
                        RaidState = RaidState.Warning;
                        _raidTimer = RaidSettings.WarningSeconds + Effects.WarningBonusSeconds;
                        _forcedRaid = false;
                        Emit(SfxId.RaidWarning);
                    }
                    break;
                case RaidState.Warning:
                    if (belowMinimum && !_forcedRaid)
                        break;
                    _raidTimer = Mathf.Max(0f, _raidTimer - deltaTime);
                    if (_raidTimer <= 0f && !stormHold)
                        LaunchRaid();
                    break;
                case RaidState.Active:
                    TickActiveRaid(deltaTime);
                    break;
            }

            _tunnelPlansThisTick = 0;
            _groundTermites = 0;
            int intruders = 0;
            foreach (Termite t in _termites)
            {
                if (!t.OnGround)
                    continue;
                _groundTermites++;
                intruders += IsInsideNest(t) ? 1 : 0;
            }
            if ((intruders > 0) != (_nestIntruders > 0))
                _raidDirty = true; // o campo do combate muda de alvos (só os de dentro, ou todos)
            _nestIntruders = intruders;
            _liveTermites = LiveTermites;
            RecountAttackers();
            RefreshGuardPosts();
        }

        bool IsSaturated(Termite t)
        {
            int cap = RaidSettings.MaxAttackersPerTermite;
            return cap > 0 && t.Attackers >= cap;
        }

        /// <summary>Quem está mordendo cada cupim neste momento (KI-041): as caçadoras escolhem alvos com vaga.</summary>
        void RecountAttackers()
        {
            _freeTermiteExists = false;
            if (_groundTermites == 0)
            {
                _saturationSignature = 0;
                return;
            }
            foreach (Termite t in _termites)
                t.Attackers = 0;
            foreach (Ant ant in _ants)
            {
                Termite target = ant.CombatTarget;
                // A cuspideira não ocupa vaga de mordida (CombatTarget fica nulo enquanto cospe).
                if (ant.State == AntState.Fighting && ant.Biting && target != null && target.OnGround)
                    target.Attackers++;
            }
            int signature = 17;
            foreach (Termite t in _termites)
            {
                if (!t.OnGround || _nestIntruders > 0 && !IsInsideNest(t))
                    continue;
                bool saturated = IsSaturated(t);
                _freeTermiteExists |= !saturated;
                signature = signature * 31 + (saturated ? 2 : 1);
            }
            if (signature != _saturationSignature)
            {
                _saturationSignature = signature;
                _raidDirty = true; // o campo do combate muda de origens (só os cupins com vaga)
            }
        }

        /// <summary>
        /// Prontidão (2026-10-26): com a câmara da classe (SPT, KPT) e o posto de vigia pintado, no aviso e enquanto há cupim vivo
        /// e nenhum dentro do ninho, a classe larga o trabalho e espera no posto. O posto é liberado quando um cupim no chão fica
        /// a <see cref="RaidSettings.GuardRange"/> células em X da área pintada; cupim dentro do ninho desliga tudo.
        /// </summary>
        void RefreshGuardPosts()
        {
            StickInsect insect = StickInsect;
            // O bicho-pau também chama a prontidão (pedido do desenvolvedor em 2026-12-16): do alerta dele até o cerco começar.
            bool stickComing = StickInsectWarning || insect != null && !insect.Provoked;
            bool raid = _nestIntruders == 0 &&
                        (RaidState == RaidState.Warning || RaidState == RaidState.Active && _liveTermites > 0 || stickComing);
            for (byte kind = GuardPosts.Soldier; kind <= GuardPosts.Spitter; kind++)
            {
                bool ready = kind == GuardPosts.Soldier ? Effects.SoldierReadiness : Effects.SpitterReadiness;
                bool wanted = raid && ready && _grid.GuardPostCount(kind) > 0;
                if (wanted && !_postingActive[kind])
                    _raidDirty = true; // o campo do posto só existe enquanto a prontidão vale
                _postingActive[kind] = wanted;
                _postTriggered[kind] = false;
                if (!wanted || _postSpots[kind].Count == 0)
                    continue;
                int range = RaidSettings.GuardRange;
                // Bicho-pau na área a GuardRange células em X do posto (ou já no cerco): o posto é liberado e elas o atacam
                // antes de ele chegar ao ponto de onde cava.
                if (insect != null && _stickInsectEngaged)
                {
                    float half = RaidSettings.StickInsectSize.x * 0.5f;
                    if (insect.Provoked || insect.X + half >= _postMinX[kind] - range && insect.X - half <= _postMaxX[kind] + range)
                    {
                        _postTriggered[kind] = true;
                        continue;
                    }
                }
                foreach (Termite t in _termites)
                {
                    if (t.OnGround && t.X >= _postMinX[kind] - range && t.X <= _postMaxX[kind] + range)
                    {
                        _postTriggered[kind] = true;
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Faixa em X que o posto de vigia do tipo <paramref name="kind"/> vigia: de todas as áreas pintadas dele, da primeira à
        /// última coluna, mais <see cref="RaidSettings.GuardRange"/> de cada lado (o gatilho de <see cref="RefreshGuardPosts"/>).
        /// <c>false</c> sem posto pintado. Varre a grade: chame só quando a ficha do posto pede.
        /// </summary>
        public bool TryGetGuardSight(byte kind, out int minX, out int maxX)
        {
            minX = int.MaxValue;
            maxX = int.MinValue;
            for (int cy = 0; cy < _grid.ChunkRows; cy++)
            for (int cx = 0; cx < _grid.ChunkColumns; cx++)
            {
                if (_grid.GetChunkGuardPostCount(cx, cy) == 0)
                    continue;
                int x0 = cx << PixelGrid.ChunkShift, y0 = cy << PixelGrid.ChunkShift;
                int x1 = Mathf.Min(_grid.Width, x0 + PixelGrid.ChunkSize), y1 = Mathf.Min(_grid.Height, y0 + PixelGrid.ChunkSize);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    if (_grid.GetGuardPost(x, y) != kind)
                        continue;
                    minX = Mathf.Min(minX, x);
                    maxX = Mathf.Max(maxX, x);
                }
            }
            if (minX > maxX)
                return false;
            minX -= RaidSettings.GuardRange;
            maxX += RaidSettings.GuardRange;
            return true;
        }

        /// <summary>A prontidão vale agora para o papel (soldado ou cuspideira com a câmara, o posto pintado e o ataque vindo).</summary>
        bool PostingFor(AntRole role)
        {
            byte kind = GuardPosts.Of(role);
            return kind != GuardPosts.None && _postingActive[kind];
        }

        /// <summary>
        /// Campos dos postos de vigia: as células caminháveis de cada área pintada, só enquanto a prontidão da classe vale. Na
        /// mesma varredura, a faixa em X de cada área (gatilho da liberação).
        /// </summary>
        void BuildPostFields()
        {
            bool any = false;
            for (byte kind = GuardPosts.Soldier; kind <= GuardPosts.Spitter; kind++)
            {
                List<int> spots = _postSpots[kind];
                spots.Clear();
                if (!_postingActive[kind])
                    continue;
                any = true;
                _postMinX[kind] = int.MaxValue;
                _postMaxX[kind] = int.MinValue;
                _postMinY[kind] = int.MaxValue;
                _postMaxY[kind] = int.MinValue;
                for (int cy = 0; cy < _grid.ChunkRows; cy++)
                for (int cx = 0; cx < _grid.ChunkColumns; cx++)
                {
                    if (_grid.GetChunkGuardPostCount(cx, cy) == 0)
                        continue;
                    int x0 = cx << PixelGrid.ChunkShift, y0 = cy << PixelGrid.ChunkShift;
                    int x1 = Mathf.Min(_grid.Width, x0 + PixelGrid.ChunkSize), y1 = Mathf.Min(_grid.Height, y0 + PixelGrid.ChunkSize);
                    for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        if (_grid.GetGuardPost(x, y) != kind)
                            continue;
                        _postMinX[kind] = Mathf.Min(_postMinX[kind], x);
                        _postMaxX[kind] = Mathf.Max(_postMaxX[kind], x);
                        _postMinY[kind] = Mathf.Min(_postMinY[kind], y);
                        _postMaxY[kind] = Mathf.Max(_postMaxY[kind], y);
                        int i = _grid.ToIndex(x, y);
                        if (_walkability.IsWalkableAt(i))
                            spots.Add(i);
                    }
                }
                // Em ordem de X (depois Y): a sequência dos lugares (_postSlotCounter) espalha as guerreiras ao longo do posto.
                int width = _grid.Width;
                spots.Sort((a, b) => a % width != b % width ? a % width - b % width : a / width - b / width);
                _postFields[kind] ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_postFields[kind], spots);
            }
            if (any)
            {
                _postFieldsIdle = false;
                return;
            }
            if (_postFieldsIdle)
                return;
            foreach (FlowField field in _postFields)
                field?.Invalidate();
            _postFieldsIdle = true;
        }

        /// <summary>
        /// Velocidade por situação (KI-038): a carregadora com carga na mão (L+3) e o soldado em batalha (SVB, antes S+4), não a
        /// caminho do posto de vigia.
        /// </summary>
        float SituationalSpeedRate(Ant ant)
        {
            if (ant.Role == AntRole.Carrier)
                return IsLoaded(ant) ? Effects.CarrierLoadedSpeedRate : 1f;
            if (ant.Role == AntRole.Soldier)
                return ant.State == AntState.Fighting && !ant.OnGuard ? Effects.SoldierBattleSpeedRate : 1f;
            return 1f;
        }

        /// <summary>Leva algo na boca ou na mão: material, água, resíduo, terra de obra, ovo ou cria.</summary>
        static bool IsLoaded(Ant ant)
        {
            if (ant.CarriedCount > 0)
                return true;
            switch (ant.State)
            {
                case AntState.CarryingWater:
                case AntState.CarryingWaste:
                case AntState.CarryingEgg:
                case AntState.MovingBrood:
                case AntState.Hauling:
                case AntState.BringingSoil:
                case AntState.CarryingCorpse:
                case AntState.CarryingAntCorpse:
                case AntState.CarryingPreyPiece:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>O cupim está abaixo da superfície: invadiu o formigueiro (quem pousa ou anda por cima não conta).</summary>
        bool IsInsideNest(Termite t) => t.Y <= _grid.GetSurfaceY(t.X);

        void BeginRaid()
        {
            RaidState = RaidState.Active;
            _queenDiedThisRaid = false;
            Emit(SfxId.RaidStart);
            RaidObjective = RaidObjective.Brood;
            _stallTimer = 0f;
            _leaveTimer = 0f;
            _raidElapsed = 0f;
            _wallTargets.Clear();
            _wallsCollected = false;
            _sectorTargets.Clear();
            _sectorsCollected = false;
            _raidDirty = true;
        }

        float _raidElapsed;
        bool _wallsCollected;

        /// <summary>Os cupins aparecem no céu: um por <see cref="RaidSettings.TermitesPerAnt"/> formiga, em colunas sorteadas.</summary>
        void LaunchRaid()
        {
            BeginRaid();
            // Sorteio entre o mínimo (20%) e o teto, que cresce a cada ataque até 50% (KI-036, 2026-10-20).
            // Dificuldade (REQ-185): Fácil traz metade dos cupins, Difícil o dobro.
            float share = Mathf.Lerp(RaidSettings.TermitesPerAnt, TermiteCap, (float)RaidRng.NextDouble())
                * Menu.GameDifficultyScales.TermiteCount(Difficulty);
            LastRaidShare = share;
            int count = Mathf.Max(1, Mathf.CeilToInt(_ants.Count * share));
            for (int i = 0; i < count; i++)
            {
                if (!TryPickLanding(out int x, out int y))
                    continue;
                Termite t = NewTermite(x, y);
                t.Phase = TermitePhase.Flying;
                t.PhaseTimer = RaidSettings.FlightSeconds * (0.8f + 0.4f * (float)RaidRng.NextDouble());
                t.PhaseStart = SimulationTime;
                t.PhaseDuration = t.PhaseTimer;
                t.FlyFromX = x + RaidRng.Next(-24, 25);
                t.FlyFromY = y + RaidSettings.FlightHeight * (0.8f + 0.4f * (float)RaidRng.NextDouble());
                t.Body.FacingX = t.FlyFromX <= x ? 1 : -1;
                _termites.Add(t);
            }
            // Sem lugar para pousar (mapa todo de água?), o ataque termina sem cupins no próximo passo.
        }

        Termite NewTermite(int x, int y)
        {
            var t = new Termite { Health = RaidSettings.TermiteHealth, MaxHealth = RaidSettings.TermiteHealth };
            t.Body.X = x;
            t.Body.Y = y;
            t.Body.FacingX = 1;
            t.Body.SpeedOverride = RaidSettings.TermiteSpeed;
            SnapVisual(t.Body);
            t.Body.MoveStart = SimulationTime;
            return t;
        }

        /// <summary>
        /// Um ponto de pouso perto de uma entrada do formigueiro (pedido do desenvolvedor em 2026-10-26: antes a coluna era
        /// sorteada no mapa todo): até <see cref="RaidSettings.LandingSpread"/> células de cada lado de uma abertura sorteada
        /// (sem abertura, da entrada do mapa), fora das colunas da própria abertura. A célula é a primeira vazia, de cima para
        /// baixo, com algo sólido embaixo (chão, monte, planta, obra), sem água, caminhável e acima do solo original: pousar
        /// no fundo de um poço deixava cupins voando para dentro do formigueiro.
        /// </summary>
        bool TryPickLanding(out int x, out int y)
        {
            RectInt area = _grid.Active;
            int spread = RaidSettings.LandingSpread;
            for (int attempt = 0; attempt < 60; attempt++)
            {
                int openMin, openMax;
                if (_allOpenings.Count > 0)
                {
                    Vector2Int opening = _allOpenings[RaidRng.Next(_allOpenings.Count)];
                    openMin = opening.x;
                    openMax = opening.y;
                }
                else
                {
                    openMin = openMax = _layout.EntranceX;
                }
                // Um lado sorteado; a abertura e a folga dela ficam de fora.
                int offset = RaidRng.Next(OpeningClearance + 1, Mathf.Max(OpeningClearance + 2, spread + 1));
                x = RaidRng.Next(2) == 0 ? openMin - offset : openMax + offset;
                x = Mathf.Clamp(x, area.xMin + 3, Mathf.Max(area.xMin + 3, area.xMax - 4));
                if (IsOpenColumn(x, area))
                    continue;
                y = area.yMax - 1;
                while (y > area.yMin + 1 && !_grid.IsSolid(x, y - 1))
                    y--;
                if (y <= _grid.GetSurfaceY(x) || _grid.IsSolid(x, y) || _grid.HasWater(x, y) || !AntNavigation.IsWalkable(_grid, x, y))
                    continue;
                return true;
            }
            x = y = 0;
            return false;
        }

        void TickActiveRaid(float deltaTime)
        {
            _raidElapsed += deltaTime;
            if (RaidObjective == RaidObjective.Queen)
                _raidDirty = true; // a rainha anda: o campo segue o alvo
            foreach (Termite t in _termites)
            {
                if (t.Phase != TermitePhase.Flying && t.Phase != TermitePhase.Landing)
                    continue;
                _raidProgress = true; // ainda chegando: não é estar parado
                t.PhaseTimer -= deltaTime;
                if (t.PhaseTimer > 0f)
                    continue;
                if (t.Phase == TermitePhase.Flying)
                {
                    t.Phase = TermitePhase.Landing;
                    t.PhaseTimer = RaidSettings.LandingSeconds;
                    t.PhaseStart = SimulationTime;
                    t.PhaseDuration = t.PhaseTimer;
                }
                else
                {
                    t.Phase = RaidObjective == RaidObjective.Leave ? TermitePhase.Leaving : TermitePhase.Raiding;
                }
                _raidDirty = true;
            }

            if (RaidObjective == RaidObjective.Leave)
            {
                // Quem não acha a saída (preso num buraco) acaba indo embora voando.
                _leaveTimer += deltaTime;
                if (_leaveTimer > RaidSettings.StallSeconds)
                {
                    for (int i = _termites.Count - 1; i >= 0; i--)
                    {
                        // O pulgão preto não vai embora: fica até as formigas o matarem.
                        if (!_termites[i].Alive || _termites[i].Aphid)
                            continue;
                        Emit(SfxId.Escape, _termites[i].X, _termites[i].Y);
                        _termites.RemoveAt(i);
                        TermitesEscaped++;
                    }
                }
            }
            else
            {
                // O tempo sem progresso só corre quando nenhum cupim está chegando, andando rumo ao objetivo, destruindo ou
                // lutando: antes contava desde o começo do ataque, e cupins que pousavam longe viam o objetivo vencer no
                // caminho (iam embora sem tocar nas paredes; corrigido em 2026-10-18).
                if (_raidProgress)
                    _stallTimer = 0f;
                _raidProgress = false;
                _stallTimer += deltaTime;
                if (_stallTimer > RaidSettings.StallSeconds)
                    AdvanceObjective();
                if (_raidElapsed > RaidSettings.MaxRaidSeconds)
                    SetObjective(RaidObjective.Leave);
            }

            if (LiveTermites == 0)
                EndRaid();
        }

        /// <summary>Todos os cupins morreram ou foram embora: conta o ataque e sorteia o próximo. Os corpos ficam.</summary>
        void EndRaid()
        {
            RaidState = RaidState.Calm;
            RaidsSurvived++;
            CountRaidOutcome();
            Emit(SfxId.RaidEnd);
            Tree.SoldiersAvailable = true;
            _raidTimer = RollRaidInterval();
            _raidDirty = true;
        }

        void AdvanceObjective()
        {
            if (RaidObjective < RaidObjective.Leave)
                SetObjective(RaidObjective + 1);
        }

        void SetObjective(RaidObjective objective)
        {
            RaidObjective = objective;
            _stallTimer = 0f;
            _leaveTimer = 0f;
            _raidDirty = true;
            foreach (Termite t in _termites)
            {
                t.WorkCell = -1;
                t.WorkBrood = -1;
                t.DiggingPath = false;
                StopTunnel(t);
                if (objective == RaidObjective.Leave && t.Phase == TermitePhase.Raiding && !t.Aphid)
                    t.Phase = TermitePhase.Leaving;
            }
        }

        // ---------------------------------------------------------------- cupins

        /// <summary>Movimento, mordidas e destruição dos cupins no chão; tira as formigas mortas em combate. Depois das formigas.</summary>
        void UpdateTermites(float deltaTime)
        {
            TickSpits(deltaTime);
            IndexAnts();
            for (int i = _termites.Count - 1; i >= 0; i--)
            {
                Termite t = _termites[i];
                switch (t.Phase)
                {
                    case TermitePhase.Raiding:
                    case TermitePhase.Leaving:
                        if (UpdateTermite(t, deltaTime))
                        {
                            _termites.RemoveAt(i);
                            TermitesEscaped++;
                            _raidDirty = true;
                            Emit(SfxId.Escape, t.X, t.Y);
                        }
                        break;
                    case TermitePhase.Dead:
                        if (t.Placed)
                        {
                            if (UpdatePlacedCorpse(t, deltaTime))
                            {
                                _termites.RemoveAt(i);
                                _raidDirty = true;
                            }
                        }
                        else if (t.Carrier != null)
                        {
                            FollowCarrier(t);
                        }
                        else if (t.LeavesLeft + t.RemainsLeft <= 0)
                        {
                            _termites.RemoveAt(i);
                            _raidDirty = true;
                        }
                        else
                        {
                            UpdateCorpse(t);
                        }
                        break;
                }
            }
            _antIndex.Invalidate();
            UpdateQueenCombat(deltaTime);
            RemoveCasualties();
        }

        void IndexTermites()
        {
            _termiteIndex.Begin(_grid.Width, _grid.Height, _termites.Count);
            for (int i = 0; i < _termites.Count; i++)
                _termiteIndex.Set(i, _termites[i].X, _termites[i].Y);
            _termiteIndex.Finish();
        }

        void IndexAnts()
        {
            if (_groundTermites == 0)
                return; // sem cupim no chão ninguém procura formiga ao alcance
            _antIndex.Begin(_grid.Width, _grid.Height, _ants.Count);
            for (int i = 0; i < _ants.Count; i++)
                _antIndex.Set(i, _ants[i].X, _ants[i].Y);
            _antIndex.Finish();
        }

        /// <summary>
        /// A rainha morde o cupim ao alcance a cada <see cref="RaidSettings.AttackSeconds"/>, com o dano do soldado vezes
        /// <see cref="RaidSettings.QueenDamageFactor"/>. Ofensiva, morde qualquer um; defensiva, só quem a mordeu há pouco.
        /// </summary>
        void UpdateQueenCombat(float deltaTime)
        {
            _queenBiteTimer -= deltaTime;
            if (_groundTermites == 0 || _queenBiteTimer > 0f || QueenDown)
                return;
            bool provoked = SimulationTime - Queen.LastHitTime <= RaidSettings.AttackSeconds + 0.05f;
            if (QueenStance == QueenStance.Defensive && !provoked)
                return;
            Termite target = TermiteInReach(Queen.X, Queen.Y);
            if (target == null)
                return;
            _queenBiteTimer = RaidSettings.AttackSeconds;
            if (target.X != Queen.X)
                Queen.FacingX = target.X > Queen.X ? 1 : -1;
            HitTermite(target, DamageOf(AntRole.Soldier) * RaidSettings.QueenDamageFactor * RaidSettings.AttackSeconds);
        }

        /// <summary>Ao alcance de um cupim, fica mordendo; senão desce o campo do combate (só invasores). <c>false</c> = sem rota.</summary>
        bool HuntIntruder(Ant queen)
        {
            if (TermiteInReach(queen.X, queen.Y) != null)
            {
                Hold(queen);
                return true;
            }
            int d = _combatField != null ? _combatField.Get(queen.X, queen.Y) : FlowField.Unreachable;
            return d != FlowField.Unreachable && d > 0 && StepDownhill(queen, _combatField);
        }

        /// <summary>O dedo do jogador: fere o cupim vivo mais perto do clique. <c>false</c> se não havia nenhum ao alcance.</summary>
        public bool HitTermiteAt(int x, int y)
        {
            Termite t = TermiteInReach(x, y, RaidSettings.FingerReach);
            if (t == null)
                return false;
            HitTermite(t, FingerDamage);
            return true;
        }

        /// <summary>Um passo de um cupim vivo no chão. <c>true</c> = saiu do mapa.</summary>
        bool UpdateTermite(Termite t, float deltaTime)
        {
            if (t.Aphid)
            {
                UpdateBlackAphid(t, deltaTime);
                return false;
            }
            Ant body = t.Body;
            int x = body.X, y = body.Y;
            if (UpdateSupport(body, deltaTime))
            {
                _raidDirty |= body.X != x || body.Y != y;
                return false;
            }
            t.AttackTimer -= deltaTime;
            body.Cooldown -= deltaTime;

            // Formiga ao alcance: para e morde (a autodefesa das formigas faz o mesmo do outro lado).
            Ant victim = AntInReach(body.X, body.Y);
            if (victim == null && QueenInBiteReach(body.X, body.Y))
                victim = Queen;
            if (victim != null)
            {
                t.WorkCell = -1;
                t.WorkBrood = -1;
                body.State = AntState.Digging;
                body.DigX = victim.X;
                body.DigY = victim.Y;
                if (victim.X != body.X)
                    body.FacingX = victim.X > body.X ? 1 : -1;
                _raidProgress = true;
                if (t.AttackTimer <= 0f)
                {
                    t.AttackTimer = RaidSettings.AttackSeconds;
                    WoundAnt(victim, RaidSettings.TermiteDamage, t);
                }
                return false;
            }
            // Pulgão saudável ao alcance (pedido do desenvolvedor em 2026-10-22): a mordida o deixa preto e do lado dos cupins.
            Aphid prey = _aphids.Count > 0 ? AphidInReach(body.X, body.Y, RaidSettings.AttackReach) : null;
            if (prey != null)
            {
                t.WorkCell = -1;
                t.WorkBrood = -1;
                body.State = AntState.Digging;
                body.DigX = prey.X;
                body.DigY = prey.Y;
                if (prey.X != body.X)
                    body.FacingX = prey.X > body.X ? 1 : -1;
                _raidProgress = true;
                if (t.AttackTimer <= 0f)
                {
                    t.AttackTimer = RaidSettings.AttackSeconds;
                    CorruptAphid(prey);
                    _stallTimer = 0f;
                }
                return false;
            }
            if (body.Cooldown > 0f)
                return false;

            if (t.WorkCell >= 0)
            {
                _raidProgress = true;
                FinishDestroy(t);
                return false;
            }
            body.State = AntState.Idle;

            FlowField field = _raidField;
            int d = field != null ? field.Get(body.X, body.Y) : FlowField.Unreachable;
            if (t.Phase == TermitePhase.Leaving)
            {
                if (d == 0 && RaidObjective == RaidObjective.Leave)
                    return true;
                if (d != FlowField.Unreachable && d > 0 && StepDownhill(body, field))
                {
                    StopTunnel(t);
                    _raidDirty = true;
                }
                else
                {
                    TunnelStep(t);
                }
                return false;
            }

            if (d == 0 && RaidObjective == RaidObjective.Queen)
            {
                Hold(body); // encostado na rainha: a mordida acima já cuida dela
                return false;
            }
            if (d == 0)
            {
                if (TryStartDestroy(t))
                    _raidProgress = true;
                else
                    Hold(body);
                return false;
            }
            if (d != FlowField.Unreachable && StepDownhill(body, field))
            {
                StopTunnel(t);
                _raidDirty = true;
                _raidProgress = true;
                return false;
            }
            // Sem caminho livre até o objetivo: cava um (pedido do desenvolvedor em 2026-10-18).
            TunnelStep(t);
            return false;
        }

        void WanderTermite(Ant body)
        {
            Wander(body);
            _raidDirty = true;
        }

        /// <summary>O cupim morto cai se ficar sem apoio (não se agarra como as vivas).</summary>
        void UpdateCorpse(Termite t) => SettleBody(t.Body);

        /// <summary>Corpo parado (de cupim ou de formiga): sai de dentro do sólido e cai até ficar num ponto de apoio.</summary>
        void SettleBody(Ant body)
        {
            if (_grid.IsSolid(body.X, body.Y) && !AntNavigation.IsWalkable(_grid, body.X, body.Y))
                PushOutOfSolid(body);
            if (!AntNavigation.IsWalkable(_grid, body.X, body.Y) && !_grid.IsSolid(body.X, body.Y - 1) && _grid.InBounds(body.X, body.Y - 1))
            {
                BeginMove(body, 0.05f);
                body.Y--;
                _raidDirty = true;
            }
        }

        /// <summary>A formiga mais perto ao alcance da mordida (distância de xadrez), ou null.</summary>
        Ant AntInReach(int x, int y)
        {
            int reach = RaidSettings.AttackReach;
            int best = -1, bestDistance = int.MaxValue;
            if (!_antIndex.Valid)
            {
                for (int i = 0; i < _ants.Count; i++)
                    ConsiderAnt(i, x, y, reach, ref best, ref bestDistance);
                return best >= 0 ? _ants[best] : null;
            }
            _antIndex.Outside(out int from, out int to);
            for (int s = from; s < to; s++)
                ConsiderAnt(_antIndex.Item(s), x, y, reach, ref best, ref bestDistance);
            for (int row = y - reach; row <= y + reach; row++)
            {
                _antIndex.Row(row, x - reach, x + reach, out from, out to);
                // Na mesma célula todas estão à mesma distância e a primeira é a de menor índice: basta a primeira que conta.
                for (int s = from; s < to;)
                    s = ConsiderAnt(_antIndex.Item(s), x, y, reach, ref best, ref bestDistance) ? _antIndex.NextCell(s, to) : s + 1;
            }
            return best >= 0 ? _ants[best] : null;
        }

        /// <summary>
        /// A mais perto vence; no empate, a de menor índice (a mesma da varredura em ordem da lista). <c>false</c> = não
        /// conta (enterrada).
        /// </summary>
        bool ConsiderAnt(int i, int x, int y, int reach, ref int best, ref int bestDistance)
        {
            Ant ant = _ants[i];
            if (ant.Buried)
                return false; // presa na terra: fora do alcance das mordidas
            int distance = Mathf.Max(Mathf.Abs(ant.X - x), Mathf.Abs(ant.Y - y));
            if (distance > reach || distance > bestDistance || distance == bestDistance && i > best)
                return true;
            best = i;
            bestDistance = distance;
            return true;
        }

        /// <summary>O cupim vivo no chão mais perto ao alcance da mordida, ou null.</summary>
        Termite TermiteInReach(int x, int y) => TermiteInReach(x, y, RaidSettings.AttackReach);

        Termite TermiteInReach(int x, int y, int reach)
        {
            int best = -1, bestDistance = int.MaxValue;
            if (!_termiteIndex.Valid)
            {
                for (int i = 0; i < _termites.Count; i++)
                    ConsiderTermite(i, x, y, reach, ref best, ref bestDistance);
                return best >= 0 ? _termites[best] : null;
            }
            _termiteIndex.Outside(out int from, out int to);
            for (int s = from; s < to; s++)
                ConsiderTermite(_termiteIndex.Item(s), x, y, reach, ref best, ref bestDistance);
            for (int row = y - reach; row <= y + reach; row++)
            {
                _termiteIndex.Row(row, x - reach, x + reach, out from, out to);
                for (int s = from; s < to;)
                    s = ConsiderTermite(_termiteIndex.Item(s), x, y, reach, ref best, ref bestDistance) ? _termiteIndex.NextCell(s, to) : s + 1;
            }
            return best >= 0 ? _termites[best] : null;
        }

        /// <summary>Como <see cref="ConsiderAnt"/>; <c>false</c> = não conta (voando ou morto).</summary>
        bool ConsiderTermite(int i, int x, int y, int reach, ref int best, ref int bestDistance)
        {
            Termite t = _termites[i];
            if (!t.OnGround)
                return false;
            int distance = Mathf.Max(Mathf.Abs(t.X - x), Mathf.Abs(t.Y - y));
            if (distance > reach || distance > bestDistance || distance == bestDistance && i > best)
                return true;
            best = i;
            bestDistance = distance;
            return true;
        }

        /// <summary>Formigas que passaram da vida do papel morrem (o que levavam se perde, o ovo volta ao chão).</summary>
        void RemoveCasualties()
        {
            if (Queen.Wounds >= QueenMaxHealth)
                KillQueen();
            for (int i = _ants.Count - 1; i >= 0; i--)
            {
                Ant ant = _ants[i];
                if (ant.Wounds < MaxHealthOf(ant.Role))
                    continue;
                KillAnt(i);
                AntsKilledInCombat++;
                Emit(SfxId.AntDie, ant.X, ant.Y);
            }
        }

        /// <summary>Mordida da classe: árvore, linha do soldado (SDN) e o ataque global da rainha (RAT, REQ-152).</summary>
        float DamageOf(AntRole role) =>
            Tree.Damage(role) * (role == AntRole.Soldier ? Effects.SoldierDamageFactor : 1f) * Effects.GlobalDamageFactor;

        float MaxHealthOf(AntRole role) =>
            Tree.MaxHealth(role) * Effects.VitalityFactor * Effects.GlobalHealthFactor * // REQ-152: RVD
            (role == AntRole.Soldier ? Effects.SoldierHealthFactor : role == AntRole.Spitter ? Effects.SpitterHealthFactor : 1f);

        /// <summary>Recupera 1 ponto de vida por segundo depois de um tempo sem levar mordida (design 27).</summary>
        void HealAnts(float deltaTime)
        {
            float delay = RaidSettings.HealDelaySeconds;
            float soldierDelay = delay * Effects.SoldierHealTime;
            // Morta, a rainha não se cura sozinha: só o sacrifício a traz de volta (AntColony.QueenRevival).
            if (Queen.Wounds > 0f && !QueenDown && SimulationTime - Queen.LastHitTime >= delay)
                Queen.Wounds = Mathf.Max(0f, Queen.Wounds - deltaTime);
            foreach (Ant ant in _ants)
            {
                if (ant.Wounds > 0f && SimulationTime - ant.LastHitTime >= (ant.Role == AntRole.Soldier ? soldierDelay : delay))
                    ant.Wounds = Mathf.Max(0f, ant.Wounds - deltaTime);
            }
        }

        /// <summary>
        /// Vida que sobra, de 0 a 1 (a barra sobre a cabeça, 2026-10-26): a da classe com as melhorias, ou a da rainha. 1 = cheia.
        /// </summary>
        public float HealthFraction(Ant ant)
        {
            // Morta, a barra da rainha mostra o sacrifício: enche a cada formiga que chega ao corpo dela.
            if (QueenDown && ReferenceEquals(ant, Queen))
                return QueenRevivalProgress;
            if (ant.Wounds <= 0f)
                return 1f;
            float max = ReferenceEquals(ant, Queen) ? QueenMaxHealth : MaxHealthOf(ant.Role);
            return max > 0f ? Mathf.Clamp01(1f - ant.Wounds / max) : 1f;
        }

        /// <summary>
        /// Mordida de cupim ou de pulgão preto numa formiga (ou na rainha): a armadura desconta; som, partícula e número. Com
        /// armadura, quem mordeu leva de volta a parte do dano da linha EES (dano espelho, 2026-12-07).
        /// </summary>
        void WoundAnt(Ant victim, float damage, Termite attacker)
        {
            bool armored = victim.Armor != CellMaterial.Empty;
            float taken = damage * ArmorFactor(victim) * Effects.GlobalTakenFactor; // REQ-152: RDF, a rainha também
            victim.Wounds += taken;
            victim.LastHitTime = SimulationTime;
            Emit(SfxId.AntHurt, victim.X, victim.Y);
            EmitFx(FxId.AntHurt, victim.X, victim.Y);
            EmitDamage(victim.X, victim.Y, taken, toAnt: true, killed: false);
            if (armored && attacker != null && attacker.Health > 0f && Effects.ArmorMirror > 0f)
                HitTermite(attacker, taken * Effects.ArmorMirror);
        }

        void HitTermite(Termite t, float damage)
        {
            t.Health -= damage;
            t.LastHitTime = SimulationTime;
            EmitDamage(t.X, t.Y, damage, toAnt: false, killed: t.Health <= 0f);
            if (t.Health > 0f)
            {
                Emit(SfxId.TermiteHit, t.X, t.Y);
                EmitFx(FxId.TermiteHit, t.X, t.Y);
                return;
            }
            Emit(SfxId.TermiteKilled, t.X, t.Y);
            EmitFx(FxId.TermiteKilled, t.X, t.Y);
            KillTermite(t);
        }

        void KillTermite(Termite t)
        {
            t.Health = 0f;
            t.Phase = TermitePhase.Dead;
            t.Body.State = AntState.Idle;
            t.WorkCell = -1;
            t.WorkBrood = -1;
            // O pulgão preto deixa um corpo menor: uma folha e um resto.
            t.LeavesLeft = t.Aphid ? 1 : RaidSettings.CorpseLeaves;
            t.RemainsLeft = RaidSettings.CorpseRemains;
            t.Pieces = t.LeavesLeft + t.RemainsLeft;
            if (t.Aphid)
                CountAphidKilled();
            else
                TermitesKilled++;
            _raidDirty = true;
        }

        /// <summary>Chuva forte: todo cupim vivo (voando, pousado ou dentro do ninho) morre. O corpo fica para as formigas.</summary>
        void DrownTermites()
        {
            bool any = false;
            foreach (Termite t in _termites)
            {
                // O pulgão preto vive no formigueiro: a chuva não o alcança.
                if (!t.Alive || t.Aphid)
                    continue;
                KillTermite(t);
                any = true;
            }
            if (any)
                Emit(SfxId.TermiteKilled);
        }

        // ---------------------------------------------------------------- destruição

        /// <summary>Encostado no objetivo: começa a destruir a cria, o canteiro ou a célula de parede vizinha.</summary>
        bool TryStartDestroy(Termite t)
        {
            Ant body = t.Body;
            int cell = -1, brood = -1;
            if (RaidObjective == RaidObjective.Queen || RaidObjective == RaidObjective.Aphids)
                return false; // a rainha e os pulgões não se destroem: são mordidos
            switch (RaidObjective)
            {
                case RaidObjective.Brood:
                    foreach (BroodRecord b in _brood.Brood)
                    {
                        if (!TryGetBroodCell(b, out int bx, out int by) ||
                            Mathf.Max(Mathf.Abs(bx - body.X), Mathf.Abs(by - body.Y)) > 1)
                            continue;
                        cell = _grid.ToIndex(bx, by);
                        brood = b.Id;
                        break;
                    }
                    break;
                case RaidObjective.Farms:
                    cell = AdjacentCell(body.X, body.Y, (x, y) => _grid.GetBedStage(x, y) != BedStage.None);
                    break;
                case RaidObjective.Sectors:
                    cell = ReachableTarget(body.X, body.Y, _sectorTargets);
                    break;
                case RaidObjective.Walls:
                    cell = ReachableTarget(body.X, body.Y, _wallTargets);
                    break;
            }
            if (cell < 0)
            {
                _raidDirty = true; // o campo ainda aponta para um alvo que sumiu
                return false;
            }
            t.WorkCell = cell;
            t.WorkBrood = brood;
            body.State = AntState.Digging;
            body.DigX = cell % _grid.Width;
            body.DigY = cell / _grid.Width;
            if (body.DigX != body.X)
                body.FacingX = body.DigX > body.X ? 1 : -1;
            body.Cooldown = RaidSettings.DestroySeconds;
            return true;
        }

        int AdjacentCell(int x, int y, System.Func<int, int, bool> match)
        {
            for (int k = 0; k < 8; k++)
            {
                int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                if (_grid.InBounds(nx, ny) && match(nx, ny))
                    return _grid.ToIndex(nx, ny);
            }
            return -1;
        }

        void FinishDestroy(Termite t)
        {
            int x = t.WorkCell % _grid.Width, y = t.WorkCell / _grid.Width;
            int brood = t.WorkBrood;
            t.WorkCell = -1;
            t.WorkBrood = -1;
            t.Body.State = AntState.Idle;
            if (t.DiggingPath)
            {
                // Terra do caminho: vira túnel (a terra o cupim come; não sobra entulho tapando a passagem).
                t.DiggingPath = false;
                if (_grid.IsSolid(x, y) && IsTunnelDiggable(_grid.Get(x, y)))
                {
                    _grid.Set(x, y, CellMaterial.Empty, 0);
                    _grid.NoteDug(x, y); // a passagem do cupim até o ninho também é boca do formigueiro
                    TunnelCellsDug++;
                }
                _raidDirty = true;
                return;
            }
            bool done = false;
            switch (RaidObjective)
            {
                case RaidObjective.Brood:
                    if (brood >= 0 && _brood.Remove(brood))
                    {
                        BroodDestroyed++;
                        _nurseryDirty = true;
                        done = true;
                        Emit(SfxId.BroodLost, x, y);
                    }
                    break;
                case RaidObjective.Farms:
                    if (_grid.GetBedStage(x, y) != BedStage.None)
                    {
                        MakeRubble(x, y);
                        BedsDestroyed++;
                        done = true;
                    }
                    break;
                case RaidObjective.Sectors:
                    if (_sectorTargets.Remove(_grid.ToIndex(x, y)) && _grid.IsSolid(x, y))
                    {
                        MakeRubble(x, y);
                        SectorCellsDestroyed++;
                        done = true;
                    }
                    break;
                case RaidObjective.Walls:
                    if (_wallTargets.Remove(_grid.ToIndex(x, y)) && _grid.IsSolid(x, y))
                    {
                        MakeRubble(x, y);
                        WallsDestroyed++;
                        done = true;
                    }
                    break;
            }
            if (done)
                _stallTimer = 0f;
            _raidDirty = true;
        }

        /// <summary>
        /// Quantas células de entulho o cupim atravessa para alcançar a parede de trás. A camada derrubada vira entulho no
        /// lugar e, no chão e nas laterais, fica apoiada; o entulho do teto ainda cai e se amontoa nos cantos do chão. Sem
        /// isso a parede de trás não encostava em nenhuma célula livre e os cupins vagavam até desistir (corrigido em 2026-10-18).
        /// </summary>
        const int WallRubbleReach = 8;
        /// <summary>Teto de células de entulho varridas por parede, para a busca não crescer com pilhas grandes.</summary>
        const int WallRubbleScanLimit = 256;

        readonly List<int> _wallStands = new List<int>();
        readonly List<int> _wallChain = new List<int>();
        readonly HashSet<int> _wallChainSeen = new HashSet<int>();

        /// <summary>
        /// Células caminháveis de onde o cupim derruba a parede (<paramref name="tx"/>, <paramref name="ty"/>): as vizinhas
        /// dela ou, passando por até <see cref="WallRubbleReach"/> células de entulho encostadas, as vizinhas do entulho.
        /// Resultado em _wallStands.
        /// </summary>
        void CollectWallStands(int tx, int ty)
        {
            _wallStands.Clear();
            _wallChain.Clear();
            _wallChainSeen.Clear();
            int w = _grid.Width;
            int start = _grid.ToIndex(tx, ty);
            _wallChain.Add(start);
            _wallChainSeen.Add(start);
            int head = 0;
            for (int depth = 0; depth <= WallRubbleReach && head < _wallChain.Count; depth++)
            {
                // Encostada numa célula livre: é dali que se derruba (o entulho só conta para a parede enterrada).
                if (depth == 1 && _wallStands.Count > 0)
                    break;
                int end = _wallChain.Count;
                for (; head < end; head++)
                {
                    int c = _wallChain[head];
                    int cx = c % w, cy = c / w;
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = cx + AntNavigation.Dx[k], ny = cy + AntNavigation.Dy[k];
                        if (!_grid.InBounds(nx, ny))
                            continue;
                        int n = ny * w + nx;
                        if (!_wallChainSeen.Add(n))
                            continue;
                        if (_walkability.IsWalkableAt(n))
                            _wallStands.Add(n);
                        else if (depth < WallRubbleReach && _wallChain.Count < WallRubbleScanLimit &&
                                 _grid.Get(nx, ny) == CellMaterial.Rubble)
                            _wallChain.Add(n);
                    }
                }
            }
        }

        /// <summary>O alvo de <paramref name="targets"/> que o cupim em (x, y) alcança (encostado primeiro, depois atrás do entulho); -1 = nenhum.</summary>
        int ReachableTarget(int x, int y, HashSet<int> targets)
        {
            int reach = WallRubbleReach + 1;
            int self = _grid.ToIndex(x, y);
            for (int r = 1; r <= reach; r++)
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r)
                    continue;
                int tx = x + dx, ty = y + dy;
                if (!_grid.InBounds(tx, ty) || !_grid.IsSolid(tx, ty) || !targets.Contains(_grid.ToIndex(tx, ty)))
                    continue;
                if (r == 1)
                    return _grid.ToIndex(tx, ty);
                CollectWallStands(tx, ty);
                if (_wallStands.Contains(self))
                    return _grid.ToIndex(tx, ty);
            }
            return -1;
        }

        // ---------------------------------------------------------------- túnel até o objetivo

        /// <summary>Custo de cavar uma célula no caminho, em passos de andar: cavar leva Destroy Seconds (~12 passos a 15 células/s).</summary>
        const int TunnelDigCost = 12;
        /// <summary>Teto de células examinadas por planejamento; além disso o cupim vaga e tenta de novo depois.</summary>
        const int TunnelMaxExpanded = 60000;
        /// <summary>Planejamentos por passo (cada cupim sem caminho planeja uma vez e segue o caminho guardado).</summary>
        const int TunnelPlansPerTick = 4;
        readonly HashSet<int> _objectiveCells = new HashSet<int>();
        readonly List<int>[] _tunnelBuckets = new List<int>[TunnelDigCost + 1];
        readonly List<int> _tunnelPath = new List<int>();
        int[] _tunnelCost, _tunnelParent, _tunnelStamp;
        int _tunnelCounter;
        int _tunnelPlansThisTick;

        /// <summary>Terra que o cupim cava no caminho: o que é escavável (inclui entulho e terra das salas), nunca rocha.</summary>
        static bool IsTunnelDiggable(CellMaterial material) => CellMaterials.IsDiggable(material);

        void StopTunnel(Termite t)
        {
            if (!t.Tunneling)
                return;
            t.Tunneling = false;
            t.Body.ClearSeek();
        }

        /// <summary>
        /// Um passo no caminho cavado: anda se a próxima célula está livre, senão a cava (vira túnel). No fim do caminho,
        /// destrói o alvo encostado. Sem caminho, planeja um (no máximo <see cref="TunnelPlansPerTick"/> por passo); sem
        /// rota possível, vaga.
        /// </summary>
        void TunnelStep(Termite t)
        {
            Ant body = t.Body;
            if (!t.Tunneling)
            {
                if (_tunnelPlansThisTick >= TunnelPlansPerTick)
                {
                    Hold(body);
                    return;
                }
                _tunnelPlansThisTick++;
                if (!PlanTunnel(body))
                {
                    WanderTermite(body);
                    return;
                }
                t.Tunneling = true;
            }

            if (body.SeekArrived)
            {
                StopTunnel(t);
                if (RaidObjective != RaidObjective.Leave && TryStartDestroy(t))
                    _raidProgress = true;
                else
                    Hold(body);
                return;
            }
            int w = _grid.Width;
            int nx = body.SeekNext % w, ny = body.SeekNext / w;
            int dx = nx - body.X, dy = ny - body.Y;
            if (dx < -1 || dx > 1 || dy < -1 || dy > 1 || dx == 0 && dy == 0)
            {
                StopTunnel(t); // caiu ou foi empurrado: planeja de novo
                Hold(body);
                return;
            }
            if (AntNavigation.IsWalkable(_grid, nx, ny))
            {
                body.AdvanceSeek();
                MoveTo(body, DirectionOf(dx, dy));
                _raidProgress = true;
                _raidDirty = true;
                return;
            }
            if (_grid.IsSolid(nx, ny) && IsTunnelDiggable(_grid.Get(nx, ny)))
            {
                t.WorkCell = _grid.ToIndex(nx, ny);
                t.DiggingPath = true;
                body.State = AntState.Digging;
                body.DigX = nx;
                body.DigY = ny;
                if (dx != 0)
                    body.FacingX = dx;
                body.Cooldown = RaidSettings.DestroySeconds;
                _raidProgress = true;
                return;
            }
            StopTunnel(t); // virou rocha, água no ar etc.: planeja de novo
            Hold(body);
        }

        bool IsTunnelPassable(int x, int y) =>
            _grid.InBounds(x, y) &&
            (AntNavigation.IsWalkable(_grid, x, y) || _grid.IsSolid(x, y) && IsTunnelDiggable(_grid.Get(x, y)));

        /// <summary>Chegou: célula encostada (8 vizinhas) num alvo do objetivo, ou a própria célula de saída.</summary>
        bool IsTunnelGoal(int x, int y)
        {
            int w = _grid.Width;
            if (_objectiveCells.Contains(y * w + x))
                return true;
            if (RaidObjective == RaidObjective.Leave)
                return false;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                if (_grid.InBounds(nx, ny) && _objectiveCells.Contains(ny * w + nx))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Caminho mais barato do corpo até perto de um alvo do objetivo, andando (custo 1) ou cavando terra
        /// (<see cref="TunnelDigCost"/>): Dijkstra com baldes (custos inteiros pequenos). Guarda o caminho no corpo
        /// (<see cref="Ant.AddSeekStep"/>). <c>false</c> sem alvo, sem rota ou passado o teto de células.
        /// </summary>
        bool PlanTunnel(Ant body)
        {
            body.ClearSeek();
            if (_objectiveCells.Count == 0)
                return false;
            int size = _grid.Width * _grid.Height;
            if (_tunnelCost == null)
            {
                _tunnelCost = new int[size];
                _tunnelParent = new int[size];
                _tunnelStamp = new int[size];
                for (int b = 0; b < _tunnelBuckets.Length; b++)
                    _tunnelBuckets[b] = new List<int>();
            }
            int stamp = ++_tunnelCounter;
            int w = _grid.Width;
            int start = _grid.ToIndex(body.X, body.Y);
            _tunnelStamp[start] = stamp;
            _tunnelCost[start] = 0;
            _tunnelParent[start] = -1;
            _tunnelBuckets[0].Add(start);
            int pending = 1, current = 0, expanded = 0, goal = -1;
            int bucketCount = _tunnelBuckets.Length;
            while (pending > 0 && expanded < TunnelMaxExpanded)
            {
                List<int> bucket = _tunnelBuckets[current % bucketCount];
                if (bucket.Count == 0)
                {
                    current++;
                    continue;
                }
                int i = bucket[bucket.Count - 1];
                bucket.RemoveAt(bucket.Count - 1);
                pending--;
                if (_tunnelCost[i] != current)
                    continue; // entrada velha: a célula já saiu com custo menor
                expanded++;
                int x = i % w, y = i / w;
                if (IsTunnelGoal(x, y))
                {
                    goal = i;
                    break;
                }
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                    if (!IsTunnelPassable(nx, ny))
                        continue;
                    int n = ny * w + nx;
                    int cost = current + (_grid.IsSolid(nx, ny) ? TunnelDigCost : 1);
                    if (_tunnelStamp[n] == stamp && _tunnelCost[n] <= cost)
                        continue;
                    _tunnelStamp[n] = stamp;
                    _tunnelCost[n] = cost;
                    _tunnelParent[n] = i;
                    _tunnelBuckets[cost % bucketCount].Add(n);
                    pending++;
                }
            }
            foreach (List<int> bucket in _tunnelBuckets)
                bucket.Clear();
            if (goal < 0)
                return false;

            _tunnelPath.Clear();
            for (int c = goal; c != start; c = _tunnelParent[c])
                _tunnelPath.Add(c);
            for (int p = _tunnelPath.Count - 1; p >= 0; p--)
                body.AddSeekStep(_tunnelPath[p]);
            return true;
        }

        /// <summary>A célula vira entulho solto, sem marca: o cupim só destrói o que está no caminho (o canteiro se desfaz junto).</summary>
        void MakeRubble(int x, int y)
        {
            byte shade = _grid.GetShade(x, y);
            _grid.Set(x, y, CellMaterial.Rubble, shade);
            Emit(SfxId.Crumble, x, y);
        }

        /// <summary>Célula onde a cria está: no chão onde a rainha a pôs, ou no ponto do berçário. A que está na boca de uma formiga não conta.</summary>
        bool TryGetBroodCell(BroodRecord b, out int x, out int y)
        {
            if (b.Phase == EggPhase.Laid || b.Phase == EggPhase.Claimed)
            {
                x = b.LaidX;
                y = b.LaidY;
                return true;
            }
            if (b.Phase == EggPhase.Placed && b.Slot >= 0 && b.Slot < _nurserySpots.Count)
            {
                x = _nurserySpots[b.Slot].x;
                y = _nurserySpots[b.Slot].y;
                return true;
            }
            x = y = 0;
            return false;
        }

        /// <summary>
        /// Paredes em volta dos setores: células sólidas do formigueiro a até <see cref="RaidSettings.WallLayers"/> células de
        /// uma célula aberta do berçário, da sala de nutrientes ou da área de resíduos. Fica de fora o que está perto da sala
        /// da rainha, rocha, rocha-mãe, canteiros e resíduos. Montado uma vez, quando o objetivo passa a ser as paredes.
        /// </summary>
        void CollectWallTargets()
        {
            _wallsCollected = true;
            _wallTargets.Clear();
            int layers = RaidSettings.WallLayers;
            RectInt area = _grid.Active;
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if (_grid.GetChunkNurseryRoomCount(cx, cy) == 0 && _grid.GetChunkNutrientRoomCount(cx, cy) == 0 &&
                    _grid.GetChunkWasteRoomCount(cx, cy) == 0)
                    continue;
                int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift);
                int x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift);
                int y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    // Toda a área pintada conta, escavada ou não: com o setor maior que a parte aberta, os cupins cavam até a
                    // parede de fora dele (pedido do desenvolvedor em 2026-10-18).
                    if (!IsSector(x, y))
                        continue;
                    for (int dy = -layers; dy <= layers; dy++)
                    for (int dx = -layers; dx <= layers; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (IsWallCandidate(nx, ny, layers))
                            _wallTargets.Add(_grid.ToIndex(nx, ny));
                    }
                    if (_wallTargets.Count >= MaxWallTargets)
                        return;
                }
            }
        }

        const int MaxWallTargets = 20000;

        bool IsSector(int x, int y) => _grid.IsNurseryRoom(x, y) || _grid.IsNutrientRoom(x, y) || _grid.IsWasteRoom(x, y);

        bool IsWallCandidate(int x, int y, int layers)
        {
            if (!_grid.InBounds(x, y) || y > _grid.GetSurfaceY(x) || IsSector(x, y) || _grid.IsQueenRoom(x, y))
                return false;
            CellMaterial material = _grid.Get(x, y);
            if (!CellMaterials.IsDiggable(material) || material == CellMaterial.Rubble || _grid.GetBedStage(x, y) != BedStage.None)
                return false;
            for (int dy = -layers; dy <= layers; dy++)
            for (int dx = -layers; dx <= layers; dx++)
            {
                if (_grid.IsQueenRoom(x + dx, y + dy))
                    return false;
            }
            return true;
        }

        // ---------------------------------------------------------------- campos

        /// <summary>
        /// Campos dos cupins (até o objetivo, ou até a saída pela lateral), do combate (até os cupins no chão ou, sem eles, até
        /// os corpos com parte para tirar) e da área de resíduos. Parados (sem ataque, corpo nem área), não custam nada.
        /// </summary>
        void BuildRaidFields()
        {
            _raidDirty = false;
            BuildWasteField();
            // Antes da saída sem cupins: no aviso ainda não há cupim, e a prontidão já leva as guerreiras aos postos.
            BuildPostFields();
            // Corpos de presa (REQ-233): campo próprio, da seção Presas, refeito em toda rodada destes campos.
            BuildPreyField();
            if (_termites.Count == 0 && !_stickInsectEngaged && StickCorpse == null && _antCorpses.Count == 0)
            {
                if (!_raidFieldsIdle)
                {
                    _raidField?.Invalidate();
                    _combatField?.Invalidate();
                    _stickInsectField?.Invalidate();
                    _raidFieldsIdle = true;
                }
                _corpsePieces = 0;
                return;
            }
            _raidFieldsIdle = false;
            _raidField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            _combatField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);

            if (RaidState == RaidState.Active)
            {
                // Sem alvo do objetivo atual, passa ao próximo (no máximo até sair).
                while (!CollectObjectiveSources() && RaidObjective < RaidObjective.Leave)
                    SetObjective(RaidObjective + 1);
            }
            else
            {
                _raidSources.Clear();
            }
            UpdateField(_raidField, _raidSources);

            CollectCombatSources();
            UpdateField(_combatField, _raidSources);
            _raidSources.Clear();

            // Cupim no chão e bicho-pau no cerco ao mesmo tempo, ou ele ainda antes do cerco (só as guerreiras vão a ele): o
            // campo do combate aponta para outro alvo, e quem vai ao bicho-pau precisa de um caminho próprio.
            if (UsesStickInsectField)
            {
                _raidSourceSeen.Clear();
                CollectStickInsectSources();
                _stickInsectField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_stickInsectField, _raidSources);
                _raidSources.Clear();
            }
            else
            {
                _stickInsectField?.Invalidate();
            }
        }

        /// <summary>Origens do campo dos cupins para o objetivo atual; <c>false</c> se o objetivo não tem mais alvo.</summary>
        bool CollectObjectiveSources()
        {
            _raidSources.Clear();
            _raidSourceSeen.Clear();
            _objectiveCells.Clear();
            bool any = false;
            switch (RaidObjective)
            {
                case RaidObjective.Brood:
                    foreach (BroodRecord b in _brood.Brood)
                    {
                        if (!TryGetBroodCell(b, out int bx, out int by))
                            continue;
                        any = true;
                        _objectiveCells.Add(_grid.ToIndex(bx, by));
                        AddRaidSource(bx, by);
                        AddRaidStand(bx, by);
                    }
                    break;
                case RaidObjective.Aphids:
                    any = CollectAphidSources();
                    break;
                case RaidObjective.Farms:
                    for (int k = 0; k < _grid.BedCount; k++)
                    {
                        if (!_grid.TryGetBed(k, out int bx, out int by))
                            break;
                        any = true;
                        _objectiveCells.Add(_grid.ToIndex(bx, by));
                        AddRaidStand(bx, by);
                    }
                    break;
                case RaidObjective.Sectors:
                    if (!_sectorsCollected)
                        CollectSectorTargets();
                    any = CollectTargetSources(_sectorTargets);
                    break;
                case RaidObjective.Walls:
                    if (!_wallsCollected)
                        CollectWallTargets();
                    any = CollectTargetSources(_wallTargets);
                    break;
                case RaidObjective.Queen:
                    if (RaidSettings.HuntQueen)
                    {
                        any = true;
                        _objectiveCells.Add(_grid.ToIndex(Queen.X, Queen.Y));
                        AddRaidSource(Queen.X, Queen.Y);
                        AddRaidStand(Queen.X, Queen.Y);
                    }
                    break;
                default:
                    any = true;
                    CollectExitSources();
                    break;
            }
            return any;
        }

        /// <summary>
        /// Origens do campo para um conjunto de blocos-alvo (dentro dos setores ou paredes): as células de onde cada um se
        /// derruba, inclusive através do entulho. Tira do conjunto o que já não é sólido. <c>false</c> se não sobrou alvo.
        /// </summary>
        bool CollectTargetSources(HashSet<int> targets)
        {
            bool any = false;
            _wallStale.Clear();
            int w = _grid.Width;
            foreach (int i in targets)
            {
                if (!_grid.IsSolid(i % w, i / w))
                {
                    _wallStale.Add(i);
                    continue;
                }
                any = true;
                _objectiveCells.Add(i);
                CollectWallStands(i % w, i / w);
                foreach (int stand in _wallStands)
                    AddRaidSource(stand % w, stand / w);
            }
            foreach (int i in _wallStale)
                targets.Remove(i);
            return any;
        }

        /// <summary>
        /// Blocos dentro dos setores: toda célula sólida pintada como berçário, sala de nutrientes ou área de resíduos que dá
        /// para derrubar (terra, areia, obra; não rocha, canteiro, resíduo nem entulho). Derrubados antes das paredes em volta,
        /// para nada da área pintada ficar de pé (pedido do desenvolvedor em 2026-10-18).
        /// </summary>
        void CollectSectorTargets()
        {
            _sectorsCollected = true;
            _sectorTargets.Clear();
            RectInt area = _grid.Active;
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if (_grid.GetChunkNurseryRoomCount(cx, cy) == 0 && _grid.GetChunkNutrientRoomCount(cx, cy) == 0 &&
                    _grid.GetChunkWasteRoomCount(cx, cy) == 0)
                    continue;
                int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift);
                int x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift);
                int y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    if (!IsSector(x, y) || !_grid.IsSolid(x, y))
                        continue;
                    CellMaterial material = _grid.Get(x, y);
                    if (!CellMaterials.IsDiggable(material) || material == CellMaterial.Rubble || _grid.GetBedStage(x, y) != BedStage.None)
                        continue;
                    _sectorTargets.Add(_grid.ToIndex(x, y));
                    if (_sectorTargets.Count >= MaxWallTargets)
                        return;
                }
            }
        }

        /// <summary>Saídas: o céu caminhável nas duas colunas junto de cada lateral da área ativa.</summary>
        void CollectExitSources()
        {
            RectInt area = _grid.Active;
            int[] columns = { area.xMin + 1, area.xMin + 2, area.xMax - 3, area.xMax - 2 };
            foreach (int x in columns)
            {
                for (int y = Mathf.Max(area.yMin, _grid.GetSurfaceY(x) + 1); y < area.yMax; y++)
                {
                    AddRaidSource(x, y);
                    if (_grid.InBounds(x, y) && _walkability.IsWalkable(x, y))
                        _objectiveCells.Add(_grid.ToIndex(x, y));
                }
            }
        }

        /// <summary>
        /// Cupins no chão (as células em volta de cada um); sem nenhum, o bicho-pau na luta ou, sem ele, os corpos que ainda têm
        /// parte para tirar.
        /// </summary>
        void CollectCombatSources()
        {
            _raidSources.Clear();
            _raidSourceSeen.Clear();
            _corpsePieces = 0;
            // Bicho-pau na área e nenhum cupim no chão: o campo aponta só para ele (REQ-132). Com os corpos (de cupim ou de
            // formiga) também nas origens, quem luta descia até um corpo, tomava a origem por "chegou ao bicho-pau", dava um
            // passo rumo a ele e voltava: vai e vem sem fim (save do desenvolvedor, 2026-12-08). Todas lutam, então ninguém
            // retiraria os corpos agora; eles voltam às origens quando a luta acaba. Antes do cerco só as guerreiras lutam, pelo
            // campo próprio dele (_stickInsectField), e os corpos seguem nas origens para quem os retira.
            if (_groundTermites == 0 && _stickInsectAllHands)
            {
                CollectStickInsectSources();
                return;
            }
            foreach (Termite t in _termites)
            {
                if (_groundTermites > 0)
                {
                    // Com invasores dentro do formigueiro, o campo aponta só para eles (todas as formigas os caçam).
                    if (!t.OnGround || _nestIntruders > 0 && !IsInsideNest(t))
                        continue;
                    // Cupim já no teto de atacantes sai das origens enquanto houver outro com vaga (KI-041).
                    if (_freeTermiteExists && IsSaturated(t))
                        continue;
                }
                else
                {
                    int pieces = CorpsePiecesAvailable(t);
                    if (pieces <= 0)
                        continue;
                    _corpsePieces += pieces;
                }
                AddRaidSource(t.X, t.Y);
                AddRaidStand(t.X, t.Y);
            }
            // Corpos de formiga (REQ-141): sem cupim no chão, também são alvo de quem retira corpos.
            if (_groundTermites == 0)
                CollectAntCorpseSources();
            // Sem a luta com o bicho-pau, o corpo de um que morreu (REQ-138).
            if (_groundTermites == 0 && StickCorpse != null)
                CollectStickCorpseSources();
        }

        void AddRaidStand(int x, int y)
        {
            for (int k = 0; k < 8; k++)
                AddRaidSource(x + AntNavigation.Dx[k], y + AntNavigation.Dy[k]);
        }

        void AddRaidSource(int x, int y)
        {
            if (!_grid.InBounds(x, y) || !_walkability.IsWalkable(x, y))
                return;
            int i = _grid.ToIndex(x, y);
            if (_raidSourceSeen.Add(i))
                _raidSources.Add(i);
        }

        // ---------------------------------------------------------------- formigas no combate

        /// <summary>
        /// Cupim no chão: a formiga larga o que fazia e vai lutar. A carga na mão fica (é entregue depois); o ovo ou a cria na
        /// boca volta ao chão, o nutriente que ia à rainha fica onde ela está e o bloco de água se perde.
        /// </summary>
        void InterruptForCombat(Ant ant)
        {
            DropTask(ant);
            ant.State = AntState.Fighting;
            ant.Cooldown = 0f;
        }

        /// <summary>
        /// Larga o que a formiga fazia (para lutar ou para o sacrifício da rainha): ovo e cria na boca voltam ao chão, o
        /// nutriente fica onde ela está, a faixa de despejo e o corpo carregado ficam livres. Não troca o estado.
        /// </summary>
        void DropTask(Ant ant)
        {
            switch (ant.State)
            {
                case AntState.FetchingEgg:
                case AntState.CarryingEgg:
                case AntState.MovingBrood:
                    _brood.ReleaseEgg(ant.EggId, ant.X, ant.Y);
                    _nurseryDirty = true;
                    break;
                case AntState.FeedingBrood:
                case AntState.Treating:
                case AntState.TendingBed: // o nutriente da obra da cama volta à rainha
                    ReturnFood(ant);
                    break;
                case AntState.Delivering:
                    ant.NutrientLoad = Mathf.Max(1, ant.NutrientLoad);
                    DropNutrientLoad(ant);
                    break;
                case AntState.TendingStove:
                    DropNutrientLoad(ant); // o nutriente buscado para a cozinha (REQ-117); 0 se não havia
                    break;
            }
            ReleaseDumpSide(ant);
            DropCorpse(ant);
            ant.ClearSeek();
            ant.Interacting = false;
            ant.ReturningSoil = false;
            ant.Biting = false;
            ant.BedTransfer = false;
            ant.CombatTarget = null;
            ant.OnGuard = false;
            ant.GuardReleased = false;
        }

        void DropNutrientNear(int x, int y, bool rich = false)
        {
            for (int k = -1; k < 8; k++)
            {
                int nx = k < 0 ? x : x + AntNavigation.Dx[k];
                int ny = k < 0 ? y : y + AntNavigation.Dy[k];
                if (_grid.PutNutrient(nx, ny, rich))
                    return;
            }
        }

        /// <summary>
        /// Um cupim mordeu a formiga há pouco (no último ciclo de mordidas) e segue ao alcance dela: ela se defende. É o
        /// gatilho das formigas que não são soldado, que não vão atrás dos cupins.
        /// </summary>
        bool IsUnderAttack(Ant ant) =>
            SimulationTime - ant.LastHitTime <= RaidSettings.AttackSeconds + 0.05f && TermiteInReach(ant.X, ant.Y) != null;

        /// <summary>
        /// Morde o cupim ao alcance. O soldado, sem cupim ao alcance, desce o campo do combate até um com vaga (KI-041); as
        /// demais só se defendem: sem cupim ao alcance, voltam ao trabalho. Sem cupim no chão, todas voltam. Com a prontidão
        /// (SPT, KPT), a guerreira antes espera no posto de vigia pintado da classe.
        /// </summary>
        void UpdateFighting(Ant ant)
        {
            bool wasBiting = ant.Biting;
            ant.Biting = false;
            bool hunter = AntRoles.IsWarrior(ant.Role) || _nestIntruders > 0;
            if (PostingFor(ant.Role) && !ant.GuardReleased && UpdateGuarding(ant))
                return;
            if (_groundTermites == 0)
            {
                // Bicho-pau na área (REQ-132): as guerreiras vão a ele; no cerco, todas, como com o cupim dentro do ninho.
                if (StickInsectCalls(ant))
                {
                    ant.OnGuard = false;
                    FightStickInsect(ant);
                    return;
                }
                // Lagarta na área (REQ-234): soldado e cuspideira caçam; sem eles, a cortadeira encostada morde.
                if (CaterpillarCalls(ant))
                {
                    ant.OnGuard = false;
                    FightCaterpillar(ant);
                    return;
                }
                // Minhoca à vista (REQ-235): quem está a até 3 passos morde; soldado e cuspideira descem até ela.
                if (EarthwormCalls(ant))
                {
                    ant.OnGuard = false;
                    FightEarthworm(ant);
                    return;
                }
                ant.State = AntState.Idle;
                ant.OnGuard = false;
                ant.GuardReleased = false;
                ant.GuardGroup = -1;
                ant.CombatTarget = null;
                return;
            }
            ant.OnGuard = false;
            // A cuspideira cospe de longe antes de morder: só morde (autodefesa) o cupim colado nela com a linha fechada.
            if (AntRoles.Spits(ant.Role) && TrySpit(ant))
                return;
            Termite target = TermiteToBite(ant, hunter, wasBiting);
            if (target != null)
            {
                if (!ReferenceEquals(ant.CombatTarget, target) || !wasBiting)
                {
                    ant.CombatTarget = target;
                    target.Attackers++;
                }
                ant.Biting = true;
                ant.DigX = target.X;
                ant.DigY = target.Y;
                if (target.X != ant.X)
                    ant.FacingX = target.X > ant.X ? 1 : -1;
                bool armed = ant.Weapon != CellMaterial.Empty;
                float dealt = DamageOf(ant.Role) * WeaponFactor(ant) * RaidSettings.AttackSeconds;
                HitTermite(target, dealt);
                if (armed)
                    StealLife(ant, dealt);
                ant.Cooldown = RaidSettings.AttackSeconds;
                return;
            }
            ant.CombatTarget = null;
            // Fora a defesa de quem foi mordido, só as guerreiras caçam cupim na superfície; com invasor dentro, todas caçam.
            if (!hunter)
            {
                // Bicho-pau no cerco ao mesmo tempo: quem não caça cupim vai a ele. Voltar a ociosa aqui fazia a formiga ser
                // puxada de novo para a luta no passo seguinte, sem nunca agir (relato do desenvolvedor em 2026-12-09).
                if (StickInsectCalls(ant))
                {
                    FightStickInsect(ant);
                    return;
                }
                ant.State = AntState.Idle;
                return;
            }
            // A cuspideira sem linha livre não cola no cupim (pedido do desenvolvedor em 2026-10-21): para uma célula antes do
            // alcance da mordida e espera a linha abrir (o cupim anda ou derruba o que estava no meio).
            if (AntRoles.Spits(ant.Role) && TermiteInReach(ant.X, ant.Y, RaidSettings.AttackReach + 1) != null)
            {
                Hold(ant);
                return;
            }
            int d = _combatField != null ? _combatField.Get(ant.X, ant.Y) : FlowField.Unreachable;
            if (d != FlowField.Unreachable && d > 0 && StepDownhill(ant, _combatField))
                return;
            if (d == 0)
            {
                Hold(ant);
                return;
            }
            WanderHome(ant);
        }

        /// <summary>
        /// O cupim ao alcance que esta formiga morde (KI-041). Quem já mordia um segue nele; senão vale o de menos atacantes
        /// (no empate, o mais perto). Uma caçadora não entra num cupim que já está no teto de atacantes enquanto houver outro
        /// livre no mapa: devolve <c>null</c> e ela segue o campo do combate até ele. Quem só se defende morde o que a atacou.
        /// </summary>
        Termite TermiteToBite(Ant ant, bool hunter, bool wasBiting)
        {
            int reach = RaidSettings.AttackReach;
            int best = -1, bestLoad = int.MaxValue, bestDistance = int.MaxValue;
            if (!_termiteIndex.Valid)
            {
                for (int i = 0; i < _termites.Count; i++)
                {
                    if (ConsiderBite(i, ant, reach, wasBiting, ref best, ref bestLoad, ref bestDistance))
                        return _termites[i];
                }
            }
            else
            {
                // Aqui cada cupim da célula conta (o critério é o número de atacantes): a faixa é varrida inteira.
                _termiteIndex.Outside(out int from, out int to);
                for (int row = ant.Y - reach - 1; row <= ant.Y + reach; row++)
                {
                    if (row >= ant.Y - reach)
                        _termiteIndex.Row(row, ant.X - reach, ant.X + reach, out from, out to);
                    for (int s = from; s < to; s++)
                    {
                        int i = _termiteIndex.Item(s);
                        if (ConsiderBite(i, ant, reach, wasBiting, ref best, ref bestLoad, ref bestDistance))
                            return _termites[i];
                    }
                }
            }
            int cap = RaidSettings.MaxAttackersPerTermite;
            if (best >= 0 && hunter && cap > 0 && bestLoad >= cap && _freeTermiteExists)
                return null;
            return best >= 0 ? _termites[best] : null;
        }

        /// <summary>
        /// Candidato de <see cref="TermiteToBite"/>: menos atacantes, depois mais perto, depois menor índice. <c>true</c> =
        /// é o cupim que ela já mordia e segue ao alcance (vence direto).
        /// </summary>
        bool ConsiderBite(int i, Ant ant, int reach, bool wasBiting, ref int best, ref int bestLoad, ref int bestDistance)
        {
            Termite t = _termites[i];
            if (!t.OnGround)
                return false;
            int distance = Mathf.Max(Mathf.Abs(t.X - ant.X), Mathf.Abs(t.Y - ant.Y));
            if (distance > reach)
                return false;
            if (wasBiting && ReferenceEquals(ant.CombatTarget, t))
                return true;
            if (t.Attackers > bestLoad ||
                t.Attackers == bestLoad && (distance > bestDistance || distance == bestDistance && i > best))
                return false;
            best = i;
            bestLoad = t.Attackers;
            bestDistance = distance;
            return false;
        }

        // ---------------------------------------------------------------- cuspideira

        /// <summary>
        /// Cospe no cupim mais perto a até <see cref="RaidSettings.SpitRange"/> células, com a linha até ele livre de blocos
        /// sólidos. O dano entra quando o cuspe chega (<see cref="TickSpits"/>). <c>false</c> = nenhum cupim à vista: ela segue
        /// o campo do combate como o soldado.
        /// </summary>
        bool TrySpit(Ant ant)
        {
            Termite target = SpitTarget(ant);
            if (target == null)
                return false;
            ant.CombatTarget = null; // não ocupa vaga de mordida (KI-041): as mordedoras seguem se dividindo entre os cupins
            ant.Biting = true;       // anima como quem trabalha, virada para o alvo
            ant.DigX = target.X;
            ant.DigY = target.Y;
            if (target.X != ant.X)
                ant.FacingX = target.X > ant.X ? 1 : -1;
            float distance = Mathf.Sqrt((target.X - ant.X) * (target.X - ant.X) + (target.Y - ant.Y) * (target.Y - ant.Y));
            Ant shooter = ant.Weapon != CellMaterial.Empty ? ant : null;
            _spits.Add(new SpitShot(ant.X, ant.Y, target, distance / RaidSettings.SpitSpeed,
                                     WeaponFactor(ant) * Effects.SpitDamageFactor * Effects.GlobalDamageFactor)
                       { ArmedShooter = shooter });
            ant.Cooldown = RaidSettings.SpitSeconds * Effects.SpitTimeFactor;
            return true;
        }

        /// <summary>O cupim no chão mais perto (em xadrez) dentro do alcance do cuspe e à vista; no empate, o de menor índice.</summary>
        Termite SpitTarget(Ant ant)
        {
            int range = SpitRange;
            Termite best = null;
            int bestDistance = int.MaxValue;
            foreach (Termite t in _termites)
            {
                if (!t.OnGround)
                    continue;
                int distance = Mathf.Max(Mathf.Abs(t.X - ant.X), Mathf.Abs(t.Y - ant.Y));
                if (distance > range || distance >= bestDistance || !ClearLine(ant.X, ant.Y, t.X, t.Y))
                    continue;
                best = t;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>Alcance do cuspe em células (o de <see cref="RaidSettings.SpitRange"/> mais a linha KAL).</summary>
        public int SpitRange => RaidSettings.SpitRange + Effects.SpitRangeBonus;

        /// <summary>Nenhuma célula sólida entre as duas pontas (Bresenham, sem contar as pontas).</summary>
        bool ClearLine(int x0, int y0, int x1, int y1)
        {
            int dx = Mathf.Abs(x1 - x0), dy = -Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;
            int x = x0, y = y0;
            while (x != x1 || y != y1)
            {
                int e2 = 2 * err;
                if (e2 >= dy)
                {
                    err += dy;
                    x += sx;
                }
                if (e2 <= dx)
                {
                    err += dx;
                    y += sy;
                }
                if ((x != x1 || y != y1) && _grid.IsSolid(x, y))
                    return false;
            }
            return true;
        }

        /// <summary>Leva os cuspes no ar; o que chega fere o alvo se ele ainda estiver vivo no chão (senão se perde).</summary>
        void TickSpits(float deltaTime)
        {
            for (int i = _spits.Count - 1; i >= 0; i--)
            {
                SpitShot spit = _spits[i];
                spit.Elapsed += deltaTime;
                if (spit.Elapsed < spit.Duration)
                    continue;
                _spits.RemoveAt(i);
                float dealt = RaidSettings.SpitDamage * spit.DamageFactor;
                if (spit.Target == null && spit.AtEarthworm)
                {
                    if (!HitEarthwormNear(spit.ToX, spit.ToY, dealt))
                        continue;
                }
                else if (spit.Target == null && spit.AtCaterpillar)
                    HitCaterpillar(dealt, new Vector2(spit.ToX + 0.5f, spit.ToY + 0.5f));
                else if (spit.Target == null)
                    HitStickInsect(dealt, new Vector2(spit.ToX, spit.ToY));
                else if (spit.Target.OnGround)
                    HitTermite(spit.Target, dealt);
                else
                    continue;
                StealLife(spit.ArmedShooter, dealt);
            }
        }

        /// <summary>
        /// Guerreira de prontidão (SPT, KPT): vai a um lugar do posto de vigia da classe e espera. Sai para caçar quando o
        /// posto é liberado (cupim perto da área) ou quando um cupim chega ao alcance da mordida. A cuspideira cospe do posto
        /// no que estiver à vista e só sai se, liberada, não tiver nada a que cuspir. <c>true</c> = segue no posto neste passo.
        /// </summary>
        bool UpdateGuarding(Ant ant)
        {
            byte kind = GuardPosts.Of(ant.Role);
            if (AntRoles.Spits(ant.Role) && _groundTermites > 0 && TrySpit(ant))
            {
                ant.OnGuard = true;
                return true;
            }
            // O bicho-pau à vista do posto: a cuspideira já cospe nele dali.
            if (AntRoles.Spits(ant.Role) && _stickInsectEngaged && StickInsect != null && TrySpitAtStickInsect(ant, StickInsect))
            {
                ant.OnGuard = true;
                return true;
            }
            if (_postTriggered[kind] || TermiteInReach(ant.X, ant.Y) != null)
            {
                ReleaseGuard(ant);
                return false;
            }
            ant.OnGuard = true;
            List<int> spots = _postSpots[kind];
            FlowField post = _postFields[kind];
            int d = post != null && spots.Count > 0 ? post.Get(ant.X, ant.Y) : FlowField.Unreachable;
            if (d == FlowField.Unreachable)
            {
                ant.GuardGroup = -1; // sem caminho até o posto (ou campo ainda por fazer): espera em casa
                WanderHome(ant);
                return true;
            }
            // Cada uma espera num lugar próprio do posto, para não se amontoarem na borda mais perto: a sequência áurea sobre os
            // lugares em ordem de X espalha por igual, com qualquer número de guerreiras (pedido do desenvolvedor em 2026-12-16).
            if (ant.GuardGroup < 0 || ant.GuardGroup >= spots.Count)
                ant.GuardGroup = NextGuardSlot(kind, spots.Count);
            int spot = spots[ant.GuardGroup];
            int sx = spot % _grid.Width, sy = spot / _grid.Width;
            if (ant.X == sx && ant.Y == sy)
            {
                Hold(ant);
                return true;
            }
            // Longe do posto, desce o campo até ele. Perto (no retângulo do posto com folga), vai direto ao lugar: o campo leva à
            // célula pintada mais perto, e num posto com falhas na pintura isso a devolvia a cada passo para a borda de onde
            // tinha saído, num vai e vem sem fim (quicksave do desenvolvedor em 2026-12-16).
            bool outside = _grid.GetGuardPost(ant.X, ant.Y) != kind;
            if (outside && d > 0 && !NearGuardPost(ant, kind) && StepDownhill(ant, post))
                return true;
            if (StepTowardsCell(ant, sx, sy, keepQueenRoom: false) || StepAlongGuardPath(ant, kind, sx, sy))
                return true;
            if (outside && d > 0 && StepDownhill(ant, post))
                return true;
            // Sem caminho até o lugar: fica com o seguinte da sequência.
            ant.GuardGroup = NextGuardSlot(kind, spots.Count);
            Hold(ant);
            return true;
        }

        int NextGuardSlot(byte kind, int count)
        {
            float f = _postSlotCounter[kind]++ * 0.618034f;
            return Mathf.Clamp((int)((f - Mathf.Floor(f)) * count), 0, count - 1);
        }

        /// <summary>
        /// O passo direto até o lugar travou (degrau, buraco, planta): busca em largura do lugar até a formiga, pelas células
        /// caminháveis do retângulo do posto com <see cref="GuardPathMargin"/> de folga, e dá o passo que encurta o caminho.
        /// <c>false</c> se ela está fora do retângulo ou não há caminho.
        /// </summary>
        bool NearGuardPost(Ant ant, byte kind) =>
            ant.X >= _postMinX[kind] - GuardPathMargin && ant.X <= _postMaxX[kind] + GuardPathMargin &&
            ant.Y >= _postMinY[kind] - GuardPathMargin && ant.Y <= _postMaxY[kind] + GuardPathMargin;

        bool StepAlongGuardPath(Ant ant, byte kind, int sx, int sy)
        {
            int x0 = Mathf.Max(0, _postMinX[kind] - GuardPathMargin), x1 = Mathf.Min(_grid.Width - 1, _postMaxX[kind] + GuardPathMargin);
            int y0 = Mathf.Max(0, _postMinY[kind] - GuardPathMargin), y1 = Mathf.Min(_grid.Height - 1, _postMaxY[kind] + GuardPathMargin);
            if (ant.X < x0 || ant.X > x1 || ant.Y < y0 || ant.Y > y1 || sx < x0 || sx > x1 || sy < y0 || sy > y1)
                return false;
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            if (_guardPathDist.Length < w * h)
                _guardPathDist = new int[w * h];
            for (int i = 0; i < w * h; i++)
                _guardPathDist[i] = -1;
            _guardPathQueue.Clear();
            int start = (sy - y0) * w + (sx - x0);
            _guardPathDist[start] = 0;
            _guardPathQueue.Enqueue(start);
            int antCell = (ant.Y - y0) * w + (ant.X - x0);
            while (_guardPathQueue.Count > 0 && _guardPathDist[antCell] < 0)
            {
                int c = _guardPathQueue.Dequeue();
                int cx = c % w + x0, cy = c / w + y0;
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + AntNavigation.Dx[k], ny = cy + AntNavigation.Dy[k];
                    if (nx < x0 || nx > x1 || ny < y0 || ny > y1)
                        continue;
                    int n = (ny - y0) * w + (nx - x0);
                    if (_guardPathDist[n] >= 0 || !AntNavigation.IsWalkable(_grid, nx, ny))
                        continue;
                    _guardPathDist[n] = _guardPathDist[c] + 1;
                    _guardPathQueue.Enqueue(n);
                }
            }
            int here = _guardPathDist[antCell];
            if (here <= 0)
                return false;
            for (int k = 0; k < 8; k++)
            {
                int nx = ant.X + AntNavigation.Dx[k], ny = ant.Y + AntNavigation.Dy[k];
                if (nx < x0 || nx > x1 || ny < y0 || ny > y1)
                    continue;
                int d = _guardPathDist[(ny - y0) * w + (nx - x0)];
                if (d >= 0 && d < here)
                {
                    MoveTo(ant, k);
                    return true;
                }
            }
            return false;
        }

        void ReleaseGuard(Ant ant)
        {
            ant.GuardReleased = true;
            ant.OnGuard = false;
            ant.GuardGroup = -1;
        }

        // ---------------------------------------------------------------- corpos

        /// <summary>
        /// Partes que dá para tirar agora: os restos e, se algum canteiro espera planta ou há área de resíduos com vaga, as
        /// folhas. O corpo inteiro que dá para levar a uma área de resíduos conta com todas. O corpo na boca de uma formiga ou
        /// já deitado numa área não conta.
        /// </summary>
        int CorpsePiecesAvailable(Termite t)
        {
            if (t.Alive || t.Carrier != null || t.Placed)
                return 0;
            if (WholeCorpseOpen && IsWholeCorpse(t))
                return t.LeavesLeft + t.RemainsLeft;
            return t.RemainsLeft + (CanHarvest || CorpseLeafWasteOpen ? t.LeavesLeft : 0);
        }

        /// <summary>Ociosa que retira corpos: se há parte de corpo sem ninguém indo tirá-la, vai desmembrar o mais perto.</summary>
        bool TryStartDismember(Ant ant)
        {
            if (!AntRoles.ClearsCorpses(ant.TaskRole) || !SectionAllows(WorkSection.Waste, ant) || _groundTermites > 0)
                return false;
            // Cama vaga e corpo no chão do hospital: a passagem até a cama vem antes, por um caminho próprio (KI-099).
            if (TryStartBedTransfer(ant))
                return true;
            if (_corpsePieces <= _dismemberers || _combatField == null)
                return false;
            if (_combatField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ant.State = AntState.Dismembering;
            ant.Biting = false;
            ant.BedTransfer = false;
            _dismemberers++;
            UpdateDismembering(ant);
            return true;
        }

        /// <summary>Vai até o corpo, trabalha nele <see cref="RaidSettings.DismemberSeconds"/> e sai com uma folha ou um resto na boca.</summary>
        void UpdateDismembering(Ant ant)
        {
            if (ant.BedTransfer)
            {
                UpdateBedTransfer(ant);
                return;
            }
            // Corpo de formiga encostado (REQ-141) vem antes: ela o leva inteiro à rainha.
            AntCorpse fallen = _antCorpses.Count > 0 ? AntCorpseNear(ant.X, ant.Y) : null;
            Termite corpse = CorpseNear(ant.X, ant.Y);
            // Sem cupim morto encostado, o corpo do bicho-pau (REQ-138): a mordida arranca uma peça dele.
            bool stick = corpse == null && StickCorpseNear(ant.X, ant.Y);
            if (ant.Biting)
            {
                ant.Biting = false;
                if (fallen != null && TryTakeAntCorpse(fallen, ant))
                    return;
                // Corpo inteiro e área de resíduos com lugar: leva o corpo todo (rende mais lá, pedido de 2026-10-26).
                if (corpse != null && TryTakeWholeCorpse(corpse, ant))
                    return;
                if (corpse != null && TakeCorpsePiece(corpse, ant))
                {
                    // A folha que nenhum consumidor pede já saiu a caminho da área de resíduos.
                    if (ant.State != AntState.CarryingWaste)
                        StartDelivery(ant);
                    return;
                }
                if (stick && TakeStickCorpsePiece(ant))
                {
                    StartDelivery(ant);
                    return;
                }
                ant.State = AntState.Idle;
                return;
            }
            if (fallen != null)
            {
                ant.Biting = true;
                ant.DigX = fallen.X;
                ant.DigY = fallen.Y;
                if (fallen.X != ant.X)
                    ant.FacingX = fallen.X > ant.X ? 1 : -1;
                ant.Cooldown = RaidSettings.DismemberSeconds;
                return;
            }
            if (stick)
            {
                ant.Biting = true;
                StickCorpseColumns(out int first, out int last);
                float center = (first + last + 1) * 0.5f;
                if (Mathf.Abs(center - ant.X) >= 1f)
                    ant.FacingX = center > ant.X ? 1 : -1;
                ant.DigX = ant.X + ant.FacingX;
                ant.DigY = ant.Y;
                ant.Cooldown = RaidSettings.DismemberSeconds * (ant.Role == AntRole.Midden ? Effects.MiddenDismemberTime : 1f);
                return;
            }
            if (corpse != null)
            {
                ant.Biting = true;
                ant.DigX = corpse.X;
                ant.DigY = corpse.Y;
                if (corpse.X != ant.X)
                    ant.FacingX = corpse.X > ant.X ? 1 : -1;
                // A lixeira desmancha mais depressa com a WDS (REQ-102).
                ant.Cooldown = RaidSettings.DismemberSeconds * (ant.Role == AntRole.Midden ? Effects.MiddenDismemberTime : 1f);
                return;
            }
            int d = _combatField != null && _corpsePieces > 0 ? _combatField.Get(ant.X, ant.Y) : FlowField.Unreachable;
            if (d != FlowField.Unreachable && d > 0 && StepDownhill(ant, _combatField))
                return;
            ant.State = AntState.Idle;
            Hold(ant);
        }

        /// <summary>O primeiro corpo (na ordem da lista) com parte para tirar encostado na célula, ou null.</summary>
        Termite CorpseNear(int x, int y)
        {
            if (!_termiteIndex.Valid)
            {
                foreach (Termite t in _termites)
                {
                    if (CorpsePiecesAvailable(t) > 0 && Mathf.Abs(t.X - x) <= 1 && Mathf.Abs(t.Y - y) <= 1)
                        return t;
                }
                return null;
            }
            int best = int.MaxValue;
            _termiteIndex.Outside(out int from, out int to);
            for (int row = y - 2; row <= y + 1; row++)
            {
                if (row >= y - 1)
                    _termiteIndex.Row(row, x - 1, x + 1, out from, out to);
                for (int s = from; s < to;)
                {
                    int i = _termiteIndex.Item(s);
                    Termite t = _termites[i];
                    if (CorpsePiecesAvailable(t) > 0 && Mathf.Abs(t.X - x) <= 1 && Mathf.Abs(t.Y - y) <= 1)
                    {
                        best = Mathf.Min(best, i);
                        s = _termiteIndex.NextCell(s, to); // os demais da célula têm índice maior
                    }
                    else
                    {
                        s++;
                    }
                }
            }
            return best < int.MaxValue ? _termites[best] : null;
        }

        /// <summary>
        /// Tira uma parte: a folha se algum canteiro espera planta, senão um resto; sem resto, a folha vai à área de resíduos
        /// (estado <see cref="AntState.CarryingWaste"/>), se houver uma com vaga e caminho.
        /// </summary>
        bool TakeCorpsePiece(Termite corpse, Ant ant)
        {
            // A fatia que sai é a próxima do sprite do corpo (o desenho mostra o pedaço na boca e o corpo sem ele).
            int piece = corpse.PiecesTaken;
            int from = _grid.ToIndex(corpse.X, corpse.Y);
            int wasteMode;
            if (corpse.LeavesLeft > 0 && CanHarvest)
            {
                corpse.LeavesLeft--;
                ant.PickUp(CellMaterial.PlantLeaf, 128, from);
                _plantsInFlight++;
            }
            else if (corpse.RemainsLeft > 0)
            {
                corpse.RemainsLeft--;
                ant.PickUp(CellMaterial.TermiteRemains, 128, from);
            }
            else if (corpse.LeavesLeft > 0 && (wasteMode = CorpseLeafWasteMode(ant)) >= 0)
            {
                corpse.LeavesLeft--;
                ant.PickUp(CellMaterial.PlantLeaf, 128, from);
                ant.State = AntState.CarryingWaste;
                ant.WasteTarget = (byte)wasteMode;
                _wasteCarriers[wasteMode]++;
            }
            else
            {
                return false;
            }
            ant.CorpsePiece = piece;
            ant.CorpsePieces = corpse.Pieces;
            ant.CorpsePieceAphid = corpse.Aphid;
            _raidDirty = true;
            return true;
        }
    }
}
