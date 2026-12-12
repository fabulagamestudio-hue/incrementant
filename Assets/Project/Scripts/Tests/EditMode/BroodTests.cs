using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>Ciclo de criação (seções 11, 12 e 19 do design): berçário, vagas, reserva, ovo → larva → pupa → adulta.</summary>
    public sealed class BroodTests
    {
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(20, new Vector2Int(20, 2), 30, 35);

        /// <summary>
        /// Solo de terra até y = 20, corredor de x = 2 a 57 com <paramref name="corridorHeight"/> linhas (y 1 em diante) e,
        /// se <paramref name="nurseryWidth"/> &gt; 0, berçário em x 10.. (3 linhas): 21 colunas dão 63 células.
        /// </summary>
        static PixelGrid MakeWorld(int nurseryWidth, int corridorHeight = 8)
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
            for (int y = 1; y <= corridorHeight; y++)
                grid.Set(x, y, CellMaterial.Empty);
            if (nurseryWidth > 0)
            {
                for (int x = 10; x < 10 + nurseryWidth; x++)
                for (int y = 1; y <= 3; y++)
                    Assert.IsTrue(grid.SetNurseryRoom(x, y, true));
            }
            // A rainha só põe ovos na sala dela: uma sala pequena longe do berçário.
            for (int x = 40; x < 44; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        /// <summary>
        /// Escala de 24 células por vaga: estes testes são do ciclo de criação e contam vagas em corredores pequenos;
        /// o ritmo de escavação do jogo (<see cref="ColonySettings.CellsPerAdultSlot"/>) é balanceamento e não é o assunto aqui.
        /// </summary>
        internal static ColonySettings CycleSettings()
        {
            var settings = new ColonySettings();
            typeof(ColonySettings).GetField("_cellsPerAdultSlot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(settings, 24);
            // Custo fixo do design (18 N a comum) para estes testes do ciclo; o ovo que encarece com a colônia (REQ-077) tem
            // teste próprio em NutrientTests.
            typeof(ColonySettings).GetField("_eggBaseCost", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(settings, 18f);
            typeof(ColonySettings).GetField("_eggCostGrowth", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(settings, 1f);
            // O ciclo não é sobre a sala pronta (REQ-110): sala sem reboco no ritmo normal.
            return RoomFinishTests.WithoutRoomPenalty(settings);
        }

        static AntColony MakeColony(int nurseryWidth, int nutrients, int corridorHeight = 8, bool cribs = true) =>
            MakeColony(MakeWorld(nurseryWidth, corridorHeight), nutrients, cribs);

        /// <param name="cribs">Berços já prontos (REQ-196: sem eles a rainha não põe); estes testes são do ciclo, não da obra (ver CribTests).</param>
        static AntColony MakeColony(PixelGrid grid, int nutrients, bool cribs = true)
        {
            var colony = new AntColony(grid, CycleSettings(), Layout, seed: 1);
            colony.Tree.Restore(QueenTree.LegacyMask | 1UL << (int)QueenNode.N0); // só as classes liberadas; estes testes são do ciclo, não da árvore (ver QueenTreeTests)
            colony.RestoreNutrients(nutrients, 0, 0);
            if (cribs)
                CribTests.BuildCribs(colony);
            Tick(colony, 1f); // monta os campos e conta o espaço
            return colony;
        }

        static void Tick(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }

        /// <summary>Avança até a condição valer (no máximo <paramref name="maxSeconds"/>); devolve se valeu.</summary>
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

        static bool AllPlaced(AntColony colony)
        {
            foreach (BroodRecord b in colony.Brood.Brood)
            {
                if (b.Phase != EggPhase.Placed)
                    return false;
            }
            return colony.Brood.Count > 0;
        }

        [Test]
        public void WithoutNursery_TheQueenWaitsForOne_AndLaysNothing()
        {
            AntColony colony = MakeColony(0, 1000);
            Tick(colony, 40f);
            Assert.AreEqual(BreedingState.WaitingNursery, colony.Breeding);
            Assert.AreEqual(0, colony.Brood.Count);
            Assert.AreEqual(1000, colony.Nutrients, "Sem berçário não gasta alimento.");
        }

        [Test]
        public void WithoutAQueenRoom_TheQueenLaysNothing()
        {
            PixelGrid grid = MakeWorld(21);
            for (int x = 40; x < 44; x++)
            for (int y = 1; y <= 3; y++)
                grid.SetQueenRoom(x, y, false);
            var colony = new AntColony(grid, CycleSettings(), Layout, seed: 1);
            colony.RestoreNutrients(1000, 0, 0);
            Tick(colony, 40f);
            Assert.AreEqual(BreedingState.WaitingQueenRoom, colony.Breeding);
            Assert.AreEqual(0, colony.Brood.Count);
            Assert.IsFalse(colony.ForceLay(), "O clique na rainha também exige a sala.");
        }

        [Test]
        public void NurserySlots_CountOnlyReachableEmptyCells()
        {
            AntColony colony = MakeColony(21, 0);
            // 21 x 3 = 63 células / 16 = 3 vagas (os berços prontos dariam mais: a área é o limite).
            Assert.AreEqual(3, colony.NurseryAreaSlots);
            Assert.AreEqual(3, colony.NurserySlots);

            Assert.AreEqual(18, colony.AdultCapacity, "448 células úteis / 24 por vaga.");
        }

        [Test]
        public void TheQueenLaysAnEgg_AfterTheInterval_AndPaysTheFoodOnce()
        {
            AntColony colony = MakeColony(21, 1000);
            colony.SetQueenPolicy(QueenMode.Specific, AntRole.Digger);
            Tick(colony, 20f);
            Assert.AreEqual(1, colony.Brood.Count);
            Assert.AreEqual(BroodStage.Egg, colony.Brood.Brood[0].Stage);
            Assert.AreEqual(AntRole.Digger, colony.Brood.Brood[0].Role);
            Assert.AreEqual(1000 - 28, colony.Nutrients, "Escavadora: 28 N, debitados uma vez.");
        }

        [Test]
        public void TheEgg_BecomesAnAdultOfTheChosenRole_AfterEggLarvaAndPupa()
        {
            AntColony colony = MakeColony(21, 1000);
            colony.SetQueenPolicy(QueenMode.Specific, AntRole.Carrier);
            int adults = colony.Ants.Count;
            int carriers = colony.CountOf(AntRole.Carrier);
            // A postura sai aos 18 s; o ovo só se desenvolve depois de levado ao berçário, e a larva para em cada mamada até
            // uma formiga trazer o nutriente da rainha (2026-10-26).
            Assert.IsTrue(TickUntil(colony, () => colony.Brood.Pupae == 1, 120f), "Ovo → larva → pupa.");
            Assert.AreEqual(adults, colony.Ants.Count, "Ainda é pupa.");

            Assert.IsTrue(TickUntil(colony, () => colony.Ants.Count == adults + 1, 30f), "Pupa → adulta.");
            Assert.AreEqual(carriers + 1, colony.CountOf(AntRole.Carrier));
            // Um ovo por postura (24 N cada) e as mamadas (1 N cada; 4 por larva completa): o que nasceu mais os da lista.
            int feedings = 4;
            foreach (BroodRecord b in colony.Brood.Brood)
                feedings += b.Stage == BroodStage.Pupa ? 4 : b.Stage == BroodStage.Larva ? b.Feeds : 0;
            int carried = 0;
            foreach (Ant ant in colony.Ants)
                carried += ant.HoldsFood ? 1 : 0;
            Assert.AreEqual(1000 - 24 * (colony.Brood.Count + 1) - feedings - carried, colony.Nutrients);
        }

        [Test]
        public void TheAdult_IsBornAtThePupaSpotInTheNursery_NotNextToTheQueen()
        {
            PixelGrid grid = MakeWorld(21);
            AntColony colony = MakeColony(grid, 1000);
            int adults = colony.Ants.Count;
            var pupaSpots = new System.Collections.Generic.List<Vector2Int>();
            Assert.IsTrue(TickUntil(colony, () =>
            {
                if (colony.Ants.Count > adults)
                    return true;
                // Pontos das pupas do passo anterior ao nascimento: a adulta sai de um deles.
                pupaSpots.Clear();
                foreach (BroodRecord b in colony.Brood.Brood)
                    if (b.Stage == BroodStage.Pupa && b.Slot >= 0)
                        pupaSpots.Add(colony.NurserySpots[b.Slot]);
                return false;
            }, 120f), "Nasceu uma adulta.");
            Ant newborn = colony.Ants[colony.Ants.Count - 1];
            Assert.IsTrue(grid.IsNurseryRoom(newborn.X, newborn.Y), $"Nasce no berçário, não junto da rainha ({newborn.X}, {newborn.Y}).");
            int nearest = int.MaxValue;
            foreach (Vector2Int spot in pupaSpots)
                nearest = Mathf.Min(nearest, Mathf.Abs(newborn.X - spot.x) + Mathf.Abs(newborn.Y - spot.y));
            Assert.LessOrEqual(nearest, 2, "Nasce no ponto da pupa.");
        }

        [Test]
        public void TheEgg_IsLaidWhereTheQueenIs_AndOnlyDevelopsAfterBeingCarriedToTheNursery()
        {
            AntColony colony = MakeColony(21, 1000);
            Assert.IsTrue(TickUntil(colony, () => colony.Brood.Count == 1, 25f));
            BroodRecord laid = colony.Brood.Brood[0];
            // Uma formiga ociosa o reivindica já no passo da postura (as formigas andam depois da rainha).
            Assert.IsTrue(laid.Phase == EggPhase.Laid || laid.Phase == EggPhase.Claimed || laid.Phase == EggPhase.Carried, $"Fase {laid.Phase}.");
            Assert.AreEqual(colony.Queen.X, laid.LaidX);
            Assert.AreEqual(colony.Queen.Y, laid.LaidY);
            Assert.AreEqual(-1, laid.Slot, "Ainda não está em nenhum ponto do berçário.");

            bool wasCarried = false;
            float eggSeconds = new ColonySettings().EggSeconds;
            while (!AllPlaced(colony))
            {
                BroodRecord b = colony.Brood.Brood[0];
                wasCarried |= b.Phase == EggPhase.Carried;
                Assert.AreEqual(eggSeconds, b.Remaining, "Ovo fora do berçário não se desenvolve.");
                Assert.Less(colony.SimulationTime, 60f, "Nenhuma formiga levou o ovo.");
                colony.Tick(Dt);
            }
            Assert.IsTrue(wasCarried, "O ovo passou pela boca de uma formiga.");
            BroodRecord placed = colony.Brood.Brood[0];
            Vector2Int spot = colony.NurserySpots[placed.Slot];
            Assert.IsTrue(colony.Brood.TryGet(placed.Id, out _));
            Assert.AreEqual(BroodStage.Egg, placed.Stage);
            Assert.AreEqual(1, colony.Brood.PlacedAt(placed.Slot));
            Assert.IsTrue(MakeWorld(21).IsNurseryRoom(spot.x, spot.y), "O ponto fica no berçário.");
        }

        [Test]
        public void IdleCutters_CarryTheEgg_AsWorkers()
        {
            AntColony colony = MakeColony(21, 1000);
            foreach (Ant ant in colony.Ants)
                ant.Role = AntRole.Cutter;
            Assert.IsTrue(TickUntil(colony, () => colony.Brood.Count == 1, 25f));
            // Levar ovo não é trabalho da cortadeira, mas sem planta para cortar ela faz o da comum (pedido de 2026-10-19).
            Assert.IsTrue(TickUntil(colony, () => AllPlaced(colony), 40f), "Cortadeira sem corte leva o ovo como a comum.");
        }

        [Test]
        public void TwoEggs_GoToDifferentSpotsOfTheNursery()
        {
            AntColony colony = MakeColony(21, 1000);
            Assert.IsTrue(TickUntil(colony, () => colony.Brood.Count == 2 && AllPlaced(colony), 60f));
            Assert.AreNotEqual(colony.Brood.Brood[0].Slot, colony.Brood.Brood[1].Slot);
        }

        [Test]
        public void ABroodCycle_ReleasesTheEgg_WhenTheCarrierIsLost()
        {
            var cycle = new BroodCycle(new ColonySettings());
            var context = new BroodContext
            {
                Mode = QueenMode.Specific, Role = AntRole.Worker, Cost = 18, Nutrients = 1000, Adults = 0, AdultCapacity = 100,
                NurserySlots = 5, QueenX = 7, QueenY = 3,
            };
            var born = new System.Collections.Generic.List<BroodRecord>();
            for (float t = 0f; t < 19f && cycle.Count == 0; t += Dt)
                cycle.Tick(Dt, context, born);
            Assert.AreEqual(1, cycle.Count);
            Assert.IsTrue(cycle.TryClaimEgg(out int id));
            Assert.IsFalse(cycle.TryClaimEgg(out _), "Um ovo, uma formiga.");
            cycle.PickUpEgg(id);
            cycle.ReleaseEgg(id, 12, 5);
            cycle.TryGet(id, out BroodRecord egg);
            Assert.AreEqual(EggPhase.Laid, egg.Phase);
            Assert.AreEqual(12, egg.LaidX, "Volta ao chão onde a formiga estava.");
            Assert.AreEqual(5, egg.LaidY);
            Assert.IsTrue(cycle.TryClaimEgg(out _), "Outra formiga pode pegar.");
        }

        [Test]
        public void TheReserve_IsKept_BeforeLaying()
        {
            // A reserva é a menor entre 30 N e o custo de um ovo (REQ-077): aqui, 18 N.
            AntColony colony = MakeColony(21, 18 + 17);
            colony.SetQueenPolicy(QueenMode.Specific, AntRole.Worker);
            Tick(colony, 25f);
            Assert.AreEqual(BreedingState.WaitingResources, colony.Breeding);
            Assert.AreEqual(0, colony.Brood.Count);

            colony.RestoreNutrients(18 + 18, 0, 0);
            Tick(colony, 1f);
            Assert.AreEqual(1, colony.Brood.Count, "Com a reserva de 18 N preservada, o ovo sai.");
            Assert.AreEqual(18, colony.Nutrients);
        }

        [Test]
        public void ALoneQueen_LaysOneEggIgnoringTheReserve_AndCarriesAndTendsIt()
        {
            AntColony colony = MakeColony(21, 18);
            colony.SetQueenPolicy(QueenMode.Specific, AntRole.Worker);
            foreach (Ant ant in colony.Ants)
                ant.Wounds = 1000f;
            colony.Tick(Dt);
            Assert.AreEqual(0, colony.Ants.Count);

            Assert.IsTrue(TickUntil(colony, () => colony.Brood.Count == 1, 40f), "Sozinha, a rainha põe o ovo sem a reserva de 30 N.");
            Assert.AreEqual(0, colony.Nutrients);

            Assert.IsTrue(TickUntil(colony, () => colony.Brood.Brood[0].Phase == EggPhase.Placed, 60f), "A rainha leva o ovo ao berçário.");
            float remaining = colony.Brood.Brood[0].Remaining;
            Tick(colony, 3f);
            Assert.Less(colony.Brood.Brood[0].Remaining, remaining, "Cuidado pela rainha, o ovo se desenvolve.");
        }

        [Test]
        public void ClickingTheQueen_ForcesAnEggBelowTheReserve_ButNotWithoutFoodOrWhilePaused()
        {
            AntColony colony = MakeColony(21, 30);
            colony.SetQueenPolicy(QueenMode.Specific, AntRole.Worker);
            Assert.IsTrue(TickUntil(colony, () => colony.QueenInRoom, 30f), "A rainha vai à sala antes de pôr.");
            colony.RestoreNutrients(30, 0, 0);
            Tick(colony, Dt);
            Assert.AreEqual(BreedingState.WaitingResources, colony.Breeding, "30 N - 18 N fica abaixo da reserva de 18 N.");

            Assert.IsTrue(colony.ForceLay(), "Clicar na rainha ignora a reserva e o relógio.");
            Assert.AreEqual(1, colony.Brood.Count);
            Assert.AreEqual(12, colony.Nutrients);

            colony.RestoreNutrients(5, 0, 0);
            Assert.IsFalse(colony.ForceLay(), "Sem nutrientes para o custo, nada é posto.");

            colony.RestoreNutrients(1000, 0, 0);
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            Assert.IsFalse(colony.ForceLay(), "Pausada, a rainha não põe ovos.");
            Assert.AreEqual(1, colony.Brood.Count);
        }

        [Test]
        public void WithoutAGardener_TheStoredNutrientsReachTheQueen()
        {
            PixelGrid grid = MakeWorld(21);
            for (int x = 46; x < 50; x++)
            for (int y = 1; y <= 2; y++)
            {
                Assert.IsTrue(grid.SetNutrientRoom(x, y, true));
                Assert.IsTrue(grid.SetNutrient(x, y, true));
            }
            var colony = new AntColony(grid, CycleSettings(), Layout, seed: 1);
            colony.Tree.Restore(QueenTree.LegacyMask | 1UL << (int)QueenNode.N0);
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            Assert.AreEqual(0, colony.CountOf(AntRole.Gardener));
            int stored = grid.NutrientCount;
            Assert.Greater(stored, 0);

            Assert.IsTrue(TickUntil(colony, () => colony.Nutrients > 0, 60f), "As operárias levam o nutriente guardado à rainha.");
            Assert.Less(grid.NutrientCount, stored);
        }

        [Test]
        public void InTheNest_TheQueenNoLongerLeavesToEat_OnlyWithTheNutrientJob()
        {
            PixelGrid grid = MakeWorld(21);
            for (int x = 46; x < 50; x++)
            for (int y = 1; y <= 2; y++)
            {
                Assert.IsTrue(grid.SetNutrientRoom(x, y, true));
                Assert.IsTrue(grid.SetNutrient(x, y, true));
            }
            var colony = new AntColony(grid, CycleSettings(), Layout, seed: 1);
            colony.Tree.Restore(QueenTree.LegacyMask | 1UL << (int)QueenNode.N0);
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            colony.Spawn(AntRole.Gardener);
            Assert.Greater(colony.CountOf(AntRole.Gardener), 0);

            Assert.IsFalse(TickUntil(colony, () => grid.IsNutrientRoom(colony.Queen.X, colony.Queen.Y), 60f),
                "No ninho, a rainha não sai para comer: as formigas levam o nutriente até ela.");
            Assert.IsTrue(colony.QueenInRoom, "Ela fica na sala dela.");

            // Ociosa, a jardineira volta à sala da rainha: o nutriente é para ela buscar (limite 0 tira as formigas, não ela).
            for (int x = 46; x < 50; x++)
                grid.SetNutrient(x, 1, true);
            colony.Work.SetLimit(WorkSection.QueenFeed, 0);
            colony.QueenJob = QueenJob.Gardener;
            Assert.IsTrue(TickUntil(colony, () => grid.IsNutrientRoom(colony.Queen.X, colony.Queen.Y), 60f),
                "Como jardineira, ela vai à sala de nutrientes.");
        }

        [Test]
        public void Paused_StopsNewEggs_ButKeepsTheOnesAlreadyLaid()
        {
            AntColony colony = MakeColony(21, 1000);
            Tick(colony, 20f);
            Assert.AreEqual(1, colony.Brood.Count);

            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            int adults = colony.Ants.Count;
            Tick(colony, 80f);
            Assert.AreEqual(BreedingState.Paused, colony.Breeding);
            Assert.AreEqual(0, colony.Brood.Count, "A cria já iniciada chega ao fim.");
            Assert.AreEqual(adults + 1, colony.Ants.Count);
        }

        [Test]
        public void TheBrood_FillsTheNurseryAndThenWaitsForASlot()
        {
            AntColony colony = MakeColony(7, 100000); // 21 células de berçário = 1 vaga
            Assert.AreEqual(1, colony.NurserySlots);
            Tick(colony, 30f);
            Assert.AreEqual(1, colony.Brood.Count);
            Assert.AreEqual(BreedingState.WaitingNursery, colony.Breeding, "Com a vaga ocupada, a rainha espera.");
            Tick(colony, 30f);
            Assert.AreEqual(1, colony.Brood.Count, "Nasceu a primeira e a vaga liberada já foi usada por um novo ovo.");
        }

        [Test]
        public void AdultCapacity_LimitsTheEggs_ByFutureAdults()
        {
            // 6 iniciais + 1 cria já ocupam as 7 vagas.
            AntColony colony = MakeColony(21, 100000, corridorHeight: 3); // 168 células = 7 vagas
            Assert.AreEqual(7, colony.AdultCapacity);
            Assert.AreEqual(6, colony.Ants.Count);
            Tick(colony, 40f);
            Assert.AreEqual(1, colony.Brood.Count, "Só cabe uma cria: adultas + crias = 7.");
            Assert.AreEqual(BreedingState.WaitingExpansion, colony.Breeding);
        }

        [Test]
        public void AdultsPlusBrood_NeverExceedTheCapacity_EvenOnTheTickWhenAnAntIsBorn()
        {
            // Regressão: no passo do nascimento a vaga era liberada duas vezes (a cria saía da lista antes de a adulta existir)
            // e a rainha punha um ovo a mais, deixando adultas + crias em capacidade + 1.
            AntColony colony = MakeColony(21, 100000, corridorHeight: 3); // 7 vagas
            Assert.AreEqual(7, colony.AdultCapacity);
            int births = 0;
            for (float t = 0f; t < 200f; t += Dt)
            {
                int before = colony.Ants.Count;
                colony.Tick(Dt);
                births += colony.Ants.Count - before;
                Assert.LessOrEqual(colony.Ants.Count + colony.Brood.Count, colony.AdultCapacity, $"Estourou em t = {t:F1} s.");
            }
            Assert.GreaterOrEqual(births, 1, "O teste precisa cobrir ao menos um nascimento.");
        }

        [Test]
        public void EachBrood_KeepsItsSlot_WhileAnotherIsBorn()
        {
            AntColony colony = MakeColony(21, 100000);
            colony.SetQueenPolicy(QueenMode.Specific, AntRole.Worker);
            int adults = colony.Ants.Count;
            Assert.IsTrue(TickUntil(colony, () => colony.Brood.Count == 2 && AllPlaced(colony), 60f));
            BroodRecord second = colony.Brood.Brood[1];

            Assert.IsTrue(TickUntil(colony, () => colony.Ants.Count == adults + 1, 60f), "A primeira nasce.");
            Assert.IsTrue(colony.Brood.TryGet(second.Id, out BroodRecord after), "A segunda segue na lista.");
            // Quem cuida do berçário muda as crias de ponto; o que não pode acontecer é a cria sair da sala quando outra nasce.
            Assert.IsTrue(after.Phase == EggPhase.Placed || after.Phase == EggPhase.Moving, "A segunda segue no berçário.");
            Assert.Less(after.Slot, colony.NurserySpots.Count);
        }

        [Test]
        public void Restore_AssignsDistinctSlots()
        {
            AntColony colony = MakeColony(21, 0);
            colony.RestoreBrood(new[]
            {
                new BroodRecord { Role = AntRole.Worker, Stage = BroodStage.Egg, Remaining = 3f },
                new BroodRecord { Role = AntRole.Digger, Stage = BroodStage.Larva, Remaining = 5f },
                new BroodRecord { Role = AntRole.Cutter, Stage = BroodStage.Pupa, Remaining = 7f },
            }, 4f);
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(i, colony.Brood.Brood[i].Slot);
                Assert.AreEqual(EggPhase.Placed, colony.Brood.Brood[i].Phase, "O save não guarda o transporte: volta no berçário.");
            }
        }

        [Test]
        public void NurserySpots_CoverTheWholeNursery_AWholeSpriteApart()
        {
            // Sem berço pronto, só os pontos do chão (os da cria de saves antigos; REQ-196).
            AntColony colony = MakeColony(21, 0, cribs: false);
            // Berçário x 10..30, y 1..3: o chão (y = 1) e o alto (y = 3) recebem pontos, um a cada 3 células por linha e
            // 2 de altura; a linha y = 2 fica coberta pelos sprites de baixo.
            Assert.AreEqual(14, colony.NurserySpots.Count);
            for (int i = 0; i < colony.NurserySpots.Count; i++)
            {
                Assert.AreEqual(i < 7 ? 1 : 3, colony.NurserySpots[i].y, "Chão primeiro, depois acima.");
                if (i > 0 && colony.NurserySpots[i].y == colony.NurserySpots[i - 1].y)
                    Assert.GreaterOrEqual(colony.NurserySpots[i].x - colony.NurserySpots[i - 1].x, AntColony.NurserySpotSpacing);
            }
            Assert.AreEqual(0, MakeColony(0, 0, cribs: false).NurserySpots.Count, "Sem berçário não há onde desenhar.");
        }

        static void SpawnAutomatic(AntColony colony, int count)
        {
            for (int i = 0; i < count; i++)
            {
                colony.Brood.Restore(new BroodRecord[0], 0f);
                var role = colony.NextAntRole;
                Assert.IsTrue(role.HasValue);
                colony.Spawn(role.Value);
            }
        }

        [Test]
        public void Automatic_MakesSpecialistsOnlyUpToTheNeed_AndTheRestWorkers()
        {
            // Pedido do desenvolvedor em 2026-12-03: berçário com espaço para 1 cuidadora gera 1, e o resto é comum.
            AntColony colony = MakeColony(21, 100000);
            int nurses = colony.AutomaticNeed(AntRole.Nurse);
            Assert.Greater(nurses, 0, "O berçário do teste pede cuidadoras.");
            Assert.AreEqual(Mathf.CeilToInt(colony.NurserySlots / (float)colony.CareCapacity(AntRole.Nurse)), nurses);

            int workersBefore = colony.CountOf(AntRole.Worker);
            SpawnAutomatic(colony, 30);
            int specialists = 0;
            foreach (AntRole role in AntRoles.All)
            {
                if (role == AntRole.Worker)
                    continue;
                int expected = colony.Tree.IsRoleUnlocked(role) ? Mathf.Min(colony.AutomaticNeed(role), 30) : 0;
                Assert.AreEqual(expected, colony.CountOf(role), $"{role}: só a necessidade.");
                specialists += expected;
            }
            foreach (AntRole role in new[] { AntRole.Carrier, AntRole.Cutter, AntRole.Digger, AntRole.Soldier, AntRole.Spitter })
                Assert.AreEqual(0, colony.AutomaticNeed(role), $"{role} só nasce no modo específico.");
            Assert.AreEqual(workersBefore + 30 - specialists, colony.CountOf(AntRole.Worker), "O resto é comum.");
        }

        [Test]
        public void Automatic_WithoutANursery_MakesNoNurse()
        {
            AntColony colony = MakeColony(0, 100000);
            Assert.AreEqual(0, colony.AutomaticNeed(AntRole.Nurse));
            SpawnAutomatic(colony, 10);
            Assert.AreEqual(0, colony.CountOf(AntRole.Nurse));
        }

        [Test]
        public void TheNursery_DoesNotOverlapOtherRooms()
        {
            PixelGrid grid = MakeWorld(21);
            Assert.IsFalse(grid.SetQueenRoom(15, 2, true), "Sala da rainha não pinta sobre o berçário.");
            Assert.IsFalse(grid.SetNutrientRoom(15, 2, true), "Sala de nutrientes não pinta sobre o berçário.");
            Assert.IsTrue(grid.IsQueenRoom(40, 2));
            Assert.IsFalse(grid.SetNurseryRoom(40, 2, true), "Berçário não pinta sobre a sala da rainha.");
            Assert.IsFalse(grid.SetNurseryRoom(15, 22, true), "Só o formigueiro (abaixo do solo) aceita berçário.");
        }
    }
}
