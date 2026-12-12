using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Upgrades;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>Tabela, fórmulas e layout das melhorias do documento 39 (valores da planilha aprovada em 2026-10-19).</summary>
    [Ignore("REQ-079 (documento 49): usa um nó do catálogo antigo, apagado na branch experimento/arvore-habilidades")]
    public sealed class UpgradeCatalogTests
    {
        /// <summary>Galerias que desceram para o nível 1 como primeiros passos (REQ-077, documento 47).</summary>
        static readonly HashSet<string> FirstSteps = new HashSet<string> { "O+1", "O+3", "T+2", "Q+1", "C+2" };

        [Test]
        public void TheCatalogHasTheNodesOfTheDocument()
        {
            int chambers = 0, galleries = 0;
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                if (def.Kind == UpgradeKind.Chamber)
                    chambers++;
                else
                    galleries++;
            }
            // 65 do documento 39 + R2 (pedido do desenvolvedor em 2026-10-20, KI-045) + K0 e W0 (classes de 2026-10-21) + a
            // fazenda de pulgões (A0, A1), os depósitos de areia (D6) e de cogumelos (D7) e a fazendeira (Z0, Z1), de 2026-10-22.
            Assert.AreEqual(79, chambers); // + V0, V1, Y0, Y1, Y2 (minérios e forja, 2026-10-23)
            // 38 do documento 39 + as 6 de área pintável e a de salas extras (KI-043) + A+1, A+2, A+3 e Z+1 (2026-10-22).
            Assert.AreEqual(55, galleries); // + V+1, Y+1, Y+2, O+4, E+4, S+5
        }

        [Test]
        public void EveryQueenNodeHasACatalogNodeWithTheSameCost()
        {
            foreach (QueenNodeDef queen in QueenTree.All)
            {
                UpgradeDef def = UpgradeCatalog.Of(queen.Node);
                Assert.AreEqual(UpgradeTab.Queen, def.Tab, queen.Id);
                Assert.AreEqual(queen.Cost, def.BaseCost, queen.Id);
                Assert.AreEqual(queen.Node, def.QueenNode, queen.Id);
            }
        }

        [Test]
        public void RequirementsExistPointToGalleriesWhenTheyAskALevelAndHaveNoCycle()
        {
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                foreach (UpgradeRequirement r in def.Requires)
                {
                    UpgradeDef target = UpgradeCatalog.Find(r.Id);
                    Assert.IsNotNull(target, $"{def.Id} exige {r.Id}, que não existe");
                    Assert.AreNotEqual(def.Id, r.Id);
                    if (r.Level > 0)
                    {
                        Assert.AreEqual(UpgradeKind.Gallery, target.Kind, $"{def.Id} pede nível de {r.Id}");
                        Assert.IsTrue(!target.Capped || r.Level <= target.Cap, $"{def.Id} pede {r} acima do teto");
                    }
                }
            }
            var state = new Dictionary<string, int>(); // 0 = não visto, 1 = no caminho, 2 = pronto
            foreach (UpgradeDef def in UpgradeCatalog.All)
                AssertAcyclic(def, state);
        }

        static void AssertAcyclic(UpgradeDef def, Dictionary<string, int> state)
        {
            state.TryGetValue(def.Id, out int mark);
            if (mark == 2)
                return;
            Assert.AreNotEqual(1, mark, $"Ciclo de requisitos passando por {def.Id}");
            state[def.Id] = 1;
            foreach (UpgradeRequirement r in def.Requires)
                AssertAcyclic(UpgradeCatalog.Get(r.Id), state);
            state[def.Id] = 2;
        }

        [Test]
        public void DeepNewChambersHaveACrossOrLevelRequirement()
        {
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                // Regra do documento 39 para as câmaras novas; as das seções 17 a 28 mantêm os requisitos do design revisado
                // e as galerias ficam presas à câmara de que dependem.
                if (def.Ring < 3 || !def.IsNew || def.Kind != UpgradeKind.Chamber)
                    continue;
                bool spread = false;
                foreach (UpgradeRequirement r in def.Requires)
                    spread |= r.Level > 0 || UpgradeCatalog.Get(r.Id).Tab != def.Tab;
                spread |= def.Condition != UpgradeCondition.None;
                Assert.IsTrue(spread, $"{def.Id} (anel {def.Ring}) só depende do próprio ramo");
            }
        }

        [Test]
        public void GalleryCapsFollowTheirType()
        {
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                if (def.Kind != UpgradeKind.Gallery)
                    continue;
                Assert.AreEqual(def.Type == GalleryType.Physical, def.Capped, def.Id);
                if (def.Capped && !def.Additive && def.PerLevel < 0)
                    Assert.LessOrEqual(-def.PerLevel * def.Cap, 0.5f + 1e-4f, $"{def.Id} reduz mais de 50%");
            }
        }

        [TestCase("H+1", 1, 60)]
        [TestCase("H+1", 10, 894)]
        [TestCase("C+1", 10, 141)]
        [TestCase("C+1", 25, 1145)]
        [TestCase("C+3", 2, 203)]
        [TestCase("S+1", 10, 1197)]
        public void LevelCostsMatchTheSpreadsheet(string id, int level, int cost)
        {
            Assert.AreEqual(cost, UpgradeCatalog.BaseLevelCost(UpgradeCatalog.Get(id), level));
        }

        [Test]
        public void CappedGalleriesStopAtTheCap()
        {
            UpgradeDef def = UpgradeCatalog.Get("O+2");
            Assert.AreEqual(0, UpgradeCatalog.LevelCost(def, 11));
            long total = UpgradeCatalog.CostOfLevels(def, 0, 50, out int bought);
            Assert.AreEqual(10, bought);
            long baseTotal = 0;
            for (int n = 1; n <= 10; n++)
                baseTotal += UpgradeCatalog.BaseLevelCost(def, n);
            Assert.AreEqual(8189, baseTotal); // planilha: custo total até o teto
            long gameTotal = 0;
            for (int n = 1; n <= 10; n++)
                gameTotal += UpgradeCatalog.LevelCost(def, n);
            Assert.AreEqual(gameTotal, total, "O total no jogo usa o custo escalado e o crescimento do documento 47.");
            Assert.Less(total, baseTotal, "O jogo fica abaixo da planilha (REQ-077).");
            Assert.AreEqual(2f, UpgradeCatalog.ValueAt(def, 10), 1e-3f);
        }

        [Test]
        public void MaxAffordableNeverOverspends()
        {
            UpgradeDef def = UpgradeCatalog.Get("C+1");
            long budget = UpgradeCatalog.LevelCost(def, 1) + UpgradeCatalog.LevelCost(def, 2) + UpgradeCatalog.LevelCost(def, 3) +
                          UpgradeCatalog.LevelCost(def, 4);
            long spent = UpgradeCatalog.MaxAffordable(def, 0, budget, out int bought);
            Assert.AreEqual(4, bought);
            Assert.AreEqual(budget, spent);
            Assert.Greater(spent + UpgradeCatalog.LevelCost(def, bought + 1), budget);
        }

        [Test]
        public void EconomyMilestonesMultiplyTheBonus()
        {
            UpgradeDef def = UpgradeCatalog.Get("C+1");
            Assert.AreEqual(1f + 0.08f * 9f, UpgradeCatalog.ValueAt(def, 9), 1e-4f);
            Assert.AreEqual(1f + 0.08f * 10f * 1.5f, UpgradeCatalog.ValueAt(def, 10), 1e-4f);
            Assert.AreEqual(5.5f, UpgradeCatalog.ValueAt(def, 25), 1e-4f);
            Assert.AreEqual(10, UpgradeCatalog.NextMilestone(def, 3));
            Assert.AreEqual(25, UpgradeCatalog.NextMilestone(def, 20));
            Assert.AreEqual(30, UpgradeCatalog.NextMilestone(def, 25));
            Assert.AreEqual(0, UpgradeCatalog.NextMilestone(UpgradeCatalog.Get("O+1"), 3));
        }

        [Test]
        public void DepthOpensTheTiers()
        {
            var tree = new QueenTree();
            var board = new UpgradeBoard();
            board.Refresh(tree, 0, 0);
            Assert.AreEqual(0, board.Depth);
            Assert.IsTrue(board.TierOpen(1));
            Assert.IsFalse(board.TierOpen(2));
            foreach (QueenNode node in new[] { QueenNode.Q1, QueenNode.O1, QueenNode.O2, QueenNode.L0, QueenNode.F0 })
                Assert.AreEqual(BuyBlock.None, tree.Grant(node));
            board.Refresh(tree, 0, 0);
            Assert.AreEqual(5, board.Depth);
            Assert.IsFalse(board.TierOpen(2), "Desde o REQ-077 o nível 2 abre com 40 compras.");
            board.SetLevelForPreview("H+1", 10); // completa: 10 níveis + 3
            board.SetLevelForPreview("C+1", 22); // sem teto: só os níveis
            board.Refresh(tree, 0, 0);
            Assert.AreEqual(40, board.Depth);
            Assert.IsTrue(board.TierOpen(2));
            Assert.IsFalse(board.TierOpen(3));
        }

        [Test]
        public void BoardFollowsTheQueenTreeAndTheFreeBrushes()
        {
            var tree = new QueenTree();
            var board = new UpgradeBoard();
            board.Refresh(tree, 0, 0);
            Assert.AreEqual(UpgradeStatus.Owned, board.Status(UpgradeCatalog.Get("C0")));
            Assert.AreEqual(UpgradeStatus.Owned, board.Status(UpgradeCatalog.Get("D4")));
            Assert.AreEqual(UpgradeStatus.Available, board.Status(UpgradeCatalog.Get("Q1")));
            Assert.AreEqual(UpgradeStatus.Locked, board.Status(UpgradeCatalog.Get("S0"))); // espera o primeiro ataque
            Assert.AreEqual(UpgradeStatus.Available, board.Status(UpgradeCatalog.Get("C1"))); // com sistema, requisito e nível 1 abertos
            Assert.AreEqual(UpgradeStatus.Locked, board.Status(UpgradeCatalog.Get("C2"))); // sem sistema
            Assert.IsTrue(UpgradeBoard.HasSystem(UpgradeCatalog.Get("Q1")));
            Assert.IsTrue(UpgradeBoard.HasSystem(UpgradeCatalog.Get("O3")));
            Assert.IsFalse(UpgradeBoard.HasSystem(UpgradeCatalog.Get("L2")));
            Assert.IsFalse(UpgradeBoard.HasSystem(UpgradeCatalog.Get("D+1")));
        }

        // ---------------------------------------------------------------- formigueiro em níveis (documento 46)

        [Test]
        public void EveryNodeHasAPlaceInTheAnthill()
        {
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                Assert.IsTrue(def.Placed, $"{def.Id} sem domínio e nível no formigueiro");
                Assert.Less(def.Tier, UpgradeCatalog.TierCount, $"{def.Id} abaixo do último nível");
                // A raiz é exatamente a câmara central das duas abas antigas.
                Assert.AreEqual(def.IsCenter, def.Domain == UpgradeDomain.Root, def.Id);
                if (def.Domain == UpgradeDomain.Root)
                    Assert.AreEqual(0, def.Tier, def.Id);
            }
        }

        [Test]
        public void TunnelsOnlyGoDown()
        {
            foreach (UpgradeDef def in UpgradeCatalog.All)
            foreach (UpgradeRequirement r in def.Requires)
            {
                UpgradeDef target = UpgradeCatalog.Get(r.Id);
                Assert.GreaterOrEqual(def.Tier, target.Tier, $"{def.Id} (nível {def.Tier}) fica acima do requisito {r.Id} (nível {target.Tier})");
            }
        }

        [Test]
        public void NodesNeverSitAboveTheHallOfTheirDomain()
        {
            foreach (UpgradeDef def in UpgradeCatalog.All)
                Assert.GreaterOrEqual(def.Tier, UpgradeCatalog.OriginTier(def.Domain), $"{def.Id} acima do salão de {def.Domain}");
        }

        [Test]
        public void EveryDomainIsOneColumn()
        {
            var seen = new HashSet<UpgradeDomain>();
            foreach (UpgradeDomainDef d in UpgradeCatalog.Domains)
            {
                Assert.AreNotEqual(UpgradeDomain.Root, d.Domain, "a raiz fica no topo, fora das colunas");
                Assert.IsTrue(seen.Add(d.Domain), $"{d.Domain} em duas colunas");
                Assert.That(d.OriginTier, Is.InRange(0, UpgradeCatalog.TierCount - 1), d.Domain.ToString());
            }
            foreach (UpgradeDomain domain in System.Enum.GetValues(typeof(UpgradeDomain)))
                if (domain != UpgradeDomain.Root)
                    Assert.IsTrue(seen.Contains(domain), $"{domain} sem coluna");
        }


        [Test]
        public void TiersRepeatTheRingsExceptVitality()
        {
            // Documento 46, "Distribuição dos nós atuais": nível = anel do documento 39; O+2 desce por exigir B1.
            foreach (UpgradeDef def in UpgradeCatalog.All)
                Assert.AreEqual(def.Id == "O+2" ? 2 : FirstSteps.Contains(def.Id) ? 1 : def.Ring, def.Tier, def.Id);
            Assert.AreEqual(UpgradeDomain.Ants, UpgradeCatalog.Get("O+2").Domain);
            Assert.AreEqual(UpgradeDomain.Queen, UpgradeCatalog.Get("H+1").Domain);
            Assert.AreEqual(UpgradeDomain.Waste, UpgradeCatalog.Get("W0").Domain);
            Assert.AreEqual(UpgradeDomain.Farm, UpgradeCatalog.Get("Z0").Domain);
        }

        [Test]
        public void DeeperTiersNeverOpenEarlier()
        {
            Assert.AreEqual(0, UpgradeCatalog.DepthToOpenTier(0));
            Assert.AreEqual(0, UpgradeCatalog.DepthToOpenTier(1));
            for (int tier = 1; tier < UpgradeCatalog.TierCount; tier++)
                Assert.GreaterOrEqual(UpgradeCatalog.DepthToOpenTier(tier), UpgradeCatalog.DepthToOpenTier(tier - 1));
        }

        [TestCase("C+1", 2)]
        [TestCase("O+1", 2)]
        [TestCase("T+2", 3)]
        [TestCase("Q+1", 3)]
        [TestCase("H+1", 4)]
        [TestCase("C+2", 5)]
        public void FirstStepsAreCheapAndShallow(string id, int cost)
        {
            UpgradeDef def = UpgradeCatalog.Get(id);
            Assert.AreEqual(1, def.Tier, id);
            Assert.AreEqual(cost, def.Cost, id);
        }

        [Test]
        public void TierCostsFollowTheTargetCurve()
        {
            // Documento 47: faixa do nível 1 de cada nível do formigueiro (com folga de arredondamento e nós fora da média).
            int[] max = { 0, 12, 40, 160, 800, 2400 };
            foreach (UpgradeDef def in UpgradeCatalog.All)
                if (def.Tier > 0 && def.Cost > 0)
                    Assert.LessOrEqual(def.Cost, max[def.Tier], $"{def.Id} (nível {def.Tier})");
            Assert.Greater(UpgradeCatalog.Get("Y0").Cost, UpgradeCatalog.Get("C1").Cost * 100, "O fundo continua caro.");
        }

        [Test]
        public void EachLevelCostsLittleMoreThanThePrevious()
        {
            UpgradeDef def = UpgradeCatalog.Get("O+2");
            Assert.LessOrEqual(UpgradeCatalog.LevelCost(def, 10), UpgradeCatalog.LevelCost(def, 1) * 3.6f);
            Assert.AreEqual(1.15f, UpgradeCatalog.LevelGrowth(GalleryType.Physical), 1e-6f);
        }
    }

    /// <summary>Limite de nós por câmara lateral, fora de <see cref="UpgradeCatalogTests"/> (que está em [Ignore], KI-063).</summary>
    public sealed class UpgradeChamberLimitTests
    {
        /// <summary>
        /// Colunas fora do limite por decisão do desenvolvedor (2026-12-03, KI-079): Blocos (15 e 18 nós nos níveis 4 e 5) e
        /// Operária (9 no nível 1). O limite vale para as colunas das classes. Minérios e Forja também, desde as habilidades da
        /// fundidora e da ferreira (REQ-114, decisão do desenvolvedor em 2026-12-05): a ferreira só cabe no nível 5.
        /// </summary>
        static readonly HashSet<UpgradeDomain> Unlimited = new HashSet<UpgradeDomain>
        {
            UpgradeDomain.Root, UpgradeDomain.Blocks, UpgradeDomain.Common, UpgradeDomain.Ores, UpgradeDomain.Forge,
        };

        [Test]
        public void SideChambersHoldAtMostEightNodes()
        {
            var counts = new Dictionary<(UpgradeDomain, int), int>();
            foreach (UpgradeDef def in UpgradeCatalog.All)
            {
                // Linhas de área (REQ-124): uma por ambiente, na coluna da sala; ficam fora do limite (27 linhas não cabem).
                if (Unlimited.Contains(def.Domain) || def.Id.StartsWith(UpgradeCatalog.AreaLinePrefix))
                    continue;
                counts.TryGetValue((def.Domain, def.Tier), out int n);
                counts[(def.Domain, def.Tier)] = n + 1;
            }
            foreach (KeyValuePair<(UpgradeDomain, int), int> pair in counts)
                Assert.LessOrEqual(pair.Value, UpgradeCatalog.MaxNodesPerSideChamber, $"{pair.Key.Item1} nível {pair.Key.Item2}");
        }
    }
}
