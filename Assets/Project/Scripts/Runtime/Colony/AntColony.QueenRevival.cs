using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Morte e volta da rainha (pedido do desenvolvedor em 2026-12-07). Quando a rainha morre (mordidas ou garra do
    /// bicho-pau), todo ataque acaba: os cupins vão embora pelas laterais e o bicho-pau tira a cabeça do túnel e sai pela borda,
    /// todos ainda mordendo e podendo morrer no caminho. Com pelo menos <see cref="RaidSettings.QueenReviveMinAnts"/> formigas,
    /// <see cref="RaidSettings.QueenReviveShare"/> delas (metade) larga tudo, vai até o corpo da rainha e se sacrifica (some sem
    /// deixar corpo); quando a última chega, a rainha volta com a vida cheia. Com menos formigas, ou se elas acabarem no meio
    /// do caminho, é game over. Enquanto ela está morta não há postura de ovos nem ataque novo.
    /// </summary>
    public sealed partial class AntColony
    {
        readonly List<Ant> _sacrificeCandidates = new List<Ant>();

        /// <summary>A rainha está morta, à espera do sacrifício (vai para o save, versão 50).</summary>
        public bool QueenDown { get; private set; }

        /// <summary>Formigas que o sacrifício pediu quando a rainha morreu (0 fora dele).</summary>
        public int QueenSacrificesNeeded { get; private set; }

        /// <summary>Formigas que ainda faltam chegar ao corpo da rainha.</summary>
        public int QueenSacrificesLeft { get; private set; }

        /// <summary>Vezes que a rainha voltou à vida neste mapa (não vai para o save).</summary>
        public int QueenRevivals { get; private set; }

        /// <summary>Formigas que se sacrificaram pela rainha neste mapa (não vai para o save).</summary>
        public int AntsSacrificed { get; private set; }

        /// <summary>De 0 a 1: quanto do sacrifício já foi feito (a barra da rainha morta).</summary>
        public float QueenRevivalProgress =>
            QueenSacrificesNeeded > 0 ? Mathf.Clamp01(1f - (float)QueenSacrificesLeft / QueenSacrificesNeeded) : 0f;

        float QueenMaxHealth => RaidSettings.QueenHealth * Effects.QueenHealthFactor * Effects.GlobalHealthFactor; // REQ-152: RVD

        /// <summary>Um cupim ou pulgão preto em (<paramref name="x"/>, <paramref name="y"/>) alcança a rainha viva.</summary>
        bool QueenInBiteReach(int x, int y) =>
            !QueenDown && Mathf.Max(Mathf.Abs(Queen.X - x), Mathf.Abs(Queen.Y - y)) <= RaidSettings.AttackReach;

        /// <summary>
        /// A rainha morreu: os ataques acabam e, com formigas bastantes, começa o sacrifício; sem elas, game over. Já morta (ou
        /// com a partida perdida), não faz nada.
        /// </summary>
        void KillQueen()
        {
            if (GameOver || QueenDown)
                return;
            CountQueenDeath(); // antes de EndAttacksForFallenQueen: o ataque ainda está ativo
            EndAttacksForFallenQueen();
            int needed = Mathf.CeilToInt(_ants.Count * RaidSettings.QueenReviveShare);
            if (_ants.Count < RaidSettings.QueenReviveMinAnts || needed <= 0)
            {
                GameOver = true;
                Emit(SfxId.GameOver);
                return;
            }
            Ant queen = Queen;
            LeaveQueenCare(queen);
            DropTask(queen);
            queen.State = AntState.Idle;
            queen.ActingAsWorker = false;
            queen.Errand = AntErrand.None;
            queen.Wounds = QueenMaxHealth;
            QueenDown = true;
            QueenSacrificesNeeded = needed;
            QueenSacrificesLeft = needed;
            Emit(SfxId.AntDie, queen.X, queen.Y);
            _raidDirty = true;
            PickSacrifices(needed);
        }

        /// <summary>
        /// Todo ataque acaba com a rainha morta: o alerta dos cupins e o do bicho-pau são cancelados (cada relógio volta a correr
        /// depois que ela voltar), os cupins no mapa vão embora (os que ainda voam também, ao pousar) e o bicho-pau foge.
        /// </summary>
        void EndAttacksForFallenQueen()
        {
            if (RaidState == RaidState.Warning)
            {
                RaidState = RaidState.Calm;
                _raidTimer = RollRaidInterval();
                _forcedRaid = false;
            }
            else if (RaidState == RaidState.Active && RaidObjective != RaidObjective.Leave)
            {
                SetObjective(RaidObjective.Leave);
            }
            if (StickInsectWarning)
            {
                StickInsectWarning = false;
                _stickTimer = RollStickInsectInterval();
            }
            if (StickInsect != null)
                BeginStickInsectRetreat(StickInsect);
        }

        /// <summary>
        /// Depois das formigas e do combate: tira quem chegou ao corpo, traz a rainha de volta quando ninguém mais falta e repõe
        /// quem morreu no caminho com as mais perto. Sem formigas para repor, game over.
        /// </summary>
        void TickQueenRevival()
        {
            if (!QueenDown)
                return;
            for (int i = _ants.Count - 1; i >= 0; i--)
            {
                Ant ant = _ants[i];
                if (!ant.SacrificeDone)
                    continue;
                int x = ant.X, y = ant.Y;
                RemoveAnt(i);
                QueenSacrificesLeft = Mathf.Max(0, QueenSacrificesLeft - 1);
                AntsSacrificed++;
                Emit(SfxId.AntDie, x, y);
                EmitFx(FxId.Hatch, x, y);
                _raidDirty = true;
            }
            if (QueenSacrificesLeft <= 0)
            {
                ReviveQueen();
                return;
            }
            int walking = 0;
            foreach (Ant ant in _ants)
                walking += ant.Sacrificing ? 1 : 0;
            int missing = QueenSacrificesLeft - walking;
            if (missing <= 0)
                return;
            if (missing > _ants.Count - walking)
            {
                // As formigas acabaram (mortas no caminho pelos que fugiam): não há mais quem traga a rainha.
                GameOver = true;
                Emit(SfxId.GameOver);
                return;
            }
            PickSacrifices(missing);
        }

        /// <summary>Escolhe <paramref name="count"/> formigas ainda livres, as mais perto da rainha pelo campo de casa primeiro.</summary>
        void PickSacrifices(int count)
        {
            _sacrificeCandidates.Clear();
            foreach (Ant ant in _ants)
                if (!ant.Sacrificing)
                    _sacrificeCandidates.Add(ant);
            _sacrificeCandidates.Sort((a, b) => _homeField.Get(a.X, a.Y).CompareTo(_homeField.Get(b.X, b.Y)));
            for (int i = 0; i < count && i < _sacrificeCandidates.Count; i++)
            {
                Ant ant = _sacrificeCandidates[i];
                DropTask(ant);
                ant.State = AntState.Idle;
                ant.Errand = AntErrand.None;
                ant.Cooldown = 0f;
                ant.Sacrificing = true;
            }
            _sacrificeCandidates.Clear();
        }

        /// <summary>
        /// Passo de quem vai se sacrificar: desce do bicho-pau, anda pelo campo de casa até o corpo da rainha e, ao lado dele,
        /// termina. Presa na terra ou sem caminho até ela, se sacrifica onde está (senão a rainha esperaria para sempre).
        /// </summary>
        void StepSacrifice(Ant ant, float deltaTime)
        {
            if (ant.SacrificeDone)
                return;
            if (ant.OnStickInsect)
            {
                if (StickInsect != null)
                    DropFromStickInsect(ant, StickInsect);
                else
                    ant.OnStickInsect = false;
            }
            if (ant.Buried)
            {
                ant.SacrificeDone = true;
                return;
            }
            if (UpdateSupport(ant, deltaTime))
                return;
            ant.Cooldown -= deltaTime;
            if (ant.Cooldown > 0f)
                return;
            if (NearQueen(ant.X, ant.Y, AntCorpseQueenReach) || _homeField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                ant.SacrificeDone = true;
                Hold(ant);
                return;
            }
            WalkHomeTowards(ant, Queen.X, Queen.Y);
        }

        /// <summary>A última formiga chegou: a rainha volta com a vida cheia e quem ainda ia (sobra de reposição) volta ao trabalho.</summary>
        void ReviveQueen()
        {
            QueenDown = false;
            QueenSacrificesNeeded = 0;
            QueenSacrificesLeft = 0;
            QueenRevivals++;
            Queen.Wounds = 0f;
            Queen.Cooldown = 0f;
            Queen.State = AntState.Idle;
            foreach (Ant ant in _ants)
            {
                ant.Sacrificing = false;
                ant.SacrificeDone = false;
            }
            Emit(SfxId.AntBorn, Queen.X, Queen.Y);
            EmitFx(FxId.Hatch, Queen.X, Queen.Y);
            _raidDirty = true;
        }

        /// <summary>
        /// Restaura a rainha morta de um save (versão 50). As formigas do sacrifício não vão para o save: a colônia escolhe de
        /// novo as que faltam no primeiro passo.
        /// </summary>
        public void RestoreQueenDown(bool down, int needed, int left)
        {
            QueenDown = down && left > 0;
            if (!QueenDown)
            {
                QueenSacrificesNeeded = QueenSacrificesLeft = 0;
                return;
            }
            QueenSacrificesLeft = left;
            QueenSacrificesNeeded = Mathf.Max(left, needed);
            Queen.Wounds = QueenMaxHealth;
            Queen.State = AntState.Idle;
        }

        // ---------------------------------------------------------------- fuga do bicho-pau

        /// <summary>O ataque acabou: o bicho-pau deixa o cerco (ou a caminhada até ele) e vai embora.</summary>
        void BeginStickInsectRetreat(StickInsect insect)
        {
            insect.Fleeing = true;
            if (!insect.Sieging)
                insect.Direction = RetreatDirection(insect);
            _raidDirty = true;
        }

        /// <summary>Lado da borda mais perto da área ativa: -1 = esquerda, +1 = direita.</summary>
        int RetreatDirection(StickInsect insect)
        {
            RectInt area = _grid.Active;
            return insect.X < (area.xMin + area.xMax) * 0.5f ? -1 : 1;
        }

        /// <summary>
        /// Fuga: no cerco, a cabeça sobe pelo túnel até o começo; depois ele anda rumo à borda mais perto e some ao sair dela.
        /// A garra segue golpeando no ritmo do cerco (quem está nela morre) e as formigas seguem mordendo: pode morrer fugindo.
        /// </summary>
        void TickStickInsectRetreat(StickInsect insect, float deltaTime)
        {
            insect.StrikeCooldown -= deltaTime;
            if (insect.StrikeCooldown <= 0f)
            {
                insect.StrikeCooldown += RaidSettings.StickInsectSiegeStrikeSeconds;
                insect.Strikes++;
                KillClawRiders(insect.LastStrikeNear ? StickInsectPart.Claw : StickInsectPart.FrontFar);
            }
            float speed = RaidSettings.StickInsectSpeed * deltaTime;
            if (insect.Sieging)
            {
                int cell = Mathf.FloorToInt(insect.HeadS);
                insect.HeadS = Mathf.MoveTowards(insect.HeadS, 0f, speed);
                if (Mathf.FloorToInt(insect.HeadS) != cell)
                    _raidDirty = true; // o corpo subiu: as origens do campo do combate seguem
                if (insect.HeadS > 0f)
                    return;
                insect.Sieging = false;
                insect.DivePath.Clear();
                insect.ClawArea = default;
                insect.Direction = RetreatDirection(insect);
                PlaceStickInsect(insect);
                _raidDirty = true;
                return;
            }
            int column = insect.Column;
            insect.X += insect.Direction * speed;
            PlaceStickInsect(insect);
            if (insect.Column != column)
                _raidDirty = true;
            RectInt area = _grid.Active;
            float half = RaidSettings.StickInsectSize.x * 0.5f;
            if (insect.X - half < area.xMax && insect.X + half > area.xMin)
                return;
            // Saiu inteiro da área: vai embora (quem ainda estava em cima já caiu ao passar da borda).
            DropStickInsectRiders(insect);
            StickInsect = null;
            StickInsectsEscaped++;
            Emit(SfxId.Escape); // saiu da área: sem célula, ouvido em todo o mapa
            _clawDamage.Clear();
            _raidDirty = true;
        }

        /// <summary>Bichos-pau que foram embora vivos depois de a rainha morrer (não vai para o save).</summary>
        public int StickInsectsEscaped { get; private set; }

        /// <summary>Restaura a fuga do bicho-pau de um save (versão 50; chame depois de <see cref="RestoreStickInsectSiege"/>).</summary>
        public void RestoreStickInsectRetreat(bool fleeing)
        {
            if (fleeing && StickInsect != null)
                BeginStickInsectRetreat(StickInsect);
        }
    }
}
