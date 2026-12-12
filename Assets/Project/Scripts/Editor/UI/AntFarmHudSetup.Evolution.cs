using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.UI;
using Fabula.Incrementant.Upgrades;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.EditorTools.UI
{
    /// <summary>
    /// Árvore radial da tela Evolução (pedido do desenvolvedor em 2026-10-26): janela arrastável com a Câmara real no centro,
    /// um anel por nível do formigueiro (terra escura quando fechado), uma fatia por ramo e os túneis do pai de cada nó
    /// escavados no tom do ramo; os nós mostram só o ícone. As posições vêm de
    /// <see cref="UpgradeRadialLayout"/> e a ordem dos widgets de <see cref="SkillTreeScreen.NodesOf"/>. Losango do kit
    /// para os dois tipos (galeria menor); ícone do dono e selo do efeito em <c>AntFarmHudSetup.SkillIcons.cs</c> (REQ-162).
    /// </summary>
    public static partial class AntFarmHudSetup
    {
        // Área da janela da árvore na tela 1920x1080 (abaixo do cabeçalho; o detalhe e a legenda ficam por cima).
        static readonly Vector2 TreeViewTop = new Vector2(0, 210);
        static readonly Vector2 TreeViewSize = new Vector2(1920, 790);
        // Nós maiores com a árvore rolável (2026-12-03, opção B do mockup): câmara ×1,3 e galeria a 85% dela (era 75%),
        // ×1,47 no total. Os túneis mantêm a largura; as distâncias crescem em UpgradeRadialLayout.Spacing.
        const float NodeScale = 1.3f, GalleryScale = 0.85f;
        static readonly Color TierLabelColor = new Color(0.72f, 0.66f, 0.55f, 0.9f);
        static readonly Color TierLineColor = new Color(0.30f, 0.22f, 0.14f, 0.85f);
        static readonly Color ClosedTierColor = new Color(0.08f, 0.05f, 0.03f, 0.78f);
        // Fundo dos anéis, alternado para separar os níveis; o disco central um pouco mais claro.
        static readonly Color RingColorA = new Color(0.16f, 0.115f, 0.085f, 0.92f);
        static readonly Color RingColorB = new Color(0.13f, 0.095f, 0.07f, 0.92f);
        static readonly Color HubColor = new Color(0.19f, 0.14f, 0.10f, 0.95f);
        const float RingLineWidth = 4f;
        // Do rótulo do nível à borda de dentro do anel (os nós do nível ficam a 88 px dela).
        const float TierLabelInset = 26f;
        // Abertura sem colônia; no jogo, a tela abre no zoom de leitura em volta da fronteira (SkillTreeScreen.FocusFrontier).
        const float StartZoom = 0.5f, MinZoom = 0.12f, ReadZoom = 0.8f;
        // CENTRALIZAR no canto superior direito da janela (o detalhe ocupa o inferior direito).
        const float RecenterWidth = 300f;
        static readonly Vector2 RecenterTop = new Vector2(1920 - 40 - RecenterWidth, 226);
        const int EdgeMarkerCount = 8;

        static void BuildAnthillPage(Transform page, SerializedObject screen, string field)
        {
            var layout = new UpgradeRadialLayout();
            Rect bounds = layout.Bounds;

            // --- janela (recebe arrasto e roda) e conteúdo
            var viewportGo = new GameObject("Janela", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(TreeViewport));
            viewportGo.layer = LayerMask.NameToLayer("UI");
            viewportGo.transform.SetParent(page, false);
            var viewportRect = (RectTransform)viewportGo.transform;
            PlaceTop(viewportRect, TreeViewTop, TreeViewSize);
            var catcher = viewportGo.GetComponent<Image>();
            catcher.color = new Color(0, 0, 0, 0); // invisível, só para receber o arrasto
            catcher.raycastTarget = true;

            var contentGo = new GameObject("Conteudo", typeof(RectTransform));
            contentGo.layer = LayerMask.NameToLayer("UI");
            contentGo.transform.SetParent(viewportGo.transform, false);
            var content = (RectTransform)contentGo.transform;
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 0.5f);
            // O centro do conteúdo é o centro da árvore; o retângulo cobre a árvore inteira, para as malhas esticadas nele
            // (anéis, cavernas, ligações) não serem cortadas pelo RectMask2D.
            content.sizeDelta = bounds.size;
            content.anchoredPosition = Vector2.zero;
            content.localScale = new Vector3(StartZoom, StartZoom, 1f);

            var viewport = viewportGo.GetComponent<TreeViewport>();
            var viewportSo = new SerializedObject(viewport);
            SetObject(viewportSo, "_content", content);
            viewportSo.FindProperty("_contentBounds").rectValue = bounds;
            viewportSo.FindProperty("_startPoint").vector2Value = Vector2.zero;
            viewportSo.FindProperty("_startZoom").floatValue = StartZoom;
            viewportSo.FindProperty("_minZoom").floatValue = MinZoom;
            viewportSo.FindProperty("_readZoom").floatValue = ReadZoom;
            viewportSo.ApplyModifiedPropertiesWithoutUndo();

            List<UpgradeDef> defs = SkillTreeScreen.NodesOf();
            IReadOnlyDictionary<string, Vector2> positions = layout.Positions;
            var index = new Dictionary<string, int>();
            for (int i = 0; i < defs.Count; i++)
                index[defs[i].Id] = i;

            // --- anéis dos níveis e linhas entre eles, embaixo de tudo
            int tiers = UpgradeCatalog.TierCount;
            Transform ringLayer = Layer(content, "Aneis");
            for (int t = tiers - 1; t >= 0; t--)
            {
                RingGraphic ring = BuildRing(ringLayer, "Anel" + t, t == 0 ? HubColor : t % 2 == 1 ? RingColorA : RingColorB);
                ring.Set(UpgradeRadialLayout.RingInner(t), UpgradeRadialLayout.RingOuter(t));
            }
            for (int t = 0; t < tiers; t++)
            {
                float r = UpgradeRadialLayout.RingOuter(t);
                BuildRing(ringLayer, "Linha" + t, TierLineColor).Set(r - RingLineWidth * 0.5f, r + RingLineWidth * 0.5f);
            }

            // Sem divisas retas dos ramos desde 2026-12-08 (REQ-164/165): cada anel se arruma sozinho e um nó pode passar da
            // fatia do ramo, então a linha cortaria os nós; o ramo fica só na cor da caverna.

            // --- terreno escavado: um túnel do pai a cada nó e uma câmara em cada câmara/classe, no tom do ramo
            List<CaveGraphic> caves = BuildRadialCaves(content, defs, layout);

            // --- ligações de dependência: pelo túnel quando o requisito é o pai, por uma curva para dentro quando não é
            var links = new List<(TunnelPathGraphic path, int parent, int child, bool cross, Text label)>();
            Transform linkLayer = Layer(content, "Tuneis");
            Transform labelLayer = null;
            for (int i = 0; i < defs.Count; i++)
            {
                UpgradeDef def = defs[i];
                foreach (UpgradeRequirement r in def.Requires)
                {
                    UpgradeDef target = UpgradeCatalog.Get(r.Id);
                    bool fromRoot = target.Domain == UpgradeDomain.Root;
                    string from = fromRoot ? layout.RootId : target.Id;
                    bool tunnel = layout.IsTunnel(from, def.Id);
                    Vector2[] route = layout.LinkPoints(from, def.Id);
                    // O "Nv N" do requisito de nível aparece e some com a ligação (só com o nó selecionado).
                    Text level = null;
                    if (r.Level > 0)
                    {
                        labelLayer ??= Layer(content, "NiveisDosTuneis");
                        level = BuildText(labelLayer, "Nv" + r, "", TextSmall, Cream, TextAnchor.MiddleCenter);
                        level.text = "Nv " + r.Level;
                        level.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
                        PlaceInContent(level.rectTransform, Halfway(route), new Vector2(80, 26));
                        level.enabled = false;
                    }
                    links.Add((BuildPathLink(linkLayer, route), fromRoot ? -1 : index[target.Id], i, !tunnel, level));
                }
            }
            if (labelLayer != null)
                labelLayer.SetAsLastSibling();

            // --- anéis fechados: terra escura sobre cavernas e túneis, abaixo dos nós; rótulo de cada nível
            Transform shadeLayer = Layer(content, "Terra");
            var shades = new Graphic[tiers];
            var tierLabels = new Text[tiers];
            // O rótulo fica deitado no anel, logo depois da borda de dentro (os nós ficam mais para fora), centrado na divisa
            // entre o último e o primeiro ramo, onde não há nós.
            float labelAngle = layout.Branches.Count > 0 ? layout.Branches[0].Start : Mathf.PI * 0.5f;
            for (int t = 0; t < tiers; t++)
            {
                RingGraphic shade = BuildRing(shadeLayer, "Terra" + t, ClosedTierColor);
                shade.Set(UpgradeRadialLayout.RingInner(t), UpgradeRadialLayout.RingOuter(t));
                shade.enabled = false;
                shades[t] = shade;

                Text label = BuildText(shadeLayer, "Nivel" + t, "", TextMedium, TierLabelColor, TextAnchor.MiddleCenter);
                label.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
                if (t == 0)
                    PlaceInContent(label.rectTransform, new Vector2(0f, -80f), new Vector2(320, 36));
                else
                {
                    PlaceInContent(label.rectTransform, Polar(labelAngle, UpgradeRadialLayout.RingInner(t) + TierLabelInset),
                                   new Vector2(700, 36));
                    label.rectTransform.localRotation = Quaternion.Euler(0f, 0f, labelAngle * Mathf.Rad2Deg - 90f);
                }
                tierLabels[t] = label;
            }

            // --- Câmara real e nós (só o ícone: o nome fica no painel de detalhe, pedido do desenvolvedor em 2026-10-26)
            var root = BuildNode(content, "Centro", null, Vector2.zero, "icons/crown", null, 40, true, out _);
            ToContent(root, Vector2.zero, NodeScale);
            var widgets = new SkillNodeWidget[defs.Count];
            for (int i = 0; i < defs.Count; i++)
            {
                UpgradeDef def = defs[i];
                bool gallery = def.Kind == UpgradeKind.Gallery;
                (string icon, string badge) = NodeIcon(def);
                var widget = BuildNode(content, def.Id, null, Vector2.zero, icon, null, NodeIconSize(icon, gallery), false, out _,
                                       badge: badge);
                ToContent(widget, positions[def.Id], gallery ? NodeScale * GalleryScale : NodeScale);
                var group = widget.gameObject.AddComponent<CanvasGroup>();
                var widgetSo = new SerializedObject(widget);
                SetObject(widgetSo, "_group", group);
                widgetSo.ApplyModifiedPropertiesWithoutUndo();
                widgets[i] = widget;
            }

            BuildTreeNavigation(page, viewportGo.transform, viewport, screen);

            string prefix = field + ".";
            SetObject(screen, prefix + "Viewport", viewport);
            SetObject(screen, prefix + "Root", root);
            SetArray(screen, prefix + "Nodes", widgets);
            WriteLinks(screen, prefix + "Links", links);
            SetArray(screen, prefix + "TierShades", shades);
            SetArray(screen, prefix + "TierLabels", tierLabels);
            SetArray(screen, prefix + "Caves", caves.ToArray());
        }

        /// <summary>
        /// Navegação da árvore que passa da tela (pedido do desenvolvedor em 2026-12-03): setas na borda da janela para os nós
        /// compráveis fora da vista e CENTRALIZAR (o minimapa saiu a pedido do desenvolvedor em 2026-12-03). As setas ficam por cima do conteúdo, dentro da janela.
        /// </summary>
        static void BuildTreeNavigation(Transform page, Transform viewport, TreeViewport treeViewport, SerializedObject screen)
        {
            var markersGo = new GameObject("SetasDaBorda", typeof(RectTransform), typeof(TreeEdgeMarkers));
            markersGo.layer = LayerMask.NameToLayer("UI");
            markersGo.transform.SetParent(viewport, false);
            Stretch((RectTransform)markersGo.transform);
            var markers = markersGo.GetComponent<TreeEdgeMarkers>();
            var markersSo = new SerializedObject(markers);
            SetObject(markersSo, "_viewport", treeViewport);
            SerializedProperty list = markersSo.FindProperty("_markers");
            list.arraySize = EdgeMarkerCount;
            for (int i = 0; i < EdgeMarkerCount; i++)
            {
                Image back = BuildSprite(markersGo.transform, "Seta" + i, "buttons/icon_button", new Vector2(0.5f, 0.5f),
                                         new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 52));
                back.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                back.raycastTarget = true;
                var button = back.gameObject.AddComponent<Button>();
                button.targetGraphic = back;
                button.transition = Selectable.Transition.None;
                Image arrow = BuildSprite(back.transform, "Ponta", "icons/arrow_up", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                          Vector2.zero, new Vector2(24, 28));
                arrow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                arrow.raycastTarget = false;
                Text count = BuildText(back.transform, "Quantidade", "", TextSmall, Cream, TextAnchor.MiddleCenter);
                count.raycastTarget = false;
                count.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
                PlaceCentered(count.rectTransform, new Vector2(22, 20), new Vector2(40, 26), true);
                back.gameObject.SetActive(false);
                SerializedProperty item = list.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("Button").objectReferenceValue = button;
                item.FindPropertyRelative("Arrow").objectReferenceValue = arrow.rectTransform;
                item.FindPropertyRelative("Count").objectReferenceValue = count;
            }
            markersSo.ApplyModifiedPropertiesWithoutUndo();

            Button recenter = BuildKitButton(page, "Centralizar", "Buttons/button_back", RecenterTop,
                                             new Vector2(RecenterWidth, 52), "CENTRALIZAR", Ink, TextSmall, out _);

            // A seta não cai embaixo do CENTRALIZAR (o detalhe entra depois: AvoidWithEdgeMarkers).
            AvoidWithEdgeMarkers(markers, (RectTransform)recenter.transform);

            SetObject(screen, "_edgeMarkers", markers);
            SetObject(screen, "_recenterButton", recenter);
        }

        /// <summary>Acrescenta uma peça que as setas da borda contornam.</summary>
        static void AvoidWithEdgeMarkers(TreeEdgeMarkers markers, RectTransform piece)
        {
            var so = new SerializedObject(markers);
            SerializedProperty list = so.FindProperty("_avoid");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = piece;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Vector2 Polar(float angle, float radius) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;


        static RingGraphic BuildRing(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RingGraphic));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            var ring = go.GetComponent<RingGraphic>();
            ring.color = color;
            ring.raycastTarget = false;
            return ring;
        }

        // Terra escavada: vão escuro com o tom do ramo, sem parede (o contorno claro saiu em 2026-12-03, REQ-099).
        static readonly Color CaveBaseColor = new Color(0.075f, 0.05f, 0.038f, 1f);
        // Caminho aceso: quanto o vão puxa para o tom cheio do ramo, e a Câmara real (acesa desde o começo) em terra neutra.
        const float CaveLitAmount = 0.62f;
        static readonly Color CaveLitNeutral = Color.Lerp(CaveBaseColor, new Color32(0x9a, 0x7a, 0x58, 0xff), CaveLitAmount);
        // Túnel até uma câmara/classe e, mais fino, até uma galeria (as linhas de etapas são muitas e não devem pesar mais).
        const float CaveTunnelWidth = 28f, CaveGalleryWidth = 12f;
        // Quanto os túneis alargam e estreitam (fração da largura) e quanto o corredor dos grupos.
        // A sala de grupo não ondula (REQ-167): os triângulos do miolo têm borda reta e abririam dentes na emenda.
        const float CaveSwell = 0.3f, GroupSwell = 0f;
        // Meia largura e meia altura: Câmara real e câmara de cada câmara/classe (crescem com o nó). A Câmara real cobre também
        // os nós iniciais no círculo de HubRadius, com folga para o ícone deles (2026-12-03).
        static readonly Vector2 CaveHallSize = new Vector2(UpgradeRadialLayout.HubRadius + 100f, UpgradeRadialLayout.HubRadius + 115f);
        static readonly Vector2 CaveNodeSize = new Vector2(46f, 38f) * NodeScale;
        // Sala do grupo de galerias: largura do corredor entre nós vizinhos (o mesmo diâmetro do buraco em cada nó) e o
        // salãozinho aceso de cada um, por dentro da sala para não fazer lóbulo na borda (REQ-167). Medidas feitas para a
        // galeria a 75%; crescem com ela.
        const float GroupGrowth = NodeScale * GalleryScale / 0.75f;
        const float GroupHoleWidth = 64f * GroupGrowth;
        static readonly Vector2 GroupNodeSize = new Vector2(27f, 24f) * GroupGrowth;
        // Bolsinho no fim do túnel de uma galeria solta (conta de colar, REQ-099): o tamanho de antes do REQ-167.
        static readonly Vector2 LooseGallerySize = new Vector2(38f, 34f) * GroupGrowth;

        /// <summary>
        /// Tom do ramo por família de tema (escolha do desenvolvedor em 2026-12-03, opção A, REQ-100): colônia em âmbar, água e
        /// plantas em verdes/azul, depósito e resíduos em terra, defesa em vermelho/magenta, construção em barro/pedra, metal em
        /// aço e brasa. Domínio sem tom próprio fica na terra neutra.
        /// </summary>
        static Color CaveTint(UpgradeDomain domain)
        {
            switch (domain)
            {
                case UpgradeDomain.Common: return Hex(0xe0a64a);
                case UpgradeDomain.Queen: return Hex(0xe8c060);
                case UpgradeDomain.Ants: return Hex(0xd8843e);
                case UpgradeDomain.Nursery: return Hex(0xe6b090);
                case UpgradeDomain.School: return Hex(0x6aa88a);
                case UpgradeDomain.Dew: return Hex(0x4fb0dc);
                case UpgradeDomain.Cultivation: return Hex(0x5cc46a);
                case UpgradeDomain.Kitchen: return Hex(0xcc7848); // REQ-119: a tinta da cozinha (AntFarmView)
                case UpgradeDomain.Hospital: return Hex(0xdc606e); // REQ-142: a tinta do hospital (AntFarmView)
                case UpgradeDomain.Farm: return Hex(0x8ccc52);
                case UpgradeDomain.Foraging: return Hex(0xb4c44c);
                case UpgradeDomain.Storage: return Hex(0xc4925a);
                case UpgradeDomain.Waste: return Hex(0x8c8a4c);
                case UpgradeDomain.Guard: return Hex(0xd84c40);
                case UpgradeDomain.Spit: return Hex(0xc85a8c);
                case UpgradeDomain.Digging: return Hex(0xb07850);
                case UpgradeDomain.Blocks: return Hex(0xa4a2b0);
                case UpgradeDomain.Ores: return Hex(0x6a92cc);
                case UpgradeDomain.Forge: return Hex(0xe8662c);
                default: return Hex(0x9a7a58);
            }
        }

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 0xff);

        /// <summary>Vão do ramo: o escuro da caverna puxado para o tom dele, opaco.</summary>
        static Color CaveFill(UpgradeDomain domain)
        {
            Color fill = Color.Lerp(CaveBaseColor, CaveTint(domain) * 0.5f, 0.6f);
            fill.a = 1f;
            return fill;
        }

        /// <summary>
        /// Trecho aceso (opção C, REQ-101): o caminho que o jogador já escavou, no tom do ramo bem mais vivo que o vão apagado.
        /// </summary>
        static Color CaveLit(UpgradeDomain domain)
        {
            Color lit = Color.Lerp(CaveBaseColor, CaveTint(domain), CaveLitAmount);
            lit.a = 1f;
            return lit;
        }

        /// <summary>
        /// Cavernas da árvore radial: por ramo, os túneis do pai a cada nó (<see cref="UpgradeRadialLayout.TunnelPoints"/>,
        /// em trechos retos curtos, sem serpentear) e uma câmara em cada câmara/classe; a Câmara real no centro. Todas as paredes
        /// antes de todos os vãos, para a parede de um ramo nunca fechar a boca de outro perto do centro.
        /// </summary>
        static List<CaveGraphic> BuildRadialCaves(Transform content, List<UpgradeDef> defs, UpgradeRadialLayout layout)
        {
            int count = layout.Branches.Count;
            var branchIndex = new Dictionary<UpgradeRadialLayout.Branch, int>();
            for (int b = 0; b < count; b++)
                branchIndex[layout.Branches[b]] = b;
            var nodeIndex = new Dictionary<string, int>();
            for (int i = 0; i < defs.Count; i++)
                nodeIndex[defs[i].Id] = i;
            // Cada salão e túnel guarda a luz que o acende (SkillTreeScreen.CaveLights): o nó dele, ou o grupo inteiro.
            var thin = Pieces(count);
            var main = Pieces(count);
            var hole = Pieces(count);
            // Grupos: uma mancha lisa (REQ-167, escolha do desenvolvedor em 2026-12-09): corredor da largura do buraco entre
            // nós vizinhos (Group.Edges), o miolo entre trios vizinhos preenchido (Group.Triangles) e um buraco redondo em cada
            // nó (as juntas dos corredores; os corredores não têm ponta redonda própria). A mancha acende com qualquer galeria dele; o salãozinho de cada nó, com a própria. Cada galeria
            // tem o túnel fino dela, do pai até ela (REQ-166).
            for (int g = 0; g < layout.Groups.Count; g++)
            {
                UpgradeRadialLayout.Group group = layout.Groups[g];
                int groupLight = defs.Count + g;
                int b = branchIndex[layout.BranchOf(group.Members[0])];
                foreach (Vector2Int e in group.Edges)
                {
                    Vector2 p = layout.Positions[group.Members[e.x]], q = layout.Positions[group.Members[e.y]];
                    hole[b].AddTunnel(new Vector4(p.x, p.y, q.x, q.y), groupLight);
                }
                foreach (Vector3Int t in group.Triangles)
                    hole[b].AddTriangle(layout.Positions[group.Members[t.x]], layout.Positions[group.Members[t.y]],
                                        layout.Positions[group.Members[t.z]], groupLight);
                for (int i = 0; i < group.Members.Count; i++)
                {
                    Vector2 p = layout.Positions[group.Members[i]];
                    hole[b].AddTunnel(new Vector4(p.x, p.y, p.x, p.y), groupLight); // o buraco redondo do nó
                    hole[b].AddChamber(new Vector4(p.x, p.y, GroupNodeSize.x, GroupNodeSize.y), nodeIndex[group.Members[i]]);
                }
            }
            foreach (UpgradeDef def in defs)
            {
                // Nó inicial: fica no disco da Câmara real, que já é o salão; sem caverna nem túnel próprio.
                if (UpgradeRadialLayout.IsHub(def))
                    continue;
                int b = branchIndex[layout.BranchOf(def.Id)];
                int light = nodeIndex[def.Id];
                Vector2 p = layout.Positions[def.Id];
                if (def.Kind == UpgradeKind.Chamber)
                    main[b].AddChamber(new Vector4(p.x, p.y, CaveNodeSize.x, CaveNodeSize.y), light);
                // Galeria solta (etapa de uma linha): um bolsinho no fim do túnel, como uma conta de colar (REQ-099).
                if (def.Kind != UpgradeKind.Chamber && layout.GroupOf(def.Id) == null)
                    hole[b].AddChamber(new Vector4(p.x, p.y, LooseGallerySize.x, LooseGallerySize.y), light);
                (def.Kind == UpgradeKind.Chamber ? main[b] : thin[b]).AddPath(layout.TunnelPoints(layout.Parent(def.Id), def.Id), light);
            }

            Transform layer = Layer(content, "Cavernas");
            var caves = new List<CaveGraphic>();
            // Só o vão na cor do ramo, sem parede clara nem território em volta (REQ-099, 2026-12-03: o contorno ficou estranho).
            for (int b = 0; b < count; b++)
            {
                UpgradeDomain domain = layout.Branches[b].Domain;
                Color fill = CaveFill(domain), lit = CaveLit(domain);
                caves.Add(BuildCave(layer, "RamoFino" + domain, thin[b], fill, lit, CaveGalleryWidth));
                caves.Add(BuildCave(layer, "Ramo" + domain, main[b], fill, lit, CaveTunnelWidth));
                caves.Add(BuildCave(layer, "Grupos" + domain, hole[b], fill, lit, GroupHoleWidth));
            }
            // A Câmara real é da colônia desde o começo: já nasce acesa, em terra neutra.
            var hall = new CavePieces();
            hall.AddChamber(new Vector4(0f, 0f, CaveHallSize.x, CaveHallSize.y), -1);
            BuildCave(layer, "Centro", hall, CaveLitNeutral, Color.clear, CaveTunnelWidth);
            return caves;
        }

        static CavePieces[] Pieces(int count)
        {
            var pieces = new CavePieces[count];
            for (int i = 0; i < count; i++)
                pieces[i] = new CavePieces();
            return pieces;
        }

        /// <summary>Salões e túneis de um pedaço da caverna, cada um com a luz que o acende.</summary>
        sealed class CavePieces
        {
            public readonly List<Vector4> Chambers = new List<Vector4>(), Tunnels = new List<Vector4>();
            public readonly List<int> ChamberLights = new List<int>(), TunnelLights = new List<int>(), TriangleLights = new List<int>();
            public readonly List<Vector2> Triangles = new List<Vector2>();

            public void AddTriangle(Vector2 a, Vector2 b, Vector2 c, int light)
            {
                Triangles.Add(a);
                Triangles.Add(b);
                Triangles.Add(c);
                TriangleLights.Add(light);
            }

            public void AddChamber(Vector4 chamber, int light)
            {
                Chambers.Add(chamber);
                ChamberLights.Add(light);
            }

            public void AddTunnel(Vector4 tunnel, int light)
            {
                Tunnels.Add(tunnel);
                TunnelLights.Add(light);
            }

            /// <summary>Curva em trechos retos curtos (pontos em sequência).</summary>
            public void AddPath(Vector2[] points, int light)
            {
                for (int k = 0; k + 1 < points.Length; k++)
                    AddTunnel(new Vector4(points[k].x, points[k].y, points[k + 1].x, points[k + 1].y), light);
            }
        }

        /// <summary>Ponto no meio do comprimento do caminho (onde vai o "Nv N" da ligação).</summary>
        static Vector2 Halfway(Vector2[] route)
        {
            float total = 0f;
            for (int i = 0; i + 1 < route.Length; i++)
                total += (route[i + 1] - route[i]).magnitude;
            float left = total * 0.5f;
            for (int i = 0; i + 1 < route.Length; i++)
            {
                float length = (route[i + 1] - route[i]).magnitude;
                if (left <= length && length > 0f)
                    return Vector2.Lerp(route[i], route[i + 1], left / length);
                left -= length;
            }
            return route[route.Length - 1];
        }

        static CaveGraphic BuildCave(Transform parent, string name, CavePieces pieces, Color color, Color litColor, float width)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CaveGraphic));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            Stretch(rect);
            var graphic = go.GetComponent<CaveGraphic>();
            graphic.color = color;
            graphic.raycastTarget = false;
            graphic.Set(pieces.Chambers.ToArray(), pieces.Tunnels.ToArray(), width, 0f);
            graphic.SetLighting(litColor, pieces.ChamberLights.ToArray(), pieces.TunnelLights.ToArray());
            graphic.SetTriangles(pieces.Triangles.ToArray(), pieces.TriangleLights.ToArray());
            graphic.SetSway(0f);
            graphic.SetSwell(width >= GroupHoleWidth ? GroupSwell : CaveSwell);
            graphic.SetRoundEnds(width < GroupHoleWidth);
            return graphic;
        }

        static Transform Layer(Transform content, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(content, false);
            Stretch((RectTransform)go.transform);
            return go.transform;
        }

        /// <summary>Posiciona no sistema do conteúdo da árvore (origem no centro do conteúdo, y para cima).</summary>
        static void PlaceInContent(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        static void ToContent(Component widget, Vector2 position, float scale)
        {
            var rect = (RectTransform)widget.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>Ligação de dependência pelo caminho dado (coordenadas do conteúdo, y para cima).</summary>
        static TunnelPathGraphic BuildPathLink(Transform parent, Vector2[] route)
        {
            var go = new GameObject("Ligacao", typeof(RectTransform), typeof(TunnelPathGraphic));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            var path = go.GetComponent<TunnelPathGraphic>();
            path.raycastTarget = false;
            path.SetPoints(route);
            return path;
        }
    }
}
