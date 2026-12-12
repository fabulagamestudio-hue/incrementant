using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Pedido do desenvolvedor em 2026-10-26: a água parada desfaz as obras da superfície, o pincel Reparar leva areia aos
    /// blocos com dano e o cheat F3 dá nutrientes.
    /// </summary>
    public sealed class RepairTests
    {
        const float WaterTick = 1f / 60f;
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        /// <summary>Obra de terra compactada em (5, 3), acima do solo original (y = 1), com uma gota presa em cima entre duas pedras.</summary>
        static PixelGrid MakePuddleOnBuilt(bool built = true)
        {
            var grid = new PixelGrid(12, 10);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, 1);
            }
            for (int y = 1; y <= 3; y++)
                grid.Set(5, y, CellMaterial.Rock);
            grid.Set(5, 3, CellMaterial.PackedSpoil);
            if (built)
                Assert.IsTrue(grid.SetBuilt(5, 3, true));
            grid.Set(4, 4, CellMaterial.Rock);
            grid.Set(6, 4, CellMaterial.Rock);
            grid.SetWater(5, 4, true);
            return grid;
        }

        static void RunWater(WaterSimulation water, PixelGrid grid, float seconds)
        {
            for (float t = 0f; t < seconds; t += WaterTick)
                water.Step(grid, WaterTick);
        }

        [Test]
        public void Water_DamagesSurfaceBuiltBlock_ThenTurnsItLoose()
        {
            PixelGrid grid = MakePuddleOnBuilt();
            var settings = new WaterSettings { EvaporationSeconds = 0f, BuiltDamageSeconds = 8f };
            var water = new WaterSimulation(settings, grid, 1);

            RunWater(water, grid, 4f);
            float damage = grid.GetDamage(5, 3);
            Assert.That(damage, Is.InRange(0.3f, 0.7f), "Metade do tempo: a obra está pela metade do HP.");
            Assert.IsTrue(grid.IsBuilt(5, 3));

            RunWater(water, grid, 5f);
            Assert.AreEqual(CellMaterial.Spoil, grid.Get(5, 3), "Dano cheio: a obra vira terra solta.");
            Assert.IsFalse(grid.IsBuilt(5, 3));
            Assert.IsTrue(CellMaterials.IsGranular(grid.Get(5, 3)));
            Assert.AreEqual(1, water.WashedBuiltCells);
        }

        // REQ-177 (2026-12-10): a água parada desgasta também o resto despejado, um degrau por BuiltDamageSeconds.
        [Test]
        public void Water_WearsDumpedRemains_RockToDirtToSandToNothing()
        {
            PixelGrid grid = MakePuddleOnBuilt(built: false);
            grid.Set(5, 3, CellMaterial.LooseRock);
            Assert.IsTrue(grid.SetRuin(5, 3, true));
            var water = new WaterSimulation(new WaterSettings { EvaporationSeconds = 0f, BuiltDamageSeconds = 8f }, grid, 1);

            RunWater(water, grid, 8.5f);
            Assert.AreEqual(CellMaterial.Spoil, grid.Get(5, 3), "8 s: a pedra solta vira terra.");
            Assert.IsTrue(grid.IsRuin(5, 3));
            RunWater(water, grid, 8f);
            Assert.AreEqual(CellMaterial.Sand, grid.Get(5, 3), "16 s: a terra vira areia.");
            Assert.IsTrue(grid.IsRuin(5, 3));
            RunWater(water, grid, 8f);
            Assert.AreEqual(CellMaterial.Empty, grid.Get(5, 3), "24 s: a areia some.");
            Assert.AreEqual(1, water.WashedRuinCells);
        }

        [Test]
        public void Water_DoesNotDamageBlocksThatAreNotBuilt()
        {
            PixelGrid grid = MakePuddleOnBuilt(built: false);
            var water = new WaterSimulation(new WaterSettings { EvaporationSeconds = 0f }, grid, 1);
            RunWater(water, grid, 12f);
            Assert.AreEqual(CellMaterial.PackedSpoil, grid.Get(5, 3));
            Assert.AreEqual(0f, grid.GetDamage(5, 3));
        }

        [Test]
        public void WaterDamage_ZeroDisables()
        {
            PixelGrid grid = MakePuddleOnBuilt();
            var water = new WaterSimulation(new WaterSettings { EvaporationSeconds = 0f, BuiltDamageSeconds = 0f }, grid, 1);
            RunWater(water, grid, 12f);
            Assert.IsTrue(grid.IsBuilt(5, 3));
            Assert.AreEqual(0f, grid.GetDamage(5, 3));
        }

        /// <summary>Solo de terra até y = 20 com um corredor de x 10 a 100 (y 1 a 3) e a sala da rainha em x 88..98.</summary>
        static PixelGrid MakeCorridor()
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
            for (int x = 88; x <= 98; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        static AntColony MakeColony(PixelGrid grid)
        {
            var colony = new AntColony(grid, new ColonySettings(), Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, 2, 1);
            return colony;
        }

        static bool TickUntil(AntColony colony, System.Func<bool> condition, float maxSeconds)
        {
            for (float t = 0f; t < maxSeconds; t += Dt)
            {
                colony.Tick(Dt);
                if (condition())
                    return true;
            }
            return condition();
        }

        [Test]
        public void RepairMark_AntBringsLooseSandAndClearsDamage()
        {
            PixelGrid grid = MakeCorridor();
            Assert.IsTrue(grid.SetDamage(60, 4, 0.6f), "Teto do corredor com dano.");
            Assert.IsTrue(grid.SetRepairMarked(60, 4, true));
            Assert.IsTrue(grid.SetStored(40, 1, StoredItems.Sand), "Grão de areia solto no corredor.");
            AntColony colony = MakeColony(grid);
            colony.Spawn(AntRole.Worker);

            Assert.IsTrue(TickUntil(colony, () => grid.GetDamage(60, 4) == 0f, 60f), "A formiga leva a areia e repara o bloco.");
            Assert.AreEqual(1, colony.RepairedBlocks);
            Assert.AreEqual(CellMaterial.Dirt, grid.Get(60, 4), "O bloco continua o mesmo, só sem dano.");
            Assert.AreEqual(StoredItems.None, grid.GetStored(40, 1), "A areia foi gasta.");
        }

        [Test]
        public void DamagedBlock_WithoutRepairMark_IsLeftAlone()
        {
            PixelGrid grid = MakeCorridor();
            Assert.IsTrue(grid.SetDamage(60, 4, 0.6f));
            Assert.IsTrue(grid.SetStored(40, 1, StoredItems.Sand));
            AntColony colony = MakeColony(grid);
            colony.Spawn(AntRole.Worker);

            TickUntil(colony, () => false, 20f);
            Assert.Greater(grid.GetDamage(60, 4), 0f);
            Assert.AreEqual(0, colony.RepairedBlocks);
        }

        [Test]
        public void RepairMark_IsAPlaceMark_AndVersionTracksTargets()
        {
            var grid = new PixelGrid(8, 8);
            grid.Set(3, 3, CellMaterial.Dirt);
            Assert.IsTrue(grid.SetRepairMarked(3, 3, true));
            Assert.IsTrue(grid.SetRepairMarked(4, 4, true), "Marca também célula vazia.");
            Assert.AreEqual(2, grid.RepairMarkedCount);
            int version = grid.RepairVersion;
            Assert.IsTrue(grid.SetDamage(3, 3, 0.2f));
            Assert.AreNotEqual(version, grid.RepairVersion, "Alvo novo na marca muda a versão.");
            version = grid.RepairVersion;
            Assert.IsTrue(grid.SetDamage(3, 3, 0.5f));
            Assert.AreEqual(version, grid.RepairVersion, "Mais dano no mesmo alvo não muda a versão.");
            Assert.IsTrue(grid.ClearDamage(3, 3));
            Assert.AreNotEqual(version, grid.RepairVersion);
            Assert.IsTrue(grid.IsRepairMarked(3, 3), "A marca fica depois do reparo.");
        }

        [Test]
        public void AddNutrients_RaisesBalanceButNotTotalConsumed()
        {
            AntColony colony = MakeColony(MakeCorridor());
            int total = colony.TotalNutrients;
            int before = colony.Nutrients;
            colony.AddNutrients(500);
            Assert.AreEqual(before + 500, colony.Nutrients);
            Assert.AreEqual(total, colony.TotalNutrients);
        }
    }
}
