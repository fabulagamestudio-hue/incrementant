using System.IO;
using System.Linq;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Escola (REQ-112, documento 50): o jogador pede "N formigas de A → B", a colônia chama as formigas (primeiro as que não
    /// fazem o trabalho da classe) e a aula avança como a cria no berçário, só com quem cuida dentro da sala.
    /// </summary>
    public sealed class SchoolTests
    {
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(20, new Vector2Int(20, 2), 30, 35);
        const int SchoolMinX = 36, SchoolMaxX = 52;

        static PixelGrid MakeWorld(bool nursery = false)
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
            for (int x = SchoolMinX; x < SchoolMaxX; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetSchoolRoom(x, y, true));
            if (nursery)
            {
                for (int x = 6; x < 20; x++)
                for (int y = 1; y <= 3; y++)
                    Assert.IsTrue(grid.SetNurseryRoom(x, y, true));
            }
            return grid;
        }

        static AntColony MakeColony(PixelGrid grid)
        {
            var colony = new AntColony(grid, new ColonySettings(), Layout, seed: 1);
            colony.Tree.Restore(QueenTree.LegacyMask | 1UL << (int)QueenNode.N0 | 1UL << (int)QueenNode.E0);
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            Tick(colony, 1f);
            DeskTests.BuildDesks(colony); // REQ-196 etapa 2: sem carteira pronta nenhuma aluna é chamada
            return colony;
        }

        static void Tick(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }

        [Test]
        public void TheOrder_IsCappedToTheAntsOfTheClass_AndNeedsAnUnlockedTarget()
        {
            AntColony colony = MakeColony(MakeWorld());
            int workers = colony.CountOf(AntRole.Worker);

            Assert.AreEqual(0, colony.AddSchoolOrder(AntRole.Worker, AntRole.Soldier, 1), "Soldado ainda não liberado: o pedido não entra.");
            Assert.AreEqual(0, colony.AddSchoolOrder(AntRole.Worker, AntRole.Worker, 1), "Origem e destino iguais não entram.");
            Assert.AreEqual(workers, colony.AddSchoolOrder(AntRole.Worker, AntRole.Digger, workers + 5), "O pedido não passa das formigas de origem.");
            Assert.AreEqual(0, colony.AddSchoolOrder(AntRole.Worker, AntRole.Nurse, 1), "As comuns já estão todas em um pedido.");
            Assert.AreEqual(1, colony.SchoolOrders.Count);
        }

        [Test]
        public void AStudent_GoesToTheSchool_AndChangesClass_WhenANurseTendsHer()
        {
            AntColony colony = MakeColony(MakeWorld());
            colony.Spawn(AntRole.Nurse);
            int workers = colony.CountOf(AntRole.Worker);
            Assert.AreEqual(1, colony.AddSchoolOrder(AntRole.Worker, AntRole.Digger, 1));

            bool sawStudyingInside = false, sawTeaching = false;
            for (float t = 0f; t < 120f && colony.CountOf(AntRole.Digger) == 0; t += Dt)
            {
                colony.Tick(Dt);
                foreach (Ant ant in colony.Ants)
                {
                    sawStudyingInside |= ant.State == AntState.Studying && ant.X >= SchoolMinX && ant.X < SchoolMaxX;
                    sawTeaching |= ant.State == AntState.Teaching;
                }
            }

            Assert.IsTrue(sawStudyingInside, "A aluna vai até a Escola.");
            Assert.IsTrue(sawTeaching, "Alguém cuida dela na sala.");
            Assert.AreEqual(1, colony.CountOf(AntRole.Digger), "Com a aula completa, a formiga vira escavadora.");
            Assert.AreEqual(workers - 1, colony.CountOf(AntRole.Worker));
            Assert.AreEqual(0, colony.SchoolOrders.Count, "O pedido atendido sai da fila.");
            Assert.IsTrue(colony.Ants.All(a => a.SchoolTarget < 0), "Ninguém mais é aluna.");
        }

        [Test]
        public void WithoutAnyoneTending_TheLessonDoesNotAdvance()
        {
            AntColony colony = MakeColony(MakeWorld());
            colony.Work.SetEnabled(WorkSection.Nursery, false); // ninguém vai cuidar da Escola
            colony.AddSchoolOrder(AntRole.Worker, AntRole.Digger, 1);

            Tick(colony, 60f);
            Ant student = colony.Ants.Single(a => a.SchoolTarget >= 0);
            Assert.AreEqual(AntState.Studying, student.State, "Ela espera na Escola, sem trabalhar.");
            Assert.IsTrue(student.X >= SchoolMinX && student.X < SchoolMaxX, "E espera dentro da sala.");
            Assert.AreEqual(0f, student.SchoolProgress, 1e-5f, "Sem ninguém cuidando, a aula não avança.");
            Assert.AreEqual(0, colony.CountOf(AntRole.Digger));
        }

        [Test]
        public void CommonAnts_AlsoTeach_WithoutANurse()
        {
            AntColony colony = MakeColony(MakeWorld());
            colony.AddSchoolOrder(AntRole.Worker, AntRole.Digger, 1);

            for (float t = 0f; t < 180f && colony.CountOf(AntRole.Digger) == 0; t += Dt)
                colony.Tick(Dt);
            Assert.AreEqual(1, colony.CountOf(AntRole.Digger), "A comum também cuida da aluna (mais devagar).");
        }

        [Test]
        public void TheAntOutOfHerRole_IsCalledBeforeTheOneDoingIt()
        {
            AntColony colony = MakeColony(MakeWorld(nursery: true));
            colony.Spawn(AntRole.Nurse);
            colony.Spawn(AntRole.Nurse);
            // Uma pupa só: chama uma formiga ao berçário; a outra cuidadora fica sem trabalho do papel.
            colony.RestoreBrood(new[] { new BroodRecord { Role = AntRole.Worker, Stage = BroodStage.Pupa, Remaining = 1000f } }, 0f);
            Tick(colony, 20f);
            Ant[] nurses = colony.Ants.Where(a => a.Role == AntRole.Nurse).ToArray();
            Ant working = nurses.FirstOrDefault(a => a.State == AntState.Tending || a.State == AntState.MovingBrood);
            Assume.That(working, Is.Not.Null, "Uma cuidadora está no berçário.");
            Ant other = nurses.First(a => a != working);
            Assume.That(other.State != AntState.Tending && other.State != AntState.MovingBrood, "A outra não está no berçário.");

            colony.AddSchoolOrder(AntRole.Nurse, AntRole.Worker, 1);
            colony.Tick(Dt);

            Assert.Less(working.SchoolTarget, 0, "A que cuida do berçário (no papel) fica.");
            Assert.AreEqual((int)AntRole.Worker, other.SchoolTarget, "A que estava fora do papel é chamada primeiro.");
        }

        [Test]
        public void CancellingTheOrder_SendsTheStudentBack_WithTheOldClass_AndNoProgress()
        {
            AntColony colony = MakeColony(MakeWorld());
            colony.Spawn(AntRole.Nurse);
            colony.AddSchoolOrder(AntRole.Worker, AntRole.Digger, 1);
            Ant student = null;
            for (float t = 0f; t < 60f && (student == null || student.SchoolProgress <= 0f); t += Dt)
            {
                colony.Tick(Dt);
                student = colony.Ants.FirstOrDefault(a => a.SchoolTarget >= 0);
            }
            Assume.That(student != null && student.SchoolProgress > 0f, "A aula começou.");

            colony.CancelSchoolOrder(0);

            Assert.AreEqual(0, colony.SchoolOrders.Count);
            Assert.AreEqual(-1, student.SchoolTarget);
            Assert.AreEqual(0f, student.SchoolProgress, "Cancelada, a aluna perde o progresso.");
            Assert.AreEqual(AntRole.Worker, student.Role, "Ela volta com a classe antiga.");
            Tick(colony, 2f);
            Assert.AreNotEqual(AntState.Studying, student.State, "E volta ao trabalho.");
        }

        [Test]
        public void WithFreeSlots_TheOrderCallsAllItsAnts()
        {
            AntColony colony = MakeColony(MakeWorld());
            colony.AddSchoolOrder(AntRole.Worker, AntRole.Digger, 2);
            colony.Tick(Dt);
            Assert.AreEqual(2, colony.SchoolStudents, "Duas vagas livres: as duas são chamadas.");
            Assert.AreEqual(2, colony.EnrolledFor(AntRole.Worker, AntRole.Digger));
        }

        [Test]
        public void SchoolOrdersAndStudents_SurviveSaveAndLoad()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Spawn(AntRole.Nurse);
            colony.AddSchoolOrder(AntRole.Worker, AntRole.Digger, 2);
            Ant student = null;
            for (float t = 0f; t < 60f && (student == null || student.SchoolProgress <= 0f); t += Dt)
            {
                colony.Tick(Dt);
                student = colony.Ants.FirstOrDefault(a => a.SchoolTarget >= 0 && a.SchoolProgress > 0f);
            }
            Assume.That(student, Is.Not.Null, "A aula começou.");
            int index = colony.Ants.ToList().IndexOf(student);
            float progress = student.SchoolProgress;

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
            var loaded = new AntColony(loadedGrid, new ColonySettings(), Layout, seed: 5);
            read.ApplyTo(loaded);

            Assert.AreEqual(grid.SchoolRoomCount, loadedGrid.SchoolRoomCount, "A Escola pintada volta.");
            Assert.AreEqual(1, loaded.SchoolOrders.Count);
            Assert.AreEqual(AntRole.Worker, loaded.SchoolOrders[0].From);
            Assert.AreEqual(AntRole.Digger, loaded.SchoolOrders[0].To);
            Assert.AreEqual(2, loaded.SchoolOrders[0].Count);
            Ant back = loaded.Ants[index];
            Assert.AreEqual((int)AntRole.Digger, back.SchoolTarget, "A aluna volta matriculada.");
            Assert.AreEqual(progress, back.SchoolProgress, 1e-5f, "Com o progresso que tinha.");
            Assert.AreEqual(AntState.Idle, back.State, "Volta ociosa e vai de novo à Escola.");
        }

        // ---------------------------------------------------------------- árvore da Escola (etapa 5, 2026-12-05)

        static void Own(AntColony colony, params string[] lines)
        {
            var ids = new System.Collections.Generic.List<string>();
            var levels = new System.Collections.Generic.List<int>();
            foreach (string line in lines)
            {
                if (UpgradeCatalog.Find(line + "1") == null)
                {
                    ids.Add(line);
                    levels.Add(1);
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

        [Test]
        public void SchoolTree_NodesSitInTheSchoolColumn_AfterTheSchoolChamber()
        {
            foreach (string id in new[] { "ETM1", "EQT1", "EMS1", "EME" })
            {
                UpgradeDef def = UpgradeCatalog.Get(id);
                Assert.AreEqual(UpgradeDomain.School, def.Domain, id);
                Assert.AreEqual("ES", def.Requires[0].Id, $"{id} vem depois da câmara da Escola.");
                Assert.IsTrue(UpgradeCatalog.IsLive(id), $"{id} tem sistema.");
            }
            Assert.IsNull(UpgradeCatalog.Find("ETM4"), "Turma maior tem 3 etapas.");
            Assert.IsNull(UpgradeCatalog.Find("EMS4"), "Mestra tem 3 etapas.");
            Assert.IsNotNull(UpgradeCatalog.Find("EQT5"), "Cheiro forte tem 5 etapas.");
        }

        [Test]
        public void BiggerClass_OpensMoreStudentSlots()
        {
            AntColony colony = MakeColony(MakeWorld());
            int before = colony.SchoolSlots;
            Own(colony, "ETM");
            Assert.AreEqual(3, before, "48 células ÷ 16.");
            Assert.AreEqual(4, colony.SchoolSlots, "48 células ÷ 10 com as 3 etapas.");
        }

        [Test]
        public void StrongScent_ShortensTheLesson()
        {
            AntColony colony = MakeColony(MakeWorld());
            float before = colony.SchoolSeconds;
            Own(colony, "EQT");
            Assert.AreEqual(new ColonySettings().SchoolSeconds, before, 1e-4f);
            Assert.AreEqual(before * Mathf.Pow(0.92f, 5), colony.SchoolSeconds, 1e-3f, "−4% por nível, 2 níveis por etapa.");
        }

        [Test]
        public void Teacher_LetsEachNurseCoverMoreStudents()
        {
            AntColony colony = MakeColony(MakeWorld());
            int care = colony.CareCapacity(AntRole.Nurse);
            Own(colony, "EMS");
            Assert.AreEqual(care + 3, colony.TeachCapacity(AntRole.Nurse), "+1 aluna por etapa.");
            Assert.AreEqual(colony.CareCapacity(AntRole.Worker), colony.TeachCapacity(AntRole.Worker), "A comum não muda.");
            Assert.AreEqual(care, colony.CareCapacity(AntRole.Nurse), "O berçário não muda.");
        }

        [Test]
        public void Memory_KeepsTheProgressOfACancelledStudent_ForTheSameClass()
        {
            AntColony colony = MakeColony(MakeWorld());
            Own(colony, "EME", "ETM");
            colony.Spawn(AntRole.Nurse);
            colony.AddSchoolOrder(AntRole.Worker, AntRole.Digger, 1);
            Ant student = null;
            for (float t = 0f; t < 60f && (student == null || student.SchoolProgress <= 0.05f); t += Dt)
            {
                colony.Tick(Dt);
                student = colony.Ants.FirstOrDefault(a => a.SchoolTarget >= 0);
            }
            Assume.That(student != null && student.SchoolProgress > 0.05f, "A aula começou.");
            float progress = student.SchoolProgress;

            colony.CancelSchoolOrder(0);
            Assert.AreEqual(-1, student.SchoolTarget);
            Assert.AreEqual((int)AntRole.Digger, student.SchoolMemoryTarget, "Com a Memória, ela guarda a classe.");
            Assert.AreEqual(progress, student.SchoolMemory, 1e-5f, "E o progresso.");

            // Logo depois de cancelada ela está ociosa (fora da função) e guardou progresso: é a primeira chamada.
            colony.AddSchoolOrder(AntRole.Worker, AntRole.Digger, 1);
            colony.Tick(Dt);
            Assert.AreEqual((int)AntRole.Digger, student.SchoolTarget, "Ela volta à Escola antes das outras.");
            Assert.GreaterOrEqual(student.SchoolProgress, progress - 1e-5f, "Com o progresso que guardou.");
            Assert.AreEqual(-1, student.SchoolMemoryTarget, "A memória foi usada.");
        }

        [Test]
        public void WithoutMemory_TheCancelledStudentKeepsNothing()
        {
            AntColony colony = MakeColony(MakeWorld());
            colony.Spawn(AntRole.Nurse);
            colony.AddSchoolOrder(AntRole.Worker, AntRole.Digger, 1);
            Ant student = null;
            for (float t = 0f; t < 60f && (student == null || student.SchoolProgress <= 0f); t += Dt)
            {
                colony.Tick(Dt);
                student = colony.Ants.FirstOrDefault(a => a.SchoolTarget >= 0);
            }
            Assume.That(student != null && student.SchoolProgress > 0f, "A aula começou.");
            colony.CancelSchoolOrder(0);
            Assert.AreEqual(-1, student.SchoolMemoryTarget);
            Assert.AreEqual(0f, student.SchoolMemory);
        }

        [Test]
        public void TheMemory_SurvivesSaveAndLoad()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            Ant ant = colony.Ants.First(a => a.Role == AntRole.Worker);
            int index = colony.Ants.ToList().IndexOf(ant);
            ant.SchoolMemoryTarget = (int)AntRole.Digger;
            ant.SchoolMemory = 0.4f;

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
            var loaded = new AntColony(loadedGrid, new ColonySettings(), Layout, seed: 5);
            read.ApplyTo(loaded);

            Assert.AreEqual((int)AntRole.Digger, loaded.Ants[index].SchoolMemoryTarget);
            Assert.AreEqual(0.4f, loaded.Ants[index].SchoolMemory, 1e-5f);
        }
    }
}
