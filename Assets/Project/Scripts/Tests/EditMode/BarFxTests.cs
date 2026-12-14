using Fabula.Incrementant.AntFarm;
using NUnit.Framework;

namespace Fabula.Incrementant.Tests
{
    /// <summary>Estado das animações das barras do mundo (REQ-203): conclusão, faísca, trava e golpe no HP.</summary>
    public class BarFxTests
    {
        const float Dt = 1f / 60f;

        [Test]
        public void CycleRestartingFromFullCountsAsCompletion()
        {
            var fx = new BarFx(BarFx.Shape.Bar);
            fx.Track(0.95f, false, 0f, Dt, true);
            float drawn = fx.Track(0.05f, false, 1f, Dt, true);
            Assert.That(fx.Completing(1.1f, true, true), Is.True);
            Assert.That(drawn, Is.EqualTo(1f), "durante o brilho a barra aparece cheia");
            Assert.That(fx.Completing(1f + BarFx.SweepSeconds + 0.01f, true, true), Is.False);
        }

        [Test]
        public void RestartFromLowProgressIsNotCompletion()
        {
            var fx = new BarFx(BarFx.Shape.Bar);
            fx.Track(0.6f, false, 0f, Dt, true);
            fx.Track(0.0f, false, 1f, Dt, true);
            Assert.That(fx.Completing(1.05f, true, true), Is.False);
        }

        [Test]
        public void CompletionNeedsEffectsOn()
        {
            var fx = new BarFx(BarFx.Shape.Bar);
            fx.Track(0.95f, false, 0f, Dt, false);
            float drawn = fx.Track(0.05f, false, 1f, Dt, false);
            Assert.That(drawn, Is.EqualTo(0.05f));
            Assert.That(fx.Completing(1.05f, false, false), Is.False);
        }

        [Test]
        public void RisingProgressLightsTheSparkAndSmoothsTheFill()
        {
            var fx = new BarFx(BarFx.Shape.Bar);
            fx.Track(0.2f, false, 0f, Dt, true);
            float drawn = fx.Track(0.4f, false, 0.5f, Dt, true);
            Assert.That(fx.SparkUntil, Is.GreaterThan(0.5f));
            Assert.That(drawn, Is.GreaterThan(0.2f).And.LessThan(0.4f), "o enchimento alcança o real aos poucos");
            Assert.That(fx.Track(0.4f, false, 0.6f, Dt, false), Is.EqualTo(0.4f), "sem efeitos, mostra o real");
        }

        [Test]
        public void BlockingShakesOnceThenStops()
        {
            var fx = new BarFx(BarFx.Shape.Bar);
            fx.Track(1f, false, 0f, Dt, true);
            fx.Track(1f, true, 1f, Dt, true);
            Assert.That(fx.ShakePixels(1.01f), Is.Not.Zero);
            Assert.That(fx.ShakePixels(1.5f), Is.Zero);
            fx.Track(1f, true, 2f, Dt, true);
            Assert.That(fx.ShakePixels(2.01f), Is.Zero, "continuar travada não treme de novo");
        }

        [Test]
        public void BreathStaysBetweenMinimumAndOpaque()
        {
            var fx = new BarFx(BarFx.Shape.Bar);
            for (float t = 0f; t < 3f; t += 0.05f)
            {
                float a = fx.BreathAlpha(t, true);
                Assert.That(a, Is.InRange(0.44f, 1f));
            }
        }

        [Test]
        public void HealthHitFlashesAndHoldsTheLostPiece()
        {
            var fx = new BarFx(BarFx.Shape.Health);
            fx.TrackHealth(0.8f, 0f, Dt, true, false);
            Assert.That(fx.FlashUntil, Is.GreaterThan(0f), "primeira aparição de um bloco inteiro é golpe");
            Assert.That(fx.Lag, Is.EqualTo(1f));
            fx.TrackHealth(0.8f, 0.2f, Dt, true, false);
            Assert.That(fx.Lag, Is.EqualTo(1f), "o pedaço perdido espera antes de esvaziar");
            for (float t = 0.4f; t < 2f; t += Dt)
                fx.TrackHealth(0.8f, t, Dt, true, false);
            Assert.That(fx.Lag, Is.EqualTo(0.8f).Within(1e-4f));
        }

        [Test]
        public void ContinuousHitsDoNotKeepTheBarWhite()
        {
            var fx = new BarFx(BarFx.Shape.Health);
            fx.TrackHealth(1f, 0f, Dt, true, true);
            float health = 1f, now = 0f;
            int flashFrames = 0, frames = 0;
            for (; now < 2f; now += Dt)
            {
                health -= 0.2f * Dt; // um golpe por quadro, como na escavação
                fx.TrackHealth(health, now, Dt, true, false);
                frames++;
                if (now < fx.FlashUntil)
                    flashFrames++;
            }
            Assert.That(flashFrames, Is.LessThan(frames / 2), "o clarão não cobre a barra o tempo todo");
            Assert.That(fx.Lag - health, Is.LessThan(0.1f), "o pedaço perdido acompanha o HP que desce");
        }

        [Test]
        public void FreshHealthBarIsNotAHit()
        {
            var fx = new BarFx(BarFx.Shape.Health);
            fx.TrackHealth(0.5f, 3f, Dt, true, true);
            Assert.That(fx.FlashUntil, Is.LessThan(3f));
            Assert.That(fx.Lag, Is.EqualTo(0.5f));
        }
    }
}
