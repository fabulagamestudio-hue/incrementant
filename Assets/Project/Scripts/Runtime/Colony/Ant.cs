using System;
using Fabula.Incrementant.World;

namespace Fabula.Incrementant.Colony
{
    public enum AntState
    {
        Idle,
        Digging,
        Carrying,
        /// <summary>Pegando um pixel de terra da pilha de fora (modo construir). O alvo fica em DigX/DigY.</summary>
        Gathering,
        /// <summary>Levando a terra pegada até o ponto de construção.</summary>
        Hauling,
        /// <summary>Encaixando a terra numa célula marcada para construção. O alvo fica em DigX/DigY.</summary>
        Placing,
        /// <summary>Indo até a sala de nutrientes buscar um nutriente guardado para a rainha.</summary>
        Fetching,
        /// <summary>Levando um nutriente até a rainha (ela o consome ao receber).</summary>
        Delivering,
        /// <summary>Indo buscar o ovo que a rainha pôs (<see cref="Ant.EggId"/>). Valor novo: não renumerar os de cima (vão para o save).</summary>
        FetchingEgg,
        /// <summary>Levando o ovo na boca até um ponto livre do berçário.</summary>
        CarryingEgg,
        /// <summary>Cuidando do berçário: indo até uma cria ou parada ao lado dela (<see cref="Ant.EggId"/> = a cria). Valor novo: não renumerar.</summary>
        Tending,
        /// <summary>Levando uma cria na boca para outro ponto do berçário (<see cref="Ant.EggId"/> = a cria).</summary>
        MovingBrood,
        /// <summary>Cuidando da sala de nutrientes: indo a um canteiro que brota ou parada ao lado dele.</summary>
        Gardening,
        /// <summary>Obsoleto: levava um pixel que curava para outro slot. Só aparece em saves antigos (volta ociosa).</summary>
        MovingNutrient,
        /// <summary>Levando terra fofa para montar um canteiro na sala de nutrientes. Valor novo: não renumerar.</summary>
        BringingSoil,
        /// <summary>Indo buscar um bloco de água no mapa para regar um canteiro com planta.</summary>
        FetchingWater,
        /// <summary>Levando o bloco de água até o canteiro com planta.</summary>
        CarryingWater,
        /// <summary>Indo à terra solta de fora (a pilha do despejo) buscar terra fofa para um canteiro.</summary>
        FetchingSoil,
        /// <summary>Pegando a terra fofa da pilha de fora (o alvo fica em DigX/DigY); depois leva ao canteiro.</summary>
        GatheringSoil,
        /// <summary>Ataque de cupins: largou o trabalho e vai morder o cupim mais perto (ou já está mordendo). Valor novo: não renumerar.</summary>
        Fighting,
        /// <summary>Desmembrando o corpo de um cupim (o alvo fica em TargetX/TargetY); termina com uma folha ou um resto na boca.</summary>
        Dismembering,
        /// <summary>Levando entulho ou restos de cupim até a área de resíduos.</summary>
        CarryingWaste,
        /// <summary>Jardineira cuidando da sala Gotas de Orvalho: vai até a queda das gotas e fica ao lado, acelerando-as. Valor novo: não renumerar.</summary>
        TendingDew,
        /// <summary>
        /// Indo pegar um item guardado (<see cref="Ant.StoreUse"/>): de um depósito para quem consome, ou um item solto para o
        /// destino dele. Valor novo: não renumerar.
        /// </summary>
        TakingStored,
        /// <summary>Indo tirar uma companheira soterrada (<see cref="Ant.RescueTarget"/>) ou já cavando por ela. Valor novo: não renumerar; não vai para o save.</summary>
        Rescuing,
        /// <summary>
        /// Fazendeira levando areia ou água (<see cref="Ant.FarmItem"/>) ao cocho reservado de um pulgão (<see cref="Ant.TargetX"/>,
        /// <see cref="Ant.TargetY"/>). Valor novo: não renumerar; não vai para o save (volta ociosa).
        /// </summary>
        FeedingAphid,
        /// <summary>
        /// Fazendeira ordenhando um pulgão (<see cref="Ant.EggId"/> = id do pulgão): vai até ele e fica ao lado. Valor novo: não
        /// renumerar; não vai para o save (volta ociosa).
        /// </summary>
        TendingAphid,
        /// <summary>
        /// Levando o corpo inteiro de um cupim (<see cref="Ant.CarriedCorpse"/>) a uma área de resíduos (pedido do
        /// desenvolvedor em 2026-10-26). Valor novo: não renumerar; não vai para o save (volta ociosa, o corpo no chão).
        /// </summary>
        CarryingCorpse,
        /// <summary>
        /// Alimentando uma larva com fome (<see cref="Ant.EggId"/> = a larva): vai até a rainha, pega 1 nutriente
        /// (<see cref="Ant.HoldsFood"/>) e o leva até a larva (pedido do desenvolvedor em 2026-10-26). Valor novo: não
        /// renumerar; não vai para o save (volta ociosa e o nutriente volta à rainha).
        /// </summary>
        FeedingBrood,
        /// <summary>
        /// Cuidando da sala de folhas em nutrientes (<see cref="Ant.EggId"/> = célula + 1 da folha, em <see cref="Ant.TargetX"/>,
        /// <see cref="Ant.TargetY"/>; pedido do desenvolvedor em 2026-10-26). Valor novo: não renumerar; não vai para o save.
        /// </summary>
        TendingLeaves,
        /// <summary>
        /// Levando um grão de areia a um bloco com dano dentro da marca do pincel Reparar (pedido do desenvolvedor em
        /// 2026-10-26). Valor novo: não renumerar; não vai para o save (volta carregando a areia, rumo ao depósito ou ao despejo).
        /// </summary>
        Repairing,
        /// <summary>
        /// Levando terra, pedra ou barra a uma parede dentro da marca do pincel Fortificar (REQ-104, 2026-12-03). Valor novo:
        /// não renumerar; não vai para o save (volta carregando o material, rumo ao depósito ou ao despejo).
        /// </summary>
        Fortifying,
        /// <summary>
        /// Aluna da Escola (REQ-112): vai até a sala e anda por ela, sem trabalhar, até a aula terminar e ela trocar de classe
        /// (<see cref="Ant.SchoolTarget"/>). Valor novo: não renumerar; volta ociosa do save (a matrícula vai à parte).
        /// </summary>
        Studying,
        /// <summary>
        /// Cuidando de uma aluna da Escola (<see cref="Ant.EggId"/> = <see cref="Ant.SchoolId"/> dela), como a cria no berçário
        /// (REQ-112). Valor novo: não renumerar; não vai para o save.
        /// </summary>
        Teaching,
        /// <summary>
        /// Levando um item (<see cref="Ant.FarmItem"/>) ao forno reservado (<see cref="Ant.TargetX"/>, <see cref="Ant.TargetY"/> =
        /// a boca), para a obra ou a carga, ou indo tirar a barra pronta (<see cref="Ant.FarmItem"/> vazio; REQ-114, etapa 3).
        /// Valor novo: não renumerar; não vai para o save (volta carregando o que tinha na mão).
        /// </summary>
        TendingFurnace,
        /// <summary>
        /// Levando um item (<see cref="Ant.FarmItem"/>) à bigorna reservada (<see cref="Ant.TargetX"/>, <see cref="Ant.TargetY"/> =
        /// a boca), para a obra ou a carga, ou indo tirar o equipamento pronto (<see cref="Ant.FarmItem"/> vazio; REQ-114,
        /// etapa 4). Valor novo: não renumerar; não vai para o save (volta carregando o que tinha na mão).
        /// </summary>
        TendingAnvil,
        /// <summary>
        /// Ferreira forjando ao lado da bigorna (<see cref="Ant.TargetX"/>, <see cref="Ant.TargetY"/> = a boca), com
        /// <see cref="Ant.Interacting"/> enquanto martela (REQ-114, etapa 4). Valor novo: não renumerar; volta ociosa do save.
        /// </summary>
        Forging,
        /// <summary>
        /// Levando um item (<see cref="Ant.FarmItem"/>) à estação da cozinha reservada (<see cref="Ant.TargetX"/>,
        /// <see cref="Ant.TargetY"/> = a boca), para a obra ou a carga; com <c>AntColony.StoveNutrient</c>, busca o nutriente
        /// (na boca, <see cref="Ant.NutrientLoad"/>) antes (REQ-117). Valor novo: não renumerar; não vai para o save.
        /// </summary>
        TendingStove,
        /// <summary>
        /// Cozinhando ao lado da estação carregada (<see cref="Ant.TargetX"/>, <see cref="Ant.TargetY"/> = a boca), com
        /// <see cref="Ant.Interacting"/> enquanto mexe a panela (REQ-117). Valor novo: não renumerar; volta ociosa do save.
        /// </summary>
        Cooking,
        /// <summary>
        /// Lixeira mexendo no corpo inteiro deitado numa área de resíduos (<see cref="Ant.TendedCorpse"/>; <see cref="Ant.EggId"/>
        /// = lado, 1 esquerdo e 2 direito) ou num resto de cupim solto guardado nela (<see cref="Ant.TendedRemains"/>), o que
        /// acelera a decomposição (pedido do desenvolvedor em 2026-12-06). Valor novo:
        /// não renumerar; não vai para o save (volta ociosa).
        /// </summary>
        TendingCorpse,
        /// <summary>
        /// Levando o corpo de uma formiga morta (<see cref="Ant.CarriedAntCorpse"/>) à rainha, que o come (REQ-141). Valor
        /// novo: não renumerar; não vai para o save (volta ociosa, o corpo no chão).
        /// </summary>
        CarryingAntCorpse,
        /// <summary>
        /// Médica levando uma dose de nutriente da rainha (<see cref="Ant.HoldsFood"/>) à formiga deitada na cama do hospital
        /// (<see cref="Ant.TargetX"/>/<see cref="Ant.TargetY"/> = boca da cama), REQ-142. Valor novo: não renumerar; não vai
        /// para o save (volta ociosa, a dose volta à rainha).
        /// </summary>
        Treating,
        /// <summary>
        /// Levando um item da obra (<see cref="Ant.FarmItem"/>: pedra, areia ou <c>AntColony.BedNutrient</c>) à cama do hospital
        /// reservada (<see cref="Ant.TargetX"/>/<see cref="Ant.TargetY"/> = a boca); o nutriente sai do saldo da rainha e vai na
        /// boca (<see cref="Ant.HoldsFood"/>). Valor novo: não renumerar; não vai para o save (o nutriente se perde, como a dose).
        /// </summary>
        TendingBed,
        /// <summary>
        /// Levando um item da obra (<see cref="Ant.FarmItem"/>: folha ou terra fofa) ao berço do berçário reservado
        /// (<see cref="Ant.TargetX"/>/<see cref="Ant.TargetY"/> = a boca), REQ-196. Valor novo: não renumerar; não vai para o save
        /// (o item na mão segue como carga comum).
        /// </summary>
        TendingCrib,
        /// <summary>
        /// Levando um item da obra (<see cref="Ant.FarmItem"/>: pedra ou serapilheira) à carteira da Escola reservada
        /// (<see cref="Ant.TargetX"/>/<see cref="Ant.TargetY"/> = a boca), REQ-196 etapa 2. Valor novo: não renumerar; não vai para
        /// o save (o item na mão segue como carga comum).
        /// </summary>
        TendingDesk,
        /// <summary>
        /// Levando um item da obra (<see cref="Ant.FarmItem"/>: areia na mão ou água na boca) à baia da fazenda de pulgões
        /// reservada (<see cref="Ant.TargetX"/>/<see cref="Ant.TargetY"/> = a boca), REQ-196 etapa 3. Valor novo: não renumerar;
        /// não vai para o save (a areia na mão segue como carga comum; a água se perde).
        /// </summary>
        TendingStall,
        /// <summary>
        /// Seção Presas (REQ-233): indo a um corpo de presa pelo campo das presas, mordendo um segmento ou buscando um pedaço
        /// solto. Valor novo: não renumerar; não vai para o save (volta ociosa).
        /// </summary>
        CuttingPrey,
        /// <summary>
        /// Levando um pedaço de presa (<see cref="Ant.CarriedPrey"/>) à rainha, que o come (REQ-233). Valor novo: não renumerar;
        /// não vai para o save (volta ociosa, o pedaço no chão).
        /// </summary>
        CarryingPreyPiece,
    }


    /// <summary>
    /// Pedido que a formiga ociosa aceitou e ainda está indo atender, sem o bloco na mão (não vai para o save). Enquanto
    /// vale, ela conta como quem atende o pedido, e as outras não saem atrás do mesmo.
    /// </summary>
    public enum AntErrand : byte
    {
        None,
        /// <summary>Indo cortar a planta-alvo (ou esperando a vez no pé dela).</summary>
        Cut,
        /// <summary>Indo à pilha de fora buscar terra para a obra.</summary>
        Build,
        /// <summary>Indo à pilha de fora buscar terra para as paredes marcadas com Fortificar (REQ-106).</summary>
        Fortify,
    }

    /// <summary>
    /// Papel de gameplay da formiga (valores gravados no save: não renumerar). Quem corta plantas está em
    /// <see cref="AntRoles.Harvests"/>. A jardineira cuida da sala de nutrientes (o cultivo). O soldado
    /// só ataca: libera-se depois do primeiro ataque de cupins (nó S0 da árvore da rainha). A cuspideira também luta, mas
    /// de longe (cospe ácido; nó K0); a lixeira cuida dos resíduos (corpos, itens soltos, terra da área; nó W0). As duas
    /// vieram do pedido do desenvolvedor de 2026-10-21. A fazendeira (nó Z0, pedido de 2026-10-22) enche os cochos dos
    /// pulgões e os ordenha na fazenda. A fundidora (nó U0) e a ferreira (nó H0) cuidam da fundição e da forja (REQ-114,
    /// documento 51).
    /// </summary>
    public enum AntRole : byte
    {
        Worker = 0,
        Gardener = 1,
        Carrier = 2,
        Cutter = 3,
        Digger = 4,
        Nurse = 5,
        Soldier = 6,
        Spitter = 7,
        Midden = 8,
        Farmer = 9,
        Smelter = 10,
        Smith = 11,
        /// <summary>Cozinheira (REQ-117): constrói e carrega as estações da cozinha e cozinha o nutriente melhor.</summary>
        Cook = 12,
        /// <summary>Médica (REQ-143): leva as mortas às camas do hospital e as trata com nutriente da rainha até voltarem.</summary>
        Medic = 13,
    }

    /// <summary>Números por papel, vindos da seção 15 do design (velocidade e custo alimentar) e do que cada papel muda hoje no jogo.</summary>
    public static class AntRoles
    {
        /// <summary>Papéis que a rainha sabe criar, na ordem de exibição.</summary>
        public static readonly AntRole[] All =
            {
                AntRole.Worker, AntRole.Carrier, AntRole.Cutter, AntRole.Digger, AntRole.Gardener, AntRole.Farmer, AntRole.Cook,
                AntRole.Nurse, AntRole.Medic, AntRole.Smelter, AntRole.Smith, AntRole.Midden, AntRole.Soldier, AntRole.Spitter,
            };

        const float BaseSpeed = 24f; // células/s da operária comum no design

        /// <summary>Velocidade relativa à da comum (design: comum 24, carregadora 28, cortadeira 26, escavadora 24, jardineira 22).</summary>
        public static float SpeedFactor(AntRole role)
        {
            switch (role)
            {
                case AntRole.Carrier: return 28f / BaseSpeed;
                case AntRole.Cutter: return 26f / BaseSpeed;
                case AntRole.Gardener: return 22f / BaseSpeed;
                case AntRole.Nurse:
                case AntRole.Medic: // REQ-143 (suposição: como a cuidadora)
                case AntRole.Midden: return 26f / BaseSpeed;
                // A ferreira ficaria em 20 (documento 51), mas a comum precisa continuar a mais lenta (teto 0,9 × 24).
                case AntRole.Farmer:
                case AntRole.Cook:
                case AntRole.Smelter:
                case AntRole.Smith: return 22f / BaseSpeed;
                default: return 1f;
            }
        }

        /// <summary>Multiplica o tempo de escavar e de pegar material para construir: a escavadora faz o dobro do trabalho por segundo (32 contra 16 células/s).</summary>
        public static float DigTimeFactor(AntRole role) => role == AntRole.Digger ? 0.5f : 1f;

        /// <summary>Multiplica o tempo de cortar planta: a cortadeira corta em 1 s o que a comum corta em 2 s.</summary>
        public static float CutTimeFactor(AntRole role) => role == AntRole.Cutter ? 0.5f : 1f;

        /// <summary>Leva o ovo da rainha ao berçário: a operária comum e a carregadora (transportar é o trabalho dela).</summary>
        public static bool CarriesEggs(AntRole role) => role == AntRole.Worker || role == AntRole.Carrier || role == AntRole.Nurse;

        /// <summary>Cuida do berçário (design 14/19/26): a comum quando falta cuidado e a cuidadora, que o faz antes de tudo.</summary>
        public static bool Tends(AntRole role) => role == AntRole.Worker || role == AntRole.Nurse;

        /// <summary>A cuidadora vive no berçário: cuida antes de carregar ovo; a comum carrega o ovo primeiro.</summary>
        public static bool TendsFirst(AntRole role) => role == AntRole.Nurse;

        /// <summary>Cuida da sala de nutrientes (design 14/26): a comum quando falta cuidado e a jardineira, que o faz antes de tudo.</summary>
        public static bool Gardens(AntRole role) => role == AntRole.Worker || role == AntRole.Gardener;

        /// <summary>Papéis que cuidam da sala de folhas em nutrientes: a lixeira (especialista) e a comum (2026-10-26).</summary>
        public static bool TendsLeaves(AntRole role) => role == AntRole.Worker || role == AntRole.Midden;

        /// <summary>Trabalha na sala Gotas de Orvalho (terra fofa, folha): a comum e a jardineira.</summary>
        public static bool WorksDew(AntRole role) => role == AntRole.Worker || role == AntRole.Gardener;

        /// <summary>A jardineira vive na sala de nutrientes e só cuida dela (ou leva nutriente à rainha).</summary>
        public static bool GardensFirst(AntRole role) => role == AntRole.Gardener;

        /// <summary>
        /// Corta plantas da superfície: a cortadeira (dedicada) e, quando não têm outra tarefa, a comum e a carregadora
        /// (design 14/24: a carregadora corta sozinha; a comum corta, coleta e transporta). A jardineira cuida do cultivo de
        /// fungo (design 26), que ainda não existe, e a escavadora prioriza obras.
        /// </summary>
        public static bool Harvests(AntRole role) => role == AntRole.Worker || role == AntRole.Carrier || role == AntRole.Cutter;

        /// <summary>Só a cortadeira vive de cortar; as demais cortam apenas depois de buscar nutriente, cavar e construir.</summary>
        public static bool CutsFirst(AntRole role) => role == AntRole.Cutter;

        /// <summary>Busca água no mapa para regar os canteiros: a comum, a jardineira (o cultivo é dela) e a carregadora.</summary>
        public static bool CarriesWater(AntRole role) => role == AntRole.Worker || role == AntRole.Gardener || role == AntRole.Carrier;

        /// <summary>Leva nutrientes prontos à rainha: a escavadora não (ela prioriza obras), nem as guerreiras e a lixeira.</summary>
        public static bool FetchesNutrients(AntRole role) =>
            role != AntRole.Digger && role != AntRole.Nurse && !IsWarrior(role) && role != AntRole.Midden && role != AntRole.Farmer &&
            role != AntRole.Smelter && role != AntRole.Smith && role != AntRole.Cook && role != AntRole.Medic;

        /// <summary>Cuida da fazenda de pulgões (enche os cochos e ordenha): só a fazendeira.</summary>
        public static bool Farms(AntRole role) => role == AntRole.Farmer;

        /// <summary>Desmembra corpos de cupim e leva as partes (design 08/21: comuns retiram corpos), além das guerreiras e da lixeira.</summary>
        public static bool ClearsCorpses(AntRole role) =>
            role == AntRole.Worker || role == AntRole.Carrier || IsWarrior(role) || role == AntRole.Midden || role == AntRole.Medic;

        /// <summary>Guerreiras: caçam os cupins da superfície, vão aos postos de guarda e, fora do ataque, só tiram corpos.</summary>
        public static bool IsWarrior(AntRole role) => role == AntRole.Soldier || role == AntRole.Spitter;

        /// <summary>A cuspideira ataca de longe (<see cref="RaidSettings.SpitRange"/>) em vez de morder.</summary>
        public static bool Spits(AntRole role) => role == AntRole.Spitter;

        /// <summary>
        /// Vida (pontos de dano) da tabela 15 do design: comum, cortadeira, jardineira e cuidadora 6; carregadora e escavadora 8;
        /// soldado 18. Cuspideira 8 (frágil: luta de longe) e lixeira 6 são valores assumidos (2026-10-21).
        /// </summary>
        public static float BaseHealth(AntRole role)
        {
            switch (role)
            {
                case AntRole.Carrier:
                case AntRole.Digger:
                case AntRole.Spitter: return 8f;
                case AntRole.Soldier: return 18f;
                default: return 6f;
            }
        }

        /// <summary>Dano por segundo da tabela 15 do design: 1 para as produtivas (autodefesa), 3 para o soldado.</summary>
        public static float BaseDamage(AntRole role) => role == AntRole.Soldier ? 3f : 1f;

        /// <summary>Alimento por cria no design (N): comum 18, carregadora 24, cortadeira 24, escavadora 28, jardineira 26.</summary>
        public static int FoodCost(AntRole role)
        {
            switch (role)
            {
                case AntRole.Carrier:
                case AntRole.Cutter: return 24;
                case AntRole.Digger: return 28;
                case AntRole.Gardener:
                case AntRole.Nurse:
                case AntRole.Medic: return 26; // REQ-143 (suposição: como a cuidadora)
                case AntRole.Soldier: return 34;
                case AntRole.Spitter: return 30;
                case AntRole.Midden: return 20;
                case AntRole.Farmer: return 24;
                case AntRole.Smelter: return 30; // REQ-114, documento 51 (suposição)
                case AntRole.Smith: return 40;
                case AntRole.Cook: return 26; // REQ-117 (suposição: como a jardineira)
                default: return 18;
            }
        }

        public static string Label(AntRole role)
        {
            switch (role)
            {
                case AntRole.Carrier: return "Carregadora";
                case AntRole.Cutter: return "Cortadeira";
                case AntRole.Digger: return "Escavadora";
                case AntRole.Gardener: return "Jardineira";
                case AntRole.Nurse: return "Cuidadora";
                case AntRole.Soldier: return "Soldado";
                case AntRole.Spitter: return "Cuspideira";
                case AntRole.Midden: return "Lixeira";
                case AntRole.Farmer: return "Fazendeira";
                case AntRole.Smelter: return "Fundidora";
                case AntRole.Smith: return "Ferreira";
                case AntRole.Cook: return "Cozinheira";
                case AntRole.Medic: return "Médica";
                default: return "Operária";
            }
        }
    }

    /// <summary>
    /// Política da rainha para as próximas formigas: <see cref="Automatic"/> segue a necessidade do formigueiro
    /// (<c>AntColony.AutomaticNeed</c>),
    /// <see cref="Specific"/> cria sempre o papel escolhido e <see cref="Paused"/> não cria.
    /// </summary>
    public enum QueenMode : byte
    {
        Automatic = 0,
        Specific = 1,
        Paused = 2,
    }

    /// <summary>
    /// Como a rainha trata os cupins no formigueiro (pedido do desenvolvedor em 2026-10-18): <see cref="Defensive"/> só morde
    /// de volta quem acabou de mordê-la; <see cref="Offensive"/> morde qualquer cupim ao alcance.
    /// </summary>
    public enum QueenStance : byte
    {
        Defensive = 0,
        Offensive = 1,
    }

    /// <summary>Estado de execução de uma formiga. Ocupa uma célula; o desenho pode ser maior.</summary>
    public sealed class Ant
    {
        public AntRole Role;
        /// <summary>
        /// Sem trabalho do próprio papel, a formiga faz o da comum (pedido do desenvolvedor em 2026-10-19). Vale até ela ficar
        /// ociosa de novo, quando volta a olhar primeiro o trabalho do papel. Não vai para o save.
        /// </summary>
        public bool ActingAsWorker;
        /// <summary>
        /// Segunda função (KI-033, pedido do desenvolvedor em 2026-10-20): a seção que a colônia mais precisava quando o papel
        /// da formiga ficou sem trabalho (<see cref="WorkSection"/> como int; -1 = nenhuma, faz o da operária). Escolhida pela
        /// necessidade, não fixa por papel. Não vai para o save.
        /// </summary>
        public int SecondFunction = -1;
        /// <summary>Papel cujas regras de tarefa a formiga segue agora. Velocidade, carga, vida e ritmos seguem sempre <see cref="Role"/>.</summary>
        public AntRole TaskRole => ActingAsWorker ? AntRole.Worker : Role;
        /// <summary>
        /// Escola (REQ-112): classe de destino (<see cref="AntRole"/> como int; -1 = não é aluna) e progresso da aula (0 a 1).
        /// Chamada, a formiga termina o que tem nas mãos e vai à Escola. Vão para o save (versão 33).
        /// </summary>
        public int SchoolTarget = -1;
        public float SchoolProgress;
        /// <summary>Número da aluna nesta sessão (0 = não é aluna): o alvo de quem cuida dela. Não vai para o save.</summary>
        public int SchoolId;
        /// <summary>A aula já avançou neste passo pelo ritmo de quem a toca (só durante <c>AdvanceSchool</c>).</summary>
        public bool SchoolBoosted;
        /// <summary>
        /// Memória (nó EME da árvore da Escola): classe de destino (-1 = nenhuma) e progresso que a aluna cancelada guardou; volta
        /// se ela for chamada de novo para a mesma classe. Vão para o save (versão 34).
        /// </summary>
        public int SchoolMemoryTarget = -1;
        public float SchoolMemory;
        public int X;
        public int Y;
        public int FacingX = 1;
        /// <summary>Direção (índice de <see cref="AntNavigation"/>) do último passo; -1 = nenhum. Desempata a descida pelo campo.</summary>
        public int LastMove = -1;
        public AntState State;
        public float Cooldown;
        public int DigX;
        public int DigY;
        /// <summary>
        /// Golpes no bloco (REQ-072): célula (índice) que a formiga está golpeando e o tempo de soltá-la inteira, sem o dano que
        /// ela já tinha. -1 = nenhuma (planta, mordida de cupim, golpe rápido demais para rachar). Não vai para o save.
        /// </summary>
        public int HitCell = -1;
        public float HitTotal;
        /// <summary>Golpes já dados no bloco atual (cada golpe novo toca <see cref="Audio.SfxId.BlockHit"/>). Não vai para o save.</summary>
        public int HitsDone;
        /// <summary>
        /// Corte de planta (pincel Coletar e cortadeiras): tempo total do corte em andamento, só para a barra de HP; 0 = não está
        /// cortando. A planta não racha nem guarda dano na célula. Não vai para o save.
        /// </summary>
        public float CutTotal;
        /// <summary>
        /// Mutirão de escavação: a formiga que está ajudando a soltar o bloco de outra (ver AntColony.Assist.cs). Só a
        /// dona do bloco pega o pixel; quem ajuda soma tempo de trabalho e volta a procurar o que fazer. Não vai para o save.
        /// </summary>
        public Ant AssistOf;
        public int DumpTargetX;
        /// <summary>Faixa de despejo escolhida ao pegar o pixel (índice em <see cref="AntColony.DumpStrips"/>; -1 = nenhuma).</summary>
        public int DumpSide = -1;
        /// <summary>Pixels desta formiga contados em <c>InFlight</c> da faixa escolhida (saem um a um ao soltar).</summary>
        public int DumpPixels;
        /// <summary>Pixel na mão em <see cref="AntState.Carrying"/>: terra vai ao despejo; planta, à sala de nutrientes.</summary>
        public CellMaterial Carried;
        public byte CarriedShade;
        /// <summary>
        /// Célula (índice da grade) de onde saiu o pixel do topo, para o desenho mostrar o mesmo bloco que estava no
        /// terreno; -1 = sem origem conhecida. Só visual: não muda a simulação nem vai para o save.
        /// </summary>
        public int CarriedFrom = -1;
        /// <summary>
        /// Pedaço de corpo de cupim na boca (pedido do desenvolvedor em 2026-10-26): a fatia do sprite do corpo (índice entre
        /// <see cref="CorpsePieces"/>), de pulgão preto com <see cref="CorpsePieceAphid"/>; -1 = nenhum. Só visual, como
        /// <see cref="CarriedFrom"/>.
        /// </summary>
        public int CorpsePiece = -1;
        public int CorpsePieces;
        public bool CorpsePieceAphid;
        /// <summary>
        /// Peça do corpo do bicho-pau na boca (REQ-138): o índice entre <see cref="StickPieces"/>, na ordem em que o corpo é
        /// desmontado; -1 = nenhuma. Só visual, como <see cref="CorpsePiece"/>.
        /// </summary>
        public int StickPiece = -1;
        public int StickPieces;
        /// <summary>Corpo inteiro na boca, em <see cref="AntState.CarryingCorpse"/>; null = nenhum. Não vai para o save.</summary>
        public Termite CarriedCorpse;
        /// <summary>Corpo de formiga na boca, em <see cref="AntState.CarryingAntCorpse"/>; null = nenhum. Não vai para o save.</summary>
        public AntCorpse CarriedAntCorpse;
        /// <summary>Pedaço de presa na boca, em <see cref="AntState.CarryingPreyPiece"/>; null = nenhum. Não vai para o save.</summary>
        public PreyPiece CarriedPrey;
        /// <summary>
        /// Em <see cref="AntState.Dismembering"/>: vai buscar um corpo no chão do hospital para a cama reservada em
        /// <see cref="TargetX"/>/<see cref="TargetY"/>, sem o campo do combate (KI-099). Não vai para o save.
        /// </summary>
        public bool BedTransfer;
        /// <summary>Corpo deitado de que a lixeira cuida, em <see cref="AntState.TendingCorpse"/>. Não vai para o save.</summary>
        public Termite TendedCorpse;
        /// <summary>
        /// Resto de cupim solto de que a lixeira cuida, em <see cref="AntState.TendingCorpse"/>: índice da célula + 1 (0 = é um
        /// corpo deitado, <see cref="TendedCorpse"/>). Não vai para o save.
        /// </summary>
        public int TendedRemains;

        // Pixels de baixo da pilha quando a formiga leva mais de um (o do topo está em Carried). O save guarda só o do topo.
        CellMaterial[] _below;
        byte[] _belowShade;
        int[] _belowFrom;
        int _belowCount;

        /// <summary>Pixels na mão (0 = nada). Todos do mesmo tipo: terra, planta ou rocha.</summary>
        public int CarriedCount => Carried == CellMaterial.Empty ? 0 : 1 + _belowCount;

        /// <summary>Pega mais um pixel; o que já estava na mão desce na pilha.</summary>
        /// <param name="from">Célula de origem (<see cref="CarriedFrom"/>), só para o desenho.</param>
        public void PickUp(CellMaterial material, byte shade, int from = -1)
        {
            if (Carried != CellMaterial.Empty)
            {
                if (_below == null)
                {
                    _below = new CellMaterial[16];
                    _belowShade = new byte[16];
                    _belowFrom = new int[16];
                }
                if (_belowCount < _below.Length)
                {
                    _below[_belowCount] = Carried;
                    _belowShade[_belowCount] = CarriedShade;
                    _belowFrom[_belowCount] = CarriedFrom;
                    _belowCount++;
                }
            }
            Carried = material;
            CarriedShade = shade;
            CarriedFrom = from;
        }

        /// <summary>Solta o pixel do topo; o próximo da pilha, se houver, passa a ser o do topo.</summary>
        public void DropTop()
        {
            if (_belowCount > 0)
            {
                _belowCount--;
                Carried = _below[_belowCount];
                CarriedShade = _belowShade[_belowCount];
                CarriedFrom = _belowFrom[_belowCount];
                return;
            }
            Carried = CellMaterial.Empty;
            CarriedShade = 0;
            CarriedFrom = -1;
            CorpsePiece = -1;
            StickPiece = -1;
        }

        /// <summary>Esvazia a mão (a carga se perde).</summary>
        public void ClearLoad()
        {
            _belowCount = 0;
            Carried = CellMaterial.Empty;
            CarriedShade = 0;
            CarriedFrom = -1;
            CorpsePiece = -1;
            StickPiece = -1;
        }
        /// <summary>Terra pegada para construir que está voltando ao despejo: não conta como entrega nova.</summary>
        public bool ReturningSoil;
        /// <summary>Ovo (<see cref="BroodRecord.Id"/>) que a formiga busca ou leva em <see cref="AntState.FetchingEgg"/>/<see cref="AntState.CarryingEgg"/>.</summary>
        public int EggId;
        /// <summary>Leva na boca o nutriente que pegou da rainha para a larva (<see cref="AntState.FeedingBrood"/>). Não vai para o save.</summary>
        public bool HoldsFood;
        /// <summary>Está tocando ou carregando o bloco que cuida (cria, canteiro que brota): só ele recebe o ritmo da especialista.</summary>
        public bool Interacting;
        /// <summary>Último bloco que mexeu (id da cria, ou célula+1 do canteiro), para o cuidado variar de bloco.</summary>
        public int LastBlock;
        /// <summary>Canteiro que a formiga cuida em <see cref="AntState.Gardening"/>.</summary>
        public int TargetX, TargetY;
        /// <summary>
        /// Pixel marcado que a formiga ociosa reservou e está indo pegar (índice da célula; -1 = nenhum). Enquanto a reserva
        /// vale, as outras não o escolhem e ele sai dos campos de escavação. Não vai para o save.
        /// </summary>
        public int SeekTarget = -1;
        /// <summary>Tempo de simulação antes do qual a busca de escavação não é refeita (a última chegou e não achou pixel livre). Não vai para o save.</summary>
        public float SeekRetryAt;
        /// <summary>
        /// Tempo de simulação antes do qual a formiga não se oferece de novo para ser chamada a trabalho livre (esperou sem
        /// ser chamada, ver <c>AntColony.WaitForWorkCall</c>). Não vai para o save.
        /// </summary>
        public float FreeWorkRetryAt;
        /// <summary>
        /// Esperando ser chamada por um alvo livre (REQ-161, <c>AntColony.CallIdleAnts</c>): 0 = não; 1 = qualquer alvo do
        /// campo de escavação; 2 = só folha do chão. <see cref="WorkCallTick"/> é o passo em que se ofereceu e
        /// <see cref="WorkCallSince"/>, desde quando espera. Não vão para o save.
        /// </summary>
        public byte WorkCall;
        public int WorkCallTick;
        public float WorkCallSince;
        /// <summary>
        /// Colhendo com a mão ainda não cheia e nada para pegar ou cortar agora: espera na planta até este tempo de simulação
        /// antes de entregar (0 = não está esperando). Não vai para o save.
        /// </summary>
        public float LoadWaitUntil;
        /// <summary>Pedido aceito e ainda a caminho (corte, obra). Some quando ela muda de estado ou desiste; não vai para o save.</summary>
        public AntErrand Errand;
        /// <summary>A reserva em <see cref="SeekTarget"/> é de rocha (campo da escavadora), não de terra/planta solta.</summary>
        public bool SeekRock;
        /// <summary>
        /// Bloco de água reservado por outra formiga que fica entre esta e o bloco dela (<see cref="SeekTarget"/>, ainda
        /// obstruído): ela vai até ele e, quando ele sai, entra no lugar e pega o seu. -1 = alvo direto. Não vai para o save.
        /// </summary>
        public int WaterVia = -1;
        /// <summary>
        /// Célula+1 do alvo cujo caminho a formiga segue em <c>AntColony.WalkToCell</c> (0 = sem caminho; negativo = a busca
        /// por esse alvo falhou e ela segue o campo da sala). Não vai para o save.
        /// </summary>
        public int DirectTo;

        // Caminho de WalkToCell até DirectTo (índices de célula, sem a posição de partida). Não vai para o save.
        int[] _walkPath;
        int _walkLength;
        int _walkStep;

        /// <summary>Já percorreu o caminho de <see cref="DirectTo"/> (ou não tem um).</summary>
        public bool WalkArrived => _walkStep >= _walkLength;
        /// <summary>Próxima célula do caminho de <see cref="DirectTo"/> (válido só sem <see cref="WalkArrived"/>).</summary>
        public int WalkNext => _walkPath[_walkStep];

        public void AdvanceWalk() => _walkStep++;

        public void ClearWalk()
        {
            _walkLength = 0;
            _walkStep = 0;
        }

        public void AddWalkStep(int cell)
        {
            if (_walkPath == null)
                _walkPath = new int[32];
            else if (_walkLength == _walkPath.Length)
                Array.Resize(ref _walkPath, _walkLength * 2);
            _walkPath[_walkLength++] = cell;
        }

        // Caminho até a célula de onde se pega o pixel reservado (índices de célula, sem a posição de partida).
        int[] _seekPath;
        int _seekLength;
        int _seekStep;

        public int SeekPathLength => _seekLength;
        /// <summary>Passos que faltam até a célula de onde pega o pixel reservado.</summary>
        public int SeekRemaining => _seekLength - _seekStep;
        /// <summary>Já percorreu o caminho: está na célula de onde pega o pixel reservado.</summary>
        public bool SeekArrived => _seekStep >= _seekLength;
        /// <summary>Próxima célula do caminho (válido só sem <see cref="SeekArrived"/>).</summary>
        public int SeekNext => _seekPath[_seekStep];

        public void AdvanceSeek() => _seekStep++;

        /// <summary>Última célula do caminho guardado (-1 = sem caminho).</summary>
        public int SeekLast => _seekLength > 0 ? _seekPath[_seekLength - 1] : -1;

        /// <summary>Começa um caminho novo, ainda sem reserva.</summary>
        public void BeginSeekPath()
        {
            SeekTarget = -1;
            WaterVia = -1;
            _seekLength = 0;
            _seekStep = 0;
        }

        public void AddSeekStep(int cell)
        {
            if (_seekPath == null)
                _seekPath = new int[32];
            else if (_seekLength == _seekPath.Length)
                Array.Resize(ref _seekPath, _seekLength * 2);
            _seekPath[_seekLength++] = cell;
        }

        /// <summary>Larga a reserva e o caminho.</summary>
        public void ClearSeek() => BeginSeekPath();

        /// <summary>Dano levado de cupins (0 = inteira). Ao chegar na vida do papel, morre. Recupera fora de combate; não vai para o save.</summary>
        public float Wounds;

        // Equipamento (documento 45): o item vestido de cada tipo (Empty = nenhum). Não gasta (sem durabilidade desde
        // 2026-12-08). Não vai para o save, como os ferimentos: ao carregar, a formiga volta sem nada e busca de novo no armazém.
        public CellMaterial Tool, Weapon, Armor;
        /// <summary>Tempo simulado da última mordida recebida (a recuperação só começa um tempo depois).</summary>
        public float LastHitTime = float.NegativeInfinity;
        /// <summary>Tempo simulado até quando vale o bônus do chicote (<see cref="AntColony.WhipAt"/>). Não vai para o save.</summary>
        public float WhipUntil = float.NegativeInfinity;
        /// <summary>Está mordendo um cupim neste momento (só para o desenho: anima como quem trabalha, virada para DigX/DigY).</summary>
        public bool Biting;
        /// <summary>Cupim que este soldado/formiga está mordendo (conta em <see cref="Termite.Attackers"/> enquanto <see cref="Biting"/>). Não vai para o save.</summary>
        public Termite CombatTarget;
        /// <summary>Lugar do posto de vigia (índice na lista de células do posto da classe) onde a guerreira espera; -1 = nenhum. Não vai para o save.</summary>
        public int GuardGroup = -1;
        /// <summary>Guerreira de prontidão indo ao posto de vigia ou parada nele (não está em batalha). Não vai para o save.</summary>
        public bool OnGuard;
        /// <summary>O posto foi liberado (cupim chegou perto): ela caça até não haver cupim no chão. Não vai para o save.</summary>
        public bool GuardReleased;
        /// <summary>Velocidade fixa em células/s que substitui a do papel (corpo dos cupins); 0 = a do papel.</summary>
        public float SpeedOverride;

        /// <summary>
        /// Escolhida para o sacrifício que traz a rainha morta de volta (pedido do desenvolvedor em 2026-12-07): larga tudo e
        /// vai até o corpo dela; lá morre sem deixar corpo. Não vai para o save (a colônia escolhe de novo ao carregar).
        /// </summary>
        public bool Sacrificing;
        /// <summary>Chegou ao corpo da rainha (ou não tinha como chegar): a colônia a tira no fim do passo.</summary>
        public bool SacrificeDone;

        /// <summary>
        /// Em cima do bicho-pau (REQ-132), em <see cref="AntState.Fighting"/>: anda pelo corpo e morde, fora da grade. X e Y
        /// ficam na célula de onde ela subiu. Não vai para o save (volta no chão, ainda lutando).
        /// </summary>
        public bool OnStickInsect;
        /// <summary>Parte do bicho-pau onde ela está e a posição nela (<see cref="StickInsectBody"/>). Não vai para o save.</summary>
        public StickInsectPart BodyPart;
        public float BodyT;
        /// <summary>Lado para onde andou por último na parte: +1 rumo a <c>t</c> = 1, -1 rumo a 0. Só para o desenho.</summary>
        public int BodyDir = 1;
        /// <summary>Para onde ela anda no corpo, e as mordidas que ainda dá ao chegar lá. Não vai para o save.</summary>
        public StickInsectPart BodyGoalPart;
        public float BodyGoalT;
        public int BodyBites;

        /// <summary>A terra fofa que a formiga leva (<see cref="AntState.BringingSoil"/>) é para a sala Gotas de Orvalho, não para um canteiro. Não vai para o save.</summary>
        public bool DewJob;

        /// <summary>
        /// A terra que a formiga busca na pilha de fora (<see cref="AntState.FetchingSoil"/>/<see cref="AntState.GatheringSoil"/>)
        /// é para a área de resíduos no modo terra → água (seção Sala de resíduos). Não vai para o save.
        /// </summary>
        public bool WasteDirtJob;

        /// <summary>
        /// A terra que a formiga busca na pilha de fora (<see cref="AntState.FetchingSoil"/>/<see cref="AntState.GatheringSoil"/>)
        /// é para o berço em obra (seção Berçário). Não vai para o save.
        /// </summary>
        public bool CribJob;

        /// <summary>
        /// A água do mapa que a formiga busca (<see cref="AntState.FetchingWater"/>) é para a obra de uma baia da fazenda de
        /// pulgões (REQ-196 etapa 3, seção Fazenda de pulgões). Não vai para o save.
        /// </summary>
        public bool StallWaterJob;

        /// <summary>
        /// Aluna sentada (ou indo) a uma carteira pronta da Escola: índice da boca da carteira + 1 (0 = nenhuma; REQ-196 etapa 2).
        /// Não vai para o save: a aluna restaurada escolhe a carteira de novo.
        /// </summary>
        public int DeskMouth;

        /// <summary>
        /// Célula do monte de fora (índice da grade) que a formiga cava para levar a uma obra, em
        /// <see cref="AntState.TakingStored"/> (-1 = nenhuma; pedido do desenvolvedor em 2026-12-12). Não vai para o save.
        /// </summary>
        public int PileDig = -1;


        /// <summary>Modo (<see cref="WasteMode"/>) da área de resíduos para onde a formiga leva a carga (<see cref="AntState.CarryingWaste"/>). Não vai para o save.</summary>
        public byte WasteTarget;

        /// <summary>
        /// Depósito para onde a formiga leva o que tem na mão (<see cref="AntState.Carrying"/>, <see cref="AntState.CarryingWater"/>)
        /// ou o que foi buscar (<see cref="AntState.FetchingWater"/>, <see cref="AntState.FetchingSoil"/>); None = o destino de sempre.
        /// Não vai para o save.
        /// </summary>
        public StorageKind StoreTarget;
        /// <summary>
        /// Vaga do depósito (<see cref="StoreTarget"/>) reservada para esta entrega: índice da célula, -1 = nenhuma. A ordem
        /// nasce com o destino travado e a formiga vai até essa vaga, não à mais perto do momento (relato de 2026-10-20:
        /// várias formigas iam à mesma vaga e as que perdiam saíam andando com o item). Não vai para o save.
        /// </summary>
        public int OrderSlot = -1;
        /// <summary>Para que a formiga foi pegar um item guardado em <see cref="AntState.TakingStored"/>. Não vai para o save.</summary>
        public StoreUse StoreUse;
        /// <summary>A planta na mão saiu do depósito de alimentos: vai aos canteiros, não volta ao depósito. Não vai para o save.</summary>
        public bool FromStore;
        /// <summary>
        /// Item (<see cref="StoredItems"/>) que a fazendeira busca ou leva ao cocho em <see cref="AntState.FeedingAphid"/>:
        /// <see cref="StoredItems.Sand"/> ou <see cref="StoredItems.Water"/>. Também o item que vai ao forno em
        /// <see cref="AntState.TendingFurnace"/> (pedra, areia, água, serapilheira ou minério) e à bigorna em
        /// <see cref="AntState.TendingAnvil"/> (pedra, minério, água ou barra). Não vai para o save.
        /// </summary>
        public byte FarmItem;
        /// <summary>
        /// Blocos de água na boca em <see cref="AntState.CarryingWater"/>: 1, ou mais na carregadora (pedido do desenvolvedor em
        /// 2026-10-21). Cada vaga do depósito e cada canteiro recebe um; a formiga segue até a última. Não vai para o save
        /// (0 conta como 1).
        /// </summary>
        public int WaterLoad;
        /// <summary>
        /// Nutrientes na boca em <see cref="AntState.Delivering"/>, levados à rainha de uma vez (pedido do desenvolvedor em
        /// 2026-12-05): até a carga de planta do papel. Não vai para o save (0 conta como 1).
        /// </summary>
        public int NutrientLoad;
        /// <summary>
        /// Quantos dos <see cref="NutrientLoad"/> são o nutriente melhor da cozinha (REQ-117): valem mais na rainha e voltam ao
        /// chão como melhores. Não vai para o save (a carga volta como nutriente comum).
        /// </summary>
        public int RichLoad;
        /// <summary>
        /// Areias ou águas (<see cref="FarmItem"/>) que a formiga leva às estações da cozinha em <see cref="AntState.TendingStove"/>:
        /// 1, ou mais na cozinheira (pedido do desenvolvedor em 2026-12-07). A areia vai na mão (a pilha), a água na boca. Não
        /// vai para o save.
        /// </summary>
        public int StoveLoad;
        /// <summary>
        /// Estações que a cozinheira reservou para carregar todas antes de cozinhar (pedido do desenvolvedor em 2026-12-07):
        /// ninguém mais leva item a elas até ela começar a mexer. Não vai para o save.
        /// </summary>
        internal readonly System.Collections.Generic.List<Stove> StoveGroup = new System.Collections.Generic.List<Stove>(3);
        /// <summary>
        /// A planta do depósito foi buscada por quem trabalha na sala de nutrientes (<see cref="StoreUse.BedPlant"/>): vai só
        /// aos canteiros, não à folha da sala Gotas de Orvalho. Não vai para o save.
        /// </summary>
        public bool GardenSupply;
        /// <summary>
        /// Em <see cref="AntState.TakingStored"/> para a obra, um canteiro ou o depósito: vai a um bloco de terra ou pedra solto
        /// (o que o dedo quebra) em vez do depósito ou da pilha de fora (pedido do desenvolvedor em 2026-12-03). Não vai para o save.
        /// </summary>
        public bool TakeLooseBlock;
        /// <summary>
        /// Em <see cref="AntState.TakingStored"/> com <see cref="StoreUse.Loose"/>: só itens soltos deste tipo de depósito (a
        /// prioridade da aba Depósitos, REQ-193); <see cref="StorageKind.None"/> = o item solto mais perto, de qualquer tipo.
        /// Não vai para o save (carregada, volta a qualquer tipo).
        /// </summary>
        public StorageKind LooseKind;
        /// <summary>
        /// Em <see cref="AntState.TakingStored"/> com <see cref="StoreUse.Loose"/>: célula do item solto que esta formiga
        /// reservou (-1 = nenhum; segue o campo como antes). Uma formiga por item: as outras escolhem outro. Não vai para o save.
        /// </summary>
        public int LooseItem = -1;

        /// <summary>Presa na terra (KI-025): sem colisão, parada e fora de combate até abrir espaço ou ser resgatada. Não vai para o save (volta a ser detectada ao carregar).</summary>
        public bool Buried;
        /// <summary>Quem está indo tirar esta formiga da terra (null = ninguém). Não vai para o save.</summary>
        public Ant RescuedBy;
        /// <summary>A soterrada que esta formiga está indo tirar (<see cref="AntState.Rescuing"/>). Não vai para o save.</summary>
        public Ant RescueTarget;
        /// <summary>Células (índices da grade) do caminho até a borda perto de <see cref="RescueTarget"/>. Não vai para o save.</summary>
        public System.Collections.Generic.List<int> RescuePath;

        /// <summary>Obsoleto: o afogamento foi removido (KI-025). Só existe para manter o formato do save; fica sempre em 0.</summary>
        public float UnderwaterSeconds;
        /// <summary>Obsoleto: a morte por idade foi removida (KI-025). Só existe para manter o formato do save; fica sempre em 0.</summary>
        public float Age;
        /// <summary>Obsoleto, como <see cref="Age"/>: formato do save.</summary>
        public float Lifespan;

        // Último passo, para a visualização interpolar entre células (não afeta a simulação).
        public int FromX;
        public int FromY;
        public float MoveStart;
        public float MoveDuration;
    }
}
