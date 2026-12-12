# Guia — Cozinha, cozinheira e nutriente melhor

Pedido do desenvolvedor em 2026-12-05 (REQ-117): "criar a cozinha e a cozinheira, na mesma ideia da forja ou fundição". Decisões dele no mesmo dia: receita 1 areia + 1 água + 1 nutriente → 1 nutriente melhor, que vale 5 quando a rainha o come; o melhor volta ao depósito de nutrientes; a cozinha é um destino do nutriente na aba DESTINOS, com prioridade padrão (primeira); operárias comuns trabalham nela; câmara no nível da fazenda de pulgões (REQ-119).

Código: `Colony/AntColony.Kitchen.cs` (`Stove`, `StoveNeed`, estações, campos, trabalho, save). Camada do nutriente melhor: `World/PixelGrid.cs` (`IsRichNutrient`, `PutNutrient`, `RichNutrientCount`). Testes: `Tests/EditMode/KitchenTests.cs`.

## O que o jogador vê

- Pincel **Cozinha** no menu AMBIENTES, logo depois da Fazenda de pulgões (índice 36 de `AntFarmGame.BrushLabels`; `StorageKind.Kitchen`, `PaintRoom.Kitchen`), liberado pela câmara **CZ** da Evolução (coluna do Cultivo, nível 2 como a fazenda, custo 25, exige NU; adiantada do REQ-119 porque toda sala precisa de câmara). Pinta como a fundição: só no formigueiro, limite de área dos depósitos (150 células). Ícone provisório (`icons/nutrient`) e tinta laranja (`AntFarmView` → **Kitchen Color**): a sala construída não tem família própria no atlas (adiada pelo desenvolvedor em 2026-12-06).
- Na cozinha pintada aparecem **estações** (3 × 2 células soltas no vão, como as bigornas na forja), 1 a cada `CellsPerStove` (12) células de vão.
- Papel **Cozinheira** (`AntRole.Cook` = 12, `QueenJob.Cook` = 13, nó `QueenNode.C0`). Velocidade 22, cria 26 N (suposições). Não busca nutriente para a rainha. Compra-se na Evolução pelo nó **C0** (ver "Árvore").

## Árvore (REQ-119, 2026-12-06)

Escolhas do desenvolvedor em 2026-12-06: coluna própria **Cozinha** (`UpgradeDomain.Kitchen`, salão no nível 3), C0 no nível 3 com custo 45 e as cinco linhas propostas. Números e custos são suposições (documento 47). Tudo sai do C0, que exige a câmara CZ.

Ícone: C0 e os nós da coluna usam `icons/cook` (panela; escolha do desenvolvedor em 2026-12-06), por `UpgradeIcon` em `Editor/UI/AntFarmHudSetup.Evolution.cs` (nó da aba da rainha no domínio Cozinha). Os outros nós da rainha seguem o ícone do ramo (`QueenIcon`), e a cozinheira continua no ramo da jardineira no catálogo. Mudou o ícone: rode **Incrementant/Setup/Montar HUD da partida**.

| Linha | Efeito (`UpgradeEffects`) | Onde age |
|---|---|---|
| CVL, Passo da cozinheira (5 etapas de 2 níveis, níveis 3 a 5) | `CookSpeedRate`: +5% por nível, somado (1,5× com tudo) | `RoleSpeedFactor` |
| CMX, Colher ágil (5 etapas de 2 níveis, níveis 3 a 5) | `CookTime`: ×0,9 por etapa (12 s → ~7 s) | `TickStoves` (`CookDuration`) e a barra de progresso (`CookProgress`) |
| CTP, Tempero (5 etapas, níveis 3 a 5) | `DoubleMealChance`: +8 pontos por etapa (até 40%) | `TickStoves`: a panela rende 2 nutrientes melhores, que quem cozinhou leva juntos na boca (`NutrientLoad` = `RichLoad` = 2). Vale para quem cozinhar (cozinheira ou comum). |
| CEC, Receita econômica (3 etapas, níveis 4 e 5; exige CMX 2 completa) | `StoveKeepChance`: +10 pontos por etapa (até 30%) | `TickStoves`: a estação guarda a areia e a água e já pede só o nutriente |
| VC, Ovo da cozinheira (nível 3) | `EggCostFactor(Cook)`: −6% por nível | custo do ovo |

- Testes: `KitchenTests` (`CookNodes_SitInTheKitchenColumn…`, `SkillLines_FeedTheKitchenEffects`, `NimbleSpoon_CMX…`, `SeasoningAndThriftyRecipe…`, `CookStride_CVL…`) e `SkillEffectTests.EggCost_…` (VC).

## Arte (REQ-118, 2026-12-06)

Escolhas do desenvolvedor em 2026-12-06: brilho por emissão com bloom, chapéu de cozinheiro, sala do atlas para depois.

- **Estação:** desenhada pelo `WorkshopView` com os quadros 8 a 11 da folha `Art/Workshop/WorkshopStructures.png` (ver o README da pasta e o `WorkshopGuide`, "Desenho dos fornos e das bigornas"). Lugar em obra: o contorno tracejado com pedra, areia e água; pronta: vazia; com qualquer item da carga: panela cheia; com alguém mexendo (`Stove.Cooking`): 2 quadros de brasa e mistura borbulhando e o vapor (ícones 7 e 8) acima da boca, na cor **Steam Color**. A barra de progresso aparece com o cozimento começado (`Stove.Timer > 0`, `AntFarmGame.RenderProgressBars`) e fica parada quando quem mexia sai.
- **Nutriente melhor no chão:** sprite `Art/Ants/Item_RichNutrient` (8 × 8, gerado por `Art/Ants/Source~/rich_nutrient.py`), no `AntFarmView` → **Rich Nutrient Item Sprite**, logo depois do nutriente comum em `_ItemSprites`. O shader do terreno pulsa só esse sprite (`_PulseSprite`): brilha sem a luz do mapa, com emissão de 1 a **Rich Nutrient Emission** (2,5) em **Rich Nutrient Pulse Rate** (0,8) pulsos por segundo; o bloom faz o halo. Todos no mesmo ritmo.
- **Nutriente melhor na boca:** `AntSwarmView` → **Rich Nutrient Sprite** quando a formiga leva nutriente com `RichLoad > 0`; a cor vai de **Rich Nutrient Dim** ao branco no mesmo ritmo (sprite comum não tem HDR, então o pulso na boca é só de cor).
- **Cozinheira:** `Art/Ants/Cozinheira/` (6 + 6 quadros), a operária na rampa pão tostado (3, 4, 6) com chapéu de cozinheiro, gerada por `Art/Ants/Source~/role_recolor.py` e ligada por **Incrementant/Arte/Ligar arte das formigas por papel e dos cupins**.

## Como funciona

### Estação (`Stove`)

- **Lugares:** o mesmo corte das bigornas (`CollectRoomFronts`, `CutRoomSites`, `IsStructureSpot`), com folga também em relação a fornos e bigornas. Estação pronta é fixa (`StructureStands`); terreno caído nela a desfaz e devolve o que ela tinha (`RemoveStove`: pedras, areias, águas e, se havia, o nutriente). As 6 células não guardam item (`IsWorkshopStructureCell`).
- **Obra:** 3 pedras, 1 areia e 1 água, um por vez (`StoveNeed.BuildStone`/`BuildSand`/`BuildWater`). Conta na seção **Cozinha** (`WorkSection.Kitchen`, desde 2026-12-10; antes era a Construção), que também liga e limita a carga e o cozimento.
- **Carga:** 1 areia, 1 água e 1 nutriente comum. O pedido (`Stove.Need`) segue a ordem areia, água, nutriente, mas a estação pronta aceita qualquer insumo que ainda falte, fora de ordem (`StoveTakes`; pedido do desenvolvedor em 2026-12-09: com as estações do grupo em fases diferentes, a cozinheira levava só 1 areia e 1 água por viagem). Areia, pedra e água vêm guardadas ou soltas (`StoreUse.Stove`, campos `_stoveItemFields`, `TakesFarmItem`). O nutriente não é item: a formiga vai a ele pelo campo da cozinha (`_stoveNutrientField`, `FetchStoveNutrient`) com `Ant.FarmItem = StoveNutrient` e o leva na boca (`Ant.NutrientLoad`).
- **Cozimento:** carregada (`Need == Cook`), a estação só anda com alguém ao lado mexendo (`AntState.Cooking`, `Ant.Interacting`; como a forja): `CookSeconds` (12 s, suposição) × o ritmo da sala (`RoomRate`; a cozinha entrou em `Lining.Produces`). Pronto, a carga some e o nutriente melhor sai na boca de quem cozinhou (`StartRichDelivery`): segue a lista **Nutriente melhor** da aba DESTINOS (REQ-149; padrão: depósito de nutrientes, depois a rainha), independente da lista do comum; com a rainha também desligada nela, fica no chão ao lado.
- **Várias estações por vez** (pedido do desenvolvedor em 2026-12-07, regra "raio de alcance"): a cozinheira que mexe uma estação também faz cozinhar até `CookExtraStoves` (2) estações carregadas sem ninguém, a até `CookReach` (8) células da boca dela, as mais perto primeiro (`AssignStoveHelpers`, `Stove.Helper`). Elas brilham e enchem a barra (`Stove.Cooking`); a primeira panela que fica pronta manda a cozinheira entregar, e o tempo das outras fica parado até alguém voltar. Ninguém vai mexer numa estação já ajudada (`HelpedStove`). A operária comum continua com uma só. O corte põe as estações a 4 células, então o alcance cobre duas vizinhas de cada lado (suposição do agente).
- **Grupo travado** (pedido do desenvolvedor em 2026-12-07, depois de testar): ao pegar uma estação pronta para carregar, a cozinheira reserva ela e até `CookExtraStoves` (2) outras prontas que pedem carga, todas a até `CookReach` umas das outras (`FormStoveGroup`, `Ant.StoveGroup`, `Stove.Locked`). Ninguém mais leva item ou mexe nelas enquanto ela as carrega (`CountStoveGroup` refaz a reserva a cada passo; a comum que ia a uma delas desiste ao chegar). Ela segue com o grupo (`TryContinueStoveGroup`): busca o item que a estação do grupo mais perto pede; com todas carregadas (ou o que falta sem item ao alcance), solta o grupo e vai mexer numa delas, e as outras cozinham junto. Fazendo outra coisa (sino, ataque, comer, trabalho de comum), o grupo se solta.
- **Várias areias e águas por viagem** (mesmo pedido): pegando a primeira, a cozinheira pega mais do mesmo item a até 2 células, até uma por estação que ela trabalha (`CookStations` = 1 + `CookExtraStoves`, 3 hoje; pedido do desenvolvedor em 2026-12-09) e só quantas as estações do grupo ainda não têm (`TakeMoreStoveItems`, `GroupWanting`, `Ant.StoveLoad`; areia na pilha da mão, água na boca). Entrega uma por estação e segue com o resto (`PutIntoStove`, `NearestStoveWanting` prefere o grupo); sem estação pedindo, a água sobrando fica no chão e a areia segue a entrega de sempre.
- **Vários nutrientes por viagem** (mesmo pedido): a cozinheira pega o primeiro nutriente e mais os comuns a até 2 células dele, até uma por estação que ela trabalha (`CookStations`, 3 hoje; antes a carga de planta, 2) e só quantos as outras estações do grupo pedem (`TakeMoreStoveNutrients`, `GroupWanting`). Estação reservada por quem ainda vai buscar o nutriente (boca vazia, `StillFetchingNutrient`) conta como livre para quem já leva um (`StoveFreeFor`): sem isso, as comuns que saem atrás dos mesmos nutrientes reservavam todas as estações e a cozinheira nunca levava o segundo (visto em Play Mode em 2026-12-07). A que chega sem nutriente desiste; a que acha outro troca de estação. Entrega um por estação (`PutIntoStove` segue com o resto para `NearestStoveWanting`); sem estação pedindo, larga o que sobrou no chão. A comum continua com um.
- **Carregadora** (pedido do desenvolvedor em 2026-12-07): carrega as estações pelo próprio papel (areia, água e nutriente, não constrói nem cozinha), com carga cheia para as estações livres que pedem o mesmo item (`FreeStovesWanting`, `CarryCapacityOf`). Ver StorageGuide, "Carregadora: estoque primeiro".
- **Sobra:** sem estação pedindo, a areia, a água e o nutriente que sobraram voltam ao depósito do tipo; sem vaga, ficam no chão (`PutBackStoveItem`). Antes, a água e o nutriente ficavam no chão e a areia seguia a entrega de sempre.
- **Quem trabalha:** a cozinheira (`TryCookWork`: cozinhar, depois carregar e construir) e a operária comum, que faz o mesmo depois da obra das bigornas (`TryTaskWork`). A cozinheira emprestada como comum volta ao papel quando há trabalho (`StoveWorkWaiting`).
- **Automático da rainha:** 1 cozinheira com a cozinha pintada, depois 1 por estação pronta (`AutomaticNeed`).
- **Contadores:** `BuiltStoves`, `StovesBuilt` e `MealsCooked` (sessão), `CookProgress`, `Stoves`, `StoveAt`.

### Nutriente melhor

- Camada da grade por cima da do nutriente: `PutNutrient(x, y, rich)` põe; `SetNutrient(x, y, false)` tira os dois; material por cima destrói os dois. O tooltip do pincel e o HUD de depuração mostram as contas da cozinha.
- **Na boca:** `Ant.RichLoad` conta quantos dos `NutrientLoad` são melhores (`TakeNutrientNear`, `TakeMoreNutrients`); guardando, saem primeiro (`PutNutrientsNear`); caídos, continuam melhores (`DropNutrientLoad`, `DropNutrientNear(rich)`). Não vai para o save: quem carregava volta com nutriente comum.
- **Valor:** a rainha credita `RichNutrientValue` (5) vezes o nutriente comum, com os mesmos bônus (`CreditNutrient(rich)`), na entrega e quando ela come sozinha.
- **Nunca volta à cozinha** (`StoveCanTakeNutrient`).

### Destino Cozinha (REQ-116)

- `RouteTarget.Kitchen` (valor 5), primeiro da lista do nutriente por padrão: Cozinha → Depósito de nutrientes → Rainha. Save da versão 37 recebe a cozinha na frente, ligada.
- **Recebe** (`KitchenRouted`) com ela ligada e antes da rainha (ou a rainha desligada).
- **De onde tira:** nutriente comum fora do depósito sempre; do depósito também, a não ser que o depósito (ligado) venha antes dela (`KitchenTakesFromDepot`). Com o depósito na frente, ela só recebe o que sobra quando ele enche.
- **Reserva:** com a cozinha antes da rainha, um nutriente comum por estação pronta sem nutriente fica fora do campo da rainha (`KitchenNutrientReserve`, em `SplitNutrientSources`), para quem alimenta a rainha não levar o que a estação vai pedir.
- **SEM SALA** na aba enquanto não há estação pronta (`RouteExists`).
- **Areia e água de cozinhar** (2026-12-06): a cozinha também está nas listas da areia e da água (`KitchenSand`, `KitchenWater`, primeiras por padrão). Desligada, a estação não pede o item (e não reserva nutriente); ver StorageGuide, "Destinos dos recursos".
- Mudar a lista agora pede uma rodada de campos (`RoutingStale`); antes, a mudança esperava outra mudança no mapa.

### Save (versão 38)

Estações (`StoveRecord`: boca, obra entregue, carga em bits 1 areia, 2 água, 4 nutriente), depois de `RouteEnabled`, e o nutriente melhor no bit 2 de `NutrientRoom`. O relógio do cozimento e quem cozinha não vão: recomeçam ao carregar. `Cooking` volta ociosa; `TendingStove` volta carregando o que tinha na mão (o nutriente na boca se perde).

## Pendências

- **Arte:** sala construída da cozinha sem família própria no atlas (adiada) e ícone do pincel provisório. A arte do REQ-118 foi aprovada pelo desenvolvedor em 2026-12-06.
- **Árvore (REQ-119):** implementada em 2026-12-06 e testada em EditMode. Tela Evolução vista pelo agente em Play Mode e aprovada visualmente pelo desenvolvedor no mesmo dia. Ícone próprio da cozinheira (panela) feito depois da aprovação e visto só pelo agente. Falta jogar.
- Números (obra, 12 s, velocidade, custo da cria, alcance de 8 células) são suposições do agente.
- Várias estações e vários nutrientes da cozinheira (2026-12-07): `KitchenTests` 16/16 (novos: `TheCook_StirsOneStove_AndCooksTheLoadedOnesNearbyTogether`, `ACommonWorker_StillCooksOneStoveAtATime`, `TheCook_FetchesSeveralNutrients_AndLoadsOneStoveWithEach`) e `ResourceRoutingTests`, `WorkshopTests`, `ColonyAlertsTests`, `SkillEffectTests` 144/144. Play Mode pelo agente na cena AntFarm (2026-12-07), cozinha de 20 × 3 pintada por código com 5 estações: mexendo uma, a cozinheira cozinhou as 2 vizinhas junto (fogo, vapor e barra nas 3; as 2 mais longe apagadas) e a rainha recebeu +5 por panela; a carga dupla não acontecia com as comuns por perto (corrigido com `StoveFreeFor`, teste `TheCook_TakesTheSecondNutrient_EvenWhenCommonWorkersAlreadyReservedTheOtherStoves`; `KitchenTests` 17/17 e as 4 suítes 161/161 no total) e depois dela levou 2 e carregou 2 estações. Não jogado pelo desenvolvedor.
- Grupo travado e várias areias e águas (2026-12-07): `KitchenTests` 19/19 (novos: `TheCook_CarriesSeveralSandsAndWaters_LoadsHerGroup_AndOnlyThenCooksAllTogether`, `TheCooksGroup_IsLocked_CommonWorkersLoadOnlyTheOtherStoves`) e as 5 suítes 163/163. Simulação do quicksave do desenvolvedor no editor (24 estações, 14 cozinheiras, 60 s; saves com backup e conferidos por hash, sem mudança): grupos de 3, até 2 areias, 2 águas e 2 nutrientes por viagem, 54 cargas em estações travadas e nenhuma feita por outra formiga, 17 refeições, até 9 estações cozinhando ao mesmo tempo. Não jogado pelo desenvolvedor.
- Carga de escavação e insumos fora de ordem (2026-12-09): no quicksave do desenvolvedor, as 3 estações do grupo estavam em fases diferentes e 7 de 7 viagens da cozinheira saíam com 1 item. Depois: `KitchenTests` 22/22 (cenário de estoque empilhado para as 3 ficarem ao alcance; o teste das várias areias e águas pede 3). Simulação do quicksave no editor com as estações esvaziadas: 6 de 9 viagens de areia e 8 de 8 de água com 3 itens. Depois, a carga da cozinheira virou uma por estação do grupo para os três insumos (`CookStations`): `KitchenTests` 22/22, com o teste dos nutrientes pedindo 3. Não jogado pelo desenvolvedor.
- Validação: `KitchenTests` 8/8 e a suíte EditMode em lotes sem falha nova (2026-12-05). Play Mode pelo agente na cena AntFarm (2026-12-05), com a cozinha e os depósitos pintados por código: as operárias construíram a estação, carregaram, uma cozinhou e a rainha recebeu +5; dos 2 nutrientes postos, 1 ficou para a estação e 1 foi à rainha (a reserva). Sem desenho, nada disso aparece na tela ainda; não jogado pelo desenvolvedor.
