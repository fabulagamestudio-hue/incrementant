using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Peças do bicho-pau (REQ-131, Art/Ants/BichoPau, geradas por <c>Source~/stick_insect_parts.py</c>): cada uma deitada
    /// no eixo x, virada para a direita, com o giro no primeiro texel da linha do meio. As patas do lado de lá (<c>Far</c>)
    /// são um tom mais escuras. Ligadas por <b>Incrementant/Arte/Ligar arte das formigas por papel e dos cupins</b>.
    /// </summary>
    [System.Serializable]
    public sealed class StickInsectArt
    {
        public Sprite Head, Antenna1, Antenna2, Cercus;
        [Tooltip("Corpo, do rabo para a cabeça: abdômen 4, 3, 2, 1, metatórax, mesotórax, protórax.")]
        public Sprite Abdomen4, Abdomen3, Abdomen2, Abdomen1, Metathorax, Mesothorax, Prothorax;
        public Sprite Femur, Tibia, Tarsus, ClawFemur, Claw;
        public Sprite FemurFar, TibiaFar, TarsusFar, ClawFemurFar, ClawFar;

        public bool Complete =>
            Head && Antenna1 && Antenna2 && Cercus && Abdomen4 && Abdomen3 && Abdomen2 && Abdomen1 && Metathorax &&
            Mesothorax && Prothorax && Femur && Tibia && Tarsus && ClawFemur && Claw && FemurFar && TibiaFar && TarsusFar &&
            ClawFemurFar && ClawFar;
    }

    /// <summary>
    /// Esqueleto do bicho-pau (REQ-131, documento 52): as peças de <see cref="StickInsectArt"/> montadas e giradas por código,
    /// como no concept (ART-042), sem quadros de sprite. Só visual: a simulação continua em <see cref="StickInsect"/>.
    /// <para>
    /// Caminhada (pedido do desenvolvedor em 2026-12-06): as seis patas andam, as duas garras na frente também. Passada de
    /// quatro tempos de quadrúpede, em onda de trás para a frente: traseira, meio e garra de cá, depois traseira, meio e
    /// garra de lá, cada pata um oitavo de ciclo depois da anterior e no ar só um quarto dele, então dianteiras e traseiras
    /// se alternam e sempre há quatro patas no chão. A fase vem da distância percorrida: acompanha a velocidade e para com o
    /// jogo. Cada joelho dobra sempre para o mesmo lado, e a ponta da última peça é o pé: tíbia e tarso (ou garra) seguem em
    /// linha reta até o chão. O corpo inclina com o terreno, pelo piso sob os pés de trás e da frente (até
    /// <see cref="MaxSlope"/>), e deitado fica ao longo dele.
    /// </para>
    /// <para>
    /// Cerco (<see cref="StickInsect.Sieging"/>, REQ-139): o corpo passa da pose de caminhada para o caminho da descida
    /// (<see cref="StickInsect.DivePath"/>) e o segue com a ponta da cabeça em <see cref="StickInsect.HeadS"/>: atrás, reto
    /// sobre o chão; na frente, descendo pelo túnel. As patas cujo quadril ainda está sobre o chão andam (a fase vem do
    /// quanto o corpo avançou); as que entraram no túnel pisam na parede de baixo dele e descem andando (<see cref="TunnelTip"/>). A cada golpe (<see cref="StickInsect.Strikes"/>
    /// aumenta) uma garra, alternando, crava no centro da área golpeada e volta.
    /// </para>
    /// <para>
    /// Morte (<see cref="Fall"/>): o corpo cai deitado no chão e as patas se abrem (no túnel, fica nele e a parte de fora
    /// desce ao chão); deitado, as formigas o desmontam e cada peça levada some, das pontas para o centro
    /// (<see cref="ShowPieces"/>).
    /// </para>
    /// Medidas em texels (8 por célula), y para cima, ângulos anti-horários em radianos, com o bicho virado para a direita;
    /// virado para a esquerda, o esqueleto inteiro é espelhado. Peça apontando para trás é espelhada na vertical para a luz
    /// continuar no alto, como no concept.
    /// </summary>
    sealed class StickInsectRig
    {
        const float Texel = 1f / CellTileArt.TexelsPerCell;

        // Pose do concept: inclinação de cada segmento, do rabo para a cabeça.
        static readonly float[] WalkTilts = { 0.42f, 0.22f, 0.1f, 0.03f, 0f, 0f, 0.08f };
        // Onde cada quadril fica ao longo do seu segmento (fração), e o segmento: metatórax, mesotórax, protórax.
        static readonly float[] HipAlong = { 0.92f, 0.9f, 0.6f };
        static readonly int[] HipSegment = { 4, 5, 6 };

        const float TailHeight = 92f;     // altura do rabo sobre o piso
        const float Cycle = 56f;          // corpo andado num ciclo de passos (7 células)
        const float SwingShare = 0.25f;   // parte do ciclo com a pata no ar (um quarto: quatro patas sempre no chão)
        const float StepLift = 12f;       // altura do pé no meio do passo
        // Corpo acompanhando o terreno: onde medir o piso atrás e à frente (texels a partir dos quadris de trás e da
        // frente, perto dos pés em repouso) e a inclinação máxima (rad).
        const float RearReach = 58f, FrontReach = 56f;
        const float MaxSlope = 0.35f;     // ~20°: sobre um lago fundo, 0,5 quase molhava o rabo (Play Mode, 2026-12-06)
        // Queda ao morrer (segundos reais) e o corpo deitado.
        const float FallSeconds = 0.55f;
        const float LieHeight = 8f;       // altura do corpo deitado sobre o piso (1 célula: o corpo tem 2)
        const float LegSplay = 0.8f;      // deitado, o pé fica a essa fração do comprimento da pata, a partir do quadril
        static readonly Vector2 AntennaSocket = new Vector2(21f, 5f); // na cabeça, a partir do giro
        // Cerco: segundos até a pose da descida, pata no túnel (fração do repouso para trás do quadril, distância mínima do pé
        // ao quadril — o fêmur dobrado sobre a tíbia alcança 28 — e o pé pendurado sem parede ao alcance; texels), garra
        // pronta (à frente e abaixo do quadril, no eixo do corpo) e tempos do golpe (cabem no 1 s entre golpes).
        const float DiveBlendSeconds = 0.6f;
        const float GripShare = 0.6f, GripMin = 48f, GripHang = 72f;
        static readonly Vector2 ClawReady = new Vector2(44f, -20f);
        const float FoldSpeed = 3f;       // fração por segundo da pata passando de andar no chão a andar no túnel
        const float StabDown = 0.07f, StabHold = 0.3f, StabBack = 0.6f;

        sealed class Leg
        {
            public SpriteRenderer Femur, Tibia, Foot;
            public int Hip;           // 0 traseiro, 1 do meio, 2 da frente (garras)
            public float Home;        // x do pé em repouso, a partir do quadril
            public bool Claw;         // garra: a peça final é a garra, e ela golpeia no cerco
            public float Phase;       // fração do ciclo em que a pata sobe
            public int Bend;          // lado do joelho: −1 para trás (pé atrás do quadril), +1 para a frente
            public bool Stepping;
            public float Progress;    // 0..1 do passo no ar
            public float Fold;        // 0 andando, 1 dobrada no túnel (cerco)
            public float StabTime = float.PositiveInfinity; // segundos desde o golpe desta garra
            public Vector2 StabAt;    // centro da área golpeada (texels)
            public Vector2 FallTip;   // ponta do pé (texels) quando a queda começou
        }

        readonly Transform _root;
        readonly SpriteRenderer[] _body = new SpriteRenderer[7];
        readonly float[] _length = new float[7];
        readonly SpriteRenderer _head, _antenna1, _antenna2, _cercus;
        readonly float _antenna1Length;
        readonly Leg[] _legs;
        readonly float _femurLength, _tibiaLength, _tarsusLength, _clawFemurLength, _clawLength;
        readonly float _tailX;
        readonly float[] _tilts = new float[7];
        readonly Vector2[] _joints = new Vector2[8];
        readonly float _headLength;
        readonly SpriteRenderer[] _parts;
        // Caminhos por onde as formigas andam (REQ-132), em texels: o corpo do rabo à ponta da cabeça e cada pata (na ordem de
        // StickInsectPart: as cinco que pisam desde o começo e a garra de cá) do pé até o quadril.
        readonly Vector2[] _spine = new Vector2[9];
        readonly Vector2[][] _limbPaths = new Vector2[6][];
        bool _posed;

        float _lastX = float.NaN;
        int _lastFeetY;
        float _distance;              // texels andados (a fase dos passos)
        float _fallTime = -1f;        // < 0: vivo
        float _fallLift;
        readonly float[] _fallTilts = new float[7];
        float _bodyLift;
        float _slope;                 // inclinação do terreno sob o corpo (rad), suavizada
        int _strikes;
        float _time;
        // Cerco: passagem da caminhada para a descida, a pose de caminhada de onde ela sai e o avanço da cabeça já contado.
        bool _diving;
        float _diveBlend;
        readonly Vector2[] _walkJoints = new Vector2[9];
        float _lastHeadS;
        readonly List<Vector2> _fallPath = new List<Vector2>();

        public StickInsectRig(StickInsectArt art, Transform parent, int sortingOrder)
        {
            var go = new GameObject("Rig");
            _root = go.transform;
            _root.SetParent(parent, false);

            Sprite[] body = BodySprites(art);
            for (int i = 0; i < body.Length; i++)
            {
                _body[i] = Part(body[i], sortingOrder + 2);
                _length[i] = Length(body[i]);
            }
            _cercus = Part(art.Cercus, sortingOrder + 1);
            _head = Part(art.Head, sortingOrder + 3);
            _antenna1 = Part(art.Antenna1, sortingOrder + 4);
            _antenna2 = Part(art.Antenna2, sortingOrder + 4);
            _antenna1Length = Length(art.Antenna1);
            _femurLength = Length(art.Femur);
            _tibiaLength = Length(art.Tibia);
            _tarsusLength = Length(art.Tarsus);
            _clawFemurLength = Length(art.ClawFemur);
            _clawLength = Length(art.Claw);
            _headLength = Length(art.Head);
            for (int i = 0; i < _limbPaths.Length; i++)
                _limbPaths[i] = new Vector2[4];

            int near = sortingOrder + 5, far = sortingOrder;
            // Ordem de StickInsectPart (o caminho das formigas). Fase: onda de trás para a frente, de cá e depois de lá.
            Sprite[][] legs = LegSprites(art);
            _legs = new[]
            {
                NewLeg(legs[0], near, 0, -72f, false, 0f),
                NewLeg(legs[1], far, 0, -44f, false, 0.5f),
                NewLeg(legs[2], near, 1, -14f, false, 0.125f),
                NewLeg(legs[3], far, 1, -36f, false, 0.625f),
                NewLeg(legs[4], far, 2, 60f, true, 0.75f),
                NewLeg(legs[5], near + 1, 2, 52f, true, 0.25f),
            };

            // Rabo posto para o corpo inteiro (do rabo à ponta da cabeça) ficar centrado no X da simulação.
            System.Array.Copy(WalkTilts, _tilts, 7);
            Chain(0f);
            float snout = _joints[7].x + Length(art.Head);
            _tailX = -snout * 0.5f;
            _parts = _root.GetComponentsInChildren<SpriteRenderer>(true);
            _order = PieceOrder(PartSprites(art));
        }

        public GameObject GameObject => _root.gameObject;

        /// <summary>Já caiu (ou foi posto deitado): o esqueleto é o corpo no chão.</summary>
        public bool Dead => _fallTime >= 0f;

        SpriteRenderer Part(Sprite sprite, int order)
        {
            var go = new GameObject(sprite.name);
            go.transform.SetParent(_root, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        Leg NewLeg(Sprite[] sprites, int order, int hip, float home, bool claw, float phase) =>
            new Leg
            {
                Femur = Part(sprites[0], order), Tibia = Part(sprites[1], order), Foot = Part(sprites[2], order),
                Hip = hip, Home = home, Claw = claw, Phase = phase,
                // O joelho fica do lado do pé em repouso. Escolher o joelho mais alto a cada quadro o fazia virar quando o pé
                // passava por baixo do quadril (o "joelho invertendo" visto pelo desenvolvedor em 2026-12-06).
                Bend = home < 0f ? -1 : 1,
            };

        // Distância do giro à junta seguinte: a última coluna da peça.
        static float Length(Sprite sprite) => sprite.rect.width - 1f;

        /// <summary>Monta o corpo do rabo (em <paramref name="tailX"/>, altura <see cref="TailHeight"/>) até o pescoço.</summary>
        void Chain(float tailX)
        {
            var p = new Vector2(tailX, TailHeight + _bodyLift);
            for (int i = 0; i < 7; i++)
            {
                _joints[i] = p;
                p += Dir(_tilts[i]) * _length[i];
            }
            _joints[7] = p;
        }

        Vector2 HipPosition(int hip)
        {
            int segment = HipSegment[hip];
            return _joints[segment] + Dir(_tilts[segment]) * (_length[segment] + 1f) * HipAlong[hip] + new Vector2(0f, -2f);
        }

        /// <summary>
        /// Põe o esqueleto em <paramref name="insect"/>. Quem chama já pôs o pai do esqueleto em X, na linha das patas
        /// (<see cref="StickInsect.FeetY"/>); <paramref name="deltaTime"/> é o tempo real do quadro (só a passagem para o cerco,
        /// os golpes e as antenas).
        /// </summary>
        public void Update(StickInsect insect, PixelGrid grid, float deltaTime)
        {
            int dir = insect.Direction >= 0 ? 1 : -1;
            _root.localScale = new Vector3(dir, 1f, 1f);
            _time += deltaTime;
            if (insect.Sieging)
            {
                UpdateDive(insect, grid, deltaTime);
                return;
            }
            _diving = false;
            float moved = float.IsNaN(_lastX) ? float.PositiveInfinity : Mathf.Abs(insect.X - _lastX);
            bool reset = moved > 8f; // entrou agora, ou o save foi carregado
            if (reset)
                moved = 0f;
            _lastX = insect.X;
            _distance += moved / Texel;
            // O pai do esqueleto fica na linha das patas, que pula uma célula inteira quando o piso sob o centro muda. A
            // altura do corpo é relativa a ele e suavizada: sem descontar o pulo, o corpo saltava a célula e voltava aos
            // poucos, um tranco a cada degrau (visto pelo desenvolvedor em 2026-12-06). Descontado, ele fica onde estava
            // no mundo e só a suavização o leva ao piso novo.
            if (!reset && insect.FeetY != _lastFeetY)
                _bodyLift -= (insect.FeetY - _lastFeetY) / Texel;
            _lastFeetY = insect.FeetY;

            // Corpo: acompanha o terreno (pedido do desenvolvedor em 2026-12-06: ficava sempre na horizontal). A inclinação
            // vem do piso sob os pés de trás e da frente; a altura, do piso sob os quadris, descontando o quanto a inclinação
            // subiu ou desceu cada quadril. As duas suavizadas.
            System.Array.Copy(WalkTilts, _tilts, 7);
            Chain(_tailX);
            Vector2 flatRear = HipPosition(0), flatFront = HipPosition(2);
            float rearX = flatRear.x - RearReach, frontX = flatFront.x + FrontReach;
            float slope = Mathf.Atan2(GroundAround(grid, insect, frontX) - GroundAround(grid, insect, rearX), frontX - rearX);
            slope = Mathf.Clamp(slope, -MaxSlope, MaxSlope);
            _slope = reset ? slope : Mathf.Lerp(_slope, slope, 1f - Mathf.Exp(-6f * deltaTime));
            for (int i = 0; i < 7; i++)
                _tilts[i] += _slope;
            Chain(_tailX);
            Vector2 rearHip = HipPosition(0), frontHip = HipPosition(2);
            float ground = 0.5f * (GroundAround(grid, insect, rearHip.x) + flatRear.y - rearHip.y
                                 + GroundAround(grid, insect, frontHip.x) + flatFront.y - frontHip.y);
            float bob = 0f;
            foreach (Leg leg in _legs)
                if (leg.Stepping && !leg.Claw)
                    bob += Mathf.Sin(leg.Progress * Mathf.PI);
            float lift = ground - bob * 1.5f;
            _bodyLift = reset ? lift : Mathf.Lerp(_bodyLift, lift, 1f - Mathf.Exp(-8f * deltaTime));
            Chain(_tailX);

            float headAngle = _tilts[6] - 0.15f;
            PlaceBody(headAngle, 0f, 0.45f, 0.15f);
            for (int i = 0; i < _legs.Length; i++)
                LimbStraight(_legs[i], HipPosition(_legs[i].Hip), WalkTip(_legs[i], insect, grid), _limbPaths[i]);
            _posed = true;
        }

        /// <summary>
        /// Corpo, cerco, cabeça e antenas sobre as juntas já postas (<see cref="_joints"/>, <see cref="_tilts"/>), com o
        /// caminho do corpo para as formigas. Antenas: ângulos a partir de <paramref name="antennaBase"/>.
        /// </summary>
        void PlaceBody(float headAngle, float antennaBase, float antenna1, float antenna2)
        {
            for (int i = 0; i < 7; i++)
                Place(_body[i], _joints[i], _tilts[i]);
            Place(_cercus, _joints[0] + new Vector2(1f, -1f), Mathf.PI + 0.5f + (_tilts[0] - WalkTilts[0]));
            Vector2 neck = _joints[7] + new Vector2(-1f, 0f);
            Place(_head, neck, headAngle);
            for (int i = 0; i < 8; i++)
                _spine[i] = _joints[i];
            _spine[8] = neck + Dir(headAngle) * _headLength;
            Vector2 socket = neck + Rotate(AntennaSocket, headAngle);
            float sway = Mathf.Sin(_time * 1.7f) * 0.06f;
            float first = antennaBase + antenna1 + sway;
            Place(_antenna1, socket, first);
            Place(_antenna2, socket + Dir(first) * _antenna1Length, antennaBase + antenna2 + sway * 1.6f);
        }

        // ---------------------------------------------------------------- cerco (REQ-139)

        /// <summary>
        /// Cerco: o corpo segue o caminho da descida (passando aos poucos da pose de caminhada para ele), as patas de trás
        /// andam enquanto o quadril delas está sobre o chão e, no túnel, andam na parede dele, e cada golpe crava uma garra, alternando.
        /// </summary>
        void UpdateDive(StickInsect insect, PixelGrid grid, float deltaTime)
        {
            bool fresh = !_posed || float.IsNaN(_lastX);
            if (!_diving)
            {
                // Sai da pose de caminhada em que estava (save carregado no cerco: já entra na descida).
                _diving = true;
                _diveBlend = fresh ? 1f : 0f;
                for (int i = 0; i < 8; i++)
                    _walkJoints[i] = _joints[i];
                _walkJoints[8] = _spine[8];
                _lastHeadS = insect.HeadS;
                _strikes = insect.Strikes;
            }
            _lastX = insect.X;
            _lastFeetY = insect.FeetY;
            _diveBlend = Mathf.MoveTowards(_diveBlend, 1f, deltaTime / DiveBlendSeconds);
            // Os passos das patas que ainda pisam contam o quanto o corpo avançou para dentro do túnel.
            _distance += Mathf.Abs(insect.HeadS - _lastHeadS) / Texel;
            _lastHeadS = insect.HeadS;

            PoseAlong(insect.DivePath, insect.HeadS, insect, Smooth(_diveBlend));
            float headAngle = Angle(_spine[8] - _joints[7]);
            PlaceBody(headAngle, headAngle, 0.5f, 0.2f);

            // Golpe: a contagem subiu; a garra da vez crava no centro da área golpeada.
            if (insect.Strikes != _strikes)
            {
                _strikes = insect.Strikes;
                Leg claw = _legs[insect.LastStrikeNear ? (int)StickInsectPart.Claw : (int)StickInsectPart.FrontFar];
                claw.StabTime = 0f;
                RectInt area = insect.StruckArea;
                claw.StabAt = Local(insect, new Vector2(area.xMin + area.width * 0.5f, area.yMin + area.height * 0.5f));
            }
            for (int i = 0; i < _legs.Length; i++)
            {
                Leg leg = _legs[i];
                Vector2 hip = HipPosition(leg.Hip);
                float along = _tilts[HipSegment[leg.Hip]];
                Vector2 tip;
                if (leg.Claw)
                {
                    leg.StabTime += deltaTime;
                    float stab = leg.StabTime < StabDown ? leg.StabTime / StabDown
                        : leg.StabTime < StabHold ? 1f
                        : leg.StabTime < StabBack ? 1f - (leg.StabTime - StabHold) / (StabBack - StabHold) : 0f;
                    Vector2 ready = hip + Rotate(ClawReady, along);
                    tip = Vector2.Lerp(Vector2.Lerp(WalkTip(leg, insect, grid), ready, Smooth(_diveBlend)), leg.StabAt, Smooth(stab));
                }
                else
                {
                    bool stands = StickInsectBody.Stands(insect, (StickInsectPart)i);
                    leg.Fold = Mathf.MoveTowards(leg.Fold, stands ? 0f : 1f, fresh ? 1f : FoldSpeed * deltaTime);
                    Vector2 walk = WalkTip(leg, insect, grid);
                    tip = Vector2.Lerp(walk, TunnelTip(leg, insect, grid, hip, along, true), Smooth(leg.Fold));
                }
                LimbStraight(leg, hip, tip, _limbPaths[i]);
            }
            _posed = true;
        }

        /// <summary>
        /// Juntas do corpo no caminho da descida (<paramref name="path"/>, células do mundo) com a ponta da cabeça em
        /// <paramref name="headS"/>: cada junta fica no ponto do caminho à distância dela da cabeça, e cada segmento aponta
        /// da sua junta para a seguinte. <paramref name="blend"/> &lt; 1 mistura com a pose de caminhada de onde ele saiu.
        /// </summary>
        void PoseAlong(IReadOnlyList<Vector2> path, float headS, StickInsect insect, float blend)
        {
            int dir = insect.Direction >= 0 ? 1 : -1;
            float s = headS / Texel;
            _spine[8] = DiveLocal(path, dir, s, insect);
            s -= _headLength;
            _joints[7] = DiveLocal(path, dir, s, insect);
            for (int i = 6; i >= 0; i--)
            {
                s -= _length[i];
                _joints[i] = DiveLocal(path, dir, s, insect);
            }
            if (blend < 1f)
            {
                for (int i = 0; i < 8; i++)
                    _joints[i] = Vector2.Lerp(_walkJoints[i], _joints[i], blend);
                _spine[8] = Vector2.Lerp(_walkJoints[8], _spine[8], blend);
            }
            for (int i = 0; i < 7; i++)
                _tilts[i] = Angle(_joints[i + 1] - _joints[i]);
        }

        /// <summary>Ponto do caminho da descida a <paramref name="s"/> texels do começo, no espaço do esqueleto (texels).</summary>
        static Vector2 DiveLocal(IReadOnlyList<Vector2> path, int dir, float s, StickInsect insect) =>
            Local(insect, StickInsect.DivePoint(path, dir, s * Texel, out _));

        /// <summary>Ponto do mundo (células) no espaço do esqueleto (texels, virado para a direita, a partir de X e da linha das patas).</summary>
        static Vector2 Local(StickInsect insect, Vector2 world)
        {
            int dir = insect.Direction >= 0 ? 1 : -1;
            return new Vector2((world.x - insect.X) * dir, world.y - insect.FeetY) / Texel;
        }

        static float Angle(Vector2 v) => Mathf.Atan2(v.y, v.x);

        // ---------------------------------------------------------------- morte

        /// <summary>
        /// Queda do bicho-pau morto (pedido do desenvolvedor em 2026-12-06): a partir da última pose, o corpo desce até ficar
        /// deitado sobre o piso (aceleração de queda), as patas escorregam para fora, as garras tombam à frente e as antenas
        /// murcham. Morto no cerco, o corpo fica no túnel e só a parte de fora desce até o chão (o caminho do corpo,
        /// <paramref name="corpse"/>). Depois fica deitado: o corpo que as formigas desmontam (<see cref="ShowPieces"/>). Só
        /// visual.
        /// </summary>
        public void Fall(StickInsect insect, PixelGrid grid, float deltaTime, StickInsectCorpse corpse = null)
        {
            if (!_posed)
                Update(insect, grid, 0f);
            if (_fallTime < 0f)
            {
                _fallTime = 0f;
                _fallLift = _bodyLift;
                System.Array.Copy(_tilts, _fallTilts, 7);
                for (int i = 0; i < _legs.Length; i++)
                    _legs[i].FallTip = _limbPaths[i][0];
            }
            else
                _fallTime += deltaTime;

            float p = Mathf.Clamp01(_fallTime / FallSeconds);
            float g = p * p; // cai acelerando
            if (insect.Sieging)
            {
                FallInTunnel(insect, grid, corpse, g);
                return;
            }
            float center = Ground(grid, insect, 0f);
            // Deitado ao longo do terreno (a inclinação de quando caiu): o meio do corpo fica a LieHeight do piso.
            for (int i = 0; i < 7; i++)
                _tilts[i] = Mathf.Lerp(_fallTilts[i], _slope, g);
            _bodyLift = Mathf.Lerp(_fallLift, center + Mathf.Tan(_slope) * _tailX + LieHeight - TailHeight, g);
            Chain(_tailX);
            for (int i = 0; i < 7; i++)
                Place(_body[i], _joints[i], _tilts[i]);
            Place(_cercus, _joints[0] + new Vector2(1f, -1f), Mathf.PI + Mathf.Lerp(0.5f, 0.1f, g));
            float headAngle = _tilts[6] - Mathf.Lerp(0.15f, 0.05f, g);
            Vector2 neck = _joints[7] + new Vector2(-1f, 0f);
            Place(_head, neck, headAngle);
            Vector2 socket = neck + Rotate(AntennaSocket, headAngle);
            float antenna1 = Mathf.Lerp(0.45f, 0.08f, g);
            Place(_antenna1, socket, antenna1);
            Place(_antenna2, socket + Dir(antenna1) * _antenna1Length, Mathf.Lerp(0.15f, -0.05f, g));

            for (int i = 0; i < _legs.Length; i++)
            {
                Leg leg = _legs[i];
                Vector2 hip = HipPosition(leg.Hip);
                LimbStraight(leg, hip, Vector2.Lerp(leg.FallTip, SplayTip(leg, hip, grid, insect), g), _limbPaths[i]);
            }
        }

        /// <summary>Deitado no chão, as patas escorregam para fora até quase esticadas, rentes a ele (de pé, ficavam como cavaletes).</summary>
        Vector2 SplayTip(Leg leg, Vector2 hip, PixelGrid grid, StickInsect insect)
        {
            float side = leg.Claw ? 1f : Mathf.Sign(leg.FallTip.x - hip.x);
            float reach = (FemurOf(leg) + _tibiaLength + FootOf(leg)) * LegSplay;
            float x = hip.x + side * reach;
            return new Vector2(x, Ground(grid, insect, x));
        }

        /// <summary>
        /// Morto no túnel: o corpo vai do caminho de quando morreu ao do corpo (o começo dele desce ao chão), as patas que
        /// pisavam se abrem no chão e as do túnel ficam paradas na parede dele; as antenas murcham.
        /// </summary>
        void FallInTunnel(StickInsect insect, PixelGrid grid, StickInsectCorpse corpse, float g)
        {
            IReadOnlyList<Vector2> path = insect.DivePath;
            float headS = insect.HeadS;
            if (corpse != null && corpse.InTunnel && path.Count > 0)
            {
                _fallPath.Clear();
                _fallPath.AddRange(corpse.DivePath);
                _fallPath[0] = Vector2.Lerp(path[0], corpse.DivePath[0], g);
                path = _fallPath;
                headS = Mathf.Lerp(insect.HeadS, corpse.HeadS, g);
            }
            PoseAlong(path, headS, insect, 1f);
            float headAngle = Angle(_spine[8] - _joints[7]);
            PlaceBody(headAngle, headAngle, Mathf.Lerp(0.5f, 0.08f, g), Mathf.Lerp(0.2f, -0.05f, g));
            for (int i = 0; i < _legs.Length; i++)
            {
                Leg leg = _legs[i];
                Vector2 hip = HipPosition(leg.Hip);
                Vector2 rest = leg.Fold < 0.5f && !leg.Claw ? SplayTip(leg, hip, grid, insect)
                    : TunnelTip(leg, insect, grid, hip, _tilts[HipSegment[leg.Hip]], false);
                LimbStraight(leg, hip, Vector2.Lerp(leg.FallTip, rest, g), _limbPaths[i]);
            }
        }

        /// <summary>
        /// Corpo morto posto já deitado (save carregado com o corpo no chão ou no túnel): monta a pose parada e termina a
        /// queda na hora.
        /// </summary>
        public void LieDown(StickInsect insect, PixelGrid grid)
        {
            Update(insect, grid, 0f);
            Fall(insect, grid, 0f);
            Fall(insect, grid, FallSeconds);
        }

        /// <summary>
        /// Corpo deitado sendo desmontado (REQ-138): esconde as peças já levadas, das pontas para o centro (<see
        /// cref="PieceOrder"/>), na proporção de <paramref name="taken"/> entre <paramref name="pieces"/>.
        /// </summary>
        public void ShowPieces(int taken, int pieces)
        {
            int hidden = HiddenParts(taken, pieces, _parts.Length);
            for (int i = 0; i < _order.Length; i++)
            {
                SpriteRenderer part = _parts[_order[i]];
                bool show = i >= hidden;
                if (part && part.gameObject.activeSelf != show)
                    part.gameObject.SetActive(show);
            }
        }

        /// <summary>Peças do desenho escondidas depois de <paramref name="taken"/> de <paramref name="pieces"/> mordidas.</summary>
        static int HiddenParts(int taken, int pieces, int parts) =>
            pieces <= 0 ? parts : Mathf.Clamp((int)((long)Mathf.Max(0, taken) * parts / pieces), 0, parts);

        /// <summary>
        /// Desenho da peça que sai na mordida <paramref name="piece"/> (de <paramref name="pieces"/>): a primeira peça do
        /// desenho que ela esconde, para a formiga levar na boca. Null sem a arte completa.
        /// </summary>
        public static Sprite PieceSprite(StickInsectArt art, int piece, int pieces)
        {
            if (art == null || !art.Complete || piece < 0)
                return null;
            if (_cachedArt != art)
            {
                _cachedArt = art;
                _cachedSprites = PartSprites(art);
                _cachedOrder = PieceOrder(_cachedSprites);
            }
            int index = Mathf.Clamp(HiddenParts(piece, pieces, _cachedSprites.Length), 0, _cachedSprites.Length - 1);
            return _cachedSprites[_cachedOrder[index]];
        }

        // A peça na boca é pedida a cada quadro por formiga: a lista e a ordem ficam guardadas para a arte em uso.
        static StickInsectArt _cachedArt;
        static Sprite[] _cachedSprites;
        static int[] _cachedOrder;

        /// <summary>
        /// Sprites das peças na ordem em que o construtor as cria (corpo do rabo à cabeça, cerco, cabeça, antenas e as seis
        /// patas, cada uma fêmur, tíbia e pé): a mesma ordem de <see cref="_parts"/>.
        /// </summary>
        static Sprite[] PartSprites(StickInsectArt art)
        {
            Sprite[] body = BodySprites(art);
            Sprite[][] legs = LegSprites(art);
            var list = new List<Sprite>(body) { art.Cercus, art.Head, art.Antenna1, art.Antenna2 };
            foreach (Sprite[] leg in legs)
                list.AddRange(leg);
            return list.ToArray();
        }

        static Sprite[] BodySprites(StickInsectArt art) =>
            new[] { art.Abdomen4, art.Abdomen3, art.Abdomen2, art.Abdomen1, art.Metathorax, art.Mesothorax, art.Prothorax };

        /// <summary>Fêmur, tíbia e pé de cada pata, na ordem de <see cref="StickInsectPart"/> (a de <see cref="_legs"/>).</summary>
        static Sprite[][] LegSprites(StickInsectArt art) => new[]
        {
            new[] { art.Femur, art.Tibia, art.Tarsus },
            new[] { art.FemurFar, art.TibiaFar, art.TarsusFar },
            new[] { art.Femur, art.Tibia, art.Tarsus },
            new[] { art.FemurFar, art.TibiaFar, art.TarsusFar },
            new[] { art.ClawFemurFar, art.TibiaFar, art.ClawFar },
            new[] { art.ClawFemur, art.Tibia, art.Claw },
        };

        /// <summary>
        /// Ordem de desmonte (índices em <paramref name="sprites"/>, na ordem de <see cref="PartSprites"/>): antenas e cerco,
        /// pés e garras, tíbias, fêmures, cabeça e por último o corpo, do rabo ao tórax. Dentro de cada grupo, na ordem de
        /// criação.
        /// </summary>
        static int[] PieceOrder(Sprite[] sprites)
        {
            const int Body = 7, Cercus = 7, Head = 8, Legs = 11;
            var rank = new int[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                if (i < Body)
                    rank[i] = 6;
                else if (i == Cercus || i > Head && i < Legs)
                    rank[i] = 0; // cerco e antenas
                else if (i == Head)
                    rank[i] = 5;
                else
                    rank[i] = ((i - Legs) % 3) switch { 2 => 1, 1 => 2, _ => 3 }; // pé, tíbia, fêmur
            }
            var order = new int[sprites.Length];
            for (int i = 0; i < order.Length; i++)
                order[i] = i;
            System.Array.Sort(order, (a, c) => rank[a] != rank[c] ? rank[a].CompareTo(rank[c]) : a.CompareTo(c));
            return order;
        }

        int[] _order;

        /// <summary>
        /// Onde fica, no mundo, a formiga em <paramref name="t"/> da parte (<see cref="StickInsectBody"/>: na pata, 0 é o pé e 1 o
        /// quadril; no corpo, 0 é o rabo e 1 a cabeça), e a direção da parte ali (rumo a <c>t</c> maior). Vale depois do
        /// primeiro <see cref="Update"/>.
        /// </summary>
        public bool TryGetPoint(StickInsectPart part, float t, out Vector3 position, out Vector2 tangent)
        {
            position = Vector3.zero;
            tangent = Vector2.right;
            if (!_posed)
                return false;
            Vector2[] path = part == StickInsectPart.Body ? _spine : _limbPaths[(int)part];
            float total = 0f;
            for (int i = 1; i < path.Length; i++)
                total += Vector2.Distance(path[i - 1], path[i]);
            float left = Mathf.Clamp01(t) * total;
            Vector2 point = path[path.Length - 1], dir = path[path.Length - 1] - path[path.Length - 2];
            for (int i = 1; i < path.Length; i++)
            {
                Vector2 segment = path[i] - path[i - 1];
                float length = segment.magnitude;
                if (length < 1e-4f)
                    continue;
                if (left <= length || i == path.Length - 1)
                {
                    point = path[i - 1] + segment * Mathf.Clamp01(left / length);
                    dir = segment;
                    break;
                }
                left -= length;
            }
            position = _root.TransformPoint(point * Texel);
            Vector3 world = _root.TransformVector(dir);
            tangent = new Vector2(world.x, world.y).normalized;
            return true;
        }

        /// <summary>
        /// Passada de quatro tempos: a fase do ciclo vem da distância andada (<see cref="_distance"/>) mais a fase da pata. No
        /// primeiro quarto a pata está no ar e vai de −A a +A do repouso; no resto, pousada, recua de +A a −A enquanto o corpo
        /// anda o mesmo tanto, então o pé fica parado no chão (A = ¾ do ciclo ÷ 2). Devolve a ponta do pé.
        /// </summary>
        Vector2 WalkTip(Leg leg, StickInsect insect, PixelGrid grid)
        {
            Vector2 hip = HipPosition(leg.Hip);
            float phase = Mathf.Repeat(_distance / Cycle - leg.Phase, 1f);
            float reach = (1f - SwingShare) * Cycle * 0.5f;
            leg.Stepping = phase < SwingShare;
            float shift;
            if (leg.Stepping)
            {
                leg.Progress = phase / SwingShare;
                shift = Mathf.Lerp(-reach, reach, Smooth(leg.Progress));
            }
            else
            {
                leg.Progress = 0f;
                shift = Mathf.Lerp(reach, -reach, (phase - SwingShare) / (1f - SwingShare));
            }
            float local = hip.x + leg.Home + shift;
            return new Vector2(local, Ground(grid, insect, local) + (leg.Stepping ? Mathf.Sin(leg.Progress * Mathf.PI) * StepLift : 0f));
        }

        /// <summary>
        /// Pata no túnel (pedido do desenvolvedor em 2026-12-06: dobradas junto do corpo, o alvo ficava mais perto do quadril
        /// que o fêmur alcança dobrado e a pata fechava em "V", atravessada no corpo): a pose de caminhada girada com o corpo.
        /// O pé sai do quadril para trás (<see cref="GripShare"/> do repouso) e desce pelo lado de baixo do corpo até a
        /// primeira célula sólida (a parede do túnel) ou, sem parede ao alcance, fica pendurado a <see cref="GripHang"/>.
        /// Com <paramref name="step"/>, anda como na caminhada (fase pelo quanto o corpo desceu), então o pé pousado fica
        /// parado na parede enquanto o corpo desce. Nunca fica mais perto do quadril que <see cref="GripMin"/>.
        /// </summary>
        Vector2 TunnelTip(Leg leg, StickInsect insect, PixelGrid grid, Vector2 hip, float along, bool step)
        {
            Vector2 axis = Dir(along);
            var down = new Vector2(axis.y, -axis.x); // o lado de baixo do corpo (o chão, na caminhada)
            float shift = 0f, lift = 0f;
            if (step)
            {
                float phase = Mathf.Repeat(_distance / Cycle - leg.Phase, 1f);
                float reach = (1f - SwingShare) * Cycle * 0.5f;
                if (phase < SwingShare)
                {
                    float p = phase / SwingShare;
                    shift = Mathf.Lerp(-reach, reach, Smooth(p));
                    lift = Mathf.Sin(p * Mathf.PI) * StepLift;
                }
                else
                    shift = Mathf.Lerp(reach, -reach, (phase - SwingShare) / (1f - SwingShare));
            }
            Vector2 from = hip + axis * (leg.Home * GripShare + shift);
            float max = (FemurOf(leg) + _tibiaLength + FootOf(leg)) * 0.85f;
            float depth = GripHang;
            for (float d = GripMin; d <= max; d += CellTileArt.TexelsPerCell * 0.5f)
                if (SolidAt(grid, insect, from + down * d))
                {
                    depth = d;
                    break;
                }
            Vector2 tip = from + down * Mathf.Max(GripMin, depth - lift);
            Vector2 off = tip - hip;
            if (off.magnitude < GripMin)
                tip = hip + (off.sqrMagnitude > 1e-4f ? off.normalized : down) * GripMin;
            return tip;
        }

        /// <summary>Célula sólida sob o ponto local (texels); fora do mundo conta como vazio (o céu acima dele).</summary>
        static bool SolidAt(PixelGrid grid, StickInsect insect, Vector2 local)
        {
            if (grid == null)
                return false;
            int dir = insect.Direction >= 0 ? 1 : -1;
            int x = Mathf.FloorToInt(insect.X + dir * local.x * Texel), y = Mathf.FloorToInt(insect.FeetY + local.y * Texel);
            return grid.InBounds(x, y) && grid.Get(x, y) != CellMaterial.Empty;
        }

        float FemurOf(Leg leg) => leg.Claw ? _clawFemurLength : _femurLength;
        float FootOf(Leg leg) => leg.Claw ? _clawLength : _tarsusLength;

        /// <summary>
        /// Pata com a ponta da última peça como pé (pedido do desenvolvedor em 2026-12-06): fêmur até o joelho, e tíbia e
        /// tarso (ou garra) em linha reta do joelho até <paramref name="tip"/>, sem o tarso deitado no chão.
        /// </summary>
        void LimbStraight(Leg leg, Vector2 hip, Vector2 tip, Vector2[] path)
        {
            float a = FemurOf(leg), b = _tibiaLength, footLength = FootOf(leg);
            SolveKnee(hip, tip, a, b + footLength, leg.Bend, out Vector2 knee, out Vector2 reached);
            float angle = Mathf.Atan2(reached.y - knee.y, reached.x - knee.x);
            Vector2 ankle = knee + Dir(angle) * b;
            Place(leg.Femur, hip, Mathf.Atan2(knee.y - hip.y, knee.x - hip.x));
            Place(leg.Tibia, knee, angle);
            Place(leg.Foot, ankle, angle);
            path[0] = reached;
            path[1] = ankle;
            path[2] = knee;
            path[3] = hip;
        }

        /// <summary>
        /// IK de dois ossos do quadril a <paramref name="target"/> (longe demais, estica na direção). <paramref name="bend"/>
        /// +1 gira o fêmur no sentido anti-horário a partir da linha quadril-alvo (joelho para a frente quando a pata desce),
        /// −1 no horário (para trás).
        /// </summary>
        static void SolveKnee(Vector2 hip, Vector2 target, float a, float b, int bend, out Vector2 knee, out Vector2 reached)
        {
            Vector2 to = target - hip;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 1f, a + b - 1f);
            float baseAngle = Mathf.Atan2(to.y, to.x);
            float offset = Mathf.Acos(Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f));
            knee = hip + Dir(baseAngle + bend * offset) * a;
            reached = hip + to.normalized * d;
        }

        void Place(SpriteRenderer part, Vector2 texels, float angle)
        {
            Transform t = part.transform;
            t.localPosition = new Vector3(texels.x * Texel, texels.y * Texel, 0f);
            t.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg);
            part.flipY = Mathf.Cos(angle) < 0f;
        }

        /// <summary>Altura do piso do mundo (texels, a partir da linha das patas) sob o x local dado.</summary>
        static float Ground(PixelGrid grid, StickInsect insect, float localX)
        {
            int dir = insect.Direction >= 0 ? 1 : -1;
            int column = Mathf.FloorToInt(insect.X + dir * localX * Texel);
            int surface = grid != null ? grid.GetSurfaceY(column) : -1;
            return surface < 0 ? 0f : (surface + 1 - insect.FeetY) / Texel;
        }

        /// <summary>Piso médio de três colunas em volta do x local: um degrau de uma célula não dá tranco.</summary>
        static float GroundAround(PixelGrid grid, StickInsect insect, float localX) =>
            (Ground(grid, insect, localX - CellTileArt.TexelsPerCell) + Ground(grid, insect, localX)
             + Ground(grid, insect, localX + CellTileArt.TexelsPerCell)) / 3f;

        static Vector2 Dir(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        static Vector2 Rotate(Vector2 v, float angle)
        {
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
