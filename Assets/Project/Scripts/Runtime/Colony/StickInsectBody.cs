using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Parte do bicho-pau onde uma formiga está (REQ-132). As cinco patas que andam, na ordem do esqueleto
    /// (<c>StickInsectRig</c>): traseira de cá, traseira de lá, do meio de cá, do meio de lá e a da frente de lá (que pisa com
    /// a garra). <see cref="Claw"/> é a pata da garra do lado de cá, a que estoca.
    /// </summary>
    public enum StickInsectPart : byte
    {
        RearNear,
        RearFar,
        MidNear,
        MidFar,
        FrontFar,
        Claw,
        Body,
    }

    /// <summary>
    /// Geometria do bicho-pau para a simulação (REQ-132): por onde as formigas sobem, andam e de onde caem. Em células, com o
    /// bicho virado para a direita, a partir do centro do corpo (<see cref="StickInsect.X"/>) e da linha das patas
    /// (<see cref="StickInsect.FeetY"/>). Os números vêm da pose de caminhada do esqueleto (<c>StickInsectRig</c>, peças de
    /// Art/Ants/BichoPau): se as peças ou a pose mudarem, refaça-os. O desenho põe a formiga no ponto exato da peça; aqui
    /// basta a posição aproximada (cair, cuspir, números de dano).
    /// <para>
    /// No cerco (<see cref="StickInsect.Sieging"/>, REQ-139), o corpo segue o caminho da descida
    /// (<see cref="StickInsect.DivePoint(float, out Vector2)"/>): a ponta da cabeça em <see cref="StickInsect.HeadS"/> e o
    /// resto atrás dela. A pata cujo quadril ainda está sobre o chão (atrás do começo do caminho) pisa nele; a que já entrou no
    /// túnel fica dobrada ao longo do corpo (<see cref="Stands"/>).
    /// </para>
    /// <para>
    /// Posição numa parte: na pata, <c>t</c> vai de 0 (o pé, ou a ponta da garra) a 1 (o quadril, onde ela encontra o corpo);
    /// no corpo, de 0 (o rabo) a 1 (a ponta da cabeça).
    /// </para>
    /// </summary>
    public static class StickInsectBody
    {
        /// <summary>
        /// Patas por onde as formigas sobem e passeiam: da <see cref="StickInsectPart.RearNear"/> até a
        /// <see cref="StickInsectPart.FrontFar"/>. A garra de cá (<see cref="StickInsectPart.Claw"/>) também pisa desde
        /// 2026-12-06, mas continua fora: é a pata onde quem está morre no golpe, e só se vai a ela pela chance da garra.
        /// </summary>
        public const int WalkingLegs = 5;

        /// <summary>Comprimento do corpo, do rabo à ponta da cabeça.</summary>
        public const float BodyLength = 34.6f;

        // Juntas do corpo, do rabo à ponta da cabeça (a mesma cadeia do esqueleto).
        static readonly Vector2[] Spine =
        {
            new Vector2(-17.1f, 11.5f), new Vector2(-14.3f, 12.8f), new Vector2(-10.7f, 13.6f), new Vector2(-7.1f, 13.9f),
            new Vector2(-3.3f, 14f), new Vector2(3.4f, 14f), new Vector2(11f, 14f), new Vector2(13.6f, 14.3f),
            new Vector2(17.1f, 14.3f),
        };
        // Fração do comprimento do corpo em cada junta acima (texels: 25, 29, 29, 31, 53, 61, 21 e a cabeça, 28).
        static readonly float[] SpineT = { 0f, 0.09f, 0.195f, 0.3f, 0.412f, 0.603f, 0.823f, 0.899f, 1f };

        static readonly Vector2[] Hips = { new Vector2(3f, 13.8f), new Vector2(10.4f, 13.8f), new Vector2(12.7f, 13.9f) };
        static readonly float[] HipAlongBody = { 0.591f, 0.804f, 0.871f };

        // Por parte (as cinco patas e a garra): quadril, pé e comprimento do caminho pela pata.
        static readonly int[] HipOf = { 0, 0, 1, 1, 2, 2 };
        static readonly Vector2[] Feet =
        {
            new Vector2(-6f, 0f), new Vector2(-2.5f, 0f), new Vector2(8.6f, 0f), new Vector2(5.9f, 0f), new Vector2(20.2f, 0f),
            new Vector2(19.2f, 0f), // garra de cá: desde 2026-12-06 também pisa (repouso 52 texels à frente do quadril)
        };
        static readonly float[] LimbLength = { 19.1f, 19.1f, 19.1f, 19.1f, 22.4f, 22.4f };

        /// <summary>Comprimento do caminho pela parte, em células (dá a velocidade da formiga em <c>t</c>).</summary>
        public static float Length(StickInsectPart part) => part == StickInsectPart.Body ? BodyLength : LimbLength[(int)part];

        /// <summary>Onde o quadril da pata (ou da garra) fica no corpo (<c>t</c> do corpo).</summary>
        public static float HipT(StickInsectPart part) => part == StickInsectPart.Body ? 0f : HipAlongBody[HipOf[(int)part]];

        /// <summary>X do pé da pata que anda, virado para a direita, a partir do centro do corpo.</summary>
        public static float FootX(StickInsectPart leg) => Feet[(int)leg].x;

        /// <summary>Ponto aproximado da parte em <paramref name="t"/>, virado para a direita, a partir de (X, linha das patas).</summary>
        public static Vector2 LocalPoint(StickInsectPart part, float t)
        {
            t = Mathf.Clamp01(t);
            if (part != StickInsectPart.Body)
                return Vector2.Lerp(Feet[(int)part], Hips[HipOf[(int)part]], t);
            for (int i = 1; i < Spine.Length; i++)
                if (t <= SpineT[i])
                    return Vector2.Lerp(Spine[i - 1], Spine[i], (t - SpineT[i - 1]) / (SpineT[i] - SpineT[i - 1]));
            return Spine[Spine.Length - 1];
        }

        /// <summary>Ponto aproximado no mundo (células) da parte em <paramref name="t"/>, para o bicho-pau como está.</summary>
        public static Vector2 WorldPoint(StickInsect insect, StickInsectPart part, float t)
        {
            if (!insect.Sieging)
            {
                Vector2 local = LocalPoint(part, t);
                return new Vector2(insect.X + insect.Direction * local.x, insect.FeetY + local.y);
            }
            if (part == StickInsectPart.Body)
                return insect.DivePoint(DiveS(insect, Mathf.Clamp01(t)), out _);
            return Vector2.Lerp(FootWorld(insect, part), HipWorld(insect, part), Mathf.Clamp01(t));
        }

        /// <summary>
        /// A pata pisa no chão: fora do cerco, sempre; no cerco, enquanto o quadril dela não passou do começo do caminho da
        /// descida (a que entrou no túnel fica dobrada ao longo do corpo).
        /// </summary>
        public static bool Stands(StickInsect insect, StickInsectPart part) =>
            part != StickInsectPart.Body && (!insect.Sieging || DiveS(insect, HipT(part)) <= 0f);

        /// <summary>Onde fica o pé da pata no mundo (células): no chão se ela pisa; senão, dobrado junto do corpo.</summary>
        public static Vector2 FootWorld(StickInsect insect, StickInsectPart part)
        {
            int dir = insect.Direction >= 0 ? 1 : -1;
            Vector2 foot = Feet[(int)part];
            if (!insect.Sieging)
                return new Vector2(insect.X + dir * foot.x, insect.FeetY + foot.y);
            Vector2 hipLocal = Hips[HipOf[(int)part]];
            float s = DiveS(insect, HipT(part));
            Vector2 hip = insect.DivePoint(s, out Vector2 tangent);
            if (s <= 0f)
                return new Vector2(hip.x + dir * (foot.x - hipLocal.x), insect.FeetY);
            return hip + tangent * ((foot.x - hipLocal.x) * FoldShare);
        }

        /// <summary>Dobrada no túnel, o pé fica a essa fração do repouso dela, ao longo do corpo (para trás ou, a garra, à frente).</summary>
        const float FoldShare = 0.5f;

        static Vector2 HipWorld(StickInsect insect, StickInsectPart part)
        {
            if (!insect.Sieging)
            {
                Vector2 local = Hips[HipOf[(int)part]];
                return new Vector2(insect.X + insect.Direction * local.x, insect.FeetY + local.y);
            }
            return insect.DivePoint(DiveS(insect, HipT(part)), out _);
        }

        /// <summary>Onde o ponto <paramref name="t"/> do corpo fica no caminho da descida (células desde o começo dele).</summary>
        static float DiveS(StickInsect insect, float t) => insect.HeadS - (1f - t) * BodyLength;
    }
}
