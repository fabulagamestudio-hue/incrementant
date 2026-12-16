using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Distribuição dos soldados em combate (KI-041), postos de vigia pintados com a prontidão (SPT, KPT, 2026-10-26; antes os
    /// postos do M2 nas entradas, KI-030), linhas de combate do soldado e da cuspideira e velocidade por situação (L+3 e SVB,
    /// KI-038).
    /// </summary>
    public sealed class CombatSpreadTests
    {
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        /// <summary>
        /// Solo de terra até y = 20 (céu acima), corredor de x 10 a 100 com 3 linhas (y 1 a 3) e um poço em x 50..51 até a
        /// superfície (e outro em x 90..91 com <paramref name="secondOpening"/>).
        /// </summary>
        static PixelGrid MakeWorld(bool secondOpening = false)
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
            foreach (int wellX in secondOpening ? new[] { 50, 90 } : new[] { 50 })
            for (int x = wellX; x <= wellX + 1; x++)
            for (int y = 4; y <= 20; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 88; x <= 98; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        static AntColony MakeColony(PixelGrid grid)
        {
            var colony = new AntColony(grid, new ColonySettings(), Layout, seed: 3) { RaidsEnabled = true };
            colony.RaidSettings.HuntQueen = false;
            colony.RestoreQueen(95, 2, 1);
            colony.RestoreRaids(raidsUnlocked: true, raidsSurvived: 1, secondsToNextRaid: 10000f);
            colony.Tree.Restore(1UL << (int)QueenNode.S0);
            Tick(colony, 1f);
            return colony;
        }

        static void Tick(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }

        /// <summary>Passos com os cupins parados no lugar (sem alvo no mapa eles iriam embora pelas laterais em segundos).</summary>
        static void TickFrozen(AntColony colony, float seconds, params Termite[] frozen)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                foreach (Termite termite in frozen)
                    termite.Body.Cooldown = 5f;
                colony.Tick(Dt);
            }
        }

        /// <summary>Passos finos: com 0,1 s a formiga anda no máximo 10 células/s e as velocidades altas se igualam.</summary>
        static void TickFine(AntColony colony, float seconds, Termite frozen = null)
        {
            for (float t = 0f; t < seconds; t += 0.02f)
            {
                if (frozen != null)
                    frozen.Body.Cooldown = 5f;
                colony.Tick(0.02f);
            }
        }

        static void Own(AntColony colony, string id, int level = 1) => colony.RestoreGalleries(new[] { id }, new[] { level });

        /// <summary>Cupim que fica "no ar" (não entra no combate nem anda), só para manter o ataque aberto.</summary>
        static Termite HoldRaidOpen(AntColony colony, int x)
        {
            Termite flying = colony.SpawnTermite(x, 21);
            flying.Phase = TermitePhase.Flying;
            flying.PhaseTimer = 10000f;
            return flying;
        }

        static readonly string[] CombatLines =
        {
            "SDN1", "SDN2", "SVD1", "SVB1", "SVB2", "KDN1", "KCD1", "KAL1", "KAL2", "KVD1", "SPT", "KPT", "GS", "GK",
        };

        [Test]
        public void CombatUpgradesHaveASystem_AndTheEffectsGrowWithTheLevel()
        {
            foreach (string id in CombatLines)
                Assert.IsTrue(UpgradeBoard.HasSystem(UpgradeCatalog.Get(id)), id);

            var colony = MakeColony(MakeWorld());
            Assert.AreEqual(1f, colony.Effects.SoldierDamageFactor, 1e-5f);
            Assert.AreEqual(1f, colony.Effects.SoldierBattleSpeedRate, 1e-5f);
            Assert.IsFalse(colony.Effects.SoldierReadiness);
            Assert.AreEqual(8, colony.SpitRange);

            colony.RestoreGalleries(CombatLines, new[] { 2, 2, 2, 2, 2, 2, 2, 1, 1, 2, 1, 1, 1, 1 });
            // Soldado: as etapas somam (+10% por nível em 2 + 2 níveis = +40%), não multiplicam.
            Assert.AreEqual(1.4f, colony.Effects.SoldierDamageFactor, 1e-4f);
            Assert.AreEqual(1.2f, colony.Effects.SoldierHealthFactor, 1e-4f);
            Assert.AreEqual(1.2f, colony.Effects.SoldierBattleSpeedRate, 1e-4f, "SVB: +5% por nível em 4 níveis.");
            // Cuspideira: dano soma, cadência e vida multiplicam por etapa, alcance +1 por etapa.
            Assert.AreEqual(1.2f, colony.Effects.SpitDamageFactor, 1e-4f);
            Assert.AreEqual(0.9f, colony.Effects.SpitTimeFactor, 1e-4f);
            Assert.AreEqual(1.2f, colony.Effects.SpitterHealthFactor, 1e-4f);
            Assert.AreEqual(10, colony.SpitRange);
            Assert.IsTrue(colony.Effects.SoldierReadiness);
            Assert.IsTrue(colony.Effects.SpitterReadiness);
            Assert.IsTrue(colony.RoomUnlocked(PaintRoom.SoldierPost));
            Assert.IsTrue(colony.RoomUnlocked(PaintRoom.SpitterPost));
        }

        [Test]
        public void TheCombatLines_ReachTheApprovedTotals()
        {
            var colony = MakeColony(MakeWorld());
            var ids = new System.Collections.Generic.List<string>();
            var levels = new System.Collections.Generic.List<int>();
            foreach (string line in new[] { "SDN", "SVD", "SRG", "SVB", "KDN", "KCD", "KAL", "KVD" })
            for (int k = 1; k <= 5; k++)
            {
                UpgradeDef def = UpgradeCatalog.Find(line + k);
                if (def == null)
                    continue;
                ids.Add(def.Id);
                levels.Add(def.Cap);
            }
            colony.RestoreGalleries(ids.ToArray(), levels.ToArray());
            Assert.AreEqual(2f, colony.Effects.SoldierDamageFactor, 1e-4f, "dano do soldado 3 → 6");
            Assert.AreEqual(2f, colony.Effects.SoldierHealthFactor, 1e-4f, "vida do soldado 18 → 36");
            Assert.AreEqual(0.4f, colony.Effects.SoldierHealTime, 1e-4f, "espera para curar 10 s → 4 s");
            Assert.AreEqual(1.3f, colony.Effects.SoldierBattleSpeedRate, 1e-4f, "investida +30%");
            Assert.AreEqual(2f, colony.Effects.SpitDamageFactor, 1e-4f, "cuspe 2 → 4");
            Assert.AreEqual(0.59f, colony.Effects.SpitTimeFactor, 0.01f, "intervalo 1,5 s → ~0,9 s");
            Assert.AreEqual(13, colony.SpitRange, "alcance 8 → 13");
            Assert.AreEqual(1.728f, colony.Effects.SpitterHealthFactor, 0.01f, "vida da cuspideira 8 → ~14");
        }

        static int SoldierDistanceAfter(int battleLevel)
        {
            AntColony colony = MakeColony(MakeWorld());
            if (battleLevel > 0)
                colony.RestoreGalleries(new[] { "SVB1", "SVB2", "SVB3" }, new[] { battleLevel, battleLevel, battleLevel });
            Ant soldier = colony.SpawnAt(AntRole.Soldier, 95, 2);
            Termite far = colony.SpawnTermite(10, 21);
            far.Health = 1000f;
            TickFine(colony, 0.6f, far);
            Assert.AreEqual(AntState.Fighting, soldier.State);
            return Mathf.Abs(soldier.X - 95);
        }

        [Test]
        public void Charge_MakesTheSoldierWalkFasterWhileFighting()
        {
            int slow = SoldierDistanceAfter(0);
            int fast = SoldierDistanceAfter(2);
            Assert.Greater(fast, slow, "SVB completa dá 30% mais velocidade em batalha.");
        }

        static int CarrierDistanceAfter(int level)
        {
            AntColony colony = MakeColony(MakeWorld());
            if (level > 0)
                Own(colony, "L+3", level);
            colony.RestoreGalleries(new[] { "L+3", "L3" }, new[] { level, 1 });
            Ant carrier = colony.SpawnAt(AntRole.Carrier, 95, 2);
            carrier.Carried = CellMaterial.Dirt;
            carrier.State = AntState.Carrying;
            TickFine(colony, 0.4f);
            return Mathf.Abs(carrier.X - 95) + Mathf.Abs(carrier.Y - 2);
        }

        [Ignore("REQ-079 (documento 49): usa um nó do catálogo antigo, apagado na branch experimento/arvore-habilidades")]
        [Test]
        public void LoadedSprint_MakesTheCarrierWalkFasterOnlyWhileCarrying()
        {
            int slow = CarrierDistanceAfter(0);
            int fast = CarrierDistanceAfter(10);
            Assert.Greater(fast, slow, "L+3 no nível 10 dá 40% mais velocidade com carga.");
        }

        [Test]
        public void Soldiers_SpreadAcrossTermites_AndNoTermiteGetsMoreThanTheCap()
        {
            AntColony colony = MakeColony(MakeWorld());
            int cap = colony.RaidSettings.MaxAttackersPerTermite;
            Assert.AreEqual(3, cap);
            for (int i = 0; i < 6; i++)
                colony.SpawnAt(AntRole.Soldier, 95, 2);
            Termite west = colony.SpawnTermite(15, 21);
            Termite east = colony.SpawnTermite(110, 21);
            west.Health = east.Health = 100000f;

            int maxAttackers = 0;
            bool bothEngaged = false;
            for (float t = 0f; t < 25f && !bothEngaged; t += Dt)
            {
                west.Body.Cooldown = east.Body.Cooldown = 5f;
                colony.Tick(Dt);
                maxAttackers = Mathf.Max(maxAttackers, Mathf.Max(west.Attackers, east.Attackers));
                bothEngaged = west.Attackers >= 2 && east.Attackers >= 2;
            }
            Assert.IsTrue(bothEngaged, "Os soldados se dividem entre os dois cupins em vez de irem todos ao mais perto.");
            Assert.LessOrEqual(maxAttackers, cap, "Nenhum cupim passa do teto de atacantes enquanto há outro livre.");
        }

        [Test]
        public void WithMoreSoldiersThanFreeSlots_TheExtrasStillJoinTheFight()
        {
            AntColony colony = MakeColony(MakeWorld());
            for (int i = 0; i < 5; i++)
                colony.SpawnAt(AntRole.Soldier, 95, 2);
            Termite lone = colony.SpawnTermite(100, 21);
            lone.Health = 100000f;
            bool crowded = false;
            for (float t = 0f; t < 25f && !crowded; t += Dt)
            {
                lone.Body.Cooldown = 5f;
                colony.Tick(Dt);
                crowded = lone.Attackers > colony.RaidSettings.MaxAttackersPerTermite;
            }
            Assert.IsTrue(crowded, "Com um só cupim, o teto é ignorado e todas as soldadas o atacam.");
        }

        /// <summary>Pinta o posto de vigia na superfície (acima do solo em y = 20), de x0 a x1, nas linhas 21 a 23.</summary>
        static void PaintPost(PixelGrid grid, byte kind, int x0, int x1)
        {
            for (int x = x0; x <= x1; x++)
            for (int y = 21; y <= 23; y++)
                Assert.IsTrue(grid.SetGuardPost(x, y, kind, true));
        }

        [Test]
        public void GuardPosts_ArePaintedOnlyAboveTheOriginalSoil_AndSwapKinds()
        {
            PixelGrid grid = MakeWorld();
            Assert.IsFalse(grid.SetGuardPost(60, 20, GuardPosts.Soldier, true), "no solo original, não");
            Assert.IsFalse(grid.SetGuardPost(60, 2, GuardPosts.Soldier, true), "dentro do formigueiro, não");
            Assert.IsTrue(grid.SetGuardPost(60, 21, GuardPosts.Soldier, true));
            Assert.AreEqual(1, grid.GuardPostCount(GuardPosts.Soldier));
            Assert.IsTrue(grid.SetGuardPost(60, 21, GuardPosts.Spitter, true), "pintar com o outro tipo troca");
            Assert.AreEqual(0, grid.GuardPostCount(GuardPosts.Soldier));
            Assert.AreEqual(1, grid.GuardPostCount(GuardPosts.Spitter));
            Assert.IsFalse(grid.SetGuardPost(60, 21, GuardPosts.Soldier, false), "apagar só tira o do mesmo tipo");
            Assert.IsTrue(grid.SetGuardPost(60, 21, GuardPosts.Spitter, false));
            Assert.AreEqual(0, grid.GuardPostCount(GuardPosts.Spitter));
        }

        [Test]
        public void Readiness_SoldiersSpreadAlongTheWholePost()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            PaintPost(grid, GuardPosts.Soldier, 60, 89);
            colony.RestoreGalleries(new[] { "GS", "SPT" }, new[] { 1, 1 });
            var soldiers = new Ant[6];
            for (int i = 0; i < soldiers.Length; i++)
                soldiers[i] = colony.SpawnAt(AntRole.Soldier, 95, 2);
            HoldRaidOpen(colony, 115);

            Tick(colony, 30f);
            var columns = new System.Collections.Generic.HashSet<int>();
            int minX = int.MaxValue, maxX = int.MinValue;
            foreach (Ant soldier in soldiers)
            {
                Assert.AreEqual(GuardPosts.Soldier, grid.GetGuardPost(soldier.X, soldier.Y), $"No posto (x = {soldier.X}).");
                columns.Add(soldier.X);
                minX = Mathf.Min(minX, soldier.X);
                maxX = Mathf.Max(maxX, soldier.X);
            }
            Assert.AreEqual(soldiers.Length, columns.Count, "Cada uma numa coluna própria, sem se amontoar.");
            Assert.GreaterOrEqual(maxX - minX, 20, $"Espalhadas pelo posto (de {minX} a {maxX}, posto de 60 a 89).");
        }

        [Test]
        public void Readiness_SoldiersCrossAGapInThePaintedPost()
        {
            // Quicksave de 2026-12-16: com uma falha na pintura entre a borda de chegada e o lugar, o soldado saía do posto
            // rumo ao lugar e o campo o devolvia à borda, num vai e vem sem fim.
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            PaintPost(grid, GuardPosts.Soldier, 60, 72);
            PaintPost(grid, GuardPosts.Soldier, 78, 89);
            colony.RestoreGalleries(new[] { "GS", "SPT" }, new[] { 1, 1 });
            var soldiers = new Ant[6];
            for (int i = 0; i < soldiers.Length; i++)
                soldiers[i] = colony.SpawnAt(AntRole.Soldier, 95, 2);
            HoldRaidOpen(colony, 115);

            Tick(colony, 30f);
            int left = 0;
            foreach (Ant soldier in soldiers)
            {
                Assert.AreEqual(GuardPosts.Soldier, grid.GetGuardPost(soldier.X, soldier.Y), $"No posto (x = {soldier.X}).");
                if (soldier.X <= 72)
                    left++;
            }
            Assert.Greater(left, 0, "Alguma atravessou a falha até a parte de lá do posto.");
        }

        [Test]
        public void Readiness_SoldiersWaitInTheirPost_UntilATermiteGetsClose()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            PaintPost(grid, GuardPosts.Soldier, 60, 70);
            colony.RestoreGalleries(new[] { "GS", "SPT" }, new[] { 1, 1 });
            var soldiers = new Ant[4];
            for (int i = 0; i < soldiers.Length; i++)
                soldiers[i] = colony.SpawnAt(AntRole.Soldier, 95, 2);
            HoldRaidOpen(colony, 115);

            Tick(colony, 15f);
            foreach (Ant soldier in soldiers)
            {
                Assert.AreEqual(AntState.Fighting, soldier.State);
                Assert.IsTrue(soldier.OnGuard, $"Sem cupim por perto, o soldado espera no posto (x = {soldier.X}, y = {soldier.Y}).");
                Assert.AreEqual(GuardPosts.Soldier, grid.GetGuardPost(soldier.X, soldier.Y),
                                $"Ele espera dentro da área pintada (x = {soldier.X}, y = {soldier.Y}).");
            }

            Termite near = colony.SpawnTermite(95, 21); // dentro de 30 células da área
            TickFrozen(colony, 0.5f, near);
            foreach (Ant soldier in soldiers)
                Assert.IsFalse(soldier.OnGuard, "O cupim chegou perto: o posto sai para caçar.");
        }

        [Test]
        public void Readiness_TheSpitterSpitsFromItsPost_WithoutLeavingIt()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Tree.Restore((1UL << (int)QueenNode.S0) | (1UL << (int)QueenNode.K0));
            PaintPost(grid, GuardPosts.Spitter, 60, 64);
            colony.RestoreGalleries(new[] { "GK", "KPT" }, new[] { 1, 1 });
            Ant spitter = colony.SpawnAt(AntRole.Spitter, 95, 2);
            HoldRaidOpen(colony, 115);
            Tick(colony, 15f);
            Assert.IsTrue(spitter.OnGuard, $"A cuspideira espera no posto (x = {spitter.X}, y = {spitter.Y}).");
            int postX = spitter.X;

            Termite near = colony.SpawnTermite(spitter.X + 5, 21); // ao alcance do cuspe e perto da área
            near.Health = near.MaxHealth = 1000f;
            TickFrozen(colony, 4f, near);
            Assert.Less(near.Health, 1000f, "Ela cospe do posto.");
            Assert.IsTrue(spitter.OnGuard, "Com o cupim à vista, não sai do posto.");
            Assert.AreEqual(GuardPosts.Spitter, grid.GetGuardPost(spitter.X, spitter.Y), $"Continua na área (x = {spitter.X}, antes {postX}).");
        }

        [Test]
        public void WithoutAPaintedPost_TheReadySoldierHuntsAsBefore()
        {
            AntColony colony = MakeColony(MakeWorld());
            colony.RestoreGalleries(new[] { "GS", "SPT" }, new[] { 1, 1 });
            Ant soldier = colony.SpawnAt(AntRole.Soldier, 95, 2);
            HoldRaidOpen(colony, 115);
            Tick(colony, 3f);
            Assert.IsFalse(soldier.OnGuard);
            Assert.AreNotEqual(AntState.Fighting, soldier.State, "Só há cupim voando e nenhum posto: o soldado segue no que fazia.");
        }

        [Test]
        public void WithoutTheUpgrade_SoldiersDoNotWaitAtTheOpenings()
        {
            AntColony colony = MakeColony(MakeWorld());
            Ant soldier = colony.SpawnAt(AntRole.Soldier, 95, 2);
            HoldRaidOpen(colony, 115);
            Tick(colony, 3f);
            Assert.IsFalse(soldier.OnGuard);
            Assert.AreNotEqual(AntState.Fighting, soldier.State, "Só há cupim voando: o soldado segue trabalhando.");
        }
    }
}
