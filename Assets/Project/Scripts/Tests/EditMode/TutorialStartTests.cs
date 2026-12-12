using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Começo do tutorial (REQ-182): o solo fica inteiro (sem poço, câmara nem montes de terra) e a rainha começa na
    /// superfície com as operárias do tutorial; a colônia padrão continua com o ninho cavado e as operárias de sempre.
    /// </summary>
    public sealed class TutorialStartTests
    {
        const int Seed = 11;

        static (PixelGrid grid, TerrainLayout layout) Generate(bool carveNest)
        {
            var settings = new TerrainSettings();
            var grid = new PixelGrid(settings.WorldWidth, settings.WorldHeight);
            var generator = new TerrainGenerator(settings, Seed, grid.Width, grid.Height, settings.StartArea, settings.SkyHeadroom);
            return (grid, generator.Begin(grid, carveNest));
        }

        [Test]
        public void TutorialStart_KeepsTheGroundWhole_AndTheNestOnTheSurface()
        {
            var (grid, layout) = Generate(carveNest: false);
            int x = layout.EntranceX;
            int surface = grid.GetSurfaceY(x);

            Assert.AreEqual(surface + 1, layout.Nest.y, "O ninho é a célula logo acima da superfície da entrada.");
            Assert.AreEqual(x, layout.Nest.x);
            for (int dx = -1; dx <= 1; dx++)
            for (int y = surface - 12; y <= surface; y++)
                Assert.IsTrue(grid.IsSolid(x + dx, y), $"Sem poço: ({x + dx}, {y}) continua sólida.");
            for (int dx = 3; dx <= 8; dx++)
            {
                Assert.AreNotEqual(CellMaterial.Spoil, grid.Get(x + dx, grid.GetSurfaceY(x + dx) + 1), "Sem monte de terra à direita.");
                Assert.AreNotEqual(CellMaterial.Spoil, grid.Get(x - dx, grid.GetSurfaceY(x - dx) + 1), "Sem monte de terra à esquerda.");
            }
        }

        [Test]
        public void DefaultStart_StillCarvesTheShaft()
        {
            var (grid, layout) = Generate(carveNest: true);
            int x = layout.EntranceX;
            Assert.IsFalse(grid.IsSolid(x, grid.GetSurfaceY(x)), "O padrão cava o poço da entrada.");
            Assert.Less(layout.Nest.y, grid.GetSurfaceY(x), "Na colônia padrão a rainha começa embaixo da terra.");
        }

        [Test]
        public void TutorialColony_StartsWithTheTutorialAnts_OnTheSurface()
        {
            var (grid, layout) = Generate(carveNest: false);
            var settings = new ColonySettings();
            var colony = new AntColony(grid, settings, layout, Seed, settings.TutorialAnts);

            Assert.AreEqual(6, settings.TutorialAnts, "Decisão do desenvolvedor em 2026-12-10: 6 operárias.");
            Assert.AreEqual(settings.TutorialAnts, colony.Ants.Count);
            Assert.Greater(colony.Queen.Y, grid.GetSurfaceY(layout.EntranceX), "A rainha começa acima do solo.");
            Assert.AreEqual(settings.InitialAnts, new AntColony(grid, settings, layout, Seed).Ants.Count, "Sem o número, valem as iniciais.");
        }
    }
}
