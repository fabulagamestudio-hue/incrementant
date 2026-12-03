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
            "NCR", "NQC", "NOV", "NAL",
            "JNR", "JPL", "JQC", "JAG", "JQO",
            "SDN", "SVD", "SRG", "SVB", "SPT", "VS",
            "KDN", "KCD", "KAL", "KVD", "KPT", "VK",
            "F0", "J0", "L0", "E0", "N0", "W0", "S0", "K0", "Z0",
            "BTE", "BTS", "BGR", "BAR", "BAD", "BSE", "BRO", "BCO", "BFE", "BOU",
            "OQ", "OL", "BL",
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
            // Sem o bloco vazio: a medida é a carga e o golpe, não o aproveitamento (que tem o teste dele).
            AntColony colony = Colony(grid, AlwaysYield(SceneSettings(ants: 2)), role, skills);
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

        /// <summary>Os mesmos números, com todo bloco quebrado rendendo (<see cref="ColonySettings.EmptyBreakChance"/> 0).</summary>
        static ColonySettings AlwaysYield(ColonySettings settings)
        {
            typeof(ColonySettings).GetField("_emptyBreakChance", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(settings, 0f);
            return settings;
        }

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
            colony.RestoreRaids(true, 1, 99999f); // soldado e cuspideira esperam o primeiro ataque
            if (node == QueenNode.K0)
                Assert.AreEqual(BuyBlock.None, colony.TryBuy(QueenNode.S0), "a cuspideira vem depois do soldado");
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
        [TestCase("VS", QueenNode.S0, AntRole.Soldier)]
        [TestCase("VK", QueenNode.K0, AntRole.Spitter)]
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

        // ---------------------------------------------------------------- aproveitamento dos blocos (2026-10-26)

        /// <summary>
        /// Bloco de <paramref name="cells"/> células do material, marcado acima do corredor, quebrado por duas formigas do papel
        /// dado com os números da cena: quantas células sumiram e quantas vieram para a mão (cada aumento da carga conta uma).
        /// O minério vai a um depósito de minério no corredor, para a mão esvaziar e a formiga seguir cavando.
        /// </summary>
        static (int broken, int yielded) Salvage(CellMaterial material, AntRole role, int cells, params (string id, int level)[] skills)
        {
            PixelGrid grid = MakeWorld(200);
            int columns = cells / 3;
            for (int x = 60; x < 60 + columns; x++)
            for (int y = 4; y <= 6; y++)
            {
                grid.Set(x, y, material);
                Assert.IsTrue(grid.SetMarked(x, y, true));
            }
            if (CellMaterials.IsOre(material))
            {
                for (int x = 24; x <= 40; x++)
                for (int y = 1; y <= 3; y++)
                    Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Ore, true));
                RoomLiningTests.LineAllRooms(grid);
            }
            ColonySettings settings = SceneSettings(ants: 2);
            Assert.AreEqual(0.8f, settings.EmptyBreakChance, 1e-4f, "A cena começa com 80% de chance de o bloco vir vazio.");
            AntColony colony = Colony(grid, settings, role, skills);
            var granular = new GranularSimulation();
            var last = new Dictionary<Ant, int>();
            int yielded = 0;
            for (int i = 0; i < 60 * 3000 && grid.MarkedCount > 0; i++)
            {
                colony.Tick(Dt);
                granular.Step(grid);
                foreach (Ant ant in colony.Ants)
                {
                    last.TryGetValue(ant, out int before);
                    int now = ant.Carried == CellMaterials.ToCarried(material) ? ant.CarriedCount : 0;
                    yielded += Mathf.Max(0, now - before);
                    last[ant] = now;
                }
            }
            int left = 0;
            for (int x = 60; x < 60 + columns; x++)
            for (int y = 4; y <= 6; y++)
                left += grid.Get(x, y) == material ? 1 : 0;
            Assert.AreEqual(0, grid.MarkedCount, $"As formigas deveriam quebrar todo o bloco de {material}.");
            return (columns * 3 - left, yielded);
        }

        [TestCase("BTE", CellMaterial.Dirt)]
        [TestCase("BTS", CellMaterial.PackedSpoil)]
        [TestCase("BGR", CellMaterial.Grass)]
        [TestCase("BAR", CellMaterial.PackedSand)]
        [TestCase("BAD", CellMaterial.Compost)]
        [TestCase("BSE", CellMaterial.Litter)]
        [TestCase("BRO", CellMaterial.Rock)]
        [TestCase("BCO", CellMaterial.CopperOre)]
        [TestCase("BFE", CellMaterial.IronOre)]
        [TestCase("BOU", CellMaterial.GoldOre)]
        public void BlockSalvage_EachBlockHasItsLine_From80To20PercentEmpty(string line, CellMaterial material)
        {
            Assert.AreEqual(line, UpgradeCatalog.BlockLineOf(material));
            // A rocha só a escavadora quebra, com a Quebra de rocha; o resto, a operária.
            bool rock = material == CellMaterial.Rock;
            AntRole role = rock ? AntRole.Digger : AntRole.Worker;
            var basics = rock ? new[] { ("ER", 1) } : Array.Empty<(string, int)>();
            int cells = CellMaterials.IsOre(material) ? 30 : 60;
            (int broken, int yielded) without = Salvage(material, role, cells, basics);
            (int broken, int yielded) with = Salvage(material, role, cells, Join(basics, Stages(line)));
            string report = $"{material}: sem a linha {without.yielded} de {without.broken}, com a linha {with.yielded} de {with.broken}";
            Assert.AreEqual(cells, without.broken, report);
            Assert.AreEqual(cells, with.broken, report);
            Assert.That(without.yielded / (float)cells, Is.InRange(0.05f, 0.4f), "Sem a linha, ~20% rende. " + report);
            Assert.That(with.yielded / (float)cells, Is.InRange(0.6f, 0.95f), "Com a linha completa, ~80% rende. " + report);
        }

        /// <summary>
        /// As câmaras de entrada das ilhas (OQ, OL, BL) não mudam a formiga: só abrem as linhas. Sem a câmara, a primeira etapa
        /// é recusada por requisito; com ela, a compra passa.
        /// </summary>
        [TestCase("OQ", "OQF1")]
        [TestCase("OQ", "OQB1")]
        [TestCase("OL", "OCT1")]
        [TestCase("BL", "BTE1")]
        [TestCase("BL", "BAD1")]
        public void IslandChambers_OpenTheirLines(string chamber, string firstStage)
        {
            AntColony colony = Colony(MakeWorld(60), SceneSettings());
            colony.RestoreNutrients(10000, 10000, 0);
            Assert.AreEqual(BuyBlock.MissingRequirement, colony.TryBuyUpgrade(UpgradeCatalog.Get(firstStage), 1, out _), $"{firstStage} sem {chamber}");
            Assert.AreEqual(BuyBlock.None, colony.TryBuyUpgrade(UpgradeCatalog.Get(chamber), 1, out _), chamber);
            Assert.AreEqual(BuyBlock.None, colony.TryBuyUpgrade(UpgradeCatalog.Get(firstStage), 1, out _), $"{firstStage} com {chamber}");
        }

        [Test]
        public void BlockSalvage_OnlyTheBlocksLineCounts_AndPlantsAlwaysYield()
        {
            var effects = new UpgradeEffects();
            var levels = new UpgradeLevels();
            foreach ((string id, int level) in Stages("BTE"))
                levels.Set(id, level);
            effects.Recompute(levels);
            Assert.AreEqual(0.6f, effects.EmptyBreakCut(CellMaterial.Dirt), 1e-4f);
            Assert.AreEqual(0.6f, effects.EmptyBreakCut(CellMaterial.Mud), 1e-4f, "Terra mole conta como terra.");
            Assert.AreEqual(0f, effects.EmptyBreakCut(CellMaterial.Sand), "A linha da terra não mexe na areia.");
            foreach (CellMaterial always in new[] { CellMaterial.PlantGrass, CellMaterial.FallenLeaf, CellMaterial.Rubble, CellMaterial.GlowMushroom })
                Assert.IsNull(UpgradeCatalog.BlockLineOf(always), $"{always} sempre rende.");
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
        // ---------------------------------------------------------------- cuidadora (2026-10-26)

        static AntColony NurseColony(params (string id, int level)[] skills)
        {
            AntColony colony = NurseTests.MakeColony(ants: 0);
            colony.RestoreGalleries(Ids(skills), Levels(skills));
            colony.Spawn(AntRole.Nurse);
            return colony;
        }

        [Test]
        public void FullArms_EachStageLetsTheNurseCareForOneMoreBrood()
        {
            int Advanced(params (string id, int level)[] skills)
            {
                AntColony colony = NurseColony(skills);
                var eggs = new List<BroodRecord>();
                for (int i = 0; i < 6; i++)
                    eggs.Add(NurseTests.Brood(BroodStage.Egg, 50f));
                colony.RestoreBrood(eggs, 0f);
                for (float t = 0f; t < 12f; t += 0.1f)
                    colony.Tick(0.1f);
                int advanced = 0;
                foreach (BroodRecord b in colony.Brood.Brood)
                    advanced += b.Remaining < 50f ? 1 : 0;
                return advanced;
            }

            Assert.AreEqual(1, NurseColony().CareCapacity(AntRole.Nurse));
            Assert.AreEqual(6, NurseColony(Stages("NCR")).CareCapacity(AntRole.Nurse), "1 + 5 etapas");
            Assert.AreEqual(1, NurseColony(Stages("NCR")).CareCapacity(AntRole.Worker), "Só a cuidadora.");
            int without = Advanced(), with = Advanced(Stages("NCR"));
            Assert.LessOrEqual(without, 3, "Uma cria por vez: só as que ela tocou avançaram.");
            Assert.AreEqual(6, with, "Com NCR completa, ela cobre as 6.");
        }

        [Test]
        public void NimbleHands_TheNurseCaresFaster()
        {
            float Progress(params (string id, int level)[] skills)
            {
                AntColony colony = NurseColony(skills);
                colony.RestoreBrood(new[] { NurseTests.Brood(BroodStage.Pupa, 500f) }, 0f);
                for (float t = 0f; t < 60f; t += 0.1f)
                    colony.Tick(0.1f);
                return 500f - colony.Brood.Brood[0].Remaining;
            }

            float without = Progress(), with = Progress(Stages("NQC"));
            Assert.Greater(with, without * 1.15f, $"pupa em 60 s: sem {without:0.0} s, com NQC {with:0.0} s");
        }

        [Test]
        public void BountifulClutch_TheQueenSometimesLaysOneMoreEgg()
        {
            Assert.AreEqual(0f, NurseColony().Effects.ExtraEggChance);
            Assert.AreEqual(0.25f, NurseColony(Stages("NOV")).Effects.ExtraEggChance, 1e-5f, "5% por etapa");

            int Extra(float chance)
            {
                var cycle = new BroodCycle(new ColonySettings(), new System.Random(3)) { ExtraEggChance = chance };
                var context = new BroodContext
                {
                    Mode = QueenMode.Specific, Role = AntRole.Worker, Cost = 1, Nutrients = 1000000, AdultCapacity = 1000000,
                    NurserySlots = 1000000, Frozen = true, RoleProvider = () => AntRole.Worker, CostProvider = r => 1,
                };
                var born = new List<BroodRecord>();
                for (int lay = 0; lay < 400; lay++)
                    cycle.Tick(new ColonySettings().LayIntervalSeconds, context, born);
                return cycle.Count - 400;
            }

            Assert.AreEqual(0, Extra(0f), "Sem a linha, um ovo por postura.");
            int extra = Extra(0.25f);
            Assert.That(extra, Is.InRange(60, 140), $"Com 25%, cerca de 100 ovos a mais em 400 posturas ({extra}).");
        }

        [Test]
        public void ThriftyLarva_EachStageCutsAFeeding_TheLastOneStays()
        {
            for (int stages = 0; stages <= 3; stages++)
            {
                AntColony colony = NurseColony(Stages("NAL", stages));
                (int egg, int larva, int pupa, bool _) = NurseTests.FoodPerStage(colony);
                Assert.AreEqual(4 - stages, larva, $"NAL com {stages} etapa(s)");
                Assert.AreEqual(0, egg + pupa);
            }
        }
        // ---------------------------------------------------------------- jardineira (2026-10-26)

        /// <summary>
        /// Sala de nutrientes de x 30 a 59 (y 1 a 3) com <paramref name="beds"/> canteiros regados no meio da altura (y 2), a cada
        /// 3 colunas: os 4 lados ficam livres. Sem água nem planta no mapa, o canteiro que brota fica como terminou.
        /// </summary>
        static (AntColony colony, PixelGrid grid) GrowingBeds(int beds, float growSeconds, AntRole role, params (string id, int level)[] skills)
        {
            var grid = new PixelGrid(90, 16);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Bedrock);
                grid.SetSurfaceY(x, 6);
                for (int y = 4; y <= 6; y++)
                    grid.Set(x, y, CellMaterial.Dirt);
            }
            for (int x = 30; x <= 59; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetNutrientRoom(x, y, true));
            for (int i = 0; i < beds; i++)
            {
                grid.Set(31 + 3 * i, 2, CellMaterial.Spoil);
                Assert.IsTrue(grid.SetBed(31 + 3 * i, 2, BedStage.Growing, growSeconds));
            }
            var settings = new ColonySettings();
            typeof(ColonySettings).GetField("_initialAnts", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(settings, 2);
            var colony = new AntColony(grid, settings, new TerrainLayout(70, new Vector2Int(70, 1), 75, 80), seed: 2);
            foreach (Ant ant in colony.Ants)
                ant.Role = role;
            colony.RestoreGalleries(Ids(skills), Levels(skills));
            return (colony, grid);
        }

        /// <summary>Segundos até todos os canteiros brotarem (no máximo <paramref name="limit"/>).</summary>
        static float SproutAll((AntColony colony, PixelGrid grid) world, float limit)
        {
            float t = 0f;
            for (; t < limit && world.grid.GrowingBedCount > 0; t += 0.1f)
                world.colony.Tick(0.1f);
            Assert.AreEqual(0, world.grid.GrowingBedCount, "Os canteiros brotaram.");
            return t;
        }

        [Test]
        public void BountifulHarvest_EachBedYieldsTwo_UpToFourWithTheLine()
        {
            var before = GrowingBeds(3, 5f, AntRole.Worker);
            SproutAll(before, 120f);
            Assert.AreEqual(6, before.colony.GrownNutrients, "Sem a linha, 2 nutrientes por canteiro.");
            var one = GrowingBeds(3, 5f, AntRole.Worker, Stages("JNR", 1));
            SproutAll(one, 120f);
            Assert.AreEqual(9, one.colony.GrownNutrients, "Com JNR I, 3 por canteiro.");
            var after = GrowingBeds(3, 5f, AntRole.Worker, Stages("JNR", 2));
            SproutAll(after, 120f);
            Assert.AreEqual(12, after.colony.GrownNutrients, "Com JNR completa, 4 por canteiro (um em cada lado).");
        }

        [Test]
        public void FirmRoots_ThePlantSometimesStaysInTheBed()
        {
            int Planted(params (string id, int level)[] skills)
            {
                var world = GrowingBeds(9, 5f, AntRole.Worker, skills);
                SproutAll(world, 200f);
                int planted = 0;
                for (int k = 0; k < world.grid.BedCount; k++)
                {
                    world.grid.TryGetBed(k, out int x, out int y);
                    planted += world.grid.GetBedStage(x, y) == BedStage.Planted ? 1 : 0;
                }
                return planted;
            }

            Assert.AreEqual(0.5f, GrowingBeds(1, 5f, AntRole.Worker, Stages("JPL")).colony.Effects.BedKeepPlantChance, 1e-5f, "10% por etapa");
            Assert.AreEqual(0, Planted(), "Sem a linha, o canteiro sempre volta a esperar planta.");
            int kept = Planted(Stages("JPL"));
            Assert.That(kept, Is.InRange(1, 8), $"Com 50%, parte dos 9 canteiros fica com a planta, só esperando água ({kept}).");
        }

        [Test]
        public void GreenThumb_TheGardenerMakesTheBedsSproutFaster()
        {
            float before = SproutAll(GrowingBeds(3, 30f, AntRole.Gardener), 300f);
            float after = SproutAll(GrowingBeds(3, 30f, AntRole.Gardener, Stages("JQC")), 300f);
            Assert.Less(after, before * 0.9f, $"canteiros brotando: sem {before:0.0} s, com JQC {after:0.0} s");
        }

        [Test]
        public void DoubleDrop_SomeLeavesYieldTwiceTheWater()
        {
            int before = DewRoomTests.DropsIn(50f, AntRole.Worker, null, out _);
            int after = DewRoomTests.DropsIn(50f, AntRole.Worker, c => c.RestoreGalleries(Ids(Stages("JAG")), Levels(Stages("JAG"))), out _);
            Assert.AreEqual(8, before, "Sem a linha, 4 folhas × 2 intervalos.");
            Assert.Greater(after, before, $"Com JAG (50%), algumas gotas vêm em dobro ({after}).");
        }

        [Test]
        public void DewRhythm_GardenersSpeedUpTheDropsMore()
        {
            int before = DewRoomTests.DropsIn(60f, AntRole.Gardener, null, out bool tendedBefore);
            int after = DewRoomTests.DropsIn(60f, AntRole.Gardener, c => c.RestoreGalleries(Ids(Stages("JQO")), Levels(Stages("JQO"))), out bool tendedAfter);
            Assert.IsTrue(tendedBefore && tendedAfter, "As jardineiras cuidam da sala pronta.");
            Assert.Greater(after, before, $"gotas em 60 s: sem {before}, com JQO {after}");
        }

        // ---------------------------------------------------------------- soldado e cuspideira (2026-10-26)

        /// <summary>
        /// Guerreira na superfície (x = 60) e um cupim de vida sem fim a <paramref name="distance"/> células, na mesma linha. O
        /// cupim fica parado; morde só com <paramref name="termiteBites"/>.
        /// </summary>
        static (AntColony colony, Ant warrior, Termite termite) Duel(AntRole role, int distance, bool termiteBites,
                                                                    params (string id, int level)[] skills)
        {
            AntColony colony = Colony(MakeWorld(160), SceneSettings(), skills);
            colony.RaidsEnabled = true;
            colony.RestoreRaids(true, 1, 99999f);
            Ant warrior = colony.SpawnAt(role, 60, Surface + 1);
            Termite termite = colony.SpawnTermite(60 + distance, Surface + 1);
            termite.Health = termite.MaxHealth = 100000f;
            Freeze(termite, termiteBites);
            return (colony, warrior, termite);
        }

        static void Freeze(Termite termite, bool bites)
        {
            termite.Body.Cooldown = 5f;
            if (!bites)
                termite.AttackTimer = 5f;
        }

        /// <summary>Dano do primeiro golpe que o cupim leva (mordida ou cuspe), em até <paramref name="seconds"/>.</summary>
        static float FirstHit(AntColony colony, Termite termite, float seconds = 10f)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                float before = termite.Health;
                Freeze(termite, false);
                colony.Tick(Dt);
                if (termite.Health < before)
                    return before - termite.Health;
            }
            Assert.Fail("O cupim não levou golpe.");
            return 0f;
        }

        /// <summary>
        /// Mordidas (1 por segundo, a primeira na hora) que a guerreira aguenta de um cupim colado nela antes de morrer: os
        /// segundos até cair mais 1 (no máximo 60).
        /// </summary>
        static float BitesToFall(AntRole role, params (string id, int level)[] skills)
        {
            (AntColony colony, Ant warrior, Termite termite) = Duel(role, 1, true, skills);
            for (float t = 0f; t < 60f; t += 0.05f)
            {
                Freeze(termite, true);
                colony.Tick(0.05f);
                if (!Alive(colony, warrior))
                    return t + 1f;
            }
            return 60f;
        }

        static bool Alive(AntColony colony, Ant ant)
        {
            foreach (Ant a in colony.Ants)
                if (ReferenceEquals(a, ant))
                    return true;
            return false;
        }

        [Test]
        public void StrongMandibles_TheSoldierBitesTwiceAsHard()
        {
            (AntColony before, _, Termite a) = Duel(AntRole.Soldier, 1, false);
            (AntColony after, _, Termite b) = Duel(AntRole.Soldier, 1, false, Stages("SDN"));
            float plain = FirstHit(before, a), strong = FirstHit(after, b);
            Assert.AreEqual(3f, plain, 0.01f, "mordida do soldado");
            Assert.AreEqual(6f, strong, 0.01f, $"com SDN completa: {strong}");
        }

        [Test]
        public void Carapace_TheSoldierLastsTwiceAsLong()
        {
            float plain = BitesToFall(AntRole.Soldier), tough = BitesToFall(AntRole.Soldier, Stages("SVD"));
            Assert.AreEqual(9f, plain, 1f, "sem SVD o soldado aguenta ~9 mordidas (18 de vida, 2 por mordida)");
            Assert.AreEqual(2f, tough / plain, 0.2f, $"mordidas até cair: sem {plain:0}, com SVD {tough:0}");
        }

        [Test]
        public void Recovery_TheWoundedSoldierStartsHealingSooner()
        {
            float Healed(params (string id, int level)[] skills)
            {
                AntColony colony = Colony(MakeWorld(160), SceneSettings(), skills);
                Ant soldier = colony.SpawnAt(AntRole.Soldier, 60, Surface + 1);
                colony.Tick(Dt);
                soldier.Wounds = 6f;
                soldier.LastHitTime = colony.SimulationTime;
                for (float t = 0f; t < 6f; t += 0.1f)
                    colony.Tick(0.1f);
                return 6f - soldier.Wounds;
            }
            Assert.AreEqual(0f, Healed(), 1e-4f, "sem SRG a cura começa só depois de 10 s");
            Assert.Greater(Healed(Stages("SRG", 3)), 1f, "com SRG completa começa em 4 s");
        }

        [Test]
        public void Charge_TheSoldierWalksFasterInBattle()
        {
            int Walked(params (string id, int level)[] skills)
            {
                (AntColony colony, Ant soldier, Termite far) = Duel(AntRole.Soldier, 90, false, skills);
                for (float t = 0f; t < 2f; t += 0.02f)
                {
                    Freeze(far, false);
                    colony.Tick(0.02f);
                }
                Assert.AreEqual(AntState.Fighting, soldier.State);
                return Mathf.Abs(soldier.X - 60);
            }
            int slow = Walked(), fast = Walked(Stages("SVB", 3));
            Assert.Greater(fast, slow, $"células em 2 s indo ao cupim: sem {slow}, com SVB {fast}");
        }

        [Test]
        public void StrongAcid_TheSpitHitsTwiceAsHard()
        {
            (AntColony before, _, Termite a) = Duel(AntRole.Spitter, 5, false);
            (AntColony after, _, Termite b) = Duel(AntRole.Spitter, 5, false, Stages("KDN"));
            Assert.AreEqual(2f, FirstHit(before, a), 0.01f, "cuspe sem KDN");
            Assert.AreEqual(4f, FirstHit(after, b), 0.01f, "cuspe com KDN completa");
        }

        [Test]
        public void FireRate_TheSpitterSpitsMoreOften()
        {
            int Spits(params (string id, int level)[] skills)
            {
                (AntColony colony, _, Termite termite) = Duel(AntRole.Spitter, 5, false, skills);
                int hits = 0;
                for (float t = 0f; t < 12f; t += Dt)
                {
                    float before = termite.Health;
                    Freeze(termite, false);
                    colony.Tick(Dt);
                    hits += termite.Health < before ? 1 : 0;
                }
                return hits;
            }
            int slow = Spits(), fast = Spits(Stages("KCD"));
            Assert.AreEqual(1f / 0.59f, fast / (float)slow, 0.25f, $"cuspes em 12 s: sem {slow}, com KCD {fast}");
        }

        [Test]
        public void Range_TheSpitterSpitsFromFartherAway()
        {
            int FirstSpitDistance(params (string id, int level)[] skills)
            {
                (AntColony colony, Ant spitter, Termite termite) = Duel(AntRole.Spitter, 12, false, skills);
                for (float t = 0f; t < 10f; t += Dt)
                {
                    Freeze(termite, false);
                    colony.Tick(Dt);
                    if (colony.Spits.Count > 0)
                        return Mathf.Max(Mathf.Abs(termite.X - spitter.X), Mathf.Abs(termite.Y - spitter.Y));
                }
                Assert.Fail("A cuspideira não cuspiu.");
                return 0;
            }
            Assert.LessOrEqual(FirstSpitDistance(), 8, "sem KAL ela chega a 8 células para cuspir");
            Assert.AreEqual(12, FirstSpitDistance(Stages("KAL")), "com KAL completa (13) cospe de onde está");
        }

        [Test]
        public void LightArmor_TheSpitterLastsLonger()
        {
            float plain = BitesToFall(AntRole.Spitter), tough = BitesToFall(AntRole.Spitter, Stages("KVD", 3));
            Assert.AreEqual(1.728f, tough / plain, 0.3f, $"mordidas até cair: sem {plain:0}, com KVD {tough:0}");
        }

        /// <summary>Guerreira 6 s depois do aviso de ataque, com o posto da classe pintado na superfície (x 90 a 100).</summary>
        static Ant AfterWarning(AntRole role, params (string id, int level)[] skills)
        {
            PixelGrid grid = MakeWorld(160);
            byte kind = GuardPosts.Of(role);
            for (int x = 90; x <= 100; x++)
            for (int y = Surface + 1; y <= Surface + 3; y++)
                Assert.IsTrue(grid.SetGuardPost(x, y, kind, true));
            AntColony colony = Colony(grid, SceneSettings(), skills);
            colony.RaidsEnabled = true;
            colony.RestoreRaids(true, 1, 99999f);
            Ant warrior = colony.SpawnAt(role, 60, Surface + 1);
            colony.ForceRaid();
            for (float t = 0f; t < 6f; t += 0.05f)
                colony.Tick(0.05f);
            Assert.AreEqual(RaidState.Warning, colony.RaidState, "ainda no aviso");
            return warrior;
        }

        [TestCase(AntRole.Soldier, "GS", "SPT")]
        [TestCase(AntRole.Spitter, "GK", "KPT")]
        public void Readiness_OnTheWarningTheClassWaitsInItsPost(AntRole role, string room, string readiness)
        {
            Ant without = AfterWarning(role, (room, 1));
            Assert.IsFalse(without.OnGuard, "sem a prontidão, o aviso não muda nada");
            Ant with = AfterWarning(role, (room, 1), (readiness, 1));
            Assert.IsTrue(with.OnGuard, $"com {readiness} ela espera no posto");
            Assert.That(with.X, Is.InRange(90, 100), $"dentro da área pintada (x = {with.X}, y = {with.Y})");
        }
    }
}
