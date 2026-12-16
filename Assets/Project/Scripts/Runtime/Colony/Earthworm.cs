using System.Collections.Generic;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Estado da minhoca (REQ-235). Gravado no save: não renumerar. Os valores 0 a 4 eram da minhoca escondida da versão 69
    /// (pendente, escondida, saindo, à vista, fugindo) e são descartados ao carregar.
    /// </summary>
    public enum EarthwormState : byte
    {
        /// <summary>Atravessa o formigueiro de uma borda à outra, cavando à frente e deixando terra fofa atrás.</summary>
        Crossing = 5,
    }

    /// <summary>
    /// A minhoca (REQ-235, documento 56, travessia pedida pelo desenvolvedor em 2026-12-16): entra pela terra de um lado do
    /// formigueiro, atravessa numa linha ondulada cavando tudo à frente e sai pelo outro lado. O corpo é uma linha
    /// (<see cref="Trail"/>) da cauda (0) à cabeça (o último ponto), com os pontos no meio da base de cada célula; os
    /// <see cref="Segments"/> segmentos ficam nela a cada <see cref="SegmentStep"/>. Não ocupa célula da grade.
    /// </summary>
    public sealed class Earthworm
    {
        /// <summary>Segmentos do corpo, da cauda (0) para a cabeça (documento 56: 8 segmentos; o 6º é o clitelo).</summary>
        public const int Segments = 8;

        /// <summary>Distância entre os pontos de encaixe de dois segmentos, em células (30 texels do concept).</summary>
        public const float SegmentStep = 30f / 8f;

        /// <summary>Da cauda à cabeça, em células (entre os pontos de encaixe).</summary>
        public const float Length = SegmentStep * (Segments - 1);

        public EarthwormState State { get; internal set; } = EarthwormState.Crossing;
        public float Health { get; internal set; }
        public float MaxHealth { get; internal set; }

        /// <summary>Para onde anda: +1 direita, -1 esquerda.</summary>
        public int Direction { get; internal set; } = 1;

        /// <summary>Linha do meio da onda (a do chão da célula aberta sorteada no formigueiro).</summary>
        public int BaseRow { get; internal set; }

        /// <summary>Coluna onde ela começa a cavar; antes dela atravessa a terra sem abrir.</summary>
        public float StartX { get; internal set; }

        /// <summary>Coluna onde ela para de cavar e afunda na terra; com a cauda além dela, sai de cena.</summary>
        public float EndX { get; internal set; }

        /// <summary>Segundos do piscar da mordida (só visual).</summary>
        public float HitTimer { get; internal set; }

        /// <summary>Distância andada, em células: a onda do corpo no desenho.</summary>
        public float Crawled { get; internal set; }

        /// <summary>Linha do corpo, da cauda à cabeça (meio da base de cada célula).</summary>
        internal readonly List<Vector2> Trail = new List<Vector2>();

        /// <summary>Próxima célula da cabeça (já cavada); sem alvo, o passo escolhe a seguinte.</summary>
        internal Vector2 Target;
        internal bool HasTarget;

        /// <summary>Células por onde a cabeça passou, com o <see cref="Crawled"/> da entrada: viram terra fofa quando a cauda passa.</summary>
        internal readonly Queue<(Vector2Int cell, float crawled)> Passed = new Queue<(Vector2Int, float)>();

        /// <summary>Segmento com a célula à vista (fora da terra) neste passo; os outros não são desenhados.</summary>
        internal readonly bool[] Shown = new bool[Segments];

        /// <summary>Algum segmento fora da terra neste passo.</summary>
        public bool Visible
        {
            get
            {
                foreach (bool shown in Shown)
                {
                    if (shown)
                        return true;
                }
                return false;
            }
        }

        public bool SegmentShown(int index) => (uint)index < Segments && Shown[index];

        public Vector2 HeadPoint => Trail.Count > 0 ? Trail[Trail.Count - 1] : Vector2.zero;
        public Vector2 TailPoint => Trail.Count > 0 ? Trail[0] : Vector2.zero;

        /// <summary>
        /// Ponto de encaixe do segmento <paramref name="index"/> (0 = cauda) e a direção do corpo ali (rumo à cabeça), medido da
        /// cabeça pela linha. Além do começo da linha, segue reto.
        /// </summary>
        public Vector2 SegmentPoint(int index, out Vector2 tangent) =>
            PointFromHead((Segments - 1 - Mathf.Clamp(index, 0, Segments - 1)) * SegmentStep, out tangent);

        /// <summary>Ponto a <paramref name="back"/> células da cabeça pela linha, e a direção rumo à cabeça.</summary>
        public Vector2 PointFromHead(float back, out Vector2 tangent)
        {
            tangent = Vector2.right;
            if (Trail.Count == 0)
                return Vector2.zero;
            for (int i = Trail.Count - 1; i > 0; i--)
            {
                Vector2 a = Trail[i - 1], b = Trail[i];
                float length = Vector2.Distance(a, b);
                if (length < 1e-4f)
                    continue;
                tangent = (b - a) / length;
                if (back <= length)
                    return b - tangent * back;
                back -= length;
            }
            return Trail[0] - tangent * back;
        }

        /// <summary>Comprimento da linha, em células.</summary>
        public float TrailLength
        {
            get
            {
                float total = 0f;
                for (int i = 1; i < Trail.Count; i++)
                    total += Vector2.Distance(Trail[i - 1], Trail[i]);
                return total;
            }
        }

        /// <summary>
        /// Leva a ponta (a cabeça com <paramref name="head"/>, senão a cauda) até <paramref name="step"/> células rumo a
        /// <paramref name="target"/>; o corpo vem atrás pela linha, e a outra ponta encurta para o corpo manter o comprimento.
        /// <c>true</c> = chegou.
        /// </summary>
        internal bool MoveEnd(bool head, Vector2 target, float step)
        {
            if (Trail.Count == 0)
                return true;
            int end = head ? Trail.Count - 1 : 0;
            Vector2 from = Trail[end];
            Vector2 to = Vector2.MoveTowards(from, target, step);
            Crawled += Vector2.Distance(from, to);
            int next = head ? end - 1 : 1;
            // Um ponto novo a cada meia célula; entre eles, a ponta só desliza.
            if (Trail.Count < 2 || Vector2.Distance(Trail[next], from) >= 0.5f)
            {
                if (head)
                    Trail.Add(to);
                else
                    Trail.Insert(0, to);
            }
            else
                Trail[end] = to;
            Trim(head);
            return (to - target).sqrMagnitude < 1e-6f;
        }

        /// <summary>Corta a ponta oposta a <paramref name="keepHead"/> além do comprimento do corpo (mais uma folga).</summary>
        void Trim(bool keepHead)
        {
            const float Spare = 1f;
            float total = TrailLength;
            while (Trail.Count > 2 && total > Length + Spare)
            {
                int far = keepHead ? 0 : Trail.Count - 1, near = keepHead ? 1 : Trail.Count - 2;
                float piece = Vector2.Distance(Trail[far], Trail[near]);
                if (total - piece >= Length + Spare)
                {
                    Trail.RemoveAt(far);
                    total -= piece;
                    continue;
                }
                // Encurta o último trecho até sobrar o comprimento certo.
                float keep = piece - (total - (Length + Spare));
                Trail[far] = Vector2.MoveTowards(Trail[near], Trail[far], keep);
                break;
            }
        }
    }

    /// <summary>
    /// Minhoca no save (versão 69; 70: a travessia). Estado, vida, a linha do corpo (pares x, y) e, desde a 70, o lado, a linha
    /// da onda e as colunas de começo e fim. Os registros da versão 69 (minhoca escondida) são descartados.
    /// </summary>
    public struct EarthwormRecord
    {
        public byte State;
        public float Health, MaxHealth;
        /// <summary>Só na versão 69 (relógio da fuga); sem uso.</summary>
        public float FleeTimer;
        /// <summary>Só na versão 69; sem uso.</summary>
        public bool HeadLeads;
        public float[] Trail;
        public int Direction, BaseRow;
        public float StartX, EndX;
    }
}
