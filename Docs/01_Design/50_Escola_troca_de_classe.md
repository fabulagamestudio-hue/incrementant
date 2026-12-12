# 50 — Escola: troca de classe das formigas

Proposta do projeto de 2026-12-05 (REQ-112), na branch `experimento/arvore-habilidades`. A direção vem do desenvolvedor; o desenho técnico, os números e a lista de nós são **suposição do agente**, a confirmar.

## Pedido do desenvolvedor (2026-12-05)

- "Precisamos de uma forma de recuperar uma formiga que foi criada com a classe errada."
- Escolheu, entre as opções de lore, a **escola das cuidadoras**: "cria um ambiente novo e função para formigas que ficariam inúteis com o passar do tempo" (as cuidadoras, quando o berçário está cheio de cuidado).
- **Sem reembolso.** "O progresso da troca de classe é a nurse fazer o mesmo loop de cuidar de ovos."
- **Árvore de skills da sala**, "que vai conter o mesmo princípio de cuidar de ovos".
- **Todas as classes trocam**, inclusive soldado e cuspideira.
- **Escolha das formigas:** "o jogador escolhe quanto de uma classe vai trocar para outra classe e o jogo escolhe as formigas para isso, começando com as que não estão fazendo a função dela e depois escolhe as que estão fazendo a função".

## Lore

Na natureza, a função de uma operária muda com a idade e com a necessidade da colônia, e quem regula a mudança são os feromônios e o contato com as irmãs. Na Escola, as cuidadoras limpam a aluna e a marcam com o cheiro da função nova: é a mesma lida do berçário, só que com uma adulta. Ninguém morre e nada volta para o estoque: a formiga sai da Escola com a classe nova.

## Proposta

### 1. A sala

- **Ambiente novo** `Escola` (`PaintRoom.School`), pintado como os demais (pincel e marcas da sala), com obra, reboco e a regra da sala incompleta a 25% ([BuiltRoomsGuide](../../Assets/Project/Scripts/Runtime/Colony/BuiltRoomsGuide.md), REQ-110).
- **Compra:** câmara do catálogo da Evolução no domínio Berçário, nível 2, exige o berçário (BE) e a classe cuidadora liberada. Custo assumido: 20 N.
- **Vagas de aluna:** como as vagas de cria. Células vazias e alcançáveis da Escola divididas por `CellsPerSchoolSlot` (valor assumido: o mesmo de `CellsPerNurserySlot`). Cada aluna ocupa uma vaga no chão da sala.

### 2. O pedido do jogador

- O jogador monta um pedido: **classe de origem A → classe de destino B, quantidade N**. Exemplo: "3 carregadoras → escavadoras".
- B precisa estar liberada na árvore, A ≠ B, e N vai de 1 até quantas formigas de A existem. A rainha não entra.
- Os pedidos ficam numa **fila**, atendida em ordem. O jogador pode diminuir ou cancelar um pedido.
- Sem custo em nutrientes e sem reembolso: o preço é o tempo das cuidadoras e o da formiga parada.

### 3. Escolha das formigas

Quando a Escola tem vaga livre, a colônia chama a próxima formiga do pedido da frente da fila, nesta ordem:

1. **Fora da função:** ociosas da classe A, depois as que estão fazendo trabalho de comum (`ActingAsWorker`) ou a segunda função (`SecondFunction`).
2. **Na função:** as que estão no trabalho da própria classe.

No empate, a mais próxima da Escola. Uma formiga carregando algo termina a entrega antes de ir. Guerreiras em combate só são chamadas quando o ataque acaba.

### 4. A aluna

- Vai até a Escola e fica no estado `Studying`: não trabalha, não é chamada para tarefas e não conta como A. Enquanto espera, **anda pela sala**; quando uma cuidadora a pega, para e recebe o cuidado (decisão do desenvolvedor em 2026-12-05).
- Para o automático da rainha, ela **já conta como B**, para a rainha não criar uma B a mais enquanto a troca acontece.

### 5. O loop das cuidadoras

É o mesmo do berçário: cada aluna é um **bloco** de uma região de cuidado nova (`_school`, no mesmo formato de `RegionLoad`).

- A aula só avança enquanto há **cobertura**, ou seja, cuidadoras dentro da sala. O bloco que a cuidadora está tocando avança no ritmo dela (`CareRate`); os demais, no ritmo normal.
- As cuidadoras andam de aluna em aluna como andam entre as crias, e a Escola chama mais cuidadoras quanto mais alunas tem (`Desired`).
- **A cuidadora ensina e a comum ajuda, mais devagar** (decisão do desenvolvedor em 2026-12-05): as mesmas regras e ritmos do berçário (`CareRate`, `CommonTenderShare`). Sem ninguém cuidando, a aula para e o painel avisa.
- **Berçário × Escola:** a cuidadora escolhe a região mais carente (`Score`), como já faz entre berçário e sala de nutrientes; no empate, o berçário vem primeiro.
- **Tempo base** de uma troca: 24 s com cobertura (o de uma cria é 34 s), **igual para todas as classes** (decisão do desenvolvedor em 2026-12-05). Fica em `ColonySettings`.

### 6. Fim da troca

- `Role` vira B. A vida se ajusta na mesma proporção (uma formiga a 50% de vida sai com 50% da vida de B).
- O equipamento fica com a formiga e vale no que servir à classe nova.
- A formiga sai da vaga e volta a escolher tarefa como B.

### 7. Cancelamento

- A formiga ainda a caminho volta ao trabalho como A.
- A aluna que já começou volta como A e **perde o progresso**.

### 8. Save

- A fila de pedidos (A, B e quantas faltam).
- Por formiga: se é aluna ou chamada, a classe de destino e o progresso da aula.
- Salas da Escola como as outras (o bit da célula e o reboco).
- Um save antigo carrega sem Escola e sem pedidos.

### 9. Árvore da Escola

Decisão do desenvolvedor (2026-12-05): os nós são **comprados só com nutrientes**, como os da árvore de hoje, no domínio Berçário do catálogo da Evolução, depois da câmara da Escola. Os custos seguem baixos (documento 47).

| Nó | Efeito | Custo |
|---|---|---|
| Turma maior | +1 vaga de aluna na Escola | 15 N |
| Cheiro forte | −20% no tempo de troca | 25 N |
| Mestra | cada cuidadora cobre +1 aluna | 30 N |
| Memória | a aluna cancelada guarda o progresso, se voltar à Escola | 20 N |
| Volta rápida | a formiga sai da Escola com +50% de velocidade por 20 s | 15 N |

Os efeitos e os números são suposição do agente.

**Escolha do desenvolvedor (2026-12-05):** entram os nós 1 a 4 (Volta rápida fica de fora), no formato de linhas de etapas da árvore atual, com os números abaixo. Como o Berçário já tem 8 nós nos níveis 3 e 4 (regra 6 do documento 46), os nós ficam numa coluna própria, ESCOLA; a câmara ES continua no Berçário.

| Nó | Efeito | Etapas e custo |
|---|---|---|
| Turma maior (ETM) | −2 células por vaga de aluna por etapa (16 → 10) | 3 etapas (níveis 3, 4, 5): 40, 200, 900 N |
| Cheiro forte (EQT) | −8% no tempo da troca por etapa (24 s → ~15,8 s) | 5 etapas (níveis 3, 3, 4, 4, 5): 35, 60, 200, 300, 1000 N |
| Mestra (EMS) | cada cuidadora cobre +1 aluna na Escola por etapa | 3 etapas (níveis 3, 4, 5): 50, 250, 1100 N |
| Memória (EME) | a aluna cancelada guarda o progresso e o retoma se for chamada de novo para a mesma classe | nó único, nível 3: 45 N |

## Decisões (desenvolvedor, 2026-12-05)

1. **Árvore:** só nutrientes, sem lição cuidada.
2. **Nome:** "Escola" (en: "School").
3. **Compra:** câmara paga no domínio Berçário, nível 2, por 20 N.
4. **Tempo base:** igual para todas as classes.
5. **Cancelamento:** a aluna que já começou volta como A e perde o progresso.
6. **Aluna:** não trabalha durante a troca; anda pela sala até uma cuidadora pegá-la.
7. **Quem ensina:** a cuidadora, e a comum ajuda mais devagar.
8. **Árvore (etapa 5):** nós 1 a 4 da seção 9, em linhas de etapas, com os custos e efeitos propostos; sem Volta rápida.

## Etapas (triagem de 2026-12-05)

1. Este documento.
2. Troca de classe na colônia (sala, fila, escolha, loop, save e testes).
3. Painel da Escola no HUD.
4. Visual da sala (`RoomStyle.School` e atlas).
5. Árvore da Escola.
6. Localização, guias e Production.

As 6 etapas foram feitas em 2026-12-05. Onde está o código e como mexer: [SchoolGuide](../../Assets/Project/Scripts/Runtime/Colony/SchoolGuide.md).
