using System;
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
    /// Efeito das habilidades na simulação (REQ-079, REQ-080): cada habilidade com sistema é comprada numa colônia de verdade e
    /// o teste mede o que as formigas fazem (quanto levam na mão, quanto dura cada golpe, quanto tempo andam, que classe a
    /// rainha põe), não o número que a colônia calcula. Toda habilidade comprável precisa de um teste aqui
    /// (<see cref="EveryLiveSkillHasABehaviourTest"/>); as linhas de 5 etapas contam pela linha ("OQF" cobre OQF1 a OQF5).
    /// </summary>
    public sealed class SkillEffectTests
    {
        const float Dt = 1f / 60f;
        const int Surface = 10;

        /// <summary>Habilidades e linhas com teste de comportamento nesta classe. Habilidade nova entra aqui junto com o teste dela.</summary>
        static readonly HashSet<string> Covered = new HashSet<string>
        {
            "OP",
            "OQF", "OQC", "OQB", "OCF", "OCA", "OCT",
            "LCF", "LCA", "LCT",
            "FQF", "FQC",
            "EQB", "ECT", "ER", "ERQ",
            "VO", "VF", "VL", "VE", "VJ", "VN", "VCC", "VEF",
            "F0", "J0", "L0", "E0", "N0", "W0", "S0", "K0", "Z0",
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
            CollectToolTests.MarkPlantsToCollect(grid);
            Assert.Greater(vegetation.Plants.Count, 1, "A seed deveria ter plantas.");
            for (int x = 24; x <= 47; x++)
            for (int y = 1; y <= 3; y++)
                grid.SetWasteRoom(x, y, true, (byte)WasteMode.LeavesToNutrient);
            return (grid, vegetation);
        }

        /// <summary>Colônia com as formigas iniciais no papel <paramref name="role"/> e as habilidades compradas nos níveis dados.</summary>
        static AntColony Colony(PixelGrid grid, ColonySettings settings, AntRole role, params (string id, int level)[] skills)
        {
            var colony = new AntColony(grid, settings, Layout, seed: 7);
            foreach (Ant ant in colony.Ants)
                ant.Role = role;
            var ids = new string[skills.Length];
            var levels = new int[skills.Length];
            for (int i = 0; i < skills.Length; i++)
                (ids[i], levels[i]) = skills[i];
            colony.RestoreGalleries(ids, levels);
            foreach ((string id, int level) in skills)
                Assert.AreEqual(level, colony.Galleries.Level(id), $"{id} comprada no nível {level}");
            return colony;
        }

        static AntColony Colony(PixelGrid grid, ColonySettings settings, params (string id, int level)[] skills) =>
            Colony(grid, settings, AntRole.Worker, skills);

        /// <summary>As <paramref name="count"/> primeiras etapas da linha, cada uma no nível máximo.</summary>
        static (string id, int level)[] Stages(string line, int count = 5)
        {
            var list = new (string, int)[count];
            for (int k = 1; k <= count; k++)
                list[k - 1] = (line + k, UpgradeCatalog.Get(line + k).Cap);
            return list;
        }

        static (string id, int level)[] Join(params (string id, int level)[][] parts)
        {
            var all = new List<(string, int)>();
            foreach ((string, int)[] part in parts)
                all.AddRange(part);
            return all.ToArray();
        }

        /// <summary>
        /// Carga de cada viagem: o maior número que a formiga teve na mão entre pegar o primeiro e esvaziá-la (planta e terra)
        /// ou entre tirar a primeira água e entregar a última. Média e fração de viagens cheias, não o maior valor visto: uma
        /// viagem cheia entre muitas de 1 não prova que a habilidade funciona.
        /// </summary>
        sealed class LoadProbe
        {
            readonly Dictionary<Ant, (bool plant, int peak)> _trip = new Dictionary<Ant, (bool, int)>();
            readonly Dictionary<Ant, int> _water = new Dictionary<Ant, int>();
            public readonly List<int> PlantTrips = new List<int>(), SoilTrips = new List<int>(), WaterTrips = new List<int>();

            public void Sample(AntColony colony)
            {
                foreach (Ant ant in colony.Ants)
                {
                    bool has = ant.Carried != CellMaterial.Empty && ant.Carried != CellMaterial.Rock;
                    _trip.TryGetValue(ant, out (bool plant, int peak) trip);
                    if (has)
                        _trip[ant] = (trip.peak > 0 ? trip.plant : CellMaterials.IsPlant(ant.Carried), Mathf.Max(trip.peak, ant.CarriedCount));
                    else if (trip.peak > 0)
                    {
                        (trip.plant ? PlantTrips : SoilTrips).Add(trip.peak);
                        _trip[ant] = (false, 0);
                    }

                    _water.TryGetValue(ant, out int water);
                    if (ant.State == AntState.CarryingWater && ant.WaterLoad > 0)
                        _water[ant] = Mathf.Max(water, ant.WaterLoad);
                    else if (water > 0)
                    {
                        WaterTrips.Add(water);
                        _water[ant] = 0;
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

            public static int Max(List<int> trips)
            {
                int max = 0;
                foreach (int t in trips)
                    max = Mathf.Max(max, t);
                return max;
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

        /// <summary>Colheita com duas formigas do papel dado; a carga de cada viagem e a duração dos golpes em planta e em folha coletável.</summary>
        static (LoadProbe probe, DigProbe digs) Harvest(AntRole role, params (string id, int level)[] skills)
        {
            var (grid, vegetation) = MakeLeafGarden();
            // Duas formigas: a medida é a habilidade, não a disputa de muitas formigas pelos mesmos pedaços.
            AntColony colony = Colony(grid, SceneSettings(ants: 2), role, skills);
            colony.AttachVegetation(vegetation);
            var granular = new GranularSimulation();
            var probe = new LoadProbe();
            var digs = new DigProbe(grid);
            for (int i = 0; i < 60 * 4000 && colony.LeavesToNutrients < 40; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
                probe.Sample(colony);
                digs.Sample(colony, i * Dt);
            }
            Assert.Greater(probe.PlantTrips.Count, 0, $"As {role} deveriam colher e levar à sala de folhas.");
            return (probe, digs);
        }

        static LoadProbe Harvest(params (string id, int level)[] skills) => Harvest(AntRole.Worker, skills).probe;

        /// <summary>Escavação de um bloco grande com duas formigas do papel dado.</summary>
        static (LoadProbe probe, DigProbe digs) Dig(AntRole role, params (string id, int level)[] skills)
        {
            PixelGrid grid = MakeWorld(200);
            // Bloco de terra marcado acima do corredor, longe do poço: as formigas cavam e levam a terra para fora.
            for (int x = 60; x < 110; x++)
            for (int y = 4; y <= 6; y++)
                grid.SetMarked(x, y, true);
            AntColony colony = Colony(grid, SceneSettings(ants: 2), role, skills);
            var granular = new GranularSimulation();
            var probe = new LoadProbe();
            var digs = new DigProbe(grid);
            for (int i = 0; i < 60 * 4000 && grid.MarkedCount > 0; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
                probe.Sample(colony);
                digs.Sample(colony, i * Dt);
            }
            return (probe, digs);
        }

        static LoadProbe Dig(params (string id, int level)[] skills) => Dig(AntRole.Worker, skills).probe;

        const int RockCells = 12;

        /// <summary>
        /// Rocha marcada encostada no corredor (12 células) e duas escavadoras: a duração de cada golpe em rocha e quantas
        /// marcas sobraram depois de <paramref name="seconds"/> s de jogo (ou quando a rocha acabou).
        /// </summary>
        static (DigProbe digs, int left) BreakRock(float seconds, params (string id, int level)[] skills)
        {
            PixelGrid grid = MakeWorld(200);
            for (int x = 60; x < 60 + RockCells / 2; x++)
            for (int y = 4; y <= 5; y++)
            {
                grid.Set(x, y, CellMaterial.Rock);
                grid.SetMarked(x, y, true);
            }
            Assert.AreEqual(RockCells, grid.MarkedCount);
            AntColony colony = Colony(grid, SceneSettings(ants: 2), AntRole.Digger, skills);
            var granular = new GranularSimulation();
            var digs = new DigProbe(grid);
            for (int i = 0; i < 60 * seconds && grid.MarkedCount > 0; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
                digs.Sample(colony, i * Dt);
            }
            return (digs, grid.MarkedCount);
        }

        /// <summary>
        /// Água de uma poça grande levada ao depósito de água por duas formigas do papel dado: a carga de cada viagem de água.
        /// </summary>
        static LoadProbe Water(AntRole role, params (string id, int level)[] skills)
        {
            PixelGrid grid = MakeWorld(200);
            for (int x = 40; x <= 52; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Water, true));
            // Poça da altura do corredor: a formiga pega a água a até 2 células dela, então a poça rasa limita a carga
            // (2 linhas dão ~3 blocos ao alcance), não a habilidade.
            for (int x = 100; x < 160; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetWater(x, y, true));
            AntColony colony = Colony(grid, SceneSettings(ants: 2), role, skills);
            var probe = new LoadProbe();
            for (int i = 0; i < 60 * 3000 && probe.WaterTrips.Count < 12; i++)
            {
                colony.Tick(Dt);
                probe.Sample(colony);
            }
            Assert.Greater(probe.WaterTrips.Count, 2, $"As {role} deveriam levar a água ao depósito.");
            return probe;
        }

        /// <summary>Duração de cada golpe (do começo ao fim do estado Digging), separada pelo tipo de bloco no começo do golpe.</summary>
        sealed class DigProbe
        {
            readonly PixelGrid _grid;
            readonly Dictionary<Ant, (float start, CellMaterial material)> _open = new Dictionary<Ant, (float, CellMaterial)>();
            public readonly List<float> Plant = new List<float>(), Debris = new List<float>(), Soil = new List<float>(), Rock = new List<float>();

            public DigProbe(PixelGrid grid) => _grid = grid;

            public void Sample(AntColony colony, float time)
            {
                foreach (Ant ant in colony.Ants)
                {
                    bool digging = ant.State == AntState.Digging;
                    bool open = _open.TryGetValue(ant, out (float start, CellMaterial material) dig);
                    if (digging && !open)
                        _open[ant] = (time, _grid.Get(ant.DigX, ant.DigY));
                    else if (!digging && open)
                    {
                        _open.Remove(ant);
                        float seconds = time - dig.start;
                        if (CellMaterials.IsPlant(dig.material))
                            Plant.Add(seconds);
                        else if (CellMaterials.IsPlantDebris(dig.material))
                            Debris.Add(seconds);
                        else if (dig.material == CellMaterial.Rock)
                            Rock.Add(seconds);
                        else if (CellMaterials.IsDiggable(dig.material))
                            Soil.Add(seconds);
                    }
                }
            }

            /// <summary>Mediana: um golpe interrompido (o alvo sumiu) não puxa a medida.</summary>
            public static float Median(List<float> golpes, string what)
            {
                Assert.GreaterOrEqual(golpes.Count, 4, $"Golpes demais poucos em {what}.");
                var sorted = new List<float>(golpes);
                sorted.Sort();
                return sorted[sorted.Count / 2];
            }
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
                if (!def.Initial && !def.Unlocks.HasValue && UpgradeBoard.HasSystem(def) &&
                    !Covered.Contains(def.Id) && !Covered.Contains(UpgradeCatalog.LineOf(def.Id) ?? ""))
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

        // ---------------------------------------------------------------- classes (REQ-080)

        /// <summary>Mundo do ciclo de criação (o de <see cref="BroodTests"/>): sala da rainha e berçário num corredor.</summary>
        static PixelGrid BroodWorld(int corridorHeight = 8)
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
            for (int y = 1; y <= corridorHeight; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 10; x < 31; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetNurseryRoom(x, y, true));
            for (int x = 40; x < 44; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        /// <summary>As salas que as classes pedem e galerias até abrir o nível 3 (profundidade 80).</summary>
        static readonly (string id, int level)[] ClassPrerequisites = Join(
            new[] { ("NU", 1), ("BE", 1), ("DA", 1), ("DC", 1), ("OR", 1), ("RF", 1), ("PU", 1), ("OP", 5) },
            Stages("OQF", 4), Stages("OQC", 4), Stages("OQB", 4), Stages("OCA", 2), Stages("OCT", 2));

        [TestCase(QueenNode.F0, AntRole.Cutter)]
        [TestCase(QueenNode.J0, AntRole.Gardener)]
        [TestCase(QueenNode.L0, AntRole.Carrier)]
        [TestCase(QueenNode.E0, AntRole.Digger)]
        [TestCase(QueenNode.N0, AntRole.Nurse)]
        [TestCase(QueenNode.W0, AntRole.Midden)]
        [TestCase(QueenNode.S0, AntRole.Soldier)]
        [TestCase(QueenNode.K0, AntRole.Spitter)]
        [TestCase(QueenNode.Z0, AntRole.Farmer)]
        public void BuyingAClass_MakesTheQueenLayIt(QueenNode node, AntRole role)
        {
            var colony = new AntColony(BroodWorld(), BroodTests.CycleSettings(), new TerrainLayout(20, new Vector2Int(20, 2), 30, 35), seed: 1);
            colony.RestoreNutrients(100000, 0, 0);
            colony.RestoreGalleries(Ids(ClassPrerequisites), Levels(ClassPrerequisites));
            colony.RestoreRaids(true, 1, 9999f);
            Assert.IsFalse(colony.Tree.IsRoleUnlocked(role), $"{role} começa travada");
            if (node == QueenNode.K0)
                Assert.AreEqual(BuyBlock.None, colony.TryBuy(QueenNode.S0), "a cuspideira vem depois do soldado");
            Assert.AreEqual(BuyBlock.None, colony.TryBuy(node), $"{node} comprável com a sala e o nível");
            Assert.IsTrue(colony.Tree.IsRoleUnlocked(role));

            colony.SetQueenPolicy(QueenMode.Specific, role);
            for (float t = 0f; t < 40f && colony.Brood.Count == 0; t += 0.1f)
                colony.Tick(0.1f);
            Assert.GreaterOrEqual(colony.Brood.Count, 1, "A rainha pôs um ovo.");
            Assert.AreEqual(role, colony.Brood.Brood[0].Role, $"O ovo é de {role}.");
        }

        [Test]
        public void ALockedClass_IsNotLaid()
        {
            var colony = new AntColony(BroodWorld(), BroodTests.CycleSettings(), new TerrainLayout(20, new Vector2Int(20, 2), 30, 35), seed: 1);
            colony.RestoreNutrients(100000, 0, 0);
            colony.SetQueenPolicy(QueenMode.Specific, AntRole.Carrier);
            for (float t = 0f; t < 40f && colony.Brood.Count == 0; t += 0.1f)
                colony.Tick(0.1f);
            Assert.GreaterOrEqual(colony.Brood.Count, 1);
            Assert.AreNotEqual(AntRole.Carrier, colony.Brood.Brood[0].Role, "Sem L0, a rainha não põe carregadora.");
        }

        // ---------------------------------------------------------------- ovos e vagas (2026-10-25)

        /// <summary>Nutrientes que saíram do saldo no passo em que a rainha pôs o primeiro ovo da classe.</summary>
        static int FirstEggCost(QueenNode? node, AntRole role, params (string id, int level)[] skills)
        {
            var colony = new AntColony(BroodWorld(), BroodTests.CycleSettings(), new TerrainLayout(20, new Vector2Int(20, 2), 30, 35), seed: 1);
            colony.RestoreNutrients(100000, 0, 0);
            (string id, int level)[] all = Join(ClassPrerequisites, skills);
            colony.RestoreGalleries(Ids(all), Levels(all));
            if (node.HasValue)
                Assert.AreEqual(BuyBlock.None, colony.TryBuy(node.Value), $"{node} comprável");
            colony.SetQueenPolicy(QueenMode.Specific, role);
            for (float t = 0f; t < 40f; t += 0.1f)
            {
                int before = colony.Nutrients;
                colony.Tick(0.1f);
                if (colony.Brood.Count > 0)
                    return before - colony.Nutrients;
            }
            Assert.Fail($"A rainha não pôs ovo de {role}.");
            return 0;
        }

        [TestCase("VO", null, AntRole.Worker)]
        [TestCase("VF", QueenNode.F0, AntRole.Cutter)]
        [TestCase("VL", QueenNode.L0, AntRole.Carrier)]
        [TestCase("VE", QueenNode.E0, AntRole.Digger)]
        [TestCase("VJ", QueenNode.J0, AntRole.Gardener)]
        [TestCase("VN", QueenNode.N0, AntRole.Nurse)]
        public void EggCost_TheQueenPaysLessForThatClassEgg(string skill, QueenNode? node, AntRole role)
        {
            int full = FirstEggCost(node, role), cheap = FirstEggCost(node, role, (skill, 5));
            Assert.AreEqual(0.7f, cheap / (float)full, 0.03f, $"ovo de {role}: sem {full} N, com {skill} completo {cheap} N");
            // Só a classe da galeria: o ovo da operária com a galeria da cortadeira custa o mesmo.
            if (role != AntRole.Worker)
                Assert.AreEqual(FirstEggCost(null, AntRole.Worker), FirstEggCost(null, AntRole.Worker, (skill, 5)), $"{skill} não mexe no ovo da operária");
        }

        /// <summary>Crias que a rainha pôs num corredor baixo (168 células, 7 vagas de 24) com 7 adultas, depois de 40 s.</summary>
        static (int brood, AntColony colony) BroodWithFullColony(params (string id, int level)[] skills)
        {
            ColonySettings settings = BroodTests.CycleSettings();
            typeof(ColonySettings).GetField("_initialAnts", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(settings, 7);
            var colony = new AntColony(BroodWorld(corridorHeight: 3), settings, new TerrainLayout(20, new Vector2Int(20, 2), 30, 35), seed: 1);
            colony.RestoreNutrients(100000, 0, 0);
            (string id, int level)[] all = Join(new[] { ("BE", 1) }, skills);
            colony.RestoreGalleries(Ids(all), Levels(all));
            colony.SetQueenPolicy(QueenMode.Specific, AntRole.Worker);
            for (float t = 0f; t < 40f; t += 0.1f)
                colony.Tick(0.1f);
            return (colony.Brood.Count, colony);
        }

        [Test]
        public void RoomyChambersAndTuckedIn_TheQueenLaysInAFullColony()
        {
            (int none, AntColony before) = BroodWithFullColony();
            Assert.AreEqual(7, before.AdultCapacity, "168 células / 24 por vaga");
            Assert.AreEqual(0, none, "Sem vaga, a rainha não põe.");
            foreach (string line in new[] { "VCC", "VEF" })
            {
                (int brood, AntColony after) = BroodWithFullColony(Stages(line));
                Assert.AreEqual(10, after.AdultCapacity, 1, $"{line} completa: ~1,5× as vagas");
                Assert.GreaterOrEqual(brood, 2, $"{line} completa: a rainha volta a pôr com a colônia cheia");
                Assert.LessOrEqual(after.Ants.Count + brood, after.AdultCapacity, line);
            }
        }

        // ---------------------------------------------------------------- cortadeira recolhe o pedaço caído (2026-10-25)

        [Test]
        public void TheCutter_PicksUpFallenLeavesAsItsOwnWork()
        {
            PixelGrid grid = MakeWorld(200);
            for (int x = 24; x <= 47; x++)
            for (int y = 1; y <= 3; y++)
                grid.SetWasteRoom(x, y, true, (byte)WasteMode.LeavesToNutrient);
            for (int x = 60; x < 70; x++)
            {
                grid.Set(x, 1, CellMaterial.FallenGrass);
                grid.SetMarked(x, 1, true);
            }
            AntColony colony = Colony(grid, SceneSettings(ants: 2), AntRole.Cutter);
            int ownPicks = 0, borrowedPicks = 0;
            var digging = new HashSet<Ant>();
            for (int i = 0; i < 60 * 600 && grid.PlantDebrisCount > 0; i++)
            {
                colony.Tick(Dt);
                foreach (Ant ant in colony.Ants)
                {
                    bool now = ant.State == AntState.Digging && CellMaterials.IsPlantDebris(grid.Get(ant.DigX, ant.DigY));
                    if (now && digging.Add(ant))
                    {
                        if (ant.ActingAsWorker)
                            borrowedPicks++;
                        else
                            ownPicks++;
                    }
                    else if (!now)
                        digging.Remove(ant);
                }
            }
            Assert.AreEqual(0, grid.PlantDebrisCount, "As cortadeiras recolhem todos os pedaços.");
            Assert.Greater(ownPicks, 0, "Recolher é trabalho da cortadeira.");
            Assert.AreEqual(0, borrowedPicks, "Ela não precisa agir como operária para recolher.");
        }

        static string[] Ids((string id, int level)[] skills) => Array.ConvertAll(skills, s => s.id);
        static int[] Levels((string id, int level)[] skills) => Array.ConvertAll(skills, s => s.level);

        // ---------------------------------------------------------------- Passo (OP)

        [Test]
        public void Stride_TheWorkerWalksFaster_UpToTheCeiling()
        {
            float slow = WalkToTheFarMark(), fast = WalkToTheFarMark(("OP", 5));
            ColonySettings scene = SceneSettings();
            float expected = scene.WorkerSpeedRate / scene.WorkerMaxSpeedRate; // 0,8 → 0,9 do teto: 0,889 do tempo
            Assert.AreEqual(expected, fast / slow, 0.04f, $"caminhada: sem {slow:0.0} s, com Passo completo {fast:0.0} s");
        }

        // ---------------------------------------------------------------- velocidade de quebra (OQF, OQC, OQB, FQF, FQC)

        /// <summary>Razão esperada da operária com a linha completa: −8% por etapa (2 níveis de −4%, somados) em 5 etapas, até o piso da cena.</summary>
        static float WorkerFullLineRatio()
        {
            ColonySettings scene = SceneSettings();
            return Mathf.Max(Mathf.Pow(0.92f, 5f), scene.WorkerMinDigTimeFactor / scene.WorkerTaskTimeFactor);
        }

        [Test]
        public void LeafCutting_TheWorkerCutsFaster_UpToTheFloor()
        {
            float slow = DigProbe.Median(Harvest(AntRole.Worker).digs.Plant, "folha");
            float fast = DigProbe.Median(Harvest(AntRole.Worker, Stages("OQF")).digs.Plant, "folha");
            Assert.AreEqual(WorkerFullLineRatio(), fast / slow, 0.05f, $"golpe em folha: sem {slow:0.00} s, com a linha {fast:0.00} s");
        }

        [Test]
        public void LeafGathering_TheWorkerPicksUpFasterOnlyTheFallenLeaf()
        {
            (LoadProbe _, DigProbe before) = Harvest(AntRole.Worker);
            (LoadProbe _, DigProbe after) = Harvest(AntRole.Worker, Stages("OQC"));
            float slow = DigProbe.Median(before.Debris, "folha coletável"), fast = DigProbe.Median(after.Debris, "folha coletável");
            Assert.AreEqual(WorkerFullLineRatio(), fast / slow, 0.05f, $"golpe em folha coletável: sem {slow:0.00} s, com a linha {fast:0.00} s");
            Assert.AreEqual(1f, DigProbe.Median(after.Plant, "folha") / DigProbe.Median(before.Plant, "folha"), 0.05f,
                            "A linha da folha coletável não muda o corte da folha em pé.");
        }

        [Test]
        public void BlockBreaking_TheWorkerBreaksBlocksFaster_UpToTheFloor()
        {
            float slow = DigProbe.Median(Dig(AntRole.Worker).digs.Soil, "bloco");
            float fast = DigProbe.Median(Dig(AntRole.Worker, Stages("OQB")).digs.Soil, "bloco");
            Assert.AreEqual(WorkerFullLineRatio(), fast / slow, 0.05f, $"golpe em bloco: sem {slow:0.00} s, com a linha {fast:0.00} s");
        }

        [Test]
        public void CutterLines_TheCutterCutsAndPicksUpFaster()
        {
            (LoadProbe _, DigProbe before) = Harvest(AntRole.Cutter);
            (LoadProbe _, DigProbe after) = Harvest(AntRole.Cutter, Join(Stages("FQF"), Stages("FQC")));
            float expected = Mathf.Pow(0.9f, 5f); // −10% por etapa (2 níveis de −5%, somados) em 5 etapas, sem piso
            float cut = DigProbe.Median(after.Plant, "folha") / DigProbe.Median(before.Plant, "folha");
            float pick = DigProbe.Median(after.Debris, "folha coletável") / DigProbe.Median(before.Debris, "folha coletável");
            Assert.AreEqual(expected, cut, 0.05f, "Lâmina: corte da cortadeira");
            Assert.AreEqual(expected, pick, 0.05f, "Recolha: coleta da cortadeira");
        }

        // ---------------------------------------------------------------- carga (OCF, OCA, OCT, LCF, LCA, LCT)

        [Test]
        public void LeafLoad_TheWorkerCarriesMoreLeaves_OneBelowTheCarrier()
        {
            LoadProbe without = Harvest(), alone = Harvest(Stages("OCF")), full = Harvest(Join(Stages("OCF"), Stages("LCF")));
            string trips = $"folhas por viagem: sem {LoadProbe.Histogram(without.PlantTrips)} | só OCF {LoadProbe.Histogram(alone.PlantTrips)} | OCF e LCF {LoadProbe.Histogram(full.PlantTrips)}";
            Assert.LessOrEqual(LoadProbe.Max(alone.PlantTrips), 3, "Sem a carregadora melhor, a operária para em 3 (carregadora 4 − 1). " + trips);
            Assert.GreaterOrEqual(LoadProbe.Share(alone.PlantTrips, 3), 0.5f, "Com a carga de folha, a maioria das viagens leva 3. " + trips);
            Assert.LessOrEqual(LoadProbe.Max(full.PlantTrips), 8, "Com tudo, nunca passa da carregadora − 1 (9 − 1). " + trips);
            Assert.Greater(LoadProbe.Mean(full.PlantTrips), LoadProbe.Mean(alone.PlantTrips) + 1f,
                           "Com a carregadora melhor, a operária leva bem mais folhas. " + trips);
        }

        [Test]
        public void WaterLoad_TheWorkerCarriesMoreWater()
        {
            LoadProbe without = Water(AntRole.Worker), with = Water(AntRole.Worker, Stages("OCA", 2));
            string trips = $"água por viagem: sem {LoadProbe.Histogram(without.WaterTrips)} | com OCA 2 {LoadProbe.Histogram(with.WaterTrips)}";
            Assert.AreEqual(1, LoadProbe.Max(without.WaterTrips), "Sem a linha, 1 água por viagem. " + trips);
            Assert.GreaterOrEqual(LoadProbe.Share(with.WaterTrips, 3), 0.5f, "Com duas etapas, a maioria leva 3. " + trips);
        }

        [Test]
        public void SoilLoad_TheWorkerCarriesMoreSoil_OneBelowTheDigger()
        {
            LoadProbe without = Dig(), alone = Dig(Stages("OCT")), full = Dig(Join(Stages("OCT"), Stages("ECT")));
            string trips = $"terra por viagem: sem {LoadProbe.Histogram(without.SoilTrips)} | só OCT {LoadProbe.Histogram(alone.SoilTrips)} | OCT e ECT {LoadProbe.Histogram(full.SoilTrips)}";
            Assert.GreaterOrEqual(LoadProbe.Share(without.SoilTrips, 3), 0.5f, "Sem a linha, a maioria leva 3. " + trips);
            Assert.GreaterOrEqual(LoadProbe.Share(alone.SoilTrips, 5), 0.5f, "Só com a linha, a maioria leva 5 (escavadora 6 − 1). " + trips);
            Assert.LessOrEqual(LoadProbe.Max(alone.SoilTrips), 5, "Sem a escavadora melhor, nunca passa de 5. " + trips);
            Assert.GreaterOrEqual(LoadProbe.Share(full.SoilTrips, 8), 0.5f, "Com a escavadora melhor, a maioria leva 8 (3 + 5). " + trips);
            Assert.LessOrEqual(LoadProbe.Max(full.SoilTrips), 8, trips);
        }

        // ---------------------------------------------------------------- escavadora (EQB, ECT, ER, ERQ; 2026-10-25)

        [Test]
        public void Shovel_TheDiggerBreaksBlocksFaster()
        {
            float slow = DigProbe.Median(Dig(AntRole.Digger).digs.Soil, "bloco");
            float fast = DigProbe.Median(Dig(AntRole.Digger, Stages("EQB")).digs.Soil, "bloco");
            float expected = Mathf.Pow(0.9f, 5f); // −10% por etapa (2 níveis de −5%, somados) em 5 etapas, sem piso
            Assert.AreEqual(expected, fast / slow, 0.05f, $"golpe da escavadora em bloco: sem {slow:0.00} s, com a Pá {fast:0.00} s");
        }

        [Test]
        public void DiggerSoilLoad_TheDiggerCarriesMoreSoil()
        {
            LoadProbe before = Dig(AntRole.Digger).probe, after = Dig(AntRole.Digger, Stages("ECT")).probe;
            string trips = $"terra da escavadora: sem {LoadProbe.Histogram(before.SoilTrips)} | com ECT {LoadProbe.Histogram(after.SoilTrips)}";
            Assert.GreaterOrEqual(LoadProbe.Share(before.SoilTrips, 6), 0.5f, "Sem a linha, a maioria leva 6. " + trips);
            Assert.LessOrEqual(LoadProbe.Max(before.SoilTrips), 6, trips);
            Assert.GreaterOrEqual(LoadProbe.Share(after.SoilTrips, 11), 0.5f, "Com a linha, a maioria leva 11. " + trips);
            Assert.LessOrEqual(LoadProbe.Max(after.SoilTrips), 11, trips);
        }

        [Test]
        public void RockBreaking_OnlyWithTheChamber_AndTheCrusherBreaksFaster()
        {
            (DigProbe locked, int untouched) = BreakRock(120f);
            Assert.AreEqual(RockCells, untouched, "Sem a Quebra de rocha, a escavadora não quebra rocha.");
            Assert.AreEqual(0, locked.Rock.Count);

            (DigProbe open, int left) = BreakRock(1500f, ("ER", 1));
            Assert.AreEqual(0, left, "Com a Quebra de rocha, as escavadoras quebram toda a rocha marcada.");
            (DigProbe crusher, int _) = BreakRock(1500f, Join(new[] { ("ER", 1) }, Stages("ERQ", 3)));
            float slow = DigProbe.Median(open.Rock, "rocha"), fast = DigProbe.Median(crusher.Rock, "rocha com Britador");
            float expected = Mathf.Pow(0.84f, 3f); // −16% por etapa (2 níveis de −8%, somados) em 3 etapas
            Assert.AreEqual(expected, fast / slow, 0.05f, $"golpe em rocha: sem {slow:0.00} s, com o Britador {fast:0.00} s");
        }

        [Test]
        public void CarrierLeafAndSoilLoads_TheCarrierCarriesMore()
        {
            LoadProbe plantBefore = Harvest(AntRole.Carrier).probe, plantAfter = Harvest(AntRole.Carrier, Stages("LCF")).probe;
            string leaves = $"folhas da carregadora: sem {LoadProbe.Histogram(plantBefore.PlantTrips)} | com LCF {LoadProbe.Histogram(plantAfter.PlantTrips)}";
            Assert.LessOrEqual(LoadProbe.Max(plantAfter.PlantTrips), 9, leaves);
            Assert.Greater(LoadProbe.Mean(plantAfter.PlantTrips), LoadProbe.Mean(plantBefore.PlantTrips) + 1f, leaves);

            // Terra: a escavadora é a especialista (2026-10-25); a carregadora fica 1 abaixo dela (5 → 10 com as duas linhas).
            LoadProbe soilBefore = Dig(AntRole.Carrier).probe, soilAfter = Dig(AntRole.Carrier, Join(Stages("LCT"), Stages("ECT"))).probe;
            string soil = $"terra da carregadora: sem {LoadProbe.Histogram(soilBefore.SoilTrips)} | com LCT e ECT {LoadProbe.Histogram(soilAfter.SoilTrips)}";
            Assert.GreaterOrEqual(LoadProbe.Share(soilBefore.SoilTrips, 5), 0.5f, soil);
            Assert.LessOrEqual(LoadProbe.Max(soilBefore.SoilTrips), 5, "escavadora 6 − 1. " + soil);
            Assert.GreaterOrEqual(LoadProbe.Share(soilAfter.SoilTrips, 10), 0.5f, soil);
            Assert.LessOrEqual(LoadProbe.Max(soilAfter.SoilTrips), 10, soil);
        }

        [Test]
        public void CarrierWaterLoad_TheCarrierCarriesMoreWater()
        {
            LoadProbe before = Water(AntRole.Carrier), after = Water(AntRole.Carrier, Stages("LCA"));
            string trips = $"água da carregadora: sem {LoadProbe.Histogram(before.WaterTrips)} | com LCA {LoadProbe.Histogram(after.WaterTrips)}";
            // A carga passa da de base (4), mas a formiga só pega a água a até 2 células dela (KI-065): numa poça da altura
            // do corredor cabem ~6 ao alcance, e a viagem seguinte leva a sobra. Por isso o teste olha o máximo, não a média.
            Assert.LessOrEqual(LoadProbe.Max(before.WaterTrips), 4, "Sem a linha, no máximo 4. " + trips);
            Assert.Greater(LoadProbe.Max(after.WaterTrips), 4, "Com a linha, a carregadora sai com mais de 4. " + trips);
            Assert.LessOrEqual(LoadProbe.Max(after.WaterTrips), 9, trips);
        }
    }
}
