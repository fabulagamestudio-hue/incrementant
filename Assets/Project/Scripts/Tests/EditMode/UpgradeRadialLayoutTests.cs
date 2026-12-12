using System.Collections.Generic;
using Fabula.Incrementant.Upgrades;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>Árvore radial da tela Evolução (2026-10-26): anéis por nível, ramos em fatias e nós sem se sobrepor.</summary>
    public sealed class UpgradeRadialLayoutTests
    {
        /// <summary>
        /// Meia diagonal do losango clicável (<c>DiamondHitArea</c>, montado pelo setup: 17,5 px do sprite × escala 2) na câmara
        /// e na galeria, com os nós maiores de 2026-12-03 (câmara ×1,3, galeria a 85% dela). Dois losangos que se tocam
        /// dividiriam o clique.
        /// </summary>
        const float ChamberHit = 35f * 1.3f, GalleryHit = ChamberHit * 0.85f;

        static IEnumerable<UpgradeDef> Nodes()
        {
            foreach (UpgradeDef def in UpgradeCatalog.All)
                if (def.Domain != UpgradeDomain.Root)
                    yield return def;
        }

        [Test]
        public void EveryNodeSitsInTheRingOfItsTier()
        {
            var layout = new UpgradeRadialLayout();
            foreach (UpgradeDef def in Nodes())
            {
                Assert.IsTrue(layout.Positions.ContainsKey(def.Id), def.Id);
                if (UpgradeRadialLayout.IsHub(def))
                    continue;
                float r = layout.Positions[def.Id].magnitude;
                Assert.GreaterOrEqual(r, UpgradeRadialLayout.RingInner(def.Tier), def.Id);
                Assert.Less(r, UpgradeRadialLayout.RingOuter(def.Tier), def.Id);
            }
        }

        /// <summary>
        /// Pedido do desenvolvedor em 2026-12-03: o que já começa adquirido (QR, FN) fica no disco da Câmara real, fora dos
        /// ramos, para não parecer uma compra; os filhos (RF, de FN) continuam no ramo do domínio.
        /// </summary>
        [Test]
        public void InitialNodesSitInsideTheRoyalChamber()
        {
            var layout = new UpgradeRadialLayout();
            int hubs = 0;
            foreach (UpgradeDef def in Nodes())
            {
                if (!def.Initial)
                    continue;
                hubs++;
                Assert.IsTrue(UpgradeRadialLayout.IsHub(def), def.Id);
                Assert.Less(layout.Positions[def.Id].magnitude, UpgradeRadialLayout.RingInner(1), def.Id);
                Assert.IsNull(layout.BranchOf(def.Id), def.Id);
            }
            Assert.Greater(hubs, 0);
            // A coluna da rainha só tem fatia pelos nós dela fora do centro (linha Mais salas, REQ-123); o QR não entra nela.
            foreach (UpgradeRadialLayout.Branch branch in layout.Branches)
                if (branch.Domain == UpgradeDomain.Queen)
                {
                    CollectionAssert.DoesNotContain(branch.Members, "QR", "QR fica no centro");
                    Assert.IsNotEmpty(branch.Members, "QR não abre fatia vazia");
                }
            Assert.AreEqual("FN", layout.Parent("RF"));
            Assert.AreEqual(UpgradeDomain.Waste, layout.BranchOf("RF").Domain);
        }

        [Test]
        public void ParentIsTheFirstRequirementAndNeverFartherOut()
        {
            var layout = new UpgradeRadialLayout();
            foreach (UpgradeDef def in Nodes())
            {
                string parent = layout.Parent(def.Id);
                string first = def.Requires.Count > 0 ? def.Requires[0].Id : layout.RootId;
                if (UpgradeCatalog.Get(first).Domain == UpgradeDomain.Root)
                    first = layout.RootId;
                Assert.AreEqual(first, parent, def.Id);
                Assert.Less(layout.Radius(parent), layout.Radius(def.Id), def.Id);
                Assert.IsTrue(layout.IsTunnel(parent, def.Id), def.Id);
            }
        }

        [Test]
        public void ClickDiamondsDoNotOverlap()
        {
            var layout = new UpgradeRadialLayout();
            var ids = new List<string>(layout.Positions.Keys);
            for (int i = 0; i < ids.Count; i++)
                for (int k = i + 1; k < ids.Count; k++)
                {
                    // Losangos de eixo alinhado: não se tocam quando |dx| + |dy| passa da soma das meias diagonais.
                    Vector2 d = layout.Positions[ids[i]] - layout.Positions[ids[k]];
                    float gap = Mathf.Abs(d.x) + Mathf.Abs(d.y), need = Hit(ids[i], layout) + Hit(ids[k], layout);
                    Assert.GreaterOrEqual(gap, need, $"{ids[i]} e {ids[k]}: {gap:0} de {need:0}");
                }
        }

        static float Hit(string id, UpgradeRadialLayout layout) =>
            id == layout.RootId ? ChamberHit : UpgradeCatalog.Get(id).Kind == UpgradeKind.Gallery ? GalleryHit : ChamberHit;

        [Test]
        public void BranchesCoverTheCircleInOrderAndHoldTheirNodes()
        {
            var layout = new UpgradeRadialLayout();
            Assert.Greater(layout.Branches.Count, 1);
            float span = 0f;
            for (int b = 0; b < layout.Branches.Count; b++)
            {
                UpgradeRadialLayout.Branch branch = layout.Branches[b];
                Assert.Less(branch.End, branch.Start, branch.Domain.ToString());
                span += branch.Start - branch.End;
                if (b > 0)
                    Assert.AreEqual(layout.Branches[b - 1].End, branch.Start, 1e-4f, branch.Domain.ToString());
                // Cada anel se arruma sozinho (REQ-164/165): o nó pode passar da fatia do ramo, então só o dono é conferido.
                foreach (string id in branch.Members)
                {
                    Assert.AreSame(branch, layout.BranchOf(id), id);
                }
            }
            Assert.AreEqual(Mathf.PI * 2f, span, 1e-3f);
            // O primeiro ramo fica centrado no topo.
            Assert.AreEqual(Mathf.PI * 0.5f, layout.Branches[0].Middle, 1e-3f);
            Assert.AreEqual(UpgradeRadialLayout.BranchOrder[0], layout.Branches[0].Domain);
        }

        [Test]
        public void FirstRingStaysNearTheRoyalChamber()
        {
            // O anel central vazio (REQ-165): o nível 1 fica colado na Câmara real e só cresce se algum anel não couber.
            // Desde 2026-12-09 cada nível tem o raio próprio e o anel 1 fica no mínimo (528): passar de 640 é sinal de anel
            // apertado demais.
            Assert.LessOrEqual(UpgradeRadialLayout.FirstRadius, 640f);
        }

        [Test]
        public void ALineIsARayOutward()
        {
            var layout = new UpgradeRadialLayout();
            for (int k = 2; k <= 5; k++)
            {
                // Quase um raio: com o nível 1 colado na Câmara real, o topo apertado empurra a linha para o lado (REQ-164/165,
                // ~12° com RingFill 0,85).
                Assert.AreEqual(layout.Angle("OQF1"), layout.Angle("OQF" + k), 15f * Mathf.Deg2Rad, "OQF" + k);
                Assert.Greater(layout.Radius("OQF" + k), layout.Radius("OQF" + (k - 1)));
            }
        }

        [Test]
        public void LinesFollowTheirColumn()
        {
            // 2026-12-09: com os anéis 3 e 4 a 85% os filhos saíam até 59° do pai e as linhas atravessavam a árvore. Só a câmara
            // abre em leque; de um nó de linha ao seguinte o desvio fica pequeno (~15° no pior, no topo).
            var layout = new UpgradeRadialLayout();
            foreach (UpgradeDef def in Nodes())
            {
                string parent = layout.Parent(def.Id);
                if (parent == layout.RootId || UpgradeRadialLayout.IsHub(parent) || UpgradeCatalog.Get(parent).Kind == UpgradeKind.Chamber)
                    continue;
                float delta = Mathf.Abs(Mathf.DeltaAngle(layout.Angle(parent) * Mathf.Rad2Deg, layout.Angle(def.Id) * Mathf.Rad2Deg));
                Assert.LessOrEqual(delta, 20f, $"{parent} → {def.Id}");
            }
        }

        [Test]
        public void TunnelsRunFromParentToChild()
        {
            var layout = new UpgradeRadialLayout();
            foreach (UpgradeDef def in Nodes())
            {
                Vector2[] points = layout.TunnelPoints(layout.Parent(def.Id), def.Id);
                Assert.AreEqual(UpgradeRadialLayout.TunnelSamples + 1, points.Length);
                Assert.Less((points[0] - layout.Positions[layout.Parent(def.Id)]).magnitude, 0.01f, def.Id);
                Assert.Less((points[points.Length - 1] - layout.Positions[def.Id]).magnitude, 0.01f, def.Id);
            }
        }

        [Test]
        public void GalleriesOfAnIslandShareOneHolePerTier()
        {
            var layout = new UpgradeRadialLayout();
            // A captura do desenvolvedor: as 5 linhas de aproveitamento saíam da BL em raios soltos.
            UpgradeRadialLayout.Group first = layout.GroupOf("BTE1"), second = layout.GroupOf("BTE2");
            Assert.IsNotNull(first);
            Assert.AreEqual("BL", first.Anchor);
            CollectionAssert.AreEquivalent(new[] { "BTE1", "BTS1", "BGR1", "BAR1", "BAD1" }, first.Members);
            Assert.IsNotNull(second);
            Assert.AreNotSame(first, second, "um buraco por nível");
            Assert.IsNull(layout.GroupOf("BL"), "câmara tem o salão dela");

            var seen = new HashSet<string>();
            foreach (UpgradeRadialLayout.Group group in layout.Groups)
            {
                Assert.GreaterOrEqual(group.Members.Count, 2, group.Key);
                foreach (string id in group.Members)
                {
                    UpgradeDef def = UpgradeCatalog.Get(id);
                    Assert.AreEqual(UpgradeKind.Gallery, def.Kind, id);
                    Assert.AreEqual(group.Tier, def.Tier, id);
                    Assert.AreSame(layout.BranchOf(group.Members[0]), layout.BranchOf(id), $"{id}: o grupo fica num ramo só");
                    Assert.IsTrue(seen.Add(id), $"{id} em dois grupos");
                }
            }
        }

        [Test]
        public void GroupRoomsJoinOnlyNearbyNodes()
        {
            var layout = new UpgradeRadialLayout();
            foreach (UpgradeRadialLayout.Group group in layout.Groups)
            {
                var edges = new HashSet<Vector2Int>(group.Edges);
                foreach (Vector2Int e in group.Edges)
                    Assert.LessOrEqual((layout.Positions[group.Members[e.x]] - layout.Positions[group.Members[e.y]]).magnitude,
                                       UpgradeRadialLayout.GroupReach + 0.01f, group.Key);
                foreach (Vector3Int t in group.Triangles)
                {
                    Assert.IsTrue(edges.Contains(new Vector2Int(t.x, t.y)) && edges.Contains(new Vector2Int(t.x, t.z)) &&
                                  edges.Contains(new Vector2Int(t.y, t.z)), $"{group.Key}: trio sem os três lados");
                }
            }
            // A linha de aproveitamento da BL num anel: uma sala só, nó a nó.
            UpgradeRadialLayout.Group bl = layout.GroupOf("BTE1");
            var reached = new HashSet<int> { 0 };
            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (Vector2Int e in bl.Edges)
                    if (reached.Contains(e.x) != reached.Contains(e.y))
                        grew |= reached.Add(e.x) | reached.Add(e.y);
            }
            Assert.AreEqual(bl.Members.Count, reached.Count, "BL@1 numa sala só");
        }

        [Test]
        public void LinksOfGroupedNodesRunFromRequirementToNode()
        {
            var layout = new UpgradeRadialLayout();
            foreach (UpgradeDef def in Nodes())
                foreach (UpgradeRequirement r in def.Requires)
                {
                    string from = UpgradeCatalog.Get(r.Id).Domain == UpgradeDomain.Root ? layout.RootId : r.Id;
                    Vector2[] route = layout.LinkPoints(from, def.Id);
                    Assert.Less((route[0] - layout.Positions[from]).magnitude, 0.01f, $"{r.Id} → {def.Id}");
                    Assert.Less((route[route.Length - 1] - layout.Positions[def.Id]).magnitude, 0.01f, $"{r.Id} → {def.Id}");
                    // REQ-166: nó a nó, sem passar por um ponto vazio (o centro do grupo, antes).
                    if (layout.IsTunnel(from, def.Id))
                        CollectionAssert.AreEqual(layout.TunnelPoints(from, def.Id), route, $"{r.Id} → {def.Id}");
                }
        }

        [Test]
        public void LayoutIsDeterministic()
        {
            var a = new UpgradeRadialLayout();
            var b = new UpgradeRadialLayout();
            foreach (KeyValuePair<string, Vector2> pair in a.Positions)
                Assert.AreEqual(pair.Value, b.Positions[pair.Key], pair.Key);
        }

        [Test]
        public void BoundsHoldTheOuterRingAndTheBranchNames()
        {
            var layout = new UpgradeRadialLayout();
            float half = UpgradeRadialLayout.OuterRadius + UpgradeRadialLayout.Margin;
            Assert.AreEqual(new Rect(-half, -half, 2f * half, 2f * half), layout.Bounds);
            foreach (Vector2 p in layout.Positions.Values)
                Assert.IsTrue(layout.Bounds.Contains(p));
        }
    }
}
