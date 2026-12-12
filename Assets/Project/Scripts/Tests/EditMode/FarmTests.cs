using System.IO;
using System.Linq;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Fazenda de pulgões (pedido do desenvolvedor em 2026-10-22): baias e limite de pulgões, água sem fazendeira, ordenha
    /// com os cochos cheios, depósito de areia, cupim deixando o pulgão preto, fazendeira na árvore da rainha e save.
    /// </summary>
    public sealed class FarmTests
    {
        const float Dt = 0.1f;
        internal const int FarmMinX = 12, FarmMaxX = 31;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        /// <summary>
        /// Solo de terra até y = 20, corredor de x 10 a 100 com 3 linhas (y 1 a 3), poço em x 50..51 até a superfície,
        /// fazenda em x 12..31 (60 células: 5 lugares de baia 3 × 2, com a boca em y = 2) e sala da rainha em x 88..98.
        /// </summary>
        internal static PixelGrid MakeWorld(bool farm = true)
        {
            var grid = new PixelGrid(120, 40);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, 20);
                for (int y = 1; y <= 20; y++)
                    grid.Set(x, y, CellMaterial.Dirt);
            }
            for (int x = 10; x <= 100; x++)
            for (int y = 1; y <= 3; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 50; x <= 51; x++)
            for (int y = 4; y <= 20; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 88; x <= 98; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            if (farm)
            {
                for (int x = FarmMinX; x <= FarmMaxX; x++)
                for (int y = 1; y <= 3; y++)
                    Assert.IsTrue(grid.SetFarmRoom(x, y, true));
            }
            return grid;
        }

        /// <param name="stalls">Com fazenda pintada, os lugares das baias já voltam prontos (<see cref="BuildStalls"/>); os testes
        /// da obra das baias (StallTests) passam <c>false</c>.</param>
        internal static AntColony MakeColony(PixelGrid grid, bool stalls = true)
        {
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, 2, 1);
            if (stalls && grid.FarmRoomCount > 0)
                BuildStalls(colony);
            return colony;
        }

        /// <summary>Primeiro passo (os lugares aparecem) e as baias restauradas prontas, como <c>DeskTests.BuildDesks</c>.</summary>
        internal static void BuildStalls(AntColony colony)
        {
            colony.Tick(Dt);
            var records = new System.Collections.Generic.List<AntColony.StallRecord>();
            foreach (AphidStall s in colony.StallSites)
                records.Add(AntColony.StallRecord.Built(s.MouthX, s.MouthY));
            colony.RestoreStalls(records);
            colony.Tick(Dt);
        }

        /// <summary>A baia pronta de um pulgão (pelo cocho de areia, <see cref="Aphid.Stall"/>).</summary>
        internal static AphidStall StallOf(AntColony colony, PixelGrid grid, Aphid aphid) =>
            colony.StallSites.First(s => grid.ToIndex(s.SandTrough.x, s.SandTrough.y) == aphid.Stall);

        internal static void PaintDepot(PixelGrid grid, StorageKind kind, int minX)
        {
            for (int x = minX; x <= minX + 6; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, kind, true));
        }

        internal static bool TickUntil(AntColony colony, System.Func<bool> condition, float maxSeconds)
        {
            for (float t = 0f; t < maxSeconds; t += Dt)
            {
                if (condition())
                    return true;
                colony.Tick(Dt);
            }
            return condition();
        }

        static void TickFor(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }

        static int CountItems(PixelGrid grid, byte item)
        {
            int n = 0;
            RectInt area = grid.Active;
            for (int y = area.yMin; y < area.yMax; y++)
            for (int x = area.xMin; x < area.xMax; x++)
                n += grid.GetStored(x, y) == item ? 1 : 0;
            return n;
        }

        /// <summary>
        /// REQ-158: o item do cocho e a dona do pulgão não vão para o save. Restaurada no meio da tarefa, a fazendeira ficava
        /// "levando nada" ao lado de um cocho para sempre; agora volta ociosa.
        /// </summary>
        [Test]
        public void FarmerLoadedMidTask_ComesBackIdle()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            var feeding = new Ant { Role = AntRole.Farmer, X = 30, Y = 1, FacingX = 1, State = AntState.FeedingAphid, TargetX = 31, TargetY = 1 };
            var tending = new Ant { Role = AntRole.Farmer, X = 32, Y = 1, FacingX = 1, State = AntState.TendingAphid, EggId = 7 };
            colony.RestoreState(0, 0, 0f, new[] { feeding, tending });

            Assert.AreEqual(AntState.Idle, feeding.State, "Sem o item (que não vai para o save), ela não leva nada a cocho nenhum.");
            Assert.AreEqual(0, feeding.FarmItem);
            Assert.AreEqual(AntState.Idle, tending.State, "A ordenha recomeça do zero.");
            Assert.AreEqual(0, tending.EggId);
        }

        [Test]
        public void FarmRoom_IsARoomOfItsOwn_ThatNeverOverlapsOtherRooms()
        {
            PixelGrid grid = MakeWorld();
            Assert.AreEqual(60, grid.FarmRoomCount);
            Assert.IsFalse(grid.SetStorageRoom(15, 2, StorageKind.Sand, true), "O depósito não pinta por cima da fazenda.");
            Assert.IsFalse(grid.SetNurseryRoom(15, 2, true), "As outras salas também não.");
            Assert.IsFalse(grid.SetFarmRoom(90, 2, true), "A fazenda não pinta por cima da sala da rainha.");
            Assert.IsFalse(grid.SetFarmRoom(40, 25, true), "Só no formigueiro (no solo original ou abaixo).");
            Assert.IsTrue(grid.IsAnyRoom(15, 2));
            Assert.AreEqual(StorageKind.Sand, StoredItems.KindOf(StoredItems.Sand), "A areia tem depósito próprio.");
            Assert.AreEqual(StorageKind.Mushroom, StoredItems.KindOf(StoredItems.Mushroom), "O cogumelo tem depósito próprio.");
            Assert.IsTrue(grid.SetStorageRoom(36, 2, StorageKind.Mushroom, true), "O depósito de cogumelos é pintável.");
        }

        [Ignore("REQ-079 (documento 49): usa um nó do catálogo antigo, apagado na branch experimento/arvore-habilidades")]
        [Test]
        public void Farm_HasOneStallPer12Cells_AndBreedsAphidsUpToTheCap()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            Assert.AreEqual(grid.FarmRoomCount / AntColony.CellsPerStall, colony.StallSites.Count, "Um lugar de baia a cada 12 células.");
            Assert.AreEqual(colony.StallSites.Count, colony.StallCount, "Prontas, todas recebem pulgão.");
            Assert.AreEqual(2, colony.AphidCap, "Sem upgrades, a fazenda cria 2 pulgões.");

            Assert.IsTrue(TickUntil(colony, () => colony.Aphids.Count == 2, 200f), "Os pulgões nascem um por vez.");
            TickFor(colony, 150f);
            Assert.AreEqual(2, colony.Aphids.Count, "No limite, não nasce mais nenhum.");

            colony.RestoreGalleries(new[] { "A+1" }, new[] { 1 });
            Assert.AreEqual(3, colony.AphidCap, "A+1 soma um pulgão por nível.");
            Assert.IsTrue(TickUntil(colony, () => colony.Aphids.Count == 3, 100f));
            TickFor(colony, 10f);
            var stalls = new System.Collections.Generic.HashSet<int>();
            foreach (Aphid aphid in colony.Aphids)
            {
                Assert.GreaterOrEqual(aphid.Stall, 0, "Cada pulgão tem baia.");
                Assert.IsTrue(stalls.Add(aphid.Stall), "Um pulgão por baia.");
                Assert.IsTrue(grid.IsFarmRoom(aphid.X, aphid.Y), "O pulgão fica dentro da fazenda.");
            }
        }

        [Test]
        public void Aphids_StrollAroundTheFarm_AndGoToTheirTroughsOnlyToEat()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            Aphid aphid = colony.SpawnAphid(FarmMinX + 2, 1);
            var visited = new System.Collections.Generic.HashSet<int>();
            bool offTheFloor = false;
            for (float t = 0f; t < 60f; t += Dt)
            {
                colony.Tick(Dt);
                Assert.IsTrue(grid.IsFarmRoom(aphid.X, aphid.Y), "O passeio não sai da fazenda.");
                visited.Add(aphid.X);
                offTheFloor |= aphid.Y > 1;
            }
            Assert.GreaterOrEqual(visited.Count, 6, "Sem comida nos cochos, o pulgão passeia pela fazenda.");
            Assert.IsTrue(offTheFloor, "Ele sobe pelas paredes e anda pelo teto também.");
            Assert.IsFalse(aphid.Fed);

            AphidStall stall = StallOf(colony, grid, aphid);
            Vector2Int sand = stall.SandTrough, water = stall.WaterTrough;
            Assert.IsTrue(grid.SetStored(sand.x, sand.y, StoredItems.Sand));
            Assert.IsTrue(grid.SetStored(water.x, water.y, StoredItems.Water));
            Assert.IsTrue(TickUntil(colony, () => aphid.Fed, 30f), "Com os dois cochos cheios, ele vai até eles e come.");
            Assert.AreEqual(StoredItems.None, grid.GetStored(sand.x, sand.y), "Comeu a areia.");
            Assert.AreEqual(StoredItems.None, grid.GetStored(water.x, water.y), "Bebeu a água.");
            Assert.AreEqual(stall.Mouth, new Vector2Int(aphid.X, aphid.Y), "Comeu no lugar dele, em cima dos cochos.");

            visited.Clear();
            for (float t = 0f; t < 30f; t += Dt)
            {
                colony.Tick(Dt);
                visited.Add(aphid.X);
            }
            Assert.Greater(visited.Count, 1, "Depois de comer, volta a passear.");
        }

        [Test]
        public void BuiltStall_StaysWhileItsCellsAreFree_AndTheAphidOfABrokenStallMovesToAFreeOne()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            Aphid first = colony.SpawnAphid(FarmMinX + 6, 1);
            Aphid second = colony.SpawnAphid(FarmMinX + 14, 1);
            TickFor(colony, 2f);
            int firstStall = first.Stall, secondStall = second.Stall;
            Assert.GreaterOrEqual(firstStall, 0);
            Assert.GreaterOrEqual(secondStall, 0);
            Assert.AreNotEqual(firstStall, secondStall, "Um pulgão por baia.");
            int sites = colony.StallSites.Count;

            // Terra numa célula da baia do primeiro: a baia cai; a do segundo fica no lugar.
            Vector2Int broken = StallOf(colony, grid, first).Cell(4);
            grid.Set(broken.x, broken.y, CellMaterial.Dirt);
            TickFor(colony, 10f);
            Assert.AreEqual(secondStall, second.Stall, "A baia que continua de pé não muda de lugar.");
            Assert.AreNotEqual(firstStall, first.Stall, "O pulgão da baia caída perde a baia.");
            Assert.Less(colony.StallSites.Count, sites, "A baia caída sai.");
            Assert.AreEqual(colony.StallCount, colony.StallSites.Count(s => s.Built));
        }

        [Test]
        public void WithoutAFarmer_TheAphidOnlyDripsWater()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            colony.SpawnAphid(FarmMinX + 2, 1);

            TickFor(colony, 100f);

            Assert.GreaterOrEqual(colony.AphidDrips, 2, "Sem fazendeira, o pulgão pinga água sozinho.");
            Assert.GreaterOrEqual(CountItems(grid, StoredItems.Water), 2, "A água fica na fazenda (sem depósito de água nem canteiro).");
            Assert.AreEqual(0, colony.AphidMilkings);
            Assert.AreEqual(0, CountItems(grid, StoredItems.Sand), "Sem ordenha, não sai areia.");
            Assert.AreEqual(0, CountItems(grid, StoredItems.Of(CellMaterial.PlantLeaf)), "Sem ordenha, não sai folha.");
        }

        /// <summary>
        /// Relato de 2026-12-11: a fazenda pintada sobre itens deixava terra no cocho de areia e areia no de água, e ninguém os
        /// tirava (tudo numa baia contava como preso). Agora só o item certo fica no cocho; o resto é levado embora.
        /// </summary>
        [Test]
        public void WrongItemsInTheTroughs_AreCarriedAway()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            Aphid aphid = colony.SpawnAphid(FarmMinX + 2, 1);
            colony.Tick(Dt);
            AphidStall stall = StallOf(colony, grid, aphid);
            Vector2Int sand = stall.SandTrough, water = stall.WaterTrough;
            Assert.IsTrue(grid.SetStored(sand.x, sand.y, (byte)CellMaterial.Dirt, 128));
            Assert.IsTrue(grid.SetStored(water.x, water.y, StoredItems.Sand, 128));

            Assert.IsTrue(TickUntil(colony, () => grid.GetStored(sand.x, sand.y) != (byte)CellMaterial.Dirt &&
                                                  grid.GetStored(water.x, water.y) != StoredItems.Sand, 180f),
                          "A terra do cocho de areia e a areia do cocho de água deveriam ser levadas embora.");
        }

        /// <summary>
        /// Relato de 2026-12-11: com a fazenda apagada e pintada em outro lugar, os pulgões ficavam parados do lado de fora.
        /// Fora da fazenda, o pulgão volta andando até ela.
        /// </summary>
        [Test]
        public void AphidOutsideTheFarm_WalksBackToIt()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            Aphid aphid = colony.SpawnAphid(70, 1);
            Assert.IsFalse(grid.IsFarmRoom(aphid.X, aphid.Y));

            Assert.IsTrue(TickUntil(colony, () => grid.IsFarmRoom(aphid.X, aphid.Y), 60f),
                          $"O pulgão fora da fazenda deveria voltar a ela (parou em {aphid.X},{aphid.Y}).");
            TickFor(colony, 20f);
            Assert.IsTrue(grid.IsFarmRoom(aphid.X, aphid.Y), "Dentro dela, segue passeando sem sair.");
        }

        /// <summary>
        /// Relato de 2026-12-11 (Aprendiz): a fazenda repunha água sem fim e as formigas a largavam pelo formigueiro. Com o
        /// depósito de água cheio, o pulgão não pinga; cada vaga que abre deixa sair uma água, e a água largada fora do depósito
        /// já ocupa a vaga dela.
        /// </summary>
        [Test]
        public void WithTheWaterDepotFull_TheAphidStopsDripping()
        {
            PixelGrid grid = MakeWorld();
            PaintDepot(grid, StorageKind.Water, 40);
            for (int x = 40; x <= 46; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetStored(x, y, StoredItems.Water, 128));
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            colony.SpawnAphid(FarmMinX + 2, 1);

            TickFor(colony, 100f);
            Assert.AreEqual(0, colony.AphidDrips, "Depósito de água cheio: a água não tem onde ficar e não é produzida.");

            // Abre 3 vagas e larga 1 água fora do depósito: sobram 2 para a fazenda.
            grid.SetStored(46, 1, StoredItems.None);
            grid.SetStored(46, 2, StoredItems.None);
            grid.SetStored(46, 3, StoredItems.None);
            Assert.IsTrue(grid.SetStored(60, 1, StoredItems.Water, 128));
            TickFor(colony, 200f);

            Assert.AreEqual(2, colony.AphidDrips, "Só pinga o que cabe nas vagas livres, descontada a água largada fora.");
            Assert.AreEqual(21, CountItems(grid, StoredItems.Water), "As 18 guardadas, a largada e as 2 pingadas.");
        }

        [Test]
        public void Farmer_FillsTheTroughsFromTheDepots_AndMilkingYieldsSandLeavesAndWater()
        {
            PixelGrid grid = MakeWorld();
            PaintDepot(grid, StorageKind.Sand, 34);
            PaintDepot(grid, StorageKind.Water, 42);
            for (int x = 34; x <= 38; x++)
                Assert.IsTrue(grid.SetStored(x, 1, StoredItems.Sand));
            for (int x = 42; x <= 46; x++)
                Assert.IsTrue(grid.SetStored(x, 1, StoredItems.Water));
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            Aphid aphid = colony.SpawnAphid(FarmMinX + 2, 1);
            Ant farmer = colony.SpawnAt(AntRole.Farmer, 40, 1);

            Assert.IsTrue(TickUntil(colony, () => colony.AphidMilkings >= 1, 120f), "A fazendeira enche os cochos e ordenha.");

            Assert.AreEqual(AntRole.Farmer, farmer.Role);
            Assert.GreaterOrEqual(CountItems(grid, StoredItems.Of(CellMaterial.PlantLeaf)), 1, "A ordenha solta folha.");
            Assert.Greater(CountItems(grid, StoredItems.Sand), 0, "A ordenha solta areia (o depósito a recebe de volta).");
            Assert.AreEqual(aphid, colony.Aphids[0]);
        }

        /// <summary>
        /// Pedido do desenvolvedor em 2026-12-08: com duas fazendas, a fazendeira dentro de uma andava em linha reta até o
        /// pulgão da outra, batia na parede e girava. Agora traça o caminho (pelo poço) até ele.
        /// </summary>
        [Test]
        public void Farmer_InOneFarm_ReachesTheAphidInAnotherFarm()
        {
            PixelGrid grid = MakeWorld();
            // Segunda galeria acima, ligada só pelo poço (x 50..51), com a outra fazenda nela.
            for (int x = 15; x <= 51; x++)
            for (int y = 10; y <= 12; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 20; x <= 39; x++)
            for (int y = 10; y <= 12; y++)
                Assert.IsTrue(grid.SetFarmRoom(x, y, true));
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            colony.SpawnAphid(22, 10).Fed = true;
            colony.SpawnAt(AntRole.Farmer, FarmMinX + 2, 1);

            Assert.IsTrue(TickUntil(colony, () => colony.AphidMilkings >= 1, 90f),
                          "A fazendeira sai da fazenda de baixo, sobe pelo poço e ordenha o pulgão da de cima.");
        }

        [Test]
        public void SandDepot_ReceivesTheDugSand()
        {
            PixelGrid grid = MakeWorld(farm: false);
            PaintDepot(grid, StorageKind.Sand, 34);
            for (int x = 60; x <= 63; x++)
            {
                grid.Set(x, 4, CellMaterial.Sand);
                Assert.IsTrue(grid.SetMarked(x, 4, true));
            }
            AntColony colony = MakeColony(grid);

            Assert.IsTrue(TickUntil(colony, () => colony.DepotStock(StorageKind.Sand) >= 4, 120f),
                          "A areia cavada vai ao depósito de areia, não ao despejo.");
        }

        [Test]
        public void Mushrooms_GoToTheMushroomDepot_NeverToTheBuildingDepot()
        {
            PixelGrid grid = MakeWorld();
            PaintDepot(grid, StorageKind.Blocks, 34);
            PaintDepot(grid, StorageKind.Mushroom, 42);
            Assert.IsTrue(grid.SetStored(FarmMinX + 8, 3, StoredItems.Mushroom), "Cogumelo solto na fazenda, como a ordenha o deixa.");
            Assert.IsTrue(grid.SetStored(FarmMinX + 12, 3, StoredItems.Mushroom));
            AntColony colony = MakeColony(grid);

            Assert.IsTrue(TickUntil(colony, () => colony.DepotStock(StorageKind.Mushroom) == 2, 60f),
                          "As formigas levam os cogumelos soltos ao depósito de cogumelos.");
            Assert.AreEqual(0, colony.DepotStock(StorageKind.Blocks), "O depósito de construção não recebe cogumelo.");
            Assert.AreEqual(2, colony.MushroomItems);
        }

        [Test]
        public void WithoutTheMushroomDepot_TheMushroomStaysWhereTheMilkingLeftIt()
        {
            PixelGrid grid = MakeWorld();
            PaintDepot(grid, StorageKind.Blocks, 34);
            Assert.IsTrue(grid.SetStored(FarmMinX + 8, 3, StoredItems.Mushroom));
            AntColony colony = MakeColony(grid);

            TickFor(colony, 30f);

            Assert.AreEqual(StoredItems.Mushroom, grid.GetStored(FarmMinX + 8, 3), "Sem depósito de cogumelos, ele fica na fazenda.");
            Assert.AreEqual(0, colony.DepotStock(StorageKind.Blocks), "Nem vai ao depósito de construção.");
        }

        [Test]
        public void TermiteBite_TurnsTheAphidBlack_AndItFightsForTheTermites()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            Aphid aphid = colony.SpawnAphid(FarmMinX + 2, 1);
            colony.SpawnTermite(FarmMinX + 8, 1);

            Assert.IsTrue(TickUntil(colony, () => colony.AphidsCorrupted == 1, 30f), "O cupim vai atrás do pulgão e o morde.");
            Assert.AreEqual(0, colony.Aphids.Count, "O pulgão mordido deixa a fazenda.");
            Termite black = null;
            foreach (Termite t in colony.Termites)
            {
                if (t.Aphid)
                    black = t;
            }
            Assert.IsNotNull(black, "Ele vira o pulgão preto, do lado dos cupins.");
            Assert.IsTrue(black.Alive && black.OnGround);

            Assert.IsTrue(TickUntil(colony, () => !black.Alive, 240f), "As formigas caçam o pulgão preto dentro do formigueiro.");
            Assert.AreEqual(1, colony.AphidsKilled, "O pulgão preto não vai embora: fica até morrer.");
        }

        [Test]
        public void BlackAphid_BitesTheAntsNextToIt()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            Aphid aphid = colony.SpawnAphid(FarmMinX + 2, 1);
            Ant ant = colony.SpawnAt(AntRole.Worker, FarmMinX + 3, 1);

            colony.CorruptAphidForTest(aphid);
            float wounds = 0f;
            for (float t = 0f; t < 3f && colony.Ants.Contains(ant); t += Dt)
            {
                colony.Tick(Dt);
                wounds = Mathf.Max(wounds, ant.Wounds);
            }

            Assert.Greater(wounds, 0f, "O pulgão preto morde a formiga ao alcance.");
        }

        [Ignore("REQ-079 (documento 49): usa um nó do catálogo antigo, apagado na branch experimento/arvore-habilidades")]
        [Test]
        public void Farmer_NeedsTheFarmChamber_AndBothAreBoughtWithNutrients()
        {
            AntColony colony = MakeColony(MakeWorld());
            colony.RestoreNutrients(5000, 5000, 0);
            Assert.IsFalse(colony.Tree.IsRoleUnlocked(AntRole.Farmer));
            Assert.AreEqual(BuyBlock.MissingRequirement, colony.TryBuy(QueenNode.Z0), "A fazendeira espera a fazenda.");
            Assert.IsFalse(colony.FarmUnlocked);

            Assert.AreEqual(BuyBlock.None, colony.TryBuyUpgrade(UpgradeCatalog.Get("A0"), 1, out int bought));
            Assert.AreEqual(1, bought);
            Assert.IsTrue(colony.FarmUnlocked, "A câmara A0 libera o pincel da fazenda.");
            Assert.AreEqual(BuyBlock.None, colony.TryBuy(QueenNode.Z0));
            Assert.IsTrue(colony.Tree.IsRoleUnlocked(AntRole.Farmer));
        }

        [Test]
        public void FarmAndAphids_SurviveSaveAndLoad()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            Aphid hungry = colony.SpawnAphid(FarmMinX + 2, 1);
            colony.SpawnAphid(FarmMinX + 6, 1).Fed = true;
            colony.Tick(Dt);
            Vector2Int trough = StallOf(colony, grid, hungry).SandTrough;
            Assert.IsTrue(grid.SetStored(trough.x, trough.y, StoredItems.Sand));
            var rain = new RainSimulation(new RainSettings(), 3);
            var water = new WaterSimulation(new WaterSettings(), grid, 3);
            var stream = new MemoryStream();
            GameSnapshot.Capture(grid, colony, rain, water, 0, 3, 10.0).Write(stream);
            stream.Position = 0;
            GameSnapshot read = GameSnapshot.Read(stream);

            var loadedGrid = new PixelGrid(grid.Width, grid.Height);
            for (int x = 0; x < grid.Width; x++)
                loadedGrid.SetSurfaceY(x, grid.GetSurfaceY(x));
            read.ApplyTo(loadedGrid);
            var loaded = new AntColony(loadedGrid, new ColonySettings(), Layout, seed: 5);
            read.ApplyTo(loaded);

            Assert.AreEqual(grid.FarmRoomCount, loadedGrid.FarmRoomCount, "A fazenda pintada volta.");
            Assert.AreEqual(StoredItems.Sand, loadedGrid.GetStored(trough.x, trough.y), "O cocho cheio volta cheio.");
            Assert.AreEqual(colony.StallSites.Count, loaded.StallSites.Count, "As baias voltam (versão 60).");
            Assert.IsTrue(loaded.StallSites.All(s => s.Built), "Prontas.");
            Assert.AreEqual(2, loaded.Aphids.Count, "Os pulgões voltam.");
            Assert.AreEqual(colony.Aphids[1].X, loaded.Aphids[1].X);
            Assert.IsFalse(loaded.Aphids[0].Fed, "O pulgão com fome volta com fome.");
            Assert.IsTrue(loaded.Aphids[1].Fed, "O que já comeu volta alimentado.");
        }
    }
}
