using System.Collections.Generic;
using System.Linq;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Baias da fazenda de pulgões (REQ-196, etapa 3; documento 53, opção A, decisões do desenvolvedor em 2026-12-11 e
    /// 2026-12-12): a baia vira obra de 1 areia e 1 água, cortada no vão como os berços e as carteiras. O posto é obrigatório:
    /// sem baia pronta nenhum pulgão nasce. A comum e a fazendeira constroem pela seção Fazenda de pulgões; sem água guardada
    /// nem solta, a obra usa a água do mapa. Save antigo: a baia mais perto de cada pulgão volta pronta.
    /// </summary>
    public sealed class StallTests
    {
        const float Dt = 0.1f;

        static PixelGrid MakeWorld() => FarmTests.MakeWorld();

        static AntColony MakeColony(PixelGrid grid) => FarmTests.MakeColony(grid, stalls: false);

        /// <summary>Areias e águas soltas no corredor, longe da fazenda (x 60..), o bastante para todas as baias.</summary>
        static void DropMaterial(PixelGrid grid, int sand, int water)
        {
            for (int i = 0; i < sand; i++)
                Assert.IsTrue(grid.SetStored(60 + i, 1, StoredItems.Sand, 128));
            for (int i = 0; i < water; i++)
                Assert.IsTrue(grid.SetStored(60 + i, 2, StoredItems.Water, 128));
        }

        static int Built(AntColony colony) => colony.StallSites.Count(s => s.Built);

        [Test]
        public void Farm_GetsStallSitesInObra_AndNoAphidIsBornWithoutAFinishedStall()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);

            Assert.AreEqual(grid.FarmRoomCount / AntColony.CellsPerStall, colony.StallSites.Count, "1 lugar a cada 12 células de vão.");
            Assert.AreEqual(0, Built(colony), "Sem kit inicial: as baias começam em obra.");
            Assert.AreEqual(0, colony.StallCount);
            Assert.IsTrue(colony.FarmNeedsStall);
            foreach (AphidStall s in colony.StallSites)
            {
                for (int k = 0; k < 6; k++)
                    Assert.IsTrue(grid.IsFarmRoom(s.Cell(k).x, s.Cell(k).y), "A baia fica dentro da fazenda.");
                Assert.AreEqual(StallNeed.Sand, s.Need, "A obra pede a areia primeiro.");
            }

            for (float t = 0f; t < 150f; t += Dt)
                colony.Tick(Dt);
            Assert.AreEqual(0, colony.Aphids.Count, "Sem baia pronta, nenhum pulgão nasce.");
            Assert.Less(colony.SecondsToNextAphid, 0f);
        }

        [Test]
        public void Workers_BuildTheStallsWithSandAndWater_OneItemAtATime_AndThenAphidsAreBorn()
        {
            PixelGrid grid = MakeWorld();
            DropMaterial(grid, sand: 5, water: 5);
            AntColony colony = MakeColony(grid);
            for (int i = 0; i < 6; i++)
                colony.SpawnAt(AntRole.Worker, 40 + i, 1);
            colony.Tick(Dt);
            int sites = colony.StallSites.Count;

            int maxClaimed = 0;
            bool done = FarmTests.TickUntil(colony, () =>
            {
                var claimed = new Dictionary<int, int>();
                foreach (Ant ant in colony.Ants)
                {
                    if (ant.State != AntState.TendingStall && !(ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.FarmStall))
                        continue;
                    int key = grid.ToIndex(ant.TargetX, ant.TargetY);
                    claimed[key] = claimed.TryGetValue(key, out int n) ? n + 1 : 1;
                }
                foreach (int n in claimed.Values)
                    maxClaimed = Mathf.Max(maxClaimed, n);
                return Built(colony) == sites;
            }, 300f);

            Assert.IsTrue(done, $"As comuns constroem todas as baias ({Built(colony)}/{sites}).");
            Assert.AreEqual(1, maxClaimed, "Um item por vez em cada baia.");
            Assert.AreEqual(0, grid.StoredCount(StorageKind.Sand) + CountLoose(grid, StoredItems.Sand), "Gastou a areia.");
            Assert.AreEqual(sites, colony.StallsBuilt);
            Assert.IsTrue(FarmTests.TickUntil(colony, () => colony.StallCount == sites, 5f), "Prontas, entram nas baias da fazenda.");
            Assert.IsTrue(FarmTests.TickUntil(colony, () => colony.Aphids.Count >= 1, 120f), "Com baia pronta, o pulgão nasce.");
            Aphid aphid = colony.Aphids[0];
            Assert.IsTrue(FarmTests.StallOf(colony, grid, aphid).Built, "Nasce numa baia pronta.");
        }

        [Test]
        public void WithoutStoredWater_TheStallUsesTheWaterOfTheMap()
        {
            PixelGrid grid = MakeWorld();
            DropMaterial(grid, sand: 1, water: 0);
            for (int x = 70; x <= 72; x++)
                Assert.IsTrue(grid.SetWater(x, 1, true));
            AntColony colony = MakeColony(grid);
            colony.SpawnAt(AntRole.Worker, 40, 1);

            Assert.IsTrue(FarmTests.TickUntil(colony, () => Built(colony) >= 1, 300f),
                          "Sem água guardada nem solta, a formiga busca a água do mapa para a baia.");
        }

        [Test]
        public void FarmSectionStopped_NobodyBuildsTheStalls()
        {
            PixelGrid grid = MakeWorld();
            // Guardados em depósitos: sem eles, a areia solta iria ao despejo, e o monte de fora do teste (sem a física
            // da areia) fica no ar, fora do alcance.
            FarmTests.PaintDepot(grid, StorageKind.Sand, 60);
            FarmTests.PaintDepot(grid, StorageKind.Water, 70);
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(grid.SetStored(60 + i, 1, StoredItems.Sand, 128));
                Assert.IsTrue(grid.SetStored(70 + i, 1, StoredItems.Water, 128));
            }
            AntColony colony = MakeColony(grid);
            colony.Work.SetEnabled(WorkSection.Farm, false);
            colony.SpawnAt(AntRole.Worker, 40, 1);
            colony.SpawnAt(AntRole.Farmer, 41, 1);

            for (float t = 0f; t < 120f; t += Dt)
                colony.Tick(Dt);
            Assert.AreEqual(0, colony.StallSites.Sum(s => s.Sand + s.Water), "Seção parada: a obra não recebe nada.");

            colony.Work.SetEnabled(WorkSection.Farm, true);
            Assert.IsTrue(FarmTests.TickUntil(colony, () => Built(colony) >= 1, 200f), "Ligada de novo, a obra anda.");
        }

        [Test]
        public void Farmer_BuildsTheStallsToo()
        {
            PixelGrid grid = MakeWorld();
            DropMaterial(grid, sand: 1, water: 1);
            AntColony colony = MakeColony(grid);
            colony.SpawnAt(AntRole.Farmer, 40, 1);

            Assert.IsTrue(FarmTests.TickUntil(colony, () => Built(colony) >= 1, 200f), "A fazendeira constrói a baia.");
        }

        [Test]
        public void OldSave_TheStallNearestEachAphidComesBackBuilt()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            Aphid aphid = colony.SpawnAphid(FarmTests.FarmMaxX - 2, 2);
            colony.RestoreStalls(null, legacy: true);
            colony.Tick(Dt);

            Assert.AreEqual(1, Built(colony), "Um pulgão, uma baia pronta.");
            AphidStall built = colony.StallSites.First(s => s.Built);
            int nearest = colony.StallSites.Min(s => Mathf.Max(Mathf.Abs(s.MouthX - aphid.X), Mathf.Abs(s.MouthY - aphid.Y)));
            Assert.AreEqual(nearest, Mathf.Max(Mathf.Abs(built.MouthX - aphid.X), Mathf.Abs(built.MouthY - aphid.Y)),
                            "É a mais perto do pulgão.");
            colony.Tick(Dt);
            Assert.AreEqual(built, FarmTests.StallOf(colony, grid, aphid), "O pulgão fica com ela.");
        }

        [Test]
        public void TooLowFarm_HasNoStallSite()
        {
            PixelGrid grid = MakeWorld(); // fazenda de 3 linhas: cabe a baia (2) com a célula de cima
            for (int x = FarmTests.FarmMinX; x <= FarmTests.FarmMaxX; x++)
                grid.Set(x, 3, CellMaterial.Dirt); // 2 linhas de vão: a baia não cabe
            AntColony colony = MakeColony(grid);
            colony.Tick(Dt);

            Assert.AreEqual(0, colony.StallSites.Count, "Sem 3 linhas de vão, não há lugar de baia (o aviso aponta a falta).");
            Assert.IsFalse(colony.FarmNeedsStall);
        }

        static int CountLoose(PixelGrid grid, byte item)
        {
            int n = 0;
            RectInt area = grid.Active;
            for (int y = area.yMin; y < area.yMax; y++)
            for (int x = area.xMin; x < area.xMax; x++)
                n += grid.GetStored(x, y) == item && grid.GetStorageRoom(x, y) == StorageKind.None ? 1 : 0;
            return n;
        }
    }
}
