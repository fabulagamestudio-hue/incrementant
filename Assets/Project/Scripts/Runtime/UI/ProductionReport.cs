using System.Collections.Generic;
using System.Text;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using Fabula.Incrementant.World;

namespace Fabula.Incrementant.UI
{
    /// <summary>Selo de uma linha da aba Produção (REQ-231), do melhor ao pior; a seção parada no painel é <see cref="Off"/>.</summary>
    public enum ProductionState : byte { Working, Waiting, Warning, Blocked, Off }

    /// <summary>Uma linha da aba Produção: o que a seção faz agora, o que pede e o selo.</summary>
    public sealed class ProductionRow
    {
        public WorkSection Section;
        /// <summary>Tem pedido, gente trabalhando ou estrutura em andamento; sem isso, a linha fica escondida.</summary>
        public bool HasRequest;
        public ProductionState State;
        /// <summary>Coluna AGORA.</summary>
        public string Now;
        /// <summary>Coluna PRECISA, em texto rico: quanto falta de cada item e, entre parênteses, quanto há guardado (vermelho se nada).</summary>
        public string Needs;
        /// <summary>Coluna FORMIGAS: quantas estão na seção e, quando a colônia conta a demanda, quantas ela poderia ocupar.</summary>
        public string Ants;
    }

    /// <summary>Uma linha da ficha da seção: uma estrutura (forno, baia, berço...) ou um dado da seção.</summary>
    public struct ProductionDetail
    {
        public string Name;
        public string Text;
        /// <summary>Parte feita do trabalho em curso (0 a 1); negativo = sem barra.</summary>
        public float Progress;
        /// <summary>O texto sai em vermelho: o pedido não tem item guardado.</summary>
        public bool Red;
    }

    /// <summary>
    /// Dados da aba Produção do painel da colônia (REQ-231, mockup aprovado no REQ-230): uma linha por seção da fila do
    /// Trabalho (<see cref="WorkPolicy.Jobs"/>) e a ficha da seção escolhida, com cada forno, bigorna, estação, cama, baia,
    /// berço e carteira. Só lê a <see cref="AntColony"/>; quem desenha é o <see cref="ColonyPanel"/>. Regras: HudGuide, "Produção".
    /// </summary>
    public sealed class ProductionReport
    {
        /// <summary>Itens que as estruturas e as seções pedem (a coluna PRECISA).</summary>
        public enum Item : byte { Stone, Sand, Water, Litter, Ore, Leaf, Soil, Nutrient, Bar, Plant }

        static readonly int ItemCount = System.Enum.GetValues(typeof(Item)).Length;

        /// <summary>Linhas indexadas pelo valor da seção (só as de <see cref="WorkPolicy.Jobs"/> são preenchidas).</summary>
        public readonly ProductionRow[] Rows = new ProductionRow[WorkPolicy.Count];

        readonly int[] _need = new int[ItemCount];
        readonly StringBuilder _text = new StringBuilder(128);

        public ProductionReport()
        {
            foreach (WorkSection section in WorkPolicy.Jobs)
                Rows[(int)section] = new ProductionRow { Section = section };
        }

        /// <summary>Refaz as linhas com o estado de agora.</summary>
        public void Build(AntColony colony, PixelGrid grid)
        {
            foreach (WorkSection section in WorkPolicy.Jobs)
                BuildRow(colony, grid, Rows[(int)section]);
        }

        // ------------------------------------------------------------------ linhas

        void BuildRow(AntColony colony, PixelGrid grid, ProductionRow row)
        {
            WorkSection section = row.Section;
            System.Array.Clear(_need, 0, _need.Length);
            int workers = colony.WorkersIn(section), wanted = colony.SectionWanted(section);
            int active = 0, pending = 0;
            row.Now = NowText(colony, grid, section, ref active, ref pending);
            row.Needs = NeedsText(colony, grid, out bool anyNeed, out bool allRed, out bool anyRed);
            row.Ants = wanted > 0 ? workers + "/" + wanted : workers.ToString();
            row.HasRequest = colony.HasSectionRoom(section) && (wanted > 0 || workers > 0 || active > 0 || pending > 0);
            if (!colony.Work.IsEnabled(section))
                row.State = ProductionState.Off;
            else if (workers > 0 || active > 0)
                row.State = anyRed ? ProductionState.Warning : ProductionState.Working;
            else if (anyNeed && allRed)
                row.State = ProductionState.Blocked;
            else if (anyRed || colony.Work.LimitOf(section) == 0 && row.HasRequest)
                row.State = ProductionState.Warning;
            else
                row.State = ProductionState.Waiting;
        }

        /// <summary>
        /// Coluna AGORA; nas seções de estrutura também soma os pedidos (<see cref="_need"/>, inclusive os que já têm formiga a
        /// caminho) e o que está em andamento.
        /// </summary>
        string NowText(AntColony colony, PixelGrid grid, WorkSection section, ref int active, ref int pending)
        {
            int built = 0, total;
            switch (section)
            {
                case WorkSection.Furnace:
                    total = colony.Furnaces.Count;
                    foreach (Furnace f in colony.Furnaces)
                    {
                        built += f.Built ? 1 : 0;
                        active += f.Lit ? 1 : 0;
                        pending += NeedOf(colony, f, out Item item, out int count) ? Add(item, count) : 0;
                    }
                    return Loc.T("colony.prod.now.furnace", built, total, active);
                case WorkSection.Anvil:
                    total = colony.Anvils.Count;
                    foreach (Anvil a in colony.Anvils)
                    {
                        built += a.Built ? 1 : 0;
                        active += a.Hot ? 1 : 0;
                        pending += NeedOf(colony, a, out Item item, out int count) ? Add(item, count) : 0;
                    }
                    return Loc.T("colony.prod.now.anvil", built, total, active);
                case WorkSection.Kitchen:
                    total = colony.Stoves.Count;
                    foreach (Stove s in colony.Stoves)
                    {
                        built += s.Built ? 1 : 0;
                        active += s.Cooking ? 1 : 0;
                        pending += NeedOf(s, out Item item) ? Add(item, 1) : 0;
                    }
                    return Loc.T("colony.prod.now.kitchen", built, total, active);
                case WorkSection.Hospital:
                    total = colony.Beds.Count;
                    foreach (Bed b in colony.Beds)
                    {
                        built += b.Built ? 1 : 0;
                        active += b.Patient != null ? 1 : 0;
                        pending += NeedOf(b, out Item item) ? Add(item, 1) : 0;
                    }
                    return Loc.T("colony.prod.now.hospital", built, total, active);
                case WorkSection.Farm:
                    total = colony.StallSites.Count;
                    foreach (AphidStall s in colony.StallSites)
                    {
                        built += s.Built ? 1 : 0;
                        pending += NeedOf(s, out Item item) ? Add(item, 1) : 0;
                    }
                    return Loc.T("colony.prod.now.farm", built, total);
                case WorkSection.Cribs:
                    total = colony.Cribs.Count;
                    foreach (Crib c in colony.Cribs)
                    {
                        built += c.Built ? 1 : 0;
                        pending += NeedOf(c, out Item item) ? Add(item, 1) : 0;
                    }
                    return Loc.T("colony.prod.now.cribs", built, total);
                case WorkSection.Desks:
                    total = colony.Desks.Count;
                    foreach (Desk d in colony.Desks)
                    {
                        built += d.Built ? 1 : 0;
                        pending += NeedOf(d, out Item item) ? Add(item, 1) : 0;
                    }
                    return Loc.T("colony.prod.now.desks", built, total);
                case WorkSection.Repair:
                    Add(Item.Sand, colony.RepairSites);
                    return Loc.T("colony.prod.now.repair", colony.RepairSites);
                case WorkSection.Build:
                    Add(Item.Soil, colony.BuildWork);
                    return Loc.T("colony.prod.now.build", colony.BuildWork);
                case WorkSection.Fortify: return Loc.T("colony.prod.now.fortify", colony.FortifySites);
                case WorkSection.Dig: return Loc.T("colony.prod.now.dig", grid.MarkedCount);
                case WorkSection.PickItems: return Loc.T("colony.prod.now.pickitems", colony.LooseItems);
                case WorkSection.Harvest: return Loc.T("colony.prod.now.harvest", colony.SectionWanted(section));
                case WorkSection.QueenFeed: return Loc.T("colony.prod.now.queenfeed", grid.NutrientCount);
                case WorkSection.Nursery: return Loc.T("colony.prod.now.nursery", colony.Brood.Count);
                case WorkSection.Waste: return Loc.T("colony.prod.now.waste", colony.SectionWanted(section));
                case WorkSection.Prey: return Loc.T("colony.prod.now.prey", colony.PreyPiecesWaiting);
                default:
                    int wanted = colony.SectionWanted(section);
                    return wanted > 0 ? Loc.T("colony.prod.now.wanted", wanted)
                        : Loc.T(colony.WorkersIn(section) > 0 ? "colony.prod.now.busy" : "colony.prod.now.idle");
            }
        }

        int Add(Item item, int count)
        {
            if (count <= 0)
                return 0;
            _need[(int)item] += count;
            return 1;
        }

        /// <summary>Coluna PRECISA a partir de <see cref="_need"/>: "3 areia (14)", o guardado em vermelho quando é zero.</summary>
        string NeedsText(AntColony colony, PixelGrid grid, out bool any, out bool allRed, out bool anyRed)
        {
            _text.Clear();
            any = anyRed = false;
            allRed = true;
            for (int i = 0; i < _need.Length; i++)
            {
                if (_need[i] <= 0)
                    continue;
                int stock = Stock(colony, grid, (Item)i);
                bool red = stock <= 0;
                any = true;
                anyRed |= red;
                allRed &= red;
                if (_text.Length > 0)
                    _text.Append("   ");
                _text.Append(_need[i]).Append(' ').Append(ItemName((Item)i)).Append(' ');
                _text.Append("<color=").Append(red ? "#a83a2a" : "#8c7a64").Append(">(").Append(stock).Append(")</color>");
            }
            if (!any)
                allRed = false;
            return _text.ToString();
        }

        /// <summary>Quanto há guardado do item (o número entre parênteses da coluna PRECISA).</summary>
        public static int Stock(AntColony colony, PixelGrid grid, Item item)
        {
            switch (item)
            {
                case Item.Stone: return colony.BlockDepotRocks;
                case Item.Soil: return colony.DepotStock(StorageKind.Blocks) - colony.BlockDepotRocks;
                case Item.Sand: return colony.DepotStock(StorageKind.Sand);
                case Item.Water: return colony.DepotStock(StorageKind.Water);
                case Item.Litter: return colony.DepotStock(StorageKind.Litter);
                case Item.Ore: return colony.DepotStock(StorageKind.Ore);
                case Item.Leaf:
                case Item.Plant: return colony.DepotStock(StorageKind.Food);
                case Item.Nutrient: return grid.NutrientCount;
                default:
                    int bars = 0;
                    for (int t = 0; t < Equipment.Tiers; t++)
                        bars += colony.AnvilBarsReachable(t);
                    return bars;
            }
        }

        public static string ItemName(Item item)
        {
            switch (item)
            {
                case Item.Stone: return Loc.T("colony.prod.item.stone");
                case Item.Sand: return Loc.T("colony.prod.item.sand");
                case Item.Water: return Loc.T("colony.prod.item.water");
                case Item.Litter: return Loc.T("colony.prod.item.litter");
                case Item.Ore: return Loc.T("colony.prod.item.ore");
                case Item.Leaf: return Loc.T("colony.prod.item.leaf");
                case Item.Soil: return Loc.T("colony.prod.item.soil");
                case Item.Nutrient: return Loc.T("colony.prod.item.nutrient");
                case Item.Bar: return Loc.T("colony.prod.item.bar");
                default: return Loc.T("colony.prod.item.plant");
            }
        }

        // ------------------------------------------------------------------ pedido de cada estrutura

        static bool NeedOf(AntColony colony, Furnace f, out Item item, out int count)
        {
            count = 1;
            switch (f.Need)
            {
                case FurnaceNeed.Stone: item = Item.Stone; count = Furnace.StoneCost - f.Stone; return true;
                case FurnaceNeed.Sand: item = Item.Sand; count = Furnace.SandCost - f.Sand; return true;
                case FurnaceNeed.Water: item = Item.Water; count = Furnace.WaterCost - f.Water; return true;
                case FurnaceNeed.Fuel: item = Item.Litter; return true;
                case FurnaceNeed.Ore:
                    SmeltRecipe recipe = colony.Production.Recipe;
                    item = recipe == SmeltRecipe.FoodToDirt ? Item.Plant : recipe == SmeltRecipe.DirtToStone ? Item.Soil : Item.Ore;
                    return true;
                default: item = default; return false;
            }
        }

        static bool NeedOf(AntColony colony, Anvil a, out Item item, out int count)
        {
            count = 1;
            switch (a.Need)
            {
                case AnvilNeed.Stone: item = Item.Stone; count = Anvil.StoneCost - a.Stone; return true;
                case AnvilNeed.Ore: item = Item.Ore; return true;
                case AnvilNeed.Water: item = Item.Water; count = Anvil.WaterCost - a.Water; return true;
                case AnvilNeed.Bar:
                    // Conversão em areia (REQ-151): a carga é 1 pedra.
                    if (colony.Production.ForgeSand && a.Bars == 0)
                    {
                        item = Item.Stone;
                        return true;
                    }
                    item = Item.Bar;
                    count = a.LoadSize - a.Bars;
                    return true;
                default: item = default; return false;
            }
        }

        static bool NeedOf(Stove s, out Item item)
        {
            switch (s.Need)
            {
                case StoveNeed.BuildStone: item = Item.Stone; return true;
                case StoveNeed.BuildSand:
                case StoveNeed.Sand: item = Item.Sand; return true;
                case StoveNeed.BuildWater:
                case StoveNeed.Water: item = Item.Water; return true;
                case StoveNeed.Nutrient: item = Item.Nutrient; return true;
                default: item = default; return false;
            }
        }

        static bool NeedOf(Bed b, out Item item)
        {
            switch (b.Need)
            {
                case BedNeed.Stone: item = Item.Stone; return true;
                case BedNeed.Sand: item = Item.Sand; return true;
                case BedNeed.Nutrient: item = Item.Nutrient; return true;
                default: item = default; return false;
            }
        }

        static bool NeedOf(AphidStall s, out Item item)
        {
            item = s.Need == StallNeed.Sand ? Item.Sand : Item.Water;
            return s.Need != StallNeed.None;
        }

        static bool NeedOf(Crib c, out Item item)
        {
            item = c.Need == CribNeed.Leaf ? Item.Leaf : Item.Soil;
            return c.Need != CribNeed.None;
        }

        static bool NeedOf(Desk d, out Item item)
        {
            item = d.Need == DeskNeed.Stone ? Item.Stone : Item.Litter;
            return d.Need != DeskNeed.None;
        }

        // ------------------------------------------------------------------ ficha da seção

        /// <summary>
        /// Linhas da ficha: uma por estrutura nas seções de estrutura (nome, o que faz ou pede, quem vem e o progresso). Nas
        /// outras seções, nenhuma (a ficha mostra AGORA, PRECISA, FORMIGAS e os avisos do ambiente). <c>true</c> = é de estrutura.
        /// </summary>
        public bool Details(AntColony colony, PixelGrid grid, WorkSection section, List<ProductionDetail> details)
        {
            details.Clear();
            int k = 0;
            switch (section)
            {
                case WorkSection.Furnace:
                    foreach (Furnace f in colony.Furnaces)
                    {
                        string name = Loc.T("colony.prod.site.furnace", ++k);
                        if (f.Lit)
                            details.Add(new ProductionDetail { Name = name, Text = Loc.T("colony.prod.site.smelting"), Progress = colony.SmeltProgress(f) });
                        else if (f.Need == FurnaceNeed.Bar)
                            details.Add(Plain(name, Loc.T("colony.prod.site.bar")));
                        else if (NeedOf(colony, f, out Item item, out int count))
                            details.Add(Site(colony, grid, name, item, count, f.Built, f.Stone + f.Sand + f.Water,
                                             Furnace.StoneCost + Furnace.SandCost + Furnace.WaterCost, f.Claimant != null));
                        else
                            details.Add(Plain(name, Loc.T("colony.prod.site.idle")));
                    }
                    return true;
                case WorkSection.Anvil:
                    foreach (Anvil a in colony.Anvils)
                    {
                        string name = Loc.T("colony.prod.site.anvil", ++k);
                        if (a.Hot)
                            details.Add(new ProductionDetail { Name = name, Text = Loc.T("colony.prod.site.forging"), Progress = colony.ForgeProgress(a) });
                        else if (a.Need == AnvilNeed.Item)
                            details.Add(Plain(name, Loc.T("colony.prod.site.item")));
                        else if (NeedOf(colony, a, out Item item, out int count))
                            details.Add(Site(colony, grid, name, item, count, a.Built,
                                             a.Stone + a.Water + (a.Metal != CellMaterial.Empty ? 1 : 0), Anvil.StoneCost + Anvil.WaterCost + 1,
                                             a.Claimant != null));
                        else
                            details.Add(Plain(name, Loc.T("colony.prod.site.idle")));
                    }
                    return true;
                case WorkSection.Kitchen:
                    foreach (Stove s in colony.Stoves)
                    {
                        string name = Loc.T("colony.prod.site.stove", ++k);
                        if (s.Cooking)
                            details.Add(new ProductionDetail { Name = name, Text = Loc.T("colony.prod.site.cooking"), Progress = colony.CookProgress(s) });
                        else if (s.Need == StoveNeed.Cook)
                            details.Add(Plain(name, Loc.T("colony.prod.site.cookwait")));
                        else if (NeedOf(s, out Item item))
                            details.Add(Site(colony, grid, name, item, 1, s.Built, s.Stone + s.BuildSand + s.BuildWater,
                                             Stove.StoneCost + Stove.SandCost + Stove.WaterCost, s.Claimant != null));
                        else
                            details.Add(Plain(name, Loc.T("colony.prod.site.idle")));
                    }
                    return true;
                case WorkSection.Hospital:
                    foreach (Bed b in colony.Beds)
                    {
                        string name = Loc.T("colony.prod.site.bed", ++k);
                        if (b.Patient != null)
                            details.Add(Plain(name, Loc.T("colony.prod.site.patient")));
                        else if (NeedOf(b, out Item item))
                            details.Add(Site(colony, grid, name, item, 1, false, b.Stone + b.Sand + b.Nutrient,
                                             Bed.StoneCost + Bed.SandCost + Bed.NutrientCost, b.Claimant != null));
                        else
                            details.Add(Plain(name, Loc.T("colony.prod.site.idle")));
                    }
                    return true;
                case WorkSection.Farm:
                    foreach (AphidStall s in colony.StallSites)
                    {
                        string name = Loc.T("colony.prod.site.stall", ++k);
                        details.Add(NeedOf(s, out Item item)
                            ? Site(colony, grid, name, item, 1, false, s.Sand + s.Water, AphidStall.SandCost + AphidStall.WaterCost, s.Claimant != null)
                            : Plain(name, Loc.T("colony.prod.site.idle")));
                    }
                    return true;
                case WorkSection.Cribs:
                    foreach (Crib c in colony.Cribs)
                    {
                        string name = Loc.T("colony.prod.site.crib", ++k);
                        details.Add(NeedOf(c, out Item item)
                            ? Site(colony, grid, name, item, 1, false, c.Leaf + c.Soil, Crib.LeafCost + Crib.SoilCost, c.Claimant != null)
                            : Plain(name, Loc.T("colony.prod.site.idle")));
                    }
                    return true;
                case WorkSection.Desks:
                    foreach (Desk d in colony.Desks)
                    {
                        string name = Loc.T("colony.prod.site.desk", ++k);
                        details.Add(NeedOf(d, out Item item)
                            ? Site(colony, grid, name, item, 1, false, d.Stone + d.Litter, Desk.StoneCost + Desk.LitterCost, d.Claimant != null)
                            : Plain(name, Loc.T(d.Occupied ? "colony.prod.site.student" : "colony.prod.site.idle")));
                    }
                    return true;
                default:
                    return false;
            }
        }

        static ProductionDetail Plain(string name, string text) => new ProductionDetail { Name = name, Text = text, Progress = -1f };

        /// <summary>Pedido de uma estrutura: "Obra 5/6: pede 1 areia" (ou "Pede 1 serapilheira" na carga), quem vem e se falta.</summary>
        static ProductionDetail Site(AntColony colony, PixelGrid grid, string name, Item item, int count, bool built, int done, int cost,
                                     bool claimed)
        {
            string need = count + " " + ItemName(item);
            string text = built ? Loc.T("colony.prod.site.need", need) : Loc.T("colony.prod.site.build", done, cost, need);
            bool red = false;
            if (claimed)
                text += ". " + Loc.T("colony.prod.site.coming");
            else if (Stock(colony, grid, item) <= 0)
            {
                text += ". " + Loc.T("colony.prod.site.nostock");
                red = true;
            }
            return new ProductionDetail { Name = name, Text = text, Progress = -1f, Red = red };
        }

        /// <summary>Ambiente da seção, para o botão VER e os avisos da ficha; <c>false</c> nas seções sem sala própria.</summary>
        public static bool TryGetRoom(WorkSection section, out PaintRoom room)
        {
            switch (section)
            {
                case WorkSection.Furnace: room = PaintRoom.Smelter; return true;
                case WorkSection.Anvil: room = PaintRoom.Forge; return true;
                case WorkSection.Kitchen: room = PaintRoom.Kitchen; return true;
                case WorkSection.Hospital: room = PaintRoom.Hospital; return true;
                case WorkSection.Farm: room = PaintRoom.Farm; return true;
                case WorkSection.Cribs:
                case WorkSection.Nursery: room = PaintRoom.Nursery; return true;
                case WorkSection.Desks: room = PaintRoom.School; return true;
                case WorkSection.Garden: room = PaintRoom.Nutrient; return true;
                case WorkSection.Dew: room = PaintRoom.Dew; return true;
                case WorkSection.QueenFeed: room = PaintRoom.Queen; return true;
                case WorkSection.LeafRoom: room = PaintRoom.WasteNutrient; return true;
                case WorkSection.SoilRoom: room = PaintRoom.WasteSoil; return true;
                case WorkSection.CorpseCare: room = PaintRoom.Waste; return true;
                default: room = default; return false;
            }
        }
    }
}
