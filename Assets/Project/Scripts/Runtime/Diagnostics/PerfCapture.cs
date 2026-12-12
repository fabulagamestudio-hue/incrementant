using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Fabula.Incrementant.Diagnostics
{
    /// <summary>
    /// Captura de desempenho em arquivo (Shift+F11 no jogo): guarda, por frame, a duração real e o tempo de cada etapa do
    /// <see cref="SimProfiler"/> durante <see cref="DurationSeconds"/> e grava um resumo em texto em
    /// <c>persistentDataPath/PerfCaptures</c>. Serve para medir na build, onde o MCP não alcança. Guia: PerformanceGuide.md.
    /// </summary>
    public sealed class PerfCapture
    {
        public const float DurationSeconds = 30f;
        const int MaxFrames = 20000;
        const int StageCount = (int)ProfileStage.Count;
        // Faixas de duração do frame (ms) para repartir os frames lentos por etapa.
        static readonly float[] BucketMin = { 0f, 12f, 16.7f, 25f, 33f };
        static readonly string[] BucketNames = { "<12", "12-16,7", "16,7-25", "25-33", ">=33" };

        float[] _frameMs;
        float[] _stageMs;
        int[] _ticks, _rounds, _fullBuilds;
        readonly float[] _pendingStages = new float[StageCount];
        int _pendingTicks, _pendingRounds, _pendingFull;
        bool _hasPending;
        int _count;
        float _elapsed;
        string _header;
        readonly float[] _stateStart = new float[SimProfiler.StateSlots];

        public bool Running { get; private set; }

        /// <summary>Segundos já capturados (para o painel mostrar o andamento).</summary>
        public float Elapsed => _elapsed;

        /// <summary>Caminho do último arquivo gravado (vazio se nenhum).</summary>
        public string LastPath { get; private set; } = string.Empty;

        public void Start(SimProfiler profiler, string header)
        {
            _frameMs ??= new float[MaxFrames];
            _stageMs ??= new float[MaxFrames * StageCount];
            _ticks ??= new int[MaxFrames];
            _rounds ??= new int[MaxFrames];
            _fullBuilds ??= new int[MaxFrames];
            _count = 0;
            _elapsed = 0f;
            _hasPending = false;
            _header = header;
            for (int i = 0; i < SimProfiler.StateSlots; i++)
                _stateStart[i] = profiler.StateTotalMs(i);
            Running = true;
        }

        /// <summary>
        /// Chamar depois de <see cref="SimProfiler.EndFrame"/>. <paramref name="unscaledDelta"/> é a duração do frame
        /// ANTERIOR, então ela é pareada com as etapas guardadas na chamada anterior (PerformanceGuide 0.9).
        /// Devolve verdadeiro quando a captura terminou e o arquivo está pronto para <see cref="Finish"/>.
        /// </summary>
        public bool Record(float unscaledDelta, SimProfiler profiler)
        {
            if (!Running)
                return false;
            if (_hasPending && _count < MaxFrames)
            {
                _frameMs[_count] = unscaledDelta * 1000f;
                Array.Copy(_pendingStages, 0, _stageMs, _count * StageCount, StageCount);
                _ticks[_count] = _pendingTicks;
                _rounds[_count] = _pendingRounds;
                _fullBuilds[_count] = _pendingFull;
                _count++;
                _elapsed += unscaledDelta;
            }
            for (int s = 0; s < StageCount; s++)
                _pendingStages[s] = profiler.LastFrameMs((ProfileStage)s);
            _pendingTicks = profiler.LastFrameCount(ProfileCounter.Ticks);
            _pendingRounds = profiler.LastFrameCount(ProfileCounter.FieldRebuilds);
            _pendingFull = profiler.LastFrameCount(ProfileCounter.FieldFullBuilds);
            _hasPending = true;
            return _elapsed >= DurationSeconds || _count >= MaxFrames;
        }

        /// <summary>Encerra a captura, grava o resumo e devolve o caminho (ou a mensagem de erro).</summary>
        public string Finish(SimProfiler profiler, string footer)
        {
            Running = false;
            string text = BuildReport(profiler, footer);
            try
            {
                string folder = Path.Combine(Application.persistentDataPath, "PerfCaptures");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, $"captura_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.txt");
                File.WriteAllText(path, text, Encoding.UTF8);
                LastPath = path;
                Debug.Log($"PerfCapture: gravada em {path}");
                return path;
            }
            catch (Exception e)
            {
                Debug.LogError($"PerfCapture: falha ao gravar a captura: {e}");
                return "falha ao gravar: " + e.Message;
            }
        }

        string BuildReport(SimProfiler profiler, string footer)
        {
            var t = new StringBuilder(16384);
            t.AppendLine("Captura de desempenho (Shift+F11)");
            t.AppendLine(_header);
            t.AppendLine(footer);
            int n = _count;
            if (n == 0)
            {
                t.AppendLine("Nenhum frame capturado.");
                return t.ToString();
            }
            double totalMs = 0;
            for (int i = 0; i < n; i++)
                totalMs += _frameMs[i];
            double secs = totalMs / 1000.0;
            var sorted = new float[n];
            Array.Copy(_frameMs, sorted, n);
            Array.Sort(sorted);
            int over16 = 0, over25 = 0, over33 = 0, ticks = 0, rounds = 0, full = 0;
            for (int i = 0; i < n; i++)
            {
                if (_frameMs[i] > 16.7f) over16++;
                if (_frameMs[i] > 25f) over25++;
                if (_frameMs[i] > 33f) over33++;
                ticks += _ticks[i];
                rounds += _rounds[i];
                full += _fullBuilds[i];
            }
            t.AppendLine();
            t.AppendLine($"Frames {n} em {secs:0.0} s: {n / secs:0.0} fps; frame média {totalMs / n:0.00} ms, p50 {sorted[n / 2]:0.00}, " +
                         $"p90 {sorted[n * 9 / 10]:0.00}, p99 {sorted[Math.Min(n - 1, n * 99 / 100)]:0.00}, máx {sorted[n - 1]:0.0}");
            t.AppendLine($"Frames por segundo acima de 16,7 ms: {over16 / secs:0.00}; de 25 ms: {over25 / secs:0.00}; de 33 ms: {over33 / secs:0.00}");
            t.AppendLine($"Passos por segundo {ticks / secs:0.0}; rodadas de campos por segundo {rounds / secs:0.0}; " +
                         $"campos refeitos do zero por segundo {full / secs:0.0}");

            // Faixas: frames por segundo e média de cada etapa nos frames da faixa.
            int buckets = BucketMin.Length;
            var bucketFrames = new int[buckets];
            var bucketStage = new double[buckets, StageCount];
            var bucketFull = new int[buckets];
            var bucketRounds = new int[buckets];
            var bucketTicks = new int[buckets];
            var stageSum = new double[StageCount];
            var stageMax = new float[StageCount];
            for (int i = 0; i < n; i++)
            {
                int b = buckets - 1;
                while (b > 0 && _frameMs[i] < BucketMin[b])
                    b--;
                bucketFrames[b]++;
                bucketFull[b] += _fullBuilds[i];
                bucketRounds[b] += _rounds[i];
                bucketTicks[b] += _ticks[i];
                for (int s = 0; s < StageCount; s++)
                {
                    float ms = _stageMs[i * StageCount + s];
                    bucketStage[b, s] += ms;
                    stageSum[s] += ms;
                    if (ms > stageMax[s])
                        stageMax[s] = ms;
                }
            }
            t.AppendLine();
            t.Append("Faixa do frame (ms)     ");
            for (int b = 0; b < buckets; b++)
                t.Append($"{BucketNames[b],10}");
            t.AppendLine();
            t.Append("frames por segundo      ");
            for (int b = 0; b < buckets; b++)
                t.Append($"{bucketFrames[b] / secs,10:0.00}");
            t.AppendLine();
            t.Append("passos por frame        ");
            for (int b = 0; b < buckets; b++)
                t.Append($"{Ratio(bucketTicks[b], bucketFrames[b]),10:0.00}");
            t.AppendLine();
            t.Append("rodadas por frame       ");
            for (int b = 0; b < buckets; b++)
                t.Append($"{Ratio(bucketRounds[b], bucketFrames[b]),10:0.00}");
            t.AppendLine();
            t.Append("refeitos do zero/frame  ");
            for (int b = 0; b < buckets; b++)
                t.Append($"{Ratio(bucketFull[b], bucketFrames[b]),10:0.00}");
            t.AppendLine();
            t.AppendLine();
            t.AppendLine("Etapa (ms por frame)          média    máx   | média em cada faixa");
            for (int s = 0; s < StageCount; s++)
            {
                if (stageSum[s] <= 0.0)
                    continue;
                t.Append($"{(ProfileStage)s,-26} {stageSum[s] / n,7:0.000} {stageMax[s],7:0.0} |");
                for (int b = 0; b < buckets; b++)
                    t.Append($"{(bucketFrames[b] > 0 ? bucketStage[b, s] / bucketFrames[b] : 0.0),10:0.00}");
                t.AppendLine();
            }

            // Os 10 piores frames e as etapas que mais pesaram em cada um.
            var order = new int[n];
            for (int i = 0; i < n; i++)
                order[i] = i;
            Array.Sort(order, (a, b) => _frameMs[b].CompareTo(_frameMs[a]));
            t.AppendLine();
            t.AppendLine("Piores frames (etapas folha mais caras; Fields/ColonyTick incluem as de dentro):");
            var top = new int[4];
            for (int k = 0; k < Math.Min(10, n); k++)
            {
                int i = order[k];
                t.Append($"  {_frameMs[i],6:0.0} ms, {_ticks[i]} passo(s), {_rounds[i]} rodada(s), {_fullBuilds[i]} refeito(s):");
                Array.Fill(top, -1);
                for (int s = 0; s < StageCount; s++)
                {
                    var stage = (ProfileStage)s;
                    // Etapas que somam outras (contêm as de dentro) ficam fora do ranking.
                    if (stage == ProfileStage.ColonyTick || stage == ProfileStage.Fields || stage == ProfileStage.FieldNutrients)
                        continue;
                    float ms = _stageMs[i * StageCount + s];
                    for (int r = 0; r < top.Length; r++)
                    {
                        if (top[r] >= 0 && _stageMs[i * StageCount + top[r]] >= ms)
                            continue;
                        for (int m = top.Length - 1; m > r; m--)
                            top[m] = top[m - 1];
                        top[r] = s;
                        break;
                    }
                }
                foreach (int s in top)
                    if (s >= 0)
                        t.Append($" {(ProfileStage)s} {_stageMs[i * StageCount + s]:0.0}");
                t.AppendLine();
            }

            // Custo por estado da formiga (só com a medição por formiga ligada durante a captura).
            t.AppendLine();
            t.AppendLine("Formigas por estado antes do passo (ms por segundo de jogo real):");
            string[] states = Enum.GetNames(typeof(Colony.AntState));
            for (int i = 0; i < states.Length && i < SimProfiler.StateSlots; i++)
            {
                double ms = profiler.StateTotalMs(i) - _stateStart[i];
                if (ms / secs >= 1.0)
                    t.AppendLine($"  {states[i],-24} {ms / secs,8:0.0}");
            }
            return t.ToString();
        }

        static double Ratio(int a, int b) => b > 0 ? (double)a / b : 0.0;
    }
}
