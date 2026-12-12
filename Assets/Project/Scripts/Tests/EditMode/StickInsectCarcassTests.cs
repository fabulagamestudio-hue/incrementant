using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Corpo do bicho-pau morto (REQ-133, REQ-137; REQ-138: uma entidade desmontada peça por peça, não células). Mundo de
    /// <see cref="StickInsectTests.MakeWorld"/>: piso em y = 20 até x 59, com o poço aberto na coluna 40 (y 15..20).
    /// </summary>
    public sealed class StickInsectCarcassTests
    {
        const float Dt = StickInsectTests.Dt;

        /// <summary>Bicho-pau andando em x 30 (corpo de 15 a 44), com vida para morrer na primeira mordida.</summary>
        static void KillInsect(AntColony colony)
        {
            colony.RestoreStickInsect(true, 30f, -1, 0.01f, 600f);
            Ant rider = colony.SpawnAt(AntRole.Worker, 30, 21);
            rider.State = AntState.Fighting;
            rider.OnStickInsect = true;
            rider.BodyPart = StickInsectPart.Body;
            rider.BodyT = 0.5f;
            rider.BodyGoalPart = StickInsectPart.Body;
            rider.BodyGoalT = 0.5f;
            rider.BodyBites = 1000;
            for (int i = 0; i < 200 && colony.StickInsect != null; i++)
                colony.Tick(Dt);
            Assert.IsNull(colony.StickInsect, "Morreu.");
        }

        /// <summary>Depósito de serapilheira cavado ao lado do poço (x 41..46, y 15..16), alcançável pela superfície.</summary>
        static void DigLitterDepot(PixelGrid grid)
        {
            for (int x = 41; x <= 46; x++)
            for (int y = 15; y <= 16; y++)
            {
                grid.Set(x, y, CellMaterial.Empty);
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Litter, true));
            }
            RoomLiningTests.LineAllRooms(grid);
        }

        static int CountLitter(PixelGrid grid)
        {
            int litter = 0;
            for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
                if (grid.Get(x, y) == CellMaterial.Litter)
                    litter++;
            return litter;
        }

        [Test]
        public void Dying_LeavesAWholeCorpse_WithoutCells_ThatWaitsWithoutADestination()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            KillInsect(colony);

            StickInsectCorpse corpse = colony.StickCorpse;
            Assert.IsNotNull(corpse, "O corpo fica no chão.");
            Assert.AreEqual(29, corpse.Pieces, "Uma peça por peça do desenho.");
            Assert.AreEqual(corpse.Pieces, corpse.PiecesLeft);
            Assert.AreEqual(60, corpse.Litter);
            Assert.AreEqual(21, corpse.FeetY, "Deitado sobre o piso.");
            Assert.That(corpse.X, Is.InRange(25f, 31f), "Onde morreu.");
            Assert.AreEqual(0, CountLitter(grid), "Nenhuma célula de serapilheira: o corpo não é mais parte da grade.");

            for (int x = 10; x < 50; x += 5)
                colony.SpawnAt(AntRole.Worker, x, 21);
            for (float t = 0f; t < 20f; t += Dt)
                colony.Tick(Dt);
            Assert.AreEqual(corpse.Pieces, colony.StickCorpse.PiecesLeft, "Sem depósito de serapilheira nem fornalha, o corpo espera no chão.");
        }

        [Test]
        public void WithALitterDepot_AntsDismantleTheBody_OnePieceAtATime()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            DigLitterDepot(grid);
            AntColony colony = StickInsectTests.MakeColony(grid);
            KillInsect(colony);
            int pieces = colony.StickCorpse.Pieces;
            for (int x = 10; x < 50; x += 5)
                colony.SpawnAt(AntRole.Worker, x, 21);

            bool sawPieceInMouth = false;
            int lastLeft = pieces;
            for (float t = 0f; t < 120f && colony.DepotStock(StorageKind.Litter) < 4; t += Dt)
            {
                colony.Tick(Dt);
                int left = colony.StickCorpse != null ? colony.StickCorpse.PiecesLeft : 0;
                Assert.LessOrEqual(lastLeft - left, 8, "As peças saem uma por mordida, não o corpo todo de uma vez.");
                lastLeft = left;
                foreach (Ant ant in colony.Ants)
                    if (ant.StickPiece >= 0 && ant.Carried == CellMaterial.Litter)
                        sawPieceInMouth = true;
            }
            Assert.GreaterOrEqual(colony.DepotStock(StorageKind.Litter), 4, "As peças viram serapilheira no depósito dela.");
            Assert.IsTrue(sawPieceInMouth, "A formiga leva a peça que arrancou.");
            Assert.IsNotNull(colony.StickCorpse, "Ainda sobra corpo: ele é desmontado aos poucos.");
            Assert.Less(colony.StickCorpse.PiecesLeft, pieces);
        }

        /// <summary>
        /// KI-090 (quicksave do desenvolvedor em 2026-12-07): com obra marcada, a serapilheira das peças seguia a lista da
        /// terra, em que a obra vem antes do depósito, e virava bloco da obra. Ela só vai à fundição ou ao depósito dela.
        /// </summary>
        [Test]
        public void ThePieces_GoToTheLitterDepot_NotToAMarkedBuild()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            DigLitterDepot(grid);
            for (int x = 50; x <= 55; x++)
                Assert.IsTrue(grid.SetBuildMarked(x, 21, true));
            AntColony colony = StickInsectTests.MakeColony(grid);
            KillInsect(colony);
            for (int x = 10; x < 50; x += 5)
                colony.SpawnAt(AntRole.Worker, x, 21);

            bool placedPiece = false, sawPieceInMouth = false;
            for (float t = 0f; t < 120f && colony.DepotStock(StorageKind.Litter) < 4; t += Dt)
            {
                colony.Tick(Dt);
                foreach (Ant ant in colony.Ants)
                {
                    if (ant.StickPiece < 0)
                        continue;
                    sawPieceInMouth = true;
                    placedPiece |= ant.State == AntState.Hauling || ant.State == AntState.Placing;
                }
            }
            Assert.IsTrue(sawPieceInMouth, "As formigas desmontam o corpo.");
            Assert.IsFalse(placedPiece, "A peça do bicho-pau não vai para a obra.");
            Assert.AreEqual(0, CountLitter(grid), "Nenhum bloco de serapilheira na obra.");
            Assert.GreaterOrEqual(colony.DepotStock(StorageKind.Litter), 4, "As peças vão ao depósito de serapilheira.");
        }

        [Test]
        public void ThePieces_ShareTheWholeLitter()
        {
            AntColony colony = StickInsectTests.MakeColony(StickInsectTests.MakeWorld());
            colony.RestoreStickCorpse(true, 30f, 1, 29, 19, 60);
            StickInsectCorpse corpse = colony.StickCorpse;
            int sum = 0;
            for (int i = 0; i < corpse.Pieces; i++)
            {
                Assert.That(corpse.LitterOf(i), Is.InRange(2, 3));
                sum += corpse.LitterOf(i);
            }
            Assert.AreEqual(60, sum);
            Assert.AreEqual(60 - (10 * 60 / 29), corpse.LitterLeft);
        }

        [Test]
        public void TheCorpse_SurvivesSaveAndLoad()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            KillInsect(colony);
            StickInsectCorpse dead = colony.StickCorpse;
            colony.RestoreStickCorpse(true, dead.X, dead.Direction, dead.Pieces, 17, dead.Litter);
            StickInsectCorpse before = colony.StickCorpse;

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

            StickInsectCorpse after = loaded.StickCorpse;
            Assert.IsNotNull(after);
            Assert.AreEqual(before.X, after.X, 1e-4f);
            Assert.AreEqual(before.Direction, after.Direction);
            Assert.AreEqual(before.FeetY, after.FeetY);
            Assert.AreEqual(before.Pieces, after.Pieces);
            Assert.AreEqual(17, after.PiecesLeft);
            Assert.AreEqual(before.Litter, after.Litter);
        }

        [Test]
        public void CarcassCells_FromAVersion44Save_BecomeAWholeCorpse()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            var cells = new System.Collections.Generic.List<int>();
            for (int x = 20; x < 35; x++)
            {
                grid.Set(x, 21, x % 2 == 0 ? CellMaterial.Litter : CellMaterial.FallenLeaf);
                cells.Add(grid.ToIndex(x, 21));
            }
            cells.Add(grid.ToIndex(5, 5)); // terra: não era do corpo
            colony.RestoreStickCarcass(cells.ToArray());

            Assert.AreEqual(0, CountLitter(grid), "As células do corpo saem do chão.");
            Assert.AreEqual(CellMaterial.Dirt, grid.Get(5, 5));
            StickInsectCorpse corpse = colony.StickCorpse;
            Assert.IsNotNull(corpse);
            Assert.AreEqual(27.5f, corpse.X, 1e-4f, "No meio das células.");
            Assert.AreEqual(Mathf.CeilToInt(15 * 29 / 60f), corpse.PiecesLeft, "Peças na proporção das células que restavam.");
        }

        [Test]
        public void DyingInTheTunnel_LeavesTheBodyThere_AndItSurvivesSaveAndLoad()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            StickInsect insect = StickInsectTests.SiegeAndDescend(colony, 6f); // túnel de 6 × 6: em 8 s já chegava à rainha
            Vector2 head = insect.DivePoint(insect.HeadS, out _);
            // Mesmo cerco, com vida para morrer na primeira mordida.
            colony.RestoreStickInsect(true, insect.X, insect.Direction, 0.01f, 600f);
            colony.RestoreStickInsectStrike(1000f, insect.ClawArea, null, null);
            colony.RestoreStickInsectSiege(true, insect.Strikes, insect.HeadS, insect.DivePath);
            Ant rider = colony.SpawnAt(AntRole.Worker, 30, 21);
            rider.State = AntState.Fighting;
            rider.OnStickInsect = true;
            rider.BodyPart = StickInsectPart.Body;
            rider.BodyT = 0.5f;
            rider.BodyGoalPart = StickInsectPart.Body;
            rider.BodyGoalT = 0.5f;
            rider.BodyBites = 1000;
            for (int i = 0; i < 50 && colony.StickInsect != null; i++)
                colony.Tick(Dt);
            Assert.IsNull(colony.StickInsect, "Morreu.");

            StickInsectCorpse corpse = colony.StickCorpse;
            Assert.IsTrue(corpse.InTunnel, "Fica no túnel.");
            Vector2 deadHead = corpse.TunnelPoint(1f);
            Assert.Less(Vector2.Distance(head, deadHead), 0.6f, "A cabeça fica onde estava.");
            Assert.AreEqual(insect.FeetY + 1f, corpse.DivePath[0].y, 1e-4f, "A parte de fora desce ao chão.");

            var stream = new MemoryStream();
            GameSnapshot.Capture(grid, colony, new RainSimulation(new RainSettings(), 3),
                                 new WaterSimulation(new WaterSettings(), grid, 3), 0, 3, 10.0).Write(stream);
            stream.Position = 0;
            GameSnapshot read = GameSnapshot.Read(stream);
            var loadedGrid = new PixelGrid(grid.Width, grid.Height);
            for (int x = 0; x < grid.Width; x++)
                loadedGrid.SetSurfaceY(x, grid.GetSurfaceY(x));
            read.ApplyTo(loadedGrid);
            var loaded = new AntColony(loadedGrid, RoomFinishTests.WithoutRoomPenalty(), new TerrainLayout(50, new Vector2Int(50, 2), 60, 70), seed: 3);
            read.ApplyTo(loaded);
            Assert.IsTrue(loaded.StickCorpse.InTunnel);
            CollectionAssert.AreEqual(corpse.DivePath, loaded.StickCorpse.DivePath);
            Assert.AreEqual(corpse.HeadS, loaded.StickCorpse.HeadS, 1e-4f);
        }
    }
}
