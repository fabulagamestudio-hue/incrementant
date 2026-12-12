using System.IO;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Menu;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.Upgrades;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Recado do menu principal para a partida: a escolha de jogar ou pular o tutorial e a dificuldade valem uma vez; a
    /// dificuldade vai no save (versão 56).
    /// </summary>
    public sealed class GameLaunchTests
    {
        [TearDown]
        public void ClearMessage()
        {
            GameLaunch.ConsumeFromMenu();
            GameLaunch.ConsumeContinue();
            GameLaunch.ConsumeTutorial();
            GameLaunch.ConsumeDifficulty();
        }

        [Test]
        public void NewGameWithTutorial_IsConsumedOnce()
        {
            GameLaunch.RequestNew(true);
            Assert.IsTrue(GameLaunch.ConsumeFromMenu());
            Assert.IsFalse(GameLaunch.ConsumeContinue());
            Assert.IsTrue(GameLaunch.ConsumeTutorial());
            Assert.IsFalse(GameLaunch.ConsumeTutorial());
        }

        [Test]
        public void SkipTutorial_DoesNotRequestTutorial()
        {
            GameLaunch.RequestNew(false);
            Assert.IsTrue(GameLaunch.ConsumeFromMenu());
            Assert.IsFalse(GameLaunch.ConsumeTutorial());
        }

        [Test]
        public void Continue_ClearsPendingTutorial()
        {
            GameLaunch.RequestNew(true);
            GameLaunch.RequestContinue();
            Assert.IsTrue(GameLaunch.ConsumeContinue());
            Assert.IsFalse(GameLaunch.ConsumeTutorial());
        }

        [Test]
        public void NewGameDifficulty_IsConsumedOnce()
        {
            GameLaunch.RequestNew(false, GameDifficulty.Hard);
            Assert.AreEqual(GameDifficulty.Hard, GameLaunch.ConsumeDifficulty());
            Assert.AreEqual(GameDifficulty.Normal, GameLaunch.ConsumeDifficulty(), "Depois de lida, volta para o Normal.");
        }

        [Test]
        public void NewGameWithoutDifficulty_IsNormal()
        {
            GameLaunch.RequestNew(true);
            Assert.AreEqual(GameDifficulty.Normal, GameLaunch.ConsumeDifficulty());
        }

        [Test]
        public void Continue_ClearsPendingDifficulty()
        {
            GameLaunch.RequestNew(false, GameDifficulty.Easy);
            GameLaunch.RequestContinue();
            Assert.AreEqual(GameDifficulty.Normal, GameLaunch.ConsumeDifficulty(), "Continuar usa a dificuldade do save.");
        }

        [TestCase(GameDifficulty.Apprentice)]
        [TestCase(GameDifficulty.Easy)]
        [TestCase(GameDifficulty.Normal)]
        [TestCase(GameDifficulty.Hard)]
        public void Save_KeepsDifficulty(GameDifficulty difficulty)
        {
            var saved = new GameSnapshot { GridWidth = 4, GridHeight = 4, Active = new RectInt(0, 0, 0, 0), Difficulty = (byte)difficulty };
            using var stream = new MemoryStream();
            saved.Write(stream);
            stream.Position = 0;
            Assert.AreEqual((byte)difficulty, GameSnapshot.Read(stream).Difficulty);
        }

        [Test]
        public void NormalDifficulty_ChangesNothing()
        {
            Assert.AreEqual(1f, GameDifficulty.Normal.ThreatInterval());
            Assert.AreEqual(1f, GameDifficulty.Normal.TermiteCount());
            Assert.AreEqual(1f, GameDifficulty.Normal.ProductionTime());
        }

        [Test]
        public void EasyAndHard_FollowTheDeveloperPremise()
        {
            // REQ-185: Fácil = ataques 50% mais espaçados, metade dos cupins, produção 50% mais rápida; Difícil = o dobro.
            Assert.AreEqual(1.5f, GameDifficulty.Easy.ThreatInterval(), 1e-5f);
            Assert.AreEqual(0.5f, GameDifficulty.Easy.TermiteCount(), 1e-5f);
            Assert.AreEqual(1f / 1.5f, GameDifficulty.Easy.ProductionTime(), 1e-5f);
            Assert.AreEqual(0.5f, GameDifficulty.Hard.ThreatInterval(), 1e-5f);
            Assert.AreEqual(2f, GameDifficulty.Hard.TermiteCount(), 1e-5f);
            Assert.AreEqual(1.5f, GameDifficulty.Hard.ProductionTime(), 1e-5f);
        }

        [Test]
        public void Apprentice_HasNoThreats_AndKeepsNormalYield()
        {
            Assert.IsFalse(GameDifficulty.Apprentice.HasThreats());
            Assert.IsTrue(GameDifficulty.Apprentice.Unrestricted());
            Assert.IsTrue(GameDifficulty.Easy.HasThreats());
            Assert.IsFalse(GameDifficulty.Normal.Unrestricted());
            Assert.AreEqual(1, GameDifficulty.Apprentice.ConversionYield());
        }

        [Test]
        public void Apprentice_OpensEveryImplementedQueenNode()
        {
            var tree = new QueenTree();
            int blocked = 0;
            foreach (QueenNode node in System.Enum.GetValues(typeof(QueenNode)))
                if (tree.Check(node) is BuyBlock.NeedsFirstRaid or BuyBlock.MissingRequirement)
                    blocked++;
            Assert.Greater(blocked, 0, "Sem restrição nenhuma, o teste não prova nada.");
            tree.Unrestricted = true;
            foreach (QueenNode node in System.Enum.GetValues(typeof(QueenNode)))
            {
                BuyBlock block = tree.Check(node);
                Assert.IsTrue(block is BuyBlock.None or BuyBlock.Owned or BuyBlock.NotAvailableYet, $"{node}: {block}");
            }
        }

        [Test]
        public void Apprentice_BoardIgnoresTierConditionAndRequirements()
        {
            var board = new UpgradeBoard();
            board.Refresh(new QueenTree { Unrestricted = true }, 0, 0);
            Assert.IsTrue(board.TierOpen(99));
            Assert.IsTrue(board.ConditionMet(UpgradeCondition.FiftyAdults));
            foreach (UpgradeDef def in UpgradeCatalog.All)
                Assert.IsTrue(board.Unlockable(def), def.Id);
        }

        [Test]
        public void Apprentice_StartsWithEveryUpgradeBought_AndTheNormalBalance()
        {
            AntColony colony = FarmTests.MakeColony(FarmTests.MakeWorld());
            int nutrients = colony.Nutrients;
            colony.Difficulty = GameDifficulty.Apprentice;

            Assert.AreEqual(nutrients, colony.Nutrients, "Nada é debitado, e o saldo não é mais reposto.");
            AssertAllBought(colony);
            // Save do Aprendiz anterior à regra (nada comprado): carregar completa as compras.
            colony.Tree.Restore(0);
            colony.RestoreGalleries(new string[0], new int[0]);
            AssertAllBought(colony);
            colony.RestoreNutrients(3, 3, 0);
            Assert.AreEqual(3, colony.Nutrients);
        }

        [Test]
        public void Apprentice_ProducesInstantly_OnlyInApprentice()
        {
            Assert.Less(GameDifficulty.Apprentice.ProductionTime() * 3600f, 0.1f, "Uma hora de produção cabe num passo.");
            Assert.Less(GameDifficulty.Apprentice.WorkshopTime() * 3600f, 0.1f);
            Assert.Greater(GameDifficulty.Apprentice.ProductionTime(), 0f, "Sem divisão por zero nas barras.");
            foreach (GameDifficulty d in new[] { GameDifficulty.Normal, GameDifficulty.Hard })
                Assert.AreEqual(1f, d.WorkshopTime(), d.ToString());
            Assert.AreEqual(1f / 1.5f, GameDifficulty.Easy.WorkshopTime(), 1e-6f, "Fácil: oficinas e orvalho 50% mais rápidos.");
            Assert.AreEqual(1f, GameDifficulty.Normal.ProductionTime());
        }

        [Test]
        public void Normal_StartsWithNothingBought()
        {
            AntColony colony = FarmTests.MakeColony(FarmTests.MakeWorld());
            colony.Difficulty = GameDifficulty.Normal;
            foreach (UpgradeDef def in UpgradeCatalog.All)
                if (!def.Initial && !def.QueenNode.HasValue)
                    Assert.AreEqual(0, colony.Galleries.Level(def.Id), def.Id);
        }

        static void AssertAllBought(AntColony colony)
        {
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                if (!UpgradeBoard.HasSystem(def) || def.Initial)
                    continue;
                if (def.QueenNode.HasValue)
                    Assert.IsTrue(colony.Tree.Owns(def.QueenNode.Value), def.Id);
                else
                    Assert.AreEqual(def.Kind == UpgradeKind.Gallery && def.Capped ? def.Cap : 1, colony.Galleries.Level(def.Id), def.Id);
            }
        }

        [Test]
        public void Save_KeepsEveryGalleryOfTheApprentice()
        {
            // O Aprendiz compra todo o catálogo (589 nós em 2026-12-11): o save tem de voltar com todos os níveis.
            int count = UpgradeCatalog.All.Count;
            var ids = new string[count];
            var levels = new int[count];
            for (int i = 0; i < count; i++)
            {
                ids[i] = UpgradeCatalog.All[i].Id;
                levels[i] = 1;
            }
            var saved = new GameSnapshot { GridWidth = 4, GridHeight = 4, Active = new RectInt(0, 0, 0, 0),
                Difficulty = (byte)GameDifficulty.Apprentice, GalleryIds = ids, GalleryLevels = levels };
            using var stream = new MemoryStream();
            saved.Write(stream);
            stream.Position = 0;
            GameSnapshot loaded = GameSnapshot.Read(stream);
            Assert.AreEqual(count, loaded.GalleryIds.Length);
        }

        [Test]
        public void Save_RejectsUnknownDifficulty()
        {
            var saved = new GameSnapshot { GridWidth = 4, GridHeight = 4, Active = new RectInt(0, 0, 0, 0), Difficulty = (byte)GameDifficultyScales.Last + 1 };
            using var stream = new MemoryStream();
            saved.Write(stream);
            stream.Position = 0;
            Assert.Catch(() => GameSnapshot.Read(stream));
        }
    }
}
