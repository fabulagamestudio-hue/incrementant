using System.Collections.Generic;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// A lagarta (REQ-234, documento 56): presa da superfície que entra por uma borda da área ativa, sobe nas plantas e come
    /// as células de cima para baixo até ser caçada ou ir embora. O corpo é uma fila de <see cref="Segments"/> segmentos que
    /// segue a cabeça pelo rastro (<see cref="Trail"/>): na planta, o corpo sobe pelo caule atrás dela. Não ocupa célula da
    /// grade. Estado da colônia (<see cref="AntColony.Caterpillar"/>); vai para o save (versão 67) sem o rastro, que volta
    /// deitado no chão.
    /// </summary>
    public sealed class Caterpillar
    {
        /// <summary>Segmentos do corpo, da cauda (0) para a cabeça (documento 56: 6 segmentos de 2 nutrientes).</summary>
        public const int Segments = 6;

        /// <summary>Distância entre os pontos de encaixe de dois segmentos, em células (17 texels do concept).</summary>
        public const float SegmentStep = 17f / 8f;

        /// <summary>Da cauda à cabeça, em células (entre os pontos de encaixe).</summary>
        public const float Length = SegmentStep * (Segments - 1);

        /// <summary>Altura do corpo sobre a linha dos pés, em células (22 texels do concept).</summary>
        public const float BodyHeight = 22f / 8f;

        /// <summary>Ponto de encaixe da cabeça (a linha dos pés), em células do mundo.</summary>
        public Vector2 Head { get; internal set; }

        /// <summary>Lado para onde ela olha no chão: +1 direita, -1 esquerda. Na planta, de que lado do caule ela sobe.</summary>
        public int Direction { get; internal set; } = 1;

        public float Health { get; internal set; }
        public float MaxHealth { get; internal set; }

        /// <summary>Células de planta comidas (sai pela borda mais perto em <see cref="AntColony.CaterpillarMeal"/>).</summary>
        public int Eaten { get; internal set; }

        /// <summary>Comeu o bastante (ou não achou planta): anda até sair pela borda mais perto.</summary>
        public bool Leaving { get; internal set; }

        /// <summary>Coluna da raiz da planta que ela vai comer; -1 = nenhuma escolhida.</summary>
        public int PlantX { get; internal set; } = -1;

        /// <summary>Planta largada na fuga da mordida: a próxima escolha evita esta, se houver outra.</summary>
        internal int FledPlant = -1;

        /// <summary>Planta em que ela subiu (a cabeça saiu do chão pelo caule dela); -1 = no chão.</summary>
        internal int ClimbPlant = -1;

        /// <summary>Comprimento do caminho pela planta em que ela está (0 no chão): quanto do rastro guardar para descer.</summary>
        internal float ClimbLength;

        /// <summary>Caminho da descida, de cabeça para baixo: a subida ao contrário, tirada do rastro (vazio fora dela).</summary>
        internal readonly List<Vector2> Descent = new List<Vector2>();

        /// <summary>Próximo ponto de <see cref="Descent"/> que a cabeça busca.</summary>
        internal int DescentIndex;

        /// <summary>Segundos até a próxima célula comida, com a cabeça na ponta da planta.</summary>
        internal float EatTimer;

        /// <summary>Segundos que ainda corre depressa depois de uma mordida (<see cref="AntColony.CaterpillarFleeSpeed"/>).</summary>
        public float FleeTimer { get; internal set; }

        /// <summary>Segundos do piscar da mordida (só visual).</summary>
        public float HitTimer { get; internal set; }

        /// <summary>Distância andada pela cabeça, em células: a onda do andar no desenho.</summary>
        public float Crawled { get; internal set; }

        /// <summary>Está comendo agora (cabeça parada na ponta da planta).</summary>
        public bool Eating { get; internal set; }

        /// <summary>Rastro da cabeça, do ponto mais antigo ao mais novo (o último é a cabeça).</summary>
        internal readonly List<Vector2> Trail = new List<Vector2>();

        /// <summary>
        /// Ponto de encaixe do segmento <paramref name="index"/> (0 = cauda, <see cref="Segments"/> − 1 = cabeça) e a direção
        /// do corpo ali (rumo à cabeça). Além do começo do rastro, o corpo segue reto no chão, para trás.
        /// </summary>
        public Vector2 SegmentPoint(int index, out Vector2 tangent)
        {
            float back = (Segments - 1 - Mathf.Clamp(index, 0, Segments - 1)) * SegmentStep;
            tangent = new Vector2(Direction, 0f);
            if (Trail.Count == 0)
                return Head - tangent * back;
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
            Vector2 start = Trail[0];
            if (Trail.Count == 1)
                tangent = new Vector2(Direction, 0f);
            return start - tangent * back;
        }

        /// <summary>Lado do corpo em relação à linha dos pés (para cima no chão; para longe do caule na planta).</summary>
        public Vector2 BodyNormal(Vector2 tangent) =>
            Direction >= 0 ? new Vector2(-tangent.y, tangent.x) : new Vector2(tangent.y, -tangent.x);
    }

    /// <summary>Lagarta no save (versão 67): volta deitada no chão onde a cabeça estava e escolhe a planta de novo.</summary>
    public struct CaterpillarRecord
    {
        public bool Present;
        public float HeadX;
        public int Direction;
        public float Health, MaxHealth;
        public int Eaten;
        public bool Leaving;
    }
}
