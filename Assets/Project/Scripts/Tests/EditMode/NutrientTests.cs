using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    public sealed class NutrientTests
    {
        const float Dt = 1f / 60f;
        const int Surface = 10;
        const int BladeX = 40;

        /// <summary>
        /// Solo de terra até <see cref="Surface"/>, piso de rocha em y = 0, corredor (y 1..3) de x = 2 até a largura − 3 e
        /// um poço em x = 20 do corredor até a superfície.
        /// </summary>
        static PixelGrid MakeWorld(int width = 60, int height = 40)
        {
            var grid = new PixelGrid(width, height);
            for (int x = 0; x < width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, Surface);
                for (int y = 1; y <= Surface; y++)
                    grid.Set(x, y, y == Surface ? CellMaterial.Grass : CellMaterial.Dirt);
            }
            for (int x = 2; x < width - 2; x++)
            for (int y = 1; y <= 3; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int y = 1; y <= Surface; y++)
                grid.Set(20, y, CellMaterial.Empty);
            return grid;
        }

        /// <summary>Folha de grama em <see cref="BladeX"/>: raiz logo acima do solo e <paramref name="height"/> pixels ao todo.</summary>
        static void PlantBlade(PixelGrid grid, int height)
        {
            for (int i = 0; i < height; i++)
                grid.Set(BladeX, Surface + 1 + i, CellMaterial.PlantGrass);
        }

        /// <summary>
        /// Mundo largo com uma única planta nascida da seed (longe da entrada e do despejo), completa, e a sala de nutrientes
        /// pintada. As outras plantas da seed são apagadas para o alvo de corte ser sempre esta.
        /// </summary>
        static (PixelGrid grid, VegetationSimulation vegetation, int plantX, PlantShape shape) MakeGarden(PlantShape[] shapes = null)
        {
            PixelGrid grid = MakeWorld(400);
            var vegetation = shapes == null
                ? new VegetationSimulation(new VegetationSettings(), seed: 11, Layout, grid.Width)
                : new VegetationSimulation(new VegetationSettings(), seed: 11, Layout, grid.Width, shapes, shapes);
            vegetation.Populate(grid);
            int plantX = -1;
            PlantShape shape = null;
            foreach (int x in vegetation.Plants)
            {
                if (plantX < 0)
                {
                    plantX = x;
                    vegetation.TryGetPlant(x, out _, out shape, out _);
                    continue;
                }
                vegetation.TryGetPlant(x, out _, out PlantShape other, out _);
                foreach (Vector2Int c in other.Cells)
                    grid.Set(x + c.x, Surface + 1 + c.y, CellMaterial.Empty);
            }
            Assert.GreaterOrEqual(plantX, 0, "A seed deveria ter alguma planta longe da entrada.");
            PaintNutrientRoom(grid, 24, 47, 1, 3);
            // Sem a marca da ferramenta Coletar as formigas não cortam planta da superfície (2026-10-25).
            CollectToolTests.MarkPlantsToCollect(grid);
            return (grid, vegetation, plantX, shape);
        }

        /// <summary>Canteiros só com terra no chão do corredor (y = 1), nas colunas dadas.</summary>
        static void AddBeds(PixelGrid grid, params int[] xs)
        {
            foreach (int x in xs)
            {
                grid.Set(x, 1, CellMaterial.Spoil);
                Assert.IsTrue(grid.SetBed(x, 1, BedStage.Soil), $"({x},1) deveria virar canteiro.");
            }
        }

        /// <summary>
        /// Poça parada no fim do corredor (y 1 e 2, de x = 300 em diante): a água que as formigas tiram para regar. Sem a
        /// simulação da água no teste, ela não escorre.
        /// </summary>
        static void AddPuddle(PixelGrid grid, int width = 90)
        {
            for (int x = 300; x < 300 + width; x++)
            for (int y = 1; y <= 2; y++)
                grid.SetWater(x, y, true);
        }

        static int BedsIn(PixelGrid grid, BedStage stage)
        {
            int count = 0;
            for (int k = 0; k < grid.BedCount; k++)
                count += grid.TryGetBed(k, out int x, out int y) && grid.GetBedStage(x, y) == stage ? 1 : 0;
            return count;
        }

        /// <summary>Sala de nutrientes pronta para o ciclo: quatro canteiros com terra e água para regar.</summary>
        static void PrepareCultivation(PixelGrid grid)
        {
            AddBeds(grid, 24, 27, 30, 33);
            AddPuddle(grid);
        }

        static int PlantCells(PixelGrid grid, int plantX, PlantShape shape)
        {
            int cells = 0;
            for (int y = Surface + 1; y < grid.Height; y++)
            for (int x = plantX + shape.MinDx; x <= plantX + shape.MaxDx; x++)
                cells += CellMaterials.IsPlant(grid.Get(x, y)) ? 1 : 0;
            return cells;
        }

        static int PlantCellsInRow(PixelGrid grid, int plantX, PlantShape shape, int y)
        {
            int cells = 0;
            for (int x = plantX + shape.MinDx; x <= plantX + shape.MaxDx; x++)
                cells += CellMaterials.IsPlant(grid.Get(x, y)) ? 1 : 0;
            return cells;
        }

        static int TopRow(PixelGrid grid, int plantX, PlantShape shape)
        {
            for (int y = grid.Height - 1; y > Surface; y--)
            {
                if (PlantCellsInRow(grid, plantX, shape, y) > 0)
                    return y;
            }
            return Surface;
        }

        /// <summary>Pixels que podem ser cortados na forma (tudo menos a linha do chão, que é a raiz).</summary>
        static int HarvestableCells(PlantShape shape)
        {
            int cells = 0;
            foreach (Vector2Int c in shape.Cells)
                cells += c.y > 0 ? 1 : 0;
            return cells;
        }

        static int BladeCells(PixelGrid grid)
        {
            int cells = 0;
            for (int y = Surface + 1; y < grid.Height; y++)
                cells += grid.Get(BladeX, y) == CellMaterial.PlantGrass ? 1 : 0;
            return cells;
        }

        static void PaintNutrientRoom(PixelGrid grid, int xMin, int xMax, int yMin, int yMax)
        {
            for (int x = xMin; x <= xMax; x++)
            for (int y = yMin; y <= yMax; y++)
                Assert.IsTrue(grid.SetNutrientRoom(x, y, true), $"({x},{y}) deveria aceitar a sala de nutrientes.");
        }

        static TerrainLayout Layout => new TerrainLayout(20, new Vector2Int(20, 1), 50, 55);

        [Test]
        public void NutrientRoom_OnlyAcceptsAnthillCells_AndNutrientsDoNotBlockAnts()
        {
            PixelGrid grid = MakeWorld();
            Assert.IsTrue(grid.SetNutrientRoom(30, 1, true));
            Assert.IsFalse(grid.SetNutrientRoom(30, Surface + 2, true), "O céu não é sala.");
            Assert.IsTrue(grid.SetQueenRoom(31, 1, true));
            Assert.IsFalse(grid.SetNutrientRoom(31, 1, true), "Não pinta por cima da sala da rainha.");

            int structure = grid.StructureVersion;
            Assert.IsTrue(grid.SetNutrient(30, 1, true));
            Assert.AreEqual(1, grid.NutrientCount);
            Assert.AreEqual(structure, grid.StructureVersion, "Nutriente não é material: a estrutura não muda.");
            Assert.IsTrue(AntNavigation.IsWalkable(grid, 30, 1), "Slot ocupado continua caminhável.");
            Assert.IsFalse(grid.SetNutrient(25, 5, true), "Célula com material não guarda nutriente.");

            grid.Set(30, 1, CellMaterial.Spoil);
            Assert.AreEqual(0, grid.NutrientCount, "Material por cima destrói o nutriente.");
        }

        [Test]
        public void Plants_CanBeCutAnywhere_ButNeverAtTheRoot()
        {
            PixelGrid grid = MakeWorld();
            PlantBlade(grid, 3);
            Assert.IsFalse(VegetationSimulation.CanHarvest(grid, BladeX, Surface + 1), "Raiz.");
            Assert.IsTrue(VegetationSimulation.CanHarvest(grid, BladeX, Surface + 2), "Qualquer pixel acima da raiz pode ser cortado, não só a ponta.");
            Assert.IsTrue(VegetationSimulation.CanHarvest(grid, BladeX, Surface + 3), "Ponta.");
            Assert.IsFalse(CellMaterials.IsDiggable(CellMaterial.PlantGrass), "O pincel de cavar não pega plantas.");
        }

        [Test]
        public void FallingSoil_PassesBehindPlants_AndThePlantComesBackWhenTheSoilLeaves()
        {
            PixelGrid grid = MakeWorld();
            PlantBlade(grid, 5);
            int top = Surface + 5;
            grid.Set(BladeX, top + 3, CellMaterial.Spoil, 77);
            var granular = new GranularSimulation();
            for (int i = 0; i < 20; i++)
                granular.Step(grid);

            Assert.AreEqual(CellMaterial.Spoil, grid.Get(BladeX, Surface + 1), "O grão atravessa a planta até o chão.");
            Assert.AreEqual(77, grid.GetShade(BladeX, Surface + 1));
            Assert.AreEqual(CellMaterial.PlantGrass, grid.GetBehind(BladeX, Surface + 1), "A raiz fica atrás do grão.");
            for (int y = Surface + 2; y <= top; y++)
            {
                Assert.AreEqual(CellMaterial.PlantGrass, grid.Get(BladeX, y), $"A planta continua inteira em y = {y}.");
                Assert.AreEqual(CellMaterial.Empty, grid.GetBehind(BladeX, y));
            }

            // Save com a planta coberta: volta igual.
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3);
            var snapshot = GameSnapshot.Capture(grid, colony, new RainSimulation(new RainSettings(), 1),
                                                new WaterSimulation(new WaterSettings(), grid, 1), 0, 1, 0);
            using var stream = new MemoryStream();
            snapshot.Write(stream);
            stream.Position = 0;
            PixelGrid loaded = MakeWorld();
            GameSnapshot.Read(stream).ApplyTo(loaded);
            Assert.AreEqual(CellMaterial.Spoil, loaded.Get(BladeX, Surface + 1));
            Assert.AreEqual(CellMaterial.PlantGrass, loaded.GetBehind(BladeX, Surface + 1), "O save guarda a planta coberta.");

            // Cavado o grão, a planta volta para a célula.
            grid.Set(BladeX, Surface + 1, CellMaterial.Empty, 0);
            Assert.AreEqual(CellMaterial.PlantGrass, grid.Get(BladeX, Surface + 1));
            Assert.AreEqual(CellMaterial.Empty, grid.GetBehind(BladeX, Surface + 1));
        }

        [Test]
        public void Vegetation_RegrowsFromTheBase_PushingTheWholePlantUp()
        {
            PixelGrid grid = MakeWorld(400);
            var settings = new VegetationSettings();
            var vegetation = new VegetationSimulation(settings, seed: 11, Layout, grid.Width);
            int plantX = -1;
            PlantShape shape = null;
            for (int x = 60; x < 390 && plantX < 0; x++)
            {
                if (vegetation.TryGetPlant(x, out _, out shape, out _))
                    plantX = x;
            }
            Assert.GreaterOrEqual(plantX, 0, "A seed deveria ter alguma planta longe da entrada.");

            vegetation.Populate(grid);
            Assert.AreEqual(shape.Cells.Length, CountPlant(grid, plantX), "A planta nasce completa.");
            Assert.AreEqual(0, vegetation.GetSunkRows(plantX));

            // Completa e com a ponta colhida: ainda tem pixel para colher, então não cresce.
            int top = TopOfPlant(grid, plantX);
            for (int dx = -1; dx <= 1; dx++)
                grid.Set(plantX + dx, top, CellMaterial.Empty);
            int remaining = CountPlant(grid, plantX);
            Assert.Greater(TopOfPlant(grid, plantX), Surface + 1, "O teste precisa de pixels colhíveis acima do chão.");
            RunGrowStep(vegetation, grid, settings);
            Assert.AreEqual(0, vegetation.GetSunkRows(plantX), "Com o que colher, a planta completa espera.");
            Assert.AreEqual(remaining, CountPlant(grid, plantX), "Não repõe nada enquanto há o que colher.");

            // Colhe tudo menos a linha do chão (que nunca é colhida).
            for (int y = Surface + 2; y < grid.Height; y++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (CellMaterials.IsPlant(grid.Get(plantX + dx, y)))
                    grid.Set(plantX + dx, y, CellMaterial.Empty);
            }

            // Sem nada para colher, reinicia: volta inteira para debaixo da terra, sem nada para fora.
            RunGrowStep(vegetation, grid, settings);
            Assert.AreEqual(shape.Height, vegetation.GetSunkRows(plantX), "Reinicia toda enterrada.");
            Assert.AreEqual(0, CountPlant(grid, plantX), "Nada da planta aparece acima do chão ao reiniciar.");
            Assert.AreEqual(0, grid.MarkedCount, "Planta não tem marca de colheita.");

            // Cresce pela base: a ponta sai primeiro; depois a planta inteira sobe 1 linha por passo e o que nasce embaixo
            // é a linha seguinte da forma.
            for (int i = 1; i <= shape.Height; i++)
            {
                RunGrowStep(vegetation, grid, settings);
                Assert.AreEqual(shape.Height - i, vegetation.GetSunkRows(plantX));
                Assert.AreEqual(Surface + i, TopOfPlant(grid, plantX), "A planta inteira sobe 1 linha por passo.");
                Assert.AreEqual(0, grid.MarkedCount);
            }
            Assert.AreEqual(shape.Cells.Length, CountPlant(grid, plantX), "Termina com a forma completa.");

            RunGrowStep(vegetation, grid, settings);
            Assert.AreEqual(shape.Cells.Length, CountPlant(grid, plantX), "Completa, para de crescer.");
        }

        [Test]
        public void Vegetation_WaitsForTheGeneratedArea_InsteadOfSproutingClippedAtItsEdge()
        {
            PixelGrid grid = MakeWorld(400);
            grid.SetActive(new RectInt(0, 0, 230, grid.Height));
            var vegetation = new VegetationSimulation(new VegetationSettings(), seed: 11, Layout, grid.Width);
            vegetation.Populate(grid);
            foreach (int x in vegetation.Plants)
            {
                vegetation.TryGetPlant(x, out _, out PlantShape shape, out _);
                Assert.Less(x + shape.MaxDx, 229, $"A planta em {x} passa da borda da área gerada.");
            }
            int before = vegetation.PlantCount;

            grid.ExpandActive(new RectInt(0, 0, 400, grid.Height));
            vegetation.Populate(grid);
            Assert.Greater(vegetation.PlantCount, before, "As plantas que não cabiam nascem quando a área cresce.");
            foreach (int x in vegetation.Plants)
            {
                vegetation.TryGetPlant(x, out _, out PlantShape shape, out _);
                Assert.AreEqual(shape.Cells.Length, PlantCells(grid, x, shape), $"A planta em {x} nasce inteira, sem corte.");
            }
        }

        [Test]
        public void Vegetation_RegrowsOverUnevenGround_EveryColumnEmergesAboveItsOwnSoil()
        {
            PixelGrid grid = MakeWorld(400);
            var settings = new VegetationSettings();
            var vegetation = new VegetationSimulation(settings, seed: 11, Layout, grid.Width);
            int plantX = -1;
            PlantShape shape = null;
            for (int x = 60; x < 390 && plantX < 0; x++)
            {
                if (vegetation.TryGetPlant(x, out PlantKind kind, out shape, out _) && kind == PlantKind.Leafy)
                    plantX = x;
            }
            Assert.GreaterOrEqual(plantX, 0, "A seed deveria ter alguma muda folhosa (com folhas fora da coluna da raiz).");

            // O chão das colunas vizinhas fica 3 linhas acima da raiz: ali a forma sai da terra mais tarde.
            foreach (int cx in new[] { plantX - 1, plantX + 1 })
            {
                for (int y = Surface + 1; y <= Surface + 3; y++)
                    grid.Set(cx, y, CellMaterial.Dirt);
                grid.SetSurfaceY(cx, Surface + 3);
            }
            vegetation.Populate(grid);
            for (int y = Surface + 2; y < grid.Height; y++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (CellMaterials.IsPlant(grid.Get(plantX + dx, y)))
                    grid.Set(plantX + dx, y, CellMaterial.Empty);
            }

            for (int i = 0; i <= shape.Height; i++)
                RunGrowStep(vegetation, grid, settings);

            Assert.AreEqual(0, vegetation.GetSunkRows(plantX));
            int rootY = Surface + 1;
            foreach (Vector2Int c in shape.Cells)
            {
                int cx = plantX + c.x, cy = rootY + c.y;
                if (cy > grid.GetSurfaceY(cx))
                    Assert.IsTrue(CellMaterials.IsPlant(grid.Get(cx, cy)), $"Célula ({c.x},{c.y}) acima do chão deveria ter crescido.");
            }
        }

        [Test]
        public void Vegetation_KeepsGrowing_BehindGrainAndBuildings()
        {
            PixelGrid grid = MakeWorld(400);
            var settings = new VegetationSettings();
            var vegetation = new VegetationSimulation(settings, seed: 11, Layout, grid.Width);
            vegetation.Populate(grid);
            int plantX = vegetation.Plants[0];
            vegetation.TryGetPlant(plantX, out _, out PlantShape shape, out _);
            Assert.GreaterOrEqual(shape.Height, 4, "O teste precisa de uma planta com algumas linhas.");

            // Colhe tudo menos a raiz: no passo seguinte ela reinicia enterrada.
            for (int y = Surface + 2; y < grid.Height; y++)
            for (int cx = plantX + shape.MinDx; cx <= plantX + shape.MaxDx; cx++)
            {
                if (CellMaterials.IsPlant(grid.Get(cx, y)))
                    grid.Set(cx, y, CellMaterial.Empty);
            }
            RunGrowStep(vegetation, grid, settings);
            Assert.AreEqual(shape.Height, vegetation.GetSunkRows(plantX));

            // Grão parado na raiz e uma construção 2 linhas acima, na coluna da raiz.
            int rootY = Surface + 1;
            grid.Set(plantX, rootY, CellMaterial.Spoil, 50);
            grid.Set(plantX, rootY + 2, CellMaterial.PackedSpoil, 60);

            for (int i = 0; i < shape.Height; i++)
                RunGrowStep(vegetation, grid, settings);

            Assert.AreEqual(0, vegetation.GetSunkRows(plantX), "Grão e construção não seguram o crescimento.");
            Assert.AreEqual(CellMaterial.Spoil, grid.Get(plantX, rootY), "O grão continua no lugar.");
            Assert.AreEqual(CellMaterial.PackedSpoil, grid.Get(plantX, rootY + 2), "A construção continua no lugar.");
            foreach (Vector2Int c in shape.Cells)
            {
                int cx = plantX + c.x, cy = rootY + c.y;
                bool covered = cx == plantX && (cy == rootY || cy == rootY + 2);
                CellMaterial seen = covered ? grid.GetBehind(cx, cy) : grid.Get(cx, cy);
                Assert.IsTrue(CellMaterials.IsPlant(seen), $"Célula ({c.x},{c.y}) deveria ter crescido{(covered ? " atrás do material" : "")}.");
            }

            // Tirado o material, a planta aparece no lugar.
            grid.Set(plantX, rootY, CellMaterial.Empty, 0);
            grid.Set(plantX, rootY + 2, CellMaterial.Empty, 0);
            Assert.AreEqual(shape.Cells.Length, PlantCells(grid, plantX, shape));
        }

        static int TopOfPlant(PixelGrid grid, int x)
        {
            int top = 0;
            for (int y = Surface + 1; y < grid.Height; y++)
            for (int dx = -1; dx <= 1; dx++)
                if (CellMaterials.IsPlant(grid.Get(x + dx, y)))
                    top = y;
            return top;
        }

        /// <summary>Avança exatamente um período de crescimento (um passo para cada planta).</summary>
        static void RunGrowStep(VegetationSimulation vegetation, PixelGrid grid, VegetationSettings settings)
        {
            const float tick = 0.25f;
            for (int i = 0, n = Mathf.RoundToInt(settings.GrowSeconds / tick); i < n; i++)
                vegetation.Step(grid, tick);
        }

        [Test]
        public void PlantShape_IsTheSpriteSilhouette_InCells()
        {
            // Desenho de 3x4 células (6 px por célula), pivô no centro da coluna do meio, 1 célula enterrada:
            // um caule no meio até o topo e uma folha à direita na 2ª linha acima do chão.
            const int ppc = 6;
            int width = 3 * ppc, height = 4 * ppc;
            var pixels = new Color32[width * height];
            var green = new Color32(60, 140, 60, 255);
            void Fill(int cx, int cy)
            {
                for (int y = cy * ppc; y < (cy + 1) * ppc; y++)
                for (int x = cx * ppc; x < (cx + 1) * ppc; x++)
                    pixels[y * width + x] = green;
            }
            for (int cy = 0; cy < 4; cy++)
                Fill(1, cy);
            Fill(2, 2);
            pixels[3 * ppc * width + 0] = green; // 1 pixel solto: não vira célula

            PlantShape shape = PlantShape.FromPixels(pixels, width, height, pivotX: ppc + ppc / 2, pivotY: ppc, ppc);
            CollectionAssert.AreEqual(
                new[] { new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(0, 2) },
                shape.Cells, "Silhueta acima do chão, em ordem de crescimento (de baixo para cima, do centro para fora).");

            var vegetation = new VegetationSimulation(new VegetationSettings(), seed: 11, Layout, 400,
                                                      grassShapes: new[] { shape }, leafyShapes: new[] { shape });
            int found = 0;
            for (int x = 60; x < 400; x++)
            {
                if (!vegetation.TryGetPlant(x, out _, out PlantShape plant, out _))
                    continue;
                found++;
                Assert.AreSame(shape, plant, "Com arte, a planta tem a forma do sprite.");
            }
            Assert.Greater(found, 0);
        }

        static int CountPlant(PixelGrid grid, int x)
        {
            int count = 0;
            for (int y = Surface + 1; y < grid.Height; y++)
            for (int dx = -1; dx <= 1; dx++)
                count += CellMaterials.IsPlant(grid.Get(x + dx, y)) ? 1 : 0;
            return count;
        }

        [Test]
        public void Colony_HarvestsTheMarkedPlant_TopDown_AndTheQueenConsumesIt()
        {
            var (grid, vegetation, plantX, shape) = MakeGarden();
            PrepareCultivation(grid);
            // A colheita passa por vários ciclos dos canteiros: o teste é dela, não do envelhecimento nem do afogamento.
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 7);
            colony.AttachVegetation(vegetation);
            int expected = HarvestableCells(shape);
            Assert.AreEqual(expected, grid.MarkedCount, "O jogador marcou a planta inteira com Coletar (menos a raiz).");

            var granular = new GranularSimulation();
            int lastCells = PlantCells(grid, plantX, shape);
            bool Done() => colony.HarvestedPixels == expected && BedsIn(grid, BedStage.Soil) == grid.BedCount &&
                           colony.GrownNutrients > 0 && colony.TotalNutrients == colony.GrownNutrients;
            for (int i = 0; i < 60 * 1200 && !Done(); i++)
            {
                int topRow = TopRow(grid, plantX, shape);
                int topCells = PlantCellsInRow(grid, plantX, shape, topRow);
                colony.Tick(Dt);
                granular.Step(grid); // o pixel solto pela formiga cai antes de ser colhido
                int cells = PlantCells(grid, plantX, shape);
                Assert.LessOrEqual(cells, lastCells, "A planta só diminui.");
                if (cells < lastCells)
                    Assert.Less(PlantCellsInRow(grid, plantX, shape, topRow), topCells, "Corta sempre pela linha de cima.");
                lastCells = cells;
            }

            Assert.AreEqual(shape.Cells.Length - expected, PlantCells(grid, plantX, shape), "Colhe tudo menos a raiz.");
            Assert.AreEqual(expected, colony.HarvestedPixels, "Cada pixel colhido é plantado num canteiro.");
            Assert.AreEqual(expected, colony.WaterCollected, "Cada canteiro plantado é regado com um bloco de água do mapa.");
            Assert.GreaterOrEqual(colony.GrownNutrients, expected, "Cada canteiro brota pelo menos um nutriente (até 3 no chão).");
            Assert.AreEqual(colony.GrownNutrients, colony.TotalNutrients, "A rainha consome todos os que brotaram.");
            Assert.AreEqual(0, grid.NutrientCount, "A sala esvazia quando a rainha consome tudo.");
            Assert.AreEqual(4, grid.BedCount, "A terra fofa fica: os canteiros voltam a esperar planta.");
        }

        [Test]
        public void Fetchers_TakeSeveralNutrientsPerTrip_AndTheQueenGetsThemAll()
        {
            PixelGrid grid = MakeWorld();
            PaintNutrientRoom(grid, 30, 35, 1, 2);
            for (int x = 30; x <= 35; x++)
                Assert.IsTrue(grid.SetNutrient(x, 1, true));
            int placed = grid.NutrientCount;
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3);
            int before = colony.TotalNutrients;

            int maxLoad = 0;
            for (int i = 0; i < 60 * 300 && colony.TotalNutrients - before < placed; i++)
            {
                colony.Tick(Dt);
                foreach (Ant ant in colony.Ants)
                    if (ant.State == AntState.Delivering)
                        maxLoad = Mathf.Max(maxLoad, ant.NutrientLoad);
            }

            Assert.GreaterOrEqual(maxLoad, 2, "A formiga leva mais de um nutriente por viagem (pedido de 2026-12-05).");
            Assert.AreEqual(0, grid.NutrientCount, "A sala esvazia.");
            Assert.AreEqual(placed, colony.TotalNutrients - before, "Cada nutriente da carga vale um para a rainha.");
        }

        [Test]
        public void LeafRoom_TakesTheCutPlant_AndTurnsEachLeafIntoOneNutrient()
        {
            var (grid, vegetation, plantX, shape) = MakeGarden();
            // Sem canteiros nem depósito: a sala de folhas (em vez da sala de nutrientes) é o único destino da planta.
            for (int x = 24; x <= 47; x++)
            for (int y = 1; y <= 3; y++)
            {
                grid.SetNutrientRoom(x, y, false);
                grid.SetWasteRoom(x, y, true, (byte)WasteMode.LeavesToNutrient);
            }
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 7);
            colony.AttachVegetation(vegetation);
            int expected = HarvestableCells(shape);
            var granular = new GranularSimulation();

            int maxBlocks = 0;
            int creditedBeforeAnyBlock = 0;
            for (int i = 0; i < 60 * 2500 && colony.TotalNutrients < expected; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
                maxBlocks = Mathf.Max(maxBlocks, grid.NutrientCount);
                if (grid.NutrientCount == 0 && colony.LeavesToNutrients == 0)
                    creditedBeforeAnyBlock = colony.TotalNutrients;
            }

            Assert.AreEqual(expected, colony.LeavesToNutrients, "Cada pixel de planta cortado vira uma folha e depois um bloco de nutriente.");
            Assert.AreEqual(0, creditedBeforeAnyBlock, "A conversão não credita nada: antes do bloco existir o saldo não muda.");
            Assert.GreaterOrEqual(maxBlocks, 1, "O nutriente é um bloco no mundo, que a formiga leva à rainha.");
            Assert.AreEqual(expected, colony.TotalNutrients, "A rainha come 1 bloco por folha.");
            Assert.AreEqual(0, grid.NutrientCount, "Nenhum bloco ficou esquecido.");
            Assert.AreEqual(0, grid.BedCount, "Nenhum canteiro foi usado.");
        }

        [Test]
        public void UnmarkedPlant_IsNeverCut_EvenWithBedsWaiting_AndTheCollectMarkStartsTheCut()
        {
            var (grid, vegetation, plantX, shape) = MakeGarden();
            for (int y = 0; y < grid.Height; y++)
            for (int x = 0; x < grid.Width; x++)
                grid.SetMarked(x, y, false);
            PrepareCultivation(grid);
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 7);
            colony.AttachVegetation(vegetation);
            int before = PlantCells(grid, plantX, shape);

            for (int i = 0; i < 60 * 60; i++)
                colony.Tick(Dt);
            Assert.AreEqual(before, PlantCells(grid, plantX, shape), "Sem a marca de Coletar, a planta da superfície fica.");
            Assert.AreEqual(0, colony.HarvestedPixels);

            CollectToolTests.MarkPlantsToCollect(grid);
            var granular = new GranularSimulation();
            for (int i = 0; i < 60 * 300 && colony.HarvestedPixels == 0; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
            }
            Assert.Greater(colony.HarvestedPixels, 0, "Marcada, a planta é cortada e levada aos canteiros.");
        }

        [Test]
        public void GroundGrass_MarkedWithCollect_IsHarvestedAsALeaf_AndGrowsBack()
        {
            PixelGrid grid = MakeWorld(400);
            PaintNutrientRoom(grid, 24, 47, 1, 3);
            PrepareCultivation(grid);
            var vegetation = new VegetationSimulation(new VegetationSettings(), seed: 11, Layout, grid.Width);
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 7);
            colony.AttachVegetation(vegetation);
            const int x0 = 60, x1 = 63;
            for (int x = x0; x <= x1; x++)
            {
                Assert.IsTrue(grid.CanCollectMark(x, Surface), "A grama do topo aceita a marca de coleta.");
                Assert.IsTrue(grid.SetCollectMarked(x, Surface, true));
                Assert.IsTrue(grid.SetMarked(x, Surface, true));
            }
            Assert.IsFalse(grid.CanCollectMark(x0, Surface - 1), "Terra não: é do pincel Cavar.");

            bool Collected()
            {
                for (int x = x0; x <= x1; x++)
                    if (grid.Get(x, Surface) != CellMaterial.Dirt)
                        return false;
                return true;
            }
            for (int i = 0; i < 60 * 300 && !Collected(); i++)
                colony.Tick(Dt);
            Assert.IsTrue(Collected(), "A grama marcada é colhida e o bloco fica terra.");
            Assert.AreEqual(0, colony.TotalDelivered, "Nada foi cavado como terra para o despejo.");
            Assert.IsFalse(grid.IsMarked(x0, Surface), "A terra que ficou não é marcada para cavar.");
            Assert.IsFalse(grid.IsCollectMarked(x0, Surface));
            for (int i = 0; i < 60 * 60 && colony.HarvestedPixels < 4; i++)
                colony.Tick(Dt);
            Assert.AreEqual(4, colony.HarvestedPixels, "As 4 folhas de grama vão aos canteiros.");

            // Um passo de crescimento das plantas depois de ver a terra exposta: volta a ser grama.
            float period = new VegetationSettings().GrowSeconds;
            for (float t = 0f; t < 2f * period + 1f; t += 0.25f)
                vegetation.Step(grid, 0.25f);
            for (int x = x0; x <= x1; x++)
                Assert.AreEqual(CellMaterial.Grass, grid.Get(x, Surface), "A grama colhida cresce de novo.");
        }

        [Test]
        public void Gardeners_AndDiggers_NeverTouchPlants()
        {
            var (grid, vegetation, plantX, shape) = MakeGarden();
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 7);
            colony.AttachVegetation(vegetation);
            foreach (Ant ant in colony.Ants)
                ant.Role = AntRole.Gardener;
            colony.Ants[0].Role = AntRole.Digger;
            int before = PlantCells(grid, plantX, shape);

            for (int i = 0; i < 60 * 40; i++)
                colony.Tick(Dt);

            Assert.AreEqual(before, PlantCells(grid, plantX, shape), "Jardineira (cultivo de fungo) e escavadora não cortam planta.");
            Assert.AreEqual(0, colony.HarvestedPixels);
            Assert.AreEqual(-1, colony.GardenTarget);
        }

        [Test]
        public void Colony_PicksTheNearestPlantToTheEntrance_ThenTheBiggest()
        {
            PixelGrid grid = MakeWorld(400);
            var vegetation = new VegetationSimulation(new VegetationSettings(), seed: 11, Layout, grid.Width);
            vegetation.Populate(grid);
            CollectToolTests.MarkPlantsToCollect(grid);
            PaintNutrientRoom(grid, 30, 35, 1, 3);
            AddBeds(grid, 31); // a planta-alvo precisa de um canteiro alcançável esperando planta

            int expected = -1, bestRows = 0, bestDistance = int.MaxValue, candidates = 0;
            foreach (int x in vegetation.Plants)
            {
                if (!vegetation.IsHarvestable(grid, x, out int rows))
                    continue;
                candidates++;
                int distance = Mathf.Abs(x - Layout.EntranceX);
                if (distance < bestDistance || distance == bestDistance && rows > bestRows)
                {
                    expected = x;
                    bestRows = rows;
                    bestDistance = distance;
                }
            }
            Assert.GreaterOrEqual(candidates, 2, "A seed deveria ter mais de uma planta para comparar.");

            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 7);
            colony.AttachVegetation(vegetation);
            colony.Tick(Dt);
            Assert.AreEqual(expected, colony.GardenTarget, "Mais perto da entrada primeiro; no empate, a maior (regra do AntFarmGuide).");
        }

        [Test]
        public void Plant_OnlyBecomesATarget_AfterGrowingTheMinimum()
        {
            var (grid, vegetation, plantX, shape) = MakeGarden();
            Assert.IsTrue(vegetation.IsHarvestable(grid, plantX, out int rows));
            Assert.AreEqual(shape.Height, rows);

            // Recém-brotada (só a ponta para fora): ainda não vale, mesmo com pixels para cortar.
            vegetation.SetSunkRows(plantX, shape.Height - 1);
            Assert.IsFalse(vegetation.IsHarvestable(grid, plantX, out rows));
            Assert.AreEqual(1, rows);

            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 7);
            colony.AttachVegetation(vegetation);
            colony.Tick(Dt);
            Assert.AreEqual(-1, colony.GardenTarget, "Planta que não cresceu o mínimo não é escolhida.");

            vegetation.SetSunkRows(plantX, 0);
            Assert.IsTrue(vegetation.IsHarvestable(grid, plantX, out _), "Crescida, vale.");
        }

        [Test]
        public void Ants_CanClimbAndEnterPlants_LikeTunnels()
        {
            PixelGrid grid = MakeWorld();
            PlantBlade(grid, 6);
            int y = Surface + 4;
            Assert.IsTrue(AntNavigation.IsWalkable(grid, BladeX + 1, y), "Planta serve de apoio.");
            Assert.IsTrue(AntNavigation.IsWalkable(grid, BladeX, y), "Dentro da planta a formiga passa.");
            Assert.IsFalse(AntNavigation.IsWalkable(grid, BladeX + 1, y + 10), "Longe da planta é céu.");
        }

        [Test]
        public void DisconnectedPlantPieces_BecomeFallingPixels()
        {
            PixelGrid grid = MakeWorld();
            PlantBlade(grid, 4);
            for (int i = 0; i < 3; i++)
                grid.Set(BladeX + 6 + i, Surface + 9, CellMaterial.PlantGrass); // pedaço solto no ar
            int dropped = VegetationSimulation.DropDisconnected(grid, BladeX + 5, Surface + 8);
            Assert.AreEqual(3, dropped);
            Assert.AreEqual(4, BladeCells(grid), "A planta ligada à raiz não é tocada.");
            var granular = new GranularSimulation();
            for (int i = 0; i < 40; i++)
                granular.Step(grid);
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(CellMaterial.Empty, grid.Get(BladeX + 6 + i, Surface + 9), "O pixel saiu do ar.");
                Assert.IsTrue(CellMaterials.IsPlantDebris(grid.Get(BladeX + 6 + i, Surface + 1)), "E pousou no chão.");
                Assert.IsTrue(grid.IsMarked(BladeX + 6 + i, Surface + 1), "Marcado para a colheita.");
            }
        }

        [Test]
        public void CuttingTheBase_DropsTheWholePlantAbove()
        {
            PixelGrid grid = MakeWorld();
            PlantBlade(grid, 6);
            int y = Surface + 2; // primeiro pixel acima da raiz
            grid.Set(BladeX, y, CellMaterial.Empty, 0);
            Assert.AreEqual(4, VegetationSimulation.DropDisconnected(grid, BladeX, y), "Os 4 pixels acima do corte ficam sem raiz.");
            Assert.AreEqual(1, BladeCells(grid), "Fica só a raiz.");
        }

        [Test]
        public void Colony_HarvestsAWidePlant()
        {
            // Touceira larga: 13 colunas, mais alta no meio (silhueta de sprite), com furos.
            var cells = new System.Collections.Generic.List<Vector2Int>();
            for (int dx = -6; dx <= 6; dx++)
            {
                int h = 18 - Mathf.Abs(dx) * 2;
                for (int i = 0; i < h; i++)
                {
                    if (i > 2 && dx % 2 != 0 && i % 4 == 0)
                        continue;
                    cells.Add(new Vector2Int(dx, i));
                }
            }
            var wide = new PlantShape(cells);
            var (grid, vegetation, plantX, shape) = MakeGarden(new[] { wide });
            AddBeds(grid, 24, 27, 30, 33, 36, 39, 42, 45);
            AddPuddle(grid);
            // Sala da rainha ao lado do ninho: sem ela, a rainha vagaria pelo formigueiro.
            for (int x = 14; x <= 18; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            // A colheita leva até 30 min de jogo; o teste é da colheita, sem morte de formigas.
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 5);
            colony.AttachVegetation(vegetation);
            int expected = HarvestableCells(shape);

            var granular = new GranularSimulation();
            for (int i = 0; i < 60 * 1800 && colony.HarvestedPixels < expected; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
            }
            // A touceira fica longe da sala de nutrientes: as comuns levam um pixel por vez, então a colheita é lenta.
            Assert.AreEqual(expected, colony.HarvestedPixels,
                            $"colhidos; plantas restantes {PlantCells(grid, plantX, shape)} (raiz: {shape.Cells.Length - expected})");
        }

        [Test]
        public void Colony_ReleasesThePixelFirst_AndOnlyThenCollectsItFromTheGround()
        {
            var (grid, vegetation, plantX, shape) = MakeGarden();
            PrepareCultivation(grid);
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 7);
            colony.AttachVegetation(vegetation);
            var granular = new GranularSimulation();
            int expected = HarvestableCells(shape);

            bool sawFallen = false;
            for (int i = 0; i < 60 * 1200 && colony.HarvestedPixels < expected; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
                for (int y = Surface + 1; y < grid.Height; y++)
                {
                    for (int x = plantX - 8; x <= plantX + 8; x++)
                    {
                        if (!CellMaterials.IsPlantDebris(grid.Get(x, y)))
                            continue;
                        sawFallen = true;
                        Assert.IsTrue(grid.IsMarked(x, y), "O pixel solto mantém a marca de colheita.");
                    }
                }
            }

            Assert.IsTrue(sawFallen, "A formiga solta o pixel antes de colhê-lo.");
            Assert.AreEqual(expected, colony.HarvestedPixels, "Todos os pixels soltos acabam colhidos.");
            Assert.AreEqual(shape.Cells.Length - expected, PlantCells(grid, plantX, shape), "Sobra só a raiz.");
        }

        [Test]
        public void Colony_StopsHarvesting_WhenNoBedWaitsForAPlant()
        {
            PixelGrid grid = MakeWorld(400);
            var vegetation = new VegetationSimulation(new VegetationSettings(), seed: 11, Layout, grid.Width);
            vegetation.Populate(grid);
            CollectToolTests.MarkPlantsToCollect(grid);
            PaintNutrientRoom(grid, 30, 35, 1, 3);
            AddBeds(grid, 31); // um canteiro e nenhuma água: plantado, ele fica esperando
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3);
            colony.AttachVegetation(vegetation);

            var granularSim = new GranularSimulation();
            for (int i = 0; i < 60 * 90; i++)
            {
                colony.Tick(Dt);
                granularSim.Step(grid);
            }

            Assert.AreEqual(BedStage.Planted, grid.GetBedStage(31, 1), "O canteiro recebeu a planta e espera água.");
            Assert.AreEqual(1, colony.HarvestedPixels, "Sem canteiro esperando planta, ninguém colhe mais.");
            Assert.IsFalse(colony.CanHarvest);
            Assert.IsTrue(colony.HarvestPaused);
            Assert.AreEqual(0, colony.TotalNutrients, "Sem água, nada brota.");
        }

        [Test]
        public void Harvesters_GoHomeWhenNoBedWaits_AndOnlyReturnWhenMoreThanHalfWait()
        {
            var (grid, vegetation, plantX, _) = MakeGarden();
            int[] beds = { 24, 27, 30, 33 };
            AddBeds(grid, beds);
            // Todos já plantados e sem água no mapa: nenhum brota nem volta a esperar planta sozinho.
            foreach (int x in beds)
                grid.SetBed(x, 1, BedStage.Planted);
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 5);
            colony.AttachVegetation(vegetation);
            // A cortadeira começa no pé da planta, onde esperaria se houvesse canteiro.
            Ant gardener = colony.Ants[0];
            gardener.Role = AntRole.Cutter;
            gardener.X = plantX;
            gardener.Y = Surface + 1;
            gardener.FromX = gardener.X;
            gardener.FromY = gardener.Y;

            var granular = new GranularSimulation();
            void Run(float seconds)
            {
                for (float t = 0f; t < seconds; t += Dt)
                {
                    colony.Tick(Dt);
                    granular.Step(grid);
                }
            }

            Run(90f);
            Assert.IsTrue(colony.HarvestPaused, "Nenhum canteiro espera planta: a colheita pausa.");
            Assert.LessOrEqual(gardener.Y, Surface, "A cortadora volta ao formigueiro em vez de esperar no pé da planta.");

            // Metade dos canteiros esperando ainda não basta (2 de 4): é preciso mais da metade.
            grid.SetBed(beds[0], 1, BedStage.Soil);
            grid.SetBed(beds[1], 1, BedStage.Soil);
            Run(3f);
            Assert.IsTrue(colony.HarvestPaused, "Com exatamente metade esperando ainda não volta a cortar.");

            grid.SetBed(beds[2], 1, BedStage.Soil);
            Run(1f);
            Assert.IsFalse(colony.HarvestPaused, "Mais da metade esperando planta: a colheita reabre.");

            int harvested = colony.HarvestedPixels;
            Run(240f);
            Assert.Greater(colony.HarvestedPixels, harvested, "Reaberta, a cortadora volta ao corte e planta pixels novos.");
        }

        /// <summary>
        /// Relato de 2026-10-26 (auto-save com o depósito de alimentos em 133 de 150): com depósito, a colheita só reabria com
        /// mais da metade dele livre, e as cortadeiras ignoravam a planta marcada mesmo com vaga. Com depósito, qualquer vaga
        /// reabre.
        /// </summary>
        [Test]
        public void WithAFoodDepotMoreThanHalfFull_CuttersStillCutTheMarkedPlant()
        {
            var (grid, vegetation, _, _) = MakeGarden();
            // Depósito de 7 × 3 células no corredor, cheio: a colheita pausa.
            for (int x = 50; x <= 56; x++)
            for (int y = 1; y <= 3; y++)
            {
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Food, true));
                Assert.IsTrue(grid.SetStored(x, y, StoredItems.Of(CellMaterial.PlantLeaf)));
            }
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 5);
            colony.AttachVegetation(vegetation);
            foreach (Ant ant in colony.Ants)
                ant.Role = AntRole.Cutter;
            var granular = new GranularSimulation();
            void Run(float seconds)
            {
                for (float t = 0f; t < seconds; t += Dt)
                {
                    colony.Tick(Dt);
                    granular.Step(grid);
                }
            }

            Run(5f);
            Assert.IsTrue(colony.HarvestPaused, "Depósito cheio: a colheita pausa.");
            // Saem 3 itens (as 3 vagas são bem menos que a metade do depósito).
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetStored(56, y, StoredItems.None));
            Run(1f);
            Assert.IsFalse(colony.HarvestPaused, "Com vaga no depósito, a colheita reabre.");
            int Stored() => grid.StoredCount(StorageKind.Food);
            for (float t = 0f; t < 120f && Stored() < 21; t += Dt)
            {
                colony.Tick(Dt);
                granular.Step(grid);
            }
            Assert.AreEqual(21, Stored(), "As cortadeiras cortam a planta marcada até encher as vagas.");
        }

        /// <summary>
        /// Pedido atendido (pedido do desenvolvedor em 2026-10-19): um canteiro esperando planta chama uma formiga para
        /// cortar, não a colônia inteira em fila até a planta.
        /// </summary>
        [Test]
        public void OneBedWaiting_OnlyOneAntGoesToCut()
        {
            var (grid, vegetation, _, _) = MakeGarden();
            AddBeds(grid, 24);
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 5);
            colony.AttachVegetation(vegetation);
            for (int i = 0; i < 7; i++)
                colony.Spawn(AntRole.Worker);

            var granular = new GranularSimulation();
            int most = 0;
            for (int i = 0; i < 60 * 240 && grid.GetBedStage(24, 1) == BedStage.Soil; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
                int cutting = 0;
                foreach (Ant ant in colony.Ants)
                {
                    bool onPlant = ant.State == AntState.Digging && CellMaterials.IsPlant(grid.Get(ant.DigX, ant.DigY));
                    cutting += ant.Errand == AntErrand.Cut || onPlant ? 1 : 0;
                }
                most = Mathf.Max(most, cutting);
            }

            Assert.AreEqual(1, most, "Um canteiro esperando: uma formiga atende o pedido de planta.");
            Assert.AreNotEqual(BedStage.Soil, grid.GetBedStage(24, 1), "O canteiro ainda recebe a planta.");
        }

        /// <summary>
        /// KI-011: pixel de planta solto selado dentro da terra (nenhuma formiga chega a ele) não reserva a vaga do canteiro;
        /// antes ele contava em <c>PlantDebrisCount</c> e o corte nunca começava.
        /// </summary>
        [Test]
        public void UnreachableLoosePlantPixel_DoesNotHoldTheBedsSlot()
        {
            var (grid, vegetation, _, _) = MakeGarden();
            AddBeds(grid, 24);
            for (int x = 100; x <= 101; x++)
            {
                grid.Set(x, 6, CellMaterial.FallenLeaf);
                Assert.IsTrue(grid.SetMarked(x, 6, true));
            }
            Assert.AreEqual(2, grid.PlantDebrisCount);
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 5);
            colony.AttachVegetation(vegetation);

            var granular = new GranularSimulation();
            for (int i = 0; i < 60 * 240 && grid.GetBedStage(24, 1) == BedStage.Soil; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
            }

            Assert.AreNotEqual(BedStage.Soil, grid.GetBedStage(24, 1), "O canteiro recebe planta cortada mesmo com pixels soltos inalcançáveis no mapa.");
            Assert.AreEqual(2, grid.PlantDebrisCount - CountDebrisOutside(grid, 100, 101, 6), "Os pixels selados continuam lá.");
        }

        static int CountDebrisOutside(PixelGrid grid, int x0, int x1, int y)
        {
            int n = 0;
            for (int yy = 0; yy < grid.Height; yy++)
            for (int x = 0; x < grid.Width; x++)
                if (CellMaterials.IsPlantDebris(grid.Get(x, yy)) && !(yy == y && x >= x0 && x <= x1))
                    n++;
            return n;
        }

        [Test]
        public void Colony_StartsWithOnlyWorkers()
        {
            var colony = new AntColony(MakeWorld(), new ColonySettings(), Layout, seed: 1);
            Assert.AreEqual(colony.Ants.Count, colony.CountOf(AntRole.Worker), "Classes só existem depois de compradas.");
        }

        [Test]
        public void EggCost_GrowsWithTheColony()
        {
            var settings = new ColonySettings();
            var colony = new AntColony(MakeWorld(), settings, Layout, seed: 1);
            Assert.AreEqual(settings.EggCostFreeAdults, colony.Ants.Count, "A partida começa com as adultas que não encarecem o ovo.");
            int start = colony.CostOf(AntRole.Worker);
            Assert.AreEqual(Mathf.RoundToInt(start * 34f / 18f), colony.CostOf(AntRole.Soldier), 1, "As classes seguem a proporção do design.");
            Assert.AreEqual(19, Mathf.RoundToInt(settings.EggBaseCost * Mathf.Pow(settings.EggCostGrowth, 994)), "~19 N com 1000 adultas.");
            float smith3000 = settings.EggBaseCost * Mathf.Pow(settings.EggCostGrowth, 3000 - settings.EggCostFreeAdults) * 40f / 18f;
            Assert.AreEqual(1000f, smith3000, 50f, "Ferreira, a classe mais cara: ~1000 N com 3000 adultas (2026-12-09).");
        }

        [Test]
        public void AntRoles_CostsAndWorkFollowTheDesign()
        {
            var colony = new AntColony(MakeWorld(), new ColonySettings(), Layout, seed: 1);
            Assert.AreEqual(4, colony.CostOf(AntRole.Worker), "Comum: 4 N com as adultas iniciais (REQ-077, reduzido em 2026-12-06).");
            Assert.Greater(colony.CostOf(AntRole.Digger), colony.CostOf(AntRole.Carrier));
            Assert.Greater(colony.CostOf(AntRole.Carrier), colony.CostOf(AntRole.Worker));
            Assert.IsTrue(AntRoles.Harvests(AntRole.Worker) && AntRoles.Harvests(AntRole.Carrier) && AntRoles.Harvests(AntRole.Cutter));
            Assert.IsFalse(AntRoles.Harvests(AntRole.Gardener) || AntRoles.Harvests(AntRole.Digger), "Jardineira cuida do fungo; escavadora, das obras.");
            Assert.IsTrue(AntRoles.CutsFirst(AntRole.Cutter) && !AntRoles.CutsFirst(AntRole.Worker));
            Assert.AreEqual(0.5f, AntRoles.DigTimeFactor(AntRole.Digger), "Escavadora: 32 contra 16 células/s.");
            Assert.AreEqual(0.5f, AntRoles.CutTimeFactor(AntRole.Cutter), "Cortadeira: 1 s contra 2 s.");
            Assert.Greater(AntRoles.SpeedFactor(AntRole.Carrier), 1f);
            Assert.Less(AntRoles.SpeedFactor(AntRole.Gardener), 1f);
        }

        [Test]
        public void Snapshot_RoundTripsNutrientRoomPlantsAndEconomy()
        {
            PixelGrid grid = MakeWorld();
            PlantBlade(grid, 4);
            PaintNutrientRoom(grid, 30, 33, 1, 2);
            grid.SetNutrient(30, 2, true);
            AddBeds(grid, 32);
            grid.SetBed(32, 1, BedStage.Growing, 7.3f);
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3);
            colony.RestoreNutrients(5, 12, 13);

            var rain = new RainSimulation(new RainSettings(), 3);
            var water = new WaterSimulation(new WaterSettings(), grid, 3);
            var vegetation = new VegetationSimulation(new VegetationSettings(), 3, Layout, grid.Width);
            vegetation.SetSunkRows(BladeX, 5);
            GameSnapshot saved = GameSnapshot.Capture(grid, colony, rain, water, 0, 3, 1.0, vegetation);
            var stream = new MemoryStream();
            saved.Write(stream);
            stream.Position = 0;
            GameSnapshot loaded = GameSnapshot.Read(stream);

            PixelGrid grid2 = MakeWorld();
            loaded.ApplyTo(grid2);
            var colony2 = new AntColony(grid2, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3);
            loaded.ApplyTo(colony2);
            var vegetation2 = new VegetationSimulation(new VegetationSettings(), 3, Layout, grid2.Width);
            loaded.ApplyTo(vegetation2);
            Assert.AreEqual(5, vegetation2.GetSunkRows(BladeX), "As linhas enterradas da planta voltam com o save.");

            Assert.AreEqual(8, grid2.NutrientRoomCount);
            Assert.IsTrue(grid2.HasNutrient(30, 2));
            Assert.AreEqual(1, grid2.BedCount);
            Assert.AreEqual(CellMaterial.Spoil, grid2.Get(32, 1));
            Assert.AreEqual(BedStage.Growing, grid2.GetBedStage(32, 1), "O canteiro volta na mesma etapa.");
            Assert.AreEqual(7.3f, grid2.GetBedGrow(32, 1), 1e-4f, "E com o tempo que faltava para brotar.");
            Assert.AreEqual(4, BladeCells(grid2));
            Assert.IsFalse(grid2.IsMarked(BladeX, Surface + 4), "Planta em pé não tem marca de colheita.");
            Assert.AreEqual(colony.Ants.Count, colony2.Ants.Count);
            for (int i = 0; i < colony.Ants.Count; i++)
                Assert.AreEqual(colony.Ants[i].Role, colony2.Ants[i].Role, "O papel de cada formiga volta com o save.");
            Assert.AreEqual(5, colony2.Nutrients);
            Assert.AreEqual(12, colony2.TotalNutrients);
            Assert.AreEqual(13, colony2.HarvestedPixels);
        }

        [Test]
        public void HarvestStopped_NoAntCutsPlants_AndTurningItBackOn_Resumes()
        {
            var (grid, vegetation, plantX, shape) = MakeGarden();
            PrepareCultivation(grid);
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 7);
            colony.AttachVegetation(vegetation);
            colony.Work.SetEnabled(WorkSection.Harvest, false);
            var granular = new GranularSimulation();
            int before = PlantCells(grid, plantX, shape);
            for (int i = 0; i < 60 * 60; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
                Assert.AreEqual(0, colony.WorkersIn(WorkSection.Harvest), "Seção parada: ninguém vai cortar.");
            }
            Assert.AreEqual(before, PlantCells(grid, plantX, shape), "Com a coleta parada, a planta fica inteira.");

            colony.Work.SetEnabled(WorkSection.Harvest, true);
            for (int i = 0; i < 60 * 600 && colony.HarvestedPixels == 0; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
            }
            Assert.Greater(colony.HarvestedPixels, 0, "Religada, a coleta volta.");
        }

        [Test]
        public void ForagingQueen_CutsAndStoresPlants_WithTheAntsOffTheJob()
        {
            var (grid, vegetation, plantX, shape) = MakeGarden();
            PrepareCultivation(grid);
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 7);
            colony.AttachVegetation(vegetation);
            // Limite 0: as formigas ficam fora da coleta (cortar e recolher pedaços); a rainha não segue limites e colhe.
            colony.Work.SetLimit(WorkSection.Harvest, 0);
            colony.Work.SetLimit(WorkSection.Dig, 0);
            var granular = new GranularSimulation();

            for (int i = 0; i < 60 * 120; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
            }
            Assert.AreEqual(0, colony.HarvestedPixels, "No ninho, a rainha não colhe.");

            colony.QueenJob = QueenJob.Worker;
            bool queenOutside = false;
            for (int i = 0; i < 60 * 900 && colony.HarvestedPixels == 0; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
                queenOutside |= colony.QueenPlace == ColonyPlace.Outdoor;
                Assert.AreEqual(0, colony.WorkersIn(WorkSection.Harvest), "Nenhuma formiga entra na coleta com limite 0.");
            }
            Assert.IsTrue(queenOutside, "A rainha operária sai do formigueiro.");
            Assert.Greater(colony.HarvestedPixels, 0, "A rainha cortou, carregou e plantou um pedaço num canteiro.");
            Assert.Less(PlantCells(grid, plantX, shape), shape.Cells.Length);
        }

        [Test]
        public void WorkerQueen_RespectsAStoppedSection()
        {
            var (grid, vegetation, _, _) = MakeGarden();
            PrepareCultivation(grid);
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 7);
            colony.AttachVegetation(vegetation);
            colony.Work.SetEnabled(WorkSection.Harvest, false);
            colony.Work.SetEnabled(WorkSection.Dig, false);
            colony.QueenJob = QueenJob.Worker;
            var granular = new GranularSimulation();

            for (int i = 0; i < 60 * 300; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
                Assert.IsFalse(colony.Queen.State == AntState.Digging, "Com a coleta e a escavação paradas, a rainha não corta nem cava.");
            }
            Assert.AreEqual(0, colony.HarvestedPixels, "Coleta parada: nem a rainha colhe.");
        }
    }
}
