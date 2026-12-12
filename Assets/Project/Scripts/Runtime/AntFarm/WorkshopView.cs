using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Desenho dos fornos da fundição, das bigornas da forja (REQ-114, etapa 5 do documento 51) e das estações da cozinha
    /// (REQ-118) e das camas do hospital (REQ-145). Só visual: as 6 células de
    /// cada estrutura continuam com o material delas e este componente desenha por cima o bloco 3 × 2 da folha
    /// <c>Art/Workshop/WorkshopStructures.png</c> (8 texels por célula), na versão de piso ou de parede (a parede da direita é a
    /// da esquerda espelhada). Na boca vão os sprites de item das formigas (minério, barra, equipamento); o lugar em obra
    /// mostra o contorno tracejado e os itens que faltam, com um ponto por unidade.
    /// </summary>
    public sealed class WorkshopView : MonoBehaviour
    {
        [Tooltip("Folha gerada por Art/Workshop/Source~/workshop_structures.py (384 x 48, Point, sem compressão). Vazio: nada é desenhado.")]
        [SerializeField] Texture2D _sheet;
        [Tooltip("Minério na boca do forno: cobre, ferro e ouro (Art/Ants/Item_*Ore, os mesmos da boca da formiga).")]
        [SerializeField] Sprite[] _oreSprites = new Sprite[0];
        [Tooltip("Ferramenta, arma e armadura em cobre, ferro e ouro (9) e as 3 barras no fim (Art/Ants/Item_<Metal><Tipo> e Item_<Metal>Bar), a mesma lista da AntSwarmView.")]
        [SerializeField] Sprite[] _equipSprites = new Sprite[0];
        [Tooltip("Na frente do terreno, atrás dos canteiros (CultivationView 7), das crias (8) e das formigas (10). O que vai na boca fica um acima.")]
        [SerializeField] int _sortingOrder = 6;
        [Tooltip("Quadros por segundo do fogo do forno aceso e das faíscas da bigorna.")]
        [SerializeField, Min(0.5f)] float _flickerFps = 5f;
        [Tooltip("Tamanho dos ícones dos itens que faltam no lugar em obra (1 = uma célula).")]
        [SerializeField, Range(0.3f, 1f)] float _iconScale = 0.75f;
        [Tooltip("Brilho do minério derretendo no forno aceso (pulsa entre branco e esta cor).")]
        [SerializeField] Color _meltColor = new Color(1f, 0.62f, 0.32f, 1f);
        [Tooltip("Vapor da estação da cozinha enquanto alguém cozinha (cor e transparência).")]
        [SerializeField] Color _steamColor = new Color(1f, 1f, 1f, 0.7f);

        // Folha: as mesmas medidas de workshop_structures.py (linha 0 da imagem em cima; a Unity conta de baixo).
        const int Cell = 8;
        const int FloorW = 3 * Cell, FloorH = 2 * Cell, WallW = 2 * Cell, WallH = 3 * Cell;
        const int FurnaceEmpty = 0, FurnaceFuel = 1, FurnaceLit = 2, AnvilFrame = 4, SiteFrame = 7;
        // A estação só fica solta na sala (de pé): tem só o quadro de piso.
        const int StoveEmpty = 8, StoveLoaded = 9, StoveCooking = 10, WallFrames = SiteFrame + 1;
        // A cama do hospital (REQ-145) também; em obra, o contorno com pedra, areia e nutriente.
        const int BedFrame = 12;
        // Berço do berçário, carteira da Escola e baia da fazenda (REQ-197): só piso, como a cama.
        const int CribFrame = 13, DeskFrame = 14, StallFrame = 15, FloorFrames = 16;
        const int IconStone = 0, IconSand = 1, IconWater = 2, IconOre = 3, IconSpark = 4, IconPip = 6, IconSteam = 7, IconNutrient = 9;
        /// <summary>Altura da face da bigorna acima do pé da célula da boca (a linha 1 da fileira de cima), em células.</summary>
        const float AnvilFace = 1f - 1f / Cell;

        Sprite[] _floor, _wall, _icons;
        Sprite _pip;
        Texture2D _builtFrom;
        readonly List<SpriteRenderer> _renderers = new List<SpriteRenderer>();
        int _used;

        public bool HasArt => _sheet != null;

        /// <param name="origin">Posição do mundo da célula (0, 0), a mesma usada pelas formigas.</param>
        public void Render(AntColony colony, Vector3 origin, float time)
        {
            _used = 0;
            if (_sheet != null && colony != null)
            {
                if (_builtFrom != _sheet)
                    BuildSprites();
                int flicker = Mathf.FloorToInt(time * _flickerFps) & 1;
                foreach (Furnace f in colony.Furnaces)
                    DrawFurnace(f, origin, time, flicker);
                foreach (Anvil a in colony.Anvils)
                    DrawAnvil(a, origin, time, flicker);
                foreach (Stove s in colony.Stoves)
                    DrawStove(s, origin, time, flicker);
                foreach (Bed b in colony.Beds)
                    DrawBed(b, origin, time);
                foreach (Crib c in colony.Cribs)
                    DrawCrib(c, origin, time);
                foreach (Desk d in colony.Desks)
                    DrawDesk(d, origin, time);
                foreach (AphidStall s in colony.StallSites)
                    DrawStall(s, origin, time);
            }
            for (int i = _used; i < _renderers.Count; i++)
            {
                if (_renderers[i].gameObject.activeSelf)
                    _renderers[i].gameObject.SetActive(false);
            }
        }

        void DrawFurnace(Furnace f, Vector3 origin, float time, int flicker)
        {
            if (!f.Built)
            {
                DrawSite(f.Mouth, f.Side, origin, time, (int)f.Need,
                         (IconStone, Furnace.StoneCost - f.Stone, (int)FurnaceNeed.Stone),
                         (IconSand, Furnace.SandCost - f.Sand, (int)FurnaceNeed.Sand),
                         (IconWater, Furnace.WaterCost - f.Water, (int)FurnaceNeed.Water));
                return;
            }
            int frame = f.Lit ? FurnaceLit + flicker : f.Fuel ? FurnaceFuel : FurnaceEmpty;
            DrawBody(frame, f.Mouth, f.Side, origin);
            Vector3 mouth = origin + new Vector3(f.MouthX + 0.5f, f.MouthY + 0.5f, 0f);
            if (f.Bar != CellMaterial.Empty)
            {
                FurnaceItem(f.Bar, mouth, Color.white, f.Side);
                if (f.BarCount > 1) // só as conversões rendem mais de 1; a barra de minério fica sem ponto
                    Pips(mouth + new Vector3(0f, -0.36f, 0f), f.BarCount);
            }
            else if (f.Ore != CellMaterial.Empty)
            {
                Color tint = f.Lit ? Color.Lerp(Color.white, _meltColor, 0.5f + 0.5f * Mathf.Sin(time * 4f)) : Color.white;
                FurnaceItem(f.Ore, mouth, tint, f.Side);
            }
        }

        /// <summary>
        /// Carga ou produto na boca do forno. As conversões do REQ-151 (pedaço de planta, terra e pedra) não têm sprite
        /// próprio: usam o ícone de pedra, tingido pela cor do material (arte provisória).
        /// </summary>
        void FurnaceItem(CellMaterial material, Vector3 mouth, Color tint, FurnaceSide side)
        {
            Sprite sprite = ItemSprite(material);
            if (sprite == null && (WorkshopProduction.IsFurnaceInput(material) || WorkshopProduction.IsFurnaceOutput(material)))
            {
                sprite = _icons[IconStone];
                if (material != CellMaterial.Rock)
                    tint *= (Color)CellMaterials.BaseColor(material);
            }
            Item(sprite, mouth, tint, side);
        }

        void DrawAnvil(Anvil a, Vector3 origin, float time, int flicker)
        {
            if (!a.Built)
            {
                DrawSite(a.Mouth, a.Side, origin, time, (int)a.Need,
                         (IconStone, Anvil.StoneCost - a.Stone, (int)AnvilNeed.Stone),
                         (IconOre, a.Metal == CellMaterial.Empty ? 1 : 0, (int)AnvilNeed.Ore),
                         (IconWater, Anvil.WaterCost - a.Water, (int)AnvilNeed.Water));
                return;
            }
            DrawBody(AnvilFrame + Mathf.Clamp(a.Tier, 0, 2), a.Mouth, a.Side, origin);
            // O que está na boca fica em cima da face da bigorna.
            Vector3 face = origin + new Vector3(a.MouthX + 0.5f, a.MouthY + AnvilFace, 0f);
            Vector3 onFace = face + new Vector3(0f, 0.4f, 0f);
            if (a.Item == CellMaterial.Sand)
            {
                Item(_icons[IconSand], onFace, Color.white, a.Side);
                if (a.ItemCount > 1)
                    Pips(onFace + new Vector3(0f, 0.42f, 0f), a.ItemCount);
            }
            else if (a.Item != CellMaterial.Empty)
                Item(ItemSprite(a.Item), onFace, Color.white, a.Side);
            else if (a.HoldsStone)
                Item(_icons[IconStone], onFace, a.Hot ? Color.Lerp(Color.white, _meltColor, 0.6f) : Color.white, a.Side);
            else if (a.Bars > 0 && a.BarMetal != CellMaterial.Empty)
            {
                Sprite bar = ItemSprite(Equipment.BarOf(Mathf.Max(0, Equipment.TierOf(a.BarMetal))));
                if (a.Bars > 1)
                    Item(bar, onFace + new Vector3(-0.2f, -0.1f, 0f), Color.white, a.Side);
                Item(bar, onFace + (a.Bars > 1 ? new Vector3(0.2f, 0.05f, 0f) : Vector3.zero),
                     a.Hot ? Color.Lerp(Color.white, _meltColor, 0.6f) : Color.white, a.Side);
            }
            if (a.Hammering)
            {
                SpriteRenderer spark = Next(_icons[IconSpark + flicker], Color.white, _sortingOrder + 2);
                spark.transform.position = face + new Vector3(0f, 0.55f, 0f);
                spark.transform.localScale = Vector3.one;
                spark.flipX = ((int)(time * _flickerFps) & 2) != 0;
            }
        }

        void DrawStove(Stove s, Vector3 origin, float time, int flicker)
        {
            if (!s.Built)
            {
                DrawSite(s.Mouth, s.Side, origin, time, (int)s.Need,
                         (IconStone, Stove.StoneCost - s.Stone, (int)StoveNeed.BuildStone),
                         (IconSand, Stove.SandCost - s.BuildSand, (int)StoveNeed.BuildSand),
                         (IconWater, Stove.WaterCost - s.BuildWater, (int)StoveNeed.BuildWater));
                return;
            }
            // Panela com algo dentro desde o primeiro item da carga; cozinhando só com alguém mexendo ao lado.
            int frame = s.Cooking ? StoveCooking + flicker : s.Sand || s.Water || s.Nutrient ? StoveLoaded : StoveEmpty;
            DrawBody(frame, s.Mouth, s.Side, origin);
            if (!s.Cooking)
                return;
            SpriteRenderer steam = Next(_icons[IconSteam + flicker], _steamColor, _sortingOrder + 2);
            steam.transform.position = origin + new Vector3(s.MouthX + 0.5f, s.MouthY + 0.5f + 0.75f + 0.1f * Mathf.Sin(time * 3f), 0f);
            steam.transform.localScale = Vector3.one;
            steam.flipX = false;
        }

        void DrawBed(Bed b, Vector3 origin, float time)
        {
            if (b.Built)
            {
                DrawBody(BedFrame, b.Mouth, FurnaceSide.Room, origin);
                return;
            }
            DrawSite(b.Mouth, FurnaceSide.Room, origin, time, (int)b.Need,
                     (IconStone, Bed.StoneCost - b.Stone, (int)BedNeed.Stone),
                     (IconSand, Bed.SandCost - b.Sand, (int)BedNeed.Sand),
                     (IconNutrient, Bed.NutrientCost - b.Nutrient, (int)BedNeed.Nutrient));
        }

        /// <summary>
        /// Berço do berçário (REQ-196; arte do REQ-197: banheira acolchoada com os ninhos nas pontas, onde a BroodView deita a
        /// cria). Em obra, o contorno com a folha (ícone do nutriente, verde) e a terra fofa (ícone da areia, marrom).
        /// </summary>
        void DrawCrib(Crib c, Vector3 origin, float time)
        {
            if (c.Built)
            {
                DrawBody(CribFrame, c.Mouth, FurnaceSide.Room, origin);
                return;
            }
            DrawSite(c.Mouth, FurnaceSide.Room, origin, time, (int)c.Need,
                     (IconNutrient, Crib.LeafCost - c.Leaf, (int)CribNeed.Leaf, _cribLeafTint),
                     (IconSand, Crib.SoilCost - c.Soil, (int)CribNeed.Soil, _cribSoilTint));
        }

        static readonly Color _cribLeafTint = new Color(0.55f, 0.95f, 0.45f, 1f);
        static readonly Color _cribSoilTint = new Color(0.7f, 0.5f, 0.32f, 1f);

        /// <summary>
        /// Carteira da Escola (REQ-196, etapa 2; arte do REQ-197: mesa de pedra com lousinha e banco de serapilheira). Em obra, o
        /// contorno com a pedra (ícone da pedra) e a serapilheira (ícone do nutriente, castanho).
        /// </summary>
        void DrawDesk(Desk d, Vector3 origin, float time)
        {
            if (d.Built)
            {
                DrawBody(DeskFrame, d.Mouth, FurnaceSide.Room, origin);
                return;
            }
            DrawSite(d.Mouth, FurnaceSide.Room, origin, time, (int)d.Need,
                     (IconStone, Desk.StoneCost - d.Stone, (int)DeskNeed.Stone, Color.white),
                     (IconNutrient, Desk.LitterCost - d.Litter, (int)DeskNeed.Litter, _deskLitterTint));
        }

        /// <summary>
        /// Baia da fazenda de pulgões (REQ-196, etapa 3; arte do REQ-197: cerca trançada com o lugar do pulgão aberto no meio de
        /// cima). Os cochos, itens guardados nos cantos de baixo, aparecem pelo miolo transparente; em obra, o contorno com a areia
        /// e a água.
        /// </summary>
        void DrawStall(AphidStall s, Vector3 origin, float time)
        {
            if (s.Built)
            {
                DrawBody(StallFrame, s.Mouth, FurnaceSide.Room, origin);
                return;
            }
            DrawSite(s.Mouth, FurnaceSide.Room, origin, time, (int)s.Need,
                     (IconSand, AphidStall.SandCost - s.Sand, (int)StallNeed.Sand),
                     (IconWater, AphidStall.WaterCost - s.Water, (int)StallNeed.Water));
        }

        static readonly Color _deskLitterTint = new Color(0.78f, 0.55f, 0.3f, 1f);

        /// <summary>Bloco 3 × 2 da estrutura, centrado nas 6 células (a frente na borda do vão).</summary>
        void DrawBody(int frame, Vector2Int mouth, FurnaceSide side, Vector3 origin) => DrawBody(frame, mouth, side, origin, Color.white);

        void DrawBody(int frame, Vector2Int mouth, FurnaceSide side, Vector3 origin, Color tint)
        {
            bool floor = WorkshopSite.IsUpright(side);
            SpriteRenderer body = Next(floor ? _floor[frame] : _wall[frame], tint, _sortingOrder);
            body.transform.position = Center(mouth, side, origin);
            body.transform.localScale = Vector3.one;
            body.flipX = side == FurnaceSide.RightWall;
        }

        /// <summary>Lugar em obra: contorno tracejado e, em cada célula da frente, o ícone de um item que falta com um ponto por unidade.</summary>
        void DrawSite(Vector2Int mouth, FurnaceSide side, Vector3 origin, float time, int need,
                      params (int icon, int missing, int need)[] items)
        {
            var tinted = new (int icon, int missing, int need, Color tint)[items.Length];
            for (int k = 0; k < items.Length; k++)
                tinted[k] = (items[k].icon, items[k].missing, items[k].need, Color.white);
            DrawSite(mouth, side, origin, time, need, tinted);
        }

        /// <summary>Como o outro, com a cor de cada ícone (itens sem ícone próprio na folha, como a folha e a terra do berço).</summary>
        void DrawSite(Vector2Int mouth, FurnaceSide side, Vector3 origin, float time, int need,
                      params (int icon, int missing, int need, Color tint)[] items)
        {
            bool floor = WorkshopSite.IsUpright(side);
            SpriteRenderer outline = Next(floor ? _floor[SiteFrame] : _wall[SiteFrame], Color.white, _sortingOrder);
            outline.transform.position = Center(mouth, side, origin);
            outline.transform.localScale = Vector3.one;
            outline.flipX = false;
            for (int k = 0; k < items.Length; k++)
            {
                (int icon, int missing, int itemNeed, Color tint) = items[k];
                if (missing <= 0)
                    continue;
                Vector2Int cell = WorkshopSite.Cell(mouth, side, k);
                Vector3 center = origin + new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f);
                // O item que as formigas buscam agora pulsa; os outros esperam a vez, mais apagados.
                bool next = itemNeed == need;
                float pulse = next ? 1f + 0.08f * Mathf.Sin(time * 5f) : 1f;
                SpriteRenderer r = Next(_icons[icon], new Color(tint.r, tint.g, tint.b, next ? 1f : 0.55f), _sortingOrder + 1);

                r.transform.position = center + new Vector3(0f, 0.1f, 0f);
                r.transform.localScale = Vector3.one * (_iconScale * pulse);
                r.flipX = false;
                Pips(center + new Vector3(0f, -0.36f, 0f), missing);
            }
        }

        /// <summary>
        /// Uma fileira de pontos centrada em <paramref name="center"/>, um por unidade: o que falta na obra ou os produtos
        /// das conversões (5 por carga) que ainda estão na boca.
        /// </summary>
        void Pips(Vector3 center, int count)
        {
            for (int p = 0; p < count; p++)
            {
                SpriteRenderer pip = Next(_pip, Color.white, _sortingOrder + 1);
                pip.transform.position = center + new Vector3((p - (count - 1) * 0.5f) * 0.3f, 0f, 0f);
                pip.transform.localScale = Vector3.one;
                pip.flipX = false;
            }
        }

        void Item(Sprite sprite, Vector3 position, Color color, FurnaceSide side)
        {
            if (sprite == null)
                return;
            SpriteRenderer r = Next(sprite, color, _sortingOrder + 1);
            r.transform.position = position;
            r.transform.localScale = Vector3.one;
            r.flipX = side == FurnaceSide.RightWall;
        }

        /// <summary>Centro das 6 células: a boca recuada meia célula para dentro da borda.</summary>
        static Vector3 Center(Vector2Int mouth, FurnaceSide side, Vector3 origin)
        {
            Vector2 c = mouth + new Vector2(0.5f, 0.5f) - (Vector2)WorkshopSite.Normal(side) * 0.5f;
            return origin + new Vector3(c.x, c.y, 0f);
        }

        /// <summary>Sprite do minério, da barra ou do equipamento (a mesma ordem da AntSwarmView), ou null se falta.</summary>
        Sprite ItemSprite(CellMaterial material)
        {
            if (CellMaterials.IsOre(material))
            {
                int ore = (int)material - (int)CellMaterial.CopperOre;
                return ore < _oreSprites.Length ? _oreSprites[ore] : null;
            }
            int tier = Mathf.Max(0, Equipment.TierOf(material));
            EquipKind kind = Equipment.KindOf(material);
            int index = kind == EquipKind.None
                ? Equipment.IsBar(material) ? 3 * Equipment.Tiers + tier : -1
                : ((int)kind - 1) * Equipment.Tiers + tier;
            return index >= 0 && index < _equipSprites.Length ? _equipSprites[index] : null;
        }

        SpriteRenderer Next(Sprite sprite, Color color, int order)
        {
            if (_used == _renderers.Count)
            {
                var go = new GameObject($"Workshop_{_renderers.Count:000}");
                go.transform.SetParent(transform, false);
                _renderers.Add(go.AddComponent<SpriteRenderer>());
            }
            SpriteRenderer renderer = _renderers[_used++];
            if (!renderer.gameObject.activeSelf)
                renderer.gameObject.SetActive(true);
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            renderer.transform.localRotation = Quaternion.identity;
            return renderer;
        }

        // ---------------------------------------------------------------- folha

        void BuildSprites()
        {
            _builtFrom = _sheet;
            _floor = new Sprite[FloorFrames];
            _wall = new Sprite[WallFrames];
            for (int i = 0; i < FloorFrames; i++)
                _floor[i] = Slice(i * FloorW, 0, FloorW, FloorH, $"WorkshopFloor_{i}");
            for (int i = 0; i < WallFrames; i++)
                _wall[i] = Slice(i * WallW, FloorH, WallW, WallH, $"WorkshopWall_{i}");
            _icons = new Sprite[IconNutrient + 1];
            for (int i = 0; i < _icons.Length; i++)
                _icons[i] = Slice(i * Cell, FloorH + WallH, Cell, Cell, $"WorkshopIcon_{i}");
            _pip = Slice(IconPip * Cell, FloorH + WallH, 2, 2, "WorkshopPip");
        }

        /// <summary>Recorte da folha a partir do canto de cima à esquerda (como o gerador), pivô no centro, 8 texels por célula.</summary>
        Sprite Slice(int x, int yFromTop, int w, int h, string spriteName)
        {
            var rect = new Rect(x, _sheet.height - yFromTop - h, w, h);
            Sprite sprite = Sprite.Create(_sheet, rect, new Vector2(0.5f, 0.5f), Cell, 0, SpriteMeshType.FullRect);
            sprite.name = spriteName;
            return sprite;
        }

        void OnValidate() => _builtFrom = null;
    }
}
