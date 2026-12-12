using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Reserva do pixel marcado (pedido do desenvolvedor em 2026-10-18): a formiga que sai para buscar um pixel o reserva,
    /// e as outras vão a outro pixel livre em vez de correrem todas para o mesmo e voltarem quando ele é pego.
    /// </summary>
    public sealed class DigReservationTests
    {
        const float Dt = 1f / 60f;

        /// <summary>Chão de pedra, superfície no chão e <paramref name="count"/> pixels de terra marcados a partir de x = 4, y 1..2.</summary>
        static (PixelGrid grid, TerrainLayout layout) MakeWorld(int columns)
        {
            var grid = new PixelGrid(90, 16);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Bedrock);
                grid.SetSurfaceY(x, 0);
            }
            for (int x = 4; x < 4 + columns; x++)
            for (int y = 1; y <= 2; y++)
            {
                grid.Set(x, y, CellMaterial.Dirt);
                Assert.IsTrue(grid.SetMarked(x, y, true));
            }
            return (grid, new TerrainLayout(45, new Vector2Int(45, 1), 55, 60));
        }

        [Test]
        public void NoTwoAnts_ReserveOrDigTheSamePixel_AndAllIsDelivered()
        {
            var (grid, layout) = MakeWorld(6);
            var colony = new AntColony(grid, new ColonySettings(), layout, seed: 5);
            for (int i = 0; i < 7; i++)
                colony.Spawn(AntRole.Worker);
            var sim = new GranularSimulation();
            var taken = new HashSet<int>();
            bool sawReservation = false;
            for (int i = 0; i < 60 * 300 && colony.TotalDelivered < 12; i++)
            {
                sim.Step(grid);
                colony.Tick(Dt);
                taken.Clear();
                foreach (Ant ant in colony.Ants)
                {
                    if (ant.SeekTarget >= 0)
                    {
                        sawReservation = true;
                        Assert.IsTrue(taken.Add(ant.SeekTarget), $"Duas formigas reservaram o mesmo pixel no passo {i}.");
                    }
                    else if (ant.State == AntState.Digging && grid.IsMarked(ant.DigX, ant.DigY))
                    {
                        Assert.IsTrue(taken.Add(grid.ToIndex(ant.DigX, ant.DigY)),
                            $"Pixel reservado ou cavado por duas formigas no passo {i}.");
                    }
                }
            }

            Assert.IsTrue(sawReservation, "As formigas devem reservar o pixel ao sair para buscá-lo.");
            Assert.AreEqual(12, colony.TotalDelivered, "Com reservas, todos os pixels marcados ainda são levados.");
        }

        [Test]
        public void SinglePixel_OnlyOneAntGoesForIt()
        {
            var (grid, layout) = MakeWorld(0);
            grid.Set(4, 1, CellMaterial.Dirt);
            Assert.IsTrue(grid.SetMarked(4, 1, true));
            var colony = new AntColony(grid, new ColonySettings(), layout, seed: 9);
            for (int i = 0; i < 7; i++)
                colony.Spawn(AntRole.Worker);
            var sim = new GranularSimulation();
            int target = grid.ToIndex(4, 1);
            for (int i = 0; i < 60 * 120 && colony.TotalDelivered < 1; i++)
            {
                sim.Step(grid);
                colony.Tick(Dt);
                int seekers = 0;
                foreach (Ant ant in colony.Ants)
                {
                    if (ant.SeekTarget == target || ant.State == AntState.Digging && grid.ToIndex(ant.DigX, ant.DigY) == target)
                        seekers++;
                }
                Assert.LessOrEqual(seekers, 1, $"Só uma formiga vai atrás do único pixel (passo {i}).");
            }
            Assert.AreEqual(1, colony.TotalDelivered);
        }

        // ---- Troca de função (pedido do desenvolvedor em 2026-10-21): quem chega primeiro a um pixel marcado fica com ele e
        // a formiga que o reservou e ainda está longe larga a reserva e procura outro trabalho.

        const int StealTargetX = 4;

        static ColonySettings StealSettings(bool steal)
        {
            var settings = new ColonySettings();
            typeof(ColonySettings).GetField("_stealDigReservations", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(settings, steal);
            return settings;
        }

        /// <summary>Um pixel marcado em (4, 1); uma formiga longe o reserva, e só então chega uma perto.</summary>
        static (AntColony colony, PixelGrid grid, Ant far, Ant near, GranularSimulation sim) StealSetup(bool steal)
        {
            var (grid, layout) = MakeWorld(0);
            grid.Set(StealTargetX, 1, CellMaterial.Dirt);
            Assert.IsTrue(grid.SetMarked(StealTargetX, 1, true));
            var colony = new AntColony(grid, StealSettings(steal), layout, seed: 3);
            var sim = new GranularSimulation();
            // As formigas iniciais ficam paradas: só as duas do teste disputam o pixel.
            foreach (Ant initial in colony.Ants)
                initial.Cooldown = 1e9f;
            Ant far = colony.Spawn(AntRole.Worker);
            far.X = 70;
            far.Y = 1;
            int target = grid.ToIndex(StealTargetX, 1);
            for (int i = 0; i < 60 * 20 && far.SeekTarget != target; i++)
            {
                sim.Step(grid);
                colony.Tick(Dt);
            }
            Assert.AreEqual(target, far.SeekTarget, "A formiga longe deve reservar o único pixel marcado.");
            Ant near = colony.Spawn(AntRole.Worker);
            near.X = 10;
            near.Y = 1;
            near.Cooldown = 0f;
            return (colony, grid, far, near, sim);
        }

        [Test]
        public void NearerAnt_TakesThePixel_FromAFartherReserver()
        {
            var (colony, grid, far, near, sim) = StealSetup(steal: true);
            int target = grid.ToIndex(StealTargetX, 1);
            bool nearHadIt = false;
            for (int i = 0; i < 60 * 60 && colony.TotalDelivered < 1; i++)
            {
                sim.Step(grid);
                colony.Tick(Dt);
                bool nearHolds = near.SeekTarget == target || near.State == AntState.Digging && grid.ToIndex(near.DigX, near.DigY) == target;
                bool farHolds = far.SeekTarget == target || far.State == AntState.Digging && grid.ToIndex(far.DigX, far.DigY) == target;
                nearHadIt |= nearHolds;
                Assert.IsFalse(nearHolds && farHolds, $"As duas formigas seguraram o mesmo pixel no passo {i}.");
            }

            Assert.IsTrue(nearHadIt, "A formiga mais perto deve tomar o pixel da que ainda está longe.");
            Assert.AreEqual(1, colony.TotalDelivered, "O pixel é cavado e levado.");
        }

        [Test]
        public void WithTheStealSettingOff_TheFirstReserverKeepsThePixel()
        {
            var (colony, grid, far, near, sim) = StealSetup(steal: false);
            int target = grid.ToIndex(StealTargetX, 1);
            for (int i = 0; i < 60 * 60 && colony.TotalDelivered < 1; i++)
            {
                sim.Step(grid);
                colony.Tick(Dt);
                if (far.SeekTarget == target || far.State == AntState.Digging)
                    Assert.AreNotEqual(target, near.SeekTarget, $"Sem a troca, quem reservou primeiro fica com o pixel (passo {i}).");
            }

            Assert.AreEqual(1, colony.TotalDelivered);
        }

        [Test]
        public void FartherAnt_DropsItsReservation_AfterLosingThePixel()
        {
            var (colony, grid, far, near, sim) = StealSetup(steal: true);
            int target = grid.ToIndex(StealTargetX, 1);
            for (int i = 0; i < 60 * 30 && near.SeekTarget != target && near.State != AntState.Digging; i++)
            {
                sim.Step(grid);
                colony.Tick(Dt);
            }

            Assert.AreNotEqual(target, far.SeekTarget, "A formiga que perdeu o pixel larga a reserva.");
        }

        /// <summary>
        /// Relato do desenvolvedor em 2026-12-07: marcou 3 blocos para cavar e o formigueiro inteiro foi coletá-los. Com o
        /// mutirão ligado, cada bloco recebe no máximo a dona e <c>AssistMax</c> (3) ajudantes, contando quem ainda está a
        /// caminho; o resto da colônia não sai para buscá-los.
        /// </summary>
        [Test]
        public void ThreeMarkedBlocks_DoNotPullTheWholeColony()
        {
            var grid = new PixelGrid(160, 16);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Bedrock);
                grid.SetSurfaceY(x, 0);
            }
            int[] columns = { 10, 20, 30 };
            foreach (int x in columns)
            {
                grid.Set(x, 1, CellMaterial.Dirt);
                Assert.IsTrue(grid.SetMarked(x, 1, true));
            }
            var settings = new ColonySettings();
            JsonUtility.FromJsonOverwrite("{\"_digTimeMultiplier\":20,\"_assistDig\":true}", settings);
            var colony = new AntColony(grid, settings, new TerrainLayout(80, new Vector2Int(80, 1), 90, 95), seed: 3);
            for (int i = 0; i < 40; i++)
                colony.Spawn(AntRole.Worker);
            var sim = new GranularSimulation();
            var perCell = new Dictionary<int, int>();
            int worst = 0, worstTotal = 0;
            for (int i = 0; i < 60 * 30 && grid.MarkedCount > 0; i++)
            {
                sim.Step(grid);
                colony.Tick(Dt);
                perCell.Clear();
                int total = 0;
                foreach (Ant ant in colony.Ants)
                {
                    int cell = ant.SeekTarget >= 0 ? ant.SeekTarget
                        : ant.State == AntState.Digging ? grid.ToIndex(ant.DigX, ant.DigY) : -1;
                    if (cell < 0)
                        continue;
                    perCell[cell] = perCell.TryGetValue(cell, out int n) ? n + 1 : 1;
                    total++;
                    worst = Mathf.Max(worst, perCell[cell]);
                }
                worstTotal = Mathf.Max(worstTotal, total);
            }

            Debug.Log($"[ThreeMarkedBlocks] pior bloco: {worst} formigas; pior total: {worstTotal} de 40.");
            Assert.LessOrEqual(worst, 4, "Um bloco recebe no máximo a dona e 3 ajudantes, contando quem está a caminho.");
            Assert.LessOrEqual(worstTotal, 12, "3 blocos ocupam no máximo 12 formigas.");
        }
    }
}
