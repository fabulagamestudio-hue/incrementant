# 52 — Bicho-pau, o chefe que atravessa o mapa

Proposta do projeto de 2026-12-06 (REQ-127), na branch `experimento/arvore-habilidades`. As regras vêm do desenvolvedor. Os números propostos pelo agente foram aprovados pelo desenvolvedor como estão em 2026-12-06. Combate atual dos cupins: [RaidGuide](../../Assets/Project/Scripts/Runtime/Colony/RaidGuide.md).

[Índice da documentação](../README.md) · [Prancha do concept](../02_World_Art_UI/BichoPau_conceito_2026-12-06.png)

## Decisões do desenvolvedor (2026-12-06)

1. **Criatura:** um bicho-pau grande, animado em peças e movido por esqueleto, como os chefes do Terraria (sem quadros de sprite). Concept em [ART-042](../../Production/ART.md). A pata da garra fica como no concept.
2. **Travessia:** ~~anda de um lado do mapa até o outro~~. Desde 2026-12-06 (REQ-139), pedido do desenvolvedor: **o objetivo dele é matar a rainha.** Entra por uma borda e anda até o ponto da superfície de onde cava (na inclinação do túnel até a rainha), para ali e abre um túnel reto até ela, quebrando todas as paredes do formigueiro no caminho, e desce por ele de cabeça. Não vai embora: só sai morto ou com a rainha morta. Usa o piso do mundo como chão e ignora os blocos construídos no caminho.
3. **Quando aparece:** ~~no mesmo relógio dos ataques de cupins (4–14 minutos de jogo), cupim **ou** bicho-pau, nunca os dois juntos~~. Desde 2026-12-06 (REQ-137), pedido do desenvolvedor: relógio próprio, independente dos cupins, porque a travessia é longa e segurava os ataques. Intervalo de 10 a 25 minutos de jogo (escolha do agente, a ajustar), contado do fim da travessia anterior. Cupins podem atacar enquanto ele atravessa.
4. **Ataque:** ~~estocada: ele escolhe uma formiga e crava a garra no chão onde ela está~~. Desde 2026-12-06 (REQ-139): no cerco, golpeia de 2 em 2 segundos (era 1 s; ajustado pelo desenvolvedor no mesmo dia), alternando as garras, sem aviso, cada golpe na próxima área do túnel rumo à rainha. Tudo o que a garra atingir morre na hora.
5. **Blocos:** a garra destrói tudo o que foi construído. A parede fortificada aguenta mais estocadas, conforme o material: terra 1, pedra 2, cobre 3, ferro 4 e ouro 5.
6. **Defesa:** as formigas sobem no corpo dele e mordem do mesmo jeito que mordem os cupins. Não há limite de formigas em cima; elas ficam andando pelo corpo. As que estiverem na pata da garra quando ele estoca morrem.
7. **Saque:** quando morre, o corpo fica deitado no chão, inteiro, e rende serapilheira. As formigas desmontam o corpo peça por peça (antenas e pés primeiro, o corpo por último), cada uma levando a peça que arrancou, e entregam como serapilheira ao depósito dela ou direto à fornalha (o combustível dos fornos), sem o jogador marcar. Sem depósito com vaga nem fornalha pedindo combustível, o corpo continua no chão. (Confirmado pelo desenvolvedor em 2026-12-06, depois de uma versão em que o corpo era folha solta; o desmonte por peças, no lugar de células de serapilheira sob o desenho, foi escolhido por ele no mesmo dia, sem limite novo de formigas.)
8. **Terra natural:** a garra também abre a terra natural e a rocha para alcançar a formiga no túnel.
9. **Piso do mundo:** é a superfície gerada no começo da partida. Ele anda sobre ela mesmo que depois a colônia tenha cavado ou construído ali.
10. **Rainha:** se a rainha estiver na área do golpe, é game over na hora. Ela é o alvo do túnel (REQ-139).
11. **Liberação (2026-12-06):** o bicho-pau só vem depois de 2 ataques de cupins repelidos. ~~Depois, cada ataque tem 25% de chance de ser o bicho-pau~~ (substituído pelo relógio próprio do item 3, REQ-137).
12. **Contagem (2026-12-06):** o bicho-pau que vai embora ou morre não conta como ataque repelido; não sobe o teto de cupins nem libera as melhorias de ataques.

## Vida

O dano por segundo das formigas vem de `AntRoles.BaseDamage`: as produtivas dão 1 e o soldado dá 3 (4,5 com o S1, mais a linha SDN e a arma). Uma vida fixa ficaria impossível no começo ou trivial depois. Por isso a vida acompanha o tamanho da colônia, como a quantidade de cupins.

**Aprovado: 40 de vida por formiga adulta, com mínimo de 600 (15 adultas, o mínimo para os ataques começarem).** Isso dá cerca de 13 mordidas de soldado por formiga da colônia.

| Colônia | Vida | Dano/s se todas subirem | Tempo com todas em cima | Tempo com metade em cima |
|---|---|---|---|---|
| 15 adultas, 3 soldados | 600 | 9 + 12 = 21 | ~29 s | ~57 s |
| 30 adultas, 6 soldados com S1 | 1200 | 27 + 24 = 51 | ~24 s | ~47 s |
| 60 adultas, 12 soldados com S1 | 2400 | 54 + 48 = 102 | ~24 s | ~47 s |

As formigas precisam chegar até ele, subir pelas patas (ou pelo corpo, no túnel) e sobreviver aos golpes. Desde a REQ-139 ele não vai embora: se a colônia não o matar antes de o túnel chegar à rainha, é game over. O tempo até lá depende da fundura da rainha e das paredes fortificadas no caminho (cada área de 3 × 4 abre num golpe, a parede fortificada aguenta até 5).

## Números (aprovados em 2026-12-06)

| O quê | Valor | Motivo |
|---|---|---|
| Velocidade | 5 células/s (era 3; pedido do desenvolvedor) | Caminhada até o ponto de onde cava e descida pelo túnel |
| Golpes no cerco | 1 por segundo, alternando as garras, sem aviso (REQ-139; antes: estocada a cada 8 s com 1,5 s de garra erguida) | Pedido do desenvolvedor |
| Área atingida | 3 células de largura × 4 de altura | O buraco do concept |
| Túnel | Reto até a rainha, 55° abaixo da horizontal, uma área nova a cada 3 células (escolha do agente, a ajustar) | Ele para na superfície a essa distância da rainha |
| Saque | ~60 de serapilheira, em 29 peças | Cerca do tamanho do corpo deitado; uma peça por peça do desenho |

## Como os blocos aguentam a garra

Cada golpe dá 1 de dano em cada célula da área atingida:

- O bloco construído sem fortificação, a cria e o canteiro saem no primeiro golpe.
- A parede fortificada aguenta tantos golpes quanto o valor gravado em `Fortification`: terra 1, pedra 2, cobre 3, ferro 4, ouro 5.
- O dano acumulado na parede precisa entrar no save. Ele zera quando o bicho-pau morre.

A terra natural e a rocha também se abrem na área do golpe (decisão 8); é assim que o túnel chega à rainha.

## Pendências

- Nenhuma de regra. O piso do mundo já existe: `PixelGrid.GetSurfaceY(x)` guarda a superfície gerada, não muda quando a colônia cava ou constrói e é recalculada pela semente ao carregar o save (conferido em 2026-12-06).
