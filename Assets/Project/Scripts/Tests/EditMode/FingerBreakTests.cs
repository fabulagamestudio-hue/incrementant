using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Menu;
using Fabula.Incrementant.World;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>O dedo quebra bloco (2026-12-03): o bloco encostado no formigueiro sai na hora e fica solto no lugar.</summary>
    public sealed class FingerBreakTests
    {
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        /// <summary>Solo de terra até y = 20 com um corredor de x 10 a 100 (y 1 a 3) e a sala da rainha em x 88..98.</summary>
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
            for (int x = 88; x <= 98; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        static AntColony MakeColony(PixelGrid grid, float emptyBreakChance = 0f)
        {
            var settings = new ColonySettings();
            typeof(ColonySettings).GetField("_emptyBreakChance", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(settings, emptyBreakChance);
            var colony = new AntColony(grid, settings, Layout, seed: 3) { RaidsEnabled = false };
            colony.RestoreQueen(95, 2, 1);
            Tick(colony, 1f);
            return colony;
        }

        static void Tick(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }

        [Test]
        public void ABlockOnTheTunnelWall_BreaksAtOnce_AndLeavesItsItemLoose()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);

            Assert.IsTrue(colony.BreakBlockAt(50, 4));

            Assert.AreEqual(CellMaterial.Empty, grid.Get(50, 4));
            Assert.AreEqual(StoredItems.Of(CellMaterial.Dirt), grid.GetStored(50, 4), "O bloco fica no lugar, solto.");
            Assert.AreEqual(1, colony.FingerBrokenBlocks);
            Tick(colony, 0.5f);
            Assert.Greater(colony.LooseItems, 0, "As formigas veem o bloco como item solto para levar.");
        }

        [Test]
        public void WithTheAntsEmptyChance_TheBlockCanComeOutEmpty()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid, emptyBreakChance: 1f);

            Assert.IsTrue(colony.BreakBlockAt(50, 4));

            Assert.AreEqual(CellMaterial.Empty, grid.Get(50, 4));
            Assert.AreEqual(StoredItems.None, grid.GetStored(50, 4), "Mesma chance da formiga: o bloco pode não render nada.");
            Assert.AreEqual(1, colony.FingerBrokenBlocks);
        }

        [Test]
        public void AnIdleWorker_GoesForTheLooseBlock_EvenWithMarkedBlocksToDig()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            for (int x = 40; x <= 60; x++)
                Assert.IsTrue(grid.SetMarked(x, 4, true));
            Assert.IsTrue(colony.BreakBlockAt(80, 4));

            Ant taker = null;
            for (float t = 0f; t < 2f && taker == null; t += Dt)
            {
                colony.Tick(Dt);
                foreach (Ant ant in colony.Ants)
                    if (ant.State == AntState.TakingStored && ant.TakeLooseBlock)
                        taker = ant;
            }
            Assert.IsNotNull(taker, "Uma comum ociosa vai ao bloco solto em vez de cavar um dos marcados, mais perto dela.");

            for (float t = 0f; t < 30f && grid.GetStored(80, 4) != StoredItems.None; t += Dt)
                colony.Tick(Dt);
            Assert.AreEqual(StoredItems.None, grid.GetStored(80, 4), "Ela leva o bloco solto.");
        }

        [Test]
        public void TheNextBlockInward_BreaksBeforeTheFieldsCatchUp()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);

            Assert.IsTrue(colony.BreakBlockAt(50, 4));
            Assert.IsTrue(colony.BreakBlockAt(50, 5), "Cliques seguidos abrem o túnel sem esperar a rodada de campos.");
        }

        [Test]
        public void ABlockAwayFromTheAnthill_IsRefused()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);

            Assert.IsFalse(colony.BreakBlockAt(50, 12));
            Assert.AreEqual(CellMaterial.Dirt, grid.Get(50, 12));
            Assert.AreEqual(0, colony.FingerBrokenBlocks);
        }

        [Test]
        public void RockAndLinedWalls_AreRefused()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            grid.Set(40, 4, CellMaterial.Rock);
            grid.SetLining(60, 4, 1);

            Assert.IsFalse(colony.BreakBlockAt(40, 4), "Pedra não quebra no dedo.");
            Assert.IsFalse(colony.BreakBlockAt(60, 4), "Reboco é a parede reforçada pelas formigas.");
            Assert.AreEqual(CellMaterial.Rock, grid.Get(40, 4));
            Assert.AreEqual(CellMaterial.Dirt, grid.Get(60, 4));
        }

        [Test]
        public void ABuiltWall_Breaks_ButAFortifiedOneIsRefused()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            Assert.IsTrue(grid.SetBuilt(50, 4, true));
            Assert.IsTrue(grid.SetBuilt(70, 4, true));
            Assert.IsTrue(grid.SetFortify(70, 4, 1));

            Assert.IsTrue(colony.BreakBlockAt(50, 4), "Obra do menu Construir quebra no dedo.");
            Assert.IsFalse(grid.IsBuilt(50, 4));
            Assert.AreEqual(StoredItems.Of(CellMaterial.Dirt), grid.GetStored(50, 4));
            Assert.IsFalse(colony.BreakBlockAt(70, 4), "Obra fortificada continua de pé.");
            Assert.IsTrue(grid.IsBuilt(70, 4));
        }

        [TestCase(GameDifficulty.Normal, false, false)]
        [TestCase(GameDifficulty.Hard, false, false)]
        [TestCase(GameDifficulty.Easy, true, false)]
        [TestCase(GameDifficulty.Apprentice, true, true)]
        public void TheFingerBrush_IsInEasyAndApprentice_TheFreeFingerOnlyInApprentice(GameDifficulty difficulty, bool brush, bool free)
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Difficulty = difficulty;

            Assert.AreEqual(brush, colony.FingerBrush);
            Assert.AreEqual(free, colony.FreeFinger);
            Assert.AreEqual(free, colony.BrushBreakAt(50, 12, 2) > 0, "Longe do formigueiro só o Aprendiz quebra.");
        }

        [Test]
        public void Easy_TheFingerBrush_KeepsTheNormalRules()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Difficulty = GameDifficulty.Easy;
            grid.Set(40, 4, CellMaterial.Rock);

            Assert.IsFalse(colony.CanFingerBreak(50, 12), "Bloco longe do formigueiro fica.");
            Assert.IsFalse(colony.BreakBlockAt(40, 4), "Pedra não quebra no Fácil.");
            Assert.AreEqual(0, colony.BrushBreakAt(50, 12, 2));
            Assert.AreEqual(CellMaterial.Rock, grid.Get(40, 4));

            Assert.Greater(colony.BrushBreakAt(50, 4, 2), 0, "Na parede do túnel o pincel quebra.");
            Assert.IsFalse(grid.IsSolid(50, 4));
            Assert.IsFalse(grid.IsSolid(50, 5), "O bloco recém-quebrado abre o vizinho no mesmo traço.");
            Assert.IsTrue(grid.IsSolid(50, 6), "Mais fundo espera a rodada de campos.");
            Assert.AreEqual(CellMaterial.Dirt, grid.Get(50, 12));
        }

        [Test]
        public void TheFreeFinger_BreaksAnythingButBedrock_Anywhere_AndDropsTheItem()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Difficulty = GameDifficulty.Apprentice;
            grid.Set(30, 12, CellMaterial.Rock);
            grid.Set(31, 12, CellMaterial.Bedrock);
            Assert.IsTrue(grid.SetBuilt(32, 12, true));
            grid.SetLining(33, 12, 1);

            Assert.IsTrue(colony.BreakBlockAt(50, 12), "Longe do formigueiro também quebra.");
            Assert.IsTrue(colony.BreakBlockAt(30, 12), "Pedra quebra e larga pedra.");
            Assert.IsFalse(colony.BreakBlockAt(31, 12), "Rocha-mãe fica.");
            Assert.IsTrue(colony.BreakBlockAt(32, 12), "Obra também.");
            Assert.IsTrue(colony.BreakBlockAt(33, 12), "Reboco também.");

            Assert.AreEqual(StoredItems.Of(CellMaterial.Dirt), grid.GetStored(50, 12));
            Assert.AreEqual(StoredItems.Of(CellMaterial.Rock), grid.GetStored(30, 12));
            Assert.AreEqual(CellMaterial.Bedrock, grid.Get(31, 12));
            Assert.AreEqual(CellMaterial.Empty, grid.Get(32, 12));
            Assert.IsFalse(grid.IsBuilt(32, 12));
            Assert.AreEqual(0, grid.GetLining(33, 12));
        }

        [Test]
        public void TheFreeFingerBrush_BreaksTheWholeCircle()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Difficulty = GameDifficulty.Apprentice;

            int broken = colony.BrushBreakAt(50, 12, 2);

            Assert.AreEqual(13, broken, "Círculo de raio 2: 13 células.");
            Assert.AreEqual(13, colony.FingerBrokenBlocks);
            Assert.AreEqual(CellMaterial.Empty, grid.Get(52, 12));
            Assert.AreEqual(CellMaterial.Empty, grid.Get(50, 10));
            Assert.AreEqual(CellMaterial.Dirt, grid.Get(52, 14), "Fora do círculo fica.");
        }

        [Test]
        public void Apprentice_AntsDigInstantly()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Difficulty = GameDifficulty.Apprentice;
            for (int x = 40; x <= 60; x++)
                Assert.IsTrue(grid.SetMarked(x, 4, true));

            Ant digger = null;
            for (float t = 0f; t < 20f && digger == null; t += Dt)
            {
                colony.Tick(Dt);
                foreach (Ant ant in colony.Ants)
                    if (ant.State == AntState.Digging)
                        digger = ant;
            }

            Assert.IsNotNull(digger, "Alguma formiga começa a cavar a marca.");
            Assert.Less(digger.Cooldown, Dt, "Aprendiz: o bloco sai no passo seguinte.");
        }
    }
}
