# 53 — Postos de trabalho no berçário, na escola e na fazenda

Proposta do projeto de 2026-12-11 (REQ-195), na branch `experimento/arvore-habilidades`. A direção, os materiais, as capacidades e a opção da fazenda foram decididos pelo desenvolvedor (ver "Decisões do desenvolvedor"); o desenho técnico e as consequências listadas no fim são do agente. A base é a mesma das estruturas que já existem: fornos e bigornas ([documento 51](51_Fundidora_ferreira_fornos_e_bigornas.md), [WorkshopGuide](../../Assets/Project/Scripts/Runtime/Colony/WorkshopGuide.md)), estações da cozinha ([KitchenGuide](../../Assets/Project/Scripts/Runtime/Colony/KitchenGuide.md)) e camas do hospital ([HospitalGuide](../../Assets/Project/Scripts/Runtime/Colony/HospitalGuide.md)).

[Índice da documentação](../README.md)

## Pedido do desenvolvedor (2026-12-11)

- "Temos que trabalhar agora nas salas antigas, que não tinham os espaços de criação que tem no hospital, forja e fornalha."
- Salas escolhidas: **berçário**, **escola** e **fazenda de pulgões**.
- Função escolhida: **posto de trabalho**. A formiga responsável usa o espaço, e a produção da sala continua como hoje.

## Regras comuns (iguais às da cama do hospital)

| Regra | Proposta |
|---|---|
| Tamanho e lugar | Bloco de 3 × 2 células de vão, solto na sala sobre a parede de fundo, com 1 célula de folga para as outras estruturas. O corte é o mesmo dos fornos, das bigornas, das estações e das camas (`CutRoomSites`). |
| Quantidade | 1 lugar a cada 12 células de vão da sala, como as camas. |
| Obra | Um item por vez, uma estrutura por vez na sala. O desenho mostra o contorno tracejado com os ícones do que falta. |
| Quem constrói | A comum e a especialista da sala, só com a seção da sala ligada no painel. |
| Sala incompleta (reboco) | Continua valendo: o ritmo de 25% também se aplica ao posto. |
| Save | Os lugares e o material entregue vão para o save, numa versão nova. Saves antigos carregam sem postos, que aparecem em obra. |
| Sem posto pronto | **A sala funciona como hoje**, sem ganhar nem perder nada. O posto só muda onde a formiga trabalha. Assim nenhuma colônia em andamento trava e o começo do jogo não ganha uma etapa nova (regra de não dar kit inicial nem cobrar mais no começo). |

## Berçário: berço

- **O que é:** um ninho de folhas onde a cria fica.
- **Como funciona:** ao chegar ao berçário, o ovo vai para um berço pronto com vaga, se houver; sem vaga, fica no chão como hoje. A cuidadora (ou a comum) cuida da cria no berço. A larva e a pupa ficam ali até nascer, e a adulta nasce na frente do berço.
- **Capacidade:** 2 crias por berço (suposição).
- **Material:** 2 folhas e 1 terra fofa (suposição). São materiais do começo do jogo, já que o berçário é usado desde o primeiro ovo.
- **Quem constrói:** a comum e a cuidadora, pela seção Berçário.
- **O que não muda:** as vagas do berçário (células ÷ 16), o tempo de ovo, larva e pupa, e a regra da rainha.

## Escola: carteira

- **O que é:** uma carteira com um pedaço de lousa onde a aluna assiste à aula.
- **Como funciona:** a aluna chamada vai a uma carteira pronta e livre e fica nela durante a aula, em vez de passear pela sala. A cuidadora que dá aula vai à aluna na carteira. Sem carteira livre, a aluna passeia pela sala como hoje.
- **Capacidade:** 1 aluna por carteira (suposição).
- **Material:** 2 pedras e 1 serapilheira (suposição; a escola vem no nível 2 da árvore, quando já há pedra; a serapilheira faz o papel da madeira).
- **Quem constrói:** a comum e a cuidadora, pela seção Berçário (a mesma que libera a aula hoje).
- **O que não muda:** as vagas da escola (células ÷ 16 com o desconto da árvore), o tempo da aula, a fila de pedidos e a formatura.

## Fazenda de pulgões: baia construída

- **O que é:** a baia de hoje (cocho de areia, cocho de água e lugar do pulgão) passa a ser uma estrutura construída. **Esta é a única que troca algo que já existe**: hoje a baia surge sozinha de cada trecho reto de 4 células de chão.
- **Duas opções para você escolher:**
  - **A — Baia vira obra:** a baia só existe depois de construída, no bloco 3 × 2 com os dois cochos embaixo e o lugar do pulgão em cima. Sem baia pronta, o pulgão não come nem é ordenhado (como hoje sem baia). Pede material para pôr a fazenda em funcionamento.
  - **B — Posto de ordenha à parte:** as baias de hoje ficam como estão, e o posto novo é um lugar de ordenha 3 × 2 onde a fazendeira leva o pulgão alimentado para ordenhar. Sem posto, a ordenha continua acontecendo onde o pulgão estiver, como hoje.
- **Material:** 1 areia e 1 água (decisão do desenvolvedor: sem pedra).
- **Quem constrói:** a comum e a fazendeira, pela seção da fazenda.
- **O que não muda:** o nascimento dos pulgões, a produção da ordenha e da gota, e o limite pelo depósito (KI-105).

## Arte (REQ-197, depois da lógica)

Um quadro 16 px por posto na folha `Art/Workshop/WorkshopStructures.png`, como a cama: berço de folhas, carteira com lousa e baia com dois cochos (ou posto de ordenha). Em obra, o contorno com os ícones dos itens que faltam.

## Ordem de implementação proposta (REQ-196)

1. **Berço**, porque usa o código mais próximo do da cama (a cria no berço é como o corpo na cama).
2. **Carteira.**
3. **Baia ou posto de ordenha**, conforme a opção escolhida.

Cada etapa tem: lugares e obra, uso pelo posto, save, textos pt-BR e en, testes EditMode, atualização dos guias e de `Production/`. A arte vem depois, no REQ-197.

## Decisões do desenvolvedor (2026-12-11)

1. **O posto é obrigatório.** Berçário sem berço pronto com vaga não recebe cria; escola sem carteira livre não chama aluna; fazenda sem baia construída não alimenta nem ordenha pulgão. Isso substitui a linha "Sem posto pronto" da tabela de regras comuns.
2. **Capacidades e materiais aprovados:** berço = 2 folhas + 1 terra fofa, 2 crias; carteira = 2 pedras + 1 serapilheira, 1 aluna; baia = **1 areia + 1 água** (sem pedra, pedido do desenvolvedor).
3. **Fazenda: opção A**, a baia vira obra (cochos embaixo, lugar do pulgão em cima, no bloco 3 × 2).
4. **Ordem:** berço, carteira, fazenda.

## Andamento (REQ-196)

- **Etapa 1, berço: implementada em 2026-12-11 e validada pelo desenvolvedor em 2026-12-12.** Desde 2026-12-12 os postos (berços e camas do hospital) sobem várias obras ao mesmo tempo, um item por vez em cada, como os fornos (decisão do desenvolvedor); a carteira e a baia seguem essa regra. Como funciona e onde está: [AntFarmGuide](../../Assets/Project/Scripts/Runtime/AntFarm/AntFarmGuide.md), "Berçário". A cria fica nas pontas da fileira de baixo do berço (2 por berço); a arte é provisória até o REQ-197.
- **Etapa 2, carteira: implementada e validada pelo desenvolvedor em 2026-12-12.** A aluna fica na frente da carteira durante a aula; sem carteira pronta, nenhuma aluna nova é chamada. Pedra e serapilheira vêm guardadas ou soltas e, no começo sem depósito, recém-cavadas (antes do depósito ou do despejo). Desde 2026-12-12 (decisão do desenvolvedor: "tudo que estiver no monte solto deve fazer parte das obras"), a pedra solta e a areia do monte de fora também servem às obras (carteiras, fornos, bigornas, estações, camas, reparo e fortificação; [WorkshopGuide](../../Assets/Project/Scripts/Runtime/Colony/WorkshopGuide.md), "Material do monte de fora"). Como funciona e onde está: [SchoolGuide](../../Assets/Project/Scripts/Runtime/Colony/SchoolGuide.md), "Carteiras".
- **Etapa 3, baia da fazenda: implementada e validada pelo desenvolvedor no jogo em 2026-12-12.** Decisões do desenvolvedor no mesmo dia: a fazenda ganhou uma seção própria no painel, **Fazenda de pulgões**, que pode ser desligada (obra das baias, encher os cochos e ordenhar); sem água guardada nem solta, a obra usa a água do mapa; save antigo com fazenda baixa demais para a baia (menos de 3 linhas de vão) fica sem baia e o painel de avisos aponta a falta de lugar. A baia tem os cochos nos cantos de baixo (areia à esquerda, água à direita) e o pulgão no meio da fileira de cima. Como funciona e onde está: [FarmGuide](../../Assets/Project/Scripts/Runtime/Colony/FarmGuide.md), "Baias".
- **Começo de jogo sem depósitos (opção A, escolhida pelo desenvolvedor em 2026-12-11):** a obra do berço também usa a planta colhida (a colheita é chamada pela folha que falta) e a terra cavada ou buscada na pilha de fora, como os canteiros.


## Consequências assumidas pelo agente (reversíveis)


- **Vagas:** as vagas do berçário e da escola passam a ser o **menor** entre a conta de hoje (células ÷ 16, com os descontos da árvore) e as vagas dos postos prontos (2 por berço, 1 por carteira). Assim as melhorias de área continuam valendo, e o posto vira o limite novo.
- **Começo do jogo:** o primeiro ovo espera o primeiro berço (2 folhas e 1 terra fofa). A obra entra na fila das formigas logo no começo; não há kit inicial.
- **Saves antigos:** cria já no berçário continua onde está e termina o ciclo; só os ovos novos esperam berço. Aluna já na escola termina a aula. Baia que já tinha pulgão volta **pronta** (como as camas do save 48), para a fazenda de quem já jogou não parar; as outras aparecem em obra.
