using System;
using Fabula.Incrementant.World;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Seção de trabalho da colônia que o jogador liga, desliga e limita no painel da colônia (pedido do desenvolvedor em
    /// 2026-10-19). Valores gravados no save, na ordem: não renumerar; seção nova entra no fim.
    /// </summary>
    public enum WorkSection : byte
    {
        /// <summary>Cavar e retirar a terra marcada (inclui quebrar rocha).</summary>
        Dig = 0,
        /// <summary>Buscar terra na pilha de fora e encaixá-la nas obras.</summary>
        Build = 1,
        /// <summary>Cortar plantas da superfície e levar os pedaços aos canteiros.</summary>
        Harvest = 2,
        /// <summary>Buscar nutriente na sala de nutrientes e levá-lo à rainha.</summary>
        QueenFeed = 3,
        /// <summary>Levar os ovos ao berçário e cuidar das crias.</summary>
        Nursery = 4,
        /// <summary>Sala de nutrientes: montar canteiros, regar e cuidar do que brota.</summary>
        Garden = 5,
        /// <summary>Sala Gotas de Orvalho: terra fofa no teto e cuidado das gotas.</summary>
        Dew = 6,
        /// <summary>Desmembrar cupins mortos (levar as partes à área de resíduos é <see cref="WasteRoom"/>).</summary>
        Waste = 7,

        // Depósitos e sala de resíduos (pedido do desenvolvedor em 2026-10-24): quem está levando algo para lá, venha de onde
        // vier (escavação, corte, item solto, água do mapa, pilha de fora). Parado ou no limite, o item segue o caminho de
        // quando o depósito está cheio.

        /// <summary>Levar planta ao depósito de alimentos.</summary>
        FoodDepot = 8,
        /// <summary>Levar terra ao depósito de construção (cavada, sobra de obra ou da pilha de fora).</summary>
        BlockDepot = 9,
        /// <summary>Encher o depósito de água (água do mapa ou solta).</summary>
        WaterDepot = 10,
        SandDepot = 11,
        MushroomDepot = 12,
        LitterDepot = 13,
        NectarDepot = 14,
        OreDepot = 15,
        /// <summary>Levar entulho, restos de cupim e terra à área de resíduos (inclui buscar a terra na pilha de fora).</summary>
        WasteRoom = 16,
        /// <summary>Levar ao depósito de nutrientes o nutriente pronto de fora dele (REQ-115).</summary>
        NutrientDepot = 17,

        // Ambientes que eram da seção Construção (pedido do desenvolvedor em 2026-12-10): cada um com interruptor e limite
        // próprios. Só a obra (levar material ao lugar em obra) conta aqui; carregar e operar seguem com a especialista.

        /// <summary>Obra dos fornos da fundição.</summary>
        Furnace = 18,
        /// <summary>Obra das bigornas da forja.</summary>
        Anvil = 19,
        /// <summary>Obra das estações da cozinha.</summary>
        Kitchen = 20,
        /// <summary>Obra das camas do hospital.</summary>
        Hospital = 21,
        /// <summary>Levar material às paredes marcadas pelo pincel Fortificar.</summary>
        Fortify = 22,
        /// <summary>Levar areia aos blocos marcados pelo pincel Reparar.</summary>
        Repair = 23,

        // Pontos de trabalho das áreas de resíduos (pedido do desenvolvedor em 2026-12-10), que eram da sala de resíduos.
        // Levar resíduo, terra e corpo às áreas segue na WasteRoom (aba Depósitos).

        /// <summary>Sala de folhas em nutrientes: levar folha a ela (da mão ou do depósito) e cuidar das folhas.</summary>
        LeafRoom = 24,
        /// <summary>Área de areia e água em terra fofa: levar a areia e a água a ela.</summary>
        SoilRoom = 25,
        /// <summary>A lixeira mexendo nos corpos e restos das áreas, acelerando a decomposição.</summary>
        CorpseCare = 26,

        /// <summary>
        /// Ir buscar um item solto no chão (bloco quebrado, pedra, planta, água) para levá-lo ao destino dele (pedido do
        /// desenvolvedor em 2026-12-11; antes contava na Coleta). Com o item na mão, a seção passa a ser a do destino.
        /// </summary>
        PickItems = 27,

        /// <summary>
        /// Fazenda de pulgões (REQ-196, etapa 3; pedido do desenvolvedor em 2026-12-12): construir as baias, encher os cochos e
        /// ordenhar. Parada, a fazendeira faz o trabalho da comum e os pulgões só pingam água.
        /// </summary>
        Farm = 28,

        // Obra dos berços e das carteiras (REQ-231, pedido do desenvolvedor em 2026-12-16), que era da seção Berçário. Levar os
        // ovos, cuidar das crias e dar aula seguem no Berçário.

        /// <summary>Obra dos berços do berçário: levar folha e terra fofa aos berços em obra.</summary>
        Cribs = 29,
        /// <summary>Obra das carteiras da Escola: levar pedra e serapilheira às carteiras em obra.</summary>
        Desks = 30,

        /// <summary>
        /// Presas (REQ-233, documento 56): arrancar os segmentos dos corpos de lagarta e minhoca e levar os pedaços
        /// à rainha, que os come como nutriente. Separada de <see cref="Waste"/> (corpos de cupim e de formiga).
        /// </summary>
        Prey = 31,
    }

    /// <summary>
    /// Comportamento da rainha (pedido do desenvolvedor em 2026-10-21): fica no ninho pondo ovos ou trabalha como uma das
    /// classes que ela cria (a mesma IA da formiga daquele papel). Gravado no save como 1 + <see cref="AntRole"/>: os
    /// valores antigos 1 (COLETAR RECURSOS) e 2 (COLETAR NUTRIENTE) viram operária e jardineira. Não renumerar.
    /// </summary>
    public enum QueenJob : byte
    {
        /// <summary>Fica na sala dela pondo ovos (o comportamento de sempre).</summary>
        Nest = 0,
        // 1 + AntRole.
        Worker = 1,
        Gardener = 2,
        Carrier = 3,
        Cutter = 4,
        Digger = 5,
        Nurse = 6,
        Soldier = 7,
        Spitter = 8,
        Midden = 9,
        Farmer = 10,
        Smelter = 11,
        Smith = 12,
        Cook = 13,
        Medic = 14,
    }

    public static class QueenJobs
    {
        /// <summary>Opções do comportamento da rainha, na ordem do painel: ninho e depois as classes de <see cref="AntRoles.All"/>.</summary>
        public static readonly QueenJob[] All = BuildAll();

        static QueenJob[] BuildAll()
        {
            var all = new QueenJob[1 + AntRoles.All.Length];
            all[0] = QueenJob.Nest;
            for (int i = 0; i < AntRoles.All.Length; i++)
                all[i + 1] = Of(AntRoles.All[i]);
            return all;
        }

        public static QueenJob Of(AntRole role) => (QueenJob)(1 + (int)role);

        /// <summary>Papel que a rainha imita; <c>false</c> no ninho.</summary>
        public static bool TryGetRole(QueenJob job, out AntRole role)
        {
            role = job == QueenJob.Nest ? AntRole.Worker : (AntRole)((int)job - 1);
            return job != QueenJob.Nest;
        }
    }

    /// <summary>
    /// Configuração das seções de trabalho: se cada uma está ativa e quantas formigas pode ter ao mesmo tempo. Seção
    /// desligada não recebe formiga nova; quem já está nela termina o que tem nas mãos (quem só cuida, sai na hora).
    /// </summary>
    public sealed class WorkPolicy
    {
        /// <summary>Limite que significa "sem limite".</summary>
        public const int Unlimited = -1;

        /// <summary>Todas as seções, na ordem do enum (o índice é o valor: contagens e save usam <c>(int)section</c>).</summary>
        public static readonly WorkSection[] All =
        {
            WorkSection.Dig, WorkSection.Build, WorkSection.Harvest, WorkSection.QueenFeed,
            WorkSection.Nursery, WorkSection.Garden, WorkSection.Dew, WorkSection.Waste,
            WorkSection.FoodDepot, WorkSection.BlockDepot, WorkSection.WaterDepot, WorkSection.SandDepot,
            WorkSection.MushroomDepot, WorkSection.LitterDepot, WorkSection.NectarDepot, WorkSection.OreDepot,
            WorkSection.WasteRoom, WorkSection.NutrientDepot,
            WorkSection.Furnace, WorkSection.Anvil, WorkSection.Kitchen, WorkSection.Hospital,
            WorkSection.Fortify, WorkSection.Repair, WorkSection.LeafRoom, WorkSection.SoilRoom, WorkSection.CorpseCare,
            WorkSection.PickItems, WorkSection.Farm, WorkSection.Cribs, WorkSection.Desks, WorkSection.Prey,
        };

        public static int Count => All.Length;

        /// <summary>Aba Trabalho do painel (lista com rolagem): as seções de produção, cuidado e a obra de cada ambiente.</summary>
        public static readonly WorkSection[] Jobs =
        {
            WorkSection.Dig, WorkSection.Build, WorkSection.Fortify, WorkSection.Repair, WorkSection.PickItems,
            WorkSection.Harvest, WorkSection.QueenFeed, WorkSection.Nursery, WorkSection.Garden, WorkSection.Dew, WorkSection.Prey,
            WorkSection.Waste, WorkSection.Furnace, WorkSection.Anvil, WorkSection.Kitchen, WorkSection.Hospital, WorkSection.Farm,
            WorkSection.Cribs, WorkSection.Desks, WorkSection.LeafRoom, WorkSection.SoilRoom, WorkSection.CorpseCare,
        };

        /// <summary>Aba Depósitos do painel: um depósito por linha e a sala de resíduos.</summary>
        public static readonly WorkSection[] Depots =
        {
            WorkSection.FoodDepot, WorkSection.BlockDepot, WorkSection.WaterDepot, WorkSection.SandDepot,
            WorkSection.MushroomDepot, WorkSection.LitterDepot, WorkSection.NectarDepot, WorkSection.OreDepot,
            WorkSection.NutrientDepot, WorkSection.WasteRoom,
        };

        /// <summary>Seção de quem leva itens ao depósito do tipo; <c>false</c> para os tipos sem seção (oficinas, armazéns).</summary>
        public static bool TryGetDepotSection(StorageKind kind, out WorkSection section)
        {
            switch (kind)
            {
                case StorageKind.Food: section = WorkSection.FoodDepot; return true;
                case StorageKind.Blocks: section = WorkSection.BlockDepot; return true;
                case StorageKind.Water: section = WorkSection.WaterDepot; return true;
                case StorageKind.Sand: section = WorkSection.SandDepot; return true;
                case StorageKind.Mushroom: section = WorkSection.MushroomDepot; return true;
                case StorageKind.Litter: section = WorkSection.LitterDepot; return true;
                case StorageKind.Nectar: section = WorkSection.NectarDepot; return true;
                case StorageKind.Ore: section = WorkSection.OreDepot; return true;
                case StorageKind.Nutrients: section = WorkSection.NutrientDepot; return true;
                default: section = default; return false;
            }
        }

        /// <summary>Tipo do depósito da seção; <see cref="StorageKind.None"/> para as demais (inclusive a sala de resíduos).</summary>
        public static StorageKind DepotOf(WorkSection section)
        {
            switch (section)
            {
                case WorkSection.FoodDepot: return StorageKind.Food;
                case WorkSection.BlockDepot: return StorageKind.Blocks;
                case WorkSection.WaterDepot: return StorageKind.Water;
                case WorkSection.SandDepot: return StorageKind.Sand;
                case WorkSection.MushroomDepot: return StorageKind.Mushroom;
                case WorkSection.LitterDepot: return StorageKind.Litter;
                case WorkSection.NectarDepot: return StorageKind.Nectar;
                case WorkSection.OreDepot: return StorageKind.Ore;
                case WorkSection.NutrientDepot: return StorageKind.Nutrients;
                default: return StorageKind.None;
            }
        }

        /// <summary>
        /// Prioridade padrão da aba Trabalho (REQ-193): a ordem fixa que a operária comum seguia antes das setas (reparo,
        /// fortificação, obra, ambientes, cuidado, salas, rainha, itens soltos, escavação, coleta e orvalho). A obra dos berços e
        /// a das carteiras ficam logo antes do Berçário, onde estavam até o REQ-231.
        /// </summary>
        public static readonly WorkSection[] DefaultJobOrder =
        {
            WorkSection.Repair, WorkSection.Fortify, WorkSection.Build, WorkSection.Furnace, WorkSection.Anvil, WorkSection.Kitchen,
            WorkSection.Hospital, WorkSection.Farm, WorkSection.Cribs, WorkSection.Desks, WorkSection.Nursery, WorkSection.Garden, WorkSection.LeafRoom, WorkSection.SoilRoom, WorkSection.Prey,
            WorkSection.Waste, WorkSection.CorpseCare, WorkSection.QueenFeed, WorkSection.PickItems, WorkSection.Dig, WorkSection.Harvest, WorkSection.Dew,
        };

        readonly bool[] _enabled = new bool[All.Length];
        readonly int[] _limits = new int[All.Length];
        readonly WorkSection[] _jobOrder = new WorkSection[DefaultJobOrder.Length];
        readonly WorkSection[] _depotOrder = new WorkSection[Depots.Length];

        /// <summary>Sobe a cada mudança (o painel só redesenha quando muda).</summary>
        public int Version { get; private set; }

        /// <summary>
        /// Prioridade da aba Trabalho, de cima para baixo (REQ-193): a formiga livre fica na primeira seção ligada, com vaga e
        /// com trabalho que ainda não tem todas as formigas de que precisa. Não altere o array; use <see cref="Move"/>.
        /// </summary>
        public WorkSection[] JobOrder => _jobOrder;

        /// <summary>Prioridade da aba Depósitos (REQ-193): sem trabalho na fila do Trabalho, a formiga abastece nesta ordem.</summary>
        public WorkSection[] DepotOrder => _depotOrder;

        public WorkPolicy() => Reset();

        /// <summary>Tudo ativo, sem limite e na prioridade padrão (o padrão de uma colônia nova).</summary>
        public void Reset()
        {
            for (int i = 0; i < _enabled.Length; i++)
            {
                _enabled[i] = true;
                _limits[i] = Unlimited;
            }
            Array.Copy(DefaultJobOrder, _jobOrder, _jobOrder.Length);
            Array.Copy(Depots, _depotOrder, _depotOrder.Length);
            Version++;
        }

        /// <summary>Só a prioridade da aba Trabalho volta à padrão (botão ORDEM PADRÃO da aba Produção, REQ-231).</summary>
        public void ResetJobOrder()
        {
            Array.Copy(DefaultJobOrder, _jobOrder, _jobOrder.Length);
            Version++;
        }

        /// <summary>Posição da seção na prioridade da aba dela (0 = topo); -1 se não está em nenhuma das duas.</summary>
        public int PriorityOf(WorkSection section)
        {
            int i = Array.IndexOf(_jobOrder, section);
            return i >= 0 ? i : Array.IndexOf(_depotOrder, section);
        }

        /// <summary>Sobe (<paramref name="delta"/> = -1) ou desce (+1) a seção na prioridade da aba dela. <c>false</c> = já na ponta.</summary>
        public bool Move(WorkSection section, int delta)
        {
            WorkSection[] order = Array.IndexOf(_jobOrder, section) >= 0 ? _jobOrder : _depotOrder;
            int from = Array.IndexOf(order, section);
            int to = from + Math.Sign(delta);
            if (from < 0 || delta == 0 || to < 0 || to >= order.Length)
                return false;
            order[from] = order[to];
            order[to] = section;
            Version++;
            return true;
        }

        /// <summary>Prioridades para o save: o valor de cada seção, de cima para baixo.</summary>
        public void CopyOrderTo(byte[] jobs, byte[] depots)
        {
            for (int i = 0; i < _jobOrder.Length; i++)
                jobs[i] = (byte)_jobOrder[i];
            for (int i = 0; i < _depotOrder.Length; i++)
                depots[i] = (byte)_depotOrder[i];
        }

        /// <summary>
        /// Restaura as prioridades do save. Valor desconhecido, repetido ou de outra aba é ignorado; seções que o save não tem
        /// (saves antigos, seção nova) entram no fim, na ordem padrão. Exceção: save de antes do REQ-231 (sem a obra dos
        /// berços) põe a obra dos berços e a das carteiras logo acima do Berçário, a posição em que a obra estava; save de antes
        /// do REQ-233 (sem a seção Presas) a põe logo acima do desmembramento (<see cref="WorkSection.Waste"/>), como na padrão.
        /// </summary>
        public void RestoreOrder(byte[] jobs, byte[] depots)
        {
            RestoreOrder(_jobOrder, DefaultJobOrder, jobs);
            if (jobs != null && jobs.Length > 0 && Array.IndexOf(jobs, (byte)WorkSection.Cribs) < 0)
            {
                PlaceAbove(WorkSection.Cribs, WorkSection.Nursery);
                PlaceAbove(WorkSection.Desks, WorkSection.Nursery);
            }
            if (jobs != null && jobs.Length > 0 && Array.IndexOf(jobs, (byte)WorkSection.Prey) < 0)
                PlaceAbove(WorkSection.Prey, WorkSection.Waste);
            RestoreOrder(_depotOrder, Depots, depots);
            Version++;
        }

        /// <summary>Tira <paramref name="section"/> do lugar e a põe logo acima de <paramref name="below"/> na fila do Trabalho.</summary>
        void PlaceAbove(WorkSection section, WorkSection below)
        {
            int from = Array.IndexOf(_jobOrder, section);
            if (from < 0 || Array.IndexOf(_jobOrder, below) < 0)
                return;
            Array.Copy(_jobOrder, from + 1, _jobOrder, from, _jobOrder.Length - from - 1);
            int to = Array.IndexOf(_jobOrder, below, 0, _jobOrder.Length - 1);
            Array.Copy(_jobOrder, to, _jobOrder, to + 1, _jobOrder.Length - 1 - to);
            _jobOrder[to] = section;
        }

        static void RestoreOrder(WorkSection[] order, WorkSection[] defaults, byte[] saved)
        {
            int n = 0;
            if (saved != null)
                foreach (byte value in saved)
                {
                    var section = (WorkSection)value;
                    if (n < order.Length && Array.IndexOf(defaults, section) >= 0 && Array.IndexOf(order, section, 0, n) < 0)
                        order[n++] = section;
                }
            foreach (WorkSection section in defaults)
                if (Array.IndexOf(order, section, 0, n) < 0)
                    order[n++] = section;
        }

        /// <summary>Só as seções dadas voltam a ativas e sem limite (o botão de cada aba do painel).</summary>
        public void Reset(WorkSection[] sections)
        {
            foreach (WorkSection section in sections)
            {
                _enabled[(int)section] = true;
                _limits[(int)section] = Unlimited;
            }
            Version++;
        }

        public bool IsEnabled(WorkSection section) => _enabled[(int)section];

        /// <summary>Máximo de formigas na seção; <see cref="Unlimited"/> = sem limite.</summary>
        public int LimitOf(WorkSection section) => _limits[(int)section];

        public void SetEnabled(WorkSection section, bool enabled)
        {
            if (_enabled[(int)section] == enabled)
                return;
            _enabled[(int)section] = enabled;
            Version++;
        }

        /// <param name="limit">Formigas (0 ou mais) ou <see cref="Unlimited"/>.</param>
        public void SetLimit(WorkSection section, int limit)
        {
            limit = limit < 0 ? Unlimited : limit;
            if (_limits[(int)section] == limit)
                return;
            _limits[(int)section] = limit;
            Version++;
        }

        /// <summary>A seção aceita mais uma formiga, com <paramref name="current"/> já nela.</summary>
        public bool HasRoom(WorkSection section, int current)
        {
            int limit = _limits[(int)section];
            return limit == Unlimited || current < limit;
        }

        /// <summary>Estado para o save: um byte de ativo e um int de limite por seção, na ordem de <see cref="All"/>.</summary>
        public void CopyTo(bool[] enabled, int[] limits)
        {
            Array.Copy(_enabled, enabled, _enabled.Length);
            Array.Copy(_limits, limits, _limits.Length);
        }

        /// <summary>
        /// Restaura do save; seções que o save não tem (versões antigas) ficam no padrão. Save de antes do REQ-231 (sem a obra
        /// dos berços): a obra dos berços e a das carteiras começam ligadas ou paradas como o Berçário, de onde saíram.
        /// </summary>
        public void Restore(bool[] enabled, int[] limits)
        {
            Reset();
            int n = Math.Min(_enabled.Length, Math.Min(enabled?.Length ?? 0, limits?.Length ?? 0));
            for (int i = 0; i < n; i++)
            {
                _enabled[i] = enabled[i];
                _limits[i] = limits[i] < 0 ? Unlimited : limits[i];
            }
            if (n > (int)WorkSection.Nursery && n <= (int)WorkSection.Cribs)
                _enabled[(int)WorkSection.Cribs] = _enabled[(int)WorkSection.Desks] = _enabled[(int)WorkSection.Nursery];
            Version++;
        }
    }

    /// <summary>
    /// Ritmo de produção da colônia em unidades por segundo de jogo, medido numa janela deslizante de
    /// <see cref="WindowSeconds"/> (amostras a cada segundo simulado; não depende da velocidade nem do FPS).
    /// </summary>
    public sealed class ColonyRates
    {
        public const int WindowSeconds = 10;

        /// <summary>Contadores acumulados que viram ritmo.</summary>
        public enum Counter
        {
            /// <summary>Nutrientes que chegaram à rainha (entregues ou comidos por ela).</summary>
            NutrientsToQueen,
            /// <summary>Nutrientes que brotaram dos canteiros.</summary>
            NutrientsGrown,
            /// <summary>Pedaços de planta guardados nos canteiros.</summary>
            PlantsHarvested,
            /// <summary>Terra cavada e despejada fora.</summary>
            SoilDumped,
        }

        static readonly int CounterCount = Enum.GetValues(typeof(Counter)).Length;

        // Anel de amostras: [amostra, contador]. A amostra i foi tirada no segundo _times[i].
        readonly float[,] _samples = new float[WindowSeconds + 1, CounterCount];
        readonly float[] _times = new float[WindowSeconds + 1];
        readonly float[] _current = new float[CounterCount];
        int _head = -1;
        int _filled;
        float _nextSample;

        /// <summary>Recomeça a medição (mapa novo ou save carregado).</summary>
        public void Reset(float time)
        {
            _head = -1;
            _filled = 0;
            _nextSample = time;
        }

        /// <summary>Guarda os contadores de agora; uma amostra por segundo simulado.</summary>
        public void Sample(float time, float toQueen, float grown, float harvested, float dumped)
        {
            _current[(int)Counter.NutrientsToQueen] = toQueen;
            _current[(int)Counter.NutrientsGrown] = grown;
            _current[(int)Counter.PlantsHarvested] = harvested;
            _current[(int)Counter.SoilDumped] = dumped;
            if (time < _nextSample)
                return;
            _nextSample = time + 1f;
            _head = (_head + 1) % _times.Length;
            _times[_head] = time;
            for (int c = 0; c < CounterCount; c++)
                _samples[_head, c] = _current[c];
            if (_filled < _times.Length)
                _filled++;
        }

        /// <summary>Unidades por segundo na janela (0 até haver duas amostras).</summary>
        public float PerSecond(Counter counter)
        {
            if (_filled < 2)
                return 0f;
            int oldest = (_head - _filled + 1 + _times.Length) % _times.Length;
            float span = _times[_head] - _times[oldest];
            if (span <= 0f)
                return 0f;
            return (_samples[_head, (int)counter] - _samples[oldest, (int)counter]) / span;
        }
    }
}
