using System.Collections.Generic;
using System.Linq;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Settings;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>Modo do pincel, para a cor do contorno desenhado na textura.</summary>
    public enum BrushTint
    {
        Dig,
        Build,
        QueenRoom,
        NutrientRoom,
        NurseryRoom,
        WasteRoom,
        /// <summary>O dedo não pinta: o contorno é só a mira.</summary>
        Finger,
        DewRoom,
        FoodStore,
        BlockStore,
        WaterStore,
        GlowMushroom,
        FarmRoom,
        SandStore,
        MushroomStore,
        LitterStore,
        NectarStore,
        OreStore,
        Smelter,
        Forge,
        Armory,
        Wardrobe,
        WasteLeaves,
        WasteDirt,
        WasteNutrient,
        Collect,
        SoldierPost,
        SpitterPost,
        Repair,
        /// <summary>Os cinco pincéis Fortificar (terra batida, pedra, placas de cobre, ferro e ouro) pintam a mesma cor.</summary>
        Fortify,
        FortifyStone,
        FortifyCopper,
        FortifyIron,
        FortifyGold,
        /// <summary>Escola (REQ-112).</summary>
        School,
        /// <summary>Depósito de nutrientes (REQ-115).</summary>
        NutrientStore,
        /// <summary>Cozinha (REQ-117).</summary>
        Kitchen,
        /// <summary>Área de resíduos de areia e água em terra fofa (REQ-120).</summary>
        WasteSoil,
        /// <summary>Hospital (REQ-142).</summary>
        Hospital,
        /// <summary>O chicote não pinta: o contorno é a área da chicotada.</summary>
        Whip,
    }

    /// <summary>
    /// Desenha grade, formigas e pincel numa textura (1 célula = 1 texel, filtro Point) que cobre só uma janela da
    /// grade em volta da vista da câmera, para o custo não crescer com o mundo. A janela é exibida por um
    /// SpriteRenderer filho (criado no Play) com 1 unidade de mundo por célula; o SpriteRenderer deste objeto
    /// fica só para o preview do mapa no Editor. A posição deste objeto é a origem do mapa (célula 0,0).
    /// Com <b>Tile Material</b> (shader <c>Incrementant/TerrainTiles</c>), cada célula aparece como um bloco de
    /// 16x16 texels com a textura do material (<see cref="CellTileArt"/>); a cor por célula continua vindo daqui.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed partial class AntFarmView : MonoBehaviour
    {
        [SerializeField] Color32 _skyTop = new Color32(120, 170, 215, 255);
        [SerializeField] Color32 _skyBottom = new Color32(190, 220, 235, 255);
        [SerializeField] Color32 _tunnelColor = new Color32(54, 37, 27, 255);
        [SerializeField] Color32 _markColor = new Color32(255, 196, 40, 255);
        [SerializeField, Range(0f, 1f)] float _markStrength = 0.45f;
        [Tooltip("Cor das marcas de construção (células vazias que as formigas vão preencher) e do pincel no modo construir.")]
        [SerializeField] Color32 _buildMarkColor = new Color32(70, 190, 255, 255);
        [Tooltip("Cor da marca de coleta da água (ferramenta Coletar) e do pincel Coletar. A planta marcada usa a marca comum.")]
        [SerializeField] Color32 _collectMarkColor = new Color32(120, 230, 110, 255);
        [Tooltip("Marca de trabalho que nenhuma formiga alcança (REQ-179; AntColony.IsUnreachableMark): pintada por cima da cor da marca, com a opção \"Destacar inalcançáveis\" ligada.")]
        [SerializeField] Color32 _unreachableColor = new Color32(200, 32, 32, 255);
        [SerializeField, Range(0f, 1f)] float _unreachableStrength = 0.8f;
        [Tooltip("Cor da marca do pincel Reparar (área onde as formigas levam areia aos blocos com dano) e do pincel.")]
        [SerializeField] Color32 _repairMarkColor = new Color32(240, 120, 70, 255);
        [Tooltip("Cor da marca do pincel Fortificar (REQ-104: paredes onde as formigas encaixam terra, pedra ou barra) e do pincel.")]
        [SerializeField] Color32 _fortifyMarkColor = new Color32(160, 130, 235, 255);
        [Tooltip("Parede fortificada sem Tile Atlas (REQ-104): cor misturada à da terra em cada etapa (terra batida, pedra, barra). Com atlas, a parede usa as linhas próprias (CellTileArt.FortifyRow).")]
        [SerializeField] Color32 _fortifyEarthColor = new Color32(84, 54, 32, 255);
        [SerializeField] Color32 _fortifyStoneColor = new Color32(132, 132, 140, 255);
        [SerializeField] Color32 _fortifyMetalColor = new Color32(205, 160, 80, 255);
        [SerializeField, Range(0f, 1f)] float _fortifyStrength = 0.55f;
        [Tooltip("Cor da sala da rainha pintada e do pincel no modo sala da rainha.")]
        [SerializeField] Color32 _queenRoomColor = new Color32(214, 96, 230, 255);
        [Tooltip("Força da tinta na sala em que a rainha fica; salas menores (ignoradas) e células ainda maciças ficam com metade.")]
        [SerializeField, Range(0f, 1f)] float _queenRoomStrength = 0.4f;
        [Tooltip("Cor da sala de nutrientes pintada (slots livres) e do pincel no modo sala de nutrientes.")]
        [SerializeField] Color32 _nutrientRoomColor = new Color32(120, 200, 90, 255);
        [SerializeField] Color32 _nurseryRoomColor = new Color32(240, 160, 190, 255);
        [Tooltip("Cor da área de resíduos pintada e do pincel no modo área de resíduos.")]
        [SerializeField] Color32 _wasteRoomColor = new Color32(170, 150, 90, 255);
        [Tooltip("Cor da área de resíduos no modo folhas em água (as outras: Waste Room Color = restos em folhas, Waste Dirt Color = terra em areia e água).")]
        [SerializeField] Color32 _wasteLeavesColor = new Color32(90, 170, 150, 255);
        [SerializeField] Color32 _wasteDirtColor = new Color32(190, 120, 70, 255);
        [Tooltip("Cor da sala de folhas em nutrientes (área de resíduos nesse modo) e do pincel dela.")]
        [SerializeField] Color32 _wasteNutrientColor = new Color32(150, 210, 80, 255);
        [Tooltip("Cor da área de areia e água em terra fofa (área de resíduos nesse modo) e do pincel dela.")]
        [SerializeField] Color32 _wasteSoilColor = new Color32(170, 140, 90, 255);
        [Tooltip("Cor da sala Gotas de Orvalho pintada e do pincel no modo sala Gotas de Orvalho.")]
        [SerializeField] Color32 _dewRoomColor = new Color32(90, 190, 230, 255);
        [Tooltip("Cor do depósito de alimentos pintado e do pincel no modo depósito de alimentos.")]
        [SerializeField] Color32 _foodStoreColor = new Color32(150, 210, 60, 255);
        [Tooltip("Cor do depósito de construção pintado e do pincel no modo depósito de construção.")]
        [SerializeField] Color32 _blockStoreColor = new Color32(220, 140, 70, 255);
        [Tooltip("Cor do depósito de água pintado e do pincel no modo depósito de água.")]
        [SerializeField] Color32 _waterStoreColor = new Color32(70, 120, 235, 255);
        [Tooltip("Cor do depósito de areia pintado e do pincel no modo depósito de areia.")]
        [SerializeField] Color32 _sandStoreColor = new Color32(230, 200, 110, 255);
        [Tooltip("Cor do depósito de cogumelos pintado e do pincel no modo depósito de cogumelos.")]
        [SerializeField] Color32 _mushroomStoreColor = new Color32(200, 150, 220, 255);
        [SerializeField] Color32 _litterStoreColor = new Color32(214, 135, 47, 255);
        [SerializeField] Color32 _nectarStoreColor = new Color32(244, 214, 80, 255);
        [SerializeField] Color32 _oreStoreColor = new Color32(160, 150, 170, 255);
        [SerializeField] Color32 _smelterColor = new Color32(230, 110, 50, 255);
        [SerializeField] Color32 _forgeColor = new Color32(200, 70, 60, 255);
        [SerializeField] Color32 _armoryColor = new Color32(150, 160, 190, 255);
        [SerializeField] Color32 _wardrobeColor = new Color32(120, 150, 200, 255);
        [SerializeField] Color32 _nutrientStoreColor = new Color32(214, 186, 70, 255);
        [Tooltip("Tinta da cozinha (REQ-117).")]
        [SerializeField] Color32 _kitchenColor = new Color32(204, 120, 72, 255);
        [Tooltip("Tinta do hospital (REQ-142).")]
        [SerializeField] Color32 _hospitalColor = new Color32(220, 96, 110, 255);
        [Tooltip("Cor da fazenda de pulgões pintada e do pincel no modo fazenda.")]
        [SerializeField] Color32 _farmRoomColor = new Color32(140, 200, 120, 255);
        [Tooltip("Cor da Escola pintada (REQ-112) e do pincel dela.")]
        [SerializeField] Color32 _schoolRoomColor = new Color32(176, 140, 214, 255);
        [Tooltip("Cor do posto de vigia do soldado pintado na superfície e do pincel dele.")]
        [SerializeField] Color32 _soldierPostColor = new Color32(206, 92, 70, 255);
        [Tooltip("Cor do posto de vigia da cuspideira pintado na superfície e do pincel dele.")]
        [SerializeField] Color32 _spitterPostColor = new Color32(184, 220, 64, 255);
        [Tooltip("Quanto o item guardado (depósitos e resíduos) mistura a cor dele com o fundo do túnel: 1 = a cor do material.")]
        [SerializeField, Range(0f, 1f)] float _storedStrength = 0.8f;
        [Tooltip("Força da tinta da sala de nutrientes; células ainda maciças ficam com metade.")]
        [SerializeField, Range(0f, 1f)] float _nutrientRoomStrength = 0.35f;
        [Tooltip("Cor do nutriente pronto que brotou de um canteiro (e carregado até a rainha, no fallback sem sprites).")]
        [SerializeField] Color32 _nutrientColor = new Color32(232, 214, 92, 255);
        [SerializeField] Color32 _antBody = new Color32(20, 12, 10, 255);
        [SerializeField] Color32 _antHead = new Color32(48, 26, 18, 255);
        [SerializeField] Color32 _brushColor = new Color32(255, 255, 255, 255);
        [SerializeField] Color32 _dumpMarkerColor = new Color32(255, 255, 255, 255);
        [Header("Luz")]
        [Tooltip("Nível de luz do lado de fora (acima do solo original), que entra pelas bocas do formigueiro (0 a 16; perde 1 por célula de túnel e Solid Light Cost por célula de terra).")]
        [SerializeField, Range(0, LightLevels)] int _outsideLight = LightLevels;
        [Tooltip("Níveis que a luz perde ao entrar numa célula de terra (no túnel perde 1).")]
        [SerializeField, Range(1, 8)] int _solidLightCost = 4;
        [Tooltip("Brilho mínimo do túnel longe da luz: a penumbra do formigueiro (0 = preto). A terra longe da luz fica sempre preta.")]
        [SerializeField, Range(0f, 0.5f)] float _interiorAmbient = 0.22f;
        [Tooltip("Brilho mínimo da parede rebocada de sala longe da luz: fica levemente visível na penumbra, para o jogador ver que ela não se quebra (0 = some no preto como a terra).")]
        [SerializeField, Range(0f, 1f)] float _liningReveal = 0.3f;
        [Tooltip("Nível de luz do cogumelo luminoso (0 a 16, o teto da regra de limite): espalha pela mesma regra da luz de fora, perdendo 1 por célula de túnel e Solid Light Cost por célula de terra.")]
        [SerializeField, Range(0, LightLevels)] int _glowMushroomLight = LightLevels;
        [Tooltip("Níveis que a luz do cogumelo perde ao entrar numa célula de terra (a de fora perde Solid Light Cost). Menor = a luz entra mais nas paredes.")]
        [SerializeField, Range(1, 8)] int _glowSolidLightCost = 4;
        [Tooltip("Multiplicador da cor do cogumelo luminoso no shader (acima de 1 = HDR): é o que o bloom do pós-processamento pega. Só com Tile Material.")]
        [SerializeField, Range(1f, 8f)] float _glowMushroomEmission = 2.5f;
        [Tooltip("Emissão do cogumelo luminoso de terra (o passageiro): mais fraca que a do cogumelo dos pulgões. Só com Tile Material.")]
        [SerializeField, Range(1f, 8f)] float _soilGlowEmission = 1.5f;
        [Tooltip("Cor do cogumelo luminoso: o cubo, a marca do pincel, o contorno do pincel e o tom da luz que sai dele.")]
        [SerializeField] Color32 _glowMushroomColor = new Color32(240, 214, 130, 255);
        [Tooltip("Quanto a cor do cogumelo tinge a luz em volta (0 = luz branca, 1 = multiplica a cor inteira, com o canal mais forte em 1 para não passar do branco e entrar no bloom). Só com Tile Material.")]
        [SerializeField, Range(0f, 1f)] float _glowColorStrength = 1f;
        [Header("Chuva")]
        [SerializeField] Color32 _lightDropColor = new Color32(225, 238, 252, 255);
        [SerializeField] Color32 _heavyDropColor = new Color32(205, 225, 250, 255);
        [SerializeField, Range(0f, 1f)] float _dropOpacity = 0.85f;
        [Tooltip("Comprimento do risco da gota, em múltiplos da queda por passo.")]
        [SerializeField, Range(1f, 4f)] float _dropStreak = 2f;
        [Tooltip("Quanto cada nível de umidade escurece a célula (terra molhada pela chuva leve).")]
        [SerializeField, Range(0f, 0.3f)] float _wetDarkening = 0.1f;
        [Header("Água")]
        [SerializeField] Color32 _waterColor = new Color32(44, 104, 196, 255);
        [Tooltip("Cor da linha de cima da água (superfície da poça).")]
        [SerializeField] Color32 _waterSurfaceColor = new Color32(120, 180, 235, 255);
        [SerializeField, Range(0f, 1f)] float _waterOpacity = 0.7f;
        [Tooltip("Arte da água (REQ-173): Art/Terrain/WaterArt.png, gerada por Art/Terrain/Source~/water_art.py (superfície em 8 quadros, corpo fundo e respingo da chuva). Com ela e o Tile Material, o shader desenha a água solta, a água guardada, os pingos e o respingo por texel; vazio: a cor chapada de antes.")]
        [SerializeField] Texture2D _waterArt;
        [Tooltip("Quadros por segundo da superfície da água (8 quadros fecham o ciclo da onda).")]
        [SerializeField, Range(1f, 16f)] float _waterFrameRate = 6f;
        [Tooltip("Texels por segundo que os riscos de luz da água funda andam para o lado.")]
        [SerializeField, Range(0f, 8f)] float _waterDrift = 1f;
        [Tooltip("Duração do respingo da chuva (3 quadros), em segundos.")]
        [SerializeField, Range(0.05f, 1f)] float _splashSeconds = 0.18f;
        [Header("Pulso da região (dedo em pedra ou minério)")]
        [Tooltip("Cor do pulso que cobre a região de pedra ou o veio de minério que o dedo não quebra.")]
        [SerializeField] Color32 _regionPulseColor = new Color32(255, 236, 190, 255);
        [Tooltip("Mistura máxima do pulso sobre o bloco (0 = invisível, 1 = cor chapada).")]
        [SerializeField, Range(0f, 1f)] float _regionPulseStrength = 0.55f;
        [Tooltip("Duração total do pulso, em segundos: pulsa e some.")]
        [SerializeField, Range(0.1f, 3f)] float _regionPulseSeconds = 0.9f;
        [Tooltip("Quantas vezes a região pulsa antes de sumir (1 com efeitos visuais reduzidos).")]
        [SerializeField, Range(1, 4)] int _regionPulseCount = 2;
        [Header("Tiles 16x16")]
        [Tooltip("Material com o shader Incrementant/TerrainTiles. Vazio: 1 célula = 1 texel liso, como antes.")]
        [SerializeField] Material _tileMaterial;
        [Tooltip("Atlas RGB desenhado: 128 x 128 por linha, empilhadas de baixo para cima na ordem de CellMaterial, com a parede de fundo do túnel por último; Read/Write ligado. Vazio: gerado por código (CellTileArt).")]
        [SerializeField] Texture2D _tileAtlas;
        [SerializeField, Range(0f, 2f)] float _tileDetail = 1f;
        [Tooltip("Quanto do tom de cada célula (variação de cor por posição) passa por cima do atlas: 1 = o tom inteiro, 0 = só a arte do atlas.")]
        [SerializeField, Range(0f, 1f)] float _tileToneStrength = 0.5f;
        [Tooltip("Grama que passa do topo do bloco de grama para a célula vazia de cima, só no desenho: 1 célula de altura, largura repetida no x do mundo, alpha = folha. Vazio: sem transbordo.")]
        [SerializeField] Texture2D _grassOverhang;
        [Tooltip("Minério guardado ou solto desenhado com o sprite da boca da formiga (Art/Ants/Item_CopperOre, Item_IronOre e Item_GoldOre, nesta ordem, 8 x 8, sem compressão). Vazio ou incompleto: a arte da linha do atlas, como os outros itens.")]
        [SerializeField] Sprite[] _oreItemSprites = new Sprite[0];
        [Tooltip("Ferramenta, arma e armadura guardadas ou soltas com o sprite da boca da formiga (Art/Ants/Item_<Metal><Tipo>), 9 de 8 x 8 sem compressão: ferramenta, arma, armadura, cada uma em cobre, ferro e ouro; mais 3 barras (Item_<Metal>Bar) no fim, opcionais. Vazio ou incompleto: a arte da linha do atlas.")]
        [SerializeField] Sprite[] _equipItemSprites = new Sprite[0];
        [Tooltip("Nutriente pronto no formigueiro desenhado com a bolinha da boca da formiga (Art/Ants/Item_Nutrient, 8 x 8, sem compressão), sobre o fundo do túnel. Vazio: o quadrado na cor de Nutrient Color.")]
        [SerializeField] Sprite _nutrientItemSprite;
        [Tooltip("Nutriente melhor da cozinha (REQ-118) no formigueiro: Art/Ants/Item_RichNutrient, 8 x 8, sem compressão. Vazio: igual ao comum.")]
        [SerializeField] Sprite _richNutrientItemSprite;
        [Tooltip("Emissão máxima do nutriente melhor (HDR, para o bloom): o brilho vai de 1 a este valor e volta.")]
        [SerializeField, Range(1f, 8f)] float _richNutrientEmission = 2.5f;
        [Tooltip("Pulsos por segundo do brilho do nutriente melhor.")]
        [SerializeField, Range(0.1f, 4f)] float _richNutrientPulseRate = 0.8f;
        [Tooltip("Depuração: pinta cada célula pela distância com sinal até a borda terra/vazio (quente = terra, frio = vazio, claro = perto da borda). Só com Tile Material.")]
        [SerializeField] bool _debugSignedDistance;

        /// <summary>A janela cresce em passos deste tamanho, para não recriar a textura a cada mudança de zoom.</summary>
        const int WindowStep = 16;

        /// <summary>
        /// Alcance da distância com sinal até a borda terra/vazio, em células (distância de xadrez): de 1 a este valor dentro
        /// da terra, de -1 a -este valor no vazio; o valor do alcance vale "este ou mais longe". Fica bem abaixo do bloco
        /// (<see cref="PixelGrid.ChunkSize"/>), para a versão do bloco e dos 8 vizinhos bastar para saber quando refazer.
        /// </summary>
        public const int SignedDistanceRange = 4;
        /// <summary>Valor gravado no canal G da textura de materiais para a distância 0: o canal guarda 128 + distância.</summary>
        public const byte SignedDistanceZero = 128;
        /// <summary>
        /// Somado ao canal G quando a célula fica numa fronteira entre famílias de junção diferentes (<see cref="MergeFamily"/>):
        /// o shader só mistura as texturas dos dois materiais nessas células, para o miolo não pagar a consulta às vizinhas.
        /// </summary>
        public const byte MergeFlag = 64;

        /// <summary>Distância com sinal gravada num byte do canal G, sem a marca de junção (<see cref="MergeFlag"/>).</summary>
        public static int SignedDistanceOf(byte g) => (g >= SignedDistanceZero + MergeFlag / 2 ? g - MergeFlag : g) - SignedDistanceZero;

        /// <summary>
        /// Família de junção do material, a mesma do shader (<c>MergeFamily</c> em TerrainTiles): 0 terra e terra mole, 1 grama
        /// serapilheira e terra adubada (as três cobrem o chão), 2 terra despejada (solta e compactada), 3 areia (solta e compactada), 4 pedra e minérios; -1 não mistura com as vizinhas.
        /// </summary>
        public static int MergeFamily(CellMaterial material)
        {
            switch (material)
            {
                case CellMaterial.Dirt:
                case CellMaterial.Mud:
                    return 0;
                case CellMaterial.Grass:
                case CellMaterial.Litter:
                case CellMaterial.Compost:
                    return 1;
                case CellMaterial.Spoil:
                case CellMaterial.PackedSpoil:
                    return 2;
                case CellMaterial.Sand:
                case CellMaterial.PackedSand:
                    return 3;
                case CellMaterial.Rock:
                case CellMaterial.CopperOre:
                case CellMaterial.IronOre:
                case CellMaterial.GoldOre:
                    return 4;
                default:
                    return -1;
            }
        }

        /// <summary>A célula e alguma das 4 vizinhas são de famílias de junção diferentes (as duas misturáveis).</summary>
        static bool IsMergeBoundary(PixelGrid grid, int x, int y)
        {
            int family = MergeFamily(grid.Get(x, y));
            if (family < 0)
                return false;
            return Differs(x + 1, y) || Differs(x - 1, y) || Differs(x, y + 1) || Differs(x, y - 1);

            bool Differs(int nx, int ny)
            {
                int other = MergeFamily(grid.Get(nx, ny));
                return other >= 0 && other != family;
            }
        }
        /// <summary>Bytes por célula na textura de materiais (RGBA32) e no cache: material, distância com sinal, luz e "sem luz".</summary>
        public const int TileBytes = 4;

        SpriteRenderer _windowRenderer;
        Texture2D _texture;
        Sprite _sprite;
        Color32[] _pixels;
        // Tiles: TileBytes por célula da janela (R = material, CellTileArt.SkyId = céu; G = 128 + distância com sinal até
        // a borda, + MergeFlag na fronteira entre materiais que se misturam; B = luz; A = 255 quando a cor já vem iluminada
        // da CPU) e o material instanciado do shader.
        Texture2D _materialTexture;
        byte[] _materialIds;
        // Item guardado de cada célula da janela para o shader (RGBA32, ItemBytes por célula), pedido de 2026-10-23: o item é
        // desenhado com a arte do atlas sobre o fundo, em vez de tingir a célula com a cor chapada. R: linha do atlas + 1, 0 =
        // nenhum; na célula sólida, o estágio da rachadura (REQ-072). G: quanto da altura da célula a pilha ocupa (0..255 =
        // 0..1, preenchimento vertical do REQ-072). B: água da célula (REQ-173, ShaderWater). A: pingo ou respingo da chuva
        // deste frame (WaterFx), escrito direto na janela por DrawDrops.
        Texture2D _itemTexture;
        byte[] _itemIds;
        // Sprites dos itens com arte própria, lado a lado (_ItemSprites no shader), e quantos há (0 = nenhum, os itens usam o atlas).
        Texture2D _itemSprites;
        int _itemSpriteCount;
        // Quantos dos sprites são de itens guardados (minério, equipamento, barra); o do nutriente vem depois, em _nutrientSpriteIndex (-1 sem ele).
        int _storedSpriteCount;
        int _nutrientSpriteIndex = -1;
        // O do nutriente melhor vem logo depois (-1 sem ele: desenhado como o comum).
        int _richNutrientSpriteIndex = -1;
        // Máscaras da rachadura dos blocos golpeados (_CrackSprites no shader, CrackArt), REQ-072.
        Texture2D _crackSprites;
        /// <summary>Valor de _CellItems a partir do qual o item é um sprite de _ItemSprites (o mesmo ItemSpriteBase do shader).</summary>
        public const int ItemSpriteBase = 200;
        /// <summary>Bytes por célula na textura de itens (RGBA32) e no cache: item, altura da pilha, água e efeito da chuva.</summary>
        public const int ItemBytes = 4;
        /// <summary>Canal B da textura de itens (REQ-173): tipo da água da célula; + <see cref="WaterCollectFlag"/> com marca de coleta.</summary>
        public const byte WaterNone = 0, WaterDeep = 1, WaterSurface = 2, WaterStored = 3, WaterCollectFlag = 4;

        /// <summary>No lugar de <see cref="WaterCollectFlag"/>: a marca da água é inalcançável (REQ-179), o shader pinta de vermelho.</summary>
        public const byte WaterUnreachableFlag = 8;
        /// <summary>Canal A da textura de itens: cabeça do pingo, rastro do pingo e os 3 quadros do respingo (3, 4, 5).</summary>
        public const byte FxNone = 0, FxRainHead = 1, FxRainTail = 2, FxSplash = 3;
        // Respingos da chuva em curso: célula e hora (Time.time) em que a gota parou.
        readonly List<(Vector2Int cell, float start)> _splashes = new List<(Vector2Int, float)>();
        const int SplashCapacity = 256;
        Material _tileInstance;
        TerrainTileAtlas _atlas;
        static readonly int WindowOriginId = Shader.PropertyToID("_WindowOrigin");
        static readonly int CellMaterialsId = Shader.PropertyToID("_CellMaterials");
        static readonly int CellItemsId = Shader.PropertyToID("_CellItems");
        static readonly int DebugSignedDistanceId = Shader.PropertyToID("_DebugSignedDistance");
        static readonly int InteriorAmbientId = Shader.PropertyToID("_InteriorAmbient");
        static readonly int GlowMaterialId = Shader.PropertyToID("_GlowMaterialId");
        static readonly int GlowEmissionId = Shader.PropertyToID("_GlowEmission");
        static readonly int SoilGlowIdId = Shader.PropertyToID("_SoilGlowId");
        static readonly int SoilGlowEmissionId = Shader.PropertyToID("_SoilGlowEmission");
        static readonly int PulseEmissionId = Shader.PropertyToID("_PulseEmission");
        static readonly int PulseRateId = Shader.PropertyToID("_PulseRate");
        static readonly int GlowLightTintId = Shader.PropertyToID("_GlowLightTint");
        static readonly int WaterOpacityId = Shader.PropertyToID("_WaterOpacity");
        static readonly int WaterFrameRateId = Shader.PropertyToID("_WaterFrameRate");
        static readonly int WaterDriftId = Shader.PropertyToID("_WaterDrift");
        static readonly int RainOpacityId = Shader.PropertyToID("_RainOpacity");
        static readonly int CollectMarkColorId = Shader.PropertyToID("_CollectMarkColor");
        static readonly int MarkStrengthId = Shader.PropertyToID("_MarkStrength");
        static readonly int UnreachableColorId = Shader.PropertyToID("_UnreachableColor");
        static readonly int UnreachableStrengthId = Shader.PropertyToID("_UnreachableStrength");
        Color32[] _skyRows;
        int _width;
        int _height;
        int _originX;
        int _originY;
        bool _plantsAsSprites;
        // Distância com sinal: célula sólida para a borda (ver IsEdgeOpen) e tabela de área somada delas, no bloco com folga.
        bool[] _edgeSolid;
        int[] _solidSum;
        // Cache de cor (e, com tiles, dos TileBytes da textura) de cada célula da grade inteira. Só os blocos cuja versão visual
        // mudou (PixelGrid.GetChunkRenderVersion, ou um vizinho por causa da luz) são redesenhados; a janela é cópia do cache.
        PixelGrid _cachedGrid;
        bool _cachedHasColony;
        Color32[] _cellColors;
        byte[] _cellTiles;
        // Item que o shader desenha em cada célula da grade, 2 bytes por célula (ver _itemIds).
        byte[] _cellItems;
        // Luz de cada célula no último desenho do bloco dela (só muda com a forma do terreno e com as fontes, que sobem a
        // versão do bloco: PixelGrid.DirtyShape).
        byte[] _cellLight;
        // A luz da célula veio de um cogumelo luminoso (no último desenho do bloco dela), para o canal A da textura.
        bool[] _cellGlowLight;
        int[] _drawnVersion;
        long _renderLogSeen;
        // Valor de ShowRooms com que o cache foi desenhado: mudou, refaz tudo.
        bool _drawnRooms = true;

        /// <summary>
        /// Desenha a pintura das salas e depósitos (opção "Mostrar ambientes"). Desligada, as salas continuam valendo, só não
        /// aparecem; as marcas de cavar e de obra seguem visíveis.
        /// </summary>
        public bool ShowRooms { get; set; } = true;

        /// <summary>Pinta de vermelho as marcas de trabalho que nenhuma formiga alcança (REQ-179, opção "Destacar inalcançáveis").</summary>
        public bool ShowUnreachable { get; set; } = true;

        // Estado do vermelho no cache: a opção e a AntColony.UnreachableVersion com que as células foram desenhadas, e as células
        // pintadas (índices da grade), refeitas quando a versão ou a opção muda.
        bool _drawnUnreachable = true;
        int _drawnUnreachableVersion = -1;
        readonly List<int> _unreachableDrawn = new List<int>();

        /// <summary>Blocos redesenhados no último <see cref="Render"/> e blocos da janela (diagnóstico do painel F11).</summary>
        public int LastRedrawnChunks { get; private set; }
        public int LastWindowChunks { get; private set; }
        public int LastRedrawnCells { get; private set; }
        public Vector2Int LastWindowSize => new Vector2Int(_width, _height);

        /// <param name="transparentSky">Deixa o céu transparente, para um cenário desenhado atrás (SurfaceSceneryView) aparecer.</param>
        /// <param name="skyBaseY">Linha onde o gradiente do céu começa (cor de baixo); o topo da grade tem a cor de cima.</param>
        /// <param name="plantsAsSprites">As plantas colhíveis são desenhadas à parte, com sprites: as células delas ficam como céu.</param>
        public void Initialize(PixelGrid grid, bool transparentSky = false, int skyBaseY = 0, bool plantsAsSprites = false)
        {
            _plantsAsSprites = plantsAsSprites;
            if (_windowRenderer == null)
            {
                var own = GetComponent<SpriteRenderer>();
                var go = new GameObject("TerrainWindow") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                _windowRenderer = go.AddComponent<SpriteRenderer>();
                _windowRenderer.sortingLayerID = own.sortingLayerID;
                _windowRenderer.sortingOrder = own.sortingOrder;
                _windowRenderer.sharedMaterial = CreateTileMaterial() ?? own.sharedMaterial;
                // O sprite próprio é só o preview do Editor (PNG do modo Image); no Play quem desenha é a janela.
                own.enabled = false;
            }

            int top = grid.Height - 1;
            _skyRows = new Color32[grid.Height];
            for (int y = 0; y < grid.Height; y++)
                _skyRows[y] = transparentSky
                    ? new Color32(0, 0, 0, 0)
                    : Color32.Lerp(_skyBottom, _skyTop, Mathf.Clamp01((y - skyBaseY) / (float)Mathf.Max(1, top - skyBaseY)));
        }

        /// <summary>Tiles ligados: instância do material com o atlas e os parâmetros; null sem Tile Material.</summary>
        Material CreateTileMaterial()
        {
            if (_tileMaterial == null)
                return null;
            _atlas = TerrainTileAtlas.Create(_tileAtlas, TileReferences(), this);
            _tileInstance = new Material(_tileMaterial) { name = "TerrainTiles (instância)", hideFlags = HideFlags.DontSave };
            _tileInstance.SetTexture("_TileAtlas", _atlas.Texture);
            _tileInstance.SetTexture("_MaterialColors", _atlas.Colors);
            _tileInstance.SetFloat("_TileCount", CellTileArt.RowCount);
            _tileInstance.SetFloat("_BackTileId", CellTileArt.BackgroundRow);
            _tileInstance.SetFloat("_TileSize", CellTileArt.TileSize);
            _tileInstance.SetFloat("_TexelsPerCell", CellTileArt.TexelsPerCell);
            _tileInstance.SetFloat("_DetailStrength", _tileDetail);
            if (_grassOverhang != null)
            {
                _tileInstance.SetTexture("_OverhangTex", _grassOverhang);
                _tileInstance.SetFloat("_OverhangSize", _grassOverhang.width);
            }
            _tileInstance.SetFloat("_OverhangMaterialId", _grassOverhang != null ? (float)CellMaterial.Grass : -1f);
            _itemSpriteCount = BuildItemSprites();
            if (_itemSpriteCount > 0)
                _tileInstance.SetTexture("_ItemSprites", _itemSprites);
            _tileInstance.SetFloat("_ItemSpriteCount", _itemSpriteCount);
            // Brilho pulsante do nutriente melhor (REQ-118): só esse sprite, no próprio shader (_Time), sem custo na CPU.
            _tileInstance.SetFloat("_PulseSprite", _richNutrientSpriteIndex);
            if (_crackSprites == null)
                _crackSprites = CrackArt.CreateTexture();
            _tileInstance.SetTexture("_CrackSprites", _crackSprites);
            _tileInstance.SetFloat("_CrackStageCount", CrackArt.StageCount);
            if (_waterArt != null)
                _tileInstance.SetTexture("_WaterArt", _waterArt);
            _tileInstance.SetFloat("_WaterEnabled", _waterArt != null ? 1f : 0f);
            return _tileInstance;
        }

        /// <summary>
        /// Junta os sprites dos minérios numa textura só, lado a lado, copiando na GPU (os PNGs não precisam de Read/Write).
        /// Devolve quantos entraram: 0 se faltar algum, se um não for 8 x 8 RGBA32 sem compressão ou se a plataforma não copia
        /// textura; aí o minério segue com a arte do atlas.
        /// </summary>
        int BuildItemSprites()
        {
            if (_itemSprites != null)
                Destroy(_itemSprites);
            _itemSprites = null;
            _storedSpriteCount = 0;
            _nutrientSpriteIndex = -1;
            _richNutrientSpriteIndex = -1;
            int size = CellTileArt.TexelsPerCell;
            if (SystemInfo.copyTextureSupport == UnityEngine.Rendering.CopyTextureSupport.None)
                return 0;
            // Minérios (índices 0 a 2) e, se completos, os equipamentos (3 a 11): o índice do sprite é o do item em ItemSpriteIndex.
            Sprite[] sprites = JoinItemSprites(size) ?? new Sprite[0];
            _storedSpriteCount = sprites.Length;
            // O nutriente pronto (bolinha) entra no fim, à parte dos itens guardados: funciona mesmo sem os minérios.
            if (_nutrientItemSprite != null && ItemSpritesValid(new[] { _nutrientItemSprite }, 1, size, "Nutrient Item Sprite", "Item_Nutrient"))
            {
                _nutrientSpriteIndex = sprites.Length;
                sprites = sprites.Append(_nutrientItemSprite).ToArray();
                if (_richNutrientItemSprite != null && ItemSpritesValid(new[] { _richNutrientItemSprite }, 1, size, "Rich Nutrient Item Sprite", "Item_RichNutrient"))
                {
                    _richNutrientSpriteIndex = sprites.Length;
                    sprites = sprites.Append(_richNutrientItemSprite).ToArray();
                }
            }
            int count = sprites.Length;
            if (count == 0)
                return 0;
            _itemSprites = new Texture2D(size * count, size, TextureFormat.RGBA32, false)
            {
                name = "AntFarmItemSprites",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            _itemSprites.Apply(false);
            for (int i = 0; i < count; i++)
            {
                Rect rect = sprites[i].rect;
                Graphics.CopyTexture(sprites[i].texture, 0, 0, (int)rect.x, (int)rect.y, size, size, _itemSprites, 0, 0, i * size, 0);
            }
            return count;
        }

        const int OreCount = (int)CellMaterial.GoldOre - (int)CellMaterial.CopperOre + 1;
        const int EquipCount = 3 * Equipment.Tiers;
        const int BarCount = Equipment.Tiers;

        /// <summary>
        /// Os sprites que entram na textura: os minérios e, se os 9 equipamentos também estão certos, eles em seguida. Sem os
        /// minérios certos, nenhum (o minério segue com o atlas); sem os equipamentos, só os minérios.
        /// </summary>
        Sprite[] JoinItemSprites(int size)
        {
            if (!ItemSpritesValid(_oreItemSprites, OreCount, size, "Ore Item Sprites", "Item_*Ore"))
                return null;
            if (!ItemSpritesValid(_equipItemSprites, EquipCount, size, "Equip Item Sprites", "Item_<Metal><Tipo>"))
                return _oreItemSprites.Take(OreCount).ToArray();
            IEnumerable<Sprite> joined = _oreItemSprites.Take(OreCount).Concat(_equipItemSprites.Take(EquipCount));
            // As barras vêm depois do equipamento e são opcionais (lista antiga de 9 segue valendo).
            if (_equipItemSprites.Length >= EquipCount + BarCount && ItemSpritesValid(_equipItemSprites.Skip(EquipCount).ToArray(), BarCount, size, "Equip Item Sprites (barras)", "Item_<Metal>Bar"))
                joined = joined.Concat(_equipItemSprites.Skip(EquipCount).Take(BarCount));
            return joined.ToArray();
        }

        bool ItemSpritesValid(Sprite[] list, int count, int size, string field, string files)
        {
            if (list == null || list.Length < count)
                return false;
            for (int i = 0; i < count; i++)
            {
                Sprite sprite = list[i];
                if (sprite == null || sprite.texture.format != TextureFormat.RGBA32 || (int)sprite.rect.width != size || (int)sprite.rect.height != size)
                {
                    if (list.Length > 0)
                        Debug.LogWarning($"{name}: {field}[{i}] precisa ser um sprite {size} x {size} RGBA32 sem compressão (Art/Ants/{files}); esses itens ficam com a arte do atlas.", this);
                    return false;
                }
            }
            return true;
        }

        /// <summary>Índice do item em <c>_ItemSprites</c>: minério 0 a 2, ferramenta, arma e armadura (cobre, ferro, ouro) 3 a 11, barra 12 a 14; -1 sem sprite.</summary>
        public static int ItemSpriteIndex(CellMaterial material)
        {
            if (Equipment.IsBar(material))
                return OreCount + EquipCount + Equipment.TierOf(material);
            if (CellMaterials.IsOre(material))
                return (int)material - (int)CellMaterial.CopperOre;
            EquipKind kind = Equipment.KindOf(material);
            return kind == EquipKind.None ? -1 : OreCount + ((int)kind - 1) * Equipment.Tiers + Equipment.TierOf(material);
        }

        /// <summary>Atlas do terreno em uso (null sem Tile Material): o bloco carregado lê o mesmo.</summary>
        public TerrainTileAtlas TileAtlas => _atlas;

        /// <summary>Força do tom da célula sobre o atlas (<see cref="CellMaterials.ShadedColor(CellMaterial, byte, float)"/>).</summary>
        public float TileToneStrength => _tileToneStrength;

        /// <summary>
        /// Cor de referência de cada linha do atlas: a que <see cref="ComputeCell"/> grava numa célula do material sem tom
        /// nem marca (o cogumelo usa a própria cor; a parede de fundo, a do túnel). Salas construídas (REQ-058, ainda sem
        /// lógica): o bloco é terra posta pelas formigas, então usa a cor da terra; o fundo da sala, a do túnel.
        /// </summary>
        Color32[] TileReferences()
        {
            var references = new Color32[CellTileArt.RowCount];
            for (int row = 0; row < CellTileArt.MaterialCount; row++)
                references[row] = CellMaterials.BaseColor((CellMaterial)row);
            references[(int)CellMaterial.Empty] = _tunnelColor;
            references[(int)CellMaterial.GlowMushroom] = _glowMushroomColor;
            // O cogumelo de terra grava a cor do cogumelo na célula (só a linha do atlas muda): referência igual, tom neutro.
            references[CellTileArt.SoilGlowRow] = _glowMushroomColor;
            references[CellTileArt.BackgroundRow] = _tunnelColor;
            for (byte value = 1; value <= Fortification.MaxValue; value++)
                references[CellTileArt.FortifyRow(value)] = CellMaterials.BaseColor(CellTileArt.FortifyReference(value));
            for (int style = 0; style < CellTileArt.RoomStyleCount; style++)
            {
                references[CellTileArt.RoomBlockRow((RoomStyle)style)] = CellMaterials.BaseColor(CellMaterial.Dirt);
                references[CellTileArt.RoomBackRow((RoomStyle)style)] = _tunnelColor;
            }
            return references;
        }

        /// <summary>Recorte da grade (em células) que cobre <paramref name="view"/> (retângulo local ao mapa) com folga.</summary>
        public static RectInt WindowFor(Rect view, PixelGrid grid)
        {
            int width = Mathf.Min(grid.Width, RoundUp(Mathf.CeilToInt(view.width) + 2, WindowStep));
            int height = Mathf.Min(grid.Height, RoundUp(Mathf.CeilToInt(view.height) + 2, WindowStep));
            int x = Mathf.Clamp(Mathf.FloorToInt(view.center.x - width * 0.5f), 0, grid.Width - width);
            int y = Mathf.Clamp(Mathf.FloorToInt(view.center.y - height * 0.5f), 0, grid.Height - height);
            return new RectInt(x, y, width, height);
        }

        static int RoundUp(int value, int step) => (value + step - 1) / step * step;

        /// <param name="window">Recorte da grade a desenhar (ver <see cref="WindowFor"/>).</param>
        /// <param name="drawAnts">Desenha as formigas na textura (fallback de 3 pixels quando não há AntSwarmView).</param>
        /// <param name="drops">Gotas de chuva em queda (opcional).</param>
        /// <param name="brush">Modo do pincel, só para a cor do contorno.</param>
        /// <param name="colony">Colônia, para destacar a sala em que a rainha fica e desenhar a rainha no fallback (opcional).</param>
        public void Render(PixelGrid grid, IReadOnlyList<Ant> ants, IReadOnlyList<Vector2Int> dumpStrips, Vector2Int brushCell, int brushRadius,
                           bool showBrush, bool drawAnts, RectInt window, IReadOnlyList<RainDrop> drops = null,
                           BrushTint brush = BrushTint.Dig, AntColony colony = null)
        {
            if (_windowRenderer == null || _skyRows.Length != grid.Height)
                Initialize(grid);
            if (_texture == null || window.width != _width || window.height != _height)
                CreateTexture(window.width, window.height);
            _originX = window.x;
            _originY = window.y;
            _windowRenderer.transform.localPosition = new Vector3(_originX, _originY, 0f);
            if (_tileInstance != null)
            {
                _tileInstance.SetVector(WindowOriginId, new Vector4(_originX, _originY, _width, _height));
                _tileInstance.SetFloat(DebugSignedDistanceId, _debugSignedDistance ? 1f : 0f);
                _tileInstance.SetFloat(InteriorAmbientId, _interiorAmbient);
                _tileInstance.SetFloat(GlowMaterialId, (float)CellMaterial.GlowMushroom);
                _tileInstance.SetFloat(GlowEmissionId, _glowMushroomEmission);
                _tileInstance.SetFloat(SoilGlowIdId, CellTileArt.SoilGlowRow);
                _tileInstance.SetFloat(SoilGlowEmissionId, _soilGlowEmission);
                _tileInstance.SetFloat(PulseEmissionId, _richNutrientEmission);
                _tileInstance.SetFloat(PulseRateId, _richNutrientPulseRate);
                _tileInstance.SetColor(GlowLightTintId, GlowLightTint());
                _tileInstance.SetFloat(WaterOpacityId, _waterOpacity);
                _tileInstance.SetFloat(WaterFrameRateId, _waterFrameRate);
                _tileInstance.SetFloat(WaterDriftId, _waterDrift);
                _tileInstance.SetFloat(RainOpacityId, _dropOpacity);
                _tileInstance.SetColor(CollectMarkColorId, _collectMarkColor);
                _tileInstance.SetFloat(MarkStrengthId, _markStrength);
                _tileInstance.SetColor(UnreachableColorId, _unreachableColor);
                _tileInstance.SetFloat(UnreachableStrengthId, _unreachableStrength);
            }

            RefreshCells(grid, colony, window);
            CopyWindow(grid.Width);
            DrawDumpMarkers(grid, dumpStrips);
            if (DrawsWaterEffects)
                DrawWaterFx(drops);
            else if (drops != null)
                DrawDrops(drops);
            if (drawAnts)
            {
                DrawAnts(ants);
                if (colony != null)
                    DrawQueen(colony.Queen);
            }
            DrawGuardSight();
            DrawSelection();
            DrawRegionPulse();
            if (showBrush)
                DrawBrush(brushCell, brushRadius, BrushColor(brush));

            _texture.SetPixels32(_pixels);
            _texture.Apply(false);
            if (_tileInstance != null)
            {
                _materialTexture.SetPixelData(_materialIds, 0);
                _materialTexture.Apply(false);
                _itemTexture.SetPixelData(_itemIds, 0);
                _itemTexture.Apply(false);
            }
        }

        /// <summary>Cor da área de resíduos por modo (0 restos em folhas, 1 folhas em água, 2 terra em areia e água, 3 folhas em nutrientes, 4 areia e água em terra fofa).</summary>
        Color32 WasteColor(byte kind) =>
            kind == 1 ? _wasteLeavesColor : kind == 2 ? _wasteDirtColor : kind == 3 ? _wasteNutrientColor : kind == 4 ? _wasteSoilColor : _wasteRoomColor;

        Color32 BrushColor(BrushTint brush)
        {
            switch (brush)
            {
                case BrushTint.Build: return _buildMarkColor;
                case BrushTint.QueenRoom: return _queenRoomColor;
                case BrushTint.NutrientRoom: return _nutrientRoomColor;
                case BrushTint.NurseryRoom: return _nurseryRoomColor;
                case BrushTint.WasteRoom: return _wasteRoomColor;
                case BrushTint.WasteLeaves: return _wasteLeavesColor;
                case BrushTint.WasteDirt: return _wasteDirtColor;
                case BrushTint.WasteNutrient: return _wasteNutrientColor;
                case BrushTint.WasteSoil: return _wasteSoilColor;
                case BrushTint.DewRoom: return _dewRoomColor;
                case BrushTint.FoodStore: return _foodStoreColor;
                case BrushTint.BlockStore: return _blockStoreColor;
                case BrushTint.WaterStore: return _waterStoreColor;
                case BrushTint.GlowMushroom: return _glowMushroomColor;
                case BrushTint.FarmRoom: return _farmRoomColor;
                case BrushTint.School: return _schoolRoomColor;
                case BrushTint.SandStore: return _sandStoreColor;
                case BrushTint.MushroomStore: return _mushroomStoreColor;
                case BrushTint.LitterStore: return _litterStoreColor;
                case BrushTint.NectarStore: return _nectarStoreColor;
                case BrushTint.OreStore: return _oreStoreColor;
                case BrushTint.Smelter: return _smelterColor;
                case BrushTint.Forge: return _forgeColor;
                case BrushTint.Armory: return _armoryColor;
                case BrushTint.Wardrobe: return _wardrobeColor;
                case BrushTint.NutrientStore: return _nutrientStoreColor;
                case BrushTint.Kitchen: return _kitchenColor;
                case BrushTint.Hospital: return _hospitalColor;
                case BrushTint.SoldierPost: return _soldierPostColor;
                case BrushTint.SpitterPost: return _spitterPostColor;
                case BrushTint.Collect: return _collectMarkColor;
                case BrushTint.Repair: return _repairMarkColor;
                case BrushTint.Fortify:
                case BrushTint.FortifyStone:
                case BrushTint.FortifyCopper:
                case BrushTint.FortifyIron:
                case BrushTint.FortifyGold: return _fortifyMarkColor;
                default: return _brushColor;
            }
        }

        void CreateTexture(int width, int height)
        {
            ReleaseTexture();
            _width = width;
            _height = height;
            _pixels = new Color32[width * height];
            _texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "AntFarmWorld",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            _sprite = Sprite.Create(_texture, new Rect(0, 0, width, height), Vector2.zero, 1f, 0, SpriteMeshType.FullRect);
            _sprite.name = "AntFarmWorld";
            _windowRenderer.sprite = _sprite;
            if (_tileInstance != null)
            {
                _materialIds = new byte[TileBytes * width * height];
                _materialTexture = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
                {
                    name = "AntFarmCellMaterials",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                };
                _tileInstance.SetTexture(CellMaterialsId, _materialTexture);
                _itemIds = new byte[ItemBytes * width * height];
                _itemTexture = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
                {
                    name = "AntFarmCellItems",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                };
                _tileInstance.SetTexture(CellItemsId, _itemTexture);
            }
        }

        /// <summary>Redesenha no cache os blocos da janela cuja versão visual (ou a de um vizinho) mudou desde o último desenho.</summary>
        void RefreshCells(PixelGrid grid, AntColony colony, RectInt window)
        {
            bool hasColony = colony != null;
            bool tiles = _tileInstance != null;
            bool fresh = false;
            if (_cachedGrid != grid || _cellColors == null || _cellColors.Length != grid.Width * grid.Height ||
                (tiles && _cellTiles == null) || _cachedHasColony != hasColony)
            {
                _cachedGrid = grid;
                _cachedHasColony = hasColony;
                _cellColors = new Color32[grid.Width * grid.Height];
                _cellTiles = tiles ? new byte[TileBytes * grid.Width * grid.Height] : null;
                _cellItems = tiles ? new byte[ItemBytes * grid.Width * grid.Height] : null;
                _cellLight = new byte[grid.Width * grid.Height];
                _cellGlowLight = new bool[grid.Width * grid.Height];
                _drawnVersion = new int[grid.ChunkColumns * grid.ChunkRows];
                for (int i = 0; i < _drawnVersion.Length; i++)
                    _drawnVersion[i] = -1;
                _renderLogSeen = grid.RenderLogCount;
                _unreachableDrawn.Clear();
                _drawnUnreachableVersion = -1;
                fresh = true;
            }
            // Mudanças demais desde o último frame para o registro circular (o que não foi lido se perdeu) ou a pintura das
            // salas ligou/desligou: refaz tudo.
            if (grid.RenderLogCount - _renderLogSeen > PixelGrid.RenderLogCapacity || _drawnRooms != ShowRooms)
            {
                _drawnRooms = ShowRooms;
                for (int i = 0; i < _drawnVersion.Length; i++)
                    _drawnVersion[i] = -1;
                _renderLogSeen = grid.RenderLogCount;
            }
            RefreshBeams(grid, fresh);

            int cx0 = window.xMin >> PixelGrid.ChunkShift;
            int cx1 = (window.xMax - 1) >> PixelGrid.ChunkShift;
            int cy0 = window.yMin >> PixelGrid.ChunkShift;
            int cy1 = (window.yMax - 1) >> PixelGrid.ChunkShift;
            LastRedrawnChunks = 0;
            LastRedrawnCells = 0;
            LastWindowChunks = (cx1 - cx0 + 1) * (cy1 - cy0 + 1);
            for (int cy = cy0; cy <= cy1; cy++)
            for (int cx = cx0; cx <= cx1; cx++)
            {
                // A luz e a distância com sinal leem menos que um bloco em volta: os 8 vizinhos entram na versão.
                int version = 0;
                for (int ny = Mathf.Max(0, cy - 1); ny <= Mathf.Min(grid.ChunkRows - 1, cy + 1); ny++)
                for (int nx = Mathf.Max(0, cx - 1); nx <= Mathf.Min(grid.ChunkColumns - 1, cx + 1); nx++)
                    version = Mathf.Max(version, grid.GetChunkRenderVersion(nx, ny));
                int index = cy * grid.ChunkColumns + cx;
                if (_drawnVersion[index] == version)
                    continue;
                DrawChunk(grid, colony, cx, cy);
                _drawnVersion[index] = version;
                LastRedrawnChunks++;
            }

            ApplyRenderLog(grid, colony, window);
            RefreshUnreachable(grid, colony, window);
        }

        /// <summary>
        /// Vermelho das marcas inalcançáveis (REQ-179): quando o conjunto (<see cref="AntColony.UnreachableVersion"/>) ou a opção
        /// muda, refaz as células pintadas antes e as de agora. Blocos refeitos neste quadro com o estado antigo entram nessas
        /// duas listas, então tudo fica certo no mesmo quadro.
        /// </summary>
        void RefreshUnreachable(PixelGrid grid, AntColony colony, RectInt window)
        {
            int version = colony != null ? colony.UnreachableVersion : 0;
            if (version == _drawnUnreachableVersion && _drawnUnreachable == ShowUnreachable)
                return;
            _drawnUnreachableVersion = version;
            _drawnUnreachable = ShowUnreachable;
            int w = grid.Width;
            foreach (int i in _unreachableDrawn)
                RedrawCell(grid, colony, window, i % w, i / w);
            _unreachableDrawn.Clear();
            if (colony != null)
                _unreachableDrawn.AddRange(colony.UnreachableCells);
            foreach (int i in _unreachableDrawn)
                RedrawCell(grid, colony, window, i % w, i / w);
        }

        /// <summary>
        /// A célula leva o vermelho: opção ligada, marca inalcançável e a marca aparece no desenho (a de coleta só se pinta onde
        /// há água agora; ver <see cref="ComputeCell"/>).
        /// </summary>
        bool DrawsUnreachable(PixelGrid grid, AntColony colony, int x, int y) =>
            _drawnUnreachable && colony != null && colony.IsUnreachableMark(x, y) &&
            (grid.HasWater(x, y) || grid.IsMarked(x, y) || grid.IsBuildMarked(x, y) || grid.IsGlowMushroomMarked(x, y) ||
             grid.IsRepairMarked(x, y) || grid.IsFortifyMarked(x, y));

        /// <summary>
        /// Mudanças de aparência de uma célula só (água, umidade, marcas, salas, depósitos, nutriente): refaz a célula e a de
        /// baixo (o tom da água depende da água acima) em vez do bloco inteiro; a luz e a borda não mudam (o que muda as duas
        /// sobe a versão do bloco), valem as guardadas. Célula fora da janela só invalida o bloco dela, que é refeito quando a
        /// janela chegar lá.
        /// </summary>
        void ApplyRenderLog(PixelGrid grid, AntColony colony, RectInt window)
        {
            long count = grid.RenderLogCount;
            for (long sequence = _renderLogSeen; sequence < count; sequence++)
            {
                int cell = grid.GetRenderLogCell(sequence);
                int x = cell % grid.Width, y = cell / grid.Width;
                RedrawCell(grid, colony, window, x, y);
                RedrawCell(grid, colony, window, x, y - 1);
                // Trocar sólido por sólido (terra virando lama, areia compactando) passa por aqui, não pelo bloco: a marca de
                // junção da célula e das 4 vizinhas depende do material dela.
                RefreshMergeFlag(grid, x, y);
                RefreshMergeFlag(grid, x + 1, y);
                RefreshMergeFlag(grid, x - 1, y);
                RefreshMergeFlag(grid, x, y + 1);
                RefreshMergeFlag(grid, x, y - 1);
            }
            _renderLogSeen = count;
        }

        /// <summary>
        /// Refaz só a marca de junção (<see cref="MergeFlag"/>) da célula, mantendo a distância com sinal guardada. Grava no
        /// cache mesmo com o bloco invalidado: a marca depende das vizinhas, e uma vizinha fora da janela invalida o bloco
        /// (<see cref="RedrawCell"/>) sem que ele seja refeito neste quadro, enquanto esta célula, dentro da janela, é copiada
        /// para a textura. Quando o bloco for refeito, ele sobrescreve tudo.
        /// </summary>
        void RefreshMergeFlag(PixelGrid grid, int x, int y)
        {
            if (_cellTiles == null || (uint)x >= (uint)grid.Width || (uint)y >= (uint)grid.Height)
                return;
            int t = TileBytes * (y * grid.Width + x) + 1;
            _cellTiles[t] = (byte)(SignedDistanceZero + SignedDistanceOf(_cellTiles[t])
                                   + (IsMergeBoundary(grid, x, y) ? MergeFlag : 0));
        }

        void RedrawCell(PixelGrid grid, AntColony colony, RectInt window, int x, int y)
        {
            if ((uint)x >= (uint)grid.Width || (uint)y >= (uint)grid.Height)
                return;
            int chunk = (y >> PixelGrid.ChunkShift) * grid.ChunkColumns + (x >> PixelGrid.ChunkShift);
            if (_drawnVersion[chunk] < 0)
                return;
            if (x < window.xMin || x >= window.xMax || y < window.yMin || y >= window.yMax)
            {
                _drawnVersion[chunk] = -1;
                return;
            }
            int index = y * grid.Width + x;
            _cellColors[index] = ComputeCell(grid, colony, x, y, _cellLight[index], out byte tileId, out bool lit);
            if (_cellTiles != null)
            {
                _cellTiles[TileBytes * index] = tileId;
                _cellTiles[TileBytes * index + 3] = LightFlags(lit, _cellGlowLight[index]);
                _cellItems[ItemBytes * index] = ShaderItem(grid, x, y, tileId);
                _cellItems[ItemBytes * index + 1] = ShaderFill(grid, x, y, tileId);
                _cellItems[ItemBytes * index + 2] = ShaderWater(grid, colony, x, y, tileId);
            }
            LastRedrawnCells++;
        }

        /// <summary>Copia a janela do cache para a textura (as camadas que mudam todo frame são desenhadas por cima).</summary>
        void CopyWindow(int gridWidth)
        {
            bool tiles = _materialIds != null && _cellTiles != null;
            for (int wy = 0; wy < _height; wy++)
            {
                int source = (_originY + wy) * gridWidth + _originX;
                System.Array.Copy(_cellColors, source, _pixels, wy * _width, _width);
                if (tiles)
                {
                    System.Array.Copy(_cellTiles, TileBytes * source, _materialIds, TileBytes * wy * _width, TileBytes * _width);
                    System.Array.Copy(_cellItems, ItemBytes * source, _itemIds, ItemBytes * wy * _width, ItemBytes * _width);
                }
            }
        }

        void DrawChunk(PixelGrid grid, AntColony colony, int cx, int cy)
        {
            int x0 = cx << PixelGrid.ChunkShift;
            int y0 = cy << PixelGrid.ChunkShift;
            int w = Mathf.Min(PixelGrid.ChunkSize, grid.Width - x0);
            int h = Mathf.Min(PixelGrid.ChunkSize, grid.Height - y0);
            ComputeLight(grid, x0, y0, w, h);
            bool tiles = _cellTiles != null;
            if (tiles)
                ComputeSolidity(grid, x0, y0, w, h);
            for (int ly = 0; ly < h; ly++)
            {
                int y = y0 + ly;
                int row = y * grid.Width + x0;
                for (int lx = 0; lx < w; lx++)
                {
                    int x = x0 + lx;
                    byte light = LightAt(lx, ly, w);
                    _cellLight[row + lx] = light;
                    _cellGlowLight[row + lx] = GlowLightAt(lx, ly, w);
                    _cellColors[row + lx] = ComputeCell(grid, colony, x, y, light, out byte tileId, out bool lit);
                    if (tiles)
                    {
                        int t = TileBytes * (row + lx);
                        _cellTiles[t] = tileId;
                        _cellTiles[t + 1] = (byte)(SignedDistanceZero + SignedDistance(lx, ly, w)
                                                   + (IsMergeBoundary(grid, x, y) ? MergeFlag : 0));
                        _cellTiles[t + 2] = LightByte(light);
                        _cellTiles[t + 3] = LightFlags(lit, _cellGlowLight[row + lx]);
                        int it = ItemBytes * (row + lx);
                        _cellItems[it] = ShaderItem(grid, x, y, tileId);
                        _cellItems[it + 1] = ShaderFill(grid, x, y, tileId);
                        _cellItems[it + 2] = ShaderWater(grid, colony, x, y, tileId);
                    }
                }
            }
        }

        /// <summary>
        /// Lado vazio da borda que a distância com sinal mede: célula sem material, ou planta quando as plantas são desenhadas
        /// à parte (a célula dela aparece como céu). Monte acima do solo original conta como terra.
        /// </summary>
        bool IsEdgeOpen(PixelGrid grid, int x, int y)
        {
            CellMaterial material = grid.Get(x, y);
            return material == CellMaterial.Empty || IsSpritePlant(grid, material, x, y);
        }

        /// <summary>
        /// Planta da superfície, desenhada por <see cref="PlantSprites"/> (a célula dela vira céu). Só as plantas acima do solo
        /// original têm sprite: a folha que a formiga pendura no teto da sala de orvalho é desenhada como célula comum (sem
        /// isso, a célula dela ficava transparente e mostrava o cenário do fundo no meio do formigueiro).
        /// </summary>
        bool IsSpritePlant(PixelGrid grid, CellMaterial material, int x, int y) =>
            _plantsAsSprites && CellMaterials.IsPlant(material) && y > grid.GetSurfaceY(x);

        /// <summary>
        /// Distância com sinal: marca as células sólidas do bloco mais <see cref="SignedDistanceRange"/> - 1 de folga e monta
        /// a tabela de área somada delas. Fora da grade vale a célula da beira mais próxima, para a beira do mundo não virar borda.
        /// </summary>
        void ComputeSolidity(PixelGrid grid, int ox, int oy, int w, int h)
        {
            int margin = SignedDistanceRange - 1;
            int stride = w + 2 * margin;
            int rows = h + 2 * margin;
            if (_edgeSolid == null || _edgeSolid.Length < stride * rows)
            {
                _edgeSolid = new bool[stride * rows];
                _solidSum = new int[(stride + 1) * (rows + 1)];
            }
            System.Array.Clear(_solidSum, 0, (stride + 1) * (rows + 1));

            int sumStride = stride + 1;
            for (int r = 0; r < rows; r++)
            {
                int y = Mathf.Clamp(oy - margin + r, 0, grid.Height - 1);
                int rowSum = 0;
                for (int c = 0; c < stride; c++)
                {
                    int x = Mathf.Clamp(ox - margin + c, 0, grid.Width - 1);
                    bool solid = !IsEdgeOpen(grid, x, y);
                    _edgeSolid[r * stride + c] = solid;
                    rowSum += solid ? 1 : 0;
                    _solidSum[(r + 1) * sumStride + c + 1] = _solidSum[r * sumStride + c + 1] + rowSum;
                }
            }
        }

        /// <summary>
        /// Distância de xadrez com sinal até a célula do outro lado da borda mais próxima: 1 a <see cref="SignedDistanceRange"/>
        /// na terra, -1 a -<see cref="SignedDistanceRange"/> no vazio (o alcance vale "esse ou mais"). Precisa de <see cref="ComputeSolidity"/>.
        /// </summary>
        int SignedDistance(int lx, int ly, int w)
        {
            int margin = SignedDistanceRange - 1;
            int stride = w + 2 * margin;
            int sumStride = stride + 1;
            int cx = lx + margin, cy = ly + margin;
            bool solid = _edgeSolid[cy * stride + cx];
            for (int k = 1; k <= margin; k++)
            {
                // Sólidas no quadrado de lado 2k + 1 em volta da célula, em O(1) pela tabela de área somada.
                int x0 = cx - k, x1 = cx + k + 1, y0 = cy - k, y1 = cy + k + 1;
                int count = _solidSum[y1 * sumStride + x1] - _solidSum[y0 * sumStride + x1]
                            - _solidSum[y1 * sumStride + x0] + _solidSum[y0 * sumStride + x0];
                if (solid ? count < (2 * k + 1) * (2 * k + 1) : count > 0)
                    return solid ? k : -k;
            }
            return solid ? SignedDistanceRange : -SignedDistanceRange;
        }

        /// <summary>
        /// Cor (e material de tile) de uma célula com nível de luz <paramref name="light"/>. Sem tiles a luz vem aplicada aqui,
        /// por célula; com tiles quem ilumina é o shader, por texel, menos na terra com marca ou pintura de sala por cima:
        /// essa já sai iluminada daqui (<paramref name="lit"/>), para a marca não escurecer com a terra.
        /// </summary>
        Color32 ComputeCell(PixelGrid grid, AntColony colony, int x, int y, byte light, out byte tileId, out bool lit)
        {
            float faintRoom = _queenRoomStrength * 0.5f;
            CellMaterial material = grid.Get(x, y);
            Color32 color;
            bool solid = false;
            // Luz aplicada aqui ao túnel (1 = o shader ilumina).
            float tunnelLight = 1f;
            bool tunnelPaint = false;
            bool liningWall = false;
            tileId = (byte)material;
            if (IsSpritePlant(grid, material, x, y))
            {
                color = _skyRows[y];
                tileId = CellTileArt.SkyId;
            }
            else if (material == CellMaterial.Empty)
            {
                // A marca de coleta é do lugar (a água escorre e a chuva enche de novo), mas só se pinta onde há água agora:
                // na célula que secou ou cuja água as formigas levaram, a tinta ficava como resto (relato de 2026-10-28).
                bool collectPaint = grid.IsCollectWater(x, y);
                if (y > grid.GetSurfaceY(x))
                {
                    color = _skyRows[y];
                    tileId = CellTileArt.SkyId;
                    if (grid.IsBuildMarked(x, y))
                        color = Color32.Lerp(color, _buildMarkColor, _markStrength);
                    // Posto de vigia (2026-10-26): pintado no céu, acima do solo original. Com o céu transparente (paralaxe atrás),
                    // misturar com ele daria cinza: a pintura usa a própria cor com a opacidade da força das salas.
                    if (_drawnRooms && grid.GetGuardPost(x, y) != 0)
                        color = OverSky(color, PostColor(grid.GetGuardPost(x, y)), _nutrientRoomStrength);
                }
                else
                {
                    // Fundo de túnel com leve granulação fixa por posição. Com pintura por cima (marca de obra, sala,
                    // depósito), a luz sai daqui e a pintura vem depois dela, para ficar visível no breu.
                    int n = ((x * 73856093) ^ (y * 19349663)) & 15;
                    color = new Color32((byte)(_tunnelColor.r + n), (byte)(_tunnelColor.g + n / 2), (byte)(_tunnelColor.b + n / 3), 255);
                    tunnelPaint = grid.IsBuildMarked(x, y) || collectPaint || grid.IsRepairMarked(x, y) || grid.IsFortifyMarked(x, y) ||
                                  (_drawnRooms && HasRoomPaint(grid, x, y));
                    tunnelLight = _cellTiles == null || tunnelPaint ? LightFactor(light, true) : 1f;
                    color = Darken(color, tunnelLight);
                    if (grid.IsBuildMarked(x, y))
                        color = Color32.Lerp(color, grid.IsGlowMushroomMarked(x, y) ? _glowMushroomColor : _buildMarkColor, _markStrength);
                    if (_drawnRooms)
                        color = PaintRooms(color, grid, x, y,
                                           colony != null && colony.IsQueenArea(x, y) ? _queenRoomStrength : faintRoom, _nutrientRoomStrength);
                    // Sala pronta (REQ-058): o vão desenha o fundo do ambiente; a cor continua a do túnel (a referência da linha).
                    if (_cellTiles != null && grid.IsRoomFinished(x, y) && PaintBudget.TryGetRoomAt(grid, x, y, out PaintRoom room))
                        tileId = (byte)CellTileArt.RoomBackRow(CellTileArt.StyleOf(room));
                }
                // Com a bolinha no shader, a célula fica com o fundo do túnel e o nutriente é desenhado por cima dele.
                if (grid.HasNutrient(x, y) && !DrawsNutrientInShader(tileId))
                    color = Darken(NutrientAt(x, y), tunnelLight);
                byte stored = grid.GetStored(x, y);
                if (stored != StoredItems.None && !DrawsItemInShader(stored, tileId) && !(stored == StoredItems.Water && DrawsWaterEffects))
                    color = StoredAt(color, stored, grid.GetStoredShade(x, y), x, y, tunnelLight, grid.GetStoredFill(x, y));
                if (grid.HasWater(x, y) && !DrawsWaterEffects)
                    color = WaterOver(color, Darken(grid.HasWater(x, y + 1) ? _waterColor : _waterSurfaceColor, tunnelLight));
                if (collectPaint)
                    color = Color32.Lerp(color, _collectMarkColor, _markStrength);
                if (grid.IsRepairMarked(x, y))
                    color = Color32.Lerp(color, _repairMarkColor, _markStrength);
                if (grid.IsFortifyMarked(x, y))
                    color = Color32.Lerp(color, _fortifyMarkColor, _markStrength);
            }
            else
            {
                color = material == CellMaterial.GlowMushroom ? _glowMushroomColor
                    : CellMaterials.ShadedColor(material, grid.GetShade(x, y), _cellTiles != null ? _tileToneStrength : 1f);
                // Reboco de sala construída: o bloco do ambiente, sobre a cor da terra (a referência da linha).
                if (_cellTiles != null && RoomLining.TryGetRoom(grid.GetLining(x, y), out PaintRoom lined))
                {
                    tileId = (byte)CellTileArt.RoomBlockRow(CellTileArt.StyleOf(lined));
                    color = CellMaterials.ShadedColor(CellMaterial.Dirt, grid.GetShade(x, y), _tileToneStrength);
                    liningWall = true;
                }
                // Parede fortificada (REQ-104): com atlas, a linha do material encaixado (terra batida, pedra, placa de
                // cobre, ferro ou ouro) sobre a cor de referência dele; sem atlas, a cor da etapa misturada à da terra.
                byte fortify = grid.GetFortify(x, y);
                if (fortify != 0)
                {
                    if (_cellTiles != null)
                    {
                        tileId = (byte)CellTileArt.FortifyRow(fortify);
                        color = CellMaterials.ShadedColor(CellTileArt.FortifyReference(fortify), grid.GetShade(x, y), _tileToneStrength);
                    }
                    else
                    {
                        color = Color32.Lerp(color, FortifyColor(fortify), _fortifyStrength);
                    }
                }
                byte wetness = grid.GetWetness(x, y);
                if (wetness != 0)
                    color = Darken(color, Mathf.Max(0.4f, 1f - wetness * _wetDarkening));
                solid = true;
            }
            // O cogumelo luminoso brilha com a própria cor: sai daqui já "iluminado" e o shader não o escurece.
            bool glow = material == CellMaterial.GlowMushroom;
            // O de terra (passageiro) usa a própria linha do atlas.
            if (glow && _cellTiles != null && grid.IsFleetingGlow(x, y))
                tileId = (byte)CellTileArt.SoilGlowRow;
            bool overlay = solid && (grid.IsMarked(x, y) || grid.IsRepairMarked(x, y) || grid.IsFortifyMarked(x, y) ||
                                     (_drawnRooms && HasRoomPaint(grid, x, y)));
            // Folha que chega aqui (a do teto da sala de orvalho, sem sprite): ilumina como o vão do túnel em que está pendurada,
            // senão some no escuro da terra.
            bool plant = solid && CellMaterials.IsPlant(material);
            // Reboco (pedido do desenvolvedor em 2026-12-13): sai iluminado daqui com um piso de luz, levemente visível na
            // penumbra, para o jogador entender por que o dedo não o quebra.
            lit = _cellTiles != null && (overlay || tunnelPaint || glow || plant || liningWall);
            if (solid && !glow && (_cellTiles == null || overlay || plant || liningWall))
                color = Darken(color, liningWall ? Mathf.Max(LightFactor(light, plant), _liningReveal) : LightFactor(light, plant));
            // A marca de cavar e a pintura de sala vêm depois da luz: não escurecem com ela.
            if (overlay)
            {
                if (grid.IsMarked(x, y))
                    color = Color32.Lerp(color, grid.IsCollectMarked(x, y) ? _collectMarkColor : _markColor, _markStrength);
                else if (grid.IsRepairMarked(x, y))
                    color = Color32.Lerp(color, _repairMarkColor, _markStrength);
                else if (grid.IsFortifyMarked(x, y))
                    color = Color32.Lerp(color, _fortifyMarkColor, _markStrength);
                if (_drawnRooms)
                    color = PaintRooms(color, grid, x, y, faintRoom, _nutrientRoomStrength * 0.5f);
            }
            // Marca que nenhuma formiga alcança (REQ-179): vermelho por cima da marca e da sala, depois da luz.
            if (DrawsUnreachable(grid, colony, x, y))
                color = Color32.Lerp(color, _unreachableColor, _unreachableStrength);
            return color;
        }

        /// <summary>Cor da etapa da fortificação (<see cref="Fortification"/>): terra batida, pedra ou barra.</summary>
        Color32 FortifyColor(byte value) =>
            Fortification.TierOf(value) == 1 ? _fortifyEarthColor : Fortification.TierOf(value) == 2 ? _fortifyStoneColor : _fortifyMetalColor;

        /// <summary>Pintura das salas e depósitos por cima da cor: <paramref name="queen"/> é a força da sala da rainha, <paramref name="other"/> a dos demais.</summary>
        Color32 PaintRooms(Color32 color, PixelGrid grid, int x, int y, float queen, float other)
        {
            if (grid.IsQueenRoom(x, y))
                color = Color32.Lerp(color, _queenRoomColor, queen);
            if (grid.IsNutrientRoom(x, y))
                color = Color32.Lerp(color, _nutrientRoomColor, other);
            if (grid.IsNurseryRoom(x, y))
                color = Color32.Lerp(color, _nurseryRoomColor, other);
            if (grid.IsWasteRoom(x, y))
                color = Color32.Lerp(color, WasteColor(grid.GetWasteKind(x, y)), other);
            if (grid.IsDewRoom(x, y))
                color = Color32.Lerp(color, _dewRoomColor, other);
            if (grid.IsFarmRoom(x, y))
                color = Color32.Lerp(color, _farmRoomColor, other);
            if (grid.IsSchoolRoom(x, y))
                color = Color32.Lerp(color, _schoolRoomColor, other);
            if (grid.GetGuardPost(x, y) != 0)
                color = Color32.Lerp(color, PostColor(grid.GetGuardPost(x, y)), other);
            StorageKind store = grid.GetStorageRoom(x, y);
            if (store != StorageKind.None)
                color = Color32.Lerp(color, StoreColor(store), other);
            return color;
        }

        /// <summary>Célula pintada como sala ou depósito (qualquer ambiente).</summary>
        static bool HasRoomPaint(PixelGrid grid, int x, int y) =>
            grid.IsQueenRoom(x, y) || grid.IsNutrientRoom(x, y) || grid.IsNurseryRoom(x, y) ||
            grid.IsWasteRoom(x, y) || grid.IsDewRoom(x, y) || grid.IsFarmRoom(x, y) || grid.GetStorageRoom(x, y) != StorageKind.None ||
            grid.GetGuardPost(x, y) != 0 || grid.IsSchoolRoom(x, y);

        static Color32 OverSky(Color32 sky, Color32 paint, float strength)
        {
            if (sky.a != 0)
                return Color32.Lerp(sky, paint, strength);
            paint.a = (byte)Mathf.RoundToInt(255f * strength);
            return paint;
        }

        Color32 PostColor(byte post) => post == GuardPosts.Spitter ? _spitterPostColor : _soldierPostColor;

        Color32 StoreColor(StorageKind kind)
        {
            switch (kind)
            {
                case StorageKind.Food: return _foodStoreColor;
                case StorageKind.Blocks: return _blockStoreColor;
                case StorageKind.Sand: return _sandStoreColor;
                case StorageKind.Mushroom: return _mushroomStoreColor;
                case StorageKind.Litter: return _litterStoreColor;
                case StorageKind.Nectar: return _nectarStoreColor;
                case StorageKind.Ore: return _oreStoreColor;
                case StorageKind.Smelter: return _smelterColor;
                case StorageKind.Forge: return _forgeColor;
                case StorageKind.Armory: return _armoryColor;
                case StorageKind.Wardrobe: return _wardrobeColor;
                case StorageKind.Nutrients: return _nutrientStoreColor;
                case StorageKind.Kitchen: return _kitchenColor;
                case StorageKind.Hospital: return _hospitalColor;
                default: return _waterStoreColor;
            }
        }

        /// <summary>
        /// Item guardado (depósito ou resíduo): a cor do material com o tom dele, misturada com o fundo para não parecer
        /// parede (a célula continua livre para passar); a água guardada usa a cor da água, com um granulado por posição.
        /// </summary>
        /// <param name="light">Luz já aplicada ao fundo (1 = o shader ilumina): o item recebe a mesma.</param>
        /// <param name="fill">Altura da pilha (REQ-072): uma célula da CPU não tem altura, então a pilha mais baixa tinge menos.</param>
        Color32 StoredAt(Color32 background, byte item, byte shade, int x, int y, float light, float fill)
        {
            float strength = _storedStrength * Mathf.Lerp(0.5f, 1f, fill);
            if (item == StoredItems.Water)
            {
                int n = ((x * 19349663) ^ (y * 83492791)) & 15;
                Color32 water = new Color32((byte)(_waterColor.r + n), (byte)(_waterColor.g + n), (byte)Mathf.Min(255, _waterColor.b + n), 255);
                return Color32.Lerp(background, Darken(water, light), strength);
            }
            return Color32.Lerp(background, Darken(CellMaterials.ShadedColor(StoredItems.MaterialOf(item), shade), light), strength);
        }

        /// <summary>
        /// O shader desenha o item com a arte do atlas (com tiles, fora do céu, menos a água, que segue na cor da CPU); senão a
        /// CPU tinge a célula com a cor dele (<see cref="StoredAt"/>).
        /// </summary>
        bool DrawsItemInShader(byte item, byte tileId) =>
            _cellTiles != null && item != StoredItems.Water && tileId != CellTileArt.SkyId;

        /// <summary>
        /// Valor da célula em <see cref="_itemIds"/>: na célula vazia, linha do atlas do item + 1, ou 0; na sólida, o estágio
        /// da rachadura dos golpes (0 = nenhuma, REQ-072). Item e rachadura nunca estão na mesma célula.
        /// </summary>
        byte ShaderItem(PixelGrid grid, int x, int y, byte tileId)
        {
            if (grid.IsSolid(x, y))
                return (byte)grid.GetCrackStage(x, y);
            if (grid.HasNutrient(x, y) && DrawsNutrientInShader(tileId))
                return (byte)(ItemSpriteBase + (_richNutrientSpriteIndex >= 0 && grid.IsRichNutrient(x, y)
                    ? _richNutrientSpriteIndex : _nutrientSpriteIndex));
            byte item = grid.GetStored(x, y);
            if (item == StoredItems.None || !DrawsItemInShader(item, tileId))
                return 0;
            int sprite = ItemSpriteIndex((CellMaterial)item);
            return sprite >= 0 && sprite < _storedSpriteCount ? (byte)(ItemSpriteBase + sprite) : (byte)(item + 1);
        }

        /// <summary>Com a arte da água e o Tile Material, o shader desenha a água (solta e guardada) e a chuva por texel (REQ-173).</summary>
        bool DrawsWaterEffects => _cellTiles != null && _waterArt != null;

        /// <summary>
        /// Canal B da textura de itens (REQ-173): <see cref="WaterSurface"/> na água sem água em cima, <see cref="WaterDeep"/>
        /// na de baixo, <see cref="WaterStored"/> na água guardada (a altura vem do canal G); + <see cref="WaterCollectFlag"/>
        /// com a marca de coleta, que o shader pinta por cima da água, ou + <see cref="WaterUnreachableFlag"/> com a marca
        /// inalcançável (REQ-179), pintada de vermelho.
        /// </summary>
        byte ShaderWater(PixelGrid grid, AntColony colony, int x, int y, byte tileId)
        {
            if (!DrawsWaterEffects)
                return WaterNone;
            if (grid.HasWater(x, y))
            {
                byte kind = grid.HasWater(x, y + 1) ? WaterDeep : WaterSurface;
                if (DrawsUnreachable(grid, colony, x, y))
                    return (byte)(kind + WaterUnreachableFlag);
                return grid.IsCollectWater(x, y) ? (byte)(kind + WaterCollectFlag) : kind;
            }
            return !grid.IsSolid(x, y) && grid.GetStored(x, y) == StoredItems.Water ? WaterStored : WaterNone;
        }

        /// <summary>Altura da pilha de itens da célula para o shader (0..255 = 0..1 da célula); 0 sem item.</summary>
        byte ShaderFill(PixelGrid grid, int x, int y, byte tileId) =>
            grid.HasNutrient(x, y) && DrawsNutrientInShader(tileId) ? (byte)255
                : (byte)Mathf.RoundToInt(grid.GetStoredFill(x, y) * 255f);

        /// <summary>O nutriente pronto vira a bolinha do shader (célula inteira) quando há atlas, o sprite e a célula não é céu.</summary>
        bool DrawsNutrientInShader(byte tileId) =>
            _cellTiles != null && _nutrientSpriteIndex >= 0 && tileId != CellTileArt.SkyId;

        /// <summary>Nutriente pronto: a cor fixa com um leve granulado por posição, para vários juntos não virarem um bloco liso.</summary>
        Color32 NutrientAt(int x, int y)
        {
            Color32 baseColor = _nutrientColor;
            int n = ((x * 19349663) ^ (y * 83492791)) & 15;
            return new Color32((byte)Mathf.Max(0, baseColor.r - n), (byte)Mathf.Max(0, baseColor.g - n),
                               (byte)Mathf.Max(0, baseColor.b - n / 2), 255);
        }

        void DrawDumpMarkers(PixelGrid grid, IReadOnlyList<Vector2Int> dumpStrips)
        {
            // Duas estacas discretas por faixa onde as formigas despejam terra (um par de faixas por abertura).
            for (int i = 0; i < dumpStrips.Count; i++)
            {
                DrawStake(grid, dumpStrips[i].x);
                DrawStake(grid, dumpStrips[i].y);
            }
        }

        void DrawStake(PixelGrid grid, int x)
        {
            int baseY = grid.GetSurfaceY(x) + 1;
            for (int i = 0; i < 4; i++)
                Blend(x, baseY + i + 6, _dumpMarkerColor, 0.5f);
        }

        void DrawAnts(IReadOnlyList<Ant> ants)
        {
            for (int i = 0; i < ants.Count; i++)
            {
                Ant ant = ants[i];
                Put(ant.X - ant.FacingX, ant.Y, _antBody);
                Put(ant.X, ant.Y, _antBody);
                Put(ant.X + ant.FacingX, ant.Y, _antHead);
                if (ant.State == AntState.Carrying || ant.State == AntState.Hauling)
                    Put(ant.X, ant.Y + 1, CellMaterials.ShadedColor(ant.Carried, ant.CarriedShade));
                else if (ant.State == AntState.Delivering)
                    Put(ant.X, ant.Y + 1, _nutrientColor);
            }
        }

        /// <summary>Fallback da rainha: o dobro da formiga de 3 pixels (6 x 2).</summary>
        void DrawQueen(Ant queen)
        {
            int f = queen.FacingX >= 0 ? 1 : -1;
            for (int i = -2; i <= 3; i++)
            {
                Color32 color = i >= 2 ? _antHead : _antBody;
                Put(queen.X + i * f, queen.Y, color);
                Put(queen.X + i * f, queen.Y + 1, color);
            }
        }

        /// <summary>
        /// Respingos das gotas que pararam (<see cref="RainSimulation.TakeLandings"/>): desenhados pelo shader por
        /// <see cref="_splashSeconds"/>, só com a arte da água.
        /// </summary>
        public void AddSplashes(List<Vector2Int> cells)
        {
            if (!DrawsWaterEffects)
                return;
            float now = Time.time;
            for (int i = 0; i < cells.Count && _splashes.Count < SplashCapacity; i++)
                _splashes.Add((cells[i], now));
        }

        void DrawDrops(IReadOnlyList<RainDrop> drops)
        {
            // Cada gota é um risco vertical proporcional à queda por passo, terminando na posição atual.
            for (int i = 0; i < drops.Count; i++)
            {
                RainDrop drop = drops[i];
                Color32 color = drop.Heavy ? _heavyDropColor : _lightDropColor;
                int length = Mathf.Max(1, Mathf.RoundToInt(drop.Speed * _dropStreak));
                for (int k = 0; k < length; k++)
                    BlendOver(drop.X, drop.Y + k, color, _dropOpacity * (1f - k / (float)(length + 1)));
            }
        }

        /// <summary>
        /// Pingos e respingos no canal A da janela de itens (a cópia do cache zera o canal a cada frame): a cabeça do pingo na
        /// célula atual e o rastro nas de cima, com o comprimento de antes (<see cref="_dropStreak"/>); o shader desenha cada um
        /// como uma coluna de 1 texel com a arte da água.
        /// </summary>
        void DrawWaterFx(IReadOnlyList<RainDrop> drops)
        {
            if (drops != null)
            {
                for (int i = 0; i < drops.Count; i++)
                {
                    RainDrop drop = drops[i];
                    int length = Mathf.Max(1, Mathf.RoundToInt(drop.Speed * _dropStreak));
                    for (int k = 0; k < length; k++)
                        SetFx(drop.X, drop.Y + k, k == 0 ? FxRainHead : FxRainTail);
                }
            }
            float now = Time.time;
            float frameSeconds = Mathf.Max(0.01f, _splashSeconds / 3f);
            for (int i = _splashes.Count - 1; i >= 0; i--)
            {
                int frame = (int)((now - _splashes[i].start) / frameSeconds);
                if (frame >= 3 || frame < 0)
                {
                    _splashes[i] = _splashes[_splashes.Count - 1];
                    _splashes.RemoveAt(_splashes.Count - 1);
                    continue;
                }
                SetFx(_splashes[i].cell.x, _splashes[i].cell.y, (byte)(FxSplash + frame));
            }
        }

        // Região que pulsa (pedra ou veio de minério tocado pelo dedo) e a hora (tempo real) em que começou; negativa = nada.
        readonly List<Vector2Int> _pulseCells = new List<Vector2Int>();
        readonly Queue<Vector2Int> _pulseQueue = new Queue<Vector2Int>();
        float _pulseStart = -1f;
        const int MaxPulseCells = 8192;

        /// <summary>
        /// Pulsa a região contígua (4 vizinhas) do material da célula e depois a oculta: pedra junta só pedra; minério junta
        /// o veio de qualquer minério. Usado quando o dedo tenta quebrar o que não quebra. Troca a região anterior.
        /// </summary>
        public void PulseRegion(PixelGrid grid, int x, int y)
        {
            _pulseCells.Clear();
            _pulseQueue.Clear();
            if (grid == null || !grid.InBounds(x, y) || !IsPulseMaterial(grid.Get(x, y)))
                return;
            bool ore = CellMaterials.IsOre(grid.Get(x, y));
            var seen = new HashSet<Vector2Int>();
            var start = new Vector2Int(x, y);
            seen.Add(start);
            _pulseQueue.Enqueue(start);
            while (_pulseQueue.Count > 0 && _pulseCells.Count < MaxPulseCells)
            {
                Vector2Int c = _pulseQueue.Dequeue();
                _pulseCells.Add(c);
                for (int k = 0; k < 4; k++)
                {
                    var n = new Vector2Int(c.x + (k == 0 ? 1 : k == 1 ? -1 : 0), c.y + (k == 2 ? 1 : k == 3 ? -1 : 0));
                    if (!grid.InBounds(n.x, n.y) || seen.Contains(n))
                        continue;
                    CellMaterial m = grid.Get(n.x, n.y);
                    if (ore ? !CellMaterials.IsOre(m) : m != CellMaterial.Rock)
                        continue;
                    seen.Add(n);
                    _pulseQueue.Enqueue(n);
                }
            }
            _pulseStart = Time.unscaledTime;
        }

        /// <summary>Pedra ou minério: o que <see cref="PulseRegion"/> destaca.</summary>
        public static bool IsPulseMaterial(CellMaterial material) =>
            material == CellMaterial.Rock || CellMaterials.IsOre(material);

        void DrawRegionPulse()
        {
            if (_pulseStart < 0f)
                return;
            float t = (Time.unscaledTime - _pulseStart) / Mathf.Max(0.01f, _regionPulseSeconds);
            if (t >= 1f)
            {
                _pulseStart = -1f;
                _pulseCells.Clear();
                return;
            }
            // Pulsos com a força caindo até zero: termina oculto.
            int pulses = Juice.Vfx.Strong ? _regionPulseCount : 1;
            float wave = Mathf.Sin(Mathf.PI * pulses * t);
            float amount = wave * wave * (1f - 0.5f * t) * _regionPulseStrength;
            for (int i = 0; i < _pulseCells.Count; i++)
                Blend(_pulseCells[i].x, _pulseCells[i].y, _regionPulseColor, amount);
        }

        void SetFx(int x, int y, byte fx)
        {
            int wx = x - _originX;
            int wy = y - _originY;
            if ((uint)wx < (uint)_width && (uint)wy < (uint)_height)
                _itemIds[ItemBytes * (wy * _width + wx) + 3] = fx;
        }

        /// <summary>Água translúcida por cima do fundo; sobre o céu transparente, pinta com alfa (o cenário aparece atrás).</summary>
        Color32 WaterOver(Color32 under, Color32 water) =>
            under.a == 0
                ? new Color32(water.r, water.g, water.b, (byte)(255 * _waterOpacity))
                : Color32.Lerp(under, new Color32(water.r, water.g, water.b, under.a), _waterOpacity);

        static Color32 Darken(Color32 c, float f) =>
            new Color32((byte)(c.r * f), (byte)(c.g * f), (byte)(c.b * f), c.a);

        void DrawBrush(Vector2Int center, int radius, Color32 color)
        {
            int r2 = radius * radius;
            for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                if (!Inside(dx, dy, r2))
                    continue;
                bool edge = !Inside(dx + 1, dy, r2) || !Inside(dx - 1, dy, r2) ||
                            !Inside(dx, dy + 1, r2) || !Inside(dx, dy - 1, r2);
                if (edge)
                    Blend(center.x + dx, center.y + dy, color, 0.6f);
            }
        }

        static bool Inside(int dx, int dy, int r2) => dx * dx + dy * dy <= r2;

        // Put/Blend recebem coordenadas de célula da grade e descartam o que cai fora da janela. O que elas desenham (pincel,
        // estacas, gotas, formigas de fallback) fica acima da luz: LightUnderOverlay ilumina o fundo antes.
        void Put(int x, int y, Color32 color)
        {
            x -= _originX;
            y -= _originY;
            if ((uint)x < (uint)_width && (uint)y < (uint)_height)
            {
                LightUnderOverlay(y * _width + x);
                _pixels[y * _width + x] = color;
            }
        }

        void Blend(int x, int y, Color32 color, float t)
        {
            x -= _originX;
            y -= _originY;
            if ((uint)x < (uint)_width && (uint)y < (uint)_height)
            {
                LightUnderOverlay(y * _width + x);
                _pixels[y * _width + x] = Color32.Lerp(_pixels[y * _width + x], color, t);
            }
        }

        /// <summary>Como <see cref="Blend"/>, mas sobre céu transparente pinta a cor com alfa (o cenário aparece atrás).</summary>
        void BlendOver(int x, int y, Color32 color, float t)
        {
            x -= _originX;
            y -= _originY;
            if ((uint)x >= (uint)_width || (uint)y >= (uint)_height)
                return;
            int i = y * _width + x;
            LightUnderOverlay(i);
            Color32 under = _pixels[i];
            if (under.a == 0)
                _pixels[i] = new Color32(color.r, color.g, color.b, (byte)(255 * t));
            else
                _pixels[i] = Color32.Lerp(under, new Color32(color.r, color.g, color.b, under.a), t);
        }

        // Cor e luz vêm dos campos serializados: mudar no Inspector com o jogo rodando redesenha tudo.
        void OnValidate() => _cachedGrid = null;

        void OnDestroy()
        {
            if (_itemSprites != null)
                Destroy(_itemSprites);
            if (_crackSprites != null)
                Destroy(_crackSprites);
            ReleaseTexture();
            if (_tileInstance != null)
                Destroy(_tileInstance);
            _atlas?.Destroy();
        }

        void ReleaseTexture()
        {
            if (_sprite != null)
                Destroy(_sprite);
            if (_texture != null)
                Destroy(_texture);
            if (_materialTexture != null)
                Destroy(_materialTexture);
            if (_itemTexture != null)
                Destroy(_itemTexture);
            _sprite = null;
            _texture = null;
            _materialTexture = null;
            _itemTexture = null;
        }
    }
}
