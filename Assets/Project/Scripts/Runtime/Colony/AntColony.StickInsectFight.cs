using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Combate no corpo do bicho-pau (REQ-132, documento 52, decisão 6). Depois que o cerco começa
    /// (<see cref="StickInsect.Provoked"/>, REQ-139) e enquanto ele está na área ativa, todas as formigas (menos as alunas da
    /// Escola) largam o trabalho e vão até ele pelo campo do combate: aos pés que pisam no chão ou, no túnel, ao corpo que
    /// desce por ele. Ao chegar, sobem (<see cref="Ant.OnStickInsect"/>) e passam a andar pelo corpo
    /// (<see cref="StickInsectBody"/>), parando para morder com o mesmo dano e ritmo da mordida no cupim. Não há limite de
    /// formigas em cima. A cuspideira não sobe: cospe do chão no ponto do corpo mais perto à vista (decisão do desenvolvedor em
    /// 2026-12-06). As que estiverem na pata da garra que golpeia morrem; as outras caem no chão quando ele morre.
    /// </summary>
    public sealed partial class AntColony
    {
        const int StickInsectClimbReach = 2;     // células do pé de onde a formiga já sobe
        const float StickInsectDropSeconds = 0.35f;
        const float RiderBodyGoalChance = 0.6f;  // o resto (menos a garra) vai a uma das patas que andam
        const float RiderBodyWander = 0.25f;     // até onde vai no corpo a cada passeio (fração do corpo)

        /// <summary>Bichos-pau mortos pelas formigas (não vai para o save).</summary>
        public int StickInsectsKilled { get; private set; }

        /// <summary>Formigas mortas na pata da garra (também contam em <see cref="StickInsectKills"/>; não vai para o save).</summary>
        public int StickInsectRiderKills { get; private set; }

        /// <summary>
        /// O bicho-pau está na área ativa e alguém luta com ele: as guerreiras (soldado e cuspideira) desde que ele entra, o
        /// resto só quando o cerco começa (<see cref="_stickInsectAllHands"/>). Vale para o passo atual.
        /// </summary>
        bool _stickInsectEngaged;

        /// <summary>
        /// O bicho-pau na área já começou o cerco (<see cref="StickInsect.Provoked"/>): todas as formigas largam o trabalho e
        /// vão lutar. Antes disso, só as guerreiras vão (pedido do desenvolvedor em 2026-12-16: atacar antes de ele destruir).
        /// </summary>
        bool _stickInsectAllHands;

        /// <summary>Quem vai ao bicho-pau desce o campo próprio dele, não o do combate (que aponta para cupins ou corpos).</summary>
        bool UsesStickInsectField => _stickInsectEngaged && (_groundTermites > 0 || !_stickInsectAllHands);

        /// <summary>O bicho-pau chama esta formiga para a luta agora (guerreira com ele na área; qualquer uma no cerco).</summary>
        bool StickInsectCalls(Ant ant) => _stickInsectEngaged && (_stickInsectAllHands || AntRoles.IsWarrior(ant.Role));

        /// <summary>Formigas em cima do bicho-pau agora (depuração e testes).</summary>
        public int CountStickInsectRiders()
        {
            int count = 0;
            foreach (Ant ant in _ants)
                if (ant.OnStickInsect)
                    count++;
            return count;
        }

        void RefreshStickInsectEngaged()
        {
            StickInsect insect = StickInsect;
            bool engaged = false;
            // Na área, as guerreiras já vão a ele enquanto anda até o ponto de onde cava (com o posto de vigia, esperam lá até
            // ele chegar perto, RefreshGuardPosts); as demais só largam o trabalho quando o cerco começa (Provoked).
            if (insect != null)
            {
                RectInt area = _grid.Active;
                float half = RaidSettings.StickInsectSize.x * 0.5f;
                engaged = insect.X + half > area.xMin && insect.X - half < area.xMax;
            }
            if (engaged != _stickInsectEngaged)
                _raidDirty = true; // o campo do combate ganha (ou perde) os pés dele
            _stickInsectEngaged = engaged;
            _stickInsectAllHands = engaged && insect.Provoked;
        }

        /// <summary>
        /// Em luta sem cupim no chão e com o bicho-pau na área: a cuspideira cospe nele de onde estiver, se o alcance e a linha
        /// deixarem; as outras sobem pelo ponto mais perto (um pé no chão ou o corpo no túnel). Senão, descem o campo do
        /// combate até ele.
        /// </summary>
        void FightStickInsect(Ant ant)
        {
            StickInsect insect = StickInsect;
            ant.CombatTarget = null;
            if (insect == null)
            {
                Hold(ant);
                return;
            }
            bool spitter = AntRoles.Spits(ant.Role);
            if (spitter && TrySpitAtStickInsect(ant, insect))
                return;
            if (!spitter && TryFindClimbPoint(ant, insect, StickInsectClimbReach, out StickInsectPart part, out float climbT, out _, out _))
            {
                ClimbStickInsect(ant, part, climbT);
                return;
            }
            // Com cupim no chão (ou antes do cerco), o campo do combate aponta para os cupins ou os corpos; o caminho até ele é o
            // campo próprio.
            FlowField field = UsesStickInsectField ? _stickInsectField : _combatField;
            int d = field != null ? field.Get(ant.X, ant.Y) : FlowField.Unreachable;
            if (d != FlowField.Unreachable && d > 0 && StepDownhill(ant, field))
                return;
            // Na origem do campo, que foi feito antes de ele andar mais: segue a pé até o ponto mais perto.
            if (d == 0 && !spitter && TryFindClimbPoint(ant, insect, int.MaxValue, out _, out _, out int fx, out int fy) &&
                StepTowardsCell(ant, fx, fy, keepQueenRoom: false))
                return;
            if (d != FlowField.Unreachable)
            {
                Hold(ant);
                return;
            }
            WanderHome(ant);
        }

        /// <summary>
        /// Ponto por onde a formiga sobe, a até <paramref name="reach"/> células dela em cada eixo: o pé de uma pata que pisa no
        /// chão (a célula sobre o piso do mundo embaixo dele) ou, no cerco, um ponto do corpo dentro do túnel (abaixo da
        /// superfície). Devolve a parte, o <c>t</c> nela e a célula.
        /// </summary>
        bool TryFindClimbPoint(Ant ant, StickInsect insect, int reach, out StickInsectPart part, out float t, out int cellX,
                               out int cellY)
        {
            part = StickInsectPart.RearNear;
            t = 0f;
            cellX = cellY = 0;
            RectInt area = _grid.Active;
            int best = int.MaxValue;
            for (int i = 0; i < StickInsectBody.WalkingLegs; i++)
            {
                var leg = (StickInsectPart)i;
                if (!StickInsectBody.Stands(insect, leg))
                    continue;
                int x = Mathf.FloorToInt(StickInsectBody.FootWorld(insect, leg).x);
                if (x < area.xMin || x >= area.xMax)
                    continue;
                ConsiderClimbPoint(ant, x, _grid.GetSurfaceY(x) + 1, leg, 0f, reach, ref best, ref part, ref t, ref cellX, ref cellY);
            }
            if (insect.Sieging)
            {
                int samples = Mathf.CeilToInt(StickInsectBody.BodyLength);
                for (int i = 0; i <= samples; i++)
                {
                    float bodyT = i / (float)samples;
                    Vector2 p = StickInsectBody.WorldPoint(insect, StickInsectPart.Body, bodyT);
                    int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
                    if (x < area.xMin || x >= area.xMax || y > _grid.GetSurfaceY(x))
                        continue;
                    ConsiderClimbPoint(ant, x, y, StickInsectPart.Body, bodyT, reach, ref best, ref part, ref t, ref cellX, ref cellY);
                }
            }
            return best != int.MaxValue;
        }

        static void ConsiderClimbPoint(Ant ant, int x, int y, StickInsectPart candidate, float candidateT, int reach, ref int best,
                                       ref StickInsectPart part, ref float t, ref int cellX, ref int cellY)
        {
            int dx = Mathf.Abs(ant.X - x), dy = Mathf.Abs(ant.Y - y);
            if (dx > reach || dy > reach || Mathf.Max(dx, dy) >= best)
                return;
            best = Mathf.Max(dx, dy);
            part = candidate;
            t = candidateT;
            cellX = x;
            cellY = y;
        }

        /// <summary>
        /// Origens do campo do combate com o bicho-pau na área: as células em volta de cada pé que pisa no chão e, no cerco, as
        /// do corpo dentro do túnel.
        /// </summary>
        void CollectStickInsectSources()
        {
            StickInsect insect = StickInsect;
            if (insect == null)
                return;
            RectInt area = _grid.Active;
            for (int i = 0; i < StickInsectBody.WalkingLegs; i++)
            {
                var leg = (StickInsectPart)i;
                if (!StickInsectBody.Stands(insect, leg))
                    continue;
                int foot = Mathf.FloorToInt(StickInsectBody.FootWorld(insect, leg).x);
                for (int x = foot - 1; x <= foot + 1; x++)
                {
                    if (x < area.xMin || x >= area.xMax)
                        continue;
                    int y = _grid.GetSurfaceY(x) + 1;
                    for (int dy = -1; dy <= 2; dy++)
                        AddRaidSource(x, y + dy);
                }
            }
            if (!insect.Sieging)
                return;
            int samples = Mathf.CeilToInt(StickInsectBody.BodyLength);
            for (int i = 0; i <= samples; i++)
            {
                Vector2 p = StickInsectBody.WorldPoint(insect, StickInsectPart.Body, i / (float)samples);
                int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
                if (x < area.xMin || x >= area.xMax || y > _grid.GetSurfaceY(x))
                    continue;
                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    AddRaidSource(x + dx, y + dy);
            }
        }

        void ClimbStickInsect(Ant ant, StickInsectPart part, float t)
        {
            ant.OnStickInsect = true;
            ant.BodyPart = part;
            ant.BodyT = t;
            ant.BodyDir = 1;
            ant.BodyBites = 0;
            ant.Biting = false;
            ant.Cooldown = 0f;
            SnapVisual(ant);
            PickRiderGoal(ant);
        }

        /// <summary>
        /// Próximo passeio de quem está em cima: um ponto do corpo perto de onde ela está, uma das patas que andam ou, com
        /// <see cref="RaidSettings.StickInsectClawRiderChance"/>, a pata da garra; ao chegar, morde algumas vezes.
        /// </summary>
        void PickRiderGoal(Ant ant)
        {
            double roll = _rng.NextDouble();
            float clawChance = RaidSettings.StickInsectClawRiderChance;
            if (roll < clawChance)
            {
                ant.BodyGoalPart = StickInsectPart.Claw;
                ant.BodyGoalT = Range(0.2f, 0.9f);
            }
            else if (roll < clawChance + (1f - clawChance) * RiderBodyGoalChance)
            {
                float here = ant.BodyPart == StickInsectPart.Body ? ant.BodyT : StickInsectBody.HipT(ant.BodyPart);
                ant.BodyGoalPart = StickInsectPart.Body;
                ant.BodyGoalT = Mathf.Clamp(here + Range(-RiderBodyWander, RiderBodyWander), 0.03f, 0.97f);
            }
            else
            {
                ant.BodyGoalPart = (StickInsectPart)_rng.Next(StickInsectBody.WalkingLegs);
                ant.BodyGoalT = Range(0.3f, 0.95f);
            }
            ant.BodyBites = 2 + _rng.Next(4);
        }

        float Range(float min, float max) => min + (float)_rng.NextDouble() * (max - min);

        /// <summary>
        /// Passo de quem está em cima: anda até o ponto escolhido e morde ali (o dano e o ritmo da mordida no cupim); depois
        /// escolhe outro. Cai se ele sair da área ou se ela ficar fora dela.
        /// </summary>
        void UpdateStickInsectRider(Ant ant, float deltaTime)
        {
            StickInsect insect = StickInsect;
            if (insect == null)
            {
                // Ele sumiu sem derrubar ninguém (não deve acontecer): volta para a célula de onde subiu.
                ant.OnStickInsect = false;
                ant.Biting = false;
                return;
            }
            RectInt area = _grid.Active;
            Vector2 here = StickInsectBody.WorldPoint(insect, ant.BodyPart, ant.BodyT);
            if (!_stickInsectEngaged || here.x < area.xMin || here.x >= area.xMax)
            {
                DropFromStickInsect(ant, insect);
                return;
            }
            ant.Cooldown -= deltaTime * WhipRate(ant);
            bool atGoal = ant.BodyPart == ant.BodyGoalPart && Mathf.Abs(ant.BodyT - ant.BodyGoalT) < 1e-4f;
            if (atGoal)
            {
                if (ant.BodyBites > 0)
                {
                    ant.Biting = true;
                    if (ant.Cooldown > 0f)
                        return;
                    ant.BodyBites--;
                    ant.Cooldown = RaidSettings.AttackSeconds;
                    bool armed = ant.Weapon != CellMaterial.Empty;
                    float dealt = DamageOf(ant.Role) * WeaponFactor(ant) * RaidSettings.AttackSeconds;
                    HitStickInsect(dealt, here);
                    if (armed)
                        StealLife(ant, dealt);
                    return;
                }
                PickRiderGoal(ant);
            }
            ant.Biting = false;
            MoveOnStickInsect(ant, insect, SpeedOf(ant) * deltaTime);
        }

        /// <summary>
        /// Anda <paramref name="distance"/> células rumo ao ponto escolhido: da pata sobe ao quadril, passa ao corpo, anda nele
        /// até o quadril da pata de destino e desce por ela.
        /// </summary>
        void MoveOnStickInsect(Ant ant, StickInsect insect, float distance)
        {
            Vector2 from = StickInsectBody.WorldPoint(insect, ant.BodyPart, ant.BodyT);
            for (int leg = 0; leg < 4 && distance > 1e-5f; leg++)
            {
                StickInsectPart part = ant.BodyPart;
                float target = part == ant.BodyGoalPart ? ant.BodyGoalT
                    : part != StickInsectPart.Body ? 1f
                    : StickInsectBody.HipT(ant.BodyGoalPart);
                float length = StickInsectBody.Length(part);
                float gap = (target - ant.BodyT) * length;
                float step = Mathf.Min(Mathf.Abs(gap), distance);
                if (gap != 0f)
                {
                    ant.BodyDir = gap > 0f ? 1 : -1;
                    ant.BodyT += ant.BodyDir * step / length;
                }
                distance -= step;
                if (Mathf.Abs(gap) > step + 1e-5f)
                    break;
                ant.BodyT = target;
                if (part == ant.BodyGoalPart)
                    break;
                if (part != StickInsectPart.Body)
                {
                    ant.BodyT = StickInsectBody.HipT(part);
                    ant.BodyPart = StickInsectPart.Body;
                }
                else
                {
                    ant.BodyPart = ant.BodyGoalPart;
                    ant.BodyT = 1f;
                }
            }
            float dx = StickInsectBody.WorldPoint(insect, ant.BodyPart, ant.BodyT).x - from.x;
            if (Mathf.Abs(dx) > 1e-4f)
                ant.FacingX = dx > 0f ? 1 : -1;
        }

        /// <summary>
        /// Desce do bicho-pau: cai na primeira célula caminhável abaixo de onde estava (na coluna, dentro da área ativa) e
        /// segue lutando. Sem nenhuma, volta à célula de onde subiu.
        /// </summary>
        void DropFromStickInsect(Ant ant, StickInsect insect)
        {
            Vector2 at = StickInsectBody.WorldPoint(insect, ant.BodyPart, ant.BodyT);
            RectInt area = _grid.Active;
            int x = Mathf.Clamp(Mathf.FloorToInt(at.x), area.xMin, area.xMax - 1);
            int top = Mathf.Clamp(Mathf.FloorToInt(at.y), area.yMin, area.yMax - 1);
            int landY = -1;
            for (int y = top; y >= area.yMin; y--)
            {
                if (AntNavigation.IsWalkable(_grid, x, y))
                {
                    landY = y;
                    break;
                }
            }
            ant.OnStickInsect = false;
            ant.Biting = false;
            ant.BodyBites = 0;
            if (landY < 0)
            {
                SnapVisual(ant);
                return;
            }
            // O desenho cai de onde ela estava no corpo até a célula do chão.
            ant.FromX = x;
            ant.FromY = top;
            ant.X = x;
            ant.Y = landY;
            ant.MoveStart = SimulationTime;
            ant.MoveDuration = StickInsectDropSeconds;
            ant.Cooldown = StickInsectDropSeconds;
        }

        void DropStickInsectRiders(StickInsect insect)
        {
            foreach (Ant ant in _ants)
                if (ant.OnStickInsect)
                    DropFromStickInsect(ant, insect);
        }

        /// <summary>O golpe: quem está na pata da garra que golpeou (<paramref name="claw"/>) morre (decisão 6).</summary>
        void KillClawRiders(StickInsectPart claw)
        {
            for (int i = _ants.Count - 1; i >= 0; i--)
            {
                Ant ant = _ants[i];
                if (!ant.OnStickInsect || ant.BodyPart != claw)
                    continue;
                KillAnt(i);
                AntsKilledInCombat++;
                StickInsectKills++;
                StickInsectRiderKills++;
                Emit(SfxId.AntDie, ant.X, ant.Y);
            }
        }

        /// <summary>
        /// A cuspideira cospe no ponto do corpo (ou de uma pata) mais perto dela dentro do alcance do cuspe e à vista. O dano
        /// entra quando o cuspe chega (<see cref="TickSpits"/>), se ele ainda estiver no mapa.
        /// </summary>
        bool TrySpitAtStickInsect(Ant ant, StickInsect insect)
        {
            int range = SpitRange;
            int bestDistance = int.MaxValue, tx = 0, ty = 0;
            for (int i = 0; i <= 8; i++)
                ConsiderSpitPoint(ant, insect, StickInsectPart.Body, i / 8f, range, ref bestDistance, ref tx, ref ty);
            for (int part = 0; part <= (int)StickInsectPart.Claw; part++)
            {
                ConsiderSpitPoint(ant, insect, (StickInsectPart)part, 0.3f, range, ref bestDistance, ref tx, ref ty);
                ConsiderSpitPoint(ant, insect, (StickInsectPart)part, 0.7f, range, ref bestDistance, ref tx, ref ty);
            }
            if (bestDistance == int.MaxValue)
                return false;
            ant.Biting = true; // anima como quem trabalha, virada para o alvo
            ant.DigX = tx;
            ant.DigY = ty;
            if (tx != ant.X)
                ant.FacingX = tx > ant.X ? 1 : -1;
            float distance = Mathf.Sqrt((tx - ant.X) * (tx - ant.X) + (ty - ant.Y) * (ty - ant.Y));
            Ant shooter = ant.Weapon != CellMaterial.Empty ? ant : null;
            _spits.Add(new SpitShot(ant.X, ant.Y, tx, ty, distance / RaidSettings.SpitSpeed,
                                     WeaponFactor(ant) * Effects.SpitDamageFactor * Effects.GlobalDamageFactor)
                       { ArmedShooter = shooter });
            ant.Cooldown = RaidSettings.SpitSeconds * Effects.SpitTimeFactor;
            return true;
        }

        void ConsiderSpitPoint(Ant ant, StickInsect insect, StickInsectPart part, float t, int range, ref int bestDistance,
                               ref int tx, ref int ty)
        {
            Vector2 p = StickInsectBody.WorldPoint(insect, part, t);
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
            int distance = Mathf.Max(Mathf.Abs(x - ant.X), Mathf.Abs(y - ant.Y));
            if (distance > range || distance >= bestDistance || !_grid.InBounds(x, y) || !ClearLine(ant.X, ant.Y, x, y))
                return;
            bestDistance = distance;
            tx = x;
            ty = y;
        }

        /// <summary>
        /// O dedo do jogador no bicho-pau (pedido do desenvolvedor em 2026-12-06: "igual causa aos cupins"): fere com
        /// <see cref="RaidSettings.FingerDamage"/> se o clique cair a até <see cref="RaidSettings.FingerReach"/> células (em
        /// xadrez) de algum ponto do corpo ou das patas (a geometria aproximada de <see cref="StickInsectBody"/>). <c>false</c>
        /// se não havia bicho-pau vivo ao alcance.
        /// </summary>
        public bool HitStickInsectAt(int x, int y)
        {
            StickInsect insect = StickInsect;
            if (insect == null || insect.Health <= 0f)
                return false;
            const int Samples = 8;
            int best = RaidSettings.FingerReach + 1;
            for (int part = 0; part <= (int)StickInsectPart.Body; part++)
            {
                int samples = part == (int)StickInsectPart.Body ? Samples * 2 : Samples;
                for (int i = 0; i <= samples; i++)
                {
                    Vector2 p = StickInsectBody.WorldPoint(insect, (StickInsectPart)part, i / (float)samples);
                    int d = Mathf.Max(Mathf.Abs(Mathf.FloorToInt(p.x) - x), Mathf.Abs(Mathf.FloorToInt(p.y) - y));
                    best = Mathf.Min(best, d);
                }
            }
            if (best > RaidSettings.FingerReach)
                return false;
            HitStickInsect(FingerDamage, new Vector2(x + 0.5f, y + 0.5f));
            return true;
        }

        /// <summary>Dano no bicho-pau (mordida ou cuspe) no ponto <paramref name="at"/> (células); a vida em zero o mata.</summary>
        void HitStickInsect(float damage, Vector2 at)
        {
            StickInsect insect = StickInsect;
            if (insect == null || insect.Health <= 0f)
                return;
            insect.Health -= damage;
            int x = Mathf.FloorToInt(at.x), y = Mathf.FloorToInt(at.y);
            bool killed = insect.Health <= 0f;
            EmitDamage(x, y, damage, toAnt: false, killed: killed);
            if (!killed)
            {
                Emit(SfxId.TermiteHit, x, y);
                EmitFx(FxId.TermiteHit, x, y);
                return;
            }
            Emit(SfxId.TermiteKilled, x, y);
            EmitFx(FxId.TermiteKilled, x, y);
            KillStickInsect();
        }

        /// <summary>
        /// Morte do bicho-pau: quem estava em cima cai, o corpo fica deitado no chão para as formigas desmontarem
        /// (<see cref="LayStickInsectCorpse"/>, REQ-133, REQ-138), o dano das paredes deste cerco zera e ele some. Não conta como
        /// ataque repelido (decisão 12).
        /// </summary>
        void KillStickInsect()
        {
            StickInsect insect = StickInsect;
            if (insect == null)
                return;
            insect.Health = 0f;
            DropStickInsectRiders(insect);
            LayStickInsectCorpse(insect);
            StickInsect = null;
            StickInsectsKilled++;
            _clawDamage.Clear();
            RefreshStickInsectEngaged();
        }
    }
}
