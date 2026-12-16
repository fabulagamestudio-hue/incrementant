using System;
using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Lagarta (REQ-234, documento 56): entra pela borda, sobe na planta e come de cima para baixo, sai depois de 25 células,
    /// é caçada pelos soldados, morre pelo dedo como o cupim, vira corpo de presa de 6 segmentos de 2 nutrientes e vai para o
    /// save (versão 67).
    /// </summary>
    public sealed class CaterpillarTests
    {
        // Sem a forma da arte (estática; a partida no Editor a deixa registrada): um bloco por segmento.
        [SetUp]
        public void ForgetPreyShapes()
        {
            PreyShape.Register(PreyKind.Caterpillar, null);
        }

        const float Dt = 0.1f;
        const int Surface = 20;
        static TerrainLayout Layout => new TerrainLayout(20, new Vector2Int(20, 1), 50, 55);

        /// <summary>Folha inclinada para a esquerda: a ponta fica 3 colunas antes da raiz.</summary>
        static PlantShape[] LeaningShapes()
        {
            var cells = new System.Collections.Generic.List<Vector2Int>();
            for (int dy = 0; dy < 10; dy++)
                cells.Add(new Vector2Int(-dy / 3, dy));
            return new[] { new PlantShape(cells) };
        }

        /// <summary>Solo plano em y = 20, corredor em y 1 a 3, poço em x = 20 até a superfície, plantas nascidas da seed.</summary>
        static (PixelGrid grid, VegetationSimulation vegetation) MakeWorld(PlantShape[] shapes = null)
        {
            var grid = new PixelGrid(400, 50);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, Surface);
                for (int y = 1; y <= Surface; y++)
                    grid.Set(x, y, y == Surface ? CellMaterial.Grass : CellMaterial.Dirt);
            }
            for (int x = 2; x < grid.Width - 2; x++)
            for (int y = 1; y <= 3; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int y = 1; y <= Surface; y++)
                grid.Set(20, y, CellMaterial.Empty);
            var vegetation = shapes == null
                ? new VegetationSimulation(new VegetationSettings(), seed: 11, Layout, grid.Width)
                : new VegetationSimulation(new VegetationSettings(), seed: 11, Layout, grid.Width, shapes, shapes);
            vegetation.Populate(grid);
            Assert.Greater(vegetation.PlantCount, 0, "A seed deveria ter alguma planta.");
            return (grid, vegetation);
        }

        static AntColony MakeColony(PixelGrid grid, VegetationSimulation vegetation)
        {
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3) { RaidsEnabled = false };
            colony.AttachVegetation(vegetation);
            colony.RestoreQueen(30, 2, 1);
            colony.Tick(Dt);
            return colony;
        }

        static bool TickUntil(AntColony colony, Func<bool> condition, float maxSeconds)
        {
            for (float t = 0f; t < maxSeconds; t += Dt)
            {
                if (condition())
                    return true;
                colony.Tick(Dt);
            }
            return condition();
        }

        /// <summary>Linha mais alta com planta na coluna de raiz <paramref name="rootX"/> (−1 sem planta).</summary>
        static int TopRow(PixelGrid grid, VegetationSimulation vegetation, int rootX) =>
            vegetation.TryGetHarvestRow(grid, rootX, out int row, out _, out _) ? row : -1;

        [Test]
        public void Caterpillar_ClimbsTheNearestPlant_AndEatsItFromTheTop()
        {
            (PixelGrid grid, VegetationSimulation vegetation) = MakeWorld();
            AntColony colony = MakeColony(grid, vegetation);
            Caterpillar caterpillar = colony.SpawnCaterpillar(1);
            Assert.IsTrue(TickUntil(colony, () => caterpillar.PlantX >= 0, 2f), "Escolhe uma planta ao entrar.");
            int plant = caterpillar.PlantX;
            int top = TopRow(grid, vegetation, plant);
            Assert.Greater(top, Surface + 1);

            Assert.IsTrue(TickUntil(colony, () => colony.PlantCellsEatenByCaterpillars >= 2, 240f), "Chega à planta e come.");
            Assert.AreEqual(plant, caterpillar.PlantX, "Come a mesma planta enquanto ela tiver folhas.");
            Assert.LessOrEqual(TopRow(grid, vegetation, plant), top, "Come de cima para baixo.");
            Assert.Greater(caterpillar.Head.y, Surface + 1.5f, "A cabeça está no alto do caule.");
            Assert.AreEqual(CellMaterial.Empty, grid.Get(plant, top + 1), "Acima da ponta não sobra planta.");
        }

        /// <summary>
        /// Folha inclinada para o lado de onde ela chega (relato do Play Mode em 2026-12-16): ela sobe em diagonal até a ponta,
        /// sem ficar indo e voltando na base pelo rastro do chão.
        /// </summary>
        [Test]
        public void Caterpillar_ClimbsALeaningPlant_TowardsTheSideItCameFrom()
        {
            (PixelGrid grid, VegetationSimulation vegetation) = MakeWorld(LeaningShapes());
            AntColony colony = MakeColony(grid, vegetation);
            Caterpillar caterpillar = colony.SpawnCaterpillar(1);
            Assert.IsTrue(TickUntil(colony, () => colony.PlantCellsEatenByCaterpillars >= 1, 240f), "Chega à ponta inclinada e come.");
            Assert.Less(caterpillar.Head.x, caterpillar.PlantX, "A cabeça está na ponta, antes da raiz.");
        }

        /// <summary>
        /// Folha de 2 células de largura, alta e bem inclinada (relato do desenvolvedor em 2026-12-16: ela subia em linha reta
        /// pelo ar até a ponta e, lá, o corpo se espalhava): sobe pela folha, com cada segmento sobre ela.
        /// </summary>
        [Test]
        public void Caterpillar_ClimbsAlongTheLeaf_NotThroughTheAir()
        {
            var cells = new System.Collections.Generic.List<Vector2Int>();
            for (int dy = 0; dy < 21; dy++)
            {
                cells.Add(new Vector2Int(-dy * 2 / 3, dy));
                cells.Add(new Vector2Int(-dy * 2 / 3 + 1, dy));
            }
            PlantShape[] shapes = { new PlantShape(cells) };
            (PixelGrid grid, VegetationSimulation vegetation) = MakeWorld(shapes);
            AntColony colony = MakeColony(grid, vegetation);
            Caterpillar caterpillar = colony.SpawnCaterpillar(1);
            float worst = 0f;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                if (colony.PlantCellsEatenByCaterpillars >= 5)
                    return true;
                for (int i = 0; i < Caterpillar.Segments; i++)
                {
                    Vector2 p = caterpillar.SegmentPoint(i, out _);
                    if (p.y < Surface + 1.5f)
                        continue;
                    float nearest = float.MaxValue;
                    for (int x = Mathf.FloorToInt(p.x) - 2; x <= Mathf.FloorToInt(p.x) + 2; x++)
                    for (int y = Mathf.FloorToInt(p.y) - 2; y <= Mathf.FloorToInt(p.y) + 2; y++)
                        if (CellMaterials.IsPlant(grid.Get(x, y)))
                            nearest = Mathf.Min(nearest, new Vector2(Mathf.Max(0f, Mathf.Abs(p.x - x - 0.5f) - 0.5f),
                                                                  Mathf.Max(0f, Mathf.Abs(p.y - y - 0.5f) - 0.5f)).magnitude);
                    worst = Mathf.Max(worst, nearest);
                }
                return false;
            }, 300f), "Chega à ponta e come 5 células.");
            Assert.LessOrEqual(worst, 0.75f, "Cada segmento fora do chão está sobre a folha, subindo e comendo (a cabeça na célula que acabou de comer toca a folha só pela quina: 0,71).");
            Assert.Greater(caterpillar.Head.y, Surface + 15f, "A cabeça está no alto da folha.");
        }

        /// <summary>
        /// Satisfeita na ponta da folha, desce de cabeça para baixo (pedido do desenvolvedor em 2026-12-16: antes descia de
        /// ré), sem pular, e sai andando.
        /// </summary>
        [Test]
        public void Caterpillar_ClimbsDownHeadFirst_AfterEating()
        {
            var cells = new System.Collections.Generic.List<Vector2Int>();
            for (int dy = 0; dy < 30; dy++)
            {
                cells.Add(new Vector2Int(-dy / 3, dy));
                cells.Add(new Vector2Int(-dy / 3 + 1, dy));
            }
            PlantShape[] shapes = { new PlantShape(cells) };
            (PixelGrid grid, VegetationSimulation vegetation) = MakeWorld(shapes);
            AntColony colony = MakeColony(grid, vegetation);
            Caterpillar caterpillar = colony.SpawnCaterpillar(1);
            Assert.IsTrue(TickUntil(colony, () => caterpillar.Leaving, 600f), "Come a refeição na folha.");
            Assert.Greater(caterpillar.Head.y, Surface + 10f, "Está no alto da folha.");

            bool headFirst = false;
            float jump = 0f;
            Vector2 last = caterpillar.Head;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                jump = Mathf.Max(jump, Vector2.Distance(last, caterpillar.Head));
                last = caterpillar.Head;
                Vector2 tail = caterpillar.SegmentPoint(0, out _);
                if (caterpillar.Head.y > Surface + 2f && caterpillar.Head.y < tail.y - Caterpillar.Length * 0.8f)
                    headFirst = true;
                return caterpillar.Head.y < Surface + 1.1f && Mathf.Abs(tail.y - (Surface + 1f)) < 0.1f;
            }, 120f), "Desce até o chão e deita o corpo andando.");
            Assert.IsTrue(headFirst, "Na descida a cabeça vai embaixo e a cauda em cima.");
            Assert.LessOrEqual(jump, AntColony.CaterpillarFleeSpeed * Dt + 0.01f, "Sem saltos da cabeça.");
        }

        /// <summary>
        /// A planta ficou para trás (relato do Play Mode em 2026-12-16): ela dá meia-volta uma vez, sem esquecer a planta, e sobe;
        /// antes virava a cada passo na base do caule.
        /// </summary>
        [Test]
        public void Caterpillar_TurnsAroundOnce_ForAPlantBehindIt()
        {
            (PixelGrid grid, VegetationSimulation vegetation) = MakeWorld(LeaningShapes());
            AntColony colony = MakeColony(grid, vegetation);
            int plant = -1;
            foreach (int x in vegetation.Plants)
            {
                if (x > 40 && vegetation.IsHarvestable(grid, x, out _))
                {
                    plant = x;
                    break;
                }
            }
            Assert.GreaterOrEqual(plant, 0);
            colony.RestoreCaterpillar(true, -1f, new CaterpillarRecord
            {
                Present = true, HeadX = plant + 4.5f, Direction = 1, Health = 30f, MaxHealth = 30f,
            });
            Caterpillar caterpillar = colony.Caterpillar;
            Assert.IsTrue(TickUntil(colony, () => colony.PlantCellsEatenByCaterpillars >= 1, 120f), "Vira, sobe e come.");
            Assert.AreEqual(plant, caterpillar.PlantX);
            Assert.AreEqual(-1, caterpillar.Direction, "Virou para a planta.");
        }

        /// <summary>
        /// Lago junto da borda esquerda (relato do Play Mode em 2026-12-16: ela andava pelo fundo do lago): a entrada passa para
        /// a direita e ela não cruza a água até nenhuma planta.
        /// </summary>
        [Test]
        public void Caterpillar_DoesNotCrossWater()
        {
            (PixelGrid grid, VegetationSimulation vegetation) = MakeWorld();
            AntColony colony = MakeColony(grid, vegetation);
            int water = grid.Active.xMin + 1;
            for (int x = water; x < water + 3; x++)
                Assert.IsTrue(grid.SetWater(x, Surface + 1, true), $"Água na coluna {x}.");
            Assert.AreEqual(-1, colony.CaterpillarEntrySide(1), "Pela esquerda nenhuma planta é alcançável a seco.");

            Caterpillar caterpillar = colony.SpawnCaterpillar(-1);
            float minX = float.MaxValue;
            TickUntil(colony, () =>
            {
                if (colony.Caterpillar != null)
                    minX = Mathf.Min(minX, caterpillar.Head.x);
                return colony.PlantCellsEatenByCaterpillars >= 1;
            }, 600f);
            Assert.GreaterOrEqual(colony.PlantCellsEatenByCaterpillars, 1, "Come uma planta do lado seco.");
            Assert.Greater(caterpillar.PlantX, water + 2, "A planta fica do lado seco.");
            Assert.Greater(minX, water + 2.5f, "Não entra na água.");
        }

        /// <summary>
        /// Chão com montes de terra despejada e degraus (relato do desenvolvedor em 2026-12-16: corpo dobrado de pé e cabeça
        /// solta no ar): ela anda por cima do terreno de verdade, sem afundar nele, e o corpo segue esticado.
        /// </summary>
        [Test]
        public void Caterpillar_WalksOverPilesAndSteps_WithoutFolding()
        {
            (PixelGrid grid, VegetationSimulation vegetation) = MakeWorld();
            AntColony colony = MakeColony(grid, vegetation);
            Caterpillar caterpillar = colony.SpawnCaterpillar(1);
            colony.Tick(Dt);
            int plant = caterpillar.PlantX;
            Assert.Greater(plant, 30, "A planta da seed fica longe o bastante da borda para os montes.");
            int[] extra = { 0, 1, 2, 2, 1, 0, 3, 3, 3, 0, 1, 0, 2 };
            int end = plant - 4;
            for (int x = 3; x < end; x++)
            for (int k = 1; k <= extra[(x / 2) % extra.Length]; k++)
                if (x != 20 && grid.Get(x, Surface + k) == CellMaterial.Empty)
                    grid.Set(x, Surface + k, CellMaterial.Dirt);
            float minGap = float.MaxValue, deepest = 0f;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                for (int i = 0; i < Caterpillar.Segments; i++)
                {
                    Vector2 p = caterpillar.SegmentPoint(i, out _);
                    if (i > 0)
                        minGap = Mathf.Min(minGap, p.x - caterpillar.SegmentPoint(i - 1, out _).x);
                    int column = Mathf.FloorToInt(p.x);
                    if (column >= 3 && column < end && column != 20)
                    {
                        int top = Surface;
                        while (grid.IsSolid(column, top + 1) && !CellMaterials.IsPlant(grid.Get(column, top + 1)))
                            top++;
                        deepest = Mathf.Max(deepest, top + 1 - p.y);
                    }
                }
                return caterpillar.Head.x >= end;
            }, 120f), "Atravessa os montes.");
            Assert.Greater(minGap, Caterpillar.SegmentStep * 0.6f, "O corpo não se dobra: cada segmento fica à frente do anterior.");
            Assert.LessOrEqual(deepest, 0.01f, "Os pés não entram no terreno.");
        }

        [Test]
        public void Caterpillar_LeavesThroughTheNearestEdge_AfterEatingItsMeal()
        {
            (PixelGrid grid, VegetationSimulation vegetation) = MakeWorld();
            AntColony colony = MakeColony(grid, vegetation);
            colony.SpawnCaterpillar(1);
            Assert.IsTrue(TickUntil(colony, () => colony.Caterpillar == null, 900f), "Sai depois de comer.");
            Assert.AreEqual(AntColony.CaterpillarMeal, colony.PlantCellsEatenByCaterpillars);
            Assert.AreEqual(0, colony.PreyCorpses.Count, "Saiu viva: não deixa corpo.");
        }

        [Test]
        public void Caterpillar_KilledByTheFinger_BecomesASixSegmentPreyCorpseOnTheGround()
        {
            (PixelGrid grid, VegetationSimulation vegetation) = MakeWorld();
            AntColony colony = MakeColony(grid, vegetation);
            Caterpillar caterpillar = colony.SpawnCaterpillar(1);
            Assert.IsTrue(TickUntil(colony, () => caterpillar.Head.x > 12f, 10f));
            Assert.AreEqual(AntColony.CaterpillarHealth, caterpillar.MaxHealth, 1e-4f, "Normal: vida 30.");

            for (int i = 0; i < 200 && colony.Caterpillar != null; i++)
            {
                Vector2 p = caterpillar.SegmentPoint(Caterpillar.Segments - 1, out Vector2 tangent);
                p += caterpillar.BodyNormal(tangent) * 0.5f;
                Assert.IsTrue(colony.HitCaterpillarAt(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y)), "O dedo acerta o corpo.");
                Assert.Greater(caterpillar.FleeTimer, 0f, "Mordida, ela corre.");
                colony.Tick(Dt);
            }
            Assert.IsNull(colony.Caterpillar);
            Assert.AreEqual(1, colony.CaterpillarsKilled);
            Assert.AreEqual(1, colony.PreyCorpses.Count);
            PreyCorpse corpse = colony.PreyCorpses[0];
            Assert.AreEqual(PreyKind.Caterpillar, corpse.Kind);
            Assert.AreEqual(Caterpillar.Segments, corpse.Left, "Sem a forma da arte, um bloco por segmento.");
            Assert.AreEqual(AntColony.CaterpillarBlockValue, corpse.BlockValue);
            Assert.AreEqual(caterpillar.Direction, corpse.Pose.Facing);
            foreach (Vector2Int cell in corpse.Pose.Anchors)
            {
                Assert.IsTrue(grid.Active.Contains(cell), $"Segmento {cell} dentro da área ativa.");
                Assert.AreEqual(Surface + 1, cell.y, "Deitada no chão.");
            }
        }

        [Test]
        public void Soldiers_HuntTheCaterpillar_OnTheSurface()
        {
            (PixelGrid grid, VegetationSimulation vegetation) = MakeWorld();
            AntColony colony = MakeColony(grid, vegetation);
            for (int i = 0; i < 4; i++)
                colony.Spawn(AntRole.Soldier);
            colony.SpawnCaterpillar(1);
            Assert.IsTrue(TickUntil(colony, () => colony.CaterpillarsKilled == 1, 300f), "Os soldados matam a lagarta.");
            Assert.AreEqual(1, colony.PreyCorpses.Count);
        }

        [Test]
        public void Caterpillar_IsUnlockedWithTenAdults_AndItsClockRollsThreeToEightMinutes()
        {
            (PixelGrid grid, VegetationSimulation vegetation) = MakeWorld();
            AntColony colony = MakeColony(grid, vegetation);
            colony.CaterpillarsEnabled = true;
            while (colony.Ants.Count < AntColony.CaterpillarMinAnts - 1)
                colony.Spawn(AntRole.Worker);
            colony.Tick(Dt);
            Assert.IsFalse(colony.CaterpillarUnlocked, "Com 9 adultas ainda não.");
            colony.Spawn(AntRole.Worker);
            colony.Tick(Dt);
            Assert.IsTrue(colony.CaterpillarUnlocked);
            Assert.That(colony.SecondsToCaterpillar, Is.InRange(AntColony.CaterpillarMinIntervalSeconds - 1f,
                                                                 AntColony.CaterpillarMaxIntervalSeconds));
            Assert.IsNull(colony.Caterpillar, "Sem alerta e sem pressa: só no fim do intervalo.");
        }

        [Test]
        public void Caterpillar_GoesToTheSave_AndComesBackOnTheGround()
        {
            (PixelGrid grid, VegetationSimulation vegetation) = MakeWorld();
            AntColony colony = MakeColony(grid, vegetation);
            Caterpillar caterpillar = colony.SpawnCaterpillar(-1);
            Assert.IsTrue(TickUntil(colony, () => caterpillar.Head.x < grid.Width - 20f, 20f));
            colony.HitCaterpillarAt(Mathf.FloorToInt(caterpillar.Head.x), Mathf.FloorToInt(caterpillar.Head.y + 0.5f));
            float health = caterpillar.Health;
            float headX = caterpillar.Head.x;

            var rain = new RainSimulation(new RainSettings(), 3);
            var water = new WaterSimulation(new WaterSettings(), grid, 3);
            var stream = new MemoryStream();
            GameSnapshot.Capture(grid, colony, rain, water, 0, 3, 10.0).Write(stream);
            stream.Position = 0;
            GameSnapshot read = GameSnapshot.Read(stream);
            var loadedGrid = new PixelGrid(grid.Width, grid.Height);
            for (int x = 0; x < grid.Width; x++)
                loadedGrid.SetSurfaceY(x, grid.GetSurfaceY(x));
            read.ApplyTo(loadedGrid);
            var loaded = new AntColony(loadedGrid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3);
            read.ApplyTo(loaded);

            Caterpillar back = loaded.Caterpillar;
            Assert.IsNotNull(back);
            Assert.AreEqual(-1, back.Direction);
            Assert.AreEqual(health, back.Health, 1e-3f);
            Assert.AreEqual(caterpillar.MaxHealth, back.MaxHealth, 1e-3f);
            Assert.AreEqual(headX, back.Head.x, 1e-3f);
            Assert.AreEqual(Surface + 1, back.Head.y, 1e-3f, "Volta com os pés no chão.");
        }
    }
}
