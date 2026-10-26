using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Números da operária com teto (documento 49 e REQ-080): Passo (OP), as linhas de quebra (OQF, OQC, OQB) até o piso de
    /// <see cref="ColonySettings"/> e as linhas de carga (OCF, OCA, OCT) até 1 abaixo da especialista. O efeito na simulação
    /// fica em <see cref="SkillEffectTests"/>; aqui, o que a colônia calcula a cada etapa.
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

        static AntColony MakeColony(ColonySettings settings, params string[] lines)
        {
            var terrain = new TerrainSettings();
            var grid = new PixelGrid(terrain.Width, terrain.Height);
            TerrainLayout layout = TerrainGenerator.Generate(grid, terrain, 99);
            var colony = new AntColony(grid, settings, layout, 99);
            var ids = new List<string>();
            var levels = new List<int>();
            foreach (string line in lines)
            {
                if (UpgradeCatalog.Find(line) is UpgradeDef single)
                {
                    ids.Add(line);
                    levels.Add(single.Cap);
                    continue;
                }
                for (int k = 1; k <= 5; k++)
                {
                    UpgradeDef def = UpgradeCatalog.Get(line + k);
                    if (!UpgradeBoard.HasSystem(def))
                        continue;
                    ids.Add(def.Id);
                    levels.Add(def.Cap);
                }
            }
            colony.RestoreGalleries(ids.ToArray(), levels.ToArray());
            return colony;
        }

        [Test]
        public void WithoutLevels_TheWorkerKeepsTheScenePenalties()
        {
            AntColony colony = MakeColony(SceneSettings());
            Assert.AreEqual(0.8f, colony.WorkerSpeedFactor, 1e-4f);
            Assert.AreEqual(1.6667f, colony.WorkerCutTimeFactor, 1e-4f);
            Assert.AreEqual(1.6667f, colony.WorkerPickTimeFactor, 1e-4f);
            Assert.AreEqual(1.6667f, colony.WorkerDigTimeFactor, 1e-4f);
            Assert.AreEqual(2, colony.WorkerPlantLoad);
            Assert.AreEqual(1, colony.WorkerWaterLoad);
            Assert.AreEqual(3, colony.WorkerSoilLoad);
        }

        [Test]
        public void EachStage_CountsInItsLine()
        {
            for (int k = 1; k <= 5; k++)
            {
                var levels = new UpgradeLevels();
                for (int s = 1; s <= k; s++)
                    levels.Set("OQB" + s, 2);
                var effects = new UpgradeEffects();
                effects.Recompute(levels);
                Assert.AreEqual(Mathf.Pow(0.92f, k), effects.WorkerDigTime, 1e-4f, $"{k} etapas de quebra de bloco");
            }
        }

        [Test]
        public void TheFullLines_StopAtTheCeilings()
        {
            ColonySettings settings = SceneSettings();
            AntColony colony = MakeColony(settings, "OP", "OQF", "OQC", "OQB", "OCF", "OCA", "OCT", "LCF", "LCA", "LCT", "ECT");
            Assert.AreEqual(settings.WorkerMaxSpeedRate, colony.WorkerSpeedFactor, 1e-4f, "0,8 × 1,125 = 0,9, o teto");
            Assert.AreEqual(settings.WorkerMinDigTimeFactor, colony.WorkerCutTimeFactor, 1e-4f, "1,6667 × 0,66 passa do piso de 1,1");
            Assert.AreEqual(settings.WorkerMinDigTimeFactor, colony.WorkerPickTimeFactor, 1e-4f);
            Assert.AreEqual(settings.WorkerMinDigTimeFactor, colony.WorkerDigTimeFactor, 1e-4f);
            Assert.AreEqual(9, colony.CarrierPlantLoad);
            Assert.AreEqual(9, colony.CarrierWaterLoad);
            Assert.AreEqual(11, colony.DiggerSoilLoad, "6 + 5");
            Assert.AreEqual(10, colony.CarrierSoilLoad, "5 + 5, a escavadora (11) − 1");
            Assert.AreEqual(7, colony.WorkerPlantLoad, "2 + 5, abaixo da carregadora (9)");
            Assert.AreEqual(6, colony.WorkerWaterLoad, "1 + 5, abaixo da carregadora (9)");
            Assert.AreEqual(8, colony.WorkerSoilLoad, "3 + 5, abaixo da escavadora (11)");
        }

        [Test]
        public void WithoutTheCarrierLines_TheWorkerStopsOneBelowTheBaseCarrier()
        {
            AntColony colony = MakeColony(SceneSettings(), "OCF", "OCA", "OCT");
            Assert.AreEqual(3, colony.WorkerPlantLoad, "carregadora 4 − 1");
            Assert.AreEqual(3, colony.WorkerWaterLoad, "carregadora 4 − 1");
            Assert.AreEqual(5, colony.WorkerSoilLoad, "escavadora 6 − 1");
        }

        [Test]
        public void TheCeilingsKeepTheWorkerTheWeakest()
        {
            var settings = new ColonySettings();
            AntColony colony = MakeColony(settings, "OCF", "OCA", "OCT", "LCF", "LCA", "LCT", "ECT");
            foreach (AntRole role in AntRoles.All)
            {
                if (role == AntRole.Worker)
                    continue;
                // Andar e quebrar bloco: abaixo de qualquer outra classe.
                Assert.Less(settings.WorkerMaxSpeedRate, AntRoles.SpeedFactor(role), $"velocidade abaixo de {role}");
                Assert.Greater(settings.WorkerMinDigTimeFactor, AntRoles.DigTimeFactor(role), $"quebrar bloco mais lento que {role}");
            }
            Assert.Less(colony.WorkerPlantLoad, colony.CarrierPlantLoad);
            Assert.Less(colony.WorkerWaterLoad, colony.CarrierWaterLoad);
            Assert.Less(colony.WorkerSoilLoad, colony.DiggerSoilLoad);
            Assert.Less(colony.CarrierSoilLoad, colony.DiggerSoilLoad, "a escavadora é a especialista em terra");
        }

        [Test]
        public void WithoutTheDiggerLine_TheCarrierStopsOneBelowTheBaseDigger()
        {
            AntColony colony = MakeColony(SceneSettings(), "LCT");
            Assert.AreEqual(6, colony.DiggerSoilLoad);
            Assert.AreEqual(5, colony.CarrierSoilLoad, "escavadora 6 − 1, mesmo com a Caçamba comprada sem a Carga de terra dela");
        }

        [Test]
        public void TheWorkerLoadStagesNeedTheCarrierStageThatMakesThemCount()
        {
            CollectionAssert.Contains(Requirements("OCF2"), "LCF1", "folha 4 da operária pede a carregadora com 5");
            CollectionAssert.Contains(Requirements("OCF5"), "LCF4");
            CollectionAssert.DoesNotContain(Requirements("OCA2"), "LCA1", "água 3 cabe com a carregadora de base (4)");
            CollectionAssert.Contains(Requirements("OCA3"), "LCA1");
            CollectionAssert.DoesNotContain(Requirements("OCT2"), "ECT1", "terra 5 cabe com a escavadora de base (6)");
            CollectionAssert.Contains(Requirements("OCT3"), "ECT1", "terra 6 da operária pede a escavadora com 7");
            CollectionAssert.Contains(Requirements("OCT5"), "ECT3");
            CollectionAssert.Contains(Requirements("LCT1"), "ECT1", "terra 6 da carregadora pede a escavadora com 7");
            CollectionAssert.Contains(Requirements("LCT5"), "ECT5");
            Assert.IsTrue(UpgradeBoard.HasSystem(UpgradeCatalog.Get("OCT5")));
        }

        static List<string> Requirements(string id)
        {
            var list = new List<string>();
            foreach (UpgradeRequirement r in UpgradeCatalog.Get(id).Requires)
                list.Add(r.Id);
            return list;
        }

        [Test]
        public void WithoutScenePenalties_TheLinesNeverMakeTheWorkerWorse()
        {
            AntColony colony = MakeColony(new ColonySettings(), "OP", "OQF", "OQC", "OQB");
            Assert.AreEqual(1f, colony.WorkerSpeedFactor, 1e-4f, "o teto 0,9 não freia quem já anda a 1");
            Assert.AreEqual(1f, colony.WorkerDigTimeFactor, 1e-4f, "o piso 1,1 não atrasa quem já leva 1");
            Assert.AreEqual(1f, colony.WorkerCutTimeFactor, 1e-4f);
        }
    }
}
