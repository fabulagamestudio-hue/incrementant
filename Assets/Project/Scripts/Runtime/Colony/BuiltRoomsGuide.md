# Guia — Salas construídas (REQ-058)

Pedido do desenvolvedor: quando uma sala é construída, o visual dela muda; as formigas põem terra nos slots do ambiente. Decisões de 2026-10-22: um visual por família (os cinco depósitos dividem um), bloco e fundo por família, slots nas paredes de terra **em contato com o vão** da sala, **só visual** e o fundo aparece **com a sala pronta**. Na primeira versão (mesmo dia) o teto e a terra dentro da área pintada ficavam naturais; o desenvolvedor pediu, depois de jogar, para converter também as paredes de dentro e todas as que encostam no ambiente.

Código: `Colony/AntColony.Lining.cs` (slots, sala pronta, reboco e a classe `RoomLining`); camadas na grade em `World/PixelGrid.cs` (`GetLining`/`SetLining`, `IsRoomFinished`/`SetRoomFinished`); desenho em `AntFarm/AntFarmView.cs` (`ComputeCell`) e no shader `Materials/TerrainTiles.shader`; arte e linhas do atlas em `Art/Terrain/README.md` e `AntFarm/CellTileArt.cs` (`RoomStyle`, `StyleOf`, `RoomBlockRow`, `RoomBackRow`). Testes: `Tests/EditMode/RoomLiningTests.cs` e `Tests/EditMode/RoomFinishTests.cs` (entradas e sala incompleta, REQ-110).

**REQ-110 (decisões do desenvolvedor em 2026-12-04):** a sala pronta deixou de ser só visual. Sala incompleta produz a 25% e o depósito incompleto perde o bônus de capacidade da árvore; as entradas são as bocas de túnel, sem bloco "porta". Ver "Sala pronta" e "Sala incompleta".

## Slots

A partir de cada célula **vazia** (o vão) de uma sala pintada, são slots as 8 vizinhas (piso, teto, lados e quinas; `AntNavigation.Dx`/`Dy`) que:

- são terra que dá para rebocar (`RoomLining.CanLine`: terra, grama, areia, terra despejada, lama e as compactadas; pedra, rocha-mãe, plantas, restos e cogumelo ficam como estão);
- estão no formigueiro (no solo original ou abaixo dele);
- não têm marca de escavação (vão virar túnel);
- dentro de uma área pintada (parede de dentro: terra pintada que não foi cavada, ou de outra sala encostada), não são terra fofa (`Spoil`) nem canteiro: a terra fofa ali é o canteiro ou o teto da sala Gotas de Orvalho, posta de propósito pelas formigas.

Célula vazia em volta da sala (boca de túnel) nunca é slot. Só a camada que encosta no vão é slot: depois de rebocada, a terra atrás dela não encosta no vão. Como o slot já é sólido, rebocar não fecha passagem nem tira células vazias da sala: berçário, depósitos, vagas de adulta e o resto contam o mesmo vão de antes.

## Obra

O reboco é obra (seção **Obra** do painel da colônia), pelo mesmo caminho das marcas de construção:

1. `UpdateRoomLining` (rodada de campos, etapa da obra) refaz `_liningSlots` quando a pintura (`MarkVersion`), a estrutura ou o reboco (`LiningVersion`) mudam. Desde 2026-12-08 (A3 do [PerformanceGuide](../../PerformanceGuide.md), seção 0.3), `RefreshRoomLining` só chama a varredura se alguma entrada dela mudou: a versão dos blocos com sala (`PixelGrid.GetChunkVersion`, material e forma, e `GetChunkMarkLiningVersion`, marca de escavação e reboco, ambas com 1 célula de folga), a pintura de qualquer sala (`PixelGrid.RoomPaintVersion`), a área ativa e os dois ajustes. Sem mudança, só as versões globais avançam, como a varredura faria. **Cuidado:** a varredura lê as células das salas e a margem de 1 em volta; uma entrada nova dela (outro dado da grade) precisa tocar uma dessas versões, senão a sala deixa de ser revista.
2. `AddLiningSources` (dentro de `BuildConstructionFields`) põe no campo da obra as células caminháveis ligadas à saída ao lado de cada slot; o slot já reservado só entra na fila de espera. Conta os slots alcançáveis (`_liningReachable`). **Prioridade:** construção primeiro (decisão do desenvolvedor em 2026-10-22, depois de, em jogo, as salas não serem rebocadas quando o reboco esperava as automatizações). A obra marcada e o reboco das salas são escolhas pontuais do jogador e dividem o mesmo campo, sem ordem entre si. A comum (e quem age como ela) tenta construir logo depois do socorro às soterradas, antes do cuidado das salas, do ovo, da rega, da comida da rainha, de cavar e do abastecimento automático (`TryTaskWork`, passo 22); a escavadora cava antes de construir, e cuidadora e jardineira ficam no papel delas. O reboco não espera os canteiros, o teto do orvalho, a área de resíduos nem o depósito de construção encher: com depósito, usa a terra guardada nele.
3. A obra pedida (`BuildWorkCount` = marcas de construção + slots alcançáveis) vale para aceitar o pedido (`TryBuildWork`), a demanda da seção Obra, o depósito de construção (`ExtraWanted`) e o campo da pilha com depósito.
4. A formiga pega a terra como na obra (pilha solta de fora, ou o depósito de construção se houver), leva até o slot e o reserva (`TryStartPlace`). Em `FinishPlace`, alvo sem marca de construção é reboco (`FinishLining`): a célula vira o compactado do que ela levava (`CellMaterials.ToPacked`) e recebe o reboco do ambiente (`LiningKindAt`: o da própria célula, se ela for parede de dentro da área pintada, ou o do vão que encosta nela).

O reboco some quando o material da célula muda (`PixelGrid.Set`): cavada, ou terra que vira lama encostada na água. O slot volta a pedir terra.

## Sala pronta

`ScanRoomPart` percorre cada trecho conectado de um ambiente (vizinhança de 4 lados, como o limite de pintura). O trecho fica pronto quando tem vão, nenhum slot sem reboco, nenhuma célula com marca de escavação e **nenhuma entrada larga demais**. As células dele (vão e paredes pintadas) recebem `SetRoomFinished` (estado derivado, refeito a cada rodada que muda algo; não vai para o save).

**Entradas (REQ-110).** Entrada é toda célula vazia **fora** do trecho que encosta no vão (8 direções): boca de túnel, vão de outra sala encostada, céu. `HasWideEntrance` junta essas células em grupos (8 direções); um grupo com mais de `ColonySettings.MaxEntranceWidth` células é buraco na parede e a sala não fica pronta. O número de entradas não tem limite. Assim um túnel de 1 ou 2 células é porta; uma sala pintada só em parte de um salão cavado, ou com um lado aberto, nunca fica pronta. **Exceção do tutorial (REQ-182, 2026-12-10):** `AntColony.MakeRoomReady(x, y)` marca uma célula; a cada varredura, o trecho que a contém é cavado por inteiro na hora e o contorno vira parede rebocada com uma entrada só (`ShapeReadyRoom`, pedido de 2026-12-11; regras no [TutorialGuide](../Tutorial/TutorialGuide.md), etapa Sala de folhas), e o trecho fica pronto. A marca vale até o fim da sessão e não vai para o save; o reboco feito vai. **Largura da porta (pedido do desenvolvedor em 2026-12-05):** a entrada é passagem da rainha, então vale até a largura dela (**Queen Clearance** y, 3) mais **Entrance Margin** (2): 5 células hoje (antes, **Max Entrance Width** fixo em 2; o campo antigo pode sobrar nas cenas até a Unity salvá-las de novo).

## Sala incompleta (REQ-110)

Fora de sala pronta, `AntColony.RoomRate(x, y)` vale **Unfinished Room Rate** (`ColonySettings`, 0,25); dentro, 1. Cada relógio de produção multiplica o passo pelo ritmo da célula onde a produção acontece:

| Ambiente | Onde | Célula que decide |
| --- | --- | --- |
| Sala da rainha | `BroodContext.LayRate` (`AntColony.LayRate`) | a da rainha; fora da sala (Q3), sempre o corte |
| Berçário | `BroodContext.SlotRate` em `BroodCycle.AdvanceBrood` | o ponto do berçário da cria; no colo, ritmo normal |
| Nutrientes | `PixelGrid.AdvanceBedGrowth` (`unfinishedRate`) e `ShaveBedGrowth` da jardineira | o canteiro |
| Gotas de Orvalho | `AntColony.DewRoomRate` em `TickDew` | média dos pontos de queda (o relógio é único) |
| Resíduos | `TickWaste` e o corpo em `AntColony.Corpses.cs` | a célula do item / do corpo |
| Fazenda | `TickFarm` (cria: primeira baia livre; ordenha: baia do pulgão) | a baia |
| Fundição e forja | `TickFurnaces`/`TickAnvils` | a célula à frente da boca do forno / da bigorna |

Os depósitos que só guardam não têm produção: fora de sala pronta perdem o bônus de capacidade da árvore (D1/D+1) e guardam um item por célula (`PixelGrid.CellCapacity`, chave `PixelGrid.UnfinishedRoomPenalty`, ligada pela colônia). A pilha que já passava disso fica inteira e só não aceita mais. Os postos de vigia ficam na superfície, onde não há reboco, e não entram na regra.

**Dica na tela (2026-12-05).** Com "Mostrar ambientes" ligado, a dica do ambiente sob o mouse (`HudTooltipTexts.PaintedRoom`) diz, logo abaixo do nome, se **aquele trecho** está pronto e, se não, o efeito (produz a 25% ou guarda sem o bônus da Evolução) e o que falta: cavar a sala, terminar a escavação marcada, rebocar N paredes ou estreitar a entrada (túneis de até 2 células). O motivo vem de `AntColony.RoomIssuesAt(x, y, out lining)` (`RoomIssue`: `NotDug`, `Digging`, `Lining`, `WideEntrance`), gravado por trecho em `ScanRoomPart` junto com a varredura; `RoomLining.Produces` separa os ambientes que produzem dos depósitos. Postos de vigia e a regra desligada não mostram a linha.

**Desligar:** `Unfinished Room Rate` = 1 desliga o ritmo e o corte de capacidade. Os testes cujo assunto não é a sala pronta usam `RoomFinishTests.WithoutRoomPenalty()`.

## Desenho

- **Bloco:** célula com reboco grava no R de `_CellMaterials` a linha `RoomBlockRow` da família e, como cor, a da terra com o tom da célula (a cor de referência da linha). Sem Tile Material, a célula mostra a cor do material, como antes.
- **Fundo:** célula vazia de sala pronta grava `RoomBackRow`. O shader trata essas linhas (as pares depois da parede de fundo) como vazio: sombra de canto e luz mínima do túnel, com a arte da família. A pintura da sala (opção **Mostrar ambientes**) continua por cima.

## Save

Versão 25: o reboco vai nos bits 3-6 do bloco `Marked` (`RoomLining.KindOf` = ambiente + 1). Saves anteriores têm 0 ali e voltam sem reboco; as formigas rebocam de novo. Não renumerar `PaintRoom` sem migrar o save. Versão 53: o reboco vai também inteiro, um byte por célula no fim do arquivo (`GameSnapshot.Linings`), porque os 4 bits não cabiam a forja (16) e os ambientes depois dela (KI-061); os bits de `Marked` só valem para saves anteriores.

## Como estender

- **Famílias da fundição, da forja e dos armazéns de equipamento (pedido do desenvolvedor em 2026-10-23, depois do teste de jogo):** `RoomStyle.Smelter`, `Forge`, `Armory` e `Wardrobe` (linhas 51 a 58 do atlas). Fundição: tijolo refratário vermelho com fuligem e brasa nas frestas do fundo. Forja: pedra escura com cinta e rebites e o brilho do fogo no fundo, com tenazes penduradas. Armas: tábuas verticais e, no fundo, tábuas com cabideiro. Armaduras: painéis de madeira clara e tecido azul em trama. Os outros depósitos (alimentos, construção, água, areia, cogumelos, serapilheira, néctar e minério) seguem com a família `Store`.
- **Família da Escola (REQ-112, 2026-12-05):** `RoomStyle.School` (linhas 60 e 61 do atlas): lajota de barro escuro polido no reboco e, no fundo, lousa com giz e carteiras.
- **Visual próprio para um depósito:** acrescente a família no fim de `RoomStyle` (o par entra antes do cogumelo de terra, que e as fortificações sobem 2 linhas; atualize `OLD_ROWS` de `glow_mushrooms.py` e `fortified_walls.py` e `FIRST_ROW` de `Art/UI/Source~/fortify_icons.py`), o par no gerador do atlas (`Art/Terrain/Source~/terrain_atlas.py`) e o caso em `CellTileArt.StyleOf`.
- **Produção nova num ambiente:** multiplique o passo do relógio por `RoomRate` da célula onde ela acontece (ver "Sala incompleta"); um bônus novo de depósito deve olhar `IsRoomFinished`.
- **Deixar alguma parede natural** (ex.: o teto): filtrar a direção em `ScanRoomPart` (o laço das 8 vizinhas) e em `LiningKindAt`.

## Cuidados

- Os slots seguem o vão de fato: terra pintada e ainda não cavada (sem marca) que encosta no vão é rebocada como parede de dentro; a que está atrás dela, não.
- Sem terra solta lá fora nem depósito de construção com terra, o reboco espera (como qualquer obra).
- O reboco e as marcas de construção dividem as mesmas formigas da seção Obra; muitos slots podem atrasar a obra que o jogador marcou.
- Enquanto houver obra ou reboco, as comuns deixam de cuidar das salas, levar ovo, regar e alimentar a rainha; muitos slots de uma vez (pintar várias salas) seguram esse trabalho até a obra acabar. O limite da seção Obra no painel da colônia controla quantas formigas vão.
- Com depósito de construção, o reboco gasta a terra guardada: a obra marcada depois pode esperar terra nova.
- A célula de entrada conta também quando é o vão de outra sala encostada: duas salas que dividem um vão largo ficam incompletas.
- Uma entrada no limite da largura que chega em diagonal (escada) pode somar 1 célula a mais encostada e contar como buraco.
- A dica do motivo só aparece com "Mostrar ambientes" ligado (é a dica do mapa); sem ela, o jogador vê a diferença pelo fundo da sala pronta.
- Testes das automatizações (canteiros, orvalho, depósitos, resíduos) começam com as salas já rebocadas (`RoomLiningTests.LineAllRooms`): sem isso, a construção leva a terra antes.
