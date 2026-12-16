using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Peças da minhoca (REQ-235, Art/Ants/Minhoca, geradas por <c>Source~/earthworm_parts.py</c> a partir do concept
    /// aprovado): viradas para a direita, pivô no meio da base, encaixadas em fila a cada
    /// <see cref="Colony.Earthworm.SegmentStep"/>. Ligadas por <b>Incrementant/Arte/Ligar arte das formigas por papel e dos
    /// cupins</b> (campo X ← <c>Earthworm_X.png</c>).
    /// </summary>
    [System.Serializable]
    public sealed class EarthwormArt
    {
        [Tooltip("Viva, da cauda para a cabeça: cauda, corpo (x4), clitelo, corpo, cabeça.")]
        public Sprite Tail, Body, Clitellum, Head;
        [Tooltip("Morta (corpo de presa): as mesmas peças em tons de terra.")]
        public Sprite TailDead, BodyDead, ClitellumDead, HeadDead;
        [Tooltip("Pedaço que a formiga leva na boca (do tamanho de um item), centrado.")]
        public Sprite Chunk;

        public bool Complete => Tail && Body && Clitellum && Head && TailDead && BodyDead && ClitellumDead && HeadDead && Chunk;

        /// <summary>Peça do segmento <paramref name="index"/> de <paramref name="count"/> (0 = cauda): o 6º é o clitelo.</summary>
        public Sprite Segment(int index, int count, bool dead)
        {
            if (index <= 0)
                return dead ? TailDead : Tail;
            if (index >= count - 1)
                return dead ? HeadDead : Head;
            return index == 5 ? (dead ? ClitellumDead : Clitellum) : (dead ? BodyDead : Body);
        }
    }
}
