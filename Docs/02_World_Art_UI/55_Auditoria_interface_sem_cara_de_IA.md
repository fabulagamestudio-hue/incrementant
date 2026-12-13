# 55. Auditoria: interface sem cara de IA

Relatório do REQ-209, de 2026-12-12, baseado no [checklist 54](54_Checklist_de_interface_sem_cara_de_IA.md). Nenhum texto do jogo foi editado; as correções aprovadas entram no REQ-210.

**Aplicado no REQ-210 (2026-12-12):** as 53 confirmadas, mais os atalhos `tree.recenter`, `gameover.load` e `gameover.new` (decisão sobre atalhos) e as entradas novas do glossário (Coletar, Reparar, Fortificar, Ctrl+rolagem). Os demais itens de "A confirmar" e "Fora do checklist" foram decididos e aplicados no mesmo dia: faixas de ataque mantidas em caixa alta; `breed.resources`, `save.othermode` e títulos do glossário como propostos; dica do modo da rainha passa a usar `queen.mode.desc.*` (`tip.mode.*` removidas); parêntese de `tip.brush.litterstore` levado à entrada Depósitos do glossário; "Menu Ferramentas"/"FERRAMENTAS", "Leaves to nutrients" e soldados e cuspideiras no lugar de "guerreiras"; nomes antigos das melhorias trocados em `Docs/01_Design`. As entradas de sala do glossário e `tip.colony.up`/`down` ficaram como estavam, como a tabela propunha. A frase do "Sobre o jogo" já troca de idioma: o texto fixo do setup bate com `menu.tagline.dot` do catálogo.

## Escopo e método

- Lido inteiro: `Assets/Project/Scripts/Editor/Localization/LocalizationCatalog.cs` (838 chamadas `Add`, mais as tabelas de nós da Evolução) e `LocalizationCatalog.Glossary.cs`. O português dos nós da rainha e do formigueiro vem de `Runtime/Colony/QueenTree.cs` e `Runtime/UI/HiveTreeInfo.cs`; só os nomes desses nós foram conferidos lá.
- Estrutura de tela: busca dirigida em `Editor/UI/AntFarmHudSetup*.cs` (rodapé, dica, cabeçalho de painel) e nos pontos do runtime que montam as dicas (`AntFarmHud.cs`, `HudTooltipTexts.cs`, `PauseMenu.cs`).
- Valem as decisões do desenvolvedor: controle óbvio só no tutorial e no glossário (as chaves `tutorial.*` e `glossary.*` podem ter controles); caixa alta em rótulo curto de UI não conta; texto curto, sem explicar o que a tela mostra.
- Uma "ocorrência" é uma linha deste relatório. Quando um padrão se repete em várias chaves iguais, a linha agrupa as chaves e diz quantas são.
- Fora do escopo: `pause.quitnote` ("SAIR SÓ FECHA O JOGO COMPILADO") só aparece no editor (`PauseMenu.cs:133`, dentro de `Application.isEditor`).
- Sinais sem ocorrência confirmada: 2 (gerúndio de fechamento), 4 (verbo simples evitado), 5 (paralelismo), 8 (ressalva didática), 9 (atribuição vaga), 17 (markup), 18 (ícone em todo título: os cabeçalhos de painel de `BuildPanelWithHeader` são só texto). Os textos de aviso (`alerts.*`) e de estado (`tip.st.*`) estão, em geral, no padrão bom: fato, número e consequência.

## Resumo

### Total por sinal

Uma ocorrência pode ter mais de um sinal.

| Sinal | Ocorrências |
|---|---|
| 1. Importância inflada | 2 |
| 3. Vocabulário de IA / folheto | 7 |
| 6. Regra de três | 4 |
| 7. Frase de transição e de fecho | 3 |
| 10. Preâmbulo e bajulação | 1 (fraco) |
| 11. Explicar o óbvio (inclui gesto e tecla) | 27 |
| 12. Tom de manual | 1 |
| 13. Título que se repete no texto | 25 |
| 16. Separador ligando frases | 2 |
| 19. Rodapé de instrução | 1 |
| 20. Densidade de template | 7 |
| Regra do REQ-207 (controle em dica ou janela) | 5 |

Total: **53 ocorrências** confirmadas (mais de 150 chaves, contando os padrões agrupados e as linhas Área), mais 9 itens "a confirmar" e 6 inconsistências fora do checklist.

### As 10 piores

| # | Chave | Texto atual (pt) | Proposta (pt) |
|---|---|---|---|
| 1 | `hud.hint` | "WASD / BOTÃO DO MEIO: MOVER CÂMERA · ESC: MENU" | sem texto padrão: o rodapé só aparece quando há status |
| 2 | `tip.room.inspect` | "Clique com o Dedo para ver a ficha da sala." (em toda dica de sala) | remover da dica; ensinar no tutorial e no glossário |
| 3 | `tip.brush.finger.brush` / `.free` | "... Ctrl+scroll muda o tamanho." | tirar a frase do atalho e o "Dedo:" do começo |
| 4 | `ui.back` | "[ESC] VOLTAR" | "VOLTAR" |
| 5 | `tip.menu.depots` | "Depósitos de alimentos, de construção, de água, de areia e de cogumelos. O que as formigas trazem..." | "O que as formigas trazem fica guardado aqui e sai daqui primeiro, sem fechar a passagem." |
| 6 | `tip.brush.fortify` | 8 frases com regras de troca, marca e devolução | 2 frases; o resto vai a uma entrada nova do glossário |
| 7 | `tip.colony.toggle` (e `tip.colony.route.toggle`) | "Clique para ligar ou parar. Parada, ..." | "Parada, nenhuma formiga nova entra; quem já está termina o que carrega." |
| 8 | `tip.role.choose` | "Clique para a rainha pôr só este tipo." (em toda dica de classe) | remover |
| 9 | `queen.J1.name` | "Produção otimizada de fungo" | "Fungo ligeiro" |
| 10 | `menu.tagline` (e `.dot`) | "Uma colônia em constante transformação" | "Um formigueiro que cresce pelo que você cava." |

### Padrões que uma regra só resolve

1. **Dica que começa com o nome do botão ("Nome: ...").** O botão já mostra o nome (os pincéis têm rótulo, `AntFarmHudSetup.cs:461`; as linhas do painel e as classes também). Afeta `tip.brush.*` (28 chaves), `tip.colony.section.*` (29), `tip.role.*` e `tip.card.*` (15), `tip.menu.*` (8), `tip.mode.*` e `tip.stance.*` (5), `tip.brush.*.locked` (7). Regra: a dica começa no fato; o nome sai.
2. **Dica que começa com o gesto ("Clique para...", "Arraste para...").** `tip.colony.toggle`, `tip.colony.route.toggle`, `tip.colony.school.from`, `tip.colony.school.to`, `tip.colony.slider`, `tip.role.choose`, `tip.room.inspect`. Regra: a dica diz a consequência, não o gesto.
3. **Tecla de atalho em botão, rodapé ou dica.** `hud.hint`, `ui.back`, `tip.pause`, `tip.brush.finger.brush/.free` (confirmados) e `tree.recenter`, `gameover.load`, `gameover.new` (a confirmar). Pede uma decisão única: o REQ-207 vale também para atalhos de teclado? Se valer, todos saem e vão ao glossário.
4. **Dica de bloqueado que repete o nome duas vezes.** `tip.brush.orestore.locked`, `.smelter.locked`, `.forge.locked`, `.armory.locked`, `.wardrobe.locked`, `.farm.locked`, `tip.brush.waste.locked` ("Fundição: bloqueada até você comprar a câmara Fundição em Evolução"). Já existe a genérica `tip.brush.locked` ("Bloqueado: compre a câmara {0} em Evolução."): usar só ela.
5. **Nome de melhoria com adjetivo de folheto.** "otimizada", "integrado/integrada", "produtivo" e "organizado" quatro vezes. Regra: o nome diz a imagem concreta do efeito.
6. **Dica de pincel longa que repete o glossário.** `tip.brush.fortify`, `.hospital`, `.repair`, `.collect` e as `waste.mode.*.tip`. Regra: dica de no máximo 2 frases com o dado que muda a decisão; o resto no glossário. Atenção: o glossário não tem entrada para Fortificar, Reparar nem Coletar, então cortar sem criar a entrada apaga informação.
7. **Efeito que repete o nome do nó.** As linhas `Área:` (`upgrade.<A…><n>.effect`, geradas em `LocalizationCatalog.cs:1291`) e `upgrade.T0.effect`. Regra: o efeito começa no número.

---

## Ocorrências por área

Colunas: chave · texto atual · sinal(is) · proposta pt / en · risco. Quando o problema só existe no pt, a proposta en acompanha a pt.

### 1. HUD, menus da barra e dicas de pincel

| Chave | Texto atual | Sinais | Proposta pt / en | Risco |
|---|---|---|---|---|
| `hud.hint` | "WASD / BOTÃO DO MEIO: MOVER CÂMERA · ESC: MENU" / "WASD / MIDDLE BUTTON: MOVE CAMERA · ESC: MENU" | 19, 16, REQ-207 | Sem texto padrão: quando não há status, o rodapé fica vazio. Exige mudar `AntFarmHud.cs:900` (`DefaultHintKey`), não só o texto. | Nenhum: câmera e ESC estão em `tutorial.welcome`, `glossary.camera` e `glossary.tips`. |
| `tip.room.inspect` | "Clique com o Dedo para ver a ficha da sala." (anexada a toda dica de sala, `HudTooltipTexts.cs:50`) | 11, REQ-207 | Remover da dica. / Remove. | **Sim:** a ficha da sala só fica no `glossary.tips`; o tutorial não a ensina. Sugestão: um passo curto no tutorial. |
| `tip.brush.finger.brush` | "Dedo: clique num cupim para feri-lo. Clicar na rainha força um ovo. Segure e arraste para quebrar sob o pincel os blocos encostados no formigueiro; cada bloco vira item solto. Ctrl+scroll muda o tamanho." | REQ-207, 11, 13 | "Fere cupins e, na rainha, força um ovo. Quebra os blocos sob o pincel encostados no formigueiro; cada um vira item solto." / "Hurts termites and, on the queen, forces an egg. Breaks the blocks under the brush next to the anthill; each becomes a loose item." | **Sim:** Ctrl+scroll não está no glossário. Acrescentar a `glossary.finger` ou `glossary.tips` no REQ-210. |
| `tip.brush.finger.free` | "Dedo livre: clique num cupim... Segure e arraste para quebrar tudo sob o pincel, menos a rocha-mãe; ... Ctrl+scroll muda o tamanho." | REQ-207, 11, 13 | "Fere cupins e, na rainha, força um ovo. Quebra tudo sob o pincel, menos a rocha-mãe; cada bloco vira item solto." / "Hurts termites and, on the queen, forces an egg. Breaks everything under the brush except bedrock; each block becomes a loose item." | Mesmo da linha acima. |
| `tip.menu.depots` | "Depósitos de alimentos, de construção, de água, de areia e de cogumelos. O que as formigas trazem de fora fica guardado ali, sem fechar a passagem, e é usado de lá primeiro." | 11, 13, 20 | "O que as formigas trazem fica guardado aqui e sai daqui primeiro, sem fechar a passagem." / "What the ants bring is kept here and used from here first, without blocking the way." | Nenhum: a lista de tipos é o próprio submenu (e já está desatualizada: faltam nutrientes, serapilheira, néctar e minério). |
| `tip.menu.environments` | "Salas do formigueiro. Pinte onde ficam a rainha, o cultivo, as crias, o lixo, o orvalho, os pulgões e os depósitos." | 11, 13 | "Pinte para que serve cada câmara cavada." / "Paint what each dug chamber is for." | Nenhum: o submenu mostra as salas. |
| `tip.menu.colony` | "Painel da colônia: estatísticas das formigas e da produção, atributos e quais trabalhos ficam ativos." | 11, 13 | "Pare ou limite cada trabalho e veja a produção por segundo." / "Stop or cap each job and see production per second." | Nenhum: as abas mostram o resto. |
| `tip.menu.alerts` | "Avisos: o que está parado, incompleto ou faltando em cada ambiente e em cada classe de formiga." | 13, 6 | "O que está parado ou faltando, por sala e por classe." / "What is stopped or missing, by room and by class." | Nenhum. |
| `tip.menu.queen` | "Rainha: escolha o tipo de formiga que ela põe, como reage aos cupins e acompanhe a criação." | 13, 6 | "Que formiga nasce e como a rainha reage aos cupins." / "Which ant hatches and how the queen reacts to termites." | Nenhum. |
| `tip.menu.paint` | "Ferramentas do mapa: cavar terra, marcar obras e o dedo, que fere cupins." | 13, 11 | "Marque o que cavar e construir. O Dedo fere cupins." / "Mark what to dig and build. The Finger hurts termites." | Nenhum. |
| `tip.menu.fortify` | "Fortificar: escolha o material das paredes de terra que a chuva não pode derrubar. Terra batida, pedra e placas de cobre, ferro e ouro; cada etapa é liberada em Evolução." | 13, 11 | "Material das paredes que a chuva não derruba. Cada um é liberado na Evolução." / "Material for the walls the rain can't bring down. Each one unlocks in Evolution." | Nenhum: os materiais são os botões do submenu. |
| `tip.menu.evolution` | "Evolução: gaste nutrientes em novas classes de formiga e melhorias." | 13 | "Gaste nutrientes em classes novas e melhorias." / "Spend nutrients on new classes and upgrades." | Nenhum. |
| `tip.brush.fortify` | "{0}: pinte as paredes de terra do formigueiro que a chuva não pode derrubar. As formigas encaixam nelas este material: ... Pintar sobre uma parede com outro material troca ... Feito o serviço, a marca some. O material vem guardado, solto ou recém-cavado. Cavar a parede devolve o material." (8 frases) | 20, 11 | "Pinte as paredes que a chuva não pode derrubar. Terra batida: a água leva o triplo do tempo; pedra e metal não amolecem." / "Paint the walls the rain must not bring down. Packed soil: water takes three times as long; stone and metal don't soften." | **Sim:** troca de material, origem do material e devolução ao cavar saem; precisam de uma entrada `glossary.fortify` nova. |
| `tip.brush.hospital` | "Hospital: ganha 1 cama a cada 12 células, ... Na cama, a médica dá 3 doses de 1 nutriente da rainha (no começo, no meio e no fim) e a formiga volta viva." (4 frases longas) | 20, 13 | "1 cama a cada 12 células (3 pedras, 1 areia, 1 nutriente da rainha). Formiga morta em combate vem para cá e a médica a traz de volta com 3 doses." / "1 bed per 12 cells (3 stones, 1 sand, 1 queen nutrient). Ants killed in combat come here and the medic brings them back with 3 doses." | Pequeno: "com as camas cheias, esperam no chão" e o horário das doses ficam só em `glossary.hospital`. |
| `tip.brush.collect` | "Coletar: marque folhas, a grama do chão, a serapilheira e água da superfície, fora dos depósitos, para as formigas buscarem. Terra e pedra ficam para o Cavar. A grama colhida volta a crescer. Sem a marca, elas não coletam nada lá fora." | 20, 13 | "Marque folhas, grama, serapilheira e água da superfície. Sem marca, ninguém coleta lá fora. A grama colhida volta a crescer." / "Mark surface leaves, grass, leaf litter and water. Without a mark, nobody collects outside. Harvested grass grows back." | Pequeno: "terra e pedra ficam para o Cavar" sai (não há entrada de glossário para Coletar). |
| `tip.brush.repair` | "Reparar: pinte a área das construções que quer manter. Bloco com rachadura ali (golpe largado no meio ou a água de uma poça encostada numa obra da superfície) recebe um grão de areia ... A marca fica no lugar." | 20, 11, 13 | "Pinte as obras que quer manter. Bloco rachado ali recebe 1 areia e volta inteiro. A marca fica." / "Paint the structures you want to keep. A cracked block there gets 1 sand and is whole again. The mark stays." | Pequeno: as causas da rachadura e a origem da areia saem (não há entrada de glossário para Reparar). |
| `tip.brush.*.locked` (7 chaves: `orestore`, `smelter`, `forge`, `armory`, `wardrobe`, `farm`, `waste`) | "Fundição: bloqueada até você comprar a câmara Fundição em Evolução." / "Armazém de ferramentas e armas: bloqueado até você comprar a câmara correspondente em Evolução." | 13, 12 | Usar só `tip.brush.locked`: "Compre a câmara {0} na Evolução." / "Buy the {0} chamber in Evolution." `tip.brush.waste.locked`: "Liberado ao repelir o primeiro ataque de cupins." / "Unlocks when you repel the first termite attack." | Nenhum. |
| Padrão `tip.brush.*` "Nome:" (28 chaves: `dig`, `build`, `glowmushroom`, `queenroom`, `nutrientroom`, `nursery`, `waste`, `foodstore`, `blockstore`, `waterstore`, `sandstore`, `kitchen`, `nutrientstore`, `mushroomstore`, `litterstore`, `nectarstore`, `orestore`, `smelter`, `forge`, `armory`, `wardrobe`, `farm`, `school`, `soldierpost`, `spitterpost`, `dew`, `finger`, e `waste.mode.nutrient.tip` com "Sala de folhas:") | ex.: "Cavar: marque a terra que as escavadoras devem tirar." / "Depósito de água: guarda a água tirada do mapa. ..." | 13 | Tirar o prefixo "Nome:" e começar no verbo: "Marque a terra que as escavadoras devem tirar." / "Mark the soil the diggers must remove." | Nenhum: o botão mostra o nome. |
| `tip.rooms.hide` / `tip.rooms.show` | "Esconder ambientes: a pintura das salas e dos depósitos some do terreno. Com um pincel de ambiente na mão, ela volta a aparecer." / "Mostrar ambientes: a pintura ... volta a aparecer no terreno." | 13, 11 | hide: "Com um pincel de ambiente na mão, a pintura volta." / "With a room brush in hand, the paint shows again." show: remover. | Nenhum: o botão alterna e o efeito é visível. |
| `tip.pause` | "Pausa ou retoma a simulação (tecla P)." | 11 | Remover a dica. / Remove. | Nenhum: a tecla P está em `glossary.pause`. |
| `tip.glossary` | "Glossário: a explicação de cada parte do jogo." | 11, 13 | "Glossário" / "Glossary" (o botão é só "?"). | Nenhum. |
| `tip.card.ants` | "Formigas: adultas / vagas de adulta (vêm da área escavada do formigueiro) e crias." | 11, 13 | "Vagas de adulta vêm da área escavada." / "Adult slots come from the dug area." | Nenhum: o formato do cartão já está em `glossary.cards`. |

### 2. Painel da colônia

| Chave | Texto atual | Sinais | Proposta pt / en | Risco |
|---|---|---|---|---|
| Padrão `tip.colony.section.*` (29 chaves, de `dig` a `pickitems`) | ex.: "Escavação: cavar a terra marcada e levá-la para fora." / "Fundição: todo o trabalho nos fornos: construir, carregar, tirar as barras e levar minério e serapilheira à fundição. Parada, ..." | 13 (e 20 nas que encadeiam dois-pontos: `furnace`, `anvil`, `kitchen`) | Tirar "Nome:"; nas três de oficina, "Todo o trabalho nos fornos: construir, carregar, tirar as barras e levar minério e serapilheira. Parada, a fundidora faz o trabalho da comum." / "All work at the furnaces: ..." | Nenhum: a linha mostra o nome da seção. |
| `tip.colony.toggle` | "Clique para ligar ou parar. Parada, nenhuma formiga nova entra; quem está nela termina o que carrega." | 11 | "Parada, nenhuma formiga nova entra; quem já está termina o que carrega." / "Stopped, no new ant joins; those in it finish what they carry." | Nenhum. |
| `tip.colony.route.toggle` | "Clique para ligar ou desligar este destino. Desligado, as formigas pulam para o próximo da lista." | 11 | "Desligado, as formigas pulam para o próximo da lista." / "When off, ants skip to the next one on the list." | Nenhum. |
| `tip.colony.school.from` | "Classe de origem. Clique para abrir a lista; só aparecem as classes que você tem, com quantas adultas há." | 11 | "Classe de origem. Só aparecem as que você tem, com quantas adultas." / "Source class. Only classes you have, with how many adults." | Nenhum. |
| `tip.colony.school.to` | "Classe de destino. Clique para abrir a lista; só aparecem as classes liberadas na Evolução." | 11 | "Classe de destino. Só aparecem as liberadas na Evolução." / "Target class. Only classes unlocked in Evolution." | Nenhum. |
| `tip.colony.slider` | "Arraste para escolher o limite; no fim do trilho, fica sem limite." | 11 | "No fim do trilho, fica sem limite." / "At the end of the track, there is no limit." | Nenhum. |
| `tip.colony.minus` | "Diminui o limite de formigas nesta seção." | 11 | Remover a dica. / Remove. | Nenhum. |
| `tip.colony.school.plus` | "Uma formiga a mais neste pedido." | 11 | Remover a dica. / Remove. | Nenhum (o `minus` da escola fica: traz a perda de progresso). |
| `colony.prod.intro` | "O que todos os fornos e bigornas fazem. No automático, a colônia decide." | 13, 11 (fraco) | "Vale para todos os fornos e bigornas. No automático, a colônia decide." / "Applies to every furnace and anvil. On automatic, the colony decides." | Nenhum. |
| `colony.route.intro` | "Cada recurso vai ao 1º destino ligado com sala e vaga; o destaque verde mostra qual é agora." | 11 (fraco) | "Cada recurso vai ao 1º destino ligado, com sala e vaga." / "Each resource goes to the first destination that is on, built and not full." | Pequeno: o significado do verde deixa de ser dito; se o destaque não for óbvio, manter. |

### 3. Rainha e classes

| Chave | Texto atual | Sinais | Proposta pt / en | Risco |
|---|---|---|---|---|
| `tip.role.choose` | "Clique para a rainha pôr só este tipo." (anexada a toda dica de classe, `HudTooltipTexts.cs:291`) | 11 | Remover. / Remove. | Nenhum: `glossary.mode` explica o modo Tipo específico. |
| `tip.role.digger`, `glossary.digger` (e "Escavadoras são as especialistas" em `glossary.dig`) | "Escavadora: especialista em cavar a terra marcada e despejá-la fora." | 1 (fraco), 13 | "Cava a terra marcada mais rápido que a operária e a despeja fora." / "Digs the marked soil faster than a worker and dumps it outside." | Nenhum. |
| `tip.mode.automatic`, `tip.mode.specific`, `tip.mode.paused`, `tip.stance.defensive`, `tip.stance.offensive` | "Automático: a rainha escolhe o tipo do próximo ovo para equilibrar a colônia." etc. | 13 | Tirar o prefixo. `automatic`: "O próximo ovo é da classe que mais falta." / "The next egg is the class most needed." (igual a `queen.mode.desc.auto`, que é mais concreto que "equilibrar"). | Nenhum. |
| Padrão `tip.role.*` e `tip.card.*` "Nome:" (15 chaves: 13 classes fora a escavadora, `tip.card.nutrients`, `tip.card.queen`) | ex.: "Operária: faz de tudo um pouco..." / "Rainha: precisa da própria sala..." | 13 | Tirar "Nome:". | Nenhum: o botão e o cartão mostram o nome. |

### 4. Evolução

| Chave | Texto atual | Sinais | Proposta pt / en | Risco |
|---|---|---|---|---|
| `queen.J1.name` (pt em `QueenTree.cs`) | "Produção otimizada de fungo" / "Optimized fungus production" | 3 | "Fungo ligeiro" / "Quick fungus" | Nenhum de jogo; o nome aparece em requisitos e documentos. |
| `upgrade.D5.name` | "Logística integrada" / "Integrated logistics" | 3 | "Depósito vizinho" / "Nearby storage" | Idem. |
| `hive.C4.name`, `hive.C3.name` (pt em `HiveTreeInfo.cs`) | "Cultivo integrado" / "Cultivo produtivo" | 3 | "Reserva nos canteiros" / "Bed reserve"; "Planta rendosa" / "Rich plants" | Idem. Confirmar se a árvore antiga do formigueiro ainda aparece no jogo. |
| `hive.C1.name`, `hive.B3.name`, `hive.D1.name`, `upgrade.T1.name` | "Canteiros organizados", "Berçário organizado", "Pilhas organizadas", "Despejo organizado" | 3 (repetição) | "Canteiros em fila" / "Bed rows"; "Berçário apertado" / "Snug nursery"; "Pilhas altas" / "Tall piles"; "Mais saídas" / "More exits" | Idem. |
| `upgrade.P0.effect` (en) | pt "O centro do formigueiro: daqui saem todas as salas" / en "The heart of the anthill: every room branches from here" | 1 (só en) | en: "The center of the anthill: every room branches from here" | Nenhum. |
| `tree.ring.closed` | "TERRA NÃO ESCAVADA · ABRE COM PROFUNDIDADE {0}" | 16 | "TERRA NÃO ESCAVADA: ABRE NA PROFUNDIDADE {0}" / "UNDUG SOIL: OPENS AT DEPTH {0}" | Nenhum. |
| `buy.soon` | "EM BREVE: O JOGO AINDA NÃO TEM ESSE SISTEMA" | 11 | "EM BREVE" / "COMING SOON" | Nenhum. |
| Linhas `Área:` (`upgrade.<prefixo><id><n>.effect`, geradas em `LocalizationCatalog.cs:1291`) | nome "Área: Berçário I", efeito "Berçário: +N células de área por nível" | 13 | "+N células de área por nível" / "+N area cells per level" | Nenhum. |
| `upgrade.T0.effect` | "Os túneis do formigueiro" (nome "Túnel comum") | 13 | "Ligam as salas do formigueiro." / "Connect the anthill's rooms." | Nenhum. |

### 5. Avisos

Nenhuma ocorrência confirmada. Os `alerts.*` dizem o problema, o número e a saída ("Cheio: {0} guardados e nenhuma vaga. Cave ou pinte mais depósito."), que é o padrão bom do sinal 8. Ver "a confirmar" sobre a caixa alta das faixas de ataque.

### 6. Menus e configurações

| Chave | Texto atual | Sinais | Proposta pt / en | Risco |
|---|---|---|---|---|
| `ui.back` | "[ESC] VOLTAR" / "[ESC] BACK" (glossário e histórico de versões) | REQ-207, 11 | "VOLTAR" / "BACK" | Nenhum: o ESC está em `glossary.tips`. |
| `menu.tagline`, `menu.tagline.dot` | "Uma colônia em constante transformação" | 3 (frase serviria a qualquer jogo) | "Um formigueiro que cresce pelo que você cava." / "An anthill that grows as you dig." | Nenhum. Ver também o texto fixo em `AntFarmHudSetup.MainMenu.cs:270`. |
| `menu.about.body` | "Cave, cultive e cuide da colônia.\nCada formiga tem o seu papel." | 6, 3 | "Você não controla as formigas: marca onde cavar e para que serve cada sala." / "You don't control the ants: you mark where to dig and what each room is for." | Nenhum. **Revisto em 2026-12-13:** a proposta caía no sinal 5 ("não X: Y") e vazava do painel; ficou "Marque onde cavar e o que cada sala vai ser. As formigas fazem o resto." / "Mark where to dig and what each room will be. The ants do the rest." |
| `menu.difficulty.normal.body` | "O jogo como foi pensado: desafio e ritmo equilibrados." | 3 | "Ataques e produção no ritmo padrão." / "Raids and production at the standard pace." | Nenhum. |
| `menu.difficulty.hard.body`, `menu.difficulty.easy.body` | "... Cada erro custa caro." / "... Para conhecer a colônia sem pressa." | 7 | Cortar a última frase de cada um. | Nenhum: os números ficam. |

### 7. Tutorial

| Chave | Texto atual | Sinais | Proposta pt / en | Risco |
|---|---|---|---|---|
| `tutorial.farewell`, `tutorial.title.farewell` | título "Agora é com você!"; corpo "... Agora a colônia é sua: colete, cave, pinte salas e gaste nutrientes na Evolução. ..." | 7, 6, 10 (fraco) | Título "Por sua conta" / "On your own"; cortar a frase "Agora a colônia é sua: ...". | Nenhum: o resto do corpo diz o próximo passo concreto (Berçário, Botar ovos, cupins, glossário). |

### 8. Glossário

| Chave | Texto atual | Sinais | Proposta pt / en | Risco |
|---|---|---|---|---|
| `glossary.waste` | "... As próximas entradas explicam cada um." | 7, 11 | Cortar a frase. | Nenhum. |
| `glossary.posts` | "... Formigas: sem limite." | 20 (campo sem dado) | Cortar a linha "Formigas:". | Nenhum. |

## A confirmar

| Chave | Por quê | Proposta, se confirmado |
|---|---|---|
| `tree.recenter` "[C] CENTRALIZAR", `gameover.load` "Carregar o último save  [F9]", `gameover.new` "Novo mapa  [R]" | Atalho no rótulo do botão. Depende da decisão do padrão 3. O atalho R não aparece em nenhum outro texto. | Tirar o colchete; levar C e R ao glossário. |
| `raid.warning`, `raid.storm`, `raid.over.first`, `stick.warning`, `stick.active` | Frases inteiras em caixa alta ("ATAQUE REPELIDO! SOLDADO E ÁREA DE RESÍDUOS LIBERADOS"). A exceção cobre rótulos curtos; faixa de alerta é caso de fronteira (sinal 15). | Manter, se a faixa contar como selo. |
| `breed.resources` | "Aguardando recursos (res. {0} N)": "aguardando" e "res." soam a manual e escondem o dado (12). | "Esperando nutrientes (reserva {0} N)", como em `tip.st.breed.resources`. |
| `glossary.cat.resources` "Recursos e mundo", `glossary.unlocks.title` "Bloqueado e liberado" | Título em par (14), mas concreto. | "Mundo" / "World"; "Botões apagados" / "Greyed-out buttons". |
| Entradas de sala do glossário (`queenroom`, `nutrientroom`, `nursery`, `school`, `hospital`, `dew`, `farm`, `kitchen`, `smelterroom`, `forgeroom`, `leafroom`, `scraps`, `leaveswater`, `soilsand`, `sandsoil`, `depots`, `armories`) | Mesmo esqueleto com cabeçalho em linha ("Produção:", "Precisa:", "Formigas:", "Área inicial:"), citado no sinal 20. No glossário, a lista ajuda a achar o dado. | Manter o formato; só cortar campos sem dado (como em `glossary.posts`). |
| `tip.mode.*` × `queen.mode.desc.*` | Dois textos para a mesma coisa; se a descrição já aparece no painel da rainha, a dica repete a tela (11). | Remover as dicas `tip.mode.*`. |
| `tip.colony.up` / `tip.colony.down` | A segunda frase é idêntica nas duas. Informação útil; repetição pequena. | Manter. |
| `save.othermode` | "(Procedural/Image)" é termo interno de desenvolvimento. | "O save é de outro tipo de mapa." / "The save is from another map type." |
| `tip.brush.litterstore` | Parêntese longo sobre o lado do bioma ("o lado muda a cada mundo; o Canteiro de flores fica do outro"). | Cortar o parêntese se o bioma for visível no mapa. |

## Fora do checklist (consistência, para o REQ-210 decidir)

- O menu se chama "FERRAMENTAS" (`ui.paint`), mas `tutorial.finger` e `tutorial.collect` dizem "FERRAMENTA" e `glossary.dig`, `.build`, `.glowbrush` e `.finger` dizem "Menu Ferramenta".
- O modo "Folhas em nutrientes" tem dois nomes en: "Leaves to nutrients" (`waste.mode.nutrient`, glossário) e "Leaves into nutrients" (`tutorial.leafroom`, `upgrade.FN.name`).
- `glossary.hospital` e `glossary.scraps` falam em "guerreiras", termo que não existe nas classes (soldado, cuspideira).
- A frase do "Sobre o jogo" está fixa em português em `AntFarmHudSetup.MainMenu.cs:270`, fora do catálogo; confirmar se ela troca de idioma.
- Ctrl+scroll (tamanho do pincel do Dedo) só aparece nas dicas; se elas perderem o atalho, ele precisa entrar no glossário.
- O glossário não tem entradas para Coletar, Reparar e Fortificar; encurtar essas dicas sem criar as entradas apaga regras de jogo.
