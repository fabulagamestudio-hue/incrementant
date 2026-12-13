# Elementos de cenário — pixel art

> **Experimento 8x8 (branch `experimento/arte-8x8`, 2026-10-22):** os 38 PNGs refinados (Clovers, DryLeaves, Flowers, Grains, Pebbles; flores e trevos saíram deste grupo em 2026-12-13, ver "Flores por células" e "Trevos por células") estão com metade do tamanho descrito abaixo, a 8 px por célula (`../Source~/halve_pixel_art.py`), e com contorno preto de 1 texel por dentro (`../Source~/outline_pixel_art.py`). Os legados de 6 PPU (Mushrooms, Tufts, Twigs) não mudaram: 1 pixel deles = 1 célula, e o shader `SceneryCells` desenha cada célula a 8 texels com o contorno preto (antes 16). Os exportadores ainda geram a 16. Ver `Scripts/Runtime/AntFarm/AntFarmGuide.md`, "Arte 8x8" e "Contorno preto". Desde 2026-10-23 os gravetos do jogo são montados por peças ([`../SceneryKits/`](../SceneryKits/README.md)); os PNGs de `Twigs/` só voltam se o campo **Twig Kit** do `SurfaceSceneryView` ficar vazio.

## Grama alta por células (2026-12-13)

Os dez PNGs de `Grass/` e os oito de `Tufts/` usam 6 PPU e um pixel por célula. Mantenha o fundo transparente e deixe o contorno para o shader. O pivô fica no centro da base, na linha do chão: é a coluna de onde a planta cresce. O importador escolhe a escala pela pasta, inclusive em imagens de 64 × 128 pixels.

As 18 variantes de grama colhível (dez `Grass` e oito `Tufts`) são pintadas no padrão do `Tuft_00` desenhado à mão, aprovado em 2026-12-13: fio de luz na borda esquerda, nervura clara que cruza a folha em diagonal, vinco escuro logo depois, lado escuro em dois tons e sombra de contato só nas três linhas de baixo. A textura de fibra não está no PNG: o shader `SceneryCells` a lê da linha `PlantGrass` do atlas do terreno (`AntFarmGuide.md`, "Fibra da grama colhível").

- `python Source~/tuft_00_hand.py` refaz o `Tuft_00`, com as bordas de cada folha escolhidas à mão.
- `python Source~/grass_hand.py [pasta_de_prévia]` repinta as outras 17 a partir dos originais de [Grass8PPU](Source~/Grass8PPU/) e [Tufts6PPU](Source~/Tufts6PPU/). Ele acompanha cada folha da ponta até a base (onde as folhas se juntam, as bordas seguem a inclinação que tinham) e põe na frente a mais clara do original. Mantém tamanho e pivô.
- `Source~/grass_cells.py` só fornece a redução dos originais de 8 PPU a uma célula por pixel (`convert_cells`). Rodá-lo direto volta à conversão anterior, reprovada em 2026-12-13.

## Flores por células (2026-12-13)

Os quatro PNGs de `Flowers/` também usam 6 PPU e um pixel por célula, sem contorno pintado. `python Source~/flower_hand.py [pasta_de_prévia]` refaz as quatro a partir dos originais de [Flowers8PPU](Source~/Flowers8PPU/). O caule é redesenhado sobre a linha central do original suavizada, com largura constante; caule e folhas são lisos, com luz à esquerda e sombra à direita em tons vizinhos da rampa da grama. As pétalas são claras no meio e um tom abaixo nas bordas, as de trás um tom mais escuras, e o miolo é uma cúpula com luz no alto à esquerda. Nervura no caule, linhas escuras entre pétalas e recortes nas pontas foram reprovados em 2026-12-13 ("metálica/pontiaguda"). O pivô fica no centro da coluna da raiz.

## Trevos por células (2026-12-13)

Os seis PNGs de `Clovers/` seguem o padrão das flores: 6 PPU, um pixel por célula, sem contorno pintado. `python Source~/clover_hand.py [pasta_de_prévia]` refaz os seis a partir dos originais de [Clovers8PPU](Source~/Clovers8PPU/). Do original ficam só a silhueta (suavizada) e a divisão em três folíolos. Cada folíolo é repintado em blocos sólidos: a nervura central, da base à ponta no tom mais claro e com uma curva leve, divide a metade de cima (luz) da de baixo (sombra); as laterais são traços de uma célula, um tom acima de cada metade, irregulares como à mão: de dois a quatro por lado, cada um com posição, ângulo, curva, comprimento e um leve tremor próprios (semente fixa por trevo, então o resultado se repete); borda um tom abaixo; o folíolo de trás leva sombra de contato onde os da frente o cobrem. O caule é redesenhado como o das flores, um tom mais escuro. Reprovados em 2026-12-13: a cúpula lisa sem nervura ("bolha") e manter as manchas do original sem o contorno ("irregular demais para pixel art feita à mão"). O pivô fica no centro da coluna da raiz, na altura do pivô original.

## Atualização de 2026-10-21 — Pebbles

As 14 [pedras](Pebbles/README.md) foram refinadas a 16 pixels por célula, com tamanho físico preservado, no estilo das formigas. São desenhadas como sprites separados da máscara de navegação, sem ampliar a camada inteira. Fontes, prompts e reexportação em `Source~/Pebbles`. O restante desta página descreve a entrega anterior e as famílias que continuam no caminho legado.

## Entrega de 2026-10-18

Arte revisada em 2026-10-18 (REQ-026), usando `image_gen.imagegen` integrado e os PNGs anteriores como referência. [Prompts e processamento](../PixelArtGeneration.json).

| Pasta | PNGs | Detalhes |
|---|---|---|
| `Clovers/` | 6 | Nervuras, volumes e luz nas folhas |
| `DryLeaves/` | 6 | Nervura central, dobras e bordas secas |
| `Flowers/` | 4 | Pétalas sobrepostas, miolo e folhas |
| `Grains/` | 8 | Pequenos planos de luz e fendas |
| `Grass/` | 10 | Lâminas sobrepostas e reflexos nas bordas |
| `Mushrooms/` | 8 | Volume do chapéu, lamelas e fibras do caule |
| `Pebbles/` | 14 | Facetas, fissuras e variação mineral |
| `Tufts/` | 8 | Dobras e separação das folhas |
| `Twigs/` | 5 | Casca, nós e pontas partidas |

Os 69 arquivos mantêm nomes, dimensões, GUIDs e pivôs. Foram preparados com amostragem nearest-neighbor, paleta conjunta de até 24 cores por família (pedras 16, grãos 8) e alpha exclusivamente 0/255. Não há pixels de borda semitransparentes. A escala existente `SceneryStamp.ArtScale = 6` foi preservada.

Importação: `SceneryArtImporter` usa filtro Point, sem mipmaps nem compressão, leitura habilitada e 6 pixels por unidade. Formato e integração: [AntFarmGuide.md](../../Scripts/Runtime/AntFarm/AntFarmGuide.md), seção "Elementos isolados". As formas das plantas e as áreas caminháveis seguem a máscara da nova arte; os desenhos mantêm enquadramento e proporções, mas não uma máscara idêntica à provisória.

O menu de exportação procedural sobrescreve a arte revisada se acionado. O setup exporta apenas pastas vazias. Editar durante o Play só afeta a biblioteca no próximo Play.

Validação: dimensões, alpha binário, paletas e metadados conferidos nos 141 PNGs da entrega (1.390.673 pixels); prévia das nove famílias inspecionada. Nenhuma build gerada. A validação em jogo está registrada separadamente em ART-010, `Production/ART.md`.
