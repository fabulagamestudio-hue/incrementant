using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Galerias da operária com teto (documento 49, REQ-079, frente C): Passo (OP), Mandíbula forte (OM) e Costas fortes (OC)
    /// melhoram a operária comum até os tetos de <see cref="ColonySettings"/>, que a deixam a mais fraca do formigueiro.
    /// </summary>
    public sealed class WorkerCeilingTests
    {
        /// <summary>As penalidades da cena AntFarm: a operária anda a 0,8 e leva 1,6667× o tempo nas tarefas.</summary>
        static ColonySettings SceneSettings()
        {
            var settings = new ColonySettings();
            JsonUtility.FromJsonOverwrite("{\"_workerSpeedRate\":0.8,\"_workerTaskTimeFactor\":1.6667}", settings);
            return settings;
        }

        static AntColony MakeColony(ColonySettings settings)
        {
            var terrain = new TerrainSettings();
            var grid = new PixelGrid(terrain.Width, terrain.Height);
            TerrainLayout layout = TerrainGenerator.Generate(grid, terrain, 99);
            return new AntColony(grid, settings, layout, 99);
        }

        static void BuyAll(AntColony colony)
        {
            colony.RestoreNutrients(100000, 100000, 0);
            foreach (string id in new[] { "OP", "OM", "OC" })
            {
                UpgradeDef def = UpgradeCatalog.Get(id);
                Assert.AreEqual(BuyBlock.None, colony.TryBuyUpgrade(def, 0, out int bought), id);
                Assert.AreEqual(def.Cap, bought, $"{id} até o teto da galeria");
            }
        }

        [Test]
        public void WithoutLevels_TheWorkerKeepsTheScenePenalties()
        {
            AntColony colony = MakeColony(SceneSettings());
            Assert.AreEqual(0.8f, colony.WorkerSpeedFactor, 1e-4f);
            Assert.AreEqual(1.6667f, colony.WorkerDigTimeFactor, 1e-4f);
            Assert.AreEqual(2, colony.WorkerPlantLoad);
            Assert.AreEqual(3, colony.WorkerSoilLoad);
        }

        [Test]
        public void TheFullGalleries_StopAtTheCeilings()
        {
            AntColony colony = MakeColony(SceneSettings());
            BuyAll(colony);
            ColonySettings settings = SceneSettings();
            Assert.AreEqual(settings.WorkerMaxSpeedRate, colony.WorkerSpeedFactor, 1e-4f, "0,8 × 1,125 = 0,9, o teto");
            Assert.AreEqual(settings.WorkerMinDigTimeFactor, colony.WorkerDigTimeFactor, 1e-4f, "1,6667 × 0,65 passa do piso de 1,1");
            Assert.AreEqual(settings.WorkerMaxPlantLoad, colony.WorkerPlantLoad);
            Assert.AreEqual(settings.WorkerMaxSoilLoad, colony.WorkerSoilLoad);
        }

        [Test]
        public void OneLevelEach_ImprovesTheWorkerBelowTheCeilings()
        {
            AntColony colony = MakeColony(SceneSettings());
            colony.RestoreNutrients(1000, 1000, 0);
            foreach (string id in new[] { "OP", "OM", "OC" })
                Assert.AreEqual(BuyBlock.None, colony.TryBuyUpgrade(UpgradeCatalog.Get(id), 1, out _), id);
            Assert.AreEqual(0.8f * 1.025f, colony.WorkerSpeedFactor, 1e-4f);
            Assert.AreEqual(1.6667f * 0.93f, colony.WorkerDigTimeFactor, 1e-4f);
            Assert.AreEqual(3, colony.WorkerPlantLoad);
            Assert.AreEqual(4, colony.WorkerSoilLoad);
        }

        [Test]
        public void TheCeilingsKeepTheWorkerTheWeakest()
        {
            var settings = new ColonySettings();
            AntColony colony = MakeColony(settings);
            QueenTree tree = colony.Tree;
            foreach (AntRole role in AntRoles.All)
            {
                if (role == AntRole.Worker)
                    continue;
                // Andar e quebrar bloco: abaixo de qualquer outra classe.
                Assert.Less(settings.WorkerMaxSpeedRate, AntRoles.SpeedFactor(role), $"velocidade abaixo de {role}");
                Assert.Greater(settings.WorkerMinDigTimeFactor, AntRoles.DigTimeFactor(role), $"quebrar bloco mais lento que {role}");
            }
            // Carga: as outras classes que não carregam como ofício levam o mesmo que a operária; o teto fica abaixo das
            // especialistas (carregadora na planta, escavadora na terra).
            Assert.Less(settings.WorkerMaxPlantLoad, tree.MaterialCapacity(AntRole.Carrier));
            Assert.Less(settings.WorkerMaxSoilLoad, tree.SoilCapacity(AntRole.Digger));
        }

        [Test]
        public void TheGalleriesReachTheCeilingsFromTheScenePenalties()
        {
            ColonySettings settings = SceneSettings();
            UpgradeDef walk = UpgradeCatalog.Get("OP"), dig = UpgradeCatalog.Get("OM"), load = UpgradeCatalog.Get("OC");
            Assert.GreaterOrEqual(settings.WorkerSpeedRate * UpgradeCatalog.ValueAt(walk, walk.Cap) / walk.Base, settings.WorkerMaxSpeedRate - 1e-4f);
            Assert.LessOrEqual(settings.WorkerTaskTimeFactor * UpgradeCatalog.ValueAt(dig, dig.Cap), settings.WorkerMinDigTimeFactor);
            Assert.GreaterOrEqual(3 + (int)UpgradeCatalog.ValueAt(load, load.Cap) - (int)load.Base, settings.WorkerMaxSoilLoad);
        }

        [Test]
        public void WithoutScenePenalties_TheGalleriesNeverMakeTheWorkerWorse()
        {
            AntColony colony = MakeColony(new ColonySettings());
            BuyAll(colony);
            Assert.AreEqual(1f, colony.WorkerSpeedFactor, 1e-4f, "o teto 0,9 não freia quem já anda a 1");
            Assert.AreEqual(1f, colony.WorkerDigTimeFactor, 1e-4f, "o piso 1,1 não atrasa quem já leva 1");
        }
    }
}
