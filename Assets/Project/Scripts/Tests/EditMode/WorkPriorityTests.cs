using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Prioridade das abas Trabalho e Depósitos do painel da colônia (REQ-193): a ordem das linhas, as setas, o save e a fila
    /// rígida (a linha de cima recebe todas as formigas de que precisa antes da de baixo).
    /// </summary>
    public sealed class WorkPriorityTests
    {
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        [Test]
        public void DefaultOrders_CoverEachTabExactlyOnce()
        {
            var policy = new WorkPolicy();
            CollectionAssert.AreEquivalent(WorkPolicy.Jobs, policy.JobOrder);
            CollectionAssert.AreEquivalent(WorkPolicy.Depots, policy.DepotOrder);
            CollectionAssert.AreEqual(WorkPolicy.Depots, policy.DepotOrder, "Depósitos começam na ordem da aba.");
            Assert.AreEqual(WorkSection.Repair, policy.JobOrder[0], "Trabalho começa na ordem fixa antiga da operária.");
        }

        [Test]
        public void Arrows_SwapWithTheNeighbour_AndStopAtTheEnds()
        {
            var policy = new WorkPolicy();
            int version = policy.Version;
            Assert.IsFalse(policy.Move(WorkSection.Repair, -1), "O topo não sobe.");
            Assert.IsTrue(policy.Move(WorkSection.Dig, -1));
            Assert.Greater(policy.Version, version);
            int dig = policy.PriorityOf(WorkSection.Dig);
            Assert.AreEqual(WorkSection.PickItems, policy.JobOrder[dig + 1], "Trocou de lugar com a de cima.");

            WorkSection last = policy.DepotOrder[policy.DepotOrder.Length - 1];
            Assert.IsFalse(policy.Move(last, +1), "A última não desce.");
            Assert.IsTrue(policy.Move(WorkSection.FoodDepot, +1));
            Assert.AreEqual(WorkSection.BlockDepot, policy.DepotOrder[0]);
            Assert.AreEqual(WorkSection.FoodDepot, policy.DepotOrder[1]);
            Assert.AreEqual(policy.JobOrder.Length, WorkPolicy.Jobs.Length, "Mover não muda de aba.");
        }

        [Test]
        public void SaveFromBeforeReq231_PutsCribAndDeskWorkAboveTheNursery_WithItsSwitch()
        {
            var policy = new WorkPolicy();
            // Save antigo: 29 seções, o Berçário parado e no topo da fila, sem a obra dos berços nem a das carteiras.
            var enabled = new bool[(int)WorkSection.Cribs];
            var limits = new int[enabled.Length];
            for (int i = 0; i < enabled.Length; i++)
            {
                enabled[i] = true;
                limits[i] = WorkPolicy.Unlimited;
            }
            enabled[(int)WorkSection.Nursery] = false;
            var jobs = new System.Collections.Generic.List<byte> { (byte)WorkSection.Nursery };
            foreach (WorkSection section in WorkPolicy.DefaultJobOrder)
                if (section != WorkSection.Nursery && section != WorkSection.Cribs && section != WorkSection.Desks)
                    jobs.Add((byte)section);
            policy.Restore(enabled, limits);
            policy.RestoreOrder(jobs.ToArray(), null);

            Assert.IsFalse(policy.IsEnabled(WorkSection.Cribs), "A obra dos berços estava no Berçário parado.");
            Assert.IsFalse(policy.IsEnabled(WorkSection.Desks));
            Assert.AreEqual(WorkSection.Cribs, policy.JobOrder[0], "Logo acima do Berçário, onde a obra estava.");
            Assert.AreEqual(WorkSection.Desks, policy.JobOrder[1]);
            Assert.AreEqual(WorkSection.Nursery, policy.JobOrder[2]);
            CollectionAssert.AreEquivalent(WorkPolicy.Jobs, policy.JobOrder);

            policy.Move(WorkSection.Dig, -1);
            policy.ResetJobOrder();
            CollectionAssert.AreEqual(WorkPolicy.DefaultJobOrder, policy.JobOrder, "ORDEM PADRÃO da aba Produção.");
            Assert.IsFalse(policy.IsEnabled(WorkSection.Cribs), "A ordem padrão não mexe nos interruptores.");
        }

        [Test]
        public void RestoreOrder_IgnoresJunk_AndAppendsMissingSectionsInTheDefaultOrder()
        {
            var policy = new WorkPolicy();
            byte[] jobs = { (byte)WorkSection.Dig, 250, (byte)WorkSection.Dig, (byte)WorkSection.FoodDepot, (byte)WorkSection.Harvest };
            policy.RestoreOrder(jobs, null);
            Assert.AreEqual(WorkSection.Dig, policy.JobOrder[0]);
            Assert.AreEqual(WorkSection.Harvest, policy.JobOrder[1], "Valor desconhecido, repetido ou de outra aba fica de fora.");
            Assert.AreEqual(WorkSection.Repair, policy.JobOrder[2], "As que faltam vêm depois, na ordem padrão.");
            CollectionAssert.AreEquivalent(WorkPolicy.Jobs, policy.JobOrder);
            CollectionAssert.AreEqual(WorkPolicy.Depots, policy.DepotOrder, "Save antigo: ordem padrão.");
        }

        [Test]
        public void Orders_RoundTripThroughTheSave()
        {
            var settings = new TerrainSettings();
            var grid = new PixelGrid(settings.Width, settings.Height);
            TerrainLayout layout = TerrainGenerator.Generate(grid, settings, 99);
            var colony = new AntColony(grid, new ColonySettings(), layout, 99);
            colony.Work.Move(WorkSection.Dew, -1);
            colony.Work.Move(WorkSection.WasteRoom, -1);

            var stream = new MemoryStream();
            GameSnapshot.Capture(grid, colony, new RainSimulation(new RainSettings(), 99),
                                 new WaterSimulation(new WaterSettings(), grid, 99), 0, 99, 1.0).Write(stream);
            stream.Position = 0;
            GameSnapshot loaded = GameSnapshot.Read(stream);
            var grid2 = new PixelGrid(settings.Width, settings.Height);
            TerrainLayout layout2 = TerrainGenerator.Generate(grid2, settings, 99);
            loaded.ApplyTo(grid2);
            var colony2 = new AntColony(grid2, new ColonySettings(), layout2, 99);
            loaded.ApplyTo(colony2);

            CollectionAssert.AreEqual(colony.Work.JobOrder, colony2.Work.JobOrder);
            CollectionAssert.AreEqual(colony.Work.DepotOrder, colony2.Work.DepotOrder);
        }

        /// <summary>
        /// Itens soltos de dois tipos (terra e folha) com os dois depósitos pintados: a linha de cima da aba Depósitos recebe
        /// todas as formigas que pede antes de alguma ir buscar o item da linha de baixo, nas duas ordens.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void LooseItems_GoToTheTopDepotFirst(bool blocksFirst)
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            foreach (WorkSection section in WorkPolicy.Jobs)
                colony.Work.SetEnabled(section, section == WorkSection.PickItems);
            if (blocksFirst)
                colony.Work.Move(WorkSection.BlockDepot, -1);
            Assert.AreEqual(blocksFirst ? WorkSection.BlockDepot : WorkSection.FoodDepot, colony.Work.DepotOrder[0]);

            const int soil = 3, leaves = 3;
            for (int i = 0; i < soil; i++)
                Assert.IsTrue(grid.SetStored(83 + i, 1, StoredItems.Of(CellMaterial.Spoil)));
            for (int i = 0; i < leaves; i++)
                Assert.IsTrue(grid.SetStored(40 + i, 1, StoredItems.Of(CellMaterial.PlantLeaf)));

            // Um passo com Pegar itens parado: a demanda das seções é contada no começo do passo, com os campos da rodada
            // anterior; ligada depois, a fila do Trabalho já vê os itens (no primeiro passo, a ordem fixa pega o bloco solto).
            colony.Work.SetEnabled(WorkSection.PickItems, false);
            colony.Tick(Dt);
            colony.Tick(Dt);
            colony.Work.SetEnabled(WorkSection.PickItems, true);

            int topWanted = blocksFirst ? soil : leaves;
            StorageKind top = blocksFirst ? StorageKind.Blocks : StorageKind.Food;
            StorageKind bottom = blocksFirst ? StorageKind.Food : StorageKind.Blocks;
            bool sawTakers = false;
            for (int t = 0; t < 20; t++)
            {
                colony.Tick(Dt);
                int topTakers = 0, bottomTakers = 0;
                foreach (Ant a in colony.Ants)
                {
                    if (a.State != AntState.TakingStored || a.StoreUse != StoreUse.Loose)
                        continue;
                    if (a.LooseKind == top)
                        topTakers++;
                    else if (a.LooseKind == bottom)
                        bottomTakers++;
                }
                if (topTakers + bottomTakers == 0)
                    continue;
                // No passo em que saem (depois, quem já pegou o item sai da conta): a linha de cima primeiro.
                sawTakers = true;
                Assert.Greater(topTakers, 0, "A linha de cima recebe formiga primeiro.");
                if (bottomTakers > 0)
                    Assert.AreEqual(topWanted, topTakers, "Só sobra formiga para a linha de baixo com a de cima completa.");
                break;
            }
            Assert.IsTrue(sawTakers, "As formigas saem para buscar os itens soltos.");
        }

        /// <summary>
        /// Quicksave de 2026-12-13: Coleta acima de Pegar itens e Escavação, só grama do chão marcada para colher (nenhuma planta
        /// em pé marcada) e terra marcada perto do formigueiro. A linha da Coleta só tentava o corte da planta em pé; sem
        /// planta-alvo, a formiga descia a fila e a grama só saía pela busca da Escavação, depois da terra.
        /// </summary>
        [Test]
        public void MarkedGrass_FollowsTheHarvestPriority()
        {
            var grid = new PixelGrid(400, 40);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, 20);
                for (int y = 1; y <= 20; y++)
                    grid.Set(x, y, CellMaterial.Dirt);
            }
            for (int x = 10; x <= 380; x++)
            for (int y = 1; y <= 5; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 50; x <= 51; x++)
            for (int y = 6; y <= 20; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 88; x <= 98; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            for (int x = 20; x <= 30; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetWasteRoom(x, y, true, (byte)WasteMode.LeavesToNutrient));
            RoomLiningTests.LineAllRooms(grid);
            for (int x = 36; x <= 47; x++)
            for (int y = 6; y <= 10; y++)
                Assert.IsTrue(grid.SetMarked(x, y, true));
            for (int x = 140; x <= 151; x++)
            {
                grid.Set(x, 20, CellMaterial.Grass);
                Assert.IsTrue(grid.SetMarked(x, 20, true));
                Assert.IsTrue(grid.SetCollectMarked(x, 20, true));
            }
            AntColony colony = MakeColony(grid);
            while (colony.Work.PriorityOf(WorkSection.Harvest) > colony.Work.PriorityOf(WorkSection.PickItems))
                Assert.IsTrue(colony.Work.Move(WorkSection.Harvest, -1));

            int Grass()
            {
                int n = 0;
                for (int x = 140; x <= 151; x++)
                    n += grid.IsTurfCollectMarked(x, 20) ? 1 : 0;
                return n;
            }
            int markedDirt = grid.MarkedCount - Grass();
            bool done = false;
            for (float t = 0f; t < 300f && !done; t += Dt)
            {
                colony.Tick(Dt);
                done = Grass() == 0;
            }
            Assert.IsTrue(done, "As formigas colhem a grama marcada.");
            Assert.Greater(grid.MarkedCount, markedDirt / 2, "A grama veio antes da terra: a maior parte dela ainda estava marcada.");
        }

        // Mundo de StorageTests: corredor de x 10 a 100 (y 1 a 3), poço em x 50, sala de nutrientes em x 60..80 e da rainha
        // em x 88..98; depósito de alimentos em x 20..26 e de construção em x 30..36.
        static PixelGrid MakeWorld()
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
            for (int x = 60; x <= 80; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetNutrientRoom(x, y, true));
            for (int x = 88; x <= 98; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            PaintDepot(grid, StorageKind.Food, 20);
            PaintDepot(grid, StorageKind.Blocks, 30);
            return grid;
        }

        static void PaintDepot(PixelGrid grid, StorageKind kind, int minX)
        {
            for (int x = minX; x <= minX + 6; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, kind, true));
        }

        static AntColony MakeColony(PixelGrid grid)
        {
            var colony = new AntColony(grid, new ColonySettings(), Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, 2, 1);
            return colony;
        }
    }
}
