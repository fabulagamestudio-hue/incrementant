using System.Collections.Generic;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Plantas não nascem sobre laguinhos nem encostadas na vizinha (<see cref="VegetationSettings.Spacing"/>): nenhuma
    /// disputa célula com a água ou com outra planta ao crescer.
    /// </summary>
    public sealed class VegetationSpacingTests
    {
        /// <summary>Touceira larga (−30 a +30 células), para vizinhas de faixas próximas se alcançarem.</summary>
        static PlantShape WideShape()
        {
            var cells = new List<Vector2Int>();
            for (int dx = -30; dx <= 30; dx++)
                for (int y = 0; y < 6; y++)
                    cells.Add(new Vector2Int(dx, y));
            return new PlantShape(cells);
        }

        [TestCase(11)]
        [TestCase(23)]
        [TestCase(57)]
        public void Plants_KeepApart_FromLakesAndFromEachOther(int seed)
        {
            var settings = new TerrainSettings();
            var grid = new PixelGrid(settings.WorldWidth, settings.WorldHeight);
            var generator = new TerrainGenerator(settings, seed, grid.Width, grid.Height, settings.StartArea, settings.SkyHeadroom);
            TerrainLayout layout = generator.Begin(grid);
            generator.Expand(grid, new RectInt(0, settings.StartArea.yMin, grid.Width, grid.Height - settings.StartArea.yMin));

            int lakeColumns = 0;
            for (int x = 0; x < grid.Width; x++)
                if (grid.GetLakeLevelY(x) >= 0)
                    lakeColumns++;
            Assert.Greater(lakeColumns, 0, "O mundo do teste precisa ter laguinhos.");

            var vegetationSettings = new VegetationSettings();
            var shapes = new[] { WideShape() };
            var vegetation = new VegetationSimulation(vegetationSettings, seed, layout, grid.Width, shapes, shapes, shapes, grid.Biomes);
            vegetation.Populate(grid);
            Assert.Greater(vegetation.PlantCount, 0, "Ainda nascem plantas.");

            int gap = vegetationSettings.Spacing;
            var spans = new List<(int min, int max, int root)>();
            foreach (int root in vegetation.Plants)
            {
                Assert.IsTrue(vegetation.TryGetPlant(root, out _, out PlantShape shape, out _));
                int min = root + shape.MinDx, max = root + shape.MaxDx;
                for (int cx = min - gap; cx <= max + gap; cx++)
                    Assert.Less(grid.GetLakeLevelY(cx), 0, $"Planta com raiz em {root} encosta no laguinho da coluna {cx}.");
                spans.Add((min, max, root));
            }
            spans.Sort((a, b) => a.min.CompareTo(b.min));
            for (int i = 1; i < spans.Count; i++)
                Assert.Less(spans[i - 1].max + gap, spans[i].min,
                            $"Plantas com raiz em {spans[i - 1].root} e {spans[i].root} disputam células.");
        }

        [Test]
        public void Load_KeepsOldSavePlants_AndSkipsCrowdedOnesInNewSaves()
        {
            var settings = new TerrainSettings();
            var grid = new PixelGrid(settings.WorldWidth, settings.WorldHeight);
            var generator = new TerrainGenerator(settings, 11, grid.Width, grid.Height, settings.StartArea, settings.SkyHeadroom);
            TerrainLayout layout = generator.Begin(grid);
            generator.Expand(grid, new RectInt(0, settings.StartArea.yMin, grid.Width, grid.Height - settings.StartArea.yMin));
            var shapes = new[] { WideShape() };
            var reference = new VegetationSimulation(new VegetationSettings(), 11, layout, grid.Width, shapes, shapes, shapes, grid.Biomes);

            // Coluna com planta sorteada que a regra nova barra (sobre laguinho ou encostada na vizinha).
            var probe = new VegetationSimulation(new VegetationSettings(), 11, layout, grid.Width, shapes, shapes, shapes, grid.Biomes);
            probe.Populate(grid);
            var kept = new HashSet<int>(probe.Plants);
            int crowded = -1;
            for (int x = 40; x < grid.Width - 40 && crowded < 0; x++)
                if (!kept.Contains(x) && reference.TryGetPlant(x, out _, out _, out _) && x > grid.Active.xMin + 31 && x < grid.Active.xMax - 32)
                    crowded = x;
            Assert.GreaterOrEqual(crowded, 0, "O mundo do teste precisa ter uma planta barrada pela regra.");

            // Save anterior à regra (versão < 62): todas as plantas sorteadas estavam no mapa e continuam.
            var legacy = new VegetationSimulation(new VegetationSettings(), 11, layout, grid.Width, shapes, shapes, shapes, grid.Biomes);
            legacy.MarkPopulated(grid.Active);
            CollectionAssert.Contains(legacy.Plants, crowded, "No save antigo, a planta que já estava no mapa continua sendo planta.");

            // Save novo: a planta barrada não estava nele e não volta ao carregar.
            var current = new VegetationSimulation(new VegetationSettings(), 11, layout, grid.Width, shapes, shapes, shapes, grid.Biomes);
            current.MarkPopulated(grid.Active, grid);
            CollectionAssert.DoesNotContain(current.Plants, crowded, "No save novo, a planta barrada não volta ao carregar.");
            CollectionAssert.AreEquivalent(probe.Plants, current.Plants, "Carregar dá as mesmas plantas que nasceram.");
        }
    }
}
