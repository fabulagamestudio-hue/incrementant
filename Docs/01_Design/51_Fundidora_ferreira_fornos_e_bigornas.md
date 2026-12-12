# 51 — Fundidora, ferreira, fornos e bigornas

Proposta do projeto de 2026-12-05 (REQ-114), na branch `experimento/arvore-habilidades`. A direção vem do desenvolvedor. O desenho técnico, os números e a lista de nós são **suposição do agente** e ainda precisam ser confirmados. Este documento muda a fundição e a forja do [documento 45](45_Minerios_fundicao_forja_e_equipamento.md). O funcionamento atual está descrito no [WorkshopGuide](../../Assets/Project/Scripts/Runtime/Colony/WorkshopGuide.md).

[Índice da documentação](../README.md)

## Pedido do desenvolvedor (2026-12-05)

- "Adicionar novas formigas nestas regiões, assim como construir a forja e a fundição."
- "Criar skills para as formigas de ambas as classes."
- "Assim como foi feito na fazenda de pulgão, construir locais para fundir e forjar, baseado no espaço."
- **Fundição:** os elementos são construídos com **pedra, areia e água**.
- **Forja:** os elementos são construídos com **pedra, algum mineral e água**.
- "Estes elementos poderão ficar nas paredes, não necessariamente precisam ficar no chão do ambiente."
- Cada elemento "deverá ter espaço para que a formiga responsável coloque o minério ou o mineral fundido".

## O que muda em relação ao documento 45

| Hoje (documento 45, implementado) | Proposta |
|---|---|
| A sala inteira funciona como um depósito, e a transformação acontece sozinha em qualquer célula. | A sala continua guardando os itens, mas só os **fornos** fundem e só as **bigornas** forjam. |
| Não há formiga própria: as formigas só fazem a logística. | A **fundidora** abastece os fornos e a **ferreira** forja nas bigornas. |
| Não há estrutura construída. | As formigas constroem fornos e bigornas conforme o espaço da sala, inclusive nas paredes, do mesmo jeito que as baias da fazenda. |

O documento 45 tinha evitado criar o papel de ferreira (era uma "mudança do agente, a aprovar"). Este pedido desfaz essa escolha.

## 1. Estruturas: forno e bigorna

### Onde ficam (os "lugares")

As estruturas ficam **embutidas na borda sólida da sala**: no piso ou numa parede lateral. O teto fica de fora. Por ficarem embutidas, não ocupam o vão, não fecham passagem e não diminuem o espaço que conta para as vagas e para o limite da sala.

- **Lugar:** um trecho reto de **3 células sólidas** da borda, todas encostadas no vão da sala, com mais 3 células sólidas atrás (a profundidade). No total, a estrutura ocupa **3 × 2 células**.
  - No piso, as 3 células da frente formam a superfície onde a formiga pisa.
  - Na parede, as 3 células da frente ficam de pé, viradas para o vão.
- **Boca:** a célula do meio da fileira da frente. É o **espaço do item**, onde a formiga põe o minério (no forno) ou a barra (na bigorna). As outras 5 células são o corpo, e a de trás do meio faz a chaminé do forno.
- **Leitura dos lugares:** como as baias (`CollectStalls`), os lugares são lidos de novo quando a pintura ou o terreno mudam. Cada trecho da borda é cortado em lugares de 3 células na ordem: primeiro o piso, da esquerda para a direita, e depois as paredes, de baixo para cima. A sobra menor que 3 células não vira lugar.
- **Quantos cabem:** o número de lugares é limitado pelo tamanho do vão: **1 estrutura a cada 12 células de vão** (suposição, valor igual ao de `CellsPerNurserySlot`). Uma sala de 120 células teria até 10 fornos.
- **Estrutura pronta é fixa:** como as baias com pulgão, ela fica onde está mesmo que o terreno mude ao lado. Ela só some se uma das 6 células for cavada ou desfeita, e nesse caso o material volta como item no chão.
- **Material que não serve:** um lugar sobre minério, pedra natural ou casca de bolsão também serve, porque a estrutura **substitui** o que estava ali. A célula cavada devolve o material dela, como na fortificação (REQ-104).

### Construção

A obra segue o reboco das salas (`AntColony.Lining`) e a fortificação (`AntColony.Fortify`): a formiga busca um item, leva até o lugar e o encaixa. Cada lugar pede uma lista de itens, entregues um por vez, e fica pronto quando recebe todos.

| Estrutura | Itens (suposição) | De onde vêm |
|---|---|---|
| **Forno** (fundição) | 3 pedras + 2 areias + 1 água | pedra: item da quebra de rocha (REQ-107); areia: depósito de areia ou areal; água: depósito de água |
| **Bigorna** (forja) | 3 pedras + 1 minério + 1 água | o **minério** é o "mineral" do pedido; o metal dele define o nível da bigorna (ver abaixo) |

- **Quem constrói:** qualquer formiga que faz obra (a comum e quem age como ela), como no reboco. A fundidora e a ferreira constroem primeiro os lugares da sala delas, quando não têm o que fundir ou forjar.
- **Prioridade:** igual à do reboco (escolha do jogador ao pintar a sala). A obra divide o mesmo limite da seção Obra do painel da colônia.
- **Nível da bigorna (suposição):** uma bigorna feita com minério de cobre forja no tempo base, uma de ferro em ×0,85 do tempo e uma de ouro em ×0,7. O forno não tem nível.
- Sala pintada com estruturas pela metade trabalha só com as que estão prontas. Uma sala sem nenhuma estrutura pronta não transforma nada.

### Saves antigos

Uma fundição ou forja que já estava pintada continua guardando o que tem, mas para de transformar até ganhar o primeiro forno ou a primeira bigorna. O save ganha uma versão nova para guardar as estruturas, com as células, o tipo, o nível e o que há na boca. As cargas em andamento não vão para o save, como os relógios de hoje.

## 2. Transformação

### Forno

- **Carga:** 1 minério na boca. O combustível continua sendo a **serapilheira** (decisão de 2026-10-23, documento 45): a fundidora põe 1 serapilheira no forno junto com o minério, e ela é consumida na hora. O forno com serapilheira mostra o fogo aceso.
- **Tempo:** 20 s (o mesmo de hoje, `SmeltSeconds`) × os efeitos da árvore. Depois de carregado, o forno **funciona sozinho**, como o fogo, sem precisar que a fundidora fique ao lado.
- **Saída:** a barra fica na boca até alguém tirá-la. Enquanto isso, o forno não recebe outra carga.

### Bigorna

- **Carga:** 2 barras do mesmo metal. A primeira fica na boca, e a segunda é consumida quando a ferreira começa a forjar.
- **Trabalho:** a bigorna **só avança com a ferreira ao lado**, martelando (como a ordenha da fazendeira). Se a ferreira sai, o trabalho fica parado onde estava.
- **Tempo:** 30 s (o mesmo de hoje, `ForgeSeconds`) × o nível da bigorna × os efeitos da árvore.
- **O que forja:** a escolha de hoje continua igual (`MostWantedEquip`: o tipo que mais falta e o melhor metal com 2 barras).
- **Saída:** o equipamento fica na boca até ir para o armazém.

### A sala em volta

As células do vão continuam guardando itens, como hoje. Na fundição, elas guardam minério, serapilheira e as barras que já saíram do forno. Na forja, guardam barras e equipamento pronto. Assim, o pedido de material das salas (`TryStartSmelterDelivery`) continua valendo: as carregadoras e as comuns enchem o estoque da sala, e as classes novas cuidam das estruturas.

## 3. Classes novas

| | Fundidora | Ferreira |
|---|---|---|
| `AntRole` | `Smelter = 10` | `Smith = 11` |
| Liberada por | nó **U0**, depois da fundição (FU) e da quebra de rocha (ER) | nó **H0**, depois da forja (FO) |
| Custo do nó (suposição) | 250 N, nível 4 | 900 N, nível 5 |
| Velocidade | 22 (como a fazendeira) | 22 (20 deixava a ferreira mais lenta que o teto da comum, 21,6; ajustado na etapa 2) |
| Custo da cria | 30 N | 40 N |
| Peso no automático | 1 por forno pronto, até 1 a cada 3 fornos | 1 por bigorna pronta |
| Arte | troca de rampa da paleta mestra: ferrugem/laranja (brasa) | troca de rampa: cinza-azulado (ferro) |

A fundição de pedra exige a quebra de rocha (ER), porque a pedra só vem dela. Por isso, hoje a câmara FU pode ser comprada sem que o jogador consiga construir um forno. Por isso ER é requisito do nó **U0** (decisão de 2026-12-05).

### Ordem de trabalho da fundidora (`TrySmelterWork`)

1. **Tirar a barra pronta** de um forno e levá-la ao estoque da sala, ou direto à forja se ela pedir.
2. **Carregar um forno vazio** com minério e serapilheira, pegos primeiro no estoque da fundição e, se faltar, no depósito de minério e no de serapilheira.
3. **Construir** um lugar da fundição que ainda não está pronto.
4. Sem nada disso, faz o trabalho da comum (segunda função). `RoleWorkWaiting` a devolve ao papel quando um forno pede trabalho.

### Ordem de trabalho da ferreira (`TrySmithWork`)

1. **Forjar** numa bigorna carregada que esteja sem ferreira, ficando ao lado dela até o fim (`ForgingAt`).
2. **Carregar uma bigorna vazia** com 2 barras do mesmo metal, pegas no estoque da forja e, se faltar, nas barras soltas.
3. **Levar o equipamento pronto** ao armazém do tipo.
4. **Construir** um lugar da forja.
5. Sem nada disso, faz o trabalho da comum.

### Sem a classe

Decisão do desenvolvedor em 2026-12-05: sem fundidora, a comum carrega os fornos, mais devagar (no lugar da fundidora, como a comum ajuda na Escola). Sem ferreira, **ninguém forja**. Isso torna a ferreira obrigatória para ter equipamento, e a fundidora fica sendo só um ganho de ritmo.

## 4. Habilidades (árvore)

Seguem o molde das linhas da fazendeira (`ZOR`, `ZVL`, `ZCG`, `VZ`), cada uma no domínio da sala: Minérios (nível 4) para a fundidora e Forja (nível 5) para a ferreira. Os custos ficam na faixa do nível (documento 47). Tudo é suposição.

| Código | Nome | Classe | Efeito por etapa | Etapas | Requisito |
|---|---|---|---|---|---|
| UVL | Passo quente | Fundidora | velocidade +5% | 5 | U0 |
| UFO | Fole | Fundidora | tempo do forno −5% | 5 | U0 |
| UCG | Carga dupla | Fundidora | leva +1 minério por viagem | 3 | U0 |
| UEC | Brasa guardada | Fundidora | chance de não gastar a serapilheira +10 pontos | 3 | UFO 2 |
| VU | Ovo da fundidora | Fundidora | custo da cria −6% | 5 | U0 |
| HVL | Passo firme | Ferreira | velocidade +5% | 5 | H0 |
| HMA | Martelo pesado | Ferreira | tempo de forja −5% | 5 | H0 |
| HAP | Aproveitamento | Ferreira | chance de devolver a 2ª barra +8 pontos | 3 | HMA 2 |
| VH | Ovo da ferreira | Ferreira | custo da cria −6% | 5 | H0 |

Os efeitos `SmeltTime` e `ForgeTime` de `UpgradeEffects` liam as galerias antigas **V+1** e **Y+1**, fora do catálogo desta branch; desde a etapa 6 leem as linhas UFO e HMA. A linha **HTE** (Têmpera, durabilidade do equipamento novo +10%) saiu em 2026-12-08, quando o equipamento deixou de ter durabilidade (decisão do desenvolvedor).

## 5. Arte

- **Forno** (3 × 2 células, 48 × 32 px): pedra com rejunte de barro claro (areia e água), boca em arco no centro e chaminé atrás. Estados: vazio, carregado e apagado, aceso (brasa e brilho, com 2 quadros) e com a barra pronta na boca. Versão de piso e versão de parede.
- **Bigorna** (3 × 2): bloco de pedra com a bigorna em cima, numa versão de piso e outra de parede (bigorna presa à parede). A cor do metal mostra o nível (cobre, ferro ou ouro). Estados: vazia, com barra, forjando (faísca) e com o equipamento pronto.
- **Lugar em obra:** contorno tracejado com os itens que faltam (como as marcas de obra).
- **Fundidora e ferreira:** variantes de cor dos masters das formigas (`Art/Ants/Fundidora/`, `Art/Ants/Ferreira/`).
- Tudo segue o padrão de 16 px por célula, a paleta mestra e o contorno aprovados (REQ-047).

## Etapas de implementação

Ordem da triagem de 2026-12-05 (REQ-114):

1. Este documento: desenho e decisões. **Feita** em 2026-12-05.
2. As duas classes: papel, ordem de trabalho, automático da rainha, arte por troca de cor e localização. **Feita** em 2026-12-05, com o que existe antes dos fornos e das bigornas: a fundidora abastece a fundição, a forja só anda com uma ferreira na colônia e o automático cria uma de cada com a sala pintada (detalhes no [WorkshopGuide](../../Assets/Project/Scripts/Runtime/Colony/WorkshopGuide.md)). A ferreira ainda faz só o trabalho da comum.
3. Fornos da fundição: lugares, obra, carga, transformação e save. **Feita** em 2026-12-05 (save versão 35). Diferenças do desenho acima: as 6 células do forno continuam com o material delas (o forno é um dado por cima, sem mudar a grade); o limite de 1 forno a cada 12 células soma todas as fundições; a obra pede os itens um por vez (pedras, depois areias, depois a água) e cada forno recebe uma formiga por vez; a barra tirada vai à forja se ela tem vaga, senão ao chão perto do forno. Detalhes no [WorkshopGuide](../../Assets/Project/Scripts/Runtime/Colony/WorkshopGuide.md), "Fornos da fundição".
4. Bigornas da forja: com o mesmo sistema da etapa 3 e a nova regra da forja. **Feita** em 2026-12-05 (save versão 36). A sala da forja deixou de forjar. Escolhas do agente: a obra pede pedras, depois o minério, depois a água; a primeira barra só entra quando falta algum equipamento (barra parada na bigorna não serve à fortificação) e vem do melhor metal com pelo menos 2 barras ao alcance; o tipo do equipamento é escolhido quando a ferreira começa, junto com o gasto da segunda barra; a comum só constrói as bigornas (carregar, forjar e levar o equipamento são da ferreira). Detalhes no [WorkshopGuide](../../Assets/Project/Scripts/Runtime/Colony/WorkshopGuide.md), "Bigornas da forja".
5. Arte do forno e da bigorna. **Feita** em 2026-12-05: folha `Art/Workshop/WorkshopStructures.png` (gerada por `Source~/workshop_structures.py`, 8 texels por célula) e o `WorkshopView`. Escolhas do agente: o forno do piso tem o cadinho na boca e a fornalha em arco na fileira de baixo (no piso a chaminé não aparece; na parede ela sobe pela coluna de trás); a bigorna do piso fica com a face rente ao chão e tem tina de água e tenaz embaixo; a parede da direita é a da esquerda espelhada; minério, barra e equipamento na boca usam os sprites de item das formigas; o lugar em obra mostra um ícone por item que falta e um ponto por unidade; forno aceso e bigorna em forja ganham barra de progresso. Prévia: [Fornos_e_bigornas_2026-12-05.png](../02_World_Art_UI/Fornos_e_bigornas_2026-12-05.png). Detalhes no [WorkshopGuide](../../Assets/Project/Scripts/Runtime/Colony/WorkshopGuide.md), "Desenho dos fornos e das bigornas".
6. Habilidades das duas classes na árvore. **Feita** em 2026-12-05 com a tabela da seção 4. Decisões do desenvolvedor no mesmo dia: Minérios e Forja passam do limite de 8 nós por câmara (como Blocos) e o anel de fora da árvore radial estica para caber as cadeias da ferreira. Escolhas do agente: tudo no nível 5 (o U0 já é o 3º degrau do nível 4); custos 800 a 2300 N; as linhas de velocidade e tempo seguem o molde da fazendeira (−5% ou +5% por nível, 2 níveis por etapa); a carga dupla vale ao abastecer a fundição pelo depósito (o forno recebe 1 minério por vez); a brasa guardada vale para quem carregar o forno; a 2ª barra devolvida sai no chão em frente à bigorna. Detalhes no [WorkshopGuide](../../Assets/Project/Scripts/Runtime/Colony/WorkshopGuide.md), "Habilidades da fundidora e da ferreira".

## Decisões do desenvolvedor (2026-12-05)

1. **Mineral da bigorna:** qualquer minério. O metal define o nível da bigorna: cobre no tempo base, ferro ×0,85 e ouro ×0,7.
2. **Sem a classe:** a comum carrega os fornos, mais devagar; sem ferreira, ninguém forja.
3. **Serapilheira:** continua como combustível, 1 por carga.
4. **Lugares:** 3 × 2 células embutidas no piso e nas paredes, sem o teto, e 1 estrutura a cada 12 células de vão.

5. **Liberação:** U0 exige FU e ER; H0 exige FO. A câmara FU continua sem exigir ER.
6. **Números:** os valores das tabelas acima entram como estão e são ajustados depois de jogar.

---

[← 50 — Escola: troca de classe das formigas](50_Escola_troca_de_classe.md)
