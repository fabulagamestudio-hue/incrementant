using System.Collections.Generic;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Criatura de fora que vira alimento quando morre (documento 56). Valores gravados no save: não renumerar; nova entra no
    /// fim.
    /// </summary>
    public enum PreyKind : byte
    {
        Caterpillar = 0,
        Earthworm = 1,
        // 2 foi a lagarta-amiga (REQ-236, removida em 2026-12-16): não reaproveitar; o save descarta corpos e pedaços com ele.
    }

    /// <summary>
    /// Pose do corpo morto: a âncora de cada segmento (o meio da base da peça, na célula), da cauda (0) para a cabeça, e o lado
    /// para onde a cabeça aponta. Não muda depois de deitado: o corpo e os pedaços tirados dele são recortados dela
    /// (<see cref="PreyShape"/>).
    /// </summary>
    public sealed class PreyPose
    {
        public readonly Vector2Int[] Anchors;
        /// <summary>+1 = cabeça para a direita; -1 = para a esquerda (as peças espelhadas).</summary>
        public readonly int Facing;

        public PreyPose(Vector2Int[] anchors, int facing)
        {
            Anchors = anchors ?? System.Array.Empty<Vector2Int>();
            Facing = facing < 0 ? -1 : 1;
        }
    }

    /// <summary>
    /// Corpo de presa no chão (REQ-233, documento 56): a criatura morta deitada onde caiu, recortada em blocos de uma célula
    /// (8x8 texels do desenho, <see cref="PreyShape"/>). As formigas da seção Presas tiram um bloco por mordida, o mais perto
    /// delas, e cada bloco vira um <see cref="PreyPiece"/> levado à rainha. O corpo fica com buracos. Não apodrece.
    /// </summary>
    public sealed class PreyCorpse
    {
        public PreyKind Kind;
        public PreyPose Pose;
        /// <summary>Células dos blocos que restam.</summary>
        public readonly List<Vector2Int> Blocks = new List<Vector2Int>();
        /// <summary>Nutrientes de cada bloco, antes dos bônus de entrega.</summary>
        public int BlockValue;

        public int Left => Blocks.Count;
    }

    /// <summary>
    /// Pedaço de presa (um bloco tirado do corpo): na boca de uma formiga a caminho da rainha, largado no chão no meio do
    /// caminho ou junto da rainha, que o come em <see cref="RaidSettings.PreyEatSeconds"/>.
    /// </summary>
    public sealed class PreyPiece
    {
        public PreyKind Kind;
        public int Value;
        public int X, Y;
        /// <summary>Pose do corpo de onde saiu e a célula do bloco nela (o desenho do pedaço); null = sem recorte.</summary>
        public PreyPose Pose;
        public Vector2Int Block;
        /// <summary>Quem o leva na boca; null = no chão.</summary>
        public Ant Carrier;
        /// <summary>Junto da rainha, sendo comido.</summary>
        public bool Eating;
        public float EatTimer;
    }

    /// <summary>
    /// Corpo de presa no save. Versão 66: <see cref="Cells"/> eram os segmentos que restavam (viram a pose, com todos os blocos).
    /// Versão 68: <see cref="Cells"/> é a pose (âncoras em pares x, y), mais o lado e os blocos que restam.
    /// </summary>
    public struct PreyCorpseRecord
    {
        public byte Kind;
        public int Value;
        public int[] Cells;
        public int Facing;
        /// <summary>Blocos que restam, em pares x, y; null = save anterior à versão 68 (recortados de novo da pose).</summary>
        public int[] Blocks;
    }

    /// <summary>
    /// Pedaço de presa no save (versão 66). O que estava na boca volta no chão, onde a formiga estava. Versão 68: a pose de onde
    /// saiu (null = sem recorte) e a célula do bloco.
    /// </summary>
    public struct PreyPieceRecord
    {
        public byte Kind;
        public int Value;
        public int X, Y;
        public bool Eating;
        public float EatTimer;
        public int[] Pose;
        public int Facing;
        public int BlockX, BlockY;
    }
}
