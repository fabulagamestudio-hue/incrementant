using System;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Números dos ataques de cupins (pedido do desenvolvedor em 2026-10-18) e do combate. Vida e dano das formigas vêm da
    /// tabela 15 do design (<see cref="AntRoles.BaseHealth"/>); os dos cupins, da seção 32 (invasora: vida 10, dano 2 a cada
    /// 1 s, 18 células/s no design, aqui na escala da velocidade das formigas do protótipo).
    /// </summary>
    [Serializable]
    public sealed class RaidSettings
    {
        [Header("Quando")]
        [Tooltip("Formigas adultas que a colônia precisa ter alcançado uma vez para os ataques começarem.")]
        [SerializeField, Min(1)] int _minAnts = 15;
        [Tooltip("Intervalo mínimo (minutos de jogo) entre um ataque e o próximo, contado do fim do anterior. Minutos de jogo correm em tempo real a 1x: não aceleram com 3x/8x e não correm na pausa.")]
        [SerializeField, Min(0.05f)] float _minIntervalMinutes = 4f;
        [Tooltip("Intervalo máximo (minutos de jogo) entre um ataque e o próximo.")]
        [SerializeField, Min(0.05f)] float _maxIntervalMinutes = 14f;
        [Tooltip("Segundos de aviso (alerta no topo da tela) antes de os cupins aparecerem no céu.")]
        [SerializeField, Min(0f)] float _warningSeconds = 8f;
        [Tooltip("Mínimo de cupins por formiga adulta (0,2 = 20%). Cada ataque sorteia entre este mínimo e o teto do momento; arredonda para cima, pelo menos 1.")]
        [SerializeField, Range(0.05f, 2f)] float _termitesPerAnt = 0.2f;
        [Tooltip("Teto final de cupins por formiga adulta (0,5 = 50%).")]
        [SerializeField, Range(0.05f, 5f)] float _maxTermitesPerAnt = 0.5f;
        [Tooltip("Quanto o teto sobe a cada ataque que termina (0,025 = +2,5 pontos percentuais): o primeiro ataque vem com o mínimo e o teto chega ao máximo depois de (máximo − mínimo) / este valor ataques.")]
        [SerializeField, Min(0f)] float _termitesPerAntGrowth = 0.025f;

        [Header("Chegada")]
        [Tooltip("Altura (células) acima do chão de onde cada cupim começa a descer voando.")]
        [SerializeField, Min(2)] int _flightHeight = 40;
        [Tooltip("Segundos de voo até pousar.")]
        [SerializeField, Min(0.1f)] float _flightSeconds = 3f;
        [Tooltip("Segundos da animação de pouso (as asas caem) antes de andar.")]
        [SerializeField, Min(0f)] float _landingSeconds = 1.2f;
        [Tooltip("Distância (células, no eixo X) das entradas do formigueiro em que os cupins pousam: sorteada até este tanto de cada lado de uma abertura, sempre na superfície (nunca dentro do formigueiro).")]
        [SerializeField, Min(2)] int _landingSpread = 24;

        [Header("Cupim")]
        [SerializeField, Min(1f)] float _termiteHealth = 10f;
        [Tooltip("Dano por mordida (uma a cada Attack Seconds).")]
        [SerializeField, Min(0f)] float _termiteDamage = 2f;
        [Tooltip("Células por segundo (o design pede menos que a operária).")]
        [SerializeField, Min(0.1f)] float _termiteSpeed = 15f;
        [Tooltip("Segundos para destruir uma cria, um canteiro ou uma célula de parede.")]
        [SerializeField, Min(0.05f)] float _destroySeconds = 0.8f;
        [Tooltip("Camadas de parede destruídas em volta de cada setor (berçário, sala de nutrientes, área de resíduos); a sala da rainha fica de fora.")]
        [SerializeField, Range(1, 4)] int _wallLayers = 2;
        [Tooltip("Sem destruir nada por este tempo (s), os cupins passam para o próximo objetivo (alvo inalcançável, por exemplo).")]
        [SerializeField, Min(1f)] float _stallSeconds = 30f;
        [Tooltip("Duração máxima do ataque (s): passado isso, os cupins vivos vão embora.")]
        [SerializeField, Min(10f)] float _maxRaidSeconds = 300f;

        [Header("Combate")]
        [Tooltip("Segundos entre duas mordidas (formigas e cupins). Dano por mordida = dano/s × este tempo.")]
        [SerializeField, Min(0.1f)] float _attackSeconds = 1f;
        [Tooltip("Distância (células, em xadrez) em que formiga e cupim se mordem: o design pede o contato visual mais 2 células.")]
        [SerializeField, Range(1, 3)] int _attackReach = 2;
        [Tooltip("Segundos sem levar mordida até a formiga começar a recuperar a vida (1 ponto/s).")]
        [SerializeField, Min(0f)] float _healDelaySeconds = 10f;
        [Tooltip("Formigas que mordem o mesmo cupim ao mesmo tempo; as demais caçam outro (0 = sem limite). Sem outro cupim livre, o limite é ignorado e elas se dividem entre os que há.")]
        [SerializeField, Min(0)] int _maxAttackersPerTermite = 3;
        [Tooltip("Postos de guarda (upgrade M2): distância (células, no eixo X) de uma entrada do formigueiro em que um cupim libera o grupo de soldados dela para caçar.")]
        [SerializeField, Min(1)] int _guardRange = 30;

        [Header("Cuspideira")]
        [Tooltip("Distância (células, em xadrez) até onde a cuspideira acerta um cupim, com a linha até ele livre de blocos sólidos.")]
        [SerializeField, Range(3, 20)] int _spitRange = 8;
        [Tooltip("Segundos entre dois cuspes da cuspideira.")]
        [SerializeField, Min(0.1f)] float _spitSeconds = 1.5f;
        [Tooltip("Dano de cada cuspe que acerta (o soldado tira 3 por mordida).")]
        [SerializeField, Min(0f)] float _spitDamage = 2f;
        [Tooltip("Velocidade do cuspe no ar (células/s): o dano entra quando ele chega.")]
        [SerializeField, Min(1f)] float _spitSpeed = 30f;

        [Header("Rainha e dedo")]
        [Tooltip("Vida da rainha: em zero ela morre, os ataques acabam e as formigas se sacrificam para trazê-la de volta (game over só sem formigas bastantes).")]
        [SerializeField, Min(1f)] float _queenHealth = 60f;
        [Tooltip("Formigas adultas que a colônia precisa ter quando a rainha morre para trazê-la de volta; com menos, é game over (pedido do desenvolvedor em 2026-12-07).")]
        [SerializeField, Min(1)] int _queenReviveMinAnts = 10;
        [Tooltip("Fração das formigas adultas que vai até o corpo da rainha e se sacrifica para ela voltar à vida (0,5 = metade, arredondada para cima).")]
        [SerializeField, Range(0.05f, 1f)] float _queenReviveShare = 0.5f;
        [Tooltip("Dano da rainha em múltiplos do dano do soldado.")]
        [SerializeField, Min(0f)] float _queenDamageFactor = 3f;
        [Tooltip("Depois das paredes, os cupins vão atrás da rainha (ela só morre se algum chegar até ela).")]
        [SerializeField] bool _huntQueen = true;
        [Tooltip("Dano de cada clique do dedo num cupim ou no bicho-pau.")]
        [SerializeField, Min(0f)] float _fingerDamage = 2f;
        [Tooltip("Distância (células, em xadrez) do clique até o cupim para acertá-lo.")]
        [SerializeField, Range(1, 5)] int _fingerReach = 2;
        [Header("Chicote (pedido do desenvolvedor em 2026-12-14)")]
        [Tooltip("Dano do chicote em cada formiga na área, como parte da vida total dela (0.25 = 25%).")]
        [SerializeField, Range(0f, 1f)] float _whipDamageShare = 0.25f;
        [Tooltip("Velocidade de todas as ações da formiga chicoteada (1.5 = 50% mais rápida).")]
        [SerializeField, Min(1f)] float _whipSpeedRate = 1.5f;
        [Tooltip("Quanto dura o bônus de velocidade, em segundos de jogo. Outra chicotada renova o tempo, sem somar.")]
        [SerializeField, Min(0f)] float _whipSeconds = 10f;
        [Tooltip("Recarga do botão Chicote, em segundos reais.")]
        [SerializeField, Min(0f)] float _whipCooldownSeconds = 2f;

        [Header("Corpos e resíduos")]
        [Tooltip("Folhas (pedaços de planta para os canteiros) que um cupim morto rende.")]
        [SerializeField, Min(0)] int _corpseLeaves = 2;
        [Tooltip("Restos (vão para a área de resíduos) que um cupim morto rende.")]
        [SerializeField, Min(0)] int _corpseRemains = 1;
        [Tooltip("Segundos para tirar uma parte do corpo.")]
        [SerializeField, Min(0.05f)] float _dismemberSeconds = 1f;
        [Tooltip("Segundos para cada célula de resíduo se decompor na área de resíduos (design R0: 120 s por UR).")]
        [SerializeField, Min(1f)] float _wasteDecaySeconds = 120f;
        [Tooltip("Folhas soltas (pixels de planta para os canteiros) em que cada resto de cupim se transforma ao se decompor na área de resíduos.")]
        [SerializeField, Min(0)] int _remainsLeaves = 3;
        [Tooltip("Modo folhas → água da área de resíduos: segundos para cada folha guardada na área virar um bloco de água (o R1 corta pela metade).")]
        [SerializeField, Min(1f)] float _leafWaterSeconds = 60f;
        [Tooltip("Modo terra → água da área de resíduos: segundos para cada terra guardada na área virar um bloco de areia e um de água (o R2 corta pela metade).")]
        [SerializeField, Min(1f)] float _dirtWaterSeconds = 60f;
        [Tooltip("Corpo inteiro levado a uma área de resíduos de restos (em folhas ou em água) rende este múltiplo do que renderia desmembrado (folhas + restos × folhas por resto). 0 = as formigas sempre desmembram.")]
        [SerializeField, Min(0)] int _wholeCorpseYield = 4;
        [Tooltip("Células que o corpo inteiro ocupa na área de resíduos (largura × altura, o tamanho do desenho do cupim).")]
        [SerializeField] Vector2Int _wholeCorpseSize = new Vector2Int(3, 2);
        [Tooltip("Ritmo a mais da decomposição do corpo inteiro deitado por lixeira mexendo nele (1 = cada uma soma o ritmo normal: uma lixeira dobra, duas triplicam). 0 = a lixeira não cuida dos corpos.")]
        [SerializeField, Min(0f)] float _corpseTendBoost = 1f;
        [Tooltip("Lixeiras que cuidam ao mesmo tempo de um corpo inteiro deitado (uma de cada lado).")]
        [SerializeField, Min(1)] int _corpseTenders = 2;
        [Tooltip("Formiga morta (REQ-141): fração do custo de uma cria do mesmo papel que a rainha recupera ao comer o corpo (0,5 = metade, decisão do desenvolvedor em 2026-12-07).")]
        [SerializeField, Range(0f, 1f)] float _antCorpseNutrientShare = 0.5f;
        [Tooltip("Formiga morta (REQ-141): segundos que a rainha leva para comer o corpo deixado junto dela.")]
        [SerializeField, Min(0f)] float _antCorpseEatSeconds = 4f;
        [Tooltip("Presas (REQ-233, documento 56): segundos que a rainha leva para comer um pedaço de lagarta ou minhoca deixado junto dela.")]
        [SerializeField, Min(0f)] float _preyEatSeconds = 2f;
        [Tooltip("Hospital (REQ-142): segundos de tratamento de uma formiga morta na cama, sem contar a espera pelas doses (suposição do agente).")]
        [SerializeField, Min(1f)] float _hospitalTreatSeconds = 40f;
        [Tooltip("Hospital (REQ-142): doses de 1 nutriente da rainha no tratamento, no começo, no meio e no fim (como as mamadas da larva).")]
        [SerializeField, Range(1, 8)] int _hospitalDoses = 3;

        [Header("Bicho-pau")]
        [Tooltip("Intervalo mínimo (minutos de jogo) entre as vindas do bicho-pau, contado da morte do anterior. Relógio próprio, separado do dos cupins (REQ-137); corre como o deles: não acelera com 3x/8x.")]
        [SerializeField, Min(0.05f)] float _stickInsectMinIntervalMinutes = 10f;
        [Tooltip("Intervalo máximo (minutos de jogo) entre as vindas do bicho-pau.")]
        [SerializeField, Min(0.05f)] float _stickInsectMaxIntervalMinutes = 25f;
        [Tooltip("Ataques de cupins repelidos antes de o bicho-pau poder vir (2 = a partir do 3º ataque; o 1º libera o soldado).")]
        [SerializeField, Min(0)] int _stickInsectAfterRaids = 2;
        [Tooltip("Células por segundo da caminhada até o ponto de onde ele cava e da descida pelo túnel (desenvolvedor em 2026-12-06: 5, cruza as 640 células da área inicial em ~2 min; o documento 52 pedia 3).")]
        [SerializeField, Min(0.1f)] float _stickInsectSpeed = 5f;
        [Tooltip("Formigas adultas vivas que a colônia precisa ter para o bicho-pau vir (pedido do desenvolvedor em 2026-12-10: conta as vivas, não o espaço disponível). Abaixo disso o relógio dele para.")]
        [SerializeField, Min(0)] int _stickInsectMinAnts = 100;
        [Tooltip("Vida por formiga adulta da colônia quando ele aparece (documento 52 pedia 40; o desenvolvedor pediu um terço em 2026-12-07 e menos em 2026-12-10: metade, 20/3).")]
        [SerializeField, Min(0f)] float _stickInsectHealthPerAnt = 20f / 3f;
        [Tooltip("Vida mínima (era 600, depois 200; metade pedida pelo desenvolvedor em 2026-12-10).")]
        [SerializeField, Min(1f)] float _stickInsectMinHealth = 100f;
        [Tooltip("Tamanho do corpo em células (comprimento × altura acima do piso), usado pelo desenho provisório e para entrar no mapa.")]
        [SerializeField] Vector2Int _stickInsectSize = new Vector2Int(30, 14);
        [Tooltip("Segundos entre um golpe e o próximo no cerco, alternando as garras (pedido do desenvolvedor em 2026-12-06: 1 em 1 segundo, sem aviso; depois de jogar, 2 em 2).")]
        [SerializeField, Min(0.1f)] float _stickInsectSiegeStrikeSeconds = 2f;
        [Tooltip("Área de cada golpe em células (largura × altura), centrada num ponto do túnel até a rainha: dá a largura do túnel (desenvolvedor em 2026-12-06: 3 × 4 era apertado para o corpo e as patas; 6 × 6 abre ~8 células de largura no túnel de 55°).")]
        [SerializeField] Vector2Int _stickInsectStrikeArea = new Vector2Int(6, 6);
        [Tooltip("Inclinação do túnel do bicho-pau (graus abaixo da horizontal): ele para na superfície a essa distância da rainha e cava em linha reta até ela. 90 = poço reto; perto da borda do mapa o túnel fica mais em pé.")]
        [SerializeField, Range(20f, 90f)] float _stickInsectTunnelAngle = 55f;
        [Tooltip("Células que a garra avança pelo túnel a cada área aberta (a próxima área fica a essa distância da anterior, rumo à rainha).")]
        [SerializeField, Min(1f)] float _stickInsectTunnelStep = 3f;
        [Tooltip("Formigas em cima do bicho-pau (REQ-132): chance de cada passeio pelo corpo terminar na pata da garra, onde ela morre se ele estocar. O resto vai a outro ponto do corpo (60%) ou a uma das patas que andam.")]
        [SerializeField, Range(0f, 1f)] float _stickInsectClawRiderChance = 0.05f;
        [Tooltip("Serapilheira que o corpo do bicho-pau morto rende ao todo (REQ-133, documento 52: ~60, o tamanho do corpo deitado), repartida entre as peças. O nome do campo vem de quando o corpo eram células no chão.")]
        [SerializeField, Min(0)] int _stickInsectLitterCells = 60;
        [Tooltip("Peças em que as formigas desmontam o corpo do bicho-pau morto (REQ-138): cada mordida arranca uma, das pontas para o centro. 29 = as peças do desenho, uma por mordida.")]
        [SerializeField, Min(0)] int _stickInsectCorpsePieces = 29;

        public int MinAnts => _minAnts;
        public float MinIntervalMinutes => _minIntervalMinutes;
        public float MaxIntervalMinutes => Mathf.Max(_minIntervalMinutes, _maxIntervalMinutes);
        /// <summary>Os intervalos em segundos de jogo (minutos × 60), a unidade do relógio dos ataques.</summary>
        public float MinIntervalSeconds => _minIntervalMinutes * 60f;
        public float MaxIntervalSeconds => MaxIntervalMinutes * 60f;
        public float WarningSeconds => _warningSeconds;
        public float TermitesPerAnt => _termitesPerAnt;
        public float MaxTermitesPerAnt => Mathf.Max(_termitesPerAnt, _maxTermitesPerAnt);
        public float TermitesPerAntGrowth => _termitesPerAntGrowth;

        /// <summary>Teto de cupins por formiga depois de <paramref name="raidsSurvived"/> ataques: começa no mínimo e sobe até o máximo.</summary>
        public float TermiteCap(int raidsSurvived) =>
            Mathf.Min(MaxTermitesPerAnt, _termitesPerAnt + _termitesPerAntGrowth * Mathf.Max(0, raidsSurvived));
        public int FlightHeight => _flightHeight;
        public float FlightSeconds => _flightSeconds;
        public float LandingSeconds => _landingSeconds;
        public float TermiteHealth => _termiteHealth;
        public float TermiteDamage => _termiteDamage;
        public float TermiteSpeed => _termiteSpeed;
        public float DestroySeconds => _destroySeconds;
        public int WallLayers => _wallLayers;
        public float StallSeconds => _stallSeconds;
        public float MaxRaidSeconds => _maxRaidSeconds;
        public float AttackSeconds => _attackSeconds;
        public int AttackReach => _attackReach;
        public float HealDelaySeconds => _healDelaySeconds;
        public int MaxAttackersPerTermite => _maxAttackersPerTermite;
        public int GuardRange => _guardRange;
        public int SpitRange => _spitRange;
        public float SpitSeconds => _spitSeconds;
        public float SpitDamage => _spitDamage;
        public float SpitSpeed => _spitSpeed;
        public float QueenHealth => _queenHealth;
        public int QueenReviveMinAnts => Mathf.Max(1, _queenReviveMinAnts);
        public float QueenReviveShare => Mathf.Clamp(_queenReviveShare, 0.05f, 1f);
        public float QueenDamageFactor => _queenDamageFactor;
        public bool HuntQueen { get => _huntQueen; set => _huntQueen = value; }
        public float FingerDamage => _fingerDamage;
        public int FingerReach => _fingerReach;
        public float WhipDamageShare => _whipDamageShare;
        public float WhipSpeedRate => _whipSpeedRate;
        public float WhipSeconds => _whipSeconds;
        public float WhipCooldownSeconds => _whipCooldownSeconds;
        public int CorpseLeaves => _corpseLeaves;
        public int CorpseRemains => _corpseRemains;
        public float DismemberSeconds => _dismemberSeconds;
        public float WasteDecaySeconds => _wasteDecaySeconds;
        public int RemainsLeaves => _remainsLeaves;
        public float LeafWaterSeconds => _leafWaterSeconds;
        public float DirtWaterSeconds => _dirtWaterSeconds;
        public int LandingSpread => _landingSpread;
        public int WholeCorpseYield { get => _wholeCorpseYield; set => _wholeCorpseYield = Mathf.Max(0, value); }
        public Vector2Int WholeCorpseSize => new Vector2Int(Mathf.Max(1, _wholeCorpseSize.x), Mathf.Max(1, _wholeCorpseSize.y));
        public float CorpseTendBoost { get => _corpseTendBoost; set => _corpseTendBoost = Mathf.Max(0f, value); }
        public int CorpseTenders => Mathf.Max(1, _corpseTenders);
        public float AntCorpseNutrientShare { get => _antCorpseNutrientShare; set => _antCorpseNutrientShare = Mathf.Clamp01(value); }
        public float AntCorpseEatSeconds { get => _antCorpseEatSeconds; set => _antCorpseEatSeconds = Mathf.Max(0f, value); }
        public float PreyEatSeconds { get => _preyEatSeconds; set => _preyEatSeconds = Mathf.Max(0f, value); }
        public float HospitalTreatSeconds { get => _hospitalTreatSeconds; set => _hospitalTreatSeconds = Mathf.Max(1f, value); }
        public int HospitalDoses { get => _hospitalDoses; set => _hospitalDoses = Mathf.Clamp(value, 1, 8); }
        public float StickInsectMinIntervalMinutes
        {
            get => _stickInsectMinIntervalMinutes;
            set => _stickInsectMinIntervalMinutes = Mathf.Max(0.001f, value);
        }
        public float StickInsectMaxIntervalMinutes
        {
            get => Mathf.Max(_stickInsectMinIntervalMinutes, _stickInsectMaxIntervalMinutes);
            set => _stickInsectMaxIntervalMinutes = Mathf.Max(0.001f, value);
        }
        public float StickInsectMinIntervalSeconds => StickInsectMinIntervalMinutes * 60f;
        public float StickInsectMaxIntervalSeconds => StickInsectMaxIntervalMinutes * 60f;
        public int StickInsectMinAnts { get => _stickInsectMinAnts; set => _stickInsectMinAnts = Mathf.Max(0, value); }
        public int StickInsectAfterRaids { get => _stickInsectAfterRaids; set => _stickInsectAfterRaids = Mathf.Max(0, value); }
        public float StickInsectSpeed => _stickInsectSpeed;
        public Vector2Int StickInsectSize => new Vector2Int(Mathf.Max(1, _stickInsectSize.x), Mathf.Max(1, _stickInsectSize.y));
        public float StickInsectSiegeStrikeSeconds => Mathf.Max(0.1f, _stickInsectSiegeStrikeSeconds);
        public float StickInsectTunnelAngle => Mathf.Clamp(_stickInsectTunnelAngle, 20f, 90f);
        public float StickInsectTunnelStep => Mathf.Max(1f, _stickInsectTunnelStep);
        public Vector2Int StickInsectStrikeArea =>
            new Vector2Int(Mathf.Max(1, _stickInsectStrikeArea.x), Mathf.Max(1, _stickInsectStrikeArea.y));
        public float StickInsectClawRiderChance => _stickInsectClawRiderChance;
        public int StickInsectLitterCells => Mathf.Max(0, _stickInsectLitterCells);
        public int StickInsectCorpsePieces => Mathf.Max(0, _stickInsectCorpsePieces);

        /// <summary>Vida do bicho-pau numa colônia de <paramref name="adults"/> formigas adultas (documento 52).</summary>
        public float StickInsectHealth(int adults) =>
            Mathf.Max(_stickInsectMinHealth, _stickInsectHealthPerAnt * Mathf.Max(0, adults));

        /// <summary>Folhas que o corpo inteiro de um cupim rende ao se decompor na área de resíduos.</summary>
        public int WholeCorpseLeaves => _wholeCorpseYield * (_corpseLeaves + _corpseRemains * _remainsLeaves);
    }
}
