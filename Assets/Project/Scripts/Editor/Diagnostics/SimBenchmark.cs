using System;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Diagnostics;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.World;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Fabula.Incrementant.EditorTools.Diagnostics
{
    /// <summary>
    /// Benchmark da simulação no editor, sem Play Mode e sem desenho: carrega um save, monta o mundo como
    /// <c>AntFarmGame.Regenerate</c> (com as configurações da cena aberta) e roda N segundos de jogo a 1 passo por frame.
    /// Mede o tempo por etapa (SimProfiler) e grava uma impressão digital do estado a cada intervalo, para conferir que
    /// uma otimização que não deveria mudar o comportamento chega ao mesmo estado. Guia: PerformanceGuide.md, Fase 0.
    /// </summary>
    public static class SimBenchmark
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("Incrementant/Diagnóstico/Benchmark do quicksave (20 s)")]
        static void RunFromMenu() => Debug.Log(Run(SaveStorage.QuickSavePath, 20f, 5f));

        /// <summary>Roda <paramref name="seconds"/> de jogo a partir do save e devolve o relatório em texto.</summary>
        public static string Run(string savePath, float seconds, float checkpointSeconds, bool detail = true)
        {
            var game = UnityEngine.Object.FindFirstObjectByType<AntFarmGame>();
            if (game == null)
                return "SimBenchmark: abra a cena AntFarm (nenhum AntFarmGame na cena).";
            GameSnapshot snap = SaveStorage.Read(savePath);
            if (snap == null)
                return "SimBenchmark: save não encontrado ou inválido em " + savePath;

            T Field<T>(string name) => (T)typeof(AntFarmGame).GetField(name, Private).GetValue(game);
            var terrain = Field<TerrainSettings>("_terrainSettings");
            var colonySettings = Field<ColonySettings>("_colonySettings");
            float ticksPerSecond = Field<float>("_ticksPerSecond");

            // Mesma ordem de AntFarmGame.Regenerate (sem cenário: plantas com a forma padrão).
            int seed = snap.Seed;
            var grid = new PixelGrid(terrain.WorldWidth, terrain.WorldHeight);
            var generator = new TerrainGenerator(terrain, seed, grid.Width, grid.Height, terrain.StartArea, terrain.SkyHeadroom);
            TerrainLayout layout = generator.Begin(grid);
            var granular = new GranularSimulation();
            var rain = new RainSimulation(Field<RainSettings>("_rainSettings"), seed) { AutomaticStorms = false };
            var water = new WaterSimulation(Field<WaterSettings>("_waterSettings"), grid, seed);
            snap.ApplyTo(grid);
            snap.ApplyTo(rain);
            snap.ApplyTo(water);
            var vegetation = new VegetationSimulation(Field<VegetationSettings>("_vegetationSettings"), seed, layout, grid.Width, biomes: grid.Biomes);
            var litter = new LitterFall(Field<LitterSettings>("_litterSettings"), seed);
            var nectar = new NectarDrip(Field<NectarSettings>("_nectarSettings"), seed);
            var oreFall = new LooseOreFall(Field<OreFallSettings>("_oreFallSettings"));
            vegetation.MarkPopulated(grid.Active, grid);
            snap.ApplyTo(vegetation);
            var colony = new AntColony(grid, colonySettings, layout, seed)
            {
                RaidSettings = Field<RaidSettings>("_raidSettings"), RaidsEnabled = Field<bool>("_termiteRaids"),
            };
            colony.AttachVegetation(vegetation);
            snap.ApplyTo(colony);

            var report = new StringBuilder();
            report.AppendLine($"SimBenchmark: {colony.Ants.Count} formigas, {seconds} s de jogo (mais 1 s de aquecimento), semente {seed}, área {grid.Active}");
            float dt = 1f / ticksPerSecond;
            int ticks = Mathf.RoundToInt(seconds * ticksPerSecond);
            int checkpointTicks = Mathf.Max(1, Mathf.RoundToInt(checkpointSeconds * ticksPerSecond));
            SimProfiler profiler = colony.Profiler;
            profiler.PerAntDetail = detail;
            // O primeiro segundo monta todos os campos do zero (o mesmo engasgo de carregar o save): fica fora da conta.
            int warmupTicks = Mathf.RoundToInt(ticksPerSecond);
            var watch = new Stopwatch();
            System.Collections.Generic.List<FieldSample> fieldsAtStart = null;
            float worstTickMs = 0f;
            // Passos lentos por faixa: o pico, não a média, é o que o jogador sente (PerformanceGuide 0.1).
            int over10 = 0, over16 = 0, over33 = 0;
            // Dentro de cada passo > 33 ms: etapas, coletas de lixo e passos de formiga lentos (PerformanceGuide 0.12).
            var slowSteps = new System.Collections.Generic.List<SlowStep>();
            colony.SlowSteps.Capture = detail ? slowSteps : null;
            var slowTicks = new StringBuilder();
            int slowTickLines = 0;
            for (int t = 1 - warmupTicks; t <= ticks; t++)
            {
                if (t == 1)
                {
                    profiler.ResetTotals();
                    slowSteps.Clear();
                    fieldsAtStart = SnapshotFields(colony);
                    watch.Start();
                }
                long tickStart = Stopwatch.GetTimestamp();
                int gcBefore = GC.CollectionCount(0), slowBefore = slowSteps.Count;
                long stage = SimProfiler.Now();
                rain.Step(grid, dt, 1);
                colony.Raining = rain.Weather == Weather.HeavyRain;
                profiler.Add(ProfileStage.Rain, stage);
                stage = SimProfiler.Now();
                water.Step(grid, dt);
                profiler.Add(ProfileStage.Water, stage);
                stage = SimProfiler.Now();
                vegetation.GrowthRate = colony.Effects.OutdoorGrowthRate;
                vegetation.Step(grid, dt);
                litter.Step(grid, dt, colony.IsAntAt);
                nectar.Step(grid, vegetation, dt);
                profiler.Add(ProfileStage.Vegetation, stage);
                stage = SimProfiler.Now();
                granular.Step(grid);
                oreFall.Step(grid, dt);
                profiler.Add(ProfileStage.Granular, stage);
                stage = SimProfiler.Now();
                colony.DeferFieldRefresh = false;
                colony.GameSpeed = 1;
                colony.Tick(dt);
                profiler.Add(ProfileStage.ColonyTick, stage);
                profiler.EndFrame(dt);
                if (t >= 1)
                {
                    float tickMs = SimProfiler.ToMs(Stopwatch.GetTimestamp() - tickStart);
                    worstTickMs = Mathf.Max(worstTickMs, tickMs);
                    if (tickMs > 10f) over10++;
                    if (tickMs > 16.7f) over16++;
                    if (tickMs > 33f)
                    {
                        over33++;
                        if (slowTickLines++ < 200)
                            AppendSlowTick(slowTicks, t * dt, tickMs, profiler, GC.CollectionCount(0) - gcBefore, slowSteps, slowBefore, slowTickLines <= 40);
                    }
                }
                if (t >= 1 && (t % checkpointTicks == 0 || t == ticks))
                    report.AppendLine($"  t={t * dt,6:0.0}s formigas={colony.Ants.Count,5} estado={Fingerprint(grid, colony):X16} alvos novos={grid.MarkAddVersion}");
                if (colony.GameOver)
                {
                    report.AppendLine("  fim de jogo no meio do benchmark");
                    break;
                }
            }
            double totalMs = watch.Elapsed.TotalMilliseconds;
            colony.SlowSteps.Capture = null;
            report.AppendLine($"Total {totalMs:0} ms, {totalMs / ticks:0.000} ms/passo, pior passo {worstTickMs:0.0} ms");
            report.AppendLine($"Passos acima de 10 ms: {over10}, de 16,7 ms: {over16}, de 33 ms: {over33} (de {ticks})");
            for (int i = 0; i < (int)ProfileStage.Count; i++)
            {
                var s = (ProfileStage)i;
                float ms = profiler.TotalMs(s);
                if (ms > 0f)
                    report.AppendLine($"  {s,-18} {ms,9:0.0} ms  {ms / ticks,7:0.000} ms/passo");
            }
            report.AppendLine("  Por estado (UpdateAnt):");
            for (int i = 0; i < SimProfiler.StateSlots; i++)
            {
                float ms = profiler.StateTotalMs(i);
                if (ms >= totalMs * 0.002)
                    report.AppendLine($"    {(AntState)i,-22} {ms,9:0.0} ms");
            }
            report.AppendLine("  Campos mais caros (só FlowField.Update; o resto da etapa é a coleta das origens):");
            var fieldsAtEnd = SnapshotFields(colony);
            var costs = new System.Collections.Generic.List<FieldSample>();
            foreach (FieldSample end in fieldsAtEnd)
            {
                FieldSample begin = fieldsAtStart?.Find(f => f.Name == end.Name) ?? default;
                costs.Add(new FieldSample
                {
                    Name = end.Name, Ticks = end.Ticks - begin.Ticks, Calls = end.Calls - begin.Calls, Full = end.Full - begin.Full,
                });
            }
            costs.Sort((a, b) => b.Ticks.CompareTo(a.Ticks));
            float fieldSum = 0f;
            int fullSum = 0;
            foreach (FieldSample c in costs)
            {
                fieldSum += SimProfiler.ToMs(c.Ticks);
                fullSum += c.Full;
            }
            report.AppendLine($"    soma de todos os campos: {fieldSum:0.0} ms, {fullSum} refeitos do zero");
            for (int i = 0; i < Mathf.Min(12, costs.Count); i++)
                report.AppendLine($"    {costs[i].Name,-28} {SimProfiler.ToMs(costs[i].Ticks),8:0.0} ms  {costs[i].Calls,5} chamadas  {costs[i].Full,4} do zero");
            report.AppendLine("  Ociosa por marca de decisão (_stepMark em que o passo terminou):");
            for (int i = 0; i < SimProfiler.MarkSlots; i++)
            {
                float ms = profiler.MarkTotalMs(i, out int steps);
                if (ms >= totalMs * 0.002)
                    report.AppendLine($"    marca {i,2}: {ms,9:0.0} ms em {steps,7} passos ({ms * 1000f / Mathf.Max(1, steps),7:0.0} µs/passo)");
            }
            report.AppendLine("  Ociosa por trecho (da marca até a próxima, em todos os passos que passaram por ela):");
            for (int i = 0; i < SimProfiler.MarkSlots; i++)
            {
                float ms = profiler.SegmentTotalMs(i, out int calls);
                if (ms >= totalMs * 0.002)
                    report.AppendLine($"    trecho {i,2}: {ms,9:0.0} ms em {calls,7} vezes ({ms * 1000f / Mathf.Max(1, calls),7:0.0} µs/vez)");
            }
            if (over33 > 0)
            {
                report.AppendLine($"  Passos > 33 ms (até 200; formigas só nos 40 primeiros): etapas > 2 ms, GC = coletas de lixo no passo, formigas >= {SlowStepLog.ThresholdMs:0} ms");
                report.Append(slowTicks);
            }
            AppendSlowStepGroups(report, slowSteps);
            return report.ToString();
        }

        static void AppendSlowTick(StringBuilder text, float time, float tickMs, SimProfiler profiler, int gc, System.Collections.Generic.List<SlowStep> steps, int first, bool ants)
        {
            text.Append($"    t={time,6:0.00}s {tickMs,6:0.0} ms GC={gc}:");
            for (int i = 0; i < (int)ProfileStage.Count; i++)
            {
                var stage = (ProfileStage)i;
                // ColonyTick engloba as outras; FieldUpdate repete o tempo dos campos.
                if (stage == ProfileStage.ColonyTick || stage == ProfileStage.FieldUpdate)
                    continue;
                float ms = profiler.LastFrameMs(stage);
                if (ms > 2f)
                    text.Append($" {stage}={ms:0.0}");
            }
            float sum = 0f;
            for (int i = first; i < steps.Count; i++)
                sum += steps[i].Ms;
            text.AppendLine($" | {steps.Count - first} formigas lentas somando {sum:0.0} ms");
            for (int i = first; ants && i < steps.Count && i < first + 4; i++)
            {
                SlowStep s = steps[i];
                text.AppendLine($"        {s.Ms,6:0.0} ms {(AntState)s.Before}->{(AntState)s.After} marca {s.Mark} (trecho {s.Segment}: {s.SegmentMs:0.0}) papel {s.Role} tarefa {s.Task} 2a {s.Second} em ({s.X},{s.Y})");
            }
        }

        /// <summary>Passos de formiga lentos de toda a corrida, agrupados por estado de entrada e marca final.</summary>
        static void AppendSlowStepGroups(StringBuilder report, System.Collections.Generic.List<SlowStep> steps)
        {
            if (steps.Count == 0)
                return;
            var groups = new System.Collections.Generic.Dictionary<long, float[]>();
            foreach (SlowStep s in steps)
            {
                long key = ((long)s.Before << 32) | (uint)(s.Mark * 100 + s.Segment);
                if (!groups.TryGetValue(key, out float[] g))
                    groups[key] = g = new float[3];
                g[0]++;
                g[1] += s.Ms;
                g[2] = Mathf.Max(g[2], s.Ms);
            }
            var keys = new System.Collections.Generic.List<long>(groups.Keys);
            keys.Sort((a, b) => groups[b][1].CompareTo(groups[a][1]));
            report.AppendLine($"  Formigas lentas (>= {SlowStepLog.ThresholdMs:0} ms) por estado, marca final e trecho mais caro: {steps.Count} passos");
            for (int i = 0; i < Mathf.Min(15, keys.Count); i++)
            {
                float[] g = groups[keys[i]];
                report.AppendLine($"    {(AntState)(int)(keys[i] >> 32),-20} marca {(int)(keys[i] & 0xffffffff) / 100,2} trecho {(int)(keys[i] & 0xffffffff) % 100,2}: {g[0],5:0} vezes, {g[1],8:0.0} ms, pior {g[2],6:0.0} ms");
            }
        }

        struct FieldSample
        {
            public string Name;
            public long Ticks;
            public int Calls, Full;
        }

        /// <summary>Tempo e chamadas acumulados de cada FlowField da colônia (campos soltos e vetores de campos).</summary>
        static System.Collections.Generic.List<FieldSample> SnapshotFields(AntColony colony)
        {
            var list = new System.Collections.Generic.List<FieldSample>();
            void Add(string name, FlowField field)
            {
                if (field == null)
                    return;
                int full = 0;
                foreach (int n in field.FallbackCounts)
                    full += n;
                list.Add(new FieldSample { Name = name, Ticks = field.UpdateTicks, Calls = field.UpdateCalls, Full = full });
            }
            for (Type type = typeof(AntColony); type != null; type = type.BaseType)
                foreach (FieldInfo info in type.GetFields(Private))
                {
                    if (info.FieldType == typeof(FlowField))
                        Add(info.Name, (FlowField)info.GetValue(colony));
                    else if (info.FieldType == typeof(FlowField[]) && info.GetValue(colony) is FlowField[] array)
                        for (int i = 0; i < array.Length; i++)
                            Add($"{info.Name}[{i}]", array[i]);
                }
            return list;
        }

        /// <summary>Hash do estado que o jogador vê: células da área ativa e posição, estado e carga de cada formiga.</summary>
        public static ulong Fingerprint(PixelGrid grid, AntColony colony)
        {
            const ulong Prime = 1099511628211UL;
            ulong hash = 14695981039346656037UL;
            void Mix(int value)
            {
                hash ^= (uint)value;
                hash *= Prime;
            }
            RectInt area = grid.Active;
            for (int y = area.yMin; y < area.yMax; y++)
                for (int x = area.xMin; x < area.xMax; x++)
                    Mix((int)grid.Get(x, y));
            Mix(colony.Ants.Count);
            foreach (Ant ant in colony.Ants)
            {
                Mix(ant.X);
                Mix(ant.Y);
                Mix((int)ant.State);
                Mix((int)ant.Role);
            }
            Mix(colony.Nutrients);
            return hash;
        }
    }
}
