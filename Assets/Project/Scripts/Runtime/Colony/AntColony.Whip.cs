using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Chicote (pedido do desenvolvedor em 2026-12-14): o pincel abaixo do Dedo. Um clique fere toda formiga no círculo do
    /// pincel com <see cref="RaidSettings.WhipDamageShare"/> da vida total dela e deixa todas as ações dela (andar, cavar,
    /// carregar, morder) <see cref="RaidSettings.WhipSpeedRate"/> vezes mais rápidas por <see cref="RaidSettings.WhipSeconds"/>.
    /// A rainha fica de fora. A recarga do botão é do <c>AntFarmGame</c>.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Cliques do chicote que atingiram pelo menos uma formiga nesta colônia (para o tutorial; não é salvo).</summary>
        public int WhipHits { get; private set; }

        /// <summary>
        /// Chicoteia as formigas no círculo de raio <paramref name="radius"/> em volta da célula: dano, recomeço do tempo de cura
        /// e o bônus de velocidade (renovado, não somado). Quem chega à vida total morre. Devolve quantas foram atingidas.
        /// </summary>
        public int WhipAt(int cx, int cy, int radius)
        {
            if (GameOver)
                return 0;
            int r2 = radius * radius, count = 0;
            float share = RaidSettings.WhipDamageShare;
            for (int i = _ants.Count - 1; i >= 0; i--)
            {
                Ant ant = _ants[i];
                if (ant.Sacrificing || ant.OnStickInsect)
                    continue;
                int dx = ant.X - cx, dy = ant.Y - cy;
                if (dx * dx + dy * dy > r2)
                    continue;
                count++;
                float max = MaxHealthOf(ant.Role);
                float taken = max * share;
                ant.Wounds += taken;
                ant.LastHitTime = SimulationTime;
                ant.WhipUntil = SimulationTime + RaidSettings.WhipSeconds;
                bool killed = ant.Wounds >= max;
                EmitDamage(ant.X, ant.Y, taken, toAnt: true, killed: killed);
                EmitFx(FxId.AntHurt, ant.X, ant.Y);
                if (killed)
                {
                    KillAnt(i);
                    AntsKilledByWhip++;
                    Emit(SfxId.AntDie, ant.X, ant.Y);
                }
            }
            if (count > 0)
            {
                WhipHits++;
                Emit(SfxId.Whip, cx, cy);
            }
            return count;
        }

        /// <summary>A formiga está com o bônus do chicote agora.</summary>
        public bool IsWhipped(Ant ant) => SimulationTime < ant.WhipUntil;

        /// <summary>Fator sobre a contagem do <see cref="Ant.Cooldown"/>: o do chicote enquanto dura, 1 fora dele.</summary>
        float WhipRate(Ant ant) => IsWhipped(ant) ? RaidSettings.WhipSpeedRate : 1f;
    }
}
