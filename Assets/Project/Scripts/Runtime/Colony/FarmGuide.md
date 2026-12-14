# Guia — Fazenda de pulgões, fazendeira e depósitos de areia e de cogumelos

Pedido do desenvolvedor em 2026-10-22. Código em `Colony/AntColony.Farm.cs` (baias prontas, nascimento, ordenha, fazendeira, cogumelo e pulgão preto), `Colony/AntColony.Stalls.cs` (obra das baias, REQ-196 etapa 3) e `Colony/Aphid.cs` (o pulgão); a camada pintada em `World/PixelGrid.cs` (`SetFarmRoom`, `IsFarmRoom`); os itens e os depósitos de areia e de cogumelos em `World/PixelGrid.Storage.cs` (`StorageKind.Sand`, `StorageKind.Mushroom`, `StoredItems.Sand`, `StoredItems.Mushroom`). Números em `ColonySettings` (seção "Fazenda de pulgões"). Testes: `Tests/EditMode/FarmTests.cs` (montam as baias prontas por `FarmTests.BuildStalls`), `Tests/EditMode/StallTests.cs` (obra das baias) e o teste do cogumelo em `GlowMushroomTests.cs`.

## Decisões do desenvolvedor (2026-10-22)

- **Origem:** a fazenda cria os pulgões sozinha, um por vez, até o limite.
- **Campo de areia e água:** comida e bebida. Cada pulgão tem uma baia com um cocho de areia e um de água lado a lado; a fazendeira os enche.
- **Cogumelo luminoso:** insumo do pincel. A ordenha às vezes rende um cogumelo, guardado como item; o pincel Cogumelo luminoso passou a gastar esse cogumelo, que é permanente. Sem a fabricação (nenhum pulgão e nenhum cogumelo guardado ou solto, `MushroomFromSoil`), a marca usa terra comum e o cogumelo de terra some 60 s depois de encaixado; ao surgir o primeiro pulgão ou cogumelo, as marcas pendentes voltam a esperar o cogumelo dos pulgões.
- **Pulgão preto:** inimigo até morrer.
- **Depósitos:** um de areia e um de cogumelos, separados do depósito de construção (resposta do desenvolvedor no mesmo dia, depois da primeira entrega, que guardava o cogumelo no depósito de construção).

## O que o jogador vê

- **Pincel Fazenda de pulgões** (menu Colônia → Ambientes, último antes de DEPÓSITO; índice 12 de `AntFarmGame.BrushLabels`). Apagado e sem clique até comprar a câmara **A0** em Evolução (`AntFarmGame.IsBrushUnlocked`, `AntColony.FarmUnlocked`). Pinta como as outras salas: só no formigueiro, nunca sobre outra sala ou depósito. Limite de área `ColonySettings.FarmRoomCells` (120) + **A+3** (`PaintRoom.Farm`).
- **Pincel Depósito de areia** (submenu DEPÓSITO, 4º; índice 13). Liberado pela câmara **DS** da Evolução (nível 1, ramo Depósito, depois do depósito de terra **DC**, custo 6; pedido do desenvolvedor em 2026-12-05: a areia existe no mapa desde o início). O DS abre a câmara **TA** (sala que transforma terra em areia e água). Limite de área próprio, o mesmo dos outros depósitos + D+3 (`PaintRoom.SandStore`).
- **Pincel Depósito de cogumelos** (submenu DEPÓSITO, 5º; índice 14). Livre desde o início (nó **D7**, inicial). Limite de área próprio, como os outros depósitos (`PaintRoom.MushroomStore`).
- **Fazendeira** (`AntRole.Farmer`, nó **Z0** no ramo da jardineira): só pode ser comprada com a fazenda (A0). Arte em `Art/Ants/Fazendeira/` (rampa marrom 9-10-11 da paleta mestra, mesmos masters das outras classes).
- Pulgões desenhados com `Art/Aphids` (`AntSwarmView.RenderAphids`); o pulgão preto com a mesma arte, tingida (**Black Aphid Color**), entre os cupins.

## Baias (construídas desde o REQ-196, etapa 3)

Posto de trabalho da fazenda, no molde do berço ([AntFarmGuide](../AntFarm/AntFarmGuide.md), "Berçário") e da carteira ([SchoolGuide](SchoolGuide.md), "Carteiras"); decisões no [documento 53](../../../../../Docs/01_Design/53_Postos_de_trabalho_bercario_escola_e_fazenda.md) (opção A). Até 2026-12-12 a baia surgia sozinha de cada trecho reto de 4 células de chão.

- **Lugares.** 1 baia 3 × 2 a cada `AntColony.CellsPerStall` (12) células de vão da fazenda, cortada por `CutRoomSites` com a marca `FarmRoomKind` (`(StorageKind)202`, não é depósito; `IsRoomVao` lê `IsFarmRoom`). O lugar precisa das 6 células e da de cima livres: a sala precisa de 3 linhas de vão. Relidas quando a pintura ou o terreno mudam (`CollectStallSites`); a pronta fica enquanto as 6 células forem vão (`StructureStands`). Removida, a obra entregue volta ao chão e o que estava nos cochos vira item solto.
- **Arrumação.** Fileira de baixo: **cocho de areia** no canto esquerdo (`AphidStall.SandTrough`, k = 3) e **cocho de água** no direito (`WaterTrough`, k = 5); fileira de cima: o **lugar do pulgão** no meio (a boca). `Aphid.Stall` continua sendo o índice do cocho de areia (`WaterTroughOffset` = 2, `AphidCell` = boca).
- **Obra.** 1 areia e depois 1 água (`AphidStall.SandCost`, `WaterCost`). A comum e a fazendeira constroem pela seção **Fazenda de pulgões** (`WorkSection.Farm`): `TryStartStallWork`, na ordem fixa da comum depois das camas e, na fazendeira, depois de encher os cochos e antes de ordenhar. Um item por vez em cada baia e várias baias ao mesmo tempo; a sem dona mais adiantada e, no empate, a mais perto (`StallScore`). Areia e água guardadas ou soltas (`StoreUse.FarmStall`, `StallItemField`); a areia recém-cavada vai à obra antes do depósito ou do despejo (`TryStartStallFresh`, em `TryRouteSoil`) e a areia do monte de fora também serve (`AddPileSources`). Sem água guardada nem solta, a obra chama a **água do mapa** (`_stallMapWater` entra em `MapWaterWanted`; `TryStartStallWater` reserva a baia, busca o bloco como quem rega os canteiros com `Ant.StallWaterJob` e `TakeWater` a manda para a baia com a água na boca). Estado `AntState.TendingStall`.
- **Posto obrigatório.** Só a baia pronta entra nas baias da fazenda (`CollectStalls` lê `_stallSites`, guarda chão, paredes e teto em `_farmSurface` e solta o pulgão cuja baia sumiu). Sem baia pronta não há baia livre: nenhum pulgão nasce, come nem é ordenhado (`FarmNeedsStall`: dica da sala e aviso). Vagas = as baias prontas (`AphidCap` = `StallCount`; pedido do desenvolvedor em 2026-12-14: antes o limite era 2 + ARB, e as baias além dele ficavam vazias).
- **Pulgão sem baia** não come nem produz até ganhar outra livre (`NearestFreeStall`, a mais perto dele). A releitura também guarda chão, paredes e teto da fazenda (`_farmSurface`, `IsFarmSurface`: caminhável e encostado em algo sólido), por onde os pulgões passeiam.
- **Desenho.** `WorkshopView.DrawStall`: quadro 15 da folha das oficinas (REQ-197, [Art/Workshop/README.md](../../../Art/Workshop/README.md)), cerca de palha com o lugar do pulgão aberto e os cochos de miolo transparente (o que está guardado neles aparece por trás); em obra, ícones de areia e de água.

## Passeio e comida

Pedido do desenvolvedor em 2026-10-22: o pulgão passeia pela fazenda e só vai aos cochos para comer (`UpdateAphid`).

- **Passeio** (`StrollAphid`): sorteia uma célula de `_farmSurface` (chão, parede ou teto), anda até ela a **Aphid Speed** (4 células/s) sem sair da fazenda (`StepAphid`, que prefere passos encostados em algo sólido: sobe pela parede em vez de cortar pelo fundo do túnel; o desenho gira o sprite de lado na parede e usa o de cima no fundo, como nas formigas), para de um terço a 100% de **Aphid Rest Seconds** (4 s) e sorteia outra. Passeia também enquanto é ordenhado: a fazendeira o acompanha.
- **Fora da fazenda** (KI-106, relato de 2026-12-11: a sala apagada e pintada em outro lugar deixava os pulgões parados na superfície, porque o passo do passeio só aceita célula da fazenda): o pulgão volta andando pelo campo das baias (`_farmField`, como as formigas), sem comer nem produzir no caminho. Sem baia com pulgão na fazenda (campo parado) ou sem caminho, espera onde está.
- **Fome** (`Aphid.Fed`): com fome e os dois cochos cheios, vai até o lugar dele na baia (a boca, em cima dos cochos), fica **Aphid Eat Seconds** (2 s) comendo e esvazia os dois cochos (`Eat`). Alimentado, volta a passear. A ordenha o deixa com fome de novo e começa a **digestão** (`Aphid.DigestTimer`, 2026-12-14): por **Aphid Digest Seconds** (10 s) × **ARB** (Digestão, −8% por nível: ~4,2 s com a linha toda) ele não come, mesmo com os cochos cheios, e a fazendeira o deixa por último (`CanMilk`). A fome vai para o save (versão 26); a digestão não (recomeça zerada).

Nas células das baias prontas (`_stallCells`, as 6) só fica preso o item certo (`IsFarmHeld`): areia no cocho de areia e água no de água. Qualquer outro item ali (areia no cocho de água, item no lugar do pulgão ou no meio da fileira de baixo) é item solto e as formigas o levam embora; antes de 2026-12-11 ele tampava o cocho para sempre e o pulgão nunca comia (KI-107). As baias não recebem o que a ordenha solta.

## Nascimento

Com baia pronta livre (`CanBreedAphid`), o relógio conta **Aphid Breed Seconds** (60 s; **A1** corta pela metade; **ANH** −8% por nível, REQ-102) e o pulgão nasce na primeira baia livre. Limite = baias prontas (desde 2026-12-14; mais pulgões = sala maior, pela área **A+3**/linha de área da fazenda). O `_aphidBaseCap` e o +1 pulgão da ARB saíram.

## Produção

A cada passo, para cada pulgão com baia (`UpdateAphid`), onde ele estiver:

- **Ordenha:** com a fazendeira ao lado (`TendingAphid`, `Ant.Interacting`) e **o pulgão alimentado**, o relógio corre em tempo normal (o nó Z1, ordenha ×1,5, saiu em 2026-12-03; quem acelera a ordenha é a linha **ZOR**). Ao chegar a **Aphid Milk Seconds** (20 s) × `Effects.MilkTime` (**A+2** e **ZOR**, −5% por nível cada), o pulgão fica com fome e solta **Milk Sand** (2) areias, **Milk Leaves** (1) folha e **Milk Water** (2) águas, e com **Milk Mushroom Chance** (25%, +5 pontos por etapa da **ZCG**; sorteio próprio `FarmRng`) um cogumelo luminoso.
- **Sem ordenha:** a cada **Aphid Drip Seconds** (40 s) solta 1 água, sem comer nada.
- Tudo sai como **item guardado** nas células livres e caminháveis da fazenda mais perto do pulgão (`FindFarmSpots`, busca pela fazenda de até 800 células). Sem lugar para todos os itens da colheita, nenhum sai e o pulgão espera.
- **Só sai o que tem onde ficar** (KI-105, pedido do desenvolvedor em 2026-12-11; `FarmOutputRoom`): com o depósito do tipo aberto (`StockOpen`), cada tipo (areia, folha, água, cogumelo) sai até as vagas livres do depósito, menos as formigas já levando para ele e menos os itens do tipo largados fora dele (fora dos cochos); sem depósito, o lugar é o chão da fazenda (o limite acima). O que não cabe não é produzido: a gota espera vaga (o relógio fica pronto) e a ordenha solta só o que cabe (o cogumelo que não cabe se perde); se nada da colheita cabe, o pulgão espera alimentado.

Destino do que sai (regra dos itens soltos, ver [StorageGuide](StorageGuide.md)):

| Item | Com depósito do tipo | Sem ele |
|---|---|---|
| Areia | Depósito de areia | Fica na fazenda (vira comida dos cochos); fora da fazenda, despejo |
| Folha | Depósito de alimentos | Canteiros que esperam planta; senão fica |
| Água | Depósito de água | Canteiros que esperam água; senão fica (a fazendeira também a usa nos cochos) |
| Cogumelo | Depósito de cogumelos (com vaga) | Fica onde está; o pincel o busca ali (nunca vai ao depósito de construção nem ao despejo). Com a rainha ligada na lista do cogumelo (aba Destinos, desligada por padrão), vira nutriente dela: 15 por cogumelo |

## Fazendeira

Tudo pela seção **Fazenda de pulgões** (`WorkSection.Farm`, aba Trabalho; parada, quem ordenha sai na hora e a fazendeira faz o trabalho da comum). Ordem do papel (`TryFarmWork`, em `TryTaskWork` logo depois da lixeira): (1) **encher cocho vazio** (`TryStartTroughFill`: areia antes de água; reserva o cocho mais perto sem dona, vai pegar o item em `TakingStored` com `StoreUse.FarmSand`/`FarmWater` pelos campos `_farmSandField`/`_farmWaterField` — qualquer areia ou água guardada ou solta fora dos cochos e da conversão dos resíduos — e leva em `FeedingAphid`); (2) **ordenhar** um pulgão sem fazendeira (`TryStartAphidCare`, primeiro os alimentados ou de cochos cheios (`CanMilk`), depois o mais perto; `TendingAphid` com `Ant.EggId` = id do pulgão; ela segue o pulgão pelo passeio). Entre os dois, (1b) **construir baia** (`TryStartStallWork`, ver "Baias"). Ela larga a ordenha quando o pulgão dela está com fome, tem cocho vazio e há item que ninguém foi buscar, e quando o sino toca. Sem trabalho, faz o da comum (segunda função); `RoleWorkWaiting` a devolve ao papel quando a fazenda volta a ter trabalho (`FarmWorkWaiting`). Velocidade 22 (como a jardineira) × **Z+1** × **ZVL** (+5% por nível, REQ-102); custo de cria 24; peso no automático 5.

Contas do passo: `ResetFarmCounts` (cochos vazios, fazendeira de cada pulgão) e `CountFarm` (quem enche cada tipo, cochos com dona, quem leva cogumelo). Nada disso vai para o save: ao carregar, as fazendeiras voltam ociosas (`RestoreState` zera `FeedingAphid` e `TendingAphid`, com `FarmItem` e `EggId`; a areia na mão segue como carga comum). Até 2026-12-07 esses dois estados voltavam do save sem o item, e a fazendeira ficava parada ao lado do cocho para sempre (KI-092, REQ-158).

## Cogumelo luminoso

A marca do pincel continua sendo uma marca de obra do tipo cogumelo, mas fica fora da obra de terra: `BuildConstructionFields` põe as marcas de cogumelo num campo próprio (`_mushroomSiteField`) e a ordem de profundidade de uma não segura a outra. A comum (ou quem faz o trabalho dela) com marca esperando e cogumelo ao alcance vai buscá-lo (`TryStartMushroomWork`, seção Construção, `StoreUse.Mushroom`), sobe ao campo das marcas (`UpdateHaulingMushroom`) e o encaixa (`TryStartPlace`/`FinishPlace` só casam cogumelo com marca de cogumelo). O cogumelo vem do depósito de cogumelos (`StorageKind.Mushroom`) ou de onde a ordenha o deixou. Sem marca, ele volta ao depósito de cogumelos ou fica no chão (`ReturnMushroom`); nunca vai ao despejo. Na mão, ele vai sozinho (`FitsLoad`).

**Como nutriente (2026-12-09).** Com `RouteTarget.MushroomQueen` ligado na aba Destinos (começa desligado), quem busca nutriente pega o cogumelo guardado ou solto (`TryStartMushroomFeed`, depois de `TryStartFetch`) e, sem marca do pincel ao alcance, leva à rainha (`DeliverMushroomToQueen`): `MushroomNutrientValue` (15) nutrientes por cogumelo, com os bônus do nutriente comum, som do nutriente melhor e o "+N" do HUD (`QueenNutrientsCredited`). Ligado, o cogumelo sem marca vai à rainha em vez de voltar ao depósito. Ver [StorageGuide](StorageGuide.md), "Destinos dos recursos".

## Depósitos de areia e de cogumelos

**Cogumelos** (`StorageKind.Mushroom`, 6): o cogumelo solto (fora do depósito dele) só é item solto com o depósito de cogumelos pintado e com vaga (`IsFarmHeld`); aí as formigas o levam para lá. Sem isso, fica onde está, à espera de uma marca do pincel.

**Areia** (`StorageKind.Sand`, 5): areia cavada (`StartDelivery`, com o depósito pintado; com ele, a mão não mistura areia com terra), areia solta da fazenda e a que a área de resíduos solta no modo terra → areia e água vão para ele. Sem ele, a areia vai ao despejo como antes (a da fazenda fica lá).

## Cupins e o pulgão preto

- **Objetivo novo** `RaidObjective.Aphids`, logo depois das crias: o campo dos cupins aponta para os pulgões saudáveis (`CollectAphidSources`). Em qualquer objetivo, o cupim com pulgão ao alcance da mordida (e sem formiga ao alcance) o morde.
- **A mordida deixa o pulgão preto** (`CorruptAphid`): ele sai da fazenda e vira um `Termite` com `Aphid = true`, vida **Black Aphid Health** (12), dano **Black Aphid Damage** (1,5 por mordida, a cada Attack Seconds) e velocidade **Black Aphid Speed** (8). Usa o combate dos cupins: as formigas o caçam (dentro do formigueiro, todas), as cuspideiras cospem nele, ele conta no alerta e nas marcas vermelhas.
- **Comportamento** (`UpdateBlackAphid`): morde a formiga (ou a rainha) ao alcance; senão anda até a formiga mais perto a até 16 células; senão vaga. Não segue o objetivo, não vai embora na saída do ataque e a chuva forte não o mata. O ataque só termina quando ele morre. Morto, deixa 1 folha e 1 resto (`AphidsKilled`).

## Save (versões 24, 26 e 60)

Fazenda no bit 5 do bloco `NurseryRoom`; pulgões saudáveis (célula) e o relógio do próximo (`Aphids`, `AphidBreedTimer`); desde a 26, a fome de cada um (`AphidFed`, um bool por pulgão no fim; saves antigos voltam com todos com fome). Desde a 60, as baias (`StallRecord`: boca, areia e água entregues; `ExportStalls`/`RestoreStalls`). Save anterior à 60 (`GameSnapshot.LegacyStalls`): no primeiro corte, o lugar mais perto de cada pulgão volta pronto (`BuildLegacyStalls`) e os outros ficam em obra; sem lugar na sala (fazenda com menos de 3 linhas de vão), nada volta e o aviso "falta lugar para baia" aponta isso. Ao carregar, cada pulgão fica com a baia pronta livre mais perto dele. Depósitos de areia (5) e de cogumelos (6) e os itens areia e cogumelo cabem no formato da versão 17. O pulgão preto, como os cupins, não vai.

## Suposições do agente (reversíveis; ver `ColonySettings` e o catálogo)

Baia de 3 × 2 a cada 12 células de vão (1 areia e 1 água, decisão do desenvolvedor); pulgão a 4 células/s, pausa de até 4 s entre passeios e 2 s comendo; digestão de 10 s depois da ordenha (−8% por nível da ARB, 2026-12-14); nascimento a cada 60 s; água a cada 40 s; ordenha de 20 s com 2 areias, 1 folha, 2 águas e 25% de cogumelo; pulgão preto com 12 de vida, 1,5 de dano e 8 células/s. Custos: A0 150, A1 300, A+1 120, A+2 100, A+3 60, Z0 200, Z+1 100 (Z1, 260, removido em 2026-12-03). A fazenda fica no ramo Exterior da aba Formigueiro e a fazendeira no ramo da jardineira. Ícones provisórios (formiga para a fazenda, caixa para o depósito de areia). Ícone provisório do depósito de cogumelos: o cogumelo.

## Como estender

- Números: `ColonySettings` (Inspector do `AntFarmGame`). Bônus: `UpgradeEffects` (A0, A1, A+1, A+2, A+3, Z+1 e as linhas ARB, ANH, ZOR, ZVL e ZCG).
- Outro produto da ordenha: some em `Milk`/`DropFarmItems` e decida o destino em `IsFarmHeld`/`LooseHasDestination`.
- Outra classe que trabalhe na fazenda: `AntRoles.Farms`.
