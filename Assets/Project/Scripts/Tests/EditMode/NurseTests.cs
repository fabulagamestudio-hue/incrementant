using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Cuidadora e mamadas da larva (pedido do desenvolvedor em 2026-10-26): a larva come 4 vezes, cada vez 1 nutriente que
    /// uma formiga busca na rainha; ovo e pupa não comem; a cuidadora leva o ovo da rainha ao berçário; com a rainha fora do
    /// formigueiro as crias ficam paradas no tempo, sem sumir.
    /// </summary>
    public sealed class NurseTests
    {
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(20, new Vector2Int(20, 2), 30, 35);

        /// <summary>Corredor com berçário (x 10..30) e sala da rainha (x 40..43), o mundo de <see cref="BroodTests"/>.</summary>
        static PixelGrid MakeWorld()
        {
            var grid = new PixelGrid(60, 24);
            for (int x = 0; x < 60; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, 20);
                for (int y = 1; y <= 20; y++)
                    grid.Set(x, y, CellMaterial.Dirt);
            }
            for (int x = 2; x < 58; x++)
            for (int y = 1; y <= 8; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 10; x < 31; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetNurseryRoom(x, y, true));
            for (int x = 40; x < 44; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        /// <summary>Colônia do mundo acima com a rainha parada (sem postura); <paramref name="ants"/> &gt;= 0 troca as formigas iniciais.</summary>
        internal static AntColony MakeColony(int nutrients = 100, int ants = -1)
        {
            ColonySettings settings = BroodTests.CycleSettings();
            if (ants >= 0)
                typeof(ColonySettings).GetField("_initialAnts", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(settings, ants);
            var colony = new AntColony(MakeWorld(), settings, Layout, seed: 1);
            colony.Tree.Restore(QueenTree.LegacyMask | 1UL << (int)QueenNode.N0);
            colony.RestoreNutrients(nutrients, 0, 0);
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            CribTests.BuildCribs(colony); // REQ-196: sem berço pronto a rainha não põe
            Tick(colony, 1f);
            return colony;

        }

        static void Tick(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }

        internal static BroodRecord Brood(BroodStage stage, float remaining) =>
            new BroodRecord { Role = AntRole.Worker, Stage = stage, Remaining = remaining };

        // ---------------------------------------------------------------- mamadas

        [Test]
        public void TheFeedings_AreAtTheStart_InTheMiddle_AndAtTheEnd()
        {
            Assert.AreEqual(new[] { 0f, 1f / 3f, 2f / 3f, 1f }, new[] { BroodCycle.FeedPoint(0, 4), BroodCycle.FeedPoint(1, 4), BroodCycle.FeedPoint(2, 4), BroodCycle.FeedPoint(3, 4) });
            Assert.AreEqual(new[] { 0f, 0.5f, 1f }, new[] { BroodCycle.FeedPoint(0, 3), BroodCycle.FeedPoint(1, 3), BroodCycle.FeedPoint(2, 3) }, "NAL I tira uma do meio");
            Assert.AreEqual(new[] { 0f, 1f }, new[] { BroodCycle.FeedPoint(0, 2), BroodCycle.FeedPoint(1, 2) }, "NAL II tira a outra do meio");
            Assert.AreEqual(1f, BroodCycle.FeedPoint(0, 1), "NAL III tira a do começo: só a do fim fica");
        }

        [Test]
        public void TheLarva_StopsAtEachFeeding_AndOnlyBecomesAPupaAfterTheLast()
        {
            var settings = new ColonySettings();
            var cycle = new BroodCycle(settings);
            float larva = settings.LarvaSeconds;
            cycle.Restore(new[] { Brood(BroodStage.Larva, larva) }, 100f);
            var context = new BroodContext { Mode = QueenMode.Paused, NurserySlots = 10 };
            var born = new List<BroodRecord>();
            int id = cycle.Brood[0].Id;

            for (int k = 0; k < 4; k++)
            {
                cycle.Tick(larva, context, born);
                Assert.IsTrue(cycle.IsHungry(cycle.Brood[0]), $"Mamada {k + 1}: a larva espera o nutriente.");
                Assert.AreEqual(larva * (1f - BroodCycle.FeedPoint(k, 4)), cycle.Brood[0].Remaining, 1e-3f, $"Parada na mamada {k + 1}.");
                Assert.AreEqual(BroodStage.Larva, cycle.Brood[0].Stage);
                Assert.IsTrue(cycle.Feed(id));
                Assert.IsFalse(cycle.Feed(id), "Sem fome, não come de novo.");
            }
            cycle.Tick(Dt, context, born);
            Assert.AreEqual(BroodStage.Pupa, cycle.Brood[0].Stage, "Depois da última mamada vira pupa.");
            Assert.IsFalse(cycle.IsHungry(cycle.Brood[0]), "A pupa não come.");
        }

        /// <summary>Nutrientes que saíram do saldo enquanto a cria era ovo, larva e pupa, e se o nutriente saiu da rainha.</summary>
        internal static (int egg, int larva, int pupa, bool fromQueen) FoodPerStage(AntColony colony)
        {
            colony.RestoreBrood(new[] { Brood(BroodStage.Egg, 2f) }, 0f);
            int adults = colony.Ants.Count;
            var spent = new int[3];
            bool fromQueen = true, any = false;
            var holding = new HashSet<Ant>();
            for (float t = 0f; t < 400f && colony.Ants.Count == adults; t += Dt)
            {
                int before = colony.Nutrients;
                BroodStage stage = colony.Brood.Count > 0 ? colony.Brood.Brood[0].Stage : BroodStage.Pupa;
                colony.Tick(Dt);
                spent[(int)stage] += before - colony.Nutrients;
                foreach (Ant ant in colony.Ants)
                {
                    if (ant.HoldsFood && holding.Add(ant))
                    {
                        any = true;
                        fromQueen &= Mathf.Abs(ant.X - colony.Queen.X) <= 2 && Mathf.Abs(ant.Y - colony.Queen.Y) <= 2;
                    }
                    else if (!ant.HoldsFood)
                        holding.Remove(ant);
                }
            }
            Assert.AreEqual(adults + 1, colony.Ants.Count, "A cria nasceu.");
            return (spent[0], spent[1], spent[2], any && fromQueen);
        }

        [Test]
        public void TheLarva_EatsFourTimes_FoodTakenFromTheQueen_AndEggAndPupaEatNothing()
        {
            AntColony colony = MakeColony();
            colony.Spawn(AntRole.Nurse);
            (int egg, int larva, int pupa, bool fromQueen) = FoodPerStage(colony);
            Assert.AreEqual(0, egg, "O ovo não come depois de posto.");
            Assert.AreEqual(4, larva, "A larva come 4 vezes, 1 nutriente cada.");
            Assert.AreEqual(0, pupa, "A pupa não come.");
            Assert.IsTrue(fromQueen, "Cada nutriente foi pego ao lado da rainha.");
        }

        [Test]
        public void WithoutFood_TheLarvaWaits_AndTheTenderWaitsByTheQueen()
        {
            AntColony colony = MakeColony(nutrients: 0);
            colony.RestoreBrood(new[] { Brood(BroodStage.Larva, new ColonySettings().LarvaSeconds) }, 0f);
            float start = colony.Brood.Brood[0].Remaining;
            Tick(colony, 60f);
            Assert.AreEqual(start, colony.Brood.Brood[0].Remaining, 1e-3f, "Sem nutriente na rainha, a larva não cresce.");
            Assert.AreEqual(BroodStage.Larva, colony.Brood.Brood[0].Stage);
            bool waiting = false;
            foreach (Ant ant in colony.Ants)
                waiting |= ant.State == AntState.FeedingBrood;
            Assert.IsTrue(waiting, "Uma formiga espera a rainha ter nutriente para alimentar a larva.");

            colony.RestoreNutrients(10, 0, 0);
            Tick(colony, 30f);
            Assert.Less(colony.Brood.Brood[0].Remaining, start, "Com nutriente, a larva come e volta a crescer.");
        }

        // ---------------------------------------------------------------- cuidadora

        [Test]
        public void TheNurse_StartsCaringForOneBroodAtATime()
        {
            AntColony colony = MakeColony();
            Assert.AreEqual(1, colony.CareCapacity(AntRole.Nurse));
            Assert.AreEqual(1, colony.CareCapacity(AntRole.Worker));
        }

        [Test]
        public void WithANurse_SheCarriesTheQueensEgg_NotTheWorkers()
        {
            AntColony colony = MakeColony(nutrients: 1000);
            Ant nurse = colony.Spawn(AntRole.Nurse);
            colony.RestoreBrood(new[] { Brood(BroodStage.Pupa, 500f) }, 0f); // algo para ela cuidar enquanto espera
            colony.SetQueenPolicy(QueenMode.Specific, AntRole.Worker);
            var carriers = new HashSet<AntRole>();
            for (float t = 0f; t < 120f && colony.Brood.Count < 3; t += Dt)
            {
                colony.Tick(Dt);
                foreach (Ant ant in colony.Ants)
                    if (ant.State == AntState.FetchingEgg || ant.State == AntState.CarryingEgg)
                        carriers.Add(ant.Role);
            }
            Assert.GreaterOrEqual(colony.Brood.Count, 2, "A rainha pôs ovos.");
            CollectionAssert.AreEquivalent(new[] { AntRole.Nurse }, carriers, "Só a cuidadora busca o ovo da rainha.");
            Assert.IsNotNull(nurse);
        }

        // ---------------------------------------------------------------- rainha fora do formigueiro

        [Test]
        public void WithTheQueenOutside_TheBroodStaysButTimeStops_AndTheCapacityIsKept()
        {
            AntColony colony = MakeColony();
            colony.RestoreBrood(new[] { Brood(BroodStage.Pupa, 300f), Brood(BroodStage.Egg, 300f) }, 0f);
            Tick(colony, 5f);
            int capacity = colony.AdultCapacity, spots = colony.NurserySpots.Count;
            Assert.Greater(capacity, 0);
            Assert.Less(colony.Brood.Brood[0].Remaining, 300f, "Com a rainha em casa, a cria avança.");

            // A rainha sobe à superfície (como quando sai para coletar).
            colony.Queen.X = 30;
            colony.Queen.Y = 21;
            colony.Tick(Dt);
            Assert.IsTrue(colony.QueenAway);
            float pupa = colony.Brood.Brood[0].Remaining, egg = colony.Brood.Brood[1].Remaining;
            bool tended = false;
            for (int i = 0; i < 10 && colony.QueenAway; i++)
            {
                colony.Tick(Dt);
                Assert.AreEqual(capacity, colony.AdultCapacity, "As vagas de adulta não vão a zero (o X/0).");
                Assert.AreEqual(spots, colony.NurserySpots.Count, "O berçário continua com os pontos: as crias não somem.");
                Assert.AreEqual(2, colony.Brood.Count);
                Assert.AreEqual(pupa, colony.Brood.Brood[0].Remaining, 1e-4f, "O tempo da pupa não passa.");
                Assert.AreEqual(egg, colony.Brood.Brood[1].Remaining, 1e-4f, "O tempo do ovo não passa.");
                foreach (Ant ant in colony.Ants)
                    tended |= ant.State == AntState.Tending || ant.State == AntState.MovingBrood;
            }
            Assert.IsTrue(tended, "As formigas seguem cuidando do berçário.");
        }
    }
}
