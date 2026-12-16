using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Peças da lagarta (REQ-234, Art/Ants/Lagarta, geradas por <c>Source~/caterpillar_parts.py</c> a partir do concept
    /// aprovado): viradas para a direita, pivô no meio da base (os pés), encaixadas em fila a cada
    /// <see cref="Colony.Caterpillar.SegmentStep"/>. Ligadas por <b>Incrementant/Arte/Ligar arte das formigas por papel e dos
    /// cupins</b> (campo X ← <c>Caterpillar_X.png</c>).
    /// </summary>
    [System.Serializable]
    public sealed class CaterpillarArt
    {
        [Tooltip("Viva, da cauda para a cabeça: cauda (com o chifre), corpo, corpo, corpo sem pernas, corpo, cabeça.")]
        public Sprite Tail, Body, BodyBare, Head;
        [Tooltip("Morta (corpo de presa): as mesmas peças em tons de terra.")]
        public Sprite TailDead, BodyDead, BodyBareDead, HeadDead;
        [Tooltip("Pedaço que a formiga leva na boca (do tamanho de um item), centrado.")]
        public Sprite Chunk;

        public bool Complete => Tail && Body && BodyBare && Head && TailDead && BodyDead && BodyBareDead && HeadDead && Chunk;

        /// <summary>Peça do segmento <paramref name="index"/> de <paramref name="count"/> (0 = cauda): o 4º é o sem pernas.</summary>
        public Sprite Segment(int index, int count, bool dead)
        {
            if (index <= 0)
                return dead ? TailDead : Tail;
            if (index >= count - 1)
                return dead ? HeadDead : Head;
            return index == 3 ? (dead ? BodyBareDead : BodyBare) : (dead ? BodyDead : Body);
        }
    }
}
