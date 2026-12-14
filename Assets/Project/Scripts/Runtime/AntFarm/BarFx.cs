using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Estado de animação de uma barra do mundo (REQ-203), ligado ao elemento e não ao objeto desenhado: enchimento suave,
    /// faísca na ponta enquanto o progresso sobe, brilho ao completar (o ciclo recomeçou ou a barra sumiu cheia), tremidinha e
    /// respiração ao travar (cinza) e, no HP, clarão e pedaço perdido claro que esvazia depois. Só reage ao progresso que a
    /// simulação já produziu. Tempo real: os efeitos leem bem mesmo a 8x. Valores provisórios até o playtest.
    /// </summary>
    public sealed class BarFx
    {
        public enum Shape { Bar, Drop, Health }

        /// <summary>Progresso a partir do qual sumir ou recomeçar conta como conclusão.</summary>
        public const float CompleteThreshold = 0.8f;
        const float SmoothSeconds = 0.2f; // alisa os degraus entre passos da simulação
        const float SparkHoldSeconds = 0.6f; // cobre o intervalo entre passos da simulação (o progresso sobe em degraus)
        public const float SweepSeconds = 0.35f;
        public const float ReducedSweepSeconds = 0.2f;
        const float ShakeSeconds = 0.2f;
        const float BreathPeriod = 1.2f, ReducedBreathPeriod = 1.8f, BreathMinAlpha = 0.45f;
        const float HitFlashSeconds = 0.1f, LagDelaySeconds = 0.3f, LagSpeed = 1.5f;
        // Sob golpes seguidos (escavação, várias formigas no mesmo alvo), o clarão só volta depois desta folga e o pedaço perdido
        // não reinicia a espera: sem isso a barra ficava branca o tempo todo.
        public const float HitFlashGapSeconds = 0.25f;

        public long Key { get; private set; }
        public Shape Kind { get; private set; }
        /// <summary>Último progresso (ou HP) real recebido.</summary>
        public float Last { get; private set; }
        /// <summary>Progresso desenhado (segue o real com suavização).</summary>
        public float Shown { get; private set; }
        /// <summary>HP: até onde vai o pedaço perdido claro.</summary>
        public float Lag { get; private set; }
        public bool Blocked { get; private set; }
        public float CompleteAt { get; private set; } = float.NegativeInfinity;
        public float SparkUntil { get; private set; } = float.NegativeInfinity;
        public float FlashUntil { get; private set; } = float.NegativeInfinity;
        float _blockedAt = float.NegativeInfinity, _lagHoldUntil;
        bool _started;

        // Usados pela ProgressBarsView: quadro em que foi pedida e a última aparição, para desenhar o brilho depois de sumir.
        internal int SeenFrame;
        internal bool Ghost;
        internal Vector3 Center;
        internal float Width;
        internal ProgressBarArt.Fill Fill;
        internal float Phase;

        public BarFx(Shape kind) => Reset(0, kind);

        public void Reset(long key, Shape kind)
        {
            Key = key;
            Kind = kind;
            _started = false;
            Last = Shown = Lag = 1f;
            Blocked = false;
            CompleteAt = SparkUntil = FlashUntil = _blockedAt = float.NegativeInfinity;
            _lagHoldUntil = 0f;
            Ghost = false;
            SeenFrame = -1;
            // Fase própria por elemento: piscadas e respirações não andam em sincronia.
            Phase = (uint)(key * 2654435761L) % 1000 / 1000f;
        }

        /// <summary>Esquece o histórico (a barra some sem ter completado, ou reaparece depois de um tempo escondida).</summary>
        public void Forget() => Reset(Key, Kind);

        /// <summary>Barra e gota: recebe o progresso real e devolve o que desenhar (cheio durante o brilho de conclusão).</summary>
        public float Track(float progress, bool blocked, float now, float deltaTime, bool motion)
        {
            if (!_started)
            {
                _started = true;
                Last = Shown = progress;
                Blocked = blocked;
                return progress;
            }
            if (Last >= CompleteThreshold && progress < Last - 0.5f)
                CompleteAt = now; // o ciclo fechou e recomeçou (cria que muda de fase, postura da rainha)
            else if (progress > Last + 1e-5f)
                SparkUntil = now + SparkHoldSeconds;
            if (blocked && !Blocked)
                _blockedAt = now;
            Blocked = blocked;
            Last = progress;
            if (!motion || progress < Shown)
                Shown = progress;
            else
                Shown += (progress - Shown) * (1f - Mathf.Exp(-deltaTime / SmoothSeconds));
            return Completing(now, motion, true) ? 1f : Shown;
        }

        /// <summary>HP: registra o valor; uma queda acende o clarão e segura o pedaço perdido.</summary>
        /// <param name="fresh">Primeira vez que a barra é vista depois de um tempo escondida: o HP atual não é golpe.</param>
        public void TrackHealth(float health, float now, float deltaTime, bool motion, bool fresh)
        {
            if (!_started)
            {
                _started = true;
                Last = Lag = fresh ? health : 1f; // sem histórico, o bloco estava inteiro
            }
            if (health < Last - 1e-4f)
            {
                if (Lag <= Last + 1e-4f)
                    _lagHoldUntil = now + LagDelaySeconds; // golpe com o pedaço anterior já esvaziado: espera de novo
                Lag = Mathf.Max(Lag, Last);
                if (now >= FlashUntil + HitFlashGapSeconds)
                    FlashUntil = now + HitFlashSeconds;
            }
            Last = health;
            if (!motion || Lag < health)
                Lag = health;
            else if (now >= _lagHoldUntil)
                Lag = Mathf.MoveTowards(Lag, health, LagSpeed * deltaTime);
        }

        /// <summary>Marca a conclusão de uma barra que sumiu cheia (o brilho é desenhado sem ela).</summary>
        internal void StartGhost(float now)
        {
            Ghost = true;
            CompleteAt = now;
        }

        public static float SweepDuration(bool strong) => strong ? SweepSeconds : ReducedSweepSeconds;

        public bool Completing(float now, bool motion, bool strong) => motion && now - CompleteAt < SweepDuration(strong);

        /// <summary>0 a 1 dentro do brilho de conclusão.</summary>
        public float CompleteT(float now, bool strong) => Mathf.Clamp01((now - CompleteAt) / SweepDuration(strong));

        /// <summary>Deslocamento horizontal, em pixels, da tremidinha ao travar: duas idas e voltas de 1 px.</summary>
        public int ShakePixels(float now)
        {
            float t = (now - _blockedAt) / ShakeSeconds;
            if (t < 0f || t >= 1f)
                return 0;
            return t < 0.25f || (t >= 0.5f && t < 0.75f) ? 1 : -1;
        }

        /// <summary>Alfa do enchimento cinza que respira enquanto a barra está travada.</summary>
        public float BreathAlpha(float now, bool strong)
        {
            float period = strong ? BreathPeriod : ReducedBreathPeriod;
            float wave = 0.5f + 0.5f * Mathf.Cos((now / period + Phase) * 2f * Mathf.PI);
            return Mathf.Lerp(BreathMinAlpha, 1f, wave);
        }
    }
}
