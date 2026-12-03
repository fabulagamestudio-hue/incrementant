using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Ferramenta Coletar e entrega para quem precisa (pedido do desenvolvedor em 2026-10-25): a água da superfície só é
    /// buscada com a marca, e a terra cavada vai à obra marcada antes do depósito de construção. A parte das plantas fica em
    /// <see cref="NutrientTests"/>.
    /// </summary>
    public sealed class CollectToolTests
    {
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        /// <summary>
        /// Solo de terra até y = 20 (céu acima), corredor de x 10 a 100 com 3 linhas (y 1 a 3), poço em x 50..51 até a
        /// superfície e sala da rainha em x 88..98 (o mundo de <see cref="StorageTests"/>, sem a sala de nutrientes).
        /// </summary>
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
            for (int x = 88; x <= 98; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        static void PaintDepot(PixelGrid grid, StorageKind kind, int minX)
        {
            for (int x = minX; x <= minX + 6; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, kind, true));
        }

        static int CountStored(PixelGrid grid, StorageKind kind)
        {
            int count = 0;
            for (int x = 0; x < grid.Width; x++)
            for (int y = 1; y <= 3; y++)
                count += grid.GetStorageRoom(x, y) == kind && grid.GetStored(x, y) != StoredItems.None ? grid.GetStoredAmount(x, y) : 0;
            return count;
        }

        static AntColony MakeColony(PixelGrid grid)
        {
            var colony = new AntColony(grid, new ColonySettings(), Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, 2, 1);
            return colony;
        }

        /// <summary>Marca com a ferramenta Coletar todo pixel cortável do mapa (os testes da colheita partem daqui).</summary>
        internal static void MarkPlantsToCollect(PixelGrid grid)
        {
            for (int y = 0; y < grid.Height; y++)
            for (int x = 0; x < grid.Width; x++)
            {
                if (VegetationSimulation.CanHarvest(grid, x, y))
                    grid.SetMarked(x, y, true);
            }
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

        [Test]
        public void SurfaceWater_IsOnlyCollectedWithTheCollectMark()
        {
            PixelGrid grid = MakeWorld();
            PaintDepot(grid, StorageKind.Water, 40);
            // Poça em cima do solo original, longe da entrada: recurso da superfície.
            for (int x = 70; x <= 73; x++)
                Assert.IsTrue(grid.SetWater(x, 21, true));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);

            TickUntil(colony, () => false, 60f);
            Assert.AreEqual(0, CountStored(grid, StorageKind.Water), "Sem a marca, a água da superfície fica.");
            Assert.AreEqual(4, grid.WaterCount);

            Assert.IsFalse(grid.SetCollectMarked(42, 2, true), "Só marca onde há água, e nunca no depósito.");
            for (int x = 70; x <= 73; x++)
                Assert.IsTrue(grid.SetCollectMarked(x, 21, true));
            Assert.IsTrue(TickUntil(colony, () => CountStored(grid, StorageKind.Water) == 4, 180f),
                          "Marcada com Coletar, a água vai ao depósito.");
            Assert.AreEqual(0, grid.WaterCount);
            Assert.IsTrue(grid.IsCollectMarked(70, 21), "A marca é do lugar: fica depois que a água sai.");
        }

        [Test]
        public void UndergroundWater_IsStillCollectedOnItsOwn()
        {
            PixelGrid grid = MakeWorld();
            PaintDepot(grid, StorageKind.Water, 40);
            for (int x = 82; x <= 85; x++)
                Assert.IsTrue(grid.SetWater(x, 1, true));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);

            Assert.IsTrue(TickUntil(colony, () => CountStored(grid, StorageKind.Water) == 4, 120f),
                          "A água dentro do formigueiro continua indo sozinha ao depósito.");
        }

        /// <summary>
        /// Relato de 2026-10-25 (auto-save com a Escavação no limite 3): folha solta marcada e terra marcada usam o mesmo
        /// campo, e a coleta passava pela porta da Escavação. Com a Escavação lotada, as outras formigas pegam as folhas.
        /// </summary>
        [Test]
        public void MarkedLeaves_AreCollected_WhileTheDigSectionIsFull()
        {
            PixelGrid grid = MakeWorld();
            for (int x = 20; x <= 30; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetWasteRoom(x, y, true, (byte)WasteMode.LeavesToNutrient));
            RoomLiningTests.LineAllRooms(grid);
            for (int x = 40; x <= 49; x++)
                Assert.IsTrue(grid.SetMarked(x, 4, true));
            for (int x = 70; x <= 77; x++)
            {
                grid.Set(x, 21, CellMaterial.FallenLeaf);
                Assert.IsTrue(grid.SetMarked(x, 21, true));
            }
            AntColony colony = MakeColony(grid);
            colony.Work.SetLimit(WorkSection.Dig, 1);

            int Leaves()
            {
                int n = 0;
                for (int x = 60; x <= 90; x++)
                for (int y = 21; y <= 23; y++)
                    n += CellMaterials.IsPlantDebris(grid.Get(x, y)) ? 1 : 0;
                return n;
            }
            Assert.IsTrue(TickUntil(colony, () => Leaves() < 8, 120f), "Com a Escavação no limite, as outras formigas coletam as folhas.");
            Assert.Greater(grid.MarkedCount - Leaves(), 0, "Ainda havia terra marcada (a escavação não tinha acabado).");
        }

        /// <summary>
        /// Relato de 2026-10-26 (auto-save com folhas marcadas na superfície, longe da área de resíduos): a cortadeira só
        /// procurava a folha do chão perto dela; voltando da área, não achava nenhuma, ficava sem trabalho do papel e ia
        /// cavar como comum. Coletar a folha marcada é do papel dela, esteja onde estiver.
        /// </summary>
        [Test]
        public void Cutters_CollectFarMarkedLeaves_BeforeDigging()
        {
            var grid = new PixelGrid(400, 40);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, 20);
                for (int y = 1; y <= 20; y++)
                    grid.Set(x, y, CellMaterial.Dirt);
            }
            // Galeria alta (y 1 a 5): mais de 1500 células caminháveis entre a área de resíduos e a saída.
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
            // Terra marcada ao lado da área de resíduos; as folhas, na superfície, a mais de 1500 células de busca dela.
            for (int x = 36; x <= 47; x++)
            for (int y = 6; y <= 10; y++)
                Assert.IsTrue(grid.SetMarked(x, y, true));
            for (int x = 340; x <= 351; x++)
            {
                grid.Set(x, 21, CellMaterial.FallenLeaf);
                Assert.IsTrue(grid.SetMarked(x, 21, true));
            }
            AntColony colony = MakeColony(grid);
            foreach (Ant ant in colony.Ants)
                ant.Role = AntRole.Cutter;
            Assert.Greater(colony.Ants.Count, 0);

            int Leaves()
            {
                int n = 0;
                for (int x = 330; x <= 360; x++)
                for (int y = 21; y <= 23; y++)
                    n += CellMaterials.IsPlantDebris(grid.Get(x, y)) ? 1 : 0;
                return n;
            }
            int markedDirt = grid.MarkedCount - Leaves();
            Assert.IsTrue(TickUntil(colony, () => Leaves() == 0, 300f), "As cortadeiras recolhem as folhas marcadas, mesmo longe.");
            Assert.Greater(grid.MarkedCount, markedDirt / 2, "As folhas vieram antes da terra: a maior parte dela ainda estava marcada.");
        }

        [Test]
        public void DugSoil_GoesToTheMarkedBuild_BeforeTheBlockDepot()
        {
            PixelGrid grid = MakeWorld();
            PaintDepot(grid, StorageKind.Blocks, 30);
            RoomLiningTests.LineAllRooms(grid);
            foreach (int x in new[] { 40, 41, 42 })
                Assert.IsTrue(grid.SetMarked(x, 4, true));
            Assert.IsTrue(grid.SetBuildMarked(85, 3, true));
            AntColony colony = MakeColony(grid);

            int mostStored = 0;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                mostStored = Mathf.Max(mostStored, CountStored(grid, StorageKind.Blocks));
                return grid.IsSolid(85, 3) && CountStored(grid, StorageKind.Blocks) == 2;
            }, 180f), "A obra é feita e o resto da terra vai ao depósito.");
            Assert.AreEqual(2, mostStored, "O bloco da obra foi direto da escavação: nunca passou pelo depósito.");
            Assert.AreEqual(0, colony.TotalDelivered, "Nada foi ao despejo.");
        }
    }
}
