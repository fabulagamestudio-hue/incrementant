using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Limite de área do pincel por ambiente (KI-043): orçamento de células por ambiente, máximo de salas não conectadas
    /// dividindo esse orçamento e as galerias que somam células.
    /// </summary>
    public sealed class PaintBudgetTests
    {
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        /// <summary>Mundo de 80x80 todo abaixo da superfície (y = 70), onde qualquer sala pode ser pintada.</summary>
        static (PixelGrid grid, AntColony colony) Make()
        {
            var grid = new PixelGrid(80, 80);
            for (int x = 0; x < grid.Width; x++)
                grid.SetSurfaceY(x, 70);
            var colony = new AntColony(grid, new ColonySettings(), Layout, seed: 3) { RaidsEnabled = false };
            return (grid, colony);
        }

        static int PaintRect(PixelGrid grid, int x0, int y0, int w, int h)
        {
            int painted = 0;
            for (int x = x0; x < x0 + w; x++)
            for (int y = y0; y < y0 + h; y++)
                if (grid.SetNutrientRoom(x, y, true))
                    painted++;
            return painted;
        }

        [Test]
        public void UsedAndAvailableFollowThePaintedCells()
        {
            var (grid, colony) = Make();
            PaintBudget budget = colony.PaintBudget;
            int limit = budget.Limit(PaintRoom.Nutrient);
            Assert.AreEqual(new ColonySettings().PaintCells(PaintRoom.Nutrient), limit);
            Assert.AreEqual(1f, budget.AvailableFraction(PaintRoom.Nutrient));

            PaintRect(grid, 10, 10, 10, 5); // 50 células
            Assert.AreEqual(50, budget.Used(PaintRoom.Nutrient));
            Assert.AreEqual(limit - 50, budget.Available(PaintRoom.Nutrient));
            Assert.AreEqual(budget.Limit(PaintRoom.Queen), budget.Available(PaintRoom.Queen), "cada ambiente tem o próprio limite");
        }

        [Test]
        public void FullBudgetBlocksPaintingButNotNeighbours()
        {
            var (grid, colony) = Make();
            PaintBudget budget = colony.PaintBudget;
            int limit = budget.Limit(PaintRoom.Nutrient);
            // Uma faixa contínua com exatamente o limite (largura 10).
            PaintRect(grid, 10, 10, 10, limit / 10);
            for (int x = 10; x < 10 + limit % 10; x++)
                grid.SetNutrientRoom(x, 10 + limit / 10, true);
            Assert.AreEqual(0, budget.Available(PaintRoom.Nutrient));
            Assert.AreEqual(PaintBlock.NoCells, budget.Check(PaintRoom.Nutrient, 9, 10));

            grid.SetNutrientRoom(10, 10, false); // apagar libera uma célula
            Assert.AreEqual(PaintBlock.None, budget.Check(PaintRoom.Nutrient, 9, 11));
        }

        [Test]
        public void RoomsAreCountedByFourSidedConnection()
        {
            var (grid, colony) = Make();
            PaintBudget budget = colony.PaintBudget;
            Assert.AreEqual(0, budget.Rooms(PaintRoom.Nutrient));
            PaintRect(grid, 10, 10, 5, 5);
            Assert.AreEqual(1, budget.Rooms(PaintRoom.Nutrient));
            // Só a quina encosta: diagonal não conecta.
            PaintRect(grid, 15, 15, 3, 3);
            Assert.AreEqual(2, budget.Rooms(PaintRoom.Nutrient));
            // Uma célula ligando as duas pelo lado as junta numa sala só.
            grid.SetNutrientRoom(15, 14, true);
            Assert.AreEqual(1, budget.Rooms(PaintRoom.Nutrient));
        }

        [Test]
        public void MaxRoomsBlocksANewRoomButLetsTheExistingOnesGrow()
        {
            var (grid, colony) = Make();
            PaintBudget budget = colony.PaintBudget;
            Assert.AreEqual(1, budget.MaxRooms, "começa com 1 sala por ambiente (pedido de 2026-12-06)");
            PaintRect(grid, 10, 10, 4, 4);
            Assert.AreEqual(PaintBlock.NoRooms, budget.Check(PaintRoom.Nutrient, 30, 10), "a 2ª sala precisa da linha Mais salas");
            colony.RestoreGalleries(new[] { UpgradeCatalog.RoomsLine + "1" }, new[] { 1 });
            Assert.AreEqual(2, budget.MaxRooms);
            PaintRect(grid, 30, 10, 4, 4);
            PaintRect(grid, 30, 10, 4, 4);
            int rooms = budget.Rooms(PaintRoom.Nutrient);
            Assert.AreEqual(2, rooms);

            Assert.IsTrue(budget.StartsRoom(PaintRoom.Nutrient, 50, 50));
            Assert.AreEqual(PaintBlock.NoRooms, budget.Check(PaintRoom.Nutrient, 50, 50));
            Assert.AreEqual(PaintBlock.None, budget.Check(PaintRoom.Nutrient, 14, 11), "encostada numa sala existente");
            // Outro ambiente tem as próprias salas.
            Assert.AreEqual(PaintBlock.None, budget.Check(PaintRoom.Queen, 50, 50));
        }

        [Test]
        public void TheWholeBrushDecidesIfItOpensARoom()
        {
            var (grid, colony) = Make();
            PaintBudget budget = colony.PaintBudget;
            colony.RestoreGalleries(new[] { UpgradeCatalog.RoomsLine + "1" }, new[] { 1 }); // 2 salas
            PaintRect(grid, 10, 10, 4, 4);
            PaintRect(grid, 30, 10, 4, 4);
            // Raio 4 centrado a 5 células da sala (x 13): a borda do círculo encosta nela, então não abre sala nova.
            Assert.IsFalse(budget.StartsRoom(PaintRoom.Nutrient, 18, 12, 4));
            Assert.AreEqual(PaintBlock.None, budget.Check(PaintRoom.Nutrient, 18, 12, 4));
            // Uma célula mais longe já não encosta (nem pela diagonal da borda).
            Assert.IsTrue(budget.StartsRoom(PaintRoom.Nutrient, 19, 12, 4));
            Assert.AreEqual(PaintBlock.NoRooms, budget.Check(PaintRoom.Nutrient, 19, 12, 4));

            // Com uma sala só, o círculo longe abre a segunda inteiro: nenhuma borda de linha conta como sala à parte.
            grid.SetNutrientRoom(30, 10, false);
            for (int x = 30; x < 34; x++)
            for (int y = 10; y < 14; y++)
                grid.SetNutrientRoom(x, y, false);
            Assert.AreEqual(1, budget.Rooms(PaintRoom.Nutrient));
            Assert.AreEqual(PaintBlock.None, budget.Check(PaintRoom.Nutrient, 50, 50, 4));
        }

        /// <summary>Linha Mais salas (pedido de 2026-12-06): 1 sala no começo, +1 por etapa em todos os ambientes, até 5.</summary>
        [Test]
        public void RoomsLineRaisesTheMaxRoomsOfEveryRoomUpToFive()
        {
            var (grid, colony) = Make();
            PaintBudget budget = colony.PaintBudget;
            Assert.AreEqual(UpgradeCatalog.Get(UpgradeCatalog.RoomsLine + "1").Base, budget.MaxRooms, "a base do catálogo é a mesma da cena");
            PaintRect(grid, 10, 10, 4, 4);
            Assert.AreEqual(PaintBlock.NoRooms, budget.Check(PaintRoom.Nutrient, 50, 50));

            // A 1ª etapa é comprável no começo (nível 1, pela sala da rainha, que já vem adquirida).
            colony.RestoreNutrients(100000, 100000, 0);
            UpgradeDef first = UpgradeCatalog.Get(UpgradeCatalog.RoomsLine + "1");
            Assert.AreEqual(BuyBlock.None, colony.TryBuyUpgrade(first, 1, out int bought));
            Assert.AreEqual(1, bought);
            Assert.AreEqual(2, budget.MaxRooms);

            // As outras abrem pela profundidade do formigueiro; aqui entram direto pelo save, etapa por etapa.
            var ids = new List<string>();
            var levels = new List<int>();
            for (int k = 1; UpgradeCatalog.Find(UpgradeCatalog.RoomsLine + k) is UpgradeDef def; k++)
            {
                Assert.AreEqual(1, def.Cap, def.Id);
                ids.Add(def.Id);
                levels.Add(1);
                colony.RestoreGalleries(ids.ToArray(), levels.ToArray());
                Assert.AreEqual(1 + k, budget.MaxRooms, def.Id);
            }
            Assert.AreEqual(4, ids.Count, "4 etapas");
            Assert.AreEqual(5, budget.MaxRooms, "teto de 5 salas");
            Assert.AreEqual(PaintBlock.None, budget.Check(PaintRoom.Nutrient, 50, 50), "a 2ª sala cabe");
            Assert.AreEqual(PaintBlock.None, budget.Check(PaintRoom.Queen, 50, 50), "vale para todos os ambientes");
        }

        [Test]
        public void DepotsHaveSeparateBudgetsAndRooms()
        {
            var (grid, colony) = Make();
            PaintBudget budget = colony.PaintBudget;
            for (int x = 10; x < 15; x++)
                Assert.IsTrue(grid.SetStorageRoom(x, 10, StorageKind.Food, true));
            for (int x = 15; x < 18; x++)
                Assert.IsTrue(grid.SetStorageRoom(x, 10, StorageKind.Water, true));
            Assert.AreEqual(5, budget.Used(PaintRoom.FoodStore));
            Assert.AreEqual(3, budget.Used(PaintRoom.WaterStore));
            Assert.AreEqual(0, budget.Used(PaintRoom.BlockStore));
            Assert.AreEqual(1, budget.Rooms(PaintRoom.FoodStore));
            Assert.AreEqual(1, budget.Rooms(PaintRoom.WaterStore));
            Assert.IsTrue(budget.StartsRoom(PaintRoom.FoodStore, 18, 10), "a água ao lado não conecta o depósito de alimentos");
        }

        [Test]
        public void WasteModesHaveSeparateBudgetsAndRooms()
        {
            var (grid, colony) = Make();
            PaintBudget budget = colony.PaintBudget;
            for (int x = 10; x < 15; x++)
                Assert.IsTrue(grid.SetWasteRoom(x, 10, true, (byte)WasteMode.RemainsToLeaves));
            for (int x = 15; x < 18; x++)
                Assert.IsTrue(grid.SetWasteRoom(x, 10, true, (byte)WasteMode.LeavesToWater));
            Assert.IsTrue(grid.SetWasteRoom(18, 10, true, (byte)WasteMode.DirtToWater));
            Assert.AreEqual(5, budget.Used(PaintRoom.Waste));
            Assert.AreEqual(3, budget.Used(PaintRoom.WasteLeaves));
            Assert.AreEqual(1, budget.Used(PaintRoom.WasteDirt));
            Assert.AreEqual(budget.Limit(PaintRoom.Waste) - 5, budget.Available(PaintRoom.Waste));
            Assert.AreEqual(budget.Limit(PaintRoom.WasteDirt) - 1, budget.Available(PaintRoom.WasteDirt));
            Assert.AreEqual(1, budget.Rooms(PaintRoom.Waste));
            Assert.AreEqual(1, budget.Rooms(PaintRoom.WasteLeaves));
            Assert.IsTrue(budget.StartsRoom(PaintRoom.WasteLeaves, 12, 10), "os restos em volta não conectam a sala de folhas");
            Assert.IsFalse(budget.StartsRoom(PaintRoom.WasteLeaves, 18, 10), "a célula ao lado da sala de folhas a continua");

            // Repintar com outro modo move a célula de um limite para o outro; apagar libera o do modo dela.
            Assert.IsTrue(grid.SetWasteRoom(14, 10, true, (byte)WasteMode.LeavesToWater));
            Assert.AreEqual(4, budget.Used(PaintRoom.Waste));
            Assert.AreEqual(4, budget.Used(PaintRoom.WasteLeaves));
            Assert.IsTrue(grid.SetWasteRoom(14, 10, false));
            Assert.AreEqual(3, budget.Used(PaintRoom.WasteLeaves));
            Assert.AreEqual(PaintRoom.WasteDirt, PaintBudget.WasteRoomOf(grid.GetWasteKind(18, 10)));
            Assert.IsTrue(PaintBudget.TryGetRoomAt(grid, 16, 10, out PaintRoom room));
            Assert.AreEqual(PaintRoom.WasteLeaves, room);
        }

        /// <summary>
        /// Linhas de área (REQ-124): cada ambiente tem a sua, de 5 etapas × 5 níveis × 50 células, e ela só mexe no limite dele
        /// (os depósitos e os modos da área de resíduos são separados).
        /// </summary>
        [Test]
        public void AreaLinesRaiseTheLimitOfTheirRoomOnly()
        {
            var (_, colony) = Make();
            PaintBudget budget = colony.PaintBudget;

            // A 1ª etapa da sala da rainha é comprável no começo (nível 1, pela câmara QR, que já vem adquirida).
            int queenBefore = budget.Limit(PaintRoom.Queen), waterBefore = budget.Limit(PaintRoom.WaterStore);
            colony.RestoreNutrients(100000, 100000, 0);
            UpgradeDef first = UpgradeCatalog.Get(UpgradeCatalog.AreaLineOf(PaintRoom.Queen) + "1");
            Assert.AreEqual(BuyBlock.None, colony.TryBuyUpgrade(first, 2, out int bought));
            Assert.AreEqual(2, bought);
            Assert.AreEqual(queenBefore + 2 * UpgradeCatalog.AreaCellsPerLevel, budget.Limit(PaintRoom.Queen));
            Assert.AreEqual(waterBefore, budget.Limit(PaintRoom.WaterStore), "outro ambiente não muda");

            foreach (PaintRoom room in System.Enum.GetValues(typeof(PaintRoom)))
            {
                string line = UpgradeCatalog.AreaLineOf(room);
                Assert.IsNotNull(line, room.ToString());
                var (_, fresh) = Make();
                int before = fresh.PaintBudget.Limit(room);
                int other = fresh.PaintBudget.Limit(room == PaintRoom.Waste ? PaintRoom.WasteLeaves : PaintRoom.Waste);
                var ids = new List<string>();
                var levels = new List<int>();
                for (int k = 1; k <= 5; k++)
                {
                    UpgradeDef def = UpgradeCatalog.Get(line + k);
                    Assert.AreEqual(5, def.Cap, def.Id);
                    ids.Add(def.Id);
                    levels.Add(5);
                }
                fresh.RestoreGalleries(ids.ToArray(), levels.ToArray());
                Assert.AreEqual(before + 25 * UpgradeCatalog.AreaCellsPerLevel, fresh.PaintBudget.Limit(room), line);
                Assert.AreEqual(other, fresh.PaintBudget.Limit(room == PaintRoom.Waste ? PaintRoom.WasteLeaves : PaintRoom.Waste),
                                line + " só mexe no próprio ambiente");
            }
        }
    }
}
