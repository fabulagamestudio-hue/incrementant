using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// O bicho-pau (REQ-128, documento 52) vem matar a rainha (cerco, REQ-139, pedido do desenvolvedor em 2026-12-06): entra
    /// por uma borda da área ativa, anda a <see cref="RaidSettings.StickInsectSpeed"/> células/s sobre o piso do mundo até o
    /// ponto da superfície de onde cava (<see cref="RaidSettings.StickInsectTunnelAngle"/> acima da rainha) e ali para. Dali
    /// golpeia a cada <see cref="RaidSettings.StickInsectSiegeStrikeSeconds"/>, alternando as garras, abrindo um túnel reto até
    /// a rainha (<see cref="TickStickInsectSiege"/>), e desce por ele de cabeça. Só vai embora quando a rainha morre: aí tira a
    /// cabeça do túnel e sai pela borda mais perto (<see cref="TickStickInsectRetreat"/>, pedido do desenvolvedor em
    /// 2026-12-07), ainda podendo morrer e ainda matando quem estiver na garra. A vida acompanha o tamanho da colônia (<see cref="RaidSettings.StickInsectHealth"/>). As formigas
    /// sobem nele e o mordem (REQ-132, <c>AntColony.StickInsectFight</c>). Vem pelo relógio próprio
    /// (<see cref="TickStickInsectClock"/>, REQ-137), pelo cheat F6, pelos testes ou pelo save.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Células entre a ponta da cabeça e o centro da área que as garras golpeiam (a cabeça para aí).</summary>
        const float StickHeadGap = 3f;

        /// <summary>Células à frente da cabeça (na superfície) onde fica a boca do túnel quando ele para.</summary>
        const float StickMouthAhead = 2f;

        /// <summary>O bicho-pau no mapa (null = nenhum).</summary>
        public StickInsect StickInsect { get; private set; }

        /// <summary>Formigas mortas pela garra do bicho-pau (também contam em <see cref="AntsKilledInCombat"/>; não vai para o save).</summary>
        public int StickInsectKills { get; private set; }

        /// <summary>Células abertas pela garra (não vai para o save).</summary>
        public int StickInsectCellsOpened { get; private set; }

        /// <summary>
        /// Golpes que cada parede fortificada já aguentou neste cerco (índice da célula → golpes). Vai para o save e zera
        /// quando o bicho-pau morre (documento 52).
        /// </summary>
        readonly Dictionary<int, byte> _clawDamage = new Dictionary<int, byte>();
        readonly List<int> _clawBrood = new List<int>();

        /// <summary>Golpes que a parede fortificada (<paramref name="x"/>, <paramref name="y"/>) já aguentou neste cerco.</summary>
        public int GetClawDamage(int x, int y) =>
            _grid.InBounds(x, y) && _clawDamage.TryGetValue(_grid.ToIndex(x, y), out byte d) ? d : 0;

        /// <summary>
        /// Põe o bicho-pau fora da borda da área ativa, inteiro: <paramref name="direction"/> +1 entra pela esquerda; -1, pela
        /// direita. Dali ele anda até o ponto de onde cava. Não faz nada se já houver um.
        /// </summary>
        public StickInsect SpawnStickInsect(int direction)
        {
            if (StickInsect != null)
                return StickInsect;
            direction = direction >= 0 ? 1 : -1;
            RectInt area = _grid.Active;
            float half = RaidSettings.StickInsectSize.x * 0.5f;
            float health = RaidSettings.StickInsectHealth(_ants.Count);
            StickInsect = new StickInsect
            {
                X = direction > 0 ? area.xMin - half : area.xMax + half,
                Direction = direction,
                Health = health,
                MaxHealth = health,
                Provoked = false, // as formigas só largam o trabalho quando o cerco começa
            };
            _clawDamage.Clear();
            PlaceStickInsect(StickInsect);
            return StickInsect;
        }

        /// <summary>
        /// Restaura o bicho-pau de um save (sem ele, <paramref name="present"/> = false tira o que houver). Volta andando
        /// (o cerco vem de <see cref="RestoreStickInsectSiege"/>). <paramref name="provoked"/>: as formigas já lutam (saves
        /// anteriores à versão 43 voltam provocados, como eram).
        /// </summary>
        public void RestoreStickInsect(bool present, float x, int direction, float health, float maxHealth, bool provoked = true)
        {
            _clawDamage.Clear();
            if (!present)
            {
                StickInsect = null;
                return;
            }
            maxHealth = Mathf.Max(1f, maxHealth);
            StickInsect = new StickInsect
            {
                X = x,
                Direction = direction >= 0 ? 1 : -1,
                Health = Mathf.Clamp(health, 0f, maxHealth),
                MaxHealth = maxHealth,
                Provoked = provoked,
            };
            PlaceStickInsect(StickInsect);
        }

        /// <summary>
        /// Restaura os golpes de um save (chame depois de <see cref="RestoreStickInsect"/>): o tempo até o próximo, a área que
        /// as garras golpeiam e os golpes que cada parede fortificada aguentou (<paramref name="damageCells"/> e
        /// <paramref name="damageValues"/> em paralelo). Sem bicho-pau, não faz nada.
        /// </summary>
        public void RestoreStickInsectStrike(float cooldown, RectInt clawArea, int[] damageCells, byte[] damageValues)
        {
            StickInsect insect = StickInsect;
            if (insect == null)
                return;
            insect.StrikeCooldown = Mathf.Max(0f, cooldown);
            insect.ClawArea = clawArea;
            _clawDamage.Clear();
            int count = damageCells == null || damageValues == null ? 0 : Mathf.Min(damageCells.Length, damageValues.Length);
            for (int i = 0; i < count; i++)
                if (damageCells[i] >= 0 && damageCells[i] < _grid.Width * _grid.Height && damageValues[i] > 0)
                    _clawDamage[damageCells[i]] = damageValues[i];
        }

        /// <summary>
        /// Restaura o cerco de um save (versão 46; chame depois de <see cref="RestoreStickInsect"/> e de
        /// <see cref="RestoreStickInsectStrike"/>): golpes dados, quanto a cabeça já desceu e o caminho da descida. Sem cerco
        /// (ou caminho vazio), ele volta andando até o ponto de onde cava.
        /// </summary>
        public void RestoreStickInsectSiege(bool sieging, int strikes, float headS, IReadOnlyList<Vector2> path)
        {
            StickInsect insect = StickInsect;
            if (insect == null)
                return;
            insect.DivePath.Clear();
            insect.Sieging = sieging && path != null && path.Count >= 2;
            if (!insect.Sieging)
            {
                insect.Strikes = 0;
                insect.HeadS = 0f;
                return;
            }
            insect.DivePath.AddRange(path);
            insect.Strikes = Mathf.Max(0, strikes);
            insect.HeadS = Mathf.Clamp(headS, 0f, StickInsect.DiveLength(insect.DivePath));
            insect.Provoked = true;
            _raidDirty = true;
        }

        /// <summary>Golpes aguentados pelas paredes fortificadas, para o save (listas em paralelo).</summary>
        public void ExportClawDamage(List<int> cells, List<byte> values)
        {
            foreach (KeyValuePair<int, byte> pair in _clawDamage)
            {
                cells.Add(pair.Key);
                values.Add(pair.Value);
            }
        }

        // ---------------------------------------------------------------- relógio próprio (REQ-137)

        /// <summary>Segundos até o alerta do bicho-pau (no alerta, até ele entrar); &lt; 0 = ainda não sorteado. Vai para o save.</summary>
        float _stickTimer = -1f;

        /// <summary>O bicho-pau está a caminho: o alerta dele corre (vai para o save).</summary>
        public bool StickInsectWarning { get; private set; }

        /// <summary>No alerta, segundos até ele entrar; fora dele, até o próximo alerta (negativo: relógio ainda parado).</summary>
        public float SecondsToStickInsect => _stickTimer;

        /// <summary>
        /// O bicho-pau pode vir: ataques ligados e liberados e <see cref="RaidSettings.StickInsectAfterRaids"/> ataques de
        /// cupins repelidos (decisão do desenvolvedor em 2026-12-06).
        /// </summary>
        public bool StickInsectUnlocked =>
            RaidsEnabled && RaidsUnlocked && RaidsSurvived >= RaidSettings.StickInsectAfterRaids;

        // Gerador próprio (intervalo e borda): não mexe na sequência dos cupins (_raidRng). Mistura o relógio do sistema
        // porque não vai para o save: com a semente pura, todo carregamento repetia o mesmo sorteio.
        System.Random _stickRng;
        System.Random StickRng => _stickRng ??= new System.Random(_seed ^ 0x571C4 ^ System.Environment.TickCount);

        float RollStickInsectInterval() =>
            Mathf.Lerp(RaidSettings.StickInsectMinIntervalSeconds, RaidSettings.StickInsectMaxIntervalSeconds,
                (float)StickRng.NextDouble()) * Menu.GameDifficultyScales.ThreatInterval(Difficulty);

        /// <summary>
        /// Relógio do bicho-pau, separado do dos cupins (pedido do desenvolvedor em 2026-12-06: a visita é longa e segurava
        /// os ataques). Liberado (<see cref="StickInsectUnlocked"/>), sorteia um intervalo em minutos de jogo, como o dos
        /// cupins; no fim, alerta por <see cref="RaidSettings.WarningSeconds"/> e ele entra por uma borda sorteada. O
        /// intervalo seguinte só corre depois que ele morre. Para com a colônia abaixo de <see cref="RaidSettings.StickInsectMinAnts"/> formigas vivas; a chuva não o
        /// segura. Cupins e bicho-pau podem estar no mapa ao mesmo tempo. Não conta em <see cref="RaidsSurvived"/>.
        /// </summary>
        void TickStickInsectClock(float deltaTime)
        {
            // Já no mapa (pelo relógio, pelo F6 ou pelo save): um alerta pendente deixa de valer.
            if (StickInsect != null || !StickInsectUnlocked)
            {
                if (StickInsectWarning)
                {
                    StickInsectWarning = false;
                    _stickTimer = -1f;
                }
                return;
            }
            // Com a rainha morta (à espera do sacrifício), o relógio para, como o dos cupins.
            // Só vem com a colônia grande: formigas adultas vivas, não o espaço disponível (pedido de 2026-12-10).
            if (_ants.Count < Mathf.Max(RaidSettings.MinAnts, RaidSettings.StickInsectMinAnts) || QueenDown)
                return;
            if (_stickTimer < 0f)
                _stickTimer = RollStickInsectInterval();

            if (StickInsectWarning)
            {
                _stickTimer -= deltaTime;
                if (_stickTimer > 0f)
                    return;
                StickInsectWarning = false;
                _stickTimer = RollStickInsectInterval();
                SpawnStickInsect(StickRng.NextDouble() < 0.5 ? 1 : -1);
                return;
            }
            _stickTimer -= deltaTime / Mathf.Max(1f, GameSpeed);
            if (_stickTimer > 0f)
                return;
            StickInsectWarning = true;
            _stickTimer = RaidSettings.WarningSeconds + Effects.WarningBonusSeconds;
            Emit(SfxId.RaidWarning);
        }

        /// <summary>
        /// Restaura o relógio do bicho-pau de um save (versão 44). <paramref name="seconds"/> &lt; 0 (saves anteriores) sorteia
        /// um intervalo novo quando ele estiver liberado.
        /// </summary>
        public void RestoreStickInsectClock(float seconds, bool warning)
        {
            _stickTimer = seconds < 0f ? -1f : seconds;
            StickInsectWarning = warning && seconds >= 0f;
        }

        // ---------------------------------------------------------------- caminhada e cerco (REQ-139)

        void TickStickInsect(float deltaTime)
        {
            StickInsect insect = StickInsect;
            RefreshStickInsectEngaged();
            if (insect == null)
                return;
            if (insect.Fleeing)
                TickStickInsectRetreat(insect, deltaTime);
            else if (insect.Sieging)
                TickStickInsectSiege(insect, deltaTime);
            else
                WalkToDigSpot(insect, deltaTime);
            RefreshStickInsectEngaged();
        }

        /// <summary>
        /// Até o ponto de onde cava (<see cref="TryGetDigSpot"/>), virado para a rainha. Ao chegar, começa o cerco. Sem rainha
        /// (ou com a partida perdida), fica parado.
        /// </summary>
        void WalkToDigSpot(StickInsect insect, float deltaTime)
        {
            if (GameOver || !TryGetDigSpot(insect, out int side, out float stopX, out int mouth))
                return;
            insect.Direction = side;
            int column = insect.Column;
            float step = RaidSettings.StickInsectSpeed * deltaTime;
            if (Mathf.Abs(stopX - insect.X) > step)
                insect.X += Mathf.Sign(stopX - insect.X) * step;
            else
            {
                insect.X = stopX;
                PlaceStickInsect(insect);
                BeginSiege(insect, mouth);
            }
            if (insect.Column != column)
                _raidDirty = true; // os pés andaram: o campo do combate segue (no ritmo dos campos)
            PlaceStickInsect(insect);
        }

        /// <summary>
        /// Ponto de onde ele cava: a boca do túnel (<paramref name="mouth"/>, coluna na superfície) fica do lado da rainha por
        /// onde ele veio (<paramref name="side"/> +1 = veio da esquerda), longe dela o bastante para o túnel descer na
        /// inclinação de <see cref="RaidSettings.StickInsectTunnelAngle"/>, dentro da área ativa. <paramref name="stopX"/> é o
        /// centro do corpo com a cabeça <see cref="StickMouthAhead"/> células antes da boca.
        /// </summary>
        bool TryGetDigSpot(StickInsect insect, out int side, out float stopX, out int mouth)
        {
            side = insect.Direction;
            stopX = insect.X;
            mouth = 0;
            if (Queen == null)
                return false;
            side = insect.X < Queen.X + 0.5f ? 1 : -1;
            mouth = DigMouth(side);
            stopX = mouth + 0.5f - side * (StickMouthAhead + StickInsect.HeadAhead);
            return true;
        }

        /// <summary>
        /// Coluna da boca do túnel quando o bicho-pau vem do lado <paramref name="side"/> (+1 = da esquerda). Precisa da rainha.
        /// </summary>
        int DigMouth(int side)
        {
            RectInt area = _grid.Active;
            float queenX = Queen.X + 0.5f;
            float depth = Mathf.Max(0f, _grid.GetSurfaceY(Queen.X) - Queen.Y);
            float lateral = depth / Mathf.Tan(RaidSettings.StickInsectTunnelAngle * Mathf.Deg2Rad);
            return Mathf.Clamp(Mathf.FloorToInt(queenX - side * lateral), area.xMin + 2, area.xMax - 3);
        }

        /// <summary>
        /// Começa o cerco: para, chama a colônia para a luta e marca a primeira área do túnel, na boca (com a superfície).
        /// </summary>
        void BeginSiege(StickInsect insect, int mouth)
        {
            insect.Sieging = true;
            insect.Strikes = 0;
            insect.HeadS = 0f;
            insect.StrikeCooldown = 0f;
            insect.DivePath.Clear();
            insect.DivePath.Add(new Vector2(insect.X + insect.Direction * StickInsect.HeadAhead, insect.FeetY + StickInsect.BodyHeight));
            insect.DivePath.Add(new Vector2(mouth + 0.5f, _grid.GetSurfaceY(mouth) - 0.5f));
            insect.ClawArea = AreaAround(insect.DivePath[1]);
            insect.Provoked = true;
            RefreshStickInsectEngaged();
            _raidDirty = true;
        }

        /// <summary>
        /// Cerco: a cabeça desce pelo túnel até um pouco antes da área golpeada; a cada
        /// <see cref="RaidSettings.StickInsectSiegeStrikeSeconds"/>, uma garra golpeia (alternando). Áreas já abertas (pelas
        /// formigas ou pelos golpes) passam: a próxima fica <see cref="RaidSettings.StickInsectTunnelStep"/> células adiante,
        /// rumo à rainha.
        /// </summary>
        void TickStickInsectSiege(StickInsect insect, float deltaTime)
        {
            float reach = Mathf.Max(0f, StickInsect.DiveLength(insect.DivePath) - StickHeadGap);
            int cell = Mathf.FloorToInt(insect.HeadS);
            insect.HeadS = Mathf.MoveTowards(insect.HeadS, reach, RaidSettings.StickInsectSpeed * deltaTime);
            if (Mathf.FloorToInt(insect.HeadS) != cell)
                _raidDirty = true; // o corpo desceu: as origens do campo do combate seguem
            if (GameOver)
                return;
            insect.StrikeCooldown -= deltaTime;
            if (insect.StrikeCooldown > 0f)
                return;
            insect.StrikeCooldown += RaidSettings.StickInsectSiegeStrikeSeconds;
            AdvanceTunnel(insect);
            Strike(insect);
            AdvanceTunnel(insect);
        }

        /// <summary>Enquanto a área golpeada já estiver aberta, passa à próxima do túnel, rumo à rainha.</summary>
        void AdvanceTunnel(StickInsect insect)
        {
            for (int guard = 0; guard < 16 && Queen != null && AreaOpen(insect.ClawArea); guard++)
            {
                Vector2 from = insect.DivePath[insect.DivePath.Count - 1];
                var queen = new Vector2(Queen.X + 0.5f, Queen.Y + 0.5f);
                Vector2 to = queen - from;
                float step = RaidSettings.StickInsectTunnelStep;
                if (to.sqrMagnitude < 0.01f)
                    return; // aberta em cima da rainha: ela já morreu (game over)
                Vector2 next = to.magnitude <= step ? queen : from + to.normalized * step;
                insect.DivePath.Add(next);
                insect.ClawArea = AreaAround(next);
            }
        }

        /// <summary>Área de golpe (<see cref="RaidSettings.StickInsectStrikeArea"/>) centrada no ponto (células).</summary>
        RectInt AreaAround(Vector2 center)
        {
            Vector2Int size = RaidSettings.StickInsectStrikeArea;
            return new RectInt(Mathf.FloorToInt(center.x) - (size.x - 1) / 2, Mathf.FloorToInt(center.y) - size.y / 2, size.x, size.y);
        }

        /// <summary>Nada na área que o golpe abriria: só vazio, rocha-mãe ou fora do mundo.</summary>
        bool AreaOpen(RectInt r)
        {
            for (int y = r.yMin; y < r.yMax; y++)
            for (int x = r.xMin; x < r.xMax; x++)
            {
                if (!_grid.InBounds(x, y))
                    continue;
                CellMaterial material = _grid.Get(x, y);
                if (material != CellMaterial.Empty && material != CellMaterial.Bedrock)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// O golpe de uma garra (alternando) na área do túnel: quem está na pata dessa garra morre (decisão 6); as formigas
        /// dentro morrem; a rainha dentro é game over (decisão 10); a cria dentro é destruída. Cada célula leva 1 de dano: a
        /// parede fortificada aguenta tantos golpes quanto o valor de <see cref="World.Fortification"/> (terra 1 … ouro 5,
        /// dano guardado em <see cref="_clawDamage"/>); qualquer outra célula sólida, construída ou natural, terra ou rocha,
        /// se abre na hora (o canteiro some com a terra fofa). A rocha-mãe fica.
        /// </summary>
        void Strike(StickInsect insect)
        {
            RectInt r = insect.ClawArea;
            insect.Strikes++;
            insect.StruckArea = r;
            KillClawRiders(insect.LastStrikeNear ? StickInsectPart.Claw : StickInsectPart.FrontFar);
            for (int i = _ants.Count - 1; i >= 0; i--)
            {
                Ant ant = _ants[i];
                // Quem está em cima dele não está na área (a da pata da garra já morreu acima).
                if (ant.OnStickInsect || !r.Contains(new Vector2Int(ant.X, ant.Y)))
                    continue;
                KillAnt(i);
                AntsKilledInCombat++;
                StickInsectKills++;
                Emit(SfxId.AntDie, ant.X, ant.Y);
            }
            if (Queen != null && r.Contains(new Vector2Int(Queen.X, Queen.Y)))
                KillQueen(); // ele foge daqui em diante (EndAttacksForFallenQueen)

            // Cria no chão ou no berçário (inclusive o ovo que uma formiga morta acabou de soltar).
            _clawBrood.Clear();
            foreach (BroodRecord b in _brood.Brood)
                if (TryGetBroodCell(b, out int bx, out int by) && r.Contains(new Vector2Int(bx, by)))
                    _clawBrood.Add(b.Id);
            bool broodLost = false;
            foreach (int id in _clawBrood)
                if (_brood.Remove(id))
                {
                    BroodDestroyed++;
                    _nurseryDirty = true;
                    broodLost = true;
                }
            if (broodLost)
                Emit(SfxId.BroodLost, r.xMin + r.width / 2, r.yMin + r.height / 2);

            bool opened = false;
            for (int y = r.yMin; y < r.yMax; y++)
            for (int x = r.xMin; x < r.xMax; x++)
            {
                if (!_grid.InBounds(x, y))
                    continue;
                CellMaterial material = _grid.Get(x, y);
                if (material == CellMaterial.Empty || material == CellMaterial.Bedrock)
                    continue;
                int index = _grid.ToIndex(x, y);
                byte fortify = _grid.GetFortify(x, y);
                if (fortify != 0)
                {
                    _clawDamage.TryGetValue(index, out byte taken);
                    taken++;
                    if (taken < fortify)
                    {
                        _clawDamage[index] = taken;
                        continue;
                    }
                }
                _clawDamage.Remove(index);
                _grid.Set(x, y, CellMaterial.Empty, 0);
                _grid.NoteDug(x, y); // o rombo da garra no formigueiro também é boca
                StickInsectCellsOpened++;
                opened = true;
            }
            if (opened)
            {
                Emit(SfxId.Crumble, r.xMin + r.width / 2, r.yMin + r.height / 2);
                _raidDirty = true; // o túnel abriu caminho: o campo do combate passa por ele
            }
        }

        /// <summary>
        /// As patas ficam na célula acima do piso do mundo da coluna do centro. Fora da área ativa (entrando), vale a coluna
        /// da borda mais próxima. No cerco, não muda.
        /// </summary>
        void PlaceStickInsect(StickInsect insect)
        {
            if (insect.Sieging)
                return;
            RectInt area = _grid.Active;
            int column = Mathf.Clamp(insect.Column, area.xMin, area.xMax - 1);
            insect.FeetY = _grid.GetSurfaceY(column) + 1;
        }
    }
}
