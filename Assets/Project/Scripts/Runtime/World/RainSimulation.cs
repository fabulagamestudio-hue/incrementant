using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fabula.Incrementant.World
{
    /// <summary>Tempo atual do formigário. Serializado como int; não reordene.</summary>
    public enum Weather
    {
        Clear = 0,
        /// <summary>Gotas molham a terra solta sem marca de ruína (<see cref="CellMaterial.Spoil"/>) até dissolvê-la.</summary>
        LightRain = 1,
        /// <summary>Gotas compactam os materiais granulares, que deixam de cair (<see cref="CellMaterials.ToPacked"/>).</summary>
        HeavyRain = 2,
    }

    [Serializable]
    public sealed class RainSettings
    {
        [Header("Chuva leve")]
        [Tooltip("Gotas por segundo a cada 100 colunas do mapa.")]
        [Min(0f)] public float LightDropsPer100Columns = 40f;
        [Tooltip("Células que a gota cai por passo.")]
        [Min(1)] public int LightFallSpeed = 3;
        [Tooltip("Gotas que uma célula de terra solta sem marca de ruína aguenta antes de se dissolver (a despejada pelas formigas " +
                 "entra na cadeia de desgaste, como a ruína).")]
        [Range(1, 50)] public int LightHitsToDissolve = 4;
        [Tooltip("Dano que cada gota da chuva leve dá na obra ou na ruína (obra desfeita ou resto despejado) que atinge (1 = desfaz o bloco ou desce um degrau do desgaste). Valor assumido.")]
        [Range(0f, 1f)] public float LightBuiltDamagePerDrop = 0.04f;

        [Header("Chuva forte")]
        [Min(0f)] public float HeavyDropsPer100Columns = 150f;
        [Min(1)] public int HeavyFallSpeed = 5;
        [Tooltip("Quantas células granulares seguidas (de cima para baixo) cada gota compacta.")]
        [Range(1, 10)] public int HeavySoakDepth = 2;
        [Tooltip("Chance de a gota que não compactou nada virar um pixel de água. Só a chuva forte cria água.")]
        [Range(0f, 1f)] public float HeavyWaterChance = 0.1f;
        [Tooltip("Dano que cada gota da tempestade dá na obra ou na ruína (obra desfeita ou resto despejado) que atinge (1 = desfaz o bloco ou desce um degrau do desgaste). Valor assumido.")]
        [Range(0f, 1f)] public float HeavyBuiltDamagePerDrop = 0.1f;

        [Header("Secagem")]
        [Tooltip("Fora da chuva leve, a cada quantos segundos simulados toda célula molhada perde 1 de umidade.")]
        [Min(0.1f)] public float DrySeconds = 1.5f;

        [Header("Chuva automática (leve ou tempestade)")]
        [Tooltip("Liga o sorteio de chuvas. Desligado, o tempo só muda pela tecla C.")]
        public bool AutomaticStorms = true;
        [Tooltip("Menor período, em minutos de jogo, entre dois sorteios de chuva.")]
        [Min(0.1f)] public float StormMinIntervalMinutes = 2f;
        [Tooltip("Maior período, em minutos de jogo, entre dois sorteios de chuva.")]
        [Min(0.1f)] public float StormMaxIntervalMinutes = 20f;
        [Tooltip("Chance de chover quando o período termina.")]
        [Range(0f, 1f)] public float RainChance = 1f;
        [Tooltip("Cesta das chuvas: a cada N chuvas sorteadas, exatamente uma é tempestade (chuva forte) e as outras são chuva leve. "
            + "A tempestade sai em posição aleatória da cesta e não volta até a cesta esvaziar; aí ela é refeita.")]
        [Min(1)] public int StormBagSize = 4;
        [Tooltip("Duração da chuva sorteada (leve ou tempestade), em minutos de jogo.")]
        [Min(0.1f)] public float StormDurationMinutes = 1f;
    }

    /// <summary>Gota de chuva em queda, em células da grade.</summary>
    public struct RainDrop
    {
        public int X;
        public int Y;
        /// <summary>Células por passo: a gota é desenhada como um risco deste comprimento.</summary>
        public int Speed;
        /// <summary>Gota da chuva forte (compacta) ou da leve (molha).</summary>
        public bool Heavy;
    }

    /// <summary>
    /// Chuva em passo fixo, determinística pela seed. As gotas nascem no topo da área ativa, caem reto pelas células
    /// vazias e agem na primeira célula sólida (ou com água) que encontram:
    /// <list type="bullet">
    /// <item>chuva leve: soma umidade em <see cref="CellMaterial.Spoil"/> sem marca de ruína; ao chegar em
    /// <see cref="RainSettings.LightHitsToDissolve"/>, a célula some (o que estava em cima desaba pela física granular);</item>
    /// <item>chuva forte: troca o material granular atingido (e os de baixo, até <see cref="RainSettings.HeavySoakDepth"/>)
    /// pela versão compactada, que não cai mais.</item>
    /// <item>leve ou forte: a gota que atinge uma obra (<see cref="PixelGrid.IsBuilt"/>) sem fortificação a danifica
    /// (<see cref="RainSettings.LightBuiltDamagePerDrop"/>/<see cref="RainSettings.HeavyBuiltDamagePerDrop"/>); com o dano
    /// cheio, o bloco vira grão solto (<see cref="WaterSimulation.ToLoose"/>) e cai. Vale para qualquer obra que a gota
    /// alcança, acima ou abaixo do solo original (pedido do desenvolvedor em 2026-12-09).</item>
    /// <item>a terra e a areia que vieram de uma obra desfeita e os restos que a formiga despeja fora do formigueiro (pedra
    /// solta, terra e areia) levam a marca de ruína (<see cref="PixelGrid.IsRuin"/>), que segue o grão. A gota (leve ou forte)
    /// desgasta a ruína um degrau por vez (<see cref="WornInto"/>: pedra solta → terra → areia → some); a chuva forte não a
    /// compacta. O terreno natural não sofre (pedidos do desenvolvedor em 2026-12-09 e 2026-12-10, REQ-177).</item>
    /// <item>só na chuva forte: a gota que não compactou nada (caiu em outro material ou na água) vira água na célula
    /// em que parou, com chance <see cref="RainSettings.HeavyWaterChance"/>.</item>
    /// </list>
    /// Gotas já no ar terminam a queda quando o tempo muda, com o efeito do tipo em que nasceram.
    /// </summary>
    public sealed class RainSimulation
    {
        readonly RainSettings _settings;
        readonly System.Random _rng;
        // Sorteio das tempestades à parte, para não mudar onde caem as gotas.
        readonly System.Random _stormRng;
        readonly List<RainDrop> _drops = new List<RainDrop>();
        // Onde as gotas pararam desde a última leitura (só para o desenho do respingo; não muda a simulação).
        readonly List<Vector2Int> _landings = new List<Vector2Int>();
        const int LandingCapacity = 256;
        float _spawnAccumulator;
        float _dryTimer;
        Weather _weather;
        float _stormRemaining;
        float _secondsToStormRoll = -1f;
        // Cesta das chuvas (pedido do desenvolvedor em 2026-12-10): quantas já saíram da cesta atual e se a tempestade já saiu.
        int _bagDrawn;
        bool _bagStormDrawn;

        public RainSimulation(RainSettings settings, int seed)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _rng = new System.Random(seed ^ 0x5A17);
            _stormRng = new System.Random(seed ^ 0x57024);
            AutomaticStorms = settings.AutomaticStorms;
        }

        /// <summary>Tempo atual. Trocar à mão (tecla C, save) cancela a tempestade em curso: ela não termina sozinha.</summary>
        public Weather Weather
        {
            get => _weather;
            set
            {
                _weather = value;
                if (_stormRemaining > 0f)
                    _secondsToStormRoll = -1f; // tempestade cancelada: o próximo período é sorteado de novo
                _stormRemaining = 0f;
            }
        }

        /// <summary>
        /// Começa agora uma chuva com a duração da automática (<see cref="RainSettings.StormDurationMinutes"/>), que termina
        /// sozinha: botões CHAMAR CHUVA e CHAMAR TEMPESTADE do Aprendiz (REQ-189). Substitui a chuva em curso.
        /// </summary>
        public void Summon(Weather kind)
        {
            if (kind == Weather.Clear)
                Weather = Weather.Clear;
            else
                BeginRain(kind);
        }

        /// <summary>Sorteia tempestades sozinho (o fundo do menu desliga).</summary>
        public bool AutomaticStorms { get; set; }

        /// <summary>Chuva automática (leve ou tempestade) em curso.</summary>
        public bool StormActive => _stormRemaining > 0f;

        /// <summary>Segundos de jogo (tempo real a 1x) até o fim da chuva automática; 0 fora dela.</summary>
        public float StormRemaining => _stormRemaining;

        /// <summary>Segundos de jogo até o próximo sorteio; negativo = ainda não sorteado.</summary>
        public float SecondsToStormRoll => _secondsToStormRoll;

        /// <summary>
        /// Repõe o relógio das chuvas de um save. Chamar depois de atribuir <see cref="Weather"/>: o tipo da chuva em curso é o
        /// tempo salvo (leve ou forte); um relógio correndo com tempo limpo só pode ser tempestade de save antigo.
        /// </summary>
        public void RestoreStorm(float secondsToRoll, float stormRemaining)
        {
            _secondsToStormRoll = secondsToRoll;
            _stormRemaining = Mathf.Max(0f, stormRemaining);
            if (_stormRemaining > 0f && _weather == Weather.Clear)
                _weather = Weather.HeavyRain;
        }

        /// <summary>Chuvas já sorteadas da cesta atual (de 0 a <see cref="RainSettings.StormBagSize"/> - 1).</summary>
        public int StormBagDrawn => _bagDrawn;

        /// <summary>A tempestade da cesta atual já saiu (as chuvas que faltam na cesta são leves).</summary>
        public bool StormBagStormDrawn => _bagStormDrawn;

        /// <summary>Repõe a cesta das chuvas de um save. Valores fora da cesta configurada recomeçam uma cesta nova.</summary>
        public void RestoreStormBag(int drawn, bool stormDrawn)
        {
            bool valid = drawn >= 0 && drawn < BagSize && (!stormDrawn || drawn > 0);
            _bagDrawn = valid ? drawn : 0;
            _bagStormDrawn = valid && stormDrawn;
        }

        int BagSize => Mathf.Max(1, _settings.StormBagSize);

        /// <summary>Começa uma tempestade agora, com a duração configurada (teste e depuração).</summary>
        public void StartStorm() => BeginRain(Weather.HeavyRain);

        public IReadOnlyList<RainDrop> Drops => _drops;

        /// <summary>
        /// Passa para <paramref name="into"/> as células onde as gotas pararam desde a última chamada (a última célula livre,
        /// em cima da que elas atingiram) e esvazia o registro. Só desenho (respingo, REQ-173); guarda no máximo
        /// <see cref="LandingCapacity"/> enquanto ninguém lê.
        /// </summary>
        public void TakeLandings(List<Vector2Int> into)
        {
            into.AddRange(_landings);
            _landings.Clear();
        }

        /// <summary>Células de terra dissolvidas pela chuva leve desde o começo do mapa.</summary>
        public int DissolvedCells { get; private set; }

        /// <summary>Células granulares compactadas pela chuva forte desde o começo do mapa.</summary>
        public int PackedCells { get; private set; }

        /// <summary>Blocos de obra que as gotas desfizeram em grão solto (não vai para o save).</summary>
        public int WashedBuiltCells { get; private set; }

        /// <summary>Grãos de areia de ruína que as gotas desfizeram de vez (não vai para o save).</summary>
        public int WashedRuinCells { get; private set; }

        /// <summary>Pixels de água que a chuva criou desde o começo do mapa.</summary>
        public int WaterCells { get; private set; }

        /// <summary>Repõe os contadores de um save (as gotas no ar não são salvas).</summary>
        public void RestoreCounters(int dissolvedCells, int packedCells, int waterCells = 0)
        {
            DissolvedCells = dissolvedCells;
            PackedCells = packedCells;
            WaterCells = waterCells;
        }

        /// <param name="gameSpeed">Velocidade da simulação (1, 3, 8): os períodos das tempestades correm em tempo de jogo, não acelerados por ela.</param>
        public void Step(PixelGrid grid, float deltaTime, float gameSpeed = 1f)
        {
            StepStorms(deltaTime / Mathf.Max(1f, gameSpeed));
            Spawn(grid, deltaTime);
            Fall(grid);
            Dry(grid, deltaTime);
        }

        void StepStorms(float gameDelta)
        {
            if (_stormRemaining > 0f)
            {
                _stormRemaining -= gameDelta;
                if (_stormRemaining <= 0f)
                {
                    _stormRemaining = 0f;
                    _weather = Weather.Clear;
                    _secondsToStormRoll = RollStormInterval();
                }
                return;
            }
            if (!AutomaticStorms)
                return;
            if (_secondsToStormRoll < 0f)
                _secondsToStormRoll = RollStormInterval();
            _secondsToStormRoll -= gameDelta;
            if (_secondsToStormRoll > 0f)
                return;
            // Pedido do desenvolvedor em 2026-12-09: sempre chove no sorteio. O tipo sai da cesta (2026-12-10).
            if (_stormRng.NextDouble() < _settings.RainChance)
                BeginRain(DrawFromBag() ? Weather.HeavyRain : Weather.LightRain);
            else
                _secondsToStormRoll = RollStormInterval();
        }

        /// <summary>
        /// Tira uma chuva da cesta: true = tempestade. A cesta tem <see cref="RainSettings.StormBagSize"/> chuvas, uma delas
        /// tempestade; cada uma que falta tem a mesma chance de sair. Vazia, a cesta é refeita.
        /// </summary>
        bool DrawFromBag()
        {
            int left = BagSize - _bagDrawn;
            bool storm = !_bagStormDrawn && _stormRng.Next(left) == 0;
            _bagStormDrawn |= storm;
            _bagDrawn++;
            if (_bagDrawn >= BagSize)
            {
                _bagDrawn = 0;
                _bagStormDrawn = false;
            }
            return storm;
        }

        void BeginRain(Weather kind)
        {
            _weather = kind;
            _stormRemaining = _settings.StormDurationMinutes * 60f;
            _secondsToStormRoll = 0f;
        }

        float RollStormInterval()
        {
            float min = Mathf.Min(_settings.StormMinIntervalMinutes, _settings.StormMaxIntervalMinutes);
            float max = Mathf.Max(_settings.StormMinIntervalMinutes, _settings.StormMaxIntervalMinutes);
            return Mathf.Lerp(min, max, (float)_stormRng.NextDouble()) * 60f;
        }

        void Spawn(PixelGrid grid, float deltaTime)
        {
            if (Weather == Weather.Clear)
            {
                _spawnAccumulator = 0f;
                return;
            }

            bool heavy = Weather == Weather.HeavyRain;
            RectInt area = grid.Active;
            float perColumn = (heavy ? _settings.HeavyDropsPer100Columns : _settings.LightDropsPer100Columns) * 0.01f;
            _spawnAccumulator += perColumn * area.width * deltaTime;
            int speed = Mathf.Max(1, heavy ? _settings.HeavyFallSpeed : _settings.LightFallSpeed);
            // Nascem na última linha da área ativa; se ela estiver ocupada, a gota morre no primeiro passo.
            int top = area.yMax - 1;
            while (_spawnAccumulator >= 1f)
            {
                _spawnAccumulator -= 1f;
                _drops.Add(new RainDrop { X = _rng.Next(area.xMin, area.xMax), Y = top, Speed = speed, Heavy = heavy });
            }
        }

        void Fall(PixelGrid grid)
        {
            for (int i = _drops.Count - 1; i >= 0; i--)
            {
                RainDrop drop = _drops[i];
                bool alive = true;
                for (int s = 0; s < drop.Speed; s++)
                {
                    int y = drop.Y - 1;
                    // Fora da área ativa conta como rocha-mãe: a gota para na borda. Também para na água.
                    if (!grid.IsOpen(drop.X, y))
                    {
                        if (!Hit(grid, drop.X, y, drop.Heavy))
                            MakeWater(grid, drop.X, drop.Y, drop.Heavy);
                        if (_landings.Count < LandingCapacity)
                            _landings.Add(new Vector2Int(drop.X, drop.Y));
                        alive = false;
                        break;
                    }
                    drop.Y = y;
                }
                if (alive)
                {
                    _drops[i] = drop;
                }
                else
                {
                    // Ordem não importa: troca com o último para remover em O(1).
                    _drops[i] = _drops[_drops.Count - 1];
                    _drops.RemoveAt(_drops.Count - 1);
                }
            }
        }

        /// <summary>Efeito da gota na célula atingida. Devolve false se ela não teve efeito (pode virar água).</summary>
        bool Hit(PixelGrid grid, int x, int y, bool heavy)
        {
            if (grid.HasWater(x, y))
                return false;
            if (grid.IsBuilt(x, y))
                return DamageBuilt(grid, x, y, heavy);
            if (grid.IsRuin(x, y) && IsWorn(grid.Get(x, y)))
                return Wear(grid, x, y, heavy);
            if (heavy)
            {
                bool packed = false;
                for (int d = 0; d < _settings.HeavySoakDepth; d++, y--)
                {
                    CellMaterial material = grid.Get(x, y);
                    if (!CellMaterials.IsGranular(material) || CellMaterials.IsPlantDebris(material))
                        break;
                    // Ruína que se desgasta não é compactada (REQ-177: a tempestade a desgasta): senão a cadeia nunca terminaria.
                    bool ruin = grid.IsRuin(x, y);
                    if (ruin && IsWorn(material))
                        break;
                    grid.Set(x, y, CellMaterials.ToPacked(material), grid.GetShade(x, y));
                    if (ruin)
                        grid.SetRuin(x, y, true);
                    PackedCells++;
                    packed = true;
                }
                return packed;
            }

            if (grid.Get(x, y) != CellMaterial.Spoil)
                return false;
            int wetness = grid.GetWetness(x, y) + 1;
            if (wetness >= _settings.LightHitsToDissolve)
            {
                grid.Set(x, y, CellMaterial.Empty, 0);
                DissolvedCells++;
            }
            else
            {
                grid.SetWetness(x, y, (byte)wetness);
            }
            return true;
        }

        /// <summary>
        /// Gota numa obra: soma dano; com o dano cheio, a obra vira grão solto. Obra fortificada (REQ-104) não sofre: devolve
        /// false (a gota da tempestade pode virar água ali, como em qualquer outro material).
        /// </summary>
        bool DamageBuilt(PixelGrid grid, int x, int y, bool heavy)
        {
            if (grid.GetFortify(x, y) != 0)
                return false;
            float amount = heavy ? _settings.HeavyBuiltDamagePerDrop : _settings.LightBuiltDamagePerDrop;
            if (amount <= 0f)
                return false;
            float damage = grid.GetDamage(x, y) + amount;
            if (damage < 1f)
            {
                grid.SetDamage(x, y, damage);
                return true;
            }
            // Set desfaz a marca de obra e o dano junto com o material; o grão solto fica marcado como ruína.
            grid.Set(x, y, WaterSimulation.ToLoose(grid.Get(x, y)), grid.GetShade(x, y));
            grid.SetRuin(x, y, true);
            WashedBuiltCells++;
            return true;
        }

        /// <summary>
        /// Ruína que a água desgasta (gota ou poça): pedra solta, terra (solta ou batida) e areia (solta ou batida). Os outros
        /// grãos marcados seguem as regras comuns.
        /// </summary>
        public static bool IsWorn(CellMaterial material) =>
            material == CellMaterial.LooseRock || material == CellMaterial.Spoil || material == CellMaterial.PackedSpoil ||
            material == CellMaterial.PackedSand || material == CellMaterial.Sand;

        /// <summary>
        /// Próximo degrau do desgaste (REQ-177): pedra solta vira terra solta, terra (solta ou batida) e areia batida viram
        /// areia solta, e a areia some (<see cref="CellMaterial.Empty"/>).
        /// </summary>
        public static CellMaterial WornInto(CellMaterial material) =>
            material == CellMaterial.Sand ? CellMaterial.Empty
            : material == CellMaterial.LooseRock ? CellMaterial.Spoil
            : CellMaterial.Sand;

        /// <summary>
        /// Desgaste da ruína (pedidos do desenvolvedor em 2026-12-09 e 2026-12-10): a gota soma dano como numa obra; com o dano
        /// cheio, a ruína desce um degrau (<see cref="WornInto"/>, ainda ruína) e a areia some.
        /// </summary>
        bool Wear(PixelGrid grid, int x, int y, bool heavy)
        {
            if (grid.GetFortify(x, y) != 0)
                return false;
            float amount = heavy ? _settings.HeavyBuiltDamagePerDrop : _settings.LightBuiltDamagePerDrop;
            if (amount <= 0f)
                return false;
            float damage = grid.GetDamage(x, y) + amount;
            if (damage < 1f)
            {
                grid.SetDamage(x, y, damage);
                return true;
            }
            CellMaterial next = WornInto(grid.Get(x, y));
            if (next == CellMaterial.Empty)
            {
                grid.Set(x, y, CellMaterial.Empty, 0);
                WashedRuinCells++;
            }
            else
            {
                grid.Set(x, y, next, grid.GetShade(x, y));
                grid.SetRuin(x, y, true);
            }
            return true;
        }

        void MakeWater(PixelGrid grid, int x, int y, bool heavy)
        {
            // Só a chuva forte cria água; a gota leve que não molhou terra despejada só some.
            float chance = _settings.HeavyWaterChance;
            if (heavy && chance > 0f && _rng.NextDouble() < chance && grid.SetWater(x, y, true))
                WaterCells++;
        }

        void Dry(PixelGrid grid, float deltaTime)
        {
            if (Weather == Weather.LightRain || grid.WetCount == 0)
            {
                _dryTimer = 0f;
                return;
            }
            _dryTimer += deltaTime;
            if (_dryTimer < _settings.DrySeconds)
                return;
            _dryTimer -= _settings.DrySeconds;
            grid.DryAll();
        }
    }
}
