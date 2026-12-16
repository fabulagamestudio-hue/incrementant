using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Desenha as formigas como sprites próprios, em resolução maior que a do terreno.
    /// Só visual: interpola a posição entre células, mantém as patas voltadas para a superfície em que ela está
    /// (piso, parede, teto ou quina), anima as patas pela distância andada e mostra o pixel carregado na mandíbula.
    /// Os sprites têm o pivô na altura das patas, a meia célula do centro, para pisarem na borda da célula sólida.
    /// </summary>
    public sealed class AntSwarmView : MonoBehaviour
    {
        [Tooltip("Quadros da caminhada de lado (piso, parede, teto), virados para a direita, patas para baixo.")]
        [SerializeField] Sprite[] _walkFrames;
        [Tooltip("Quadros da caminhada vista de cima, virados para a direita, usados no fundo do formigueiro. Vazio = usa os de lado.")]
        [SerializeField] Sprite[] _topFrames;
        [Tooltip("Arte própria de cada papel (pastas Art/Ants/<Papel>). Papel sem entrada usa os quadros acima; a rainha usa os dela, abaixo.")]
        [SerializeField] RoleArt[] _roleArt;
        [Tooltip("Quadros de lado da rainha (Art/Ants/Rainha, 64x32 a 16 px por unidade com Queen Scale 2 = pixel do tamanho do texel do terreno, experimento 8x8). Vazio = os quadros de cima, ampliados.")]
        [SerializeField] Sprite[] _queenWalkFrames;
        [Tooltip("Quadros vista de cima da rainha. Vazio = os de cima, ampliados.")]
        [SerializeField] Sprite[] _queenTopFrames;
        [Tooltip("Quadros de lado da rainha já desenhados a 45° (Rainha/Ant_Walk_Diag_*, 64x64, pivô no centro). Com estes e os de cima, ela pega quinas e rampas na diagonal; vazio = só degraus de 90°.")]
        [SerializeField] Sprite[] _queenWalkDiagFrames;
        [Tooltip("Quadros vista de cima da rainha a 45° (Rainha/Ant_Top_Diag_*).")]
        [SerializeField] Sprite[] _queenTopDiagFrames;
        [Header("Cupins (Art/Ants/InimigaAlada)")]
        [Tooltip("Chegada em voo (4 quadros).")]
        [SerializeField] Sprite[] _termiteFly;
        [Tooltip("Pouso, as asas caem (4 quadros, tocados uma vez).")]
        [SerializeField] Sprite[] _termiteLand;
        [SerializeField] Sprite[] _termiteWalk;
        [SerializeField] Sprite[] _termiteTop;
        [Tooltip("Quadros por segundo do bater de asas.")]
        [SerializeField, Min(1f)] float _termiteFlyFps = 14f;
        [Tooltip("Cor do cupim que acabou de levar uma mordida (pisca por um instante).")]
        [SerializeField] Color _termiteHitColor = new Color(1f, 0.45f, 0.4f, 1f);
        [Tooltip("Cor do corpo do cupim morto, à espera de ser desmembrado.")]
        [SerializeField] Color _termiteCorpseColor = new Color(0.55f, 0.5f, 0.5f, 1f);
        [Tooltip("Peças do bicho-pau (Art/Ants/BichoPau, REQ-131), montadas em esqueleto. Incompletas = o retângulo provisório abaixo.")]
        [SerializeField] StickInsectArt _stickInsectArt = new StickInsectArt();
        [Tooltip("Cor do retângulo provisório do bicho-pau (REQ-128), usado só sem as peças acima.")]
        [SerializeField] Color _stickInsectPlaceholderColor = new Color(0.45f, 0.55f, 0.3f, 0.85f);
        [Tooltip("Cor do retângulo provisório que marca a área da estocada enquanto a garra está erguida (REQ-130), só sem as peças: com o esqueleto, a garra erguida já mostra o alvo.")]
        [SerializeField] Color _stickInsectClawColor = new Color(1f, 0.25f, 0.2f, 0.45f);
        [Tooltip("Formiga em cima do bicho-pau (REQ-132): quanto o centro dela fica acima da linha da peça, em células.")]
        [SerializeField, Min(0f)] float _riderLift = 0.6f;
        [Tooltip("Peças da lagarta (Art/Ants/Lagarta, REQ-234): viva, morta e o pedaço na boca. Incompletas = quadrados provisórios.")]
        [SerializeField] CaterpillarArt _caterpillarArt = new CaterpillarArt();
        [SerializeField] EarthwormArt _earthwormArt = new EarthwormArt();
        [Tooltip("Pulgões da fazenda: caminhada de lado e vista de cima (Art/Aphids), virados para a direita. Sem eles, os pulgões existem mas não aparecem.")]
        [SerializeField] Sprite[] _aphidWalk;
        [SerializeField] Sprite[] _aphidTop;
        [Tooltip("Tinta do pulgão preto (mordido por um cupim, do lado deles).")]
        [SerializeField] Color _blackAphidColor = new Color(0.16f, 0.14f, 0.18f, 1f);
        [Header("Cuspe da cuspideira")]
        [SerializeField] Color _spitColor = new Color(0.72f, 0.86f, 0.25f, 1f);
        [Tooltip("Lado do cuspe, em células.")]
        [SerializeField, Range(0.1f, 1f)] float _spitSize = 0.45f;
        [Tooltip("Altura máxima do arco do cuspe, em células por célula de distância.")]
        [SerializeField, Range(0f, 0.5f)] float _spitArc = 0.15f;
        [Tooltip("Papel sem arte própria (pasta em Art/Ants) usa os quadros da operária tingidos com a cor do papel nesta força.")]
        [SerializeField, Range(0f, 1f)] float _placeholderTint = 0.6f;
        [Tooltip("Quadros de animação trocados por célula andada.")]
        [SerializeField, Min(0.1f)] float _framesPerCell = 1.5f;
        [Tooltip("Quadros por segundo enquanto cava.")]
        [SerializeField, Min(0f)] float _digFramesPerSecond = 10f;
        [Tooltip("Velocidade de giro (graus por segundo).")]
        [SerializeField, Min(1f)] float _turnSpeed = 900f;
        [SerializeField] int _sortingOrder = 10;
        [Header("Animação com os blocos (só visual)")]
        [Tooltip("Duração de um golpe (recua, bate, volta; sem girar o sprite: girar pixel art em ângulo qualquer quebra as patas de 1 pixel) em segundos de jogo, enquanto cava, pega, encaixa ou morde.")]
        [SerializeField, Min(0.1f)] float _strikeSeconds = 0.45f;
        [Tooltip("Quanto o corpo avança para o bloco no golpe, em células.")]
        [SerializeField, Range(0f, 0.6f)] float _strikeLunge = 0.3f;
        [Tooltip("Tempo do bloco voando do terreno até a boca ao ser pego, em segundos de jogo.")]
        [SerializeField, Min(0.01f)] float _pickSeconds = 0.2f;
        [Tooltip("Altura do arco do bloco ao ser pego, em células.")]
        [SerializeField, Min(0f)] float _pickArc = 0.8f;
        [Tooltip("Tempo do avanço ao soltar a carga, em segundos de jogo.")]
        [SerializeField, Min(0.01f)] float _releaseSeconds = 0.25f;
        [Tooltip("Duração de cada cabeceio de quem cuida de uma cria, canteiro, gota ou pulgão (parada ao lado dele), em segundos de jogo.")]
        [SerializeField, Min(0.1f)] float _careNodSeconds = 0.7f;
        [Tooltip("Posição do pixel carregado em relação ao pivô (unidades = células), formiga virada para a direita.")]
        [SerializeField] Vector2 _carriedOffset = new Vector2(1.2f, 0.5f);
        [Tooltip("Posição do pixel carregado na vista de cima (pivô no centro do sprite).")]
        [SerializeField] Vector2 _carriedOffsetTop = new Vector2(1.35f, 0f);
        [Tooltip("Tamanho do pixel carregado, em células (1 = o mesmo bloco que estava no terreno).")]
        [SerializeField, Range(0.2f, 1.5f)] float _carriedSize = 1f;
        [Tooltip("Desenha a terra/planta carregada como o bloco 16x16 da célula de onde saiu (textura do material, CellTileArt). Desligado: um quadrado da cor do pixel.")]
        [SerializeField] bool _carriedAsBlock = true;
        [Tooltip("Posição do corpo inteiro de cupim na boca (o sprite do corpo, de barriga para cima), formiga de lado virada para a direita.")]
        [SerializeField] Vector2 _carriedCorpseOffset = new Vector2(0.9f, 1.3f);
        [Tooltip("Posição do corpo inteiro de cupim na boca, vista de cima. O corpo tem 3 células: mais perto que isso ele cobre a cabeça da formiga.")]
        [SerializeField] Vector2 _carriedCorpseOffsetTop = new Vector2(2.7f, 0f);
        [Tooltip("Posição da cria carregada (arte do BroodView, 3x2 células) em relação ao pivô, formiga virada para a direita.")]
        [SerializeField] Vector2 _carriedBroodOffset = new Vector2(2.4f, 0.5f);
        [Tooltip("Cor do nutriente que a formiga leva à rainha (a mesma do nutriente guardado no AntFarmView).")]
        [SerializeField] Color32 _nutrientColor = new Color32(232, 214, 92, 255);
        [Tooltip("Cor do bloco de água que a formiga leva para regar um canteiro.")]
        [SerializeField] Color32 _waterColor = new Color32(84, 150, 220, 235);
        [Tooltip("Cor do ovo que a formiga leva ao berçário (a do ovo desenhado no BroodView).")]
        [SerializeField] Color32 _eggColor = new Color32(240, 222, 190, 255);
        [Tooltip("Nutriente na boca da formiga (Art/Ants/Item_Nutrient, 1 célula, na paleta). Vazio = quadrado na cor acima.")]
        [SerializeField] Sprite _nutrientSprite;
        [Tooltip("Nutriente melhor da cozinha na boca (Art/Ants/Item_RichNutrient, REQ-118). Vazio = o nutriente comum.")]
        [SerializeField] Sprite _richNutrientSprite;
        [Tooltip("Tom mais apagado do pulso do nutriente melhor na boca: a cor vai dele ao branco e volta, no ritmo abaixo.")]
        [SerializeField] Color _richNutrientDim = new Color(0.72f, 0.62f, 0.5f, 1f);
        [Tooltip("Pulsos por segundo do nutriente melhor na boca (o mesmo Rich Nutrient Pulse Rate do AntFarmView, para casar com o do chão).")]
        [SerializeField, Range(0.1f, 4f)] float _richNutrientPulseRate = 0.8f;
        [Tooltip("Gota de água na boca da formiga (Art/Ants/Item_Water). Vazio = quadrado na cor acima.")]
        [SerializeField] Sprite _waterSprite;
        [Tooltip("Minério na boca da formiga: cobre, ferro e ouro, nesta ordem (Art/Ants/Item_*Ore, o mesmo sprite do minério solto no AntFarmView). Vazio = o bloco do material.")]
        [SerializeField] Sprite[] _oreSprites = new Sprite[0];
        [Tooltip("Ferramenta, arma e armadura na boca da formiga a caminho do armazém (Art/Ants/Item_<Metal><Tipo>): ferramenta, arma, armadura, cada uma em cobre, ferro e ouro (9). Vazio = o bloco do material.")]
        [SerializeField] Sprite[] _equipItemSprites = new Sprite[0];
        [Tooltip("Camadas do equipamento vestido, desenhadas sobre a formiga (Art/Ants/Equipamento), de lado. Ordem: ferramenta, arma, armadura, cada uma em cobre, ferro e ouro (9). Vazio = não mostra.")]
        [SerializeField] Sprite[] _equipWalk = new Sprite[0];
        [Tooltip("As mesmas 9 camadas, vista de cima.")]
        [SerializeField] Sprite[] _equipTop = new Sprite[0];
        [Tooltip("Camadas próprias de um papel, no lugar das gerais quando o papel tem corpo diferente (ex.: o capacete do soldado, de cabeção). Posição vazia = usa a geral.")]
        [SerializeField] RoleEquip[] _roleEquip = new RoleEquip[0];
        [Tooltip("Tamanho da rainha em relação às formigas (mesmos quadros, escalados). 1,6 (pedido de 2026-12-05) = corpo de ~5 x 2,9 células; com 2, o pixel dela batia com o do terreno (AntSpriteImporter.QueenPixelsPerUnit).")]
        [SerializeField, Min(1f)] float _queenScale = 1.6f;

        [Header("Depuração da rainha")]
        [Tooltip("Desenha em volta da rainha o espaço que a simulação exige livre (vermelho, ColonySettings.QueenClearance, no sentido do último passo) e o corpo de referência (amarelo), na célula dela. Só para conferir o tamanho; desligue para jogar.")]
        [SerializeField] bool _showQueenBox = true;
        [SerializeField] Color _queenClearanceColor = new Color(1f, 0.2f, 0.2f, 0.9f);
        [SerializeField] Color _queenBodyColor = new Color(1f, 0.9f, 0.2f, 0.9f);
        [Tooltip("Corpo visível da rainha em células (comprimento x largura), a base da folga.")]
        [SerializeField] Vector2 _queenBodyCells = new Vector2(5f, 2.9f);

        [Header("Barra do próximo ovo")]
        [Tooltip("Altura da barra sobre o centro da rainha (células).")]
        [SerializeField, Min(0f)] float _layBarHeight = 3f;
        [SerializeField, Min(1f)] float _layBarWidth = 8f;
        [SerializeField, Min(0f)] float _layBarBorder = 0.25f;
        [SerializeField] Color _layBarBackColor = new Color(0.1f, 0.07f, 0.05f, 0.85f);
        [SerializeField] Color _layBarFillColor = new Color(0.94f, 0.87f, 0.75f, 1f);
        [Tooltip("Cor do preenchimento quando a rainha não pode pôr (sem recursos, vaga ou pausada).")]
        [SerializeField] Color _layBarBlockedColor = new Color(0.55f, 0.52f, 0.5f, 1f);

        [Header("Barra de vida (formigas, rainha e cupins feridos)")]
        [Tooltip("Altura da barra sobre o centro do corpo, em células (na rainha, acima da barra do próximo ovo).")]
        [SerializeField, Min(0f)] float _healthBarHeight = 1.6f;
        [SerializeField, Min(0.5f)] float _healthBarWidth = 3f;
        [SerializeField, Min(0.1f)] float _healthBarThickness = 0.5f;
        [SerializeField, Min(0f)] float _healthBarBorder = 0.15f;
        [SerializeField] Color _healthBackColor = new Color(0.1f, 0.07f, 0.05f, 0.85f);
        [Tooltip("Vida acima da metade.")]
        [SerializeField] Color _healthHighColor = new Color32(155, 214, 107, 255);
        [Tooltip("Vida entre um quarto e a metade.")]
        [SerializeField] Color _healthMidColor = new Color32(232, 214, 92, 255);
        [Tooltip("Vida abaixo de um quarto.")]
        [SerializeField] Color _healthLowColor = new Color32(200, 72, 60, 255);
        [Tooltip("Pedaço que acabou de ser perdido: fica claro por um instante e esvazia até a vida atual.")]
        [SerializeField] Color _healthLagColor = new Color32(255, 243, 214, 255);
        [Tooltip("Segundos (reais) que o pedaço perdido espera antes de esvaziar.")]
        [SerializeField, Min(0f)] float _healthLagDelay = 0.25f;
        [Tooltip("Quanto do pedaço perdido esvazia por segundo (fração da barra).")]
        [SerializeField, Min(0.1f)] float _healthLagSpeed = 1.2f;

        /// <summary>Quadros de um papel: caminhada de lado e vista de cima, virados para a direita.</summary>
        [System.Serializable]
        public sealed class RoleArt
        {
            public AntRole Role;
            public Sprite[] Walk;
            public Sprite[] Top;
            /// <summary>Texels que o corpo sobe em cada quadro de <see cref="Walk"/> (balanço da marcha); vazio = nenhum. Medido pelo setup.</summary>
            public int[] WalkLift;
        }

        /// <summary>Camadas de equipamento de um papel: as mesmas 9 posições de <c>_equipWalk</c> e <c>_equipTop</c>, com null onde vale a geral.</summary>
        [System.Serializable]
        public sealed class RoleEquip
        {
            public AntRole Role;
            public Sprite[] Walk;
            public Sprite[] Top;
        }

        sealed class AntVisual
        {
            public GameObject GameObject;
            public Transform Transform;
            public SpriteRenderer Body;
            public SpriteRenderer Carried;
            /// <summary>Camadas do equipamento (ferramenta, arma, armadura), criadas na primeira vez que a formiga veste algo.</summary>
            public SpriteRenderer[] Equip;
            public float Angle;
            public bool FlipX;
            public float Walked;
            public Vector2 LastPosition;
            public bool Initialized;
            /// <summary>Escala do sprite (rainha &gt; 1); a base é levantada para as patas continuarem na superfície.</summary>
            public float Scale = 1f;
            /// <summary>A rainha tem arte própria e não segue o papel da simulação.</summary>
            public bool IsQueen;
            /// <summary>Defasagem do golpe (0 a 1), para as formigas não baterem todas juntas.</summary>
            public float Phase;
            /// <summary>Carga no quadro anterior; só vale com <see cref="LoadKnown"/> (o primeiro quadro não anima).</summary>
            public int PrevLoad;
            public bool LoadKnown;
            public float PickTime = float.NegativeInfinity;
            public Vector2 PickFrom;
            public float ReleaseTime = float.NegativeInfinity;
            /// <summary>Barra de vida, criada na primeira vez que o dono aparece ferido.</summary>
            public HealthBar Health;
            /// <summary>Em cima do bicho-pau no quadro anterior, e onde (para os passos andarem com a distância).</summary>
            public bool Riding;
            public Vector3 RiderPosition;
        }

        /// <summary>
        /// Barra de vida sobre a cabeça (pedido do desenvolvedor em 2026-10-26): só com a vida abaixo da cheia. Nivelada (não gira
        /// com o corpo). O golpe pisca o preenchimento e deixa o pedaço perdido claro, esvaziando logo depois.
        /// </summary>
        sealed class HealthBar
        {
            public GameObject Root;
            public SpriteRenderer Back, Lag, Fill;
            public float Fraction = 1f;
            public float Shown = 1f;
            public float LagHoldUntil;
            public float FlashUntil;
        }

        readonly List<AntVisual> _visuals = new List<AntVisual>();
        readonly List<AntVisual> _termiteVisuals = new List<AntVisual>();
        readonly List<AntVisual> _antCorpseVisuals = new List<AntVisual>();
        AntVisual _stickInsectVisual;
        StickInsectRig _stickInsectRig;
        StickInsect _shownStickInsect; // o que o esqueleto desenha (fica depois da morte, para a queda)
        SpriteRenderer _stickInsectClaw;
        readonly List<AntVisual> _aphidVisuals = new List<AntVisual>();
        readonly List<SpriteRenderer> _spitRenderers = new List<SpriteRenderer>();
        const float HitFlashSeconds = 0.15f;
        // Pisca branco do preenchimento ao levar o golpe (segundos reais).
        const float HealthFlashSeconds = 0.08f;
        AntVisual _queenVisual;
        SpriteRenderer _layBarBack;
        SpriteRenderer _layBarFill;
        WorldProgressBar _layBarArt;
        readonly BarFx _layBarFx = new BarFx(BarFx.Shape.Bar); // animações da barra de postura (REQ-203)

        /// <summary>Arte das barras (REQ-201), passada pelo <see cref="AntFarmGame"/>; com ela a barra de postura usa o trilho de madeira.</summary>
        public ProgressBarArt ProgressArt { get; set; }
        Texture2D _pixelTexture;
        Sprite _pixelSprite;
        // Blocos carregados já montados: material, tom (16 faixas) e posição da célula no ciclo de 8x8 do atlas.
        readonly Dictionary<int, Sprite> _blockSprites = new Dictionary<int, Sprite>();
        // Fatias do sprite do corpo de cupim (pedaço na boca e o corpo que sobra): sprite, primeira fatia, quantas, total, centrada.
        readonly Dictionary<(int, int, int, int, bool), Sprite> _corpseSlices = new Dictionary<(int, int, int, int, bool), Sprite>();
        TerrainTileAtlas _tileAtlas;
        float _tileToneStrength = 1f;

        BroodCycle _brood;
        BroodView _broodView;

        /// <summary>
        /// Atlas do terreno (<see cref="AntFarmView.TileAtlas"/>) e força do tom: o bloco carregado mostra a mesma arte do
        /// terreno. Null: bloco liso na cor do material.
        /// </summary>
        public void SetTileAtlas(TerrainTileAtlas atlas, float toneStrength)
        {
            if (atlas == _tileAtlas && Mathf.Approximately(toneStrength, _tileToneStrength))
                return;
            _tileAtlas = atlas;
            _tileToneStrength = toneStrength;
            ClearBlockSprites();
        }

        /// <summary>Liga o ciclo de criação e a arte das crias: a formiga que carrega uma cria a mostra na boca com essa arte.</summary>
        public void SetBrood(BroodCycle brood, BroodView broodView)
        {
            _brood = brood;
            _broodView = broodView;
        }

        public bool HasFrames => _walkFrames != null && _walkFrames.Length > 0 && _walkFrames[0] != null;

        static bool HasAll(Sprite[] frames) => frames != null && frames.Length > 0 && frames[0] != null;

        /// <summary>
        /// Cupins: descendo do céu com os quadros de voo, perdendo as asas no pouso, andando (como as formigas, com os quadros
        /// sem asas) e, mortos, de barriga para cima e apagados. Sem os quadros na cena, não desenha nada.
        /// </summary>
        public void RenderTermites(PixelGrid grid, IReadOnlyList<Termite> termites, Vector3 origin, float simulationTime, float deltaTime)
        {
            bool art = HasAll(_termiteWalk) && HasAll(_termiteFly) && HasAll(_termiteLand);
            int count = art ? termites.Count : 0;
            while (_termiteVisuals.Count < count)
                _termiteVisuals.Add(CreateVisual($"Termite_{_termiteVisuals.Count:000}", 1f, _sortingOrder + 2));
            for (int i = 0; i < count; i++)
            {
                Termite termite = termites[i];
                UpdateTermiteVisual(_termiteVisuals[i], termite, grid, origin, simulationTime, deltaTime);
                // Vivo no chão (pousando, atacando ou indo embora); no voo e morto, sem barra.
                bool shown = termite.Alive && termite.Phase != TermitePhase.Flying && termite.MaxHealth > 0f;
                UpdateHealthBar(_termiteVisuals[i], shown ? termite.Health / termite.MaxHealth : 1f, _healthBarHeight);
            }
            for (int i = count; i < _termiteVisuals.Count; i++)
            {
                if (_termiteVisuals[i].GameObject.activeSelf)
                    _termiteVisuals[i].GameObject.SetActive(false);
                _termiteVisuals[i].Initialized = false;
                HideHealthBar(_termiteVisuals[i]);
            }
        }

        /// <summary>
        /// Corpos de formiga (REQ-141): a arte do papel, de barriga para cima e apagada (<c>_termiteCorpseColor</c>), no chão ou
        /// junto da rainha. O que está na boca de uma formiga é desenhado por ela (<see cref="Render"/>).
        /// </summary>
        public void RenderAntCorpses(PixelGrid grid, IReadOnlyList<AntCorpse> corpses, Vector3 origin, float simulationTime)
        {
            int shown = 0;
            if (HasFrames)
            {
                foreach (AntCorpse corpse in corpses)
                {
                    if (corpse.Carrier != null)
                        continue;
                    if (_antCorpseVisuals.Count <= shown)
                        _antCorpseVisuals.Add(CreateVisual($"AntCorpse_{_antCorpseVisuals.Count:000}", 1f, _sortingOrder - 1));
                    AntVisual visual = _antCorpseVisuals[shown++];
                    UpdateVisual(visual, corpse.Body, grid, origin, simulationTime, 0f);
                    visual.Carried.gameObject.SetActive(false);
                    visual.Transform.rotation = Quaternion.Euler(0f, 0f, visual.Angle + 180f);
                    visual.Body.color = AntCorpseColor(corpse.Role);
                }
            }
            for (int i = shown; i < _antCorpseVisuals.Count; i++)
            {
                if (_antCorpseVisuals[i].GameObject.activeSelf)
                    _antCorpseVisuals[i].GameObject.SetActive(false);
                _antCorpseVisuals[i].Initialized = false;
            }
        }

        const float PreySegmentSize = 0.9f, PreyPieceSize = 0.6f;
        readonly List<SpriteRenderer> _preyRenderers = new List<SpriteRenderer>();

        /// <summary>Cor provisória de cada presa (REQ-233), até a arte do concept (REQ-232).</summary>
        static Color PreyColor(PreyKind kind)
        {
            switch (kind)
            {
                case PreyKind.Earthworm: return new Color32(0xc4, 0x6e, 0x6a, 0xff);
                default: return new Color32(0x7e, 0xa8, 0x3c, 0xff);
            }
        }

        bool CaterpillarArtReady => _caterpillarArt != null && _caterpillarArt.Complete;
        bool EarthwormArtReady => _earthwormArt != null && _earthwormArt.Complete;

        /// <summary>A criatura tem as peças ligadas (as outras, até a arte delas, em quadrados).</summary>
        bool PreyArtReady(PreyKind kind) =>
            kind == PreyKind.Caterpillar ? CaterpillarArtReady
            : kind == PreyKind.Earthworm && EarthwormArtReady;

        /// <summary>Peça morta do segmento <paramref name="index"/> da criatura (o último segmento repete além do fim).</summary>
        Sprite DeadPreySegment(PreyKind kind, int index) =>
            kind == PreyKind.Earthworm
                ? _earthwormArt.Segment(Mathf.Min(index, Earthworm.Segments - 1), Earthworm.Segments, true)
                : _caterpillarArt.Segment(Mathf.Min(index, Caterpillar.Segments - 1), Caterpillar.Segments, true);

        int PreySegmentCount(PreyKind kind) =>
            kind == PreyKind.Earthworm ? Earthworm.Segments
            : Caterpillar.Segments;

        Sprite PreyChunk(PreyKind kind) =>
            kind == PreyKind.Earthworm ? (EarthwormArtReady ? _earthwormArt.Chunk : null)
            : kind == PreyKind.Caterpillar && CaterpillarArtReady ? _caterpillarArt.Chunk : null;

        /// <summary>
        /// Corpos de presa (REQ-233): a lagarta morta recortada em blocos de uma célula (REQ-234), cada bloco que resta no seu
        /// lugar, e os pedaços no chão ou junto da rainha com o desenho do bloco que eram. As outras criaturas, até a arte
        /// delas, num quadrado por bloco na cor da criatura. O pedaço na boca é desenhado com a formiga (<see cref="Render"/>).
        /// </summary>
        public void RenderPrey(IReadOnlyList<PreyCorpse> corpses, IReadOnlyList<PreyPiece> pieces, Vector3 origin)
        {
            int shown = 0;
            _preyPosesInUse.Clear();
            foreach (PreyCorpse corpse in corpses)
            {
                PreyPoseArt art = PoseArt(corpse.Kind, corpse.Pose);
                Color color = PreyColor(corpse.Kind) * new Color(0.8f, 0.8f, 0.8f, 1f); // morto: um pouco apagado
                foreach (Vector2Int cell in corpse.Blocks)
                {
                    Vector3 center = origin + new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f);
                    if (art != null)
                    {
                        PlacePreyRenderer(shown++, center, art.Block(cell), Vector3.one, Color.white, 0);
                        continue;
                    }
                    EnsurePixelSprite();
                    PlacePreyRenderer(shown++, center, _pixelSprite, new Vector3(PreySegmentSize, PreySegmentSize, 1f), color, 0);
                }
            }
            foreach (PreyPiece piece in pieces)
            {
                Sprite block = PreyPieceSprite(piece);
                if (piece.Carrier != null)
                    continue;
                if (block != null)
                {
                    PlacePreyRenderer(shown++, origin + new Vector3(piece.X + 0.5f, piece.Y + 0.5f, 0f), block, Vector3.one,
                                      Color.white, 6);
                    continue;
                }
                EnsurePixelSprite();
                PlacePreyRenderer(shown++, origin + new Vector3(piece.X + 0.5f, piece.Y + PreyPieceSize * 0.5f, 0f), _pixelSprite,
                                  new Vector3(PreyPieceSize, PreyPieceSize, 1f), PreyColor(piece.Kind), 6);
            }
            for (int i = shown; i < _preyRenderers.Count; i++)
            {
                if (_preyRenderers[i].gameObject.activeSelf)
                    _preyRenderers[i].gameObject.SetActive(false);
            }
            ReleaseUnusedPoseArt();
        }

        /// <summary>
        /// Desenho de uma pose de corpo morto: as peças mortas postas como na colônia (<see cref="PreyShape.Texel"/>), da cauda
        /// para a cabeça (a da frente cobre a de trás), numa textura alinhada às células, e um sprite de 8x8 texels por bloco.
        /// </summary>
        sealed class PreyPoseArt
        {
            public Texture2D Texture;
            public int OriginX, OriginY;
            public readonly Dictionary<Vector2Int, Sprite> Blocks = new Dictionary<Vector2Int, Sprite>();

            public Sprite Block(Vector2Int cell)
            {
                if (Blocks.TryGetValue(cell, out Sprite sprite))
                    return sprite;
                const int Size = PreyShape.TexelsPerCell;
                int x = cell.x * Size - OriginX, y = cell.y * Size - OriginY;
                if (x < 0 || y < 0 || x + Size > Texture.width || y + Size > Texture.height)
                    return Blocks[cell] = null;
                sprite = Sprite.Create(Texture, new Rect(x, y, Size, Size), new Vector2(0.5f, 0.5f), Size, 0, SpriteMeshType.FullRect);
                sprite.name = $"PreyBlock_{cell.x}_{cell.y}";
                return Blocks[cell] = sprite;
            }

            public void Destroy()
            {
                foreach (Sprite sprite in Blocks.Values)
                {
                    if (sprite != null)
                        Object.Destroy(sprite);
                }
                Blocks.Clear();
                if (Texture != null)
                    Object.Destroy(Texture);
            }
        }

        /// <summary>Texels de uma peça morta lida da textura (legível pelo importador), de baixo para cima.</summary>
        sealed class PreyPieceTexels
        {
            public PreyShape.Piece Shape;
            public Color32[] Pixels;
        }

        readonly Dictionary<PreyPose, PreyPoseArt> _preyPoseArt = new Dictionary<PreyPose, PreyPoseArt>();
        readonly HashSet<PreyPose> _preyPosesInUse = new HashSet<PreyPose>();
        readonly List<PreyPose> _preyPosesToRelease = new List<PreyPose>();
        readonly Dictionary<Sprite, PreyPieceTexels> _preyPieceTexels = new Dictionary<Sprite, PreyPieceTexels>();
        bool _preyTexelsWarned;

        /// <summary>
        /// Registra a forma do corpo morto da lagarta (<see cref="PreyShape"/>) a partir das peças mortas, para a colônia
        /// recortar o corpo nos mesmos blocos do desenho. Sem as peças (ou sem texturas legíveis), a colônia usa um bloco por
        /// segmento.
        /// </summary>
        public void RegisterPreyShapes()
        {
            RegisterPreyShape(PreyKind.Caterpillar);
            RegisterPreyShape(PreyKind.Earthworm);
        }

        void RegisterPreyShape(PreyKind kind)
        {
            PreyShape shape = null;
            if (PreyArtReady(kind))
            {
                var pieces = new PreyShape.Piece[PreySegmentCount(kind)];
                for (int i = 0; i < pieces.Length; i++)
                {
                    PreyPieceTexels texels = PieceTexels(DeadPreySegment(kind, i));
                    if (texels == null)
                    {
                        pieces = null;
                        break;
                    }
                    pieces[i] = texels.Shape;
                }
                if (pieces != null)
                    shape = new PreyShape(pieces);
            }
            PreyShape.Register(kind, shape);
        }

        PreyPieceTexels PieceTexels(Sprite sprite)
        {
            if (sprite == null)
                return null;
            if (_preyPieceTexels.TryGetValue(sprite, out PreyPieceTexels cached))
                return cached;
            Texture2D texture = sprite.texture;
            if (!texture.isReadable)
            {
                if (!_preyTexelsWarned)
                    Debug.LogWarning($"{name}: as peças das presas precisam de Read/Write (AntSpriteImporter) para o corpo em blocos.", this);
                _preyTexelsWarned = true;
                return _preyPieceTexels[sprite] = null;
            }
            Rect rect = sprite.rect;
            int width = Mathf.RoundToInt(rect.width), height = Mathf.RoundToInt(rect.height);
            Color[] colors = texture.GetPixels(Mathf.RoundToInt(rect.x), Mathf.RoundToInt(rect.y), width, height);
            var pixels = new Color32[colors.Length];
            var opaque = new bool[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                pixels[i] = colors[i];
                opaque[i] = pixels[i].a > 0;
            }
            var result = new PreyPieceTexels
            {
                Shape = new PreyShape.Piece(width, height, Mathf.RoundToInt(sprite.pivot.x), opaque), Pixels = pixels,
            };
            return _preyPieceTexels[sprite] = result;
        }

        /// <summary>Desenho da pose (montado uma vez e guardado enquanto houver corpo ou pedaço dela). null = sem arte.</summary>
        PreyPoseArt PoseArt(PreyKind kind, PreyPose pose)
        {
            if (pose == null || !PreyArtReady(kind))
                return null;
            _preyPosesInUse.Add(pose);
            if (_preyPoseArt.TryGetValue(pose, out PreyPoseArt art))
                return art;
            const int Size = PreyShape.TexelsPerCell;
            int count = pose.Anchors.Length;
            var pieces = new PreyPieceTexels[count];
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            for (int i = 0; i < count; i++)
            {
                pieces[i] = PieceTexels(DeadPreySegment(kind, i));
                if (pieces[i] == null)
                    return _preyPoseArt[pose] = null;
                PreyShape.Piece shape = pieces[i].Shape;
                Vector2Int a = PreyShape.Texel(pose.Anchors[i], shape, pose.Facing, 0, 0);
                Vector2Int b = PreyShape.Texel(pose.Anchors[i], shape, pose.Facing, shape.Width - 1, shape.Height - 1);
                minX = Mathf.Min(minX, Mathf.Min(a.x, b.x));
                maxX = Mathf.Max(maxX, Mathf.Max(a.x, b.x));
                minY = Mathf.Min(minY, a.y);
                maxY = Mathf.Max(maxY, b.y);
            }
            int originX = Mathf.FloorToInt(minX / (float)Size) * Size, originY = Mathf.FloorToInt(minY / (float)Size) * Size;
            int width = Mathf.CeilToInt((maxX + 1 - originX) / (float)Size) * Size;
            int height = Mathf.CeilToInt((maxY + 1 - originY) / (float)Size) * Size;
            var pixels = new Color32[width * height];
            for (int i = 0; i < count; i++)
            {
                PreyShape.Piece shape = pieces[i].Shape;
                Color32[] source = pieces[i].Pixels;
                for (int y = 0; y < shape.Height; y++)
                for (int x = 0; x < shape.Width; x++)
                {
                    Color32 c = source[y * shape.Width + x];
                    if (c.a == 0)
                        continue;
                    Vector2Int t = PreyShape.Texel(pose.Anchors[i], shape, pose.Facing, x, y);
                    pixels[(t.y - originY) * width + (t.x - originX)] = c;
                }
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "PreyPose", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            art = new PreyPoseArt { Texture = texture, OriginX = originX, OriginY = originY };
            return _preyPoseArt[pose] = art;
        }

        /// <summary>
        /// Desenho do bloco que o pedaço era; null = sem recorte (pedaço de save antigo ou sem arte).
        /// </summary>
        Sprite PreyPieceSprite(PreyPiece piece)
        {
            PreyPoseArt art = PoseArt(piece.Kind, piece.Pose);
            return art?.Block(piece.Block);
        }

        /// <summary>Solta as texturas das poses sem corpo nem pedaço (chamado depois de desenhar as presas).</summary>
        void ReleaseUnusedPoseArt()
        {
            _preyPosesToRelease.Clear();
            foreach (PreyPose pose in _preyPoseArt.Keys)
            {
                if (!_preyPosesInUse.Contains(pose))
                    _preyPosesToRelease.Add(pose);
            }
            foreach (PreyPose pose in _preyPosesToRelease)
            {
                _preyPoseArt[pose]?.Destroy();
                _preyPoseArt.Remove(pose);
            }
        }

        /// <summary>Um desenho de presa no chão; <paramref name="layer"/> sobe a ordem (a cabeça cobre o segmento de trás).</summary>
        void PlacePreyRenderer(int index, Vector3 position, Sprite sprite, Vector3 scale, Color color, int layer)
        {
            if (index >= _preyRenderers.Count)
            {
                var go = new GameObject($"Prey_{_preyRenderers.Count:000}");
                go.transform.SetParent(transform, false);
                _preyRenderers.Add(go.AddComponent<SpriteRenderer>());
            }
            SpriteRenderer renderer = _preyRenderers[index];
            renderer.sprite = sprite;
            renderer.sortingOrder = _sortingOrder - 8 + layer;
            renderer.transform.position = position;
            renderer.transform.localScale = scale;
            renderer.color = color;
            if (!renderer.gameObject.activeSelf)
                renderer.gameObject.SetActive(true);
        }

        readonly SpriteRenderer[] _caterpillarRenderers = new SpriteRenderer[Caterpillar.Segments];
        readonly Vector2[] _caterpillarPoints = new Vector2[Caterpillar.Segments];
        readonly Vector2[] _caterpillarTangents = new Vector2[Caterpillar.Segments];

        /// <summary>
        /// Lagarta viva (REQ-234): cada segmento no seu ponto do rastro, girado com o corpo (no caule ela sobe de pé), com uma
        /// onda de 1 texel andando da cauda para a cabeça enquanto anda e a cabeça mexendo enquanto come. Pisca na mordida.
        /// Sem as peças, quadrados provisórios.
        /// </summary>
        public void RenderCaterpillar(Caterpillar caterpillar, Vector3 origin)
        {
            bool art = CaterpillarArtReady;
            if (caterpillar != null)
                for (int i = 0; i < Caterpillar.Segments; i++)
                    _caterpillarPoints[i] = caterpillar.SegmentPoint(i, out _caterpillarTangents[i]);
            for (int i = 0; i < Caterpillar.Segments; i++)
            {
                SpriteRenderer renderer = _caterpillarRenderers[i];
                if (caterpillar == null)
                {
                    if (renderer != null && renderer.gameObject.activeSelf)
                        renderer.gameObject.SetActive(false);
                    continue;
                }
                if (renderer == null)
                {
                    var go = new GameObject($"Caterpillar_{i}");
                    go.transform.SetParent(transform, false);
                    renderer = _caterpillarRenderers[i] = go.AddComponent<SpriteRenderer>();
                    renderer.sortingOrder = _sortingOrder - 8 + i;
                }
                // Giro pela linha entre os vizinhos (a cauda e a cabeça, pelo vizinho e o próprio ponto): o segmento é mais
                // largo que o passo do rastro, e o giro só do trecho dele o deixava de pé num degrau.
                Vector2 point = _caterpillarPoints[i];
                Vector2 chord = _caterpillarPoints[Mathf.Min(i + 1, Caterpillar.Segments - 1)] - _caterpillarPoints[Mathf.Max(i - 1, 0)];
                // Na curva em U da descida os vizinhos ficam quase no mesmo ponto: ali vale o trecho do próprio segmento.
                Vector2 tangent = chord.magnitude > Caterpillar.SegmentStep ? chord.normalized : _caterpillarTangents[i];
                Vector2 normal = caterpillar.BodyNormal(tangent);
                const float Texel = 1f / 8f;
                float lift = caterpillar.Eating
                    ? (i == Caterpillar.Segments - 1 && Mathf.Repeat(Time.time * 3f, 1f) < 0.5f ? Texel : 0f)
                    : (Mathf.FloorToInt(caterpillar.Crawled * 2f) + Caterpillar.Segments - i) % 3 == 0 ? Texel : 0f;
                float facing = caterpillar.Direction >= 0 ? 1f : -1f;
                Vector2 forward = tangent * facing;
                renderer.transform.position = origin + (Vector3)(point + normal * lift);
                renderer.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg);
                if (art)
                {
                    renderer.sprite = _caterpillarArt.Segment(i, Caterpillar.Segments, false);
                    renderer.transform.localScale = new Vector3(facing, 1f, 1f);
                    renderer.color = caterpillar.HitTimer > 0f ? _termiteHitColor : Color.white;
                }
                else
                {
                    EnsurePixelSprite();
                    renderer.sprite = _pixelSprite;
                    renderer.transform.localScale = new Vector3(2f, 2f, 1f);
                    renderer.color = caterpillar.HitTimer > 0f ? _termiteHitColor : PreyColor(PreyKind.Caterpillar);
                }
                if (!renderer.gameObject.activeSelf)
                    renderer.gameObject.SetActive(true);
            }
        }

        readonly List<SpriteRenderer> _earthwormRenderers = new List<SpriteRenderer>();

        /// <summary>
        /// Minhocas à vista (REQ-235): cada segmento fora da terra no seu ponto da linha do corpo, girado com ela; os que estão
        /// dentro da terra não aparecem. Onda de 1 texel enquanto anda; pisca na mordida. Sem as peças, quadrados provisórios.
        /// </summary>
        public void RenderEarthworms(IReadOnlyList<Earthworm> worms, Vector3 origin)
        {
            bool art = EarthwormArtReady;
            int shown = 0;
            foreach (Earthworm worm in worms)
            {
                if (!worm.Visible)
                    continue;
                for (int i = 0; i < Earthworm.Segments; i++)
                {
                    if (!worm.SegmentShown(i))
                        continue;
                    if (shown >= _earthwormRenderers.Count)
                    {
                        var go = new GameObject($"Earthworm_{_earthwormRenderers.Count:00}");
                        go.transform.SetParent(transform, false);
                        _earthwormRenderers.Add(go.AddComponent<SpriteRenderer>());
                    }
                    SpriteRenderer renderer = _earthwormRenderers[shown++];
                    renderer.sortingOrder = _sortingOrder - 8 + i;
                    Vector2 point = worm.SegmentPoint(i, out _);
                    Vector2 back = worm.SegmentPoint(Mathf.Max(i - 1, 0), out _);
                    Vector2 front = worm.SegmentPoint(Mathf.Min(i + 1, Earthworm.Segments - 1), out Vector2 tangent);
                    Vector2 chord = front - back;
                    if (chord.sqrMagnitude > 1e-4f)
                        tangent = chord.normalized;
                    float facing = tangent.x >= 0f ? 1f : -1f;
                    Vector2 forward = tangent * facing;
                    Vector2 normal = new Vector2(-forward.y, forward.x);
                    const float Texel = 1f / 8f;
                    float lift = (Mathf.FloorToInt(worm.Crawled * 2f) + Earthworm.Segments - i) % 3 == 0 ? Texel : 0f;
                    renderer.transform.position = origin + (Vector3)(point + normal * lift);
                    renderer.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg);
                    Color tint = worm.HitTimer > 0f ? _termiteHitColor : Color.white;
                    if (art)
                    {
                        renderer.sprite = _earthwormArt.Segment(i, Earthworm.Segments, false);
                        renderer.transform.localScale = new Vector3(facing, 1f, 1f);
                        renderer.color = tint;
                    }
                    else
                    {
                        EnsurePixelSprite();
                        renderer.sprite = _pixelSprite;
                        renderer.transform.localScale = new Vector3(3f, 1.75f, 1f);
                        renderer.color = worm.HitTimer > 0f ? _termiteHitColor : PreyColor(PreyKind.Earthworm);
                    }
                    if (!renderer.gameObject.activeSelf)
                        renderer.gameObject.SetActive(true);
                }
            }
            for (int i = shown; i < _earthwormRenderers.Count; i++)
            {
                if (_earthwormRenderers[i].gameObject.activeSelf)
                    _earthwormRenderers[i].gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Bicho-pau (REQ-127): o esqueleto em peças (<see cref="StickInsectRig"/>, REQ-131) andando sobre o piso do mundo ou,
        /// no cerco (REQ-139), descendo pelo túnel, com a barra de vida em cima. Sem as peças na cena, o retângulo provisório do
        /// tamanho do corpo (REQ-128) e, no cerco, um retângulo translúcido na área que as garras golpeiam.
        /// </summary>
        public void RenderStickInsect(StickInsect insect, Vector2Int size, PixelGrid grid, Vector3 origin, float deltaTime,
                                      StickInsectCorpse corpse = null)
        {
            bool rig = _stickInsectArt != null && _stickInsectArt.Complete;
            RenderStickInsectClaw(rig ? null : insect, origin);
            // Morto, com o corpo ainda no chão (REQ-133, REQ-138): o esqueleto cai, fica deitado e perde as peças que as
            // formigas levam, das pontas para o centro.
            if (insect == null && rig && grid != null && corpse != null && corpse.PiecesLeft > 0)
            {
                RenderStickCorpse(grid, origin, deltaTime, corpse);
                return;
            }
            if (insect == null)
            {
                if (_stickInsectVisual != null && _stickInsectVisual.GameObject.activeSelf)
                {
                    _stickInsectVisual.GameObject.SetActive(false);
                    HideHealthBar(_stickInsectVisual);
                }
                _stickInsectRig = null;
                _shownStickInsect = null;
                return;
            }
            // Outro bicho-pau (nova travessia, F6 com um corpo no chão ou save carregado): esqueleto novo.
            if (insect != _shownStickInsect || _stickInsectRig != null && _stickInsectRig.Dead)
                _stickInsectRig = null;
            _shownStickInsect = insect;
            if (_stickInsectVisual == null)
            {
                EnsurePixelSprite();
                _stickInsectVisual = CreateVisual("StickInsect", 1f, _sortingOrder - 1);
            }
            AntVisual visual = _stickInsectVisual;
            if (!visual.GameObject.activeSelf)
                visual.GameObject.SetActive(true);
            if (rig)
            {
                // Um esqueleto novo a cada travessia: os pés começam pousados onde ele entra.
                if (_stickInsectRig == null)
                    _stickInsectRig = NewStickInsectRig();
                visual.Body.sprite = null;
                visual.Transform.localScale = Vector3.one;
                visual.Transform.position = origin + new Vector3(insect.X, insect.FeetY, 0f);
                _stickInsectRig.Update(insect, grid, deltaTime);
            }
            else
            {
                visual.Body.sprite = _pixelSprite;
                visual.Body.color = _stickInsectPlaceholderColor;
                visual.Transform.localScale = new Vector3(size.x, size.y, 1f);
                visual.Transform.position = origin + new Vector3(insect.X, insect.FeetY + size.y * 0.5f, 0f);
            }
            float height = rig ? size.y + 2f : size.y * 0.5f + 1f;
            UpdateHealthBar(visual, insect.MaxHealth > 0f ? insect.Health / insect.MaxHealth : 1f, height, 4f);
        }

        /// <summary>
        /// Corpo do bicho-pau no chão: continua a queda do que acabou de morrer ou, sem ele (save carregado), monta um
        /// esqueleto já deitado onde o corpo está; depois esconde as peças já levadas.
        /// </summary>
        void RenderStickCorpse(PixelGrid grid, Vector3 origin, float deltaTime, StickInsectCorpse corpse)
        {
            bool dying = _stickInsectRig != null && _shownStickInsect != null && _shownStickInsect.Health <= 0f;
            if (!dying)
            {
                if (_stickInsectRig == null || !_stickInsectRig.Dead)
                {
                    var body = new StickInsect
                    {
                        X = corpse.X,
                        Direction = corpse.Direction,
                        FeetY = corpse.FeetY,
                        Health = 0f,
                        MaxHealth = 1f,
                        Sieging = corpse.InTunnel,
                        HeadS = corpse.HeadS,
                    };
                    body.DivePath.AddRange(corpse.DivePath);
                    EnsureStickInsectVisual();
                    _stickInsectRig = NewStickInsectRig();
                    _shownStickInsect = body;
                    _stickInsectVisual.Transform.position = origin + new Vector3(body.X, body.FeetY, 0f);
                    _stickInsectRig.LieDown(body, grid);
                }
            }
            else
                _stickInsectRig.Fall(_shownStickInsect, grid, deltaTime, corpse);
            HideHealthBar(_stickInsectVisual);
            _stickInsectRig.ShowPieces(corpse.PiecesTaken, corpse.Pieces);
        }

        void EnsureStickInsectVisual()
        {
            if (_stickInsectVisual == null)
            {
                EnsurePixelSprite();
                _stickInsectVisual = CreateVisual("StickInsect", 1f, _sortingOrder - 1);
            }
            if (!_stickInsectVisual.GameObject.activeSelf)
                _stickInsectVisual.GameObject.SetActive(true);
            _stickInsectVisual.Body.sprite = null;
            _stickInsectVisual.Transform.localScale = Vector3.one;
        }

        // Um esqueleto novo apaga o anterior (a travessia passada ou o corpo já colhido).
        StickInsectRig NewStickInsectRig()
        {
            foreach (Transform child in _stickInsectVisual.Transform)
                if (child.name == "Rig")
                    Destroy(child.gameObject);
            return new StickInsectRig(_stickInsectArt, _stickInsectVisual.Transform, _sortingOrder - 7);
        }

        /// <summary>
        /// Formigas em cima do bicho-pau (REQ-132): chame depois de <see cref="Render"/> e de <see cref="RenderStickInsect"/>.
        /// Cada uma vai para o ponto da peça onde está (<see cref="StickInsectRig.TryGetPoint"/>), em pé sobre ela e virada
        /// para onde anda; os passos contam a distância andada no corpo. Sem o esqueleto, fica onde <see cref="Render"/> a pôs.
        /// </summary>
        public void RenderStickInsectRiders(IReadOnlyList<Ant> ants, System.Func<Ant, float> health = null)
        {
            int count = Mathf.Min(ants.Count, _visuals.Count);
            for (int i = 0; i < count; i++)
            {
                Ant ant = ants[i];
                AntVisual visual = _visuals[i];
                if (!ant.OnStickInsect || _stickInsectRig == null ||
                    !_stickInsectRig.TryGetPoint(ant.BodyPart, ant.BodyT, out Vector3 point, out Vector2 tangent))
                {
                    visual.Riding = false;
                    continue;
                }
                // Em pé do lado de cima da peça (na pata em pé, do lado de fora), virada para onde anda.
                var normal = new Vector2(-tangent.y, tangent.x);
                if (normal.y < 0f)
                    normal = -normal;
                Vector3 position = point + (Vector3)(normal * _riderLift);
                Vector2 heading = tangent * (ant.BodyDir >= 0 ? 1f : -1f);
                bool left = heading.x < 0f;
                float angle = (left ? Mathf.Atan2(-heading.y, -heading.x) : Mathf.Atan2(heading.y, heading.x)) * Mathf.Rad2Deg;
                if (visual.Riding)
                    visual.Walked += Vector3.Distance(position, visual.RiderPosition);
                visual.Riding = true;
                visual.RiderPosition = position;
                visual.FlipX = left;
                visual.Body.flipX = left;
                visual.Angle = angle;
                visual.Transform.rotation = Quaternion.Euler(0f, 0f, angle);
                visual.Transform.position = position;
                UpdateHealthBar(visual, health != null ? health(ant) : 1f, _healthBarHeight);
            }
        }

        void RenderStickInsectClaw(StickInsect insect, Vector3 origin)
        {
            bool raised = insect != null && insect.Sieging;
            if (!raised)
            {
                if (_stickInsectClaw != null && _stickInsectClaw.gameObject.activeSelf)
                    _stickInsectClaw.gameObject.SetActive(false);
                return;
            }
            if (_stickInsectClaw == null)
            {
                EnsurePixelSprite();
                var go = new GameObject("StickInsectClaw");
                go.transform.SetParent(transform, false);
                _stickInsectClaw = go.AddComponent<SpriteRenderer>();
                _stickInsectClaw.sprite = _pixelSprite;
                _stickInsectClaw.sortingOrder = _sortingOrder + 1;
            }
            if (!_stickInsectClaw.gameObject.activeSelf)
                _stickInsectClaw.gameObject.SetActive(true);
            RectInt area = insect.ClawArea;
            _stickInsectClaw.color = _stickInsectClawColor;
            _stickInsectClaw.transform.localScale = new Vector3(area.width, area.height, 1f);
            _stickInsectClaw.transform.position = origin + new Vector3(area.xMin + area.width * 0.5f, area.yMin + area.height * 0.5f, 0f);
        }

        /// <summary>
        /// Pulgões da fazenda, com os quadros de Art/Aphids (como as formigas: de lado no chão, de cima no fundo do túnel). Sem
        /// os quadros na cena, não desenha nada. O pulgão preto é desenhado com os cupins (<see cref="RenderTermites"/>).
        /// </summary>
        public void RenderAphids(PixelGrid grid, IReadOnlyList<Aphid> aphids, Vector3 origin, float simulationTime, float deltaTime)
        {
            int count = HasAll(_aphidWalk) ? aphids.Count : 0;
            while (_aphidVisuals.Count < count)
                _aphidVisuals.Add(CreateVisual($"Aphid_{_aphidVisuals.Count:000}", 1f, _sortingOrder - 1));
            Sprite[] top = HasAll(_aphidTop) ? _aphidTop : _aphidWalk;
            for (int i = 0; i < count; i++)
            {
                UpdateVisual(_aphidVisuals[i], aphids[i].Body, grid, origin, simulationTime, deltaTime, _aphidWalk, top);
                _aphidVisuals[i].Body.color = Color.white;
            }
            for (int i = count; i < _aphidVisuals.Count; i++)
            {
                if (_aphidVisuals[i].GameObject.activeSelf)
                    _aphidVisuals[i].GameObject.SetActive(false);
                _aphidVisuals[i].Initialized = false;
            }
        }

        /// <summary>Cuspes das cuspideiras no ar: um quadrado da cor do ácido em arco, da célula de onde saiu até o cupim.</summary>
        public void RenderSpits(IReadOnlyList<SpitShot> spits, Vector3 origin)
        {
            EnsurePixelSprite();
            while (_spitRenderers.Count < spits.Count)
            {
                var go = new GameObject($"Spit_{_spitRenderers.Count:000}");
                go.transform.SetParent(transform, false);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = _pixelSprite;
                renderer.sortingOrder = _sortingOrder + 3;
                _spitRenderers.Add(renderer);
            }
            for (int i = 0; i < spits.Count; i++)
            {
                SpitShot spit = spits[i];
                SpriteRenderer renderer = _spitRenderers[i];
                var from = new Vector2(spit.FromX, spit.FromY);
                var to = spit.Target != null ? new Vector2(spit.Target.X, spit.Target.Y) : new Vector2(spit.ToX, spit.ToY);
                float t = spit.Progress;
                Vector2 cell = Vector2.Lerp(from, to, t) + Vector2.up * (4f * t * (1f - t) * _spitArc * Vector2.Distance(from, to));
                renderer.transform.position = origin + new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f);
                renderer.transform.localScale = new Vector3(_spitSize, _spitSize, 1f);
                renderer.color = _spitColor;
                if (!renderer.gameObject.activeSelf)
                    renderer.gameObject.SetActive(true);
            }
            for (int i = spits.Count; i < _spitRenderers.Count; i++)
            {
                if (_spitRenderers[i].gameObject.activeSelf)
                    _spitRenderers[i].gameObject.SetActive(false);
            }
        }

        void UpdateTermiteVisual(AntVisual visual, Termite termite, PixelGrid grid, Vector3 origin, float time, float deltaTime)
        {
            Ant body = termite.Body;
            // O pulgão preto anda com a arte dos pulgões, tingida de preto.
            bool aphid = termite.Aphid && HasAll(_aphidWalk);
            Sprite[] walk = aphid ? _aphidWalk : _termiteWalk;
            Sprite[] top = aphid ? (HasAll(_aphidTop) ? _aphidTop : _aphidWalk) : HasAll(_termiteTop) ? _termiteTop : _termiteWalk;
            switch (termite.Phase)
            {
                case TermitePhase.Raiding:
                case TermitePhase.Leaving:
                    UpdateVisual(visual, body, grid, origin, time, deltaTime, walk, top);
                    break;
                case TermitePhase.Dead:
                    // Na boca de uma formiga (ela o desenha) ou já decomposto na área de resíduos: não aparece aqui.
                    if (termite.Carrier != null || termite.Placed && termite.Site.width == 0)
                    {
                        if (visual.GameObject.activeSelf)
                            visual.GameObject.SetActive(false);
                        visual.Initialized = false;
                        return;
                    }
                    if (termite.Placed)
                    {
                        // Deitado inteiro na área de resíduos, de barriga para cima, sobre as células que ocupa.
                        if (!visual.GameObject.activeSelf)
                            visual.GameObject.SetActive(true);
                        visual.Carried.gameObject.SetActive(false);
                        visual.Initialized = false;
                        visual.Angle = 0f;
                        visual.FlipX = body.FacingX < 0;
                        visual.Body.flipX = visual.FlipX;
                        visual.Transform.rotation = Quaternion.Euler(0f, 0f, 180f);
                        Vector2 center = termite.Site.center;
                        visual.Transform.position = origin + new Vector3(center.x, center.y, 0f);
                    }
                    else
                    {
                        UpdateVisual(visual, body, grid, origin, time, 0f, top, top);
                        visual.Transform.rotation = Quaternion.Euler(0f, 0f, visual.Angle + 180f);
                    }
                    // As partes já tiradas somem do desenho: fica a fatia do sprite que sobrou.
                    visual.Body.sprite = CorpseSprite(top[0], termite);
                    break;
                default:
                {
                    if (!visual.GameObject.activeSelf)
                        visual.GameObject.SetActive(true);
                    visual.Carried.gameObject.SetActive(false);
                    float progress = Mathf.Clamp01((time - termite.PhaseStart) / Mathf.Max(0.01f, termite.PhaseDuration));
                    var landing = new Vector2(body.X, body.Y);
                    Vector2 cell = landing;
                    Sprite[] frames;
                    int frame;
                    if (termite.Phase == TermitePhase.Flying)
                    {
                        // Desacelera ao chegar, como quem plana até o chão.
                        float eased = 1f - (1f - progress) * (1f - progress);
                        cell = Vector2.Lerp(new Vector2(termite.FlyFromX, termite.FlyFromY), landing, eased);
                        frames = _termiteFly;
                        frame = (int)(time * _termiteFlyFps);
                        visual.FlipX = termite.FlyFromX > landing.x;
                    }
                    else
                    {
                        frames = _termiteLand;
                        frame = Mathf.Min(frames.Length - 1, (int)(progress * frames.Length));
                        visual.FlipX = body.FacingX < 0;
                    }
                    visual.Angle = 0f;
                    visual.Initialized = false; // ao andar, começa do zero (posição e lado)
                    visual.Transform.rotation = Quaternion.identity;
                    visual.Body.flipX = visual.FlipX;
                    visual.Body.sprite = frames[frame % frames.Length];
                    visual.Transform.position = origin + new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f);
                    break;
                }
            }
            bool hit = time - termite.LastHitTime < HitFlashSeconds;
            Color alive = termite.Aphid ? _blackAphidColor : Color.white;
            visual.Body.color = !termite.Alive ? _termiteCorpseColor * alive : hit ? _termiteHitColor : alive;
        }

        /// <param name="simulationTime">Tempo simulado atual, incluindo a fração ainda não processada do passo.</param>
        /// <param name="queen">Rainha, desenhada maior (<c>_queenScale</c>) e atrás das operárias. Null = sem rainha.</param>
        /// <param name="health">Vida de cada formiga (e da rainha) de 0 a 1, para a barra sobre a cabeça. Null = sem barras.</param>
        /// <param name="queenDown">
        /// A rainha está morta à espera do sacrifício: desenhada como os corpos (de barriga para cima e apagada), sem a barra
        /// do ovo; a barra de vida mostra o sacrifício (<see cref="AntColony.QueenRevivalProgress"/>).
        /// </param>
        public void Render(PixelGrid grid, IReadOnlyList<Ant> ants, Vector3 origin, float simulationTime, float deltaTime,
                           Ant queen = null, float layProgress = -1f, bool laying = true, System.Func<Ant, float> health = null,
                           Vector2Int queenClearance = default, bool queenDown = false)
        {
            EnsurePixelSprite();
            UpdateQueenBox(_showQueenBox ? queen : null, origin, queenClearance);
            if (queen != null)
            {
                if (_queenVisual == null)
                {
                    _queenVisual = CreateVisual("Queen", _queenScale, _sortingOrder - 2);
                    _queenVisual.IsQueen = true;
                }
                UpdateVisual(_queenVisual, queen, grid, origin, simulationTime, deltaTime,
                             HasAll(_queenWalkFrames) ? _queenWalkFrames : null, HasAll(_queenTopFrames) ? _queenTopFrames : null);
                if (queenDown)
                {
                    // De barriga para cima a partir do giro mostrado (na diagonal, o do quadro de 45°).
                    _queenVisual.Transform.rotation *= Quaternion.Euler(0f, 0f, 180f);
                    _queenVisual.Body.color = _termiteCorpseColor;
                    _queenVisual.Carried.gameObject.SetActive(false);
                }
                UpdateLayBar(queenDown ? -1f : layProgress, laying && !queenDown);
                // Acima da barra do próximo ovo.
                UpdateHealthBar(_queenVisual, health != null ? health(queen) : 1f, _layBarHeight + 1.2f, _queenScale);
            }
            else if (_queenVisual != null && _queenVisual.GameObject.activeSelf)
            {
                _queenVisual.GameObject.SetActive(false);
                _queenVisual.Initialized = false;
                UpdateLayBar(-1f, false);
                HideHealthBar(_queenVisual);
            }
            while (_visuals.Count < ants.Count)
                _visuals.Add(CreateVisual($"Ant_{_visuals.Count:000}", 1f, _sortingOrder));

            for (int i = 0; i < ants.Count; i++)
            {
                Ant ant = ants[i];
                AntVisual visual = _visuals[i];
                // Fora da vista (com folga), a formiga não é animada nem desenhada (PerformanceGuide C2); ao voltar, o
                // visual recomeça do zero, como uma formiga nova. Quem está no bicho-pau é posta pela armação dele.
                if (_cullView.width > 0f && !ant.OnStickInsect && !InCullView(ant))
                {
                    if (visual.GameObject.activeSelf)
                        visual.GameObject.SetActive(false);
                    visual.Initialized = false;
                    HideHealthBar(visual);
                    continue;
                }
                UpdateVisual(visual, ant, grid, origin, simulationTime, deltaTime);
                UpdateHealthBar(visual, health != null ? health(ant) : 1f, _healthBarHeight);
            }
            for (int i = ants.Count; i < _visuals.Count; i++)
            {
                if (_visuals[i].GameObject.activeSelf)
                    _visuals[i].GameObject.SetActive(false);
                _visuals[i].Initialized = false;
                HideHealthBar(_visuals[i]);
            }
        }

        // Vista da câmera em células (relativa à origem do mapa) com folga; largura 0 = desenha todas.
        Rect _cullView;

        /// <summary>Folga, em células, em volta da vista: cobre o corpo, o equipamento e a barra de vida de quem está na borda.</summary>
        const float CullMargin = 4f;

        /// <summary>
        /// Só as formigas dentro de <paramref name="localView"/> (células, relativo à origem do mapa) são animadas e desenhadas
        /// no próximo <see cref="Render"/>. Um retângulo vazio desliga o corte.
        /// </summary>
        public void SetCullView(Rect localView)
        {
            _cullView = localView.width > 0f
                ? new Rect(localView.xMin - CullMargin, localView.yMin - CullMargin,
                           localView.width + 2f * CullMargin, localView.height + 2f * CullMargin)
                : default;
        }

        /// <summary>A célula atual ou a de onde ela vem (a interpolação do passo) está na vista com folga.</summary>
        bool InCullView(Ant ant) =>
            _cullView.Contains(new Vector2(ant.X, ant.Y)) || _cullView.Contains(new Vector2(ant.FromX, ant.FromY));

        /// <summary>
        /// Barra de vida do dono do visual, <paramref name="height"/> células acima do centro do corpo. Cheia, some. Quem perdeu
        /// vida desde o quadro anterior pisca e deixa o pedaço perdido claro, que esvazia depois de <c>_healthLagDelay</c>
        /// (com os efeitos desligados ou reduzidos, esvazia na hora e não pisca). Tempo real: a barra lê bem mesmo a 8x.
        /// </summary>
        void UpdateHealthBar(AntVisual visual, float fraction, float height, float widthScale = 1f)
        {
            fraction = Mathf.Clamp01(fraction);
            HealthBar bar = visual.Health;
            if (fraction >= 0.999f)
            {
                HideHealthBar(visual);
                return;
            }
            if (bar == null)
            {
                EnsurePixelSprite();
                bar = visual.Health = new HealthBar();
                bar.Root = new GameObject("HealthBar");
                bar.Root.transform.SetParent(transform, false);
                // Acima das formigas, dos cupins, do cuspe e das partículas do mundo (ordem 12).
                bar.Back = CreateBarPart("Back", _sortingOrder + 5, _healthBackColor);
                bar.Lag = CreateBarPart("Lag", _sortingOrder + 6, _healthLagColor);
                bar.Fill = CreateBarPart("Fill", _sortingOrder + 7, _healthHighColor);
                bar.Back.transform.SetParent(bar.Root.transform, false);
                bar.Lag.transform.SetParent(bar.Root.transform, false);
                bar.Fill.transform.SetParent(bar.Root.transform, false);
            }
            float now = Time.unscaledTime;
            if (!bar.Root.activeSelf)
            {
                bar.Root.SetActive(true);
                bar.Shown = bar.Fraction; // reaparece a partir da última vida vista (a de antes do golpe, se era cheia)
            }
            if (fraction < bar.Fraction - 1e-4f)
            {
                // Golpe: o pedaço perdido fica claro e espera; o preenchimento pisca.
                // Sob golpes seguidos (várias formigas no bicho-pau), a espera não reinicia e o pisca respeita uma folga:
                // sem isso a barra ficava branca o tempo todo.
                if (bar.Shown <= bar.Fraction + 1e-4f)
                    bar.LagHoldUntil = now + _healthLagDelay;
                bar.Shown = Mathf.Max(bar.Shown, bar.Fraction);
                if (now >= bar.FlashUntil + BarFx.HitFlashGapSeconds)
                    bar.FlashUntil = now + HealthFlashSeconds;
            }
            bar.Fraction = fraction;
            if (!Juice.Vfx.Motion || bar.Shown < fraction)
                bar.Shown = fraction;
            else if (now >= bar.LagHoldUntil)
                bar.Shown = Mathf.MoveTowards(bar.Shown, fraction, _healthLagSpeed * Time.unscaledDeltaTime);

            float width = _healthBarWidth * widthScale;
            Vector3 center = visual.Transform.position + new Vector3(0f, height, 0f);
            float left = center.x - width * 0.5f;
            bar.Back.transform.position = center;
            bar.Back.transform.localScale = new Vector3(width + 2f * _healthBarBorder, _healthBarThickness + 2f * _healthBarBorder, 1f);
            PlaceSegment(bar.Lag, left, center.y, width * bar.Shown);
            PlaceSegment(bar.Fill, left, center.y, width * fraction);
            bool flash = Juice.Vfx.Strong && now < bar.FlashUntil;
            bar.Fill.color = flash ? Color.white : fraction > 0.5f ? _healthHighColor : fraction > 0.25f ? _healthMidColor : _healthLowColor;
        }

        void PlaceSegment(SpriteRenderer segment, float left, float y, float width)
        {
            width = Mathf.Max(0.001f, width);
            segment.transform.position = new Vector3(left + width * 0.5f, y, 0f);
            segment.transform.localScale = new Vector3(width, _healthBarThickness, 1f);
        }

        static void HideHealthBar(AntVisual visual)
        {
            HealthBar bar = visual.Health;
            if (bar == null)
                return;
            bar.Fraction = 1f;
            bar.Shown = 1f;
            if (bar.Root.activeSelf)
                bar.Root.SetActive(false);
        }

        /// <summary>
        /// Barra de progresso do próximo ovo, nivelada (não gira com a rainha) logo acima dela. Cheia e cinza = o ciclo
        /// está pronto mas as condições (alimento, vaga, modo) ainda não deixam pôr. Progresso negativo esconde a barra.
        /// </summary>
        void UpdateLayBar(float progress, bool laying)
        {
            bool show = progress >= 0f;
            if (ProgressArt != null && ProgressArt.IsComplete)
            {
                if (show && _layBarArt == null)
                    _layBarArt = new WorldProgressBar(ProgressArt, transform, "LayBar", _sortingOrder + 2);
                if (_layBarArt == null)
                    return;
                if (!show)
                {
                    _layBarArt.Visible = false;
                    _layBarFx.Forget();
                    return;
                }
                // Postura é cria: magenta; cheia e cinza = pronta, esperando as condições.
                _layBarArt.Place(_queenVisual.Transform.position + new Vector3(0f, _layBarHeight, 0f), _layBarWidth, progress,
                                 laying ? ProgressBarArt.Fill.Magenta : ProgressBarArt.Fill.Gray, _layBarFx);
                return;
            }
            if (show && _layBarBack == null)
            {
                _layBarBack = CreateBarPart("LayBarBack", _sortingOrder + 2, _layBarBackColor);
                _layBarFill = CreateBarPart("LayBarFill", _sortingOrder + 3, _layBarFillColor);
            }
            if (_layBarBack == null)
                return;
            if (_layBarBack.gameObject.activeSelf != show)
            {
                _layBarBack.gameObject.SetActive(show);
                _layBarFill.gameObject.SetActive(show);
            }
            if (!show)
                return;

            Vector3 center = _queenVisual.Transform.position + new Vector3(0f, _layBarHeight, 0f);
            float width = _layBarWidth;
            _layBarBack.transform.position = center;
            _layBarBack.transform.localScale = new Vector3(width + 2f * _layBarBorder, 1f + 2f * _layBarBorder, 1f);
            float filled = Mathf.Max(0.001f, width * Mathf.Clamp01(progress));
            _layBarFill.transform.position = center + new Vector3((filled - width) * 0.5f, 0f, 0f);
            _layBarFill.transform.localScale = new Vector3(filled, 1f, 1f);
            _layBarFill.color = laying ? _layBarFillColor : _layBarBlockedColor;
        }

        SpriteRenderer[] _queenBoxLines;

        /// <summary>
        /// Contornos de depuração da rainha: a folga que <c>AntColony.QueenFits</c> confere (mesmo retângulo, mesma célula) e
        /// o corpo de base, centrado na célula. Deitados de lado e na diagonal, em pé quando o último passo foi vertical.
        /// </summary>
        void UpdateQueenBox(Ant queen, Vector3 origin, Vector2Int clearance)
        {
            if (queen == null || clearance.x <= 0 || clearance.y <= 0)
            {
                if (_queenBoxLines != null)
                    foreach (SpriteRenderer line in _queenBoxLines)
                        line.enabled = false;
                return;
            }
            if (_queenBoxLines == null)
            {
                _queenBoxLines = new SpriteRenderer[8];
                for (int i = 0; i < 8; i++)
                    _queenBoxLines[i] = CreateBarPart("QueenBox_" + i, _sortingOrder + 50, i < 4 ? _queenClearanceColor : _queenBodyColor);
            }
            bool vertical = queen.LastMove >= 0 && AntNavigation.Dx[queen.LastMove] == 0;
            int w = vertical ? clearance.y : clearance.x, h = vertical ? clearance.x : clearance.y;
            var outer = new Rect(queen.X - w / 2, queen.Y - h / 2, w, h);
            Vector2 body = vertical ? new Vector2(_queenBodyCells.y, _queenBodyCells.x) : _queenBodyCells;
            var inner = new Rect(queen.X + 0.5f - body.x / 2f, queen.Y + 0.5f - body.y / 2f, body.x, body.y);
            SetBox(0, outer, origin, _queenClearanceColor);
            SetBox(4, inner, origin, _queenBodyColor);
        }

        void SetBox(int first, Rect rect, Vector3 origin, Color color)
        {
            const float thickness = 0.15f;
            for (int i = 0; i < 4; i++)
            {
                SpriteRenderer line = _queenBoxLines[first + i];
                line.enabled = true;
                line.color = color;
                bool horizontal = i < 2;
                float x = horizontal ? rect.center.x : (i == 2 ? rect.xMin : rect.xMax);
                float y = horizontal ? (i == 0 ? rect.yMin : rect.yMax) : rect.center.y;
                line.transform.position = origin + new Vector3(x, y, 0f);
                line.transform.localScale = horizontal ? new Vector3(rect.width + thickness, thickness, 1f)
                                                       : new Vector3(thickness, rect.height + thickness, 1f);
            }
        }

        SpriteRenderer CreateBarPart(string objectName, int sortingOrder, Color color)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = _pixelSprite;
            renderer.sortingOrder = sortingOrder;
            renderer.color = color;
            return renderer;
        }

        /// <param name="walkOverride">Quadros de lado no lugar dos do papel (cupins); <paramref name="topOverride"/> idem, vista de cima.</param>
        void UpdateVisual(AntVisual visual, Ant ant, PixelGrid grid, Vector3 origin, float time, float deltaTime,
                          Sprite[] walkOverride = null, Sprite[] topOverride = null)
        {
            if (!visual.GameObject.activeSelf)
                visual.GameObject.SetActive(true);

            float t = ant.MoveDuration > 0f ? Mathf.Clamp01((time - ant.MoveStart) / ant.MoveDuration) : 1f;
            var cell = new Vector2(Mathf.Lerp(ant.FromX, ant.X, t), Mathf.Lerp(ant.FromY, ant.Y, t));

            // Direção: o último passo, ou o pixel que está cavando.
            // Mordendo um cupim ou desmembrando um corpo também anima como trabalho, virada para o alvo (DigX/DigY).
            // Pegar terra fofa da pilha de fora (GatheringSoil) golpeia o bloco como cavar (AntColony.Hits) e precisa estar aqui.
            bool working = ant.State == AntState.Digging || ant.State == AntState.Gathering || ant.State == AntState.GatheringSoil ||
                           ant.State == AntState.Placing || ant.Biting;
            Vector2 heading = working
                ? new Vector2(ant.DigX - ant.X, ant.DigY - ant.Y)
                : new Vector2(ant.X - ant.FromX, ant.Y - ant.FromY);
            if (!visual.Initialized)
            {
                visual.Angle = 0f;
                visual.FlipX = ant.FacingX < 0;
                visual.LastPosition = cell;
                visual.Initialized = true;
            }

            // No meio de um túnel ou sobre a arte do cenário, sem nada encostado, ela está no fundo: vista de cima,
            // girando livre. Dentro da obra e da terra de fora também (anda pela face do bloco, não pelo contorno).
            Sprite[] walkFrames = walkOverride ?? _walkFrames;
            Sprite[] topFrames = topOverride ?? _topFrames;
            // Papel sem arte própria na cena (pasta em Art/Ants não ligada): quadros da operária tingidos com a cor do papel.
            Color tint = Color.white;
            int[] walkLift = null;
            if (!visual.IsQueen && walkOverride == null && !ApplyRoleArt(ant.Role, ref walkFrames, ref topFrames, ref walkLift) &&
                ant.Role != AntRole.Worker)
                tint = Color.Lerp(Color.white, RoleColor(ant.Role), _placeholderTint);
            visual.Body.color = tint;
            // Abaixo do solo original (dentro do formigueiro) é sempre vista de cima; do lado de fora vale a regra acima.
            bool topView = topFrames != null && topFrames.Length > 0 && topFrames[0] != null
                           && (ant.Y <= grid.GetSurfaceY(ant.X)
                               || AntNavigation.IsBackground(grid, ant.X, ant.Y) && !AntNavigation.TouchesSolid(grid, ant.X, ant.Y)
                               || AntNavigation.IsOutdoorWall(grid, ant.X, ant.Y));
            if (topView)
                UpdateTopOrientation(visual, heading, deltaTime);
            else
                UpdateOrientation(visual, GroundVector(grid, ant.X, ant.Y), heading, deltaTime);
            bool moving = (cell - visual.LastPosition).sqrMagnitude > 1e-6f;
            int load = ant.CarriedCount;
            bool pickedUp = visual.LoadKnown && load > visual.PrevLoad;
            if (pickedUp && ant.CarriedFrom >= 0)
            {
                var source = new Vector2(ant.CarriedFrom % grid.Width, ant.CarriedFrom / grid.Width);
                // Só o que veio de perto voa até a boca (um quadro com a lista reordenada não risca a tela).
                if ((source - cell).sqrMagnitude <= 16f)
                {
                    visual.PickTime = time;
                    visual.PickFrom = source;
                }
            }
            if (visual.LoadKnown && load < visual.PrevLoad)
                visual.ReleaseTime = time;
            visual.PrevLoad = load;
            visual.LoadKnown = true;

            visual.Transform.rotation = Quaternion.Euler(0f, 0f, visual.Angle);
            if (visual.IsQueen)
                visual.Carried.transform.localRotation = Quaternion.identity; // desfaz a compensação da diagonal (fim do método)
            Vector2 swing = SwingPose(visual, ant, working, moving, heading, time);
            visual.Body.flipX = visual.FlipX;
            Vector3 position = origin + new Vector3(cell.x + 0.5f + swing.x, cell.y + 0.5f + swing.y, 0f);
            // De lado, o pivô fica meia célula (na escala 1) acima das patas: maior, ele sobe junto, no "cima" do sprite.
            if (!topView && visual.Scale != 1f)
                position += visual.Transform.rotation * new Vector3(0f, (visual.Scale - 1f) * 0.5f, 0f);
            visual.Transform.position = position;

            visual.Walked += (cell - visual.LastPosition).magnitude;
            visual.LastPosition = cell;
            int frame = working
                ? (int)(time * _digFramesPerSecond)
                : (int)(visual.Walked * _framesPerCell);
            Sprite[] frames = topView ? topFrames : walkFrames;
            visual.Body.sprite = frames[frame % frames.Length];
            float diagonalTurn = DiagonalTurn(visual);
            if (diagonalTurn != 0f)
            {
                Sprite[] diagonal = topView ? _queenTopDiagFrames : _queenWalkDiagFrames;
                visual.Body.sprite = diagonal[frame % diagonal.Length];
            }
            // Quadro de lado com o corpo erguido pelo balanço: equipamento e item na boca sobem junto (as patas, não).
            float lift = !topView && walkLift != null && walkLift.Length == frames.Length
                ? walkLift[frame % frames.Length] / visual.Body.sprite.pixelsPerUnit
                : 0f;
            if (!visual.IsQueen)
            {
                UpdateEquipLayer(visual, 0, ant.Tool, topView, ant.Role, lift);
                UpdateEquipLayer(visual, 1, ant.Weapon, topView, ant.Role, lift);
                UpdateEquipLayer(visual, 2, ant.Armor, topView, ant.Role, lift);
            }

            // O nutriente que vai para a rainha, ou o que sai dela para a larva com fome.
            // A dose da médica e o nutriente da obra da cama (REQ-142) saem da rainha do mesmo jeito.
            bool delivering = ant.State == AntState.Delivering ||
                              (ant.State == AntState.FeedingBrood || ant.State == AntState.Treating || ant.State == AntState.TendingBed) &&
                              ant.HoldsFood;
            bool carryingEgg = ant.State == AntState.CarryingEgg || ant.State == AntState.MovingBrood;
            bool carryingWater = ant.State == AntState.CarryingWater ||
                                 (ant.State == AntState.FeedingAphid || ant.State == AntState.TendingFurnace ||
                                  ant.State == AntState.TendingAnvil) &&
                                 ant.FarmItem == StoredItems.Water ||
                                 // Água para a área de areia e água em terra fofa (REQ-120): vai na boca, sem nada na mão.
                                 ant.State == AntState.CarryingWaste && ant.FarmItem == StoredItems.Water && ant.CarriedCount == 0;
            // Corpo de cupim (pedido do desenvolvedor em 2026-10-26): o corpo inteiro ou a fatia do sprite que ela tirou dele.
            Sprite corpseArt = null;
            // Corpo de formiga indo para a rainha (REQ-141): a arte do papel dela, inteira, nas costas como o corpo de cupim.
            AntCorpse fallen = ant.CarriedAntCorpse;
            bool wholeCorpse = ant.CarriedCorpse != null || fallen != null;
            bool corpseAphid = ant.CarriedCorpse != null ? ant.CarriedCorpse.Aphid : ant.CorpsePieceAphid;
            if (fallen != null)
            {
                corpseArt = AntCorpseArt(fallen.Role);
            }
            else if (wholeCorpse)
            {
                Sprite source = CorpseArt(corpseAphid);
                corpseArt = source != null ? CorpseSprite(source, ant.CarriedCorpse) : null;
            }
            else if (ant.CorpsePiece >= 0 && ant.CarriedCount == 1)
            {
                corpseArt = CorpseSlice(CorpseArt(corpseAphid), ant.CorpsePiece, 1, ant.CorpsePieces, true);
            }
            // Peça do corpo do bicho-pau (REQ-138): a formiga leva a peça que arrancou, inteira e deitada sobre ela.
            Sprite stickArt = ant.StickPiece >= 0 && ant.CarriedCount > 0
                ? StickInsectRig.PieceSprite(_stickInsectArt, ant.StickPiece, ant.StickPieces)
                : null;
            // Pedaço de presa indo à rainha (REQ-233): o bloco recortado da lagarta (REQ-234); sem recorte, o pedaço genérico
            // da lagarta; as outras, quadrado na cor da criatura.
            PreyPiece preyPiece = ant.CarriedPrey;
            bool carrying = ant.CarriedCount > 0 || delivering || carryingEgg || carryingWater || wholeCorpse && corpseArt != null ||
                            preyPiece != null;
            if (visual.Carried.gameObject.activeSelf != carrying)
                visual.Carried.gameObject.SetActive(carrying);
            if (carrying && preyPiece != null)
            {
                Sprite block = PreyPieceSprite(preyPiece);
                Sprite genericChunk = PreyChunk(preyPiece.Kind);
                bool chunk = block != null || genericChunk != null;
                if (!chunk)
                    EnsurePixelSprite();
                visual.Carried.sprite = block != null ? block : chunk ? genericChunk : _pixelSprite;
                visual.Carried.flipX = block == null && chunk && visual.FlipX;
                visual.Carried.flipY = false;
                visual.Carried.transform.localScale = chunk ? Vector3.one : new Vector3(PreyPieceSize, PreyPieceSize, 1f);
                visual.Carried.color = chunk ? Color.white : PreyColor(preyPiece.Kind);
                Vector2 offset = topView ? _carriedOffsetTop : _carriedOffset;
                visual.Carried.transform.localPosition = new Vector3(visual.FlipX ? -offset.x : offset.x, offset.y + lift, 0f);
            }
            else if (carrying && stickArt != null)
            {
                visual.Carried.sprite = stickArt;
                visual.Carried.flipX = visual.FlipX;
                visual.Carried.flipY = false;
                visual.Carried.transform.localScale = Vector3.one;
                visual.Carried.color = Color.white;
                // O giro da peça é a ponta de trás: desloca meia peça para ela ficar centrada sobre a formiga.
                float half = stickArt.rect.width / stickArt.pixelsPerUnit * 0.5f;
                Vector2 offset = topView ? _carriedOffsetTop : _carriedOffset;
                float x = (visual.FlipX ? -offset.x : offset.x) + (visual.FlipX ? half : -half);
                visual.Carried.transform.localPosition = new Vector3(x, offset.y + lift, 0f);
            }
            else if (carrying && corpseArt != null)
            {
                visual.Carried.sprite = corpseArt;
                visual.Carried.flipX = visual.FlipX;
                visual.Carried.flipY = true; // de barriga para cima, como o corpo no chão
                visual.Carried.transform.localScale = Vector3.one;
                visual.Carried.color = fallen != null ? AntCorpseColor(fallen.Role) : CorpseColor(corpseAphid);
                Vector2 offset = wholeCorpse ? (topView ? _carriedCorpseOffsetTop : _carriedCorpseOffset)
                    : topView ? _carriedOffsetTop : _carriedOffset;
                visual.Carried.transform.localPosition = new Vector3(visual.FlipX ? -offset.x : offset.x, offset.y + lift, 0f);
                // O pedaço recém-tirado sai do corpo e sobe em arco até a boca, como o bloco.
                float pu = (time - visual.PickTime) / _pickSeconds;
                if (!wholeCorpse && pu >= 0f && pu < 1f)
                {
                    Vector3 mouth = visual.Carried.transform.position;
                    Vector3 from = origin + new Vector3(visual.PickFrom.x + 0.5f, visual.PickFrom.y + 0.5f, 0f);
                    float eased = pu * pu * (3f - 2f * pu);
                    visual.Carried.transform.position = Vector3.Lerp(from, mouth, eased) + new Vector3(0f, _pickArc * 4f * pu * (1f - pu), 0f);
                }
            }
            else if (carrying)
            {
                visual.Carried.flipY = false;
                // A cria vai na boca com a própria arte (ovo, larva ou pupa); sem arte, cai no pixel colorido.
                Sprite broodArt = null;
                if (carryingEgg && _broodView != null && _broodView.HasFrames && _brood != null
                    && _brood.TryGet(ant.EggId, out BroodRecord carriedBrood))
                    broodArt = _broodView.FrameOf(carriedBrood);
                bool block = broodArt == null && !carryingEgg && !delivering && !carryingWater && _carriedAsBlock;
                // Nutriente e água com a arte da paleta (etapa 9); sem ela, o quadrado tingido de antes.
                // Nutriente melhor da cozinha (REQ-118): sprite próprio, que pulsa na cor.
                bool rich = delivering && ant.RichLoad > 0 && _richNutrientSprite != null;
                Sprite item = broodArt == null && !carryingEgg
                    ? (rich ? _richNutrientSprite : delivering ? _nutrientSprite : carryingWater ? _waterSprite : OreSprite(ant.Carried))
                    : null;
                visual.Carried.sprite = broodArt != null ? broodArt
                    : item != null ? item
                    : block ? BlockSprite(ant.Carried, ant.CarriedShade, ant.CarriedFrom >= 0 ? ant.CarriedFrom % grid.Width : ant.X,
                                          ant.CarriedFrom >= 0 ? ant.CarriedFrom / grid.Width : ant.Y)
                    : _pixelSprite;
                visual.Carried.flipX = broodArt != null && visual.FlipX;
                visual.Carried.transform.localScale = broodArt != null
                    ? Vector3.one
                    : new Vector3(_carriedSize, _carriedSize, 1f);
                if (rich && item == _richNutrientSprite)
                    visual.Carried.color = Color.Lerp(_richNutrientDim, Color.white,
                        0.5f - 0.5f * Mathf.Cos(time * _richNutrientPulseRate * 2f * Mathf.PI));
                else if (broodArt != null || block || item != null)
                    visual.Carried.color = Color.white;
                else if (carryingEgg)
                    visual.Carried.color = _eggColor;
                else if (carryingWater)
                    visual.Carried.color = _waterColor;
                else
                    visual.Carried.color = delivering ? (Color)_nutrientColor : CellMaterials.ShadedColor(ant.Carried, ant.CarriedShade);
                Vector2 offset = broodArt != null ? _carriedBroodOffset : topView ? _carriedOffsetTop : _carriedOffset;
                visual.Carried.transform.localPosition = new Vector3(visual.FlipX ? -offset.x : offset.x, offset.y + lift, 0f);

                // Bloco recém-pego: sai da célula de onde foi tirado e sobe em arco até a boca, em vez de aparecer nela.
                float u = (time - visual.PickTime) / _pickSeconds;
                if (u >= 0f && u < 1f && broodArt == null)
                {
                    Vector3 mouth = visual.Carried.transform.position;
                    Vector3 from = origin + new Vector3(visual.PickFrom.x + 0.5f, visual.PickFrom.y + 0.5f, 0f);
                    float eased = u * u * (3f - 2f * u);
                    visual.Carried.transform.position = Vector3.Lerp(from, mouth, eased) + new Vector3(0f, _pickArc * 4f * u * (1f - u), 0f);
                }
            }

            // Rainha na diagonal: o quadro já vem girado 45°, então o corpo gira só o múltiplo de 90° que falta. O item
            // na boca foi posto pelo ângulo de verdade e fica onde está.
            if (diagonalTurn != 0f)
            {
                Transform carried = visual.Carried.transform;
                carried.GetPositionAndRotation(out Vector3 at, out Quaternion facing);
                visual.Transform.rotation = Quaternion.Euler(0f, 0f, visual.Angle + diagonalTurn);
                carried.SetPositionAndRotation(at, facing);
            }
        }

        bool QueenHasDiagonal => HasAll(_queenWalkDiagFrames) && HasAll(_queenTopDiagFrames);

        /// <summary>
        /// Giro que falta ao quadro de 45° da rainha para chegar ao ângulo dela: −45° (o quadro é o reto girado 45°
        /// anti-horário) ou +45° espelhada (o espelho inverte o giro do quadro). 0 = ângulo reto ou sem a arte diagonal.
        /// </summary>
        float DiagonalTurn(AntVisual visual)
        {
            if (!visual.IsQueen || !QueenHasDiagonal || Mathf.Abs(Mathf.Repeat(visual.Angle, 90f) - 45f) > 1f)
                return 0f;
            return visual.FlipX ? 45f : -45f;
        }

        /// <summary>
        /// Deslocamento procedural do corpo para o bloco (só visual), em células: golpe quando trabalha no alvo, avanço ao
        /// soltar a carga e cabeceio de quem cuida parada. Não gira o sprite (em ângulo que não é múltiplo de 45° o filtro de
        /// ponto apaga as patas de 1 pixel) e arredonda ao texel do sprite, para as patas não tremerem. Corre no tempo de
        /// jogo, então acompanha as rachaduras e a pausa.
        /// </summary>
        Vector2 SwingPose(AntVisual visual, Ant ant, bool working, bool moving, Vector2 heading, float time)
        {
            Vector2 swing = Vector2.zero;
            if (working && !moving)
            {
                float strike = Strike(Mathf.Repeat(time / _strikeSeconds + visual.Phase, 1f));
                Vector2 dir = heading.sqrMagnitude > 0.01f ? heading.normalized : new Vector2(ant.FacingX, 0f);
                swing = dir * (strike * _strikeLunge);
            }
            else
            {
                // Para a frente do corpo, onde quer que ele aponte (de lado espelhado ou de cima girado).
                Vector2 forward = Quaternion.Euler(0f, 0f, visual.Angle) * new Vector2(visual.FlipX ? -1f : 1f, 0f);
                if (!moving && IsCareState(ant.State))
                    swing = forward * (Mathf.Sin(Mathf.Repeat(time / _careNodSeconds + visual.Phase, 1f) * Mathf.PI) * 0.12f);
                float release = (time - visual.ReleaseTime) / _releaseSeconds;
                if (release >= 0f && release < 1f)
                    swing += forward * (Mathf.Sin(release * Mathf.PI) * 0.15f);
            }
            // Texel do sprite: 1/8 de célula nos adultos (a rainha, na escala 2, tem o mesmo texel em pixels de tela).
            const float texel = 1f / CellTileArt.TexelsPerCell;
            return new Vector2(Mathf.Round(swing.x / texel) * texel, Mathf.Round(swing.y / texel) * texel);
        }

        static bool IsCareState(AntState state) =>
            state == AntState.Tending || state == AntState.Gardening || state == AntState.TendingDew || state == AntState.TendingAphid ||
            state == AntState.TendingLeaves || state == AntState.TendingCorpse;

        /// <summary>Curva do golpe de 0 a 1: recua um pouco (negativo), bate (1) e volta a 0.</summary>
        static float Strike(float p)
        {
            const float wind = 0.35f;
            if (p < 0.55f)
                return -wind * Mathf.SmoothStep(0f, 1f, p / 0.55f);
            if (p < 0.7f)
                return Mathf.Lerp(-wind, 1f, Mathf.SmoothStep(0f, 1f, (p - 0.55f) / 0.15f));
            return Mathf.Lerp(1f, 0f, Mathf.SmoothStep(0f, 1f, (p - 0.7f) / 0.3f));
        }

        /// <summary>
        /// Camada do equipamento vestido (REQ-071): mesmo canvas e pivô do corpo, então basta herdar a rotação do pai e o espelho.
        /// O corpo não muda entre os quadros de caminhada, por isso uma camada por vista serve para todos.
        /// </summary>
        void UpdateEquipLayer(AntVisual visual, int slot, CellMaterial item, bool topView, AntRole role, float lift)
        {
            Sprite sprite = null;
            Sprite[] set = topView ? _equipTop : _equipWalk;
            int tier = Equipment.IsItem(item) ? Equipment.TierOf(item) : -1;
            if (tier >= 0 && set != null)
            {
                int index = slot * Equipment.Tiers + tier;
                if (index < set.Length)
                    sprite = set[index];
                Sprite[] own = RoleEquipSet(role, topView);
                if (own != null && index < own.Length && own[index] != null)
                    sprite = own[index];
            }

            SpriteRenderer layer = visual.Equip?[slot];
            if (sprite == null)
            {
                if (layer != null && layer.gameObject.activeSelf)
                    layer.gameObject.SetActive(false);
                return;
            }
            if (layer == null)
            {
                visual.Equip ??= new SpriteRenderer[3];
                var go = new GameObject("Equip" + slot);
                go.transform.SetParent(visual.Transform, false);
                layer = go.AddComponent<SpriteRenderer>();
                layer.sortingOrder = visual.Body.sortingOrder + 1;
                visual.Equip[slot] = layer;
            }
            if (!layer.gameObject.activeSelf)
                layer.gameObject.SetActive(true);
            layer.sprite = sprite;
            layer.flipX = visual.FlipX;
            layer.transform.localPosition = new Vector3(0f, lift, 0f);
        }

        Sprite[] RoleEquipSet(AntRole role, bool topView)
        {
            if (_roleEquip == null)
                return null;
            for (int i = 0; i < _roleEquip.Length; i++)
            {
                if (_roleEquip[i] != null && _roleEquip[i].Role == role)
                    return topView ? _roleEquip[i].Top : _roleEquip[i].Walk;
            }
            return null;
        }

        /// <summary>Sprite do minério, da barra ou do equipamento carregado (REQ-071), ou null se é outra coisa ou falta o sprite dele.</summary>
        Sprite OreSprite(CellMaterial carried)
        {
            if (CellMaterials.IsOre(carried))
            {
                int ore = (int)carried - (int)CellMaterial.CopperOre;
                return _oreSprites != null && ore < _oreSprites.Length ? _oreSprites[ore] : null;
            }
            EquipKind kind = Equipment.KindOf(carried);
            if (kind == EquipKind.None)
            {
                // A barra é a última da lista do equipamento (depois das 9 peças).
                int bar = Equipment.IsBar(carried) ? 3 * Equipment.Tiers + Equipment.TierOf(carried) : -1;
                return bar >= 0 && _equipItemSprites != null && bar < _equipItemSprites.Length ? _equipItemSprites[bar] : null;
            }
            int index = ((int)kind - 1) * Equipment.Tiers + Equipment.TierOf(carried);
            return _equipItemSprites != null && index < _equipItemSprites.Length ? _equipItemSprites[index] : null;
        }

        /// <summary>
        /// Patas sempre voltadas para a superfície: o "baixo" do sprite aponta para a soma dos vizinhos sólidos
        /// (piso, parede, teto ou quina, em degraus de 45°) e o espelhamento horizontal segue o sentido do passo
        /// ao longo dela. Sem um lado claro (túnel de 1 célula, queda), alinha o corpo ao passo.
        /// </summary>
        void UpdateOrientation(AntVisual visual, Vector2 ground, Vector2 heading, float deltaTime)
        {
            float target;
            if (ground.sqrMagnitude >= 0.5f)
            {
                target = SnapAngle(visual, Mathf.Atan2(ground.y, ground.x) * Mathf.Rad2Deg) + 90f;
                float radians = target * Mathf.Deg2Rad;
                float along = Vector2.Dot(heading, new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)));
                // Zona morta: passo perpendicular à superfície (ex.: cavando o piso) mantém o lado atual.
                if (along > 0.1f)
                    visual.FlipX = false;
                else if (along < -0.1f)
                    visual.FlipX = true;
            }
            else if (heading.sqrMagnitude > 0.01f)
            {
                target = SnapAngle(visual, Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg);
                // Indo para a esquerda: espelha em vez de ficar de cabeça para baixo.
                visual.FlipX = Mathf.Cos(target * Mathf.Deg2Rad) < -0.01f;
                if (visual.FlipX)
                    target -= 180f;
            }
            else
            {
                return;
            }

            // A rainha troca de ângulo de uma vez: nos ângulos do meio do giro as patas de 1 pixel somem.
            visual.Angle = visual.IsQueen || Mathf.Abs(Mathf.DeltaAngle(visual.Angle, target)) > 135f
                ? target
                : Mathf.MoveTowardsAngle(visual.Angle, target, _turnSpeed * deltaTime);
        }

        /// <summary>Vista de cima: o corpo aponta para o passo em qualquer direção (degraus de 45°), sem espelhar.</summary>
        void UpdateTopOrientation(AntVisual visual, Vector2 heading, float deltaTime)
        {
            if (visual.FlipX)
            {
                // Vindo da vista de lado espelhada: converte para o ângulo equivalente sem espelho.
                visual.Angle += 180f;
                visual.FlipX = false;
            }
            if (heading.sqrMagnitude <= 0.01f)
                return;
            float target = SnapAngle(visual, Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg);
            visual.Angle = visual.IsQueen ? target : Mathf.MoveTowardsAngle(visual.Angle, target, _turnSpeed * deltaTime);
        }

        static Vector2 GroundVector(PixelGrid grid, int x, int y)
        {
            Vector2 ground = Vector2.zero;
            for (int k = 0; k < 8; k++)
            {
                int dx = AntNavigation.Dx[k];
                int dy = AntNavigation.Dy[k];
                if (grid.IsSolid(x + dx, y + dy))
                    ground += new Vector2(dx, dy);
            }
            return ground;
        }

        /// <summary>Troca os quadros padrão pelos do papel, quando ele tem arte própria completa.</summary>
        /// <summary>Troca os quadros pelos do papel; <c>false</c> = o papel não tem arte própria na cena.</summary>
        bool ApplyRoleArt(AntRole role, ref Sprite[] walk, ref Sprite[] top, ref int[] walkLift)
        {
            if (_roleArt == null)
                return false;
            for (int i = 0; i < _roleArt.Length; i++)
            {
                RoleArt art = _roleArt[i];
                if (art == null || art.Role != role || art.Walk == null || art.Walk.Length == 0 || art.Walk[0] == null)
                    continue;
                walk = art.Walk;
                walkLift = art.WalkLift;
                if (art.Top != null && art.Top.Length > 0 && art.Top[0] != null)
                    top = art.Top;
                return true;
            }
            return false;
        }

        /// <summary>Cor principal da arte de cada papel (ícones do HUD), a mesma das variantes em Art/Ants/README.md.</summary>
        public static Color RoleColor(AntRole role)
        {
            switch (role)
            {
                case AntRole.Carrier: return new Color32(0x31, 0x8B, 0x39, 255);
                case AntRole.Cutter: return new Color32(0x1F, 0x9E, 0x8E, 255);
                case AntRole.Gardener: return new Color32(0xC2, 0x47, 0x7F, 255);
                case AntRole.Digger: return new Color32(0xD3, 0x63, 0x18, 255);
                case AntRole.Nurse: return new Color32(0x41, 0x9E, 0xC7, 255);
                case AntRole.Soldier: return new Color32(0x6F, 0x33, 0x9E, 255);
                case AntRole.Spitter: return new Color32(0xB3, 0xCF, 0x51, 255);
                case AntRole.Midden: return new Color32(0x7D, 0x76, 0x76, 255);
                case AntRole.Farmer: return new Color32(0x9E, 0x65, 0x34, 255);
                case AntRole.Smelter: return new Color32(0xC5, 0x83, 0x3E, 255);
                case AntRole.Smith: return new Color32(0x9A, 0x9A, 0xA8, 255);
                case AntRole.Cook: return new Color32(0xD9, 0x8C, 0x2B, 255);
                case AntRole.Medic: return new Color32(0xCF, 0xB6, 0x91, 255); // REQ-145: o creme da médica (Art/Ants/Medica)
                default: return new Color32(0x9E, 0x31, 0x1E, 255);
            }
        }

        static float Snap45(float degrees) => Mathf.Round(degrees / 45f) * 45f;

        /// <summary>
        /// Degraus de 45°. A rainha sem os quadros diagonais fica em degraus de 90°: girar a pixel art dela 45° com filtro
        /// de ponto apaga as patas (quadros sem pernas em quina e rampa). Com eles, a 45° ela usa o quadro desenhado
        /// (<see cref="DiagonalTurn"/>) e o sprite só gira múltiplos de 90°, que não perdem pixel.
        /// </summary>
        float SnapAngle(AntVisual visual, float degrees) =>
            visual.IsQueen && !QueenHasDiagonal ? Mathf.Round(degrees / 90f) * 90f : Snap45(degrees);

        AntVisual CreateVisual(string objectName, float scale, int sortingOrder)
        {
            var root = new GameObject(objectName);
            root.transform.SetParent(transform, false);
            root.transform.localScale = new Vector3(scale, scale, 1f);
            var body = root.AddComponent<SpriteRenderer>();
            body.sortingOrder = sortingOrder;

            var carriedGo = new GameObject("Carried");
            carriedGo.transform.SetParent(root.transform, false);
            carriedGo.transform.localScale = new Vector3(_carriedSize, _carriedSize, 1f);
            var carried = carriedGo.AddComponent<SpriteRenderer>();
            carried.sprite = _pixelSprite;
            carried.sortingOrder = sortingOrder + 2; // acima das camadas do equipamento (+1)
            carriedGo.SetActive(false);

            return new AntVisual { GameObject = root, Transform = root.transform, Body = body, Carried = carried, Scale = scale, Phase = Random.value };
        }

        /// <summary>Quadro do corpo morto (o primeiro da vista de cima, como no chão); null sem a arte na cena.</summary>
        Sprite CorpseArt(bool aphid)
        {
            if (aphid && HasAll(_aphidWalk))
                return HasAll(_aphidTop) ? _aphidTop[0] : _aphidWalk[0];
            return HasAll(_termiteTop) ? _termiteTop[0] : HasAll(_termiteWalk) ? _termiteWalk[0] : null;
        }

        Color CorpseColor(bool aphid) => aphid ? _termiteCorpseColor * _blackAphidColor : _termiteCorpseColor;

        /// <summary>Quadro do corpo de formiga: o primeiro da vista de cima do papel (sem arte própria, o da operária).</summary>
        Sprite AntCorpseArt(AntRole role)
        {
            Sprite[] walk = _walkFrames, top = _topFrames;
            int[] lift = null;
            ApplyRoleArt(role, ref walk, ref top, ref lift);
            return HasAll(top) ? top[0] : HasAll(walk) ? walk[0] : null;
        }

        /// <summary>Cor do corpo de formiga: a do corpo de cupim sobre o tom do papel (o mesmo tingimento de quem não tem arte própria).</summary>
        Color AntCorpseColor(AntRole role)
        {
            Sprite[] walk = _walkFrames, top = _topFrames;
            int[] lift = null;
            bool tinted = role != AntRole.Worker && !ApplyRoleArt(role, ref walk, ref top, ref lift);
            Color tint = tinted ? Color.Lerp(Color.white, RoleColor(role), _placeholderTint) : Color.white;
            return _termiteCorpseColor * tint;
        }

        /// <summary>O corpo sem as partes já tiradas: as fatias do sprite que sobraram, no mesmo lugar do corpo inteiro.</summary>
        Sprite CorpseSprite(Sprite source, Termite corpse)
        {
            int taken = corpse.PiecesTaken;
            return taken <= 0 || corpse.Pieces <= 0 ? source : CorpseSlice(source, taken, corpse.Pieces - taken, corpse.Pieces, false);
        }

        /// <summary>
        /// Fatias verticais do sprite do corpo: a parte desenhada (limites do sprite) cortada em <paramref name="total"/> faixas
        /// iguais, uma por parte do corpo; devolve as faixas de <paramref name="first"/> a <paramref name="first"/> +
        /// <paramref name="count"/> - 1. <paramref name="centered"/> = pivô no meio (o pedaço na boca); senão o pivô do sprite
        /// inteiro, para o que sobrou do corpo não sair do lugar. Montadas sob demanda e guardadas.
        /// </summary>
        Sprite CorpseSlice(Sprite source, int first, int count, int total, bool centered)
        {
            if (source == null || total <= 0 || source.packed)
                return source;
            first = Mathf.Clamp(first, 0, total - 1);
            count = Mathf.Clamp(count, 1, total - first);
            if (first == 0 && count == total && !centered)
                return source;
            var key = (source.GetInstanceID(), first, count, total, centered);
            if (_corpseSlices.TryGetValue(key, out Sprite slice))
                return slice;

            Rect rect = source.rect;
            float ppu = source.pixelsPerUnit;
            Vector2 pivot = source.pivot;
            RectInt drawn = OpaqueBounds(source);
            int x0 = drawn.xMin, x1 = drawn.xMax, y0 = drawn.yMin, y1 = drawn.yMax;
            float strip = (x1 - x0) / (float)total;
            int sx0 = x0 + Mathf.RoundToInt(strip * first);
            int sx1 = Mathf.Clamp(x0 + Mathf.RoundToInt(strip * (first + count)), sx0 + 1, x1);
            var area = new Rect(rect.x + sx0, rect.y + y0, sx1 - sx0, y1 - y0);
            Vector2 slicePivot = centered
                ? new Vector2(0.5f, 0.5f)
                : new Vector2((pivot.x - sx0) / area.width, (pivot.y - y0) / area.height);
            slice = Sprite.Create(source.texture, area, slicePivot, ppu, 0, SpriteMeshType.FullRect);
            slice.name = source.name + "_Slice";
            slice.hideFlags = HideFlags.DontSave;
            _corpseSlices[key] = slice;
            return slice;
        }

        readonly Dictionary<int, RectInt> _opaqueBounds = new Dictionary<int, RectInt>();

        /// <summary>
        /// Limites da parte desenhada do sprite (alfa &gt; 0), em pixels do retângulo dele. A textura importada não é legível
        /// e <c>Sprite.bounds</c> devolve o quadro inteiro (32 × 32 com o corpo em ~23 × 15): a leitura vem da GPU, uma vez por
        /// sprite. Sem conseguir ler, o quadro inteiro.
        /// </summary>
        RectInt OpaqueBounds(Sprite sprite)
        {
            if (_opaqueBounds.TryGetValue(sprite.GetInstanceID(), out RectInt bounds))
                return bounds;
            Rect rect = sprite.rect;
            int width = Mathf.RoundToInt(rect.width), height = Mathf.RoundToInt(rect.height);
            bounds = new RectInt(0, 0, width, height);
            Texture2D texture = sprite.texture;
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32,
                                                              RenderTextureReadWrite.Linear);
            var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(rect.x, rect.y, width, height), 0, 0, false);
                Color32[] pixels = copy.GetPixels32();
                int xMin = width, xMax = -1, yMin = height, yMax = -1;
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (pixels[y * width + x].a == 0)
                        continue;
                    xMin = Mathf.Min(xMin, x);
                    xMax = Mathf.Max(xMax, x);
                    yMin = Mathf.Min(yMin, y);
                    yMax = Mathf.Max(yMax, y);
                }
                if (xMax >= xMin)
                    bounds = new RectInt(xMin, yMin, xMax - xMin + 1, yMax - yMin + 1);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (Application.isPlaying)
                    Destroy(copy);
                else
                    DestroyImmediate(copy);
            }
            _opaqueBounds[sprite.GetInstanceID()] = bounds;
            return bounds;
        }

        void EnsurePixelSprite()
        {
            if (_pixelSprite != null)
                return;
            _pixelTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "AntCarriedPixel", filterMode = FilterMode.Point };
            _pixelTexture.SetPixel(0, 0, Color.white);
            _pixelTexture.Apply(false);
            _pixelSprite = Sprite.Create(_pixelTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            _pixelSprite.name = "AntCarriedPixel";
        }

        /// <summary>
        /// O bloco 16x16 da célula (<paramref name="cellX"/>, <paramref name="cellY"/>) como estava no terreno: o texel do
        /// atlas naquela posição vezes o tom (a mesma conta do shader, ver <see cref="TerrainTileAtlas"/>), e o contorno.
        /// O atlas repete a cada 8 células e o tom é agrupado em 16 faixas, então há no máximo 16 x 64 sprites por
        /// material, montados sob demanda.
        /// </summary>
        Sprite BlockSprite(CellMaterial material, byte shade, int cellX, int cellY)
        {
            const int cells = CellTileArt.TileCells;
            int ox = cellX & (cells - 1), oy = cellY & (cells - 1);
            byte band = (byte)(shade & 0xF0 | 0x08);
            int key = (((int)material * 16 + (shade >> 4)) * cells + ox) * cells + oy;
            if (_blockSprites.TryGetValue(key, out Sprite sprite))
                return sprite;

            const int size = CellTileArt.TexelsPerCell;
            Color cell = ((Color)CellMaterials.ShadedColor(material, band, _tileAtlas != null ? _tileToneStrength : 1f)).linear;
            var tone = new Vector3(1f, 1f, 1f);
            if (_tileAtlas != null)
            {
                Color reference = ((Color)_tileAtlas.Reference((int)material)).linear;
                tone = new Vector3(cell.r / Mathf.Max(reference.r, 0.0005f), cell.g / Mathf.Max(reference.g, 0.0005f),
                                   cell.b / Mathf.Max(reference.b, 0.0005f));
            }
            var pixels = new Color32[size * size];
            for (int ty = 0; ty < size; ty++)
            for (int tx = 0; tx < size; tx++)
            {
                Color texel = _tileAtlas != null
                    ? ((Color)_tileAtlas.Texel((int)material, ox * size + tx, oy * size + ty)).linear
                    : cell;
                // Contorno de 1 texel no preto da paleta, como o da terra e o dos sprites (experimento 8x8).
                if (tx == 0 || ty == 0 || tx == size - 1 || ty == size - 1)
                {
                    pixels[ty * size + tx] = CellTileArt.OutlineColor;
                    continue;
                }
                if (_tileAtlas != null)
                    texel = new Color(texel.r * tone.x, texel.g * tone.y, texel.b * tone.z);
                pixels[ty * size + tx] = new Color(texel.r, texel.g, texel.b, 1f).gamma;
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "AntCarriedBlock", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
            sprite.name = "AntCarriedBlock";
            _blockSprites[key] = sprite;
            return sprite;
        }

        void OnDestroy()
        {
            if (_pixelSprite != null)
                Destroy(_pixelSprite);
            if (_pixelTexture != null)
                Destroy(_pixelTexture);
            ClearBlockSprites();
            foreach (PreyPoseArt art in _preyPoseArt.Values)
                art?.Destroy();
            _preyPoseArt.Clear();
            // A textura das fatias é a do sprite importado: só o sprite é destruído.
            foreach (Sprite slice in _corpseSlices.Values)
                Destroy(slice);
            _corpseSlices.Clear();
        }

        void ClearBlockSprites()
        {
            foreach (Sprite sprite in _blockSprites.Values)
            {
                Destroy(sprite.texture);
                Destroy(sprite);
            }
            _blockSprites.Clear();
        }
    }
}
