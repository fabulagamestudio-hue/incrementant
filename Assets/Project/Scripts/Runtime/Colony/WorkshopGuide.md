# Guia — Minérios, fundição, forja e equipamento

Pedido do desenvolvedor em 2026-10-23 (REQ-071). Desenho e números: [documento 45](../../../../../Docs/01_Design/45_Minerios_fundicao_forja_e_equipamento.md). Mundo horizontal (areal e fruteira): [BiomesGuide](../World/BiomesGuide.md).

Código:
- `World/OreVeins.cs`: veios, `OreSettings`/`OreBand` em **Terrain Settings → Minérios em veios**.
- `World/Equipment.cs`: metal, tipo e efeitos.
- `CellMaterial`: valores 21 a 35.
- `StorageKind`: `Ore`, `Smelter`, `Forge`, `Armory`, `Wardrobe`.
- `Colony/AntColony.Workshop.cs`: forja, logística e equipamento.
- `Colony/AntColony.Furnaces.cs`: fornos da fundição (`Furnace`, `FurnaceSide`, `FurnaceNeed`; REQ-114, etapa 3) e a geometria dos lugares 3 × 2 (`WorkshopSite`).
- `Colony/AntColony.Anvils.cs`: bigornas da forja (`Anvil`, `AnvilNeed`; REQ-114, etapa 4).
- Ganchos em:
  - `AntColony.Storage.cs`: usos, itens soltos e pegar;
  - `AntColony.cs`: entrega, tarefa da ociosa, tempo de cavar, remoção;
  - `AntColony.Raids.cs`: dano dado e recebido, cuspe;
  - `AntColony.Farm.cs`: mordida do pulgão preto.

Testes: `Tests/EditMode/OreTests.cs`, `WorkshopTests.cs` e `LooseOreFallTests.cs`.

## O que o jogador vê

- **Pincéis bloqueados até comprar a câmara em Evolução** (2026-10-23, documento 46, etapa 4): depósito de minério (**V0**), fundição (**V1**), forja (**Y0**), armazém de ferramentas e armas (**Y1**) e armazém de roupas e armaduras (**Y2**), nos níveis 4 e 5 do formigueiro. Sala já pintada num save continua funcionando; só o pincel fica bloqueado (`AntFarmGame.IsBrushUnlocked`, `AntColony.OreStoreUnlocked`/`SmelterUnlocked`/`ForgeUnlocked`/`ArmoryUnlocked`/`WardrobeUnlocked`, lidos de `UpgradeEffects`).
- **Galerias:** desde a etapa 6 do REQ-114, a linha **UFO** encurta o tempo do forno e a **HMA** o da bigorna (`Effects.SmeltTime`, `ForgeTime`, aplicados em `TickFurnaces`/`TickAnvils`); ver "Habilidades da fundidora e da ferreira"; as linhas de equipamento reforçam ferramenta, arma e armadura (ver "Linhas de equipamento"). Sem compra, todos os fatores valem 1.

- **Veios:** cavando para baixo, aparecem bolsões de minério de uns 10 a 15 células, em três metais:
  - cobre (laranja), raso;
  - ferro (vermelho-escuro), no meio;
  - ouro (amarelo), do meio para baixo, mais denso perto do fundo;
  - abaixo da faixa deles, cobre e ferro ainda aparecem, em bolsões menores e raros.
- **Minério cavado:** vai à **Fundição**, se ela pede; senão ao **Depósito de minério**. Sem nenhum dos dois, fica no chão onde foi cavado. Nunca vai ao despejo.
- **Minério solto:** aparece como um torrão de pedra com pepitas do metal, o mesmo desenho que a formiga leva na boca. Fora do depósito de minério e da fundição ele cai até o chão e faz monte; dentro deles fica onde a formiga o pôs, inclusive na parede de fundo.
- **Fundição** (Ambientes): a sala guarda minério, serapilheira e barras; só os **fornos** construídos na borda dela fundem (1 minério + 1 serapilheira = 1 barra em 20 s). Sala sem forno pronto não transforma nada.
- **Forja** (Ambientes): duas barras do mesmo metal viram, em 30 s, o equipamento que mais falta na colônia.
- **Armazéns** (submenu DEPÓSITO):
  - **Armazém de ferramentas e armas**;
  - **Armazém de roupas e armaduras**.
- **Equipamento:**
  - a escavadora e a operária comum buscam no armazém uma **ferramenta** e cavam mais rápido;
  - o soldado e a cuspideira buscam **arma** e **armadura**.
- **Sem desgaste** (decisão do desenvolvedor em 2026-12-08): ferramenta, arma e armadura não têm durabilidade; ficam com a formiga até ela morrer.

## Como funciona

### Veios (`OreVeins`)

- Sorteados de uma vez para o mundo, no construtor do `TerrainGenerator`, com gerador próprio. A profundidade é contada a partir do relevo, depois dos laguinhos.
- Cada bolsão é uma caminhada curta, como o `TileRunner` do Terraria (`Pocket`):
  - começa numa coluna sorteada, a uma profundidade dentro da faixa; **Deep Bias** puxa o sorteio para o fundo (o ouro usa 1);
  - anda **Length** passos de 1 célula e vira até **Turn** (0,6 rad) por passo;
  - ao sair da faixa, inverte a direção vertical;
  - a cada passo carimba um disco de borda roída ao acaso (`Stamp`), com raio sorteado em **Radius** que afina até a metade no último passo.
- **Resto do mapa:** **Scatter Per 1000 Columns** bolsões a 3/4 do raio, do fim da faixa (`Depth.y`) até o fundo. Sem efeito com `Depth.y` 0 (o ouro já vai até o fundo).
- Os valores da cena ficam em **Terrain Settings → Minérios em veios** do `AntFarmGame`; mudar o padrão no código não muda a cena.
- Em `CellAt`, o veio substitui só terra e areia; pedra, água e casca de bolsão ficam como estão.
- Quantidades e faixas por metal: tabela do documento 45 (`OreBand`: **Depth**, **Veins Per 1000 Columns**, **Length**, **Radius**, **Deep Bias**, **Scatter Per 1000 Columns**).
- Materiais:
  - fixos e escaváveis sem E2 (0,5 / 0,8 / 1,1 s);
  - família de junção e borda da pedra (ids 21 a 23 no shader);
  - linhas 21 a 23 do atlas.

### Minério solto (`World/LooseOreFall.cs`)

Pedido do desenvolvedor em 2026-10-23: "adicionar física quando não estiverem no depósito ou em uso".

- **Quem cai** (`LooseOreFall.Falls`): item de minério guardado numa célula que não é do depósito de minério nem da fundição. Na mão da formiga não é item da grade; no depósito e na fundição (em uso) fica parado. Barras, equipamentos e os outros itens não caem.
- **Como:** a cada **Seconds Per Cell** (0,06 s; **Ore Fall Settings** no `AntFarmGame`), uma rodada de baixo para cima desce cada minério 1 célula para o vão sem item. Em cima de outro item, escorrega para a diagonal livre (lado alternado por rodada), como a areia: o monte se espalha antes de empilhar. Só percorre os blocos com item (`GetChunkStoredCount`) e nada faz sem minério guardado (`StoredCount(Ore)`); no máximo 4 rodadas por chamada.
- **Onde roda:** `AntFarmGame`, logo depois da queda dos grãos (`_oreFall.Step`).
- **Formigas:** cada passo de queda muda `StoreVersion`, então o campo dos itens soltos é refeito e quem ia buscar o minério segue para onde ele parou.
- **Arte:** `Art/Ants/Item_*Ore` (8 × 8), o mesmo sprite na boca (`AntSwarmView` → **Ore Sprites**) e na grade (`AntFarmView` → **Ore Item Sprites**; AntFarmGuide, "Minério com sprite próprio").
- Teste: `Tests/EditMode/LooseOreFallTests.cs`.

### Salas como depósitos

- A fundição e a forja são `StorageKind` pintados como depósitos (`SetStorageRoom`, limite de área dos depósitos, `PaintRoom.Smelter`/`Forge`). Cada célula guarda um item.
- **O que entra e o que sai de cada sala:**

  | Sala | Entrada | Saída |
  |---|---|---|
  | Fundição | minério e serapilheira | barra |
  | Forja | barra | ferramenta, arma ou armadura |

- **Itens soltos:**
  - minério e serapilheira dentro da fundição não são itens soltos (`IsWorkshopInput`);
  - a barra pertence à forja (`KindOf` → `Forge`): na fundição, ela é solta e vai à forja;
  - o equipamento pertence aos armazéns (`Armory` para ferramenta e arma, `Wardrobe` para armadura).
- **Itens retidos** (`IsHeldUntilDepot`: néctar, minério, barras e equipamentos):
  - só viram item solto quando o depósito do tipo tem vaga;
  - a vaga também limita quantas formigas saem para buscá-los (`HeldLooseRoom`);
  - na mão, vão sozinhos (`FitsLoad`; minério só com minério do mesmo metal);
  - seguem `ReturnHeldItem`: depósito do tipo, senão o chão.

### Logística

- **Entrega** (`StartDelivery` → `TryStartSmelterDelivery`): o minério e a serapilheira na mão vão primeiro à fundição, se ela pede.
  - Ela pede minério enquanto há menos minério, contando o que está a caminho, que metade das células.
  - Pede serapilheira enquanto há menos combustível que minério + 1.
  - Senão, o minério vai ao depósito de minério (ou ao chão) e a serapilheira ao depósito dela (ou como terra).
- **Abastecimento** (`TryStartWorkshopSupply`, `StoreUse.SmelterOre`/`SmelterFuel`): a carregadora (no fim de `TryStockWork`) e a comum (depois da obra) buscam nos depósitos de minério e de serapilheira o que a fundição pede.
- **Contas:** `CountWorkshop` conta, a cada passo, quem leva minério ou serapilheira à fundição, quem vai vestir e quem leva equipamento ao armazém.

### Transformação (`TickWorkshops`, no `Tick` da colônia)

- **Leitura das salas:** `ScanWorkshops` relê as salas quando `StoreVersion` muda: minérios e combustíveis da fundição e equipamentos guardados na forja (de saves antigos).
- **Fundição e forja:** não transformam mais na sala (REQ-114, etapas 3 e 4): ver "Fornos da fundição" e "Bigornas da forja". As salas só guardam.
- **O que forjar** (`MostWantedEquip`): o tipo com mais formigas sem o item, menos o que está no armazém, na forja, na mão de quem leva e nas bigornas (na boca ou em forja: `AnvilEquip`).
- **Relógios:** não vão para o save; recomeçam ao carregar (a carga do forno e da bigorna fica, o tempo volta a zero).

### Escolha da produção (REQ-150)

Pedido do desenvolvedor em 2026-12-07; decisões: a escolha vale para o ambiente inteiro (todos os fornos e todas as bigornas), a fundição escolhe o metal da barra e a forja escolhe o tipo e o metal. Modelo em `WorkshopProduction.cs` (`AntColony.Production`), tela na ficha da fundição e na da forja desde o REQ-229 (`WorkshopSheet`; antes na aba **PRODUÇÃO** do painel da colônia; [HudGuide](../UI/HudGuide.md), "Ficha da sala").

- **Fundição** (`SmeltRecipe`; `Auto` = o de antes): com um metal, `FurnaceNeedOf` só aceita minério dele (`WorkshopProduction.SmeltsOre`), então o forno só busca e recebe esse minério, de qualquer lugar (depósito, sala, chão). Na sala da fundição, só o minério escolhido é entrada (`IsWorkshopInput`, `_smelterOre`, a entrega de quem carrega); o de outro metal vira item solto e volta ao depósito de minério quando ele tem vaga. O abastecimento da sala pelo depósito de minério (`SmelterSuppliesOre`, `StoreUse.SmelterOre`) só roda no automático: ele pega o minério mais perto, de qualquer metal, e o errado voltaria ao depósito em ciclo. Carga já posta no forno termina mesmo se a escolha mudar.
- **Fundição, conversões (REQ-151):** `SmeltRecipe.FoodToDirt` (4) e `DirtToStone` (5), decididos pelo desenvolvedor em 2026-12-07. Mesmo forno e mesmo tempo (`SmeltSeconds`, com UFO valendo); a carga troca e a serapilheira dura (ajuste do desenvolvedor em 2026-12-07: terra e pedra são muito comuns): a primeira carga acende o forno e as conversões não a gastam, só a planta ou a terra (`TickFurnaces`; a UEC só vale nas barras): 1 pedaço de planta (`PlantGrass`/`PlantLeaf`, do depósito de alimentos) vira 5 terras soltas; 1 terra solta vira 5 pedras (`WorkshopProduction.ConversionYield`, pedido do desenvolvedor em 2026-12-07; antes era 1 para 1). A terra é `Spoil` porque é assim que o depósito de construção guarda qualquer terra (`StockItemOf`); `Dirt` também é aceito como carga. Regras em `WorkshopProduction` (`FurnaceTakes`, `FurnaceInput`, `FurnaceOutputOf`): o produto depende da carga, não da receita do momento, então o forno carregado termina o que começou. O produto sai pelo mesmo caminho da barra (`fetchBar` → `ReturnHeldItem`), até a carga da formiga por viagem (`LoadCapacity`: terra pela carga de terra, com as melhorias; pedra sempre 1) (`Furnace.BarCount`, de `FurnaceYieldOf`: 1 barra ou 5 terras/pedras; o forno só acende de novo com a boca vazia), e vai ao depósito de construção. Nas conversões, nenhum minério é carga, a sala da fundição não guarda carga (`SmelterSuppliesOre` só no `Auto`) e os fornos buscam direto nos depósitos. Contador `FurnaceConversions` (as conversões não somam em `BarsSmelted`). O aviso de carga parada fala do item certo (`ColonyAlerts.FurnaceLoadItem`). Na boca do forno, sem sprite próprio: ícone de pedra tingido pela cor do material (`WorkshopView.FurnaceItem`, arte provisória).
- **Forja, conversão em areia** (pedido do desenvolvedor em 2026-12-07): `WorkshopProduction.ForgeSand` (`SetForgeSand`; `SetForgeKind` volta ao equipamento e guarda o tipo). A bigorna vazia pede 1 pedra (`AnvilItemOf`/`AnvilTakes`; pedra na bigorna pronta entra como carga em `PutIntoAnvil`: `BarMetal = Rock`, `Bars = 1`, `Anvil.HoldsStone`, `LoadSize` 1). A ferreira bate como na forja (`UpdateForging` liga `Anvil.Crushing`; mesmo tempo, `ForgeSeconds` × `ForgeTime` × nível), e saem 5 areias na boca (`Item = Sand`, `ItemCount`), levadas ao depósito de areia até a carga de terra da ferreira por viagem (`LoadCapacity`, 3 de base, sobe com as melhorias de carga; pedido do desenvolvedor em 2026-12-07). Sem depósito com vaga, a pilha toda vai ao chão (`ReturnHeldItem`). Contador `SandCrushed` (não soma em `ItemsForged`). A pedra entra sempre, sem esperar falta (`AnvilLoadWanted`). Carga já posta termina: bigorna com pedra quebra mesmo se a escolha voltar ao equipamento, e bigorna com barras forja o equipamento se ele faltar (uma bigorna com só 1 barra espera a escolha voltar). O aviso conta a bigorna vazia como pedido de pedra. Na boca: ícone de pedra (tingido quando quente) e ícone de areia (`WorkshopView`, arte provisória). Teste `ForgeSand_TheSmithTurnsOneStoneIntoFiveSand_ThatGoToTheSandStorage`.
- **Forja, tipo** (`ForgeKind`; `None` = automático, `MostWantedEquip`): `ForgeWanted` devolve o tipo escolhido enquanto faltar para alguma formiga ou o armazém dele (armas e ferramentas no `Armory`, armadura no `Wardrobe`) tiver vaga, descontado o que já vai para lá e o que está nas bigornas. Sem armazém pintado, só forja o que falta. Todas as chamadas da bigorna (carregar a primeira barra, ir forjar, escolher o `Making`) usam `ForgeWanted`.
- **Forja, metal** (`ForgeMetal`, −1 = automático, o melhor com 2 barras): `AnvilItemOf` só escolhe a primeira barra do metal escolhido, com 2 ao alcance; sem elas, a bigorna espera. Bigorna já com 1 barra de outro metal completa com o mesmo metal.
- **Mudança:** `Production.Version` refaz os campos dos fornos (`FurnaceStale`) e a leitura da sala (`ScanWorkshops`).
- **Save (versão 51):** receita, tipo e metal + 1, no fim do arquivo; saves anteriores e valores desconhecidos voltam ao automático.
- **Testes:** `WorkshopTests` (`ChosenBar_TheFurnaceSmeltsOnlyThatMetal`, `ChosenEquipment_TheForgeMakesThatKindFromThatMetal`, `Production_GoesThroughTheSave_AndOldSavesComeBackOnAutomatic`, `FoodToDirt_TheFurnaceTurnsAPlantPieceIntoSoil_ThatGoesToTheBuildingStorage`, `DirtToStone_TheFurnaceTurnsSoilIntoStone_AndALoadedFurnaceComesBackFromTheSave`).
- **Save:** versão 51 guarda receita, tipo e metal; o forno guarda carga e produto de conversão (`RestoreFurnaces` aceita `IsFurnaceInput`/`IsFurnaceOutput`). Versão 52, no fim do arquivo: `ForgeSand`, os produtos na boca de cada forno (`BarCount`) e de cada bigorna (`ItemCount`) e a pedra em quebra (`Crushing`); saves anteriores voltam com 1 produto na boca. Teste `ConversionProducts_GoThroughTheSave`. Versão 53, no fim do arquivo: ferramenta, arma e armadura vestidas de cada formiga (`AntRecord`, KI-098) e o reboco inteiro das salas (`GameSnapshot.Linings`, KI-061: forja e armazéns passavam dos 4 bits); saves anteriores voltam com as formigas sem equipamento. Teste `WornEquipment_AndWorkshopLining_GoThroughTheSave`.

### Fundidora e ferreira (REQ-114, etapa 2 do [documento 51](../../../../../Docs/01_Design/51_Fundidora_ferreira_fornos_e_bigornas.md))

- **Papéis:** `AntRole.Smelter` (10) e `AntRole.Smith` (11); `QueenJob` 11 e 12. Velocidade 22 as duas (a ferreira ficaria em 20, mas a comum tem de continuar a mais lenta: teto 0,9 × 24), cria 30 N e 40 N; nenhuma das duas busca nutriente para a rainha.
- **Liberação:** nós `QueenNode.U0` e `H0` (bits 30 e 31 da máscara do save). No catálogo, U0 fica no nível 4 da coluna Minérios e exige FU e ER (a pedra do forno vem da quebra de rocha); H0 fica no nível 5 da coluna Forja e exige FO. Custos 250 N e 900 N (suposição).
- **Trabalho** (`TrySmelterWork`/`TrySmithWork`, chamados em `TryTaskWork` logo depois da fazendeira):
  - a fundidora abastece a fundição pelos depósitos (`TryStartWorkshopSupply`); `SmelterWorkWaiting` a tira do trabalho da comum quando a fundição pede e o depósito tem o que ela pede;
  - a fundidora, na ordem: tira a barra pronta de um forno, carrega um forno vazio, constrói um forno (`TryStartFurnaceWork`) e abastece a sala pelos depósitos (`TryStartWorkshopSupply`); `SmelterWorkWaiting` também a chama de volta quando um forno pede (`FurnaceWorkWaiting`);
  - a ferreira, na ordem: forja numa bigorna carregada (`TryStartForging`), carrega uma bigorna, leva o equipamento pronto e constrói uma bigorna (`TryStartAnvilWork`); `AnvilWorkWaiting` a chama de volta do trabalho da comum.
- **Regra da forja:** sem nenhuma ferreira viva, ninguém carrega nem forja nas bigornas (a comum só as constrói). A comum continua abastecendo a fundição.
- **Automático da rainha** (`AutomaticNeed`): fundidoras = 1 a cada 3 fornos prontos, no mínimo 1 com a fundição pintada (ela constrói os fornos); ferreiras = 1 por bigorna pronta, no mínimo 1 com a forja pintada.
- **Habilidades:** ver "Habilidades da fundidora e da ferreira" (etapa 6).

### Fornos da fundição (REQ-114, etapa 3 do documento 51)

- **Lugares** (`CollectFurnaces`, relidos quando `MarkVersion` ou `StructureVersion` mudam; também no `TickWorkshops`): desde 2026-12-05 (pedido do desenvolvedor: "ficassem pelo ambiente para não ficar com tanto espaço vazio"), soltos **no vão da sala**, sobre a parede de fundo (`FurnaceSide.Room`). O bloco tem 3 × 2 células de vão da sala, com a boca no meio da fileira de cima e a chaminé embaixo dela (`Furnace.Cell`, 0-2 frente, 3-5 trás). A célula acima da boca (`Access`) também é vão da sala, e nenhuma estrutura encosta no bloco: fica 1 célula de folga, contando a frente (`IsStructureSpot`). O corte (`CutRoomSites`) usa uma grade de passo 4 (`RoomSitePitch`), em que dois candidatos nunca se encostam. Vale o deslocamento da grade que comporta mais dos lugares que faltam e, no empate, o que tem o candidato de maior nota. Dali sai um lugar por vez, no de maior `RoomSiteScore`: distância até a estrutura mais perto (até 12) + 1,5 × a folga das bordas (até 3 por eixo). Numa sala de 7 × 3, o forno fica no meio; numa grande, os lugares se espalham. As 6 células não guardam item (`IsPutSpot`, `DropItemNear`), e o que estava nelas é largado perto quando o lugar aparece (`ClearStructureCells`). Fornos prontos de saves antigos, embutidos no piso ou nas paredes (`Floor`, `LeftWall`, `RightWall`), continuam onde estão; lugares em obra na borda saem, devolvem o que receberam e voltam no vão.
- **Limite:** 1 forno a cada `CellsPerFurnace` (12) células de vão, somando todas as fundições (não por sala).
- **Forno pronto é fixo:** fica enquanto as 6 células ficarem como foram construídas, mesmo com a sala apagada (e continua fundindo): vão, se solto na sala; sólidas, se embutido na borda (`StructureStands`). Terreno caído no bloco solto, ou uma célula cavada no embutido, desfaz o forno e devolve, como itens perto da boca, 3 pedras, 2 areias, 1 água e o que estava nele (`RemoveFurnace`). Lugar em obra sai quando deixa de valer ou passa do limite e devolve o que já recebeu.
- **As células continuam como estão:** o forno é um dado da colônia por cima (não muda a grade nem a navegação; as formigas passam na frente do solto). O desenho é do `WorkshopView` (ver "Desenho dos fornos e das bigornas").
- **Obra:** cada lugar pede 3 pedras (item de rocha), 2 areias e 1 água, um por vez nessa ordem (`Furnace.Need`). Quem leva: a comum (e quem age como ela) na seção **Fundição** (`WorkSection.Furnace`, desde 2026-12-10; antes era a Construção; a seção também liga e limita a carga dos fornos e o abastecimento da fundição), depois da obra marcada (`TryTaskWork` e, na divisão do trabalho, o caso `WorkSection.Build`), e a fundidora.
- **Carga:** forno pronto e vazio pede 1 serapilheira e depois 1 minério de qualquer metal. Com os dois e sem barra na boca, fica **aceso** (`Furnace.Lit`) e funde sozinho em `SmeltSeconds` × `Effects.SmeltTime` × o ritmo da sala (`RoomRate` da célula à frente da boca). A barra fica na boca e o forno não recebe outra carga até alguém tirá-la. Quem carrega e tira: a fundidora e, **sem nenhuma fundidora viva**, a comum.
- **Barra tirada:** sai na mão e segue como item retido (`ReturnHeldItem`): à forja, se ela tem vaga; senão, ao chão perto do forno, de onde a logística dos itens soltos a leva à forja.
- **Formigas:** `TryStartFurnaceWork` escolhe o forno sem dona mais perto (barra antes da carga, carga antes da obra) e manda a formiga pegar o item (`StoreUse.Furnace`, campos por pedido `_furnaceItemFields`, item guardado ou solto fora dos cochos e da conversão: `TakesFarmItem`). Com o item (água na boca, o resto na mão; `Ant.FarmItem`), ela vai à frente da boca (`AntState.TendingFurnace`, campo `_furnaceSiteField`) e o põe lá (`PutIntoFurnace`). Forno que já não quer o item troca por outro; sem nenhum, o item segue o caminho de sempre. Um forno tem uma formiga por vez (`Furnace.Claimant`, recontado a cada passo em `CountFurnace`).
- **Contadores:** `BarsSmelted`, `FurnacesBuilt` (sessão), `BuiltFurnaces`, `Furnaces` e `FurnaceAt(x, y)` para a tela.
- **Save (versão 35):** boca, lado, obra entregue, serapilheira, minério e barra de cada forno (`FurnaceRecord`). Saves antigos voltam sem fornos; a fundição guarda o que tem e as formigas constroem os fornos de novo.
- **Testes:** `WorkshopTests` (sala sem forno não funde, corte dos lugares, obra e fusão completas, uma carga por vez, forno cavado, save).

### Bigornas da forja (REQ-114, etapa 4 do documento 51)

- **Lugares** (`CollectAnvils`): o mesmo corte dos fornos (`CollectRoomFronts`, `CutRoomSites`, `IsStructureSpot`), solto no vão da forja e com folga também em relação aos fornos, 1 a cada `CellsPerAnvil` (12) células de vão somando todas as forjas. Bigorna pronta é fixa como o forno (`StructureStands`) e, desfeita, devolve 3 pedras, o minério, 1 água, as barras e o equipamento (`RemoveAnvil`). As células continuam com o material delas; o desenho é do `WorkshopView`.
- **Obra:** 3 pedras, 1 minério de qualquer metal e 1 água, um por vez nessa ordem (`Anvil.Need`), pela comum na seção **Forja** (`WorkSection.Anvil`, desde 2026-12-10, que também liga e limita a carga e a forja) e pela ferreira. O minério é o nível (`Anvil.Tier`, `TimeFactor`): cobre ×1, ferro ×0,85, ouro ×0,7 no tempo de forja.
- **Carga:** 2 barras do mesmo metal. A primeira só entra quando falta algum equipamento (`MostWantedEquip`) e sai do melhor metal com pelo menos 2 barras ao alcance (`AnvilItemOf`, `_anvilBarStock`); a segunda tem de ser do mesmo metal. Barras guardadas na forja ou soltas (`StoreUse.Anvil`, campos por item `_anvilItemFields`: pedra, minério, água e um por metal).
- **Forja:** a ferreira vai à frente da boca (`AntState.Forging`, `UpdateForging`) e, ao chegar, escolhe o tipo que mais falta (`Anvil.Making`) e gasta a segunda barra. A bigorna só avança com ela ao lado e martelando (`Ant.Interacting`, `TickAnvils`): `ForgeSeconds` × `Effects.ForgeTime` × o nível × o ritmo da sala. Se ela sai (sino, combate, outra tarefa), o tempo fica parado; ao voltar, continua. Pronto, o equipamento fica na boca (`Anvil.Item`) e a ferreira o leva (`AntState.TendingAnvil` sem item, depois `ReturnHeldItem`: armazém do tipo, senão o chão). Uma ferreira por bigorna (`Anvil.Smith`) e uma formiga levando item por vez (`Anvil.Claimant`), recontadas em `CountAnvil`.
- **Contadores:** `ItemsForged`, `SandCrushed`, `AnvilsBuilt` (sessão), `BuiltAnvils`, `Anvils` e `AnvilAt(x, y)`.
- **Save (versão 36):** boca, lado, obra entregue, minério, barras e o metal delas, o tipo em forja e o equipamento na boca (`AnvilRecord`). Saves antigos voltam sem bigornas: a forja guarda o que tem e para de forjar até a primeira ficar pronta. `Forging` volta ociosa; `TendingAnvil` volta carregando o que tinha.
- **Testes:** `WorkshopTests` (forja sem bigorna não forja, corte, obra com o nível pelo minério, forja só com a ferreira e tempo pelo nível, bigorna cavada e save).

### Material do monte de fora (pedido do desenvolvedor em 2026-12-12)

- **Regra:** "tudo que estiver no monte solto deve fazer parte das obras". O monte do despejo (terra, lama, areia e pedra solta acima do solo original da coluna, `IsLoosePileCell`) é mais uma fonte dos itens das obras, ao lado do item guardado ou solto: fornos, bigornas (só a pedra; as barras seguem guardadas), estações da cozinha, camas do hospital, carteiras da Escola, reparo (areia) e fortificação (o material da rodada). A pedra solta vira pedra na mão (`CellMaterials.ToCarried`).
- **Como:** `AntColony.PileItems.cs`. Os campos de item de cada obra recebem os pontos caminháveis ao lado das células do monte que servem ao pedido (`AddPileSources`; a lista das células expostas é refeita quando a estrutura muda, `RefreshLoosePile`). A formiga segue em `AntState.TakingStored` com o mesmo `StoreUse` (a reserva da obra não muda); ao lado do monte, sem item para pegar, cava a célula com golpes no tempo de cavar dela (`TryStartPileDig`, `Ant.PileDig`) e, ao terminar, pega o material e segue para a obra (`FinishPileDig`). A célula de baixo só é cavada sem outra, para não tirar o próprio apoio.
- **Fora da regra:** o berço continua pela pilha de terra dele (`FetchingSoil`, AntFarmGuide, "Berçário"); a obra de fora (`IsPileCell`) e os canteiros não mudaram.
- **Testes:** `DeskTests.WithoutStoredStone_TheLooseRockOfTheOutsidePile_GoesToTheDesk`.

### Desenho dos fornos e das bigornas (REQ-114, etapa 5 do documento 51)

- **Quem desenha:** `AntFarm/WorkshopView`, chamado pelo `AntFarmGame` logo depois do `CultivationView`. Lê `Furnaces` e `Anvils` (e estações, camas, berços, carteiras e baias: estes três com arte própria desde o REQ-197) a cada quadro e põe um `SpriteRenderer` (de um pool) por bloco e por detalhe; não mexe na grade. Ordem 6 (na frente do terreno, atrás dos canteiros, das crias e das formigas); o que vai na boca e os ícones ficam em 7, a faísca em 8.
- **Arte:** a folha `Art/Workshop/WorkshopStructures.png` (8 texels por célula; ver o [README da pasta](../../../Art/Workshop/README.md)) é recortada por código (`BuildSprites`, mesmas medidas do gerador). Piso e solta na sala (`WorkshopSite.IsUpright`): 24 × 16 com a frente em cima. Parede da esquerda: 16 × 24 com a frente à direita; a parede da direita é a mesma espelhada (`flipX`), então a luz fica do lado oposto nela. O bloco é centrado nas 6 células (`Center`: boca recuada meia célula).
- **Forno:** quadro vazio, com serapilheira (apagado) ou aceso (2 quadros alternando em **Flicker Fps**). O minério na boca usa o sprite de item da formiga e pulsa para **Melt Color** enquanto funde; a barra pronta fica na boca (nas conversões, com um ponto por produto que ainda falta tirar).
- **Bigorna:** um quadro por metal da obra (`Anvil.Tier`). Barras (1 ou 2), a barra em forja (tingida) e o equipamento pronto ficam em cima da face. A areia da conversão mostra um ponto por unidade que ainda está na boca (`ItemCount`, como o produto das conversões do forno, `BarCount`), senão as 5 pareciam 1. Faísca alternando só quando a ferreira está batendo (`Anvil.Hammering`).
- **Lugar em obra:** contorno tracejado e, em cada célula da frente, o ícone de um item que falta (pedra, areia ou minério, água), com um ponto por unidade; o item buscado agora (`Need`) pulsa, os outros ficam apagados.
- **Barra de progresso** (`AntFarmGame.RenderProgressBars`): forno aceso (`SmeltProgress`) e bigorna em forja (`ForgeProgress`), 1,6 a 1,8 célula à frente da boca.
- **Estação da cozinha (REQ-118):** só de pé (solta na sala), então tem só os quadros de piso 8 a 11 (vazia, carregada, cozinhando 1 e 2); a faixa da parede vai até o quadro 7. Vapor nos ícones 7 e 8. Detalhes no [KitchenGuide](KitchenGuide.md), "Arte".
- **Sem a folha** (campo **Sheet** vazio, como na cena do menu): nada é desenhado; as estruturas seguem funcionando. O `AntFarmSceneSetup` liga a folha e os sprites (`AssignWorkshopArt`).

### Habilidades da fundidora e da ferreira (REQ-114, etapa 6 do documento 51)

Linhas do catálogo (`UpgradeCatalog`, colunas Minérios e Forja, todas no nível 5) e onde cada efeito entra:

| Linha | Efeito (`UpgradeEffects`) | Onde age |
|---|---|---|
| UVL / HVL | `SmelterSpeedRate` / `SmithSpeedRate`: +5% por nível, somado (1,5× com tudo) | `RoleSpeedFactor` |
| UFO / HMA | `SmeltTime` / `ForgeTime`: ×0,9 por etapa (~0,59 com tudo) | `TickFurnaces` / `TickAnvils` e as barras de progresso |
| UCG | `SmelterOreBonus`: +1 minério por etapa | `TakeMoreStored`: só a fundidora, só ao abastecer a fundição pelo depósito (`StoreUse.SmelterOre`), até a vaga que a sala ainda pede (`SmelterOreRoomLeft`). O forno continua recebendo 1 minério por vez. |
| UEC | `FuelKeepChance`: +10 pontos por etapa | `TickFurnaces`: ao fundir, o forno guarda a serapilheira e já pede só o minério. Vale para quem carregar (fundidora ou comum). |
| HAP | `BarReturnChance`: +8 pontos por etapa | `UpdateForging`: quando a ferreira começa e gasta a 2ª barra, ela sai no chão em frente à bigorna |
| VU / VH | `EggCostFactor`: −6% por nível | custo do ovo |

- UEC exige UFO 2 completa; HAP exige HMA 2 completa. A HTE (Têmpera, durabilidade) saiu em 2026-12-08 com a durabilidade.
- Testes: `WorkshopTests` (`SkillLines_FeedTheWorkshopEffects`, `Bellows_UFO…`, `HeavyHammer_HMA…`, `DoubleLoad_UCG…`, `BankedEmbers_UEC…`, `Thrift_HAP…`, `Strides_UVL_HVL…`) e `SkillEffectTests.EggCost_…` (VU, VH).

### Equipamento

- **Na formiga:** `Ant.Tool`, `Weapon` e `Armor` (material). Não vão para o save, como os ferimentos.
- **Quem usa** (`UsesEquip`):
  - ferramenta: escavadora e comum (pelo papel, não pela função do momento);
  - arma e armadura: guerreiras.
- **Vestir:** `TryStartEquip`, no começo de `TryTaskWork`, antes de tudo menos o resgate. Cada tipo tem um campo próprio até os itens dele (`BuildEquipFields`), montado a partir das origens de pegar do armazém que `BuildDepotFields` acabou de montar (por isso o equipamento precisa continuar sendo item do tipo do armazém; [PerformanceGuide](../../PerformanceGuide.md), seção 0.7); a pegada veste (`TryPickEquip`) em vez de carregar.
- **Efeitos** (sem desgaste desde 2026-12-08; antes o item gastava por uso e voltava como 1 barra, `WearTool`/`ScrapEquip`):
  - ferramenta: multiplica o tempo de cavar em `WorkTimeFactor` e o de quebrar rocha em `ToolRockFactor` (o mesmo fator do metal);
  - rocha: a operária comum com ferramenta quebra rocha quando a colônia já quebra (câmara ER ou E2), por `CanBreakRock(Ant)`; ela conta em `_diggers`, que abre o campo da rocha (`RockOpen`);
  - arma: multiplica a mordida e o cuspe (`SpitShot.DamageFactor`); com a linha EVA, quem bate com arma recupera parte do dano (`StealLife`; no cuspe, pela `SpitShot.ArmedShooter` ao acertar);
  - armadura: multiplica a mordida do cupim e a do pulgão preto; com a linha EES, quem mordeu leva de volta parte do dano recebido (`WoundAnt` com o atacante, `HitTermite`).
- **Linhas de equipamento (pedido do desenvolvedor em 2026-12-07; valores e custos assumidos):** na coluna Forja, nível 5, 5 etapas de 2 níveis cada, custos 1000 a 2400. Pelo AF: **EAF** (−3% por nível no tempo de cavar com ferramenta, `SharpToolTime`; substitui a E+4), **ERO** (−5% por nível no tempo de quebrar rocha com ferramenta, `ToolRockTime`), **EGU** (+5% por nível somado no dano com arma, `WeaponDamageBoost`; substitui a S+5) e **EVA** (+2% por nível do dano causado com arma volta como vida, `WeaponLifesteal`). Pelo AR: **EBL** (−3% por nível no dano recebido com armadura, `ArmorTakenBoost`; substitui a O+4) e **EES** (+5% por nível do dano recebido com armadura volta para o cupim ou o pulgão preto que mordeu, `ArmorMirror`). O bicho-pau não morde, então não leva o espelho.
- **Morte:** a formiga que morre deixa o que vestia no chão (`DropEquipment`, em `RemoveAnt`).

## Atlas

- Linhas 24 a 35 (`metal_good` em `terrain_atlas.py`): barra, ferramenta, arma e armadura, cada uma em cobre, ferro e ouro. São provisórias e só aparecem no bloco carregado e no item guardado.
- A parede de fundo foi para a 36.
- Salas construídas da fundição, da forja e dos dois armazéns: famílias próprias nas linhas 51 a 58 (59 linhas, 64 × 3776 no 8x8); ver [BuiltRoomsGuide](BuiltRoomsGuide.md).
- No chão ou na parede de fundo, o item guardado aparece com a arte da linha dele (AntFarmGuide, "Itens guardados com a arte do atlas").

## Pendências

- Os números são suposições do agente (documentos 45 e 51).
- Arte dos fornos e das bigornas (etapa 5) vista em Play Mode pelo agente em 2026-12-05 ([captura](../../../../../Docs/02_World_Art_UI/Fornos_e_bigornas_PlayMode_2026-12-05.png)), numa colônia montada por `execute_code` (fundição e forja no piso, estados restaurados): forno aceso com o minério e a barra de progresso, barra tirada e forno recarregado, obra recebendo pedra, areia e água com os pontos baixando, bigornas dos três metais, barra em forja tingida, equipamento na boca. Aprovada com ajustes pelo desenvolvedor em 2026-12-05; os ajustes ainda não foram descritos. Só o piso foi visto; as paredes, não. Perto da bigorna, as barras, a faísca e as pernas da ferreira se sobrepõem e ficam difíceis de ler.
- Habilidades da etapa 6 testadas só em EditMode; não vistas em Play Mode.
- Fornos e bigornas soltos no vão da sala (2026-12-05): testados em EditMode (`FurnaceSites_GoInsideTheSmelter…`, `FurnaceSites_SpreadThroughABigSmelter…`, `AnvilSites_GoInsideTheForge…`); ainda não vistos em Play Mode. O desenho do piso (frente em cima) foi reaproveitado para o bloco solto; pode pedir arte própria.
- Ícones da HUD: os botões do depósito de minério, da fundição, da forja e dos dois armazéns usam `Art/UI/Sprites/icons/equip_*` (40 × 40, gerados por `Art/UI/Source~/hud_equip_icons.py`; índices 17 a 21 de `brushIcons` em `AntFarmHudSetup`). Não há ícone para ferramenta, arma e armadura soltas: a HUD não mostra esses itens.
- Sprite da formiga equipada: as camadas existem em `Art/Ants/Equipamento` (ver [README de Art/Ants](../../../Art/Ants/README.md)), e o `AntSwarmView` as desenha sobre a formiga que veste o item (`Ant.Tool`/`Weapon`/`Armor`). Falta só o ícone da HUD. O equipamento solto ou na boca usa os sprites `Art/Ants/Item_<Metal><Tipo>` (8 × 8), não as linhas 27 a 35 do atlas.
- O equipamento não vai para o save.
- Os custos e efeitos dos nós da árvore são suposições do agente (documento 46).
