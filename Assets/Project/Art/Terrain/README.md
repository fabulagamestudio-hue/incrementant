# Atlas do terreno

Atlas RGB desenhado na [paleta mestra](../Palette/README.md) (etapa 5 do [documento 40](../../../../Docs/02_World_Art_UI/40_Direcao_de_arte_unificada_e_terreno_iluminado.md)). Formato e como o shader o usa: `AntFarmGuide.md`, "Atlas RGB". Prévia de cada linha repetida 2×2: [42_Atlas_do_terreno.png](../../../../Docs/02_World_Art_UI/42_Atlas_do_terreno.png). Maquete de uma sala de cada família construída, ao lado da mesma sala antes do reboco: [43_Salas_construidas.png](../../../../Docs/02_World_Art_UI/43_Salas_construidas.png).

> **Experimento 8x8 (branch `experimento/arte-8x8`, 2026-10-22):** `TerrainAtlas.png` (64 × 4480 desde o Hospital de 2026-12-07, 64 × 4352 desde a Escola de 2026-12-05, 64 × 4224 desde a pedra solta de 2026-12-04, 64 × 4160 desde a parede fortificada de 2026-12-03, 64 × 3840 desde o cogumelo de terra de 2026-10-23, antes 64 × 3776; desde as salas da fundição, da forja e dos armazéns de 2026-10-23, linhas de 64 × 64) e `GrassOverhang.png` (64 × 8) foram reduzidos pela metade com `../Source~/halve_pixel_art.py`. Os tamanhos abaixo e os geradores ainda são os de 16 texels por célula: rodar um gerador e depois o script de redução. Ver `AntFarmGuide.md`, "Arte 8x8". O contorno preto da terra e das folhas é desenhado pelo shader ("Contorno preto" no mesmo guia), não está nos PNGs.

| Arquivo | Conteúdo |
|---|---|
| `TerrainAtlas.png` | 64 × 4480 px no 8x8: 70 linhas de 64 × 64 (o gerador ainda produz linhas de 128 × 128), de baixo para cima: os materiais na ordem de `CellMaterial`, a parede de fundo e o par bloco/fundo de cada sala construída (`RoomStyle`). Atribuído em **Tile Atlas** do `AntFarmView` nas cenas AntFarm e MainMenu. Importação: sRGB, Point, sem compressão, sem mipmaps, Read/Write, tamanho máximo 8192 (com 4096 a Unity reduziria o PNG e o jogo cairia no atlas gerado) |
| `Source~/terrain_atlas.py` | Gerador do PNG e das duas prévias (a pasta com `~` não é importada pela Unity) |
| `GrassOverhang.png` | 128 × 16 px RGBA: a grama que passa do topo do bloco de grama para a célula vazia de cima (experimento de 2026-10-22; como o shader usa: `AntFarmGuide.md`, "Transbordo da grama"). Franja de moitas baixas e touceiras em leque, só verdes da paleta (21–27), alpha = folha. Atribuído em **Grass Overhang** do `AntFarmView` nas cenas AntFarm e MainMenu. Importação: sRGB, Point, Repeat, sem compressão, sem mipmaps |
| `WaterArt.png` | 64 × 120 px RGBA, desenhado direto em 8x8 (REQ-173, variante B aprovada em 2026-12-09): faixas de 8 texels de cima para baixo, 8 quadros da superfície da água (contorno 0, crista 31, espuma 45, corpo 30 com riscos 31, brilho 46), o corpo fundo (29 com riscos 30), o respingo da chuva (3 quadros de 8 × 8) e, nas faixas 10 a 14, a cuia da água guardada com 1 a 5 linhas de água (barro 9–11, contorno 0; 8 quadros de 8 × 8 por faixa; opção 2 escolhida em 2026-12-09). Alfa 255 = opaco, 128 = água (o shader usa **Water Opacity**). Como o shader usa: `AntFarmGuide.md`, "Arte da água". Atribuído em **Water Art** do `AntFarmView` nas cenas AntFarm e MainMenu. Importação: sRGB, Point, Repeat, sem compressão, sem mipmaps |
| `Source~/water_art.py` | Gerador do `WaterArt.png`, da gota `Art/Ants/Item_Water.png` e de uma prévia: `python -I "Assets/Project/Art/Terrain/Source~/water_art.py" Assets/Project/Art/Palette/MasterPalette.hex Assets/Project/Art/Terrain/WaterArt.png Assets/Project/Art/Ants/Item_Water.png [prévia.png]`. Falha se alguma cor sair da paleta |
| `Source~/grass_overhang.py` | Gerador do `GrassOverhang.png` e de uma prévia sobre o bloco de grama do atlas: `python -I "Assets/Project/Art/Terrain/Source~/grass_overhang.py" Assets/Project/Art/Palette/MasterPalette.hex Assets/Project/Art/Terrain/GrassOverhang.png [prévia.png] [TerrainAtlas.png]` |

## Como refazer

```bash
python -I "Assets/Project/Art/Terrain/Source~/terrain_atlas.py" Assets/Project/Art/Palette/MasterPalette.hex Assets/Project/Art/Terrain/TerrainAtlas.png Docs/02_World_Art_UI/42_Atlas_do_terreno.png Docs/02_World_Art_UI/43_Salas_construidas.png
```

Precisa de Python com `numpy` e `Pillow`. O script falha se alguma cor sair da paleta. Cada linha é uma função com sementes fixas (`build()`): mudar uma linha não mexe nas outras. Também dá para pintar o PNG à mão, desde que o tamanho, a ordem das linhas e a paleta continuem os mesmos.

## O que cada linha desenha

| Linha | Material | Desenho | Cores (índices da paleta) |
|---|---|---|---|
| 1 | Terra | Manchas em 3 tons com relevo e pedrinhas cinza | 3, 9, 10; pedrinhas 17, 18, 20 |
| 2 | Grama | Manchas de verde | 23, 24, 25 |
| 3 | Areia | Pontilhado em dois tons e grãos soltos | 5, 6, 7, 15, 16 |
| 4 | Pedra | Pedras (Voronoi) com frestas escuras e luz no alto | 1, 17–20 |
| 5 | Terra despejada | Torrões soltos e arredondados | 3, 9–12 |
| 6 | Rocha-mãe | Blocos grandes quase pretos | 0, 1, 17 |
| 7, 8 | Terra e areia compactadas | Camadas horizontais onduladas | 4, 5, 9 / 5, 6, 7 |
| 9 | Terra mole | Manchas escuras com brilho úmido | 1–4 |
| 10–13 | Plantas e restos de planta | Riscos de fibra (vertical na grama, diagonal na folha) | 7, 9, 23–27 |
| 14–16 | Entulho, resíduo, restos de cupim | Pedaços com relevo | 0–5, 8–11, 17, 18 |
| 17 | Cogumelo luminoso (2026-10-23) | O cogumelo dos pulgões (permanente): chapéu dourado com pontos claros e caule creme, um por célula (8 × 8 texels repetidos a cada célula, como as ferramentas), sobre o fundo escuro do túnel; o shader soma a emissão. Desenhado por `Source~/glow_mushrooms.py` | 1, 11–16 |
| 18 | Serapilheira (REQ-070, 2026-10-23) | Folhas secas sobrepostas com nervura e luz na borda, gravetos miúdos sobre húmus. No 8x8 foi gerada a 16 texels, reduzida com `halve_pixel_art.py` e inserida no PNG atual (as outras linhas não foram regeradas) | 1–5, 8–13 |
| 19 | Terra adubada (REQ-070) | Terra escura com torrões, palha picada e pontas de folha em traços de 2 texels (para sobreviver à redução a 8) | 1–4, 6, 7, 25 |
| 20 | Néctar (REQ-070) | Mel âmbar com bolhas de luz; só no bloco carregado e no item | 7, 12, 13, 15, 16 |
| 21–23 | Minérios de cobre, ferro e ouro (REQ-071; refeitos em 2026-10-23) | A pedra com pepitas do metal, em contorno escuro de 2 texels, luz no alto/esquerda, facetas em dois tons e brilhos | pedra 0, 1, 17–20; cobre 7, 8, 12, 16, 34; ferro 18, 31, 44–46 (pepitas claras de aço, para destacar da pedra); ouro 11–13, 16, 46 |
| 24–26 | Barras de cobre, ferro e ouro (REQ-071; refeitas em 2026-10-23) | Lingotes de 32 × 16 texels (16 × 8 no 8x8) em fileiras alternadas, borda escura, topo claro, lado e base na sombra, brilho no topo; só no bloco carregado e no item guardado | cobre 7, 8, 11, 12, 16, 32, 34; ferro 0, 17–19, 44–46; ouro 8, 10–13, 16 |
| 27–35 | Ferramentas (27–29), armas (30–32) e armaduras (33–35) de cobre, ferro e ouro (REQ-071; refeitas em 2026-10-23) | Um objeto de 8 × 8 texels por célula sobre fundo escuro: picareta, espada e escudo com bossa central, na cor do metal, com cabo de madeira; só no bloco carregado e no item guardado | cobre 1, 4, 5, 7, 8, 12; ferro 0, 4, 5, 18, 44, 46; ouro 2, 4, 5, 11, 13, 16 |
| 0, 36 | Vazio e parede de fundo | Tom do túnel com poucas manchas escuras | 0, 1, 2 |
| 51–58 | Bloco e fundo das salas da fundição, da forja e dos armazéns de armas e de armaduras (2026-10-23) | Fundição: tijolo refratário e brasa nas frestas. Forja: pedra escura com rebites e brilho do fogo. Armas: tábuas e cabideiro. Armaduras: painéis claros e tecido azul. Inseridas no fim do PNG atual, reduzidas a 8 | 0–2, 8, 32–34; 0, 1, 8, 17, 18, 20, 33; 1–4, 9, 10, 18; 1, 3–6, 14, 29, 30 |
| 60, 61 | Bloco e fundo da Escola (REQ-112, etapa 4 do documento 50, visual escolhido pelo desenvolvedor em 2026-12-05) | Bloco: lajota de barro escuro polido, uma por célula, junta escura, bisel claro no alto/esquerda e brilho diagonal. Fundo: lousa verde-escura de 4 × 1 células com moldura de madeira, desenhos de giz (formiga, seta, contagem riscada, linha de "texto", cruz do nutriente), calha com toco de giz e duas carteiras embaixo, a cada 4 × 2 células. Desenhadas em `terrain_atlas.py` (`school_block`/`school_back`) na grade de 8 texels e ampliadas 2x, para `halve_pixel_art.py` devolver o desenho exato; inseridas no PNG atual antes do cogumelo de terra | 1–5, 9 / 1–4, 9, 10, 14–16, 21, 22 |
| 62, 63 | Bloco e fundo do Hospital (REQ-145, 2026-12-07) | Bloco: azulejo creme vitrificado, quatro por célula, rejunte 19, brilho no canto de cima/esquerda e friso vermelho a cada duas células. Fundo: parede calma com lambri de azulejo creme embaixo de cada duas células, faixa vermelha sobre ele e uma placa clara com a cruz vermelha a cada 4 × 2 células. Desenhadas em `terrain_atlas.py` (`hospital_block`/`hospital_back`) na grade de 8 texels e ampliadas 2x; reduzidas com `halve_pixel_art.py` e inseridas no PNG atual antes do cogumelo de terra (as outras linhas conferidas iguais). [Prévia da sala](../../../../Docs/02_World_Art_UI/Hospital_sala_construida_2026-12-07.png) | 14–16, 19, 33 / 1–3, 14–16, 33 |
| 65–69 | Parede fortificada (REQ-104, 2026-12-03; linhas 60–64 até a Escola, 63–67 até o Hospital) | `CellTileArt.FortifyRow(valor)`, um por valor de `Fortification`, desenhadas direto em 8x8 por `Source~/fortified_walls.py` (acrescenta as cinco linhas a um PNG de 60 ou redesenha num de 65; `python -I "Assets/Project/Art/Terrain/Source~/fortified_walls.py" Assets/Project/Art/Palette/MasterPalette.hex Assets/Project/Art/Terrain/TerrainAtlas.png [prévia.png]`). Unidades alinhadas à grade, como as salas: terra batida em blocos de taipa de 1 célula com a linha da socagem e pedrinhas; pedra em silhares de ½ célula, amarração corrida, argamassa escura; cobre, ferro e ouro em placas de 1 célula com bisel claro no alto/esquerda, fresta escura embaixo/direita, quatro rebites e risco de brilho em algumas (pátina verde no cobre, ferrugem no ferro) | 2–4, 9, 10, 18, 20 / 1, 17–20 / cobre 7, 8, 12, 32, 34, 42; ferro 0, 8, 17, 18, 44, 45; ouro 7, 8, 11–13, 16 |
| 64 | Cogumelo luminoso de terra (2026-10-23; linha 59 até a pedra solta, 60 até a Escola, 62 até o Hospital) | A linha antes das fortificações (`CellTileArt.SoilGlowRow`): o cogumelo passageiro, feito com terra quando a colônia ainda não fabrica cogumelo. Mesma silhueta do 17, mas chapéu em tons de terra, brilho fraco e torrões na base. A célula `GlowMushroom` com `PixelGrid.IsFleetingGlow` grava este id na textura de materiais; o shader o trata como emissivo (`_SoilGlowEmission`). Desenhado por `Source~/glow_mushrooms.py` | 1, 3, 4–7, 9, 14 |

Luz de cima à esquerda: as formas clareiam no alto/esquerda e escurecem embaixo/direita. Nenhum padrão de material marca a borda do tile, então a repetição a cada 8 células fica disfarçada.

### Salas construídas (REQ-058, 2026-10-22)

Um par por `RoomStyle` (bloco, depois fundo), logo depois da parede de fundo (linhas 38 a 63 no atlas atual). Os cinco depósitos usam o mesmo par. As formigas rebocam com o bloco as paredes de terra em contato com o vão da sala (em volta e dentro da área pintada) e, com a sala pronta, o vão mostra o fundo (regras em `Scripts/Runtime/Colony/BuiltRoomsGuide.md`).

- **Bloco:** a terra que as formigas põem nos slots. Diferente dos materiais, é feito de unidades regulares com a junta alinhada à grade das células, para o construído se distinguir da terra natural; um slot isolado mostra unidades inteiras.
- **Fundo:** a parede da sala construída. Parte do tom do túnel, um degrau mais claro e calmo (índice 2 em vez de 1), com o motivo da família; o shader ainda o suaviza com **Back Detail**.

| Linhas | Sala | Bloco | Fundo | Cores (índices da paleta) |
|---|---|---|---|---|
| 19, 20 | Rainha | Lajota clara de 1 célula, chanfro largo, losango dourado embutido | Reboco com treliça de losangos em sulco e cravos dourados | 3, 5, 6, 11–15 / 1–3, 11, 12 |
| 21, 22 | Cultivo | Torrões de húmus de ½ célula com folha picada e fio de fungo | Rede de micélio claro com nós de fungo | 1–5, 15, 24, 25 / 1–4, 14 |
| 23, 24 | Berçário | Almofadas creme de ½ célula, quinas cortadas | Nichos redondos (berços) em favo, um por célula | 5, 6, 14–16 / 0–3 |
| 25, 26 | Resíduos | Crosta escura em fiadas tortas, ferrugem e cascalho | Parede encardida com escorridos | 0–3, 8, 17 / 0–3 |
| 27, 28 | Orvalho | Ladrilho de pedra vidrado de 1 célula, reflexo, gota e junta úmida | Manchas de umidade, escorridos azulados e gotas | 1, 17–20, 29–31 / 0–3, 29–31 |
| 29, 30 | Fazenda | Trançado de fibra (cesto) em retalhos de ½ célula | Musgo escuro e pingos de melada | 9, 22–25 / 1–3, 7, 22, 23 |
| 31, 32 | Depósito | Tijolos de barro cozido em amarração corrida, dois por célula | Prateleiras a cada 2 células e esteios a cada 4 | 2, 9–12 / 0–4 |
| 60, 61 | Escola | Lajota de barro escuro polido de 1 célula | Lousa com giz, calha e carteiras a cada 4 × 2 células | 1–5, 9 / 1–4, 9, 10, 14–16, 21, 22 |
