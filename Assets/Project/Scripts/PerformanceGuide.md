# Guia de desempenho: rumo a 5000 formigas

Análise feita em 2026-12-07 a pedido do desenvolvedor, só por leitura de código e da captura do painel F11 (172 formigas, 50 fps; a captura foi no editor, confirmado pelo desenvolvedor em 2026-12-08). As seções 1 a 6 são dessa análise, **sem código alterado nem medição nova**; o que já foi feito está na seção 0. Na análise, cada ponto diz se foi verificado no código ou se é estimativa. Bugs e medições antigas continuam em [KnownIssues.md](KnownIssues.md) (KI-002, KI-004, KI-016, KI-020, KI-023, KI-039, KI-051, KI-053, KI-054); como a simulação funciona está no [AntFarmGuide](Runtime/AntFarm/AntFarmGuide.md).

## 0. Andamento (2026-12-08)

Primeiro lote da Fase 0 e da Fase 1 feito, sem mudar comportamento: o benchmark chega ao **mesmo estado** (impressão digital da grade e das formigas igual em 4 pontos de 20 s) antes e depois de cada mudança.

| Item | O que mudou | Efeito medido no benchmark (quicksave de 234 formigas, editor, 20 s) |
|---|---|---|
| Fase 0 | `SimBenchmark` (editor, seção 7), totais em `SimProfiler` (`TotalMs`, `MarkTotalMs`) e tempo por marca de decisão da ociosa | — |
| B1 | `NearestSeekSpot` e `TracePathParents` leem os vetores crus (`WalkabilityMap.WalkableCells`, `PixelGrid.MarkedRaw`) e só chamam a checagem completa do alvo quando algum vizinho está marcado; a ordem da busca é a mesma | Formigas 4,83 → 1,10 ms/passo; pior passo 232 → ~60 ms. A busca longa continua visitando ~27 mil células, agora em ~1,5 ms |
| A2 | `BuildDepotFields` numa passada só para os 16 tipos (vetor cru do tipo de sala e da caminhabilidade) | Campos de depósito ~1,1 s → ~0,35 s em 20 s |
| (novo) | `UpdateRoomLining`: carimbo por célula no lugar do `HashSet` das células vistas | ~650 → ~540 ms em 20 s |
| B2 | Censo por papel (`RoleCensus`, refeito no preparo do passo e ajustado em `Spawn`, `RemoveAnt` e `Graduate`) para `HasRole` e a cuidadora do ovo; contagem de soterradas (`SetBuried`) para `TryStartRescue` não varrer a colônia | Sem efeito visível com 234 formigas (o ganho é contra o N² com milhares) |
| B6 | Medição por formiga (`StepAntMeasured`) só com `SimProfiler.PerAntDetail`, ligado pelo painel F11 aberto | Desprezível com 234 formigas |
| C2 | `AntSwarmView.SetCullView`: formiga fora da vista (folga de 4 células) não é animada nem desenhada; quem está no bicho-pau segue sempre | Não medido no benchmark (é desenho); conferir no F11 em Play Mode |

Total do passo de simulação: **10,5 → ~5,0 ms** no mesmo save (editor, Mono).

Três descobertas do benchmark que mudam a ordem da seção 6:

- **A rodada de campos é ~80% coleta de origens, não `FlowField.Update`.** Em 20 s, 146 rodadas custaram ~2,3 s; só ~0,55 s foram atualização de campo. O resto são as varreduras da grade de cada `Build*Fields` e o reboco das salas, que rodam a cada rodada porque `StructureVersion` muda o tempo todo. A sujeira por campo (A3) ataca isso direto e passa a ser o próximo item de maior retorno.
- **O custo da ociosa estava quase todo na busca longa por trabalho livre (B1)**: em 20 s, 603 buscas, 243 delas batendo no teto de 40 mil células sem achar nada. A busca ficou ~4x mais barata, mas o número de buscas não mudou. O passo seguinte é não repetir a busca que acabou de falhar perto dali (orçamento por passo ou campo compartilhado).
- A água (0,77 ms/passo) e a física granular (0,42) já pesam tanto quanto as formigas nesse save.

### 0.1 Frame real em Play Mode (2026-12-08, depois do primeiro lote)

Medido no editor (Unity 6000.3, DX12, Game view 1920×1080, sem vsync, velocidade 1x), com o save de referência de 234 formigas carregado por `LoadGame`. Sonda em `Application.onBeforeRender` lendo `ProfilerRecorder` (marcadores da Unity e do URP) e os totais do `SimProfiler` a cada frame; quatro janelas de 1500 a 1800 frames em momentos diferentes da mesma partida.

| Parte do frame | ms/frame (média) | Leitura |
|---|---|---|
| Frame inteiro | 9,5 a 16,7 (60 a 105 fps) | A média é boa; o problema é a **irregularidade**: p90 16 a 36 ms, 4 a 10 frames/s acima de 16,7 ms |
| `Update` dos scripts | 5 a 6 | Quase tudo é a simulação (`ColonyTick`, água, física granular) e o desenho das formigas |
| Render do URP (CPU, câmera principal) | ~1,1 | SSAO 0,02, bloom 0,02, cópia de cor 0,01; sombras e cópia de profundidade zeradas |
| GPU | 1,3 a 2,2 | ~190 batches, ~22 SetPass |
| UI (Canvas, layout, lote, overlay) | ~0,2 | O Canvas único não pesa com a HUD como está |
| `GameView.Repaint` (só no editor) | 3 a 4 | Custo do editor; some numa build |
| Frame sem passo de simulação | ~9,5 | Base: editor + scripts de desenho + URP |

Os frames lentos são todos simulação. Por faixa de duração (janela de 1800 frames):

| Faixa | Frames/s | `ColonyTick` | Campos | Formigas |
|---|---|---|---|---|
| < 12 ms | 31 | 1,4 | 0 | 1,2 |
| 16,7 a 25 ms | 7,9 | 11,7 | 2,7 | 8,2 |
| ≥ 33 ms | 6,9 | 37 | 14,4 | 20,8 |

- **A rodada de campos ainda faz frames de 20 a 100 ms** (8 rodadas/s; nutrientes é metade). É o mesmo engasgo da seção 2, agora mais raro mas ainda visível.
- **A etapa Formigas tem picos de 30 a 60 ms num frame só.** Com o F11 aberto, o custo estava quase todo na ociosa: marca 27 (busca longa) a 2,8 ms por passo, marcas 4 e 28 a 0,6 a 0,7 ms por passo.
- Não é cascata do acumulador: depois de um frame acima de 33 ms, o seguinte roda em média 1,3 passos. Os picos vêm de passos caros, não de passos acumulados.
- **D1 (URP) e D2 (Canvas) não são o gargalo nesta máquina e nesta resolução**: juntos dão ~1,3 ms de CPU, e a GPU fica abaixo de 2,2 ms. Eles continuam valendo para 5000 formigas e GPUs fracas, mas não explicam o "nada mudou".

### 0.2 Custo da rodada de campos por coletor (2026-12-08, base para A3)

Mundo do save de referência montado como no `SimBenchmark`, com a rodada automática desligada (`_fieldTimer` = 1e9 antes de cada `Tick`) e as etapas chamadas por reflexão na ordem de `RunFieldStage`, uma rodada a cada 10 passos (6/s), seguida de `WalkabilityMap.ClearChangedCells`. 60 rodadas, editor (Mono):

| Coletor | ms por rodada (média) | pior |
|---|---|---|
| **Total** | **14,3** | |
| `UpdateRoomLining` (reboco) | 3,8 (7,5 quando roda; rodou em 30 de 60) | 8,1 |
| `BuildStorageFields` (depósitos, equipamento, itens soltos) | 3,7 | 10,5 |
| `BuildDumpField` | 1,4 | 3,4 |
| `BuildDigField` | 1,4 | 5,6 |
| `BuildNutrientFields` | 1,3 | 13,6 |
| `BuildFarmFields` | 0,9 | 5,2 |
| `BuildStoveFields`, `BuildConstructionFields`, `BuildBedFields`, `BuildAnvilFields`, `BuildRaidFields` | 0,2 a 0,5 cada | 4,8 a 5,3 |

Fora da rodada medida, `CollectWallTargets` (cupins) custou ~4 ms por chamada durante ataque.

Duas leituras mudam o desenho da A3:

- **Entre uma rodada e outra, a caminhabilidade quase não muda** (média de 1 célula em `ChangedCells`). As rodadas vêm de estoque, reservas e canteiros (`CauseNutrients` 6/s, `CauseRaid` 4/s em Play Mode). Então dá para pular a etapa inteira, de forma exata, quando a lista de mudanças está vazia e as entradas dela não mudaram: o campo não perde mudanças, porque não houve nenhuma. Com mudança de caminhabilidade, tudo roda como hoje. Isso dispensa, por ora, a posição por campo no registro de mudanças (A3a completa).
- **O reboco roda em metade das rodadas porque `LiningStale` olha a `StructureVersion` global**: qualquer grão caindo em qualquer lugar (a pilha do despejo lá fora) refaz a varredura de todas as salas. O resultado só depende das células das salas e da margem de 1 célula em volta. Filtro exato: guardar a versão dos blocos com sala (e vizinhos) na varredura e só refazer quando um deles mudar. **Cuidado:** `SetLining` não chama `Touch`, e é preciso conferir se marcas, pintura de sala e estágio de cama tocam o bloco (`PixelGrid.Touch`). O que não tocar precisa tocar, ou ganhar uma versão por bloco própria, antes de o filtro valer.

Ordem proposta para a A3: (1) filtro por bloco no reboco; (2) pular `BuildStorageFields` quando `StoreVersion`, reservas de vaga, pintura de depósito e caminhabilidade não mudaram (e, se só as reservas mudaram, atualizar só os campos de levar dos tipos afetados); (3) o mesmo padrão em escavação, nutrientes e fazenda. Cada passo é conferido pela impressão digital do `SimBenchmark`, que tem de ficar igual.

Por isso o primeiro lote não foi percebido: ele baixou a média, mas os picos (rodada de campos e busca longa da ociosa) continuam. A ordem passa a ser **A3** (menos rodadas e menos varredura) e **A1** (rodada fora da thread principal, que tira o pico mesmo sem baratear), mais um teto para a busca longa (seção 4.2, B1: orçamento de buscas por passo).

### 0.3 A3 no reboco e teto da busca longa (2026-12-08)

O benchmark agora conta os passos lentos por faixa (acima de 10, 16,7 e 33 ms), porque o pior passo sozinho não mostra se o pico ficou raro.

| Item | O que mudou | Efeito medido (mesmo save, editor, 20 s) |
|---|---|---|
| A3, reboco | `RefreshRoomLining` só varre as salas se mudou alguma entrada da varredura: versões dos blocos com sala (`GetChunkVersion` e a nova `GetChunkMarkLiningVersion`), `RoomPaintVersion` (nova), área ativa e ajustes. Detalhes no [BuiltRoomsGuide](Runtime/Colony/BuiltRoomsGuide.md) | Impressão digital igual nos 4 pontos. Varredura pulada em 53 de 70 vezes que a versão global mudou. Prova extra: em 90 s, cada pulo foi conferido contra a varredura completa (149 pulos, 0 diferenças). `FieldConstruction` 635 → ~240 ms; campos 2,18 → ~1,8 s |

Duas tentativas medidas e não adotadas:

- **Pular `BuildStorageFields` inteiro.** Só 24 de 155 rodadas tinham estoque, reservas de vaga, rotas e caminhabilidade parados, e mesmo nelas a água, os nutrientes e o destino dos itens soltos podem mudar. O ganho seria ~15% de 3,7 ms. Escavação, nutrientes e fazenda dependem do mesmo tipo de estado (reservas, colheita, depósitos). Para essas etapas, a A3 só rende com sujeira por campo (que origem mudou), não com pular a etapa.
- **Teto de células da busca longa por passo** (orçamento de 2 buscas inteiras; quem passasse tentava de novo no passo seguinte). Em 20 s havia 603 buscas, 243 sem achado visitando as 40 mil células, e até 16 buscas no mesmo passo. Com o teto, os passos acima de 16,7 ms ficaram iguais (54 → 53) e acima de 33 ms também (4 → 4), e a marca 27 subiu de 173 para 428 ms, porque quem é adiado volta a buscar a cada passo. Revertido.

O que o benchmark mostra depois disso: dos 1200 passos, ~127 passam de 10 ms, e eles coincidem com as rodadas de campos (146 rodadas a ~12 ms cada). O pico que falta é a rodada de campos inteira. Os próximos candidatos são a **A1** (rodada fora da thread principal, que tira o pico sem precisar barateá-la) ou a sujeira por campo nas etapas de depósitos e nutrientes. A busca longa da ociosa pesa na média, não nos passos lentos do benchmark; os picos dela no Play Mode (seção 0.1) precisam ser reconferidos no F11 depois da A3.

### 0.4 Onde vai o tempo da rodada (2026-12-08, antes de escolher entre A1 e sujeira por campo)

Mesmo save e montagem do `SimBenchmark` (impressão digital conferida nos 4 pontos). Duas medições por `execute_code`, sem mudar código:

- **Coleta × `FlowField.Update`**, com o método da seção 0.2 (rodada chamada à mão a cada 10 passos, 120 rodadas), somando o `UpdateTicks` de todos os campos antes e depois de cada coletor.
- **Motivo dos refeitos do zero** (`FallbackCounts`) e tamanho de `ChangedCells`, com as rodadas normais (146 em 20 s).

| Coletor | ms por rodada | só `Update` | coleta e resto | pior | do zero (120 rodadas) |
|---|---|---|---|---|---|
| **Total** | **13,2** (mediana 11,7, p90 21,5, máx. 43,8) | **4,7** | **8,5** | | |
| `BuildStorageFields` | 4,47 | 1,97 | 2,50 | 14,2 | 30 |
| `BuildNutrientFields` | 1,46 | 0,84 | 0,62 | 14,8 | 13 |
| `BuildDigField` | 1,33 | 0,61 | 0,72 | 5,9 | 7 |
| `BuildDumpField` | 1,28 | (campos dentro de `DumpSide`, fora da conta) | 1,28 | 3,1 | |
| `RefreshRoomLining` | 1,07 | 0 | 1,07 | 8,8 | |
| `BuildFarmFields` | 0,87 | 0,27 | 0,60 | 5,8 | 6 |
| `BuildConstructionFields` | 0,83 | 0,60 | 0,24 | 8,6 | 14 |
| `BuildStoveFields` | 0,52 | 0,26 | 0,26 | 5,2 | 6 |
| demais (cama, bigorna, cupins, escola, fundição...) | < 0,35 cada | | | até 9,0 | |

Leituras:

- **A rodada típica é coleta.** Dois terços do tempo estão fora do `FlowField.Update`: varrer depósitos, itens soltos, a faixa do despejo e as salas do reboco. `Update` sem mudança já sai quase de graça ([FlowField.cs:365](Runtime/Colony/FlowField.cs)).
- **A cauda (p90 21 ms, máx. 44 ms) é refeito do zero, e o refeito vem da saída de origens, não do terreno.** Entre rodadas, `ChangedCells` tem mediana 0 e máximo 6 células, sem estouro. Dos 71 refeitos em 20 s, 68 são `TooManyInvalid`: uma origem sai (vaga reservada, item pego, pixel travado) e invalida mais de `MaxIncrementalInvalid` (6000) células ou metade do alcançado, e o campo cai em `Build` (~5 ms num campo grande). Os campos mais atingidos: `_buildField` 9, `_siteField` 8, `_digField` 7, `_takeFields[2]` e `_putFields[2]` 6 cada. Só 2 são `AllSourcesGone` e 1 `NotSynced`.

- **Só 1 em 4 refeitos vem de reserva.** Com as rodadas normais, comparando as origens de cada campo antes e depois de cada refeito: 17 dos 70 tiveram só origens reservadas saindo (`_slotClaims` nas vagas de depósito, 11; `_claimed` na escavação, 6) e 52 tiveram só origens que sumiram de verdade (item pego: `_takeFields`, estações, fazenda; marca preenchida: `_buildField` 9 e `_siteField` 8; terra da pilha 4). Na saída de verdade o custo é do próprio problema: as origens ficam juntas (itens num depósito, marcas lado a lado), a mais perto sai, a vizinha passa a servir e a distância de quase todo o campo sobe 1. Qualquer correção exata reescreve o campo, e o `Build` já é o caminho mais barato para isso.

Consequência para a escolha: a sujeira por campo (pular campo cujas origens não mudaram) quase não rende, porque o `Update` desses campos já é barato; o que pesa é coletar as origens e refazer o campo quando uma origem some. Os alvos medidos são **(1) a saída de origens**, que a A3b (reserva não tira a origem do campo) só cobre em 1/4 dos casos; o resto pede origem grossa (o campo aponta para a sala ou a área marcada inteira e a busca local escolhe a célula na chegada, como `ReserveSlot`/`NearestFreeSlot` já fazem nas vagas) ou um teto de refeitos por rodada (o campo que passar fica uma rodada velho); as três mudam o comportamento e a impressão digital; e **(2) a coleta** (A2 completa: listas de vagas e itens mantidas em `SetStored`, sem varredura; não muda o comportamento). A **A1** continua sendo a única que tira o pico inteiro da thread principal, mas tem de levar junto a coleta, que é a maior parte.

**Teto de refeitos por rodada, testado e revertido.** O `FlowField.Scratch` compartilhado ganhou um orçamento de `Build` por rodada. Um refeito causado só por origens que saíram, com a caminhabilidade parada, era adiado: o campo ficava uma rodada velho e era refeito na seguinte, sem poder adiar de novo. Resultado no benchmark:

| Teto | Adiados em 20 s | Impressão digital | Passos acima de 10 / 16,7 / 33 ms |
|---|---|---|---|
| sem teto (referência) | 0 | referência | 136–137 / 59 / 4–6 |
| 2 por rodada | 6 | igual | 134–146 / 60–69 / 3–8 |
| 1 por rodada | 16 | muda | 150–158 / 69–75 / 6 |

Quase nenhuma rodada tem mais de um ou dois refeitos: os 70 se espalham pelas 146 rodadas. Os passos lentos são as rodadas comuns (~3 ms do passo mais ~12 ms da rodada), não uma cauda de refeitos acumulados. **Não refazer:** pelo mesmo motivo, a A3b e a origem grossa também não mudariam a contagem de passos lentos. O que resta é baratear a rodada típica (coleta, ~8,5 ms) ou tirá-la da thread principal (A1).

### 0.5 Registro por bloco das vagas e itens dos depósitos (2026-12-08, passo 1 do registro de células úteis)

Decisão do desenvolvedor: em vez de varrer as salas a cada rodada, manter as células úteis (vazia, cheia, reservada, em uso) por ambiente e atualizar só onde algo mudou. O registro fica na thread principal, porque as reservas precisam valer na hora da escrita; a A1 ficaria só com o cálculo dos campos sobre uma cópia. Ordem combinada: (1) depósitos, (2) medir e estender ao despejo e à escavação, (3) a reserva continua no campo, com desempate na chegada, e depois o campo aponta para a sala inteira (mudam o comportamento), (4) A1.

Feito o passo 1: `BuildDepotFields` guarda o resultado por bloco (`DepotChunk`) e só varre de novo o bloco cujas entradas mudaram. Entradas e versões em [StorageGuide](Runtime/Colony/StorageGuide.md), "Contas e campos"; na grade, a nova `GetChunkStoreVersion` (item, pintura de depósito, nutriente, água, sala pronta) e `StoreCapacityVersion`.

| Medição (save de referência, editor) | Resultado |
|---|---|
| Impressão digital, 20 s | igual nos 4 pontos, em duas execuções |
| Cache × varredura completa sobre o mesmo estado, a cada 3 passos por 30 s | 600 conferências, 0 diferenças; o cache revarreu 141 blocos nelas |
| Blocos com depósito por rodada / revarridos por rodada | 57 / 0,7 |
| `BuildDepotFields` por rodada (com os `UpdateField`) | 1,69 → 0,48 ms |
| Etapa `FieldNutrients` em 20 s / campos em 20 s | ~1075 → 835–912 ms / ~1880 → 1570–1720 ms (o benchmark varia ~10% entre execuções) |

A varredura dos itens soltos (`BuildLooseField`) e do equipamento continua completa; ela entra no passo 2 junto com o despejo e a escavação.

### 0.6 Passo 2: medição dos coletores restantes e cache por coluna do despejo (2026-12-08)

Medição com o método da seção 0.2 (rodada à mão a cada 10 passos, 120 rodadas), separando a coleta do `FlowField.Update` pelo `UpdateTicks` dos campos de cada coletor. Rodada média 12,97 ms antes da mudança:

| Coletor | ms por rodada | só `Update` | coleta | pior |
|---|---|---|---|---|
| `BuildDumpField` | 1,41 | 0,03 | **1,39** | 3,7 |
| `BuildEquipFields` | 0,78 | 0,00 | **0,78** | 1,0 |
| `BuildDigField` (com `CountReachableDebris` e `CollectMarkedSources`) | 1,40 | 0,64 | **0,75** | 6,3 |
| `BuildLooseField` | 0,46 | 0,12 | **0,34** | 5,2 |
| `BuildDepotFields` (já com o cache da 0.5) | 2,25 | | | 13,7 |

O maior era o despejo: a faixa inteira (todo o céu caminhável das colunas dela, 6 faixas) era relida sempre que qualquer célula do mundo mudava de caminhável ou a `StructureVersion` global mudava, o que acontece em quase toda rodada. Agora cada `DumpSide` guarda as origens por coluna (`Columns`) e só relê a coluna em que uma célula da `ChangedCells` caiu, cujo solo original (`GetSurfaceY`) mudou, ou todas se o registro estourou. A concatenação segue a ordem da varredura completa (coluna a coluna, de baixo para cima), e o `Update` continua chamado em toda rodada com mudança de caminhabilidade, para o campo ver as mudanças de fora da faixa.

| Medição (save de referência, editor) | Resultado |
|---|---|
| Impressão digital, 20 s | igual nos 4 pontos |
| Cache × varredura completa, a cada rodada por 30 s (180 rodadas, 6 faixas) | 1080 conferências, 0 diferenças |
| `BuildDumpField` por rodada | 1,41 → 0,15 ms (pior 3,7 → 0,3) |
| Etapa `FieldDump` em 20 s | ~187 → 21 ms |

Próximos por tamanho: o equipamento (0,78 ms, só varredura: três passadas pelos blocos com depósito, uma por tipo) e a escavação (0,75 ms de coleta).

### 0.7 Equipamento pelas origens do armazém (2026-12-08)

`BuildEquipFields` varria todos os blocos com depósito uma vez por tipo de equipamento. Mas o equipamento guardado é item do tipo do armazém (`StoredItems.KindOf`: ferramenta e arma no `Armory`, armadura no `Wardrobe`), e a regra antiga (sala do armazém, célula caminhável, item do tipo) é a mesma das origens de pegar que `BuildDepotFields` acabou de montar na mesma rodada, na mesma ordem de blocos e células. Agora as origens de cada tipo são as de pegar do armazém filtradas pelo tipo. **Cuidado:** a etapa depende de rodar logo depois de `BuildDepotFields` (as listas `_depotTakeSources` são da rodada) e de o item de equipamento continuar sendo do tipo do armazém dele.

| Medição (save de referência, editor) | Resultado |
|---|---|
| Impressão digital, 20 s | igual nos 4 pontos |
| Lista nova × varredura antiga, a cada rodada por 30 s, com 60 equipamentos postos nos armazéns | 540 conferências (3 tipos × 180 rodadas, média de 8 origens por tipo), 0 diferenças, na ordem e na contagem `_equipStock` |
| `BuildEquipFields` por rodada | 0,78 → 0,02 ms |

Resta a escavação (0,75 ms de coleta) e os itens soltos (0,34 ms).

### 0.8 Escavação: uma passada para terra e rocha, folha só nos blocos com marca (2026-12-08)

A coleta da escavação (0,75 ms por rodada) se dividia em: `CollectMarkedSources` 0,32 ms (32 origens), a mesma função de novo para a rocha 0,23 ms (mesmas células, 0 origens neste save) e `CountReachableDebris` 0,19 ms (varria os 1074 pixels de folha soltos, a maioria lá fora sem marca). Duas mudanças exatas:

- `CollectMarkedSources(rockSources)` testa a terra e a rocha na mesma célula, numa passada só; cada lista sai na ordem de antes.
- `CountReachableDebris` pula o bloco sem marca (`GetChunkMarkedCount`): só o pixel marcado conta.

| Medição (save de referência, editor) | Resultado |
|---|---|
| Impressão digital, 20 s | igual nos 4 pontos |
| Coleta de `BuildDigField` por rodada (120 rodadas) | 0,75 → 0,45 ms (o `Update` dos dois campos, ~0,65 ms, fica igual) |

Não foi feito o cache por bloco das células candidatas (caminháveis com vizinho marcado): as origens dependem de muito estado volátil (reservas, mutirão, vaga de folha, alcance dos campos de depósito), e o que sobra da varredura são ~0,3 ms por rodada.

### 0.9 Frame real em Play Mode depois dos passos 1 e 2 (2026-12-08)

Mesmas condições da seção 0.1 (editor, DX12, Game view 1920×1080, sem vsync, 1x, save de referência por `LoadGame`), com os caches das seções 0.5 a 0.8. Sonda em `Application.onBeforeRender` com os totais do `SimProfiler`; seis janelas de 1800 frames. O `unscaledDeltaTime` lido num frame é a duração do frame **anterior**: para repartir os frames lentos por etapa, o tempo da simulação tem de ser o medido na chamada anterior da sonda (as duas últimas janelas abaixo já fazem isso).

| Medida | 0.1 (antes) | Agora |
|---|---|---|
| fps médio | 60 a 105 | 90 a 111 |
| p90 do frame | 16 a 36 ms | 14,6 a 20,7 ms |
| p99 do frame | — | 26 a 46 ms |
| Frames ≥ 33 ms por segundo | 6,9 (janela de 1800) | 0,25 a 2,4 |
| Frames de 16,7 a 25 ms por segundo | 7,9 | 5,3 a 6,0 |
| Rodadas de campos por segundo | 8 | 7,5 a 8 |

Por faixa de duração (as duas janelas com o pareamento correto):

| Faixa | Frames/s | `ColonyTick` | Campos | Formigas |
|---|---|---|---|---|
| < 12 ms | 88 a 91 | 0,4 a 0,7 | 0 | 0,2 a 0,5 |
| 16,7 a 25 ms | 5,3 a 6,0 | 10 a 11 | 6,6 a 7,6 | 1,6 a 4,0 |
| 25 a 33 ms | 1,0 a 1,4 | 16 a 19 | 13 a 16 | 1,4 a 2,3 |
| ≥ 33 ms | 0,2 a 0,8 | 27 a 28 | 17 a 25 | 2,7 a 9,8 |

- **Os frames lentos que restam são a rodada de campos**: nos frames acima de 16,7 ms, 70 a 85% do `ColonyTick` é campo, e cada rodada custa de 7 a 25 ms. A etapa Formigas deixou de ter picos próprios de 30 a 60 ms.
- A média de campos é ~0,7 a 0,9 ms/frame, mas ela chega concentrada em ~8 frames por segundo. Daqui em diante, cortar um coletor de 0,3 ms (itens soltos) quase não muda o engasgo. O que tira o pico é a rodada sair do frame (**A1**) ou ficar bem menor (passo 3 do plano).
- A suíte EditMode completa rodou no mesmo dia: 863 testes, 2 falhas, ambas da KI-082 (anterior aos caches, mesma mensagem).

### 0.10 Quem lê cada campo entre uma rodada e outra (2026-12-08, antes de escolher entre campo sob demanda e campos em paralelo)

Proposta do desenvolvedor: calcular só os campos que alguém usa, em vez da rodada inteira. Medição com um contador temporário de leituras em `FlowField.Get`/`ReachedCount` (já removido), save de referência, 20 s, rodadas chamadas à mão antes de cada `Tick` para separar o que a própria rodada lê do que a simulação lê depois. "Lido" conta qualquer leitura (formiga descendo o campo, decisão da ociosa, rainha, cupins, a própria rodada); a UI não roda no benchmark.

| Por rodada (155 rodadas) | Resultado |
|---|---|
| Rodada inteira | 8,5 ms (nutrientes e depósitos 4,9; obra 1,2; escavação 0,9; casa 0,7) |
| `FlowField.Update` somado | 3,5 ms (o resto, ~5 ms, é coleta das origens) |
| Campos atualizados | 70 |
| … lidos pela simulação até a rodada seguinte | 25 |
| … lidos só pela própria rodada | 0,7 (`_exitField`) |
| … não lidos por ninguém | 44 (63%) |
| `Update` dos não lidos | 1,1 ms (30% do `Update`) |

- 36 campos não foram lidos nenhuma vez em 20 s: os de pegar e de levar de quase todos os tipos de depósito sem uso no save (`_takeFields` 3, 5, 6, 7, 9 a 16; `_putFields` 7, 9, 11 a 13, 15, 16), `_siteField` (0,19 ms por rodada), `_storeField`, `_schoolField`, `_queenRoomField`, `_gardenField`, `_pileField`, os 4 lados de despejo sem uso, o equipamento e outros. `_waterField` ficou sem leitura em 149 de 155 rodadas (0,17 ms).
- Só 10 foram lidos em toda rodada (os de pegar e levar do tipo 2, estações da cozinha, frentes de obra das salas).
- O ganho do campo sob demanda vem de duas partes: o `Update` dos não lidos (medido, ~1,1 ms) e a coleta que só serve a eles (não medida por campo; os depósitos dividem uma varredura só, então pular um tipo não pula a varredura).

### 0.11 Build com 2334 formigas: o gargalo é a ociosa, não os campos (2026-12-08)

O desenvolvedor gerou 2334 formigas pela trapaça no save de referência e gravou 30 s pela captura em arquivo (Shift+F11, build, 1080p, sem vsync, F11 aberto). Save guardado em `SaveBackups/2026-12-08_desempenho/benchmark_2334formigas.sav`.

| Medida (build) | Resultado |
|---|---|
| fps / frame médio | 12,1 / 82,9 ms (p90 100, p99 215) |
| Passos de simulação por segundo | 24 (o alvo é 60: o orçamento por frame corta e o jogo fica lento) |
| Etapa Formigas | 74,1 ms por frame (89% do frame) |
| Rodada de campos | 0,94 ms por frame (2,8 rodadas/s), pico 14 ms |
| Desenho das formigas | 2,0 ms por frame |
| Estado `Idle` | 892 ms por segundo, praticamente todo o custo das formigas |

O benchmark do editor no mesmo save (1 s, medição por marca ligada) localiza o custo: **marca 4**, 5670 passos em 1 s a **0,86 ms cada** (4,9 s dos 5,2 s das formigas). A marca 4 é o fim da cascata da ociosa de mão vazia sem trabalho nenhum ([AntColony.cs](Runtime/Colony/AntColony.cs), `UpdateIdle`, `_stepMark = 4` antes de `IdleStroll`): a formiga tentou o trabalho do papel, a segunda função e o da comum, nada serviu, e ela vaga. Como a ociosa de mão vazia decide de novo a cada passo, cada formiga sem trabalho paga a cascata inteira que falha, de novo, a cada decisão. A marca 0 (passos sem decisão) custa 0,2 µs.

- Com 2334 formigas, a rodada de campos é ~1% do frame: ela não cresce com as formigas. As otimizações A1, campos em paralelo e campo sob demanda deixam de ser prioridade para a meta de 5000.
- Falta saber qual tentativa da cascata gasta os 0,86 ms (provável: a busca longa por trabalho livre, B1, que falha sem achar nada).
- Caminhos a avaliar: não repetir a cascata que acabou de falhar (espera curta antes de decidir de novo, ou o resultado "sem trabalho" compartilhado entre as formigas no mesmo passo); teto de decisões caras por passo. Todos mudam o comportamento.

### 0.12 Qual tentativa da cascata gasta o tempo (2026-12-08)

O benchmark ganhou a medição **por trecho**: `AntColony.Mark(n)` (no lugar de `_stepMark = n`) soma o tempo desde a marca anterior ao trecho que ela abriu, só nos passos de ociosa com a medição ligada ([AntColony.Work.cs](Runtime/Colony/AntColony.Work.cs), `Mark`; `SimProfiler.AddSegment`). A impressão digital do save não mudou (D662F4DD3DBB932C). As marcas 27 e 28 estavam repetidas em `TryTaskWork`; a busca longa passou a ser a **marca 6** e o mutirão a **marca 7** (a "marca 27" das seções anteriores é a 6 de agora).

Save de 2334 formigas, 1 s de jogo, ~4,3 s de formigas:

| Trecho | Vezes em 1 s | Custo | O que é |
|---|---|---|---|
| Busca da cortadeira pela folha do chão (`TryGatherFallen`, `NearestSeekSpot` até 40 mil células) | 906 | 2,7 ms cada, 2,43 s | 906 de 906 sem achado |
| Busca longa por trabalho livre (`TrySeekFreeWork`, idem) | 475 | 2,7 ms cada, 1,28 s | 472 de 475 sem achado |
| Todo o resto da cascata | ~6300 decisões | ~0,2 s | |

**~87% do tempo das formigas são buscas de 40 mil células que não acham nada.** A espera depois da falha (0,5 a 1 s na cortadeira, 1 a 2 s na busca longa, `FreeWorkRetryAt`) limita cada formiga a ~1 busca por segundo, mas com centenas de cortadeiras e ociosas sem trabalho isso ainda dá ~1400 buscas inteiras por segundo. O custo cresce com o número de ociosas, não com o mundo.

**Correção (decisão do desenvolvedor em 2026-12-08: "esperar o mundo mudar"):** a busca sem achado guarda o retângulo que cobriu e só é refeita quando surge alvo marcado dentro dele ou depois de 10 s ([AntColony.cs](Runtime/Colony/AntColony.cs), `NoteFailedSearch`, `SearchStillFails`; [PixelGrid.cs](Runtime/World/PixelGrid.cs), `MarkAddVersion`, `MarkAddedInside`). Duas armadilhas medidas no caminho:

- Uma versão global (qualquer marca nova no mundo) não reduziu nada: as buscas cobrem quase o formigueiro todo (caixa de ~1330×375 células) e cada marca nova soltava todas as formigas juntas.
- Contar o pixel marcado que cai (`MoveCell`, areia marcada pela física) e a marca de coleta em folha caída (feita ao carregar) também soltava todas. Hoje contam só a marca nova e a marca de coleta em grama já marcada.

Mesmo save, 8 s de jogo (impressões F6FD3589C237FA1A, C32C8E266D5CF44B, 3083BD335AB2DF56, E8AC690C65E4CA31; mudam de propósito):

| | Antes | Depois |
|---|---|---|
| Etapa Formigas | 69,5 ms/passo (33,4 s) | 13,9 ms/passo (6,7 s) |
| Passos acima de 33 ms | 364 de 480 | 44 de 480 |
| Buscas da folha do chão em 8 s | 2805 | 1 |
| Buscas longas em 8 s | 5725 | ~1000 (a primeira de cada formiga depois de carregar) |

**Build, mesmo save, captura Shift+F11 de 30 s (2026-12-08, desenvolvedor):**

| | Antes (14:40) | Depois (15:20) |
|---|---|---|
| fps médio | 12,1 | 85,4 |
| Frame p50 / p90 / p99 | 79,9 / 100,5 / 215,5 ms | 6,9 / 19,1 / 106,4 ms |
| Frames ≥ 33 ms por segundo | 12,07 (todos) | 4,93 |
| Passos de simulação por segundo | 24,1 (alvo 60) | 49,1 |
| Etapa Formigas | 74,1 ms por frame | 5,6 ms por frame (1,1 nos frames < 12 ms, 60 nos ≥ 33 ms) |
| Idle | 892 ms por segundo | 469 ms por segundo |

O frame comum ficou leve; o que sobra são **picos da etapa Formigas** (até 184 ms num frame, sem rodada de campos junto), ~5 por segundo. O benchmark reproduz (47 passos acima de 33 ms em 480, pior 245 ms). Suspeitas a medir: buscas em lote (a primeira de cada formiga, os prazos de 10 s vencendo juntos, uma marca nova soltando todas as da área) e o mutirão.

O que sobra: a primeira busca de cada formiga ao carregar o save (e depois uma a cada 10 s por formiga, ~230/s com 2334) e o mutirão (marca 7, ~250 µs por passo, 7534 passos em 8 s).

### 0.13 O que há dentro dos passos acima de 33 ms (2026-12-08)

O benchmark passou a listar cada passo > 33 ms (etapas acima de 2 ms, coletas de lixo, as formigas de 3 ms ou mais e o **trecho mais caro** de cada uma: `SlowStep.Segment`/`SegmentMs`, `SlowStepLog.Capture`) e a agrupar as formigas lentas por estado, marca final e trecho ([SimBenchmark.cs](Editor/Diagnostics/SimBenchmark.cs), `AppendSlowTick`, `AppendSlowStepGroups`). As impressões do save não mudaram.

Save de 2334 formigas, 14 s de jogo: 116 passos > 33 ms, pior 263 ms, nenhuma coleta de lixo neles. **Nenhum pico é uma formiga só nem a rodada de campos**: cada um é uma **onda de 10 a 60 ociosas fazendo, no mesmo passo, a busca de 40 mil células de ~3,3 ms** e não achando nada. Das 3237 formigas lentas, todas são ociosas; o trecho caro é a busca longa (trecho 6, 2427 vezes) ou a busca da folha do chão (trecho 12, 810 vezes).

| Onda | Passos > 33 ms | Causa |
|---|---|---|
| t = 0 a 0,45 s | ~27 | primeira busca de cada formiga depois de carregar (a falha guardada não vai para o save) |
| t = 5,75 a 5,92 s | ~11 | um grupo liberado junto (não é marca nova: `MarkAddVersion` parado em 1634 nos 14 s) |
| t = 9,7 a 11,4 s | ~75 | **os prazos de 10 s da onda inicial vencendo juntos**; repete a cada ~10 s |

O prazo fixo de `FailedSearchStaleSeconds` sincroniza as formigas: quem falhou junto refaz junto. E mesmo espalhado, o custo médio continua alto: ~2300 ociosas sem trabalho × 3,3 ms a cada 10 s ≈ 0,75 s de busca por segundo de jogo.

### 0.14 O trabalho chama a ociosa (REQ-161, 2026-12-08)

As duas buscas longas saíram da formiga: o alvo marcado livre chama a ociosa mais perto que se ofereceu ([AntColony.WorkCall.cs](Runtime/Colony/AntColony.WorkCall.cs); comportamento no [AntFarmGuide](Runtime/AntFarm/AntFarmGuide.md), "Mutirão"). A busca sem achado guardada (`FailedSearch`, `NoteFailedSearch`, `SearchStillFails`, `PixelGrid.MarkAddedInside`) e o prazo de 10 s foram removidos. Sem alvo livre ninguém espera e nada é buscado; com alvos, uma busca por alvo, até 40 mil células por passo antes de parar de começar outras.

Mesmo save, 8 s (impressões novas: 70A3E63D65A939A6, 066BF52A00BE15D6, D4352A42C5FD0822, 2E3135D8081EBAB7):

| | Com a busca guardada (0.12) | Chamada pelo alvo |
|---|---|---|
| Etapa Formigas | 12,9 ms/passo | 6,8 ms/passo (inclui `CallIdleAnts`) |
| Passos acima de 33 ms | 41 de 480 | 2 de 480 |
| Pior passo | 201 ms | 36 ms |
| Formigas de 3 ms ou mais | 1010 | 0 |

EditMode completa: só as 2 falhas da KI-082. O que mais pesa agora na ociosa: o trecho 21 (`TryStartLooseBlock` e a descida do campo de escavação, ~24 µs por vez, 1,3 s em 8 s) e o mutirão (trecho 7, 0,6 s).

## 1. Conclusão

O jogo não chega a 5000 formigas só afinando o que existe. Quatro coisas precisam mudar de forma, nesta ordem de retorno:

1. **A rodada de campos de navegação é um engasgo de ~40 ms** que hoje acontece 6 vezes por segundo e não depende do número de formigas. É o que mais derruba o fps agora. Com 5000 formigas ela passa a acontecer na cadência máxima (10/s) e a refazer campos inteiros.
2. **~12 dos ~20 ms do frame não aparecem no painel.** O projeto 2D roda no renderer 3D do URP (Forward+, SSAO, cópias de profundidade e cor, sombras, bloom HDR) e a interface inteira vive num Canvas único de 6360 elementos. Isso é custo fixo, pago mesmo com zero formigas.
3. **Cada formiga é um GameObject com até 8 `SpriteRenderer`, atualizado todo frame mesmo fora da tela.** É o custo que cresce mais depressa: ~25 ms só de script com 5000.
4. **A formiga ociosa decide tudo de novo a cada célula andada**, com buscas em largura de até 40 mil células por formiga e varreduras de todas as formigas dentro da decisão (O(N²)).

Sobre a meta de "100x": de 172 para 5000 são 29x mais formigas. Para caber em 16,6 ms, o custo por formiga do que escala (preparo, passo, render) precisa cair de 30 a 50 vezes, e o custo fixo (campos, pipeline, UI) precisa cair cerca de 10 vezes. As fases 1 e 2 da seção 6 são mudanças localizadas; a fase 3 mexe na estrutura de dados da formiga e é a que de fato leva a 5000.

## 2. Leitura da captura (172 formigas)

| Etapa | média (ms/frame) | pico | Cresce com |
|---|---|---|---|
| Campos (rebuild) | 4,65 | 43,82 | área alcançada × nº de campos × rodadas/s |
| — nutrientes | 1,93 | 31,59 | idem (depósitos, estações, canteiros, água) |
| — construção | 1,36 | 9,51 | idem |
| — despejo | 0,76 | 5,20 | idem |
| Preparo do tick | 0,19 | 1,39 | nº de formigas |
| Formigas (UpdateAnt) | 0,20 | 1,10 | nº de formigas, com termos N² |
| Cupins/combate (inclui cura, resíduos, fazenda, oficinas) | 0,69 | 2,99 | formigas + cupins |
| Água | 0,52 | 5,09 | água acordada |
| Render formigas | 0,87 | 2,69 | nº de formigas (todas, não só as visíveis) |
| Render crias | 0,34 | 0,99 | nº de crias |
| Render terreno | 0,37 | 2,41 | janela da câmera |
| **Soma do que é medido** | **~8,2** | | |
| **Frame** | **19,9** | | |

Três leituras que o painel não mostra direto:

- **Cada rodada de campos custa ~40 ms.** 4,65 ms/frame × 50 fps ÷ 5,9 rodadas/s ≈ 39 ms por rodada, coerente com o pico de 43,8 ms. A média baixa esconde um frame de ~60 ms a cada 170 ms.
- **A simulação já anda a 72% da velocidade** (43 ticks/s de 60): o orçamento de 25 ms por frame ([AntFarmGame.cs:71](Runtime/AntFarm/AntFarmGame.cs)) corta ticks nos frames da rodada.
- **~11,7 ms por frame não são medidos** (seção 4.4). Se a captura foi no Editor, parte disso é do próprio Editor: repetir numa build antes de decidir.

Os "passos lentos" de 7–8 ms (`Idle→Idle Digger m27`) são uma única escavadora fazendo a busca longa por trabalho livre (seção 4.2, item B1).

## 3. Projeção para 5000 formigas com o código atual

Estimativa linear (29x) sobre a captura; os termos quadráticos e os engasgos pioram o quadro.

| Etapa | hoje | 5000 (estimado) | Observação |
|---|---|---|---|
| Campos | 4,65 | 8 a 20+ | cadência vai ao teto de 10 rodadas/s e os campos passam a ser refeitos do zero (seção 4.1) |
| Preparo do tick | 0,19 | ~5,5 | linear |
| Formigas | 0,20 | ~6 + N² + buscas | `HasRole` sozinho vira milhões de comparações por tick |
| Cupins/combate e afins | 0,69 | ~5 a 20 | depende do ataque |
| Render formigas | 0,87 | ~25 | só o script; o motor (transforms, culling, draw calls) soma por fora |
| Render crias | 0,34 | ~5 a 10 | proporcional às crias |
| Não medido | ~11,7 | ~12 + motor | 10 a 40 mil renderers a mais |
| **Frame** | **19,9** | **70 a 100+ ms (10 a 14 fps)** | com a simulação cortada pelo orçamento |

Orçamento-alvo para 60 fps com 5000 formigas: simulação ≤ 6 ms, desenho na CPU ≤ 3 ms, motor e GPU ≤ 6 ms.

## 4. Pontos de otimização

Cada item traz: onde está, o problema, a direção e o que foi verificado. Prioridade: **P1** derruba o fps hoje ou impede 5000; **P2** necessário para 5000; **P3** ganho menor ou de longo prazo.

### 4.1 Campos de navegação (maior custo medido)

Contexto verificado: há cerca de 100 `FlowField` possíveis (66 pontos de criação, vários em vetores: 2 × 16 tipos de depósito, 6 de forno, 6 de bigorna, 5 de resíduo, 4 de equipamento...). Cada rodada ([AntColony.cs:1149](Runtime/Colony/AntColony.cs)) passa por **todos** eles: a coleta de origens roda de novo e `FlowField.Update` é chamado mesmo se nada daquele campo mudou. A rodada é pedida por ~20 gatilhos ([AntColony.cs:1066](Runtime/Colony/AntColony.cs)), quase todos contadores globais.

| # | Pri | Onde | Problema | Direção |
|---|---|---|---|---|
| A1 | P1 | `RunFieldStages`, [AntColony.cs:1149-1225](Runtime/Colony/AntColony.cs) | Qualquer gatilho roda as 10 etapas e todos os campos, na thread principal, num frame só (~40 ms). | Rodar a rodada em segundo plano com buffer duplo: as formigas leem o campo antigo enquanto o novo é montado, e a troca é atômica. Já apontado em KnownIssues (nota de desempenho, fim do arquivo). Exige `WalkabilityMap` e origens copiadas como retrato do instante. Tira os picos do frame mesmo sem baratear a rodada. |
| A2 | P1 | `BuildDepotFields`, [AntColony.Storage.cs:284-363](Runtime/Colony/AntColony.Storage.cs) | Chamado 16 vezes por rodada (uma por tipo); cada chamada varre de novo todos os blocos com depósito, célula a célula. É a etapa "nutrientes" (pico de 31,6 ms). | Uma passada só, separando por tipo; melhor ainda, listas de vagas e de itens mantidas na hora em que o item entra ou sai (`SetStored`), sem varredura. KI-023 já sugeria guardar origens por bloco. |
| A3 | P1 | Gatilhos por contador global: `StoreVersion`, `MarkVersion`, `NutrientVersion`, `_claimHash`, `_slotClaimHash`, `_waterClaimHash` ([AntColony.cs:1042-1055](Runtime/Colony/AntColony.cs)) | Com 5000 formigas, todo tick alguém guarda um item, cava uma marca ou reserva uma vaga: a rodada passa a rodar sempre no teto (0,1 s). Reservas tiram a origem do campo, então as origens mudam toda rodada. | (a) Sujeira por campo: cada campo com seu próprio "o que mudou" e sua posição no registro de mudanças de caminhabilidade, atualizado só quando as origens ou a região dele mudam. (b) Reserva não mexe no campo: a vaga reservada continua origem e o desempate é local na chegada (ou por contador de capacidade). Corta a maior parte das rodadas. |
| A4 | P2 | `WalkabilityMap.ChangedCells` (teto 5000) e `FlowField.MaxIncrementalChanges` (2500), [FlowField.cs:139-142](Runtime/Colony/FlowField.cs) | O despejo de 5000 formigas (cada grão que cai muda ~9 células caminháveis no céu) estoura o teto por rodada; todos os campos caem em `Build` completo (~5 ms cada, medido em KI-023). | Separar céu e túnel: mudanças na superfície não invalidam campos que só existem debaixo da terra; campos de interior limitados ao formigueiro (`anthillOnly` já existe para alguns). |
| A5 | P2 | `ScanStructure`, [AntColony.cs:1118-1138](Runtime/Colony/AntColony.cs) e `WalkabilityMap.Refresh` | A cada tick com mudança de estrutura: duas varreduras dos 11.160 blocos, e cada bloco sujo recalcula 256 células para corrigir no máximo 9. | Atualizar a caminhabilidade na própria escrita (`PixelGrid.Touch`), só nas 9 células em volta, com fila de células sujas. De quebra o cache fica exato dentro do tick, o que libera o item B4. |
| A6 | P2 | Alcance dos campos | Um campo que ganha a primeira origem ou um atalho novo no túnel propaga pelo formigueiro inteiro (11–16 ms, nota em KnownIssues). O formigueiro de 5000 formigas é ~10x maior em área. | Navegação em dois níveis: grafo grosso por bloco 16×16 (ou por sala/corredor) para a rota longa, e campo fino só perto do destino. O custo passa a depender do nº de blocos (÷256), não de células. É a mudança que mais escala, e a mais cara de fazer. |
| A7 | P2 | Memória, [FlowField.cs:144-158](Runtime/Colony/FlowField.cs) | Cada campo guarda `int[]` distância + `int[]` fila + `bool[]` origem do tamanho da grade inteira (1920×1480): 9 bytes × 2,84 M = **~25,6 MB por campo**. Os 21 criados no construtor já somam ~540 MB; com todas as salas, passa de 2 GB (estimado pela contagem; KI-016 mediu 415 MB quando havia menos campos). | Distância em `ushort` (2 bytes), fila dividida entre campos (como o `Scratch`), origens em lista. Alocar só a área ativa ou por bloco sob demanda. Menos memória também é menos falta de cache em todo `Downhill`. |

### 4.2 Decisão e passo da formiga

| # | Pri | Onde | Problema | Direção |
|---|---|---|---|---|
| B1 | P1 | `TrySeekFreeWork` → `NearestSeekSpot` + `AppendPathTo`, [AntColony.cs:3810-3893](Runtime/Colony/AntColony.cs) (`FreeWorkSearchLimit = 40000`); mesmo padrão em `TryGatherFallen` ([AntColony.cs:4121](Runtime/Colony/AntColony.cs)) | **É o "passo lento" de 7–8 ms da captura.** Uma busca em largura de até 40 mil células por formiga, duas vezes, com 8 testes de alvo por célula. Roda quando a frente mais próxima está lotada, que é o caso normal numa colônia grande. | Um campo "alvo livre mais próximo" compartilhado (um BFS para todas), ou orçamento de N buscas por tick com fila de espera. Nunca uma busca de área por formiga. |
| B2 | P1 | Varreduras de `_ants` dentro da decisão: `HasRole` ([AntColony.Workshop.cs:178](Runtime/Colony/AntColony.Workshop.cs), chamado em [AntColony.cs:3368](Runtime/Colony/AntColony.cs)), `TryStartRescue` ([AntColony.Burial.cs:81](Runtime/Colony/AntColony.Burial.cs)), `CountOf` ([AntColony.cs:546](Runtime/Colony/AntColony.cs)), escola (`PickStudentTarget`, `StudentById`), `WaterClaimant`, `NearestAntInSight`, `IsAntAt` | O(N) por formiga = O(N²) por tick. Com 5000, `HasRole` sem fundidora na colônia são ~5 milhões de comparações por tick. | Contadores por função e por estado mantidos na troca de função/estado (um censo incremental). Resolve também o censo que a HUD refaz a 4 Hz. Mudança pequena e segura. |
| B3 | P1 | `UpdateIdle`, [AntColony.cs:3222-3276](Runtime/Colony/AntColony.cs), e `TrySecondFunction` ([AntColony.Work.cs:237](Runtime/Colony/AntColony.Work.cs)) | A ociosa refaz a cascata inteira de tarefas (dezenas de testes, até 9 seções) **a cada célula andada**. Não existe "já decidi, estou indo". | Separar pensar de andar: a decisão vira uma intenção guardada (destino + campo), reavaliada só ao chegar, ao falhar ou a cada X segundos. Decisões limitadas por tick (fila), com o resto esperando. É o maior corte no custo por formiga. |
| B4 | P2 | `AntNavigation.Downhill` e `IsWalkable`, [FlowField.cs:26-126](Runtime/Colony/FlowField.cs); `UpdateSupport` ([AntColony.cs:2986](Runtime/Colony/AntColony.cs)) | Cada passo faz 8 `IsWalkable` pela regra completa (até 11 leituras de grade cada, na superfície) em vez de ler o `bool[]` de `WalkabilityMap`, que já existe. `UpdateSupport` roda para toda formiga em todo tick, mesmo parada. | Ler o mapa em cache (depende de A5 para o cache valer dentro do tick). `UpdateSupport` só quando a célula debaixo da formiga muda (versão do bloco). |
| B5 | P2 | Preparo do tick, [AntColony.cs:852-867](Runtime/Colony/AntColony.cs) | Sete coleções de reservas são esvaziadas e repreenchidas a partir de todas as formigas a cada tick; ~20 `Count*` por formiga. Linear: ~5 ms com 5000. | Reservas e contadores incrementais: entram quando a formiga assume o alvo e saem quando ela larga. |
| B6 | P2 | `StepAnt`, [AntColony.Work.cs:313-336](Runtime/Colony/AntColony.Work.cs) | Dois `Stopwatch.GetTimestamp` + contagem por estado para cada formiga em cada tick, mesmo em cooldown: o profiler custa parecido com o passo de uma formiga parada. | Medição por estado só com o F11 aberto, ou por amostragem (1 a cada 16 formigas). |
| B7 | P2 | Laço principal, [AntColony.cs:893](Runtime/Colony/AntColony.cs) | Toda formiga é visitada em todo tick só para descontar o cooldown. | Fila por "tick em que acorda" (roda de tempo): o tick só toca quem tem algo a fazer. Com formigas andando 1 célula a cada vários ticks, corta o laço várias vezes. |
| B8 | P3 | `Ant`, [Ant.cs:378-760](Runtime/Colony/Ant.cs) | Classe com ~110 campos, listas e referências a outras formigas; espalhada no heap. `_rng` único e ordem de atualização fazem parte do comportamento (quem decide antes muda o que a seguinte vê). | Núcleo quente (posição, cooldown, estado, direção, destino) em vetores paralelos, referências trocadas por índice. É pré-requisito para Jobs/Burst no movimento e para o desenho por instância (C1). Não paralelizar a decisão: ela depende de ordem; paralelizar só o movimento e os campos. |
| B9 | P3 | `RemoveAnt`, [AntColony.cs:1018](Runtime/Colony/AntColony.cs) | `RemoveAt` é O(N) por morte; num massacre de milhares pesa. | Trocar com a última, depois que a ordem deixar de importar (ver B8), ou remover em lote no fim do tick. |

### 4.3 Desenho das formigas, crias e barras

| # | Pri | Onde | Problema | Direção |
|---|---|---|---|---|
| C1 | P1 | `AntSwarmView.CreateVisual`, [AntSwarmView.cs:1327](Runtime/AntFarm/AntSwarmView.cs) | Um GameObject por formiga com filho de carga, até 3 camadas de equipamento e barra de vida de 4 objetos: até 9 GameObjects e 8 `SpriteRenderer` por formiga, ~45 mil objetos com 5000. | Desenho por instância: um vetor de structs (posição, ângulo, quadro, cor, espelho) e `Graphics.RenderMeshInstanced` (ou uma malha única montada por frame). Zero GameObject por formiga. |
| C2 | P1 | `AntSwarmView.Render` e `UpdateVisual`, [AntSwarmView.cs:700-704, 881-1090](Runtime/AntFarm/AntSwarmView.cs) | Sem culling: todas as formigas são interpoladas, animadas e reescritas todo frame, com 3 leituras de grade + 8 `IsSolid` cada, mesmo fora da tela. O retângulo da câmera já é calculado ([AntFarmGame.cs:885](Runtime/AntFarm/AntFarmGame.cs)) mas só vai para o terreno. | Testar o retângulo da câmera antes de qualquer conta. Com o zoom normal, a tela mostra uma fração pequena do formigueiro: o custo passa a ser "formigas na tela", não "formigas vivas". É a mudança de melhor relação ganho/esforço do desenho e pode vir antes de C1. |
| C3 | P2 | Sprites soltos (um PNG por quadro, sem atlas; blocos carregados com textura 8×8 própria, [AntSwarmView.cs:1523](Runtime/AntFarm/AntSwarmView.cs)) | Cada troca de textura quebra o lote: milhares de draw calls com 5000 (estimativa; conferir no Frame Debugger). | Um atlas único para formigas, equipamento, itens e blocos. Necessário para C1. |
| C4 | P2 | Zoom aberto | Com a câmera longe, cada formiga ocupa 1 a 3 pixels e ainda paga animação, equipamento e carga. | Nível de detalhe: abaixo de N pixels por célula, só um ponto colorido por formiga (sem equipamento, sem carga, sem barra). |
| C5 | P2 | `BroodView`, [BroodView.cs:32-55](Runtime/AntFarm/BroodView.cs); `ProgressBarsView` | Um `SpriteRenderer` por cria e 2 por barra, reescritos todo frame, sem culling. | Mesmo lote instanciado de C1, com culling. |

### 4.4 Os ~12 ms que o painel não mede

Verificado nos assets; o peso de cada um é hipótese até medir no Profiler e no Frame Debugger.

| # | Pri | Onde | Problema | Direção |
|---|---|---|---|---|
| D1 | P1 | `Assets/Settings/PC_Renderer.asset` e `PC_RPAsset.asset` | O jogo é 2D, mas o renderer é o Universal 3D em Forward+ com **SSAO ativo**, `Depth Texture` e `Opaque Texture` ligados, sombras com cascatas e HDR. Nada disso contribui para sprites e para o shader do terreno. | Desligar SSAO, Depth/Opaque Texture e sombras (ou migrar para `Renderer2DData`). Mudança de configuração, reversível; exige conferir o visual (o bloom dos cogumelos usa HDR: manter HDR e pós-processo). É ação de cautela pelo `CLAUDE.md`: confirmar antes. |
| D2 | P1 | Cena `AntFarm.unity`: 1 Canvas, 6360 `CanvasRenderer`, 1099 alvos de raycast | Qualquer texto que muda (4 Hz) ou botão animado suja o Canvas único e refaz o lote de tudo que está ativo; a árvore de habilidades divide o Canvas com a HUD. | Sub-Canvas por área (HUD dinâmica, painéis, árvore) e desativar o Canvas do que está fechado. |
| D3 | P2 | `AntFarmHud.RefreshStates`, [AntFarmHud.cs:636-680](Runtime/UI/AntFarmHud.cs); `RefreshTexts` (811-845); `ColonyPanel`, `AlertsPanel`, `ColonyAlerts.Build` | ~60 `Image.sprite` atribuídos por frame; `CountOf(role)` por função e `TakeCensus` varrem todas as formigas a 4 Hz e 1 Hz e montam dezenas de strings (lixo para o GC). | Usar o censo incremental de B2; escrever sprite e texto só quando o valor muda. |
| D4 | P3 | `OnGUI`, [AntFarmGame.cs:1515](Runtime/AntFarm/AntFarmGame.cs) | A simples existência do método faz o IMGUI rodar Layout e Repaint todo frame. | Componente de debug separado, habilitado só com F2/F11. |
| D5 | P2 | `AntFarmView`, [AntFarmView.cs:598-605, 819-832](Runtime/AntFarm/AntFarmView.cs) | A janela inteira do terreno (3 texturas, 10 bytes por célula) é reenviada à GPU todo frame, mesmo sem mudança (pendência de KI-039). `RefreshBeams` varre as 1920 colunas por frame. | Pular o envio quando a origem da janela e os blocos não mudaram; subir só os retângulos sujos, ou manter o mundo todo na GPU e mover só o UV. |
| D6 | P3 | Orçamento de 25 ms da simulação, [AntFarmGame.cs:71](Runtime/AntFarm/AntFarmGame.cs) | O orçamento sozinho já admite frames de 40 fps. | Depois de A1, baixar para ~8 ms. |

### 4.5 Grade e simulações do mundo

| # | Pri | Onde | Problema | Direção |
|---|---|---|---|---|
| E1 | P2 | `WaterSimulation`, [WaterSimulation.cs:170-343](Runtime/World/WaterSimulation.cs) | Uma célula de água parada mas acordada faz duas buscas laterais de até 64 células e mais a pressão; `Check` varre toda a água a cada 0,25 s. Qualquer toque no terreno perto de um lago acorda a faixa inteira (pico de 5 ms hoje). Com milhares de formigas tirando água, o lago fica acordado: o pico vira a média. | Lista de células de água ativas em vez de acordar a faixa; cache da distância até a queda por segmento; `Check` só na água que encosta em terra. |
| E2 | P2 | `PixelGrid.MoveCell`, [PixelGrid.cs:1259-1308](Runtime/World/PixelGrid.cs) | Cada grão que cai incrementa `StructureVersion`, o que dispara `ScanStructure` e a rodada de campos. Com 30x mais terra despejada, a estrutura muda em todo tick. | Versão por região (céu × túnel, ou por bloco) em vez de global; ver A3 e A5. |
| E3 | P3 | `LooseOreFall`, [LooseOreFall.cs:65-89](Runtime/World/LooseOreFall.cs) | Com qualquer minério guardado, varre as 256 células de todo bloco com item, e cada movimento soma 2 em `StoreVersion` (que dispara A2). | Lista dos minérios soltos. |
| E4 | P3 | `_damage` (`Dictionary<int,byte>`), [PixelGrid.Damage.cs:53](Runtime/World/PixelGrid.Damage.cs) | Escrito a cada golpe e consultado em todo `Set` e `MoveCell`. | `byte[]` por célula. |
| E5 | P3 | `ScanWorkshops` e estações (fornos, bigornas, fogões, camas) | Relidas a cada tick em que a versão global muda, ou seja, sempre, com 5000 formigas. | Hash dos blocos da sala (padrão já usado em [AntColony.Farm.cs:135](Runtime/Colony/AntColony.Farm.cs)). |
| E6 | P3 | `GameSnapshot.Capture`, [GameSnapshot.cs:337-382](Runtime/Save/GameSnapshot.cs) | Captura síncrona com ~20 vetores do tamanho da área ativa: engasgo ao salvar. Com o auto-save (2026-12-10) a gravação do arquivo já vai para segundo plano, mas a captura fica no frame: ~1,1 s no Editor em Debug com 2,78 milhões de células (gzip ~0,2 s), a cada auto-save. | Copiar os vetores da grade em bloco (`Array.Copy`) no frame e montar os bytes do save em segundo plano. |

O combate já escala bem (`PointIndex`, KI-051). A física granular, a vegetação e a chuva não dependem do número de formigas além do que está em E2.

## 5. O que já está bom e não precisa mexer

- Blocos 16×16 que dormem na física granular e na água (KI-002).
- Cache de cor do terreno por bloco (KI-001).
- `FlowField.Update` incremental com queda para `Build` (o problema é a quantidade de campos e de rodadas, não o algoritmo).
- Índice espacial do combate (KI-051).
- Efeitos por evento com teto: `FloatingText` (24), partículas (6 sistemas × 200), áudio (20 fontes com intervalo mínimo). Não explodem com 5000 formigas.
- Sem LINQ nem alocação relevante no passo das formigas.

## 6. Ordem sugerida

Cada fase termina com nova captura do F11 **em build** (não no Editor) no mesmo save, mais uma cena de estresse com 1000, 2500 e 5000 formigas (o cheat F1 passa do teto de 4000 sem quebrar o desenho).

**Fase 0 — medir o que falta (antes de qualquer otimização).**
Profiler da Unity (CPU e Rendering) e Frame Debugger numa build de desenvolvimento, para repartir os ~12 ms não medidos entre pipeline, UI e motor. Acrescentar ao F11 o tempo por campo (`FlowField.UpdateTicks` já existe em [FlowField.cs:514](Runtime/Colony/FlowField.cs), só não é exibido) e o motivo de cada `Build` completo (`FallbackCounts`).

**Fase 1 — custo fixo e engasgos (o fps de hoje).** D1, D2, A2, A3, B1, B2, C2, B6.
São mudanças localizadas. Esperado: o frame de 172 formigas cai para a casa dos 5–8 ms e os engasgos de 40 ms somem ou ficam raros. Deve levar a colônia para algo como 1000 a 1500 formigas a 60 fps (estimativa).

**Fase 2 — custo por formiga.** B3, B5, B7, B4 + A5, C1 + C3 + C5, D3, D5, A7.
Aqui a formiga deixa de custar "todo tick, todo frame". Esperado: 2500 a 3500 formigas.

**Fase 3 — estrutura para 5000.** A1 (campos em segundo plano), A6 (navegação em dois níveis), A4, B8 (núcleo da formiga em vetores, movimento em Jobs/Burst), E1, E2, C4.
Mexe em save, testes e determinismo: precisa de plano próprio.

Cuidados que valem para todas as fases:

- A suíte EditMode tem ~195 colônias criadas com semente. Mudar a ordem de atualização ou o consumo do `_rng` muda resultados; os testes de comportamento precisam ser reavaliados caso a caso, não "consertados" no valor esperado.
- Espalhar as etapas da rodada de campos por vários ticks já foi tentado e revertido (quebra ordem de obra e equilíbrio do despejo). O buffer duplo de A1 não tem esse problema, porque troca todos os campos de uma vez.
- `WalkabilityMap.FastRule` é cópia da regra de `AntNavigation.IsWalkable` (KI-004): qualquer mudança em uma exige a outra.
- Subir `_maxAnts` de 4000 para 5000 ([ColonySettings.cs:10](Runtime/Colony/ColonySettings.cs) e as cenas) só no fim.

## 7. Como medir

- **Benchmark do editor** (`Editor/Diagnostics/SimBenchmark.cs`): menu **Incrementant/Diagnóstico/Benchmark do quicksave (20 s)**, com a cena AntFarm aberta, ou `SimBenchmark.Run(caminhoDoSave, segundos, intervalo, detalhe)` por `execute_code`. Monta o mundo como `AntFarmGame.Regenerate`, descarta 1 s de aquecimento (a montagem de todos os campos do zero) e roda a 1 passo por frame, sem desenho. O relatório traz o tempo por etapa, por estado, por marca de decisão da ociosa (`_stepMark`) e por `FlowField`, e a impressão digital do estado a cada intervalo.
- **Passos lentos**: a linha `Passos acima de 10 ms / 16,7 ms / 33 ms` do relatório conta os picos, que a média esconde.
- **Comparar antes e depois**: copie o save para fora da pasta `Saves` (o jogo o sobrescreve) e rode o benchmark com o mesmo arquivo. Uma otimização que não deveria mudar o comportamento tem de dar as mesmas impressões digitais; se mudou, ela mexeu na ordem ou no sorteio.
- Os tempos do editor (Mono) são maiores que os de uma build; use-os para comparar, não como meta.
- **Captura em arquivo, também na build** (`Runtime/Diagnostics/PerfCapture.cs`): **Shift+F11** no jogo grava 30 s (Shift+F11 de novo encerra antes) em `%USERPROFILE%/AppData/LocalLow/Fabula/Incrementant/PerfCaptures/captura_<data>.txt`. Traz o frame real (média, p50, p90, p99, máximo, frames lentos por segundo), cada etapa do `SimProfiler` por faixa de duração do frame, passos, rodadas e refeitos do zero por frame, os 10 piores frames com as etapas que mais pesaram e o custo por estado de formiga. A duração do frame é pareada com a simulação do frame certo (seção 0.9). A etapa de nutrientes vem aberta em depósitos, fazenda, oficinas e camas e lista de nutrientes, e `FieldUpdate` soma só o `FlowField.Update` (o despejo atualiza os seus campos por fora e não entra). Durante a captura a medição por formiga fica ligada, como com o F11 aberto.

## 8. Limites desta análise

- Nada foi executado: os tempos por item são leitura de código e extrapolação da captura. Só a tabela da seção 2 é medição (do desenvolvedor, com o F11 aberto, o que inclui o custo do próprio painel).
- Não foi verificado se a captura veio do Editor ou de build, nem a GPU usada.
- A divisão dos ~12 ms não medidos (D1 a D4) é hipótese ordenada por suspeita.
- Os corpos de `CollectRoomFronts`, `DropDisconnected` e dos campos de construção (etapa 8, pico de 9,5 ms) não foram lidos por inteiro; a etapa de construção merece a medição por campo da Fase 0.
- As faixas de população por fase são estimativas de ordem de grandeza, não promessa.
