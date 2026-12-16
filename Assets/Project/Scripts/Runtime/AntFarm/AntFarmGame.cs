using Fabula.Incrementant.Texts;
using System.Diagnostics;
using System;
using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Diagnostics;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.Settings;
using Fabula.Incrementant.UI;
using Fabula.Incrementant.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Debug = UnityEngine.Debug;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>De onde vem o terreno ao dar Play. Serializado como int; não reordene.</summary>
    public enum MapSource
    {
        /// <summary>Gerado em runtime por <see cref="TerrainGenerator"/> (ninho e despejo também).</summary>
        Procedural = 0,
        /// <summary>Lido da imagem da cena, com ninho e despejo pelos marcadores.</summary>
        Image = 1,
    }

    /// <summary>
    /// Ponto de entrada do protótipo do formigário: monta o mapa (procedural ou imagem da cena),
    /// move a câmera (limitada ao mundo) e gera o mapa procedural sob demanda conforme ela se aproxima das bordas,
    /// roda a simulação em passo fixo, lê o input de marcação e desenha o HUD (IMGUI, provisório).
    /// </summary>
    public sealed partial class AntFarmGame : MonoBehaviour
    {
        [SerializeField] Camera _camera;
        [SerializeField] AntFarmView _view;
        [Tooltip("Formigas em sprite (arte em resolução maior que o terreno). Vazio = formigas de 3 pixels na textura.")]
        [SerializeField] AntSwarmView _antsView;
        [SerializeField] BroodView _broodView;
        [Tooltip("Animação dos canteiros da sala de nutrientes. Vazio: é criado como filho deste objeto ao iniciar.")]
        [SerializeField] CultivationView _cultivationView;
        [Tooltip("Fornos da fundição e bigornas da forja (REQ-114) por cima das células. Vazio ou sem a folha: nada é desenhado (as estruturas seguem funcionando).")]
        [SerializeField] WorkshopView _workshopView;
        [Tooltip("Cenário da superfície na escala das formigas. Vazio = só o céu em gradiente da textura do terreno.")]
        [SerializeField] SurfaceSceneryView _scenery;
        [Tooltip("Arte das barras de progresso do mundo e da barra de postura da rainha (REQ-201). Vazio: as barras não aparecem.")]
        [SerializeField] ProgressBarArt _progressBarArt;
        [Tooltip("Procedural: mapa novo gerado no Play. Image: usa a imagem e os marcadores abaixo.")]
        [SerializeField] MapSource _mapSource = MapSource.Procedural;
        [Header("Mapa por imagem (modo Image)")]
        [Tooltip("Imagem do mapa (1 pixel = 1 célula; cores da paleta de TerrainMapCodec). Precisa de Read/Write ativo.")]
        [SerializeField] Texture2D _map;
        [Tooltip("Onde as formigas nascem. Posição em unidades de mundo (1 unidade = 1 célula).")]
        [SerializeField] Transform _nestMarker;
        [Tooltip("Início e fim (em X) da faixa onde as formigas despejam a terra.")]
        [SerializeField] Transform _dumpStartMarker;
        [SerializeField] Transform _dumpEndMarker;
        [Header("Geração procedural (modo Procedural)")]
        [SerializeField] TerrainSettings _terrainSettings = new TerrainSettings();
        [SerializeField] int _seed = 1234;
        [SerializeField] bool _randomizeSeed = true;
        [Header("Simulação")]
        [SerializeField] ColonySettings _colonySettings = new ColonySettings();
        [Tooltip("Ataques de cupins (a partir de Min Ants formigas, a cada 1 a 5 minutos). Desligado, nunca vêm.")]
        [SerializeField] bool _termiteRaids = true;
        [SerializeField] RaidSettings _raidSettings = new RaidSettings();
        [SerializeField, Min(1f)] float _ticksPerSecond = 60f;
        [Tooltip("Limite de passos por frame, para um frame lento não virar uma espiral de atraso.")]
        [SerializeField, Min(1)] int _maxTicksPerFrame = 12;
        [Tooltip("Tempo máximo de simulação por frame (ms). Quando um passo custa caro (chuva forte no 8x), o frame para de " +
                 "simular ao chegar aqui e o jogo anda mais devagar que a velocidade escolhida, em vez de derrubar o FPS.")]
        [SerializeField, Min(1f)] float _maxSimMsPerFrame = 25f;
        [SerializeField, Range(1, 30)] int _brushRadius = 4;
        [Header("Chuva")]
        [Tooltip("Tempo ao dar Play e ao gerar outro mapa. No Play, troque com C ou pelo HUD.")]
        [SerializeField] Weather _weather = Weather.Clear;
        [SerializeField] RainSettings _rainSettings = new RainSettings();
        [Tooltip("Clima visual da tempestade (chuva forte): escurecer, céu cinza e raios com clarão e trovão.")]
        [SerializeField] StormLookSettings _stormLook = new StormLookSettings();
        [Header("Água")]
        [SerializeField] WaterSettings _waterSettings = new WaterSettings();
        [Header("Vegetação")]
        [Tooltip("Grama e mudas da superfície que crescem com o tempo e são colhidas pelas jardineiras para virar nutrientes.")]
        [SerializeField] VegetationSettings _vegetationSettings = new VegetationSettings();
        [Tooltip("Folhas que voltam a cobrir o chão da Serapilheira (documento 44).")]
        [SerializeField] LitterSettings _litterSettings = new LitterSettings();
        [Tooltip("Gotas de néctar que as flores do Canteiro de flores soltam (documento 44).")]
        [SerializeField] NectarSettings _nectarSettings = new NectarSettings();
        [Tooltip("Queda do minério solto, fora do depósito de minério e da fundição (documento 45).")]
        [SerializeField] OreFallSettings _oreFallSettings = new OreFallSettings();
        [Header("Câmera")]
        [Tooltip("Folga, em células, do enquadramento inicial e acima do topo do mundo.")]
        [SerializeField, Min(0f)] float _cameraMargin = 4f;
        [Tooltip("Quanto a câmera sobe acima do topo do mundo, em células (além da folga): espaço de céu para elementos grandes do cenário.")]
        [SerializeField, Min(0f)] float _cameraSkyHeadroom = 120f;
        [SerializeField] MapCamera _cameraControl = new MapCamera();
        [Header("Som espacial da colônia")]
        [Tooltip("Até onde o som da colônia é ouvido, em meias-telas a partir do centro da câmera (1 = borda da vista). O alcance acompanha o zoom.")]
        [SerializeField, Min(0.5f)] float _sfxHearingRange = 1.5f;
        [Tooltip("Parte da meia-tela, a partir do centro da câmera, em que o som toca no volume cheio.")]
        [SerializeField, Range(0f, 1f)] float _sfxFullVolumeRadius = 0.3f;
        [Tooltip("Meia altura da vista (células) até a qual o som não perde volume pelo zoom; mais afastada, cai na mesma proporção (o dobro da vista, metade do volume).")]
        [SerializeField, Min(1f)] float _sfxNearHalfHeight = 60f;
        [Tooltip("Volume mínimo dos sons com a câmera toda afastada.")]
        [SerializeField, Range(0f, 1f)] float _sfxFarZoomVolume = 0.1f;
        [Tooltip("Volume da chuva com o chão da superfície bem longe da vista (câmera no fundo do formigueiro): abafada, mas ainda audível.")]
        [SerializeField, Range(0f, 1f)] float _rainDeepVolume = 0.15f;
        [Tooltip("Quanto o lado da tela desloca o som entre os alto-falantes (0 = sem estéreo).")]
        [SerializeField, Range(0f, 1f)] float _sfxPanAmount = 0.6f;
        [Header("Vitrine do menu principal")]
        [Tooltip("Cena do menu principal: o formigueiro já vem escavado e a colônia trabalha sozinha, sem input, cronômetro nem HUD. Desligado na cena da partida.")]
        [SerializeField] bool _showcase;
        [Tooltip("Meia altura da vista na vitrine, em células.")]
        [SerializeField, Min(8f)] float _showcaseHalfHeight = 76f;
        [Tooltip("Onde o ninho fica na tela da vitrine (0..1, a partir do canto inferior esquerdo).")]
        [SerializeField] Vector2 _showcaseNestOnScreen = new Vector2(0.70f, 0.45f);

        static readonly int[] SpeedSteps = { 1, 3, 8 };
        /// <summary>
        /// O que o pincel faz: marcar terra para as formigas cavarem, espaço vazio para elas preencherem, a sala onde
        /// a rainha pode ficar ou a sala onde os nutrientes são guardados. Plantas e água da superfície só são coletadas com
        /// a marca de Coletar. A ordem casa com <see cref="BrushTint"/>.
        /// </summary>
        enum BrushMode
        {
            Dig, Build, QueenRoom, NutrientRoom, NurseryRoom, WasteRoom, Finger, DewRoom, FoodStore, BlockStore, WaterStore, GlowMushroom,
            FarmRoom, SandStore, MushroomStore, LitterStore, NectarStore, OreStore, Smelter, Forge, Armory, Wardrobe,
            WasteLeavesRoom, WasteDirtRoom, WasteNutrientRoom, Collect, SoldierPost, SpitterPost, Repair,
            // Fortificar (REQ-104): um pincel por material, na ordem dos valores de Fortification (Fortify = terra batida).
            Fortify, FortifyStone, FortifyCopper, FortifyIron, FortifyGold,
            // Escola (REQ-112, documento 50).
            School,
            // Depósito de nutrientes (REQ-115): no fim, para não renumerar os pincéis.
            NutrientStore,
            // Cozinha (REQ-117).
            Kitchen,
            // Área de resíduos de areia e água em terra fofa (REQ-120).
            WasteSoilRoom,
            // Hospital (REQ-142).
            Hospital,
            // Chicote (2026-12-14): mora no FERRAMENTAS, abaixo do Dedo.
            Whip,
        }

        static readonly string[] BrushLabels =
        {
            "Cavar", "Construir", "Sala da rainha", "Sala de nutrientes", "Berçário", "Restos em folhas", "Dedo", "Gotas de orvalho",
            "Depósito de alimentos", "Depósito de construção", "Depósito de água", "Cogumelo luminoso", "Fazenda de pulgões",
            "Depósito de areia", "Depósito de cogumelos", "Depósito de serapilheira", "Depósito de néctar", "Depósito de minério", "Fundição", "Forja",
            "Armazém de ferramentas e armas", "Armazém de roupas e armaduras", "Folhas em água", "Terra em areia e água", "Folhas em nutrientes",
            "Coletar", "Vigia do soldado", "Vigia da cuspideira", "Reparar",
            "Terra batida", "Pedra", "Placa de cobre", "Placa de ferro", "Placa de ouro", "Escola", "Depósito de nutrientes",
            "Cozinha", "Areia e água em terra fofa", "Hospital", "Chicote",
        };
        static readonly string[] WeatherLabels = { "Seco", "Chuva leve", "Chuva forte" };

        PixelGrid _grid;
        GranularSimulation _simulation;
        RainSimulation _rain;
        readonly List<Vector2Int> _rainLandings = new List<Vector2Int>();
        WaterSimulation _water;
        VegetationSimulation _vegetation;
        LitterFall _litter;
        NectarDrip _nectar;
        LooseOreFall _oreFall;
        AntColony _colony;
        MenuShowcase _showcaseDirector;
        TerrainLayout _layout;
        TerrainGenerator _generator;
        RectInt _startArea;
        float _accumulator;
        int _speedIndex;
        Vector2Int _brushCell;
        BrushMode _brushMode;
        bool _pointerOverWorld;
        bool _paused;
        /// <summary>HUD de depuração (IMGUI, com contadores de simulação); o HUD de jogo é o <c>AntFarmHud</c> (uGUI). F2 alterna (F1 é o cheat de formigas).</summary>
        [SerializeField] bool _showDebugHud;
        Rect _hudRect = new Rect(10, 10, 340, 640);
        /// <summary>Painel de estatísticas de desempenho e simulação (F11); desligado por padrão.</summary>
        bool _showStats;
        /// <summary>Linhas dos blocos (<see cref="PixelGrid.ChunkSize"/> células) por cima do mapa (Ctrl+F11), para depuração.</summary>
        bool _showChunkLines;
        static readonly Color ChunkLineColor = new Color(0.2f, 0.9f, 1f, 0.35f);
        static readonly Color ChunkLineMajorColor = new Color(1f, 0.85f, 0.2f, 0.6f);
        /// <summary>De quantos em quantos blocos a linha é destacada (ajuda a contar).</summary>
        const int ChunkMajorEvery = 4;
        readonly SimStatsOverlay _statsOverlay = new SimStatsOverlay();
        /// <summary>Captura de desempenho em arquivo (Shift+F11), para medir na build (PerformanceGuide).</summary>
        readonly PerfCapture _perfCapture = new PerfCapture();
        readonly TermiteMarkers _termiteMarkers = new TermiteMarkers();

        void OnDestroy()
        {
            _termiteMarkers.Destroy();
            if (_colony != null)
            {
                _colony.Sfx -= PlayColonySfx;
                _colony.Fx -= PlayColonyFx;
                _colony.NutrientsSpent -= RelayNutrientsSpent;
                _colony.Damaged -= RelayDamaged;
                _colony.AntCorpseEaten -= RelayAntCorpseEaten;
                _colony.QueenNutrientsCredited -= RelayQueenNutrientsCredited;
            }
            // O serviço de áudio sobrevive às cenas: a chuva da partida não pode continuar no menu.
            GameAudio.SetLoop(SfxId.Rain, 0f);
        }

        /// <summary>Som da colônia: o que tem célula soa pela distância ao centro da câmera e pelo zoom; o resto, igual em todo o mapa.</summary>
        void PlayColonySfx(SfxId id, Vector2Int? cell)
        {
            if (cell == null || _camera == null)
            {
                GameAudio.Play(id);
                return;
            }
            float volume = SpatialSfxVolume(cell.Value, out float pan);
            GameAudio.Play(id, volume, pan);
        }

        /// <summary>
        /// Volume (0 a 1) e lado de um som na célula, pela vista atual. A distância é medida em meias-telas (elipse da vista),
        /// então aproximar o zoom encolhe o alcance em células; o zoom afastado ainda abaixa tudo, para a colônia inteira
        /// à vista não virar um ruído só.
        /// </summary>
        float SpatialSfxVolume(Vector2Int cell, out float pan)
        {
            float halfHeight = Mathf.Max(0.01f, _camera.orthographicSize);
            float halfWidth = halfHeight * Mathf.Max(0.01f, _camera.aspect);
            Vector3 offset = CellToWorld(cell) - _camera.transform.position;
            float dx = offset.x / halfWidth, dy = offset.y / halfHeight;
            pan = Mathf.Clamp(dx, -1f, 1f) * _sfxPanAmount;
            float distance = Mathf.Sqrt(dx * dx + dy * dy);
            float reach = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_sfxFullVolumeRadius, _sfxHearingRange, distance));
            float zoom = Mathf.Clamp(_sfxNearHalfHeight / halfHeight, _sfxFarZoomVolume, 1f);
            return reach * zoom;
        }

        WorldFx _worldFx;
        // Escurecer, céu cinza e raios da tempestade; criado ao iniciar a partida, sem referência na cena.
        StormAtmosphere _stormAtmosphere;

        /// <summary>Repasse dos fatos visuais da colônia para quem desenha por cima (HUD: números flutuantes). Só na partida, não no menu.</summary>
        public event Action<FxId, Vector2Int, CellMaterial> ColonyFx;

        /// <summary>Câmera do mundo (para ancorar textos da UI em células).</summary>
        public Camera WorldCamera => _camera;

        /// <summary>Centro da célula no mundo.</summary>
        public Vector3 CellToWorld(Vector2Int cell) => _view.transform.position + new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f);

        void PlayColonyFx(FxId id, Vector2Int cell, CellMaterial material)
        {
            _worldFx?.Play(id, cell, material);
            ColonyFx?.Invoke(id, cell, material);
        }

        /// <summary>Repasse de <c>AntColony.NutrientsSpent</c> (quanto foi gasto) para o HUD. Só na partida.</summary>
        public event Action<int> ColonyNutrientsSpent;

        /// <summary>Repasse de <see cref="AntColony.Damaged"/> (números de dano no HUD). Inscreva e remova de forma simétrica.</summary>
        public event Action<DamageHit> ColonyDamaged;

        void RelayDamaged(DamageHit hit) => ColonyDamaged?.Invoke(hit);

        /// <summary>Repasse de <see cref="AntColony.AntCorpseEaten"/> (nutrientes recuperados, célula da rainha) para o HUD. Só na partida.</summary>
        public event Action<int, Vector2Int> ColonyAntCorpseEaten;

        void RelayAntCorpseEaten(int amount, Vector2Int cell) => ColonyAntCorpseEaten?.Invoke(amount, cell);

        /// <summary>Repasse de <see cref="AntColony.QueenNutrientsCredited"/> (nutrientes creditados, célula da rainha) para o HUD. Só na partida.</summary>
        public event Action<int, Vector2Int> ColonyQueenNutrientsCredited;

        void RelayQueenNutrientsCredited(int amount, Vector2Int cell) => ColonyQueenNutrientsCredited?.Invoke(amount, cell);

        // Vida de cada formiga para a barra sobre a cabeça (criado uma vez: o desenho chama a cada quadro).
        Func<Ant, float> _antHealth;

        void RelayNutrientsSpent(int amount) => ColonyNutrientsSpent?.Invoke(amount);

        /// <summary>Clique no mundo recusado (na célula dada): par visual do <c>SfxId.UiDeny</c>, desenhado pelo HUD.</summary>
        public event Action<Vector2Int> WorldDenied;

        void DenyAt(Vector2Int cell)
        {
            GameAudio.Play(SfxId.UiDeny);
            WorldDenied?.Invoke(cell);
        }

        /// <summary>Chuva em laço conforme o clima (nada no fundo do menu); o volume de efeitos é aplicado pelo <see cref="GameAudio"/>.</summary>
        void ApplyWeatherSound()
        {
            float level = _showcase ? 0f : _weather == Weather.Clear ? 0f : _weather == Weather.LightRain ? 0.35f : 0.8f;
            GameAudio.SetLoop(SfxId.Rain, level * RainListenFactor());
        }

        /// <summary>
        /// Quanto da chuva se ouve pela vista (0 a 1): ela cai no chão da superfície, então soa cheia com o chão na tela,
        /// abafa conforme a câmera desce no formigueiro (distância do chão à borda da vista, em meias-telas) e abaixa com o
        /// zoom afastado, na mesma proporção dos sons da colônia (<see cref="SpatialSfxVolume"/>).
        /// </summary>
        float RainListenFactor()
        {
            if (_camera == null || _grid == null)
                return 1f;
            float halfHeight = Mathf.Max(0.01f, _camera.orthographicSize);
            Vector3 cam = _camera.transform.position;
            int column = Mathf.Clamp(Mathf.FloorToInt(cam.x - _view.transform.position.x), 0, _grid.Width - 1);
            float groundY = _view.transform.position.y + _grid.GetSurfaceY(column) + 1f;
            float beyondView = Mathf.Max(0f, Mathf.Abs(groundY - cam.y) / halfHeight - 1f);
            float depth = Mathf.Lerp(1f, _rainDeepVolume, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, _sfxHearingRange, beyondView)));
            float zoom = Mathf.Clamp(_sfxNearHalfHeight / halfHeight, _sfxFarZoomVolume, 1f);
            return depth * zoom;
        }

        /// <summary>
        /// Aviso da mudança de clima durante a partida: primeiras gotas quando começa a chover e trovão quando a chuva vira
        /// forte. O fim da chuva é o próprio laço sumindo. Carregar um save já chovendo não avisa (não passa por aqui).
        /// </summary>
        void PlayWeatherCue(Weather before)
        {
            if (_showcase || _weather == before)
                return;
            if (_weather == Weather.HeavyRain)
            {
                // A tempestade chega com um raio: clarão (conforme os efeitos visuais) e trovão.
                _stormAtmosphere?.Strike();
                GameAudio.Play(SfxId.Thunder);
            }
            else if (before == Weather.Clear)
                GameAudio.Play(SfxId.RainStart);
        }
        const float StatsPanelWidth = 430f;
        const float StatsPanelHeight = 800f;
        readonly MatchTimer _matchTimer = new MatchTimer();
        bool _gameOverRecorded;
        // Barras de progresso do que é produzido (KI-026); criado ao iniciar, sem referência na cena.
        ProgressBarsView _progressBars;
        // Abaixo disto (pixels da tela por célula; o zoom inicial é 16) as barras somem: de longe viram riscos ilegíveis.
        const float BarsMinPixelsPerCell = 10f;
        /// <summary>Teto de barras de HP por frame (uma chuva forte pode danificar muitas obras de uma vez).</summary>
        const int MaxHealthBars = 256;
        readonly List<AntColony.CutProgress> _cutProgress = new List<AntColony.CutProgress>();
        // Itens das áreas de resíduos com barra, no máximo MaxWasteBars por frame (uma barra por item, 2026-12-12).
        const int MaxWasteBars = 256;
        readonly List<AntColony.WasteProgress> _wasteProgress = new List<AntColony.WasteProgress>();
        string _saveStatus;
        float _saveStatusUntil;

        readonly Stopwatch _stopwatch = new Stopwatch();
        float _simMsSmoothed;
        float _renderMsSmoothed;

        public PixelGrid Grid => _grid;
        public AntColony Colony => _colony;
        public MapSource Source => _mapSource;
        public Texture2D Map => _map;
        public AntFarmView View => _view;
        public MatchTimer Timer => _matchTimer;
        public TerrainLayout Layout => _layout;

        /// <summary>Sobe a cada mapa novo ou save carregado: quem guarda posições do mundo (tutorial) descarta o que tinha.</summary>
        public int Generation { get; private set; }

        /// <summary>A partida começou de um save (Continuar no menu principal): o tutorial não roda.</summary>
        public bool StartedFromSave { get; private set; }

        /// <summary>
        /// A cena foi aberta pelo menu principal (Novo jogo ou Continuar). Falso ao abrir a cena AntFarm direto no Editor:
        /// o tutorial só roda vindo do menu.
        /// </summary>
        public bool StartedFromMenu { get; private set; }

        /// <summary>O jogador escolheu Jogar tutorial no Novo jogo do menu principal (Pular tutorial ou Continuar deixam falso).</summary>
        public bool TutorialRequested { get; private set; }

        /// <summary>
        /// O mapa atual é o começo do tutorial (REQ-182): rainha e <c>ColonySettings.TutorialAnts</c> operárias na superfície,
        /// sem poço, câmara nem montes. Só o primeiro mapa procedural de uma partida com Jogar tutorial; regenerar volta ao padrão.
        /// </summary>
        public bool TutorialStart { get; private set; }

        /// <summary>
        /// Dificuldade da colônia: a escolhida no Novo jogo ou a do save (Continuar e carregar). Fixa até o fim da colônia;
        /// regenerar o mapa na cena mantém a atual. Normal ao abrir a cena direto no Editor e na vitrine do menu.
        /// </summary>
        public Menu.GameDifficulty Difficulty { get; private set; }

        /// <summary>Vitrine do menu principal: sem jogador, sem HUD de partida.</summary>
        public bool Showcase => _showcase;

        // ---------------------------------------------------------------- enquadramento da câmera (tutorial)

        /// <summary>Meia altura da vista (células) que enquadra <paramref name="cells"/> ocupando <paramref name="fill"/> da tela.</summary>
        float FitHalfHeight(Rect cells, float fill)
        {
            float aspect = Mathf.Max(0.01f, _camera.aspect);
            return Mathf.Max(cells.height * 0.5f / fill, cells.width * 0.5f / (fill * aspect));
        }

        /// <summary>
        /// Desloca a câmera com suavidade até enquadrar <paramref name="cells"/> (em células da grade), ocupando
        /// <paramref name="fill"/> da tela, com o centro dele em <paramref name="screenCenter01"/> (0..1 da tela).
        /// </summary>
        public void FrameCells(Rect cells, float seconds, float fill = 0.5f, Vector2? screenCenter01 = null)
        {
            Vector2 at = screenCenter01 ?? new Vector2(0.5f, 0.5f);
            _cameraControl.HalfHeightRange(Mathf.Max(0.01f, _camera.aspect), out float min, out float max);
            float half = Mathf.Clamp(FitHalfHeight(cells, fill), min, max);
            float aspect = Mathf.Max(0.01f, _camera.aspect);
            Vector3 origin = _view.transform.position;
            var center = new Vector2(origin.x + cells.center.x - (at.x - 0.5f) * 2f * half * aspect,
                                     origin.y + cells.center.y - (at.y - 0.5f) * 2f * half);
            _cameraControl.MoveTo(_camera, center, half, seconds);
        }

        /// <summary>
        /// Desliza a câmera até a célula <paramref name="cell"/> (coordenadas da grade, aceita fração), no zoom de agora. Usado
        /// pelo VER PROBLEMA da janela de avisos (REQ-180).
        /// </summary>
        public void FocusCell(Vector2 cell, float seconds)
        {
            Vector3 origin = _view.transform.position;
            var center = new Vector2(origin.x + cell.x + 0.5f, origin.y + cell.y + 0.5f);
            _cameraControl.MoveTo(_camera, center, _camera.orthographicSize, seconds);
        }

        /// <summary>Começa pela vista mais aberta e desce suavemente até <see cref="FrameCells"/>.</summary>
        public void FrameCellsFromOverview(Rect cells, float seconds, float fill = 0.5f, Vector2? screenCenter01 = null)
        {
            _cameraControl.SnapToOverview(_camera);
            FrameCells(cells, seconds, fill, screenCenter01);
        }

        public static int SpeedCount => SpeedSteps.Length;
        public static int SpeedMultiplier(int index) => SpeedSteps[index];
        public int SpeedIndex => _speedIndex;
        public bool Paused => _paused;

        /// <summary>Escolhe a velocidade (índice de <see cref="SpeedMultiplier"/>) e retoma a partida se estava pausada.</summary>
        public void SetSpeed(int index)
        {
            _speedIndex = Mathf.Clamp(index, 0, SpeedSteps.Length - 1);
            _paused = false;
        }

        /// <summary>Pausa a simulação (o cronômetro, a câmera e o input seguem em tempo real).</summary>
        public void SetPaused(bool paused) => _paused = paused;

        /// <summary>
        /// Com um menu em tela cheia aberto (ESC), atalhos de teclado, câmera e pincel ficam travados. Quem abre o menu
        /// liga e quem fecha desliga.
        /// </summary>
        public bool InputLocked { get; set; }

        public static int BrushCount => BrushLabels.Length;
        public static string BrushLabel(int index) => BrushLabels[index];

        /// <summary>
        /// O pincel pinta um dos modos da área de resíduos (restos em folhas, folhas em água, terra em areia e água): cada um é
        /// um ambiente com limite de área próprio, como os depósitos, e mora no submenu RESÍDUOS do HUD. Pintar por cima de uma
        /// área com outro modo troca o modo da célula.
        /// </summary>
        public static bool IsWasteBrush(int index) =>
            index == (int)BrushMode.WasteRoom || index == (int)BrushMode.WasteLeavesRoom || index == (int)BrushMode.WasteDirtRoom ||
            index == (int)BrushMode.WasteNutrientRoom || index == (int)BrushMode.WasteSoilRoom;

        /// <summary>
        /// Pincel Fortificar de um material (REQ-104, 2026-12-03): terra batida, pedra ou placa de cobre, ferro ou ouro. Mora no
        /// submenu FORTIFICAR do HUD.
        /// </summary>
        public static bool IsFortifyBrush(int index) => index >= (int)BrushMode.Fortify && index <= (int)BrushMode.FortifyGold;

        /// <summary>Material (valor de <see cref="Fortification"/>) que o pincel Fortificar marca; 0 se não é um deles.</summary>
        public static byte FortifyValueOf(int index) =>
            IsFortifyBrush(index) ? (byte)(Fortification.Earth + index - (int)BrushMode.Fortify) : (byte)0;

        /// <summary>O pincel pinta um dos depósitos (alimentos, construção, água...): mora no submenu DEPÓSITO do HUD.</summary>
        public static bool IsDepotBrush(int index) =>
            index >= (int)BrushMode.FoodStore && index <= (int)BrushMode.WaterStore || index == (int)BrushMode.SandStore ||
            index == (int)BrushMode.MushroomStore || index == (int)BrushMode.LitterStore || index == (int)BrushMode.NectarStore ||
            index == (int)BrushMode.OreStore || index == (int)BrushMode.Armory || index == (int)BrushMode.Wardrobe ||
            index == (int)BrushMode.NutrientStore;

        /// <summary>Índice do pincel da fazenda de pulgões (liberado pela câmara A0).</summary>
        public const int FarmBrushIndex = (int)BrushMode.FarmRoom;

        /// <summary>Pincéis que o tutorial guiado destaca no submenu (REQ-182).</summary>
        public const int FingerBrushIndex = (int)BrushMode.Finger, DigBrushIndex = (int)BrushMode.Dig,
            CollectBrushIndex = (int)BrushMode.Collect, LeafNutrientBrushIndex = (int)BrushMode.WasteNutrientRoom,
            QueenRoomBrushIndex = (int)BrushMode.QueenRoom;

        /// <summary>O ambiente com limite de área (KI-043) que o pincel pinta; false para cavar, construir e dedo.</summary>
        public static bool TryGetPaintRoom(int index, out PaintRoom room)
        {
            switch ((BrushMode)index)
            {
                case BrushMode.QueenRoom: room = PaintRoom.Queen; return true;
                case BrushMode.NutrientRoom: room = PaintRoom.Nutrient; return true;
                case BrushMode.NurseryRoom: room = PaintRoom.Nursery; return true;
                case BrushMode.WasteRoom: room = PaintRoom.Waste; return true;
                case BrushMode.WasteLeavesRoom: room = PaintRoom.WasteLeaves; return true;
                case BrushMode.WasteDirtRoom: room = PaintRoom.WasteDirt; return true;
                case BrushMode.WasteNutrientRoom: room = PaintRoom.WasteNutrient; return true;
                case BrushMode.WasteSoilRoom: room = PaintRoom.WasteSoil; return true;
                case BrushMode.DewRoom: room = PaintRoom.Dew; return true;
                case BrushMode.FoodStore: room = PaintRoom.FoodStore; return true;
                case BrushMode.BlockStore: room = PaintRoom.BlockStore; return true;
                case BrushMode.WaterStore: room = PaintRoom.WaterStore; return true;
                case BrushMode.FarmRoom: room = PaintRoom.Farm; return true;
                case BrushMode.SandStore: room = PaintRoom.SandStore; return true;
                case BrushMode.MushroomStore: room = PaintRoom.MushroomStore; return true;
                case BrushMode.LitterStore: room = PaintRoom.LitterStore; return true;
                case BrushMode.NectarStore: room = PaintRoom.NectarStore; return true;
                case BrushMode.OreStore: room = PaintRoom.OreStore; return true;
                case BrushMode.Smelter: room = PaintRoom.Smelter; return true;
                case BrushMode.Forge: room = PaintRoom.Forge; return true;
                case BrushMode.Armory: room = PaintRoom.Armory; return true;
                case BrushMode.Wardrobe: room = PaintRoom.Wardrobe; return true;
                case BrushMode.SoldierPost: room = PaintRoom.SoldierPost; return true;
                case BrushMode.SpitterPost: room = PaintRoom.SpitterPost; return true;
                case BrushMode.School: room = PaintRoom.School; return true;
                case BrushMode.NutrientStore: room = PaintRoom.NutrientStore; return true;
                case BrushMode.Kitchen: room = PaintRoom.Kitchen; return true;
                case BrushMode.Hospital: room = PaintRoom.Hospital; return true;
                default: room = default; return false;
            }
        }
        public int BrushIndex => (int)_brushMode;

        /// <summary>O pincel atual é o dedo (o HUD troca o cursor do sistema enquanto ele estiver ativo).</summary>
        public bool FingerSelected => _brushMode == BrushMode.Finger;

        /// <summary>Índice do pincel Chicote (o HUD anima a recarga no botão dele).</summary>
        public const int WhipBrushIndex = (int)BrushMode.Whip;

        // Hora (Time.unscaledTime) em que o chicote volta a funcionar.
        float _whipReadyAt;

        /// <summary>Recarga do chicote que falta, de 0 (pronto) a 1 (acabou de usar), em tempo real.</summary>
        public float WhipCooldown01
        {
            get
            {
                float total = _colony != null ? _colony.RaidSettings.WhipCooldownSeconds : 0f;
                return total > 0f ? Mathf.Clamp01((_whipReadyAt - Time.unscaledTime) / total) : 0f;
            }
        }

        /// <summary>Disparado a cada chicotada aceita (o HUD dá o tranco no botão).</summary>
        public event System.Action Whipped;

        /// <summary>Clique do chicote recusado porque a recarga não acabou (o HUD treme o botão).</summary>
        public event System.Action WhipStillCooling;

        /// <summary>O ponteiro está sobre o mapa, e não sobre o HUD, e o input está liberado.</summary>
        public bool PointerOverWorld => _pointerOverWorld;

        /// <summary>Célula do mapa sob o mouse (vale com <see cref="PointerOverWorld"/>); a mesma da mira do pincel.</summary>
        public Vector2Int PointerCell => _brushCell;

        /// <summary>
        /// O pincel pode ser usado agora: o de sala só com a sala liberada na árvore (documento 49, <see cref="AntColony.RoomUnlocked"/>);
        /// cavar, construir, o dedo e o cogumelo luminoso sempre.
        /// </summary>
        public bool IsBrushUnlocked(int index) => _colony == null || BrushUnlocked(_colony, index);

        /// <summary>A regra de <see cref="IsBrushUnlocked"/> para uma colônia (os testes de habilidade usam esta).</summary>
        public static bool BrushUnlocked(AntColony colony, int index) =>
            IsFortifyBrush(index) ? colony.Effects.FortifyTier >= Fortification.TierOf(FortifyValueOf(index))
            : !TryGetPaintRoom(index, out PaintRoom room) || colony.RoomUnlocked(room);

        /// <summary>Índice do primeiro pincel Fortificar (terra batida, REQ-104): travado até a câmara FT da árvore.</summary>
        public static int FortifyBrushIndex => (int)BrushMode.Fortify;

        public void SetBrush(int index)
        {
            index = Mathf.Clamp(index, 0, BrushLabels.Length - 1);
            if (!IsBrushUnlocked(index))
                return;
            _brushMode = (BrushMode)index;
            // Pincel de ambiente com uma sala escolhida pelo Dedo: a ficha fecha e o destaque passa às salas do ambiente
            // (pedido do desenvolvedor em 2026-12-14).
            if (TryGetPaintRoom(index, out _))
                ClearInspect();
        }

        /// <summary>Último aviso de salvar/carregar enquanto ainda vale (5 s); vazio depois.</summary>
        public string SaveStatus => !string.IsNullOrEmpty(_saveStatus) && Time.unscaledTime < _saveStatusUntil ? _saveStatus : string.Empty;

        void Awake()
        {
            if (_camera == null)
                _camera = Camera.main;
            if (_camera == null || _view == null)
            {
                Debug.LogError($"{name}: AntFarmGame precisa de uma Camera e de um AntFarmView atribuídos no Inspector " +
                               "(rode Incrementant/Setup/Criar cena AntFarm).", this);
                enabled = false;
                return;
            }
            if (_mapSource == MapSource.Image && !ValidateMapReferences())
            {
                enabled = false;
                return;
            }
            if (_cultivationView == null)
            {
                // Cenas montadas antes dos canteiros não têm o componente: os sprites são gerados por código, então basta criá-lo.
                var cultivation = new GameObject("Cultivation");
                cultivation.transform.SetParent(transform, false);
                _cultivationView = cultivation.AddComponent<CultivationView>();
            }
            if (!_showcase)
            {
                var bars = new GameObject("ProgressBars");
                bars.transform.SetParent(transform, false);
                _progressBars = bars.AddComponent<ProgressBarsView>();
                _progressBars.Art = _progressBarArt;
            }
            if (_antsView != null)
                _antsView.ProgressArt = _progressBarArt;
            // Continuar (menu principal): o save é lido antes de gerar o mundo, para não gerar o mapa duas vezes.
            StartedFromMenu = !_showcase && Menu.GameLaunch.ConsumeFromMenu();
            TutorialRequested = !_showcase && Menu.GameLaunch.ConsumeTutorial();
            Difficulty = _showcase ? Menu.GameDifficulty.Normal : Menu.GameLaunch.ConsumeDifficulty();
            GameSnapshot continued = _showcase ? null : ReadSaveRequestedByMenu();
            StartedFromSave = continued != null;
            Regenerate(continued);
        }

        /// <summary>
        /// O save mais recente que serve (save rápido, auto-save ou a cópia anterior do auto-save), se o menu principal pediu
        /// Continuar; senão null (colônia nova). Um save corrompido ou incompatível é pulado e o seguinte é tentado.
        /// </summary>
        GameSnapshot ReadSaveRequestedByMenu()
        {
            if (!Menu.GameLaunch.ConsumeContinue())
                return null;
            foreach (string path in SaveStorage.ContinueCandidates())
            {
                try
                {
                    GameSnapshot snapshot = SaveStorage.Read(path);
                    string problem = DescribeIncompatibility(snapshot);
                    if (problem != null)
                    {
                        Debug.LogWarning($"{name}: o save '{path}' não pôde ser continuado ({problem}).", this);
                        continue;
                    }
                    ShowSaveStatus(Loc.T("save.loaded", MatchTimer.Format(snapshot.MatchSeconds)));
                    return snapshot;
                }
                catch (Exception e)
                {
                    Debug.LogError($"{name}: falha ao continuar de '{path}': {e}", this);
                }
            }
            Debug.LogWarning($"{name}: nenhum save pôde ser continuado; começando uma colônia nova.", this);
            return null;
        }

        bool ValidateMapReferences()
        {
            if (_map == null)
            {
                Debug.LogError($"{name}: modo de mapa Image sem imagem atribuída em Map " +
                               "(atribua um PNG de Assets/Project/Art/Maps ou troque para Procedural).", this);
                return false;
            }
            if (!_map.isReadable)
            {
                Debug.LogError($"{name}: o mapa '{_map.name}' precisa de Read/Write ativo no importador " +
                               "(mapas em Assets/Project/Art/Maps recebem isso automaticamente).", _map);
                return false;
            }
            if (_nestMarker == null || _dumpStartMarker == null || _dumpEndMarker == null)
            {
                Debug.LogError($"{name}: no modo Image, os marcadores de ninho e de despejo são obrigatórios " +
                               "(rode Incrementant/Setup/Criar cena AntFarm).", this);
                return false;
            }
            return true;
        }

        /// <summary>
        /// Gera um mapa procedural (ou recarrega a imagem da cena) e reinicia a colônia e o cronômetro. Com
        /// <paramref name="snapshot"/>, usa a seed do save e aplica o estado salvo por cima do mapa regenerado.
        /// </summary>
        void Regenerate(GameSnapshot snapshot = null)
        {
            // A colônia que sai de cena entra no histórico de durações (KI-040); a que acabou já entrou em Update.
            if (!_showcase && _colony != null && !_gameOverRecorded)
                ColonyHistory.Record(_seed, _matchTimer.Seconds, _colony.GameOver);
            _gameOverRecorded = false;
            // Começo do tutorial só no primeiro mapa da partida (Generation 0), nunca num save nem no mapa por imagem.
            TutorialStart = TutorialRequested && snapshot == null && Generation == 0 && _mapSource != MapSource.Image;
            if (snapshot != null)
            {
                _seed = snapshot.Seed;
                Difficulty = (Menu.GameDifficulty)snapshot.Difficulty;
            }
            else if (_randomizeSeed)
                _seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);

            if (_mapSource == MapSource.Image)
            {
                _grid = TerrainMapCodec.Decode(_map.GetPixels32(), _map.width, _map.height);
                _layout = LayoutFromMarkers();
                _generator = null;
                _startArea = new RectInt(0, 0, _grid.Width, _grid.Height);
                _grid.NoteOpenSurfaces(_startArea); // o mapa desenhado já vem com as bocas do formigueiro
            }
            else
            {
                // O mundo inteiro é alocado de uma vez, mas só a área inicial é gerada; o resto vem com a câmera.
                _startArea = _terrainSettings.StartArea;
                _grid = new PixelGrid(_terrainSettings.WorldWidth, _terrainSettings.WorldHeight);
                _generator = new TerrainGenerator(_terrainSettings, _seed, _grid.Width, _grid.Height, _startArea, _terrainSettings.SkyHeadroom);
                _layout = _generator.Begin(_grid, carveNest: !TutorialStart);
            }
            _simulation = new GranularSimulation();
            // O fundo do menu não tem tempestade automática (e nem cupins).
            _rain = new RainSimulation(_rainSettings, _seed) { Weather = _weather, AutomaticStorms = _rainSettings.AutomaticStorms && !_showcase };
            _water = new WaterSimulation(_waterSettings, _grid, _seed);
            snapshot?.ApplyTo(_grid);
            snapshot?.ApplyTo(_rain);
            snapshot?.ApplyTo(_water);
            _weather = _rain.Weather;
            // As plantas nascem em EnsureGenerated (Populate), coluna a coluna; as do save já estão nas células. Com o
            // cenário, a forma de cada planta na grade é a silhueta do sprite de grama/trevo sorteado para ela.
            _vegetation = _scenery != null
                ? new VegetationSimulation(_vegetationSettings, _seed, _layout, _grid.Width,
                                           _scenery.PlantShapes(PlantKind.Grass), _scenery.PlantShapes(PlantKind.Leafy),
                                           _scenery.PlantShapes(PlantKind.Flower), _grid.Biomes)
                : new VegetationSimulation(_vegetationSettings, _seed, _layout, _grid.Width, biomes: _grid.Biomes);
            _litter = new LitterFall(_litterSettings, _seed);
            _nectar = new NectarDrip(_nectarSettings, _seed);
            _oreFall = new LooseOreFall(_oreFallSettings);
            // Sons do mundo pela vista, como os da colônia (as três simulações são recriadas a cada mapa); o fundo do menu é mudo.
            if (!_showcase)
            {
                _litter.Fell += (x, y) => PlayColonySfx(SfxId.LeafFall, new Vector2Int(x, y));
                _nectar.Dripped += (x, y) => PlayColonySfx(SfxId.SweetDrip, new Vector2Int(x, y));
                _oreFall.Landed += (x, y) => PlayColonySfx(SfxId.OreFall, new Vector2Int(x, y));
            }
            if (snapshot != null)
            {
                _vegetation.RootOnLowestBase = snapshot.PlantRootOnLowestBase;
                _vegetation.MarkPopulated(_grid.Active, snapshot.PlantSpacing ? _grid : null);
                snapshot.ApplyTo(_vegetation);
            }
            if (_colony != null)
            {
                _colony.Sfx -= PlayColonySfx;
                _colony.Fx -= PlayColonyFx;
                _colony.NutrientsSpent -= RelayNutrientsSpent;
                _colony.Damaged -= RelayDamaged;
                _colony.AntCorpseEaten -= RelayAntCorpseEaten;
                _colony.QueenNutrientsCredited -= RelayQueenNutrientsCredited;
            }
            // A forma do corpo morto vem da arte; registrada antes de o save trazer um corpo de versão antiga.
            if (_antsView != null)
                _antsView.RegisterPreyShapes();
            _colony = new AntColony(_grid, _colonySettings, _layout, _seed, TutorialStart ? _colonySettings.TutorialAnts : -1)
            {
                RaidSettings = _raidSettings, RaidsEnabled = _termiteRaids && Menu.GameDifficultyScales.HasThreats(Difficulty), Difficulty = Difficulty,
                CaterpillarsEnabled = !_showcase, // a lagarta não é ameaça: vem também no Aprendiz (documento 56)
                EarthwormsEnabled = !_showcase, // a minhoca também não (REQ-235)
            };
            _colony.AttachVegetation(_vegetation);
            snapshot?.ApplyTo(_colony);
            // O fundo do menu é mudo; na partida a colônia avisa os sons e o jogo toca.
            if (!_showcase)
            {
                _colony.Sfx += PlayColonySfx;
                if (_worldFx == null)
                    _worldFx = WorldFx.Create(transform, _camera, _view.transform);
                if (_stormAtmosphere == null)
                    _stormAtmosphere = StormAtmosphere.Create(transform, _stormLook, _scenery);
                _colony.Fx += PlayColonyFx;
                _colony.NutrientsSpent += RelayNutrientsSpent;
                _colony.Damaged += RelayDamaged;
                _colony.AntCorpseEaten += RelayAntCorpseEaten;
                _colony.QueenNutrientsCredited += RelayQueenNutrientsCredited;
            }
            ApplyWeatherSound();
            _showcaseDirector = _showcase ? MenuShowcase.Prepare(_grid, _colony, _layout, _seed) : null;
            // Mapa novo ou save sem área de resíduos liberada: o pincel volta a um que existe.
            if (!IsBrushUnlocked((int)_brushMode))
                _brushMode = BrushMode.Dig;
            _matchTimer.Set(snapshot?.MatchSeconds ?? 0.0);
            _accumulator = 0f;
            Generation++;
            ResetAutoSave();

            Vector3 origin = _view.transform.position;
            float skyAbove = _cameraMargin + _cameraSkyHeadroom;
            var bounds = new Rect(origin.x, origin.y, _grid.Width, _grid.Height + skyAbove);
            // A vista inicial enquadra só o solo e o céu de sempre; as linhas de céu extras (SkyHeadroom) ficam para cima.
            int skyHeadroom = _generator != null ? _terrainSettings.SkyHeadroom : 0;
            var startView = new Rect(origin.x + _startArea.x, origin.y + _startArea.y, _startArea.width, _startArea.height - skyHeadroom);
            // Começa perto, no ninho (zoom inicial por célula em MapCamera); o zoom abre até a área inicial inteira.
            var focus = new Vector2(origin.x + _layout.Nest.x + 0.5f, origin.y + _layout.Nest.y + 0.5f);
            _cameraControl.Reset(_camera, bounds, startView, _cameraMargin, focus);
            if (_showcase)
                FrameShowcase(origin);

            _view.Initialize(_grid, transparentSky: _scenery != null, skyBaseY: _startArea.yMin, plantsAsSprites: _scenery != null);
            if (_antsView != null)
                _antsView.SetTileAtlas(_view.TileAtlas, _view.TileToneStrength);
            if (_scenery != null)
            {
                _scenery.SetTileAtlas(_view.TileAtlas);
                // Laguinhos: no procedural vêm do gerador (inclusive os ainda não gerados); na imagem, da água pintada.
                TerrainGenerator generator = _generator;
                PixelGrid grid = _grid;
                Func<int, bool> isLake = generator != null
                    ? x => generator.GetLakeLevel(x) >= 0
                    : (Func<int, bool>)(x => grid.HasWater(x, grid.GetSurfaceY(x) + 1));
                _scenery.Build(_grid, _layout, _seed, origin, _startArea.yMin, _camera.transform.position, isLake,
                               Mathf.CeilToInt(skyAbove) + 1);
            }
            EnsureGenerated();
        }

        /// <summary>
        /// Gera os blocos do mundo que a vista (mais a folga) alcança e ainda não existem. A área ativa é sempre um
        /// retângulo que vai até o topo: cresce para os lados e para baixo, até os limites do mundo.
        /// </summary>
        void EnsureGenerated()
        {
            if (_generator != null)
                ExpandToView();
            _vegetation.Populate(_grid);
        }

        void ExpandToView()
        {
            Rect view = LocalViewRect();
            int chunk = _terrainSettings.ChunkSize;
            int margin = _terrainSettings.GenerationMargin;
            int xMin = Mathf.Max(0, FloorTo(Mathf.FloorToInt(view.xMin) - margin, chunk));
            int xMax = Mathf.Min(_grid.Width, CeilTo(Mathf.CeilToInt(view.xMax) + margin, chunk));
            int yMin = Mathf.Max(0, FloorTo(Mathf.FloorToInt(view.yMin) - margin, chunk));

            _generator.Expand(_grid, new RectInt(xMin, yMin, xMax - xMin, _grid.Height - yMin));
        }

        /// <summary>Enquadra o ninho na posição de tela da vitrine, já no zoom dela (sem transição visível: a primeira vista já é a final).</summary>
        void FrameShowcase(Vector3 origin)
        {
            float aspect = Mathf.Max(0.01f, _camera.aspect);
            _cameraControl.HalfHeightRange(aspect, out float min, out float max);
            float half = Mathf.Clamp(_showcaseHalfHeight, min, max);
            Vector2 nest = new Vector2(origin.x + _layout.Nest.x + 0.5f, origin.y + _layout.Nest.y + 0.5f);
            var center = new Vector2(nest.x - (_showcaseNestOnScreen.x - 0.5f) * 2f * half * aspect,
                                     nest.y - (_showcaseNestOnScreen.y - 0.5f) * 2f * half);
            _cameraControl.MoveTo(_camera, center, half, 0.01f);
        }

        static int FloorTo(int value, int step) => Mathf.FloorToInt(value / (float)step) * step;

        static int CeilTo(int value, int step) => Mathf.CeilToInt(value / (float)step) * step;

        /// <summary>Vista da câmera em células, relativa à origem do mapa.</summary>
        Rect LocalViewRect()
        {
            Rect view = MapCamera.ViewRect(_camera);
            Vector3 origin = _view.transform.position;
            view.position -= new Vector2(origin.x, origin.y);
            return view;
        }

        // ---------------------------------------------------------------- save / load

        /// <summary>Grava a partida no save rápido. Devolve false (com a causa no HUD) se não conseguiu.</summary>
        public bool SaveGame()
        {
            if (_colony == null)
                return false;
            try
            {
                SaveStorage.Write(SaveStorage.QuickSavePath, CaptureSnapshot());
                ShowSaveStatus(Loc.T("save.saved", MatchTimer.Format(_matchTimer.Seconds)));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"{name}: falha ao salvar em '{SaveStorage.QuickSavePath}': {e}", this);
                ShowSaveStatus(Loc.T("save.failsave", e.Message));
                return false;
            }
        }

        /// <summary>
        /// Carrega o save rápido. O arquivo é lido e conferido antes de mexer na partida atual: se não servir
        /// (inexistente, corrompido, de outro modo de mapa ou tamanho de mundo), a partida continua intacta.
        /// </summary>
        public bool LoadGame()
        {
            if (_colony == null)
                return false;
            try
            {
                string path = SaveStorage.QuickSavePath;
                if (!System.IO.File.Exists(path))
                {
                    ShowSaveStatus(Loc.T("save.none"));
                    return false;
                }
                GameSnapshot snapshot = SaveStorage.Read(path);
                string problem = DescribeIncompatibility(snapshot);
                if (problem != null)
                {
                    ShowSaveStatus(problem);
                    return false;
                }
                Regenerate(snapshot);
                ShowSaveStatus(Loc.T("save.loaded", MatchTimer.Format(_matchTimer.Seconds)));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"{name}: falha ao carregar '{SaveStorage.QuickSavePath}': {e}", this);
                ShowSaveStatus(Loc.T("save.failload", e.Message));
                return false;
            }
        }

        string DescribeIncompatibility(GameSnapshot snapshot)
        {
            if (snapshot.MapSource != (int)_mapSource)
                return Loc.T("save.othermode");
            int width = _mapSource == MapSource.Image ? _map.width : _terrainSettings.WorldWidth;
            int height = _mapSource == MapSource.Image ? _map.height : _terrainSettings.WorldHeight;
            if (snapshot.GridWidth != width || snapshot.GridHeight != height)
                return Loc.T("save.otherworld", snapshot.GridWidth, snapshot.GridHeight, width, height);
            return null;
        }

        void ShowSaveStatus(string message)
        {
            _saveStatus = message;
            _saveStatusUntil = Time.unscaledTime + 5f;
        }

        void Update()
        {
            if (!_showcase && (_colony == null || !_colony.GameOver))
                _matchTimer.Advance(Time.unscaledDeltaTime);
            if (!_showcase && !_gameOverRecorded && _colony != null && _colony.GameOver)
            {
                _gameOverRecorded = true;
                ColonyHistory.Record(_seed, _matchTimer.Seconds, true);
            }
            UpdateAutoSave();
            // O deslocamento automático (tutorial) anda mesmo com o input travado e toma o lugar do input do jogador.
            bool cameraAutomatic = _cameraControl.StepTransition(_camera, Time.unscaledDeltaTime);
            // Digitando num campo do HUD (busca da Evolução), as teclas são do texto: sem WASD da câmera nem atalhos.
            _typing = SkillTreeScreen.Typing;
            if (!InputLocked && !cameraAutomatic && !_showcase && !_typing)
                _cameraControl.Update(_camera, Time.unscaledDeltaTime, PointerOverHud());
            EnsureGenerated();
            TickInspect();
            if (InputLocked || _showcase)
                _pointerOverWorld = false;
            else
                HandleInput();

            float tickDuration = 1f / _ticksPerSecond;
            if (!_paused)
                _accumulator += Time.deltaTime * SpeedSteps[_speedIndex];
            int maxTicks = _maxTicksPerFrame * SpeedSteps[_speedIndex];
            int ticks = 0;

            SimProfiler profiler = _colony.Profiler;
            // A medição por formiga só com o painel aberto ou capturando (PerformanceGuide B6).
            profiler.PerAntDetail = _showStats || _perfCapture.Running;
            _stopwatch.Restart();
            bool budgetHit = false;
            while (_accumulator >= tickDuration && ticks < maxTicks)
            {
                // Orçamento de tempo: se mais um passo (pela média dos deste frame) passar do limite, este é o último. O
                // limite só de passos não basta: com o passo caro, 96 passos no 8x davam frames de ~400 ms, cada um
                // pedindo outros 96 (espiral de atraso). O primeiro passo sempre roda, para a simulação nunca travar.
                double elapsedMs = _stopwatch.Elapsed.TotalMilliseconds;
                bool lastByBudget = ticks > 0 && elapsedMs + elapsedMs / ticks > _maxSimMsPerFrame;
                // Só o último passo do frame refaz os campos de navegação (ver AntColony.DeferFieldRefresh).
                _colony.DeferFieldRefresh = !lastByBudget && ticks + 1 < maxTicks && _accumulator - tickDuration >= tickDuration;
                long stageStart = SimProfiler.Now();
                _rain.Step(_grid, tickDuration, SpeedSteps[_speedIndex]);
                _colony.Raining = _rain.Weather == Weather.HeavyRain;
                if (_weather != _rain.Weather)
                {
                    Weather before = _weather;
                    _weather = _rain.Weather;
                    ApplyWeatherSound();
                    PlayWeatherCue(before);
                }
                profiler.Add(ProfileStage.Rain, stageStart);
                stageStart = SimProfiler.Now();
                _water.Step(_grid, tickDuration);
                profiler.Add(ProfileStage.Water, stageStart);
                stageStart = SimProfiler.Now();
                _vegetation.GrowthRate = _colony.Effects.OutdoorGrowthRate;
                _vegetation.Step(_grid, tickDuration);
                _litter.Step(_grid, tickDuration, _colony.IsAntAt);
                _nectar.Step(_grid, _vegetation, tickDuration);
                profiler.Add(ProfileStage.Vegetation, stageStart);
                stageStart = SimProfiler.Now();
                _simulation.Step(_grid);
                _oreFall.Step(_grid, tickDuration);
                profiler.Add(ProfileStage.Granular, stageStart);
                stageStart = SimProfiler.Now();
                _colony.GameSpeed = SpeedSteps[_speedIndex];
                _colony.Tick(tickDuration);
                _showcaseDirector?.Tick(tickDuration);
                profiler.Add(ProfileStage.ColonyTick, stageStart);
                profiler.Count(ProfileCounter.Ticks);
                _accumulator -= tickDuration;
                ticks++;
                if (lastByBudget)
                {
                    budgetHit = true;
                    break;
                }
            }
            _colony.DeferFieldRefresh = false;
            // O atraso que sobrou é descartado: o jogo fica mais lento que a velocidade pedida, mas o frame não cresce.
            bool tickLimitHit = ticks == maxTicks || budgetHit;
            if (tickLimitHit)
                _accumulator = 0f;
            _statsOverlay.NoteFrame(Time.unscaledDeltaTime, tickLimitHit && !_paused);
            _simMsSmoothed = Mathf.Lerp(_simMsSmoothed, (float)_stopwatch.Elapsed.TotalMilliseconds, 0.1f);

            _stopwatch.Restart();
            bool spriteAnts = _antsView != null && _antsView.HasFrames;
            Rect localView = LocalViewRect();
            RectInt window = AntFarmView.WindowFor(localView, _grid);
            long renderStart = SimProfiler.Now();
            // Com "Mostrar ambientes" desligado, a pintura das salas volta enquanto um pincel de ambiente está na mão.
            _view.ShowRooms = GameSettings.Current.ShowRooms || TryGetPaintRoom((int)_brushMode, out _);
            _view.ShowUnreachable = GameSettings.Current.ShowUnreachable;
            // A chuva acompanha a câmera (altura sobre o chão e zoom); o laço do GameAudio suaviza a mudança.
            if (_weather != Weather.Clear)
                ApplyWeatherSound();
            // Raio da tempestade em tempo real (parado na pausa); o clarão é do StormAtmosphere, o trovão daqui.
            if (_stormAtmosphere != null && _stormAtmosphere.Step(_weather == Weather.HeavyRain, _paused, Time.unscaledDeltaTime))
                GameAudio.Play(SfxId.Thunder);
            // Respingo das gotas que pararam desde o último frame (só desenho, REQ-173).
            _rain.TakeLandings(_rainLandings);
            _view.AddSplashes(_rainLandings);
            _rainLandings.Clear();
            _view.Render(_grid, _colony.Ants, _colony.DumpStrips,_brushCell, _brushMode == BrushMode.Finger && !_colony.FingerBrush ? _colony.RaidSettings.FingerReach : _brushRadius, _pointerOverWorld, !spriteAnts, window, _rain.Drops,
                         (BrushTint)(int)_brushMode, _colony);
            profiler.Add(ProfileStage.RenderTerrain, renderStart);
            renderStart = SimProfiler.Now();
            if (spriteAnts)
            {
                _antsView.SetBrood(_colony.Brood, _broodView);
                _antsView.SetCullView(localView);
                _antsView.Render(_grid, _colony.Ants, _view.transform.position, _colony.SimulationTime + _accumulator, Time.deltaTime,
                                 _colony.Queen, _colony.Brood.LayProgress, _colony.Breeding == BreedingState.Available,
                                 _antHealth ??= ant => _colony != null ? _colony.HealthFraction(ant) : 1f,
                                 _colonySettings.QueenClearance, _colony.QueenDown);
                _antsView.RenderTermites(_grid, _colony.Termites, _view.transform.position, _colony.SimulationTime + _accumulator,
                                         Time.deltaTime);
                _antsView.RenderAntCorpses(_grid, _colony.AntCorpses, _view.transform.position, _colony.SimulationTime + _accumulator);
                _antsView.RenderPrey(_colony.PreyCorpses, _colony.PreyPieces, _view.transform.position);
                _antsView.RenderCaterpillar(_colony.Caterpillar, _view.transform.position);
                _antsView.RenderEarthworms(_colony.Earthworms, _view.transform.position);
                _antsView.RenderAphids(_grid, _colony.Aphids, _view.transform.position, _colony.SimulationTime + _accumulator,
                                       Time.deltaTime);
                _antsView.RenderSpits(_colony.Spits, _view.transform.position);
                _antsView.RenderStickInsect(_colony.StickInsect, _raidSettings.StickInsectSize, _grid, _view.transform.position,
                                             Time.deltaTime, _colony.StickCorpse);
                _antsView.RenderStickInsectRiders(_colony.Ants, _antHealth);
            }
            _termiteMarkers.Update(_camera, _view.transform.position, _colony.Termites, _colony.SimulationTime + _accumulator);
            profiler.Add(ProfileStage.RenderAnts, renderStart);
            renderStart = SimProfiler.Now();
            if (_broodView != null && _broodView.HasFrames)
                _broodView.Render(_colony.Brood.Brood, _colony.NurserySpots, _view.transform.position);
            _cultivationView.Render(_grid, _colony.NutrientCureSeconds, _view.transform.position, Time.time);
            if (_workshopView != null)
                _workshopView.Render(_colony, _view.transform.position, Time.time);
            RenderProgressBars(_view.transform.position);
            profiler.Add(ProfileStage.RenderBrood, renderStart);
            renderStart = SimProfiler.Now();
            if (_scenery != null)
            {
                _scenery.UpdateParallax(_camera);
                _scenery.UpdatePlants(_grid, _vegetation);
            }
            profiler.Add(ProfileStage.RenderScenery, renderStart);
            _renderMsSmoothed = Mathf.Lerp(_renderMsSmoothed, (float)_stopwatch.Elapsed.TotalMilliseconds, 0.1f);
            profiler.EndFrame(Time.unscaledDeltaTime);
            if (_perfCapture.Record(Time.unscaledDeltaTime, profiler))
                FinishPerfCapture();
        }

        /// <summary>Shift+F11: começa a captura de desempenho em arquivo, ou encerra a que está rodando e grava o que já tem.</summary>
        void TogglePerfCapture()
        {
            if (_perfCapture.Running)
            {
                FinishPerfCapture();
                return;
            }
            _perfCapture.Start(_colony.Profiler, PerfCaptureState("Início"));
            _statsOverlay.CaptureStatus = "Captura: começando";
        }

        void FinishPerfCapture()
        {
            string result = _perfCapture.Finish(_colony.Profiler, PerfCaptureState("Fim"));
            _statsOverlay.CaptureStatus = "Captura gravada: " + result;
        }

        string PerfCaptureState(string moment)
        {
            RectInt active = _grid.Active;
            return $"{moment}: {DateTime.Now:yyyy-MM-dd HH:mm:ss}, formigas {_colony.Ants.Count}, cria {_colony.Brood.Count}, " +
                   $"cupins {_colony.Termites.Count}, mundo ativo {active.width}x{active.height}, velocidade x{SpeedSteps[_speedIndex]}" +
                   $"{(_paused ? " (pausado)" : string.Empty)}, tela {Screen.width}x{Screen.height}, vsync {QualitySettings.vSyncCount}, " +
                   $"alvo {Application.targetFrameRate} fps, painel F11 {(_showStats ? "aberto" : "fechado")}, " +
                   $"{(Application.isEditor ? "editor" : Debug.isDebugBuild ? "build de desenvolvimento" : "build")}";
        }

        TerrainLayout LayoutFromMarkers()
        {
            Vector2Int nest = WorldToCell(_nestMarker.position);
            int a = Mathf.Clamp(WorldToCell(_dumpStartMarker.position).x, 0, _grid.Width - 1);
            int b = Mathf.Clamp(WorldToCell(_dumpEndMarker.position).x, 0, _grid.Width - 1);
            return new TerrainLayout(nest.x, nest, Mathf.Min(a, b), Mathf.Max(a, b));
        }

        Vector2Int WorldToCell(Vector3 world)
        {
            Vector3 local = world - _view.transform.position;
            return new Vector2Int(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.y));
        }

        /// <summary>Enquadra um retângulo do mapa numa câmera ortográfica. Usado pelo setup da cena e pelo Inspector no Editor.</summary>
        public static void FrameCamera(Camera camera, Vector3 mapOrigin, int width, int height, float margin)
        {
            float halfHeight = height * 0.5f + margin;
            float halfWidth = width * 0.5f + margin;
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(halfHeight, halfWidth / Mathf.Max(0.01f, camera.aspect));
            camera.transform.position = new Vector3(mapOrigin.x + width * 0.5f, mapOrigin.y + height * 0.5f, mapOrigin.z - 10f);
        }

        void OnDrawGizmos()
        {
            if (_view == null)
                return;
            Vector3 origin = _view.transform.position;
            bool image = _mapSource == MapSource.Image && _map != null;
            if (!image)
            {
                // Procedural: limite do mundo (até onde o mapa cresce) e área inicial. Ninho e despejo vêm do gerador.
                Gizmos.color = new Color(1f, 1f, 1f, 0.15f);
                Gizmos.DrawWireCube(origin + new Vector3(_terrainSettings.WorldWidth, _terrainSettings.WorldHeight) * 0.5f,
                                    new Vector3(_terrainSettings.WorldWidth, _terrainSettings.WorldHeight));
                RectInt start = _terrainSettings.StartArea;
                Gizmos.color = new Color(1f, 1f, 1f, 0.4f);
                Gizmos.DrawWireCube(origin + new Vector3(start.center.x, start.center.y), new Vector3(start.width, start.height));
                return;
            }

            int width = _map.width;
            int height = _map.height;
            Gizmos.color = new Color(1f, 1f, 1f, 0.25f);
            Gizmos.DrawWireCube(origin + new Vector3(width, height) * 0.5f, new Vector3(width, height));
            if (_nestMarker != null)
            {
                Gizmos.color = new Color(1f, 0.3f, 0.2f);
                Gizmos.DrawWireSphere(_nestMarker.position, 3f);
            }
            if (_dumpStartMarker != null && _dumpEndMarker != null)
            {
                Gizmos.color = new Color(1f, 0.85f, 0.2f);
                DrawDumpLine(_dumpStartMarker.position.x, origin.y, height);
                DrawDumpLine(_dumpEndMarker.position.x, origin.y, height);
                if (_nestMarker != null)
                {
                    // Espelho da faixa em relação ao ninho: o segundo lado do despejo (calculado, não editável).
                    float axis = _nestMarker.position.x * 2f;
                    Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.4f);
                    DrawDumpLine(axis - _dumpStartMarker.position.x, origin.y, height);
                    DrawDumpLine(axis - _dumpEndMarker.position.x, origin.y, height);
                }
            }
        }

        static void DrawDumpLine(float x, float bottom, int height) =>
            Gizmos.DrawLine(new Vector3(x, bottom, 0f), new Vector3(x, bottom + height, 0f));

        const int CheatWorkers = 50;
        const int CheatCutters = 50;

        /// <summary>
        /// Cheat de teste (F1): +50 operárias e +50 cortadeiras, nascidas onde a rainha está. Não cobra nutrientes e ignora
        /// a capacidade adulta e a vaga de berçário (a rainha só volta a pôr ovos quando a população cair abaixo do limite).
        /// Só em Editor e builds de desenvolvimento.
        /// </summary>
        void SpawnCheatAnts()
        {
            if (_colony == null || !Debug.isDebugBuild)
                return;
            for (int i = 0; i < CheatWorkers; i++)
                _colony.Spawn(AntRole.Worker);
            for (int i = 0; i < CheatCutters; i++)
                _colony.Spawn(AntRole.Cutter);
            Debug.Log($"[AntFarmGame] Cheat F1: +{CheatWorkers} operárias e +{CheatCutters} cortadeiras (total {_colony.Ants.Count}).");
        }

        const int CheatNutrients = 500;

        /// <summary>
        /// Cheat de teste (F3): +500 nutrientes no saldo da rainha (pedido do desenvolvedor em 2026-10-26). Não entra no total
        /// consumido. Só em Editor e builds de desenvolvimento.
        /// </summary>
        void AddCheatNutrients()
        {
            if (_colony == null || !Debug.isDebugBuild)
                return;
            _colony.AddNutrients(CheatNutrients);
            Debug.Log($"[AntFarmGame] Cheat F3: +{CheatNutrients} nutrientes (saldo {_colony.Nutrients}).");
        }

        /// <summary>
        /// Cheat de teste (1/2/3): velocidade x1, x3 ou x8 (pedido do desenvolvedor em 2026-10-22: deixou de ser mecânica do
        /// jogador). Só em Editor e builds de desenvolvimento.
        /// </summary>
        void CheatSpeed(int index)
        {
            if (!Debug.isDebugBuild)
                return;
            SetSpeed(index);
            Debug.Log($"[AntFarmGame] Cheat {index + 1}: velocidade x{SpeedSteps[_speedIndex]}.");
        }

        /// <summary>
        /// Cheat de teste (F4): começa um ataque de cupins agora (com o alerta), mesmo antes do mínimo de formigas. Só em Editor
        /// e builds de desenvolvimento.
        /// </summary>
        void ForceTermiteRaid()
        {
            if (_colony == null || !Debug.isDebugBuild)
                return;
            _colony.ForceRaid();
            Debug.Log($"[AntFarmGame] Cheat F4: ataque de cupins em {_raidSettings.WarningSeconds:0} s.");
        }

        /// <summary>
        /// Cheat de teste (F6): o bicho-pau entra agora por uma borda sorteada do mapa (REQ-128). Só em Editor e builds de
        /// desenvolvimento.
        /// </summary>
        void SpawnCheatStickInsect()
        {
            if (_colony == null || !Debug.isDebugBuild)
                return;
            if (_colony.StickInsect != null)
            {
                Debug.Log("[AntFarmGame] Cheat F6: o bicho-pau já está no mapa.");
                return;
            }
            StickInsect insect = _colony.SpawnStickInsect(UnityEngine.Random.value < 0.5f ? 1 : -1);
            Debug.Log($"[AntFarmGame] Cheat F6: bicho-pau entrando pela {(insect.Direction > 0 ? "esquerda" : "direita")}, vida {insect.MaxHealth:0}.");
        }

        /// <summary>
        /// Cheat F7 (Editor e builds de desenvolvimento): deita uma lagarta morta de teste na superfície, com a cabeça 12 colunas
        /// à direita da entrada, para testar a seção Presas sem caçar uma (REQ-233, REQ-234).
        /// </summary>
        void LayCheatPreyCorpse()
        {
            if (_colony == null || !Debug.isDebugBuild)
                return;
            int headX = _layout.EntranceX + 12;
            PreyCorpse corpse = _colony.LayCaterpillarCorpse(headX + 0.5f, 1);
            Debug.Log(corpse != null
                ? $"[AntFarmGame] Cheat F7: lagarta morta de teste com {corpse.Left} blocos, cabeça em x {headX}."
                : "[AntFarmGame] Cheat F7: sem lugar para o corpo de presa.");
        }

        /// <summary>Cheat F8 (Editor e builds de desenvolvimento): uma lagarta entra agora por uma borda sorteada (REQ-234).</summary>
        void SpawnCheatCaterpillar()
        {
            if (_colony == null || !Debug.isDebugBuild)
                return;
            if (_colony.Caterpillar != null)
            {
                Debug.Log("[AntFarmGame] Cheat F8: já há uma lagarta no mapa.");
                return;
            }
            int side = _colony.CaterpillarEntrySide(UnityEngine.Random.value < 0.5f ? 1 : -1);
            Caterpillar caterpillar = _colony.SpawnCaterpillar(side != 0 ? side : 1); // sem planta: entra e vai embora
            Debug.Log($"[AntFarmGame] Cheat F8: lagarta entrando pela {(caterpillar.Direction > 0 ? "esquerda" : "direita")}, vida {caterpillar.MaxHealth:0}.");
        }

        /// <summary>
        /// Cheat F10 (Editor e builds de desenvolvimento): uma minhoca começa agora a atravessar o formigueiro pelo túnel mais
        /// perto da câmara da rainha (REQ-235).
        /// </summary>
        void SpawnCheatEarthworm()
        {
            if (_colony == null || !Debug.isDebugBuild)
                return;
            Earthworm worm = _colony.SpawnEarthwormNear(_layout.Nest.x, _layout.Nest.y);
            Debug.Log(worm != null
                ? $"[AntFarmGame] Cheat F10: minhoca atravessando de x {worm.StartX:0} a {worm.EndX:0} pela linha {worm.BaseRow}, vida {worm.MaxHealth:0}."
                : "[AntFarmGame] Cheat F10: sem túnel para a minhoca atravessar.");
        }

        bool _typing;

        void HandleInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && !_typing)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) CheatSpeed(0);
                if (keyboard.digit2Key.wasPressedThisFrame) CheatSpeed(1);
                if (keyboard.digit3Key.wasPressedThisFrame) CheatSpeed(2);
                if (keyboard.pKey.wasPressedThisFrame) SetPaused(!_paused);
                if (keyboard.f1Key.wasPressedThisFrame) SpawnCheatAnts();
                if (keyboard.f2Key.wasPressedThisFrame) _showDebugHud = !_showDebugHud;
                if (keyboard.f3Key.wasPressedThisFrame) AddCheatNutrients();
                if (keyboard.f4Key.wasPressedThisFrame) ForceTermiteRaid();
                if (keyboard.f6Key.wasPressedThisFrame) SpawnCheatStickInsect();
                if (keyboard.f7Key.wasPressedThisFrame) LayCheatPreyCorpse();
                if (keyboard.f8Key.wasPressedThisFrame) SpawnCheatCaterpillar();
                if (keyboard.f10Key.wasPressedThisFrame) SpawnCheatEarthworm();
                if (keyboard.f11Key.wasPressedThisFrame)
                {
                    // F11: estatísticas; Ctrl+F11: linhas dos blocos 16x16 do mapa; Shift+F11: captura em arquivo.
                    if (keyboard.ctrlKey.isPressed)
                        _showChunkLines = !_showChunkLines;
                    else if (keyboard.shiftKey.isPressed)
                        TogglePerfCapture();
                    else
                        _showStats = !_showStats;
                }
                if (keyboard.bKey.wasPressedThisFrame)
                {
                    int next = ((int)_brushMode + 1) % BrushLabels.Length;
                    _brushMode = (BrushMode)(IsBrushUnlocked(next) ? next : 0);
                }
                if (keyboard.cKey.wasPressedThisFrame)
                    SetWeather((Weather)(((int)_weather + 1) % WeatherLabels.Length));
                if (keyboard.rKey.wasPressedThisFrame)
                    Regenerate();
                if (keyboard.f5Key.wasPressedThisFrame)
                    SaveGame();
                if (keyboard.f9Key.wasPressedThisFrame && LoadGame())
                    return;
            }

            Mouse mouse = Mouse.current;
            _pointerOverWorld = false;
            if (mouse == null || PointerOverHud())
                return;

            Vector2 screen = mouse.position.ReadValue();
            // Scroll sozinho é zoom (MapCamera); Ctrl+scroll muda o pincel.
            bool ctrl = keyboard != null && keyboard.ctrlKey.isPressed;
            float scroll = ctrl ? mouse.scroll.ReadValue().y : 0f;
            if (scroll > 0f) _brushRadius = Mathf.Min(_brushRadius + 1, 30);
            else if (scroll < 0f) _brushRadius = Mathf.Max(_brushRadius - 1, 1);

            Vector3 world = _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -_camera.transform.position.z));
            Vector3 local = world - _view.transform.position;
            _brushCell = new Vector2Int(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.y));
            _pointerOverWorld = _grid.InBounds(_brushCell.x, _brushCell.y);
            if (!_pointerOverWorld)
                return;

            if (_brushMode == BrushMode.Finger)
            {
                // O dedo não pinta: cada clique fere o cupim mais perto da mira; na rainha, força um ovo; num bloco encostado
                // no formigueiro, quebra o bloco e deixa o item solto para as formigas levarem.
                if (mouse.leftButton.wasPressedThisFrame && !_colony.GameOver && _paused)
                {
                    // Jogo pausado: o dedo não fere, não força ovo nem quebra bloco; só abre a ficha da sala (etapa 7).
                    if (!TryInspectAt(_brushCell.x, _brushCell.y))
                        DenyAt(_brushCell);
                }
                else if (mouse.leftButton.wasPressedThisFrame && !_colony.GameOver)
                    FingerClick(_brushCell.x, _brushCell.y);
                else if (mouse.leftButton.isPressed && _fingerBrushStroke && !_paused)
                    _colony.BrushBreakAt(_brushCell.x, _brushCell.y, _brushRadius);
            }
            else if (_brushMode == BrushMode.Whip)
            {
                if (mouse.leftButton.wasPressedThisFrame && !_colony.GameOver)
                    WhipClick();
            }
            else if (mouse.leftButton.isPressed)
            {
                if (mouse.leftButton.wasPressedThisFrame)
                    _strokeDenied = false;
                PlayStrokeSound(SfxId.Mark, mouse.leftButton.wasPressedThisFrame);
                PaintMarks(true);
            }
            else if (mouse.rightButton.isPressed && _brushMode != BrushMode.Finger)
            {
                PlayStrokeSound(SfxId.Unmark, mouse.rightButton.wasPressedThisFrame);
                PaintMarks(false);
            }
        }

        /// <summary>
        /// Clique do dedo, em ordem: cupim ao alcance, bicho-pau ao alcance (mesmo dano, desde 2026-12-06), lagarta (REQ-234), minhoca (REQ-235), rainha (força um ovo), célula aberta de sala (abre a ficha da sala, REQ-206 etapa 7), bloco sólido (quebra se estiver encostado no
        /// formigueiro, <see cref="AntColony.BreakBlockAt"/>). Rainha sem ovo possível ou bloco que o dedo não quebra recusam.
        /// </summary>
        void FingerClick(int x, int y)
        {
            _fingerBrushStroke = false;
            if (_colony.HitTermiteAt(x, y) || _colony.HitStickInsectAt(x, y) || _colony.HitCaterpillarAt(x, y) ||
                _colony.HitEarthwormAt(x, y))
                return;
            // A rainha nunca ocupa célula sólida: clique num bloco colado nela é no bloco (o chão embaixo dela no começo do
            // tutorial, REQ-182; antes o clique caía no ovo forçado e era recusado).
            if (_colony.IsQueenAt(x, y) && !_grid.IsSolid(x, y))
            {
                if (!_colony.ForceLay())
                    DenyAt(_brushCell);
                return;
            }
            // Célula aberta de sala pintada: abre a ficha da sala (REQ-206 etapa 7), sem traço nem recusa. Fora de sala, a
            // escolha anterior se desfaz e o clique segue como antes.
            if (TryInspectAt(x, y))
                return;
            if (_colony.FingerBrush)
            {
                // Dedo em pincel (REQ-188, Fácil e Aprendiz): o clique abre um traço que quebra sob o círculo enquanto o botão
                // segue apertado; o que quebra segue CanFingerBreak (tudo no Aprendiz, regra do Normal no Fácil). Clique em
                // cupim, bicho-pau ou rainha não abre o traço; clique que não quebra nada recusa, como o dedo de um bloco.
                _fingerBrushStroke = true;
                if (_colony.BrushBreakAt(x, y, _brushRadius) == 0 && _grid.IsSolid(x, y))
                    DenyBlock(x, y);
                return;
            }
            if (_grid.IsSolid(x, y) && !_colony.BreakBlockAt(x, y))
                DenyBlock(x, y);
        }

        /// <summary>
        /// Bloco que o dedo não quebra: recusa e, se for pedra ou minério, pulsa a região inteira e a oculta em seguida
        /// (<see cref="AntFarmView.PulseRegion"/>), mostrando até onde vai o que o dedo não atravessa.
        /// </summary>
        void DenyBlock(int x, int y)
        {
            DenyAt(_brushCell);
            if (AntFarmView.IsPulseMaterial(_grid.Get(x, y)))
                _view.PulseRegion(_grid, x, y);
        }

        // Traço do dedo em pincel aberto pelo último clique (falso se o clique feriu um inimigo ou forçou um ovo).
        bool _fingerBrushStroke;

        /// <summary>
        /// Clique do chicote: fere as formigas no círculo do pincel e as acelera (<see cref="AntColony.WhipAt"/>). Recusa com o
        /// jogo pausado, durante a recarga e sem formiga na área; só a chicotada aceita começa a recarga.
        /// </summary>
        void WhipClick()
        {
            if (Time.unscaledTime < _whipReadyAt)
            {
                DenyAt(_brushCell);
                WhipStillCooling?.Invoke();
                return;
            }
            if (_paused || _colony.WhipAt(_brushCell.x, _brushCell.y, _brushRadius) == 0)
            {
                DenyAt(_brushCell);
                return;
            }
            _whipReadyAt = Time.unscaledTime + _colony.RaidSettings.WhipCooldownSeconds;
            Whipped?.Invoke();
        }

        /// <summary>
        /// Barras de progresso (KI-026) do que a colônia produz: canteiros brotando, crias no berçário e a gota da sala de orvalho.
        /// A da rainha é desenhada pela <see cref="AntSwarmView"/>. Mais a barra de HP de cada bloco com dano (golpes das formigas
        /// ou água numa obra da superfície; pedido do desenvolvedor em 2026-10-26), logo acima dele.
        /// </summary>
        void RenderProgressBars(Vector3 origin)
        {
            if (_progressBars == null)
                return;
            _progressBars.Begin();
            if (_camera.pixelHeight / (2f * _camera.orthographicSize) < BarsMinPixelsPerCell)
            {
                _progressBars.Clear(); // câmera afastada: todas escondidas, sem brilho de conclusão
                return;
            }
            int w = _grid.Width;
            float growSeconds = _colony.NutrientCureSeconds;
            for (int k = 0; k < _grid.BedCount; k++)
            {
                if (!_grid.TryGetBed(k, out int x, out int y))
                    break;
                if (_grid.GetBedStage(x, y) != BedStage.Growing || growSeconds <= 0f)
                    continue;
                _progressBars.Add(ProgressBarsView.Key(ProgressBarsView.Source.Bed, y * w + x), origin + new Vector3(x + 0.5f, y + 5f, 0f), 4f,
                                        1f - _grid.GetBedGrow(x, y) / growSeconds, ProgressBarArt.Fill.Gold);
            }
            IReadOnlyList<BroodRecord> brood = _colony.Brood.Brood;
            IReadOnlyList<Vector2Int> spots = _colony.NurserySpots;
            for (int i = 0; i < brood.Count; i++)
            {
                BroodRecord b = brood[i];
                if (b.Phase != EggPhase.Placed || b.Slot < 0 || spots.Count == 0)
                    continue;
                Vector2Int cell = spots[b.Slot % spots.Count];
                _progressBars.Add(ProgressBarsView.Key(ProgressBarsView.Source.Brood, b.Id), origin + new Vector3(cell.x + 0.5f, cell.y + 3.5f, 0f),
                                        3f, _colony.Brood.StageProgress(b), ProgressBarArt.Fill.Magenta);
            }
            // Fornos acesos e bigornas com a ferreira batendo (REQ-114): a barra fica acima da boca.
            foreach (Furnace f in _colony.Furnaces)
            {
                if (f.Lit)
                    _progressBars.Add(ProgressBarsView.Key(ProgressBarsView.Source.Furnace, f.MouthY * w + f.MouthX),
                                      origin + new Vector3(f.MouthX + 0.5f, f.MouthY + 0.5f, 0f) + (Vector3)(Vector2)f.Normal * 1.6f,
                                            2f, _colony.SmeltProgress(f), ProgressBarArt.Fill.Gold);
            }
            foreach (Anvil a in _colony.Anvils)
            {
                if (a.Hot)
                    _progressBars.Add(ProgressBarsView.Key(ProgressBarsView.Source.Anvil, a.MouthY * w + a.MouthX),
                                      origin + new Vector3(a.MouthX + 0.5f, a.MouthY + 0.5f, 0f) + (Vector3)(Vector2)a.Normal * 1.8f,
                                            2f, _colony.ForgeProgress(a), ProgressBarArt.Fill.Gold);
            }
            // Estação da cozinha com o cozimento começado (REQ-118): a barra fica parada quando quem mexia sai.
            foreach (Stove st in _colony.Stoves)
            {
                if (st.Loaded && st.Timer > 0f)
                    _progressBars.Add(ProgressBarsView.Key(ProgressBarsView.Source.Stove, st.MouthY * w + st.MouthX),
                                      origin + new Vector3(st.MouthX + 0.5f, st.MouthY + 0.5f, 0f) + (Vector3)(Vector2)WorkshopSite.Normal(st.Side) * 1.8f,
                                            2f, _colony.CookProgress(st), ProgressBarArt.Fill.Gold);
            }
            // Camas do hospital com paciente: o tratamento, em magenta como a cria; cinza enquanto espera a dose da médica.
            foreach (Bed bed in _colony.Beds)
            {
                AntCorpse patient = bed.Patient;
                if (patient != null)
                    _progressBars.Add(ProgressBarsView.Key(ProgressBarsView.Source.HospitalBed, bed.MouthY * w + bed.MouthX),
                                      origin + new Vector3(bed.MouthX + 0.5f, bed.MouthY + 0.5f, 0f) + (Vector3)(Vector2)WorkshopSite.Normal(FurnaceSide.Room) * 1.8f,
                                            2f, _colony.TreatProgress(patient), ProgressBarArt.Fill.Magenta, _colony.NeedsDose(patient));
            }
            // Áreas de resíduos (2026-12-12): uma barra por item que se decompõe ou se converte, na célula de cima; turquesa
            // quando rende água.
            _colony.GetWasteProgress(_wasteProgress, MaxWasteBars);
            foreach (AntColony.WasteProgress item in _wasteProgress)
                _progressBars.Add(ProgressBarsView.Key(ProgressBarsView.Source.Waste, item.Y * w + item.X), origin + new Vector3(item.X + 0.5f, item.Y + 1.5f, 0f),
                                  1f, item.Progress, item.Water ? ProgressBarArt.Fill.Teal : ProgressBarArt.Fill.Gold, item.Blocked);
            // Corpo inteiro deitado na área de resíduos: a barra fica acima do desenho dele.
            Vector2Int corpseSize = _colony.RaidSettings.WholeCorpseSize;
            foreach (Termite t in _colony.Termites)
            {
                float decay = _colony.CorpseDecayProgress(t, out bool corpseBlocked);
                if (decay < 0f)
                    continue;
                _progressBars.Add(ProgressBarsView.Key(ProgressBarsView.Source.Corpse, t.Y * w + t.X), origin + new Vector3(t.X + 0.5f, t.Y + corpseSize.y + 0.5f, 0f),
                                  Mathf.Max(2, corpseSize.x), decay, ProgressBarArt.Fill.Gold, corpseBlocked);
            }
            // Fazenda: a produção de cada pulgão na baia (acompanha o passo dele) e a cria do próximo, na baia livre.
            float simTime = _colony.SimulationTime + _accumulator;
            foreach (Aphid aphid in _colony.Aphids)
            {
                float made = _colony.AphidProduction(aphid, out bool aphidBlocked);
                if (made < 0f)
                    continue;
                Ant body = aphid.Body;
                float step = body.MoveDuration > 0f ? Mathf.Clamp01((simTime - body.MoveStart) / body.MoveDuration) : 1f;
                var at = new Vector2(Mathf.Lerp(body.FromX, body.X, step), Mathf.Lerp(body.FromY, body.Y, step));
                _progressBars.Add(ProgressBarsView.Key(ProgressBarsView.Source.Aphid, aphid.Id), origin + new Vector3(at.x + 0.5f, at.y + 2f, 0f),
                                  2f, made, ProgressBarArt.Fill.Gold, aphidBlocked);
            }
            float breed = _colony.AphidBreedProgress(out Vector2Int breedCell);
            if (breed >= 0f)
                _progressBars.Add(ProgressBarsView.Key(ProgressBarsView.Source.AphidBreed, breedCell.y * w + breedCell.x),
                                  origin + new Vector3(breedCell.x + 0.5f, breedCell.y + 2f, 0f), 2f, breed, ProgressBarArt.Fill.Magenta);
            float dew = _colony.DewProgress;
            if (dew >= 0f)
            {
                // Uma gota por ponto de queda (cada ponto solta a sua).
                for (int k = 0; k < _colony.DewDropCellCount; k++)
                {
                    Vector2Int dewCell = _colony.DewDropCell(k);
                    _progressBars.AddDrop(ProgressBarsView.Key(ProgressBarsView.Source.Dew, dewCell.y * w + dewCell.x), origin + new Vector3(dewCell.x + 0.5f, dewCell.y + 3f, 0f), dew, _colony.DewBlocked);
                }
            }
            int healthBars = 0;
            foreach (int cell in _grid.DamagedCells)
            {
                if (healthBars++ >= MaxHealthBars)
                    break;
                int x = cell % w, y = cell / w;
                _progressBars.AddHealth(ProgressBarsView.Key(ProgressBarsView.Source.Damage, cell), origin + new Vector3(x + 0.5f, y + 1.3f, 0f), 0.9f, 1f - _grid.GetDamage(x, y));
            }
            // Plantas em coleta não guardam dano na célula: a barra vem do corte em andamento.
            _colony.GetCutProgress(_cutProgress);
            foreach (AntColony.CutProgress cut in _cutProgress)
            {
                if (healthBars++ >= MaxHealthBars)
                    break;
                _progressBars.AddHealth(ProgressBarsView.Key(ProgressBarsView.Source.Cut, cut.Y * w + cut.X), origin + new Vector3(cut.X + 0.5f, cut.Y + 1.3f, 0f), 0.9f, cut.Remaining);
            }
            _progressBars.End();
        }

        /// <summary>Recomeça a partida num mapa novo (botão da tela de game over e tecla R).</summary>
        public void NewMap() => Regenerate();

        /// <summary>Sorteio automático das chuvas no mapa atual (o tutorial desliga até o fim, REQ-182).</summary>
        public bool AutomaticStorms
        {
            get => _rain != null && _rain.AutomaticStorms;
            set
            {
                if (_rain != null)
                    _rain.AutomaticStorms = value;
            }
        }

        /// <summary>Para a chuva em curso (leve, forte ou tempestade) e deixa o tempo limpo.</summary>
        public void ClearWeather()
        {
            if (_rain != null && _weather != Weather.Clear)
                SetWeather(Weather.Clear);
        }

        void SetWeather(Weather weather)
        {
            Weather before = _weather;
            _weather = weather;
            _rain.Weather = weather;
            ApplyWeatherSound();
            PlayWeatherCue(before);
        }

        bool PointerOverHud()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
                return false;
            if (_colony != null && _colony.GameOver)
                return true; // a tela de game over cobre o mundo
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return true;
            if (!_showDebugHud)
                return false;
            Vector2 screen = mouse.position.ReadValue();
            // IMGUI usa y para baixo.
            return _hudRect.Contains(new Vector2(screen.x, Screen.height - screen.y));
        }

        // O traço atual (botão esquerdo apertado) já foi recusado pelo limite do ambiente: um aviso por traço, não por frame.
        bool _strokeDenied;
        Vector2Int _strokeSoundCell;

        /// <summary>
        /// Som do pincel: no clique e, ao arrastar, a cada célula nova sob a mira (pedido do desenvolvedor em 2026-10-26). O
        /// intervalo mínimo da regra do som (<see cref="GameAudio"/>) segura o ritmo num arrasto rápido.
        /// </summary>
        void PlayStrokeSound(SfxId id, bool pressedThisFrame)
        {
            if (!pressedThisFrame && _brushCell == _strokeSoundCell)
                return;
            _strokeSoundCell = _brushCell;
            GameAudio.Play(id);
        }

        void PaintMarks(bool marked)
        {
            // Limite do ambiente (KI-043): só ao pintar; apagar é livre.
            PaintRoom room = default;
            bool limited = marked && TryGetPaintRoom((int)_brushMode, out room);
            PaintBudget budget = _colony.PaintBudget;
            // Sala nova acima do máximo: o traço inteiro é recusado. A falta de área é vista célula a célula (abaixo), porque
            // o traço pode esgotá-la no meio; célula que já é do ambiente não gasta área nova.
            if (limited && budget.Check(room, _brushCell.x, _brushCell.y, _brushRadius) == PaintBlock.NoRooms)
            {
                Deny();
                return;
            }
            bool denied = false;
            if (_brushMode == BrushMode.GlowMushroom && marked)
            {
                // Um cogumelo por célula, só na mira: o círculo do pincel encheria o túnel de cogumelos.
                if (!_grid.IsGlowMushroomMarked(_brushCell.x, _brushCell.y) && !_grid.SetGlowMushroomMarked(_brushCell.x, _brushCell.y, true))
                    Deny();
                return;
            }
            int r2 = _brushRadius * _brushRadius;
            for (int dy = -_brushRadius; dy <= _brushRadius; dy++)
            for (int dx = -_brushRadius; dx <= _brushRadius; dx++)
            {
                if (dx * dx + dy * dy > r2)
                    continue;
                int x = _brushCell.x + dx, y = _brushCell.y + dy;
                // O traço pode esgotar a área no meio: cada célula nova ainda confere o que sobrou.
                if (limited && budget.Available(room) <= 0 && !PaintBudget.IsRoom(_grid, room, x, y))
                {
                    denied = true;
                    continue;
                }
                switch (_brushMode)
                {
                    case BrushMode.Build:
                        // Trava das configurações: não marca obra por cima de sala pintada (apagar a marca continua livre).
                        if (marked && GameSettings.Current.BlockBuildOnRooms && _grid.IsAnyRoom(x, y))
                            break;
                        _grid.SetBuildMarked(x, y, marked);
                        break;
                    case BrushMode.QueenRoom:
                        _grid.SetQueenRoom(x, y, marked);
                        break;
                    case BrushMode.NutrientRoom:
                        _grid.SetNutrientRoom(x, y, marked);
                        break;
                    case BrushMode.NurseryRoom:
                        _grid.SetNurseryRoom(x, y, marked);
                        break;
                    case BrushMode.WasteRoom:
                        _grid.SetWasteRoom(x, y, marked, (byte)WasteMode.RemainsToLeaves);
                        break;
                    case BrushMode.WasteLeavesRoom:
                        _grid.SetWasteRoom(x, y, marked, (byte)WasteMode.LeavesToWater);
                        break;
                    case BrushMode.WasteDirtRoom:
                        _grid.SetWasteRoom(x, y, marked, (byte)WasteMode.DirtToWater);
                        break;
                    case BrushMode.WasteNutrientRoom:
                        _grid.SetWasteRoom(x, y, marked, (byte)WasteMode.LeavesToNutrient);
                        break;
                    case BrushMode.WasteSoilRoom:
                        _grid.SetWasteRoom(x, y, marked, (byte)WasteMode.SandWaterToSoil);
                        break;
                    case BrushMode.DewRoom:
                        _grid.SetDewRoom(x, y, marked);
                        break;
                    case BrushMode.School:
                        _grid.SetSchoolRoom(x, y, marked);
                        break;
                    case BrushMode.FoodStore:
                        _grid.SetStorageRoom(x, y, StorageKind.Food, marked);
                        break;
                    case BrushMode.BlockStore:
                        _grid.SetStorageRoom(x, y, StorageKind.Blocks, marked);
                        break;
                    case BrushMode.WaterStore:
                        _grid.SetStorageRoom(x, y, StorageKind.Water, marked);
                        break;
                    case BrushMode.SandStore:
                        _grid.SetStorageRoom(x, y, StorageKind.Sand, marked);
                        break;
                    case BrushMode.MushroomStore:
                        _grid.SetStorageRoom(x, y, StorageKind.Mushroom, marked);
                        break;
                    case BrushMode.LitterStore:
                        _grid.SetStorageRoom(x, y, StorageKind.Litter, marked);
                        break;
                    case BrushMode.NectarStore:
                        _grid.SetStorageRoom(x, y, StorageKind.Nectar, marked);
                        break;
                    case BrushMode.OreStore:
                        _grid.SetStorageRoom(x, y, StorageKind.Ore, marked);
                        break;
                    case BrushMode.Smelter:
                        _grid.SetStorageRoom(x, y, StorageKind.Smelter, marked);
                        break;
                    case BrushMode.Forge:
                        _grid.SetStorageRoom(x, y, StorageKind.Forge, marked);
                        break;
                    case BrushMode.Armory:
                        _grid.SetStorageRoom(x, y, StorageKind.Armory, marked);
                        break;
                    case BrushMode.Wardrobe:
                        _grid.SetStorageRoom(x, y, StorageKind.Wardrobe, marked);
                        break;
                    case BrushMode.NutrientStore:
                        _grid.SetStorageRoom(x, y, StorageKind.Nutrients, marked);
                        break;
                    case BrushMode.Kitchen:
                        _grid.SetStorageRoom(x, y, StorageKind.Kitchen, marked);
                        break;
                    case BrushMode.Hospital:
                        _grid.SetStorageRoom(x, y, StorageKind.Hospital, marked);
                        break;
                    case BrushMode.FarmRoom:
                        _grid.SetFarmRoom(x, y, marked);
                        break;
                    case BrushMode.SoldierPost:
                        _grid.SetGuardPost(x, y, GuardPosts.Soldier, marked);
                        break;
                    case BrushMode.SpitterPost:
                        _grid.SetGuardPost(x, y, GuardPosts.Spitter, marked);
                        break;
                    case BrushMode.GlowMushroom:
                        // Só desmarca (marcar é na mira, acima); a obra comum fica.
                        _grid.SetGlowMushroomMarked(x, y, false);
                        break;
                    case BrushMode.Collect:
                        PaintCollect(x, y, marked);
                        break;
                    case BrushMode.Repair:
                        // Marca do lugar (como a da água): vale para o bloco que for danificado depois.
                        _grid.SetRepairMarked(x, y, marked);
                        break;
                    case BrushMode.Fortify:
                    case BrushMode.FortifyStone:
                    case BrushMode.FortifyCopper:
                    case BrushMode.FortifyIron:
                    case BrushMode.FortifyGold:
                        // Marca do lugar com o material do pincel (REQ-104), só pintada em parede que a formiga alcança e que
                        // ainda não tem esse material. Apagar tira a marca de qualquer material.
                        byte fortifyValue = FortifyValueOf((int)_brushMode);
                        if (!marked)
                            _grid.SetFortifyTarget(x, y, 0);
                        else if (_grid.CanPaintFortify(x, y, fortifyValue))
                            _grid.SetFortifyTarget(x, y, fortifyValue);
                        break;
                    default:
                        // Cavar não marca plantas: quem as marca para colher é a ferramenta Coletar. Na grama do topo, cavar
                        // tira a marca de coleta: o bloco volta a ser cavado como terra.
                        // A serapilheira também é do Coletar (pedido do desenvolvedor em 2026-12-05), salvo a que virou parede
                        // rebocada de sala: essa é cavada como parede (relato do desenvolvedor em 2026-12-09).
                        if (!CellMaterials.IsAnyPlant(_grid.Get(x, y)) &&
                            (_grid.Get(x, y) != CellMaterial.Litter || _grid.GetLining(x, y) != 0))
                        {
                            _grid.SetMarked(x, y, marked);
                            if (_grid.Get(x, y) == CellMaterial.Grass)
                                _grid.SetCollectMarked(x, y, false);
                        }
                        break;
                }
            }
            if (denied)
                Deny();

            // Mesmo aviso da rainha sem nutrientes: som de recusa e "!" na mira, uma vez por traço.
            void Deny()
            {
                if (_strokeDenied)
                    return;
                _strokeDenied = true;
                DenyAt(_brushCell);
            }
        }

        /// <summary>
        /// Ferramenta Coletar: planta (em pé ou solta) ganha a marca comum, que as formigas leem como colheita; água ganha a
        /// marca de coleta (<see cref="PixelGrid.SetCollectMarked"/>); a grama do topo da superfície ganha as duas (é colhida
        /// como folha); a serapilheira ganha a marca comum (é cavada como antes, mas só por esta ferramenta). O resto (terra,
        /// pedra, areia...) é do pincel Cavar e fica de fora. A célula vazia logo acima da grama
        /// marca a grama de baixo, onde o desenho das folhas transborda. Nada é marcado dentro de um depósito; desmarcar é livre.
        /// A linha da raiz da planta em pé não é marcada: ela nunca é cortada (<see cref="VegetationSimulation.CanHarvest"/>)
        /// e a marca ficava para sempre na base, com as formigas paradas (relato do desenvolvedor em 2026-10-26).
        /// </summary>
        void PaintCollect(int x, int y, bool marked)
        {
            CellMaterial material = _grid.Get(x, y);
            if (material == CellMaterial.Litter)
            {
                // Serapilheira (pedido do desenvolvedor em 2026-12-05): marca comum, cavada como antes, mas pelo Coletar.
                if (!marked || _grid.GetStorageRoom(x, y) == StorageKind.None)
                    _grid.SetMarked(x, y, marked);
                return;
            }
            if (CellMaterials.IsAnyPlant(material))
            {
                if (!marked || _grid.GetStorageRoom(x, y) == StorageKind.None &&
                    (!CellMaterials.IsPlant(material) || VegetationSimulation.CanHarvest(_grid, x, y)))
                    _grid.SetMarked(x, y, marked);
                return;
            }
            if (material == CellMaterial.Empty && !_grid.HasWater(x, y) && _grid.Get(x, y - 1) == CellMaterial.Grass)
                y--;
            if (_grid.Get(x, y) == CellMaterial.Grass)
            {
                if (marked && !_grid.CanCollectMark(x, y))
                    return;
                _grid.SetCollectMarked(x, y, marked);
                _grid.SetMarked(x, y, marked);
                return;
            }
            // Só a célula pintada (pedido de 2026-12-10; a marca do lago inteiro do KI-100 saiu).
            _grid.SetCollectMarked(x, y, marked);
        }

        void OnGUI()
        {
            if (_grid != null && _showChunkLines && Event.current.type == EventType.Repaint)
                DrawChunkLines();
            if (_colony != null && _showStats)
            {
                // Canto inferior direito: o HUD de jogo ocupa o topo e a esquerda.
                var statsRect = new Rect(Screen.width - StatsPanelWidth - 10f, Screen.height - StatsPanelHeight - 10f, StatsPanelWidth, StatsPanelHeight);
                _statsOverlay.Capture = _perfCapture;
                _statsOverlay.Draw(statsRect, _colony, _grid, _vegetation, SpeedSteps[_speedIndex], _paused, _ticksPerSecond, _maxTicksPerFrame, _maxSimMsPerFrame);
            }
            if (_colony == null || !_showDebugHud)
                return;

            GUILayout.BeginArea(_hudRect, GUI.skin.box);
            GUILayout.Label("<b>Formigário — protótipo</b>", RichLabel());
            GUILayout.Label($"Tempo de partida: {MatchTimer.Format(_matchTimer.Seconds)}");
            GUILayout.Label($"Formigas: {_colony.Ants.Count}");
            GUILayout.Label($"<b>Nutrientes: {_colony.Nutrients}</b>   (consumidos pela rainha: {_colony.TotalNutrients})", RichLabel());
            GUILayout.Label($"Sala de nutrientes: {NutrientRoomStatus()}");
            GUILayout.Label($"Gotas de orvalho: {DewRoomStatus()}");
            GUILayout.Label($"Fazenda de pulgões: {FarmStatus()}");
            GUILayout.Label($"Plantas: {_vegetation.PlantCount} · colhidos: {_colony.HarvestedPixels} px · cresceram: {_vegetation.GrownCells} px");
            GUILayout.Label($"Terra retirada: {_colony.TotalDelivered}");
            GUILayout.Label($"Depósitos (guardado/vagas): alimentos {DepotLine(StorageKind.Food)} · construção {DepotLine(StorageKind.Blocks)} · " +
                            $"água {DepotLine(StorageKind.Water)} · areia {DepotLine(StorageKind.Sand)} · cogumelos {DepotLine(StorageKind.Mushroom)} · serapilheira {DepotLine(StorageKind.Litter)} · néctar {DepotLine(StorageKind.Nectar)} · minério {DepotLine(StorageKind.Ore)} · fundição {DepotLine(StorageKind.Smelter)} · forja {DepotLine(StorageKind.Forge)} · " +
                            $"armas {DepotLine(StorageKind.Armory)} · armaduras {DepotLine(StorageKind.Wardrobe)} · nutrientes {DepotLine(StorageKind.Nutrients)} · cozinha {_colony.BuiltStoves}/{_colony.Stoves.Count} estações · " +
                            $"soltos {_colony.LooseItems}");
            GUILayout.Label($"Pixels marcados: {_grid.MarkedCount} para cavar · {_grid.BuildMarkedCount} para construir");
            GUILayout.Label($"Rainha: {QueenStatus()}");
            GUILayout.Label($"Cupins  [F4]: {RaidStatus()}");
            GUILayout.Label(_colony.StickInsect != null
                ? $"Bicho-pau [F6]: x {_colony.StickInsect.X:0}, vida {_colony.StickInsect.Health:0}/{_colony.StickInsect.MaxHealth:0}, {(_colony.StickInsect.Sieging ? $"cerco: {_colony.StickInsect.Strikes} golpes, cabeça {_colony.StickInsect.HeadS:0}" : "andando")}, {_colony.CountStickInsectRiders()} em cima"
                : "Bicho-pau [F6]: fora do mapa");
            GUILayout.Label($"Criação: {_colony.Breeding} · ovos {_colony.Brood.Eggs} larvas {_colony.Brood.Larvae} pupas {_colony.Brood.Pupae} · vagas {_colony.AdultCapacity} (berçário {_colony.NurserySlots})");
            GUILayout.Label($"Tempo  [C]   dissolvidos: {_rain.DissolvedCells} · compactados: {_rain.PackedCells}");
            GUILayout.Label($"Água: {_grid.WaterCount} px · terra amolecida: {_water.ErodedCells}");
            int weather = GUILayout.Toolbar((int)_weather, WeatherLabels);
            if (weather != (int)_weather)
                SetWeather((Weather)weather);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Salvar  [F5]"))
                SaveGame();
            if (GUILayout.Button("Carregar  [F9]"))
                LoadGame();
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(_saveStatus) && Time.unscaledTime < _saveStatusUntil)
                GUILayout.Label(_saveStatus);
            GUILayout.Label("Pincel  [B]");
            SetBrush(GUILayout.SelectionGrid((int)_brushMode, BrushLabels, 3));
            GUILayout.Label($"Velocidade: x{SpeedSteps[_speedIndex]}  [1/2/3]   Pincel: {_brushRadius}  [Ctrl+scroll]");
            GUILayout.Label(_mapSource == MapSource.Image ?"Esq.: marcar · Dir.: desmarcar · R: reiniciar mapa" : "Esq.: marcar · Dir.: desmarcar · R: novo mapa");
            GUILayout.Label("WASD / botão do meio: mover · Q/E ou scroll: zoom");
            RectInt active = _grid.Active;
            GUILayout.Label($"Mapa gerado: {active.width}x{active.height} de {_grid.Width}x{_grid.Height}");
            GUILayout.Label($"Sim: {_simMsSmoothed:0.00} ms · Render: {_renderMsSmoothed:0.00} ms · {1f / Mathf.Max(Time.smoothDeltaTime, 0.0001f):0} fps");
            GUILayout.EndArea();
        }

        /// <summary>
        /// Linhas verticais e horizontais nas fronteiras dos blocos da grade, só na parte visível (câmera ortográfica: são
        /// retângulos de 1 px na tela). Destaca a cada <see cref="ChunkMajorEvery"/> blocos.
        /// </summary>
        void DrawChunkLines()
        {
            Vector3 origin = _view.transform.position;
            Vector3 bottomLeft = _camera.ScreenToWorldPoint(new Vector3(0f, 0f, -_camera.transform.position.z)) - origin;
            Vector3 topRight = _camera.ScreenToWorldPoint(new Vector3(Screen.width, Screen.height, -_camera.transform.position.z)) - origin;
            int size = PixelGrid.ChunkSize;
            int cx0 = Mathf.Clamp(Mathf.FloorToInt(bottomLeft.x / size), 0, _grid.ChunkColumns);
            int cx1 = Mathf.Clamp(Mathf.CeilToInt(topRight.x / size), 0, _grid.ChunkColumns);
            int cy0 = Mathf.Clamp(Mathf.FloorToInt(bottomLeft.y / size), 0, _grid.ChunkRows);
            int cy1 = Mathf.Clamp(Mathf.CeilToInt(topRight.y / size), 0, _grid.ChunkRows);
            float gridBottom = _camera.WorldToScreenPoint(origin).y;
            float gridTop = _camera.WorldToScreenPoint(origin + new Vector3(0f, _grid.Height, 0f)).y;
            float gridLeft = _camera.WorldToScreenPoint(origin).x;
            float gridRight = _camera.WorldToScreenPoint(origin + new Vector3(_grid.Width, 0f, 0f)).x;
            Color previous = GUI.color;
            Texture2D white = Texture2D.whiteTexture;
            for (int cx = cx0; cx <= cx1; cx++)
            {
                float x = _camera.WorldToScreenPoint(origin + new Vector3(cx * size, 0f, 0f)).x;
                GUI.color = cx % ChunkMajorEvery == 0 ? ChunkLineMajorColor : ChunkLineColor;
                GUI.DrawTexture(new Rect(x, Screen.height - gridTop, 1f, gridTop - gridBottom), white);
            }
            for (int cy = cy0; cy <= cy1; cy++)
            {
                float y = Screen.height - _camera.WorldToScreenPoint(origin + new Vector3(0f, cy * size, 0f)).y;
                GUI.color = cy % ChunkMajorEvery == 0 ? ChunkLineMajorColor : ChunkLineColor;
                GUI.DrawTexture(new Rect(gridLeft, y, gridRight - gridLeft, 1f), white);
            }
            GUI.color = previous;
        }

        string NutrientRoomStatus()
        {
            if (_grid.NutrientRoomCount == 0 && _grid.NutrientCount == 0)
                return "nenhuma (pinte uma com o pincel Sala de nutrientes)";
            if (_grid.BedCount == 0)
                return _colony.BedSpots > 0
                    ? $"{_grid.NutrientCount} prontos · sem canteiro (as formigas trazem terra fofa ao cavar)"
                    : $"{_grid.NutrientCount} prontos · sem lugar para canteiro (cave a sala: chão firme e 2 de altura)";
            string paused = _colony.HarvestPaused ? " — colheita pausada" : "";
            return $"{_grid.BedCount} canteiros: {_colony.BedsAwaitingPlant} sem planta, {_colony.BedsAwaitingWater} sem água, " +
                   $"{_grid.GrowingBedCount} brotando · {_grid.NutrientCount} prontos{paused}";
        }

        string DepotLine(StorageKind kind) =>
            _colony.HasDepot(kind) ? $"{_colony.DepotStock(kind)}/{_colony.DepotFree(kind)}" : "—";

        string DewRoomStatus()
        {
            switch (_colony.DewState)
            {
                case DewRoomState.None: return "nenhuma (pinte uma com o pincel Gotas de orvalho)";
                case DewRoomState.Soil: return $"etapa 1: terra fofa ({_colony.DewSoilSpots} pontos)";
                case DewRoomState.Leaf: return $"etapa 2: folha ({_colony.DewLeafSpots} pontos)";
                case DewRoomState.Stale: return $"ajustando a forma ({_colony.DewStaleCount} peças fora do lugar)";
                case DewRoomState.NoSpot: return "sem lugar para terra fofa (cave a sala: 4 de altura)";
                case DewRoomState.Paused: return $"pronta, seção desligada · {_colony.DewDrops} gotas";
                case DewRoomState.Full: return $"cheia, esperando levarem a água · {_colony.DewDrops} gotas";
                default: return $"pingando · próxima em {Mathf.CeilToInt(_colony.DewSecondsToDrop)} s · {_colony.DewDrops} gotas";
            }
        }

        string FarmStatus()
        {
            if (_grid.FarmRoomCount == 0)
                return _colony.FarmUnlocked ? "nenhuma (pinte uma com o pincel Fazenda de pulgões)" : "bloqueada (câmara A0)";
            return $"{_colony.Aphids.Count}/{_colony.AphidCap} pulgões · {_colony.StallCount}/{_colony.StallSites.Count} baias prontas · {_colony.TroughsWaiting} cochos vazios · " +
                   $"{_colony.AphidMilkings} ordenhas · {_colony.AphidDrips} gotas · cogumelos {_colony.MushroomItems} · pretos {_colony.AphidsCorrupted}";
        }

        string RaidStatus()
        {
            switch (_colony.RaidState)
            {
                case RaidState.Warning:
                    return $"ataque em {Mathf.CeilToInt(_colony.SecondsToNextRaid)} s";
                case RaidState.Active:
                    return $"{_colony.LiveTermites} vivos ({_colony.RaidObjective}) · mortos {_colony.TermitesKilled} · formigas mortas {_colony.AntsKilledInCombat}";
                default:
                    if (!_termiteRaids)
                        return "desligados";
                    return _colony.RaidsUnlocked
                        ? $"próximo em {Mathf.CeilToInt(_colony.SecondsToNextRaid)} s · {_colony.RaidsSurvived} repelidos · até {_colony.TermiteCap:P0} das formigas"
                        : $"começam com {_raidSettings.MinAnts} formigas";
            }
        }

        string QueenStatus()
        {
            if (_colony.QueenRoomSize == 0)
                return _grid.QueenRoomCount == 0 ? "sem sala (pinte uma com o pincel Sala da rainha)" : "sala pintada ainda maciça (cave-a)";
            if (_colony.QueenInRoom)
                return $"na sala ({_colony.QueenRoomSize} px)";
            return _colony.QueenCanReachRoom
                ? $"indo para a sala ({_colony.QueenRoomSize} px)"
                : "sala sem caminho até ela (ligue por um túnel)";
        }

        static GUIStyle _richLabel;

        static GUIStyle RichLabel()
        {
            if (_richLabel == null)
                _richLabel = new GUIStyle(GUI.skin.label) { richText = true };
            return _richLabel;
        }
    }
}
