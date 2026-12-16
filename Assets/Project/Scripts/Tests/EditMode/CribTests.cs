using System;
using System.Collections.Generic;
using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.UI;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Berços do berçário (REQ-196, etapa 1; documento 53, decisões do desenvolvedor em 2026-12-11): o berçário ganha lugares
    /// de berço como as camas do hospital, construídos com 2 folhas e 1 terra fofa pela comum e pela cuidadora. O posto é
    /// obrigatório: sem berço pronto a rainha não põe, as vagas são o menor entre a área e 2 por berço, e o ovo vai a um berço.
    /// </summary>
    public sealed class CribTests
    {
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(20, new Vector2Int(20, 2), 30, 35);

        /// <summary>
        /// Primeiro passo (os lugares de berço aparecem) e os berços restaurados prontos, como num save com a obra feita. Para os
        /// testes de cria que não são sobre a obra.
        /// </summary>
        internal static void BuildCribs(AntColony colony)
        {
            colony.Tick(Dt);
            var records = new List<AntColony.CribRecord>();
            foreach (Crib c in colony.Cribs)
                records.Add(AntColony.CribRecord.Built(c.MouthX, c.MouthY));
            colony.RestoreCribs(records);
            colony.Tick(Dt);
        }

        /// <summary>Solo de terra até y = 20, corredor de x = 2 a 57 (y 1 a 8), berçário em x 10..30 (y 1 a 3) e a sala da rainha.</summary>
        static PixelGrid MakeWorld(int nurseryWidth = 21)
        {
            var grid = new PixelGrid(60, 24);
            for (int x = 0; x < 60; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, 20);
                for (int y = 1; y <= 20; y++)
                    grid.Set(x, y, CellMaterial.Dirt);
            }
            for (int x = 2; x < 58; x++)
            for (int y = 1; y <= 8; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 10; x < 10 + nurseryWidth; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetNurseryRoom(x, y, true));
            for (int x = 40; x < 44; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        /// <summary>Depósito de alimentos (folhas) em x 33..37 e de construção (terra fofa) em x 46..50, fora do berçário.</summary>
        static void PaintDepots(PixelGrid grid)
        {
            for (int y = 1; y <= 3; y++)
            {
                for (int x = 33; x <= 37; x++)
                    Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Food, true));
                for (int x = 46; x <= 50; x++)
                    Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Blocks, true));
            }
        }

        static AntColony MakeColony(PixelGrid grid, int nutrients = 200)
        {
            var colony = new AntColony(grid, BroodTests.CycleSettings(), Layout, seed: 1) { RaidsEnabled = false };
            colony.Tree.Restore(QueenTree.LegacyMask | 1UL << (int)QueenNode.N0);
            colony.RestoreQueen(42, 1, 1);
            colony.RestoreNutrients(nutrients, 0, 0);
            return colony;
        }

        static bool TickUntil(AntColony colony, Func<bool> done, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                colony.Tick(Dt);
                if (done())
                    return true;
            }
            return false;
        }

        [Test]
        public void TheNursery_GetsCribSites_AndWithoutABuiltCrib_TheQueenDoesNotLay()
        {
            AntColony colony = MakeColony(MakeWorld());
            colony.Spawn(AntRole.Worker);
            for (int i = 0; i < 30; i++)
                colony.Tick(Dt);

            Assert.GreaterOrEqual(colony.Cribs.Count, 1, "63 células de vão: lugares de berço.");
            Assert.LessOrEqual(colony.Cribs.Count, 63 / AntColony.CellsPerCrib);
            Assert.AreEqual(0, colony.BuiltCribs, "Sem folha nem terra fofa no mapa, os berços ficam em obra.");
            Assert.Greater(colony.NurseryAreaSlots, 0, "A área do berçário daria vagas.");
            Assert.AreEqual(0, colony.NurserySlots, "Mas sem berço pronto não há vaga de cria.");
            Assert.IsTrue(colony.NurseryNeedsCrib);
            Assert.AreEqual(BreedingState.WaitingNursery, colony.Breeding);
            Assert.AreEqual(0, colony.Brood.Count, "A rainha não põe ovo sem berço.");
        }

        [Test]
        public void Cribs_AreBuiltWithTwoLeavesAndOneLooseSoil_SeveralAtTheSameTime()
        {
            PixelGrid grid = MakeWorld();
            PaintDepots(grid);
            StockEveryCrib(grid);
            AntColony colony = MakeColony(grid);
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            for (int i = 0; i < 3; i++)
                colony.Spawn(AntRole.Worker);
            colony.Tick(Dt);

            Crib first = colony.Cribs[0];
            Assert.IsFalse(first.Built, "O berço começa em obra.");
            Assert.AreEqual(CribNeed.Leaf, first.Need, "Primeiro as folhas.");
            // Vários berços em obra ao mesmo tempo, um item por vez em cada (decisão do desenvolvedor em 2026-12-12).
            int mostAtOnce = 0;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                int started = 0;
                foreach (Crib c in colony.Cribs)
                    started += !c.Built && c.Leaf + c.Soil > 0 ? 1 : 0;
                mostAtOnce = Mathf.Max(mostAtOnce, started);
                return colony.CribsBuilt == colony.Cribs.Count;
            }, 300f), "2 folhas e 1 terra fofa por berço: todos ficam prontos.");
            Assert.GreaterOrEqual(mostAtOnce, 2, "Mais de um berço esteve em obra ao mesmo tempo.");
            colony.Tick(Dt);
            colony.Tick(Dt);
            int built = colony.BuiltCribs;
            Assert.AreEqual(Mathf.Min(colony.NurseryAreaSlots, built * Crib.Capacity), colony.NurserySlots, "2 vagas por berço pronto.");
            Assert.AreEqual(built * Crib.Capacity, colony.CribSpotCount);
        }

        /// <summary>2 folhas por berço (x 33..37, y 1..2) e 1 terra fofa (x 46..50, y 1) nos depósitos: dá para os 5 lugares.</summary>
        static void StockEveryCrib(PixelGrid grid)
        {
            for (int x = 33; x <= 37; x++)
            {
                Assert.IsTrue(grid.SetStored(x, 1, StoredItems.Of(x == 33 ? CellMaterial.PlantGrass : CellMaterial.PlantLeaf)));
                Assert.IsTrue(grid.SetStored(x, 2, StoredItems.Of(CellMaterial.PlantLeaf)));
            }
            for (int x = 46; x <= 50; x++)
                Assert.IsTrue(grid.SetStored(x, 1, StoredItems.Of(CellMaterial.Spoil)));
        }

        [Test]
        public void TheCribIsBuiltByTheNurse_AsWell()
        {
            PixelGrid grid = MakeWorld();
            PaintDepots(grid);
            StockEveryCrib(grid);
            AntColony colony = MakeColony(grid);
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            Ant nurse = colony.Spawn(AntRole.Nurse);
            bool nurseBuilt = false;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                nurseBuilt |= nurse.State == AntState.TendingCrib;
                return colony.CribsBuilt == colony.Cribs.Count;
            }, 300f), "Os berços ficam prontos; qualquer pedaço de planta serve de folha.");
            Assert.IsTrue(nurseBuilt, "A cuidadora também levou item à obra.");

        }

        /// <summary>Primeiro passo e o primeiro lugar com a obra dada (o berço da vez: o de mais itens entregues).</summary>
        static Crib StartCrib(AntColony colony, int leaf, int soil)
        {
            colony.Tick(Dt);
            Crib first = colony.Cribs[0];
            colony.RestoreCribs(new List<AntColony.CribRecord>
            {
                new AntColony.CribRecord { X = first.MouthX, Y = first.MouthY, Leaf = (byte)leaf, Soil = (byte)soil },
            });
            colony.Tick(Dt);
            return colony.Cribs[0];
        }

        [Test]
        public void WithoutDepots_AHarvestedPlant_GoesToTheCrib()
        {
            // Começo de jogo (opção A do desenvolvedor em 2026-12-11): sem folha guardada, a planta colhida vai ao berço.
            AntColony colony = MakeColony(MakeWorld());
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            Ant carrier = colony.Spawn(AntRole.Worker);
            Crib crib = StartCrib(colony, leaf: 1, soil: 0);
            Assert.AreEqual(CribNeed.Leaf, crib.Need);
            carrier.PickUp(CellMaterial.PlantGrass, 128);
            carrier.State = AntState.Carrying;
            Assert.IsTrue(TickUntil(colony, () => crib.Leaf == Crib.LeafCost, 120f), "A planta na mão foi para o berço.");
        }

        [Test]
        public void WithoutDepots_DugSoil_GoesToTheCrib()
        {
            PixelGrid grid = MakeWorld();
            for (int x = 52; x <= 55; x++)
                Assert.IsTrue(grid.SetMarked(x, 9, true));
            AntColony colony = MakeColony(grid);
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            colony.Spawn(AntRole.Worker);
            colony.Spawn(AntRole.Worker);
            Crib crib = StartCrib(colony, leaf: Crib.LeafCost, soil: 0);
            Assert.AreEqual(CribNeed.Soil, crib.Need);
            Assert.IsTrue(TickUntil(colony, () => crib.Built, 300f), "A terra cavada virou a terra fofa do berço.");
        }

        [Test]
        public void WithoutDepots_SoilComesFromTheOutsidePile()
        {
            PixelGrid grid = MakeWorld();
            // Poço até a superfície e a pilha de fora (terra despejada sobre a superfície).
            for (int y = 9; y <= 20; y++)
                grid.Set(5, y, CellMaterial.Empty);
            for (int x = 8; x <= 12; x++)
            for (int y = 21; y <= 22; y++)
                grid.Set(x, y, CellMaterial.Spoil);
            AntColony colony = MakeColony(grid);
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            colony.Spawn(AntRole.Worker);
            Crib crib = StartCrib(colony, leaf: Crib.LeafCost, soil: 0);
            Assert.IsTrue(TickUntil(colony, () => crib.Built, 300f), "A comum buscou a terra fofa na pilha de fora.");
            Assert.Greater(colony.SoilFromPile, 0);
        }

        [Test]
        public void NurserySlots_AreTheSmallerOfTheAreaAndTheBuiltCribs()
        {
            AntColony colony = MakeColony(MakeWorld());
            BuildCribs(colony);
            int built = colony.BuiltCribs;
            Assert.Greater(built, 0);
            Assert.AreEqual(Mathf.Min(colony.NurseryAreaSlots, built * Crib.Capacity), colony.NurserySlots);

            // Só um berço pronto: ele é o limite.
            var one = new List<AntColony.CribRecord> { AntColony.CribRecord.Built(colony.Cribs[0].MouthX, colony.Cribs[0].MouthY) };
            colony.RestoreCribs(one);
            colony.Tick(Dt);
            colony.Tick(Dt);
            Assert.AreEqual(1, colony.BuiltCribs);
            Assert.AreEqual(Mathf.Min(colony.NurseryAreaSlots, Crib.Capacity), colony.NurserySlots);
        }

        [Test]
        public void TheEgg_IsCarriedToACrib()
        {
            AntColony colony = MakeColony(MakeWorld());
            colony.Spawn(AntRole.Worker);
            BuildCribs(colony);
            Assert.IsTrue(TickUntil(colony, () => colony.Brood.Count > 0 && colony.Brood.Brood[0].Phase == EggPhase.Placed, 300f),
                "A rainha põe com berço pronto e a comum leva o ovo.");
            BroodRecord egg = colony.Brood.Brood[0];
            Assert.Less(egg.Slot, colony.CribSpotCount, "O ovo ficou num ponto de berço.");
            Vector2Int spot = colony.NurserySpots[egg.Slot];
            bool inCrib = false;
            foreach (Crib c in colony.Cribs)
                inCrib |= c.Built && (c.Spot(0) == spot || c.Spot(1) == spot);
            Assert.IsTrue(inCrib, "O ponto é de um berço pronto.");
        }

        [Test]
        public void OldBrood_WithoutACrib_StillGrows()
        {
            // Save de antes do REQ-196: a cria já no berçário termina o ciclo no chão; só o ovo novo espera berço.
            AntColony colony = MakeColony(MakeWorld());
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            colony.Spawn(AntRole.Nurse);
            colony.Tick(Dt);
            colony.RestoreBrood(new[] { new BroodRecord { Role = AntRole.Worker, Stage = BroodStage.Pupa, Remaining = 3f } }, 0f);
            int ants = colony.Ants.Count;
            Assert.IsTrue(TickUntil(colony, () => colony.Ants.Count == ants + 1, 120f), "A pupa antiga nasce sem berço.");
        }

        [Test]
        public void Cribs_SurviveSaveAndLoad()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            Assert.GreaterOrEqual(colony.Cribs.Count, 2);
            var records = new List<AntColony.CribRecord>
            {
                AntColony.CribRecord.Built(colony.Cribs[0].MouthX, colony.Cribs[0].MouthY),
                new AntColony.CribRecord { X = colony.Cribs[1].MouthX, Y = colony.Cribs[1].MouthY, Leaf = 1 },
            };
            colony.RestoreCribs(records);

            var rain = new RainSimulation(new RainSettings(), 3);
            var water = new WaterSimulation(new WaterSettings(), grid, 3);
            GameSnapshot snapshot = GameSnapshot.Capture(grid, colony, rain, water, 0, 3, 10.0);
            var stream = new MemoryStream();
            snapshot.Write(stream);
            stream.Position = 0;
            GameSnapshot read = GameSnapshot.Read(stream);
            var loadedGrid = new PixelGrid(grid.Width, grid.Height);
            for (int x = 0; x < grid.Width; x++)
                loadedGrid.SetSurfaceY(x, grid.GetSurfaceY(x));
            read.ApplyTo(loadedGrid);
            var loaded = new AntColony(loadedGrid, BroodTests.CycleSettings(), Layout, seed: 3) { RaidsEnabled = false };
            read.ApplyTo(loaded);

            Assert.AreEqual(2, loaded.Cribs.Count);
            Assert.IsTrue(loaded.Cribs[0].Built, "O berço pronto volta pronto (versão 58).");
            Assert.IsFalse(loaded.Cribs[1].Built);
            Assert.AreEqual(1, loaded.Cribs[1].Leaf, "A obra entregue volta.");
            Assert.AreEqual(0, loaded.Cribs[1].Soil);
            loaded.Tick(Dt);
            Assert.AreEqual(records[0].X, loaded.Cribs[0].MouthX, "Os berços do save ficam no lugar; o corte só completa a conta.");
            Assert.AreEqual(records[1].X, loaded.Cribs[1].MouthX);
            Assert.AreEqual(1, loaded.BuiltCribs);
            Assert.AreEqual(Crib.Capacity, loaded.CribSpotCount);
        }

        [Test]
        public void CribWork_IsItsOwnSection_AndStopsWhenItIsOff()
        {
            PixelGrid grid = MakeWorld();
            PaintDepots(grid);
            StockEveryCrib(grid);
            AntColony colony = MakeColony(grid);
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            for (int i = 0; i < 3; i++)
                colony.Spawn(AntRole.Worker);
            // REQ-231: a obra dos berços saiu do Berçário. Parada, ninguém leva item, com o Berçário ligado.
            colony.Work.SetEnabled(WorkSection.Cribs, false);
            for (int i = 0; i < 300; i++)
                colony.Tick(Dt);
            Assert.IsTrue(colony.Work.IsEnabled(WorkSection.Nursery));
            foreach (Crib c in colony.Cribs)
                Assert.AreEqual(0, c.Leaf + c.Soil, "Obra dos berços parada: o berço não recebe item.");

            colony.Work.SetEnabled(WorkSection.Cribs, true);
            bool counted = false;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                counted |= colony.WorkersIn(WorkSection.Cribs) > 0;
                foreach (Crib c in colony.Cribs)
                    if (c.Leaf + c.Soil > 0)
                        return true;
                return false;
            }, 60f), "Ligada, a obra anda.");
            Assert.IsTrue(counted, "Quem leva item ao berço conta na seção Obra dos berços.");
        }

        [Test]
        public void ProductionReport_ListsTheCribs_AndStopsTheRowWithoutAnythingStored()
        {
            // Com folha e terra fofa guardadas: a linha tem pedido, mostra o guardado e a ficha tem um berço por linha.
            PixelGrid grid = MakeWorld();
            PaintDepots(grid);
            StockEveryCrib(grid);
            AntColony colony = MakeColony(grid);
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            colony.Tick(Dt);
            colony.Tick(Dt);
            var report = new ProductionReport();
            report.Build(colony, grid);
            ProductionRow row = report.Rows[(int)WorkSection.Cribs];
            Assert.IsTrue(row.HasRequest, "Berço em obra é pedido.");
            Assert.AreNotEqual(ProductionState.Blocked, row.State, "Há folha guardada.");
            StringAssert.Contains("(", row.Needs, "PRECISA traz o guardado entre parênteses.");
            var details = new List<ProductionDetail>();
            Assert.IsTrue(report.Details(colony, grid, WorkSection.Cribs, details));
            Assert.AreEqual(colony.Cribs.Count, details.Count, "Uma linha por berço.");
            Assert.IsFalse(report.Rows[(int)WorkSection.Furnace].HasRequest, "Sem fundição, a linha fica escondida.");

            // Sem nada guardado e ninguém trabalhando: PARADA.
            PixelGrid empty = MakeWorld();
            AntColony bare = MakeColony(empty);
            bare.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            bare.Tick(Dt);
            report.Build(bare, empty);
            Assert.AreEqual(ProductionState.Blocked, report.Rows[(int)WorkSection.Cribs].State);
            bare.Work.SetEnabled(WorkSection.Cribs, false);
            report.Build(bare, empty);
            Assert.AreEqual(ProductionState.Off, report.Rows[(int)WorkSection.Cribs].State);
        }
    }
}
