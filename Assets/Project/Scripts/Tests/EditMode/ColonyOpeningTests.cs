using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Bocas do formigueiro (KI-111): só conta o buraco no solo original aberto pela colônia (ou ligado ao ninho). A covinha
    /// que a água abre no chão não ganha faixa de despejo nem recebe o pouso dos cupins.
    /// </summary>
    public sealed class ColonyOpeningTests
    {
        const int Surface = 20;

        /// <summary>Solo maciço de terra até <see cref="Surface"/>, piso de rocha em y = 0.</summary>
        static PixelGrid MakeSolidGround(int width, int height)
        {
            var grid = new PixelGrid(width, height);
            for (int x = 0; x < width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, Surface);
                for (int y = 1; y <= Surface; y++)
                    grid.Set(x, y, CellMaterial.Dirt);
            }
            return grid;
        }

        static void Tick(PixelGrid grid, AntColony colony, int frames)
        {
            var sim = new GranularSimulation();
            for (int i = 0; i < frames; i++)
            {
                sim.Step(grid);
                colony.Tick(1f / 60f);
            }
        }

        [Test]
        public void ErosionDent_IsNotAnOpening_EvenNextToARealShaft()
        {
            PixelGrid grid = MakeSolidGround(160, 40);
            // Poço até a câmara (x 39..41) e uma covinha de erosão solta em x 100..101.
            for (int y = 5; y <= Surface; y++)
            for (int x = 39; x <= 41; x++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 35; x <= 45; x++)
            for (int y = 5; y <= 7; y++)
                grid.Set(x, y, CellMaterial.Empty);
            grid.Set(100, Surface, CellMaterial.Empty);
            grid.Set(101, Surface, CellMaterial.Empty);

            var colony = new AntColony(grid, new ColonySettings(), new TerrainLayout(40, new Vector2Int(40, 5), 56, 70), seed: 5);
            Assert.AreEqual(1, colony.OpeningCount, "Só o poço ligado ao ninho é boca.");
            Assert.IsTrue(grid.IsColonyOpening(40));
            Assert.IsFalse(grid.IsColonyOpening(100), "A covinha solta não é boca.");

            // Covinha que a água abre durante o jogo: continua fora.
            grid.Set(130, Surface, CellMaterial.Empty);
            Tick(grid, colony, 120); // as faixas são refeitas de tempos em tempos
            Assert.AreEqual(1, colony.OpeningCount);
            Assert.AreEqual(2, colony.DumpStrips.Count, "Uma faixa de cada lado do poço, nenhuma nas covinhas.");
        }

        [Test]
        public void TutorialFirstHole_AnywhereOnTheGrass_IsAnOpening()
        {
            // Começo do tutorial: sem poço, ninho em cima da grama. Uma covinha de erosão já existe à esquerda.
            PixelGrid grid = MakeSolidGround(160, 40);
            grid.Set(30, Surface, CellMaterial.Empty);
            var layout = new TerrainLayout(80, new Vector2Int(80, Surface + 1), 96, 110);
            var colony = new AntColony(grid, new ColonySettings(), layout, seed: 3, initialAnts: 4);
            Tick(grid, colony, 120); // as faixas são refeitas de tempos em tempos
            Assert.AreEqual(0, colony.OpeningCount, "Sem buraco cavado, nenhuma boca (nem a covinha).");

            // O primeiro buraco, longe do ninho, cavado pelas formigas.
            const int hole = 60;
            Assert.IsTrue(grid.SetMarked(hole, Surface, true));
            for (int i = 0; i < 60 * 60 && grid.Get(hole, Surface) != CellMaterial.Empty; i++)
                Tick(grid, colony, 1);
            Assert.AreEqual(CellMaterial.Empty, grid.Get(hole, Surface), "As formigas deveriam ter cavado a célula marcada.");

            Tick(grid, colony, 120); // as faixas são refeitas de tempos em tempos
            Assert.AreEqual(1, colony.OpeningCount, "O buraco cavado é boca do formigueiro em qualquer lugar.");
            Assert.IsTrue(grid.IsColonyOpening(hole));
            Assert.IsFalse(grid.IsColonyOpening(30));
        }

        [TestCase(1)]
        [TestCase(42)]
        [TestCase(-31337)]
        public void GeneratedShaft_IsTheOnlyOpening(int seed)
        {
            var settings = new TerrainSettings();
            var grid = new PixelGrid(settings.Width, settings.Height);
            TerrainLayout layout = TerrainGenerator.Generate(grid, settings, seed);
            var colony = new AntColony(grid, new ColonySettings(), layout, seed);
            Assert.AreEqual(1, colony.OpeningCount);
            Assert.IsTrue(grid.IsColonyOpening(layout.EntranceX));
        }

        [Test]
        public void ColonyOpenings_RoundTripThroughTheSave_AndDentsStayOut()
        {
            var settings = new TerrainSettings();
            var grid = new PixelGrid(settings.Width, settings.Height);
            TerrainLayout layout = TerrainGenerator.Generate(grid, settings, 99);
            var colony = new AntColony(grid, new ColonySettings(), layout, 99);

            // Um buraco cavado pela colônia longe do ninho e uma covinha de erosão.
            int dug = layout.EntranceX > grid.Width / 2 ? 10 : grid.Width - 10;
            int dent = (dug + layout.EntranceX) / 2;
            grid.Set(dug, grid.GetSurfaceY(dug), CellMaterial.Empty);
            grid.NoteDug(dug, grid.GetSurfaceY(dug));
            grid.Set(dent, grid.GetSurfaceY(dent), CellMaterial.Empty);
            Assert.IsTrue(grid.IsColonyOpening(dug));
            Assert.IsFalse(grid.IsColonyOpening(dent));

            var rain = new RainSimulation(new RainSettings(), 99);
            var water = new WaterSimulation(new WaterSettings(), grid, 99);
            var stream = new MemoryStream();
            GameSnapshot.Capture(grid, colony, rain, water, 0, 99, 1.0).Write(stream);
            stream.Position = 0;
            GameSnapshot loaded = GameSnapshot.Read(stream);
            Assert.IsFalse(loaded.LegacyOpenings);

            var grid2 = new PixelGrid(settings.Width, settings.Height);
            TerrainLayout layout2 = TerrainGenerator.Generate(grid2, settings, 99);
            loaded.ApplyTo(grid2);
            var colony2 = new AntColony(grid2, new ColonySettings(), layout2, 99);
            loaded.ApplyTo(colony2);

            Assert.IsTrue(grid2.IsColonyOpening(layout2.EntranceX), "O poço volta como boca.");
            Assert.IsTrue(grid2.IsColonyOpening(dug), "O buraco cavado longe do ninho volta como boca.");
            Assert.IsFalse(grid2.IsColonyOpening(dent), "A covinha continua fora depois de carregar.");
        }
    }
}
