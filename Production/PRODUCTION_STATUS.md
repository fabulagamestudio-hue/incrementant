# Incrementant — Estado da produção

## Identificação

- **Nome:** Incrementant
- **Descrição:** Formigueiro visto de lado com terreno em pixels; formigas cavam e levam a terra para fora (em fase de protótipo de viabilidade).
- **Engine:** Unity 6000.3.11f1, URP 17.3.0
- **Plataformas-alvo:** Pendente de definição
- **Marco atual:** Pendente de definição
- **Última avaliação:** 2026-12-16

## Resumo executivo

Lagarta-amiga (REQ-236 CANCELLED, PRG-216 e ART-059 CANCELLED): removida a pedido do desenvolvedor em 2026-12-16 depois de jogar as etapas; saíram código, arte, sala, câmara LA e textos, e o save foi para a versão 72.

Minhoca que atravessa o formigueiro (REQ-235 VERIFIED, PRG-215, ART-058; mudança pedida em 2026-12-16 depois do vídeo da versão escondida): com 10 adultas, de tempos em tempos uma minhoca cruza o formigueiro cavando tudo à frente e deixando terra fofa atrás; as formigas por perto lutam, cada golpe solta um pedaço de 1 N e, morta, o resto vira blocos levados à rainha (save versão 70, cheat F10). Testes da minhoca, presa e lagarta na Unity; vídeo aprovado pelo desenvolvedor em 2026-12-16.

Lagarta na superfície (REQ-234 VERIFIED, PRG-214, ART-057): com 10 adultas, a cada 3 a 8 min uma lagarta entra por uma borda, sobe na planta mais perto alcançável a seco, come 25 células e vai embora; os soldados caçam, o dedo fere e, morta, ela vira corpo de presa recortado em blocos de uma célula (42, 1 N cada) que as formigas levam à rainha um a um (save versão 68, cheats F7 e F8). `CaterpillarTests` 9/9 e suíte EditMode só com as 3 falhas conhecidas; aprovada pelo desenvolvedor no jogo em 2026-12-16.

Os pedidos da Escola saíram da aba ESCOLA do painel da colônia e foram para a ficha que abre ao clicar na escola com o Dedo (REQ-228 VERIFIED, PRG-210; aprovado pelo desenvolvedor no jogo em 2026-12-16). As escolhas da Fundição e da Forja também foram para a ficha dessas salas, e a aba PRODUÇÃO ficou só com os cartões (REQ-229 VERIFIED, PRG-211; aprovado pelo desenvolvedor no jogo em 2026-12-16). A aba PRODUÇÃO nova está implementada: lista na ordem da fila do Trabalho com o que cada seção faz agora, o recurso que falta e quanto há guardado, e a ficha de cada forno, bigorna, estação, cama, baia, berço e carteira; a obra dos berços e a das carteiras viraram seções próprias (REQ-231 VERIFIED, PRG-212; aprovado pelo desenvolvedor no jogo em 2026-12-16).

Painel da colônia e HUD: menu ORDENS na navegação (REQ-224), aba Trabalho com os depósitos na mesma lista e colunas novas (REQ-225) e tempo da partida do save abaixo do FPS (REQ-226), todos VERIFIED pelo desenvolvedor em Play Mode em 2026-12-16 (PRG-206 a PRG-208). Bloco DEFESA nas Estatísticas (ataques repelidos, mortes da rainha, mortas em combate e pelo chicote, cupins mortos e que fugiram, bichos-pau mortos), com save versão 65 e `DefenseStatsTests` 4/4; testado e aprovado pelo desenvolvedor em 2026-12-16 (REQ-227 VERIFIED, PRG-209, GD-064).

Fazenda de pulgões: cada baia pronta virou uma vaga de pulgão, e a linha ARB deixou de somar pulgões para encurtar a digestão depois da ordenha (10 s de base, ~4,2 s com a linha toda) (REQ-221 VERIFIED, PRG-205, GD-063; aprovado pelo desenvolvedor em 2026-12-14).

Novo pincel Chicote abaixo do Dedo: fere 25% da vida das formigas na área e as deixa 50% mais rápidas por 10 s, com recarga de 2 s animada no botão e som próprio (REQ-220 VERIFIED, PRG-204; `WhipTests` 4/4). Aprovado pelo desenvolvedor em 2026-12-14.

O dedo passou a quebrar a parede erguida pelo menu Construir, enquanto a fortificada e o reboco continuam de pé (REQ-218 VERIFIED, PRG-202; FingerBreakTests 15/15). A parede rebocada das salas ganhou um piso de luz e fica levemente visível na penumbra, para o jogador ver por que não a quebra (REQ-219 VERIFIED, PRG-203; capturas da Game view). As duas mudanças foram aprovadas pelo desenvolvedor em 2026-12-13.

A grama colhível usa um pixel por célula nas 18 variantes, pintadas no padrão do Tuft_00 desenhado à mão, com a fibra do atlas do terreno nas células (REQ-212 VERIFIED, ART-053, PRG-197 e PRG-201). Os 63 testes de cenário e vegetação passaram, as capturas em Play Mode conferem a arte e o desenvolvedor aprovou o conjunto no jogo em 2026-12-13.

As 4 flores passaram a uma célula por pixel, com caule e folhas lisos e pétalas em leque suave (REQ-216 VERIFIED, ART-054; 40 testes EditMode, Play Mode e aprovação do desenvolvedor em 2026-12-13). Os 6 trevos passaram a uma célula por pixel, redesenhados em blocos limpos sobre a silhueta do original (metade na luz e metade na sombra, nervura central clara e laterais em V, caule liso); a cúpula lisa e as manchas do original foram reprovadas (REQ-217 VERIFIED, ART-055; 40 testes EditMode, Play Mode e aprovação do desenvolvedor em 2026-12-13).

No jogo, o desenvolvedor pediu três ajustes (2026-12-13). O primeiro foi aprovado pelo desenvolvedor num mapa novo: plantas não nascem sobre laguinhos nem encostadas na vizinha (REQ-213 VERIFIED, PRG-198; save versão 62; suíte sem falha nova). O ponto de crescimento foi corrigido: a raiz da grama passou para o centro da base (REQ-214 VERIFIED, PRG-199; testes, Play Mode e aprovação do desenvolvedor no jogo). A junção com terra e água foi implementada: a planta nasce no chão mais baixo sob a base, com o lado mais alto enterrado (REQ-215 VERIFIED, PRG-200; save versão 63; testes, Play Mode e aprovação do desenvolvedor no jogo).

Dopamina da compra na árvore em 2026-12-12 (REQ-211; PRG-196): comprar uma habilidade solta faíscas e anel dourados no nó, o nó estoura (mais forte em câmara, nó completo e marco de galeria), os nós liberados entram com pop e faíscas azuis, e o botão, o saldo e o título reagem; respeita Efeitos visuais. Aprovado pelo desenvolvedor no jogo (REQ-211 VERIFIED). Última pendência antes da build 0.3.4, segundo o desenvolvedor.

Interface sem cara de IA em 2026-12-12 (REQ-207 a REQ-210): textos de instrução óbvia (ESC, clique fora, esquerdo pinta/direito apaga) saíram das dicas e da ficha da sala e ficaram no tutorial e no glossário (REQ-207 VERIFIED: aprovado pelo desenvolvedor no jogo); checklist aprovado (REQ-208), auditoria revisada pelo desenvolvedor (REQ-209 VERIFIED) e correções aplicadas nos textos pt-BR/en, no glossário e na HUD (REQ-210 aprovado pelo desenvolvedor no jogo, inclusive o complemento com os itens "a confirmar" e as inconsistências).

Leitura das interfaces em 2026-12-12 (REQ-206): capturas das telas da partida a partir do quicksave e análise de poluição visual (HUD, painel da colônia, submenus e árvore) entregues; desenvolvedor aprovou as propostas em 7 etapas; etapa 1 (árvore: seleção acompanha a câmera, só o nó selecionado flutua) aprovada pelo desenvolvedor no jogo; faixa de alerta acima das janelas aprovada; textos vazando corrigidos; etapas 1, 2, 3 e 4 (painel da Rainha unificado: Ocupação, Reprodução e Postura em seletores, grade só no Tipo específico) aprovadas no jogo. Etapa 5 (árvore com modos Lista e Gráfico, abrindo no último escolhido na partida, busca em lista, sem o seletor ×1/×10/MÁX) aprovada no jogo; acento das maiúsculas na fonte registrado no KI-060. Etapa 6 (Avisos com ações VER/PINTAR/abrir aba, Produção em cartões Fundição e Forja com marca vermelha na aba, Destinos em grade 3×2 com CHEIO/SEM SALA e destaque de quem recebe) aprovada no jogo. Etapa 7 (coluna única de navegação, barra só de controles com o olho, ficha da sala pelo Dedo com contorno no mapa, dica curta, EVOLUÇÃO abrindo no nó de área da sala) aprovada no jogo: REQ-206 concluído.

Barras nos ambientes sem barra em 2026-12-12 (REQ-205; PRG-195): salas de resíduos (uma barra por item), corpo inteiro decompondo e fazenda de pulgões (produção de cada pulgão e cria do próximo) ganharam barra de progresso; aprovado pelo desenvolvedor no jogo.

Barras de progresso em 2026-12-12 (REQ-200 a REQ-204; ART-052, PRG-193, PRG-194): as barras do mundo (canteiros, cria, oficinas, gota do orvalho, HP dos blocos, corte e postura da rainha) trocaram o retângulo liso pelo trilho de madeira, uma por elemento, com cor por função, e ganharam animações (enchimento suave, ponta pulsando com fagulhas, brilho ao completar, cinza travado que respira, clarão no HP), respeitando Efeitos visuais. Aprovadas pelo desenvolvedor jogando; `BarFxTests` 8/8. As barras do HUD (REQ-202) estão bloqueadas até a reformulação da HUD. Limite conhecido: KI-109.

Arte dos postos das salas antigas em 2026-12-12 (REQ-197; ART-051): berço, carteira e baia trocaram o quadro da cama tingido por desenho próprio no tamanho da cama, nas cores de cada sala (almofadas e folhas no berçário, pedra e lousa na Escola, cerca de palha e cochos abertos na fazenda). Vistos em Play Mode pelo agente e aprovados pelo desenvolvedor em 2026-12-12.

Baia da fazenda de pulgões em 2026-12-12 (REQ-196, etapa 3; PRG-192, GD-062): a fazenda ganha baias construídas (1 areia e 1 água, com cocho de areia, cocho de água e o pulgão), e o pulgão só nasce e só fica em baia pronta. A seção nova Fazenda de pulgões pode ser desligada; sem água guardada, a obra usa a água do mapa; save antigo volta com baias prontas onde havia pulgão. Testada em EditMode e aprovada pelo desenvolvedor no jogo em 2026-12-12; com ela, as três etapas do REQ-196 estão validadas. Arte provisória até o REQ-197.

Carteira da Escola em 2026-12-12 (REQ-196, etapa 2; PRG-191, GD-061): a Escola ganha carteiras construídas (2 pedras e 1 serapilheira, 1 aluna cada); sem carteira pronta, nenhuma aluna nova é chamada, e a aluna fica na carteira durante a aula. Sem depósitos, a pedra e a serapilheira recém-cavadas vão à obra, e a pedra solta e a areia do monte de fora servem a todas as obras (decisão do desenvolvedor em 2026-12-12). Etapa 2 validada pelo desenvolvedor no jogo em 2026-12-12; próxima: etapa 3 (baia da fazenda). Arte provisória até o REQ-197.

Berço do berçário em 2026-12-11 (REQ-196, etapa 1; PRG-190, GD-060): o berçário ganha berços construídos (2 folhas e 1 terra fofa, 2 crias cada), e a rainha só põe com berço pronto e com vaga. Sem depósitos, a obra usa a folha colhida e a terra cavada ou da pilha de fora (opção A). Desde 2026-12-12, berços e camas do hospital sobem várias obras ao mesmo tempo. Etapa 1 validada pelo desenvolvedor no save dele em 2026-12-12; próxima: etapa 2 (carteira da escola). Arte provisória até o REQ-197.


Modo Aprendiz em 2026-12-11 (REQ-186; PRG-181, GD-057, ART-050): quarto cartão (ovo) antes do Fácil, sandbox sem ataques e, desde a mudança de 2026-12-11, com todas as evoluções já compradas, o saldo de nutrientes do Normal e produção e escavação instantâneas; aprovado pelo desenvolvedor em 2026-12-11. No Fácil e no Aprendiz, o ambiente deixou de ser obrigatório (produção nunca a 25%). No Aprendiz, forno, bigorna, fogão e cama já nascem construídos (REQ-187). Testado pela Unity e aprovado pelo desenvolvedor em 2026-12-11. No Fácil e no Aprendiz, o dedo virou um pincel com o raio do Ctrl+scroll (REQ-188; PRG-184, GD-058); desde a mudança de 2026-12-11, só no Aprendiz ele quebra tudo menos a rocha-mãe, e no Fácil segue as regras de destruição do Normal (implementado e testado na Unity; falta o desenvolvedor jogar). Planejados os botões de sandbox do Aprendiz (REQ-189).

Valores da dificuldade em 2026-12-10 (REQ-185; PRG-180, GD-056): Fácil com ataques mais espaçados, metade dos cupins, produção mais rápida e conversões rendendo o dobro; Difícil com ataques em dobro, o dobro de cupins e produção mais lenta; Normal sem mudança. Implementado e testado pela Unity; falta o desenvolvedor jogar.

Auto-save em 2026-12-10 (REQ-183; PRG-178, versão 0.3.1): grava `autosave.sav` (com a cópia anterior em `.bak`) a cada 5 min de jogo, depois de uma compra de evolução ou de um ataque sobrevivido, e ao sair para o menu ou fechar o jogo; o Continuar abre o save mais recente. Verificado em Play Mode pelo agente. Decisão pendente: a captura trava ~1,1 s no Editor em Debug a cada auto-save.

Desempenho em 2026-12-08 (REQ-160; PRG-164): primeiro lote de otimizações rumo a 5000 formigas, sem mudar o comportamento (mesmo estado no benchmark antes e depois). No quicksave de 234 formigas, o passo da simulação caiu de 10,5 para ~5,0 ms no editor e o pior passo de 232 para ~60 ms. As formigas fora da tela deixaram de ser desenhadas. O benchmark mostrou que ~80% da rodada de campos é varredura da grade, então a sujeira por campo (A3) é o próximo passo de maior retorno ([PerformanceGuide](../Assets/Project/Scripts/PerformanceGuide.md), seção 0). O desenvolvedor jogou e não viu diferença. A medição do frame em Play Mode (seção 0.1 do guia) explicou o motivo: a média baixou, mas os picos continuam, todos da simulação (rodada de campos de 20 a 100 ms e busca longa da ociosa de 30 a 60 ms). O URP e a UI pesam pouco nesta máquina (~1,3 ms de CPU, GPU ~2 ms). Ainda em 2026-12-08 (PRG-165), a varredura do reboco passou a rodar só quando as salas mudam (rodada de campos ~2,2 → ~1,8 s em 20 s de benchmark, sem mudar o comportamento). O teto da busca longa foi testado e revertido por não reduzir os picos. A rodada de campos que resta (~13 ms) foi medida por dentro: dois terços são coleta das origens. O teto de refeitos do zero por rodada também foi testado e revertido, porque os passos lentos são as rodadas comuns e não refeitos acumulados. O desenvolvedor aprovou um registro de células úteis por ambiente, atualizado só onde algo muda. O primeiro passo (PRG-166, depósitos) baixou a etapa dos depósitos de 1,69 para 0,48 ms por rodada sem mudar o comportamento. O segundo passo (PRG-167, despejo) baixou a coleta do despejo de 1,41 para 0,15 ms por rodada, também sem mudar o comportamento. Em seguida (PRG-168), o equipamento passou a reaproveitar as origens do armazém (0,78 → 0,02 ms por rodada). Depois (PRG-169), a coleta da escavação caiu de 0,75 para 0,45 ms por rodada. Resta, no passo 2, os itens soltos (0,34 ms) ([PerformanceGuide](../Assets/Project/Scripts/PerformanceGuide.md), seção 0.8). Validação dos passos 1 e 2 (seção 0.9): suíte EditMode completa só com as 2 falhas antigas da KI-082; em Play Mode, os frames acima de 33 ms caíram de 6,9/s para 0,25 a 2,4/s, e os picos que sobram são a rodada de campos (7 a 25 ms, ~8 por segundo). Com 2334 formigas na build (12 fps), o gargalo passou a ser a ociosa sem trabalho: ~87% do tempo das formigas eram buscas longas sem achado. Em PRG-170 (decisão do desenvolvedor: "esperar o mundo mudar"), a busca sem achado só é refeita com marca nova na área que cobriu ou depois de 10 s; no benchmark do editor, a etapa Formigas caiu de 69,5 para 13,9 ms por passo. Os picos que sobraram eram ondas de ociosas buscando no mesmo passo; em PRG-171 (REQ-161, cavar e coletar) o alvo livre passou a chamar a ociosa mais perto, e a busca guardada de PRG-170 saiu. No benchmark, a etapa Formigas caiu para 6,8 ms por passo e os passos acima de 33 ms de 41 para 2 em 480. O desenvolvedor jogou com ~2000 formigas e aprovou ("já está excelente"); novas otimizações ficam para quando voltar a gargalar.

Ajustes de 2026-12-07 (REQ-156, REQ-157): a vida do bicho-pau caiu para um terço (mínimo 200 e 13,33 por adulta; PRG-161, VERIFIED por teste EditMode). O "+N" da rainha passou a mostrar o valor creditado, então dois nutrientes poderosos aparecem como +10 e não mais +2. Era só a exibição: o saldo já estava certo (PRG-162, KI-093). Está IMPLEMENTED, falta ver em Play Mode. Suíte EditMode 860/862; as 2 falhas são de `TerrainRenderCacheTests` (KI-082). As fazendeiras perdidas passaram a ser a REQ-158 (era um REQ-155 duplicado). No quicksave do desenvolvedor, uma delas voltava do save sem o item do cocho e ficava parada ao lado dele; isso foi corrigido. Falta confirmar no jogo se era esse o problema relatado (PRG-163).

Carregadora abastece os insumos em 2026-12-07 (REQ-155; PRG-160, GD-054): pelo próprio papel, ela leva areia, água e nutriente às estações da cozinha e areia e água à área de terra fofa, várias por viagem (a carga dela, até o que os destinos pedem). O que sobra volta ao depósito do tipo, ou fica no chão se ele encheu. 116/116 em `KitchenTests` (22, 3 novos), `SoilRoomTests` (6, 1 novo), `StorageTests`, `StorageStackTests`, `ResourceRoutingTests`, `WasteModeTests`, `NutrientDepotTests` e `WorkshopTests` na Unity em 2026-12-07; suíte completa não rodada (editor em Play Mode); sem Play Mode pelo agente.

Cozinheira mais produtiva em 2026-12-07 (REQ-154; PRG-159, GD-053): mexendo uma estação, a cozinheira também faz cozinhar até 2 estações carregadas perto dela (3 ao todo), e busca tantos nutrientes quanto a carga de planta dela (2 hoje), entregando um em cada estação que pede. No mesmo dia, a pedido do desenvolvedor, ela passou a travar as até 3 estações que vai usar, levar também 2 areias e 2 águas por viagem e só começar quando todas estão carregadas (testes EditMode e simulação do quicksave do desenvolvedor). A operária comum continua com uma. Testes EditMode passando e visto em Play Mode pelo agente (a carga dupla, que as comuns bloqueavam reservando as estações, foi corrigida); não jogado.

Rendimento das conversões em 2026-12-07 (REQ-153; PRG-158, GD-052): na fundição 1 planta vira 5 terras e 1 terra vira 5 pedras; na forja, a nova linha FORJA: CONVERTER faz a ferreira quebrar 1 pedra em 5 areias, que vão ao depósito de areia. Save versão 52. Testes EditMode passando (só a KI-082 antiga falha); aba PRODUÇÃO vista em Play Mode pelo agente em 2026-12-07 (areia escolhida exclui o equipamento); falta o desenvolvedor jogar.

Melhorias globais da rainha em 2026-12-07 (REQ-152; PRG-157, GD-051): 5 linhas na coluna da rainha, pela Câmara real (velocidade, quebra de blocos, defesa, ataque e vida), +3% por nível em 5 níveis, para todas as classes; vida e defesa também na rainha. Testes EditMode passando (só a KI-082 antiga falha), árvore e aba Atributos vistas em Play Mode pelo agente; falta o desenvolvedor jogar.

Conversões da fundição em 2026-12-07 (REQ-151; PRG-156, GD-050): os fornos transformam 1 pedaço de planta em terra, ou 1 terra em pedra (5 por carga desde o REQ-153) (a serapilheira acende o forno e dura: só a carga é consumida, ajuste do desenvolvedor no mesmo dia), escolhidos na linha FUNDIÇÃO: CONVERTER da aba PRODUÇÃO; o produto vai ao depósito de construção. Testes EditMode passando (só a KI-082 antiga falha) e aba vista em Play Mode pelo agente; falta o desenvolvedor jogar.

Produção da fundição e da forja em 2026-12-07 (REQ-150; PRG-155, GD-049): aba PRODUÇÃO no painel da colônia, uma escolha para o ambiente inteiro: metal da barra na fundição, tipo e metal na forja, todos com automático (o comportamento de antes). Testes EditMode passando (só a KI-082 antiga falha) e aba vista em Play Mode pelo agente; falta o desenvolvedor jogar.

Bicho-pau em 2026-12-06 (REQ-127; ART-042, GD-041): chefe grande que atravessa o mapa sobre o piso do mundo, crava a garra no chão sobre uma formiga e deixa material para a forja e a fornalha. Concept em pixel art feito ([prancha](../Docs/02_World_Art_UI/BichoPau_conceito_2026-12-06.png): caminhada, estocada e 16 peças para animar por esqueleto); regras e números do [documento 52](../Docs/01_Design/52_Bicho_pau_chefe_que_atravessa_o_mapa.md) aprovados pelo desenvolvedor em 2026-12-06. Implementação em 8 tarefas: o piso do mundo já existia (`PixelGrid.GetSurfaceY`, recalculado pela semente no save); travessia implementada (REQ-128, PRG-136: retângulo provisório, cheat F6, save versão 40, testes EditMode; não visto em Play Mode); no relógio dos ataques (REQ-129, PRG-137: 25% a partir do 3º ataque, fora da contagem de ataques repelidos, decisões do desenvolvedor); estocada implementada (REQ-130, PRG-138: garra 3×4, fortificação 1–5, save versão 41, testes EditMode); rig em peças verificado (REQ-131, PRG-139: 21 peças do concept em esqueleto, caminhada e estocada vistas em Play Mode; visual aprovado pelo desenvolvedor, sem a marca da área); combate no corpo implementado (REQ-132, PRG-140: todas as formigas sobem e mordem, a cuspideira cospe do chão, a garra mata quem está nela, testes EditMode e Play Mode pelo agente); corpo de serapilheira implementado (REQ-133, PRG-141: 60 células no chão, cortadas só até as vagas do depósito de serapilheira, save versão 42; testes EditMode e Play Mode pelo agente do corpo deitado); fechamento feito (REQ-134: guia, KnownIssues KI-086 e KI-087). Implementação completa; falta o desenvolvedor jogar e ajustar os números escolhidos pelo agente. Depois de jogar, o desenvolvedor pediu ajustes (REQ-135, PRG-142, implementado em 2026-12-06): 5 células/s, formigas só lutam depois da primeira garra erguida (save versão 43), trote com patas cruzadas e joelho fixo, queda ao morrer. Segundo lote no mesmo dia (REQ-136, PRG-143, implementado): passada de quadrúpede com as seis patas, garras que andam e atacam juntas com ele parado, ponta da pata como pé e corpo que fica deitado e é colhido como planta (deixa de render serapilheira). Terceiro lote (REQ-137, PRG-144, implementado): o corpo volta a ser serapilheira para a forja, levado em pedaços sem marcar quando há depósito ou fornalha; relógio próprio, independente dos cupins (save versão 44); corpo inclinado pelo terreno; garras em linha no ataque. Quarto lote (REQ-138, PRG-145, implementado): a coleta do corpo ficou ruim (células de serapilheira que não coincidiam com o desenho, corpo sumindo de uma vez); por escolha do desenvolvedor, o corpo virou uma entidade que as formigas desmontam peça por peça, cada uma levando a peça que arrancou (save versão 45); o desenvolvedor gostou e pediu para manter. Quinto lote (REQ-139, PRG-146, implementado): o bicho-pau vem sempre matar a rainha: para na superfície, abre um túnel reto até ela golpeando de 1 em 1 segundo com as garras alternadas, sem aviso, e desce por ele de cabeça; não vai mais embora (save versão 46). Falta o desenvolvedor jogar e ajustar o ângulo do túnel, o ritmo e a pose da descida.

Ovos e cupins em 2026-12-06 (REQ-125): ovo base 4 N e ataques a cada 4–14 min de jogo, jogados e aprovados pelo desenvolvedor no mesmo dia.

Área por ambiente em 2026-12-06 (REQ-124; PRG-135, GD-040): cada um dos 27 ambientes pintáveis (cada depósito, cada modo de resíduos, a Escola e os postos de vigia) ganhou na Evolução uma linha própria de 5 etapas. Cada etapa é uma galeria de 5 níveis de +50 células (até +1250 por ambiente), com os custos da tabela aprovada pelo desenvolvedor. Algumas etapas desceram um nível para caber na árvore radial, que ficou maior. Testes EditMode passaram, exceto a KI-082, que já falhava. A tela não foi vista em Play Mode e o balanceamento não foi jogado.

Janela de avisos em 2026-12-06 (REQ-122; PRG-133): o botão AVISOS do menu Colônia passou a abrir uma janela com as abas AMBIENTES e FORMIGAS, que lista o que está parado, incompleto ou faltando (por exemplo: forno sem serapilheira ao alcance, forja sem ferreira, cozinha desligada nos destinos, rainha pausada) e mostra o número de problemas no botão; a aba AMBIENTES ganhou filtros por categoria e SEM DICAS a pedido do desenvolvedor. Testes EditMode passando e janela vista em Play Mode pelo agente com o save do desenvolvedor; falta o desenvolvedor jogar.

Lixeira nos corpos em decomposição em 2026-12-06 (REQ-121; PRG-132, GD-038): a lixeira sem cupim para desmontar vai ao corpo inteiro deitado na área de resíduos e mexe nele; cada uma soma o ritmo normal da decomposição (até 2 por corpo); também mexe nos restos soltos da área, e a Compostagem (WRT) aumenta o reforço (decisões do desenvolvedor em 2026-12-06). Testes EditMode passando e conferido em Play Mode pelo agente (corpos ~3× mais rápidos com 2 lixeiras; resto solto com 1); nas 3 lixeiras do save do desenvolvedor o cuidado não aparecia porque elas estavam sempre levando resíduos, então o cuidado subiu para logo depois de desmontar (decisão do desenvolvedor; suíte EditMode 696 passaram, 2 falhas conhecidas KI-082). Falta o desenvolvedor jogar.

Área de resíduos de areia e água em terra fofa em 2026-12-06 (REQ-120; PRG-131): quinto modo no submenu RESÍDUOS, liberado pela câmara TF depois da TA; as formigas trazem areia (cavada, solta ou do depósito de areia) e água (do depósito de água ou solta), e cada par vira 1 terra fofa solta, que segue para canteiros, obra, depósito de construção ou despejo. Testes EditMode passando; proporção, tempo e custo são suposições do agente; sem água solta nem depósito de água a área fica parada. Não visto em Play Mode nem jogado.

Habilidades da cozinheira em 2026-12-06 (REQ-119; PRG-130, GD-037): a cozinheira agora se compra na Evolução (C0, nível 3, custo 45, depois da cozinha) e ganhou uma coluna própria, Cozinha, com passo, colher ágil, tempero (chance de 2 nutrientes melhores por panela), receita econômica (chance de guardar areia e água) e ovo mais barato. Testes EditMode passando; tela Evolução aprovada visualmente pelo desenvolvedor em 2026-12-06, já com ícone próprio da cozinheira (panela, ART-041, aprovado no mesmo dia) e o detalhe do nó sem a linha em branco antes de "REQUISITO"; o balanceamento não foi jogado.

Cozinha e cozinheira em 2026-12-05 (REQ-117; PRG-129): pincel Cozinha no AMBIENTES; as formigas constroem estações nela e cozinham 1 areia + 1 água + 1 nutriente num nutriente melhor, que vale 5 na rainha e volta ao depósito de nutrientes; a cozinheira e a operária comum trabalham nela; a cozinha é o primeiro destino do nutriente na aba DESTINOS. Câmara CZ no nível da fazenda. Testes EditMode e Play Mode pelo agente (construção, cozimento, +5 na rainha); sem a cozinheira no catálogo (REQ-119). Arte em 2026-12-06 (REQ-118, ART-040): estação desenhada, nutriente melhor pulsando com bloom e cozinheira com chapéu, vistos em Play Mode pelo agente e aprovados pelo desenvolvedor em 2026-12-06; a sala da cozinha no atlas ficou para depois.

Destinos dos recursos em 2026-12-05 (REQ-116; PRG-128): aba DESTINOS no painel da colônia, com a lista de destinos da terra cavada (obra e canteiros, depósito de construção, sala terra em areia e água) e do nutriente (depósito de nutrientes, rainha) em ordem de prioridade, cada um com liga/desliga; a ordem padrão mantém o comportamento de antes. Testes EditMode; aba aprovada visualmente pelo desenvolvedor em 2026-12-06, falta jogar. A cozinha (REQ-117) entra nessa lista. Em 2026-12-06 a areia e a água ganharam listas próprias (Cozinha, Sala areia e água em terra fofa, Depósito); ainda não vistas em Play Mode.

Depósito de nutrientes em 2026-12-05 (REQ-115; PRG-127): pincel novo no submenu DEPÓSITO, liberado pela câmara DU no mesmo ponto do depósito de construção; com ele, o nutriente pronto é guardado antes de as formigas o levarem à rainha (sem ele, cheio ou parado, vai direto). Testes EditMode e Play Mode pelo agente. Na mesma triagem ficaram planejados o controle do destino dos recursos (REQ-116), a cozinha e a cozinheira (REQ-117), a arte do nutriente melhor (REQ-118) e as habilidades da cozinheira (REQ-119).

Fundidora e ferreira em 2026-12-05 (REQ-114, GD-036): proposta das classes novas, dos fornos e das bigornas construídos no piso e nas paredes da fundição e da forja, e das habilidades das duas, no [documento 51](../Docs/01_Design/51_Fundidora_ferreira_fornos_e_bigornas.md); as 6 etapas feitas: decisões do desenvolvedor (inclusive a liberação: U0 depois de FU e ER, H0 depois de FO), as duas classes no jogo (PRG-121, ART-038) e os fornos da fundição (PRG-122: lugares 3 × 2 no piso e nas paredes, obra com pedra, areia e água, carga, fusão e save versão 35; só os fornos fundem) e as bigornas da forja (PRG-123: obra com pedra, minério e água, nível pelo minério, forja só com a ferreira ao lado e save versão 36; só as bigornas forjam) e a arte dos dois (ART-039, PRG-124: piso e parede, estados, lugar em obra; vista só numa prévia do editor, falta Play Mode e aprovação) e as habilidades das duas classes (PRG-125: 10 linhas no nível 5, testadas em EditMode; Minérios e Forja fora do limite de 8 nós e o anel de fora da árvore esticado, decisões do desenvolvedor). Em 2026-12-05 o agente viu fornos, bigornas, arte e barras em Play Mode (no piso) e corrigiu a HUD desligada pelos 2 papéis novos (KI-085); a arte foi aprovada com ajustes (ainda não descritos) e o painel da Rainha passou a ter os tipos em duas colunas e cabe na tela (KI-084 corrigido); depois, a pedido do desenvolvedor, fornos e bigornas passaram a ficar soltos no vão da sala, espalhados (PRG-126, testado em EditMode). Falta: descrever e fazer os ajustes da arte, ver os lugares no vão e as habilidades em Play Mode.

Busca na tela Evolução em 2026-12-05 (REQ-113, PRG-120): campo que destaca os nós pelo nome ou efeito, sem acento nem maiúsculas; HUD remontado e conferida em Play Mode pelo agente (sem digitação real). No mesmo dia, o Depósito de areia (DS) foi para o nível 1, depois do depósito de terra, e passou a abrir a sala Terra em areia e água (decisão do desenvolvedor, registrada em REQ-113).

Escola em 2026-12-05 (REQ-112; PRG-116, GD-035): sala nova onde as cuidadoras (e, mais devagar, as comuns) trocam a classe das formigas pelo mesmo loop de cuidado do berçário, sem reembolso; o jogador pede "N de A → B" e o jogo chama primeiro as que estão fora da função. Regra, save (versão 33) e pincel prontos, com `SchoolTests` 8/8 e suíte EditMode 637 de 709 (só as falhas antigas da KI-082). Painel de pedidos na aba ESCOLA do painel da colônia (PRG-117), conferido em Play Mode pelo agente; suíte EditMode 638 de 709. Visual próprio (lousa e carteiras, ART-037) e barra de progresso da aula na aba (PRG-118) em 2026-12-05, conferidos em Play Mode pelo agente; suíte EditMode 638 de 709. Árvore da Escola (PRG-119) em 2026-12-05: coluna ESCOLA com Turma maior, Cheiro forte, Mestra e Memória (save versão 34); `SchoolTests` 15/15 e suíte EditMode 644 de 716 (só as falhas antigas da KI-082); em Play Mode pelo agente, os 12 nós comprados e a coluna vista na tela Evolução. Etapa 6 em 2026-12-05: textos no singular, guias, documento 50 e changelog; as 6 etapas estão feitas e falta a aprovação do desenvolvedor no jogo (visual, aba com clique real, números).

Espaço do corpo da rainha em 2026-12-05 (REQ-111; PRG-115): ociosa, na sala ou sem sala, a rainha só anda onde cabe o corpo (5x3 células, sem folga), sem atravessar as paredes; numa sala menor que isso ela fica parada. A rainha foi reduzida para ~5 x 2,9 células (Queen Scale 1,6). Testes EditMode e aprovado em jogo pelo desenvolvedor (VERIFIED); desligar o contorno de depuração (Show Queen Box) antes da build. Nos túneis o desenho ainda passa por cima das paredes.

Paredes completas nos ambientes em 2026-12-04 (REQ-110; GD-034, PRG-113): sala só fica pronta com reboco completo e entradas de até 5 células (a largura da rainha + 2, desde 2026-12-05); incompleta, produz a 25%, e depósito incompleto perde o bônus de capacidade da árvore. Em 2026-12-05 a dica do ambiente no mapa passou a dizer o motivo da sala incompleta (PRG-114). Testes EditMode e aprovado em jogo pelo desenvolvedor em 2026-12-05 (VERIFIED).

Nutriente pronto como bolinha amarela em 2026-12-04 (REQ-109; ART-036): o formigueiro desenha o mesmo sprite da boca da formiga e o cartão NUTRIENTES e o pincel Sala de nutrientes da HUD usam o ícone da bolinha. Visto em Play Mode pelo agente no formigueiro e no cartão; falta a aprovação do desenvolvedor.

Atributos da colônia em 2026-12-04 (REQ-108; PRG-112): o painel da colônia ganhou a aba ATRIBUTOS com os números de agora: chance de cada bloco render (a "chance de vir uma pedra"), nutrientes por entrega e canteiro, velocidade e tempo de trabalho por tipo de formiga, carga por viagem e tempos das crias, em % da base. Conferida em Play Mode pelo agente; falta o desenvolvedor usar e aprovar a lista.

Pedra como item em 2026-12-04 (REQ-107; GD-033, PRG-111, ART-035): a pedra quebrada não vira mais terra; vai à parede de pedra, ao depósito de construção (guardada como pedra) ou ao despejo, onde vira pedra solta que cai e faz monte. Coberta por testes EditMode; falta ver no jogo e aprovar a arte provisória da pedra solta.

Divisão do trabalho em 2026-12-03 (REQ-106; GD-032, PRG-110): as operárias comuns deixaram de se amontoar na primeira tarefa da lista e se dividem por igual entre as tarefas com trabalho esperando; as formigas de papel continuam fazendo primeiro o trabalho delas. Junto, a causa de ninguém fortificar no save do desenvolvedor: sem terra guardada, as paredes marcadas agora recebem terra da pilha de fora (no save simulado, 0 → 2 paredes em 60 s). Suíte EditMode sem falhas; ainda não jogado em Play Mode.

Fortificação das paredes em 2026-12-03 (REQ-104; GD-030, PRG-109): com a câmara FT o jogador pinta com o pincel Fortificar as paredes que a chuva não pode derrubar, e qualquer formiga ociosa encaixa nelas terra (a água leva o triplo do tempo para amolecê-las), depois pedra (FP) e barras da fundição (FM), que não amolecem. A parede continua cavável e devolve o material. Desde a decisão do desenvolvedor no mesmo dia, o pincel escolhe o material (submenu FORTIFICAR com terra batida, pedra e placas de cobre, ferro e ouro) e a marca some quando a formiga a atende, melhorando ou piorando a parede. FortifyTests 16/16 e LocalizationTests 7/7; submenu conferido em Play Mode. O desenvolvedor confirmou a fortificação no jogo antes dessa troca.

Automático da rainha pela necessidade em 2026-12-03 (REQ-105; GD-031, PRG-108): a rainha no automático cria cuidadoras só até cobrir o berçário, jardineiras até cobrir a sala de nutrientes, uma fazendeira por pulgão e uma lixeira com área de resíduos; o resto é operária, e as outras classes só no modo específico. Testes de criação sem falhas. Em Play Mode (2026-12-03), no começo sem berçário nem sala de nutrientes, o automático escolhe operária e a rainha espera a sala dela; falta ver em jogo as cuidadoras e jardineiras com as salas pintadas.

Dedo quebra bloco em 2026-12-03 (REQ-103; GD-029, PRG-107): para o começo lento, o jogador pode quebrar com o Dedo blocos encostados no formigueiro, que ficam soltos para as formigas só levarem; o bloco rende com a mesma chance da formiga e o solto passa na frente do depósito, da pilha de fora e de cavar outro. Suíte EditMode sem falhas; VERIFIED em Play Mode em 2026-12-03 (os blocos soltos são recolhidos em segundos e antes de cavar os marcados). Ritmo medido pelo desenvolvedor em 2026-12-03 com o automático novo: com o Dedo, 10 formigas em ~8 a 9 min, antes da chuva (antes, mais de 15 min); sem o Dedo, a chuva derrubou o formigueiro com a colônia chegando a 9. Falta o desenvolvedor dizer se esse ritmo é o desejado.

Lixeira e fazendeira com melhorias em 2026-12-03 (REQ-102; GD-028, PRG-106): eram as únicas classes só com o nó que as libera. Lixeira com 4 linhas (sala de folhas, desmanche e carga) e ovo; fazendeira com 3 linhas (ordenha, passo e cogumelo) e ovo; a fazenda ganhou rebanho e ninhada. Suíte EditMode na Unity 594 ok, 0 falhas (70 ignorados), já sem o Z1, com 11 testes de comportamento novos; um bug do cogumelo da ordenha foi achado e corrigido (KI-078). Árvore conferida em Play Mode pelo agente; decisões fechadas com o desenvolvedor (W0 espera o primeiro ataque, nó Z1 removido sem migração, limite de 8 nós só nas classes: KI-079 resolvido). Valores assumidos, a aprovar jogando.

Caminho comprado aceso na árvore em 2026-12-03 (REQ-101; ART-034, PRG-105): por cima das cores por tema, o túnel e a câmara de cada nó que o jogador já tem ficam no tom vivo do ramo, e o resto segue apagado; a Câmara real nasce acesa. Compilado, HUD remontado e Play Mode pelo agente com caminhos simulados; falta o desenvolvedor ver no jogo.

Cores da árvore por família de tema em 2026-12-03 (REQ-100; ART-033): os ramos da tela Evolução trocaram o arco-íris pela ordem do catálogo por famílias (colônia em âmbar, água e plantas em verdes/azul, defesa em vermelho/magenta, construção em barro/pedra, metal em aço e brasa). Compilado, HUD remontado e Play Mode pelo agente; tons aprovados pelo desenvolvedor (VERIFIED).

Árvore com cara de formigueiro em 2026-12-03 (REQ-099; PRG-104): na tela Evolução os túneis serpenteiam e mudam de largura, os salões viram cúpulas de piso reto, cada etapa solta ganha um bolsinho. Depois de ver no jogo, o desenvolvedor pediu para tirar o contorno: saíram a parede clara e o território das ilhas, ficou só a cor do ramo. EditMode sem falhas e Play Mode pelo agente; falta o desenvolvedor ver a versão sem contorno.

Árvore de evolução com rolagem em 2026-12-03 (REQ-098; PRG-103): a tela Evolução não encolhe mais a árvore para caber num quadro; abre no zoom de leitura centrada na fronteira (o nó comprável mais perto da Câmara real), e o resto se alcança arrastando, com WASD/setas, roda ou Q/E, pelas setas na borda que apontam os upgrades disponíveis fora da vista ou por [C] CENTRALIZAR (o minimapa saiu depois que o desenvolvedor usou a árvore). Suíte EditMode e Play Mode pelo agente; falta uma pessoa usar. Primeira parte da aparência no mesmo dia: nós maiores (×1,3; galerias a 85% da câmara) e a árvore mais espaçada (×1,6), túneis com a mesma largura (opção B do mockup). Túneis, cores e o resto da aparência continuam abertos.

Carga na obra em 2026-10-26 (REQ-097; PRG-102): com depósito de construção, as construtoras levam à obra até a carga de terra do papel (a mesma da escavação, com as melhorias e a escavadora 1 acima de carregadora e operária), em vez de um bloco por viagem, sem pegar mais do que a obra pede. Suíte EditMode na Unity: 580 passaram, 0 falhas (71 ignorados); Play Mode não conferido.

SFX em 2026-10-26: a troca por efeitos gravados no ElevenLabs (REQ-095) foi desfeita a pedido; o jogo voltou aos sons sintetizados, com o pincel soando também ao arrastar e um golpe sintetizado a cada batida da formiga no bloco. A barra de HP passou a aparecer também na planta em coleta (REQ-096, PRG-101).

Música em 2026-10-26 (REQ-094, AUD-003): o menu e a partida têm faixas próprias geradas no ElevenLabs e escolhidas pelo desenvolvedor, com crossfade ao trocar de cena, conferido em Play Mode pelo agente; tocam de vez em quando e cada volta sorteia entre a faixa da cena e seis faixas do pack tribal.

Obras, água e reparo em 2026-10-26 (REQ-093; PRG-101, GD-027): a poça da chuva encostada numa construção da superfície a desmancha em ~8 s (o bloco volta a grão solto e cai); o pincel Reparar (menu FERRAMENTA) faz as formigas levarem areia aos blocos com dano dentro da marca; todo bloco com dano (golpes ou água) mostra uma barra de HP; cheat F3 dá +500 nutrientes. Suíte EditMode sem falhas depois de remontar o HUD e reparo/barras/cheat conferidos em Play Mode; a poça desfazendo a obra só foi vista em teste.

Aproveitamento dos blocos em 2026-10-26 (REQ-092; PRG-100, GD-026): na cena, 80% dos blocos quebrados não rendem nada e cada bloco (terra, terra solta, grama, areia, terra adubada, serapilheira, rocha, cobre, ferro, ouro) tem uma linha de 5 etapas na nova coluna Blocos que leva a chance a 20%; as linhas dos blocos e as da operária agora saem de câmaras de entrada (ilhas) em vez da Câmara real, e em toda a árvore as galerias de uma ilha no mesmo nível dividem um buraco com um túnel só. Suíte EditMode com 562 aprovados e 0 falhas; falta jogar e conferir a árvore radial maior.

Soldado e cuspideira em 2026-10-26 (REQ-091; PRG-099, GD-025): linhas de combate de cada classe (soldado: dano, vida, cura e investida; cuspideira: ácido, cadência, alcance e vida), vigias pintadas na superfície onde, com a câmara de prontidão, a classe espera no aviso de ataque (a cuspideira cospe do posto), no lugar dos postos de guarda nas entradas; barra de vida sobre quem está ferido e números de dano em cada golpe. suíte EditMode na Unity em 2026-10-26: 551 passaram, 0 falhas (71 ignorados, KI-063), com 13 testes novos em `SkillEffectTests` (dano, vida, cura, investida, ácido, cadência, alcance, vida da cuspideira, prontidão e ovos VS/VK) e 6 em `CombatSpreadTests`; Play Mode pelo agente em 2026-10-26 num mapa novo, com soldado e cuspideira liberados e cupins postos à mão: no aviso os soldados esperaram no posto à direita da entrada e as cuspideiras no da esquerda; na luta, barras de vida sobre formigas e cupins feridos e números "-3" (mordida do soldado) e "-2" (cupim na formiga); menu AMBIENTES com os dois pincéis e a pintura dos postos no céu conferidos em captura; falta uma pessoa jogar.

Cupins brancos em 2026-10-26 (REQ-088, ART-032): 16 sprites de 32×32 recoloridos e conferidos em prancha, mantendo contorno, asas e metadados. Aparência no jogo pendente.

Sala de folhas em 2026-10-26 (REQ-090; PRG-098, GD-024): a folha só vira nutriente com formiga cuidando da sala; a lixeira é a especialista e a comum cuida até haver lixeira. suíte EditMode na Unity em 2026-10-26: 530 passaram, 0 falhas (75 ignorados, KI-063), com 4 testes novos em `LeafCareTests`; Play Mode pelo agente com o quicksave do desenvolvedor e 5 folhas postas na sala só no teste: uma lixeira (como trabalho dela), uma comum e uma cuidadora emprestada cuidaram, e as 5 viraram nutriente em ~34 s; no save, a sala estava vazia porque a planta vai antes aos canteiros e ao depósito de alimentos. VERIFIED em 2026-12-04: corrigido o loop das formigas entre duas salas de folhas (KI-083) e confirmado pelo desenvolvedor no jogo ("tudo funcionou").

Jardineira em 2026-10-26 (REQ-089; PRG-097, GD-023): o canteiro rende 2 nutrientes (antes até 4) e volta a 4 com JNR; JPL dá chance de a planta ficar no canteiro, JAG de a folha do orvalho render o dobro de água, JQC e JQO aceleram o canteiro e a gota com jardineira; a sala de orvalho pinga só embaixo das folhas (KI-075). suíte EditMode na Unity em 2026-10-26: 526 passaram, 0 falhas (75 ignorados, KI-063), depois de remontar o HUD com o layout novo; Play Mode pelo agente com o quicksave do desenvolvedor: canteiro com rendimento 2 e o primeiro a brotar rendeu 2 nutrientes; árvore aberta sem erro e Colheita farta I conferida no painel; a sala de orvalho do save não estava pronta, então a gota só foi conferida nos testes; falta uma pessoa jogar.

Cuidadora em 2026-10-26 (REQ-087; PRG-096, GD-022): cada formiga cobre 1 cria por vez (a cuidadora sobe com NCR) e fica 5 s com cada uma (NQC encurta); a larva come 4 vezes, 1 nutriente que a formiga pega da rainha (NAL corta até sobrar a do fim); com cuidadora, só ela leva o ovo da rainha ao berçário; NOV dá chance de ovo extra; com a rainha fora do formigueiro as crias param no tempo e o total de formigas não vai mais a X/0 (KI-074). suíte EditMode na Unity em 2026-10-26: 520 passaram, 0 falhas (75 ignorados, KI-063; 5 testes sem relação reprovados pelo log de queda do MCP passaram ao rodar de novo); Play Mode pelo agente com o quicksave do desenvolvedor: cuidadora pegou 1 N da rainha, alimentou a larva e ela parou na mamada seguinte; falta uma pessoa jogar.

Corpos de cupim em 2026-10-26 (REQ-086; PRG-095, GD-021): os corpos vão para o save (versão 29); a formiga leva na boca uma fatia do sprite do corpo, que some do corpo no chão; com área de resíduos de restos com lugar, uma formiga leva o corpo inteiro, que ocupa 3 × 2 células e se decompõe em 20 folhas (4× o desmembrado); os cupins pousam perto das entradas, sempre na superfície. Suíte EditMode verde na Unity e conferido em Play Mode pelo agente; falta uma pessoa jogar.

Tela Evolução radial em 2026-10-26 (REQ-085; PRG-094): a Câmara real no centro, cada nível do formigueiro num anel, ramos em fatias e as linhas de etapas como raios; a tela abre enquadrando os anéis já abertos. Mockup aprovado pelo desenvolvedor; conferido em Play Mode pelo agente com o quicksave. No mesmo dia, a pedido dele: nós só com ícone, sem nomes de ramo, todas as ligações à vista com pulso mais leve, fundo desfocado, idle flutuante nos upgrades disponíveis e o desenho manual do REQ-078 removido.

Tela Evolução menos poluída em 2026-10-25 (REQ-084; PRG-093): os túneis entre colunas passam por baixo das regiões coloridas, as ligações só aparecem com o nó selecionado, o nó completo fica dourado e a galeria se preenche de verde conforme os níveis. Conferido em Play Mode pelo agente; a cor dourada é escolha do agente, a aprovar.

Melhorias da escavadora em 2026-10-25 (REQ-083; GD-020, PRG-092): coluna Escavação na árvore com a Pá (quebra de bloco), a Carga de terra (6 → 11), a câmara Quebra de rocha (a rocha volta a ser quebrável nesta branch) e o Britador. A escavadora passou a ser a especialista em terra: carregadora e operária ficam 1 abaixo dela, então a carregadora começa com 5 de terra em vez de 6. Suíte EditMode verde na Unity e coluna conferida em Play Mode pelo agente, com os túneis de terra encurtados no desenho; valores assumidos e sem playtest do desenvolvedor.

Habilidades de ovo e vagas e árvore enxuta em 2026-10-25 (REQ-082; GD-019, PRG-091): a cortadeira recolhe o pedaço caído perto dela; o Berçário ganhou ovo mais barato por classe e duas linhas de vagas de adulta; a árvore só mostra o nó (e as linhas dele) quando os requisitos estão cumpridos. Valores assumidos, a aprovar.

Ferramenta Coletar implementada em 2026-10-25 (REQ-081; GD-018, PRG-090): as formigas não coletam mais folha nem água da superfície sozinhas, só o que o jogador marca (inclusive a grama do chão, que volta a crescer); depósitos e áreas de resíduos não puxam mais o corte. O bloco tirado vai primeiro ao canteiro, à folha da sala de orvalho ou à obra marcada que o pedem, depois ao depósito e ao despejo. Suíte EditMode verde na Unity; Play Mode não conferido.

Papel da área externa decidido em 2026-10-23 (REQ-070; GD-012, ART-026): o interior produz volume, com teto, e cada bioma da superfície, em faixas para os lados do formigueiro, fornece um insumo que só existe nele; entradas secundárias (postos avançados) encurtam a viagem. Biomas, insumos e lista de arte são proposta do agente no [documento 44](../Docs/02_World_Art_UI/44_Biomas_da_superficie_e_postos_avancados.md), a aprovar; nada implementado. No mesmo dia foram implementados os dois primeiros biomas (PRG-074): a Serapilheira à direita (chão de serapilheira como insumo, folhas que voltam) e o Canteiro de flores à esquerda (terra adubada, flores que soltam gotas de néctar), cada um com depósito próprio, cenário só no bioma e gramado limpo; suíte EditMode 457/457, falta o playtest do desenvolvedor. O uso dos insumos foi adiado pelo desenvolvedor.

Mundo pequeno no molde do Terraria e corte vertical implementados em 2026-10-23 (REQ-071; GD-013, PRG-075, ART-027): areal e fruteira nas pontas, veios de cobre, ferro e ouro (em bolsões, com mais ouro no fundo), fundição que queima serapilheira, forja, armazéns e equipamento das formigas por papel. Números e a transformação automática são suposições do agente; suíte EditMode verde, sem Play Mode nem avaliação do desenvolvedor.

Salas construídas com visual próprio implementadas em 2026-10-22 (REQ-058; ART-023, PRG-071, GD-010): as formigas rebocam com terra todas as paredes em contato com o vão de cada sala pintada (piso, teto, lados e a terra de dentro da área), que passam a mostrar o bloco da família, e a sala pronta troca o fundo do vão; só visual, sem tirar células vazias da sala, com a construção antes das automatizações (decisão do desenvolvedor depois de jogar). Suíte EditMode 447/447 e quicksave do desenvolvedor rebocado em Play Mode pelo agente; falta a aprovação final.

Fazenda de pulgões implementada em 2026-10-22 (REQ-061; PRG-066 a PRG-070, GD-011, ART-022): sala pintada (câmara A0) com baias de cocho de areia e de água, pulgões criados sozinhos até o limite (A+1), água sem fazendeira e, com a fazendeira (nó Z0) ordenhando de cochos cheios, areia, folhas, água e às vezes um cogumelo luminoso, que passou a ser o insumo do pincel Cogumelo luminoso; depósitos de areia e de cogumelos (separados do de construção, decisão do desenvolvedor); cupins vão atrás dos pulgões e o mordido vira o pulgão preto, que ataca as formigas até morrer. Suíte EditMode 438/438 e Play Mode conferido pelo agente; valores assumidos e falta uma pessoa jogar (KI-058).

Carregadora reorganizada em 2026-10-21 (PRG-065, REQ-059): leva o dobro de terra (6), até 4 águas por viagem (do mapa ao depósito e do depósito aos canteiros), recolhe vários itens iguais do depósito numa viagem e trabalha nesta ordem: encher os depósitos, entregar o que está neles e, sem isso, o trabalho da comum. Nutriente, ovo e partes de cupim seguem um por viagem (KI-057). Suíte EditMode 427/427 na Unity; falta jogar.

Cuspideira e lixeira implementadas em 2026-10-21 (PRG-063, PRG-064, REQ-056, REQ-057): a cuspideira (nó K0, ramo do soldado) cospe nos cupins a até 8 células com a linha livre; a lixeira (nó W0) tira corpos, leva itens soltos e abastece a área de resíduos antes de tudo. Valores assumidos (GD-009); HUD e localização remontados, suíte EditMode 423/423 e Play Mode conferido pelo agente. Quadros próprios por troca de rampa (cuspideira verde-limão, lixeira cinza; ART-020) e cuspideira que não cola no cupim com a linha fechada, ambos de 2026-10-21; suíte EditMode 424/424. Falta uma pessoa jogar e aprovar cores e valores. Registrada como tarefa futura a sala construída com visual próprio (REQ-058, GD-010).

Sala de nutrientes abastecida pelos depósitos em 2026-10-21 (PRG-047, REQ-055): com depósito de alimentos ou de água, jardineira e comum que trabalham na sala buscam neles a planta e a água dos canteiros; sem depósito, o fluxo de entrega segue igual. Teste EditMode novo e StorageTests 16/16 na Unity; conferência em jogo pendente.

Pebbles refinados em 2026-10-21 (ART-018, PRG-061, REQ-053): 14 pedras a 16 px/célula, com tamanho físico preservado, maiores que as operárias. Sprites detalhados separados da máscara de navegação e da camada grosseira do cenário. Prancha, 14 importações, 3.158.528 pixels e metadados conferidos na Unity; compilação sem erros e 2 testes EditMode aprovados. Em 2026-10-22 as 14 pedras ganharam textura leve guiada pelo Qwen, em marcas de 2 px, com snapshots para rollback. A Pebble_05_2x foi aprovada no jogo pelo desenvolvedor; as outras 13 aguardam aprovação. Demais props continuam aguardando refinamento. [Arte e fontes](../Assets/Project/Art/Scenery/Pebbles/README.md).

Pulgões refinados em 2026-10-21 (ART-017, REQ-052): oito quadros laterais/superiores em 40×24, paleta e metadados preservados. Prancha e importação na Unity conferidas; aprovação visual e reprodução das animações pendentes. O pacote ainda aguarda integração no gameplay, conforme ART-012.

Ovos, larvas e pupas refinados em 2026-10-21 (ART-016, REQ-051): seis quadros de repouso em 48×32, com paletas, escala, apoio no chão e metadados preservados. Prancha antes/depois e importação na Unity conferidas; reprodução em Play Mode e aprovação visual do conjunto pendentes.

Cupins refinados em 2026-10-21 (ART-015, REQ-050), no tratamento visual aprovado para as formigas: 16 quadros de voo, pouso e caminhada em 64×64, com a paleta e os metadados preservados. Prancha, paleta, alpha e importação dos 16 sprites conferidos; reprodução em Play Mode e aprovação visual do conjunto pendentes.

Refinamento de aparência das formigas e da Rainha implementado em 2026-10-21 (ART-014, REQ-049), seguindo a amostra aprovada: 64 quadros em 48×32 e 8 da Rainha em 96×64, cores por função e metadados preservados. Paleta, alpha, prancha e importação dos 72 sprites conferidos; reprodução em Play Mode e aprovação visual do conjunto pendentes.

Barra inferior e opção Mostrar ambientes (PRG-060, REQ-048): pausa, painel da colônia, sino e, desde 2026-10-22, o botão Mostrar ambientes dividem um cartão só no canto inferior esquerdo. O botão esconde a pintura das salas e depósitos (ela volta com um pincel de ambiente na mão) e saiu da tela de configurações a pedido do desenvolvedor; a escolha continua gravada nas configurações. Conferido pelo agente em Play Mode; falta o desenvolvedor ver.

Limite de pintura por ambiente (PRG-058, REQ-046): cada sala e cada depósito tem um limite de células dividido entre no máximo 2 salas não conectadas; pintar sem área ou abrir uma 3ª sala é recusado com o aviso da rainha sem recurso. Seis galerias novas na tela Evolução (Q+4, C+4, B+3, D+3, R+1, G+3) aumentam a área, a T+3 permite +1 sala por nível (até 5), e os botões dos ambientes mostram uma barra de área livre. Testes EditMode e conferência no Editor pelo agente; valores sem balanceamento e saves antigos podem já estar acima do limite.

Área de resíduos com modos de conversão (PRG-055, REQ-045): com o pincel Resíduos, cada área tem o próprio modo, escolhido no submenu RESÍDUOS antes de pintar: restos de cupim em folhas, folhas em água ou terra em areia e água, sem misturar conteúdo entre áreas (1 terra, 1 areia e 1 água); a água vai ao depósito de água ou aos canteiros e a areia ao despejo. O nó R2 da tela Evolução deixa a conversão da terra 2× mais rápida. Testes EditMode novos e submenu conferido em Play Mode pelo agente; falta uma pessoa jogar o ciclo.

Ataques de cupins implementados (PRG-034, REQ-029): a partir de 15 formigas, a cada 1 a 5 minutos um alerta no topo anuncia o ataque; cupins (sorteados entre 40% das formigas e um teto que sobe a cada ataque até 100%) pousam pelo mapa, destroem crias, canteiros e paredes dos setores (menos a sala da rainha) e saem pelas laterais; na superfície só os soldados vão caçá-los (as demais se defendem quando mordidas), mas cupim dentro do formigueiro leva todas as formigas atrás dele. Corpos viram folhas para os canteiros e restos para a nova área de resíduos; o primeiro ataque libera esse pincel e o soldado. Suíte EditMode 190/190 na Unity e ataques exercitados em Play Mode pelo agente (HUD e arte já na cena); falta uma pessoa jogar e balancear.

Apertar ESC abre o menu do jogo (continuar, configurações, salvar, carregar, sair), que pausa a simulação; a tela de configurações tem volumes, efeitos visuais, tela cheia, resolução, VSync, limite de FPS e o contador do canto, gravados num arquivo próprio (PRG-031, REQ-022). Testes novos e Play Mode pelo agente; falta uso por uma pessoa. Os volumes de música e efeitos e o nível de efeitos visuais esperam os sistemas de SFX e VFX, próxima tarefa anunciada (REQ-023).

As formigas passaram a reservar o pixel marcado ao sair para buscá-lo: cada pixel tem no máximo uma formiga indo atrás dele, e as demais vão a outro pixel ou a outro trabalho, em vez de um bando ir e voltar (PRG-030, REQ-021). Em 2026-10-19, o corte da planta e a busca de terra para obra passaram a marcar o pedido como atendido por quem está indo, para não chamar todas as ociosas de uma vez, e quem busca água reserva o bloco de água e o canteiro que vai regar. Testes novos (e Play Mode pelo agente só na primeira parte); falta ver o movimento em jogo.

As formigas passaram a andar livres do lado de fora: pelo meio da arte do cenário de perto (cogumelos, gravetos, folhas secas, pedrinhas) e por dentro das obras de fora, não só pelo contorno (PRG-029, REQ-020). Testes novos e Play Mode pelo agente; quatro testes antigos já falhavam no working tree e foram registrados em KI-015.

Variantes de cor das formigas preparadas em seis pastas (48 PNGs Top/Walk, ART-006, REQ-019), com dimensões, transparência e troca de paleta conferidas por comparação de pixels. A integração no jogo fica para depois, conforme pedido do desenvolvedor; importação na Unity e aprovação visual pendentes.

A referência de design revisada de 2026-10-17 foi organizada em 38 Markdown em [Docs/](../Docs/README.md), preservando 28 tabelas e as propostas e decisões em aberto (GD-006, REQ-009). A transcrição foi conferida automaticamente; a implementação dos sistemas não foi reavaliada nessa entrega.

Protótipo de viabilidade do formigário (REQ-001) implementado na cena `AntFarm`: terreno em pixels com física granular, formigas que cavam pixels marcados pelo jogador e os despejam na superfície, e compra de formigas com a terra entregue. O mapa é procedural por padrão (novo a cada Play) e pode ser fixado na cena como PNG editável, com ninho e despejo posicionáveis. No modo procedural, o mapa cresce para os lados e para baixo conforme a câmera se move, até um limite de mundo (960x520), com paralaxe no céu e na grama distante (REQ-003). A velocidade 8x roda com FPS próximo do 1x graças à simulação por blocos (REQ-004). Há dois tipos de chuva, trocados no HUD ou com C: a leve dissolve a terra despejada aos poucos e a forte compacta areia e terra solta, que param de cair (REQ-005). A chuva também cria água, que escorre, forma poças e laguinhos na superfície, amolece a terra dentro do formigueiro e afoga formigas (REQ-006). Há uma formiga rainha (o dobro do tamanho) que só anda na sala pintada pelo jogador (a maior, se houver várias), e as formigas sem trabalho vagam por todo o formigueiro ligado a ela (REQ-007). Grama e mudas crescem na superfície; o jogador as marca com o pincel Colher, as formigas colhem da ponta para a base e guardam cada pixel na sala de nutrientes pintada, e outras levam os nutrientes à rainha, que os consome: nutrientes passaram a ser a moeda das formigas novas (REQ-008). As formigas são sprites animados com pixels menores que os do terreno, e a superfície tem um cenário (grama, flores, trevos, cogumelos, pedrinhas) na escala delas, montado a partir de PNGs isolados e editáveis de cada elemento (arte provisória, REQ-002). Núcleo testado e exercitado em Play Mode pelo agente; falta playtest do desenvolvedor para avaliar o loop.

Tutorial guiado no lugar do tour da interface (REQ-182, PRG-175 a PRG-177, GD-055; o tour REQ-065/PRG-035 foi cancelado em 2026-12-10): o Novo jogo pergunta Jogar ou Pular tutorial; com Jogar, a colônia começa sem formigueiro, com 6 operárias, e 7 etapas ensinam Dedo, a função da rainha, cavar, sala de folhas (já pronta), coleta de grama, primeiro nutriente e sala da rainha (com os ovos explicados), avançando só pela ação, com Ver objetivo e destaque no botão da ferramenta; sem chuva nem cupins até o fim (ajustes de 2026-12-10 depois do desenvolvedor jogar). Testes EditMode e Play Mode pelo agente até o primeiro nutriente; falta o desenvolvedor jogar o tutorial inteiro. O glossário pedido junto (REQ-066, PRG-072) está implementado: botão `?` na barra inferior e entrada no menu do ESC, 49 entradas em 9 categorias, 30 delas com imagem (fotos de salas montadas num mapa limpo e sprites); Play Mode pelo agente, falta revisar textos e imagens. O menu Colônia agora fica recuado até o cursor chegar perto e aberto nas etapas do tutorial que o usam (REQ-067, PRG-073; Play Mode pelo agente).

Menu principal implementado (REQ-031, PRG-036): cena `MainMenu` com a colônia trabalhando ao fundo, Continuar/Iniciar/Configurações/Sobre/Sair, splash da Unity desligado e Menu principal no menu de pausa; verificado só em Play Mode pelo agente, falta uma pessoa usar. Logo da Fábula aplicado; splash da Fábula pendente.

Painel da colônia implementado (PRG-046, REQ-035): botão à esquerda do sino abre a janela com Estatísticas (formigas por seção, tipo e lugar; produção por segundo) e Configurações (ligar, parar e limitar cada uma das 8 seções de trabalho; comportamento da rainha: botar ovos ou trabalhar como uma das classes liberadas, seletor de 2026-10-21). Testes EditMode e Play Mode pelo agente; falta uma pessoa usar. Em 2026-10-24 (PRG-082, REQ-075) ganhou uma linha por depósito e uma da sala de resíduos, e as configurações viraram as abas Trabalho e Depósitos; suíte EditMode 505/505.

Formigas sem trabalho do papel fazem o da operária comum (PRG-048, REQ-037): soldado fora do combate, cortadeira sem corte, cuidadora sem cria etc. cavam, carregam e cuidam como a comum e voltam ao papel quando ele tem trabalho. Testes EditMode novos; sem Play Mode.

Depósitos implementados (PRG-047, REQ-036): Ambientes → DEPÓSITO abre os pincéis dos depósitos de alimentos, construção e água. Planta cortada, terra cavada e água do mapa vão primeiro para eles, guardadas sem bloquear a passagem, e canteiros, sala de orvalho e obra consomem só de lá (sem o depósito, como antes); a área de resíduos também deixou de obstruir o caminho. Testes EditMode novos e Play Mode pelo agente; a pilha de fora, inclusive a despejada antes do depósito, enche o depósito de construção sempre que ele tem vaga (decidido em 2026-10-19); falta uma pessoa jogar.

Sala Gotas de Orvalho implementada (PRG-037, REQ-032): pincel novo; operárias e jardineiras cobrem de terra fofa os 30% de cima da sala, depois penduram folhas, e a sala pronta solta uma gota a cada 8 s que as paredes não absorvem. VERIFIED em 2026-10-20: o desenvolvedor construiu a sala numa partida e a marcou como pronta; o teto de água agora conta a largura (KI-049) e o transbordo para os túneis foi resolvido (KI-050, dado como resolvido pelo desenvolvedor em 2026-10-20).

Busca de água por vizinhança (PRG-049, REQ-038): o bloco de água reservado libera os vizinhos ainda obstruídos para outras formigas; quem chega antes pega o bloco do meio e passa o seu à outra, e a formiga que acha a água escorrida pega um bloco a um passo em vez de parar. Testes EditMode novos passando fora da Unity; falta a Unity e Play Mode.

Água no mapa (PRG-053, REQ-042): laguinhos de profundidade 8 a 16 e bolsões de água lacrados, forrados de pedra, no subterrâneo; a água só sai quando a colônia cava até ela. Testes novos passando na Unity e aprovado pelo desenvolvedor em 2026-10-20.

Melhorias incrementais documentadas (GD-008, REQ-039): o [documento 39](../Docs/01_Design/39_Melhorias_incrementais_e_formigueiro_de_dependencias.md) e a [planilha de valores](../Docs/04_Data/39_Melhorias_incrementais_valores.xlsx) propõem câmaras de compra única, galerias com nível (teto nos atributos físicos, infinitas na economia) e marcos, em anéis de profundidade com dependências cruzadas entre as abas Formigueiro e Rainha. Níveis repetíveis e valores aprovados pelo desenvolvedor em 2026-10-19. A tela Evolução já segue o padrão formigueiro (PRG-050): arrastar e zoom, anéis fechados escuros, portais entre abas e galerias com selo de nível; só os nós da rainha que já existiam têm compra, o resto aparece como EM BREVE (KI-024). Testes EditMode novos e Play Mode pelo agente; falta uma pessoa usar.

## Estado por setor

| Setor | Situação | Documento |
|---|---|---|
| Arte | Direção unificada aprovada; refinamento das formigas e Rainha implementado e importado, aguardando conferência em jogo | [ART.md](ART.md) |
| Programação | Protótipo do formigário implementado; núcleo verificado | [PROGRAMMING.md](PROGRAMMING.md) |
| Game design | Referência revisada organizada em 38 Markdown (GD-006); melhorias incrementais documentadas (GD-008); loop do protótipo a validar | [GAME_DESIGN.md](GAME_DESIGN.md) |
| Áudio | SFX sintetizados em código (AUD-001) e som espacial da colônia (AUD-002, REQ-041, DONE); SFX IMPLEMENTED (troca por gravados cancelada, REQ-095); música do menu e da partida (AUD-003, REQ-094, VERIFIED); sons dos eventos da colônia e do mundo que não tinham nenhum (AUD-004, REQ-168, VERIFIED) e volume da chuva pela câmera (AUD-005, REQ-169, VERIFIED), aprovados pelo desenvolvedor em 2026-12-09 | [AUDIO.md](AUDIO.md) |
| Release | Build Assistant instalado (REL-001), versão na tela (REL-002) e histórico de versões (REL-003); nenhuma build gerada | [RELEASE.md](RELEASE.md) |

### Arte

- **Barras de progresso:** ART-052 verificado (REQ-200): trilho de madeira, uma cor por função, gota do orvalho e broto só a partir de 3 células; aprovado pelo desenvolvedor jogando em 2026-12-12. Os sprites do HUD estão importados, mas sem uso até a reformulação da HUD (REQ-202, BLOCKED).
- **Rainha na diagonal:** ART-046 verificado (REQ-172): quadros próprios a 45° nas quinas, rampas e túneis diagonais; aprovado pelo desenvolvedor em 2026-12-09.
- **Água no depósito:** ART-048 verificado (REQ-174): cuias de casca de semente com o nível da pilha (opção 2 escolhida pelo desenvolvedor); aprovado pelo desenvolvedor em 2026-12-09.
- **Restos se desgastam na água:** PRG-174 verificado (REQ-177): o que as formigas despejam fora do formigueiro e as pilhas da entrada se desgastam com a chuva e a água parada (pedra solta → terra → areia → some); testes EditMode passando e aprovado no jogo pelo desenvolvedor em 2026-12-10.
- **Seções por ambiente:** PRG-173 verificado (REQ-176): Fundição, Forja, Cozinha e Hospital (obra, carga e operação), Fortificação, Reparo e os pontos da área de resíduos (folhas, terra fofa, restos) têm linha própria e a aba TRABALHO rola; testes EditMode passando e confirmado no jogo pelo desenvolvedor em 2026-12-10.
- **Cogumelo como nutriente:** PRG-172 implementado (REQ-175): destino Rainha na lista do cogumelo (desligado por padrão), 15 nutrientes por cogumelo; testes EditMode passando, falta Play Mode e avaliação do desenvolvedor.
- **Arte da água:** ART-047 verificado (REQ-173): variante B (crista com contorno preto, ondulação e brilho, translúcida) na água do mapa, no depósito, na gota e na chuva; aprovada pelo desenvolvedor em 2026-12-09.
- **Clima da tempestade:** ART-045 verificado (REQ-170, REQ-171): tela mais escura e fria, céu cinza e raio com clarão a cada 8 a 20 s; aprovado pelo desenvolvedor em jogo em 2026-12-09.
- **Hospital e médica:** ART-043 verificado (REQ-145): cama, médica com touca e cruz, reboco próprio e ícones; EditMode 72/72 e Play Mode pelo agente em 2026-12-07 (cama vazia e ocupada, médica, reboco pronto); aprovado pelo desenvolvedor em 2026-12-07 pelas capturas.
- **Caminhada das formigas:** ART-031 implementado (REQ-076): 6 quadros em marcha em tripé com balanço nos dez papéis e na rainha, por script, nos mesmos 24 × 16; falta a aprovação vendo em jogo.
- **Silhuetas das formigas por papel:** ART-029 verificado: cada papel e a rainha têm traço próprio (coroa, cabeção, chapéu etc.), lixeira branca e fazendeira azul, aprovados pelo desenvolvedor em 2026-10-23.
- **Rachadura dos blocos:** ART-030 implementado (REQ-072): máscaras provisórias do agente, vistas em Play Mode; falta a avaliação do desenvolvedor.
- **Equipamento das formigas:** ART-028 verificado (REQ-071): camadas vestidas, nove itens 8 × 8 e cinco ícones de HUD em cobre, ferro e ouro, aprovados pelo desenvolvedor em 2026-10-23 e vistos em Play Mode; barras e minérios do atlas seguem provisórios (ART-027).
- **Biomas da superfície:** ART-026 em andamento (tiles provisórios de serapilheira, terra adubada e néctar no atlas em 2026-10-23); (REQ-070): lista de arte por bioma (topo, camada rasa, coletáveis, silhueta, fundo, item), argila no subsolo e entrada secundária, no [documento 44](../Docs/02_World_Art_UI/44_Biomas_da_superficie_e_postos_avancados.md); depende da aprovação dos biomas (GD-012).
- **Kit do graveto:** ART-025 implementado na branch `experimento/arte-8x8` (REQ-069): os gravetos do cenário são montados por peças de 8 px, no tamanho do mundo dos antigos, que saíram; falta a avaliação do desenvolvedor.
- **Experimento 8x8:** ART-024 implementado na branch `experimento/arte-8x8` (REQ-068): terreno, formigas, crias, cupins, pulgões, cenário (refinado, arte de células e faixas distantes) e cultivo com 8 texels por célula, mostrados em 2x, e contorno preto de 1 texel em tudo no primeiro plano; falta a avaliação do desenvolvedor.
- **Salas construídas:** ART-023 implementado (REQ-058): bloco e fundo de sete famílias no atlas do terreno, aprovados na maquete; em jogo, berçário e depósito vistos pelo agente.

- **Pulgão:** em jogo desde 2026-10-22 pela fazenda (REQ-061, ART-017); fazendeira com arte por troca de rampa (ART-022), aguardando aprovação. ART-012 implementado (REQ-033): oito sprites transparentes (lateral e superior), 72x48 a 36 PPU, dois terços do canvas das formigas. Dimensões, paleta, alpha e importação validados na Unity em 2026-10-18. Aprovação visual e integração em gameplay pendentes; novo importador aguarda compilação ao encerrar Play Mode.

- **Inimiga alada:** ART-011 implementado (REQ-027): 16 sprites para voo, pouso/perda das asas e caminhada sem asas (lateral e superior), preparados a 36 PPU com alpha binário. Em uso como cupim (REQ-029), ligada na cena e vista em Play Mode pelo agente; aprovação visual pendente.

- **Refinamento gráfico:** ART-010 implementado (REQ-026): 72 quadros adultos e 69 elementos de cenário com novo desenho, paleta limitada e alpha 0/255. Dimensões e metadados preservados, 1.390.673 pixels conferidos e 141 PNGs reimportados na Unity; aprovação visual e Play Mode pendentes.

- **Resolução dos adultos:** ART-009 implementado (REQ-025): 72 quadros ampliados 6x para 108x72, mantendo o tamanho no jogo por densidade de 36 px/unidade. Pixels RGBA, GUIDs e pivôs conferidos; confirmação final na Unity pendente.

- **Cenário em pixel art limpo:** ART-021 planejado (REQ-060), para outro momento: refazer os assets de `Art/Scenery` com redesenho no Qwen e limpeza de grade, paleta e contorno. O piloto foi a Pebble_05_2x, com master trocado e importação conferida; ela ainda precisa ser refeita nativa a 16 px por célula.

- **Entregas verificadas:** Nenhuma
- **Variantes por função:** ART-006 implementado; 48 PNGs conferidos, aguardando aprovação visual e futura integração na Unity (REQ-019).
- **Pendências:** ART-008 Texturas 16x16 do terreno (provisórias, experimento REQ-024); ART-007 VFX do jogo (planejado, REQ-023); ART-001 e ART-002 Sprites provisórios das formigas; ART-005 Sprites da cria (ovo, larva, pupa; aprovação visual); ART-003 Cenário da superfície (aprovação visual); ART-004 Sprites de UI 9-slice (bordas e fonte a aprovar)
- **Bloqueios:** Nenhum
- **Riscos:** Nenhum

### Programação

- **Barras de progresso do mundo:** PRG-193 e PRG-194 verificados (REQ-201, REQ-203): uma barra por elemento com a arte nova e animações por `Vfx`; `BarFxTests` 8/8, Play Mode e aprovação do desenvolvedor jogando em 2026-12-12. Limite conhecido do brilho de conclusão em KI-109.
- **Rachadura dos blocos:** PRG-076 verificado (REQ-072, etapa 1): golpes, dano na célula e desenho no shader; suíte EditMode 474/475 (falha da máscara corrigida, `BlockCrackTests` 5/5 depois) e Play Mode pelo agente em 2026-10-23. Etapa 2 (preenchimento vertical dos depósitos) em PRG-077, verificado: pilha de itens iguais por célula com capacidade por depósito, save versão 27, suíte EditMode 482/482 e Play Mode; sem o nó da melhoria nas árvores, a capacidade segue 1 no jogo.
- **Árvore de evolução em níveis:** PRG-078 verificado (REQ-073, etapa 1): domínio e nível de cada nó no catálogo e 7 testes; suíte EditMode 489/489 em 2026-10-23. PRG-079 verificado (etapa 2): tela única em colunas e níveis; suíte EditMode 490/490 e Play Mode em 2026-10-23; os nós ainda não somem de longe.
- **Minérios e forja:** PRG-075 implementado (REQ-071): veios, fundição, forja, armazéns e equipamento; suíte EditMode verde. PRG-081 implementado: os pincéis dessas salas viram câmaras pagas na árvore (V0, V1, Y0, Y1, Y2) e há galerias de tempo e reforço do equipamento. Desde 2026-12-08 o equipamento não tem durabilidade (decisão do desenvolvedor; linha HTE removida).
- **Biomas da superfície:** PRG-074 implementado (REQ-070): Serapilheira à direita e Canteiro de flores à esquerda, com insumos (serapilheira e néctar) e depósitos próprios, folhas que voltam, gotas de néctar, cenário e plantas por bioma; EditMode 457/457 e Play Mode visto pelo agente em 2026-10-23.
- **Hospital e médica:** PRG-149 verificado (REQ-142/143): camas, corpo desviado da rainha, tratamento em 3 doses pela médica, save 48; Play Mode pelo agente em 2026-12-07 com a formiga voltando viva. PRG-150 verificado (REQ-144): linhas MVL, MRP, MDE e VM pelo M0. `HospitalTests` 8/8 e grupos relacionados sem falha em 2026-12-07; Play Mode pelo agente em 2026-12-07 com a médica 1,5× mais rápida, a cura em 23,62 s e 1 dose de graça. PRG-151 verificado (REQ-146): camas construídas com 3 pedras, 1 areia e 1 nutriente da rainha pela comum e pela médica, save 49; `HospitalTests` 10/10 e suíte inteira só com as falhas da KI-082 em 2026-12-07; Play Mode pelo agente em 2026-12-07 com 4 camas construídas, o corpo deitado só na cama pronta e curado pela médica.
- **Árvore de equipamento:** PRG-153 implementado (REQ-148, GD-047): 6 linhas na coluna Forja (ferramenta afiada, rocha com ferramenta, gume, roubo de vida, blindagem e espelho); a operária comum com ferramenta quebra rocha. Testes EditMode e Play Mode do agente em 2026-12-07 (árvore na tela e comuns quebrando rocha; PRG-153 VERIFIED); falta o desenvolvedor jogar valores e custos.
- **Morte e volta da rainha:** PRG-152 verificado (REQ-147, GD-046): com 10+ formigas, metade se sacrifica no corpo dela e ela volta; todo ataque acaba (cupins vão embora, bicho-pau sai do túnel e foge, ainda atacando); save 50. `QueenRevivalTests` 5/5, suíte EditMode só com as falhas da KI-082 e Play Mode pelo agente com o save do desenvolvedor em 2026-12-07 (ritual no meio dos dois ataques, limite de 10 e game over com 5). HUD com a rainha caída pouco legível (KI-091); falta o desenvolvedor jogar.
- **Prioridade do trabalho:** PRG-187 verificado (REQ-193, GD-059): setas ↑/↓ nas abas Trabalho e Depósitos, fila rígida no lugar da divisão por igual (GD-032 cancelada) e save 57; `WorkPriorityTests` 6/6 e EditMode completa só com as falhas antigas e o desenvolvedor jogou e aprovou em 2026-12-11. Falta medir o custo dos campos de itens soltos por tipo.
- **Itens soltos, um por formiga:** PRG-188 verificado (REQ-194, KI-108): cada item solto (inclusive os da fazenda de pulgões) é reservado por uma formiga só; no quicksave do relato, nunca duas no mesmo item e sem custo a mais no passo; o desenvolvedor jogou e aprovou em 2026-12-11.
- **Salas construídas:** PRG-071 implementado (REQ-058): slots de reboco, obra das formigas, sala pronta e save versão 25; testado em EditMode e em Play Mode pelo agente, limites em KI-059.

- **Entregas verificadas:** PRG-001 Grade e física granular; PRG-002 Formigas; PRG-004 Cena por setup; PRG-005 Modo do mapa; PRG-006 Formigas em sprite; PRG-007 Agarre em paredes; PRG-008 Andar no fundo do formigueiro; PRG-009 Cenário da superfície em camadas; PRG-010 Mundo expansível; PRG-012 Simulação por blocos (8x no mesmo FPS); PRG-013 Chuva leve e forte; PRG-014 Água; PRG-015 Rainha e sala da rainha; PRG-016 Plantas, sala de nutrientes e nutrientes
- **Pendências:** PRG-003 Render, input e HUD; PRG-017 HUD uGUI e PRG-018 Política da rainha e PRG-019 Tipos de formiga e PRG-025 Corte de plantas corrigido e PRG-026 Carga, rocha e prioridades e PRG-027 Cuidado do berçário e PRG-028 Cuidado da sala de nutrientes e PRG-020 Ciclo de criação, PRG-021 Cria desenhada no berçário e PRG-022 Transporte do ovo e cheat F1 e PRG-023 Construção de fora (sem Play Mode) e PRG-024 Árvore da rainha (tela Evolução) e PRG-029 Andar livre do lado de fora e PRG-030 Reserva do pixel marcado e PRG-031 Menu do ESC e configurações (faltam uso com mouse; só Pintar e Rainha funcionam; cria vista só em captura do agente); PRG-011 Câmera, limitador e paralaxe (falta uso real por mouse/teclado); PRG-034 Ataques de cupins e área de resíduos (Play Mode só pelo agente); PRG-038 a PRG-045 Efeitos de dopamina em oito fases (planejado, REQ-034); PRG-046 Painel da colônia (falta uso por uma pessoa); PRG-047 Depósitos e resíduos sem obstruir (falta uso por uma pessoa)
- **Bloqueios:** Nenhum
- **Riscos:** Render passou a ser o maior custo por frame (KI-001)

### Game design

- **Árvore de evolução:** GD-014 em andamento (REQ-073): [documento 46](../Docs/01_Design/46_Arvore_de_evolucao_em_niveis_e_tuneis.md) aprovado em 2026-10-23 (formigueiro descendo da rainha, domínios em colunas, níveis por progresso, túneis por valor do upgrade); etapa 1 (dados) verificada em PRG-078; etapa 2 (tela em colunas e níveis) verificada em PRG-079; etapa 3 (compra unificada) verificada em PRG-080 (suíte 493/493); etapa 4 (nós de Minérios e Forja e galerias de nível 5) implementada em PRG-081, com custos e efeitos assumidos pelo agente.
- **Ritmo das evoluções:** GD-015 e PRG-083 implementados (REQ-077, [documento 47](../Docs/01_Design/47_Ritmo_das_evolucoes_formigas_e_nutrientes.md)): primeiras compras de 2 a 5 N, custos por nível do formigueiro na curva de ~500 compras em ~8 h, ovo que encarece com a colônia; Suíte EditMode 516/516 na Unity em 2026-10-24 (`TestResults.xml`); falta medir num save novo.
- **Árvore desenhada:** GD-016 e PRG-084 cancelados (REQ-078): removido a pedido do desenvolvedor em 2026-10-26 ("Pode remover o desenho manual antigo"), substituído pela árvore radial (REQ-085).
- **Árvore experimental:** REQ-079 implementado na branch `experimento/arvore-habilidades` ([documento 49](../Docs/01_Design/49_Arvore_experimental_grupos_e_habilidades_novas.md)). Frente A (grupos de habilidades: um buraco por grupo) em PRG-085; frente B (catálogo só com as salas, começo com a sala da rainha e a de folhas em nutrientes) em PRG-086; frente C (galerias da operária com teto) em PRG-087. Classes liberadas e linhas de 5 etapas da operária, carregadora e cortadeira em PRG-089 (REQ-080); melhorias da escavadora e rocha em PRG-092 (REQ-083); limite da água a 2 células (KI-065). Testes do catálogo antigo ignorados nesta branch (KI-063). Falta o desenvolvedor jogar.
- **Exterior:** GD-012 em andamento (dois biomas implementados, PRG-074, com valores assumidos); (REQ-070): direção A decidida pelo desenvolvedor em 2026-10-23 (biomas laterais com insumos únicos e postos avançados) e regra do cenário (elementos grandes só no bioma deles, gramado central limpo, decoração não imita insumo); biomas, insumos, números e biomas da demo a aprovar.
- **Entregas verificadas:** GD-006 Documento revisado convertido e conferido contra o DOCX (38 seções e 28 tabelas); [índice](../Docs/README.md)
- **Pendências:** GD-001 Conceito (alinhamento do protótipo à referência revisada e validação do loop); GD-002 Regras da chuva (interpretações a confirmar); GD-003 Regras da água (valores de X/Y e interpretações a confirmar); GD-004 Regras da rainha (interpretações a confirmar); GD-005 Regras das plantas e nutrientes (interpretações a confirmar); GD-008 Melhorias incrementais (proposta sem balanceamento, construção não pedida)
- **Bloqueios:** Nenhum
- **Riscos:** Nenhum

### Áudio

- **Trovão dos raios:** AUD-006 verificado (REQ-171): o trovão existente toca a cada raio da tempestade; aprovado pelo desenvolvedor em jogo em 2026-12-09.
- **Entregas verificadas:** AUD-002 Som espacial da colônia (DONE, aprovado pelo desenvolvedor em 2026-10-20); AUD-003 Música do menu e da partida (VERIFIED, Play Mode pelo agente em 2026-10-26)
- **Pendências:** AUD-001 sem aprovação registrada (IMPLEMENTED); eventos com som emprestado e interface sem som seguem como estão; emenda do laço das músicas não ouvida (AUD-003); REQ-023 ainda PLANNED no registro embora os SFX existam
- **Bloqueios:** Nenhum
- **Riscos:** Nenhum

### Release

- **Entregas verificadas:** REL-001 Build Assistant no projeto (VERIFIED, REQ-062); REL-002 versão da build na tela (VERIFIED no editor, REQ-063); REL-003 histórico de versões (VERIFIED no editor, REQ-064)
- **Pendências:** Primeira build pelo Build Assistant; identidade, pasta de saída e versionamento a definir
- **Bloqueios:** Nenhum
- **Riscos:** Nenhum

## Funcionalidades principais

| Sistema | Estado | Item |
|---|---|---|
| Auto-save (tempo, marcos e saída) | VERIFIED | PRG-178 |
| Terreno em pixels e física granular | VERIFIED | PRG-001 |
| Formigas: cavar e despejar | VERIFIED | PRG-002 |
| Render, input e HUD | IMPLEMENTED | PRG-003 |
| Modo do mapa: procedural (padrão) ou PNG fixo em cena | VERIFIED | PRG-005 |
| Formigas em sprite (rotação, animação, grão na boca) | VERIFIED | PRG-006 |
| Formigas se agarram em paredes/teto sem piso | VERIFIED | PRG-007 |
| Formigas andam no fundo do formigueiro (vista de cima) | VERIFIED | PRG-008 |
| Cenário da superfície na escala das formigas | VERIFIED | PRG-009 |
| Mundo expansível com geração por blocos e limite | VERIFIED | PRG-010 |
| Câmera móvel, limitador e paralaxe | IMPLEMENTED | PRG-011 |
| Simulação por blocos e navegação com cache (8x) | VERIFIED | PRG-012 |
| Chuva leve (erosão) e chuva forte (compactação) | VERIFIED | PRG-013 |
| Água: laguinhos, escoamento, terra mole e afogamento | VERIFIED | PRG-014 |
| Rainha e sala da rainha pintável | VERIFIED | PRG-015 |
| Plantas, colheita, sala de nutrientes e nutrientes como moeda | VERIFIED | PRG-016 |
| Canteiros da sala de nutrientes (terra fofa, planta, água) e animação | IMPLEMENTED | PRG-033 |
| Ciclo de criação: berçário, ovo/larva/pupa, capacidade | IMPLEMENTED | PRG-020 |
| Cria desenhada no chão do berçário | IMPLEMENTED | PRG-021 |
| Operária leva o ovo ao berçário; cheat F1 (+50 operárias, +50 cortadeiras) | IMPLEMENTED | PRG-022 |
| Construção do lado de fora do formigueiro | IMPLEMENTED | PRG-023 |
| Árvore da rainha: classes por compra, Q1, Q2, O2, L3, E1 e tela Evolução | IMPLEMENTED | PRG-024 |
| Limite de pintura por ambiente e galerias de área | IMPLEMENTED | PRG-058 |
| Formigas andam pelo meio da arte do cenário, das obras e dos blocos de terra de fora | IMPLEMENTED | PRG-029 |
| Menu do ESC e tela de configurações | IMPLEMENTED | PRG-031 |
| Ataques de cupins, combate, área de resíduos e soldado | IMPLEMENTED | PRG-034 |
| Postos de guarda, distribuição das soldadas e velocidade por situação | IMPLEMENTED | PRG-052 |
| Sala Gotas de Orvalho (terra fofa, folha, gota que as paredes não absorvem) | VERIFIED | PRG-037 |
| Painel da colônia: estatísticas, seções de trabalho e comportamento da rainha | IMPLEMENTED | PRG-046 |
| Painel da colônia: seções por depósito e sala de resíduos, abas Trabalho/Depósitos | IMPLEMENTED | PRG-082 |
| Painel da colônia: aba Atributos (chance de render, velocidade, tempos, cargas) | IMPLEMENTED | PRG-112 |
| Depósitos de alimentos, construção e água; resíduos sem obstruir | IMPLEMENTED | PRG-047 |
| Formiga sem trabalho do papel faz o trabalho da operária comum | IMPLEMENTED | PRG-048 |
| Liberação de blocos de água por vizinhança e troca de alvo | IMPLEMENTED | PRG-049 |
| Água no mapa: laguinhos fundos e bolsões de água subterrâneos | VERIFIED | PRG-053 |
| Desempenho das formigas ociosas e medição no F11 | VERIFIED | PRG-056, PRG-057 |
| Área de resíduos: modos de conversão (folhas em água, terra em areia e água) e upgrade R2 | IMPLEMENTED | PRG-055 |
| Experimento: terreno em tiles 16x16 e mapa dobrado (branch `experimento/pixel-16x16`) | IMPLEMENTED | PRG-032, ART-008 |
| Fazenda de pulgões, fazendeira, depósitos de areia e de cogumelos e pulgão preto | IMPLEMENTED | PRG-066, PRG-067, PRG-068, PRG-069, PRG-070 |
| Salas construídas com visual próprio (reboco em volta da sala e fundo da sala pronta) | IMPLEMENTED | PRG-071, ART-023 |
| Ferramenta Coletar e entrega do bloco a quem precisa | IMPLEMENTED | PRG-090 |
| Cortadeira recolhe o pedaço caído; ovos e vagas no Berçário; árvore esconde o bloqueado | IMPLEMENTED | PRG-091 |
| Carga máxima no transporte de blocos para a obra | IMPLEMENTED | PRG-102 |
| Escola: troca de classe pelo cuidado (sala, pedidos, aula, save) | VERIFIED | PRG-116 |
| Escola: aba de pedidos no painel da colônia | VERIFIED | PRG-117 |
| Escola: visual próprio e barra da aula | VERIFIED | PRG-118, ART-037 |
| Escola: árvore da sala (vagas, tempo, cobertura, memória) | VERIFIED | PRG-119 |

## Problemas e riscos

- O ataque só termina quando o pulgão preto morre; preso num bolsão inalcançável, ele segura o ataque e o relógio do próximo (PRG-070, KI-058).
- Engasgos de 100 a 500 ms por frame com ~850 formigas ociosas (relato de 2026-10-21) corrigidos e confirmados pelo desenvolvedor (PRG-056, KI-053, KI-054); o painel F11 passou a mostrar o tempo por estado e os passos lentos (PRG-057). Falta um teste EditMode que fixe a correção.
- Escavação só na fronteira da marca: num save de 2026-10-21, 4012 células marcadas rendiam 13 pontos de escavação e 193 de 261 escavadoras ficavam ociosas (KI-055, PRG-002).
- Seis testes EditMode já falham no código commitado (5 de água e 1 da planta-alvo; KI-022), sem investigação.
- As quatro falhas antigas de teste foram corrigidas em 2026-10-18 (KI-015, resolvido): eram bugs latentes da ordem da obra e da mudança de cria, e a planta larga parava pela morte por velhice. Suíte EditMode 173/173.
- O render da textura do terreno (~4,3 ms por frame no editor) é agora o maior custo; a simulação no 8x caiu para ~2 ms com o mundo inteiro (KI-002 resolvido). Montar o cache de navegação do mundo inteiro de uma vez caiu para ~3,5 ms (KI-004 resolvido em 2026-10-20). Ver [KnownIssues.md](../Assets/Project/Scripts/KnownIssues.md).

## Solicitações em aberto

| ID | Título | Estado | Prioridade |
|---|---|---|---|
| REQ-001 | Protótipo de viabilidade do formigário em pixels | IMPLEMENTED | UNDEFINED |
| REQ-002 | Cenário na superfície na escala das formigas | IMPLEMENTED | UNDEFINED |
| REQ-003 | Mapa procedural que cresce com a câmera, paralaxe e limite de câmera | IMPLEMENTED | UNDEFINED |
| REQ-004 | Velocidade 8x com o mesmo FPS e simulação constante | IMPLEMENTED | UNDEFINED |
| REQ-005 | Chuva leve (dissolve a terra despejada) e chuva forte (compacta o granular) | IMPLEMENTED | UNDEFINED |
| REQ-006 | Água: laguinhos, chuva que cria água, erosão da terra e afogamento | IMPLEMENTED | UNDEFINED |
| REQ-007 | Formiga rainha e pintura da sala da rainha | IMPLEMENTED | UNDEFINED |
| REQ-008 | Sala de nutrientes, colheita de plantas da superfície e nutrientes como moeda | IMPLEMENTED | UNDEFINED |
| REQ-014 | Sprites e desenho da cria (ovo, larva, pupa) no berçário | IMPLEMENTED | UNDEFINED |
| REQ-015 | Operária leva o ovo da rainha ao berçário e cheat F1 de formigas | IMPLEMENTED | UNDEFINED |
| REQ-016 | Construir do lado de fora do formigueiro | IMPLEMENTED | UNDEFINED |
| REQ-017 | Árvore da rainha (classes e melhorias) | IMPLEMENTED | UNDEFINED |
| REQ-018 | Revisar as funções de cada formiga por papel contra o design | IN_PROGRESS | UNDEFINED |
| REQ-020 | Formigas andam livres do lado de fora (meio da arte do cenário e das obras) | IMPLEMENTED | UNDEFINED |
| REQ-021 | Reserva do pixel a coletar: uma formiga por pixel, sem bando indo e voltando | IMPLEMENTED | UNDEFINED |
| REQ-022 | Menu do ESC e menu de configurações do jogo | IMPLEMENTED | UNDEFINED |
| REQ-023 | Alimentar o jogo com SFX e VFX | PLANNED | UNDEFINED |
| REQ-024 | Experimento: célula 16x16 e mapa dobrado (branch `experimento/pixel-16x16`) | IMPLEMENTED | UNDEFINED |
| REQ-025 | Resolução 6x da arte das formigas, mantendo tamanho no jogo | IMPLEMENTED | UNDEFINED |
| REQ-026 | Melhorar formigas adultas e cenário em pixel art sem blur nas bordas | IMPLEMENTED | UNDEFINED |
| REQ-027 | Arte de formiga inimiga com asas na chegada e sem asas após pousar | IMPLEMENTED | UNDEFINED |
| REQ-027 | Cultivo de nutrientes com terra fofa, planta e água | IMPLEMENTED | UNDEFINED |
| REQ-028 | Formigas não morrem por padrão | IMPLEMENTED | UNDEFINED |
| REQ-029 | Ataques de cupins, formigas de ataque (soldado) e área de resíduos | IMPLEMENTED | UNDEFINED |
| REQ-030 | Tutorial da primeira abertura do jogo | CANCELLED | UNDEFINED |
| REQ-031 | Menu principal com fundo de colônia trabalhando e sem splash da Unity | IMPLEMENTED | UNDEFINED |
| REQ-032 | Sala Gotas de Orvalho | VERIFIED | UNDEFINED |
| REQ-034 | Efeitos de dopamina (juice): botões animados, partículas e animações de feedback | IN_PROGRESS | UNDEFINED |
| REQ-035 | Janela de estatísticas e configurações da colônia | IMPLEMENTED | UNDEFINED |
| REQ-036 | Depósitos de alimentos, construção e água; resíduos sem obstruir | IMPLEMENTED | UNDEFINED |
| REQ-037 | Formigas sem trabalho se comportam como operárias | IMPLEMENTED | UNDEFINED |
| REQ-038 | Liberação de blocos de água por vizinhança e troca de alvo entre formigas | IMPLEMENTED | UNDEFINED |
| REQ-039 | Melhorias incrementais com nutrientes e formigueiro de dependências | IMPLEMENTED | UNDEFINED |
| REQ-040 | Combate e cupins: postos de guarda, distribuição das soldadas e velocidade por situação | IMPLEMENTED | UNDEFINED |
| REQ-041 | Áudio espacial: SFX pela posição da câmera e pelo zoom | DONE | UNDEFINED |
| REQ-042 | Água no mapa: lagos mais fundos e bolsões de água no subterrâneo | DONE | UNDEFINED |
| REQ-043 | Ordens de trabalho completas com travas e duas funções por formiga | IN_PROGRESS | UNDEFINED |
| REQ-045 | Modos de conversão da área de resíduos: folhas em água e terra em areia e água | IMPLEMENTED | UNDEFINED |
| REQ-046 | Limite de pintura por ambiente, upgrades de área e barra de área livre | IMPLEMENTED | UNDEFINED |
| REQ-048 | Barra inferior num cartão só e opção Mostrar ambientes | IMPLEMENTED | UNDEFINED |
| REQ-049 | Aplicar aparência aprovada às formigas e à Rainha | IMPLEMENTED | UNDEFINED |
| REQ-050 | Refinar a aparência dos cupins no estilo das formigas aprovadas | IMPLEMENTED | UNDEFINED |
| REQ-051 | Refinar ovos, larvas e pupas no estilo aprovado | IMPLEMENTED | UNDEFINED |
| REQ-052 | Refinar a aparência do pulgão no estilo aprovado | IMPLEMENTED | UNDEFINED |
| REQ-047 | Direção de arte unificada (16 px por célula) e terreno iluminado, em etapas (etapas 2, 3 e 6 feitas e aprovadas; paleta mestra de 32 cores aprovada; atlas RGB (etapa 4) implementado; atlas desenhado (etapa 5) aprovado; formigas em 16 px (etapa 8) concluída e aprovada (operárias, rainha, cupim alado e pulgões); crias e itens (etapa 9) concluída e aprovada em jogo; cenário (etapa 10) com os elementos adiados à espera de nova estratégia; zoom em passos inteiros até 32 (etapa 1) aprovado; etapa 7 sem diferença visível para o desenvolvedor; penumbra e cogumelo luminoso implementados; borda do terreno recusada) | IN_PROGRESS | UNDEFINED |
| REQ-053 | Refinar as pedras de cenário no estilo aprovado, maiores que as formigas | IMPLEMENTED | UNDEFINED |
| REQ-054 | Refinar os demais assets de Scenery no estilo aprovado | IN_PROGRESS | UNDEFINED |
| REQ-055 | Sala de nutrientes busca folhas e água nos depósitos | IMPLEMENTED | UNDEFINED |
| REQ-056 | Formiga guerreira de ataque a distância (cuspideira) | IMPLEMENTED | UNDEFINED |
| REQ-057 | Formiga que cuida dos resíduos (lixeira) | IMPLEMENTED | UNDEFINED |
| REQ-058 | Sala construída muda de visual: formigas põem terra nos slots do ambiente | IMPLEMENTED | UNDEFINED |
| REQ-059 | Carregadora leva mais de todos os itens e prioriza o estoque | IMPLEMENTED | UNDEFINED |
| REQ-060 | Refazer os assets de cenário no padrão de pixel art (limpeza com Qwen) | PLANNED | UNDEFINED |
| REQ-061 | Fazenda de pulgões, fazendeira, depósitos de areia e de cogumelos e pulgão preto | IMPLEMENTED | UNDEFINED |
| REQ-062 | Trazer o Build Assistant do SpaceFall | VERIFIED | UNDEFINED |
| REQ-063 | Versão da build no canto inferior da tela, em todas as cenas | VERIFIED | UNDEFINED |
| REQ-064 | Histórico de versões ao clicar na versão, sem clique no mundo sob ela | VERIFIED | UNDEFINED |
| REQ-065 | Tutorial como tour da interface, com o jogador livre para clicar | CANCELLED | UNDEFINED |
| REQ-066 | Glossário com a explicação de tudo | IMPLEMENTED | UNDEFINED |
| REQ-067 | Menu Colônia recuado até o cursor chegar perto, visível no tutorial | IMPLEMENTED | UNDEFINED |
| REQ-070 | Razão para trabalhar na área externa: biomas laterais com insumos únicos e postos avançados | IN_PROGRESS | UNDEFINED |
| REQ-071 | Mundo pequeno no molde do Terraria, minérios em veios, fundição, forja e armazéns de equipamento | IN_PROGRESS | UNDEFINED |
| REQ-072 | Blocos em porcentagem: rachadura na coleta e preenchimento vertical nos depósitos | IMPLEMENTED | UNDEFINED |
| REQ-073 | Árvore de evolução como formigueiro descendo da rainha: domínios, níveis e túneis | IN_PROGRESS | UNDEFINED |
| REQ-074 | Ritmo lento do começo: escavação e movimento, operária comum a mais lenta, mutirão de escavação e sala de folhas em nutrientes | IMPLEMENTED | UNDEFINED |
| REQ-075 | Painel da colônia: controle de formigas por depósito e da sala de resíduos, agrupado em abas | IMPLEMENTED | UNDEFINED |
| REQ-077 | Evoluções em passos pequenos: formigas e nutrientes no centro, ~20 N nos primeiros 3 minutos | IMPLEMENTED | UNDEFINED |
| REQ-078 | Árvore de evolução desenhada: túneis interligados gerados e redesenhados à mão | CANCELLED | UNDEFINED |
| REQ-079 | Árvore experimental: grupos de habilidades, habilidades novas e velocidades da operária com teto | IMPLEMENTED | UNDEFINED |
| REQ-080 | Árvore experimental: mais habilidades da operária e criação das outras classes | IMPLEMENTED | UNDEFINED |
| REQ-081 | Ferramenta Coletar e entrega do bloco a quem precisa | IMPLEMENTED | UNDEFINED |
| REQ-082 | Cortadeira recolhe o pedaço caído, habilidades de ovo e vagas, árvore só com o que dá para comprar | IMPLEMENTED | UNDEFINED |
| REQ-083 | Melhorias da escavadora: quebra de bloco, carga de terra e quebra de rocha | IMPLEMENTED | UNDEFINED |
| REQ-084 | Árvore menos poluída: túneis por baixo, linhas só do selecionado, nós preenchidos | IMPLEMENTED | UNDEFINED |
| REQ-085 | Árvore de evolução radial: Câmara real no centro, níveis em anéis e ramos em fatias | IMPLEMENTED | UNDEFINED |
| REQ-086 | Corpos de cupim no save, pedaços do sprite, corpo inteiro na sala de resíduos e pouso nas entradas | IMPLEMENTED | UNDEFINED |
| REQ-087 | Cuidadora: 1 cria por vez, ovo da rainha, mamadas da larva, rainha fora e melhorias | IMPLEMENTED | UNDEFINED |
| REQ-089 | Jardineira: rendimento do canteiro, planta que fica, gota dupla, eficiência e água só da folha | IMPLEMENTED | UNDEFINED |
| REQ-090 | Sala de folhas em nutrientes com formigas trabalhando nela | VERIFIED | UNDEFINED |
| REQ-091 | Soldado e cuspideira: linhas de combate, vigias com prontidão, barra de vida e números de dano | IMPLEMENTED | UNDEFINED |
| REQ-092 | Bloco quebrado pode não render nada (80% → 20% com a linha de cada bloco) | IMPLEMENTED | UNDEFINED |
| REQ-093 | Cheat de +500 nutrientes, água que desfaz obras, pincel Reparar e barra de HP | IMPLEMENTED | UNDEFINED |
| REQ-094 | Músicas do menu e do jogo pelo ElevenLabs | VERIFIED | UNDEFINED |
| REQ-095 | SFX gravados no lugar dos sintetizados | CANCELLED | UNDEFINED |
| REQ-096 | Barra de HP nos blocos em coleta | IMPLEMENTED | UNDEFINED |
| REQ-097 | Carga máxima também ao levar blocos para a obra | IMPLEMENTED | UNDEFINED |
| REQ-098 | Árvore de evolução com rolagem: não tentar caber num único quadro | IMPLEMENTED | UNDEFINED |
| REQ-099 | Aparência da árvore: túneis orgânicos de formigueiro e territórios das ilhas | IMPLEMENTED | UNDEFINED |
| REQ-100 | Cores dos ramos da árvore por família de tema | VERIFIED | UNDEFINED |
| REQ-101 | Acender na árvore o caminho já comprado | IMPLEMENTED | UNDEFINED |
| REQ-102 | Linhas de melhoria da lixeira e da fazendeira | IMPLEMENTED | UNDEFINED |
| REQ-103 | Dedo do jogador quebra blocos do formigueiro | VERIFIED | UNDEFINED |
| REQ-104 | Formigas fortificam as paredes do formigueiro contra a chuva | IMPLEMENTED | UNDEFINED |
| REQ-105 | Automático da rainha pela necessidade do formigueiro | IMPLEMENTED | UNDEFINED |
| REQ-106 | Divisão de trabalho: formigas se espalham entre as tarefas em vez de se amontoar na prioridade | IMPLEMENTED | UNDEFINED |
| REQ-107 | Pedra quebrada vira item de pedra, não terra solta | IMPLEMENTED | UNDEFINED |
| REQ-108 | Local com as estatísticas do formigueiro (chance de vir pedra, velocidade de produção etc.) | IMPLEMENTED | UNDEFINED |
| REQ-109 | Nutriente pronto como bolinha amarela (formigueiro e cartão NUTRIENTES da HUD) | IMPLEMENTED | UNDEFINED |
| REQ-110 | Paredes completas nos ambientes: sala incompleta trabalha a 25% | VERIFIED | UNDEFINED |
| REQ-111 | Rainha com espaço do corpo: não atravessar as paredes da sala | VERIFIED | UNDEFINED |
| REQ-112 | Escola: trocar a classe das formigas pelo cuidado das cuidadoras | IMPLEMENTED | UNDEFINED |
| REQ-113 | Busca na tela Evolução | VERIFIED | UNDEFINED |
| REQ-114 | Fundidora e ferreira, fornos e bigornas construídos pelo espaço da sala | IMPLEMENTED | UNDEFINED |
| REQ-115 | Depósito de nutrientes: nutriente pronto vai ao depósito e as formigas levam de lá à rainha | IMPLEMENTED | UNDEFINED |
| REQ-116 | Controle do destino dos recursos (depósito, conversor, rainha, cozinha) | IMPLEMENTED | UNDEFINED |
| REQ-117 | Cozinha e cozinheira: areia, água e nutriente viram nutriente 5x | IMPLEMENTED | UNDEFINED |
| REQ-118 | Arte do nutriente melhor (brilho pulsante), da estação da cozinha e da cozinheira | VERIFIED | UNDEFINED |
| REQ-119 | Câmara da cozinha na árvore (nível da fazenda de pulgões) e linhas de melhoria da cozinheira | IMPLEMENTED | UNDEFINED |
| REQ-120 | Sala de resíduo que converte areia e água em terra fofa | IMPLEMENTED | UNDEFINED |
| REQ-121 | Lixeira trabalha nos pontos de decomposição de cupins | VERIFIED | UNDEFINED |
| REQ-122 | Janela de avisos: o que está parado, incompleto ou faltando por ambiente e por formiga | VERIFIED | UNDEFINED |
| REQ-123 | Upgrade de quantidade de salas por ambiente (1 no começo, até 5) | IMPLEMENTED | UNDEFINED |
| REQ-124 | Linhas de área por ambiente: 5 etapas de 5 níveis, +50 células por nível | IMPLEMENTED | UNDEFINED |
| REQ-125 | Ovos mais baratos em nutrientes para todas as classes e ataques de cupins mais espaçados | VERIFIED | UNDEFINED |
| REQ-127 | Bicho-pau: inimigo grande que atravessa o mapa e ataca as formigas com a garra | IMPLEMENTED | UNDEFINED |
| REQ-128 | Bicho-pau: estado e travessia sobre o piso do mundo (ainda como retângulo) | IMPLEMENTED | UNDEFINED |
| REQ-129 | Bicho-pau: relógio compartilhado com os cupins | IMPLEMENTED | UNDEFINED |
| REQ-130 | Bicho-pau: estocada, blocos e fortificação | IMPLEMENTED | UNDEFINED |
| REQ-131 | Bicho-pau: rig e arte em peças | VERIFIED | UNDEFINED |
| REQ-132 | Bicho-pau: combate no corpo | IMPLEMENTED | UNDEFINED |
| REQ-133 | Bicho-pau: corpo de serapilheira | IMPLEMENTED | UNDEFINED |
| REQ-134 | Bicho-pau: documentação e fechamento | VERIFIED | UNDEFINED |
| REQ-135 | Bicho-pau: mais rápido, luta só depois da garra, trote cruzado, joelho fixo e queda ao morrer | IMPLEMENTED | UNDEFINED |
| REQ-136 | Bicho-pau: passada de quadrúpede, garras que andam e atacam juntas, ponta da pata como pé, corpo coletável como planta | IMPLEMENTED | UNDEFINED |
| REQ-137 | Bicho-pau: corpo de serapilheira para a forja, relógio próprio, corpo seguindo o terreno e garras retas no ataque | IMPLEMENTED | UNDEFINED |
| REQ-138 | Bicho-pau: corpo morto como entidade desmontada peça por peça, sem células de serapilheira | IMPLEMENTED | UNDEFINED |
| REQ-139 | Bicho-pau: cerco para matar a rainha, túnel até ela e golpes de 1 s alternando as garras | IMPLEMENTED | UNDEFINED |
| REQ-140 | Dedo forte: melhorias que aumentam o dano do dedo | IMPLEMENTED | UNDEFINED |
| REQ-141 | Formiga morta vira corpo levado à sala da rainha, que o come para recuperar os nutrientes gastos nela | IMPLEMENTED | UNDEFINED |
| REQ-142 | Hospital: sala com camas (como as bigornas), liberada após o primeiro ataque, que trata a formiga morta como larva até ela voltar | VERIFIED | UNDEFINED |
| REQ-143 | Formiga médica: papel novo ligado ao hospital | VERIFIED | UNDEFINED |
| REQ-144 | Upgrades do hospital: tratamento mais barato e cura mais rápida | VERIFIED | UNDEFINED |
| REQ-145 | Arte do hospital, da cama e da formiga médica (16 px) | VERIFIED | UNDEFINED |
| REQ-146 | Camas do hospital construídas como as outras estruturas, com areia, pedra e nutriente | VERIFIED | UNDEFINED |
| REQ-147 | Morte da rainha: metade das formigas se sacrifica para trazê-la de volta (game over só com menos de 10) e todo ataque acaba quando ela morre | IMPLEMENTED | UNDEFINED |
| REQ-148 | Árvore de equipamento: ferramenta, arma e armadura | IMPLEMENTED | UNDEFINED |
| REQ-149 | Destinos separados para o nutriente normal e o especial | VERIFIED | UNDEFINED |
| REQ-150 | Tela de seleção da produção da forja e da fundição | VERIFIED | UNDEFINED |
| REQ-151 | Receitas de alimento em terra e de terra em pedra | VERIFIED | UNDEFINED |
| REQ-152 | Melhorias globais do Elo da Rainha | VERIFIED | UNDEFINED |
| REQ-153 | Forja converte pedra em areia e conversões rendem 5 | VERIFIED | UNDEFINED |
| REQ-154 | Cozinheira em várias estações e com vários nutrientes por vez | VERIFIED | UNDEFINED |
| REQ-155 | Carregadora leva os insumos aos locais que pedem, com carga cheia, e devolve a sobra | VERIFIED | UNDEFINED |
| REQ-156 | Vida do bicho-pau em um terço (PRG-161): mínimo 200 e 13,33 por adulta | VERIFIED | UNDEFINED |
| REQ-157 | Rainha exibe o valor creditado, +10 com dois nutrientes poderosos (PRG-162; KI-093), falta ver em Play Mode | IMPLEMENTED | UNDEFINED |
| REQ-158 | Fazendeiras perdidas: a travada ao carregar o save foi corrigida (PRG-163; KI-092), falta o desenvolvedor confirmar | IMPLEMENTED | UNDEFINED |
| REQ-162 | Árvore de habilidades: ícones de categoria, posicionamento e leitura (ART-044); 60 ícones convertidos para pixel perfect e aprovados, falta ligar na tela; anel de seleção atrás do selo e ligação cruzada só com seleção | IN_PROGRESS | UNDEFINED |
| REQ-164 | Árvore de habilidades: melhorar o posicionamento dos nós | VERIFIED | UNDEFINED |
| REQ-165 | Árvore de habilidades: anel central vazio em volta da Câmara real | VERIFIED | UNDEFINED |
| REQ-166 | Árvore de habilidades: caminhos ligando nó a nó, sem ramificações saindo de um ponto vazio | VERIFIED | UNDEFINED |
| REQ-167 | Árvore de habilidades: formato das salas (manchas de terra) sem dedos e lóbulos | IMPLEMENTED | UNDEFINED |
| REQ-168 | SFX nos elementos da colônia e do mundo que não tinham som (fora da interface) | VERIFIED | UNDEFINED |
| REQ-169 | Chuva: sempre chove no sorteio, metade tempestade; som da chuva pela distância da câmera ao chão | VERIFIED | UNDEFINED |
| REQ-170 | Evento de tempestade: tudo mais escuro e céu cinza enquanto ela dura | VERIFIED | UNDEFINED |
| REQ-171 | Raio durante a tempestade: clarão e trovão | VERIFIED | UNDEFINED |
| REQ-172 | Rainha com quadros próprios na diagonal (45°) | VERIFIED | UNDEFINED |
| REQ-173 | Arte da água (no lugar da cor chapada) | VERIFIED | UNDEFINED |
| REQ-174 | Sprite próprio da água no depósito (ART-048) | VERIFIED | UNDEFINED |
| REQ-175 | Cogumelo luminoso como nutriente da rainha, +15 (PRG-172) | IMPLEMENTED | UNDEFINED |
| REQ-176 | Uma seção de trabalho por ambiente e rolagem na aba Trabalho (PRG-173) | VERIFIED | UNDEFINED |
| REQ-177 | Água desgasta também os restos das formigas na superfície (pedra → terra → areia → some) (PRG-174) | VERIFIED | UNDEFINED |
| REQ-178 | Detectar marcas de trabalho que nenhuma formiga alcança | VERIFIED | UNDEFINED |
| REQ-179 | Marca inalcançável pintada de vermelho opaco, com opção nas configurações | VERIFIED | UNDEFINED |
| REQ-180 | Alerta de região inalcançável com botão "ver problema" | VERIFIED | UNDEFINED |
| REQ-181 | Problema de otimização da região inalcançável (vermelho) | VERIFIED | UNDEFINED |
| REQ-182 | Tutorial guiado das mecânicas iniciais, começando do zero, com opção de pular | IMPLEMENTED | UNDEFINED |
| REQ-184 | Modos de jogo Fácil, Normal e Difícil, escolhidos no Novo jogo | VERIFIED | UNDEFINED |
| REQ-185 | Valores de tempo e quantidade do Fácil e do Difícil | IMPLEMENTED | UNDEFINED |
| REQ-186 | Modo Aprendiz (sandbox) antes do Fácil | VERIFIED | UNDEFINED |
| REQ-187 | Obras da oficina já construídas no Aprendiz | VERIFIED | UNDEFINED |
| REQ-188 | Dedo como pincel sem restrições no Fácil e no Aprendiz | IMPLEMENTED | UNDEFINED |
| REQ-189 | Botões de sandbox no Aprendiz | VERIFIED | UNDEFINED |
| REQ-190 | Sala pintada: cavar tudo dentro da área e rebocar só o contorno | IMPLEMENTED | UNDEFINED |
| REQ-191 | Vão no contorno rebocado para a saída do formigueiro | IMPLEMENTED | UNDEFINED |
| REQ-192 | Pegar itens (blocos quebrados e itens soltos) como tarefa própria na aba Trabalho | IMPLEMENTED | UNDEFINED |
| REQ-193 | Ordem de prioridade na aba Trabalho com setas para cima e para baixo | VERIFIED | UNDEFINED |
| REQ-194 | Limitar as formigas enviadas à fazenda de pulgões pelo item produzido e pelo número que já vai até ela | VERIFIED | UNDEFINED |
| REQ-195 | Desenho dos espaços de criação nas salas antigas | VERIFIED | UNDEFINED |
| REQ-196 | Espaços de criação nas salas antigas: implementação, uma sala por vez | VERIFIED | UNDEFINED |
| REQ-197 | Arte dos espaços de criação das salas antigas | VERIFIED | UNDEFINED |
| REQ-198 | Sala Gotas de Orvalho: mostrar quando vai pingar e o que a trava | VERIFIED | UNDEFINED |
| REQ-199 | Créditos da tela "Sobre o jogo": nomes da equipe e créditos dos assets | PLANNED | UNDEFINED |
| REQ-200 | Arte final das barras de progresso em pixel perfect e importação 9-slice | VERIFIED | UNDEFINED |
| REQ-201 | Aplicar a arte nova às barras do mundo (ProgressBarsView e barra da rainha) | VERIFIED | UNDEFINED |
| REQ-202 | Aplicar a arte nova às barras do HUD (área livre dos pincéis, escola e demais sem arte) | BLOCKED | UNDEFINED |
| REQ-203 | Animações de dopamina nas barras de progresso (enchimento, conclusão, bloqueio, dano) | VERIFIED | UNDEFINED |
| REQ-204 | Documentação, Production e changelog da reforma das barras de progresso | VERIFIED | UNDEFINED |
| REQ-205 | Barras de progresso nos ambientes que produzem sem barra (salas de resíduos, corpo inteiro, fazenda de pulgões) | VERIFIED | UNDEFINED |
| REQ-206 | Leitura das interfaces da partida: menus, painel da colônia e árvore mais limpos sem perder o essencial | VERIFIED | UNDEFINED |
| REQ-207 | Remover textos de instrução óbvia da interface (ESC, clique fora, esquerdo pinta/direito apaga) | VERIFIED | UNDEFINED |
| REQ-208 | Checklist de sinais de interface feita por IA a partir da "Signs of AI writing" da Wikipedia | VERIFIED | UNDEFINED |
| REQ-209 | Auditar a interface do jogo com o checklist de sinais de IA (relatório, sem editar) | VERIFIED | UNDEFINED |
| REQ-210 | Aplicar as correções aprovadas da auditoria de sinais de IA | VERIFIED | UNDEFINED |
| REQ-212 | Grama alta com um pixel por célula | VERIFIED | UNDEFINED |
| REQ-214 | Corrigir o ponto de crescimento da planta (raiz no chão, na coluna certa) | VERIFIED | UNDEFINED |
| REQ-215 | Corrigir a junção da planta com a terra e a água | VERIFIED | UNDEFINED |
| REQ-211 | Dopamina na compra de habilidade da árvore de evolução | VERIFIED | UNDEFINED |
| REQ-220 | Botão de chicote abaixo do dedo | VERIFIED | UNDEFINED |
| REQ-222 | Etapa do chicote no tutorial | VERIFIED | UNDEFINED |
| REQ-223 | Etapa de ordenar a prioridade (aba Trabalho) no tutorial | VERIFIED | UNDEFINED |
| REQ-224 | Menu ORDENS na navegação | VERIFIED | UNDEFINED |
| REQ-225 | Aba Trabalho unificada com os depósitos | VERIFIED | UNDEFINED |
| REQ-226 | Tempo da partida do save abaixo do FPS | VERIFIED | UNDEFINED |
| REQ-227 | Bloco DEFESA nas Estatísticas | VERIFIED | UNDEFINED |
| REQ-228 | Controles da Escola na ficha da sala | VERIFIED | UNDEFINED |
| REQ-229 | Escolhas da Fundição e da Forja nas fichas das salas | VERIFIED | UNDEFINED |
| REQ-230 | Mockup da aba PRODUÇÃO com o que está sendo produzido | VERIFIED | UNDEFINED |
| REQ-231 | Implementar a aba PRODUÇÃO nova | VERIFIED | UNDEFINED |
| REQ-232 | Concept de arte das três criaturas | VERIFIED | UNDEFINED |
| REQ-233 | Corpo de presa que vira nutriente | VERIFIED | UNDEFINED |
| REQ-234 | Lagarta | VERIFIED | UNDEFINED |
| REQ-235 | Minhoca | VERIFIED | UNDEFINED |
| REQ-236 | Lagarta-amiga | CANCELLED | UNDEFINED |
| REQ-237 | Posto de vigia liberado perto do ponto onde o bicho-pau cava | PLANNED | UNDEFINED |

Registro completo: [REQUESTS.md](REQUESTS.md)

## Próximas prioridades

- Rainha (REQ-111): desligar o Show Queen Box da cena AntFarm antes da próxima build; decidir se o caminho pelos túneis também deve respeitar o corpo.
- Nutriente (REQ-109): ver as bolinhas no formigueiro, no cartão NUTRIENTES e no pincel Sala de nutrientes e aprovar.
- Atributos (REQ-108): abrir a aba ATRIBUTOS do painel da colônia, aprovar a lista e o formato em % da base.
- Pedra (REQ-107): ver no jogo a pedra quebrada indo ao depósito e o monte de pedra solta no despejo; aprovar a arte provisória da pedra solta; alinhar o teste do cache de render (KI-082).
- Plantar cogumelos luminosos (pincel Cogumelo luminoso, submenu FERRAMENTA) e conferir a penumbra do interior; aprovar ou pedir ajuste do alcance e da força (REQ-047, PRG-059).
- Pós-processamento (etapa 7): o desenvolvedor não viu diferença; decidir se reforça bloom/vinheta/cor ou descarta (REQ-047, PRG-059).
### Definidas pelo desenvolvedor

- SFX e VFX são a próxima tarefa (REQ-023, informado em 2026-10-18).
- Efeitos de dopamina (juice) pedidos em 2026-10-18 (REQ-034): análise e skill `juice-dopamina` feitas, fases 0 a 2 (PRG-038 a PRG-040: `Vfx`, `Easing`, botões animados, painéis e pulso dos contadores) verificadas em Play Mode pelo desenvolvedor; fase 3 (PRG-041, partículas de escavar, despejar, obra, nascimento e cupim) verificada em Play Mode pelo desenvolvedor; fase 4 (PRG-042, números flutuantes de nutriente ganho/gasto e formiga ferida) implementada, sem Play Mode; revisão pela skill em 2026-10-19 corrigiu negado, gasto como fato e escala dos números, e o idle ficou com todos os botões dessincronizados e mais rápidos a pedido do desenvolvedor, o que devolve PRG-039 a IMPLEMENTED até nova conferência em Play Mode; fases 5 a 7 pendentes.

### Sugeridas pelo agente

- Jogar a fazenda de pulgões (comprar A0 e Z0, pintar a fazenda e os depósitos de areia e de cogumelos) e um ataque com pulgões; aprovar ou ajustar os valores assumidos e a arte da fazendeira (REQ-061, GD-011, ART-022).
- Jogar um ataque (F4) com cuspideiras e lixeiras e aprovar ou ajustar os valores assumidos (REQ-056, REQ-057, GD-009).
- Pintar os ambientes até o limite, comprar uma galeria de área e conferir barra e aviso; ajustar os limites de base (REQ-046, PRG-058).
- Jogar os modos da área de resíduos (submenu RESÍDUOS) e ajustar os 60 s de conversão e o custo do R2 (REQ-045, PRG-055).
- Jogar um ataque (F4 força um) com berçário, canteiros e área de resíduos, e ajustar vida, dano, 40% e intervalo (REQ-029, PRG-034).
- Playtest do protótipo pelo desenvolvedor (cena `AntFarm`), para validar o loop e o input (REQ-001, PRG-003).
- Aprovação visual do cenário da superfície (REQ-002, ART-003).
- Testar a câmera (WASD/botão do meio, Q/E ou Ctrl+scroll) e o crescimento do mapa (REQ-003, PRG-011).
- Jogar no 8x com o mapa grande e confirmar o FPS (REQ-004, PRG-012).
- Jogar com as duas chuvas e ajustar ritmo de erosão e densidade das gotas (REQ-005, PRG-013).
- Jogar com chuva forte até a água entrar no ninho e ajustar X (erosão), Y (afogamento) e a quantidade de água (REQ-006, PRG-014).
- Pintar uma sala da rainha (tecla B até "Sala da rainha"), cavá-la e conferir a rainha e as ociosas espalhadas (REQ-007, PRG-015).
- Pintar uma sala de nutrientes (pincel "Sala de nutrientes"), ver as jardineiras colherem sozinhas (maior planta crescida, de cima para baixo) e conferir o ciclo até a rainha e a compra de formigas com nutrientes (REQ-008, PRG-016).
- Ver as formigas atravessando um cogumelo, uma obra e um monte de terra (solto ou compactado pela chuva) de fora em jogo (REQ-020, PRG-029; ampliado em 2026-10-19).
- Abrir o menu com ESC, mexer nas configurações e conferir que elas voltam ao reiniciar o Play (REQ-022, PRG-031).
- Definir o que o protótipo precisa provar para ser considerado viável (critérios de REQ-001).

## Decisões necessárias

- Carregadora com os insumos (REQ-155, GD-054): jogar e confirmar os locais cobertos (cozinha e área de terra fofa), a carga limitada ao pedido e a devolução da sobra.
- Cozinheira em várias estações (REQ-154, GD-053): aprovar jogando o grupo travado com 2 areias e 2 águas por viagem, o alcance de 8 células, a parada das outras panelas quando a primeira fica pronta e a comum com 1 nutriente.
- Conversões com rendimento 5 e areia na forja (REQ-153, GD-052): aprovar jogando a linha FORJA: CONVERTER (exclui o equipamento escolhido), o tempo igual ao da forja, a pedra entrando sem esperar falta e os ícones de pedra e areia na bigorna (arte provisória).
- Melhorias globais da rainha (REQ-152, GD-051): aprovar jogando os custos (6/30/120/500/1300), os nomes das linhas, a quebra só de bloco, o ataque sem o clique do Dedo e os ícones genéricos (arte provisória).
- Conversões da fundição (REQ-151, GD-050): aprovar jogando a linha FUNDIÇÃO: CONVERTER, a terra solta como a terra das receitas e o ícone de pedra tingido na boca do forno (arte provisória).
- Produção da forja e da fundição (REQ-150, GD-049): aprovar jogando a aba PRODUÇÃO (painel alargado para 1652 px), a forja com tipo escolhido parar quando ninguém precisa e o armazém está cheio, e a fundição com metal escolhido não abastecer a sala pelo depósito de minério.

- Corpos de formiga (REQ-141, GD-043): aprovar jogando os 4 s da rainha comendo e o alcance de 6 células.
- Bicho-pau (REQ-127, GD-041): jogar a travessia (F6) e aprovar ou ajustar as escolhas do agente: chance de 5% de ir à pata da garra, 2 a 5 mordidas por ponto, 60 células de corpo, alcance à frente 6; aprovar o corpo de serapilheira deitado.
- Fundidora, ferreira, fornos e bigornas (REQ-114, GD-036): números do [documento 51](../Docs/01_Design/51_Fundidora_ferreira_fornos_e_bigornas.md) a ajustar jogando; decisões de desenho todas tomadas em 2026-12-05.
- Obras e reparo (REQ-093): aprovar os 8 s de água até desfazer a obra, só a obra acima do solo original sofrer, 1 grão de areia por bloco, o reparo valer também para a rachadura dos golpes, a seção Construção e o dano continuar fora do save (ao carregar, as obras voltam inteiras).
- Aproveitamento dos blocos (REQ-092): aprovar as câmaras de entrada OQ, OL e BL (2 N, sem efeito próprio),  o agrupamento dos materiais, o que sempre rende (planta, entulho, cogumelo luminoso, terra da pilha de obra), o passo de −6 pontos por nível, níveis, custos e requisitos das linhas e a árvore radial maior (anel 1 com raio 540); dizer se a terra despejada que volta a ser cavada também deve perder.
- Soldado e cuspideira (REQ-091): aprovar valores e custos das linhas, das câmaras GS, GK, SPT, KPT e dos ovos VS e VK, a área de 120 células por vigia, as cores dos postos e dos números de dano, e a árvore radial maior (anel 1 com raio 500).
- Ovos e vagas (REQ-082, GD-019): aprovar os valores assumidos (ovo −6%/nível, vagas +5%/célula e −4% de espaço por nível) e decidir se lixeira e fazendeira ganham ovo mais barato (soldado e cuspideira ganharam VS e VK com o REQ-091); dizer se os buracos dos grupos também devem sumir com os nós escondidos.
- Tela Evolução radial (REQ-085): aprovar a ordem dos ramos, as medidas dos anéis, a amplitude do idle e a cor das ligações discretas.
- Árvore com rolagem (REQ-098): confirmar o zoom de leitura (0,8) e a regra da fronteira na abertura.
- Aparência da árvore (REQ-099): ver no jogo os túneis orgânicos sem contorno (só a cor do ramo) e o serpentear.
- Caminho aceso (REQ-101): ver no jogo a força do aceso e a Câmara real acesa em terra neutra.
- Começo (REQ-103, REQ-105): dizer se ~8 a 9 min de 6 para 10 formigas com o Dedo é o ritmo desejado (sem o Dedo a chuva chega antes das 10) e ver no jogo cuidadoras e jardineiras do automático com as salas pintadas.
- Divisão do trabalho (REQ-106): jogar o save e ver se as operárias se espalham bem e se as paredes marcadas são fortificadas; aprovar a ordem de desempate e a regra de quem está cuidando de uma sala não sair para equilibrar.
- Fortificação (REQ-104): jogar com chuva forte e aprovar o fator 3 da terra batida e os custos e níveis das câmaras FT, FP e FM; conferir no jogo o pincel por material; definir contra o que a resistência das placas cresce por minério (hoje a chuva já não amolece pedra nem placa e os cupins não danificam paredes).
- Lixeira e fazendeira (REQ-102): jogar e aprovar valores e custos das linhas novas; dizer se o W0 continua esperando o primeiro ataque e se o nó Z1 antigo sai do código.
- Corpos de cupim (REQ-086): aprovar a distância do pouso às entradas (24 células), o tamanho do corpo deitado (3 × 2 células) e o corpo inteiro também na área de folhas em água.
- Cuidadora (REQ-087): aprovar custos e níveis das linhas NCR, NQC, NOV e NAL, a comum também cobrindo 1 cria e o ovo ser só da cuidadora quando houver uma.
- Jardineira (REQ-089): aprovar valores e custos das linhas JNR, JPL, JQC, JAG e JQO, a árvore radial maior e confirmar que "fazenda" era a sala de nutrientes.
- Sala de folhas (REQ-090): aprovar capacidades e ritmo da lixeira (a ordem da planta foi decidida: depósito primeiro, depois repartida pelo preenchimento).
- Tela Evolução (REQ-084): aprovar o dourado do nó completo.
- Escavadora (REQ-083, GD-020): aprovar os valores assumidos (Pá −5%/nível, Carga de terra 6 → 11, Quebra de rocha 60 N, Britador −8%/nível) e a carregadora começando com 5 de terra; dizer se a Escavação larga entra depois.
- Coleta da superfície (REQ-081, GD-018): confirmar que a água de dentro do formigueiro segue automática e se a areia da fazenda e o reboco das salas devem receber o bloco direto da escavação.

- Ritmo das evoluções (REQ-077, GD-015, PRG-083): calibrar curva, custos e ovo depois de medir um save novo; efeito dos marcos visíveis nos níveis 5, 10 e 25 ([documento 47](../Docs/01_Design/47_Ritmo_das_evolucoes_formigas_e_nutrientes.md)).
- Árvore experimental (REQ-079, GD-017), branch `experimento/arvore-habilidades`: jogar a partida nova e aprovar o catálogo de salas e os custos; conferir os tetos da operária propostos pelo agente, inclusive a carga abaixo das especialistas ([documento 49](../Docs/01_Design/49_Arvore_experimental_grupos_e_habilidades_novas.md)).
- Árvore de evolução em níveis (REQ-073, GD-014): limite do nível 5, ordem das colunas, aprovação dos custos e efeitos dos nós de Minérios e Forja ([documento 46](../Docs/01_Design/46_Arvore_de_evolucao_em_niveis_e_tuneis.md)).
- Blocos em porcentagem (REQ-072): lugar da melhoria de tamanho nas árvores de melhoria (árvore incompleta, a trabalhar no futuro pelo desenvolvedor) e quais depósitos a ganham; avaliação da arte da rachadura (ART-030).
- Minérios e forja (REQ-071, GD-013): aprovar os números do documento 45 e a transformação automática da fundição e da forja; fruto da fruteira; uso das roupas; custos dos nós da árvore (PRG-081).
- Uso da serapilheira e do néctar (REQ-070): adiado pelo desenvolvedor em 2026-10-23; hoje os insumos só se acumulam.
- Exterior (REQ-070, GD-012): aprovar os biomas, insumos e usos do documento 44; escolher os biomas da demo e o lado de cada um; definir a forma da entrada secundária e a recompensa do ninho de cupins.
- Gigantes de cenário (REQ-069): aprovar o kit do graveto e decidir se cogumelos, tufos, folhas secas, grama, trevos, flores e pedras grandes seguem o mesmo caminho.
- Escala da arte (REQ-068): adotar ou não os 8 texels por célula e o contorno preto do experimento (ART-024).
- Fazenda de pulgões (REQ-061, GD-011): valores e custos assumidos.
- Carregadora (REQ-059, KI-057): se deve levar vários nutrientes e crias por viagem, quantas águas por viagem (hoje 4, como a planta) e se encher o depósito de água deve mesmo vir antes de entregar aos canteiros.
- Cuspideira e lixeira (GD-009): custos de K0 (260) e W0 (160), alcance, dano e ritmo do cuspe, vida e custo de cria, se ganham galerias próprias e se a lixeira acelera a área de resíduos.
- Sala construída (REQ-058): se a sala pronta deve dar algum bônus no futuro (hoje só visual).
- Refação do cenário em pixel art limpo (REQ-060, ART-021): quando executar, em que ordem as famílias, se o refinamento de REQ-054 já passa por este fluxo e se formigas, crias, pulgão e cupim entram no escopo.
- Direção de arte (REQ-047): regras e D1 a D5 decididas em 2026-10-21 ([documento 40](../Docs/02_World_Art_UI/40_Direcao_de_arte_unificada_e_terreno_iluminado.md)); paleta mestra de 32 cores aprovada (etapa 0, ART-013); zoom até 32 px por célula e UI com escala própria decididos em 2026-10-21 (D7, etapa 11 descartada); falta a nova estratégia dos elementos de cenário (etapa 10).
- Limite de pintura: valores de base por ambiente, máximo de 2 salas e custo/teto da T+3 e o que fazer com saves já acima do limite (hoje ficam como estão e bloqueiam o pincel) (REQ-046, KI-043).
- Escavação de blocos grandes marcados: manter só a fronteira como frente de trabalho ou deixar as escavadoras abrirem mais frentes (KI-055, PRG-002).
- Área de resíduos: tempos de conversão, custo/anel do R2, se a terra deve ir à área antes do depósito de construção (hoje só a que iria ao despejo) e configuração por região (KI-037) (REQ-045, KI-042, KI-045).
- Árvore da rainha: o que fazer com os 15 nós sem sistema no jogo (EM BREVE) e se a árvore do formigueiro entra no protótipo; a jardineira (J0) não tem tarefa até existir o cultivo de fungo (REQ-018, KI-014)
- Tamanho do mundo (960x520) e zoom máximo aberto preso ao enquadramento inicial estão bons? (REQ-003)
- Regras da chuva: quando chove (manual × ciclo automático), compactação permanente ou temporária, se a chuva leve afeta areia despejada e o compactado (GD-002)
- Regras da água: valores de X e Y, se as formigas devem evitar a água (GD-003); conferir se a superfície inunda com chuva forte agora que a água só some no formigueiro (KI-009)
- Regras da rainha: o que ela faz sem sala, se formigas novas nascem nela, arte própria e se pintar a sala deveria já marcar para cavar (GD-004)
- Regras das plantas e nutrientes: valor de X (60 s por passo de crescimento), forma das plantas vinda dos sprites (touceira de ~300 a 420 pedaços), reinício da planta só quando não sobra nada para colher, densidade, jardineira escolhendo a planta sozinha e crescimento mínimo para colher, preço das formigas em nutrientes (GD-005)
- O loop do protótipo (marcar pixels para cavar; jardineiras colhem plantas sozinhas; nutrientes compram formigas) é o desejado? (GD-001)
- Se o experimento 16x16 e o mapa dobrado vão para a `main` e se formigas e cenário serão redesenhados a 16 px por célula (REQ-024). O mapa dobrado custa ~415 MB a mais e ~1,6x no tempo da colônia com 200 formigas cavando (KI-016); a arte 16x16 não pesa na simulação.
- Opções da tela de configurações e pausa ao abrir o menu (REQ-022); eventos, origem dos arquivos e música para SFX e VFX (REQ-023).
- Depósitos: areia e rocha ficam fora do depósito de construção? (REQ-036, KI-021)
- Formiga emprestada ao trabalho da comum mantém velocidade, carga, vida e ritmos do próprio papel e continua contada no papel dela no painel; confirmar (REQ-037).
- Juice (REQ-034): paleta de feedback e aprovação visual, opção separada para tremor de câmera, quais marcos ganham momento próprio e como REQ-023 e REQ-034 se dividem (a parte de VFX de REQ-023 é coberta por REQ-034).
- Ataques de cupins: balanceamento, crescimento do teto de cupins por ataque (hoje +5 pontos, até 100%), se a rainha pode ser atacada e se a área de resíduos vira compra (R0) (REQ-029, GD-007, KI-018).
- Melhorias incrementais (GD-008, REQ-039): níveis repetíveis e valores aprovados em 2026-10-19; falta decidir se a profundidade dá bônus direto, os requisitos cruzados novos em nós que já existem e como a tela Evolução comporta ~100 nós (arrastar/zoom).
- Descrição, plataformas-alvo e marco atual do jogo.
- Substituir a cena de template `Assets/Scenes/SampleScene.unity` e mover `Assets/Settings` para `Assets/Project`? (não feito: quebraria referências; fica como tarefa separada).

## Limitações da avaliação

- Input real e HUD não foram usados por uma pessoa; desempenho medido só no editor.
