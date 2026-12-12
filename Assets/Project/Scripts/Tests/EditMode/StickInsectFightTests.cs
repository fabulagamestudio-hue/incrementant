using System.Linq;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>Combate no corpo do bicho-pau (REQ-132, documento 52). Mundo de <see cref="StickInsectTests.MakeWorld"/>: piso em y = 20 até x 59.</summary>
    public sealed class StickInsectFightTests
    {
        const float Dt = StickInsectTests.Dt;

        static void Tick(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }

        /// <summary>Bicho-pau em <paramref name="x"/>, andando (rumo ao ponto de onde cava, à direita), já provocado.</summary>
        static StickInsect PlaceInsect(AntColony colony, float x = 30f, float health = 600f)
        {
            colony.RestoreStickInsect(true, x, 1, health, 600f);
            return colony.StickInsect;
        }

        /// <summary>Formiga já em cima, parada em <paramref name="part"/> mordendo (muitas mordidas pela frente).</summary>
        static Ant Rider(AntColony colony, StickInsectPart part, float t = 0.5f)
        {
            Ant ant = colony.SpawnAt(AntRole.Worker, 30, 21);
            ant.State = AntState.Fighting;
            ant.OnStickInsect = true;
            ant.BodyPart = part;
            ant.BodyT = t;
            ant.BodyGoalPart = part;
            ant.BodyGoalT = t;
            ant.BodyBites = 1000;
            return ant;
        }

        [Test]
        public void AntsOnTheSurface_GoToTheFeet_ClimbAndBite()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            for (int x = 10; x < 50; x += 4)
                colony.SpawnAt(AntRole.Worker, x, 21);
            StickInsect insect = PlaceInsect(colony);

            Tick(colony, 6f);
            Assert.Greater(colony.CountStickInsectRiders(), 3, "Sobem pelas patas, sem limite.");
            Assert.Less(insect.Health, 600f, "Mordem como nos cupins.");
            Assert.IsTrue(colony.Ants.Where(a => a.OnStickInsect).All(a => a.State == AntState.Fighting));
        }

        /// <summary>
        /// Cupim no chão e bicho-pau no cerco ao mesmo tempo (relato do desenvolvedor em 2026-12-09): as operárias, que não caçam
        /// cupim, ficavam presas entre luta e ociosa sem agir. Agora vão ao bicho-pau pelo campo próprio.
        /// </summary>
        [Test]
        public void WithTermitesOnTheGround_NonHunters_StillGoToTheStickInsect()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            for (int x = 10; x < 50; x += 4)
                colony.SpawnAt(AntRole.Worker, x, 21);
            StickInsect insect = PlaceInsect(colony);
            colony.SpawnTermite(100, 26); // na superfície, longe de todas

            Tick(colony, 6f);
            Assert.Greater(colony.LiveTermites, 0, "O cupim segue no chão durante o teste.");
            Assert.Greater(colony.CountStickInsectRiders(), 3, "As operárias sobem no bicho-pau mesmo com cupim no chão.");
            Assert.Less(insect.Health, 600f);
        }

        [Test]
        public void Spitters_StayOnTheGround_AndSpitAtTheBody()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            Ant spitter = colony.SpawnAt(AntRole.Spitter, 30, 21);
            colony.SpawnAt(AntRole.Spitter, 34, 21);
            PlaceInsect(colony);

            bool spat = false;
            for (float t = 0f; t < 4f; t += Dt)
            {
                colony.Tick(Dt);
                spat |= colony.Spits.Any(s => s.Target == null);
                Assert.IsFalse(colony.Ants.Any(a => a.Role == AntRole.Spitter && a.OnStickInsect), "A cuspideira não sobe.");
            }
            Assert.IsTrue(spat, "Cospe no corpo.");
            Assert.IsTrue(colony.Ants.Contains(spitter));
        }

        [Test]
        public void TheStrike_KillsTheAntsOnTheClaw_NotTheOthers()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            StickInsectStrikeTests.SiegeNow(colony, holdStrikes: true);
            Ant onClaw = Rider(colony, StickInsectPart.Claw);
            Ant onBody = Rider(colony, StickInsectPart.Body);
            Ant onFarClaw = Rider(colony, StickInsectPart.FrontFar);

            // Garras golpeando longe das três (o céu sobre o piso): a primeira é a de cá.
            colony.RestoreStickInsectStrike(0.01f, new RectInt(5, 36, 3, 4), null, null);
            colony.Tick(Dt);

            Assert.IsFalse(colony.Ants.Contains(onClaw), "Na pata da garra que golpeou, morre.");
            Assert.IsTrue(colony.Ants.Contains(onBody));
            Assert.IsTrue(colony.Ants.Contains(onFarClaw), "A garra de lá não golpeou.");
            Assert.AreEqual(1, colony.StickInsectRiderKills);
            Assert.AreEqual(1, colony.StickInsectKills);

            colony.RestoreStickInsectStrike(0.01f, new RectInt(5, 36, 3, 4), null, null);
            colony.Tick(Dt);
            Assert.IsFalse(colony.Ants.Contains(onFarClaw), "No golpe seguinte, a garra de lá.");
            Assert.IsTrue(colony.Ants.Contains(onBody));
        }

        [Test]
        public void Riders_AreNotPickedAsTargets_NorKilledByTheAreaBelowThem()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            StickInsectStrikeTests.SiegeNow(colony, holdStrikes: true);
            Ant rider = Rider(colony, StickInsectPart.Body);
            // A área cobre a célula de onde ela subiu (30, 21): ela está em cima do corpo, não ali.
            colony.RestoreStickInsectStrike(0.01f, new RectInt(29, 19, 3, 4), null, null);
            colony.Tick(Dt);
            Assert.IsTrue(colony.Ants.Contains(rider));
            Assert.IsTrue(rider.OnStickInsect);
        }

        [Test]
        public void KillingIt_DropsTheRiders_AndClearsTheWallDamage()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            PlaceInsect(colony, health: 0.5f);
            Assert.IsTrue(grid.SetFortify(5, 10, Fortification.GoldBar));
            colony.RestoreStickInsectStrike(1000f, default, new[] { grid.ToIndex(5, 10) }, new byte[] { 2 });
            Ant rider = Rider(colony, StickInsectPart.Body);

            Tick(colony, 1f);
            Assert.IsNull(colony.StickInsect, "A vida chegou a zero.");
            Assert.AreEqual(1, colony.StickInsectsKilled);
            Assert.AreEqual(0, colony.GetClawDamage(5, 10));
            Assert.IsFalse(rider.OnStickInsect, "Quem estava em cima cai.");
            Assert.IsTrue(AntNavigation.IsWalkable(grid, rider.X, rider.Y), $"Caiu numa célula caminhável ({rider.X}, {rider.Y}).");
            Assert.AreEqual(0, colony.RaidsSurvived, "Não conta como ataque repelido.");
        }

        [Test]
        public void InTheSiege_AntsInTheTunnel_ClimbOntoTheBody()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            StickInsect insect = StickInsectTests.SiegeAndDescend(colony, 6f); // túnel de 6 × 6: em 8 s já chegava à rainha
            Vector2 neck = StickInsectBody.WorldPoint(insect, StickInsectPart.Body, 0.93f);
            int x = Mathf.FloorToInt(neck.x), y = Mathf.FloorToInt(neck.y);
            Assert.Less(y, grid.GetSurfaceY(x), "O pescoço já está no túnel.");
            Assert.AreEqual(CellMaterial.Empty, grid.Get(x, y));
            Assert.IsFalse(StickInsectBody.Stands(insect, StickInsectPart.MidNear), "As patas que entraram no túnel não pisam.");
            colony.RestoreStickInsectStrike(1000f, insect.ClawArea, null, null);
            Ant ant = colony.SpawnAt(AntRole.Worker, x, y);

            Tick(colony, 1f);
            Assert.IsTrue(colony.Ants.Contains(ant));
            Assert.IsTrue(ant.OnStickInsect, "Sobe pelo corpo dentro do túnel.");
        }

        [Test]
        public void TheFinger_HurtsTheStickInsect_LikeATermite_OnlyWithinReach()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            StickInsect insect = PlaceInsect(colony);
            float before = insect.Health;

            Vector2 body = StickInsectBody.WorldPoint(insect, StickInsectPart.Body, 0.5f);
            Assert.IsTrue(colony.HitStickInsectAt(Mathf.FloorToInt(body.x), Mathf.FloorToInt(body.y)), "Clique no corpo acerta.");
            Assert.AreEqual(before - colony.RaidSettings.FingerDamage, insect.Health, 1e-4f, "Mesmo dano do dedo nos cupins.");

            Vector2 foot = StickInsectBody.WorldPoint(insect, StickInsectPart.RearNear, 0f);
            Assert.IsTrue(colony.HitStickInsectAt(Mathf.FloorToInt(foot.x), Mathf.FloorToInt(foot.y) + colony.RaidSettings.FingerReach),
                          "Clique perto de uma pata, dentro do alcance, acerta.");

            float health = insect.Health;
            Assert.IsFalse(colony.HitStickInsectAt(Mathf.FloorToInt(body.x), Mathf.FloorToInt(body.y) + 10), "Longe do corpo, não acerta.");
            Assert.AreEqual(health, insect.Health, 1e-4f);
        }

        [Test]
        public void TheStrongFinger_AlsoHurtsTheStickInsectMore()
        {
            PixelGrid grid = StickInsectTests.MakeWorld();
            AntColony colony = StickInsectTests.MakeColony(grid);
            colony.RestoreGalleries(new[] { "DDN1", "DDN2" }, new[] { 2, 2 });
            StickInsect insect = PlaceInsect(colony);
            float before = insect.Health;
            Vector2 body = StickInsectBody.WorldPoint(insect, StickInsectPart.Body, 0.5f);
            Assert.IsTrue(colony.HitStickInsectAt(Mathf.FloorToInt(body.x), Mathf.FloorToInt(body.y)));
            // Dedo forte em 4 níveis: +80%.
            Assert.AreEqual(colony.RaidSettings.FingerDamage * 1.8f, before - insect.Health, 1e-3f);
        }
    }
}
