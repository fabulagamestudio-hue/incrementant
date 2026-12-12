using System;
using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Cozinha e cozinheira (REQ-117): as estações da cozinha são construídas com pedra, areia e água; carregadas com 1 areia,
    /// 1 água e 1 nutriente comum, cozinham com alguém ao lado e dão 1 nutriente melhor, que vale 5 na rainha e volta ao
    /// depósito de nutrientes. A cozinha é um destino do nutriente na aba Destinos.
    /// </summary>
    public sealed class KitchenTests
    {
        const float Dt = 0.1f;
        const int Floor = 3;
        const int KitchenX = 28;

        [Test]
        public void Stove_IsBuiltWithStoneSandAndWater_ByCommonWorkers()
        {
            PixelGrid grid = MakeWorld();
            PaintRoom(grid, StorageKind.Blocks, 12);
            PaintRoom(grid, StorageKind.Sand, 20);
            PaintRoom(grid, StorageKind.Kitchen, KitchenX);
            PaintRoom(grid, StorageKind.Water, 36);
            for (int i = 0; i < 3; i++)
                Assert.IsTrue(grid.SetStored(13 + i * 2, Floor, StoredItems.Of(CellMaterial.Rock)));
            Assert.IsTrue(grid.SetStored(21, Floor, StoredItems.Sand));
            Assert.IsTrue(grid.SetStored(37, Floor, StoredItems.Water));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);

            Assert.AreEqual(1, colony.Stoves.Count, "21 células de vão: 1 estação.");
            Assert.AreEqual(StoveNeed.BuildStone, colony.Stoves[0].Need);
            Assert.AreEqual(StorageKind.Kitchen, grid.GetStorageRoom(colony.Stoves[0].MouthX, colony.Stoves[0].MouthY));
            Assert.IsTrue(TickUntil(colony, () => colony.StovesBuilt == 1, 300f), "As comuns levam 3 pedras, 1 areia e 1 água.");
            Assert.AreEqual(1, colony.BuiltStoves);
            Assert.IsTrue(colony.RouteExists(RouteTarget.Kitchen), "Com uma estação pronta, a cozinha existe na aba Destinos.");
        }

        [Test]
        public void LoadedStove_CooksARichNutrient_WorthFiveToTheQueen()
        {
            PixelGrid grid = MakeWorld();
            PaintRoom(grid, StorageKind.Kitchen, KitchenX);
            StockSandAndWater(grid);
            Assert.IsTrue(grid.SetNutrient(KitchenX + 10, Floor, true));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);
            // Rainha desligada: ninguém leva o nutriente comum a ela, e o melhor fica no chão ao lado da estação.
            colony.Routing.SetEnabled(RouteTarget.Queen, false);
            colony.Routing.SetEnabled(RouteTarget.RichQueen, false); // REQ-149: o melhor tem lista própria
            RestoreBuiltStove(colony);

            Assert.IsTrue(TickUntil(colony, () => colony.Stoves[0].Loaded, 200f), "A comum põe areia, água e o nutriente na estação.");
            Assert.AreEqual(0, grid.NutrientCount, "O nutriente comum foi para a panela.");
            Assert.IsTrue(TickUntil(colony, () => colony.MealsCooked == 1, AntColony.CookSeconds + 60f), "Alguém cozinha ao lado.");
            Assert.IsFalse(colony.Stoves[0].Loaded, "A receita foi gasta.");
            Assert.IsTrue(TickUntil(colony, () => grid.RichNutrientCount == 1, 10f), "Sem rainha nem depósito, o melhor fica no chão.");

            int before = colony.TotalNutrients;
            colony.Routing.SetEnabled(RouteTarget.Queen, true);
            colony.Routing.SetEnabled(RouteTarget.RichQueen, true); // REQ-149: o melhor tem lista própria
            Assert.IsTrue(TickUntil(colony, () => colony.TotalNutrients > before, 200f), "Religada, a rainha recebe o nutriente melhor.");
            Assert.AreEqual(AntColony.RichNutrientValue, colony.TotalNutrients - before, "O nutriente melhor vale 5.");
            Assert.AreEqual(0, grid.RichNutrientCount);
        }

        [Test]
        public void RichNutrient_GoesBackToTheNutrientDepot()
        {
            PixelGrid grid = MakeWorld();
            PaintRoom(grid, StorageKind.Kitchen, KitchenX);
            PaintRoom(grid, StorageKind.Nutrients, 44);
            StockSandAndWater(grid);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);
            RestoreBuiltStove(colony);
            // O nutriente aparece com a estação já pronta e pedindo: ele fica para a cozinha, que vem antes da rainha.
            Assert.IsTrue(grid.SetNutrient(KitchenX + 10, Floor, true));

            bool stored = false;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                stored |= RichIn(grid, StorageKind.Nutrients) > 0;
                return stored;
            }, 300f), "Cozinhado, o nutriente melhor vai ao depósito de nutrientes.");
            Assert.AreEqual(1, colony.MealsCooked);
            Assert.AreEqual(1, grid.RichNutrientCount);
        }

        [Test]
        public void KitchenOff_TheStoveGetsNoNutrient_AndRichNutrientsNeverGoBackToIt()
        {
            PixelGrid grid = MakeWorld();
            PaintRoom(grid, StorageKind.Kitchen, KitchenX);
            StockSandAndWater(grid);
            Assert.IsTrue(grid.PutNutrient(KitchenX + 10, Floor, rich: true), "Só há o nutriente melhor no chão.");
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);
            colony.Routing.SetEnabled(RouteTarget.Queen, false);
            colony.Routing.SetEnabled(RouteTarget.RichQueen, false); // REQ-149: o melhor tem lista própria
            RestoreBuiltStove(colony);

            Assert.IsTrue(TickUntil(colony, () => colony.Stoves[0].Need == StoveNeed.Nutrient, 200f));
            TickFor(colony, 30f);
            Assert.IsFalse(colony.Stoves[0].Nutrient, "O nutriente melhor não volta à cozinha.");
            Assert.AreEqual(1, grid.RichNutrientCount);

            Assert.IsTrue(grid.SetNutrient(KitchenX + 11, Floor, true));
            colony.Routing.SetEnabled(RouteTarget.Kitchen, false);
            TickFor(colony, 30f);
            Assert.IsFalse(colony.Stoves[0].Nutrient, "Com a cozinha desligada na aba Destinos, ela não recebe nutriente.");

            colony.Routing.SetEnabled(RouteTarget.Kitchen, true);
            Assert.IsTrue(TickUntil(colony, () => colony.Stoves[0].Nutrient, 200f), "Religada, recebe o nutriente comum.");
        }

        [Test]
        public void Cook_IsUnlockedByC0_AndTheAutomaticModeWantsOneWithTheKitchen()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            Assert.IsFalse(colony.Tree.IsRoleUnlocked(AntRole.Cook));
            Assert.AreEqual(QueenNode.C0, QueenTree.UnlockNodeOf(AntRole.Cook));
            Assert.AreEqual(0, colony.AutomaticNeed(AntRole.Cook));
            PaintRoom(grid, StorageKind.Kitchen, KitchenX);
            colony.Tick(Dt);
            Assert.AreEqual(1, colony.AutomaticNeed(AntRole.Cook), "Com a cozinha pintada, uma cozinheira para construir as estações.");
            Assert.AreEqual(QueenJob.Cook, QueenJobs.Of(AntRole.Cook));
        }

        [Test]
        public void TheCook_LoadsAndCooks_WithoutCommonWorkers()
        {
            PixelGrid grid = MakeWorld();
            PaintRoom(grid, StorageKind.Kitchen, KitchenX);
            StockSandAndWater(grid);
            Assert.IsTrue(grid.SetNutrient(KitchenX + 10, Floor, true));
            RoomLiningTests.LineAllRooms(grid);
            ColonySettings settings = RoomFinishTests.WithoutRoomPenalty();
            typeof(ColonySettings).GetField("_initialAnts", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(settings, 0);
            var colony = new AntColony(grid, settings, Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, Floor + 1, 1);
            colony.Routing.SetEnabled(RouteTarget.Queen, false);
            colony.Routing.SetEnabled(RouteTarget.RichQueen, false); // REQ-149: o melhor tem lista própria
            RestoreBuiltStove(colony);
            Ant cook = colony.SpawnAt(AntRole.Cook, KitchenX - 2, Floor);

            bool cooked = false;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                cooked |= cook.State == AntState.Cooking && cook.Interacting;
                return colony.MealsCooked == 1;
            }, 300f), "A cozinheira carrega a estação e cozinha.");
            Assert.IsTrue(cooked, "Foi ela que cozinhou ao lado da estação.");
        }

        /// <summary>Monta a cozinha pronta, com areia, água e nutriente, e uma cozinheira sem comuns (como o teste acima).</summary>
        AntColony KitchenWithCook(out Ant cook)
        {
            PixelGrid grid = MakeWorld();
            PaintRoom(grid, StorageKind.Kitchen, KitchenX);
            StockSandAndWater(grid);
            Assert.IsTrue(grid.SetNutrient(KitchenX + 10, Floor, true));
            RoomLiningTests.LineAllRooms(grid);
            ColonySettings settings = RoomFinishTests.WithoutRoomPenalty();
            typeof(ColonySettings).GetField("_initialAnts", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(settings, 0);
            var colony = new AntColony(grid, settings, Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, Floor + 1, 1);
            colony.Routing.SetEnabled(RouteTarget.Queen, false);
            colony.Routing.SetEnabled(RouteTarget.RichQueen, false);
            RestoreBuiltStove(colony);
            cook = colony.SpawnAt(AntRole.Cook, KitchenX - 2, Floor);
            return colony;
        }

        [Test]
        public void TheCookingCook_CountsInTheKitchenSection()
        {
            AntColony colony = KitchenWithCook(out Ant cook);
            var census = new ColonyCensus();
            bool counted = false;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                if (cook.State == AntState.Cooking || cook.State == AntState.TendingStove)
                {
                    colony.TakeCensus(census);
                    counted |= census.Sections[(int)WorkSection.Kitchen] == 1 && colony.WorkersIn(WorkSection.Kitchen) == 1;
                }
                return colony.MealsCooked == 1;
            }, 300f), "A cozinheira cozinha.");
            Assert.IsTrue(counted, "Carregando e cozinhando, ela aparece na seção Cozinha (painel, AGORA).");
        }

        [Test]
        public void WithTheKitchenSectionOff_TheCookDoesNotCook()
        {
            AntColony colony = KitchenWithCook(out _);
            colony.Work.SetEnabled(WorkSection.Kitchen, false);
            Assert.IsFalse(TickUntil(colony, () => colony.MealsCooked > 0, 120f), "Cozinha parada: ninguém carrega nem cozinha.");
        }

        [Test]
        public void StovesAndRichNutrients_GoThroughTheSave()
        {
            var settings = new TerrainSettings();
            var grid = new PixelGrid(settings.Width, settings.Height);
            TerrainLayout layout = TerrainGenerator.Generate(grid, settings, 11);
            var colony = new AntColony(grid, new ColonySettings(), layout, 11);
            Vector2Int nest = layout.Nest;
            int x = nest.x + 3, y = nest.y;
            grid.Set(x, y, CellMaterial.Empty);
            grid.Set(x + 1, y, CellMaterial.Empty);
            Assert.IsTrue(grid.PutNutrient(x, y, rich: true));
            Assert.IsTrue(grid.PutNutrient(x + 1, y, rich: false));
            colony.RestoreStoves(new[]
            {
                new AntColony.StoveRecord { X = 40, Y = 20, Stone = 3, BuildSand = 1, BuildWater = 1, Load = 1 | 4 },
            });

            GameSnapshot saved = GameSnapshot.Capture(grid, colony, new RainSimulation(new RainSettings(), 11),
                                                      new WaterSimulation(new WaterSettings(), grid, 11), 0, 11, 0.0);
            var stream = new MemoryStream();
            saved.Write(stream);
            stream.Position = 0;
            GameSnapshot loaded = GameSnapshot.Read(stream);
            Assert.GreaterOrEqual(GameSnapshot.CurrentVersion, 38, "As estações entram no save desde a versão 38.");

            var grid2 = new PixelGrid(settings.Width, settings.Height);
            TerrainGenerator.Generate(grid2, settings, 11);
            loaded.ApplyTo(grid2);
            var colony2 = new AntColony(grid2, new ColonySettings(), layout, 11);
            loaded.ApplyTo(colony2);

            Assert.IsTrue(grid2.IsRichNutrient(x, y), "O nutriente melhor continua melhor.");
            Assert.IsTrue(grid2.HasNutrient(x + 1, y));
            Assert.IsFalse(grid2.IsRichNutrient(x + 1, y));
            Assert.AreEqual(1, colony2.Stoves.Count);
            Stove s = colony2.Stoves[0];
            Assert.IsTrue(s.Built);
            Assert.IsTrue(s.Sand);
            Assert.IsFalse(s.Water);
            Assert.IsTrue(s.Nutrient);
            Assert.AreEqual(StoveNeed.Water, s.Need);
        }

        [Test]
        public void Grid_RichFlag_LeavesWithTheNutrient()
        {
            var grid = new PixelGrid(8, 8);
            Assert.IsTrue(grid.PutNutrient(2, 2, rich: true));
            Assert.AreEqual(1, grid.RichNutrientCount);
            Assert.IsTrue(grid.SetNutrient(2, 2, false));
            Assert.AreEqual(0, grid.RichNutrientCount);
            Assert.IsTrue(grid.PutNutrient(2, 2, rich: false));
            Assert.IsFalse(grid.IsRichNutrient(2, 2), "Nutriente posto depois na mesma célula é comum.");
            Assert.IsFalse(grid.PutNutrient(2, 2, rich: true), "A célula já tem nutriente.");
        }

        // ---------------------------------------------------------------- habilidades da cozinheira (REQ-119)

        [Test]
        public void CookNodes_SitInTheKitchenColumn_AndC0ComesAfterTheKitchen()
        {
            UpgradeDef c0 = UpgradeCatalog.Get("C0");
            Assert.AreEqual(QueenNode.C0, c0.QueenNode);
            Assert.AreEqual(3, c0.Tier);
            Assert.AreEqual(45, c0.BaseCost);
            Assert.AreEqual("CZ", c0.Requires[0].Id);
            Assert.AreEqual(UpgradeDomain.Cultivation, UpgradeCatalog.Get("CZ").Domain, "A câmara da sala fica no Cultivo.");
            foreach (string id in new[] { "C0", "CVL1", "CMX1", "CTP1", "CEC1", "VC" })
                Assert.AreEqual(UpgradeDomain.Kitchen, UpgradeCatalog.Get(id).Domain, id);
            Assert.IsNotNull(UpgradeCatalog.Find("CTP5"), "O tempero tem 5 etapas.");
            Assert.IsNull(UpgradeCatalog.Find("CEC4"), "A receita econômica tem 3 etapas.");
            Assert.AreEqual("CMX2", UpgradeCatalog.Get("CEC1").Requires[0].Id);
            Assert.AreEqual(2, UpgradeCatalog.Get("CEC1").Requires[0].Level, "CEC pede a 2ª etapa da colher completa.");
        }

        [Test]
        public void SkillLines_FeedTheKitchenEffects()
        {
            AntColony colony = MakeColony(MakeWorld());
            Assert.AreEqual(1f, colony.Effects.CookTime);
            Assert.AreEqual(0f, colony.Effects.DoubleMealChance);
            Buy(colony, "CVL", "CMX", "CTP", "CEC", "VC");
            UpgradeEffects e = colony.Effects;
            Assert.AreEqual(1.5f, e.CookSpeedRate, 1e-4f, "CVL: +5% por nível somado.");
            Assert.AreEqual(Mathf.Pow(0.9f, 5), e.CookTime, 1e-4f, "CMX: −5% por nível (−10% por etapa de 2 níveis).");
            Assert.AreEqual(0.4f, e.DoubleMealChance, 1e-4f, "CTP: +8 pontos por etapa.");
            Assert.AreEqual(0.3f, e.StoveKeepChance, 1e-4f, "CEC: +10 pontos por etapa.");
            Assert.AreEqual(1.5f, colony.RoleSpeedFactor(AntRole.Cook) / AntRoles.SpeedFactor(AntRole.Cook), 1e-3f);
            Assert.Less(e.EggCostFactor(AntRole.Cook), 1f, "VC barateia o ovo da cozinheira.");
        }

        [Test]
        public void NimbleSpoon_CMX_CooksFaster()
        {
            float Cook(bool spoon)
            {
                PixelGrid grid = MakeWorld();
                PaintRoom(grid, StorageKind.Kitchen, KitchenX);
                RoomLiningTests.LineAllRooms(grid);
                AntColony colony = MakeColony(grid);
                colony.Routing.SetEnabled(RouteTarget.Queen, false);
                colony.Routing.SetEnabled(RouteTarget.RichQueen, false); // REQ-149: o melhor tem lista própria
                if (spoon)
                    Buy(colony, "CMX");
                RestoreLoadedStove(colony);
                float t = 0f;
                Assert.IsTrue(TickUntil(colony, () =>
                {
                    if (colony.Stoves[0].Cooking)
                        t += Dt;
                    return colony.MealsCooked == 1;
                }, 200f));
                return t;
            }
            float slow = Cook(false), fast = Cook(true);
            Assert.AreEqual(Mathf.Pow(0.9f, 5), fast / slow, 0.03f, $"sem CMX {slow:0.0} s, com {fast:0.0} s");
        }

        [Test]
        public void SeasoningAndThriftyRecipe_TwoRichNutrients_AndTheStoveKeepsSandAndWater()
        {
            PixelGrid grid = MakeWorld();
            PaintRoom(grid, StorageKind.Kitchen, KitchenX);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);
            colony.Routing.SetEnabled(RouteTarget.Queen, false);
            colony.Routing.SetEnabled(RouteTarget.RichQueen, false); // REQ-149: o melhor tem lista própria
            RestoreLoadedStove(colony);
            // As linhas chegam a 40% e 30%; aqui as chances vão a 100% para o resultado não depender do sorteio.
            colony.Effects.DoubleMealChance = 1f;
            colony.Effects.StoveKeepChance = 1f;

            Assert.IsTrue(TickUntil(colony, () => colony.MealsCooked == 1, 200f));
            Assert.IsTrue(colony.Stoves[0].Sand && colony.Stoves[0].Water, "A receita econômica guardou a areia e a água.");
            Assert.AreEqual(StoveNeed.Nutrient, colony.Stoves[0].Need, "A estação já pede só o nutriente.");
            Assert.IsTrue(TickUntil(colony, () => grid.RichNutrientCount == 2, 20f), "O tempero rendeu 2 nutrientes melhores.");
        }

        [Test]
        public void CookStride_CVL_TheCookWalksFaster()
        {
            float Walk(bool stride)
            {
                PixelGrid grid = MakeWorld();
                PaintRoom(grid, StorageKind.Kitchen, KitchenX);
                RoomLiningTests.LineAllRooms(grid);
                ColonySettings settings = RoomFinishTests.WithoutRoomPenalty();
                typeof(ColonySettings).GetField("_initialAnts", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(settings, 0);
                var colony = new AntColony(grid, settings, Layout, seed: 5) { RaidsEnabled = false };
                colony.RestoreQueen(95, Floor + 1, 1);
                colony.Routing.SetEnabled(RouteTarget.Queen, false);
                colony.Routing.SetEnabled(RouteTarget.RichQueen, false); // REQ-149: o melhor tem lista própria
                if (stride)
                    Buy(colony, "CVL");
                RestoreLoadedStove(colony);
                Ant cook = colony.SpawnAt(AntRole.Cook, 85, Floor);
                // Passo curto (como WorkshopTests): com 0,1 s a formiga anda no máximo 1 célula por passo e a velocidade não aparece.
                float t = 0f;
                for (; t < 120f && !(cook.State == AntState.Cooking && cook.Interacting); t += 0.02f)
                    colony.Tick(0.02f);
                Assert.Less(t, 120f, "A cozinheira vai mexer a panela.");
                return t;
            }
            float slow = Walk(false), fast = Walk(true);
            Assert.AreEqual(1f / 1.5f, fast / slow, 0.1f, $"sem CVL {slow:0.0} s, com {fast:0.0} s");
        }

        [Test]
        public void TheCook_StirsOneStove_AndCooksTheLoadedOnesNearbyTogether()
        {
            PixelGrid grid = MakeWorld();
            PaintWideKitchen(grid);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColonyWithoutAnts(grid);
            int stoves = RestoreStoves(colony, 1 | 2 | 4);
            Assert.GreaterOrEqual(stoves, 3, "A cozinha larga tem lugar para 3 estações.");
            Ant cook = colony.SpawnAt(AntRole.Cook, KitchenX - 2, Floor);

            int most = 0;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                int cooking = 0;
                foreach (Stove s in colony.Stoves)
                    cooking += s.Cooking ? 1 : 0;
                most = Mathf.Max(most, cooking);
                return colony.MealsCooked >= 3;
            }, 300f), "A cozinheira cozinha as 3 panelas.");
            string mouths = string.Join(" ", System.Linq.Enumerable.Select(colony.Stoves, s => $"({s.MouthX},{s.MouthY})"));
            Assert.AreEqual(1 + AntColony.CookExtraStoves, most, $"Mexendo uma, ela cozinha as outras 2 perto juntas. Bocas: {mouths}");
            Assert.AreEqual(AntRole.Cook, cook.Role);
        }

        [Test]
        public void ACommonWorker_StillCooksOneStoveAtATime()
        {
            PixelGrid grid = MakeWorld();
            PaintWideKitchen(grid);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColonyWithoutAnts(grid);
            RestoreStoves(colony, 1 | 2 | 4);
            colony.SpawnAt(AntRole.Worker, KitchenX - 2, Floor);

            int most = 0;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                int cooking = 0;
                foreach (Stove s in colony.Stoves)
                    cooking += s.Cooking ? 1 : 0;
                most = Mathf.Max(most, cooking);
                return colony.MealsCooked >= 1;
            }, 300f));
            Assert.AreEqual(1, most, "A comum só cozinha a estação ao lado dela.");
        }

        [Test]
        public void TheCook_FetchesSeveralNutrients_AndLoadsOneStoveWithEach()
        {
            PixelGrid grid = MakeWorld();
            PaintWideKitchen(grid);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColonyWithoutAnts(grid);
            // Estações com areia e água, pedindo só o nutriente; três nutrientes juntos fora da cozinha.
            int stoves = RestoreStoves(colony, 1 | 2);
            Assert.GreaterOrEqual(stoves, 3);
            Assert.IsTrue(grid.SetNutrient(60, Floor, true));
            Assert.IsTrue(grid.SetNutrient(61, Floor, true));
            Assert.IsTrue(grid.SetNutrient(62, Floor, true));
            Ant cook = colony.SpawnAt(AntRole.Cook, 70, Floor);

            int most = 0;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                if (cook.State == AntState.TendingStove)
                    most = Mathf.Max(most, cook.NutrientLoad);
                int loaded = 0;
                foreach (Stove s in colony.Stoves)
                    loaded += s.Nutrient ? 1 : 0;
                return loaded >= 3;
            }, 300f), "Os três nutrientes vão para três estações.");
            // Pedido do desenvolvedor em 2026-12-09: a carga da cozinheira é uma por estação que ela trabalha (3).
            Assert.AreEqual(1 + AntColony.CookExtraStoves, most, "A cozinheira levou os três na mesma viagem.");
        }

        [Test]
        public void TheCook_TakesTheSecondNutrient_EvenWhenCommonWorkersAlreadyReservedTheOtherStoves()
        {
            // No Play Mode (2026-12-07) as comuns saem atrás dos mesmos nutrientes e reservam as outras estações antes de a
            // cozinheira chegar; a reserva de quem ainda não pegou nada não pode impedir a carga dupla dela.
            PixelGrid grid = MakeWorld();
            PaintWideKitchen(grid);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColonyWithoutAnts(grid);
            int stoves = RestoreStoves(colony, 1 | 2);
            Assert.GreaterOrEqual(stoves, 3);
            Assert.IsTrue(grid.SetNutrient(60, Floor, true));
            Assert.IsTrue(grid.SetNutrient(61, Floor, true));
            Ant cook = colony.SpawnAt(AntRole.Cook, 63, Floor);
            for (int i = 0; i < stoves; i++)
                colony.SpawnAt(AntRole.Worker, 80, Floor);

            int most = 0;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                if (cook.State == AntState.TendingStove)
                    most = Mathf.Max(most, cook.NutrientLoad);
                return grid.NutrientCount == 0 && cook.NutrientLoad == 0 && cook.State != AntState.TendingStove;
            }, 300f), "Os dois nutrientes saem do chão.");
            Assert.AreEqual(2, most, "A cozinheira chegou primeiro e levou os dois (só havia dois), com as comuns já a caminho.");
            int loaded = 0;
            foreach (Stove s in colony.Stoves)
                loaded += s.Nutrient ? 1 : 0;
            Assert.AreEqual(2, loaded, "Cada nutriente foi para uma estação; nenhum ficou no chão nem se perdeu.");
        }

        [Test]
        public void TheCook_CarriesSeveralSandsAndWaters_LoadsHerGroup_AndOnlyThenCooksAllTogether()
        {
            // Pedido do desenvolvedor em 2026-12-07: ela leva mais de uma areia e uma água por viagem, carrega todas as estações
            // que reservou e só então começa: as 3 cozinham juntas.
            AntColony colony = MakeEmptyStovesWithStock(out PixelGrid grid);
            Ant cook = colony.SpawnAt(AntRole.Cook, KitchenX - 2, Floor);

            int mostSand = 0, mostWater = 0, loadedAtStart = -1, most = 0;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                if (cook.State == AntState.TendingStove && cook.FarmItem == StoredItems.Sand)
                    mostSand = Mathf.Max(mostSand, cook.StoveLoad);
                if (cook.State == AntState.TendingStove && cook.FarmItem == StoredItems.Water)
                    mostWater = Mathf.Max(mostWater, cook.StoveLoad);
                int cooking = 0, loaded = 0;
                foreach (Stove s in colony.Stoves)
                {
                    cooking += s.Cooking ? 1 : 0;
                    loaded += s.Loaded ? 1 : 0;
                }
                if (cooking > 0 && loadedAtStart < 0)
                    loadedAtStart = loaded;
                most = Mathf.Max(most, cooking);
                return colony.MealsCooked >= 1;
            }, 600f), "A cozinheira carrega e cozinha.");
            // A carga dela é uma por estação que trabalha (3, pedido de 2026-12-09): leva uma para cada estação do grupo.
            Assert.AreEqual(1 + AntColony.CookExtraStoves, mostSand, "Levou uma areia por estação do grupo numa viagem.");
            Assert.AreEqual(1 + AntColony.CookExtraStoves, mostWater, "Levou uma água por estação do grupo numa viagem.");
            Assert.AreEqual(1 + AntColony.CookExtraStoves, loadedAtStart, "Só começou com as 3 estações do grupo carregadas.");
            Assert.AreEqual(1 + AntColony.CookExtraStoves, most, "As 3 cozinharam juntas.");
        }

        [Test]
        public void TheCooksGroup_IsLocked_CommonWorkersLoadOnlyTheOtherStoves()
        {
            AntColony colony = MakeEmptyStovesWithStock(out PixelGrid grid);
            Ant cook = colony.SpawnAt(AntRole.Cook, KitchenX - 2, Floor);
            for (int i = 0; i < 3; i++)
                colony.SpawnAt(AntRole.Worker, 80, Floor);
            var groupField = typeof(Ant).GetField("StoveGroup", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var group = (System.Collections.Generic.List<Stove>)groupField.GetValue(cook);

            var before = new System.Collections.Generic.Dictionary<Stove, int>();
            int lockedLoads = 0, groupSeen = 0;
            string wrong = null;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                groupSeen = Mathf.Max(groupSeen, group.Count);
                foreach (Stove s in colony.Stoves)
                {
                    int load = (s.Sand ? 1 : 0) + (s.Water ? 1 : 0) + (s.Nutrient ? 1 : 0);
                    before.TryGetValue(s, out int was);
                    before[s] = load;
                    if (load <= was || !group.Contains(s))
                        continue;
                    lockedLoads++;
                    // Quem pôs o item numa estação travada foi a cozinheira, ao lado da boca.
                    if (Mathf.Max(Mathf.Abs(cook.X - s.MouthX), Mathf.Abs(cook.Y - s.MouthY)) > 2)
                        wrong ??= $"estação ({s.MouthX},{s.MouthY}) carregada com a cozinheira em ({cook.X},{cook.Y})";
                }
                return colony.MealsCooked >= 1;
            }, 600f), "A cozinha produz.");
            Assert.AreEqual(1 + AntColony.CookExtraStoves, groupSeen, "Ela reservou 3 estações.");
            Assert.Greater(lockedLoads, 0);
            Assert.IsNull(wrong, wrong);
        }

        [Test]
        public void TheCarrier_TakesSeveralSandsWatersAndNutrients_AndLoadsOneStoveWithEach()
        {
            // Pedido do desenvolvedor em 2026-12-07: a carregadora leva os insumos às estações, quantos puder por viagem.
            AntColony colony = MakeEmptyStovesWithStock(out PixelGrid grid);
            Ant carrier = colony.SpawnAt(AntRole.Carrier, KitchenX - 2, Floor);

            int mostSand = 0, mostWater = 0, mostNutrient = 0;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                if (carrier.State == AntState.TendingStove && carrier.FarmItem == StoredItems.Sand)
                    mostSand = Mathf.Max(mostSand, carrier.StoveLoad);
                if (carrier.State == AntState.TendingStove && carrier.FarmItem == StoredItems.Water)
                    mostWater = Mathf.Max(mostWater, carrier.StoveLoad);
                if (carrier.State == AntState.TendingStove)
                    mostNutrient = Mathf.Max(mostNutrient, carrier.NutrientLoad);
                int loaded = 0;
                foreach (Stove s in colony.Stoves)
                    loaded += s.Loaded ? 1 : 0;
                return loaded >= 3;
            }, 600f), "A carregadora carrega 3 estações.");
            // Pega o primeiro e os iguais a até 2 células dele: das 3 enfileiradas, pelo menos 2 saem juntas.
            Assert.GreaterOrEqual(mostSand, 2, "Levou várias areias numa viagem.");
            Assert.GreaterOrEqual(mostWater, 2, "Levou várias águas numa viagem.");
            Assert.GreaterOrEqual(mostNutrient, 2, "Levou vários nutrientes numa viagem.");
        }

        [Test]
        public void TheCarriersLeftovers_GoBackToTheDepot()
        {
            // Se as estações deixam de pedir no caminho, a sobra volta ao depósito do tipo (ou fica no chão, sem vaga).
            AntColony colony = MakeEmptyStovesWithStock(out PixelGrid grid);
            Ant carrier = colony.SpawnAt(AntRole.Carrier, KitchenX - 2, Floor);
            Assert.IsTrue(TickUntil(colony, () => carrier.State == AntState.TendingStove && carrier.FarmItem == StoredItems.Sand &&
                                                  carrier.StoveLoad >= 2, 300f), "Saiu com várias areias.");
            // Outras formigas encheram as estações de areia enquanto ela andava.
            RestoreStoves(colony, 1);
            Assert.IsTrue(TickUntil(colony, () => carrier.CarriedCount == 0 && StoredIn(grid, StorageKind.Sand, StoredItems.Sand) == 3, 300f),
                "As areias da mão voltaram ao depósito de areia (as 3 estão nele de novo).");
        }

        [Test]
        public void TheCarriersLeftoverWater_IsDroppedWhenTheDepotIsFull()
        {
            AntColony colony = MakeEmptyStovesWithStock(out PixelGrid grid);
            Ant carrier = colony.SpawnAt(AntRole.Carrier, KitchenX - 2, Floor);
            Assert.IsTrue(TickUntil(colony, () => carrier.State == AntState.TendingStove && carrier.FarmItem == StoredItems.Water &&
                                                  carrier.StoveLoad >= 2, 300f), "Saiu com várias águas.");
            int carried = carrier.StoveLoad;
            // O depósito de água encheu e as estações já têm água.
            for (int x = 20; x <= 26; x++)
            for (int y = Floor; y <= Floor + 2; y++)
                if (grid.GetStored(x, y) == StoredItems.None)
                    grid.SetStored(x, y, StoredItems.Water);
            RestoreStoves(colony, 1 | 2);
            Assert.IsTrue(TickUntil(colony, () => carrier.State != AntState.TendingStove && carrier.WaterLoad == 0, 60f));
            int loose = 0;
            for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
                if (grid.GetStored(x, y) == StoredItems.Water && grid.GetStorageRoom(x, y) != StorageKind.Water)
                    loose++;
            // Uma pode ter entrado na estação no mesmo passo em que as outras encheram.
            Assert.IsTrue(loose > 0 && loose >= carried - 1, $"Sem vaga, a água ficou no chão perto dela ({loose} de {carried}).");
        }

        static int StoredIn(PixelGrid grid, StorageKind room, byte item)
        {
            int n = 0;
            for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
                if (grid.GetStored(x, y) == item && grid.GetStorageRoom(x, y) == room)
                    n++;
            return n;
        }

        /// <summary>
        /// Cozinha larga com estações prontas e vazias, 3 areias e 3 águas guardadas nos depósitos e 3 nutrientes no chão fora da
        /// cozinha.
        /// </summary>
        static AntColony MakeEmptyStovesWithStock(out PixelGrid grid)
        {
            grid = MakeWorld();
            PaintWideKitchen(grid);
            PaintRoom(grid, StorageKind.Sand, 12);
            PaintRoom(grid, StorageKind.Water, 20);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColonyWithoutAnts(grid);
            Assert.GreaterOrEqual(RestoreStoves(colony, 0), 3);
            // Duas no chão e uma em cima: as 3 ficam ao alcance de quem pega a primeira (TakeMoreReach).
            for (int i = 0; i < 3; i++)
            {
                int x = i < 2 ? i : 0, y = Floor + (i < 2 ? 0 : 1);
                Assert.IsTrue(grid.SetStored(13 + x, y, StoredItems.Sand));
                Assert.IsTrue(grid.SetStored(21 + x, y, StoredItems.Water));
                Assert.IsTrue(grid.SetNutrient(60 + i, Floor, true));
            }
            return colony;
        }

        /// <summary>Cozinha de 20 × 3 (60 células de vão: lugar para mais de uma estação).</summary>
        static void PaintWideKitchen(PixelGrid grid)
        {
            for (int x = KitchenX; x < KitchenX + 20; x++)
            for (int y = Floor; y <= Floor + 2; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Kitchen, true));
        }

        static AntColony MakeColonyWithoutAnts(PixelGrid grid)
        {
            ColonySettings settings = RoomFinishTests.WithoutRoomPenalty();
            typeof(ColonySettings).GetField("_initialAnts", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(settings, 0);
            var colony = new AntColony(grid, settings, Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, Floor + 1, 1);
            colony.Routing.SetEnabled(RouteTarget.Queen, false);
            colony.Routing.SetEnabled(RouteTarget.RichQueen, false);
            return colony;
        }

        /// <summary>Todos os lugares que o corte escolheu viram estações prontas com a carga <paramref name="load"/>.</summary>
        static int RestoreStoves(AntColony colony, byte load)
        {
            colony.Tick(Dt);
            var records = new System.Collections.Generic.List<AntColony.StoveRecord>();
            foreach (Stove site in colony.Stoves)
                records.Add(new AntColony.StoveRecord { X = site.MouthX, Y = site.MouthY, Stone = 3, BuildSand = 1, BuildWater = 1, Load = load });
            colony.RestoreStoves(records);
            colony.Tick(Dt);
            return colony.BuiltStoves;
        }

        static void Buy(AntColony colony, params string[] lines)
        {
            var ids = new System.Collections.Generic.List<string>();
            var levels = new System.Collections.Generic.List<int>();
            foreach (string line in lines)
            {
                if (UpgradeCatalog.Find(line) is UpgradeDef single) // galeria solta (o ovo, VC)
                {
                    ids.Add(single.Id);
                    levels.Add(single.Cap);
                    continue;
                }
                for (int k = 1; UpgradeCatalog.Find(line + k) is UpgradeDef def; k++)
                {
                    ids.Add(def.Id);
                    levels.Add(def.Cap);
                }
            }
            colony.RestoreGalleries(ids.ToArray(), levels.ToArray());
        }

        /// <summary>Estação pronta e já carregada (areia, água e nutriente), esperando alguém mexer.</summary>
        static void RestoreLoadedStove(AntColony colony)
        {
            colony.Tick(Dt);
            Assert.AreEqual(1, colony.Stoves.Count);
            Stove site = colony.Stoves[0];
            colony.RestoreStoves(new[]
            {
                new AntColony.StoveRecord { X = site.MouthX, Y = site.MouthY, Stone = 3, BuildSand = 1, BuildWater = 1, Load = 1 | 2 | 4 },
            });
            colony.Tick(Dt);
            Assert.IsTrue(colony.Stoves[0].Loaded);
        }

        // ---------------------------------------------------------------- mundo

        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        /// <summary>Túnel de 3 células a partir de <see cref="Floor"/>, com terra embaixo até a pedra em y 0 (como o WorkshopTests).</summary>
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
            for (int y = Floor; y <= Floor + 2; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 50; x <= 51; x++)
            for (int y = Floor + 3; y <= 20; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 88; x <= 98; x++)
            for (int y = Floor; y <= Floor + 2; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        static void PaintRoom(PixelGrid grid, StorageKind kind, int minX)
        {
            for (int x = minX; x <= minX + 6; x++)
            for (int y = Floor; y <= Floor + 2; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, kind, true));
        }

        static AntColony MakeColony(PixelGrid grid)
        {
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, Floor + 1, 1);
            return colony;
        }

        /// <summary>Estação pronta e vazia no lugar que o corte escolhe na cozinha de 7 × 3.</summary>
        static void RestoreBuiltStove(AntColony colony)
        {
            colony.Tick(Dt);
            Assert.AreEqual(1, colony.Stoves.Count);
            Stove site = colony.Stoves[0];
            colony.RestoreStoves(new[]
            {
                new AntColony.StoveRecord { X = site.MouthX, Y = site.MouthY, Stone = 3, BuildSand = 1, BuildWater = 1 },
            });
            colony.Tick(Dt);
            Assert.AreEqual(1, colony.BuiltStoves);
        }

        /// <summary>Areia e água guardadas nos depósitos delas (soltas, as operárias as levariam ao despejo antes da estação).</summary>
        static void StockSandAndWater(PixelGrid grid)
        {
            PaintRoom(grid, StorageKind.Sand, 12);
            PaintRoom(grid, StorageKind.Water, 20);
            Assert.IsTrue(grid.SetStored(13, Floor, StoredItems.Sand));
            Assert.IsTrue(grid.SetStored(21, Floor, StoredItems.Water));
        }

        static int RichIn(PixelGrid grid, StorageKind room)
        {
            int n = 0;
            for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
                if (grid.IsRichNutrient(x, y) && grid.GetStorageRoom(x, y) == room)
                    n++;
            return n;
        }

        static void TickFor(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }

        static bool TickUntil(AntColony colony, Func<bool> done, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                colony.Tick(Dt);
                if (done())
                    return true;
            }
            return false;
        }
    }
}
