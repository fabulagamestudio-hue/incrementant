# Tutorial guiado — guia

Como o tutorial funciona e como mexer nele. Onde estão os arquivos: [Runtime/README.md](../README.md) (pasta `Tutorial/`).

## Quando roda

- Quando o jogador escolhe **Jogar tutorial** no painel Nova colônia do menu principal (`AntFarmGame.TutorialRequested`, lido de `GameLaunch.ConsumeTutorial`; escolha pedida em 2026-12-10) e o mapa nasce no começo do tutorial (`AntFarmGame.TutorialStart`). **Pular tutorial** abre a colônia padrão sem tutorial. Não há marca de "já visto": a pergunta vem em todo Novo jogo.
- Não roda ao **continuar um save** (`AntFarmGame.StartedFromSave`) nem na **vitrine** do menu principal (`AntFarmGame.Showcase`).
- Abrir a cena `AntFarm` direto no Editor e dar Play começa uma colônia nova sem o tutorial (pedido de 2026-10-23); para testá-lo, entre pelo `MainMenu` e escolha Jogar tutorial.
- O progresso **não é salvo** (decisão de 2026-12-10): regenerar o mapa (R, ou "novo mapa" na tela de fim de jogo) ou carregar um save no meio (`AntFarmGame.Generation` mudou) encerra o tutorial; ele só volta no próximo Novo jogo. Ao fim, o jogador segue na mesma colônia.

## Começo do tutorial (REQ-182)

- Com Jogar tutorial, o primeiro mapa da partida nasce **sem formigueiro formado** (`AntFarmGame.TutorialStart`): `TerrainGenerator.Begin(grid, carveNest: false)` não cava o poço nem a câmara e não empilha os montes de terra; o ninho (`TerrainLayout.Nest`) é a célula logo acima da superfície da entrada. A rainha e `ColonySettings.TutorialAnts` operárias (6, decisão do desenvolvedor em 2026-12-10; eram 2) começam ali (`AntColony(..., initialAnts)`).
- Só vale no primeiro mapa procedural da partida (`Generation` 0, sem save): regenerar o mapa ou continuar um save dá a colônia padrão (poço, câmara, montes e `InitialAnts`). Pular tutorial também.
- **Rainha na superfície.** A região do formigueiro (`AntColony.BuildColonyRegion`, base das vagas de adulta, do berçário e do Dedo) parte da rainha, mas não entra no céu. Com ela fora do formigueiro e sem sala, a região parte das bocas de túnel que ela alcança (`AddReachableOpenings`: célula vazia na linha do solo original alcançada pelo campo de casa); antes ficava a da última vez, e no começo do tutorial ela era vazia. O Dedo conta como formigueiro as células do corpo da rainha (`AntColony.IsAnthillCell`, o mesmo 3x3 de `IsQueenAt`) e, enquanto não há túnel nenhum (região vazia), qualquer célula da superfície aonde ela chega: o primeiro buraco pode ser aberto em qualquer grama ao alcance dela; depois, só ao lado do formigueiro. No clique (`AntFarmGame.FingerClick`), um bloco sólido colado na rainha é quebrado, e não conta como clique nela (antes o chão embaixo dela tentava o ovo forçado e era recusado; relato do desenvolvedor em 2026-12-10).

## Roteiro (aprovado pelo desenvolvedor em 2026-12-10)

Boas-vindas (pop-up central, jogo pausado) → nove etapas (pop-up lateral, jogo correndo) → despedida (pop-up central). Cada etapa é um `TutorialStep`; a lógica fica em `TutorialProgress` (sem tela, testável), a apresentação em `TutorialDirector` (`Stages`, na mesma ordem).

| Etapa | Destaque | Avança quando |
|---|---|---|
| Dedo | Ferramenta → Dedo | O Dedo quebrou `FingerBlocks` (3) blocos desde o começo |
| Chicote | Ferramenta → Chicote | Um clique do chicote atingiu pelo menos uma formiga (`AntColony.WhipHits` subiu). Chicotada sem formiga não conta. Pedido do desenvolvedor em 2026-12-14 (REQ-222) |
| Função da rainha | Menu Colônia → Rainha → Ocupação → Operária (até 2026-12-12: painel da colônia → Trabalho → Comportamento da rainha; REQ-206) | `AntColony.QueenJob` deixou de ser `QueenJob.Nest`: a rainha, sem sala, ganha uma classe e trabalha (correção do desenvolvedor em 2026-12-10: antes a etapa pedia o tipo do próximo ovo, no menu Rainha). O pop-up fica à direita da tela, longe do submenu Rainha |
| Cavar | Ferramenta → Cavar | O jogador marcou alguma célula para cavar (`PixelGrid.MarkedCount` − `CollectMarkedCount`), sem esperar as formigas (pedido do desenvolvedor em 2026-12-14). Também passa se as células escavadas e alcançáveis cresceram `DigCells` (40), o que o Dedo abriu incluído |
| Ordem do trabalho | Menu Colônia → COLÔNIA → aba Trabalho → seta de subir da segunda linha (`Spot.WorkPriorityUp`, `ColonyPanel.SecondJobUpRect`) | A ordem da aba Trabalho (`WorkPolicy.JobOrder`) ficou diferente da ordem do começo do tutorial; TUDO ATIVO não mexe na ordem. Pedido do desenvolvedor em 2026-12-14 (REQ-223); logo depois de Cavar, para o jogador subir a Escavação, que fica perto do fim da ordem padrão |
| Sala de folhas | Ambientes → Resíduos → Folhas em nutrientes | Há célula vazia pintada de "Folhas em nutrientes" (`WasteMode.LeavesToNutrient`). Essa primeira sala já nasce pronta (decisão de 2026-12-10): o diretor chama `AntColony.MakeRoomReady` na primeira célula cavada dela (`TutorialProgress.TryGetLeafRoomCell`), tudo o que está dentro da área pintada é cavado na hora (menos a rocha-mãe) e o contorno dela (8 direções, fora da área) vira parede rebocada, inclusive o túnel que passava ali, para não sobrar parede dentro nem vão fora (pedido de 2026-12-11, `AntColony.ShapeReadyRoom`). Fica aberta só a entrada: as células vazias do contorno mais perto da saída do formigueiro (campo de saída), até `MaxEntranceWidth`. Vão pintado de outro ambiente no contorno não é fechado; formiga parada no contorno adia aquela célula para a varredura seguinte. A sala produz a 100%. Só essa sala; as outras seguem a regra normal (`BuiltRoomsGuide`) |
| Coletar grama | Ferramenta → Coletar | Há folha guardada na sala de folhas, ou já virou nutriente |
| Primeiro nutriente | Cartão Nutrientes | Sem espera (pedido do desenvolvedor em 2026-12-11): ao chegar à etapa, o diretor entrega 1 nutriente à rainha (`AntColony.GiveQueenNutrients`, com o "+1" dourado) e a etapa passa na mesma rodada, sem o pop-up aparecer. A condição continua `AntColony.TotalNutrients` subiu |
| Sala da rainha | Ambientes → Sala da rainha | Há célula vazia pintada de Sala da rainha. O texto explica os ovos (a rainha volta a Botar ovos, custo em nutrientes, berçário comprado na Evolução, ovo → larva → pupa → adulta). Ficou no lugar do berçário em 2026-12-10, porque o pincel Berçário só libera com o nó BE da Evolução e a Sala da rainha já vem liberada; sem berçário não há ovo, então a etapa não espera o primeiro ovo |

- **Decisões:** o tour antigo da interface saiu de vez; a etapa da Sala de nutrientes saiu em 2026-12-10 (a sala é travada na árvore de evolução no começo) e a do berçário também (pincel travado), e a Sala da rainha passou a explicar os ovos; a despedida manda comprar o Berçário e voltar a rainha para Botar ovos.
- **Avanço.** Só pela ação; o relógio nunca avança uma etapa. `Refresh` (4 vezes por segundo, tempo real) pula várias etapas de uma vez se o jogador se adiantou, e toca `SfxId.UiConfirm` quando a etapa muda.
- **Linha de estado.** Embaixo do texto: o progresso na etapa contada (Dedo).
- **Ver objetivo.** Botão do pop-up lateral: `AntFarmGame.FocusCell` (zoom atual) em `TutorialProgress.Objective`: logo abaixo da rainha no Dedo, no Chicote e na função da rainha; a grama mais perto do ninho na coleta; o centro da sala pedida quando já pintada; senão, logo abaixo do ninho. As salas e a grama são procuradas numa janela em volta do ninho (`ScanHalfWidth` 140, `ScanDepth` 140, `ScanAbove` 12).
- **Cupins, chuva e pausa.** O jogo pausa só nas boas-vindas. Os ataques ficam desligados (`AntColony.RaidsEnabled`) e o tempo fica seco até o fim: o diretor desliga o sorteio das chuvas (`AntFarmGame.AutomaticStorms`) e para a chuva em curso (`AntFarmGame.ClearWeather`); no fim (ou ao Pular) os dois valores anteriores voltam. A tecla C de depuração ainda troca o tempo.
- **Liberdade.** O pop-up lateral não tem fundo: HUD, menus e mapa seguem clicáveis. Só os pop-ups centrais travam o mundo (`AntFarmGame.InputLocked`) e fazem o `AntFarmHud` ignorar o ESC (`ModalOpen`). "Pular tutorial" (canto inferior direito) encerra a qualquer momento.
- **Câmera.** Na abertura: salta para a vista mais aberta e desce até a rainha (`AntFarmGame.FrameCellsFromOverview`). Depois, só com Ver objetivo.
- **Pop-up lateral.** Cartões do topo: embaixo do cartão, nunca sobre a coluna do menu Colônia (`ColonyMenuRight`). Menus: no meio da direita, para não cobrir os submenus. Altura calculada pelo texto.
- **Menu Colônia.** Fica recuado fora do tutorial (ver HudGuide); nas etapas que destacam Ferramenta, Ambientes ou COLÔNIA o HUD o mantém aberto (`HoldsColonyMenu`).
- **Destaque.** Moldura dourada pulsante (`HighlightFrame`, criada em código). Cada etapa tem um caminho de peças (`Stage.Path`, coluna Destaque acima: menu → submenu → botão da ferramenta, `AntFarmHud.Spot`) e a moldura vai na peça mais funda que está na tela: com o menu fechado, o botão do menu; aberto, o botão da ferramenta (pedido do desenvolvedor em 2026-12-10). O pop-up fica sempre no lugar do primeiro item do caminho, sem pular quando o submenu abre. A moldura some só com a tela de evolução aberta. O objeto `Tutorial` tem Canvas próprio (`overrideSorting`, ordem 500, montado pelo setup do HUD): moldura e pop-ups ficam acima do HUD, dos submenus e das outras telas, e abaixo só das dicas (1000).
- **Montagem.** Pop-ups e botões vêm do setup do HUD (`BuildTutorial` em `Editor/UI/AntFarmHudSetup.cs`: painéis `panel_moss` e `panel_plain`, botões verdes `button_action`). Ajustes à mão no objeto `Tutorial` se perdem ao remontar o HUD.
- **Textos.** Chaves `tutorial.*` em `LocalizationCatalog` (pt-BR e inglês); depois de mudar, rode **Incrementant/Setup/Configurar localização**. A fonte tem 16 px por letra: o texto lateral cabe em cerca de 34 letras por linha.

## Como estender

- Etapa nova: valor em `TutorialStep` (antes de `Done`), a condição em `TutorialProgress.IsComplete`, o objetivo em `Objective`, uma entrada em `TutorialDirector.Stages` na mesma posição e as chaves no catálogo. Peça do HUD nova: valor em `AntFarmHud.Spot` e o caso em `SpotRect`.

## O que evitar

- Não deixe o diretor nem o `TutorialProgress` mexerem na simulação além da pausa das boas-vindas, dos ataques e da chuva, da sala de folhas pronta e do primeiro nutriente entregue.
- Não use o relógio para avançar uma etapa; não bloqueie cliques no pop-up lateral.

## Testes

`Tests/EditMode/TutorialProgressTests.cs` (nada avança sem o jogador; 3 blocos do Dedo abrem o Chicote, que só passa com formiga atingida; marcar a escavação abre a ordem do trabalho, que só passa com uma seta; cavar e pintar a sala de folhas levam à coleta, com o objetivo na grama; objetivo do Dedo embaixo da rainha) e `TutorialStartTests.cs` (mapa e colônia do começo).

## Pendências

- Falta o desenvolvedor jogar o tutorial inteiro com mouse. O agente percorreu em Play Mode (2026-12-10) as boas-vindas, o Dedo e o começo de Cavar simulando os cliques por código.
