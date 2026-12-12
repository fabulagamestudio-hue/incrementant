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
    /// Hospital e médica (REQ-142 e REQ-143, pedido do desenvolvedor em 2026-12-07): com cama, a formiga morta em combate vai
    /// para o hospital em vez da rainha; a médica a trata com 3 doses de 1 nutriente da rainha (começo, meio e fim) e ela volta
    /// viva. Camas cheias: o corpo espera no chão do hospital. Sem médica: o corpo espera na cama. As camas são construídas
    /// como as estações da cozinha, com 3 pedras, 1 areia e 1 nutriente da rainha (pedido do desenvolvedor em 2026-12-07).
    /// </summary>
    public sealed class HospitalTests
    {
        const float Dt = 0.1f;
        const int Floor = 3;
        const int HospitalX = 28;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        [Test]
        public void Bed_IsBuiltWithStoneSandAndTheQueensNutrient_ByCommonWorkers()
        {
            PixelGrid grid = MakeWorld();
            PaintHospital(grid);
            for (int x = 12; x <= 18; x++)
            for (int y = Floor; y <= Floor + 2; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Blocks, true));
            for (int x = 20; x <= 26; x++)
            for (int y = Floor; y <= Floor + 2; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Sand, true));
            for (int i = 0; i < 3; i++)
                Assert.IsTrue(grid.SetStored(13 + i * 2, Floor, StoredItems.Of(CellMaterial.Rock)));
            Assert.IsTrue(grid.SetStored(21, Floor, StoredItems.Sand));
            AntColony colony = MakeColony(grid);
            colony.Spawn(AntRole.Worker);
            colony.Spawn(AntRole.Worker);
            colony.Tick(Dt);

            Assert.AreEqual(1, colony.Beds.Count, "21 células de vão: 1 lugar de cama.");
            Bed bed = colony.Beds[0];
            Assert.IsFalse(bed.Built, "A cama começa em obra.");
            Assert.AreEqual(BedNeed.Stone, bed.Need);
            int nutrients = colony.Nutrients;
            Assert.IsTrue(TickUntil(colony, () => colony.BedsBuilt == 1, 300f), "As comuns levam 3 pedras, 1 areia e 1 nutriente.");
            Assert.IsTrue(bed.Built);
            Assert.AreEqual(1, colony.BuiltBeds);
            Assert.AreEqual(nutrients - 1, colony.Nutrients, "O nutriente da obra sai do saldo da rainha.");
            Assert.AreEqual(StoredItems.None, grid.GetStored(13, Floor), "A pedra saiu do depósito.");
            Assert.AreEqual(StoredItems.None, grid.GetStored(21, Floor), "A areia saiu do depósito.");
        }

        [Test]
        public void SeveralBeds_AreBuiltAtTheSameTime()
        {
            // Decisão do desenvolvedor em 2026-12-12 (no lugar da de 2026-12-07, uma por vez): várias camas em obra ao mesmo
            // tempo, cada uma com um item por vez.
            PixelGrid grid = MakeWorld();
            PaintHospital(grid, 12);
            for (int x = 12; x <= 18; x++)
            for (int y = Floor; y <= Floor + 2; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Blocks, true));
            for (int x = 20; x <= 26; x++)
            for (int y = Floor; y <= Floor + 2; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Sand, true));
            // 3 pedras e 1 areia por lugar (36 células de vão: 3 lugares).
            for (int i = 0; i < 3; i++)
            {
                for (int y = Floor; y <= Floor + 2; y++)
                    Assert.IsTrue(grid.SetStored(13 + i * 2, y, StoredItems.Of(CellMaterial.Rock)));
                Assert.IsTrue(grid.SetStored(21 + i * 2, Floor, StoredItems.Sand));
            }
            AntColony colony = MakeColony(grid);
            for (int i = 0; i < 4; i++)
                colony.Spawn(AntRole.Worker);
            colony.Tick(Dt);

            Assert.GreaterOrEqual(colony.Beds.Count, 2, "36 células de vão: mais de um lugar de cama.");
            int mostAtOnce = 0;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                int started = 0;
                foreach (Bed b in colony.Beds)
                    started += !b.Built && b.Stone + b.Sand + b.Nutrient > 0 ? 1 : 0;
                mostAtOnce = Mathf.Max(mostAtOnce, started);
                return colony.BedsBuilt == colony.Beds.Count;
            }, 300f), "Com o material de todas, todas as camas ficam prontas.");
            Assert.GreaterOrEqual(mostAtOnce, 2, "Mais de uma cama esteve em obra ao mesmo tempo.");

        }


        [Test]
        public void WhileTheBedIsBeingBuilt_TheDeadGoToTheQueen()
        {
            PixelGrid grid = MakeWorld();
            PaintHospital(grid);
            AntColony colony = MakeColony(grid);
            colony.Spawn(AntRole.Medic);
            colony.Spawn(AntRole.Worker);
            Ant victim = colony.Spawn(AntRole.Soldier);
            colony.Tick(Dt);
            Assert.IsFalse(colony.Beds[0].Built, "Sem pedra nem areia no mapa, a cama fica em obra.");
            victim.Wounds = 1000f;
            Assert.IsTrue(TickUntil(colony, () => colony.AntCorpsesEaten == 1, 300f), "Sem cama pronta, o corpo vai para a rainha.");
            Assert.AreEqual(0, colony.AntsHealed);
        }

        [Test]
        public void ADeadAnt_IsLaidInABed_AndTheMedicTreatsIt_UntilItComesBackAlive()
        {
            PixelGrid grid = MakeWorld();
            PaintHospital(grid);
            AntColony colony = MakeColony(grid);
            colony.Spawn(AntRole.Medic);
            colony.Spawn(AntRole.Worker);
            Ant victim = colony.Spawn(AntRole.Soldier);
            BuildBeds(colony);
            Assert.AreEqual(1, colony.Beds.Count, "21 células de vão: 1 cama.");
            int alive = colony.Ants.Count;
            int nutrients = colony.Nutrients;

            victim.Wounds = 1000f;
            colony.Tick(Dt);
            Assert.AreEqual(alive - 1, colony.Ants.Count);
            Assert.AreEqual(1, colony.AntCorpses.Count);

            bool inBed = false;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                inBed |= colony.AntCorpses.Count > 0 && colony.AntCorpses[0].Bed != null;
                return colony.AntsHealed == 1;
            }, 400f), "A médica dá as 3 doses e a formiga volta.");
            Assert.IsTrue(inBed, "O corpo foi deitado na cama.");
            Assert.AreEqual(0, colony.AntCorpsesEaten, "Com hospital, a rainha não come o corpo.");
            Assert.AreEqual(0, colony.AntCorpses.Count);
            Assert.AreEqual(alive, colony.Ants.Count, "A formiga voltou viva.");
            Assert.AreEqual(1, CountRole(colony, AntRole.Soldier), "Do mesmo papel.");
            Assert.AreEqual(nutrients - 3, colony.Nutrients, "3 doses de 1 nutriente, tiradas da rainha.");
        }

        [Test]
        public void WithoutAMedic_TheAntWaitsInBed_WithoutTreatment()
        {
            PixelGrid grid = MakeWorld();
            PaintHospital(grid);
            AntColony colony = MakeColony(grid);
            colony.Spawn(AntRole.Worker);
            Ant victim = colony.Spawn(AntRole.Worker);
            BuildBeds(colony);
            victim.Wounds = 1000f;

            Assert.IsTrue(TickUntil(colony, () => colony.AntCorpses.Count == 1 && colony.AntCorpses[0].Bed != null, 200f),
                          "A comum leva o corpo à cama.");
            TickFor(colony, 60f);
            AntCorpse c = colony.AntCorpses[0];
            Assert.IsNotNull(c.Bed, "Continua na cama.");
            Assert.AreEqual(0, c.Doses, "Só a médica dá dose.");
            Assert.AreEqual(0f, c.Treated, 1e-4f, "Sem a primeira dose, o tratamento não começa.");
            Assert.IsTrue(colony.NeedsDose(c));
            Assert.AreEqual(1, colony.PatientsWaitingDose);
            Assert.AreEqual(0, colony.AntCorpsesEaten);
        }

        [Test]
        public void WithTheBedsFull_TheCorpseWaitsOnTheHospitalFloor()
        {
            PixelGrid grid = MakeWorld();
            PaintHospital(grid);
            AntColony colony = MakeColony(grid);
            colony.Spawn(AntRole.Worker);
            Ant first = colony.Spawn(AntRole.Worker);
            Ant second = colony.Spawn(AntRole.Carrier);
            BuildBeds(colony);
            first.Wounds = 1000f;
            second.Wounds = 1000f;

            Assert.IsTrue(TickUntil(colony, () => colony.PatientsWaitingBed == 1 && colony.Beds[0].Patient != null, 300f),
                          "Um corpo na cama e o outro no chão do hospital.");
            TickFor(colony, 30f);
            Assert.AreEqual(2, colony.AntCorpses.Count);
            Assert.AreEqual(0, colony.AntCorpsesEaten, "Esperando cama, o corpo não vai para a rainha.");
            Assert.AreEqual(1, colony.PatientsWaitingBed);
            foreach (AntCorpse c in colony.AntCorpses)
                if (c.Bed == null)
                {
                    Assert.IsNull(c.Carrier);
                    Assert.AreEqual(StorageKind.Hospital, grid.GetStorageRoom(c.X, c.Y));
                }
        }

        /// <summary>
        /// KI-099: o corpo no chão do hospital não entra no campo do combate (antes, cada cama que vagava virava a fila de quem
        /// retira corpos para o hospital e a cama ocupada a virava de volta); quando a cama vaga, vai para ela pela passagem.
        /// </summary>
        [Test]
        public void TheCorpseOnTheHospitalFloor_StaysOutOfTheWasteWork_AndGoesToTheBedWhenItFrees()
        {
            PixelGrid grid = MakeWorld();
            PaintHospital(grid);
            AntColony colony = MakeColony(grid);
            colony.Spawn(AntRole.Medic);
            colony.Spawn(AntRole.Worker);
            Ant first = colony.Spawn(AntRole.Soldier);
            Ant second = colony.Spawn(AntRole.Carrier);
            BuildBeds(colony);
            first.Wounds = 1000f;
            second.Wounds = 1000f;

            Assert.IsTrue(TickUntil(colony, () => colony.PatientsWaitingBed == 1 && colony.Beds[0].Patient != null, 300f),
                          "Um corpo na cama e o outro no chão do hospital.");
            int wasteWanted = 0;
            Assert.IsTrue(TickUntil(colony, () =>
            {
                wasteWanted = Mathf.Max(wasteWanted, colony.SectionWanted(WorkSection.Waste));
                return colony.AntsHealed == 1 && colony.PatientsWaitingBed == 0 && colony.Beds[0].Patient != null;
            }, 600f), "A primeira volta viva e o corpo do chão vai para a cama que vagou.");
            Assert.AreEqual(0, wasteWanted, "O corpo do chão nunca virou trabalho do campo do combate.");
            Assert.AreEqual(0, colony.AntCorpsesEaten);
        }

        [Test]
        public void HospitalBedsAndTreatment_SurviveSaveAndLoad()
        {
            PixelGrid grid = MakeWorld();
            PaintHospital(grid);
            AntColony colony = MakeColony(grid);
            BuildBeds(colony);
            Bed bed = colony.Beds[0];
            colony.RestoreAntCorpses(new[]
            {
                new AntCorpseRecord
                {
                    X = bed.MouthX, Y = bed.MouthY, FacingX = 1, Role = (byte)AntRole.Digger, Value = 7, InBed = true, Doses = 2,
                    Treated = 25f,
                },
            });
            Assert.AreSame(bed, colony.AntCorpses[0].Bed);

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
            var loaded = new AntColony(loadedGrid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 3) { RaidsEnabled = false };
            read.ApplyTo(loaded);

            Assert.AreEqual(1, loaded.Beds.Count);
            Assert.IsTrue(loaded.Beds[0].Built, "A obra entregue vai no save (versão 49).");
            Assert.AreEqual(1, loaded.AntCorpses.Count);
            AntCorpse c = loaded.AntCorpses[0];
            Assert.AreSame(loaded.Beds[0], c.Bed, "Volta deitado na cama.");
            Assert.AreSame(c, loaded.Beds[0].Patient);
            Assert.AreEqual(2, c.Doses);
            Assert.AreEqual(25f, c.Treated, 1e-3f);
            Assert.AreEqual(AntRole.Digger, c.Role);
        }

        [Test]
        public void TheHospital_WaitsForTheFirstRaid_AndTheMedicIsUnlockedByM0()
        {
            UpgradeDef hospital = UpgradeCatalog.Find("HO");
            Assert.IsNotNull(hospital);
            Assert.AreEqual(PaintRoom.Hospital, hospital.Unlocks);
            Assert.AreEqual(UpgradeCondition.FirstRaid, hospital.Condition);
            UpgradeDef medic = UpgradeCatalog.Find("M0");
            Assert.IsNotNull(medic);
            Assert.AreEqual(QueenNode.M0, QueenTree.UnlockNodeOf(AntRole.Medic));
            Assert.AreEqual(QueenJob.Medic, QueenJobs.Of(AntRole.Medic));

            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            Assert.IsFalse(colony.Tree.IsRoleUnlocked(AntRole.Medic));
            Assert.AreEqual(0, colony.AutomaticNeed(AntRole.Medic));
            PaintHospital(grid);
            colony.Tick(Dt);
            Assert.AreEqual(1, colony.AutomaticNeed(AntRole.Medic), "Com o hospital pintado, uma médica.");
        }

        [Test]
        public void MedicLines_SitInTheHospitalColumn_AndFeedTheEffects()
        {
            foreach (string id in new[] { "MVL1", "MRP1", "MDE1", "VM" })
            {
                Assert.AreEqual(UpgradeDomain.Hospital, UpgradeCatalog.Get(id).Domain, id);
                Assert.AreEqual("M0", UpgradeCatalog.Get(id).Requires[0].Id, id + " sai do M0.");
            }
            Assert.IsNotNull(UpgradeCatalog.Find("MRP5"), "O repouso tem 5 etapas.");
            Assert.IsNull(UpgradeCatalog.Find("MDE4"), "A dose econômica tem 3 etapas.");

            AntColony colony = MakeColony(MakeWorld());
            Assert.AreEqual(1f, colony.Effects.TreatTime);
            Assert.AreEqual(0f, colony.Effects.FreeDoseChance);
            Buy(colony, "MVL", "MRP", "MDE", "VM");
            UpgradeEffects e = colony.Effects;
            Assert.AreEqual(1.5f, e.MedicSpeedRate, 1e-4f, "MVL: +5% por nível somado.");
            Assert.AreEqual(Mathf.Pow(0.9f, 5), e.TreatTime, 1e-4f, "MRP: −5% por nível (−10% por etapa de 2 níveis).");
            Assert.AreEqual(0.3f, e.FreeDoseChance, 1e-4f, "MDE: +10 pontos por etapa.");
            Assert.AreEqual(1.5f, colony.RoleSpeedFactor(AntRole.Medic) / AntRoles.SpeedFactor(AntRole.Medic), 1e-3f);
            Assert.Less(e.EggCostFactor(AntRole.Medic), 1f, "VM barateia o ovo da médica.");
        }

        [Test]
        public void BedRest_MRP_HealsFaster()
        {
            float Treat(bool rest)
            {
                PixelGrid grid = MakeWorld();
                PaintHospital(grid);
                AntColony colony = MakeColony(grid);
                if (rest)
                    Buy(colony, "MRP");
                colony.Spawn(AntRole.Medic);
                colony.Spawn(AntRole.Worker);
                Ant victim = colony.Spawn(AntRole.Soldier);
                BuildBeds(colony);
                victim.Wounds = 1000f;
                float t = 0f;
                // Só o tempo em que o tratamento anda: na cama e sem esperar dose (a caminhada da médica fica de fora).
                Assert.IsTrue(TickUntil(colony, () =>
                {
                    if (colony.AntCorpses.Count > 0 && colony.AntCorpses[0].Bed != null && !colony.NeedsDose(colony.AntCorpses[0]))
                        t += Dt;
                    return colony.AntsHealed == 1;
                }, 400f));
                return t;
            }
            float slow = Treat(false), fast = Treat(true);
            Assert.AreEqual(Mathf.Pow(0.9f, 5), fast / slow, 0.03f, $"sem MRP {slow:0.0} s, com {fast:0.0} s");
        }

        [Test]
        public void ThriftyDose_MDE_GivesTheNutrientBackToTheQueen()
        {
            PixelGrid grid = MakeWorld();
            PaintHospital(grid);
            AntColony colony = MakeColony(grid);
            colony.Spawn(AntRole.Medic);
            colony.Spawn(AntRole.Worker);
            Ant victim = colony.Spawn(AntRole.Soldier);
            BuildBeds(colony);
            // A linha chega a 30%; aqui a chance vai a 100% para o resultado não depender do sorteio.
            colony.Effects.FreeDoseChance = 1f;
            int nutrients = colony.Nutrients;
            victim.Wounds = 1000f;
            Assert.IsTrue(TickUntil(colony, () => colony.AntsHealed == 1, 400f));
            Assert.AreEqual(nutrients, colony.Nutrients, "As 3 doses saíram de graça.");
        }

        static void Buy(AntColony colony, params string[] lines)
        {
            var ids = new System.Collections.Generic.List<string>();
            var levels = new System.Collections.Generic.List<int>();
            foreach (string line in lines)
            {
                if (UpgradeCatalog.Find(line) is UpgradeDef single) // galeria solta (o ovo, VM)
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

        /// <summary>Primeiro passo (os lugares de cama aparecem) e as camas restauradas prontas, como num save com a obra feita.</summary>
        static void BuildBeds(AntColony colony)
        {
            colony.Tick(Dt);
            var records = new System.Collections.Generic.List<AntColony.HospitalBedRecord>();
            foreach (Bed b in colony.Beds)
                records.Add(AntColony.HospitalBedRecord.Built(b.MouthX, b.MouthY));
            colony.RestoreBeds(records);
            colony.Tick(Dt);
            foreach (Bed b in colony.Beds)
                Assert.IsTrue(b.Built);
        }

        static int CountRole(AntColony colony, AntRole role)
        {
            int n = 0;
            foreach (Ant ant in colony.Ants)
                n += ant.Role == role ? 1 : 0;
            return n;
        }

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

        static void PaintHospital(PixelGrid grid, int width = 7)
        {
            for (int x = HospitalX; x < HospitalX + width; x++)
            for (int y = Floor; y <= Floor + 2; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Hospital, true));
        }

        static AntColony MakeColony(PixelGrid grid)
        {
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, Floor + 1, 1);
            colony.RestoreNutrients(50, 50, 0);
            return colony;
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
