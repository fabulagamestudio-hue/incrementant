using System.Linq;
using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>Destinos dos recursos (REQ-116): ordem de prioridade e destinos ligados por recurso.</summary>
    public sealed class ResourceRoutingTests
    {
        // ---------------------------------------------------------------- modelo

        [Test]
        public void Defaults_KeepTheOldOrder_AndMoveSwapsWithTheNeighbour()
        {
            var routing = new ResourceRouting();
            CollectionAssert.AreEqual(new[] { RouteTarget.Build, RouteTarget.BlockDepot, RouteTarget.DirtRoom },
                                      routing.Order(RouteResource.Soil));
            CollectionAssert.AreEqual(new[] { RouteTarget.Kitchen, RouteTarget.NutrientDepot, RouteTarget.Queen },
                                      routing.Order(RouteResource.Nutrient), "REQ-117: a cozinha vem primeiro.");
            Assert.IsTrue(routing.IsEnabled(RouteTarget.Queen));

            routing.Move(RouteTarget.DirtRoom, -1);
            CollectionAssert.AreEqual(new[] { RouteTarget.Build, RouteTarget.DirtRoom, RouteTarget.BlockDepot },
                                      routing.Order(RouteResource.Soil));
            Assert.IsTrue(routing.Before(RouteTarget.DirtRoom, RouteTarget.BlockDepot));
            int version = routing.Version;
            routing.Move(RouteTarget.Build, -1);
            Assert.AreEqual(version, routing.Version, "O primeiro não sobe mais.");

            routing.SetEnabled(RouteTarget.Queen, false);
            routing.Reset();
            Assert.IsTrue(routing.IsEnabled(RouteTarget.Queen));
            Assert.AreEqual(RouteTarget.BlockDepot, routing.Order(RouteResource.Soil)[1]);
        }

        [Test]
        public void Restore_IgnoresUnknownValues_AndPutsMissingTargetsInTheirDefaultPlace()
        {
            var routing = new ResourceRouting();
            // Save com a terra invertida, sem a sala TA (destino "novo"), um valor desconhecido e um repetido.
            routing.Restore(new byte[] { (byte)RouteTarget.BlockDepot, 200, (byte)RouteTarget.Build, (byte)RouteTarget.BlockDepot,
                                         (byte)RouteTarget.Queen, (byte)RouteTarget.NutrientDepot },
                            new[] { true, false });
            CollectionAssert.AreEqual(new[] { RouteTarget.BlockDepot, RouteTarget.Build, RouteTarget.DirtRoom },
                                      routing.Order(RouteResource.Soil));
            CollectionAssert.AreEqual(new[] { RouteTarget.Kitchen, RouteTarget.Queen, RouteTarget.NutrientDepot },
                                      routing.Order(RouteResource.Nutrient), "Save da versão 37: a cozinha entra na posição padrão.");
            Assert.IsFalse(routing.IsEnabled(RouteTarget.BlockDepot));
            Assert.IsTrue(routing.IsEnabled(RouteTarget.DirtRoom), "Destino que o save não tem volta ligado.");

            routing.Restore(System.Array.Empty<byte>(), null);
            Assert.AreEqual(RouteTarget.Build, routing.Order(RouteResource.Soil)[0], "Save antigo: ordem padrão.");
        }

        [Test]
        public void SandAndWater_HaveTheirOwnLists_AndOldSavesGetThemInTheDefaultOrder()
        {
            var routing = new ResourceRouting();
            CollectionAssert.AreEqual(new[] { RouteTarget.KitchenSand, RouteTarget.SoilRoomSand, RouteTarget.SandDepot },
                                      routing.Order(RouteResource.Sand));
            CollectionAssert.AreEqual(new[] { RouteTarget.KitchenWater, RouteTarget.SoilRoomWater, RouteTarget.WaterDepot },
                                      routing.Order(RouteResource.Water));
            Assert.AreEqual(RouteResource.Water, ResourceRouting.ResourceOf(RouteTarget.WaterDepot));

            // Save de antes das listas da areia e da água (só terra e nutriente).
            routing.Restore(new byte[] { (byte)RouteTarget.Build, (byte)RouteTarget.BlockDepot, (byte)RouteTarget.DirtRoom,
                                         (byte)RouteTarget.Kitchen, (byte)RouteTarget.NutrientDepot, (byte)RouteTarget.Queen },
                            new[] { true, true, true, true, true, true });
            CollectionAssert.AreEqual(new[] { RouteTarget.KitchenSand, RouteTarget.SoilRoomSand, RouteTarget.SandDepot },
                                      routing.Order(RouteResource.Sand));
            Assert.IsTrue(routing.IsEnabled(RouteTarget.WaterDepot), "Destino novo volta ligado.");

            routing.Move(RouteTarget.WaterDepot, -1);
            routing.SetEnabled(RouteTarget.KitchenWater, false);
            routing.Export(out byte[] order, out bool[] enabled);
            var loaded = new ResourceRouting();
            loaded.Restore(order, enabled);
            CollectionAssert.AreEqual(routing.Order(RouteResource.Water), loaded.Order(RouteResource.Water));
            Assert.IsFalse(loaded.IsEnabled(RouteTarget.KitchenWater));
        }

        // ---------------------------------------------------------------- nutriente

        const float NutrientDt = 1f / 60f;
        static TerrainLayout NutrientLayout => new TerrainLayout(20, new Vector2Int(20, 1), 50, 55);

        /// <summary>O mesmo mundo do NutrientDepotTests: 6 nutrientes prontos e o depósito de nutrientes com 8 vagas.</summary>
        static PixelGrid MakeNutrientWorld()
        {
            const int width = 60, height = 40, surface = 10;
            var grid = new PixelGrid(width, height);
            for (int x = 0; x < width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, surface);
                for (int y = 1; y <= surface; y++)
                    grid.Set(x, y, y == surface ? CellMaterial.Grass : CellMaterial.Dirt);
            }
            for (int x = 2; x < width - 2; x++)
            for (int y = 1; y <= 3; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int y = 1; y <= surface; y++)
                grid.Set(20, y, CellMaterial.Empty);
            for (int x = 30; x <= 35; x++)
            for (int y = 1; y <= 2; y++)
                grid.SetNutrientRoom(x, y, true);
            for (int x = 30; x <= 35; x++)
                Assert.IsTrue(grid.SetNutrient(x, 1, true));
            for (int x = 44; x <= 47; x++)
            for (int y = 1; y <= 2; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Nutrients, true));
            return grid;
        }

        static int StoredNutrients(PixelGrid grid)
        {
            int n = 0;
            for (int x = 44; x <= 47; x++)
            for (int y = 1; y <= 2; y++)
                if (grid.HasNutrient(x, y))
                    n++;
            return n;
        }

        [Test]
        public void QueenBeforeTheDepot_NutrientsGoStraightToHer()
        {
            PixelGrid grid = MakeNutrientWorld();
            int placed = grid.NutrientCount;
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), NutrientLayout, seed: 3);
            colony.Routing.Move(RouteTarget.Queen, -1);
            int before = colony.TotalNutrients;

            for (int i = 0; i < 60 * 300 && colony.TotalNutrients - before < placed; i++)
            {
                colony.Tick(NutrientDt);
                Assert.AreEqual(0, StoredNutrients(grid), "Com a rainha antes, o depósito não recebe nada.");
            }

            Assert.AreEqual(placed, colony.TotalNutrients - before, "Todos chegam à rainha.");
        }

        [Test]
        public void QueenOff_NutrientsAreStored_AndNobodyFeedsHer()
        {
            PixelGrid grid = MakeNutrientWorld();
            int placed = grid.NutrientCount;
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), NutrientLayout, seed: 3);
            colony.Routing.SetEnabled(RouteTarget.Queen, false);
            int before = colony.TotalNutrients;

            for (int i = 0; i < 60 * 300 && StoredNutrients(grid) < placed; i++)
                colony.Tick(NutrientDt);

            Assert.AreEqual(placed, StoredNutrients(grid), "Todos os nutrientes são guardados.");
            for (int i = 0; i < 60 * 30; i++)
                colony.Tick(NutrientDt);
            Assert.AreEqual(before, colony.TotalNutrients, "Com a rainha desligada, ninguém a alimenta.");
            Assert.AreEqual(placed, grid.NutrientCount, "Nenhum nutriente some.");
        }

        /// <summary>
        /// REQ-149: o nutriente melhor tem lista própria. Com a rainha desligada só na lista do comum, os comuns são guardados e
        /// ninguém os leva a ela, mas os melhores continuam chegando (passando pelo depósito, a ordem padrão do melhor).
        /// </summary>
        [Test]
        public void RichNutrient_ReachesTheQueen_WithTheCommonQueenOff()
        {
            PixelGrid grid = MakeNutrientWorld();
            for (int x = 30; x <= 32; x++)
            {
                grid.SetNutrient(x, 1, false);
                Assert.IsTrue(grid.PutNutrient(x, 1, rich: true));
            }
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), NutrientLayout, seed: 3);
            colony.Routing.SetEnabled(RouteTarget.Queen, false);
            int before = colony.TotalNutrients;
            int richValue = 3 * AntColony.RichNutrientValue;

            for (int i = 0; i < 60 * 300 && (colony.TotalNutrients - before < richValue || StoredNutrients(grid) < 3); i++)
                colony.Tick(NutrientDt);
            for (int i = 0; i < 60 * 30; i++)
                colony.Tick(NutrientDt);

            Assert.AreEqual(richValue, colony.TotalNutrients - before, "Só os 3 melhores chegam à rainha (5 cada).");
            Assert.AreEqual(3, StoredNutrients(grid), "Os 3 comuns ficam guardados.");
            Assert.AreEqual(0, grid.RichNutrientCount, "Nenhum melhor fica no mapa.");
        }

        /// <summary>
        /// REQ-157: o aviso de nutrientes da rainha (o "+N" do HUD) traz o valor creditado, e não um por nutriente: cada
        /// nutriente poderoso entra com 5, e a soma dos avisos é o que o saldo ganhou.
        /// </summary>
        [Test]
        public void QueenCreditedEvent_CarriesTheRichValue()
        {
            PixelGrid grid = MakeNutrientWorld();
            for (int x = 30; x <= 32; x++)
            {
                grid.SetNutrient(x, 1, false);
                Assert.IsTrue(grid.PutNutrient(x, 1, rich: true));
            }
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), NutrientLayout, seed: 3);
            colony.Routing.SetEnabled(RouteTarget.Queen, false);
            int before = colony.TotalNutrients;
            int shown = 0, smallest = int.MaxValue;
            colony.QueenNutrientsCredited += (amount, cell) => { shown += amount; smallest = Mathf.Min(smallest, amount); };
            int richValue = 3 * AntColony.RichNutrientValue;

            for (int i = 0; i < 60 * 300 && colony.TotalNutrients - before < richValue; i++)
                colony.Tick(NutrientDt);

            Assert.AreEqual(richValue, colony.TotalNutrients - before, "Os 3 poderosos chegam à rainha.");
            Assert.AreEqual(colony.TotalNutrients - before, shown, "O número mostrado soma o que entrou no saldo.");
            Assert.GreaterOrEqual(smallest, AntColony.RichNutrientValue, "Cada aviso traz pelo menos um poderoso inteiro (5), não 1.");
        }

        /// <summary>
        /// Cogumelo luminoso como nutriente (pedido do desenvolvedor em 2026-12-09): a rainha na lista do cogumelo começa
        /// desligada (também depois de ORDEM PADRÃO e em save antigo) e, desligada, ninguém leva cogumelo a ela.
        /// </summary>
        [Test]
        public void MushroomQueen_StartsOff_EvenAfterResetAndOldSaves()
        {
            var routing = new ResourceRouting();
            CollectionAssert.AreEqual(new[] { RouteTarget.MushroomQueen }, routing.Order(RouteResource.Mushroom));
            Assert.IsFalse(routing.IsEnabled(RouteTarget.MushroomQueen), "Colônia nova: desligado.");
            routing.SetEnabled(RouteTarget.MushroomQueen, true);
            routing.Reset();
            Assert.IsFalse(routing.IsEnabled(RouteTarget.MushroomQueen), "ORDEM PADRÃO: desligado.");

            // Save de antes do cogumelo: 14 destinos, todos ligados.
            routing.Restore(new byte[] { (byte)RouteTarget.Build, (byte)RouteTarget.BlockDepot, (byte)RouteTarget.DirtRoom },
                            Enumerable.Repeat(true, 14).ToArray());
            Assert.IsFalse(routing.IsEnabled(RouteTarget.MushroomQueen), "Save antigo: desligado.");

            routing.SetEnabled(RouteTarget.MushroomQueen, true);
            routing.Export(out byte[] order, out bool[] enabled);
            var loaded = new ResourceRouting();
            loaded.Restore(order, enabled);
            Assert.IsTrue(loaded.IsEnabled(RouteTarget.MushroomQueen), "Ligado pelo jogador volta ligado do save.");
        }

        /// <summary>Com a rainha ligada na lista do cogumelo, os cogumelos soltos vão a ela e cada um vale 15 nutrientes.</summary>
        [Test]
        public void MushroomQueenOn_MushroomsFeedTheQueen_15Each()
        {
            PixelGrid grid = MakeNutrientWorld();
            for (int x = 30; x <= 35; x++)
                grid.SetNutrient(x, 1, false);
            for (int x = 30; x <= 32; x++)
                Assert.IsTrue(grid.SetStored(x, 1, StoredItems.Mushroom));
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), NutrientLayout, seed: 3);
            int before = colony.TotalNutrients;
            int shown = 0;
            colony.QueenNutrientsCredited += (amount, cell) => shown += amount;

            for (int i = 0; i < 60 * 60; i++)
                colony.Tick(NutrientDt);
            Assert.AreEqual(before, colony.TotalNutrients, "Desligado: ninguém leva cogumelo à rainha.");
            Assert.AreEqual(3, grid.StoredCount(StorageKind.Mushroom), "Os cogumelos ficam onde estão.");

            colony.Routing.SetEnabled(RouteTarget.MushroomQueen, true);
            int value = 3 * AntColony.MushroomNutrientValue;
            for (int i = 0; i < 60 * 300 && colony.TotalNutrients - before < value; i++)
                colony.Tick(NutrientDt);

            Assert.AreEqual(value, colony.TotalNutrients - before, "3 cogumelos, 15 nutrientes cada.");
            Assert.AreEqual(value, shown, "O número mostrado soma o que entrou no saldo.");
            Assert.AreEqual(0, grid.StoredCount(StorageKind.Mushroom), "A rainha comeu todos.");
        }

        /// <summary>REQ-149: com a rainha ligada só na lista do comum, o melhor é guardado e não vai a ela.</summary>
        [Test]
        public void RichQueenOff_RichIsStored_WhileCommonStillFeedsHer()
        {
            PixelGrid grid = MakeNutrientWorld();
            for (int x = 30; x <= 32; x++)
            {
                grid.SetNutrient(x, 1, false);
                Assert.IsTrue(grid.PutNutrient(x, 1, rich: true));
            }
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), NutrientLayout, seed: 3);
            colony.Routing.SetEnabled(RouteTarget.RichQueen, false);
            int before = colony.TotalNutrients;

            for (int i = 0; i < 60 * 300 && (colony.TotalNutrients - before < 3 || StoredNutrients(grid) < 3); i++)
                colony.Tick(NutrientDt);
            for (int i = 0; i < 60 * 30; i++)
                colony.Tick(NutrientDt);

            Assert.AreEqual(3, colony.TotalNutrients - before, "Só os 3 comuns chegam à rainha.");
            Assert.AreEqual(3, StoredNutrients(grid), "Os 3 melhores ficam guardados.");
            Assert.AreEqual(3, grid.RichNutrientCount);
        }

        [Test]
        public void RichList_DefaultsToDepotThenQueen_AndOldSavesCopyTheCommonList()
        {
            var routing = new ResourceRouting();
            CollectionAssert.AreEqual(new[] { RouteTarget.RichDepot, RouteTarget.RichQueen }, routing.Order(RouteResource.RichNutrient));
            Assert.AreEqual(RouteResource.RichNutrient, ResourceRouting.ResourceOf(RouteTarget.RichQueen));

            // Save de antes do REQ-149 com a rainha antes do depósito e desligada: o melhor herda as duas coisas.
            var common = new ResourceRouting();
            common.Move(RouteTarget.Queen, -1);
            common.SetEnabled(RouteTarget.Queen, false);
            common.Export(out byte[] order, out bool[] enabled);
            var oldOrder = System.Array.FindAll(order, v => v != (byte)RouteTarget.RichDepot && v != (byte)RouteTarget.RichQueen);
            routing.Restore(oldOrder, enabled.Take((int)RouteTarget.RichDepot).ToArray());
            CollectionAssert.AreEqual(new[] { RouteTarget.RichQueen, RouteTarget.RichDepot }, routing.Order(RouteResource.RichNutrient));
            Assert.IsFalse(routing.IsEnabled(RouteTarget.RichQueen));
            Assert.IsTrue(routing.IsEnabled(RouteTarget.RichDepot));

            // Save novo: a lista do melhor volta como foi gravada, sem copiar a do comum.
            routing.Reset();
            routing.SetEnabled(RouteTarget.Queen, false);
            routing.Export(out order, out enabled);
            var loaded = new ResourceRouting();
            loaded.Restore(order, enabled);
            Assert.IsTrue(loaded.IsEnabled(RouteTarget.RichQueen));
            Assert.IsFalse(loaded.IsEnabled(RouteTarget.Queen));
        }

        // ---------------------------------------------------------------- terra

        const float SoilDt = 0.1f;
        static readonly TerrainLayout SoilLayout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        /// <summary>O mundo do StorageTests (sem a sala de nutrientes) com o depósito de construção em x 30..36 e 3 blocos marcados.</summary>
        static AntColony MakeSoilColony(out PixelGrid grid)
        {
            grid = new PixelGrid(120, 40);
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
            for (int x = 30; x <= 36; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Blocks, true));
            foreach (int x in new[] { 40, 41, 42 })
                Assert.IsTrue(grid.SetMarked(x, 4, true));
            RoomLiningTests.LineAllRooms(grid);
            var colony = new AntColony(grid, new ColonySettings(), SoilLayout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, 2, 1);
            return colony;
        }

        static int StoredBlocks(PixelGrid grid)
        {
            int n = 0;
            for (int x = 30; x <= 36; x++)
            for (int y = 1; y <= 3; y++)
                n += StoredItems.KindOf(grid.GetStored(x, y)) == StorageKind.Blocks ? 1 : 0;
            return n;
        }

        [Test]
        public void BlockDepotOff_DugSoilGoesToTheDump()
        {
            AntColony colony = MakeSoilColony(out PixelGrid grid);
            colony.Routing.SetEnabled(RouteTarget.BlockDepot, false);

            for (float t = 0f; t < 120f && colony.TotalDelivered < 3; t += SoilDt)
            {
                colony.Tick(SoilDt);
                Assert.AreEqual(0, StoredBlocks(grid), "Depósito desligado na lista não recebe terra.");
            }
            Assert.AreEqual(3, colony.TotalDelivered, "A terra cavada vai ao despejo.");
        }

        [Test]
        public void Routing_SurvivesSaveAndLoad()
        {
            AntColony colony = MakeSoilColony(out PixelGrid grid);
            colony.Routing.Move(RouteTarget.DirtRoom, -1);
            colony.Routing.SetEnabled(RouteTarget.Queen, false);
            var rain = new RainSimulation(new RainSettings(), 3);
            var water = new WaterSimulation(new WaterSettings(), grid, 3);
            GameSnapshot snapshot = GameSnapshot.Capture(grid, colony, rain, water, 0, 3, 10.0);
            var stream = new MemoryStream();
            snapshot.Write(stream);
            stream.Position = 0;
            GameSnapshot read = GameSnapshot.Read(stream);

            AntColony loaded = MakeSoilColony(out _);
            read.ApplyTo(loaded);
            CollectionAssert.AreEqual(colony.Routing.Order(RouteResource.Soil), loaded.Routing.Order(RouteResource.Soil));
            Assert.IsFalse(loaded.Routing.IsEnabled(RouteTarget.Queen));
            Assert.IsTrue(loaded.Routing.IsEnabled(RouteTarget.NutrientDepot));
        }
    }
}
