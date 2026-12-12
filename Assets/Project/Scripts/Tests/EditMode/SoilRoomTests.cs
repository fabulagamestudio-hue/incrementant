using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Área de resíduos de areia e água em terra fofa (REQ-120, pedido de 2026-12-06): 1 areia + 1 água da mesma área viram
    /// 1 terra fofa solta.
    /// </summary>
    public sealed class SoilRoomTests
    {
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);
        static readonly byte Soil = StoredItems.Of(CellMaterial.Spoil);

        /// <summary>Solo de terra até y = 20, corredor de x 10 a 100 (y 1 a 3), poço em x 50..51, área em x 10..16 e rainha em x 88..98.</summary>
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
            for (int x = 10; x <= 16; x++)
            for (int y = 1; y <= 3; y++)
                grid.SetWasteRoom(x, y, true, (byte)WasteMode.SandWaterToSoil);
            for (int x = 88; x <= 98; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        static AntColony MakeColony(PixelGrid grid)
        {
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3) { RaidsEnabled = false };
            colony.RestoreQueen(95, 2, 1);
            return colony;
        }

        static void Tick(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }

        static bool TickUntil(AntColony colony, System.Func<bool> condition, float maxSeconds)
        {
            for (float t = 0f; t < maxSeconds; t += Dt)
            {
                if (condition())
                    return true;
                colony.Tick(Dt);
            }
            return condition();
        }

        static int CountStored(PixelGrid grid, byte item, bool onlyWasteRoom = false)
        {
            int n = 0;
            RectInt area = grid.Active;
            for (int y = area.yMin; y < area.yMax; y++)
            for (int x = area.xMin; x < area.xMax; x++)
                n += grid.GetStored(x, y) == item && (!onlyWasteRoom || grid.IsWasteRoom(x, y)) ? 1 : 0;
            return n;
        }

        [Test]
        public void SandWithWater_BecomesOneLooseSoil_AndSandAloneWaits()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            Assert.IsTrue(grid.SetStored(12, 1, StoredItems.Sand));
            Assert.IsTrue(grid.SetStored(14, 2, StoredItems.Sand));
            Assert.IsTrue(grid.SetStored(13, 1, StoredItems.Water));
            colony.RestoreState(0, 0, 0f, new Ant[0]);
            float seconds = colony.RaidSettings.DirtWaterSeconds;

            Tick(colony, seconds - 1f);
            Assert.AreEqual(0, colony.SoilMixed, "Antes do tempo, nada muda.");

            Tick(colony, 2f);
            Assert.AreEqual(1, colony.SoilMixed, "Uma água só dá para uma areia.");
            Assert.AreEqual(1, CountStored(grid, Soil, onlyWasteRoom: true), "1 areia + 1 água, 1 terra fofa.");
            Assert.AreEqual(0, CountStored(grid, StoredItems.Water), "A água se gasta.");
            Assert.AreEqual(1, CountStored(grid, StoredItems.Sand), "A outra areia espera uma água.");

            Assert.IsTrue(grid.SetStored(16, 3, StoredItems.Water));
            Tick(colony, 2f);
            Assert.AreEqual(2, colony.SoilMixed, "Chegou água: a areia que esperava vira terra fofa.");
            Assert.AreEqual(0, CountStored(grid, StoredItems.Sand));
        }

        [Test]
        public void Workers_BringLooseSandAndWater_AndTheSoilLeavesTheArea()
        {
            PixelGrid grid = MakeWorld();
            // Salas já rebocadas: a construção vem antes das automatizações (decisão de 2026-10-22).
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);
            for (int x = 30; x <= 32; x++)
            {
                Assert.IsTrue(grid.SetStored(x, 1, StoredItems.Sand));
                Assert.IsTrue(grid.SetStored(x + 10, 1, StoredItems.Water));
            }
            colony.RestoreState(0, 0, 0f, new Ant[0]);
            for (int i = 0; i < 4; i++)
                colony.Spawn(AntRole.Worker);

            Assert.IsTrue(TickUntil(colony, () => colony.SoilMixed >= 3, colony.RaidSettings.DirtWaterSeconds + 300f),
                          $"As formigas levam areia e água à área e elas viram terra fofa (feitas {colony.SoilMixed}, " +
                          $"areia {colony.SoilRoomSand}, água {colony.SoilRoomWater}).");
            Assert.AreEqual(0, CountStored(grid, StoredItems.Sand), "Toda a areia foi gasta.");
            Assert.AreEqual(0, CountStored(grid, StoredItems.Water), "Toda a água foi gasta.");
            Assert.IsTrue(TickUntil(colony, () => CountStored(grid, Soil, onlyWasteRoom: true) == 0, 300f),
                          "A terra fofa é item solto: as formigas a tiram da área.");
        }

        [Test]
        public void TheCarrier_BringsSeveralSandsAndWatersPerTrip_FromTheDepots()
        {
            // Pedido do desenvolvedor em 2026-12-07: a carregadora leva os insumos à área, quantos puder por viagem.
            PixelGrid grid = MakeWorld();
            for (int x = 30; x <= 32; x++)
            for (int y = 1; y <= 3; y++)
            {
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Sand, true));
                Assert.IsTrue(grid.SetStorageRoom(x + 10, y, StorageKind.Water, true));
            }
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);
            for (int x = 30; x <= 32; x++)
            {
                Assert.IsTrue(grid.SetStored(x, 1, StoredItems.Sand));
                Assert.IsTrue(grid.SetStored(x + 10, 1, StoredItems.Water));
            }
            colony.RestoreState(0, 0, 0f, new Ant[0]);
            Ant carrier = colony.SpawnAt(AntRole.Carrier, 25, 1);

            int mostSand = 0, mostWater = 0;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                if (carrier.State == AntState.CarryingWaste && carrier.FarmItem == StoredItems.Sand)
                    mostSand = Mathf.Max(mostSand, carrier.CarriedCount);
                if (carrier.State == AntState.CarryingWaste && carrier.FarmItem == StoredItems.Water)
                    mostWater = Mathf.Max(mostWater, carrier.WaterLoad);
                return colony.SoilMixed >= 3;
            }, colony.RaidSettings.DirtWaterSeconds + 300f),
                $"A areia e a água viram terra fofa (feitas {colony.SoilMixed}, areia {colony.SoilRoomSand}, água {colony.SoilRoomWater}).");
            Assert.GreaterOrEqual(mostSand, 2, "Levou várias areias numa viagem.");
            Assert.GreaterOrEqual(mostWater, 2, "Levou várias águas numa viagem.");
        }

        /// <summary>Destinos da areia e da água (pedido do desenvolvedor em 2026-12-06): a área desligada não recebe nada.</summary>
        [Test]
        public void SoilRoomOffInTheSandList_GetsNoSand()
        {
            PixelGrid grid = MakeWorld();
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);
            for (int x = 30; x <= 32; x++)
            {
                Assert.IsTrue(grid.SetStored(x, 1, StoredItems.Sand));
                Assert.IsTrue(grid.SetStored(x + 10, 1, StoredItems.Water));
            }
            colony.RestoreState(0, 0, 0f, new Ant[0]);
            colony.Routing.SetEnabled(RouteTarget.SoilRoomSand, false);
            for (int i = 0; i < 4; i++)
                colony.Spawn(AntRole.Worker);

            Tick(colony, 120f);
            Assert.AreEqual(0, colony.SoilRoomSand, "Desligada na lista da areia, a área não pede areia.");
            Assert.AreEqual(0, colony.SoilMixed);

            colony.Routing.SetEnabled(RouteTarget.SoilRoomSand, true);
            // Sem depósito, a areia solta já foi ao despejo enquanto a área estava desligada: chega areia nova.
            for (int x = 30; x <= 32; x++)
                grid.SetStored(x, 1, StoredItems.Sand);
            Assert.IsTrue(TickUntil(colony, () => colony.SoilMixed >= 1, colony.RaidSettings.DirtWaterSeconds + 300f),
                          "Ligada de novo, a área volta a receber.");
        }

        /// <summary>Com o depósito de areia antes da área na lista, ela não tira a areia guardada nele.</summary>
        [Test]
        public void SandDepotBeforeTheSoilRoom_KeepsItsSand()
        {
            PixelGrid grid = MakeWorld();
            RoomLiningTests.LineAllRooms(grid);
            for (int x = 30; x <= 33; x++)
            for (int y = 1; y <= 3; y++)
                grid.SetStorageRoom(x, y, StorageKind.Sand, true);
            AntColony colony = MakeColony(grid);
            for (int x = 30; x <= 32; x++)
                Assert.IsTrue(grid.SetStored(x, 1, StoredItems.Sand));
            Assert.IsTrue(grid.SetStored(42, 1, StoredItems.Water));
            colony.RestoreState(0, 0, 0f, new Ant[0]);
            colony.Routing.Move(RouteTarget.SandDepot, -1);
            colony.Routing.Move(RouteTarget.SandDepot, -1);
            Assert.IsTrue(colony.Routing.Before(RouteTarget.SandDepot, RouteTarget.SoilRoomSand));
            for (int i = 0; i < 4; i++)
                colony.Spawn(AntRole.Worker);

            Tick(colony, 120f);
            Assert.AreEqual(0, colony.SoilRoomSand, "O depósito vem antes: a areia guardada fica nele.");
            Assert.AreEqual(3, CountStored(grid, StoredItems.Sand));

            colony.Routing.Reset(RouteResource.Sand);
            Assert.IsTrue(TickUntil(colony, () => colony.SoilMixed >= 1, colony.RaidSettings.DirtWaterSeconds + 300f),
                          "Na ordem padrão, a área volta a tirar do depósito.");
        }

        [Test]
        public void TheSoilMode_GoesToTheSave()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            Assert.IsTrue(grid.SetStored(12, 1, StoredItems.Sand));
            colony.RestoreState(0, 0, 0f, new Ant[0]);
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
            var loaded = MakeColony(loadedGrid);
            read.ApplyTo(loaded);

            Assert.AreEqual(WasteMode.SandWaterToSoil, loaded.WasteModeAt(12, 1));
            Assert.IsFalse(loadedGrid.IsQueenRoom(12, 1), "O bit do modo não vira sala da rainha.");
            Assert.IsTrue(loadedGrid.IsQueenRoom(95, 2));
            Assert.AreEqual(1, loaded.WasteCells, "A areia guardada volta a esperar a água.");
        }
    }
}
