using System;
using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Minhoca (REQ-235, documento 56; travessia pedida em 2026-12-16): vem pelo relógio, atravessa o formigueiro cavando à
    /// frente e deixando terra fofa atrás, sai de cena do outro lado, solta um pedaço a cada golpe, vira corpo de presa quando
    /// morre e vai para o save (versão 70).
    /// </summary>
    public sealed class EarthwormTests
    {
        // Sem a forma da arte (estática; a partida no Editor a deixa registrada): um bloco por segmento.
        [SetUp]
        public void ForgetPreyShapes()
        {
            PreyShape.Register(PreyKind.Earthworm, null);
        }

        const float Dt = 0.1f;
        const int Surface = 80;
        const int Floor = 40; // primeira célula aberta do túnel
        const int Lone = 20;  // chão do túnel isolado
        static TerrainLayout Layout => new TerrainLayout(20, new Vector2Int(30, Floor), 50, 55);

        /// <summary>
        /// Terra até y = 80, rocha em y = 0, túnel de 2 células (y 40 e 41) de x 10 a 200 e poço em x = 20; e um túnel isolado,
        /// fora do alcance das formigas, em y 20 e 21 de x 230 a 370.
        /// </summary>
        static PixelGrid MakeWorld(int width = 400)
        {
            var grid = new PixelGrid(width, 100);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, Surface);
                for (int y = 1; y <= Surface; y++)
                    grid.Set(x, y, y == Surface ? CellMaterial.Grass : CellMaterial.Dirt);
            }
            for (int x = 10; x < 200; x++)
            for (int y = Floor; y <= Floor + 1; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int y = Floor; y <= Surface; y++)
                grid.Set(20, y, CellMaterial.Empty);
            for (int x = 230; x <= 370; x++)
            for (int y = Lone; y <= Lone + 1; y++)
                grid.Set(x, y, CellMaterial.Empty);
            return grid;
        }

        static AntColony MakeColony(PixelGrid grid, Menu.GameDifficulty difficulty = Menu.GameDifficulty.Normal)
        {
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3)
            {
                RaidsEnabled = false, Difficulty = difficulty,
            };
            colony.RestoreQueen(30, Floor, 1);
            colony.Tick(Dt);
            colony.EarthwormsEnabled = true;
            return colony;
        }

        static bool TickUntil(AntColony colony, Func<bool> condition, float maxSeconds)
        {
            for (float t = 0f; t < maxSeconds; t += Dt)
            {
                if (condition())
                    return true;
                colony.Tick(Dt);
            }
            return condition();
        }

        static int Count(PixelGrid grid, CellMaterial material)
        {
            int n = 0;
            for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
                if (grid.Get(x, y) == material)
                    n++;
            return n;
        }

        /// <summary>Células abertas na faixa da travessia no túnel isolado (colunas 230 a 370, linhas em volta).</summary>
        static int OpenInBand(PixelGrid grid)
        {
            int n = 0;
            for (int x = 230; x <= 370; x++)
            for (int y = Lone - 4; y <= Lone + 5; y++)
                if (!grid.IsSolid(x, y))
                    n++;
            return n;
        }

        static int Pieces(AntColony colony) => colony.PreyPieces.Count + colony.PreyPiecesEaten;

        [Test]
        public void Earthworm_ComesWithTenAnts_WhenTheClockRunsOut()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            while (colony.Ants.Count < AntColony.EarthwormMinAnts - 1)
                colony.Spawn(AntRole.Worker);
            colony.RestoreEarthworms(1f, null);
            colony.Tick(Dt);
            colony.Tick(2f);
            Assert.AreEqual(0, colony.Earthworms.Count, "Com 9 adultas, o relógio fica parado.");

            colony.Spawn(AntRole.Worker);
            Assert.IsTrue(TickUntil(colony, () => colony.Earthworms.Count == 1, 5f), "Com 10, ela vem.");
            Earthworm worm = colony.Earthworms[0];
            Assert.AreEqual(EarthwormState.Crossing, worm.State);
            Assert.AreEqual(colony.RaidSettings.StickInsectHealth(colony.Ants.Count), worm.MaxHealth, 1e-3f, "A vida do bicho-pau.");
            Assert.Less(colony.SecondsToEarthworm, 0f, "O próximo intervalo só é sorteado depois que ela sai ou morre.");
        }

        [Test]
        public void Earthworm_CrossesTheNest_DiggingAhead_LeavingLooseSoilBehind_AndLeaves()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            Earthworm worm = colony.StartEarthwormCrossingAt(300, Lone, 1);
            Assert.IsNotNull(worm);
            Assert.IsFalse(worm.Visible, "Começa dentro da terra.");
            int spoilBefore = Count(grid, CellMaterial.Spoil);
            int openBefore = OpenInBand(grid);
            Assert.IsTrue(TickUntil(colony, () => colony.EarthwormInSight, 10f), "Sai da terra cavando.");
            Assert.IsTrue(TickUntil(colony, () => worm.HeadPoint.x > 300f, 60f), "Passa pela célula sorteada.");
            Assert.Greater(Count(grid, CellMaterial.Spoil), spoilBefore, "Atrás da cauda, terra fofa.");
            Assert.IsTrue(TickUntil(colony, () => colony.Earthworms.Count == 0, 120f), "Sai de cena do outro lado.");
            Assert.AreEqual(1, colony.EarthwormsEscaped);
            Assert.IsFalse(colony.EarthwormInSight);
            Assert.LessOrEqual(OpenInBand(grid), openBefore, "O túnel dela voltou a ser terra (fofa); não sobra buraco.");
            Assert.AreEqual(0, colony.EarthwormsKilled, "Longe das formigas, ninguém a morde.");
        }

        [Test]
        public void Earthworm_BittenByAnts_TearsPieces_AndBecomesAPreyCorpse()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            for (int i = 0; i < 6; i++)
                colony.Spawn(AntRole.Soldier);
            Earthworm worm = colony.StartEarthwormCrossingAt(60, Floor, 1);
            Assert.IsTrue(TickUntil(colony, () => Pieces(colony) > 0, 120f), "Cada golpe arranca um pedaço.");
            Assert.IsTrue(TickUntil(colony, () => colony.EarthwormsKilled == 1, 200f), "Os soldados a matam enquanto ela passa.");
            Assert.AreEqual(0, colony.Earthworms.Count);
            Assert.AreEqual(0, colony.EarthwormsEscaped);
            Assert.AreEqual(1, colony.PreyCorpses.Count);
            PreyCorpse corpse = colony.PreyCorpses[0];
            Assert.AreEqual(PreyKind.Earthworm, corpse.Kind);
            Assert.AreEqual(AntColony.EarthwormBlockValue, corpse.BlockValue);
            Assert.Greater(corpse.Left, 0);
            foreach (PreyPiece piece in colony.PreyPieces)
                Assert.AreEqual(AntColony.EarthwormBlockValue, piece.Value);
        }

        [Test]
        public void Earthworm_KilledByTheFinger()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            Earthworm worm = colony.StartEarthwormCrossingAt(100, Floor, 1);
            Assert.IsTrue(TickUntil(colony, () => worm.SegmentShown(Earthworm.Segments - 1), 10f));
            for (int i = 0; i < 400 && colony.EarthwormsKilled == 0; i++)
            {
                Vector2 head = worm.SegmentPoint(Earthworm.Segments - 1, out _);
                Assert.IsTrue(colony.HitEarthwormAt(Mathf.FloorToInt(head.x), Mathf.FloorToInt(head.y + 0.01f)), "O dedo acerta a cabeça.");
                colony.Tick(Dt);
            }
            Assert.AreEqual(1, colony.EarthwormsKilled);
            int tornAtDeath = Pieces(colony);
            Assert.Greater(tornAtDeath, 0, "O dedo também arranca pedaços.");
            Assert.LessOrEqual(tornAtDeath, AntColony.EarthwormTornPieces - 1,
                               "Um pedaço a cada 1/40 da vida perdida, por mais vida que ela tenha (o último golpe mata, não arranca).");
            Assert.AreEqual(1, colony.PreyCorpses.Count);
        }

        [Test]
        public void Earthworm_GoesToTheSave_AndKeepsCrossingAfterLoading()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            Earthworm worm = colony.StartEarthwormCrossingAt(300, Lone, -1);
            Assert.IsTrue(TickUntil(colony, () => worm.SegmentShown(Earthworm.Segments - 1), 10f));
            int openBefore = OpenInBand(grid);
            colony.Tick(3f);
            Vector2 head = worm.SegmentPoint(Earthworm.Segments - 1, out _);
            Assert.IsTrue(colony.HitEarthwormAt(Mathf.FloorToInt(head.x), Mathf.FloorToInt(head.y + 0.01f)));
            float health = worm.Health;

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
            var loaded = new AntColony(loadedGrid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3);
            read.ApplyTo(loaded);
            loaded.EarthwormsEnabled = true;

            Assert.AreEqual(1, loaded.Earthworms.Count);
            Earthworm back = loaded.Earthworms[0];
            Assert.AreEqual(EarthwormState.Crossing, back.State);
            Assert.AreEqual(health, back.Health, 1e-3f);
            Assert.AreEqual(-1, back.Direction);
            Assert.AreEqual(worm.StartX, back.StartX, 1e-3f);
            Assert.AreEqual(worm.EndX, back.EndX, 1e-3f);
            Assert.AreEqual(worm.HeadPoint.x, back.HeadPoint.x, 1e-3f);
            Assert.AreEqual(colony.SecondsToEarthworm, loaded.SecondsToEarthworm, 1e-3f);

            Assert.IsTrue(TickUntil(loaded, () => loaded.Earthworms.Count == 0, 120f), "Continua e sai de cena.");
            Assert.AreEqual(1, loaded.EarthwormsEscaped);
            Assert.LessOrEqual(OpenInBand(loadedGrid), openBefore, "Também o túnel de antes do save volta a ser terra.");
        }
    }
}
