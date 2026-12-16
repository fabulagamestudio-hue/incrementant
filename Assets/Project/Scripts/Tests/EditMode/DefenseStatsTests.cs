using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>Bloco DEFESA das Estatísticas (pedido do desenvolvedor em 2026-12-16): contagem e save.</summary>
    public sealed class DefenseStatsTests
    {
        const float Dt = StickInsectTests.Dt;

        static AntColony ColonyWith(PixelGrid grid, int ants)
        {
            AntColony colony = StickInsectTests.MakeColony(grid);
            colony.RestoreState(0, 0, colony.SimulationTime, new Ant[0]);
            for (int i = 0; i < ants; i++)
                colony.Spawn(AntRole.Worker);
            colony.Tick(Dt);
            return colony;
        }

        static bool TickUntil(AntColony colony, System.Func<bool> condition, float maxSeconds)
        {
            for (float t = 0f; t < maxSeconds; t += Dt)
            {
                if (condition())
                    return true;
                colony.Tick(Dt);
            }
            return condition();
        }

        [Test]
        public void ARaidThatEndsWithTheQueenAlive_CountsAsRepelled()
        {
            AntColony colony = ColonyWith(StickInsectTests.MakeWorld(), 12);
            colony.SpawnTermite(30, 21);
            colony.SpawnTermite(31, 21);
            Assert.AreEqual(RaidState.Active, colony.RaidState);
            colony.Raining = true; // chuva forte afoga os cupins e encerra o ataque
            colony.Tick(Dt);
            Assert.AreEqual(RaidState.Calm, colony.RaidState);
            Assert.AreEqual(1, colony.RaidsRepelled);
            Assert.AreEqual(1, colony.RaidsSurvived);
            Assert.AreEqual(2, colony.TermitesKilled);
            Assert.AreEqual(0, colony.QueenDeaths);
        }

        [Test]
        public void ARaidThatKillsTheQueen_CountsTheDeath_AndIsNotRepelled()
        {
            AntColony colony = ColonyWith(StickInsectTests.MakeWorld(), 12);
            Termite termite = colony.SpawnTermite(30, 21);
            termite.Health = 100000f;
            colony.Queen.Wounds = 100000f;
            colony.Tick(Dt);
            Assert.IsTrue(colony.QueenDown);
            Assert.AreEqual(1, colony.QueenDeaths);
            Assert.IsTrue(TickUntil(colony, () => colony.RaidState == RaidState.Calm, 200f), "Os cupins vão embora.");
            Assert.AreEqual(1, colony.RaidsSurvived, "A árvore e o teto de cupins continuam contando o ataque.");
            Assert.AreEqual(0, colony.RaidsRepelled, "Na tela, o ataque que matou a rainha não é repelido.");
            Assert.AreEqual(1, colony.TermitesEscaped);
        }

        [Test]
        public void AnAntKilledByTheWhip_IsCounted()
        {
            AntColony colony = ColonyWith(StickInsectTests.MakeWorld(), 1);
            Ant ant = colony.Ants[0];
            ant.Wounds = 100000f;
            colony.WhipAt(ant.X, ant.Y, 0);
            Assert.AreEqual(0, colony.Ants.Count);
            Assert.AreEqual(1, colony.AntsKilledByWhip);
            Assert.AreEqual(0, colony.AntsKilledInCombat, "Chicote não é combate.");
        }

        [Test]
        public void TheCounters_RoundTripThroughTheSave_AndOldSavesCountEveryRaidAsRepelled()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = ColonyWith(grid, 3);
            colony.RestoreRaids(true, 9, 10000f);
            int[] expected = { 7, 2, 15, 4, 120, 30, 1 };
            Assert.AreEqual(AntColony.DefenseCounterCount, expected.Length);
            colony.RestoreDefense(expected);
            CollectionAssert.AreEqual(expected, colony.DefenseCounters());

            var rain = new RainSimulation(new RainSettings(), 3);
            var water = new WaterSimulation(new WaterSettings(), grid, 3);
            var stream = new MemoryStream();
            GameSnapshot.Capture(grid, colony, rain, water, 0, 3, 10.0).Write(stream);
            stream.Position = 0;
            GameSnapshot read = GameSnapshot.Read(stream);
            Assert.IsFalse(read.LegacyDefense);

            CollectionAssert.AreEqual(expected, Load(grid, read).DefenseCounters());

            read.LegacyDefense = true; // como um save anterior à versão 65
            AntColony legacy = Load(grid, read);
            CollectionAssert.AreEqual(new[] { 9, 0, 0, 0, 0, 0, 0 }, legacy.DefenseCounters());
        }

        static AntColony Load(PixelGrid grid, GameSnapshot read)
        {
            var loadedGrid = new PixelGrid(grid.Width, grid.Height);
            for (int x = 0; x < grid.Width; x++)
                loadedGrid.SetSurfaceY(x, grid.GetSurfaceY(x));
            read.ApplyTo(loadedGrid);
            var loaded = new AntColony(loadedGrid, RoomFinishTests.WithoutRoomPenalty(), new TerrainLayout(50, new Vector2Int(50, 2), 60, 70), seed: 3);
            read.ApplyTo(loaded);
            return loaded;
        }
    }
}
