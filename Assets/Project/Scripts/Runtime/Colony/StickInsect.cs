using System.Collections.Generic;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// O bicho-pau, chefe que vem matar a rainha (REQ-127, documento 52; cerco desde REQ-139). Entra por uma borda da área
    /// ativa e anda sobre o piso do mundo (<see cref="World.PixelGrid.GetSurfaceY"/>, a superfície gerada) até o ponto de onde
    /// cava; ali para (<see cref="Sieging"/>) e abre um túnel reto até a rainha com as garras, descendo por ele de cabeça
    /// (<see cref="HeadS"/> ao longo de <see cref="DivePath"/>). Estado da colônia (<see cref="AntColony.StickInsect"/>); vai
    /// para o save (versão 40; cerco na 46).
    /// </summary>
    public sealed class StickInsect
    {
        /// <summary>Altura da linha do corpo sobre a linha das patas, em células (o tórax na pose de caminhada).</summary>
        public const float BodyHeight = 14f;

        /// <summary>Do centro do corpo à ponta da cabeça, em células (metade de <see cref="StickInsectBody.BodyLength"/>).</summary>
        public const float HeadAhead = StickInsectBody.BodyLength * 0.5f;

        /// <summary>Centro do corpo no eixo X, em células (fracionário: anda devagar e suave). Parado no cerco.</summary>
        public float X { get; internal set; }

        /// <summary>Lado para onde anda: +1 para a direita, -1 para a esquerda (sempre rumo à rainha).</summary>
        public int Direction { get; internal set; }

        /// <summary>Linha das patas: a célula logo acima do piso do mundo na coluna do centro.</summary>
        public int FeetY { get; internal set; }

        public float Health { get; internal set; }
        public float MaxHealth { get; internal set; }

        /// <summary>Coluna do centro do corpo.</summary>
        public int Column => Mathf.FloorToInt(X);

        /// <summary>
        /// Chegou ao ponto de onde cava e está no cerco: parado, golpeando a cada
        /// <see cref="RaidSettings.StickInsectSiegeStrikeSeconds"/> e descendo pelo túnel.
        /// </summary>
        public bool Sieging { get; internal set; }

        /// <summary>
        /// A rainha morreu e o ataque acabou (pedido do desenvolvedor em 2026-12-07): tira a cabeça do túnel e anda até sair pela
        /// borda mais perto da área ativa. As formigas seguem lutando com ele e a garra segue golpeando. Vai para o save (versão 50).
        /// </summary>
        public bool Fleeing { get; internal set; }

        /// <summary>Segundos até o próximo golpe do cerco.</summary>
        public float StrikeCooldown { get; internal set; }

        /// <summary>Área que as garras golpeiam agora (a próxima do túnel ainda não aberta). Vale só no cerco.</summary>
        public RectInt ClawArea { get; internal set; }

        /// <summary>Área do último golpe (o desenho crava a garra nela). Não vai para o save.</summary>
        public RectInt StruckArea { get; internal set; }

        /// <summary>
        /// Já está atacando a colônia (começou o cerco): só daí em diante as formigas largam o trabalho para lutar. Vai para o
        /// save (versão 43).
        /// </summary>
        public bool Provoked { get; internal set; }

        /// <summary>
        /// Golpes dados no cerco. As garras se alternam: par é a garra de cá (<see cref="StickInsectPart.Claw"/>), ímpar a de
        /// lá (<see cref="StickInsectPart.FrontFar"/>). Vai para o save (versão 46).
        /// </summary>
        public int Strikes { get; internal set; }

        /// <summary>O último golpe foi da garra de cá (<see cref="StickInsectPart.Claw"/>).</summary>
        public bool LastStrikeNear => Strikes > 0 && (Strikes - 1) % 2 == 0;

        /// <summary>
        /// Caminho da descida, em células do mundo: o primeiro ponto é a cabeça quando o cerco começou (na altura do corpo
        /// sobre o piso); os outros, os centros das áreas do túnel, da boca até a que ele golpeia agora. Atrás do primeiro, o
        /// caminho segue reto na horizontal (o resto do corpo, ainda em pé sobre o chão).
        /// </summary>
        public List<Vector2> DivePath { get; } = new List<Vector2>();

        /// <summary>
        /// Quanto a ponta da cabeça já avançou pelo caminho da descida, em células (0 = onde o cerco começou). Ela para um
        /// pouco antes da área que as garras golpeiam.
        /// </summary>
        public float HeadS { get; internal set; }

        /// <summary>Ponto do caminho da descida a <paramref name="s"/> células do começo (negativo: atrás dele, sobre o chão).</summary>
        public Vector2 DivePoint(float s, out Vector2 tangent) => DivePoint(DivePath, Direction, s, out tangent);

        /// <summary>
        /// Ponto de um caminho de descida (<paramref name="path"/>, como <see cref="DivePath"/>) a <paramref name="s"/> células
        /// do começo, e a direção dele ali (rumo à cabeça). Atrás do começo, o caminho é a horizontal virada para
        /// <paramref name="direction"/>.
        /// </summary>
        public static Vector2 DivePoint(IReadOnlyList<Vector2> path, int direction, float s, out Vector2 tangent)
        {
            tangent = new Vector2(direction >= 0 ? 1f : -1f, 0f);
            if (path == null || path.Count == 0)
                return Vector2.zero;
            if (s <= 0f || path.Count == 1)
                return path[0] + tangent * s;
            for (int i = 1; i < path.Count; i++)
            {
                Vector2 segment = path[i] - path[i - 1];
                float length = segment.magnitude;
                if (length < 1e-4f)
                    continue;
                tangent = segment / length;
                if (s <= length || i == path.Count - 1)
                    return path[i - 1] + tangent * Mathf.Min(s, length);
                s -= length;
            }
            return path[path.Count - 1];
        }

        /// <summary>Comprimento do caminho de descida, do começo ao último ponto.</summary>
        public static float DiveLength(IReadOnlyList<Vector2> path)
        {
            float total = 0f;
            for (int i = 1; i < path.Count; i++)
                total += Vector2.Distance(path[i - 1], path[i]);
            return total;
        }
    }
}
