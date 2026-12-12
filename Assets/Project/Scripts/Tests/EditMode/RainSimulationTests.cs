using Fabula.Incrementant.World;
using NUnit.Framework;

namespace Fabula.Incrementant.Tests
{
    public sealed class RainSimulationTests
    {
        const float Tick = 1f / 60f;

        /// <summary>Grade com piso de rocha em y = 0 e uma coluna de material em x = 2, de y = 1 até <paramref name="top"/>.</summary>
        static PixelGrid MakeColumnGrid(CellMaterial material, int top)
        {
            var grid = new PixelGrid(5, 30);
            for (int x = 0; x < grid.Width; x++)
                grid.Set(x, 0, CellMaterial.Rock);
            for (int y = 1; y <= top; y++)
                grid.Set(2, y, material);
            return grid;
        }

        /// <summary>As gotas caem em colunas sorteadas: os testes usam taxas altas e rodam até a coluna 2 receber o bastante.</summary>
        static RainSimulation Rain(Weather weather, RainSettings settings, int seed = 7) =>
            new RainSimulation(settings, seed) { Weather = weather };

        [Test]
        public void LightRain_WetsAndThenDissolvesSpoil()
        {
            PixelGrid grid = MakeColumnGrid(CellMaterial.Spoil, 3);
            var settings = new RainSettings { LightDropsPer100Columns = 2000f, LightHitsToDissolve = 3 };
            RainSimulation rain = Rain(Weather.LightRain, settings);

            bool sawWet = false;
            for (int i = 0; i < 600 && grid.Get(2, 1) != CellMaterial.Empty; i++)
            {
                rain.Step(grid, Tick);
                sawWet |= grid.GetWetness(2, 3) > 0 || grid.GetWetness(2, 2) > 0 || grid.GetWetness(2, 1) > 0;
            }

            Assert.IsTrue(sawWet, "A terra deveria ficar molhada antes de sumir.");
            Assert.AreEqual(CellMaterial.Empty, grid.Get(2, 1), "A coluna de terra despejada deveria se dissolver inteira.");
            Assert.AreEqual(3, rain.DissolvedCells);
            Assert.AreEqual(CellMaterial.Rock, grid.Get(2, 0), "A rocha não é afetada pela chuva leve.");
        }

        // Pedido do desenvolvedor em 2026-12-09: a gota que bate numa obra a danifica até desfazê-la, na chuva leve e na forte.
        [TestCase(Weather.LightRain)]
        [TestCase(Weather.HeavyRain)]
        public void Rain_DamagesBuiltBlock_ThenTurnsItLoose(Weather weather)
        {
            PixelGrid grid = MakeColumnGrid(CellMaterial.PackedSpoil, 1);
            Assert.IsTrue(grid.SetBuilt(2, 1, true));
            var settings = new RainSettings
            {
                LightDropsPer100Columns = 2000f, HeavyDropsPer100Columns = 2000f, HeavyWaterChance = 0f,
                LightBuiltDamagePerDrop = 0.25f, HeavyBuiltDamagePerDrop = 0.25f,
            };
            RainSimulation rain = Rain(weather, settings);

            bool sawDamage = false;
            for (int i = 0; i < 600 && grid.IsBuilt(2, 1); i++)
            {
                rain.Step(grid, Tick);
                sawDamage |= grid.GetDamage(2, 1) > 0f;
            }

            Assert.IsTrue(sawDamage, "A obra deveria mostrar dano antes de se desfazer.");
            Assert.IsFalse(grid.IsBuilt(2, 1), "A chuva deveria desfazer a obra.");
            Assert.AreEqual(CellMaterial.Spoil, grid.Get(2, 1), "A obra de terra volta a ser terra solta.");
            Assert.IsTrue(grid.IsRuin(2, 1), "A terra da obra desfeita fica marcada como ruína.");
            Assert.AreEqual(1, rain.WashedBuiltCells);
        }

        // Pedido do desenvolvedor em 2026-12-09: a terra de obra desfeita segue se desgastando (batida → areia → some).
        [Test]
        public void Rain_WearsRuinChain_PackedToSandToNothing()
        {
            PixelGrid grid = MakeColumnGrid(CellMaterial.PackedSpoil, 1);
            Assert.IsTrue(grid.SetRuin(2, 1, true));
            var settings = new RainSettings { HeavyDropsPer100Columns = 2000f, HeavyWaterChance = 0f, HeavyBuiltDamagePerDrop = 0.25f };
            RainSimulation rain = Rain(Weather.HeavyRain, settings);

            bool sawSand = false;
            for (int i = 0; i < 1200 && grid.Get(2, 1) != CellMaterial.Empty; i++)
            {
                rain.Step(grid, Tick);
                if (grid.Get(2, 1) == CellMaterial.Sand)
                {
                    sawSand = true;
                    Assert.IsTrue(grid.IsRuin(2, 1), "A areia que sobra continua ruína.");
                }
            }

            Assert.IsTrue(sawSand, "A terra batida de ruína deveria virar areia antes de sumir.");
            Assert.AreEqual(CellMaterial.Empty, grid.Get(2, 1), "A areia de ruína deveria sumir com a chuva.");
            Assert.AreEqual(1, rain.WashedRuinCells);
        }

        // REQ-177 (2026-12-10): o resto que a formiga despeja (marcado como ruína) se desgasta pedra solta → terra → areia → some.
        [Test]
        public void LightRain_WearsDumpedRemains_RockToDirtToSandToNothing()
        {
            PixelGrid grid = MakeColumnGrid(CellMaterial.LooseRock, 1);
            Assert.IsTrue(grid.SetRuin(2, 1, true));
            var settings = new RainSettings { LightDropsPer100Columns = 2000f, LightBuiltDamagePerDrop = 0.25f };
            RainSimulation rain = Rain(Weather.LightRain, settings);

            bool sawSpoil = false, sawSand = false;
            for (int i = 0; i < 2400 && grid.Get(2, 1) != CellMaterial.Empty; i++)
            {
                rain.Step(grid, Tick);
                CellMaterial material = grid.Get(2, 1);
                sawSpoil |= material == CellMaterial.Spoil;
                Assert.IsFalse(sawSpoil && material == CellMaterial.LooseRock, "A terra não volta a ser pedra.");
                if (material == CellMaterial.Sand)
                {
                    Assert.IsTrue(sawSpoil, "A pedra vira terra antes de virar areia.");
                    sawSand = true;
                }
                if (material != CellMaterial.Empty)
                    Assert.IsTrue(grid.IsRuin(2, 1), "Cada degrau continua ruína.");
            }

            Assert.IsTrue(sawSand, "A terra deveria virar areia antes de sumir.");
            Assert.AreEqual(CellMaterial.Empty, grid.Get(2, 1));
            Assert.AreEqual(1, rain.WashedRuinCells);
            Assert.AreEqual(0, rain.DissolvedCells, "A terra despejada não se dissolve direto: passa pela areia.");
        }

        [Test]
        public void HeavyRain_WearsDumpedSpoilInsteadOfPackingIt()
        {
            PixelGrid grid = MakeColumnGrid(CellMaterial.Spoil, 2);
            Assert.IsTrue(grid.SetRuin(2, 1, true));
            Assert.IsTrue(grid.SetRuin(2, 2, true));
            var settings = new RainSettings { HeavyDropsPer100Columns = 2000f, HeavyWaterChance = 0f, HeavyBuiltDamagePerDrop = 0.25f };
            RainSimulation rain = Rain(Weather.HeavyRain, settings);

            for (int i = 0; i < 2400 && grid.Get(2, 1) != CellMaterial.Empty; i++)
            {
                rain.Step(grid, Tick);
                Assert.AreNotEqual(CellMaterial.PackedSpoil, grid.Get(2, 1), "A tempestade não compacta o resto despejado.");
                Assert.AreNotEqual(CellMaterial.PackedSpoil, grid.Get(2, 2));
            }

            Assert.AreEqual(CellMaterial.Empty, grid.Get(2, 1), "A coluna despejada deveria sumir inteira.");
            Assert.AreEqual(0, rain.PackedCells);
            Assert.AreEqual(2, rain.WashedRuinCells);
        }

        [Test]
        public void Rain_DoesNotWearNaturalPackedOrSand()
        {
            PixelGrid grid = MakeColumnGrid(CellMaterial.PackedSand, 1);
            grid.Set(1, 1, CellMaterial.PackedSpoil);
            var settings = new RainSettings
            {
                LightDropsPer100Columns = 2000f, HeavyDropsPer100Columns = 2000f, HeavyWaterChance = 0f,
                LightBuiltDamagePerDrop = 0.25f, HeavyBuiltDamagePerDrop = 0.25f,
            };
            RainSimulation rain = Rain(Weather.HeavyRain, settings);
            for (int i = 0; i < 300; i++)
                rain.Step(grid, Tick);
            rain.Weather = Weather.LightRain;
            for (int i = 0; i < 300; i++)
                rain.Step(grid, Tick);

            Assert.AreEqual(CellMaterial.PackedSand, grid.Get(2, 1));
            Assert.AreEqual(CellMaterial.PackedSpoil, grid.Get(1, 1));
            Assert.AreEqual(0f, grid.GetDamage(2, 1));
        }

        [Test]
        public void DestroyedBuiltBlock_BecomesRuin_AndRuinFollowsFallingGrain()
        {
            var grid = new PixelGrid(3, 6);
            for (int x = 0; x < grid.Width; x++)
                grid.Set(x, 0, CellMaterial.Rock);
            grid.Set(1, 3, CellMaterial.Spoil);
            Assert.IsTrue(grid.SetRuin(1, 3, true));
            var sim = new GranularSimulation();
            for (int i = 0; i < 20; i++)
                sim.Step(grid);
            Assert.AreEqual(CellMaterial.Spoil, grid.Get(1, 1), "O grão deveria cair até o piso.");
            Assert.IsTrue(grid.IsRuin(1, 1), "A marca de ruína segue o grão.");
            Assert.IsFalse(grid.IsRuin(1, 3));
        }

        [Test]
        public void Rain_DoesNotDamageFortifiedBuiltBlock()
        {
            PixelGrid grid = MakeColumnGrid(CellMaterial.PackedSpoil, 1);
            Assert.IsTrue(grid.SetBuilt(2, 1, true));
            grid.SetFortify(2, 1, 1);
            Assume.That(grid.GetFortify(2, 1), Is.Not.EqualTo(0));
            var settings = new RainSettings { HeavyDropsPer100Columns = 2000f, HeavyWaterChance = 0f, HeavyBuiltDamagePerDrop = 0.25f };
            RainSimulation rain = Rain(Weather.HeavyRain, settings);

            for (int i = 0; i < 300; i++)
                rain.Step(grid, Tick);

            Assert.IsTrue(grid.IsBuilt(2, 1));
            Assert.AreEqual(0f, grid.GetDamage(2, 1));
        }

        [Test]
        public void LightRain_DoesNotAffectNaturalDirtOrSand()
        {
            PixelGrid grid = MakeColumnGrid(CellMaterial.Dirt, 2);
            grid.Set(1, 1, CellMaterial.Sand);
            RainSimulation rain = Rain(Weather.LightRain, new RainSettings { LightDropsPer100Columns = 2000f });

            for (int i = 0; i < 300; i++)
                rain.Step(grid, Tick);

            Assert.AreEqual(CellMaterial.Dirt, grid.Get(2, 2));
            Assert.AreEqual(CellMaterial.Sand, grid.Get(1, 1));
            Assert.AreEqual(0, grid.WetCount);
        }

        [Test]
        public void HeavyRain_PacksGranularCellsSoTheyStopFalling()
        {
            PixelGrid grid = MakeColumnGrid(CellMaterial.Spoil, 4);
            RainSimulation rain = Rain(Weather.HeavyRain, new RainSettings { HeavyDropsPer100Columns = 2000f, HeavySoakDepth = 2 });

            for (int i = 0; i < 300 && grid.Get(2, 4) == CellMaterial.Spoil; i++)
                rain.Step(grid, Tick);

            Assert.AreEqual(CellMaterial.PackedSpoil, grid.Get(2, 4));
            Assert.AreEqual(CellMaterial.PackedSpoil, grid.Get(2, 3), "A gota encharca até HeavySoakDepth células.");
            Assert.AreEqual(CellMaterial.Spoil, grid.Get(2, 2), "Abaixo da crosta continua solto.");

            // A crosta compactada não cai: abre um vão embaixo dela e roda a física granular.
            grid.Set(2, 1, CellMaterial.Empty);
            grid.Set(2, 2, CellMaterial.Empty);
            var sim = new GranularSimulation();
            for (int i = 0; i < 10; i++)
                sim.Step(grid);
            Assert.AreEqual(CellMaterial.PackedSpoil, grid.Get(2, 4));
            Assert.AreEqual(CellMaterial.PackedSpoil, grid.Get(2, 3));
        }

        [Test]
        public void PackedMaterials_AreDiggableAndLoosenWhenDumped()
        {
            Assert.IsTrue(CellMaterials.IsDiggable(CellMaterial.PackedSpoil));
            Assert.IsTrue(CellMaterials.IsDiggable(CellMaterial.PackedSand));
            Assert.IsFalse(CellMaterials.IsGranular(CellMaterial.PackedSpoil));
            Assert.IsFalse(CellMaterials.IsGranular(CellMaterial.PackedSand));
            Assert.AreEqual(CellMaterial.Spoil, CellMaterials.ToDumped(CellMaterial.PackedSpoil));
            Assert.AreEqual(CellMaterial.Sand, CellMaterials.ToDumped(CellMaterial.PackedSand));
        }

        [Test]
        public void Wetness_FollowsFallingGrainAndDriesWhenRainStops()
        {
            var grid = new PixelGrid(5, 10);
            for (int x = 0; x < grid.Width; x++)
                grid.Set(x, 0, CellMaterial.Rock);
            grid.Set(2, 6, CellMaterial.Spoil);
            grid.SetWetness(2, 6, 2);

            var sim = new GranularSimulation();
            for (int i = 0; i < 10; i++)
                sim.Step(grid);
            Assert.AreEqual(CellMaterial.Spoil, grid.Get(2, 1));
            Assert.AreEqual(2, grid.GetWetness(2, 1), "A umidade cai junto com o grão.");
            Assert.AreEqual(1, grid.WetCount);

            RainSimulation rain = Rain(Weather.Clear, new RainSettings { DrySeconds = 0.5f });
            for (int i = 0; i < 70; i++)
                rain.Step(grid, Tick);
            Assert.AreEqual(0, grid.GetWetness(2, 1));
            Assert.AreEqual(0, grid.WetCount);
        }

        [Test]
        public void DropsStopAtTheFirstSolidCellAndDoNotPassThroughIt()
        {
            PixelGrid grid = MakeColumnGrid(CellMaterial.Rock, 1);
            for (int x = 0; x < grid.Width; x++)
                grid.Set(x, 10, CellMaterial.Dirt); // teto
            grid.Set(2, 5, CellMaterial.Spoil);    // embaixo do teto: não pode ser atingido
            RainSimulation rain = Rain(Weather.LightRain, new RainSettings { LightDropsPer100Columns = 2000f, LightHitsToDissolve = 1 });

            for (int i = 0; i < 300; i++)
                rain.Step(grid, Tick);

            Assert.AreEqual(CellMaterial.Spoil, grid.Get(2, 5));
            foreach (RainDrop drop in rain.Drops)
                Assert.Greater(drop.Y, 10);
        }

        /// <summary>Chuva sorteada com a chance dada, sempre tempestade (o sorteio do tipo tem teste próprio).</summary>
        static RainSettings StormSettings(float chance) => new RainSettings
        {
            RainChance = chance, StormBagSize = 1, StormMinIntervalMinutes = 1f, StormMaxIntervalMinutes = 10f, StormDurationMinutes = 1f,
            HeavyDropsPer100Columns = 0f,
        };

        [Test]
        public void Storm_StartsAfterOneToTenMinutes_LastsOneMinute_ThenClears()
        {
            var grid = new PixelGrid(5, 30);
            RainSimulation rain = Rain(Weather.Clear, StormSettings(1f));
            rain.Step(grid, Tick);
            Assert.That(rain.SecondsToStormRoll, Is.InRange(59f, 600f), "O primeiro período sorteado fica entre 1 e 10 minutos.");

            float elapsed = 0f;
            while (rain.Weather == Weather.Clear && elapsed < 601f)
            {
                rain.Step(grid, 1f);
                elapsed += 1f;
            }
            Assert.AreEqual(Weather.HeavyRain, rain.Weather);
            Assert.That(elapsed, Is.InRange(59f, 601f));
            Assert.IsTrue(rain.StormActive);

            float duration = 0f;
            while (rain.Weather == Weather.HeavyRain && duration < 120f)
            {
                rain.Step(grid, 1f);
                duration += 1f;
            }
            Assert.AreEqual(Weather.Clear, rain.Weather);
            Assert.That(duration, Is.InRange(59f, 62f), "A tempestade dura 1 minuto de jogo.");
            Assert.IsFalse(rain.StormActive);
        }

        /// <summary>Tira a próxima chuva automática e espera ela acabar; devolve o tipo dela.</summary>
        static Weather NextRain(RainSimulation rain, PixelGrid grid)
        {
            for (int i = 0; i < 1201 && rain.Weather == Weather.Clear; i++)
                rain.Step(grid, 1f);
            Weather kind = rain.Weather;
            Assert.AreNotEqual(Weather.Clear, kind, "Com 100% de chance, todo sorteio chove.");
            Assert.IsTrue(rain.StormActive, "A chuva leve sorteada também tem duração.");
            for (int i = 0; i < 62; i++)
                rain.Step(grid, 1f);
            Assert.AreEqual(Weather.Clear, kind == Weather.Clear ? kind : rain.Weather, "Leve ou forte, a chuva sorteada acaba em 1 minuto.");
            return kind;
        }

        static RainSettings BagSettings()
        {
            RainSettings settings = StormSettings(1f);
            settings.StormBagSize = 4;
            settings.LightDropsPer100Columns = 0f;
            return settings;
        }

        [Test]
        public void Bag_EachFourRainsHaveExactlyOneStorm_InRandomPosition()
        {
            var grid = new PixelGrid(5, 30);
            var positions = new int[4];
            for (int seed = 1; seed <= 20; seed++)
            {
                var rain = new RainSimulation(BagSettings(), seed);
                for (int bag = 0; bag < 5; bag++)
                {
                    int storms = 0;
                    for (int i = 0; i < 4; i++)
                    {
                        if (NextRain(rain, grid) == Weather.HeavyRain)
                        {
                            storms++;
                            positions[i]++;
                        }
                    }
                    Assert.AreEqual(1, storms, $"Semente {seed}, cesta {bag}: uma tempestade a cada 4 chuvas.");
                }
            }
            foreach (int count in positions)
                Assert.Greater(count, 10, "A tempestade sai em qualquer posição da cesta.");
        }

        [Test]
        public void Bag_RestoredFromSave_KeepsTheStormOutUntilTheBagEmpties()
        {
            var grid = new PixelGrid(5, 30);
            for (int seed = 1; seed <= 10; seed++)
            {
                var rain = new RainSimulation(BagSettings(), seed);
                rain.RestoreStormBag(1, true);
                Assert.AreEqual(Weather.LightRain, NextRain(rain, grid));
                Assert.AreEqual(Weather.LightRain, NextRain(rain, grid));
                Assert.AreEqual(Weather.LightRain, NextRain(rain, grid));
                Assert.AreEqual(0, rain.StormBagDrawn, "Vazia, a cesta é refeita.");

                var last = new RainSimulation(BagSettings(), seed);
                last.RestoreStormBag(3, false);
                Assert.AreEqual(Weather.HeavyRain, NextRain(last, grid), "A última chuva da cesta sem tempestade é a tempestade.");
            }
        }

        [Test]
        public void Storm_ChanceZeroNeverRains_AndSpeedDoesNotShortenIt()
        {
            var grid = new PixelGrid(5, 30);
            RainSimulation never = Rain(Weather.Clear, StormSettings(0f));
            for (int i = 0; i < 3000; i++)
                never.Step(grid, 1f);
            Assert.AreEqual(Weather.Clear, never.Weather);

            // A 8x cada passo vale 8 segundos simulados, mas só 1 de jogo: o período não encurta.
            RainSimulation fast = Rain(Weather.Clear, StormSettings(1f));
            fast.StartStorm();
            for (int i = 0; i < 30; i++)
                fast.Step(grid, 1f, 8f);
            Assert.AreEqual(Weather.HeavyRain, fast.Weather, "30 s simulados a 8x são menos de 4 s de jogo.");
        }

        [Test]
        public void Storm_ManualWeatherCancelsIt_AndRestoreKeepsIt()
        {
            var grid = new PixelGrid(5, 30);
            RainSimulation rain = Rain(Weather.Clear, StormSettings(1f));
            rain.StartStorm();
            rain.Weather = Weather.Clear;
            Assert.IsFalse(rain.StormActive);

            var restored = Rain(Weather.Clear, StormSettings(1f));
            restored.Weather = Weather.HeavyRain;
            restored.RestoreStorm(300f, 20f);
            Assert.IsTrue(restored.StormActive);
            for (int i = 0; i < 21; i++)
                restored.Step(grid, 1f);
            Assert.AreEqual(Weather.Clear, restored.Weather);
        }
    }
}
