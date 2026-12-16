using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Números do bloco DEFESA das Estatísticas (pedido do desenvolvedor em 2026-12-16). Vão para o save (versão 65) na ordem
    /// de <see cref="DefenseCounters"/>. <see cref="RaidsSurvived"/> continua contando todo ataque que termina, porque libera a
    /// árvore e sobe o teto de cupins; <see cref="RaidsRepelled"/> só conta os que terminaram com a rainha viva.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Quantos contadores <see cref="DefenseCounters"/> devolve (e o save grava).</summary>
        public const int DefenseCounterCount = 7;

        /// <summary>Ataques de cupins que terminaram sem a rainha morrer no meio deles.</summary>
        public int RaidsRepelled { get; private set; }

        /// <summary>Vezes que a rainha morreu (cupins ou bicho-pau), com ou sem sacrifício depois.</summary>
        public int QueenDeaths { get; private set; }

        /// <summary>Formigas que o chicote matou.</summary>
        public int AntsKilledByWhip { get; private set; }

        /// <summary>A rainha morreu durante o ataque de cupins em curso (não vai para o save: o ataque também não vai).</summary>
        bool _queenDiedThisRaid;

        /// <summary>
        /// Os contadores da DEFESA, nesta ordem: ataques repelidos, mortes da rainha, formigas mortas em combate, formigas
        /// mortas pelo chicote, cupins mortos, cupins que fugiram e bichos-pau mortos.
        /// </summary>
        public int[] DefenseCounters() => new[]
        {
            RaidsRepelled, QueenDeaths, AntsKilledInCombat, AntsKilledByWhip, TermitesKilled, TermitesEscaped, StickInsectsKilled,
        };

        /// <summary>
        /// Restaura os contadores de um save na ordem de <see cref="DefenseCounters"/>. Posições que faltam voltam a 0 e
        /// negativas viram 0. Chame depois de <see cref="RestoreRaids"/>.
        /// </summary>
        public void RestoreDefense(int[] values)
        {
            int At(int i) => values != null && i < values.Length ? Mathf.Max(0, values[i]) : 0;
            RaidsRepelled = At(0);
            QueenDeaths = At(1);
            AntsKilledInCombat = At(2);
            AntsKilledByWhip = At(3);
            TermitesKilled = At(4);
            TermitesEscaped = At(5);
            StickInsectsKilled = At(6);
            _queenDiedThisRaid = false;
        }

        /// <summary>Save anterior à versão 65: sem como saber quais ataques mataram a rainha, todos contam como repelidos.</summary>
        public void RestoreLegacyDefense() => RestoreDefense(new[] { RaidsSurvived });

        /// <summary>Chamado ao fim de cada ataque de cupins, antes de zerar a marca do ataque.</summary>
        void CountRaidOutcome()
        {
            if (!_queenDiedThisRaid)
                RaidsRepelled++;
            _queenDiedThisRaid = false;
        }

        /// <summary>Chamado quando a rainha morre.</summary>
        void CountQueenDeath()
        {
            QueenDeaths++;
            if (RaidState == RaidState.Active)
                _queenDiedThisRaid = true;
        }
    }
}
