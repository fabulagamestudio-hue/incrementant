using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>Caminhada do bicho-pau sobre o piso do mundo até o ponto de onde cava (REQ-128, REQ-139, documento 52).</summary>
    public sealed class StickInsectTests
    {
        internal const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        /// <summary>
        /// Piso do mundo em y = 20 até x 59 e em y = 25 dali em diante. Depois de gerado, a colônia abre um buraco na
        /// superfície em x 40 e constrói uma torre em x 80: nenhum dos dois muda o piso.
        /// </summary>
        internal static PixelGrid MakeWorld()
        {
            var grid = new PixelGrid(120, 40);
            for (int x = 0; x < grid.Width; x++)
            {
                int surface = x < 60 ? 20 : 25;
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, surface);
                for (int y = 1; y <= surface; y++)
                    grid.Set(x, y, CellMaterial.Dirt);
            }
            for (int y = 15; y <= 20; y++)
                grid.Set(40, y, CellMaterial.Empty);
            for (int y = 26; y <= 32; y++)
                grid.Set(80, y, CellMaterial.Dirt);
            // Sala fechada da rainha, longe de tudo.
            for (int x = 93; x <= 97; x++)
            for (int y = 1; y <= 3; y++)
            {
                grid.Set(x, y, CellMaterial.Empty);
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            }
            return grid;
        }

        /// <summary>Entra pela esquerda, começa o cerco e cava por <paramref name="seconds"/> segundos.</summary>
        internal static StickInsect SiegeAndDescend(AntColony colony, float seconds)
        {
            StickInsect insect = StickInsectStrikeTests.SiegeNow(colony);
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
            Assert.IsFalse(colony.GameOver);
            Assert.Greater(insect.HeadS, 0f, "Desceu.");
            return insect;
        }

        internal static AntColony MakeColony(PixelGrid grid)
        {
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3);
            colony.RestoreQueen(95, 2, 1);
            colony.Tick(Dt);
            return colony;
        }

        [Test]
        public void WalksFromTheLeft_OnTheGeneratedFloor_IgnoringDugCells_AndStopsToDig()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            float half = colony.RaidSettings.StickInsectSize.x * 0.5f;

            StickInsect insect = colony.SpawnStickInsect(1);
            Assert.AreEqual(1, insect.Direction);
            Assert.AreEqual(grid.Active.xMin - half, insect.X, 1e-3f, "Entra inteiro de fora da borda esquerda.");

            bool sawHole = false;
            for (int i = 0; i < 2000 && !insect.Sieging; i++)
            {
                colony.Tick(Dt);
                if (insect.Column == 40 && !insect.Sieging)
                {
                    sawHole = true;
                    Assert.AreEqual(21, insect.FeetY, "O buraco cavado na superfície não muda o piso.");
                }
            }
            Assert.IsTrue(sawHole, "Passou pelo buraco.");
            Assert.IsTrue(insect.Sieging, "Parou para cavar até a rainha.");
            Assert.AreSame(insect, colony.StickInsect, "Não vai embora.");
            float x = insect.X;
            for (int i = 0; i < 100; i++)
                colony.Tick(Dt);
            Assert.AreEqual(x, insect.X, 1e-4f);
        }

        [Test]
        public void Crossing_TakesTheConfiguredSpeed()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            StickInsect insect = colony.SpawnStickInsect(1);
            float start = insect.X;
            for (int i = 0; i < 100; i++)
                colony.Tick(Dt);
            Assert.AreEqual(start + colony.RaidSettings.StickInsectSpeed * 10f, insect.X, 0.05f);
        }

        [Test]
        public void FromTheRight_StartsOutsideTheRightEdge_AndWalksLeft()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            float half = colony.RaidSettings.StickInsectSize.x * 0.5f;
            StickInsect insect = colony.SpawnStickInsect(-1);
            Assert.AreEqual(grid.Active.xMax + half, insect.X, 1e-3f);
            Assert.AreEqual(26, insect.FeetY, "Fora do mapa, vale o piso da coluna da borda.");
            colony.Tick(Dt);
            Assert.Less(insect.X, grid.Active.xMax + half);
        }

        [Test]
        public void Health_FollowsTheAdultAnts_WithTheMinimum()
        {
            var settings = new RaidSettings();
            // Um sexto dos valores do documento 52 (600 e 40 por adulta): um terço em 2026-12-07, metade disso em 2026-12-10.
            Assert.AreEqual(100f, settings.StickInsectHealth(0), 1e-3f);
            Assert.AreEqual(100f, settings.StickInsectHealth(15), 1e-3f);
            Assert.AreEqual(200f, settings.StickInsectHealth(30), 1e-3f);
            Assert.AreEqual(400f, settings.StickInsectHealth(60), 1e-3f);

            AntColony colony = MakeColony(MakeWorld());
            StickInsect insect = colony.SpawnStickInsect(1);
            Assert.AreEqual(100f, insect.MaxHealth, 1e-3f);
            Assert.AreEqual(insect.MaxHealth, insect.Health, 1e-3f);
            Assert.AreSame(insect, colony.SpawnStickInsect(-1), "Só um bicho-pau por vez.");
        }

        [Test]
        public void WalkingIn_SurvivesSaveAndLoad()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.SpawnStickInsect(1);
            for (int i = 0; i < 50; i++)
                colony.Tick(Dt);
            StickInsect before = colony.StickInsect;
            Assert.IsNotNull(before);

            var rain = new RainSimulation(new RainSettings(), 3);
            var water = new WaterSimulation(new WaterSettings(), grid, 3);
            GameSnapshot snapshot = GameSnapshot.Capture(grid, colony, rain, water, 0, 3, 10.0);
            var stream = new MemoryStream();
            snapshot.Write(stream);
            stream.Position = 0;
            GameSnapshot read = GameSnapshot.Read(stream);

            var loadedGrid = new PixelGrid(grid.Width, grid.Height);
            for (int x = 0; x < grid.Width; x++)
                loadedGrid.SetSurfaceY(x, grid.GetSurfaceY(x));
            read.ApplyTo(loadedGrid);
            var loaded = new AntColony(loadedGrid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3);
            read.ApplyTo(loaded);

            StickInsect after = loaded.StickInsect;
            Assert.IsNotNull(after);
            Assert.AreEqual(before.X, after.X, 1e-3f);
            Assert.AreEqual(1, after.Direction);
            Assert.IsFalse(after.Sieging, "Ainda andando.");
            Assert.AreEqual(before.FeetY, after.FeetY);
            Assert.AreEqual(before.MaxHealth, after.MaxHealth, 1e-3f);
            Assert.AreEqual(before.Health, after.Health, 1e-3f);
        }

        /// <summary>
        /// Colônia com os ataques liberados e no mínimo de formigas que o bicho-pau pede (<see cref="RaidSettings.StickInsectMinAnts"/>):
        /// o relógio dos cupins a <paramref name="raidSeconds"/> do alerta e o do bicho-pau sorteando sempre meio segundo.
        /// </summary>
        static AntColony MakeRaidColony(int raidsSurvived, float raidSeconds = 1000f)
        {
            AntColony colony = MakeColony(MakeWorld());
            colony.RaidsEnabled = true;
            colony.RaidSettings.HuntQueen = false;
            colony.RaidSettings.StickInsectMinIntervalMinutes = 0.5f / 60f;
            colony.RaidSettings.StickInsectMaxIntervalMinutes = 0.5f / 60f;
            int needed = Mathf.Max(colony.RaidSettings.MinAnts, colony.RaidSettings.StickInsectMinAnts);
            for (int i = 0; i < needed * 2 && colony.Ants.Count < needed; i++)
                colony.Spawn(AntRole.Worker);
            Assert.GreaterOrEqual(colony.Ants.Count, needed);
            colony.RestoreRaids(true, raidsSurvived, raidSeconds);
            return colony;
        }

        static void Tick(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }

        [Test]
        public void BeforeTwoRaidsRepelled_TheStickInsectClockDoesNotRun()
        {
            AntColony colony = MakeRaidColony(raidsSurvived: 1);
            Tick(colony, 2f);
            Assert.IsFalse(colony.StickInsectWarning);
            Assert.IsNull(colony.StickInsect);
            Assert.Less(colony.SecondsToStickInsect, 0f, "Relógio ainda não sorteado.");
        }

        [Test]
        public void BelowTheMinimumOfLiveAnts_TheStickInsectClockStops()
        {
            AntColony colony = MakeRaidColony(raidsSurvived: 2);
            colony.RaidSettings.StickInsectMinAnts = colony.Ants.Count + 1;
            Tick(colony, colony.RaidSettings.WarningSeconds + 2f);
            Assert.IsFalse(colony.StickInsectWarning);
            Assert.IsNull(colony.StickInsect, "Só vem com a colônia grande (pedido de 2026-12-10).");
        }

        [Test]
        public void FromTheThirdRaid_TheStickInsectComesOnItsOwnClock()
        {
            AntColony colony = MakeRaidColony(raidsSurvived: 2);
            float termites = colony.SecondsToNextRaid;
            Tick(colony, 1f);
            Assert.IsTrue(colony.StickInsectWarning, "Alerta do bicho-pau.");
            Assert.AreEqual(RaidState.Calm, colony.RaidState, "O relógio dos cupins não é usado.");

            Tick(colony, colony.RaidSettings.WarningSeconds + 1f);
            Assert.IsNotNull(colony.StickInsect, "No fim do alerta, entra o bicho-pau.");
            Assert.IsFalse(colony.StickInsectWarning);
            Assert.AreEqual(2, colony.RaidsSurvived, "Não conta como ataque repelido.");
            Assert.Less(colony.SecondsToNextRaid, termites, "O relógio dos cupins seguiu correndo.");

            float clock = colony.SecondsToStickInsect;
            Assert.Greater(clock, 0f);
            Tick(colony, 20f);
            Assert.AreEqual(clock, colony.SecondsToStickInsect, 1e-3f, "O relógio dele para enquanto ele atravessa.");
        }

        [Test]
        public void TermitesStillAttack_WhileTheStickInsectCrosses()
        {
            AntColony colony = MakeRaidColony(raidsSurvived: 2, raidSeconds: 0.5f);
            Tick(colony, colony.RaidSettings.WarningSeconds + 2f);
            Assert.IsNotNull(colony.StickInsect, "O bicho-pau entrou.");
            Assert.AreEqual(RaidState.Active, colony.RaidState, "E os cupins atacam ao mesmo tempo.");
            Assert.Greater(colony.Termites.Count, 0);
            Tick(colony, 5f); // os dois juntos não quebram o passo
            Assert.IsNotNull(colony.StickInsect);
        }

        [Test]
        public void TheStickInsect_DoesNotWaitForTheRain()
        {
            AntColony colony = MakeRaidColony(raidsSurvived: 2);
            colony.Raining = true;
            Tick(colony, colony.RaidSettings.WarningSeconds + 2f);
            Assert.IsNotNull(colony.StickInsect);
        }

        [Test]
        public void TheStickInsectClock_SurvivesSaveAndLoad()
        {
            AntColony colony = MakeRaidColony(raidsSurvived: 2);
            Tick(colony, 1f);
            Assert.IsTrue(colony.StickInsectWarning);
            PixelGrid grid = MakeWorld();
            var stream = new MemoryStream();
            GameSnapshot.Capture(grid, colony, new RainSimulation(new RainSettings(), 3),
                new WaterSimulation(new WaterSettings(), grid, 3), 0, 3, 10.0).Write(stream);
            stream.Position = 0;
            GameSnapshot read = GameSnapshot.Read(stream);
            Assert.IsTrue(read.StickInsectWarning);
            Assert.AreEqual(colony.SecondsToStickInsect, read.StickInsectClock, 1e-4f);

            AntColony loaded = MakeColony(MakeWorld());
            loaded.RestoreStickInsectClock(read.StickInsectClock, read.StickInsectWarning);
            Assert.IsTrue(loaded.StickInsectWarning);
            Assert.AreEqual(read.StickInsectClock, loaded.SecondsToStickInsect, 1e-4f);
        }

        [Test]
        public void WithoutStickInsect_SaveLoadsWithoutOne()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            var rain = new RainSimulation(new RainSettings(), 3);
            var water = new WaterSimulation(new WaterSettings(), grid, 3);
            var stream = new MemoryStream();
            GameSnapshot.Capture(grid, colony, rain, water, 0, 3, 10.0).Write(stream);
            stream.Position = 0;
            GameSnapshot read = GameSnapshot.Read(stream);
            Assert.IsFalse(read.HasStickInsect);
        }
    }
}
