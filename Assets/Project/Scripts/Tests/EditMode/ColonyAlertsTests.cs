using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using Fabula.Incrementant.UI;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;
using Room = Fabula.Incrementant.Colony.PaintRoom;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Janela de avisos (2026-12-06): os blocos dizem por que a forja e a fundição não produzem e quando o sino segura as
    /// formigas. Mundo igual ao dos <see cref="WorkshopTests"/>: túnel em y 3-5 com piso de terra para as estruturas.
    /// </summary>
    public sealed class ColonyAlertsTests
    {
        const float Dt = 0.1f;
        const int Deep = 3;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        [Test]
        public void ForgeWithoutSmith_IsBlocked_UntilASmithExists()
        {
            PixelGrid grid = MakeWorld();
            PaintRoom(grid, StorageKind.Forge, 36);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);
            colony.RestoreAnvils(new[]
            {
                new AntColony.AnvilRecord
                {
                    X = 37, Y = Deep - 1, Side = (byte)FurnaceSide.Floor, Stone = Anvil.StoneCost, Water = Anvil.WaterCost,
                    Metal = (byte)CellMaterial.CopperOre,
                },
            });
            TickFor(colony, 2f);

            AlertGroup forge = Group(Build(colony, grid).Rooms, "brush.forge");
            Assert.IsNotNull(forge, "A forja pintada aparece na aba AMBIENTES.");
            Assert.AreEqual(AlertLevel.Blocked, forge.Worst);
            Assert.AreEqual(AlertRoomCategory.Production, forge.Category, "A forja entra no filtro PRODUÇÃO.");
            Assert.IsTrue(Has(forge, Loc.T("alerts.forge.nosmith")), "Sem ferreira, a forja está parada.");

            colony.SpawnAt(AntRole.Smith, 40, Deep);
            TickFor(colony, 1f);
            forge = Group(Build(colony, grid).Rooms, "brush.forge");
            Assert.IsTrue(forge == null || !Has(forge, Loc.T("alerts.forge.nosmith")), "Com a ferreira, o aviso some.");
        }

        [Test]
        public void RoomCategories_SplitTheEnvironmentsForTheFilters()
        {
            Assert.AreEqual(AlertRoomCategory.Production, ColonyAlerts.CategoryOf(Room.Queen));
            Assert.AreEqual(AlertRoomCategory.Production, ColonyAlerts.CategoryOf(Room.Kitchen));
            Assert.AreEqual(AlertRoomCategory.Storage, ColonyAlerts.CategoryOf(Room.SandStore));
            Assert.AreEqual(AlertRoomCategory.Storage, ColonyAlerts.CategoryOf(Room.Armory));
            Assert.AreEqual(AlertRoomCategory.Waste, ColonyAlerts.CategoryOf(Room.WasteSoil));
            Assert.AreEqual(AlertRoomCategory.Lookout, ColonyAlerts.CategoryOf(Room.SpitterPost));
        }

        [Test]
        public void FurnaceWithoutLitter_SaysWhatIsMissing_AndClearsWhenLitterExists()
        {
            PixelGrid grid = MakeWorld();
            PaintRoom(grid, StorageKind.Smelter, 28);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);
            colony.RestoreFurnaces(new[]
            {
                new AntColony.FurnaceRecord
                {
                    X = 29, Y = Deep - 1, Side = (byte)FurnaceSide.Floor, Stone = Furnace.StoneCost, Sand = Furnace.SandCost,
                    Water = Furnace.WaterCost,
                },
            });
            colony.SpawnAt(AntRole.Worker, 60, Deep);
            TickFor(colony, 2f);

            AlertGroup smelter = Group(Build(colony, grid).Rooms, "brush.smelter");
            Assert.IsNotNull(smelter);
            Assert.IsTrue(Has(smelter, Loc.T("alerts.item.litter")), "O forno pronto pede serapilheira e não há nenhuma.");
            Assert.AreEqual(AlertLevel.Blocked, smelter.Worst);

            Assert.IsTrue(grid.SetStored(60, Deep, StoredItems.Litter));
            TickFor(colony, 1f);
            smelter = Group(Build(colony, grid).Rooms, "brush.smelter");
            Assert.IsTrue(smelter == null || !Has(smelter, Loc.T("alerts.item.litter")), "Com serapilheira ao alcance, a falta some.");
        }

        [Test]
        public void RecallBell_BlocksTheGeneralGroup()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.SpawnAt(AntRole.Worker, 60, Deep);
            colony.Recalled = true;
            TickFor(colony, 0.5f);

            ColonyAlerts alerts = Build(colony, grid);
            Assert.AreEqual(Loc.T("alerts.group.general"), alerts.Ants[0].Title, "O pior bloco vem primeiro.");
            Assert.AreEqual(AlertLevel.Blocked, alerts.Ants[0].Worst);
            Assert.IsTrue(Has(alerts.Ants[0], Loc.T("alerts.ants.recalled")));
            Assert.IsTrue(alerts.AnyBlocked);
            Assert.Greater(alerts.Problems, 0);
        }

        // ---------------------------------------------------------------- apoio

        static ColonyAlerts Build(AntColony colony, PixelGrid grid)
        {
            var alerts = new ColonyAlerts();
            alerts.Build(colony, grid);
            return alerts;
        }

        static AlertGroup Group(System.Collections.Generic.List<AlertGroup> groups, string nameKey)
        {
            string title = Loc.T(nameKey).ToUpperInvariant();
            foreach (AlertGroup g in groups)
                if (g.Title == title)
                    return g;
            return null;
        }

        static bool Has(AlertGroup group, string part)
        {
            foreach (string line in group.Lines)
                if (line.Contains(part))
                    return true;
            return false;
        }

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
            for (int y = Deep; y <= Deep + 2; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 50; x <= 51; x++)
            for (int y = Deep + 3; y <= 20; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 88; x <= 98; x++)
            for (int y = Deep; y <= Deep + 2; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        static void PaintRoom(PixelGrid grid, StorageKind kind, int minX)
        {
            for (int x = minX; x <= minX + 6; x++)
            for (int y = Deep; y <= Deep + 2; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, kind, true));
        }

        static AntColony MakeColony(PixelGrid grid)
        {
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, Deep + 1, 1);
            return colony;
        }

        static void TickFor(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }
    }
}
