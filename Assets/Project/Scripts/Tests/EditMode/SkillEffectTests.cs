using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Efeito das habilidades na simulação (REQ-079): cada habilidade com sistema é comprada numa colônia de verdade e o teste
    /// mede o que as formigas fazem (quanto levam na mão, quanto tempo andam ou cavam), não o número que a colônia calcula.
    /// Toda habilidade comprável precisa de um teste aqui (<see cref="EveryLiveSkillHasABehaviourTest"/>).
    /// </summary>
    public sealed class SkillEffectTests
    {
        const float Dt = 1f / 60f;
        const int Surface = 10;

        /// <summary>Habilidades com teste de comportamento nesta classe. Habilidade nova entra aqui junto com o teste dela.</summary>
        static readonly HashSet<string> Covered = new HashSet<string>
        {
            "OP", "OM", "OC",
        };

        // ---------------------------------------------------------------- mundo

        const string ScenePath = "Assets/Project/Scenes/AntFarm.unity";

        /// <summary>
        /// Os números da colônia da cena AntFarm (bloco <c>_colonySettings</c> do arquivo da cena), aplicados campo a campo: os
        /// testes de habilidade rodam com a velocidade, a escavação e as penalidades da partida, não com os padrões do código
        /// (a cena anda a 8 e cava 24× mais devagar). <paramref name="ants"/> troca só as formigas iniciais.
        /// </summary>
        static ColonySettings SceneSettings(int ants = 6)
        {
            var settings = new ColonySettings();
            int applied = 0;
            bool inside = false;
            foreach (string line in File.ReadAllLines(ScenePath))
            {
                if (!inside)
                {
                    inside = line.Trim() == "_colonySettings:";
                    continue;
                }
                if (!line.StartsWith("    _"))
                    break;
                string[] pair = line.Trim().Split(new[] { ':' }, 2);
                FieldInfo field = typeof(ColonySettings).GetField(pair[0], BindingFlags.Instance | BindingFlags.NonPublic);
                string raw = pair[1].Trim();
                if (field == null)
                    continue;
                if (field.FieldType == typeof(float))
                    field.SetValue(settings, float.Parse(raw, CultureInfo.InvariantCulture));
                else if (field.FieldType == typeof(int))
                    field.SetValue(settings, int.Parse(raw, CultureInfo.InvariantCulture));
                else if (field.FieldType == typeof(bool))
                    field.SetValue(settings, raw == "1");
                else
                    continue;
                applied++;
            }
            Assert.Greater(applied, 20, $"Bloco _colonySettings não encontrado em {ScenePath}.");
            typeof(ColonySettings).GetField("_initialAnts", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(settings, ants);
            return settings;
        }

        static TerrainLayout Layout => new TerrainLayout(20, new Vector2Int(20, 1), 50, 55);

        /// <summary>Solo de terra até <see cref="Surface"/>, piso de rocha, corredor (y 1..3) e um poço em x = 20 até a superfície.</summary>
        static PixelGrid MakeWorld(int width)
        {
            var grid = new PixelGrid(width, 40);
            for (int x = 0; x < width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, Surface);
                for (int y = 1; y <= Surface; y++)
                    grid.Set(x, y, y == Surface ? CellMaterial.Grass : CellMaterial.Dirt);
            }
            for (int x = 2; x < width - 2; x++)
            for (int y = 1; y <= 3; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int y = 1; y <= Surface; y++)
                grid.Set(20, y, CellMaterial.Empty);
            return grid;
        }

        /// <summary>
        /// Mundo largo com as plantas da seed e a sala de folhas em nutrientes no corredor: o começo da partida do documento 49,
        /// em que a planta cortada vai para a sala de folhas. Planta de sobra, para a carga não ser limitada pelo fim da planta.
        /// </summary>
        static (PixelGrid grid, VegetationSimulation vegetation) MakeLeafGarden()
        {
            PixelGrid grid = MakeWorld(400);
            var vegetation = new VegetationSimulation(new VegetationSettings(), seed: 11, Layout, grid.Width);
            vegetation.Populate(grid);
            Assert.Greater(vegetation.Plants.Count, 1, "A seed deveria ter plantas.");
            for (int x = 24; x <= 47; x++)
            for (int y = 1; y <= 3; y++)
                grid.SetWasteRoom(x, y, true, (byte)WasteMode.LeavesToNutrient);
            return (grid, vegetation);
        }

        static AntColony Colony(PixelGrid grid, ColonySettings settings, params (string id, int level)[] skills)
        {
            var colony = new AntColony(grid, settings, Layout, seed: 7);
            var ids = new string[skills.Length];
            var levels = new int[skills.Length];
            for (int i = 0; i < skills.Length; i++)
                (ids[i], levels[i]) = skills[i];
            colony.RestoreGalleries(ids, levels);
            foreach ((string id, int level) in skills)
                Assert.AreEqual(level, colony.Galleries.Level(id), $"{id} comprada no nível {level}");
            return colony;
        }

        /// <summary>
        /// Carga de cada viagem: o maior número de pixels que a formiga teve na mão entre pegar o primeiro e esvaziá-la. Média
        /// por viagem, não o maior valor visto: uma viagem cheia entre muitas de um pixel não prova que a habilidade funciona.
        /// </summary>
        sealed class LoadProbe
        {
            readonly Dictionary<Ant, (bool plant, int peak)> _trip = new Dictionary<Ant, (bool, int)>();
            public readonly List<int> PlantTrips = new List<int>(), SoilTrips = new List<int>();

            public void Sample(AntColony colony)
            {
                foreach (Ant ant in colony.Ants)
                {
                    // Viagem = da primeira célula na mão até a mão vazia; vale o maior número que ela teve no caminho.
                    bool has = ant.Carried != CellMaterial.Empty && ant.Carried != CellMaterial.Rock;
                    _trip.TryGetValue(ant, out (bool plant, int peak) trip);
                    if (has)
                        _trip[ant] = (trip.peak > 0 ? trip.plant : CellMaterials.IsPlant(ant.Carried), Mathf.Max(trip.peak, ant.CarriedCount));
                    else if (trip.peak > 0)
                    {
                        (trip.plant ? PlantTrips : SoilTrips).Add(trip.peak);
                        _trip[ant] = (false, 0);
                    }
                }
            }

            public static float Mean(List<int> trips)
            {
                float sum = 0f;
                foreach (int t in trips)
                    sum += t;
                return trips.Count == 0 ? 0f : sum / trips.Count;
            }

            /// <summary>Fração das viagens que levaram pelo menos <paramref name="load"/> (as sobras do fim contam contra).</summary>
            public static float Share(List<int> trips, int load)
            {
                int full = 0;
                foreach (int t in trips)
                    full += t >= load ? 1 : 0;
                return trips.Count == 0 ? 0f : full / (float)trips.Count;
            }

            public static string Histogram(List<int> trips)
            {
                var counts = new SortedDictionary<int, int>();
                foreach (int t in trips)
                    counts[t] = counts.TryGetValue(t, out int c) ? c + 1 : 1;
                var parts = new List<string>();
                foreach (KeyValuePair<int, int> pair in counts)
                    parts.Add(pair.Key + "×" + pair.Value);
                return string.Join(" ", parts);
            }
        }

        static LoadProbe Harvest(params (string id, int level)[] skills)
        {
            var (grid, vegetation) = MakeLeafGarden();
            // Duas operárias: a medida é a carga da habilidade, não a disputa de muitas formigas pelos mesmos pedaços.
            AntColony colony = Colony(grid, SceneSettings(ants: 2), skills);
            colony.AttachVegetation(vegetation);
            var granular = new GranularSimulation();
            var probe = new LoadProbe();
            for (int i = 0; i < 60 * 4000 && colony.LeavesToNutrients < 40; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
                probe.Sample(colony);
            }
            Assert.Greater(probe.PlantTrips.Count, 0, "A colônia deveria colher a planta e levá-la à sala de folhas.");
            return probe;
        }

        static LoadProbe Dig(params (string id, int level)[] skills)
        {
            PixelGrid grid = MakeWorld(200);
            // Bloco de terra marcado acima do corredor, longe do poço: as formigas cavam e levam a terra para fora.
            for (int x = 60; x < 110; x++)
            for (int y = 4; y <= 6; y++)
                grid.SetMarked(x, y, true);
            // Duas formigas e um bloco grande: a medida é a carga da habilidade, não as sobras do fim do bloco.
            AntColony colony = Colony(grid, SceneSettings(ants: 2), skills);
            var granular = new GranularSimulation();
            var probe = new LoadProbe();
            for (int i = 0; i < 60 * 4000 && grid.MarkedCount > 0; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
                probe.Sample(colony);
            }
            return probe;
        }

        /// <summary>Segundos de jogo até a única formiga começar a cavar o bloco marcado no fim do corredor (só a caminhada).</summary>
        static float WalkToTheFarMark(params (string id, int level)[] skills)
        {
            PixelGrid grid = MakeWorld(200);
            grid.SetMarked(185, 4, true);
            AntColony colony = Colony(grid, SceneSettings(ants: 1), skills);
            for (int i = 0; i < 60 * 600; i++)
            {
                colony.Tick(Dt);
                foreach (Ant ant in colony.Ants)
                    if (ant.State == AntState.Digging)
                        return i * Dt;
            }
            Assert.Fail("A formiga não chegou ao bloco marcado.");
            return 0f;
        }

        /// <summary>Duração média de cada golpe de escavação em terra (do começo ao fim do estado Digging) de uma formiga só.</summary>
        static float SoilDigSeconds(params (string id, int level)[] skills)
        {
            PixelGrid grid = MakeWorld(200);
            for (int x = 60; x < 80; x++)
            for (int y = 4; y <= 6; y++)
                grid.SetMarked(x, y, true);
            AntColony colony = Colony(grid, SceneSettings(ants: 1), skills);
            var granular = new GranularSimulation();
            var durations = new List<float>();
            float start = -1f;
            for (int i = 0; i < 60 * 4000 && durations.Count < 12; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
                Ant ant = colony.Ants[0];
                bool digging = ant.State == AntState.Digging && !CellMaterials.IsAnyPlant(grid.Get(ant.DigX, ant.DigY));
                if (digging && start < 0f)
                    start = i * Dt;
                else if (!digging && start >= 0f)
                {
                    durations.Add(i * Dt - start);
                    start = -1f;
                }
            }
            Assert.GreaterOrEqual(durations.Count, 6, "A formiga deveria cavar várias células.");
            float sum = 0f;
            foreach (float d in durations)
                sum += d;
            return sum / durations.Count;
        }

        // ---------------------------------------------------------------- cobertura

        [Test]
        public void TheSceneSettingsAreTheGameOnes()
        {
            ColonySettings scene = SceneSettings();
            Assert.AreEqual(0.8f, scene.WorkerSpeedRate, 1e-4f, "penalidade de velocidade da operária na cena");
            Assert.Greater(scene.DigTimeMultiplier, 1f, "a cena cava mais devagar que o padrão do código");
            Assert.AreNotEqual(new ColonySettings().AntSpeed, scene.AntSpeed, "a velocidade da cena vem do arquivo, não do padrão");
        }

        [Test]
        public void EveryLiveSkillHasABehaviourTest()
        {
            var missing = new List<string>();
            foreach (UpgradeDef def in UpgradeCatalog.All)
                if (!def.Initial && !def.Unlocks.HasValue && UpgradeBoard.HasSystem(def) && !Covered.Contains(def.Id))
                    missing.Add(def.Id);
            CollectionAssert.IsEmpty(missing, "Habilidade comprável sem teste de comportamento em SkillEffectTests.");
        }

        // ---------------------------------------------------------------- salas

        [Test]
        public void EveryRoomChamber_UnlocksItsBrushInTheGame()
        {
            for (int index = 0; index < AntFarmGame.BrushCount; index++)
            {
                if (!AntFarmGame.TryGetPaintRoom(index, out PaintRoom room))
                    continue;
                UpgradeDef chamber = UpgradeCatalog.UnlockerOf(room);
                Assert.IsNotNull(chamber, $"{room} sem câmara");
                AntColony before = Colony(MakeWorld(60), SceneSettings());
                Assert.AreEqual(chamber.Initial, AntFarmGame.BrushUnlocked(before, index), $"{room}: só as iniciais começam liberadas");
                AntColony after = Colony(MakeWorld(60), SceneSettings(), (chamber.Id, 1));
                Assert.IsTrue(AntFarmGame.BrushUnlocked(after, index), $"{room}: comprar {chamber.Id} libera o pincel");
            }
        }

        // ---------------------------------------------------------------- Passo (OP)

        [Test]
        public void Stride_TheWorkerWalksFaster_UpToTheCeiling()
        {
            float slow = WalkToTheFarMark(), fast = WalkToTheFarMark(("OP", 5));
            ColonySettings scene = SceneSettings();
            float expected = scene.WorkerSpeedRate / scene.WorkerMaxSpeedRate; // 0,8 → 0,9 do teto: 0,889 do tempo
            Assert.AreEqual(expected, fast / slow, 0.04f, $"caminhada: sem {slow:0.0} s, com Passo completo {fast:0.0} s");
        }

        // ---------------------------------------------------------------- Mandíbula forte (OM)

        [Test]
        public void StrongMandible_TheWorkerBreaksBlocksFaster_UpToTheFloor()
        {
            float slow = SoilDigSeconds(), fast = SoilDigSeconds(("OM", 5));
            ColonySettings scene = SceneSettings();
            float expected = scene.WorkerMinDigTimeFactor / scene.WorkerTaskTimeFactor; // 1,67 → piso 1,1: 0,66 do tempo
            Assert.AreEqual(expected, fast / slow, 0.05f, $"golpe em terra: sem {slow:0.00} s, com Mandíbula completa {fast:0.00} s");
        }

        // ---------------------------------------------------------------- Costas fortes (OC)

        [Test]
        public void StrongBack_TheWorkerCarriesMoreLeaves()
        {
            LoadProbe without = Harvest(), with = Harvest(("OC", 1));
            string trips = $"folhas por viagem: sem {LoadProbe.Histogram(without.PlantTrips)} | com OC {LoadProbe.Histogram(with.PlantTrips)}";
            Assert.Greater(LoadProbe.Mean(with.PlantTrips), LoadProbe.Mean(without.PlantTrips) + 0.5f,
                           "Com Costas fortes a operária leva mais folhas por viagem. " + trips);
            Assert.GreaterOrEqual(LoadProbe.Share(with.PlantTrips, 3), 0.5f, "Com o teto de 3, a maioria das viagens vai cheia. " + trips);
            Assert.GreaterOrEqual(LoadProbe.Share(without.PlantTrips, 2), 0.5f, "Sem a galeria, a maioria das viagens leva as 2 de base. " + trips);
        }

        [Test]
        public void StrongBack_TheWorkerCarriesMoreSoil()
        {
            LoadProbe without = Dig(), with = Dig(("OC", 2));
            string trips = $"terra por viagem: sem {LoadProbe.Histogram(without.SoilTrips)} | com OC 2 {LoadProbe.Histogram(with.SoilTrips)}";
            Assert.Greater(LoadProbe.Mean(with.SoilTrips), LoadProbe.Mean(without.SoilTrips) + 1f,
                           "Com Costas fortes a operária leva mais terra por viagem. " + trips);
            Assert.GreaterOrEqual(LoadProbe.Share(with.SoilTrips, 5), 0.5f, "Com o teto de 5, a maioria das viagens vai cheia. " + trips);
        }
    }
}
