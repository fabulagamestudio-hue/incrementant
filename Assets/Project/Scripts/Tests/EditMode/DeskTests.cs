using System;
using System.Collections.Generic;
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
    /// Carteiras da Escola (REQ-196, etapa 2; documento 53, decisões do desenvolvedor em 2026-12-11): a Escola ganha lugares de
    /// carteira como os berços, construídos com 2 pedras e 1 serapilheira pela comum e pela cuidadora. O posto é obrigatório:
    /// sem carteira pronta nenhuma aluna é chamada, as vagas são o menor entre a área e 1 por carteira, e a aluna fica na carteira.
    /// </summary>
    public sealed class DeskTests
    {
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(20, new Vector2Int(20, 2), 30, 35);
        const int SchoolMinX = 36, SchoolMaxX = 52;

        /// <summary>Primeiro passo (os lugares aparecem) e as carteiras restauradas prontas. Para os testes da Escola que não são da obra.</summary>
        internal static void BuildDesks(AntColony colony)
        {
            colony.Tick(Dt);
            var records = new List<AntColony.DeskRecord>();
            foreach (Desk d in colony.Desks)
                records.Add(AntColony.DeskRecord.Built(d.MouthX, d.MouthY));
            colony.RestoreDesks(records);
            colony.Tick(Dt);
        }

        /// <summary>Solo de terra até y = 20, corredor de x = 2 a 57 (y 1 a 8) e a Escola em x 36..51 (y 1 a 3), como em SchoolTests.</summary>
        static PixelGrid MakeWorld()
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
            return grid;
        }

        /// <summary>Depósito de construção (pedra) em x 10..14 e de serapilheira em x 20..24, com o bastante para todas as carteiras.</summary>
        static void StockDepots(PixelGrid grid)
        {
            for (int y = 1; y <= 3; y++)
            {
                for (int x = 10; x <= 14; x++)
                    Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Blocks, true));
                for (int x = 20; x <= 24; x++)
                    Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Litter, true));
            }
            for (int x = 10; x <= 14; x++)
            {
                Assert.IsTrue(grid.SetStored(x, 1, StoredItems.Of(CellMaterial.Rock)));
                Assert.IsTrue(grid.SetStored(x, 2, StoredItems.Of(CellMaterial.Rock)));
            }
            for (int x = 20; x <= 24; x++)
                Assert.IsTrue(grid.SetStored(x, 1, StoredItems.Litter));
        }

        static AntColony MakeColony(PixelGrid grid)
        {
            var colony = new AntColony(grid, new ColonySettings(), Layout, seed: 1);
            colony.Tree.Restore(QueenTree.LegacyMask | 1UL << (int)QueenNode.N0 | 1UL << (int)QueenNode.E0);
            colony.SetQueenPolicy(QueenMode.Paused, AntRole.Worker);
            return colony;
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

        [Test]
        public void TheSchool_GetsDeskSites_AndWithoutABuiltDesk_NoStudentIsCalled()
        {
            AntColony colony = MakeColony(MakeWorld());
            for (int i = 0; i < 10; i++)
                colony.Tick(Dt);

            Assert.GreaterOrEqual(colony.Desks.Count, 1, "48 células de vão: lugares de carteira.");
            Assert.LessOrEqual(colony.Desks.Count, 48 / AntColony.CellsPerDesk);
            Assert.AreEqual(0, colony.BuiltDesks, "Sem pedra nem serapilheira no mapa, as carteiras ficam em obra.");
            Assert.Greater(colony.SchoolAreaSlots, 0, "A área da Escola daria vagas.");
            Assert.AreEqual(0, colony.SchoolSlots, "Mas sem carteira pronta não há vaga de aluna.");
            Assert.IsTrue(colony.SchoolNeedsDesk);

            Assert.AreEqual(1, colony.AddSchoolOrder(AntRole.Worker, AntRole.Digger, 1), "O pedido entra na fila.");
            colony.Tick(Dt);
            Assert.AreEqual(0, colony.SchoolStudents, "Sem carteira, ninguém é chamado.");
        }

        [Test]
        public void Desks_AreBuiltWithTwoStonesAndOneLitter_SeveralAtTheSameTime()
        {
            PixelGrid grid = MakeWorld();
            StockDepots(grid);
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);

            Desk first = colony.Desks[0];
            Assert.IsFalse(first.Built, "A carteira começa em obra.");
            Assert.AreEqual(DeskNeed.Stone, first.Need, "Primeiro as pedras.");
            int mostAtOnce = 0;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                int started = 0;
                foreach (Desk d in colony.Desks)
                    started += !d.Built && d.Stone + d.Litter > 0 ? 1 : 0;
                mostAtOnce = Mathf.Max(mostAtOnce, started);
                return colony.DesksBuilt == colony.Desks.Count;
            }, 300f), "2 pedras e 1 serapilheira por carteira: todas ficam prontas.");
            Assert.GreaterOrEqual(mostAtOnce, 2, "Mais de uma carteira esteve em obra ao mesmo tempo.");
            colony.Tick(Dt);
            Assert.AreEqual(Mathf.Min(colony.SchoolAreaSlots, colony.BuiltDesks * Desk.Capacity), colony.SchoolSlots, "1 vaga por carteira pronta.");
        }

        [Test]
        public void TheDeskIsBuiltByTheNurse_AsWell()
        {
            PixelGrid grid = MakeWorld();
            StockDepots(grid);
            AntColony colony = MakeColony(grid);
            Ant nurse = colony.Spawn(AntRole.Nurse);
            bool nurseBuilt = false;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                nurseBuilt |= nurse.State == AntState.TendingDesk;
                return colony.BuiltDesks > 0;
            }, 300f), "Uma carteira fica pronta.");
            Assert.IsTrue(nurseBuilt, "A cuidadora levou item à obra.");
        }

        /// <summary>Primeiro passo e só o primeiro lugar, com a obra dada.</summary>
        static Desk StartDesk(AntColony colony, int stone, int litter)
        {
            colony.Tick(Dt);
            Desk first = colony.Desks[0];
            colony.RestoreDesks(new List<AntColony.DeskRecord>
            {
                new AntColony.DeskRecord { X = first.MouthX, Y = first.MouthY, Stone = (byte)stone, Litter = (byte)litter },
            });
            colony.Tick(Dt);
            return colony.Desks.First(d => d.MouthX == first.MouthX && d.MouthY == first.MouthY);
        }

        [Test]
        public void WithoutDepots_AStoneInHand_GoesToTheDesk()
        {
            // Começo sem depósito: a pedra recém-cavada vai à carteira antes do despejo.
            AntColony colony = MakeColony(MakeWorld());
            Ant carrier = colony.Spawn(AntRole.Worker);
            Desk desk = StartDesk(colony, stone: 0, litter: 0);
            Assert.AreEqual(DeskNeed.Stone, desk.Need);
            carrier.PickUp(CellMaterial.Rock, 128);
            carrier.State = AntState.Idle; // sai para entregar como quem acabou de cavar
            // As outras carteiras também estão em obra, sem nada: a pedra vai à mais perto.
            Assert.IsTrue(TickUntil(colony, () => colony.Desks.Sum(d => d.Stone) == 1, 120f), "A pedra na mão foi para uma carteira.");
            Assert.AreEqual(CellMaterial.Empty, carrier.Carried, "Não foi ao despejo.");
        }

        [Test]
        public void WithoutDepots_LitterInHand_GoesToTheDesk()
        {
            AntColony colony = MakeColony(MakeWorld());
            Ant carrier = colony.Spawn(AntRole.Worker);
            Desk desk = StartDesk(colony, stone: Desk.StoneCost, litter: 0);
            Assert.AreEqual(DeskNeed.Litter, desk.Need);
            carrier.PickUp(CellMaterial.Litter, 128);
            carrier.State = AntState.Idle; // sai para entregar como quem acabou de cavar
            Assert.IsTrue(TickUntil(colony, () => desk.Built, 120f), "A serapilheira na mão terminou a carteira.");
        }

        [Test]
        public void TheStudent_SitsAtABuiltDesk()
        {
            AntColony colony = MakeColony(MakeWorld());
            colony.Tick(Dt);
            BuildDesks(colony);
            colony.Work.SetEnabled(WorkSection.Nursery, false); // ninguém dá aula: a aluna só espera
            Assert.AreEqual(1, colony.AddSchoolOrder(AntRole.Worker, AntRole.Digger, 1));
            Ant student = null;
            Desk seat = null;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                student ??= colony.Ants.FirstOrDefault(a => a.SchoolTarget >= 0);
                seat = student == null ? null : colony.Desks.FirstOrDefault(d => d.Built && student.X == d.Access.x && student.Y == d.Access.y);
                return seat != null;
            }, 120f), "A aluna chega à frente de uma carteira pronta.");
            for (int i = 0; i < 50; i++)
                colony.Tick(Dt);
            Assert.AreEqual(seat.Access, new Vector2Int(student.X, student.Y), "E fica sentada nela.");
            Assert.AreEqual(AntState.Studying, student.State);
        }

        [Test]
        public void SchoolSlots_AreTheSmallerOfTheAreaAndTheBuiltDesks()
        {
            AntColony colony = MakeColony(MakeWorld());
            BuildDesks(colony);
            Assert.Greater(colony.BuiltDesks, 0);
            Assert.AreEqual(Mathf.Min(colony.SchoolAreaSlots, colony.BuiltDesks * Desk.Capacity), colony.SchoolSlots);

            var one = new List<AntColony.DeskRecord> { AntColony.DeskRecord.Built(colony.Desks[0].MouthX, colony.Desks[0].MouthY) };
            colony.RestoreDesks(one);
            colony.Tick(Dt);
            colony.Tick(Dt);
            Assert.AreEqual(1, colony.BuiltDesks);
            Assert.AreEqual(1, colony.SchoolSlots, "Uma carteira pronta: uma vaga.");
        }

        [Test]
        public void AnOldStudent_WithoutADesk_StillGraduates()
        {
            // Save de antes da carteira: a aluna que já estava na Escola termina a aula.
            AntColony colony = MakeColony(MakeWorld());
            colony.Tick(Dt);
            Ant worker = colony.Ants.First(a => a.Role == AntRole.Worker);
            int index = colony.Ants.ToList().IndexOf(worker);
            colony.RestoreSchool(new[] { new SchoolOrder { From = AntRole.Worker, To = AntRole.Digger, Count = 1 } },
                                 new[] { new AntColony.SchoolStudentRecord { Ant = index, To = (byte)AntRole.Digger, Progress = 0.5f } });
            Assert.IsTrue(TickUntil(colony, () => worker.Role == AntRole.Digger, 300f), "A aluna antiga se forma sem carteira.");
        }

        [Test]
        public void Desks_SurviveSaveAndLoad()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            Assert.GreaterOrEqual(colony.Desks.Count, 2);
            var records = new List<AntColony.DeskRecord>
            {
                AntColony.DeskRecord.Built(colony.Desks[0].MouthX, colony.Desks[0].MouthY),
                new AntColony.DeskRecord { X = colony.Desks[1].MouthX, Y = colony.Desks[1].MouthY, Stone = 1 },
            };
            colony.RestoreDesks(records);

            var rain = new RainSimulation(new RainSettings(), 3);
            var water = new WaterSimulation(new WaterSettings(), grid, 3);
            GameSnapshot snapshot = GameSnapshot.Capture(grid, colony, rain, water, 0, 3, 10.0);
            var stream = new MemoryStream();
            snapshot.Write(stream);
            stream.Position = 0;
            GameSnapshot read = GameSnapshot.Read(stream);
            var loadedGrid = new PixelGrid(grid.Width, grid.Height);
            for (int x = 0; x < grid.Width; x++)
                loadedGrid.SetSurfaceY(x, grid.GetSurfaceY(x));
            read.ApplyTo(loadedGrid);
            var loaded = new AntColony(loadedGrid, new ColonySettings(), Layout, seed: 3) { RaidsEnabled = false };
            read.ApplyTo(loaded);

            Assert.AreEqual(2, loaded.Desks.Count);
            Assert.IsTrue(loaded.Desks[0].Built, "A carteira pronta volta pronta (versão 59).");
            Assert.AreEqual(1, loaded.Desks[1].Stone, "A obra entregue volta.");
            Assert.AreEqual(0, loaded.Desks[1].Litter);
            loaded.Tick(Dt);
            Assert.AreEqual(records[0].X, loaded.Desks[0].MouthX, "As carteiras do save ficam no lugar.");
            Assert.AreEqual(1, loaded.BuiltDesks);
        }

        /// <summary>
        /// Tudo que está no monte de fora serve às obras (pedido do desenvolvedor em 2026-12-12): sem pedra guardada nem solta,
        /// a formiga sobe ao monte do despejo, cava a pedra solta e a leva à carteira.
        /// </summary>
        [Test]
        public void WithoutStoredStone_TheLooseRockOfTheOutsidePile_GoesToTheDesk()
        {
            PixelGrid grid = MakeWorld();
            // Poço do corredor até a superfície e o monte de pedra solta em cima do solo (y 21 e 22).
            for (int y = 9; y <= 20; y++)
                grid.Set(4, y, CellMaterial.Empty);
            int pileCells = 0;
            for (int x = 7; x <= 11; x++)
            for (int y = 21; y <= 22; y++)
            {
                grid.Set(x, y, CellMaterial.LooseRock);
                pileCells++;
            }
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);
            Assert.AreEqual(DeskNeed.Stone, colony.Desks[0].Need);

            Assert.IsTrue(TickUntil(colony, () => colony.Desks.Sum(d => d.Stone) >= 2, 300f),
                "A pedra solta do monte chega às carteiras.");
            int left = 0;
            for (int x = 7; x <= 11; x++)
            for (int y = 21; y <= 22; y++)
                left += grid.Get(x, y) == CellMaterial.LooseRock ? 1 : 0;
            Assert.Less(left, pileCells, "A pedra saiu do monte.");
        }
    }
}
