using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Marcas inalcançáveis (REQ-178, pedido do desenvolvedor em 2026-12-10): as marcas de trabalho de qualquer pincel se juntam
    /// em regiões ligadas, e a região que nenhuma célula ligada à rainha toca é inalcançável.
    /// </summary>
    public sealed class UnreachableMarksTests
    {
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        /// <summary>Solo de terra até y = 20, corredor de x 10 a 100 (y 1 a 3), poço em x 50..51 até a superfície, rainha em x 88..98.</summary>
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

        static AntColony MakeColony(PixelGrid grid)
        {
            var colony = new AntColony(grid, new ColonySettings(), Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, 2, 1);
            return colony;
        }

        static void Settle(AntColony colony)
        {
            // Mais que o intervalo mínimo entre varreduras quando só os túneis mudam (0,5 s de jogo).
            for (int i = 0; i < 10; i++)
                colony.Tick(Dt);
        }

        [Test]
        public void DigMarks_ReachableFromTheTunnel_AreNotFlagged()
        {
            PixelGrid grid = MakeWorld();
            // Coluna marcada saindo do teto do corredor: só a de baixo encosta no túnel, mas a região inteira vale.
            for (int y = 4; y <= 9; y++)
                Assert.IsTrue(grid.SetMarked(30, y, true));
            AntColony colony = MakeColony(grid);
            Settle(colony);

            Assert.AreEqual(0, colony.UnreachableRegions.Count);
            Assert.IsFalse(colony.IsUnreachableMark(30, 9), "Cavar a beirada abre caminho para o resto da região.");
        }

        [Test]
        public void DigMarks_SealedInDirt_FormOneUnreachableRegionWithItsCenter()
        {
            PixelGrid grid = MakeWorld();
            for (int x = 20; x <= 22; x++)
            for (int y = 10; y <= 12; y++)
                Assert.IsTrue(grid.SetMarked(x, y, true));
            // Outra região longe, de uma célula só.
            Assert.IsTrue(grid.SetMarked(70, 15, true));
            AntColony colony = MakeColony(grid);
            Settle(colony);

            Assert.AreEqual(2, colony.UnreachableRegions.Count);
            UnreachableRegion big = colony.UnreachableRegions[0];
            Assert.AreEqual(9, big.Cells, "A maior região vem primeiro.");
            Assert.AreEqual(21f, big.Center.x, 1e-4f);
            Assert.AreEqual(11f, big.Center.y, 1e-4f);
            Assert.AreEqual(new Vector2Int(21, 11), big.Anchor);
            Assert.IsTrue(colony.IsUnreachableMark(20, 10));
            Assert.IsTrue(colony.IsUnreachableMark(70, 15));
            Assert.IsFalse(colony.IsUnreachableMark(30, 10), "Célula sem marca nunca é inalcançável.");
        }

        [Test]
        public void Alerts_ListOneWarningPerRegion_LargestFirst()
        {
            PixelGrid grid = MakeWorld();
            for (int x = 20; x <= 22; x++)
            for (int y = 10; y <= 12; y++)
                Assert.IsTrue(grid.SetMarked(x, y, true));
            Assert.IsTrue(grid.SetMarked(70, 15, true));
            AntColony colony = MakeColony(grid);
            Settle(colony);

            var alerts = new UI.ColonyAlerts();
            alerts.Build(colony, grid);
            int warningsWithoutRegions = 0;
            foreach (UI.AlertGroup group in alerts.Rooms)
            foreach (UI.AlertLevel level in group.Levels)
                if (level == UI.AlertLevel.Warning)
                    warningsWithoutRegions++;

            Assert.AreEqual(2, alerts.Unreachable.Count, "REQ-180: um aviso por região.");
            Assert.AreEqual(9, alerts.Unreachable[0].Cells);
            Assert.AreEqual(new Vector2(21f, 11f), alerts.Unreachable[0].Center, "VER PROBLEMA vai ao ponto médio.");
            Assert.AreEqual(warningsWithoutRegions + 2, alerts.RoomCounts[(int)UI.AlertLevel.Warning], "As regiões contam como atenção.");
        }

        [Test]
        public void SealedRegion_BecomesReachable_WhenATunnelOpensNextToIt()
        {
            PixelGrid grid = MakeWorld();
            Assert.IsTrue(grid.SetMarked(20, 10, true));
            AntColony colony = MakeColony(grid);
            Settle(colony);
            Assert.AreEqual(1, colony.UnreachableRegions.Count);
            int version = colony.UnreachableVersion;

            for (int y = 4; y <= 9; y++)
                grid.Set(20, y, CellMaterial.Empty);
            Settle(colony);

            Assert.AreEqual(0, colony.UnreachableRegions.Count);
            Assert.AreNotEqual(version, colony.UnreachableVersion, "A versão muda para o desenho e os avisos.");
        }

        [Test]
        public void BuildAndRepairMarks_AlsoCount()
        {
            PixelGrid grid = MakeWorld();
            // Bolha vazia fechada na terra, com marca de construção: ninguém chega.
            grid.Set(25, 12, CellMaterial.Empty);
            Assert.IsTrue(grid.SetBuildMarked(25, 12, true));
            AntColony colony = MakeColony(grid);
            Settle(colony);

            Assert.IsTrue(colony.IsUnreachableMark(25, 12));
            Assert.AreEqual(1, colony.UnreachableRegions.Count);
        }

        /// <summary>
        /// Lago da superfície numa depressão (x 60..75, fundo em y = 15, água até y = 20, acima do solo original): o fundo é
        /// caminhável embaixo d'água. Relato do desenvolvedor em 2026-12-10: a marca no fundo do lago saía vermelha.
        /// </summary>
        static PixelGrid MakeLakeWorld()
        {
            PixelGrid grid = MakeWorld();
            for (int x = 60; x <= 75; x++)
            {
                grid.SetSurfaceY(x, 14);
                for (int y = 15; y <= 20; y++)
                {
                    grid.Set(x, y, CellMaterial.Empty);
                    Assert.IsTrue(grid.SetWater(x, y, true));
                }
            }
            return grid;
        }

        [Test]
        public void CollectMarkAtTheLakeBottom_IsReachable_AndAFloatingOneIsNot()
        {
            PixelGrid grid = MakeLakeWorld();
            Assert.IsTrue(grid.SetCollectMarked(68, 15, true));
            Assert.IsTrue(grid.SetCollectMarked(67, 18, true));
            AntColony colony = MakeColony(grid);
            Settle(colony);

            Assert.IsFalse(colony.IsUnreachableMark(68, 15), "A formiga anda pelo fundo do lago e pega a água marcada de lá.");
            Assert.IsTrue(colony.IsUnreachableMark(67, 18), "No meio do lago, sem chão nem parede ao lado, não há onde parar.");
        }
    }
}
