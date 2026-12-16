using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Cerco do bicho-pau (REQ-139; golpes e paredes do REQ-130, documento 52). Mundo de
    /// <see cref="StickInsectTests.MakeWorld"/>: piso em y = 20 até x 59 e em y = 25 dali em diante, rainha em (95, 2) numa
    /// sala fechada.
    /// </summary>
    public sealed class StickInsectStrikeTests
    {
        const float Dt = StickInsectTests.Dt;

        /// <summary>Entra pela esquerda e anda até começar o cerco (golpes parados por um descanso longo, se pedido).</summary>
        internal static StickInsect SiegeNow(AntColony colony, bool holdStrikes = false)
        {
            StickInsect insect = colony.SpawnStickInsect(1);
            for (int i = 0; i < 400 && !insect.Sieging; i++)
                colony.Tick(Dt);
            Assert.IsTrue(insect.Sieging, "Chegou ao ponto de onde cava.");
            if (holdStrikes)
                colony.RestoreStickInsectStrike(1000f, insect.ClawArea, null, null);
            return insect;
        }

        /// <summary>Faz uma garra golpear <paramref name="area"/> no próximo passo, mantendo o dano que as paredes já levaram.</summary>
        static void StrikeAt(AntColony colony, RectInt area)
        {
            var cells = new List<int>();
            var values = new List<byte>();
            colony.ExportClawDamage(cells, values);
            colony.RestoreStickInsectStrike(0.01f, area, cells.ToArray(), values.ToArray());
            colony.Tick(Dt);
            colony.RestoreStickInsectStrike(1000f, colony.StickInsect.ClawArea, Damage(colony, out byte[] v), v);
        }

        static int[] Damage(AntColony colony, out byte[] values)
        {
            var cells = new List<int>();
            var list = new List<byte>();
            colony.ExportClawDamage(cells, list);
            values = list.ToArray();
            return cells.ToArray();
        }

        static void Tick(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }

        static int ExpectedMouth(AntColony colony, PixelGrid grid, int side)
        {
            float depth = grid.GetSurfaceY(colony.Queen.X) - colony.Queen.Y;
            float lateral = depth / Mathf.Tan(colony.RaidSettings.StickInsectTunnelAngle * Mathf.Deg2Rad);
            return Mathf.FloorToInt(colony.Queen.X + 0.5f - side * lateral);
        }

        [Test]
        public void ItStops_OnTheSurface_AtTheTunnelAngleFromTheQueen_AndStartsTheSiege()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            StickInsect insect = SiegeNow(colony);
            int mouth = ExpectedMouth(colony, grid, 1);

            Assert.AreEqual(1, insect.Direction, "Virado para a rainha.");
            Assert.IsTrue(insect.Provoked, "O cerco chama a colônia para a luta.");
            Assert.AreEqual(mouth + 0.5f, insect.DivePath[1].x, 1e-3f, "A boca do túnel fica na inclinação pedida.");
            Assert.AreEqual(grid.GetSurfaceY(mouth) + 1, insect.FeetY);
            Assert.AreEqual(mouth + 0.5f - 2f - StickInsect.HeadAhead, insect.X, 1e-3f, "A cabeça para logo antes da boca.");
            Assert.IsTrue(insect.ClawArea.Contains(new Vector2Int(mouth, grid.GetSurfaceY(mouth))), "A primeira área pega a superfície.");

            float x = insect.X;
            Tick(colony, 3f);
            Assert.AreEqual(x, insect.X, 1e-4f, "Parado no cerco.");
        }

        [Test]
        public void ItStrikesEveryInterval_AlternatingTheClaws()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            StickInsect insect = SiegeNow(colony);
            // Ticks entre golpes (2 s desde o ajuste do desenvolvedor em 2026-12-06; era 1 s).
            int interval = Mathf.RoundToInt(colony.RaidSettings.StickInsectSiegeStrikeSeconds / Dt);
            colony.Tick(Dt);
            Assert.AreEqual(1, insect.Strikes, "Golpeia assim que para.");
            Assert.IsTrue(insect.LastStrikeNear, "O primeiro golpe é da garra de cá.");

            for (int i = 0; i < interval - 2; i++)
                colony.Tick(Dt);
            Assert.AreEqual(1, insect.Strikes, "Um golpe por intervalo.");
            for (int i = 0; i < 3; i++)
                colony.Tick(Dt);
            Assert.AreEqual(2, insect.Strikes);
            Assert.IsFalse(insect.LastStrikeNear, "O segundo é da garra de lá.");
            for (int i = 0; i < interval; i++)
                colony.Tick(Dt);
            Assert.AreEqual(3, insect.Strikes);
            Assert.IsTrue(insect.LastStrikeNear);
        }

        [Test]
        public void TheTunnel_GoesStraightToTheQueen_TheHeadFollowsIt_AndKillingHerIsGameOver()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            StickInsect insect = SiegeNow(colony);
            Vector2 mouth = insect.DivePath[1];
            var queen = new Vector2(colony.Queen.X + 0.5f, colony.Queen.Y + 0.5f);

            float lastDistance = float.MaxValue;
            for (int i = 0; i < 1200 && !colony.GameOver; i++)
            {
                colony.Tick(Dt);
                float distance = Vector2.Distance(insect.DivePath[insect.DivePath.Count - 1], queen);
                Assert.LessOrEqual(distance, lastDistance + 1e-3f, "Cada área nova fica mais perto da rainha.");
                lastDistance = distance;
            }
            Assert.IsTrue(colony.GameOver, "Chegou à rainha.");
            Assert.Greater(colony.StickInsectCellsOpened, 20);

            // O túnel é a reta da boca à rainha: o meio dela está aberto.
            Vector2 middle = Vector2.Lerp(mouth, queen, 0.5f);
            Assert.AreEqual(CellMaterial.Empty, grid.Get(Mathf.FloorToInt(middle.x), Mathf.FloorToInt(middle.y)));
            Vector2 head = insect.DivePoint(insect.HeadS, out _);
            Assert.Less(head.y, grid.GetSurfaceY(Mathf.FloorToInt(head.x)), "A cabeça desceu pelo túnel.");
        }

        [Test]
        public void AreasAlreadyOpen_AreSkipped()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            StickInsect insect = SiegeNow(colony, holdStrikes: true);
            // Abre as primeiras áreas à mão (como um túnel das formigas no caminho).
            for (int y = 12; y <= 25; y++)
            for (int x = 76; x <= 88; x++)
                grid.Set(x, y, CellMaterial.Empty);
            int points = insect.DivePath.Count;
            StrikeAt(colony, insect.ClawArea);
            Assert.GreaterOrEqual(insect.DivePath.Count, points + 4, "Passa pelas áreas já abertas sem gastar golpes nelas.");
            Assert.AreEqual(1, insect.Strikes, "Um golpe só, já na primeira área fechada.");
        }

        [Test]
        public void TheStrike_KillsAntsAndBroodInTheArea()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            StickInsect insect = SiegeNow(colony, holdStrikes: true);
            RectInt area = insect.ClawArea;
            // Presa numa célula aberta no meio da área (terra em volta): não sai antes do golpe.
            int ax = area.xMin + 1, ay = area.yMin + 1;
            grid.Set(ax, ay, CellMaterial.Empty);
            Ant ant = colony.SpawnAt(AntRole.Worker, ax, ay);
            int kills = colony.StickInsectKills;

            StrikeAt(colony, area);
            Assert.IsFalse(colony.Ants.Contains(ant), "Na área, morre.");
            Assert.AreEqual(kills + 1, colony.StickInsectKills);
        }

        [Test]
        public void FortifiedWalls_HoldOneStrikePerMaterialStep_EverythingElseOpensAtOnce()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            SiegeNow(colony, holdStrikes: true);
            var area = new RectInt(28, 10, 3, 4);
            grid.Set(28, 10, CellMaterial.Rock);
            Assert.IsTrue(grid.SetBuilt(29, 10, true));
            Assert.IsTrue(grid.SetFortify(30, 10, Fortification.Earth));
            Assert.IsTrue(grid.SetFortify(28, 11, Fortification.Stone));
            Assert.IsTrue(grid.SetFortify(29, 11, Fortification.GoldBar));

            StrikeAt(colony, area);
            Assert.AreEqual(CellMaterial.Empty, grid.Get(28, 10), "A rocha se abre.");
            Assert.AreEqual(CellMaterial.Empty, grid.Get(29, 10), "O bloco construído sem fortificação sai no primeiro.");
            Assert.AreEqual(CellMaterial.Empty, grid.Get(30, 10), "A terra batida aguenta 1 golpe.");
            Assert.AreEqual(CellMaterial.Empty, grid.Get(30, 12));
            Assert.AreEqual(CellMaterial.Dirt, grid.Get(28, 11), "A pedra aguenta o primeiro.");
            Assert.AreEqual(1, colony.GetClawDamage(28, 11));
            Assert.AreEqual(1, colony.GetClawDamage(29, 11));

            StrikeAt(colony, area);
            Assert.AreEqual(CellMaterial.Empty, grid.Get(28, 11), "A pedra sai no segundo.");
            Assert.AreEqual(0, colony.GetClawDamage(28, 11));

            for (int i = 0; i < 2; i++)
                StrikeAt(colony, area);
            Assert.AreEqual(CellMaterial.Dirt, grid.Get(29, 11), "O ouro aguenta 4.");
            Assert.AreEqual(4, colony.GetClawDamage(29, 11));
            StrikeAt(colony, area);
            Assert.AreEqual(CellMaterial.Empty, grid.Get(29, 11), "O ouro sai no quinto.");
        }

        [Test]
        public void TheQueenInTheArea_IsGameOver()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            SiegeNow(colony, holdStrikes: true);
            Assert.IsFalse(colony.GameOver);
            StrikeAt(colony, new RectInt(colony.Queen.X - 1, colony.Queen.Y - 2, 3, 4));
            Assert.IsTrue(colony.GameOver);
        }

        [Test]
        public void TheSiege_AndWallDamage_SurviveSaveAndLoad()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            StickInsect before = SiegeNow(colony);
            Tick(colony, 4f);
            Assert.IsTrue(grid.SetFortify(29, 11, Fortification.IronBar));
            colony.RestoreStickInsectStrike(0.4f, before.ClawArea, new[] { grid.ToIndex(29, 11) }, new byte[] { 2 });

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
            var loaded = new AntColony(loadedGrid, RoomFinishTests.WithoutRoomPenalty(), new TerrainLayout(50, new Vector2Int(50, 2), 60, 70), seed: 3);
            read.ApplyTo(loaded);

            StickInsect after = loaded.StickInsect;
            Assert.IsNotNull(after);
            Assert.IsTrue(after.Sieging);
            Assert.AreEqual(before.X, after.X, 1e-4f);
            Assert.AreEqual(before.FeetY, after.FeetY);
            Assert.AreEqual(before.Strikes, after.Strikes);
            Assert.AreEqual(before.HeadS, after.HeadS, 1e-4f);
            CollectionAssert.AreEqual(before.DivePath, after.DivePath);
            Assert.AreEqual(before.ClawArea, after.ClawArea);
            Assert.AreEqual(0.4f, after.StrikeCooldown, 1e-4f);
            Assert.AreEqual(2, loaded.GetClawDamage(29, 11));
            Assert.AreEqual(Fortification.IronBar, loadedGrid.GetFortify(29, 11));
        }

        [Test]
        public void TheAnts_KeepWorking_UntilTheSiegeStarts()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            for (int x = 10; x < 50; x += 4)
                colony.SpawnAt(AntRole.Worker, x, 21);
            StickInsect insect = colony.SpawnStickInsect(1);

            for (int i = 0; i < 400 && !insect.Sieging; i++)
            {
                Assert.IsFalse(colony.Ants.Any(a => a.State == AntState.Fighting || a.OnStickInsect),
                               "Enquanto ele anda até o ponto de onde cava, ninguém larga o trabalho.");
                colony.Tick(Dt);
            }
            Assert.IsTrue(insect.Sieging);
            colony.Tick(Dt);
            Assert.IsTrue(colony.Ants.Any(a => a.State == AntState.Fighting), "O cerco chama a colônia para a luta.");
        }

        [Test]
        public void TheWarriors_AttackIt_BeforeTheSiege()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            Ant worker = colony.SpawnAt(AntRole.Worker, 30, 21);
            for (int x = 10; x < 50; x += 8)
                colony.SpawnAt(AntRole.Soldier, x, 21);
            StickInsect insect = colony.SpawnStickInsect(1);

            bool hit = false;
            for (int i = 0; i < 400 && !insect.Sieging; i++)
            {
                Assert.AreNotEqual(AntState.Fighting, worker.State, "A operária só larga o trabalho no cerco.");
                colony.Tick(Dt);
                hit |= insect.Health < insect.MaxHealth || colony.CountStickInsectRiders() > 0;
            }
            Assert.IsTrue(hit, "As guerreiras sobem e mordem enquanto ele anda até o ponto de onde cava.");
        }

        [Test]
        public void ANewStickInsect_IsNotProvoked_AndTheFlagSurvivesSaveAndLoad()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            Assert.IsFalse(colony.SpawnStickInsect(1).Provoked, "Entra sem ter atacado.");

            foreach (bool provoked in new[] { false, true })
            {
                colony.RestoreStickInsect(true, 30f, -1, 600f, 600f, provoked);
                var stream = new MemoryStream();
                GameSnapshot.Capture(grid, colony, new RainSimulation(new RainSettings(), 3),
                                     new WaterSimulation(new WaterSettings(), grid, 3), 0, 3, 10.0).Write(stream);
                stream.Position = 0;
                GameSnapshot read = GameSnapshot.Read(stream);
                var loaded = new AntColony(new PixelGrid(grid.Width, grid.Height), RoomFinishTests.WithoutRoomPenalty(),
                                           new TerrainLayout(50, new Vector2Int(50, 2), 60, 70), seed: 3);
                read.ApplyTo(loaded);
                Assert.AreEqual(provoked, loaded.StickInsect.Provoked);
            }
        }
    }
}
