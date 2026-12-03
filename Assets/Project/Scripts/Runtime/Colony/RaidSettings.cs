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
        [SerializeField, Min(0.05f)] float _minIntervalMinutes = 2f;
        [Tooltip("Intervalo máximo (minutos de jogo) entre um ataque e o próximo.")]
        [SerializeField, Min(0.05f)] float _maxIntervalMinutes = 10f;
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
        [Tooltip("Vida da rainha: se os cupins a levarem a zero, é game over.")]
        [SerializeField, Min(1f)] float _queenHealth = 60f;
        [Tooltip("Dano da rainha em múltiplos do dano do soldado.")]
        [SerializeField, Min(0f)] float _queenDamageFactor = 3f;
        [Tooltip("Depois das paredes, os cupins vão atrás da rainha (ela só morre se algum chegar até ela).")]
        [SerializeField] bool _huntQueen = true;
        [Tooltip("Dano de cada clique do dedo num cupim.")]
        [SerializeField, Min(0f)] float _fingerDamage = 2f;
        [Tooltip("Distância (células, em xadrez) do clique até o cupim para acertá-lo.")]
        [SerializeField, Range(1, 5)] int _fingerReach = 2;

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
        public float QueenDamageFactor => _queenDamageFactor;
        public bool HuntQueen { get => _huntQueen; set => _huntQueen = value; }
        public float FingerDamage => _fingerDamage;
        public int FingerReach => _fingerReach;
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

        /// <summary>Folhas que o corpo inteiro de um cupim rende ao se decompor na área de resíduos.</summary>
        public int WholeCorpseLeaves => _wholeCorpseYield * (_corpseLeaves + _corpseRemains * _remainsLeaves);
    }
}
