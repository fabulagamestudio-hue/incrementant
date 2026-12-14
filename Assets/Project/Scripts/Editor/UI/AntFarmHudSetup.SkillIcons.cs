using System.Collections.Generic;
using Fabula.Incrementant.Upgrades;
using UnityEditor;
using UnityEngine;

namespace Fabula.Incrementant.EditorTools.UI
{
    /// <summary>
    /// Ícones dos nós da tela Evolução (REQ-162 / ART-044, regra aprovada pelo desenvolvedor em 2026-12-08): o ícone
    /// principal mostra quem ganha a melhoria (classe, sala, equipamento, colônia) e o selo no canto inferior esquerdo do
    /// losango mostra o tipo de efeito. As colunas continuam por região. Arte em <c>Art/UI/Sprites/skilltree</c> (pixel
    /// perfect, gerada por <c>Source~/SkillTreeIcons/pixelize.py</c>).
    /// </summary>
    public static partial class AntFarmHudSetup
    {
        const string SkillIcons = "skilltree/";
        const string BadgeBack = SkillIcons + "badge_back";
        // Centro do selo em relação ao centro do nó (unidades do nó a PixelScale 2), encostado na borda inferior esquerda do
        // losango, como na prancha aprovada (legibility_test.py); o cadeado fica no canto oposto.
        static readonly Vector2 BadgeOffset = new Vector2(-20, -24);

        // Donos que não são classe nem sala com ícone próprio.
        const string Colony = "owner_colony", Larva = "owner_larva", Aphid = "owner_aphid",
                     Tool = "owner_tool", Weapon = "owner_weapon", Armor = "owner_armor";

        /// <summary>Classe liberada por cada nó da rainha (a cozinheira e a médica usam os ícones da HUD, sem versão pixel).</summary>
        static readonly Dictionary<string, string> ClassOwners = new Dictionary<string, string>
        {
            ["F0"] = "class_cutter", ["J0"] = "class_gardener", ["L0"] = "class_carrier", ["E0"] = "class_digger",
            ["N0"] = "class_nurse", ["W0"] = "class_waste", ["S0"] = "class_soldier", ["K0"] = "class_spitter",
            ["Z0"] = "class_farmer", ["U0"] = "class_smelter", ["H0"] = "class_smith", ["C0"] = "icons/cook", ["M0"] = "icons/medic",
        };

        /// <summary>Salas sem ícone de sala na leva aprovada: ficam com o ícone da HUD que já as representava.</summary>
        static readonly Dictionary<string, string> RoomFallback = new Dictionary<string, string>
        {
            ["HO"] = "icons/hospital", ["MI"] = "icons/equip_ore", ["FU"] = "icons/equip_smelter", ["FO"] = "icons/equip_forge",
            ["AF"] = "icons/equip_armory", ["AR"] = "icons/equip_wardrobe",
        };

        /// <summary>Dono e selo por linha (três letras) ou por câmara avulsa. Selo null = nó sem selo (entrada de grupo).</summary>
        static readonly Dictionary<string, (string owner, string badge)> NodeIcons = new Dictionary<string, (string, string)>
        {
            // Rainha: melhorias globais (todas as formigas) e a linha Mais salas, pela Câmara real.
            ["RVL"] = (Colony, "move_speed"), ["RQB"] = (Colony, "ant_speed"), ["RDF"] = (Colony, "defense"),
            ["RAT"] = (Colony, "damage"), ["RVD"] = (Colony, "health"), ["TSL"] = ("room_QR", "more_rooms"),
            // Operária comum (o formigueiro como dono: não há ícone da operária na leva aprovada).
            ["OP"] = (Colony, "move_speed"), ["OQ"] = (Colony, null), ["OL"] = (Colony, null),
            ["OQF"] = (Colony, "ant_speed"), ["OQC"] = (Colony, "ant_speed"), ["OQB"] = (Colony, "ant_speed"),
            ["OCF"] = (Colony, "load"), ["OCA"] = (Colony, "load"), ["OCT"] = (Colony, "load"), ["VO"] = (Colony, "cheap_egg"),
            // Fortificação: o material que a câmara libera no pincel.
            ["FT"] = ("icons/fortify_earth", "new_ability"), ["FP"] = ("icons/fortify_stone", "new_ability"),
            ["FM"] = ("icons/fortify_copper", "new_ability"),
            // Carregadora, cortadeira, escavadora.
            ["LCF"] = ("class_carrier", "load"), ["LCA"] = ("class_carrier", "load"), ["LCT"] = ("class_carrier", "load"),
            ["VL"] = ("class_carrier", "cheap_egg"),
            ["FQF"] = ("class_cutter", "ant_speed"), ["FQC"] = ("class_cutter", "ant_speed"), ["VF"] = ("class_cutter", "cheap_egg"),
            ["EQB"] = ("class_digger", "ant_speed"), ["ECT"] = ("class_digger", "load"), ["ER"] = ("class_digger", "new_ability"),
            ["ERQ"] = ("class_digger", "ant_speed"), ["VE"] = ("class_digger", "cheap_egg"),
            // Aproveitamento dos blocos: provisório até os ícones dos blocos recortados do atlas (pendência do REQ-162).
            ["BL"] = ("class_digger", null),
            ["BTE"] = ("class_digger", "block_salvage"), ["BTS"] = ("class_digger", "block_salvage"),
            ["BGR"] = ("class_digger", "block_salvage"), ["BAR"] = ("class_digger", "block_salvage"),
            ["BAD"] = ("class_digger", "block_salvage"), ["BSE"] = ("class_digger", "block_salvage"),
            ["BRO"] = ("class_digger", "block_salvage"), ["BCO"] = ("class_digger", "block_salvage"),
            ["BFE"] = ("class_digger", "block_salvage"), ["BOU"] = ("class_digger", "block_salvage"),
            // Berçário, cuidadora e escola.
            ["VCC"] = ("room_BE", "capacity"), ["VEF"] = ("room_BE", "capacity"),
            ["NCR"] = ("class_nurse", "capacity"), ["NQC"] = ("class_nurse", "ant_speed"), ["NOV"] = (Larva, "yield"),
            ["NAL"] = (Larva, "save"), ["VN"] = ("class_nurse", "cheap_egg"),
            ["ETM"] = ("room_ES", "capacity"), ["EQT"] = ("room_ES", "room_speed"), ["EMS"] = ("class_nurse", "capacity"),
            ["EME"] = ("room_ES", "save"),
            // Jardineira.
            ["JNR"] = ("class_gardener", "yield"), ["JPL"] = ("class_gardener", "save"), ["JQC"] = ("class_gardener", "room_speed"),
            ["JAG"] = ("class_gardener", "yield"), ["JQO"] = ("class_gardener", "room_speed"), ["VJ"] = ("class_gardener", "cheap_egg"),
            // Soldado, cuspideira e o dedo do jogador.
            ["SPT"] = ("class_soldier", "new_ability"), ["SDN"] = ("class_soldier", "damage"), ["SVD"] = ("class_soldier", "health"),
            ["SRG"] = ("class_soldier", "heal"), ["SVB"] = ("class_soldier", "move_speed"), ["VS"] = ("class_soldier", "cheap_egg"),
            ["KPT"] = ("class_spitter", "new_ability"), ["KDN"] = ("class_spitter", "damage"), ["KCD"] = ("class_spitter", "ant_speed"),
            ["KAL"] = ("class_spitter", "range"), ["KVD"] = ("class_spitter", "health"), ["VK"] = ("class_spitter", "cheap_egg"),
            ["DDN"] = ("icons/hand_index_up", "damage"),
            // Lixeira.
            ["WCF"] = ("class_waste", "capacity"), ["WRT"] = ("class_waste", "room_speed"), ["WDS"] = ("class_waste", "ant_speed"),
            ["WCR"] = ("class_waste", "load"), ["VW"] = ("class_waste", "cheap_egg"),
            // Fazendeira e os pulgões da fazenda.
            ["ZOR"] = ("class_farmer", "ant_speed"), ["ZVL"] = ("class_farmer", "move_speed"), ["ZCG"] = ("class_farmer", "yield"),
            ["VZ"] = ("class_farmer", "cheap_egg"), ["ARB"] = (Aphid, "room_speed"), ["ANH"] = (Aphid, "room_speed"),
            // Fundidora e ferreira.
            ["UVL"] = ("class_smelter", "move_speed"), ["UFO"] = ("class_smelter", "room_speed"), ["UCG"] = ("class_smelter", "load"),
            ["UEC"] = ("class_smelter", "save"), ["VU"] = ("class_smelter", "cheap_egg"),
            ["HVL"] = ("class_smith", "move_speed"), ["HMA"] = ("class_smith", "room_speed"), ["HAP"] = ("class_smith", "save"),
            ["VH"] = ("class_smith", "cheap_egg"),
            // Equipamento.
            ["EAF"] = (Tool, "ant_speed"), ["ERO"] = (Tool, "ant_speed"), ["EGU"] = (Weapon, "damage"), ["EVA"] = (Weapon, "heal"),
            ["EBL"] = (Armor, "defense"), ["EES"] = (Armor, "mirror"),
            // Cozinheira e médica.
            ["CVL"] = ("icons/cook", "move_speed"), ["CMX"] = ("icons/cook", "room_speed"), ["CTP"] = ("icons/cook", "yield"),
            ["CEC"] = ("icons/cook", "save"), ["VC"] = ("icons/cook", "cheap_egg"),
            ["MVL"] = ("icons/medic", "move_speed"), ["MRP"] = ("icons/medic", "room_speed"), ["MDE"] = ("icons/medic", "save"),
            ["VM"] = ("icons/medic", "cheap_egg"),
        };

        /// <summary>Chave do sprite do dono (relativa a <c>Art/UI/Sprites</c>) e do selo (null = sem selo) de um nó.</summary>
        static (string owner, string badge) NodeIcon(UpgradeDef def)
        {
            if (def.Unlocks.HasValue)
                return (RoomIcon(def.Id), Badge("new_room"));
            if (def.QueenNode.HasValue && ClassOwners.TryGetValue(def.Id, out string cls))
                return (Owner(cls), Badge("new_class"));
            string line = UpgradeCatalog.LineOf(def.Id);
            // Linhas de área (REQ-124): "XDA3" é a etapa 3 da área do ambiente que a câmara DA libera.
            if (line != null && line.StartsWith(UpgradeCatalog.AreaLinePrefix))
                return (RoomIcon(line.Substring(UpgradeCatalog.AreaLinePrefix.Length)), Badge("area"));
            if ((line != null && NodeIcons.TryGetValue(line, out var entry)) || NodeIcons.TryGetValue(def.Id, out entry))
                return (Owner(entry.owner), entry.badge == null ? null : Badge(entry.badge));
            Debug.LogWarning($"[AntFarmHudSetup] Nó {def.Id} sem ícone de dono na tabela de AntFarmHudSetup.SkillIcons; usando a colônia.");
            return (Owner(Colony), null);
        }

        static string RoomIcon(string roomId) =>
            RoomFallback.TryGetValue(roomId, out string fallback) ? fallback : SkillIcons + "room_" + roomId;

        static string Owner(string key) => key.Contains("/") ? key : SkillIcons + key;

        static string Badge(string key) => SkillIcons + "badge_" + key;

        /// <summary>
        /// Tamanho do ícone no nó: o pixel perfect fica em PixelScale inteiro (16 px → 32, 22 px → 44, 11 px → 22, como na
        /// prancha aprovada); os ícones da HUD (40 px, sem versão pixel) mantêm o tamanho de antes (galeria 32, câmara 44).
        /// </summary>
        static float NodeIconSize(string key, bool gallery)
        {
            if (key.StartsWith(SkillIcons))
            {
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Sprites}/{key}.png");
                if (sprite != null)
                    return sprite.rect.width * PixelScale;
            }
            return gallery ? 32 : 44;
        }
    }
}
