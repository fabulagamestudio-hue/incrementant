using System.Collections.Generic;
using Fabula.Incrementant.UI;
using Fabula.Incrementant.Upgrades;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>Desenho da árvore (documentos 48 e 49): o asset do projeto, o gerador da primeira versão e os grupos.</summary>
    public sealed class UpgradeTreeDrawingTests
    {
        static UpgradeTreeDrawing LoadProjectDrawing()
        {
            var drawing = AssetDatabase.LoadAssetAtPath<UpgradeTreeDrawing>(UpgradeTreeDrawing.AssetPath);
            Assert.IsNotNull(drawing, $"{UpgradeTreeDrawing.AssetPath} ausente: rode Incrementant/Árvore/Gerar desenho");
            return drawing;
        }

        static UpgradeTreeDrawing Generated()
        {
            var drawing = ScriptableObject.CreateInstance<UpgradeTreeDrawing>();
            UpgradeTreeGenerator.Generate(drawing);
            return drawing;
        }

        static IEnumerable<UpgradeDef> Nodes()
        {
            foreach (UpgradeDef def in UpgradeCatalog.All)
                if (def.Domain != UpgradeDomain.Root)
                    yield return def;
        }

        /// <summary>Todo nó posicionado, na coluna do domínio e na faixa do nível, e a 125 px dos outros.</summary>
        static void AssertValid(UpgradeTreeDrawing drawing)
        {
            var layout = new UpgradeLayout(drawing);
            CollectionAssert.IsEmpty(layout.Missing, "nós sem posição no desenho");
            var defs = new List<UpgradeDef>(Nodes());
            for (int i = 0; i < defs.Count; i++)
            {
                UpgradeDef def = defs[i];
                Vector2 p = layout.Positions[def.Id];
                // Na faixa do nível: como o nível nunca fica acima do dos requisitos, nenhum nó fica acima de um requisito.
                Assert.That(p.y, Is.InRange(layout.TierBottom(def.Tier), layout.TierTop(def.Tier)), $"{def.Id} fora da faixa do nível {def.Tier}");
                Assert.LessOrEqual(Mathf.Abs(p.x - layout.DomainX(def.Domain)), UpgradeLayout.ColumnWidth * 0.5f, $"{def.Id} fora da coluna");
                for (int j = i + 1; j < defs.Count; j++)
                    Assert.GreaterOrEqual(Vector2.Distance(p, layout.Positions[defs[j].Id]), UpgradeTreeGenerator.MinSpacing,
                                          $"{def.Id} e {defs[j].Id} se sobrepõem");
            }
            foreach (UpgradeTreeDrawing.Tunnel t in drawing.Tunnels)
            {
                UpgradeDef to = UpgradeCatalog.Get(t.To);
                Assert.IsTrue(new List<UpgradeRequirement>(to.Requires).Exists(r => r.Id == t.From), $"túnel {t.From} → {t.To} sem requisito");
                foreach (string id in t.Via)
                    Assert.IsNotNull(drawing.FindJunction(id), $"túnel {t.From} → {t.To} passa pelo encontro {id}, que não existe");
            }
            // Grupos (documento 49): todo nó em um grupo só do desenho, com nós de um domínio só.
            var seen = new HashSet<string>();
            foreach (UpgradeTreeDrawing.Group g in drawing.Groups)
            {
                CollectionAssert.IsNotEmpty(g.Members, $"grupo {g.Id} vazio");
                UpgradeDomain domain = UpgradeCatalog.Get(g.Members[0]).Domain;
                foreach (string id in g.Members)
                {
                    Assert.IsTrue(seen.Add(id), $"{id} em dois grupos");
                    Assert.AreEqual(domain, UpgradeCatalog.Get(id).Domain, $"{id} no grupo {g.Id}, de outro domínio");
                }
            }
            foreach (UpgradeDef def in defs)
                Assert.IsTrue(seen.Contains(def.Id), $"{def.Id} sem grupo no desenho");
        }

        [Test]
        public void ProjectDrawingPlacesEveryNodeInsideItsColumnAndTier() => AssertValid(LoadProjectDrawing());

        [Test]
        public void GeneratedDrawingIsValid() => AssertValid(Generated());

        [Test]
        public void GeneratorIsDeterministic()
        {
            UpgradeTreeDrawing a = Generated(), b = Generated();
            Assert.AreEqual(a.Nodes.Count, b.Nodes.Count);
            for (int i = 0; i < a.Nodes.Count; i++)
                Assert.AreEqual(a.Nodes[i].Position, b.Nodes[i].Position, a.Nodes[i].Id);
        }

        [Test]
        public void RegeneratingKeepsPinnedNodesAndJunctions()
        {
            UpgradeTreeDrawing drawing = Generated();
            UpgradeTreeDrawing.Node node = drawing.FindNode("DA");
            node.Position += new Vector2(20f, -10f);
            node.Pinned = true;
            Vector2 pinned = node.Position;
            // Uma dobra feita à mão no túnel NU → DA (encontro e túnel fixados, como na janela).
            UpgradeTreeDrawing.Tunnel tunnel = drawing.FindTunnel("NU", "DA");
            tunnel.Via.Clear(); // o túnel pode passar pelo salão de saída da NU; a dobra à mão substitui o caminho
            var bend = new UpgradeTreeDrawing.Junction { Id = drawing.NewJunctionId(), Position = new Vector2(-300f, -900f), Pinned = true };
            drawing.Junctions.Add(bend);
            tunnel.Via.Add(bend.Id);
            tunnel.Pinned = true;

            UpgradeTreeGenerator.Generate(drawing);
            Assert.AreEqual(pinned, drawing.FindNode("DA").Position);
            Assert.AreEqual(bend.Position, drawing.FindJunction(bend.Id).Position);
            CollectionAssert.AreEqual(new[] { bend.Id }, drawing.FindTunnel("NU", "DA").Via);

            UpgradeTreeGenerator.Generate(drawing, keepPinned: false);
            Assert.IsFalse(drawing.FindNode("DA").Pinned);
            Assert.IsNull(drawing.FindJunction(bend.Id), "desfixado, o túnel vai direto e a dobra some");
        }

        [Test]
        public void CrossTunnelsMeetAtSharedHalls()
        {
            UpgradeTreeDrawing drawing = Generated();
            // Requisito com dois ou mais filhos em outros domínios: todos saem pelo mesmo salão; nó com dois ou mais pais de
            // fora: todos chegam pelo mesmo salão (regra geral, vale para qualquer catálogo).
            var outOf = new Dictionary<string, int>();
            var into = new Dictionary<string, int>();
            foreach (UpgradeTreeDrawing.Tunnel t in drawing.Tunnels)
            {
                UpgradeDomain from = UpgradeCatalog.Get(t.From).Domain;
                if (from == UpgradeDomain.Root || from == UpgradeCatalog.Get(t.To).Domain)
                    continue;
                outOf[t.From] = outOf.TryGetValue(t.From, out int o) ? o + 1 : 1;
                into[t.To] = into.TryGetValue(t.To, out int i) ? i + 1 : 1;
            }
            foreach (UpgradeTreeDrawing.Tunnel t in drawing.Tunnels)
            {
                // A ligação dentro do domínio vai direto mesmo com o pai tendo filhos fora (BE → VO, 2026-10-25).
                if (UpgradeCatalog.Get(t.From).Domain == UpgradeCatalog.Get(t.To).Domain)
                    continue;
                if (outOf.TryGetValue(t.From, out int kids) && kids > 1)
                    CollectionAssert.Contains(t.Via, UpgradeTreeGenerator.ExitId(t.From), $"{t.From} → {t.To}");
                if (into.TryGetValue(t.To, out int parents) && parents > 1)
                    CollectionAssert.Contains(t.Via, UpgradeTreeGenerator.EntryId(t.To), $"{t.From} → {t.To}");
            }
            // Ligações dentro do domínio vão direto.
            foreach (UpgradeTreeDrawing.Tunnel t in drawing.Tunnels)
                if (UpgradeCatalog.Get(t.From).Domain == UpgradeCatalog.Get(t.To).Domain)
                    CollectionAssert.IsEmpty(t.Via, $"{t.From} → {t.To}");
        }

        [Test]
        public void GeneratedGroupsFollowDomainAndTier()
        {
            UpgradeTreeDrawing drawing = Generated();
            foreach (UpgradeDef def in Nodes())
                Assert.AreEqual(UpgradeTreeGenerator.AutoGroupId(def.Domain, def.Tier), drawing.GroupOf(def.Id).Id, def.Id);
        }

        [Test]
        public void RegeneratingKeepsPinnedGroups()
        {
            UpgradeTreeDrawing drawing = Generated();
            UpgradeTreeDrawing.Group auto = drawing.GroupOf("DA");
            auto.Members.Remove("DA");
            drawing.Groups.Add(new UpgradeTreeDrawing.Group { Id = "G1", Members = { "DA" }, Pinned = true });

            UpgradeTreeGenerator.Generate(drawing);
            Assert.AreEqual("G1", drawing.GroupOf("DA").Id);
            Assert.IsFalse(drawing.FindGroup(auto.Id) != null && drawing.FindGroup(auto.Id).Members.Contains("DA"));
            AssertValid(drawing);

            UpgradeTreeGenerator.Generate(drawing, keepPinned: false);
            Assert.AreEqual(auto.Id, drawing.GroupOf("DA").Id);
            Assert.IsNull(drawing.FindGroup("G1"), "grupo vazio removido");
        }

        [Test]
        public void SameGroupHidesTheTunnelOnlyInsideTheGroup()
        {
            var layout = new UpgradeLayout(Generated());
            // DA e DC: depósitos do nível 1, o mesmo grupo automático (Storage.1).
            Assert.IsTrue(layout.SameGroup("DA", "DC"));
            Assert.IsFalse(layout.SameGroup("DA", "BE"));
            Assert.IsNull(layout.GroupOf("P0"), "a raiz não tem grupo");
        }

        [Test]
        public void GroupOutlineContainsEveryMember()
        {
            var nodes = new List<Vector2> { new Vector2(0f, 0f), new Vector2(200f, -60f), new Vector2(80f, -220f) };
            var outline = new List<Vector2>();
            CaveGraphic.GroupOutline(nodes, new Vector2(70f, 54f), 0f, 64, outline);
            Assert.AreEqual(64, outline.Count);
            foreach (Vector2 n in nodes)
                Assert.IsTrue(Inside(outline, n), $"{n} fora do contorno");
            // Um nó só: a forma da câmara, mais larga que alta.
            CaveGraphic.GroupOutline(new List<Vector2> { Vector2.zero }, new Vector2(70f, 54f), 0f, 64, outline);
            float width = 0f, height = 0f;
            foreach (Vector2 p in outline)
            {
                width = Mathf.Max(width, Mathf.Abs(p.x));
                height = Mathf.Max(height, Mathf.Abs(p.y));
            }
            Assert.Greater(width, height);
        }

        static bool Inside(List<Vector2> polygon, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
                if ((polygon[i].y > p.y) != (polygon[j].y > p.y) &&
                    p.x < (polygon[j].x - polygon[i].x) * (p.y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x)
                    inside = !inside;
            return inside;
        }

        [Test]
        public void MissingNodeFallsBackToTheGrid()
        {
            UpgradeTreeDrawing drawing = Generated();
            drawing.Nodes.Remove(drawing.FindNode("DA"));
            var layout = new UpgradeLayout(drawing);
            CollectionAssert.AreEqual(new[] { "DA" }, layout.Missing);
            Assert.AreEqual(new UpgradeLayout().Positions["DA"], layout.Positions["DA"]);
        }
    }
}
