using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Sala de folhas em nutrientes (pedido do desenvolvedor em 2026-10-26): a folha só vira nutriente com formiga trabalhando
    /// na sala; a lixeira é a especialista e a comum cuida enquanto não há lixeira.
    /// </summary>
    public sealed class LeafCareTests
    {
        const float Dt = 0.1f;

        /// <summary>
        /// Corredor (y 1 a 3) com a sala de folhas em nutrientes de x 30 a 41 e <paramref name="leaves"/> folhas guardadas no
        /// chão dela, a cada 2 colunas. Sem planta no mapa: as folhas da sala são as únicas.
        /// </summary>
        static (AntColony colony, PixelGrid grid) MakeColony(int leaves, AntRole role, int ants = 2)
        {
            var grid = new PixelGrid(90, 16);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Bedrock);
                grid.SetSurfaceY(x, 6);
                for (int y = 4; y <= 6; y++)
                    grid.Set(x, y, CellMaterial.Dirt);
            }
            for (int x = 30; x <= 41; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetWasteRoom(x, y, true, (byte)WasteMode.LeavesToNutrient));
            for (int i = 0; i < leaves; i++)
                grid.SetStored(30 + 2 * i, 1, StoredItems.Of(CellMaterial.PlantLeaf), 128);
            var settings = new ColonySettings();
            typeof(ColonySettings).GetField("_initialAnts", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(settings, ants);
            var colony = new AntColony(grid, settings, new TerrainLayout(70, new Vector2Int(70, 1), 75, 80), seed: 3);
            foreach (Ant ant in colony.Ants)
                ant.Role = role;
            return (colony, grid);
        }

        static void Run(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }

        static int Tending(AntColony colony, AntRole role)
        {
            int count = 0;
            foreach (Ant ant in colony.Ants)
                count += ant.State == AntState.TendingLeaves && ant.Role == role ? 1 : 0;
            return count;
        }

        [Test]
        public void WithoutAnAntInTheRoom_TheLeavesDoNotBecomeNutrients()
        {
            var (colony, _) = MakeColony(3, AntRole.Digger); // escavadoras não cuidam da sala
            Run(colony, 90f);
            Assert.AreEqual(3, colony.LeavesConverting, "As folhas continuam na sala.");
            Assert.AreEqual(0, colony.LeavesToNutrients, "Sem formiga cuidando, nenhuma folha vira nutriente (antes viravam em 30 s).");
        }

        [Test]
        public void WithoutAMidden_ACommonAntTendsTheRoom_AndTheLeavesBecomeNutrients()
        {
            var (colony, _) = MakeColony(3, AntRole.Worker);
            bool sawTending = false;
            for (float t = 0f; t < 150f && colony.LeavesToNutrients < 3; t += Dt)
            {
                colony.Tick(Dt);
                sawTending |= Tending(colony, AntRole.Worker) > 0;
            }
            Assert.IsTrue(sawTending, "A comum vai de folha em folha dentro da sala.");
            Assert.AreEqual(3, colony.LeavesToNutrients, "Cuidadas, as três folhas viram nutriente.");
        }

        [Test]
        public void Easy_OneLeafBecomesTwoNutrients()
        {
            // REQ-185: no Fácil, cada folha rende 2 nutrientes (o segundo num lado livre).
            var (colony, grid) = MakeColony(1, AntRole.Worker);
            colony.Difficulty = Fabula.Incrementant.Menu.GameDifficulty.Easy;
            int before = grid.NutrientCount;
            for (float t = 0f; t < 150f && colony.LeavesToNutrients < 1; t += Dt)
                colony.Tick(Dt);
            Assert.AreEqual(1, colony.LeavesToNutrients);
            Assert.AreEqual(before + 2, grid.NutrientCount, "A folha virou 2 nutrientes.");
        }

        [Test]
        public void TheMidden_TendsTheRoomAsHerOwnWork_AndIsFaster()
        {
            float Seconds(AntRole role)
            {
                var (colony, _) = MakeColony(3, role, ants: 1);
                float t = 0f;
                for (; t < 200f && colony.LeavesToNutrients < 3; t += Dt)
                    colony.Tick(Dt);
                Assert.AreEqual(3, colony.LeavesToNutrients, $"{role}: as folhas viraram nutriente.");
                return t;
            }

            var (midden, _) = MakeColony(3, AntRole.Midden, ants: 1);
            Run(midden, 10f);
            Assert.AreEqual(1, Tending(midden, AntRole.Midden), "A lixeira cuida da sala como trabalho dela, não emprestada como comum.");
            Assert.IsFalse(midden.Ants[0].ActingAsWorker);
            Assert.AreEqual(6, midden.LeafCareCapacity(AntRole.Midden));
            Assert.AreEqual(4, midden.LeafCareCapacity(AntRole.Worker));
            float worker = Seconds(AntRole.Worker), lixeira = Seconds(AntRole.Midden);
            Assert.Less(lixeira, worker, $"três folhas: comum {worker:0.0} s, lixeira {lixeira:0.0} s");
        }

        [Test]
        public void WithTheLeafRoomSectionOff_NobodyTendsTheRoom()
        {
            var (colony, _) = MakeColony(3, AntRole.Worker);
            colony.Work.SetEnabled(WorkSection.LeafRoom, false);
            Run(colony, 60f);
            Assert.AreEqual(0, Tending(colony, AntRole.Worker));
            Assert.AreEqual(0, colony.LeavesToNutrients);
        }
    }
}
