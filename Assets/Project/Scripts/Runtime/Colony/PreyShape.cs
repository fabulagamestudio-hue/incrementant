using System.Collections.Generic;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Silhueta das peças do corpo morto de uma presa, em texels (8 por célula), para recortar o corpo em blocos de uma célula
    /// (REQ-234). Cada peça é posta com o meio da base (o pivô) na âncora do segmento, espelhada quando a cabeça aponta para a
    /// esquerda; a célula da grade que tem algum texel opaco vira um bloco. A arte registra a forma de cada criatura
    /// (<see cref="Register"/>, a <c>AntSwarmView</c> com as peças mortas); sem ela, cada segmento é um bloco só, na âncora.
    /// O desenho do corpo usa a mesma conta (<see cref="Texel"/>), então os blocos e o desenho batem.
    /// </summary>
    public sealed class PreyShape
    {
        public const int TexelsPerCell = 8;

        /// <summary>Uma peça: tamanho, pivô (texels da esquerda até o meio da base) e os texels opacos, de baixo para cima.</summary>
        public sealed class Piece
        {
            public readonly int Width, Height, PivotX;
            readonly bool[] _opaque;

            public Piece(int width, int height, int pivotX, bool[] opaqueBottomUp)
            {
                Width = width;
                Height = height;
                PivotX = pivotX;
                _opaque = opaqueBottomUp;
            }

            public bool Opaque(int x, int y) => _opaque[y * Width + x];
        }

        /// <summary>Peça de cada segmento, da cauda para a cabeça; segmento além do fim usa a última.</summary>
        readonly Piece[] _segments;

        public PreyShape(Piece[] segments)
        {
            _segments = segments;
        }

        public Piece Segment(int index) => _segments[Mathf.Clamp(index, 0, _segments.Length - 1)];

        static readonly Dictionary<PreyKind, PreyShape> s_shapes = new Dictionary<PreyKind, PreyShape>();

        /// <summary>Forma da criatura, lida da arte. null volta ao bloco por segmento.</summary>
        public static void Register(PreyKind kind, PreyShape shape)
        {
            if (shape == null)
                s_shapes.Remove(kind);
            else
                s_shapes[kind] = shape;
        }

        public static PreyShape For(PreyKind kind) => s_shapes.TryGetValue(kind, out PreyShape shape) ? shape : null;

        /// <summary>Texel do mundo (8 por célula) do texel <paramref name="x"/>, <paramref name="y"/> da peça posta na âncora.</summary>
        public static Vector2Int Texel(Vector2Int anchor, Piece piece, int facing, int x, int y)
        {
            int center = anchor.x * TexelsPerCell + TexelsPerCell / 2;
            int column = facing >= 0 ? center + x - piece.PivotX : center - (x + 1 - piece.PivotX);
            return new Vector2Int(column, anchor.y * TexelsPerCell + y);
        }

        /// <summary>
        /// Células dos blocos do corpo na pose: as que têm algum texel opaco de alguma peça, sem repetir, de baixo para cima e da
        /// esquerda para a direita. Sem forma, a âncora de cada segmento.
        /// </summary>
        public static void Blocks(PreyKind kind, PreyPose pose, List<Vector2Int> result)
        {
            result.Clear();
            var seen = new HashSet<Vector2Int>();
            PreyShape shape = For(kind);
            for (int i = 0; i < pose.Anchors.Length; i++)
            {
                Vector2Int anchor = pose.Anchors[i];
                if (shape == null)
                {
                    if (seen.Add(anchor))
                        result.Add(anchor);
                    continue;
                }
                Piece piece = shape.Segment(i);
                for (int y = 0; y < piece.Height; y++)
                for (int x = 0; x < piece.Width; x++)
                {
                    if (!piece.Opaque(x, y))
                        continue;
                    Vector2Int texel = Texel(anchor, piece, pose.Facing, x, y);
                    var cell = new Vector2Int(FloorDiv(texel.x), FloorDiv(texel.y));
                    if (seen.Add(cell))
                        result.Add(cell);
                }
            }
            result.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        }

        static int FloorDiv(int texel) => Mathf.FloorToInt(texel / (float)TexelsPerCell);
    }
}
