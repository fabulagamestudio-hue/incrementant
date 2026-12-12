using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>Depósito de nutrientes (REQ-115): o nutriente pronto passa pelo depósito antes de ir à rainha.</summary>
    public sealed class NutrientDepotTests
    {
        const float Dt = 1f / 60f;
        const int Surface = 10;

        static TerrainLayout Layout => new TerrainLayout(20, new Vector2Int(20, 1), 50, 55);

        /// <summary>
        /// Corredor (y 1..3) com poço em x = 20, 6 nutrientes prontos na sala de nutrientes (x 30..35, y = 1) e o depósito de
        /// nutrientes pintado em x 44..47, y 1..2 (8 vagas).
        /// </summary>
        static PixelGrid MakeWorld(bool depot)
        {
            const int width = 60, height = 40;
            var grid = new PixelGrid(width, height);
            for (int x = 0; x < width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, Surface);
                for (int y = 1; y <= Surface; y++)
                    grid.Set(x, y, y == Surface ? CellMaterial.Grass : CellMaterial.Dirt);
            }
            for (int x = 2; x < width - 2; x++)
            for (int y = 1; y <= 3; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int y = 1; y <= Surface; y++)
                grid.Set(20, y, CellMaterial.Empty);
            for (int x = 30; x <= 35; x++)
            for (int y = 1; y <= 2; y++)
                grid.SetNutrientRoom(x, y, true);
            for (int x = 30; x <= 35; x++)
                Assert.IsTrue(grid.SetNutrient(x, 1, true));
            if (depot)
                for (int x = 44; x <= 47; x++)
                for (int y = 1; y <= 2; y++)
                    Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Nutrients, true));
            return grid;
        }

        static int StoredInDepot(PixelGrid grid)
        {
            int n = 0;
            for (int x = 44; x <= 47; x++)
            for (int y = 1; y <= 2; y++)
                if (grid.HasNutrient(x, y))
                    n++;
            return n;
        }

        [Test]
        public void ReadyNutrients_GoToTheDepotFirst_AndTheQueenIsFedFromIt()
        {
            PixelGrid grid = MakeWorld(depot: true);
            int placed = grid.NutrientCount;
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3);
            int before = colony.TotalNutrients;

            int maxStored = 0;
            bool fedBeforeStored = false;
            for (int i = 0; i < 60 * 400 && colony.TotalNutrients - before < placed; i++)
            {
                colony.Tick(Dt);
                int stored = StoredInDepot(grid);
                maxStored = Mathf.Max(maxStored, stored);
                if (maxStored == 0 && colony.TotalNutrients > before)
                    fedBeforeStored = true;
            }

            Assert.IsFalse(fedBeforeStored, "Com o depósito recebendo, nenhum nutriente vai à rainha sem passar por ele.");
            Assert.Greater(maxStored, 0, "Os nutrientes prontos são guardados no depósito.");
            Assert.AreEqual(placed, colony.TotalNutrients - before, "Do depósito, todos chegam à rainha.");
            Assert.AreEqual(0, grid.NutrientCount, "Sala e depósito esvaziam.");
        }

        [Test]
        public void WithTheDepotSectionStopped_NutrientsGoStraightToTheQueen()
        {
            PixelGrid grid = MakeWorld(depot: true);
            int placed = grid.NutrientCount;
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3);
            colony.Work.SetEnabled(WorkSection.NutrientDepot, false);
            int before = colony.TotalNutrients;

            for (int i = 0; i < 60 * 300 && colony.TotalNutrients - before < placed; i++)
            {
                colony.Tick(Dt);
                Assert.AreEqual(0, StoredInDepot(grid), "Depósito parado não recebe nada.");
            }

            Assert.AreEqual(placed, colony.TotalNutrients - before, "Sem o depósito recebendo, os nutrientes vão direto à rainha.");
        }
    }
}
