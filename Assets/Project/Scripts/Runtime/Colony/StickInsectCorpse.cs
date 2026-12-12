using System.Collections.Generic;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Corpo do bicho-pau morto no chão (<see cref="AntColony.StickCorpse"/>): uma entidade com peças, desmontada pelas
    /// formigas (REQ-138). A ordem das peças é do desenho (<c>StickInsectRig</c>, das pontas para o centro); a simulação só
    /// conta quantas saíram. Vai para o save (versão 45).
    /// </summary>
    public sealed class StickInsectCorpse
    {
        /// <summary>Centro do corpo no eixo X, em células (onde ele morreu).</summary>
        public float X { get; internal set; }

        /// <summary>Lado para onde ele andava (+1 direita, -1 esquerda): o desenho deitado fica virado para lá.</summary>
        public int Direction { get; internal set; }

        /// <summary>Linha das patas: a célula logo acima do piso do mundo na coluna do centro.</summary>
        public int FeetY { get; internal set; }

        /// <summary>
        /// Morreu no cerco (REQ-139): o corpo fica como estava, metido no túnel ao longo de <see cref="DivePath"/>, com a
        /// ponta da cabeça em <see cref="HeadS"/>. Senão, deitado no chão em <see cref="X"/>. Vai para o save (versão 46).
        /// </summary>
        public bool InTunnel => DivePath.Count >= 2;

        /// <summary>Caminho da descida de quando ele morreu (<see cref="StickInsect.DivePath"/>); vazio = morreu andando.</summary>
        public List<Vector2> DivePath { get; } = new List<Vector2>();

        /// <summary>Quanto a cabeça tinha descido pelo caminho (<see cref="StickInsect.HeadS"/>).</summary>
        public float HeadS { get; internal set; }

        /// <summary>Ponto <paramref name="t"/> do corpo no túnel (0 = rabo, 1 = ponta da cabeça). Só com <see cref="InTunnel"/>.</summary>
        public Vector2 TunnelPoint(float t) =>
            StickInsect.DivePoint(DivePath, Direction, HeadS - (1f - Mathf.Clamp01(t)) * StickInsectBody.BodyLength, out _);

        /// <summary>Peças do corpo inteiro.</summary>
        public int Pieces { get; internal set; }

        /// <summary>Peças que ainda estão no chão.</summary>
        public int PiecesLeft { get; internal set; }

        /// <summary>Serapilheira que o corpo inteiro rende, repartida entre as peças.</summary>
        public int Litter { get; internal set; }

        /// <summary>Peças já levadas (a próxima a sair é esta).</summary>
        public int PiecesTaken => Pieces - PiecesLeft;

        /// <summary>Serapilheira que a peça <paramref name="piece"/> rende (a repartição fecha <see cref="Litter"/>).</summary>
        public int LitterOf(int piece) => LitterBefore(piece + 1) - LitterBefore(piece);

        /// <summary>Serapilheira que ainda está no chão.</summary>
        public int LitterLeft => Litter - LitterBefore(PiecesTaken);

        int LitterBefore(int pieces) => Pieces <= 0 ? 0 : (int)((long)pieces * Litter / Pieces);
    }
}
