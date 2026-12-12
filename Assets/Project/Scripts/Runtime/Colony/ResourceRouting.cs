using System;
using System.Collections.Generic;

namespace Fabula.Incrementant.Colony
{
    /// <summary>Recurso com destino escolhido pelo jogador na aba Destinos do painel da colônia (REQ-116).</summary>
    public enum RouteResource : byte
    {
        /// <summary>Terra cavada (o que vira terra fofa) e a terra da pilha de fora.</summary>
        Soil = 0,
        /// <summary>Nutriente pronto (dos canteiros, da sala de folhas, o que caiu da boca).</summary>
        Nutrient = 1,
        /// <summary>Areia cavada ou solta (2026-12-06).</summary>
        Sand = 2,
        /// <summary>Água do mapa, solta ou guardada (2026-12-06).</summary>
        Water = 3,
        /// <summary>Nutriente melhor da cozinha (REQ-149): lista própria, para mandá-lo à rainha sem depender da do comum.</summary>
        RichNutrient = 4,
        /// <summary>Cogumelo luminoso dos pulgões (pedido do desenvolvedor em 2026-12-09): pode virar nutriente da rainha.</summary>
        Mushroom = 5,
    }

    /// <summary>Destino de um recurso. Valor gravado no save: não renumerar; destino novo entra no fim.</summary>
    public enum RouteTarget : byte
    {
        /// <summary>Terra: obra marcada, canteiro novo e teto da sala Gotas de Orvalho que pedem terra agora.</summary>
        Build = 0,
        /// <summary>Terra: depósito de construção.</summary>
        BlockDepot = 1,
        /// <summary>Terra: área de resíduos no modo terra em areia e água (sala TA).</summary>
        DirtRoom = 2,
        /// <summary>Nutriente: depósito de nutrientes.</summary>
        NutrientDepot = 3,
        /// <summary>Nutriente: a rainha (credita o saldo).</summary>
        Queen = 4,
        /// <summary>Nutriente: as estações da cozinha que pedem nutriente (REQ-117). Só o nutriente comum; o melhor não volta a ela.</summary>
        Kitchen = 5,
        /// <summary>Areia: as estações da cozinha que pedem areia para cozinhar (a obra da estação não depende da lista).</summary>
        KitchenSand = 6,
        /// <summary>Areia: a área de resíduos no modo areia e água em terra fofa (REQ-120).</summary>
        SoilRoomSand = 7,
        /// <summary>Areia: depósito de areia.</summary>
        SandDepot = 8,
        /// <summary>Água: as estações da cozinha que pedem água para cozinhar.</summary>
        KitchenWater = 9,
        /// <summary>Água: a área de resíduos no modo areia e água em terra fofa.</summary>
        SoilRoomWater = 10,
        /// <summary>Água: depósito de água.</summary>
        WaterDepot = 11,
        /// <summary>Nutriente melhor (REQ-149): depósito de nutrientes.</summary>
        RichDepot = 12,
        /// <summary>Nutriente melhor (REQ-149): a rainha (credita o saldo, 5 vezes o comum).</summary>
        RichQueen = 13,
        /// <summary>Cogumelo luminoso: a rainha (credita <c>AntColony.MushroomNutrientValue</c>). Começa desligado.</summary>
        MushroomQueen = 14,
    }

    /// <summary>
    /// Para onde vai cada recurso (REQ-116, pedido do desenvolvedor em 2026-12-05): uma lista de destinos por recurso, em
    /// ordem de prioridade, cada um ligado ou desligado. A formiga leva ao primeiro destino ligado que aceita (existe, tem vaga
    /// e caminho); sem nenhum, o recurso segue o fim de linha de sempre (a terra vai ao despejo; o nutriente fica onde está).
    /// Só configuração: quem aplica é a <see cref="AntColony"/>. Ver StorageGuide, "Destinos dos recursos".
    /// </summary>
    public sealed class ResourceRouting
    {
        /// <summary>Recursos, na ordem da aba.</summary>
        public static readonly RouteResource[] Resources =
            { RouteResource.Soil, RouteResource.Nutrient, RouteResource.RichNutrient, RouteResource.Sand, RouteResource.Water, RouteResource.Mushroom };

        /// <summary>Mais destinos que um recurso pode ter (linhas da aba por recurso).</summary>
        public const int MaxTargets = 3;

        /// <summary>Ordem padrão de cada recurso (índice = valor de <see cref="RouteResource"/>): a de antes do controle.</summary>
        static readonly RouteTarget[][] Defaults =
        {
            new[] { RouteTarget.Build, RouteTarget.BlockDepot, RouteTarget.DirtRoom },
            // REQ-117: a cozinha vem primeiro ("a prioridade do nutriente será a cozinha, caso exista").
            new[] { RouteTarget.Kitchen, RouteTarget.NutrientDepot, RouteTarget.Queen },
            // Areia e água (pedido do desenvolvedor em 2026-12-06): cozinha e área de terra fofa tiram do depósito, como antes.
            new[] { RouteTarget.KitchenSand, RouteTarget.SoilRoomSand, RouteTarget.SandDepot },
            new[] { RouteTarget.KitchenWater, RouteTarget.SoilRoomWater, RouteTarget.WaterDepot },
            // REQ-149: o melhor volta ao depósito e, sem ele, vai à rainha (o comportamento de antes da lista própria).
            new[] { RouteTarget.RichDepot, RouteTarget.RichQueen },
            // Cogumelo (2026-12-09): só a rainha, desligada por padrão (o cogumelo segue para as marcas do pincel e o depósito).
            new[] { RouteTarget.MushroomQueen },
        };

        /// <summary>Destino que começa desligado (colônia nova, ORDEM PADRÃO e save antigo sem ele).</summary>
        public static bool StartsOff(RouteTarget target) => target == RouteTarget.MushroomQueen;

        static readonly int TargetCount = Enum.GetValues(typeof(RouteTarget)).Length;

        readonly List<RouteTarget>[] _order = new List<RouteTarget>[Defaults.Length];
        readonly bool[] _enabled = new bool[TargetCount];

        /// <summary>Sobe a cada mudança (o painel só redesenha quando muda).</summary>
        public int Version { get; private set; }

        public ResourceRouting()
        {
            for (int r = 0; r < _order.Length; r++)
                _order[r] = new List<RouteTarget>(MaxTargets);
            Reset();
        }

        /// <summary>Recurso a que o destino pertence.</summary>
        public static RouteResource ResourceOf(RouteTarget target)
        {
            for (int r = 0; r < Defaults.Length; r++)
            {
                if (Array.IndexOf(Defaults[r], target) >= 0)
                    return (RouteResource)r;
            }
            throw new ArgumentOutOfRangeException(nameof(target), target, "Destino sem recurso em ResourceRouting.Defaults.");
        }

        /// <summary>Destinos do recurso, na ordem de prioridade (o primeiro é o preferido).</summary>
        public IReadOnlyList<RouteTarget> Order(RouteResource resource) => _order[(int)resource];

        public bool IsEnabled(RouteTarget target) => _enabled[(int)target];

        public void SetEnabled(RouteTarget target, bool enabled)
        {
            if (_enabled[(int)target] == enabled)
                return;
            _enabled[(int)target] = enabled;
            Version++;
        }

        /// <summary>Posição do destino na lista do recurso dele (0 = primeiro).</summary>
        public int RankOf(RouteTarget target) => _order[(int)ResourceOf(target)].IndexOf(target);

        /// <summary><paramref name="a"/> vem antes de <paramref name="b"/> (do mesmo recurso) na lista.</summary>
        public bool Before(RouteTarget a, RouteTarget b) => RankOf(a) < RankOf(b);

        /// <summary>Troca o destino de lugar com o vizinho (<paramref name="step"/> -1 sobe, +1 desce). Na ponta, nada muda.</summary>
        public void Move(RouteTarget target, int step)
        {
            List<RouteTarget> order = _order[(int)ResourceOf(target)];
            int from = order.IndexOf(target);
            int to = from + Math.Sign(step);
            if (step == 0 || to < 0 || to >= order.Count)
                return;
            order[from] = order[to];
            order[to] = target;
            Version++;
        }

        /// <summary>Tudo na ordem padrão e ligado, menos os de <see cref="StartsOff"/> (colônia nova).</summary>
        public void Reset()
        {
            for (int r = 0; r < _order.Length; r++)
                Reset((RouteResource)r);
        }

        /// <summary>Só o recurso dado volta à ordem padrão, com os destinos ligados (menos os de <see cref="StartsOff"/>).</summary>
        public void Reset(RouteResource resource)
        {
            List<RouteTarget> order = _order[(int)resource];
            order.Clear();
            order.AddRange(Defaults[(int)resource]);
            foreach (RouteTarget target in order)
                _enabled[(int)target] = !StartsOff(target);
            Version++;
        }

        /// <summary>Estado para o save: a ordem de todos os recursos em sequência (valores de destino) e um ligado por destino.</summary>
        public void Export(out byte[] order, out bool[] enabled)
        {
            var flat = new List<byte>(TargetCount);
            foreach (List<RouteTarget> list in _order)
            {
                foreach (RouteTarget target in list)
                    flat.Add((byte)target);
            }
            order = flat.ToArray();
            enabled = (bool[])_enabled.Clone();
        }

        /// <summary>
        /// Restaura do save. Valores desconhecidos e repetidos são ignorados; destino que o save não tem (versão antiga ou
        /// destino novo) entra na posição padrão dele, ligado (desligado se <see cref="StartsOff"/>). Save sem a lista do nutriente melhor (antes do REQ-149) a copia da
        /// do comum (depósito e rainha: ligados e ordem), porque antes o melhor seguia a lista do comum.
        /// </summary>
        public void Restore(byte[] order, bool[] enabled)
        {
            Reset();
            if (order == null || order.Length == 0)
                return;
            foreach (List<RouteTarget> list in _order)
                list.Clear();
            foreach (byte value in order)
            {
                if (value >= TargetCount)
                    continue;
                var target = (RouteTarget)value;
                List<RouteTarget> list = _order[(int)ResourceOf(target)];
                if (!list.Contains(target))
                    list.Add(target);
            }
            bool richMissing = _order[(int)RouteResource.RichNutrient].Count == 0;
            for (int r = 0; r < Defaults.Length; r++)
            {
                List<RouteTarget> list = _order[r];
                for (int i = 0; i < Defaults[r].Length; i++)
                {
                    if (!list.Contains(Defaults[r][i]))
                        list.Insert(Math.Min(i, list.Count), Defaults[r][i]);
                }
            }
            int n = Math.Min(_enabled.Length, enabled?.Length ?? 0);
            for (int i = 0; i < n; i++)
                _enabled[i] = enabled[i];
            if (richMissing)
            {
                _enabled[(int)RouteTarget.RichDepot] = _enabled[(int)RouteTarget.NutrientDepot];
                _enabled[(int)RouteTarget.RichQueen] = _enabled[(int)RouteTarget.Queen];
                if (Before(RouteTarget.Queen, RouteTarget.NutrientDepot))
                    Move(RouteTarget.RichQueen, -1);
            }
            Version++;
        }
    }
}
