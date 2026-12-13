using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fabula.Incrementant.World
{
    /// <summary>
    /// Etapa de um canteiro da sala de nutrientes (valor gravado no save: não renumerar). A formiga põe a terra fofa
    /// (<see cref="Soil"/>), depois a planta (<see cref="Planted"/>) e depois a água (<see cref="Growing"/>); brotado, ele
    /// gera nutrientes prontos nos lados livres e volta a <see cref="Soil"/>.
    /// </summary>
    public enum BedStage : byte
    {
        None = 0,
        /// <summary>Só a terra fofa: espera um pedaço de planta.</summary>
        Soil = 1,
        /// <summary>Terra com planta: espera um bloco de água.</summary>
        Planted = 2,
        /// <summary>Regado: brota no tempo de <c>ColonySettings.NutrientCureSeconds</c>, com formiga cuidando da sala.</summary>
        Growing = 3,
    }

    /// <summary>
    /// Grade de células do terreno. Origem no canto inferior esquerdo, y para cima, índice = y * Width + x.
    /// <see cref="Width"/>/<see cref="Height"/> são a capacidade (o mundo inteiro); só a área ativa
    /// (<see cref="Active"/>, já gerada) existe para o jogo. Fora dela é tratado como <see cref="CellMaterial.Bedrock"/>.
    /// A área ativa só cresce (<see cref="ExpandActive"/>), conforme o mapa procedural é revelado.
    /// </summary>
    public sealed partial class PixelGrid
    {
        readonly CellMaterial[] _cells;
        readonly byte[] _shades;
        readonly bool[] _marked;
        readonly bool[] _buildMarked;
        // Marca de obra que vira cogumelo luminoso em vez de terra encaixada (sempre junto de _buildMarked).
        readonly bool[] _glowMushroomMarked;
        // Sala da rainha: lugar pintado pelo jogador, independente do material (não acompanha grãos que caem).
        readonly bool[] _queenRoom;
        // Sala de nutrientes: lugar pintado (como a sala da rainha). É onde as formigas montam os canteiros.
        readonly bool[] _nutrientRoom;
        // Berçário: lugar pintado (como as outras salas). Cada célula vazia e alcançável conta para as vagas de cria.
        readonly bool[] _nurseryRoom;
        // Área de resíduos: lugar pintado (como as outras salas). As formigas empilham ali entulho e restos, que se decompõem.
        readonly bool[] _wasteRoom;
        // Modo de conversão de cada célula da área de resíduos (Colony.WasteMode como byte; 0 fora da área).
        readonly byte[] _wasteKind;
        readonly bool[] _dewRoom;
        // Fazenda de pulgões: lugar pintado (como as outras salas). Os pulgões vivem nas baias do chão dela.
        readonly bool[] _farmRoom;
        // Escola (REQ-112): lugar pintado (como as outras salas). As alunas trocam de classe ali, cuidadas pelas cuidadoras.
        readonly bool[] _schoolRoom;
        // Postos de vigia (pedido do desenvolvedor em 2026-10-26): lugar pintado na superfície, acima do solo original, onde o
        // soldado (1) ou a cuspideira (2) esperam o ataque com a câmara de prontidão; 0 = nenhum.
        readonly byte[] _guardPost;
        // Nutriente pronto: camada à parte, só em célula sem material. Não bloqueia a passagem (a célula continua vazia).
        readonly bool[] _nutrient;
        /// <summary>O nutriente da célula é o melhor, feito na cozinha (REQ-117): subconjunto de <see cref="_nutrient"/>.</summary>
        readonly bool[] _richNutrient;
        // Canteiro: etapa do cultivo de uma célula de terra fofa (Spoil) e segundos que faltam para ele brotar.
        readonly BedStage[] _bedStage;
        readonly float[] _bedGrow;
        // Células com canteiro, para percorrer só elas.
        readonly List<int> _beds = new List<int>();
        readonly byte[] _wetness;
        // Água: camada à parte, só em células sem material. Para navegação e estrutura a célula continua vazia.
        readonly bool[] _water;
        // Planta atrás do material: pixel de planta que terra (ou outro sólido) cobriu. Volta quando a célula esvazia.
        readonly CellMaterial[] _behind;
        readonly byte[] _behindShades;
        // Fundo do cenário: célula coberta pela arte de um elemento de perto (cogumelo, graveto, folha seca, pedrinha).
        // Não é material: só diz que ali há algo atrás do vidro em que a formiga pode andar (AntNavigation.IsWalkable).
        readonly bool[] _backdrop;
        // Obra: sólido encaixado por uma formiga construindo. Some quando o material da célula muda.
        readonly bool[] _built;
        // Ruína: terra/areia que veio de uma obra desfeita pela chuva ou pela água. Segue o grão; some quando o material muda
        // por outro motivo (a chuva repõe a marca nas trocas da cadeia de desgaste, ver RainSimulation).
        readonly bool[] _ruin;
        // Reboco de sala construída (REQ-058): terra em volta de uma sala que a formiga rebocou. Guarda o ambiente cujo bloco a
        // célula desenha (valor da colônia, 0 = nenhum) e some quando o material muda.
        readonly byte[] _lining;
        // Sala pronta: célula de sala cujo trecho tem o reboco completo. Estado derivado, refeito pela colônia (não vai para o save).
        readonly bool[] _roomFinished;
        readonly int[] _surfaceY;
        // Nível da água do laguinho original por coluna (-1 = sem laguinho). Água acima do solo fora dele evapora.
        readonly int[] _lakeLevelY;
        // Coluna cuja célula do solo original foi aberta pela colônia (ou pelo poço do gerador). Só essas contam como boca do
        // formigueiro: a covinha que a água ou a areia abrem no chão fica de fora (vai para o save, versão 64).
        readonly bool[] _colonyOpening;

        // Blocos de ChunkSize x ChunkSize células. Toda mudança de célula "toca" o bloco dela e os vizinhos que
        // encostam na célula: acorda o bloco para a simulação granular e muda a versão do bloco (caches de navegação).
        readonly bool[] _chunkAwake;
        readonly bool[] _chunkAwakeNext;
        readonly bool[] _rowAwake;
        readonly bool[] _rowAwakeNext;
        readonly int[] _chunkVersion;
        // Versão por bloco só das marcas de escavação e do reboco (A3: filtro da varredura do reboco, AntColony.Lining).
        readonly int[] _chunkMarkLining;
        int _markLiningCounter;
        // Versão visual do bloco: muda quando qualquer coisa que o render do terreno desenha numa célula dele muda.
        readonly int[] _chunkRender;
        int _renderCounter;
        // Registro circular das células cuja aparência mudou sem mudar a forma do terreno (água, umidade, marcas, salas,
        // depósitos, nutriente, troca de material sólido por sólido): cada view lê a partir do ponto em que parou.
        readonly int[] _renderLog = new int[RenderLogCapacity];
        long _renderLogCount;
        public const int RenderLogCapacity = 1 << 16;
        readonly int[] _chunkMarked;
        readonly int[] _chunkDebris;
        readonly int[] _chunkBuildMarked;
        readonly int[] _chunkQueenRoom;
        readonly int[] _chunkNutrientRoom;
        readonly int[] _chunkNurseryRoom;
        readonly int[] _chunkWasteRoom;
        readonly int[] _chunkDewRoom;
        readonly int[] _chunkFarmRoom;
        readonly int[] _chunkSchoolRoom;
        readonly int[] _chunkGuardPost;
        readonly int[] _guardPostCount = new int[GuardPostKinds];
        readonly int[] _chunkNutrient;
        readonly int[] _chunkWater;
        readonly int[] _rowWater;
        // Despertar próprio da água (avançado por WaterSimulation), independente do da física granular.
        readonly bool[] _waterAwake;
        readonly bool[] _waterAwakeNext;
        int _touchCounter;

        int _minX;
        int _minY;
        int _maxX;
        int _maxY;

        public int Width { get; }
        public int Height { get; }

        /// <summary>Muda sempre que uma célula passa de vazia para sólida ou o contrário (invalida a navegação).</summary>
        public int StructureVersion { get; private set; }

        /// <summary>Muda sempre que uma marcação (de escavação, de construção ou de sala da rainha) é criada ou removida.</summary>
        public int MarkVersion { get; private set; }

        /// <summary>
        /// Conta os alvos marcados que surgiram para cavar ou colher (marca nova, marca de coleta nova na grama marcada); o
        /// pixel marcado que cai para outra célula não conta. Só diagnóstico (benchmark).
        /// </summary>
        public int MarkAddVersion { get; private set; }

        void NoteMarkAdded(int index) => MarkAddVersion++;

        /// <summary>Células marcadas para escavar.</summary>
        public int MarkedCount { get; private set; }

        /// <summary>Pixels de planta soltos (<see cref="CellMaterials.IsPlantDebris"/>) à espera de colheita; cada um já ocupa um slot da sala de nutrientes.</summary>
        public int PlantDebrisCount { get; private set; }

        /// <summary>Células vazias marcadas para as formigas preencherem com terra.</summary>
        public int BuildMarkedCount { get; private set; }

        /// <summary>Células pintadas como sala da rainha.</summary>
        public int QueenRoomCount { get; private set; }

        /// <summary>Células pintadas como sala de nutrientes (slots, quando vazias).</summary>
        public int NutrientRoomCount { get; private set; }

        /// <summary>Células pintadas como berçário.</summary>
        public int NurseryRoomCount { get; private set; }

        /// <summary>Células pintadas como área de resíduos.</summary>
        public int WasteRoomCount { get; private set; }

        // Células da área de resíduos por modo (índice = Colony.WasteMode como byte): cada modo tem o próprio limite de área.
        const int WasteKinds = 5;
        readonly int[] _wasteKindCount = new int[WasteKinds];

        /// <summary>Células da área de resíduos pintadas com o modo <paramref name="kind"/> (<c>Colony.WasteMode</c> como byte).</summary>
        public int GetWasteKindCount(byte kind) => kind < WasteKinds ? _wasteKindCount[kind] : 0;

        void CountWasteKind(byte kind, int delta)
        {
            if (delta != 0 && kind < WasteKinds)
                _wasteKindCount[kind] += delta;
        }
        public int DewRoomCount { get; private set; }

        /// <summary>Células pintadas como fazenda de pulgões.</summary>
        public int FarmRoomCount { get; private set; }

        /// <summary>Células pintadas como Escola (REQ-112).</summary>
        public int SchoolRoomCount { get; private set; }

        /// <summary>Tipos de posto de vigia mais o 0 (nenhum): 1 = soldado, 2 = cuspideira.</summary>
        public const int GuardPostKinds = 3;

        /// <summary>Nutrientes prontos no chão (células com a camada de nutriente), à espera de serem levados à rainha.</summary>
        public int NutrientCount { get; private set; }

        /// <summary>Canteiros (terra fofa posta pelas formigas na sala de nutrientes), em qualquer etapa.</summary>
        public int BedCount => _beds.Count;

        /// <summary>Canteiros regados que estão brotando (<see cref="BedStage.Growing"/>).</summary>
        public int GrowingBedCount { get; private set; }

        /// <summary>
        /// Muda quando a sala de nutrientes é pintada/apagada, um nutriente aparece, é retirado ou perdido, ou um canteiro
        /// é montado, muda de etapa ou se desfaz.
        /// </summary>
        public int NutrientVersion { get; private set; }

        /// <summary>Muda sempre que alguma célula ganha ou perde água (a água que escorre muda isto a cada passo).</summary>
        public int WaterVersion { get; private set; }

        /// <summary>Quantas células têm umidade (chuva leve) maior que zero.</summary>
        public int WetCount { get; private set; }

        /// <summary>Quantas células têm água.</summary>
        public int WaterCount { get; private set; }

        public PixelGrid(int width, int height)
        {
            if (width < 3 || height < 3)
                throw new ArgumentOutOfRangeException(nameof(width), "A grade precisa de pelo menos 3x3 células.");

            Width = width;
            Height = height;
            _cells = new CellMaterial[width * height];
            _shades = new byte[width * height];
            _marked = new bool[width * height];
            _buildMarked = new bool[width * height];
            _glowMushroomMarked = new bool[width * height];
            _queenRoom = new bool[width * height];
            _nutrientRoom = new bool[width * height];
            _nurseryRoom = new bool[width * height];
            _wasteRoom = new bool[width * height];
            _wasteKind = new byte[width * height];
            _dewRoom = new bool[width * height];
            _farmRoom = new bool[width * height];
            _schoolRoom = new bool[width * height];
            _guardPost = new byte[width * height];
            _nutrient = new bool[width * height];
            _richNutrient = new bool[width * height];
            _bedStage = new BedStage[width * height];
            _bedGrow = new float[width * height];
            _wetness = new byte[width * height];
            _water = new bool[width * height];
            _behind = new CellMaterial[width * height];
            _behindShades = new byte[width * height];
            _backdrop = new bool[width * height];
            _built = new bool[width * height];
            _ruin = new bool[width * height];
            _lining = new byte[width * height];
            _roomFinished = new bool[width * height];
            _surfaceY = new int[width];
            for (int x = 0; x < width; x++)
                _surfaceY[x] = -1;
            _lakeLevelY = new int[width];
            for (int x = 0; x < width; x++)
                _lakeLevelY[x] = -1;
            _colonyOpening = new bool[width];
            _maxX = width;
            _maxY = height;

            ChunkColumns = (width + ChunkSize - 1) >> ChunkShift;
            ChunkRows = (height + ChunkSize - 1) >> ChunkShift;
            int chunks = ChunkColumns * ChunkRows;
            _chunkAwake = new bool[chunks];
            _chunkAwakeNext = new bool[chunks];
            _rowAwake = new bool[ChunkRows];
            _rowAwakeNext = new bool[ChunkRows];
            _chunkVersion = new int[chunks];
            _chunkMarkLining = new int[chunks];
            _chunkRender = new int[chunks];
            _chunkMarked = new int[chunks];
            _chunkDebris = new int[chunks];
            _chunkBuildMarked = new int[chunks];
            _chunkQueenRoom = new int[chunks];
            _chunkNutrientRoom = new int[chunks];
            _chunkNurseryRoom = new int[chunks];
            _chunkWasteRoom = new int[chunks];
            _chunkDewRoom = new int[chunks];
            _chunkFarmRoom = new int[chunks];
            _chunkSchoolRoom = new int[chunks];
            _chunkGuardPost = new int[chunks];
            _chunkNutrient = new int[chunks];
            _chunkWater = new int[chunks];
            _rowWater = new int[ChunkRows];
            _waterAwake = new bool[chunks];
            _waterAwakeNext = new bool[chunks];
            InitStorage(width * height, chunks);
            TouchAll();
        }

        public const int ChunkShift = 4;
        public const int ChunkSize = 1 << ChunkShift;
        public int ChunkColumns { get; }
        public int ChunkRows { get; }

        /// <summary>Área já gerada, em células. Começa igual à grade inteira.</summary>
        public RectInt Active => new RectInt(_minX, _minY, _maxX - _minX, _maxY - _minY);

        /// <summary>Dentro da área ativa (gerada). É o limite que vale para simulação, navegação e marcação.</summary>
        public bool InBounds(int x, int y) => x >= _minX && x < _maxX && y >= _minY && y < _maxY;

        /// <summary>Restringe a área ativa a <paramref name="area"/> (recortada à grade). Usado ao começar um mapa expansível.</summary>
        public void SetActive(RectInt area)
        {
            _minX = Math.Max(0, area.xMin);
            _minY = Math.Max(0, area.yMin);
            _maxX = Math.Min(Width, area.xMax);
            _maxY = Math.Min(Height, area.yMax);
            StructureVersion++;
            TouchAll();
        }

        /// <summary>
        /// Une <paramref name="area"/> à área ativa (nunca encolhe). Quem chama preenche as células novas logo depois;
        /// até lá elas valem o que estiver no array (vazio). Devolve false se nada mudou.
        /// </summary>
        public bool ExpandActive(RectInt area)
        {
            int minX = Math.Max(0, Math.Min(_minX, area.xMin));
            int minY = Math.Max(0, Math.Min(_minY, area.yMin));
            int maxX = Math.Min(Width, Math.Max(_maxX, area.xMax));
            int maxY = Math.Min(Height, Math.Max(_maxY, area.yMax));
            if (minX == _minX && minY == _minY && maxX == _maxX && maxY == _maxY)
                return false;
            // As faixas novas deixam de valer Bedrock (InBounds): toca cada uma, com a borda antiga junto.
            TouchRect(minX, minY, _minX, maxY, true);
            TouchRect(_maxX, minY, maxX, maxY, true);
            TouchRect(_minX, minY, _maxX, _minY, true);
            TouchRect(_minX, _maxY, _maxX, maxY, true);
            _minX = minX;
            _minY = minY;
            _maxX = maxX;
            _maxY = maxY;
            StructureVersion++;
            return true;
        }

        public int ToIndex(int x, int y) => y * Width + x;

        public CellMaterial Get(int x, int y) => InBounds(x, y) ? _cells[y * Width + x] : CellMaterial.Bedrock;

        public byte GetShade(int x, int y) => InBounds(x, y) ? _shades[y * Width + x] : (byte)0;

        public bool IsSolid(int x, int y) => Get(x, y) != CellMaterial.Empty;

        public bool IsMarked(int x, int y) => InBounds(x, y) && _marked[y * Width + x];

        /// <summary>Marca de construção: célula vazia que as formigas devem preencher com terra.</summary>
        public bool IsBuildMarked(int x, int y) => InBounds(x, y) && _buildMarked[y * Width + x];

        /// <summary>Marca de obra do pincel Cogumelo luminoso: a formiga encaixa ali um <see cref="CellMaterial.GlowMushroom"/>.</summary>
        public bool IsGlowMushroomMarked(int x, int y) => InBounds(x, y) && _glowMushroomMarked[y * Width + x];

        /// <summary>
        /// A célula tem trabalho pedido por algum pincel: cavar ou coletar (marca comum), água marcada com água agora,
        /// construir, cogumelo luminoso, reparar ou fortificar. Usado pela busca de marcas que ninguém alcança.
        /// </summary>
        public bool HasWorkMark(int x, int y) =>
            IsMarked(x, y) || IsBuildMarked(x, y) || IsGlowMushroomMarked(x, y) || IsCollectWater(x, y) ||
            IsRepairMarked(x, y) || IsFortifyMarked(x, y);

        // Células que receberam alguma marca de trabalho (REQ-181): a busca das inalcançáveis percorre só elas, e não a área
        // ativa inteira (2,8 milhões de células no quicksave do desenvolvedor, ~190 ms por varredura). Quem põe uma marca
        // avisa (NoteWorkMark); a marca tirada sai na próxima leitura, então os caminhos que apagam não precisam avisar.
        readonly HashSet<int> _workMarkCells = new HashSet<int>();
        readonly List<int> _workMarkStale = new List<int>();

        /// <summary>Muda quando alguma marca de trabalho é posta (qualquer pincel); tirar marca não muda.</summary>
        public int WorkMarkAddVersion { get; private set; }

        void NoteWorkMark(int index)
        {
            _workMarkCells.Add(index);
            WorkMarkAddVersion++;
        }

        /// <summary>
        /// Põe em <paramref name="into"/>, em ordem de índice, as células com alguma marca de trabalho agora (a de coleta conta
        /// mesmo sem água; quem lê confere <see cref="HasWorkMark"/>). Tira da lista interna as que perderam a marca.
        /// </summary>
        public void GetWorkMarkCells(List<int> into)
        {
            into.Clear();
            _workMarkStale.Clear();
            foreach (int i in _workMarkCells)
            {
                if (HasWorkMarkFlag(i))
                    into.Add(i);
                else
                    _workMarkStale.Add(i);
            }
            foreach (int i in _workMarkStale)
                _workMarkCells.Remove(i);
            into.Sort();
        }

        bool HasWorkMarkFlag(int i) =>
            _marked[i] || _buildMarked[i] || _glowMushroomMarked[i] || _collectMarked != null && _collectMarked[i] ||
            _repairMarked != null && _repairMarked[i] || _fortifyTarget != null && _fortifyTarget[i] != 0;

        /// <summary>Há alguma marca de trabalho no mapa (descarte barato antes de procurar as inalcançáveis).</summary>
        public bool AnyWorkMarks => MarkedCount > 0 || BuildMarkedCount > 0 || CollectMarkedCount > 0 || RepairMarkedCount > 0 ||
                                    FortifyMarkedCount > 0;

        /// <summary>
        /// Onde o cogumelo luminoso pode ser marcado: célula vazia dentro do formigueiro (no solo original ou abaixo dele),
        /// presa a terra por um dos 4 lados (chão, teto ou parede), para ele não ficar solto no meio do túnel.
        /// </summary>
        public bool CanPlaceGlowMushroom(int x, int y)
        {
            if (!InBounds(x, y) || _cells[y * Width + x] != CellMaterial.Empty || y > GetSurfaceY(x))
                return false;
            return IsSolid(x, y - 1) || IsSolid(x, y + 1) || IsSolid(x - 1, y) || IsSolid(x + 1, y);
        }

        /// <summary>Quanto dura um cogumelo luminoso feito com terra (sem a fabricação dos pulgões): 1 minuto simulado.</summary>
        public const float FleetingGlowSeconds = 60f;

        // Cogumelos feitos com terra e o instante (em _fleetingClock) em que somem; os dos pulgões não entram aqui.
        readonly Dictionary<int, float> _fleetingGlow = new Dictionary<int, float>();
        readonly List<int> _fleetingDue = new List<int>();
        float _fleetingClock;

        public int FleetingGlowCount => _fleetingGlow.Count;

        /// <summary>O cogumelo da célula é de terra e some sozinho (<see cref="FleetingGlowSeconds"/> depois de encaixado).</summary>
        public bool IsFleetingGlow(int x, int y) => InBounds(x, y) && _fleetingGlow.ContainsKey(y * Width + x);

        /// <summary>Marca o cogumelo da célula como passageiro: ele some depois de <paramref name="seconds"/>. Só vale sobre um <see cref="CellMaterial.GlowMushroom"/>.</summary>
        public bool SetFleetingGlow(int x, int y, float seconds = FleetingGlowSeconds)
        {
            if (!InBounds(x, y) || _cells[y * Width + x] != CellMaterial.GlowMushroom)
                return false;
            _fleetingGlow[y * Width + x] = _fleetingClock + seconds;
            // Muda o desenho (a linha do atlas do cogumelo de terra): a célula é redesenhada.
            DirtyRender(y * Width + x);
            return true;
        }

        /// <summary>
        /// Avança o relógio dos cogumelos passageiros e esvazia os que venceram. Devolve as células esvaziadas em
        /// <paramref name="expired"/> (índices), para quem chama emitir o efeito.
        /// </summary>
        public void AdvanceFleetingGlow(float deltaTime, List<int> expired)
        {
            _fleetingClock += deltaTime;
            if (_fleetingGlow.Count == 0)
                return;
            _fleetingDue.Clear();
            foreach (KeyValuePair<int, float> pair in _fleetingGlow)
            {
                if (pair.Value <= _fleetingClock)
                    _fleetingDue.Add(pair.Key);
            }
            // Set tira a célula do dicionário (o cogumelo saiu), por isso o laço é separado do anterior.
            foreach (int i in _fleetingDue)
            {
                expired?.Add(i);
                Set(i % Width, i / Width, CellMaterial.Empty, 0);
            }
            _fleetingDue.Clear();
        }

        /// <summary>
        /// Marca/desmarca a célula para um cogumelo luminoso: é uma marca de obra (<see cref="SetBuildMarked"/>) que a formiga
        /// preenche com <see cref="CellMaterial.GlowMushroom"/>. Só onde <see cref="CanPlaceGlowMushroom"/> aceita; desmarcar
        /// só apaga marcas de cogumelo (a obra comum fica). Devolve false se nada mudou.
        /// </summary>
        /// <param name="skipPlacementCheck">O save repõe a marca célula a célula, antes das vizinhas existirem: só exige a célula vazia.</param>
        public bool SetGlowMushroomMarked(int x, int y, bool marked, bool skipPlacementCheck = false)
        {
            if (!InBounds(x, y))
                return false;
            int i = y * Width + x;
            if (!marked)
            {
                if (!_glowMushroomMarked[i])
                    return false;
                return SetBuildMarked(x, y, false);
            }
            if (_glowMushroomMarked[i] || _buildMarked[i] || !(skipPlacementCheck || CanPlaceGlowMushroom(x, y)))
                return false;
            _glowMushroomMarked[i] = true;
            return SetBuildMarked(x, y, true);
        }

        /// <summary>Célula pintada como sala da rainha (vale o lugar, não o material: pode estar pintada e ainda maciça).</summary>
        public bool IsQueenRoom(int x, int y) => InBounds(x, y) && _queenRoom[y * Width + x];

        /// <summary>A célula está pintada como qualquer sala (rainha, nutrientes, berçário, resíduos, orvalho, fazenda ou depósito).</summary>
        public bool IsAnyRoom(int x, int y)
        {
            if (!InBounds(x, y))
                return false;
            int i = y * Width + x;
            return _queenRoom[i] || _nutrientRoom[i] || _nurseryRoom[i] || _wasteRoom[i] || _dewRoom[i] || IsStorageAt(i) || _farmRoom[i] || _schoolRoom[i];
        }

        /// <summary>Célula pintada como sala de nutrientes (vale o lugar, não o material).</summary>
        public bool IsNutrientRoom(int x, int y) => InBounds(x, y) && _nutrientRoom[y * Width + x];

        /// <summary>Célula pintada como berçário (vale o lugar, não o material).</summary>
        public bool IsNurseryRoom(int x, int y) => InBounds(x, y) && _nurseryRoom[y * Width + x];

        /// <summary>A célula está pintada como área de resíduos.</summary>
        public bool IsWasteRoom(int x, int y) => InBounds(x, y) && _wasteRoom[y * Width + x];

        /// <summary>
        /// Modo de conversão da célula da área de resíduos (<c>Colony.WasteMode</c> como byte; 0 fora da área). Cada área tem o
        /// seu, posto pelo pincel (pedido do desenvolvedor em 2026-10-21: as áreas funcionam de forma independente).
        /// </summary>
        public byte GetWasteKind(int x, int y) => InBounds(x, y) ? _wasteKind[y * Width + x] : (byte)0;

        /// <summary>Muda quando uma célula da área de resíduos é pintada, apagada ou muda de modo.</summary>
        public int WasteKindVersion { get; private set; }

        /// <summary>A célula está pintada como sala Gotas de Orvalho.</summary>
        public bool IsDewRoom(int x, int y) => InBounds(x, y) && _dewRoom[y * Width + x];

        /// <summary>A célula está pintada como fazenda de pulgões.</summary>
        public bool IsFarmRoom(int x, int y) => InBounds(x, y) && _farmRoom[y * Width + x];

        /// <summary>A célula está pintada como Escola (REQ-112).</summary>
        public bool IsSchoolRoom(int x, int y) => InBounds(x, y) && _schoolRoom[y * Width + x];

        /// <summary>Posto de vigia pintado na célula (1 = soldado, 2 = cuspideira, 0 = nenhum).</summary>
        public byte GetGuardPost(int x, int y) => InBounds(x, y) ? _guardPost[y * Width + x] : (byte)0;

        /// <summary>Células pintadas como posto de vigia do tipo dado.</summary>
        public int GuardPostCount(byte kind) => kind > 0 && kind < GuardPostKinds ? _guardPostCount[kind] : 0;

        /// <summary>A célula guarda um nutriente (só células sem material guardam).</summary>
        public bool HasNutrient(int x, int y) => InBounds(x, y) && _nutrient[y * Width + x];

        /// <summary>
        /// O nutriente da célula é o melhor, feito na cozinha (REQ-117): vale <c>AntColony.RichNutrientValue</c> quando a rainha
        /// o come e não volta à cozinha. Sai junto com o nutriente (<see cref="SetNutrient"/> com false, material por cima).
        /// </summary>
        public bool IsRichNutrient(int x, int y) => InBounds(x, y) && _richNutrient[y * Width + x];

        /// <summary>Nutrientes melhores no chão (parte de <see cref="NutrientCount"/>).</summary>
        public int RichNutrientCount { get; private set; }

        /// <summary>Etapa do canteiro na célula (<see cref="BedStage.None"/> = não é canteiro).</summary>
        public BedStage GetBedStage(int x, int y) => InBounds(x, y) ? _bedStage[y * Width + x] : BedStage.None;

        internal bool IsBedAt(int index) => _bedStage[index] != BedStage.None;

        /// <summary>Segundos que faltam para o canteiro regado brotar (0 fora de <see cref="BedStage.Growing"/>).</summary>
        public float GetBedGrow(int x, int y) => InBounds(x, y) ? _bedGrow[y * Width + x] : 0f;

        /// <summary>
        /// Umidade acumulada pela chuva leve (0 = seca). Acompanha a célula quando ela cai e zera quando o material
        /// muda (<see cref="Set"/>). É só estado visual/de erosão: não toca blocos nem muda versões.
        /// </summary>
        public byte GetWetness(int x, int y) => InBounds(x, y) ? _wetness[y * Width + x] : (byte)0;

        public void SetWetness(int x, int y, byte wetness)
        {
            if (!InBounds(x, y))
                return;
            int i = y * Width + x;
            SetWetnessAt(i, wetness);
        }

        void SetWetnessAt(int index, byte wetness)
        {
            byte old = _wetness[index];
            if (old == wetness)
                return;
            if (old == 0) WetCount++;
            else if (wetness == 0) WetCount--;
            _wetness[index] = wetness;
            DirtyRender(index);
        }

        /// <summary>Tira 1 de umidade de toda célula molhada da área ativa (secagem).</summary>
        public void DryAll()
        {
            if (WetCount == 0)
                return;
            for (int y = _minY; y < _maxY; y++)
            {
                int row = y * Width;
                for (int i = row + _minX; i < row + _maxX; i++)
                {
                    if (_wetness[i] != 0)
                        SetWetnessAt(i, (byte)(_wetness[i] - 1));
                }
            }
        }

        internal CellMaterial GetAt(int index) => _cells[index];

        /// <summary>
        /// Planta guardada atrás do material da célula (<see cref="CellMaterial.Empty"/> = nenhuma). As plantas ficam numa
        /// profundidade atrás da terra: grão que cai numa célula de planta a cobre em vez de parar em cima, e a planta
        /// volta quando a célula esvazia (o grão segue caindo, a formiga cava). Não conta como material para nada.
        /// </summary>
        public CellMaterial GetBehind(int x, int y) => InBounds(x, y) ? _behind[y * Width + x] : CellMaterial.Empty;

        public byte GetBehindShade(int x, int y) => InBounds(x, y) ? _behindShades[y * Width + x] : (byte)0;

        /// <summary>
        /// Guarda (ou tira, com <see cref="CellMaterial.Empty"/>) uma planta atrás do material. Só planta e só em célula
        /// com material que não é planta (save, crescimento). Devolve false se não aceitou.
        /// </summary>
        public bool SetBehind(int x, int y, CellMaterial plant, byte shade = 128)
        {
            if (!InBounds(x, y))
                return false;
            int i = y * Width + x;
            if (plant != CellMaterial.Empty &&
                (!CellMaterials.IsPlant(plant) || _cells[i] == CellMaterial.Empty || CellMaterials.IsPlant(_cells[i])))
                return false;
            _behind[i] = plant;
            _behindShades[i] = plant == CellMaterial.Empty ? (byte)0 : shade;
            return true;
        }

        /// <summary>
        /// Célula coberta pela arte do cenário de perto (<see cref="SetBackdrop"/>). Não é material: a célula continua
        /// vazia para a física e a água; só a navegação a usa (a formiga anda sobre a arte, como no fundo do túnel).
        /// </summary>
        public bool IsBackdrop(int x, int y) => InBounds(x, y) && _backdrop[y * Width + x];

        /// <summary>
        /// Marca/desmarca a célula como coberta pela arte do cenário. Vale fora da área ativa também (o cenário é pintado
        /// para o mundo inteiro e a área cresce depois). Muda a navegação: toca o bloco e a <see cref="StructureVersion"/>.
        /// </summary>
        public void SetBackdrop(int x, int y, bool backdrop)
        {
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
                return;
            int i = y * Width + x;
            if (_backdrop[i] == backdrop)
                return;
            _backdrop[i] = backdrop;
            StructureVersion++;
            Touch(x, y);
        }

        /// <summary>Tira o fundo do cenário de todas as células (antes de pintar o cenário de um mapa novo).</summary>
        public void ClearBackdrop()
        {
            for (int i = 0; i < _backdrop.Length; i++)
            {
                if (_backdrop[i])
                    SetBackdrop(i % Width, i / Width, false);
            }
        }

        /// <summary>Sólido encaixado por uma formiga construindo (<see cref="SetBuilt"/>); deixa de ser quando o material muda.</summary>
        public bool IsBuilt(int x, int y) => InBounds(x, y) && _built[y * Width + x];

        /// <summary>
        /// Marca/desmarca a célula como obra. Só célula sólida aceita a marca; <see cref="Set"/> a apaga. Muda a navegação
        /// (fora do formigueiro a formiga anda por dentro da obra). Devolve false se não aceitou.
        /// </summary>
        public bool SetBuilt(int x, int y, bool built)
        {
            if (!InBounds(x, y))
                return false;
            int i = y * Width + x;
            if (built && _cells[i] == CellMaterial.Empty)
                return false;
            if (_built[i] == built)
                return true;
            _built[i] = built;
            StructureVersion++;
            Touch(x, y);
            return true;
        }

        /// <summary>
        /// Terra ou areia que veio de uma obra desfeita (pedido do desenvolvedor em 2026-12-09) ou resto que a formiga despejou
        /// fora do formigueiro (REQ-177, 2026-12-10): só ela entra na cadeia de desgaste da água (pedra solta → terra → areia →
        /// some, <see cref="RainSimulation.WornInto"/>). O terreno natural nunca tem a marca.
        /// </summary>
        public bool IsRuin(int x, int y) => InBounds(x, y) && _ruin[y * Width + x];

        /// <summary>Marca/desmarca a ruína. Só célula sólida aceita a marca; <see cref="Set"/> a apaga. Devolve false se não aceitou.</summary>
        public bool SetRuin(int x, int y, bool ruin)
        {
            if (!InBounds(x, y))
                return false;
            int i = y * Width + x;
            if (ruin && _cells[i] == CellMaterial.Empty)
                return false;
            _ruin[i] = ruin;
            return true;
        }

        /// <summary>Muda quando uma célula ganha ou perde reboco de sala construída.</summary>
        public int LiningVersion { get; private set; }

        /// <summary>Ambiente do reboco da célula (valor definido pela colônia; 0 = sem reboco).</summary>
        public byte GetLining(int x, int y) => InBounds(x, y) ? _lining[y * Width + x] : (byte)0;

        /// <summary>
        /// Põe (ou tira, com 0) o reboco de sala construída: só em célula sólida, que passa a desenhar o bloco do ambiente
        /// <paramref name="kind"/>. Não muda a forma nem a navegação; <see cref="Set"/> o apaga. Devolve false se não aceitou.
        /// </summary>
        public bool SetLining(int x, int y, byte kind)
        {
            if (!InBounds(x, y))
                return false;
            int i = y * Width + x;
            if (kind != 0 && _cells[i] == CellMaterial.Empty)
                return false;
            if (_lining[i] == kind)
                return true;
            _lining[i] = kind;
            LiningVersion++;
            TouchMarkLining(i);
            DirtyRender(i);
            return true;
        }

        /// <summary>Célula de sala cujo trecho conectado está pronto (reboco completo, entradas estreitas): o vão desenha o fundo do ambiente e a produção corre no ritmo normal (REQ-110).</summary>
        public bool IsRoomFinished(int x, int y) => InBounds(x, y) && _roomFinished[y * Width + x];

        /// <summary>Marca a célula como de sala pronta (estado derivado, mantido pela colônia): muda o desenho, o ritmo da produção e a capacidade do depósito.</summary>
        public void SetRoomFinished(int x, int y, bool finished)
        {
            if (!InBounds(x, y))
                return;
            int i = y * Width + x;
            if (_roomFinished[i] == finished)
                return;
            _roomFinished[i] = finished;
            TouchStoreChunk(ChunkOf(i));
            DirtyRender(i);
            // A capacidade da célula de depósito muda com a sala pronta (REQ-110): a colônia recalcula as vagas.
            if (_storageRoom[i] != 0)
                StoreVersion++;
        }

        /// <summary>Grão pode cair na célula: vazia ou planta (que fica atrás dele).</summary>
        internal bool CanFallIntoAt(int index)
        {
            CellMaterial m = _cells[index];
            return m == CellMaterial.Empty || CellMaterials.IsPlant(m);
        }

        /// <summary>Guarda a planta da célula atrás do material que vai entrar (sem marca de colheita).</summary>
        void PushBehindAt(int index)
        {
            _behind[index] = _cells[index];
            _behindShades[index] = _shades[index];
            if (_marked[index])
                ClearMarkAt(index);
        }

        internal bool IsMarkedAt(int index) => _marked[index];

        /// <summary>Marcas cruas (índice = y * Width + x), só leitura, para as buscas em largura da colônia filtrarem vizinhos sem chamada.</summary>
        internal bool[] MarkedRaw => _marked;

        // Arrays crus para o laço quente do cache de caminhabilidade (Colony/WalkabilityMap), só leitura: índice = y * Width + x.
        internal CellMaterial[] CellsRaw => _cells;
        internal bool[] BuiltRaw => _built;
        internal bool[] BackdropRaw => _backdrop;
        internal int[] SurfaceYRaw => _surfaceY;

        /// <summary>
        /// Troca o material da célula. Material sólido sobre água a expulsa para a célula de cima, se ela estiver livre
        /// (vazia e sem água); senão a água some.
        /// </summary>
        public void Set(int x, int y, CellMaterial material, byte shade = 128)
        {
            if (!InBounds(x, y))
                return;

            int i = y * Width + x;
            bool wasSolid = _cells[i] != CellMaterial.Empty;
            bool wasPlant = CellMaterials.IsPlant(_cells[i]);
            bool wasGlow = _cells[i] == CellMaterial.GlowMushroom;
            // Cavado, trocado ou substituído, o cogumelo deixa de ser passageiro; quem encaixa um de terra marca de novo.
            if (wasGlow && _fleetingGlow.Count > 0)
                _fleetingGlow.Remove(i);
            if (material != CellMaterial.Empty && !CellMaterials.IsPlant(material) && CellMaterials.IsPlant(_cells[i]))
                PushBehindAt(i);
            else if (CellMaterials.IsPlant(material))
                _behind[i] = CellMaterial.Empty;
            if (material == CellMaterial.Empty && _behind[i] != CellMaterial.Empty)
            {
                // A planta que estava atrás volta (a terra que a cobria saiu).
                material = _behind[i];
                shade = _behindShades[i];
                _behind[i] = CellMaterial.Empty;
            }
            if (_cells[i] == CellMaterial.Grass && material != CellMaterial.Grass)
                ClearTurfCollectAt(i);
            int debrisDelta = (CellMaterials.IsPlantDebris(material) ? 1 : 0) - (CellMaterials.IsPlantDebris(_cells[i]) ? 1 : 0);
            PlantDebrisCount += debrisDelta;
            _chunkDebris[ChunkOf(i)] += debrisDelta;
            _cells[i] = material;
            _shades[i] = shade;
            SetWetnessAt(i, 0);
            // Material trocado: a rachadura dos golpes some com o bloco que ela rachava.
            ClearDamageAt(i);
            // A obra é a peça encaixada: trocar o material (cavar, virar lama) desfaz a marca. Quem constrói marca de novo.
            bool wasBuilt = _built[i];
            _built[i] = false;
            _ruin[i] = false;
            // O reboco é a terra posta pela formiga: cavada ou trocada (virar lama), a célula volta a ser slot.
            if (_lining[i] != 0)
            {
                _lining[i] = 0;
                LiningVersion++;
            }
            // A fortificação (REQ-104) é da parede: some com o material. Cavada (vira vazio), o que estava encaixado volta abaixo.
            byte fortify = ClearFortifyAt(i);
            // Material sólido por cima de um nutriente o destrói (terra caindo, obra).
            if (_nutrient[i] && material != CellMaterial.Empty)
                SetNutrientAt(i, false);
            if (material != CellMaterial.Empty)
                LoseStoredAt(i);
            // O canteiro é a terra fofa: cavada ou trocada por outro material, ele se desfaz (planta e água junto).
            if (_bedStage[i] != BedStage.None && material != CellMaterial.Spoil)
                RemoveBedAt(i);
            if (_water[i] && material != CellMaterial.Empty)
            {
                SetWaterAt(i, false);
                if (IsOpen(x, y + 1))
                    SetWaterAt(i + Width, true);
            }

            if (_marked[i] && !CellMaterials.IsMarkable(material))
                ClearMarkAt(i);
            if (_buildMarked[i] && material != CellMaterial.Empty)
                ClearBuildMarkAt(i);
            if (wasSolid != (material != CellMaterial.Empty) || wasBuilt)
                StructureVersion++;
            Touch(x, y);
            // Abrir ou fechar a célula muda a luz e a borda dos blocos em volta; a planta também, porque o render pode
            // desenhá-la à parte e tratá-la como vazio. O cogumelo luminoso entrando ou saindo muda a luz em volta. Trocar
            // sólido por sólido, fora isso, só muda a cor dela.
            if (wasSolid != (material != CellMaterial.Empty) || wasPlant != CellMaterials.IsPlant(material) ||
                wasGlow != (material == CellMaterial.GlowMushroom))
                DirtyShape(i);
            else
                NoteRender(i);
            // Parede fortificada cavada (decisão do desenvolvedor em 2026-12-03): o material encaixado fica como item solto.
            if (fortify != 0 && material == CellMaterial.Empty && _cells[i] == CellMaterial.Empty)
                SetStored(x, y, StoredItems.Of(Fortification.ItemOf(fortify)));
        }

        /// <summary>
        /// Marca/desmarca uma célula para escavação (ou colheita, se for planta). Só células escaváveis ou plantas
        /// aceitam marca.
        /// </summary>
        public bool SetMarked(int x, int y, bool marked)
        {
            if (!InBounds(x, y))
                return false;

            int i = y * Width + x;
            if (_marked[i] == marked)
                return false;
            if (marked && !CellMaterials.IsMarkable(_cells[i]))
                return false;

            _marked[i] = marked;
            DirtyRender(i);
            TouchMarkLining(i);
            MarkedCount += marked ? 1 : -1;
            _chunkMarked[ChunkOf(i)] += marked ? 1 : -1;
            MarkVersion++;
            if (marked)
            {
                NoteMarkAdded(i);
                NoteWorkMark(i);
            }
            if (CellMaterials.IsPlant(_cells[i]))
                Touch(x, y);
            return true;
        }

        /// <summary>
        /// Marca/desmarca uma célula para construção. Só células vazias aceitam marca, dentro do formigueiro ou no
        /// céu acima do solo original (construção do lado de fora); a marca some quando a célula vira sólida.
        /// </summary>
        public bool SetBuildMarked(int x, int y, bool marked)
        {
            if (!InBounds(x, y))
                return false;

            int i = y * Width + x;
            if (_buildMarked[i] == marked)
                return false;
            if (marked && _cells[i] != CellMaterial.Empty)
                return false;

            _buildMarked[i] = marked;
            if (!marked)
                _glowMushroomMarked[i] = false;
            DirtyRender(i);
            BuildMarkedCount += marked ? 1 : -1;
            _chunkBuildMarked[ChunkOf(i)] += marked ? 1 : -1;
            MarkVersion++;
            if (marked)
                NoteWorkMark(i);
            return true;
        }

        /// <summary>
        /// Pinta/apaga a sala da rainha. Só células do formigueiro (no solo original ou abaixo dele) aceitam, sólidas ou
        /// não: dá para pintar antes de cavar. Só as vazias contam como área da rainha.
        /// </summary>
        public bool SetQueenRoom(int x, int y, bool room)
        {
            if (!InBounds(x, y))
                return false;

            int i = y * Width + x;
            if (_queenRoom[i] == room)
                return false;
            if (room && (y > GetSurfaceY(x) || _nutrientRoom[i] || _nurseryRoom[i] || _wasteRoom[i] || _dewRoom[i] || IsStorageAt(i) || _farmRoom[i] || _schoolRoom[i]))
                return false;

            _queenRoom[i] = room;
            RoomPaintVersion++;
            DirtyRender(i);
            QueenRoomCount += room ? 1 : -1;
            _chunkQueenRoom[ChunkOf(i)] += room ? 1 : -1;
            MarkVersion++;
            return true;
        }

        /// <summary>
        /// Pinta/apaga o berçário. Como a sala da rainha: só células do formigueiro (no solo original ou abaixo), sólidas ou
        /// não, e nunca por cima de outra sala.
        /// </summary>
        public bool SetNurseryRoom(int x, int y, bool room)
        {
            if (!InBounds(x, y))
                return false;

            int i = y * Width + x;
            if (_nurseryRoom[i] == room)
                return false;
            if (room && (y > GetSurfaceY(x) || _queenRoom[i] || _nutrientRoom[i] || _wasteRoom[i] || _dewRoom[i] || IsStorageAt(i) || _farmRoom[i] || _schoolRoom[i]))
                return false;

            _nurseryRoom[i] = room;
            RoomPaintVersion++;
            DirtyRender(i);
            NurseryRoomCount += room ? 1 : -1;
            _chunkNurseryRoom[ChunkOf(i)] += room ? 1 : -1;
            MarkVersion++;
            return true;
        }

        /// <summary>
        /// Pinta/apaga a área de resíduos com o modo <paramref name="kind"/>. Como o berçário: só células do formigueiro (no
        /// solo original ou abaixo), sólidas ou não, e nunca por cima de outra sala. Pintar por cima da área com outro modo
        /// troca o modo da célula. Apagar não tira o resíduo já depositado (ele termina de se decompor).
        /// </summary>
        public bool SetWasteRoom(int x, int y, bool room, byte kind = 0)
        {
            if (!InBounds(x, y))
                return false;

            int i = y * Width + x;
            if (_wasteRoom[i] == room)
            {
                if (!room || _wasteKind[i] == kind)
                    return false;
                CountWasteKind(_wasteKind[i], -1);
                _wasteKind[i] = kind;
                CountWasteKind(kind, 1);
                RoomPaintVersion++;
                DirtyRender(i);
                WasteKindVersion++;
                MarkVersion++;
                return true;
            }
            if (room && (y > GetSurfaceY(x) || _queenRoom[i] || _nutrientRoom[i] || _nurseryRoom[i] || _dewRoom[i] || IsStorageAt(i) || _farmRoom[i] || _schoolRoom[i]))
                return false;

            CountWasteKind(_wasteKind[i], room ? 0 : -1);
            _wasteRoom[i] = room;
            RoomPaintVersion++;
            _wasteKind[i] = room ? kind : (byte)0;
            CountWasteKind(_wasteKind[i], room ? 1 : 0);
            WasteKindVersion++;
            DirtyRender(i);
            WasteRoomCount += room ? 1 : -1;
            _chunkWasteRoom[ChunkOf(i)] += room ? 1 : -1;
            MarkVersion++;
            return true;
        }

        /// <summary>
        /// Pinta/apaga a sala Gotas de Orvalho. Como o berçário: só células do formigueiro (no solo original ou abaixo), sólidas
        /// ou não, e nunca por cima de outra sala. A terra fofa (<see cref="CellMaterial.Spoil"/>) dentro dela fica presa onde a
        /// formiga a pôs (<see cref="GranularSimulation"/>) e a água dela não é absorvida (<see cref="WaterSimulation"/>).
        /// </summary>
        public bool SetDewRoom(int x, int y, bool room)
        {
            if (!InBounds(x, y))
                return false;

            int i = y * Width + x;
            if (_dewRoom[i] == room)
                return false;
            if (room && (y > GetSurfaceY(x) || _queenRoom[i] || _nutrientRoom[i] || _nurseryRoom[i] || _wasteRoom[i] || IsStorageAt(i) || _farmRoom[i] || _schoolRoom[i]))
                return false;

            _dewRoom[i] = room;
            RoomPaintVersion++;
            DirtyRender(i);
            DewRoomCount += room ? 1 : -1;
            _chunkDewRoom[ChunkOf(i)] += room ? 1 : -1;
            MarkVersion++;
            if (!room)
                ReleaseDewLeaf(x, y);
            // A terra da célula passa a ter (ou deixa de ter) a física presa: acorda o bloco para a granular rever.
            Touch(x, y);
            return true;
        }

        /// <summary>
        /// Solta as folhas da sala Gotas de Orvalho que ficaram fora dela em saves antigos (a sala encolheu antes de
        /// <see cref="SetDewRoom"/> soltar a folha da célula apagada). Folha em pé no formigueiro só vem da sala.
        /// </summary>
        public int ReleaseStrayDewLeaves()
        {
            int released = 0;
            RectInt area = Active;
            for (int y = area.yMin; y < area.yMax; y++)
            for (int x = area.xMin; x < area.xMax; x++)
            {
                if (!_dewRoom[y * Width + x] && ReleaseDewLeaf(x, y))
                    released++;
            }
            return released;
        }

        /// <summary>
        /// Folha em pé (<see cref="CellMaterial.PlantLeaf"/>) no formigueiro, fora da sala de orvalho: vira pixel solto marcado
        /// (<see cref="CellMaterial.FallenLeaf"/>), que cai e as formigas guardam. Sem isso ela ficava presa para sempre: a
        /// colheita só corta as plantas da vegetação, que nascem acima do solo original.
        /// </summary>
        public bool ReleaseDewLeaf(int x, int y)
        {
            if (y > GetSurfaceY(x) || Get(x, y) != CellMaterial.PlantLeaf)
                return false;
            byte shade = GetShade(x, y);
            // Passa por Empty: trocar planta por material não-planta guardaria a planta atrás da célula (PushBehindAt).
            Set(x, y, CellMaterial.Empty, 0);
            Set(x, y, CellMaterial.FallenLeaf, shade);
            SetMarked(x, y, true);
            return true;
        }

        /// <summary>
        /// Pinta/apaga a fazenda de pulgões. Como o berçário: só células do formigueiro (no solo original ou abaixo), sólidas
        /// ou não, e nunca por cima de outra sala ou depósito. Apagar não tira o que está guardado nos cochos: os itens ficam
        /// soltos e as formigas os levam.
        /// </summary>
        public bool SetFarmRoom(int x, int y, bool room)
        {
            if (!InBounds(x, y))
                return false;

            int i = y * Width + x;
            if (_farmRoom[i] == room)
                return false;
            if (room && (y > GetSurfaceY(x) || _queenRoom[i] || _nutrientRoom[i] || _nurseryRoom[i] || _wasteRoom[i] || _dewRoom[i] ||
                         IsStorageAt(i) || _schoolRoom[i]))
                return false;

            _farmRoom[i] = room;
            RoomPaintVersion++;
            DirtyRender(i);
            FarmRoomCount += room ? 1 : -1;
            _chunkFarmRoom[ChunkOf(i)] += room ? 1 : -1;
            MarkVersion++;
            return true;
        }

        /// <summary>
        /// Pinta/apaga a Escola (REQ-112). Como o berçário: só células do formigueiro (no solo original ou abaixo), sólidas ou
        /// não, e nunca por cima de outra sala.
        /// </summary>
        public bool SetSchoolRoom(int x, int y, bool room)
        {
            if (!InBounds(x, y))
                return false;

            int i = y * Width + x;
            if (_schoolRoom[i] == room)
                return false;
            if (room && (y > GetSurfaceY(x) || _queenRoom[i] || _nutrientRoom[i] || _nurseryRoom[i] || _wasteRoom[i] || _dewRoom[i] ||
                         IsStorageAt(i) || _farmRoom[i]))
                return false;

            _schoolRoom[i] = room;
            RoomPaintVersion++;
            DirtyRender(i);
            SchoolRoomCount += room ? 1 : -1;
            _chunkSchoolRoom[ChunkOf(i)] += room ? 1 : -1;
            MarkVersion++;
            return true;
        }

        /// <summary>
        /// Pinta/apaga um posto de vigia (<paramref name="kind"/> 1 = soldado, 2 = cuspideira). Ao contrário das salas, só na
        /// superfície: acima do solo original da coluna, sólida ou não (as salas ficam abaixo dela, então nunca se sobrepõem).
        /// Pintar com o outro tipo troca o da célula; apagar só tira o posto do mesmo tipo.
        /// </summary>
        public bool SetGuardPost(int x, int y, byte kind, bool post)
        {
            if (!InBounds(x, y) || kind == 0 || kind >= GuardPostKinds)
                return false;
            int i = y * Width + x;
            byte current = _guardPost[i];
            if (post ? current == kind || y <= GetSurfaceY(x) : current != kind)
                return false;
            if (current != 0)
            {
                _guardPostCount[current]--;
                _chunkGuardPost[ChunkOf(i)]--;
            }
            byte next = post ? kind : (byte)0;
            _guardPost[i] = next;
            if (next != 0)
            {
                _guardPostCount[next]++;
                _chunkGuardPost[ChunkOf(i)]++;
            }
            DirtyRender(i);
            MarkVersion++;
            return true;
        }

        /// <summary>
        /// Pinta/apaga a sala de nutrientes. Como a sala da rainha: só células do formigueiro (no solo original ou abaixo),
        /// sólidas ou não, e nunca por cima da sala da rainha. Apagar não destrói o nutriente guardado ali (ele ainda pode
        /// ser levado à rainha), só tira o slot.
        /// </summary>
        public bool SetNutrientRoom(int x, int y, bool room)
        {
            if (!InBounds(x, y))
                return false;

            int i = y * Width + x;
            if (_nutrientRoom[i] == room)
                return false;
            if (room && (y > GetSurfaceY(x) || _queenRoom[i] || _nurseryRoom[i] || _wasteRoom[i] || _dewRoom[i] || IsStorageAt(i) || _farmRoom[i] || _schoolRoom[i]))
                return false;

            _nutrientRoom[i] = room;
            RoomPaintVersion++;
            DirtyRender(i);
            NutrientRoomCount += room ? 1 : -1;
            _chunkNutrientRoom[ChunkOf(i)] += room ? 1 : -1;
            NutrientVersion++;
            // Canteiro fora da sala não produz: perde a planta e a água e fica só a terra (a colônia a recolhe e reaproveita).
            if (!room && _bedStage[i] != BedStage.None)
            {
                if (_bedStage[i] == BedStage.Growing)
                    GrowingBedCount--;
                _bedStage[i] = BedStage.Soil;
                _bedGrow[i] = 0f;
            }
            return true;
        }

        /// <summary>
        /// Põe ou retira um nutriente pronto. Só célula sem material aceita (a sala não exige: o nutriente continua lá se a
        /// pintura for apagada). Devolve false se nada mudou.
        /// </summary>
        public bool SetNutrient(int x, int y, bool nutrient)
        {
            if (!InBounds(x, y))
                return false;
            int i = y * Width + x;
            if (_nutrient[i] == nutrient || (nutrient && (_cells[i] != CellMaterial.Empty || _stored[i] != StoredItems.None)))
                return false;
            SetNutrientAt(i, nutrient);
            return true;
        }

        /// <summary>
        /// Põe um nutriente, comum ou melhor (<paramref name="rich"/>, REQ-117), na célula sem material, item nem nutriente.
        /// Devolve false se não coube.
        /// </summary>
        public bool PutNutrient(int x, int y, bool rich)
        {
            if (!SetNutrient(x, y, true))
                return false;
            if (rich)
            {
                _richNutrient[y * Width + x] = true;
                RichNutrientCount++;
            }
            return true;
        }

        void SetNutrientAt(int index, bool nutrient)
        {
            DirtyRender(index);
            if (!nutrient && _richNutrient[index])
            {
                _richNutrient[index] = false;
                RichNutrientCount--;
            }
            _nutrient[index] = nutrient;
            TouchStoreChunk(ChunkOf(index));
            NutrientCount += nutrient ? 1 : -1;
            _chunkNutrient[ChunkOf(index)] += nutrient ? 1 : -1;
            NutrientVersion++;
        }

        // ---------------------------------------------------------------- canteiros

        /// <summary>
        /// Muda a etapa do canteiro da célula. Só terra fofa (<see cref="CellMaterial.Spoil"/>) vira canteiro;
        /// <see cref="BedStage.None"/> o desfaz. Em <see cref="BedStage.Growing"/>, brota depois de
        /// <paramref name="growSeconds"/> (<see cref="AdvanceBedGrowth"/>). Devolve false se nada mudou.
        /// </summary>
        public bool SetBed(int x, int y, BedStage stage, float growSeconds = 0f)
        {
            if (!InBounds(x, y))
                return false;
            int i = y * Width + x;
            if (stage == BedStage.None)
            {
                if (_bedStage[i] == BedStage.None)
                    return false;
                RemoveBedAt(i);
                return true;
            }
            if (_cells[i] != CellMaterial.Spoil)
                return false;
            if (_bedStage[i] == BedStage.None)
                _beds.Add(i);
            else if (_bedStage[i] == BedStage.Growing)
                GrowingBedCount--;
            _bedStage[i] = stage;
            _bedGrow[i] = stage == BedStage.Growing ? Mathf.Max(0f, growSeconds) : 0f;
            if (stage == BedStage.Growing)
                GrowingBedCount++;
            NutrientVersion++;
            return true;
        }

        /// <summary>O canteiro de índice <paramref name="k"/> (0 a <see cref="BedCount"/>-1) e sua célula.</summary>
        public bool TryGetBed(int k, out int x, out int y)
        {
            if (k < 0 || k >= _beds.Count)
            {
                x = y = 0;
                return false;
            }
            int i = _beds[k];
            x = i % Width;
            y = i / Width;
            return true;
        }

        /// <summary>
        /// Avança os canteiros regados. O que termina de brotar põe um nutriente pronto em cada lado livre, até
        /// <see cref="BedYield"/> (célula sem material e sem nutriente; lado bloqueado não gera) e volta a
        /// <see cref="BedStage.Soil"/>: a terra fica, a planta e a água se gastam (com <see cref="BedKeepPlantChance"/>, a
        /// planta pode ficar e ele volta a <see cref="BedStage.Planted"/>). Devolve quantos nutrientes nasceram.
        /// </summary>
        public int AdvanceBedGrowth(float deltaTime, float rate = 1f, float unfinishedRate = 1f)
        {
            if (GrowingBedCount == 0 || deltaTime * rate <= 0f)
                return 0;
            deltaTime *= rate;
            int born = 0;
            for (int k = 0; k < _beds.Count; k++)
            {
                int i = _beds[k];
                if (_bedStage[i] != BedStage.Growing)
                    continue;
                // Canteiro de sala incompleta cresce no corte (REQ-110).
                _bedGrow[i] -= _roomFinished[i] ? deltaTime : deltaTime * unfinishedRate;
                if (_bedGrow[i] <= 0f)
                    born += FinishBed(i);
            }
            return born;
        }

        /// <summary>Adianta o canteiro (o bônus de quem cuida dele); se terminar, brota na hora. Devolve os nutrientes que nasceram.</summary>
        public int ShaveBedGrowth(int x, int y, float seconds)
        {
            if (!InBounds(x, y) || seconds <= 0f)
                return 0;
            int i = y * Width + x;
            if (_bedStage[i] != BedStage.Growing)
                return 0;
            _bedGrow[i] -= seconds;
            return _bedGrow[i] <= 0f ? FinishBed(i) : 0;
        }

        /// <summary>Lados do canteiro onde um nutriente pode nascer (célula da área ativa, sem material e sem nutriente).</summary>
        public int FreeBedSides(int x, int y)
        {
            int free = 0;
            for (int k = 0; k < 4; k++)
            {
                int nx = x + SideDx[k], ny = y + SideDy[k];
                if (InBounds(nx, ny) && _cells[ny * Width + nx] == CellMaterial.Empty && !_nutrient[ny * Width + nx] &&
                    _stored[ny * Width + nx] == StoredItems.None)
                    free++;
            }
            return free;
        }

        /// <summary>Os 4 lados do canteiro, na ordem esquerda, direita, cima, baixo.</summary>
        public static readonly int[] SideDx = { -1, 1, 0, 0 };
        public static readonly int[] SideDy = { 0, 0, 1, -1 };

        /// <summary>
        /// Nutrientes que um canteiro põe ao brotar, um por lado livre, até 4 (a colônia ajusta: 2 no começo, mais com a
        /// galeria da jardineira; pedido do desenvolvedor em 2026-10-26).
        /// </summary>
        public int BedYield { get; set; } = 4;

        /// <summary>Chance (0 a 1) de a planta ficar no canteiro depois de brotar: ele volta a esperar só a água.</summary>
        public float BedKeepPlantChance { get; set; }

        /// <summary>Sorteio de <see cref="BedKeepPlantChance"/>; sem ele, a planta nunca fica.</summary>
        public System.Random BedRandom { get; set; }

        int FinishBed(int index)
        {
            int x = index % Width, y = index / Width;
            int born = 0;
            for (int k = 0; k < 4 && born < BedYield; k++)
            {
                int nx = x + SideDx[k], ny = y + SideDy[k];
                if (!InBounds(nx, ny))
                    continue;
                int n = ny * Width + nx;
                if (_cells[n] != CellMaterial.Empty || _nutrient[n] || _stored[n] != StoredItems.None)
                    continue;
                SetNutrientAt(n, true);
                born++;
            }
            bool keepPlant = BedKeepPlantChance > 0f && BedRandom != null && BedRandom.NextDouble() < BedKeepPlantChance;
            _bedStage[index] = keepPlant ? BedStage.Planted : BedStage.Soil;
            _bedGrow[index] = 0f;
            GrowingBedCount--;
            NutrientVersion++;
            return born;
        }

        void RemoveBedAt(int index)
        {
            if (_bedStage[index] == BedStage.Growing)
                GrowingBedCount--;
            _bedStage[index] = BedStage.None;
            _bedGrow[index] = 0f;
            _beds.Remove(index);
            NutrientVersion++;
        }

        /// <summary>
        /// Move material, tom e marca de uma célula para outra vazia ou com planta (usado pela simulação granular). Se o
        /// destino tinha água, ela troca de lugar com o grão (o grão afunda); se tinha planta, ela fica atrás do grão
        /// (<see cref="GetBehind"/>). A planta que estava atrás da origem volta para ela.
        /// </summary>
        internal void MoveCell(int from, int to)
        {
            if (CellMaterials.IsPlant(_cells[to]))
                PushBehindAt(to);
            if (_water[to])
            {
                SetWaterAt(to, false);
                // A origem só fica livre para a água se não houver planta atrás do grão para voltar a ela.
                if (_behind[from] == CellMaterial.Empty)
                    SetWaterAt(from, true);
            }
            if (CellMaterials.IsPlantDebris(_cells[from]))
            {
                _chunkDebris[ChunkOf(from)]--;
                _chunkDebris[ChunkOf(to)]++;
            }
            // O grão que cai não leva a rachadura (o golpe era no lugar dele); a de quem estava no destino também some.
            ClearDamageAt(from);
            ClearDamageAt(to);
            _cells[to] = _cells[from];
            _shades[to] = _shades[from];
            if (_marked[from])
            {
                _chunkMarked[ChunkOf(from)]--;
                _chunkMarked[ChunkOf(to)]++;
            }
            _marked[to] = _marked[from];
            if (_marked[to])
                NoteWorkMark(to);
            _built[to] = _built[from];
            _built[from] = false;
            _ruin[to] = _ruin[from];
            _ruin[from] = false;
            if (_buildMarked[to])
                ClearBuildMarkAt(to);
            if (_nutrient[to])
                SetNutrientAt(to, false);
            LoseStoredAt(to);
            // A física não move canteiro (GranularSimulation); se algo mover a terra, o canteiro não vai junto.
            if (_bedStage[from] != BedStage.None)
                RemoveBedAt(from);
            SetWetnessAt(to, _wetness[from]);
            SetWetnessAt(from, 0);
            _cells[from] = _behind[from];
            _shades[from] = _behindShades[from];
            _behind[from] = CellMaterial.Empty;
            _behindShades[from] = 0;
            _marked[from] = false;
            StructureVersion++;
            Touch(from % Width, from / Width);
            Touch(to % Width, to / Width);
            DirtyShape(from);
            DirtyShape(to);
        }

        // ---------------------------------------------------------------- água

        /// <summary>A célula tem água (só células sem material têm).</summary>
        public bool HasWater(int x, int y) => InBounds(x, y) && _water[y * Width + x];

        internal bool HasWaterAt(int index) => _water[index];

        /// <summary>Dentro da área ativa, sem material e sem água: a água (ou uma gota) pode entrar.</summary>
        public bool IsOpen(int x, int y)
        {
            if (!InBounds(x, y))
                return false;
            int i = y * Width + x;
            return _cells[i] == CellMaterial.Empty && !_water[i];
        }

        /// <summary>Põe ou tira água. Só célula sem material aceita água. Devolve false se nada mudou.</summary>
        public bool SetWater(int x, int y, bool water)
        {
            if (!InBounds(x, y))
                return false;
            int i = y * Width + x;
            if (_water[i] == water || (water && _cells[i] != CellMaterial.Empty))
                return false;
            SetWaterAt(i, water);
            return true;
        }

        /// <summary>Move a água de uma célula para outra livre (usado pela simulação da água).</summary>
        internal void MoveWater(int from, int to)
        {
            SetWaterAt(from, false);
            SetWaterAt(to, true);
        }

        void SetWaterAt(int index, bool water)
        {
            if (_water[index] == water)
                return;
            _water[index] = water;
            DirtyRender(index);
            WaterVersion++;
            int delta = water ? 1 : -1;
            WaterCount += delta;
            int y = index / Width;
            int chunk = (y >> ChunkShift) * ChunkColumns + ((index % Width) >> ChunkShift);
            _chunkWater[chunk] += delta;
            TouchStoreChunk(chunk);
            _rowWater[y >> ChunkShift] += delta;
            TouchWater(index % Width, y);
        }

        /// <summary>
        /// Acorda só a água dos blocos em volta (1 célula de folga), sem acordar a física granular nem mudar a versão do
        /// bloco: o grão cai em célula com ou sem água igual (<see cref="CanFallIntoAt"/>) e a caminhabilidade não olha a
        /// água, então água que escorre não dá trabalho a mais nenhum dos dois. Na chuva forte isso mantinha acordados
        /// todos os blocos com poça, e a varredura granular custava tanto quanto a da água.
        /// </summary>
        void TouchWater(int x, int y)
        {
            int cx0 = Math.Max(0, (x - 1) >> ChunkShift);
            int cy0 = Math.Max(0, (y - 1) >> ChunkShift);
            int cx1 = Math.Min(ChunkColumns - 1, (x + 1) >> ChunkShift);
            int cy1 = Math.Min(ChunkRows - 1, (y + 1) >> ChunkShift);
            for (int cy = cy0; cy <= cy1; cy++)
            for (int cx = cx0; cx <= cx1; cx++)
            {
                int c = cy * ChunkColumns + cx;
                _waterAwake[c] = true;
                _waterAwakeNext[c] = true;
            }
        }

        /// <summary>Quantas células com água há no bloco.</summary>
        public int GetChunkWaterCount(int cx, int cy) => _chunkWater[cy * ChunkColumns + cx];

        /// <summary>Quantas células com água há na faixa de blocos <paramref name="cy"/>.</summary>
        internal int GetChunkRowWaterCount(int cy) => _rowWater[cy];

        /// <summary>Bloco tocado desde o começo do passo da água anterior (a água nele pode se mexer).</summary>
        internal bool IsWaterChunkAwake(int cx, int cy) => _waterAwake[cy * ChunkColumns + cx];

        /// <summary>Fim de um passo da água: só continua acordado o que foi tocado durante ele.</summary>
        internal void AdvanceWaterWake()
        {
            Array.Copy(_waterAwakeNext, _waterAwake, _waterAwake.Length);
            Array.Clear(_waterAwakeNext, 0, _waterAwakeNext.Length);
        }

        // ---------------------------------------------------------------- blocos

        /// <summary>
        /// Bloco com alguma mudança desde o começo do passo granular anterior. Bloco dormindo só tem grãos parados,
        /// então a simulação pode pulá-lo sem mudar o resultado.
        /// </summary>
        public bool IsChunkAwake(int cx, int cy) => _chunkAwake[cy * ChunkColumns + cx];

        /// <summary>Fim de um passo granular: só continua acordado o que foi tocado durante ele (ou depois dele).</summary>
        internal void AdvanceChunkWake()
        {
            Array.Copy(_chunkAwakeNext, _chunkAwake, _chunkAwake.Length);
            Array.Clear(_chunkAwakeNext, 0, _chunkAwakeNext.Length);
            Array.Copy(_rowAwakeNext, _rowAwake, _rowAwake.Length);
            Array.Clear(_rowAwakeNext, 0, _rowAwakeNext.Length);
        }

        /// <summary>Alguma faixa de blocos da linha <paramref name="cy"/> está acordada.</summary>
        internal bool IsChunkRowAwake(int cy) => _rowAwake[cy];

        /// <summary>Muda sempre que alguma célula do bloco (ou encostada nele) muda. Para caches por bloco.</summary>
        public int GetChunkVersion(int cx, int cy) => _chunkVersion[cy * ChunkColumns + cx];

        /// <summary>
        /// Muda quando a marca de escavação ou o reboco de uma célula do bloco (ou encostada nele) muda. Com
        /// <see cref="GetChunkVersion"/> e <see cref="RoomPaintVersion"/>, cobre tudo o que a varredura do reboco lê.
        /// </summary>
        public int GetChunkMarkLiningVersion(int cx, int cy) => _chunkMarkLining[cy * ChunkColumns + cx];

        /// <summary>Muda quando a pintura de qualquer sala ou depósito (ou o modo da área de resíduos) muda.</summary>
        public int RoomPaintVersion { get; private set; }

        /// <summary>Toca a versão de marca e reboco dos blocos da célula, com 1 célula de folga (como <see cref="TouchRect"/>).</summary>
        void TouchMarkLining(int index)
        {
            int x = index % Width, y = index / Width;
            int cx0 = Math.Max(0, (x - 1) >> ChunkShift), cx1 = Math.Min(ChunkColumns - 1, (x + 1) >> ChunkShift);
            int cy0 = Math.Max(0, (y - 1) >> ChunkShift), cy1 = Math.Min(ChunkRows - 1, (y + 1) >> ChunkShift);
            int version = ++_markLiningCounter;
            for (int cy = cy0; cy <= cy1; cy++)
            for (int cx = cx0; cx <= cx1; cx++)
                _chunkMarkLining[cy * ChunkColumns + cx] = version;
        }

        /// <summary>
        /// Versão visual do bloco (só cresce): muda quando o material, o tom, a umidade, as marcas, as salas, os depósitos,
        /// o nutriente ou a água de uma célula dele mudam. O render do terreno redesenha só os blocos que mudaram.
        /// </summary>
        public int GetChunkRenderVersion(int cx, int cy) => _chunkRender[cy * ChunkColumns + cx];

        /// <summary>Marca o bloco da célula como mudado para o render, sem acordar a simulação (para o que só se desenha).</summary>
        public void DirtyRender(int x, int y)
        {
            if ((uint)x < (uint)Width && (uint)y < (uint)Height)
                NoteRender(y * Width + x);
        }

        /// <summary>Quantas mudanças de aparência de uma célula já foram registradas (só cresce).</summary>
        public long RenderLogCount => _renderLogCount;

        /// <summary>Índice da célula da mudança de número <paramref name="sequence"/>; só vale se menos de <see cref="RenderLogCapacity"/> mudanças vieram depois dela.</summary>
        public int GetRenderLogCell(long sequence) => _renderLog[(int)(sequence & (RenderLogCapacity - 1))];

        void DirtyRender(int index) => NoteRender(index);

        void NoteRender(int index)
        {
            _renderLog[(int)(_renderLogCount & (RenderLogCapacity - 1))] = index;
            _renderLogCount++;
        }

        /// <summary>A forma do terreno mudou na célula: o render refaz o bloco e os vizinhos (luz e borda dependem deles).</summary>
        void DirtyShape(int index) => _chunkRender[ChunkOf(index)] = ++_renderCounter;

        /// <summary>Quantos pixels de planta soltos (<see cref="CellMaterials.IsPlantDebris"/>) há no bloco.</summary>
        public int GetChunkPlantDebrisCount(int cx, int cy) => _chunkDebris[cy * ChunkColumns + cx];

        /// <summary>Quantas células marcadas há no bloco.</summary>
        public int GetChunkMarkedCount(int cx, int cy) => _chunkMarked[cy * ChunkColumns + cx];

        /// <summary>Quantas células com marca de construção há no bloco.</summary>
        public int GetChunkBuildMarkedCount(int cx, int cy) => _chunkBuildMarked[cy * ChunkColumns + cx];

        /// <summary>Quantas células pintadas como sala da rainha há no bloco.</summary>
        public int GetChunkQueenRoomCount(int cx, int cy) => _chunkQueenRoom[cy * ChunkColumns + cx];

        /// <summary>Quantas células pintadas como sala de nutrientes há no bloco.</summary>
        public int GetChunkNutrientRoomCount(int cx, int cy) => _chunkNutrientRoom[cy * ChunkColumns + cx];

        /// <summary>Quantas células pintadas como berçário há no bloco.</summary>
        public int GetChunkNurseryRoomCount(int cx, int cy) => _chunkNurseryRoom[cy * ChunkColumns + cx];

        public int GetChunkWasteRoomCount(int cx, int cy) => _chunkWasteRoom[cy * ChunkColumns + cx];

        public int GetChunkDewRoomCount(int cx, int cy) => _chunkDewRoom[cy * ChunkColumns + cx];

        public int GetChunkFarmRoomCount(int cx, int cy) => _chunkFarmRoom[cy * ChunkColumns + cx];

        public int GetChunkSchoolRoomCount(int cx, int cy) => _chunkSchoolRoom[cy * ChunkColumns + cx];

        /// <summary>Células de posto de vigia (os dois tipos juntos) no bloco.</summary>
        public int GetChunkGuardPostCount(int cx, int cy) => _chunkGuardPost[cy * ChunkColumns + cx];

        /// <summary>Células pintadas como qualquer sala ou depósito no bloco.</summary>
        public int GetChunkAnyRoomCount(int cx, int cy)
        {
            int c = cy * ChunkColumns + cx;
            return _chunkQueenRoom[c] + _chunkNutrientRoom[c] + _chunkNurseryRoom[c] + _chunkWasteRoom[c] + _chunkDewRoom[c] +
                   _chunkFarmRoom[c] + _chunkStorageRoom[c] + _chunkSchoolRoom[c];
        }

        /// <summary>Quantos nutrientes guardados há no bloco.</summary>
        public int GetChunkNutrientCount(int cx, int cy) => _chunkNutrient[cy * ChunkColumns + cx];

        int ChunkOf(int index) => ((index / Width) >> ChunkShift) * ChunkColumns + ((index % Width) >> ChunkShift);

        /// <summary>Toca os blocos da célula e dos 8 vizinhos dela (o que depende dela: queda dos grãos e caminhabilidade).</summary>
        void Touch(int x, int y) => TouchRect(x, y, x + 1, y + 1);

        /// <summary>Toca os blocos de [xMin, xMax) x [yMin, yMax), com 1 célula de folga em volta.</summary>
        void TouchRect(int xMin, int yMin, int xMax, int yMax, bool shape = false)
        {
            if (xMax <= xMin || yMax <= yMin)
                return;
            int cx0 = Math.Max(0, (xMin - 1) >> ChunkShift);
            int cy0 = Math.Max(0, (yMin - 1) >> ChunkShift);
            int cx1 = Math.Min(ChunkColumns - 1, xMax >> ChunkShift);
            int cy1 = Math.Min(ChunkRows - 1, yMax >> ChunkShift);
            int version = ++_touchCounter;
            int render = shape ? ++_renderCounter : 0;
            for (int cy = cy0; cy <= cy1; cy++)
            {
                _rowAwake[cy] = true;
                _rowAwakeNext[cy] = true;
            }
            for (int cy = cy0; cy <= cy1; cy++)
            for (int cx = cx0; cx <= cx1; cx++)
            {
                int c = cy * ChunkColumns + cx;
                _chunkAwake[c] = true;
                _chunkAwakeNext[c] = true;
                _waterAwake[c] = true;
                _waterAwakeNext[c] = true;
                _chunkVersion[c] = version;
                if (shape)
                    _chunkRender[c] = render;
            }
        }

        void TouchAll() => TouchRect(0, 0, Width, Height, true);

        /// <summary>
        /// Altura do solo original na coluna; acima dela o vazio é céu, abaixo é túnel.
        /// Vale para todas as colunas da grade, mesmo fora da área ativa (o gerador calcula o relevo inteiro de início).
        /// </summary>
        SurfaceBiomes _biomes;

        /// <summary>Bioma da superfície por coluna (documento 44). O gerador o define; sem gerador, tudo é gramado. Não vai para o save.</summary>
        public SurfaceBiomes Biomes
        {
            get => _biomes ??= SurfaceBiomes.Uniform(Width);
            set => _biomes = value;
        }

        public int GetSurfaceY(int x) => (uint)x < (uint)Width ? _surfaceY[x] : -1;

        public void SetSurfaceY(int x, int y)
        {
            if ((uint)x < (uint)Width && _surfaceY[x] != y)
            {
                _surfaceY[x] = y;
                TouchRect(x, 0, x + 1, Height, true);
            }
        }

        /// <summary>Nível da água do laguinho original na coluna (-1 = sem laguinho): a água até ele não evapora.</summary>
        public int GetLakeLevelY(int x) => (uint)x < (uint)Width ? _lakeLevelY[x] : -1;

        public void SetLakeLevelY(int x, int y)
        {
            if ((uint)x < (uint)Width)
                _lakeLevelY[x] = y;
        }

        /// <summary>
        /// A colônia (formiga, Dedo, sala pronta), o ataque ao formigueiro ou o poço do gerador acabou de abrir a célula
        /// (<paramref name="x"/>, <paramref name="y"/>): se ela é a do solo original, a coluna vira boca do formigueiro.
        /// </summary>
        public void NoteDug(int x, int y)
        {
            if ((uint)x < (uint)Width && y == _surfaceY[x])
                _colonyOpening[x] = true;
        }

        /// <summary>Boca do formigueiro: a célula do solo original da coluna está vazia e foi aberta por <see cref="NoteDug"/>.</summary>
        public bool IsColonyOpening(int x)
        {
            if ((uint)x >= (uint)Width || !_colonyOpening[x])
                return false;
            int y = _surfaceY[x];
            return y >= 0 && y < Height && _cells[y * Width + x] == CellMaterial.Empty;
        }

        /// <summary>A coluna foi aberta pela colônia alguma vez (para o save), esteja a célula vazia agora ou não.</summary>
        public bool WasOpenedByColony(int x) => (uint)x < (uint)Width && _colonyOpening[x];

        public void SetOpenedByColony(int x, bool opened)
        {
            if ((uint)x < (uint)Width)
                _colonyOpening[x] = opened;
        }

        /// <summary>Marca como boca toda coluna de <paramref name="area"/> com a célula do solo original vazia (poço gerado, mapa por imagem).</summary>
        public void NoteOpenSurfaces(RectInt area)
        {
            for (int x = Mathf.Max(0, area.xMin); x < Mathf.Min(Width, area.xMax); x++)
            {
                int y = _surfaceY[x];
                if (y >= area.yMin && y < area.yMax && y < Height && _cells[y * Width + x] == CellMaterial.Empty)
                    _colonyOpening[x] = true;
            }
        }

        void ClearMarkAt(int index)
        {
            _marked[index] = false;
            DirtyRender(index);
            TouchMarkLining(index);
            MarkedCount--;
            _chunkMarked[ChunkOf(index)]--;
            MarkVersion++;
            // Marca de planta muda onde dá para pisar (AntNavigation.TouchesSolid).
            if (CellMaterials.IsPlant(_cells[index]))
                Touch(index % Width, index / Width);
        }

        void ClearBuildMarkAt(int index)
        {
            _buildMarked[index] = false;
            _glowMushroomMarked[index] = false;
            DirtyRender(index);
            BuildMarkedCount--;
            _chunkBuildMarked[ChunkOf(index)]--;
            MarkVersion++;
        }
    }
}
