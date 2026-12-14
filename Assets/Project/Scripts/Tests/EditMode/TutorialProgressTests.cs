using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Tutorial;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Tutorial guiado (REQ-182): as etapas só avançam pela ação (Dedo, cavar, sala de folhas...), a escavação conta o que o
    /// Dedo abriu e o "Ver objetivo" aponta para o lugar da etapa.
    /// </summary>
    public sealed class TutorialProgressTests
    {
        const int Seed = 11;
        const float Dt = 0.1f;

        PixelGrid _grid;
        TerrainLayout _layout;
        AntColony _colony;

        [SetUp]
        public void SetUp()
        {
            var terrain = new TerrainSettings();
            _grid = new PixelGrid(terrain.WorldWidth, terrain.WorldHeight);
            var generator = new TerrainGenerator(terrain, Seed, _grid.Width, _grid.Height, terrain.StartArea, terrain.SkyHeadroom);
            _layout = generator.Begin(_grid, carveNest: false);
            var settings = new ColonySettings();
            _colony = new AntColony(_grid, settings, _layout, Seed, settings.TutorialAnts) { RaidsEnabled = false };
            Tick(1f);
        }

        void Tick(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                _colony.Tick(Dt);
        }

        int _shaftX;

        /// <summary>Quebra com o Dedo a coluna embaixo da rainha (ela anda pela superfície), de cima para baixo.</summary>
        void BreakShaft(int blocks)
        {
            _shaftX = _colony.Queen.X;
            int x = _shaftX, top = _grid.GetSurfaceY(x);
            for (int i = 0; i < blocks; i++)
            {
                Assert.IsTrue(_colony.BreakBlockAt(x, top - i), $"O Dedo quebra o bloco {i + 1} embaixo da rainha.");
                Tick(0.2f);
            }
        }

        /// <summary>Chicoteia as operárias em volta da rainha (etapa do chicote); devolve quantas foram atingidas.</summary>
        int WhipAroundQueen() => _colony.WhipAt(_colony.Queen.X, _colony.Queen.Y, 40);

        /// <summary>Sobe a segunda linha da aba Trabalho (etapa da ordem do trabalho).</summary>
        void MoveAJobUp() => Assert.IsTrue(_colony.Work.Move(_colony.Work.JobOrder[1], -1));

        /// <summary>Esvazia uma câmara 12x5 ligada ao fundo do poço (como se as formigas a tivessem cavado).</summary>
        RectInt CarveChamber(int shaftDepth)
        {
            int x = _shaftX, top = _grid.GetSurfaceY(x);
            for (int y = top - shaftDepth; y <= top; y++)
                _grid.Set(x, y, CellMaterial.Empty);
            var chamber = new RectInt(x - 6, top - shaftDepth - 5, 12, 5);
            for (int cy = chamber.yMin; cy < chamber.yMax; cy++)
            for (int cx = chamber.xMin; cx < chamber.xMax; cx++)
                _grid.Set(cx, cy, CellMaterial.Empty);
            Tick(1f);
            return chamber;
        }

        [Test]
        public void NothingAdvances_WithoutThePlayer()
        {
            var progress = new TutorialProgress(_grid, _colony, _layout.Nest);
            for (int i = 0; i < 10; i++)
            {
                Tick(1f);
                progress.Refresh();
            }
            Assert.AreEqual(TutorialStep.Finger, progress.Step, "A etapa do Dedo espera o jogador.");
            Assert.AreEqual(0, progress.Done);
            Assert.AreEqual(TutorialProgress.FingerBlocks, progress.Goal);
        }

        [Test]
        public void FingerWhipAndQueenJob_LeadToDig_AndMarkingTheDigOpensTheJobOrder()
        {
            var progress = new TutorialProgress(_grid, _colony, _layout.Nest);
            BreakShaft(TutorialProgress.FingerBlocks);
            Tick(1f);

            Assert.IsTrue(progress.Refresh());
            Assert.AreEqual(TutorialStep.Whip, progress.Step);
            Assert.AreEqual(0, _colony.WhipAt(_colony.Queen.X, _grid.Height - 2, 3), "Chicote no céu vazio não atinge ninguém.");
            progress.Refresh();
            Assert.AreEqual(TutorialStep.Whip, progress.Step, "Chicotada sem formiga não conta.");
            Assert.Greater(WhipAroundQueen(), 0);
            Assert.IsTrue(progress.Refresh());
            Assert.AreEqual(TutorialStep.Profession, progress.Step);
            _colony.SetQueenPolicy(QueenMode.Specific, AntRole.Worker);
            progress.Refresh();
            Assert.AreEqual(TutorialStep.Profession, progress.Step, "O tipo do próximo ovo não é a função da rainha.");

            // A etapa pede a função da rainha no painel da colônia, não o tipo do próximo ovo (correção de 2026-12-10).
            _colony.QueenJob = QueenJob.Worker;
            Assert.IsTrue(progress.Refresh());
            Assert.AreEqual(TutorialStep.Dig, progress.Step);

            // Marcar a escavação basta; o tutorial não espera as formigas cavarem (pedido de 2026-12-14).
            int x = _colony.Queen.X, y = _grid.GetSurfaceY(x) - 6;
            Assert.IsTrue(_grid.SetMarked(x, y, true));
            Assert.IsTrue(progress.Refresh());
            Assert.AreEqual(TutorialStep.Priority, progress.Step);

            // TUDO ATIVO não mexe na ordem; uma seta, sim.
            _colony.Work.Reset(WorkPolicy.Jobs);
            progress.Refresh();
            Assert.AreEqual(TutorialStep.Priority, progress.Step);
            MoveAJobUp();
            Assert.IsTrue(progress.Refresh());
            Assert.AreEqual(TutorialStep.LeafRoom, progress.Step);
        }

        [Test]
        public void DiggingAndPaintingTheLeafRoom_LeadToCollect_WithTheObjectiveOnTheGrass()
        {
            var progress = new TutorialProgress(_grid, _colony, _layout.Nest);
            BreakShaft(TutorialProgress.FingerBlocks);
            WhipAroundQueen();
            _colony.QueenJob = QueenJob.Worker;
            MoveAJobUp();
            RectInt chamber = CarveChamber(8);
            progress.Refresh();
            Assert.AreEqual(TutorialStep.LeafRoom, progress.Step, "Com a escavação feita e a ordem mudada, a etapa seguinte é a sala de folhas.");

            // Pintar fora do que foi cavado não basta: a sala precisa de vão.
            int solidY = chamber.yMin - 2;
            Assert.IsTrue(_grid.SetWasteRoom(chamber.xMin, solidY, true, (byte)WasteMode.LeavesToNutrient));
            progress.Refresh();
            Assert.AreEqual(TutorialStep.LeafRoom, progress.Step);
            Assert.AreEqual(chamber.xMin, progress.Objective().x, 0.01f, "O objetivo vai para a sala já pintada.");

            for (int x = chamber.xMin; x < chamber.xMin + 4; x++)
                Assert.IsTrue(_grid.SetWasteRoom(x, chamber.yMin, true, (byte)WasteMode.LeavesToNutrient));
            progress.Refresh();
            Assert.AreEqual(TutorialStep.Collect, progress.Step);

            Vector2 objective = progress.Objective();
            Assert.AreEqual(CellMaterial.Grass, _grid.Get((int)objective.x, (int)objective.y), "Na coleta, o objetivo é a grama do chão.");
        }

        [Test]
        public void TheFirstLeafRoom_IsReadyAtOnce_WithItsWallsLined_AndOtherRoomsAreNot()
        {
            var progress = new TutorialProgress(_grid, _colony, _layout.Nest);
            BreakShaft(TutorialProgress.FingerBlocks);
            RectInt chamber = CarveChamber(8);
            // Uma parte da câmara: o resto dela fica como entrada larga, que numa sala comum impede a sala pronta.
            for (int x = chamber.xMin; x < chamber.xMin + 4; x++)
                Assert.IsTrue(_grid.SetWasteRoom(x, chamber.yMin, true, (byte)WasteMode.LeavesToNutrient));
            for (int x = chamber.xMax - 4; x < chamber.xMax; x++)
                Assert.IsTrue(_grid.SetWasteRoom(x, chamber.yMin, true, (byte)WasteMode.LeavesToWater));
            progress.Refresh();
            Assert.IsTrue(progress.TryGetLeafRoomCell(out Vector2Int leaf));
            Tick(1f);
            Assert.IsFalse(_grid.IsRoomFinished(leaf.x, leaf.y), "Sem a ajuda do tutorial, a sala ainda não está pronta.");

            _colony.MakeRoomReady(leaf.x, leaf.y);
            Tick(1f);
            Assert.IsTrue(_grid.IsRoomFinished(leaf.x, leaf.y), "A primeira sala de folhas fica pronta na hora.");
            Assert.AreEqual(1f, _colony.RoomRate(leaf.x, leaf.y), "Sala pronta produz a 100%.");
            Assert.AreNotEqual(0, _grid.GetLining(leaf.x, leaf.y - 1), "O piso embaixo dela já está rebocado.");
            Assert.IsFalse(_grid.IsRoomFinished(chamber.xMax - 1, chamber.yMin), "Só a sala do tutorial ganha a ajuda.");
        }

        [Test]
        public void TheReadyRoom_DigsEverythingInsideThePaint_AndWallsTheContour_LeavingOneEntrance()
        {
            BreakShaft(TutorialProgress.FingerBlocks);
            RectInt chamber = CarveChamber(8);
            // Área pintada maior que o vão: entra terra à esquerda e embaixo da câmara, e o resto da câmara fica fora.
            var paint = new RectInt(chamber.xMin - 2, chamber.yMin - 2, 8, 5);
            for (int y = paint.yMin; y < paint.yMax; y++)
            for (int x = paint.xMin; x < paint.xMax; x++)
                Assert.IsTrue(_grid.SetWasteRoom(x, y, true, (byte)WasteMode.LeavesToNutrient));
            Tick(1f);
            _colony.MakeRoomReady(chamber.xMin, chamber.yMin);
            Tick(1f);

            for (int y = paint.yMin; y < paint.yMax; y++)
            for (int x = paint.xMin; x < paint.xMax; x++)
            {
                Assert.IsFalse(_grid.IsSolid(x, y), $"Dentro da área pintada não sobra parede ({x},{y}).");
                Assert.IsTrue(_grid.IsRoomFinished(x, y), "A sala fica pronta.");
            }

            int open = 0;
            for (int y = paint.yMin - 1; y <= paint.yMax; y++)
            for (int x = paint.xMin - 1; x <= paint.xMax; x++)
            {
                if (paint.Contains(new Vector2Int(x, y)))
                    continue;
                if (!_grid.IsSolid(x, y))
                    open++;
                else if (RoomLining.CanLine(_grid.Get(x, y)) || CellMaterials.ToPacked(CellMaterial.Dirt) == _grid.Get(x, y))
                    Assert.AreNotEqual(0, _grid.GetLining(x, y), $"O contorno é parede rebocada ({x},{y}).");
            }
            Assert.That(open, Is.InRange(1, _colony.MaxEntranceWidth), "Fica uma entrada, estreita, no contorno.");
        }

        [Test]
        public void GivingTheQueenANutrient_CountsAsConsumed_AndShowsTheGain()
        {
            var progress = new TutorialProgress(_grid, _colony, _layout.Nest);
            int nutrients = _colony.Nutrients, total = _colony.TotalNutrients, shown = 0;
            _colony.QueenNutrientsCredited += (amount, _) => shown += amount;

            _colony.GiveQueenNutrients(1);

            Assert.AreEqual(nutrients + 1, _colony.Nutrients);
            Assert.AreEqual(total + 1, _colony.TotalNutrients, "A entrega do tutorial conta como nutriente comido.");
            Assert.AreEqual(1, shown, "O +1 dourado aparece.");
            // Com o nutriente entregue, a etapa da coleta e a do primeiro nutriente passam juntas.
            BreakShaft(TutorialProgress.FingerBlocks);
            WhipAroundQueen();
            _colony.QueenJob = QueenJob.Worker;
            MoveAJobUp();
            RectInt chamber = CarveChamber(8);
            for (int x = chamber.xMin; x < chamber.xMin + 4; x++)
                Assert.IsTrue(_grid.SetWasteRoom(x, chamber.yMin, true, (byte)WasteMode.LeavesToNutrient));
            progress.Refresh();
            Assert.AreEqual(TutorialStep.QueenRoom, progress.Step);
        }

        [Test]
        public void TheFingerStep_PointsJustBelowTheQueen()
        {
            var progress = new TutorialProgress(_grid, _colony, _layout.Nest);
            Assert.AreEqual(TutorialStep.Finger, progress.Step);
            Assert.AreEqual(new Vector2(_colony.Queen.X, _colony.Queen.Y - 2), progress.Objective(), "No Dedo, o objetivo é logo abaixo da rainha.");
        }

        [Test]
        public void WithoutATunnel_TheFingerBreaksTheGrassAnywhereTheQueenReaches_ThenOnlyNextToTheAnthill()
        {
            int qx = _colony.Queen.X;
            int far = qx + 12;
            Assert.AreEqual(CellMaterial.Grass, _grid.Get(far, _grid.GetSurfaceY(far)), "O chão da superfície é grama.");
            Assert.IsTrue(_colony.CanFingerBreak(qx - 1, _grid.GetSurfaceY(qx - 1)), "O chão embaixo do corpo da rainha quebra.");
            Assert.IsTrue(_colony.CanFingerBreak(far, _grid.GetSurfaceY(far)), "Sem túnel, qualquer grama ao alcance da rainha quebra.");

            BreakShaft(2);
            Tick(1f);
            Assert.Greater(_colony.UsableCells, 0, "O buraco aberto pelo Dedo já é formigueiro.");
            Assert.IsFalse(_colony.CanFingerBreak(far, _grid.GetSurfaceY(far)), "Com túnel, a grama longe dele volta a ser recusada.");
        }
    }
}
