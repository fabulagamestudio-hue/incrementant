using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// A pedra quebrada é item de pedra (pedido do desenvolvedor em 2026-12-04): despejada vira pedra solta, não terra, e o
    /// depósito de construção a guarda como pedra.
    /// </summary>
    public sealed class LooseRockTests
    {
        static ulong Mask(params QueenNode[] nodes)
        {
            ulong mask = 0;
            foreach (QueenNode node in nodes)
                mask |= 1UL << (int)node;
            return mask;
        }

        [Test]
        public void LooseRock_FallsLikeSoil_AndComesBackAsRock()
        {
            Assert.AreEqual(CellMaterial.LooseRock, CellMaterials.ToDumped(CellMaterial.Rock));
            Assert.AreEqual(CellMaterial.Rock, CellMaterials.ToCarried(CellMaterial.LooseRock));
            Assert.IsTrue(CellMaterials.IsGranular(CellMaterial.LooseRock), "Cai e faz monte como a terra despejada.");
            Assert.IsTrue(CellMaterials.IsDiggable(CellMaterial.LooseRock), "Qualquer formiga a cava de volta.");
            Assert.AreEqual(CellMaterial.Spoil, CellMaterials.ToDumped(CellMaterial.Dirt), "A terra continua virando terra solta.");
        }

        [Test]
        public void BrokenRock_IsDumpedAsLooseRock_NotSoil()
        {
            // Chão de rocha-mãe com a superfície no chão e 12 pedras marcadas em x 4..9, y 1..2.
            var grid = new PixelGrid(90, 16);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Bedrock);
                grid.SetSurfaceY(x, 0);
            }
            for (int x = 4; x < 10; x++)
            for (int y = 1; y <= 2; y++)
            {
                grid.Set(x, y, CellMaterial.Rock);
                Assert.IsTrue(grid.SetMarked(x, y, true));
            }
            var colony = new AntColony(grid, new ColonySettings(), new TerrainLayout(45, new Vector2Int(45, 1), 55, 60), seed: 3);
            colony.Tree.Restore(Mask(QueenNode.E0, QueenNode.E1, QueenNode.E2));
            colony.Spawn(AntRole.Digger);
            var sim = new GranularSimulation();
            for (int i = 0; i < 60 * 600 && (grid.MarkedCount > 0 || colony.TotalDelivered < 12); i++)
            {
                sim.Step(grid);
                colony.Tick(1f / 60f);
            }
            Assert.AreEqual(12, colony.TotalDelivered);

            int looseRock = 0, spoil = 0;
            for (int x = 0; x < grid.Width; x++)
            for (int y = 1; y < grid.Height; y++)
            {
                if (grid.Get(x, y) == CellMaterial.LooseRock)
                    looseRock++;
                else if (grid.Get(x, y) == CellMaterial.Spoil)
                    spoil++;
            }
            Assert.AreEqual(12, looseRock, "Cada pedra despejada fica pedra solta.");
            Assert.AreEqual(0, spoil, "Nenhuma pedra vira terra no despejo.");
        }

        [Test]
        public void ALooseRockItem_IsStoredAsRock_InTheBlockDepot()
        {
            // Solo de terra até y = 20, corredor de x 10 a 100 (y 1..3), rainha em x 88..98 e depósito de construção em x 30..36.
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
            for (int x = 30; x <= 36; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Blocks, true));
            var colony = new AntColony(grid, new ColonySettings(), new TerrainLayout(50, new Vector2Int(50, 2), 60, 70), seed: 3)
                { RaidsEnabled = false };
            colony.RestoreQueen(95, 2, 1);
            Assert.IsTrue(grid.SetStored(60, 1, StoredItems.Of(CellMaterial.Rock)));

            byte rock = StoredItems.Of(CellMaterial.Rock);
            int stored = 0, soil = 0;
            for (float t = 0f; t < 60f && stored == 0; t += 0.1f)
            {
                colony.Tick(0.1f);
                stored = soil = 0;
                for (int x = 30; x <= 36; x++)
                for (int y = 1; y <= 3; y++)
                {
                    if (grid.GetStored(x, y) == rock)
                        stored++;
                    else if (grid.GetStored(x, y) == StoredItems.Of(CellMaterial.Spoil))
                        soil++;
                }
            }
            Assert.AreEqual(1, stored, "A pedra solta vai ao depósito de construção e fica pedra.");
            Assert.AreEqual(0, soil, "Não vira terra fofa no depósito.");
            Assert.AreEqual(StoredItems.None, grid.GetStored(60, 1));
        }
    }
}
