using System.Collections.Generic;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// A planta nasce no chão mais baixo sob a linha da base (<see cref="VegetationSimulation.RootOnLowestBase"/>, REQ-215):
    /// a base nunca fica pendurada sobre um vão, e o lado de chão mais alto fica enterrado atrás do terreno.
    /// </summary>
    public sealed class VegetationRootTests
    {
        /// <summary>Touceira com base larga (−8 a +8 células), para pegar desnível do terreno.</summary>
        static PlantShape WideBase()
        {
            var cells = new List<Vector2Int>();
            for (int dx = -8; dx <= 8; dx++)
                for (int y = 0; y < 6; y++)
                    cells.Add(new Vector2Int(dx, y));
            return new PlantShape(cells);
        }

        static PixelGrid World(int seed, out TerrainLayout layout)
        {
            var settings = new TerrainSettings();
            var grid = new PixelGrid(settings.WorldWidth, settings.WorldHeight);
            var generator = new TerrainGenerator(settings, seed, grid.Width, grid.Height, settings.StartArea, settings.SkyHeadroom);
            layout = generator.Begin(grid);
            generator.Expand(grid, new RectInt(0, settings.StartArea.yMin, grid.Width, grid.Height - settings.StartArea.yMin));
            return grid;
        }

        [TestCase(11)]
        [TestCase(23)]
        [TestCase(57)]
        public void Plants_RootOnTheLowestGroundUnderTheBase(int seed)
        {
            PixelGrid grid = World(seed, out TerrainLayout layout);
            var shapes = new[] { WideBase() };
            var vegetation = new VegetationSimulation(new VegetationSettings(), seed, layout, grid.Width, shapes, shapes, shapes, grid.Biomes);
            vegetation.Populate(grid);
            Assert.Greater(vegetation.PlantCount, 0, "Ainda nascem plantas.");

            int uneven = 0;
            foreach (int x in vegetation.Plants)
            {
                Assert.IsTrue(vegetation.TryGetPlant(x, out _, out PlantShape shape, out _));
                int rootY = vegetation.GetRootY(grid, x);
                int lowest = int.MaxValue;
                foreach (Vector2Int c in shape.Cells)
                    if (c.y == 0)
                        lowest = Mathf.Min(lowest, grid.GetSurfaceY(x + c.x) + 1);
                Assert.AreEqual(lowest, rootY, $"Planta em {x}: a raiz fica no chão mais baixo sob a base.");
                if (rootY < grid.GetSurfaceY(x) + 1)
                    uneven++;

                // As células da grade seguem a linha da raiz: o que está acima do chão de cada coluna é planta.
                int sunk = vegetation.GetSunkRows(x);
                foreach (Vector2Int c in shape.Cells)
                {
                    if (c.y < sunk)
                        continue;
                    int cx = x + c.x, cy = rootY + c.y - sunk;
                    if (cy <= grid.GetSurfaceY(cx))
                        continue;
                    Assert.IsTrue(CellMaterials.IsPlant(grid.Get(cx, cy)) || CellMaterials.IsPlant(grid.GetBehind(cx, cy)),
                                  $"Planta em {x}: falta a célula ({cx}, {cy}) da forma.");
                }
            }
            Assert.Greater(uneven, 0, "O mundo do teste precisa ter planta com a raiz em chão mais alto que a base.");
        }

        [Test]
        public void OldSaves_KeepTheRootOnTheRootColumnGround()
        {
            PixelGrid grid = World(11, out TerrainLayout layout);
            var shapes = new[] { WideBase() };
            var vegetation = new VegetationSimulation(new VegetationSettings(), 11, layout, grid.Width, shapes, shapes, shapes, grid.Biomes)
            {
                RootOnLowestBase = false,
            };
            vegetation.MarkPopulated(grid.Active);
            Assert.Greater(vegetation.PlantCount, 0);
            foreach (int x in vegetation.Plants)
                Assert.AreEqual(grid.GetSurfaceY(x) + 1, vegetation.GetRootY(grid, x));
        }
    }
}
