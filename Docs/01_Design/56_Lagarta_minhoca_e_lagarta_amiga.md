# 56 — Lagarta, minhoca e lagarta-amiga: criaturas que dão alimento

Proposta do projeto de 2026-12-16, na branch `experimento/arvore-habilidades`. O desenvolvedor escolheu as três criaturas entre seis sugestões do agente, decidiu o destino do alimento e aprovou as regras e os números do agente em 2026-12-16, com os ajustes das decisões abaixo. Criaturas que já existem: cupins e bicho-pau ([RaidGuide](../../Assets/Project/Scripts/Runtime/Colony/RaidGuide.md), [documento 52](52_Bicho_pau_chefe_que_atravessa_o_mapa.md)); pulgões ([FarmGuide](../../Assets/Project/Scripts/Runtime/Colony/FarmGuide.md)).

[Índice da documentação](../README.md)

## Por que

Hoje nenhuma criatura de fora dá alimento: o cupim só ataca, o bicho-pau rende serapilheira para a forja e o pulgão é da própria colônia. As três criaturas abaixo trazem nutriente de fora, cada uma de um jeito:

| Criatura | Onde | O jogador faz | Papel |
|---|---|---|---|
| Lagarta | Superfície, nas plantas | Caça antes que ela coma as folhas | Presa com pressa: rouba recurso enquanto vive |
| Minhoca | Terra natural, enterrada | Acha cavando e caça | Prêmio da escavação |
| Lagarta-amiga | Superfície, depois a sala dela | Escolta até o ninho e cuida | Visitante que produz por um tempo e vai embora |

## Decisões do desenvolvedor (2026-12-16)

1. **Destino do alimento:** as formigas levam os pedaços da criatura direto à rainha, como nutriente. Não passa pelo cultivo nem pelo depósito.
2. **Criaturas escolhidas:** lagarta, minhoca e lagarta-amiga. Gafanhoto, joaninha e aranha ficaram de fora por ora.
3. **Números aprovados**, ajustados pela dificuldade escolhida no Novo jogo (seção "Dificuldade").
4. **Minhoca:** a fuga deixa terra fofa no caminho.
5. **Lagarta-amiga:** sala própria; quanto maior a sala, mais néctar ela gera.
6. **Lagarta com 10 adultas**, antes dos cupins.
7. **Corpo no chão sem apodrecer.** A coleta entra na fila de prioridade do Trabalho e o corpo é desmontado peça por peça, igual ao do bicho-pau.
8. **Concept antes das criaturas** (2026-12-16): a arte das três (REQ-232) vem antes de lagarta, minhoca e lagarta-amiga; a base comum (REQ-233) já foi feita com desenho provisório.
9. **Concept aprovado** (2026-12-16, [prancha](../02_World_Art_UI/Presas_conceito_2026-12-16.png)): tamanho perto do real, com a compressão do bicho-pau (lagarta ~12 × 2,5 células, minhoca ~30 × 1,75, lagarta-amiga ~6 × 1,5). O número de segmentos continua 6, 8 e 3, cada um com várias células; a formiga leva na boca um pedaço do tamanho de um item. A terra fofa da fuga fica com a textura de terra despejada do jogo.
10. **Minhoca atravessa o formigueiro** (2026-12-16, depois do vídeo da primeira versão): ela vem por evento, pela borda, atravessa o formigueiro destruindo terra e salas, com terra fofa atrás, enquanto as formigas lutam; cada mordida arranca um pedaço de nutriente; se morrer, o resto vira blocos; senão, sai de cena.

11. **Lagarta-amiga** (2026-12-16, recomendações do agente aceitas): a gota de néctar é um pedaço de presa de **2 N** que as formigas da seção **Presas** levam à rainha; o néctar das flores (`StoredItems.Nectar`, depósito de néctar) não muda. A fazendeira só escolta e traz as folhas. A câmara fica na coluna **Exterior, nível 2, depois da fazenda de pulgões (PU), custo 25**, porque a escolta pede a fazendeira. As peças do jogo vêm antes do código.

12. **Borboleta** (2026-12-16, depois de ver a primeira arte): maior, perto do tamanho real; anda pelo formigueiro para sair e só então abre as asas, para sair voando largando nutrientes pelo caminho.

14. **Lagarta-amiga removida** (2026-12-16, depois de jogar as três etapas): "A lagarta amiga, como um todo, ficou ruim. Vamos tirar ela e tudo relacionado à ela". Código, arte, sala, câmara LA e textos saíram do jogo; as decisões 5, 11, 12 e 13 e a seção "Lagarta-amiga" abaixo ficam só como histórico.
15. **Vida da minhoca igual à do bicho-pau** (2026-12-16): "Vamos deixar a mesma vida, da minhoca e do bicho pau". Ela passa a usar `RaidSettings.StickInsectHealth` (6,67 por adulta, mínimo 100) e deixa de ser multiplicada pela dificuldade; a lagarta continua com 30 × dificuldade.
16. **Minhoca mais rápida e destrutiva** (2026-12-16): "Aumenta a velocidade da minhoca e também a área de destruição dela". Escolhas dele: **4 células/s** (eram 2) e túnel de **3 linhas** de altura (eram 2); a travessia continua com 40 colunas para cada lado.
17. **Pedaços pela vida perdida** (2026-12-16): com a vida do bicho-pau, um pedaço por golpe espalhou ~235 pedaços pelo túnel ("o corpo ficou todo bizarro"). Escolha dele: um pedaço a cada **1/40 da vida perdida**, então são sempre até 39 pedaços de 1 N, como com a vida 40 de antes.

13. **Números da lagarta-amiga** (2026-12-16, propostas do agente aceitas: "pode usar"): a borboleta larga **5 gotas de 2 N** (10 N) espalhadas pelo caminho ao voar por cima do formigueiro, levadas à rainha pela seção Presas; morta, a lagarta-amiga vale **1 N por bloco** (14 N deitada reta), como a lagarta e a minhoca.

## Base comum: corpo de presa

As três usam a mesma peça nova, um corpo que vira nutriente. Ela junta o desmonte do corpo do bicho-pau (REQ-138) e o corpo de formiga que a rainha come (REQ-141).

- **Corpo em segmentos.** Lagarta e minhoca são desenhadas como uma fila de segmentos que segue a cabeça, sem esqueleto de peças como o do bicho-pau. Cada segmento é uma peça do corpo morto.
- **Desmonte igual ao do bicho-pau (decisão 7).** Morta, a criatura fica deitada onde caiu, inteira. Várias formigas trabalham nela ao mesmo tempo: cada uma morde um segmento por **Dismember Seconds**, arranca, leva na boca o desenho do segmento e volta para a próxima, da ponta da cauda para a cabeça. O desenho do corpo perde o segmento levado.
- **Fila de prioridade (decisão 7).** Seção própria **Presas** na fila do Trabalho (`WorkSection` novo, com seta e interruptor como as outras) e na aba PRODUÇÃO, com quantas peças faltam. O jogador sobe ou desce a coleta em relação às outras tarefas e pode desligá-la. Quem trabalha: as formigas que retiram corpos (as mesmas do corpo de formiga e do bicho-pau), pela ordem da fila.
- **A rainha come.** O pedaço largado a até 2 células dela é comido em **2 s** e soma nutriente ao saldo. Passa pelos bônus de entrega (C3 e C+2, `CreditNutrientValue`), como o cogumelo luminoso. O HUD mostra o número flutuante sobre ela.
- **Sem apodrecer (decisão 7).** Sem caminho até a rainha, com a seção desligada ou com a rainha morta (sacrifício em curso), o corpo espera no chão o tempo que for.
- **Save:** corpos no chão (posição, criatura, segmentos que faltam); pedaço na boca volta no chão, como o corpo de formiga.

Como o nutriente é a moeda, a rainha nunca fica "cheia": todo pedaço entregue entra no saldo.

## Lagarta

- **Quando aparece.** Liberada quando a colônia chega a **10 formigas adultas** pela primeira vez (decisão 6). Relógio próprio, de **3 a 8 minutos de jogo**, contado da saída ou morte da anterior; **uma de cada vez**. Para com a chuva e com a rainha morta, como os outros relógios. Sem alerta: ela é presa, não ataque.
- **Chegada.** Entra andando por uma das bordas da área ativa, pelo chão da superfície, a **3 células/s**, e vai à planta mais perto que tenha folhas para comer.
- **Comendo.** Sobe na planta e come **1 célula de planta a cada 4 s**, de cima para baixo, como a colheita. A célula comida some, sem soltar folha. Acabou a planta, vai à próxima. Depois de comer **25 células**, desce e sai pela borda mais perto. A planta comida cresce de volta pelo crescimento normal.
- **Defesa.** Não morde. **Vida 30.** Ao levar uma mordida, acelera para **5 células/s** por 3 s, tentando ir para a próxima planta, então as formigas precisam cercá-la.
- **Quem caça.** Com lagarta na superfície, o soldado e a cuspideira a caçam como caçam o cupim da superfície (cupim vivo tem prioridade). Sem soldado, a cortadeira que for colher a mesma planta e encostar nela morde.
- **Corpo:** **6 segmentos de 2 nutrientes = 12 nutrientes** (cerca de 3 ovos de operária no começo, a 4 nutrientes cada).
- **Dedo:** fere a lagarta como fere o cupim.

## Minhoca

> **Mudou em 2026-12-16** (decisão 10): a minhoca não fica mais escondida nem foge. Ela atravessa o formigueiro cavando tudo e deixando terra fofa atrás, e cada mordida solta um pedaço. As regras abaixo são da primeira versão; as atuais estão no [PreyGuide](../../Assets/Project/Scripts/Runtime/Colony/PreyGuide.md), seção "Minhoca".

- **Onde vive.** Na geração do mapa, **1 minhoca a cada 60 colunas**, enterrada na terra natural entre **15 e 60 células** abaixo da superfície, longe de rocha e água. Fica parada, invisível, sem ocupar célula (não muda a escavação nem a física).
- **Encontro.** Quando uma formiga cava uma célula a até **2 células** dela, a minhoca aparece: metade do corpo sai na parede do túnel, com um aviso curto.
- **Fuga (decisão 4).** Se nenhuma formiga a morde por **6 s**, ela recua **4 a 8 células** para dentro da terra natural, longe do túnel, e volta a ficar escondida até ser encontrada de novo. O caminho da fuga vira **terra fofa** (granular), que cai se ficar sem apoio. Como não abre túnel, não alaga nem expõe salas, mas pode derrubar terra num túnel ao lado.
- **Defesa.** Não morde. **Vida igual à do bicho-pau** (6,67 por adulta, mínimo 100; decisão 15). Mordida não a faz fugir antes dos 6 s.
- **Quem caça.** Toda formiga que estiver a até **3 células** dela larga o trabalho e morde, enquanto ela estiver à vista. Soldado e cuspideira descem até ela, como com cupim dentro do ninho.
- **Corpo:** **8 segmentos de 3 nutrientes = 24 nutrientes**. Morta dentro do túnel, o corpo fica deitado no chão do túnel.
- **Save:** posição de cada minhoca escondida e da que está à vista, com a vida.

## Lagarta-amiga

> **Removida em 2026-12-16** (decisão 14). O texto abaixo é só histórico.

Inspirada em lagartas de borboleta (licenídeas) que as formigas levam para o ninho e que soltam um néctar que elas bebem.

- **Sala própria (decisão 5).** Pincel novo **Sala da lagarta-amiga** no menu AMBIENTES, liberado por uma câmara da Evolução (toda sala tem câmara; coluna Exterior, nível 2, depois da fazenda de pulgões, custo 25, decisão 11). Pinta só no formigueiro, com o limite de área dos depósitos (150 células). Uma lagarta por sala.
- **Liberação.** O relógio dela só corre com uma sala pintada e vazia. Intervalo de **8 a 15 minutos de jogo**; uma de cada vez.
- **Chegada.** Aparece parada numa planta perto da entrada, com aviso. Fica **3 minutos de jogo** esperando; se ninguém a buscar, vira borboleta e vai embora.
- **Escolta.** Uma fazendeira (ou, sem fazendeira, uma comum ociosa) vai até ela e a leva na boca, como o ovo, até a sala vazia mais perto.
- **Quanto maior a sala, mais néctar (decisão 5).** A sala conta o vão escavado dentro da área pintada, como a cozinha conta as estações. Com **N** células de vão, ela solta **N ÷ 12 gotas por minuto** (24 células = 2 gotas/min, uma a cada 30 s; 150 células = 12,5 gotas/min) e come **N ÷ 24 folhas por minuto**, que a fazendeira traz do depósito de alimentos. Sem folha, para de soltar.
- **Néctar.** A gota cai no chão da sala e vira um pedaço de presa de **2 nutrientes** que as formigas da seção Presas levam à rainha (decisões 1 e 11).
- **Saída (decisão 12).** Depois de **10 minutos de jogo** na sala, vira pupa por 30 s e sai borboleta, perto do tamanho real (~11 células de asa a asa). Ela **anda** pelo formigueiro até a entrada com as asas fechadas e só lá fora **abre as asas** e sai voando, **largando nutrientes pelo caminho** (pedaços que as formigas levam à rainha). A sala fica vazia esperando a próxima.

| Vão da sala | Gotas em 10 min | Nutriente | Folhas gastas |
|---|---|---|---|
| 24 células | 20 | 40 | 10 |
| 60 células | 50 | 100 | 25 |
| 150 células | 125 | 250 | ~63 |

- **Ataques.** Os cupins a mordem como mordem os pulgões (objetivo Pulgões); mordida, ela morre e vira corpo de presa a **1 nutriente por bloco** (14 deitada reta, decisão 13). As formigas e o dedo não a ferem.

## Dificuldade (decisão 3)

Escalas novas em `Menu.GameDifficultyScales`, no mesmo formato das que existem. Proposta do agente; Normal e Aprendiz valem 1.

| | Fácil | Normal | Difícil |
|---|---|---|---|
| Intervalo da lagarta e da lagarta-amiga | × 2/3 (vêm mais vezes) | × 1 | × 1,5 |
| Minhocas no mapa | 1 a cada 40 colunas | 1 a cada 60 | 1 a cada 90 |
| Vida da lagarta | × 0,5 | × 1 | × 1,5 |
| Tempo da lagarta-amiga entre as gotas | × 2/3 (`ProductionTime`) | × 1 | × 1,5 |

- O nutriente de cada pedaço e de cada gota não muda com a dificuldade: o ritmo muda, o valor não.
- **Aprendiz** não tem ameaças (`HasThreats`), mas as três criaturas não são ameaças e aparecem nos tempos do Normal. A gota da lagarta-amiga não fica instantânea (`InstantProduction` não vale para ela), senão a sala daria néctar sem limite.

## Números aprovados (Normal)

| | Lagarta | Minhoca | Lagarta-amiga |
|---|---|---|---|
| Liberação | 10 adultas | desde o começo | sala pintada e vazia |
| Intervalo | 3 a 8 min | gerada no mapa, 1 a cada 60 colunas | 8 a 15 min |
| Vida | 30 | 40 | — (cupim mata) |
| Nutriente | 12 (6 × 2) | 24 (8 × 3) | 40 a 250, conforme o vão da sala |
| Custo para a colônia | folhas comidas (até 25 células) | tempo de cavar e cercar | folhas, a câmara e a área da sala |

Para comparar: o ovo de operária custa 4 nutrientes no começo; o cogumelo luminoso vale 15; o corpo de formiga vale metade do custo da cria.

## Ordem de implementação

1. Base comum: corpo de presa (segmentos, desmonte como o do bicho-pau, seção Presas na fila, rainha come, save).
2. Lagarta (usa a base e o combate da superfície).
3. Minhoca (usa a base e mexe com escavação e terra fofa).
4. Lagarta-amiga (sala nova com câmara, escolta, néctar; o corpo de presa só entra quando o cupim a mata).

O concept das três (REQ-232) vem antes dos itens 2 a 4 (decisão 8) e foi aprovado (decisão 9). Os segmentos maiores pedem que a base desenhe cada segmento como um sprite grande ancorado na sua célula, com o corpo mais espaçado; isso entra com a lagarta.

## Pendências


- Escalas de dificuldade acima: propostas, a conferir quando cada criatura for jogada.
- Leitura do agente, a confirmar: "entrar na fila de prioridade" virou a seção própria **Presas** na fila do Trabalho, separada do desmembramento dos cupins.
