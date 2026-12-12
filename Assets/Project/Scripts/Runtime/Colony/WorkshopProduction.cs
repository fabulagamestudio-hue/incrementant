using Fabula.Incrementant.World;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// O que os fornos da fundição fazem (REQ-150). Valor gravado no save: não renumerar; receita nova entra no fim.
    /// </summary>
    public enum SmeltRecipe : byte
    {
        /// <summary>Barra de qualquer minério que chegar (o comportamento de antes da escolha).</summary>
        Auto = 0,
        CopperBar = 1,
        IronBar = 2,
        GoldBar = 3,
        /// <summary>
        /// REQ-151: 1 pedaço de planta (grama ou folha, do depósito de alimentos) = <see cref="WorkshopProduction.ConversionYield"/>
        /// terras soltas (<see cref="CellMaterial.Spoil"/>, o item que o depósito de construção guarda).
        /// </summary>
        FoodToDirt = 4,
        /// <summary>REQ-151: 1 terra solta (do depósito de construção) = <see cref="WorkshopProduction.ConversionYield"/> pedras.</summary>
        DirtToStone = 5,
    }

    /// <summary>
    /// Escolha da produção da fundição e da forja (REQ-150, pedido do desenvolvedor em 2026-12-07), uma para o ambiente inteiro:
    /// vale para todos os fornos e todas as bigornas. Só configuração: quem aplica é a <see cref="AntColony"/>. Ver
    /// WorkshopGuide, "Escolha da produção".
    /// </summary>
    public sealed class WorkshopProduction
    {
        /// <summary>
        /// Itens que 1 carga de conversão rende (pedido do desenvolvedor em 2026-12-07): no forno, 1 planta = 5 terras e
        /// 1 terra = 5 pedras; na bigorna, 1 pedra = 5 areias. As barras continuam 1 por minério.
        /// </summary>
        public const int ConversionYield = 5;

        /// <summary>Opções da fundição, na ordem da aba.</summary>
        public static readonly SmeltRecipe[] Recipes =
        {
            SmeltRecipe.Auto, SmeltRecipe.CopperBar, SmeltRecipe.IronBar, SmeltRecipe.GoldBar, SmeltRecipe.FoodToDirt, SmeltRecipe.DirtToStone,
        };

        /// <summary>Opções do tipo forjado, na ordem da aba (None = automático: o que mais falta).</summary>
        public static readonly EquipKind[] Kinds = { EquipKind.None, EquipKind.Tool, EquipKind.Weapon, EquipKind.Armor };

        /// <summary>Opções do metal forjado, na ordem da aba (-1 = automático: o melhor com 2 barras; 0 cobre, 1 ferro, 2 ouro).</summary>
        public static readonly int[] Metals = { -1, 0, 1, 2 };

        public SmeltRecipe Recipe { get; private set; }
        public EquipKind ForgeKind { get; private set; }
        /// <summary>
        /// A forja converte pedra em areia em vez de fazer equipamento (pedido do desenvolvedor em 2026-12-07): 1 pedra na
        /// bigorna, a ferreira bate e saem <see cref="ConversionYield"/> areias. Escolher um tipo de equipamento volta ao normal.
        /// </summary>
        public bool ForgeSand { get; private set; }
        /// <summary>Metal das barras da forja (-1 = automático).</summary>
        public int ForgeMetal { get; private set; } = -1;

        /// <summary>Sobe a cada mudança (o painel e os campos das estruturas só refazem quando muda).</summary>
        public int Version { get; private set; }

        /// <summary>Metal do minério que o forno aceita (-1 = qualquer).</summary>
        public int SmeltMetal => Recipe >= SmeltRecipe.CopperBar && Recipe <= SmeltRecipe.GoldBar ? Recipe - SmeltRecipe.CopperBar : -1;

        /// <summary>Os fornos fazem barras (automático ou um metal), não uma das conversões do REQ-151.</summary>
        public bool MakesBars => Recipe <= SmeltRecipe.GoldBar;

        /// <summary>O forno aceita o minério (qualquer um no automático, só o do metal escolhido; nenhum numa conversão).</summary>
        public bool SmeltsOre(CellMaterial ore) =>
            MakesBars && CellMaterials.IsOre(ore) && (SmeltMetal < 0 || Equipment.TierOf(ore) == SmeltMetal);

        /// <summary>
        /// O que o forno vazio aceita como carga além da serapilheira: o minério nas barras, o pedaço de planta em
        /// <see cref="SmeltRecipe.FoodToDirt"/> e a terra em <see cref="SmeltRecipe.DirtToStone"/>.
        /// </summary>
        public bool FurnaceTakes(CellMaterial material)
        {
            switch (Recipe)
            {
                case SmeltRecipe.FoodToDirt: return CellMaterials.IsPlant(material);
                case SmeltRecipe.DirtToStone: return IsSoil(material);
                default: return SmeltsOre(material);
            }
        }

        /// <summary>Item que representa a carga pedida enquanto a formiga a busca (no automático, o cobre vale qualquer metal).</summary>
        public CellMaterial FurnaceInput
        {
            get
            {
                switch (Recipe)
                {
                    case SmeltRecipe.FoodToDirt: return CellMaterial.PlantGrass;
                    case SmeltRecipe.DirtToStone: return CellMaterial.Spoil;
                    default: return (CellMaterial)((int)CellMaterial.CopperOre + System.Math.Max(0, SmeltMetal));
                }
            }
        }

        /// <summary>
        /// Terra da receita de pedra: a terra solta, que é como o depósito de construção guarda qualquer terra
        /// (<c>StockItemOf</c>); o bloco de terra (<see cref="CellMaterial.Dirt"/>) também vale.
        /// </summary>
        static bool IsSoil(CellMaterial material) => material == CellMaterial.Spoil || material == CellMaterial.Dirt;

        /// <summary>Carga que algum forno pode ter (de qualquer receita): minério, pedaço de planta ou terra.</summary>
        public static bool IsFurnaceInput(CellMaterial material) =>
            CellMaterials.IsOre(material) || CellMaterials.IsPlant(material) || IsSoil(material);

        /// <summary>
        /// O que a carga vira no forno: a barra do metal, terra (de planta) ou pedra (de terra). Depende só da carga, não da
        /// receita escolhida: o forno que já estava carregado quando a escolha mudou termina o que começou.
        /// </summary>
        public static CellMaterial FurnaceOutputOf(CellMaterial input)
        {
            if (CellMaterials.IsOre(input))
                return Equipment.BarOf(Equipment.TierOf(input));
            if (CellMaterials.IsPlant(input))
                return CellMaterial.Spoil;
            return IsSoil(input) ? CellMaterial.Rock : CellMaterial.Empty;
        }

        /// <summary>Quantos produtos a carga rende: 1 barra por minério; <see cref="ConversionYield"/> nas conversões.</summary>
        public static int FurnaceYieldOf(CellMaterial input) =>
            CellMaterials.IsOre(input) ? 1 : FurnaceOutputOf(input) == CellMaterial.Empty ? 0 : ConversionYield;

        /// <summary>Produto que pode estar na boca do forno: barra, terra ou pedra.</summary>
        public static bool IsFurnaceOutput(CellMaterial material) =>
            Equipment.IsBar(material) || IsSoil(material) || material == CellMaterial.Rock;

        public void SetRecipe(SmeltRecipe recipe)
        {
            if (recipe == Recipe || System.Array.IndexOf(Recipes, recipe) < 0)
                return;
            Recipe = recipe;
            Version++;
        }

        /// <summary>Escolhe o tipo de equipamento; também tira a forja da conversão em areia.</summary>
        public void SetForgeKind(EquipKind kind)
        {
            if (kind == ForgeKind && !ForgeSand || System.Array.IndexOf(Kinds, kind) < 0)
                return;
            ForgeKind = kind;
            ForgeSand = false;
            Version++;
        }

        /// <summary>Põe a forja na conversão de pedra em areia (o tipo escolhido fica guardado para quando ela voltar).</summary>
        public void SetForgeSand()
        {
            if (ForgeSand)
                return;
            ForgeSand = true;
            Version++;
        }

        public void SetForgeMetal(int metal)
        {
            if (metal == ForgeMetal || System.Array.IndexOf(Metals, metal) < 0)
                return;
            ForgeMetal = metal;
            Version++;
        }

        /// <summary>Tudo no automático (colônia nova e saves anteriores à versão 51).</summary>
        public void Reset()
        {
            Recipe = SmeltRecipe.Auto;
            ForgeKind = EquipKind.None;
            ForgeMetal = -1;
            ForgeSand = false;
            Version++;
        }

        /// <summary>Estado para o save (versão 51): receita, tipo e metal (metal + 1, para caber em byte). A areia vai à parte (52).</summary>
        public void Export(out byte recipe, out byte kind, out byte metal)
        {
            recipe = (byte)Recipe;
            kind = (byte)ForgeKind;
            metal = (byte)(ForgeMetal + 1);
        }

        /// <summary>Restaura do save; valor desconhecido volta ao automático.</summary>
        public void Restore(byte recipe, byte kind, byte metal, bool sand)
        {
            Reset();
            SetRecipe((SmeltRecipe)recipe);
            SetForgeKind((EquipKind)kind);
            SetForgeMetal(metal - 1);
            if (sand)
                SetForgeSand();
        }
    }
}
