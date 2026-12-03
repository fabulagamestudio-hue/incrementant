using System;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using NUnit.Framework;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Árvore experimental (documento 49, REQ-079, frente B): o catálogo só com as salas, a partida começando com a sala da
    /// rainha e a de folhas em nutrientes, e cada outro pincel de sala liberado por uma câmara.
    /// </summary>
    public sealed class RoomTreeTests
    {
        static AntColony MakeColony()
        {
            var settings = new TerrainSettings();
            var grid = new PixelGrid(settings.Width, settings.Height);
            TerrainLayout layout = TerrainGenerator.Generate(grid, settings, 99);
            return new AntColony(grid, new ColonySettings(), layout, 99);
        }

        [Test]
        public void EveryRoomHasOneChamberThatUnlocksIt()
        {
            foreach (PaintRoom room in Enum.GetValues(typeof(PaintRoom)))
            {
                int count = 0;
                foreach (UpgradeDef def in UpgradeCatalog.All)
                    if (def.Unlocks == room)
                        count++;
                Assert.AreEqual(1, count, $"{room}: uma câmara só");
                Assert.IsTrue(UpgradeBoard.HasSystem(UpgradeCatalog.UnlockerOf(room)), $"{room} com sistema");
            }
        }

        [Test]
        public void TheGameStartsWithOnlyTheQueenRoomAndTheLeafRoom()
        {
            var effects = new UpgradeEffects();
            foreach (PaintRoom room in Enum.GetValues(typeof(PaintRoom)))
                Assert.AreEqual(room == PaintRoom.Queen || room == PaintRoom.WasteNutrient, effects.RoomUnlocked(room), room.ToString());
            foreach (UpgradeDef def in UpgradeCatalog.All)
                Assert.AreEqual(def.Id == "P0" || def.Id == "QR" || def.Id == "FN", def.Initial, $"{def.Id} inicial");
        }

        [Test]
        public void BuyingARoomChamber_UnlocksItsBrush_Once()
        {
            AntColony colony = MakeColony();
            colony.RestoreNutrients(100, 100, 0);
            UpgradeDef nutrient = UpgradeCatalog.Get("NU");
            Assert.IsFalse(colony.RoomUnlocked(PaintRoom.Nutrient));
            Assert.AreEqual(BuyBlock.None, colony.TryBuyUpgrade(nutrient, 1, out int bought));
            Assert.AreEqual(1, bought);
            Assert.AreEqual(100 - nutrient.Cost, colony.Nutrients);
            Assert.IsTrue(colony.RoomUnlocked(PaintRoom.Nutrient));
            Assert.AreEqual(BuyBlock.Owned, colony.TryBuyUpgrade(nutrient, 1, out _));
            Assert.AreEqual(BuyBlock.Owned, colony.TryBuyUpgrade(UpgradeCatalog.Get("QR"), 1, out _), "inicial já é dela");
        }

        [Test]
        public void ARoomNeedsItsRequirementAndItsTier()
        {
            AntColony colony = MakeColony();
            colony.RestoreNutrients(10000, 10000, 0);
            Assert.AreEqual(BuyBlock.MissingRequirement, colony.TryBuyUpgrade(UpgradeCatalog.Get("DA"), 1, out _), "DA exige NU");
            Assert.AreEqual(BuyBlock.NeedsDepth, colony.TryBuyUpgrade(UpgradeCatalog.Get("RF"), 1, out _), "nível 2 fechado");
            foreach (string id in new[] { "NU", "BE", "DC", "DA", "OR" })
                Assert.AreEqual(BuyBlock.None, colony.TryBuyUpgrade(UpgradeCatalog.Get(id), 1, out _), id);
            Assert.AreEqual(BuyBlock.NeedsDepth, colony.TryBuyUpgrade(UpgradeCatalog.Get("RF"), 1, out _), "só as salas ainda não abrem o nível 2");
            // Passo completo (5 níveis + 3), a câmara da quebra (1) e as primeiras etapas de quebra completas (2 níveis + 3 cada):
            // 5 + 8 + 1 + 15 = 29 ≥ 25.
            foreach (string id in new[] { "OP", "OQ", "OQF1", "OQC1", "OQB1" })
                Assert.AreEqual(BuyBlock.None, colony.TryBuyUpgrade(UpgradeCatalog.Get(id), 0, out _), id);
            Assert.AreEqual(BuyBlock.None, colony.TryBuyUpgrade(UpgradeCatalog.Get("RF"), 1, out _), "a profundidade 25 abre o nível 2");
            Assert.IsTrue(colony.WasteUnlocked);
        }

        [Test]
        public void OnlyTheClassNodesOfTheQueenTreeAreInTheTable()
        {
            AntColony colony = MakeColony();
            colony.RestoreNutrients(10000, 10000, 0);
            Assert.IsNull(UpgradeCatalog.Of(QueenNode.Q1), "Q1 fora da tabela");
            Assert.AreEqual(BuyBlock.NotAvailableYet, colony.TryBuy(QueenNode.Q1));
            Assert.IsNotNull(UpgradeCatalog.Of(QueenNode.L0), "as classes voltaram (REQ-080)");
            Assert.AreEqual(BuyBlock.NeedsDepth, colony.TryBuy(QueenNode.L0), "L0 fica no nível 2");
            Assert.AreEqual(10000, colony.Nutrients);
        }

        [Test]
        public void CostsStayInTheBandOfTheirTier()
        {
            // Faixas do documento 47 (N1 2 a 6, N2 6 a 30, N3 30 a 125, N4 125 a 780, N5 780 a 2400); as iniciais custam 0.
            int[] min = { 0, 2, 6, 30, 125, 780 }, max = { 0, 6, 30, 125, 780, 2400 };
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                if (def.Initial)
                {
                    Assert.AreEqual(0, def.Cost, def.Id);
                    continue;
                }
                Assert.That(def.Cost, Is.InRange(min[def.Tier], max[def.Tier]), $"{def.Id} no nível {def.Tier}");
            }
        }

        [Test]
        public void EveryNodeSitsInADomainColumn_BelowItsRequirementsAndItsHall()
        {
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                Assert.IsTrue(def.Placed, def.Id);
                if (def.Domain != UpgradeDomain.Root)
                {
                    Assert.IsTrue(Array.Exists(UpgradeCatalog.Domains, d => d.Domain == def.Domain), $"{def.Id}: {def.Domain} sem coluna");
                    Assert.GreaterOrEqual(def.Tier, UpgradeCatalog.OriginTier(def.Domain), $"{def.Id} acima do salão");
                }
                foreach (UpgradeRequirement r in def.Requires)
                    Assert.GreaterOrEqual(def.Tier, UpgradeCatalog.Get(r.Id).Tier, $"{def.Id} acima do requisito {r.Id}");
            }
            foreach (UpgradeDomainDef d in UpgradeCatalog.Domains)
                CollectionAssert.IsNotEmpty(UpgradeCatalog.OfDomain(d.Domain), $"coluna {d.Domain} vazia");
        }

        [Test]
        public void ASaveDropsTheOldCatalogIds_AndKeepsTheRooms()
        {
            var levels = new UpgradeLevels();
            levels.Restore(new[] { "C1", "O+1", "NU", "QR" }, new[] { 1, 5, 1, 1 });
            Assert.AreEqual(0, levels.Level("C1"));
            Assert.AreEqual(0, levels.Level("O+1"));
            Assert.AreEqual(1, levels.Level("NU"));
            var effects = new UpgradeEffects();
            effects.Recompute(levels);
            Assert.IsTrue(effects.RoomUnlocked(PaintRoom.Nutrient));
            Assert.AreEqual(1f, effects.BedTime, "efeito antigo (C1) fica neutro");
        }
    }
}
