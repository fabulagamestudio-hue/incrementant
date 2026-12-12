using System.IO;
using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// REQ-104 (regras do desenvolvedor em 2026-12-03): o pincel Fortificar marca paredes com o material escolhido, qualquer
    /// formiga ociosa encaixa esse material (terra, pedra ou barra) e a marca some, melhorando ou piorando a parede; a água
    /// amolece a terra batida mais devagar e não amolece pedra nem barra, e cavar a parede devolve o material.
    /// </summary>
    public sealed class FortifyTests
    {
        const float WaterTick = 1f / 60f;
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        // ---------------------------------------------------------------- água

        /// <summary>Caixa de pedra toda "dentro do formigueiro" com uma gota em (3, 1) entre pedra e a parede de terra (4, 1).</summary>
        static PixelGrid MakeWetWall()
        {
            var grid = new PixelGrid(8, 8);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, 7);
            }
            for (int y = 1; y < grid.Height; y++)
            {
                grid.Set(0, y, CellMaterial.Rock);
                grid.Set(grid.Width - 1, y, CellMaterial.Rock);
            }
            grid.Set(2, 1, CellMaterial.Rock);
            grid.Set(3, 2, CellMaterial.Rock);
            grid.SetWater(3, 1, true);
            grid.Set(4, 1, CellMaterial.Dirt);
            return grid;
        }

        static WaterSimulation Water(PixelGrid grid, int infiltration = 0) =>
            new WaterSimulation(new WaterSettings
            {
                InfiltrationReach = infiltration, EvaporationSeconds = 0f, ErosionSeconds = 1f, CheckInterval = 0.25f,
                FortifiedEarthErosionFactor = 3f,
            }, grid, 1);

        static void RunWater(WaterSimulation water, PixelGrid grid, float seconds)
        {
            for (float t = 0f; t < seconds; t += WaterTick)
                water.Step(grid, WaterTick);
        }

        [Test]
        public void FortifyBrush_OnlyAcceptsEarthWallsTouchingAnOpenCell()
        {
            var grid = new PixelGrid(8, 8);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.SetSurfaceY(x, 6);
                for (int y = 0; y < grid.Height; y++)
                    grid.Set(x, y, CellMaterial.Dirt);
            }
            grid.Set(3, 3, CellMaterial.Empty);
            grid.Set(4, 3, CellMaterial.Empty);
            grid.Set(2, 3, CellMaterial.Rock);

            const byte earth = Fortification.Earth;
            Assert.IsTrue(grid.CanPaintFortify(3, 2, earth), "Chão do túnel.");
            Assert.IsTrue(grid.CanPaintFortify(5, 4, earth), "Parede na diagonal do túnel.");
            Assert.IsFalse(grid.CanPaintFortify(3, 3, earth), "Fundo do túnel (célula aberta).");
            Assert.IsFalse(grid.CanPaintFortify(6, 1, earth), "Terra fechada, longe de qualquer túnel.");
            Assert.IsFalse(grid.CanPaintFortify(2, 3, earth), "Pedra não se fortifica.");
            grid.Set(5, 7, CellMaterial.Empty);
            Assert.IsFalse(grid.CanPaintFortify(4, 7, earth), "Acima da superfície, mesmo encostada no ar.");
            Assert.IsTrue(grid.CanPaintFortify(4, 6, earth), "Superfície encostada no ar.");

            // Parede que já tem o material do pincel não recebe a marca; outro material, melhor ou pior, sim.
            Assert.IsTrue(grid.SetFortify(3, 2, Fortification.Stone));
            Assert.IsFalse(grid.CanPaintFortify(3, 2, Fortification.Stone), "Já é de pedra.");
            Assert.IsTrue(grid.CanPaintFortify(3, 2, earth), "Piorar para terra batida vale.");
            Assert.IsTrue(grid.CanPaintFortify(3, 2, Fortification.GoldBar), "Melhorar para ouro vale.");
            Assert.IsFalse(grid.CanPaintFortify(3, 2, 0), "Valor fora da tabela.");
        }

        [Test]
        public void EachFortifyBrush_MarksItsMaterial_AndUnlocksWithItsStage()
        {
            PixelGrid grid = MakeCorridor();
            AntColony colony = MakeColony(grid, "FT");
            int first = AntFarmGame.FortifyBrushIndex;
            byte[] expected = { Fortification.Earth, Fortification.Stone, Fortification.CopperBar, Fortification.IronBar, Fortification.GoldBar };
            for (int k = 0; k < expected.Length; k++)
            {
                Assert.IsTrue(AntFarmGame.IsFortifyBrush(first + k));
                Assert.AreEqual(expected[k], AntFarmGame.FortifyValueOf(first + k));
            }
            Assert.IsFalse(AntFarmGame.IsFortifyBrush(first - 1), "Reparar não é pincel de fortificar.");
            Assert.IsFalse(AntFarmGame.IsFortifyBrush(first + expected.Length), "São cinco pincéis de fortificar, seguidos (a Escola vem depois).");

            Assert.IsTrue(AntFarmGame.BrushUnlocked(colony, first), "FT libera a terra batida.");
            Assert.IsFalse(AntFarmGame.BrushUnlocked(colony, first + 1), "Pedra só com FP.");
            colony.RestoreGalleries(new[] { "FT", "ER", "FP" }, new[] { 1, 1, 1 });
            Assert.IsTrue(AntFarmGame.BrushUnlocked(colony, first + 1));
            Assert.IsFalse(AntFarmGame.BrushUnlocked(colony, first + 4), "Placas só com FM.");
            colony.RestoreGalleries(new[] { "FT", "ER", "FP", "FU", "FM" }, new[] { 1, 1, 1, 1, 1 });
            for (int k = 2; k < expected.Length; k++)
                Assert.IsTrue(AntFarmGame.BrushUnlocked(colony, first + k), "FM libera as três placas.");
        }

        [Test]
        public void EarthFortifiedWall_TakesThreeTimesAsLongToSoften()
        {
            PixelGrid grid = MakeWetWall();
            Assert.IsTrue(grid.SetFortify(4, 1, Fortification.Earth));
            WaterSimulation water = Water(grid);

            RunWater(water, grid, 2f);
            Assert.AreEqual(CellMaterial.Dirt, grid.Get(4, 1), "Sem fortificação ela já teria amolecido (1 s).");
            RunWater(water, grid, 1.6f);
            Assert.AreEqual(CellMaterial.Mud, grid.Get(4, 1), "Com o triplo do tempo a terra batida amolece.");
            Assert.AreEqual(0, grid.GetFortify(4, 1), "A fortificação some com o material.");
            Assert.AreEqual(0, grid.FortifiedCount);
        }

        [Test]
        public void StoneAndBarFortifiedWalls_NeverSoften()
        {
            foreach (byte value in new[] { Fortification.Stone, Fortification.IronBar })
            {
                PixelGrid grid = MakeWetWall();
                Assert.IsTrue(grid.SetFortify(4, 1, value));
                WaterSimulation water = Water(grid);
                RunWater(water, grid, 10f);
                Assert.AreEqual(CellMaterial.Dirt, grid.Get(4, 1), $"Parede com {value} não amolece.");
                Assert.AreEqual(value, grid.GetFortify(4, 1));
                Assert.AreEqual(1, grid.WaterCount, "Como a pedra, ela também não absorve a água.");
            }
        }

        [Test]
        public void Infiltration_SkipsFortifiedWalls()
        {
            PixelGrid grid = MakeWetWall();
            grid.Set(5, 4, CellMaterial.Dirt);
            Assert.IsTrue(grid.SetFortify(5, 4, Fortification.Earth));
            WaterSimulation water = Water(grid, infiltration: 5);

            RunWater(water, grid, 1.5f);
            Assert.AreEqual(CellMaterial.Mud, grid.Get(4, 1), "A parede comum encostada na água amolece.");
            Assert.AreEqual(CellMaterial.Dirt, grid.Get(5, 4), "A infiltração não alcança a parede fortificada.");
        }

        // ---------------------------------------------------------------- grade

        [Test]
        public void DiggingFortifiedWall_LeavesTheMaterialAsLooseItem()
        {
            var grid = new PixelGrid(6, 6);
            grid.Set(2, 2, CellMaterial.Dirt);
            grid.Set(3, 2, CellMaterial.Dirt);
            grid.Set(4, 2, CellMaterial.Dirt);
            Assert.IsTrue(grid.SetFortify(2, 2, Fortification.Stone));
            Assert.IsTrue(grid.SetFortify(3, 2, Fortification.GoldBar));
            Assert.IsTrue(grid.SetFortify(4, 2, Fortification.Earth));
            Assert.AreEqual(3, grid.FortifiedCount);

            grid.Set(2, 2, CellMaterial.Empty);
            grid.Set(3, 2, CellMaterial.Empty);
            grid.Set(4, 2, CellMaterial.Mud);

            Assert.AreEqual(StoredItems.Of(CellMaterial.Rock), grid.GetStored(2, 2), "A pedra volta.");
            Assert.AreEqual(StoredItems.Of(CellMaterial.GoldBar), grid.GetStored(3, 2), "A barra de ouro volta.");
            Assert.AreEqual(StoredItems.None, grid.GetStored(4, 2), "Virar lama não é cavar: a terra batida só se perde.");
            Assert.AreEqual(0, grid.FortifiedCount);
            Assert.IsFalse(grid.SetFortify(2, 2, Fortification.Earth), "Célula vazia não guarda fortificação.");
        }

        [Test]
        public void CarriedMaterial_MapsToTheRightStage()
        {
            Assert.AreEqual(1, Fortification.TierOfCarried(CellMaterial.Dirt));
            Assert.AreEqual(1, Fortification.TierOfCarried(CellMaterial.Spoil));
            Assert.AreEqual(2, Fortification.TierOfCarried(CellMaterial.Rock));
            Assert.AreEqual(3, Fortification.TierOfCarried(CellMaterial.CopperBar));
            Assert.AreEqual(0, Fortification.TierOfCarried(CellMaterial.Sand));
            Assert.AreEqual(0, Fortification.TierOfCarried(CellMaterial.CopperOre), "Minério bruto não serve: a etapa 3 é a barra.");
            Assert.AreEqual(Fortification.IronBar, Fortification.ValueOf(CellMaterial.IronBar));
            Assert.AreEqual(CellMaterial.IronBar, Fortification.ItemOf(Fortification.IronBar));
        }

        // ---------------------------------------------------------------- formigas

        /// <summary>Solo de terra até y = 20 com um corredor de x 10 a 100 (y 1 a 3) e a sala da rainha em x 88..98.</summary>
        static PixelGrid MakeCorridor()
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
            for (int x = 88; x <= 98; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        static AntColony MakeColony(PixelGrid grid, params string[] owned)
        {
            var colony = new AntColony(grid, new ColonySettings(), Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, 2, 1);
            if (owned.Length > 0)
            {
                var levels = new int[owned.Length];
                for (int i = 0; i < levels.Length; i++)
                    levels[i] = 1;
                colony.RestoreGalleries(owned, levels);
            }
            return colony;
        }

        static bool TickUntil(AntColony colony, System.Func<bool> condition, float maxSeconds)
        {
            for (float t = 0f; t < maxSeconds; t += Dt)
            {
                colony.Tick(Dt);
                if (condition())
                    return true;
            }
            return condition();
        }

        [Test]
        public void FortifyMark_AntBringsLooseSoilAndPacksTheWall()
        {
            PixelGrid grid = MakeCorridor();
            Assert.IsTrue(grid.SetFortifyTarget(60, 4, Fortification.Earth), "Teto do corredor marcado.");
            Assert.IsTrue(grid.SetStored(40, 1, StoredItems.Of(CellMaterial.Dirt)), "Terra solta no corredor.");
            AntColony colony = MakeColony(grid, "FT");
            Assert.AreEqual(1, colony.Effects.FortifyTier);
            colony.Spawn(AntRole.Worker);

            Assert.IsTrue(TickUntil(colony, () => grid.GetFortify(60, 4) != 0, 60f), "A formiga leva a terra e fortifica a parede.");
            Assert.AreEqual(Fortification.Earth, grid.GetFortify(60, 4));
            Assert.AreEqual(CellMaterial.Dirt, grid.Get(60, 4), "A parede continua de terra (só ganha a fortificação).");
            Assert.AreEqual(StoredItems.None, grid.GetStored(40, 1), "A terra foi gasta.");
            Assert.AreEqual(1, colony.FortifiedWalls);
            Assert.IsFalse(grid.IsFortifyMarked(60, 4), "Pedido atendido: a marca some.");
        }

        /// <summary>
        /// REQ-106 (save do desenvolvedor em 2026-12-03): sem terra guardada nem solta e sem marca de cavar, ninguém levava terra
        /// às paredes. A terra cavada da pilha de fora serve à etapa 1.
        /// </summary>
        [Test]
        public void FortifyMark_WithoutStoredSoil_AntTakesItFromTheOutsidePile()
        {
            PixelGrid grid = MakeCorridor();
            // Poço do corredor até a superfície e a pilha de terra despejada do lado de fora.
            for (int y = 4; y <= 20; y++)
                grid.Set(12, y, CellMaterial.Empty);
            for (int x = 20; x <= 24; x++)
            for (int y = 21; y <= 22; y++)
                grid.Set(x, y, CellMaterial.Spoil);
            Assert.IsTrue(grid.SetFortifyTarget(60, 4, Fortification.Earth), "Teto do corredor marcado.");
            AntColony colony = MakeColony(grid, "FT");
            colony.Spawn(AntRole.Worker);

            Assert.IsTrue(TickUntil(colony, () => grid.GetFortify(60, 4) != 0, 120f), "A formiga busca terra na pilha de fora e fortifica a parede.");
            Assert.AreEqual(Fortification.Earth, grid.GetFortify(60, 4));
        }

        /// <summary>
        /// Save do desenvolvedor em 2026-12-03: com paredes marcadas e marcas de cavar ao mesmo tempo, a divisão do trabalho
        /// contava a própria formiga na seção dela; a seção parecia mais cheia, ela trocava, e no passo seguinte trocava de
        /// volta. As formigas ficavam num vai e vem entre a pilha (fortificar) e a marca de cavar, sem fazer nenhum dos dois.
        /// </summary>
        [Test]
        public void FortifyAndDigMarks_WorkersSplitWithoutFlipping()
        {
            PixelGrid grid = MakeCorridor();
            for (int y = 4; y <= 20; y++)
                grid.Set(12, y, CellMaterial.Empty);
            for (int x = 20; x <= 24; x++)
            for (int y = 21; y <= 22; y++)
                grid.Set(x, y, CellMaterial.Spoil);
            for (int x = 50; x <= 70; x += 2)
                Assert.IsTrue(grid.SetFortifyTarget(x, 4, Fortification.Earth), "Teto do corredor marcado.");
            for (int x = 101; x <= 106; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetMarked(x, y, true), "Fim do corredor marcado para cavar.");
            int marked = grid.MarkedCount;
            AntColony colony = MakeColony(grid, "FT");
            for (int i = 0; i < 4; i++)
                colony.Spawn(AntRole.Worker);

            var lastErrand = new AntErrand[colony.Ants.Count];
            int flips = 0;
            for (float t = 0f; t < 60f; t += Dt)
            {
                colony.Tick(Dt);
                for (int i = 0; i < lastErrand.Length && i < colony.Ants.Count; i++)
                {
                    Ant ant = colony.Ants[i];
                    AntErrand errand = ant.State == AntState.Idle ? ant.Errand : AntErrand.None;
                    // Largou o pedido de fortificar sem sair de ociosa: desistiu no caminho.
                    if (lastErrand[i] == AntErrand.Fortify && errand == AntErrand.None && ant.State == AntState.Idle)
                        flips++;
                    lastErrand[i] = errand;
                }
            }

            Assert.Greater(colony.FortifiedWalls, 0, "Alguma parede foi fortificada.");
            Assert.Less(grid.MarkedCount, marked, "Alguma marca de cavar foi cavada.");
            // Com a formiga se contando na própria seção eram ~117 desistências neste cenário; corrigido, ~6 (as normais,
            // de quando a vaga acaba ou a pilha muda).
            Assert.LessOrEqual(flips, 20, $"As formigas desistiram de fortificar no caminho {flips} vezes (vai e vem entre seções).");
        }

        [Test]
        public void StoneStage_ReplacesEarthWithStone()
        {
            PixelGrid grid = MakeCorridor();
            Assert.IsTrue(grid.SetFortifyTarget(60, 4, Fortification.Stone));
            Assert.IsTrue(grid.SetFortify(60, 4, Fortification.Earth));
            Assert.IsTrue(grid.SetStored(40, 1, StoredItems.Of(CellMaterial.Rock)), "Pedra solta no corredor.");
            AntColony colony = MakeColony(grid, "FT", "ER", "FP");
            Assert.AreEqual(2, colony.Effects.FortifyTier);
            colony.Spawn(AntRole.Worker);

            Assert.IsTrue(TickUntil(colony, () => grid.GetFortify(60, 4) == Fortification.Stone, 60f), "A pedra entra na parede de terra batida.");
            Assert.AreEqual(StoredItems.None, grid.GetStored(40, 1));
            Assert.IsFalse(grid.IsFortifyMarked(60, 4));
            Assert.AreEqual(1, CountLoose(grid, CellMaterial.Dirt), "A terra batida tirada da parede volta solta.");
        }

        [Test]
        public void EarthMark_OnStoneWall_DowngradesIt_AndTheStoneComesBackLoose()
        {
            PixelGrid grid = MakeCorridor();
            Assert.IsTrue(grid.SetFortify(60, 4, Fortification.Stone));
            Assert.IsTrue(grid.SetFortifyTarget(60, 4, Fortification.Earth), "Piorar também é um pedido.");
            Assert.IsTrue(grid.SetStored(40, 1, StoredItems.Of(CellMaterial.Dirt)));
            AntColony colony = MakeColony(grid, "FT", "ER", "FP");
            colony.Spawn(AntRole.Worker);

            Assert.IsTrue(TickUntil(colony, () => grid.GetFortify(60, 4) == Fortification.Earth, 60f), "A terra batida entra no lugar da pedra.");
            Assert.IsFalse(grid.IsFortifyMarked(60, 4), "Pedido atendido: a marca some.");
            Assert.AreEqual(1, CountLoose(grid, CellMaterial.Rock), "A pedra volta solta.");
        }

        [Test]
        public void GoldMark_TakesGoldAndLeavesTheIronBar()
        {
            PixelGrid grid = MakeCorridor();
            Assert.IsTrue(grid.SetFortifyTarget(60, 4, Fortification.GoldBar));
            Assert.IsTrue(grid.SetStored(40, 1, StoredItems.Of(CellMaterial.IronBar)), "Barra de ferro mais perto.");
            Assert.IsTrue(grid.SetStored(30, 1, StoredItems.Of(CellMaterial.GoldBar)), "Barra de ouro mais longe.");
            AntColony colony = MakeColony(grid, "FT", "ER", "FP", "FU", "FM");
            colony.Spawn(AntRole.Worker);

            Assert.IsTrue(TickUntil(colony, () => grid.GetFortify(60, 4) != 0, 90f), "A formiga fortifica a parede.");
            Assert.AreEqual(Fortification.GoldBar, grid.GetFortify(60, 4), "O material é o do pincel, não qualquer barra.");
            Assert.AreEqual(StoredItems.Of(CellMaterial.IronBar), grid.GetStored(40, 1), "A barra de ferro fica.");
        }

        /// <summary>Itens soltos ou guardados de <paramref name="material"/> no mapa.</summary>
        static int CountLoose(PixelGrid grid, CellMaterial material)
        {
            int count = 0;
            for (int y = 0; y < grid.Height; y++)
            for (int x = 0; x < grid.Width; x++)
                if (grid.GetStored(x, y) == StoredItems.Of(material))
                    count++;
            return count;
        }

        [Test]
        public void BarStage_SetsAFoundryBarIntoTheWall()
        {
            PixelGrid grid = MakeCorridor();
            Assert.IsTrue(grid.SetFortifyTarget(60, 4, Fortification.IronBar));
            Assert.IsTrue(grid.SetFortify(60, 4, Fortification.Stone));
            Assert.IsTrue(grid.SetStored(40, 1, StoredItems.Of(CellMaterial.IronBar)), "Barra de ferro solta no corredor.");
            AntColony colony = MakeColony(grid, "FT", "ER", "FP", "FU", "FM");
            Assert.AreEqual(3, colony.Effects.FortifyTier);
            colony.Spawn(AntRole.Worker);

            Assert.IsTrue(TickUntil(colony, () => grid.GetFortify(60, 4) == Fortification.IronBar, 60f), "A barra entra na parede de pedra.");
            Assert.AreEqual(StoredItems.None, grid.GetStored(40, 1));
        }

        [Test]
        public void WithoutTheChamber_MarksAreIgnoredAndBrushIsLocked()
        {
            PixelGrid grid = MakeCorridor();
            Assert.IsTrue(grid.SetFortifyTarget(60, 4, Fortification.Earth));
            Assert.IsTrue(grid.SetStored(40, 1, StoredItems.Of(CellMaterial.Dirt)));
            AntColony colony = MakeColony(grid);
            colony.Spawn(AntRole.Worker);

            Assert.IsFalse(AntFarmGame.BrushUnlocked(colony, AntFarmGame.FortifyBrushIndex), "Sem a câmara FT o pincel fica travado.");
            TickUntil(colony, () => false, 30f);
            Assert.AreEqual(0, grid.GetFortify(60, 4));

            colony.RestoreGalleries(new[] { "FT" }, new[] { 1 });
            Assert.IsTrue(AntFarmGame.BrushUnlocked(colony, AntFarmGame.FortifyBrushIndex), "Com a FT o pincel libera.");
        }

        [Test]
        public void Finger_DoesNotBreakFortifiedWall()
        {
            PixelGrid grid = MakeCorridor();
            AntColony colony = MakeColony(grid, "FT");
            colony.Tick(Dt); // primeira rodada de campos: o corredor passa a ser do formigueiro
            Assert.IsTrue(colony.CanFingerBreak(60, 4), "Teto de terra comum: o dedo quebra.");
            Assert.IsTrue(grid.SetFortify(60, 4, Fortification.Earth));
            Assert.IsFalse(colony.CanFingerBreak(60, 4), "Fortificada, ela é trabalho das formigas.");
        }

        // ---------------------------------------------------------------- save

        [Test]
        public void Snapshot_RoundTripsFortifyMarkAndValue()
        {
            const int seed = 4321;
            var settings = new TerrainSettings();
            var grid = new PixelGrid(settings.Width, settings.Height);
            TerrainLayout layout = TerrainGenerator.Generate(grid, settings, seed);
            var colony = new AntColony(grid, new ColonySettings(), layout, seed);
            var rain = new RainSimulation(new RainSettings(), seed);
            Vector2Int nest = layout.Nest;
            int wx = nest.x + 8, wy = nest.y - 6;
            grid.Set(wx, wy, CellMaterial.Dirt);
            Assert.IsTrue(grid.SetFortifyTarget(wx, wy, Fortification.GoldBar));
            Assert.IsTrue(grid.SetFortify(wx, wy, Fortification.CopperBar));
            Assert.IsTrue(grid.SetFortifyTarget(wx + 1, wy, Fortification.Stone));

            var stream = new MemoryStream();
            GameSnapshot.Capture(grid, colony, rain, new WaterSimulation(new WaterSettings(), grid, seed), 0, seed, 1.0).Write(stream);
            stream.Position = 0;
            GameSnapshot loaded = GameSnapshot.Read(stream);

            var grid2 = new PixelGrid(settings.Width, settings.Height);
            TerrainGenerator.Generate(grid2, settings, seed);
            loaded.ApplyTo(grid2);

            Assert.AreEqual(Fortification.CopperBar, grid2.GetFortify(wx, wy));
            Assert.AreEqual(Fortification.GoldBar, grid2.GetFortifyTarget(wx, wy), "A marca volta com o material escolhido.");
            Assert.AreEqual(Fortification.Stone, grid2.GetFortifyTarget(wx + 1, wy));
            Assert.AreEqual(grid.FortifiedCount, grid2.FortifiedCount);
            Assert.AreEqual(grid.FortifyMarkedCount, grid2.FortifyMarkedCount);
        }
    }
}
