# Escola — guia

Pedido do desenvolvedor em 2026-12-05 (REQ-112). Desenho e decisões: [documento 50](../../../../../Docs/01_Design/50_Escola_troca_de_classe.md). Código em `Colony/AntColony.School.cs` (carteiras em `Colony/AntColony.Desks.cs`), com ganchos em `AntColony.Care.cs` (região de cuidado), `AntColony.cs` (passo, ociosa, campo, save), `AntColony.Work.cs` (seção e lugar), `World/PixelGrid.cs` (`SetSchoolRoom`) e `Save/GameSnapshot.cs` (versão 33). Números em `ColonySettings` (seção "Escola"). Testes: `Tests/EditMode/SchoolTests.cs`.

## Como funciona

- **Sala.** Ambiente pintado (`PaintRoom.School`), comprado na Evolução pela câmara `ES` (domínio Berçário, nível 2, 20 N, exige `BE` e `N0`). Segue a regra da sala pronta: incompleta, a aula corre a 25% (`RoomRate`, [BuiltRoomsGuide](BuiltRoomsGuide.md)). Desenho próprio desde a etapa 4 (2026-12-05): `RoomStyle.School`, lajota escura no reboco e lousa com carteiras no fundo (`CellTileArt.StyleOf`; linhas do atlas em `Art/Terrain/README.md`).
- **Vagas.** `SchoolSlots` = o menor entre `SchoolAreaSlots` (células da Escola alcançáveis ÷ (`CellsPerSchoolSlot` (16) − `Effects.SchoolSlotCellsCut`)) e `Desk.Capacity` (1) por carteira pronta (ver "Carteiras"). Cada aluna chamada (a caminho ou na sala) ocupa uma vaga.
- **Pedidos.** `AddSchoolOrder(A, B, n)` entra na fila `SchoolOrders`. Recusa B travada na árvore e A = B, e limita `n` às formigas de A que não estão em outro pedido. O mesmo par soma ao pedido existente. `SetSchoolOrderCount` diminui e `CancelSchoolOrder` cancela; as alunas que sobram voltam como A e perdem o progresso, começando pelas menos adiantadas. `SchoolOrder.Count` conta o que ainda falta trocar, incluindo as alunas já chamadas.
- **Chamada** (`AssignStudents`, a cada passo, em `AdvanceSchool`). Com vaga livre, chama formigas do pedido da frente: primeiro as que estão fora da função (ociosas de mãos vazias ou com `ActingAsWorker`), depois as que estão na função. No empate, vai a mais perto pelo campo da Escola. Formiga soterrada ou sem caminho até a Escola não é chamada. Um pedido com mais do que as formigas de A que existem (alguma morreu) encolhe.
- **Ida.** A chamada (`Ant.SchoolTarget` ≥ 0) larga o cuidado na hora (`LeaveCareForSchool`) e termina os outros trabalhos. Na próxima vez que fica ociosa de mãos vazias (`TryGoToSchool`, antes do sino e de qualquer trabalho), vira `AntState.Studying`.
- **Aluna** (`UpdateStudying`). Desce o campo `_schoolField` até a sala e, dentro, vai à carteira dela (`TrySitAtDesk`) e fica parada na frente dela. Sem carteira pronta e livre (aluna de save anterior à carteira), anda devagar de um ponto sorteado a outro, como antes. Não trabalha, não larga a aula para lutar (só se for mordida) e conta como a classe nova para o automático da rainha (`PlannedCountOf`).
- **Quem cuida** (`AntState.Teaching`, `UpdateTeaching`). A Escola é uma região de cuidado como o berçário (`RegionLoad _school`, blocos = alunas dentro da sala). Entra em `TryStartCare` para quem cuida do berçário (`AntRoles.Tends`: a cuidadora como especialista e a comum ajudando), pela seção Berçário do painel. Fica com a Escola só quando ela é a região mais carente (`Score`); no empate, o berçário e as outras salas vêm antes. A formiga escolhe uma aluna (variando), vai até ela e as duas ficam paradas pelo tempo do cuidado do berçário (`NurseryPause`).
- **Aula** (`AdvanceSchool`). A aluna tocada avança no ritmo de quem a toca (`CareRate`: a cuidadora 4/3 da comum). As outras avançam no ritmo normal enquanto houver cobertura (`TeachCapacity` de quem está dentro da sala: o `CareCapacity` do berçário e, na cuidadora, a Mestra); sem cobertura, ficam paradas. Tempo: `AntColony.SchoolSeconds` = `ColonySettings.SchoolSeconds` (24 s) × `Effects.SchoolTime`, igual para todas as classes.
- **Cancelamento** (`Dismiss`). A aluna volta com a classe antiga e perde o progresso. Com a Memória (EME), guarda o progresso e a classe de destino em `Ant.SchoolMemory`/`SchoolMemoryTarget`; chamada de novo para a mesma classe, retoma dali, e no mesmo grupo de escolha (fora ou dentro da função) vem antes das outras. Só guarda uma memória por formiga, e a formatura a apaga.
- **Árvore** (etapa 5, escolha do desenvolvedor em 2026-12-05). Coluna própria ESCOLA (`UpgradeDomain.School`, salão no nível 3) no catálogo da Evolução, porque o Berçário já tem 8 nós nos níveis 3 e 4; a câmara ES continua no Berçário. Todos exigem ES e são pagos com nutrientes:

  | Nó | Efeito | Etapas e custo | Lido em |
  |---|---|---|---|
  | Turma maior (`ETM1`–`ETM3`) | −2 células por vaga por etapa (16 → 10) | 3 etapas, níveis 3/4/5: 40, 200, 900 N | `Effects.SchoolSlotCellsCut` → `SchoolSlots` |
  | Cheiro forte (`EQT1`–`EQT5`) | −4% no tempo por nível, 2 níveis por etapa (24 s → ~15,8 s) | 5 etapas, níveis 3/3/4/4/5: 35, 60, 200, 300, 1000 N | `Effects.SchoolTime` → `SchoolSeconds` |
  | Mestra (`EMS1`–`EMS3`) | cada cuidadora cobre +1 aluna por etapa (só na Escola) | 3 etapas, níveis 3/4/5: 50, 250, 1100 N | `Effects.TeacherCapacityBonus` → `TeachCapacity` |
  | Memória (`EME`) | a aluna cancelada guarda o progresso para a mesma classe | câmara, nível 3: 45 N | `Effects.SchoolMemory` → `Dismiss` |
- **Formatura** (`Graduate`). `Role` vira B, a vida (`Wounds`) muda na mesma proporção da vida máxima, o equipamento fica com a formiga e o pedido diminui. Usa o efeito e o som de nascimento.

## Carteiras (REQ-196, etapa 2)

Posto de trabalho da Escola, no molde do berço ([AntFarmGuide](../AntFarm/AntFarmGuide.md), "Berçário") e das camas do hospital ([HospitalGuide](HospitalGuide.md)); desenho e decisões no [documento 53](../../../../../Docs/01_Design/53_Postos_de_trabalho_bercario_escola_e_fazenda.md).

- **Lugares.** 1 carteira 3 × 2 a cada `AntColony.CellsPerDesk` (12) células de vão da Escola, cortada por `CutRoomSites` com a marca `SchoolRoomKind` (como `NurseryRoomKind`: não é depósito, `IsRoomVao` lê `IsSchoolRoom`). Relidas quando a pintura ou o terreno mudam (`CollectDesks`); a pronta fica enquanto as 6 células forem vão (`StructureStands`). Removida, a obra entregue volta ao chão.
- **Obra.** 2 pedras e 1 serapilheira (`Desk.StoneCost`, `LitterCost`), nessa ordem. A comum e a cuidadora constroem pela seção **Obra das carteiras** (`WorkSection.Desks`, própria desde o REQ-231 em 2026-12-16; antes era a do Berçário, a mesma da aula): `TryStartDeskWork`, com demanda `DeskWorkCount`. Um item por vez em cada carteira e várias carteiras ao mesmo tempo; a sem dona mais adiantada e, no empate, a mais perto (`DeskScore`). Itens guardados ou soltos (`StoreUse.SchoolDesk`, `DeskItemField`) e, no começo sem depósito, a pedra ou a serapilheira recém-cavada a caminho do depósito ou do despejo (`TryStartDeskFresh`, na obra da lista de destinos da terra, `TryRouteSoil`). A pedra que já foi para o despejo (pedra solta do monte de fora) também serve: a formiga a cava no monte ([WorkshopGuide](WorkshopGuide.md), "Material do monte de fora"). Estado `AntState.TendingDesk`.
- **Posto obrigatório.** Sem carteira pronta, `SchoolSlots` = 0 e nenhuma aluna nova é chamada (`SchoolNeedsDesk`: dica da sala e aviso, também na ficha da escola). A aluna já chamada num save antigo termina a aula sem carteira.
- **Aluna na carteira.** `Ant.DeskMouth` (boca + 1, fora do save) guarda a carteira dela; `CountDesk` a reconta a cada passo em `Desk.Student`. A aluna fica na célula da frente (`Desk.Access`), e quem dá aula vai até ela como antes.
- **Desenho.** `WorkshopView.DrawDesk`: quadro 14 da folha das oficinas (REQ-197, [Art/Workshop/README.md](../../../Art/Workshop/README.md)), mesa de pedra com lousinha e banco de serapilheira; em obra, ícones de pedra e de serapilheira.
- **Save.** Versão 59: boca, pedras e serapilheira entregues (`DeskRecord`, `ExportDesks`/`RestoreDesks`). Saves anteriores voltam sem carteira (lugares em obra). Testes: `Tests/EditMode/DeskTests.cs`; os testes da Escola montam carteiras prontas por `DeskTests.BuildDesks`.

## Save

Versão 33 (`GameSnapshot`): `SchoolCells` (índices na área ativa), `SchoolOrders` e `SchoolStudents` (índice em `Ants`, destino e progresso). Versão 34: `SchoolMemories` (o progresso guardado pela Memória, no mesmo formato). Os estados `Studying` e `Teaching` voltam `Idle`, e a aluna volta à Escola com o progresso que tinha. Saves anteriores voltam sem Escola.

## Como estender

- **Nó novo na árvore da Escola.** Declare em `UpgradeCatalog` (coluna `UpgradeDomain.School`, requisito `ES`), calcule em `UpgradeEffects.Recompute` e leia em `SchoolSlots`, `SchoolSeconds`, `TeachCapacity` ou `Dismiss`. O texto vai em `LocalizationCatalog` (`StageLines` para linhas, a lista de câmaras para nó único). Até 8 nós por nível na coluna (`UpgradeChamberLimitTests`).
- **Painel (etapa 3, feito em 2026-12-05; na ficha da sala desde 2026-12-16, REQ-228).** Pedidos na ficha da escola, aberta pelo Dedo (`UI/SchoolSheet.cs`; como funciona em [HudGuide](../UI/HudGuide.md), "Ficha da sala"). Até 2026-12-16 era a aba ESCOLA do painel da colônia. Lê `SchoolOrders`, `SchoolFreeOf`, `EnrolledFor`, `SchoolProgressFor` (texto e barra da linha) e `RoomUnlocked(School)`; vagas e carteiras aparecem no status e nos avisos da ficha. Muda com `AddSchoolOrder`, `SetSchoolOrderCount` e `CancelSchoolOrder`.

## Cuidados

- Os dois estados novos levaram `SimProfiler.StateSlots` de 32 para 40. Estado novo no enum `AntState` precisa caber ali (hoje 64, com folga para `TendingDesk`).
- `SchoolId` não vai para o save. Ele é refeito ao restaurar e serve de alvo de quem cuida (`Ant.EggId`).
- Os números (vagas, 24 s, 20 N e os da árvore) são suposição do agente; o desenvolvedor ajusta jogando.
- O projeto não tem regra de plural na localização. Os textos que contam alunas têm uma chave `.one` para 1 (`colony.school.progress.one`, `tip.st.school.notender.one`), escolhida no código pela contagem; texto novo com contagem segue o mesmo par.
- Coluna nova no catálogo pede remontar o HUD (`Incrementant/Setup/Montar HUD da partida`) e a localização (`domain.school`).
