# 49 — Árvore experimental: grupos de habilidades e habilidades novas

Proposta do projeto de 2026-10-25 (REQ-079), na branch `experimento/arvore-habilidades`. A direção vem do desenvolvedor; a estrutura técnica, o rascunho do catálogo e os números são **suposição do agente**, a confirmar.

Continuam valendo: o posicionamento do [documento 48](48_Arvore_desenhada_tuneis_interligados.md) (asset do desenho, gerador, janela de redesenho), os domínios e níveis do [documento 46](46_Arvore_de_evolucao_em_niveis_e_tuneis.md) e os custos baixos do [documento 47](47_Ritmo_das_evolucoes_formigas_e_nutrientes.md).

## Pedido do desenvolvedor (2026-10-25)

- "Hoje estamos atacando todas as habilidades de uma única vez, e também tentando montar uma aparência para ele."
- "Vamos manter o sistema de posicionamento das skills, mas vamos mudar a forma que se desenham os buracos dos formigueiros. Neste sistema, vamos fazer grupos de skills, além dos desenhos das trilhas que já é feito."
- "Vamos apagar todas as skills que existem e começar com novas. O jogador vai começar só com a sala de resíduo de folha e a sala da rainha liberados. Os custos continuarão baixos como já estão, mas serão novas habilidades."
- "Vamos fazer modificação de velocidades das formigas, onde vai mudar a velocidade de andar, de destruir blocos e de cargas, até um valor pré-determinado para elas serem as mais fracas do formigueiro."
- Pediu para documentar tudo e começar pela frente A (2026-10-25).

## Frente A — Grupos de habilidades no desenho

**Hoje.** Cada nó tem uma câmara pequena em volta e os túneis do desenho ligam os nós (documento 48).

**Proposta.**

1. **Grupo = um buraco do formigueiro** com vários nós dentro. Ele substitui as câmaras de um nó só.
2. **Dados:** o asset do desenho (`UpgradeTreeDrawing`) ganha a lista de grupos: id, nós e `Pinned` (montado à mão, o gerador não mexe). Todo nó está em exatamente um grupo, do mesmo domínio, para a coluna continuar reconhecível.
3. **Gerador:** os grupos não fixados saem do domínio × nível (um grupo por domínio em cada nível, id `<Domínio>.<nível>`). Nó que não está em nenhum grupo fixado entra no grupo automático.
4. **Forma do buraco:** o contorno sai das posições dos nós: o fecho convexo dos nós engordado por uma elipse (mais larga que alta), com a borda ondulada de leve e o piso plano, no mesmo estilo das câmaras atuais. Mover um nó na janela já molda o buraco. Um grupo de um nó só fica como a câmara de hoje.
5. **Trilhas:** os túneis do desenho continuam. Dentro do mesmo grupo não há túnel (os nós dividem o buraco); as linhas de dependência continuam aparecendo. Entre grupos e entre domínios, os túneis seguem como estão.
6. **Janela de redesenho:** mostra o contorno de cada grupo; no botão direito de um nó, "Novo grupo" (tira o nó e cria um grupo só dele) e "Juntar ao grupo de…" (os grupos do mesmo domínio). Mudar um grupo o fixa. Avisos: nó sem grupo, grupo com nós de domínios diferentes.
7. **Testes:** todo nó num grupo só, do domínio do grupo; grupos fixados sobrevivem a regerar; o contorno contém todos os nós do grupo.

## Frente B — Apagar as habilidades atuais e começar com novas

1. **Começo:** só a sala da rainha (`PaintRoom.Queen`) e a sala de resíduo de folha livres. A sala de resíduo de folha é o pincel "Folhas em nutrientes" (`PaintRoom.WasteNutrient`, modo `LeavesToNutrient`, de 2026-10-24), que já existe e já é livre: 1 folha vira 1 bloco de nutriente que a formiga leva à rainha. Hoje vêm livres também a sala de nutrientes, o berçário, o orvalho e quase todos os depósitos; as outras áreas de resíduos ficam travadas até o primeiro ataque. Todo outro pincel passa a sair de um nó da árvore.
2. **Como apagar sem quebrar o save:** o catálogo antigo dá lugar a um catálogo novo pequeno; os efeitos antigos de `UpgradeEffects` ficam neutros sem compra. Os valores do enum `QueenNode` ficam no código (a ordem é o formato do save), só saem da tela. Save antigo descarta os ids que não existem mais (já é assim).
3. **Rascunho do catálogo (custos 2 a 6 N no primeiro nível):**
   - Raiz: Câmara real.
   - Grupo Salas: uma câmara por sala liberada (nutrientes, berçário, orvalho, depósito de alimentos, de terra, de água…), em níveis.
   - Grupo Operária: três galerias repetíveis — Passo (andar), Mandíbula (destruir bloco) e Carga.
   - Grupos das outras classes ficam para depois, se o teste agradar.
4. **Testes antigos:** boa parte da suíte confere o catálogo antigo (documentos 39, 46, 47). Nesta branch eles são marcados como ignorados, com o motivo, e o catálogo novo ganha testes próprios.

## Frente C — Velocidades da operária com teto

Valores de hoje: andar `ColonySettings.AntSpeed` 24 células/s (classes de 22, jardineira, a 28, carregadora); destruir bloco pelo tempo do material (escavadora 0,5×); carga de planta 2 (carregadora 4) e de terra 3 (escavadora 6).

**Proposta:** cada galeria da operária sobe o atributo até um teto fixo em `ColonySettings`, sempre abaixo da classe mais fraca naquele atributo, para a operária continuar a mais fraca e as classes continuarem valendo a pena.

**Implementado em 2026-10-25 (tetos propostos pelo agente, a ajustar jogando).** A cena já deixa a operária mais fraca: anda a 0,8 da velocidade base (`WorkerSpeedRate`) e leva 1,67× o tempo nas tarefas (`WorkerTaskTimeFactor`). As galerias ficam na coluna Operária, nível 1, todas exigindo só a Câmara real:

| Galeria | Id | Por nível | Níveis | Custo do nível 1 | Teto (`ColonySettings`) | Referência |
|---|---|---|---|---|---|---|
| Passo (andar) | OP | +2,5% | 5 | 2 N | 0,9 da velocidade base (`WorkerMaxSpeedRate`) | jardineira, a classe mais lenta, ~0,92 |
| Mandíbula forte (quebrar bloco) | OM | −7% no tempo | 5 | 3 N | 1,1× o tempo do material (`WorkerMinDigTimeFactor`) | as outras classes 1×, a escavadora 0,5× |
| Costas fortes (carga) | OC | +1 | 2 | 5 N | planta 3, terra 5 (`WorkerMaxPlantLoad`, `WorkerMaxSoilLoad`) | carregadora 4 de planta, escavadora 6 de terra |

- **Carga é a exceção da regra:** as classes que não carregam como ofício já levam o mesmo que a operária (2 de planta, 3 de terra). "Abaixo da classe mais fraca" não deixaria a galeria dar nada, então o teto fica abaixo das especialistas. Decisão do agente, a confirmar.
- **O teto só limita o ganho:** nunca deixa a operária pior que a penalidade da cena. Com a cena sem penalidade (os testes), as galerias de andar e de quebrar bloco não mudam nada.
- **Profundidade:** as galerias somam níveis, então os níveis abrem com 5, 14, 24 e 30 de profundidade (antes 3, 7, 10, 12).

## Decisões (desenvolvedor, 2026-10-25)

1. **Nutriente no começo:** vem da sala de resíduo de folha, que converte **1 folha em 1 nutriente**. É o pincel "Folhas em nutrientes" que já existe (não muda a conversão). A sala de nutrientes vira uma compra da árvore.
2. **"As mais fracas do formigueiro":** a operária começa como hoje e as habilidades a melhoram até um **teto abaixo da classe mais fraca** em cada atributo.
3. **Tetos:** o agente propõe os números iniciais em `ColonySettings`; o desenvolvedor ajusta jogando.

## Frente D — Classes e linhas de 5 etapas (REQ-080, 2026-10-25)

Pedido depois de jogar: em 15 minutos o desenvolvedor pegou todas as melhorias da operária. Decidido com ele: liberar as classes na árvore; melhorias só da carregadora e da cortadeira por enquanto; cada tipo de bloco com 5 etapas separadas de velocidade de quebra e de carga. Leituras aprovadas: "folha" = cortar a planta em pé, "folha coletável" = pegar o pedaço caído, "bloco" = terra; as cargas são folha, terra e água (a folha coletável vira a mesma folha na mão); cada etapa fica num nível do formigueiro.

- **Classes** (coluna Formigas, salão no nível 2): cortadeira e jardineira (exigem a sala de nutrientes), carregadora (depósito de alimentos), escavadora (depósito de construção), cuidadora (berçário), no nível 2; lixeira (restos em folhas), soldado e cuspideira (depois do primeiro ataque) e fazendeira (fazenda de pulgões), no nível 3.
- **Etapas:** cada linha tem 5 etapas, uma por nível (carregadora e cortadeira: as duas primeiras no nível 2, onde abrem). Cada etapa exige a anterior completa. Etapa de velocidade = galeria de 2 níveis; de carga = 1 nível (+1).

| Linha | Quem | Efeito por etapa | Com as 5 etapas |
|---|---|---|---|
| Corte de folha (OQF) | operária | −8% no tempo (2 × −4%) | 0,66 do tempo, no piso 1,1× |
| Coleta de folha (OQC) | operária | −8% | idem |
| Quebra de bloco (OQB) | operária | −8% | idem |
| Carga de folha (OCF) | operária | +1 | 7 (carregadora − 1) |
| Carga de água (OCA) | operária | +1 | 6 |
| Carga de terra (OCT) | operária | +1 | 5 (escavadora − 1); etapas 3 a 5 EM BREVE |
| Cesto de folha (LCF) | carregadora | +1 | 4 → 9 |
| Cântaro (LCA) | carregadora | +1 | 4 → 9 |
| Caçamba (LCT) | carregadora | +1 | 6 → 11 |
| Lâmina (FQF) | cortadeira | −10% no tempo (2 × −5%) | 0,59 do tempo de base dela |
| Recolha (FQC) | cortadeira | −10% | idem |

- **Teto amarrado:** a carga da operária nunca passa da carregadora − 1 (e da escavadora − 1 na terra). A etapa da operária que só vale com a carregadora melhor exige a etapa da carregadora (ex.: Carga de folha II exige Cesto de folha I).
- **Diferenças da proposta:** a carregadora já levava 6 de terra (não 3), então a linha dela vai a 11; e 5 etapas de +1 levam a folha e a água da carregadora a 9 (a proposta dizia 8). Os grupos ficaram por domínio e nível (todas as etapas de um nível da operária num buraco): um grupo por linha e nível teria um nó só.
- **Custos (assumidos):** velocidade 3, 10, 40, 150, 800 N; carga da operária 5, 15, 60, 250, 1000 N; carregadora e cortadeira 8, 20, 60, 250, 1000 N; classes 12 a 15 N (nível 2) e 40 a 50 N (nível 3). Os níveis abrem com 25, 80, 130 e 180 de profundidade. A duração da progressão não foi medida.

## Ordem

A → B → C, todas implementadas em 2026-10-25 na branch `experimento/arvore-habilidades`.
