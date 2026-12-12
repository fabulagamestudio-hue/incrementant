using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Morte e volta da rainha (pedido do desenvolvedor em 2026-12-07): metade das formigas se sacrifica para trazê-la de
    /// volta, com menos de 10 é game over, e todo ataque acaba quando ela morre.
    /// </summary>
    public sealed class QueenRevivalTests
    {
        const float Dt = StickInsectTests.Dt;

        /// <summary>O mundo do bicho-pau com a rainha na sala fechada e <paramref name="ants"/> operárias junto dela.</summary>
        static AntColony ColonyWith(int ants)
        {
            AntColony colony = StickInsectTests.MakeColony(StickInsectTests.MakeWorld());
            colony.RestoreState(0, 0, colony.SimulationTime, new Ant[0]);
            for (int i = 0; i < ants; i++)
                colony.Spawn(AntRole.Worker);
            colony.Tick(Dt);
            Assert.AreEqual(ants, colony.Ants.Count);
            return colony;
        }

        static void KillQueen(AntColony colony)
        {
            colony.Queen.Wounds = 100000f;
            colony.Tick(Dt);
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
        public void WithTenOrMoreAnts_HalfOfThemSacrifice_AndTheQueenComesBack()
        {
            AntColony colony = ColonyWith(11);
            KillQueen(colony);
            Assert.IsFalse(colony.GameOver, "Com 11 formigas não é game over.");
            Assert.IsTrue(colony.QueenDown);
            Assert.AreEqual(6, colony.QueenSacrificesNeeded, "Metade de 11, arredondada para cima.");
            Assert.IsFalse(colony.ForceLay(), "Morta, ela não põe ovo.");

            Assert.IsTrue(TickUntil(colony, () => !colony.QueenDown, 60f), "As escolhidas chegam ao corpo e ela volta.");
            Assert.IsFalse(colony.GameOver);
            Assert.AreEqual(5, colony.Ants.Count, "As 6 do sacrifício somem.");
            Assert.AreEqual(6, colony.AntsSacrificed);
            Assert.AreEqual(0, colony.AntCorpses.Count, "O sacrifício não deixa corpo.");
            Assert.AreEqual(1, colony.QueenRevivals);
            Assert.AreEqual(0f, colony.Queen.Wounds, "Volta com a vida cheia.");
            foreach (Ant ant in colony.Ants)
                Assert.IsFalse(ant.Sacrificing);
        }

        [Test]
        public void WithFewerThanTenAnts_TheQueenDying_IsGameOver()
        {
            AntColony colony = ColonyWith(9);
            KillQueen(colony);
            Assert.IsTrue(colony.GameOver);
            Assert.IsFalse(colony.QueenDown);
        }

        [Test]
        public void TheQueenDying_EndsTheTermiteRaid_AndCancelsAWarning()
        {
            AntColony colony = ColonyWith(12);
            Termite termite = colony.SpawnTermite(30, 21);
            termite.Health = 100000f;
            Assert.AreEqual(RaidState.Active, colony.RaidState);
            KillQueen(colony);
            Assert.AreEqual(RaidObjective.Leave, colony.RaidObjective, "O ataque acaba: os cupins vão embora.");
            Assert.AreEqual(TermitePhase.Leaving, termite.Phase);
            Assert.IsTrue(TickUntil(colony, () => colony.RaidState == RaidState.Calm, 200f), "Saem do mapa e o ataque termina.");

            AntColony warned = ColonyWith(12);
            warned.ForceRaid();
            Assert.AreEqual(RaidState.Warning, warned.RaidState);
            KillQueen(warned);
            Assert.AreEqual(RaidState.Calm, warned.RaidState, "O alerta é cancelado.");
            Assert.AreEqual(0, warned.Termites.Count);
        }

        [Test]
        public void TheQueenDying_SendsTheStickInsectAway_OutOfTheTunnelAndOffTheMap()
        {
            AntColony colony = ColonyWith(12);
            StickInsect insect = StickInsectStrikeTests.SiegeNow(colony, holdStrikes: true);
            for (int i = 0; i < 40; i++)
                colony.Tick(Dt);
            Assert.Greater(insect.HeadS, 0f, "Desceu pelo túnel.");
            KillQueen(colony);
            Assert.IsTrue(insect.Fleeing, "O ataque acaba: ele foge.");
            Assert.IsTrue(TickUntil(colony, () => !insect.Sieging, 60f), "Tira a cabeça do túnel.");
            Assert.IsTrue(TickUntil(colony, () => colony.StickInsect == null, 600f), "Sai do mapa (ou morre fugindo).");
            Assert.AreEqual(1, colony.StickInsectsEscaped + colony.StickInsectsKilled);
            Assert.IsFalse(colony.GameOver);
        }

        [Test]
        public void TheFallenQueen_SurvivesSaveAndLoad_AndStillComesBack()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            colony.RestoreState(0, 0, colony.SimulationTime, new Ant[0]);
            for (int i = 0; i < 12; i++)
                colony.Spawn(AntRole.Worker);
            colony.Tick(Dt);
            KillQueen(colony);
            Assert.IsTrue(colony.QueenDown);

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

            Assert.IsTrue(loaded.QueenDown);
            Assert.AreEqual(colony.QueenSacrificesNeeded, loaded.QueenSacrificesNeeded);
            Assert.AreEqual(colony.QueenSacrificesLeft, loaded.QueenSacrificesLeft);
            Assert.IsTrue(TickUntil(loaded, () => !loaded.QueenDown, 60f), "As formigas são escolhidas de novo ao carregar.");
            Assert.IsFalse(loaded.GameOver);
        }
    }
}
