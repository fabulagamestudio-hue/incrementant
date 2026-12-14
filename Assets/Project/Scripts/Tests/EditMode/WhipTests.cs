using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>Chicote (2026-12-14): fere 25% da vida das formigas na área e acelera todas as ações delas por um tempo.</summary>
    public sealed class WhipTests
    {
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        static AntColony MakeColony()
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
            var colony = new AntColony(grid, new ColonySettings(), Layout, seed: 3) { RaidsEnabled = false };
            colony.RestoreQueen(95, 2, 1);
            colony.Tick(Dt);
            return colony;
        }

        [Test]
        public void AntsInTheArea_LoseAQuarterOfTheirHealth_AndGetFaster()
        {
            AntColony colony = MakeColony();
            Ant near = colony.SpawnAt(AntRole.Worker, 40, 1);
            Ant far = colony.SpawnAt(AntRole.Worker, 70, 1);

            Assert.AreEqual(1, colony.WhipAt(41, 1, 3));

            Assert.AreEqual(0.75f, colony.HealthFraction(near), 1e-4f);
            Assert.IsTrue(colony.IsWhipped(near));
            Assert.AreEqual(1f, colony.HealthFraction(far));
            Assert.IsFalse(colony.IsWhipped(far));
            Assert.AreEqual(0, colony.WhipAt(colony.Queen.X, colony.Queen.Y, 0), "A rainha fica de fora.");
            Assert.AreEqual(1f, colony.HealthFraction(colony.Queen));
        }

        [Test]
        public void TheBonus_EndsAfterItsTime_AndASecondWhipRenewsIt()
        {
            AntColony colony = MakeColony();
            Ant ant = colony.SpawnAt(AntRole.Worker, 40, 1);
            float seconds = colony.RaidSettings.WhipSeconds;

            colony.WhipAt(40, 1, 1);
            for (float t = 0f; t < seconds * 0.6f; t += Dt)
                colony.Tick(Dt);
            colony.WhipAt(ant.X, ant.Y, 1);
            for (float t = 0f; t < seconds * 0.6f; t += Dt)
                colony.Tick(Dt);
            Assert.IsTrue(colony.IsWhipped(ant), "A segunda chicotada renovou o tempo.");
            for (float t = 0f; t < seconds * 0.5f; t += Dt)
                colony.Tick(Dt);
            Assert.IsFalse(colony.IsWhipped(ant));
        }

        [Test]
        public void TheFourthWhip_KillsTheAnt()
        {
            AntColony colony = MakeColony();
            Ant ant = colony.SpawnAt(AntRole.Worker, 40, 1);
            int alive = colony.Ants.Count;

            for (int i = 0; i < 3; i++)
                colony.WhipAt(ant.X, ant.Y, 0);
            Assert.AreEqual(alive, colony.Ants.Count);
            colony.WhipAt(ant.X, ant.Y, 0);
            Assert.AreEqual(alive - 1, colony.Ants.Count, "Com 4 chicotadas seguidas a formiga chega à vida total.");
        }

        [Test]
        public void AWhippedAnt_WalksFaster()
        {
            AntColony slowColony = MakeColony();
            AntColony fastColony = MakeColony();
            Ant slow = slowColony.SpawnAt(AntRole.Worker, 20, 1);
            Ant fast = fastColony.SpawnAt(AntRole.Worker, 20, 1);
            fastColony.WhipAt(20, 1, 0);
            int slowSteps = 0, fastSteps = 0;
            int sx = slow.X, fx = fast.X;
            for (float t = 0f; t < 3f; t += Dt)
            {
                slowColony.Tick(Dt);
                fastColony.Tick(Dt);
                slowSteps += Mathf.Abs(slow.X - sx); sx = slow.X;
                fastSteps += Mathf.Abs(fast.X - fx); fx = fast.X;
            }
            Assert.Greater(fastSteps, slowSteps);
        }
    }
}
