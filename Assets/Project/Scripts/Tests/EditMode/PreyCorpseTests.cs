using System;
using System.Collections.Generic;
using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Corpo de presa (REQ-233, documento 56): recortado em blocos de uma célula (REQ-234), tirados um a um pela seção Presas
    /// e levados à rainha, que os come como nutriente; o corpo não apodrece, a seção entra na fila do Trabalho e tudo vai para
    /// o save (versão 68). Sem forma registrada, cada segmento é um bloco.
    /// </summary>
    public sealed class PreyCorpseTests
    {
        // A forma é estática: a partida no Editor (sem recarregar o domínio) a deixa registrada.
        [SetUp, TearDown]
        public void ForgetShapes()
        {
            PreyShape.Register(PreyKind.Caterpillar, null);
        }

        /// <summary>Forma de teste: cada segmento é um quadrado de 16 x 24 texels com o pivô no meio (3 x 3 células).</summary>
        static void RegisterSquareShape()
        {
            var opaque = new bool[16 * 24];
            for (int i = 0; i < opaque.Length; i++)
                opaque[i] = true;
            var piece = new PreyShape.Piece(16, 24, 8, opaque);
            PreyShape.Register(PreyKind.Caterpillar, new PreyShape(new[] { piece }));
        }

        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        /// <summary>Solo de terra até y = 20, corredor de x 10 a 100 (y 1 a 3), poço em x 50..51 até a superfície e a sala da rainha em x 88..98.</summary>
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
            for (int y = 1; y <= 3; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 50; x <= 51; x++)
            for (int y = 4; y <= 20; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 88; x <= 98; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        static AntColony MakeColony(PixelGrid grid)
        {
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3) { RaidsEnabled = false };
            colony.RestoreQueen(95, 2, 1);
            Tick(colony, 1f);
            return colony;
        }

        static void Tick(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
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

        static List<Vector2Int> Row(int x0, int y, int count)
        {
            var cells = new List<Vector2Int>();
            for (int i = 0; i < count; i++)
                cells.Add(new Vector2Int(x0 + i, y));
            return cells;
        }

        /// <summary>As formigas tiram os 6 blocos, levam cada pedaço à rainha e ela come tudo: 6 × 2 nutrientes.</summary>
        [Test]
        public void APreyCorpse_IsTornApartBlockByBlock_AndTheQueenEatsEveryPiece()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            for (int i = 0; i < 3; i++)
                colony.Spawn(AntRole.Worker);
            PreyCorpse corpse = colony.LayPreyCorpse(PreyKind.Caterpillar, Row(30, 1, 6), 2);
            Assert.IsNotNull(corpse);

            bool carried = false, partial = false;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                foreach (PreyPiece p in colony.PreyPieces)
                    carried |= p.Carrier != null;
                partial |= colony.PreyCorpses.Count == 1 && colony.PreyCorpses[0].Left > 0 && colony.PreyCorpses[0].Left < 6;
                return colony.PreyPiecesEaten == 6;
            }, 240f), "Os seis pedaços chegam à rainha.");

            Assert.IsTrue(carried, "Os pedaços vão na boca das formigas.");
            Assert.IsTrue(partial, "O corpo perde um bloco de cada vez.");
            Assert.AreEqual(0, colony.PreyCorpses.Count, "O último bloco tira o corpo do chão.");
            Assert.AreEqual(0, colony.PreyPieces.Count);
            Assert.AreEqual(12, colony.NutrientsFromPrey, "6 blocos de 2 nutrientes.");
        }

        /// <summary>
        /// Com a forma da arte, o corpo vira um bloco por célula que a silhueta cobre, recortado na pose deitada; as formigas
        /// tiram o bloco mais perto delas, então o corpo fica com buracos (sobra bloco em cima de um tirado), e cada bloco vale
        /// o seu nutriente. O pedaço guarda a pose e a célula de onde saiu (o desenho dele).
        /// </summary>
        [Test]
        public void WithAShape_TheCorpseIsCutIntoCellBlocks_AndTheAntsLeaveHoles()
        {
            RegisterSquareShape();
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            for (int i = 0; i < 3; i++)
                colony.Spawn(AntRole.Worker);
            var anchors = new List<Vector2Int> { new Vector2Int(30, 1), new Vector2Int(32, 1), new Vector2Int(34, 1) };
            PreyCorpse corpse = colony.LayPreyCorpse(PreyKind.Caterpillar, anchors, 1);
            Assert.IsNotNull(corpse);
            Assert.AreEqual(1, corpse.Pose.Facing, "A cabeça aponta para o lado da fila.");
            Assert.AreEqual(21, corpse.Left, "Colunas 29 a 35, linhas 1 a 3.");
            var all = new HashSet<Vector2Int>(corpse.Blocks);
            for (int x = 29; x <= 35; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(all.Contains(new Vector2Int(x, y)), $"Bloco em ({x}, {y}).");

            bool hole = false, piecesKnowTheirBlock = true;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                foreach (PreyPiece p in colony.PreyPieces)
                    piecesKnowTheirBlock &= ReferenceEquals(p.Pose, corpse.Pose) && all.Contains(p.Block);
                if (colony.PreyCorpses.Count == 1)
                {
                    var left = new HashSet<Vector2Int>(colony.PreyCorpses[0].Blocks);
                    foreach (Vector2Int cell in all)
                        hole |= !left.Contains(cell) && left.Contains(cell + Vector2Int.up);
                }
                return colony.PreyPiecesEaten == 21;
            }, 600f), "Os 21 blocos chegam à rainha.");
            Assert.IsTrue(hole, "Sobra bloco em cima de um já tirado.");
            Assert.IsTrue(piecesKnowTheirBlock, "Cada pedaço é um bloco da pose.");
            Assert.AreEqual(21, colony.NutrientsFromPrey, "1 nutriente por bloco.");
        }

        /// <summary>Os blocos que cairiam dentro do terreno ficam de fora (o corpo não entra na terra).</summary>
        [Test]
        public void BlocksInsideTheTerrain_AreLeftOut()
        {
            RegisterSquareShape();
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            // Âncora em x 10, a primeira coluna do corredor: a coluna 9 é terra.
            PreyCorpse corpse = colony.LayPreyCorpse(PreyKind.Caterpillar, new[] { new Vector2Int(10, 1) }, 1);
            Assert.AreEqual(6, corpse.Left, "Colunas 10 e 11, linhas 1 a 3.");
            foreach (Vector2Int cell in corpse.Blocks)
                Assert.IsFalse(grid.IsSolid(cell.x, cell.y));
        }

        /// <summary>Com a seção Presas parada, ninguém toca no corpo, e ele não apodrece.</summary>
        [Test]
        public void WithThePreySectionStopped_TheCorpseWaitsOnTheGround_WithoutRotting()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            for (int i = 0; i < 3; i++)
                colony.Spawn(AntRole.Worker);
            colony.Work.SetEnabled(WorkSection.Prey, false);
            colony.LayPreyCorpse(PreyKind.Earthworm, Row(30, 1, 8), 3);

            Tick(colony, 120f);
            Assert.AreEqual(1, colony.PreyCorpses.Count);
            Assert.AreEqual(8, colony.PreyCorpses[0].Left, "Nenhum bloco saiu.");
            Assert.AreEqual(0, colony.PreyPieces.Count);

            colony.Work.SetEnabled(WorkSection.Prey, true);
            Assert.IsTrue(TickUntil(colony, () => colony.PreyPiecesEaten == 8, 300f), "Religada, a seção leva tudo.");
            Assert.AreEqual(24, colony.NutrientsFromPrey);
        }

        /// <summary>O corpo deitado no ar cai até ter apoio (a lagarta morta numa planta desce ao chão).</summary>
        [Test]
        public void ASegmentLaidInTheAir_FallsToTheGround()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            PreyCorpse corpse = colony.LayPreyCorpse(PreyKind.Caterpillar, new[] { new Vector2Int(50, 12) }, 2);
            Assert.AreEqual(new Vector2Int(50, 1), corpse.Pose.Anchors[0], "Cai pelo poço até o chão do corredor.");
            Assert.AreEqual(new Vector2Int(50, 1), corpse.Blocks[0]);
        }

        /// <summary>
        /// Corpo (a pose e os blocos que restam) e pedaços (com a pose e o bloco) vão para o save; o que a rainha comia continua
        /// junto dela. Corpo de save anterior à versão 68 (segmentos) é recortado de novo, a 1 nutriente por bloco.
        /// </summary>
        [Test]
        public void PreyCorpsesAndPieces_SurviveSaveAndLoad()
        {
            RegisterSquareShape();
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.RestorePrey(new[]
            {
                new PreyCorpseRecord
                {
                    Kind = (byte)PreyKind.Caterpillar, Value = 3, Cells = new[] { 30, 1, 32, 1 }, Facing = -1,
                    Blocks = new[] { 29, 1, 31, 2, 33, 3 },
                },
                new PreyCorpseRecord { Kind = (byte)PreyKind.Caterpillar, Value = 2, Cells = new[] { 60, 1 } }, // versão 66
            }, new[]
            {
                new PreyPieceRecord
                {
                    Kind = (byte)PreyKind.Caterpillar, Value = 2, X = 94, Y = 1, Eating = true, EatTimer = 1.5f,
                    Pose = new[] { 30, 1, 32, 1 }, Facing = -1, BlockX = 30, BlockY = 2,
                },
            });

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

            Assert.AreEqual(2, loaded.PreyCorpses.Count);
            PreyCorpse corpse = loaded.PreyCorpses[0];
            Assert.AreEqual(PreyKind.Caterpillar, corpse.Kind);
            Assert.AreEqual(3, corpse.BlockValue);
            Assert.AreEqual(-1, corpse.Pose.Facing);
            CollectionAssert.AreEqual(new[] { new Vector2Int(30, 1), new Vector2Int(32, 1) }, corpse.Pose.Anchors);
            CollectionAssert.AreEqual(new[] { new Vector2Int(29, 1), new Vector2Int(31, 2), new Vector2Int(33, 3) }, corpse.Blocks,
                                      "Só os blocos que restavam.");
            PreyCorpse legacy = loaded.PreyCorpses[1];
            Assert.AreEqual(9, legacy.Left, "O segmento do save antigo é recortado de novo.");
            Assert.AreEqual(AntColony.LegacyPreyBlockValue, legacy.BlockValue);

            Assert.AreEqual(1, loaded.PreyPieces.Count);
            PreyPiece piece = loaded.PreyPieces[0];
            Assert.AreEqual(PreyKind.Caterpillar, piece.Kind);
            Assert.AreEqual(2, piece.Value);
            Assert.IsTrue(piece.Eating);
            Assert.AreEqual(1.5f, piece.EatTimer, 1e-3f);
            Assert.IsNotNull(piece.Pose);
            Assert.AreEqual(-1, piece.Pose.Facing);
            Assert.AreEqual(new Vector2Int(30, 2), piece.Block);
        }

        /// <summary>A seção Presas está na fila do Trabalho logo acima do desmembramento, também ao carregar um save sem ela.</summary>
        [Test]
        public void ThePreySection_SitsAboveDismembering_InTheJobOrder_EvenFromOldSaves()
        {
            var policy = new WorkPolicy();
            int prey = Array.IndexOf(policy.JobOrder, WorkSection.Prey);
            Assert.GreaterOrEqual(prey, 0, "A seção está na fila do Trabalho.");
            Assert.AreEqual(WorkSection.Waste, policy.JobOrder[prey + 1]);

            var old = new List<byte>();
            foreach (WorkSection section in WorkPolicy.DefaultJobOrder)
            {
                if (section != WorkSection.Prey)
                    old.Add((byte)section);
            }
            old.Remove((byte)WorkSection.Waste);
            old.Insert(0, (byte)WorkSection.Waste); // o jogador tinha subido o desmembramento ao topo
            var loaded = new WorkPolicy();
            loaded.RestoreOrder(old.ToArray(), Array.Empty<byte>());
            Assert.AreEqual(WorkSection.Prey, loaded.JobOrder[0], "Entra logo acima do desmembramento, onde ele estiver.");
            Assert.AreEqual(WorkSection.Waste, loaded.JobOrder[1]);
        }
    }
}
