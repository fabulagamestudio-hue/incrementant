using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using Fabula.Incrementant.World;
using UnityEngine;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Escolhas da fundição e da forja dentro da ficha da sala (<see cref="RoomSheet"/>, REQ-229; antes nos cartões da aba
    /// Produção, REQ-150). Cinco linhas de opções (fundição: metal da barra; fundição: conversão; forja: tipo; forja: metal;
    /// forja: conversão em areia), com até <see cref="Columns"/> botões cada (<see cref="LineCount"/>); a ficha liga as duas
    /// da fundição ou as três da forja (<see cref="Show"/>). As duas linhas da fundição são uma escolha só
    /// (<see cref="WorkshopProduction.Recipe"/>), e o tipo da forja e a areia também (<see cref="WorkshopProduction.ForgeSand"/>).
    /// A opção escolhida fica com o sprite de foco e o texto embaixo diz o que ela faz. As escolhas valem para o ambiente
    /// inteiro. A hierarquia é montada por <c>Incrementant/Setup/Montar HUD da partida</c> (<c>AntFarmHudSetup.WorkshopSheet</c>).
    /// Guia: WorkshopGuide.md ("Escolha da produção") e HudGuide.md ("Ficha da sala").
    /// </summary>
    public sealed class WorkshopSheet : MonoBehaviour
    {
        /// <summary>Linhas: fundição (barra), fundição (conversão), tipo da forja, metal da forja, forja (conversão).</summary>
        public const int Lines = 5;
        /// <summary>Mais opções numa linha (automático e as três escolhas).</summary>
        public const int Columns = 4;
        /// <summary>Barras da fundição: as 4 primeiras receitas de <see cref="WorkshopProduction.Recipes"/>; as conversões vêm depois.</summary>
        const int BarRecipes = 4;
        const float RefreshSeconds = 0.25f;

        static readonly int[] LineCounts = { BarRecipes, 2, 4, 4, 1 };
        static readonly Color FadedButton = new Color(1f, 1f, 1f, 0.45f);

        /// <summary>Opções da linha.</summary>
        public static int LineCount(int line) => LineCounts[line];

        /// <summary>Índice do primeiro botão da linha.</summary>
        public static int LineStart(int line)
        {
            int start = 0;
            for (int l = 0; l < line; l++)
                start += LineCounts[l];
            return start;
        }

        public static int Options => LineStart(Lines);

        /// <summary>A linha é da forja (tipo, metal, conversão)?</summary>
        public static bool ForgeLine(int line) => line >= 2;

        static void Cell(int option, out int line, out int column)
        {
            line = 0;
            while (option >= LineCounts[line])
                option -= LineCounts[line++];
            column = option;
        }

        [SerializeField] AntFarmGame _game;
        [SerializeField] Sprite _buttonIdle;
        [SerializeField] Sprite _buttonActive;
        [Tooltip("Título do bloco: o da fundição ou o da forja, trocado pela ficha.")]
        [SerializeField] Text _title;
        [Tooltip("Uma por linha (Lines): rótulo e botões; a ficha liga só as do ambiente.")]
        [SerializeField] GameObject[] _lineRows;
        [Tooltip("Botões em ordem de linha, LineCount por linha.")]
        [SerializeField] Button[] _options;
        [SerializeField] Image[] _optionImages;
        [Tooltip("O que a escolha de agora faz (texto da dica da opção escolhida).")]
        [SerializeField] Text _choice;

        bool _valid, _forge;
        float _nextRefresh;

        static bool Has<T>(T[] array, int length) where T : class
        {
            if (array == null || array.Length != length)
                return false;
            foreach (T item in array)
                if (item == null)
                    return false;
            return true;
        }

        void Awake()
        {
            _valid = _game != null && _buttonIdle != null && _buttonActive != null && _title != null && _choice != null &&
                     Has(_lineRows, Lines) && Has(_options, Options) && Has(_optionImages, Options);
            if (!_valid)
            {
                Debug.LogError($"{name}: WorkshopSheet com referências faltando; rode Incrementant/Setup/Montar HUD da partida.", this);
                enabled = false;
                return;
            }
            for (int i = 0; i < Options; i++)
            {
                int option = i;
                _options[i].onClick.AddListener(() => Choose(option));
            }
        }

        /// <summary>Dica de cada opção (o <see cref="HudTooltips"/> é do HUD).</summary>
        public void AttachTooltips(HudTooltips tooltips)
        {
            if (!_valid)
                return;
            for (int i = 0; i < Options; i++)
            {
                Cell(i, out int line, out int column);
                string key = TipKey(line, column);
                tooltips.Attach(_options[i], () => Loc.T(key));
            }
        }

        /// <summary>Liga as linhas da fundição ou as da forja e atualiza na hora.</summary>
        public void Show(bool forge)
        {
            if (!_valid)
                return;
            _forge = forge;
            for (int line = 0; line < Lines; line++)
                if (_lineRows[line].activeSelf != (ForgeLine(line) == forge))
                    _lineRows[line].SetActive(ForgeLine(line) == forge);
            _title.text = Loc.T(forge ? "room.sheet.forge.title" : "room.sheet.smelter.title");
            Refresh();
        }

        void Update()
        {
            if (Time.unscaledTime >= _nextRefresh)
                Refresh();
        }

        void Choose(int option)
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            Cell(option, out int line, out int column);
            WorkshopProduction production = colony.Production;
            switch (line)
            {
                case 0: production.SetRecipe(WorkshopProduction.Recipes[column]); break;
                case 1: production.SetRecipe(WorkshopProduction.Recipes[BarRecipes + column]); break;
                case 2: production.SetForgeKind(WorkshopProduction.Kinds[column]); break;
                case 3: production.SetForgeMetal(WorkshopProduction.Metals[column]); break;
                default: production.SetForgeSand(); break;
            }
            Refresh();
        }

        /// <summary>
        /// Marca a opção escolhida de cada linha (nas duas da fundição, só a da receita escolhida; no tipo da forja e na areia,
        /// só a que vale) e escreve o que a escolha faz: na fundição, a receita; na forja, a areia ou o tipo.
        /// </summary>
        void Refresh()
        {
            _nextRefresh = Time.unscaledTime + RefreshSeconds;
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            WorkshopProduction production = colony.Production;
            string choice = null;
            for (int i = 0; i < Options; i++)
            {
                Cell(i, out int line, out int column);
                bool chosen;
                switch (line)
                {
                    case 0: chosen = production.Recipe == WorkshopProduction.Recipes[column]; break;
                    case 1: chosen = production.Recipe == WorkshopProduction.Recipes[BarRecipes + column]; break;
                    case 2: chosen = !production.ForgeSand && production.ForgeKind == WorkshopProduction.Kinds[column]; break;
                    case 3: chosen = production.ForgeMetal == WorkshopProduction.Metals[column]; break;
                    default: chosen = production.ForgeSand; break;
                }
                _optionImages[i].sprite = chosen ? _buttonActive : _buttonIdle;
                // Convertendo pedra em areia, o metal da forja não vale: a linha fica apagada.
                bool faded = line == 3 && production.ForgeSand;
                _optionImages[i].color = faded ? FadedButton : Color.white;
                _options[i].interactable = !faded;
                if (chosen && line != 3 && ForgeLine(line) == _forge)
                    choice = Loc.T(TipKey(line, column));
            }
            _choice.text = choice ?? "";
        }

        // ---------------------------------------------------------------- chaves (literais: o teste de chaves lê os literais)

        /// <summary>
        /// Rótulo da opção: nas linhas 1 e 4, a conversão; nas outras, a coluna 0 é o automático e as demais, o metal (linhas 0 e
        /// 3) ou o tipo (linha 2).
        /// </summary>
        public static string OptionKey(int line, int column)
        {
            if (line == 1)
                return column == 0 ? "colony.prod.foodtodirt" : "colony.prod.dirttostone";
            if (line == 4)
                return "colony.prod.stonetosand";
            if (column == 0)
                return "colony.prod.auto";
            if (line == 2)
            {
                switch (WorkshopProduction.Kinds[column])
                {
                    case EquipKind.Tool: return "colony.prod.tool";
                    case EquipKind.Weapon: return "colony.prod.weapon";
                    default: return "colony.prod.armor";
                }
            }
            switch (column)
            {
                case 1: return "colony.prod.copper";
                case 2: return "colony.prod.iron";
                default: return "colony.prod.gold";
            }
        }

        /// <summary>Rótulo à esquerda da linha.</summary>
        public static string LineKey(int line)
        {
            switch (line)
            {
                case 0: return "colony.prod.bar";
                case 2: return "colony.prod.make";
                case 3: return "colony.prod.metal";
                default: return "colony.prod.or";
            }
        }

        static string TipKey(int line, int column)
        {
            switch (line)
            {
                case 0: return column == 0 ? "tip.colony.prod.smelter.auto" : "tip.colony.prod.smelter.metal";
                case 1: return column == 0 ? "tip.colony.prod.foodtodirt" : "tip.colony.prod.dirttostone";
                case 2: return column == 0 ? "tip.colony.prod.kind.auto" : "tip.colony.prod.kind";
                case 3: return column == 0 ? "tip.colony.prod.metal.auto" : "tip.colony.prod.metal";
                default: return "tip.colony.prod.stonetosand";
            }
        }
    }
}
