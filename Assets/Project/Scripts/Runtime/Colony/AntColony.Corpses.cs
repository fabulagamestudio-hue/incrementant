using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Corpos de cupim (pedido do desenvolvedor em 2026-10-26). Vão para o save (<see cref="CorpseRecord"/>). Com uma área de
    /// resíduos de restos (em folhas ou em água) com lugar para o corpo inteiro, a formiga que vai desmembrar um corpo ainda
    /// inteiro o leva todo para lá (<see cref="AntState.CarryingCorpse"/>): ele fica deitado ocupando as células do desenho
    /// (<see cref="RaidSettings.WholeCorpseSize"/>) e, depois do tempo de decomposição, vira
    /// <see cref="RaidSettings.WholeCorpseLeaves"/> folhas na área (4× o que renderia desmembrado). Sem área ou sem lugar, as
    /// formigas desmembram como antes.
    /// </summary>
    public sealed partial class AntColony
    {
        // Células ocupadas pelos corpos inteiros deitados nas áreas de resíduos: nenhum item entra nelas.
        readonly HashSet<int> _corpseCells = new HashSet<int>();
        // Pontos (célula do meio da base) onde cabe um corpo inteiro, nas áreas de restos e de folhas; campo até eles.
        readonly List<int> _corpseSiteSources = new List<int>();
        FlowField _corpseSiteField;
        bool _corpseSiteIdle = true;
        int _corpseSites;
        // Formigas levando um corpo inteiro (recontadas a cada Tick e somadas na hora em que uma pega o corpo).
        int _corpseCarriers;

        /// <summary>Corpos inteiros que as formigas deitaram numa área de resíduos desde o começo do mapa (não vai para o save).</summary>
        public int WholeCorpsesPlaced { get; private set; }

        /// <summary>Corpos inteiros que já viraram folhas na área de resíduos (não vai para o save).</summary>
        public int WholeCorpsesRotted { get; private set; }

        /// <summary>Lugares livres para um corpo inteiro nas áreas de resíduos (contados só com corpo inteiro no mapa).</summary>
        public int CorpseSites => _corpseSites;

        /// <summary>Há lugar para mais um corpo inteiro (descontando os que já estão a caminho) e a sala de resíduos trabalha.</summary>
        bool WholeCorpseOpen =>
            RaidSettings.WholeCorpseYield > 0 && _corpseSites > _corpseCarriers && Work.IsEnabled(WorkSection.WasteRoom);

        /// <summary>Corpo de cupim (não de pulgão preto) sem nenhuma parte tirada.</summary>
        static bool IsWholeCorpse(Termite t) => !t.Aphid && t.Pieces > 0 && t.LeavesLeft + t.RemainsLeft == t.Pieces;

        bool UnderCorpse(int x, int y) => _corpseCells.Count > 0 && _corpseCells.Contains(_grid.ToIndex(x, y));

        /// <summary>Algum corpo inteiro no chão ou na boca de uma formiga: só então os lugares da área são procurados.</summary>
        bool WholeCorpseWanted()
        {
            if (RaidSettings.WholeCorpseYield <= 0)
                return false;
            foreach (Termite t in _termites)
            {
                if (!t.Alive && !t.Placed && (t.Carrier != null || IsWholeCorpse(t)))
                    return true;
            }
            return false;
        }

        /// <summary>O corpo deitado ocupa <c>width</c> × <c>height</c> células, da célula da base para cima, centrado nela.</summary>
        void CorpseSiteSize(out int left, out int width, out int height)
        {
            Vector2Int size = RaidSettings.WholeCorpseSize;
            width = size.x;
            height = size.y;
            left = (width - 1) / 2;
        }

        /// <summary>
        /// Cabe um corpo inteiro com a base na célula: ela caminhável e todas as células do corpo livres (como as vagas das
        /// folhas: sem material, item, água nem nutriente) na área de resíduos do mesmo modo.
        /// </summary>
        bool IsCorpseSite(int x, int y)
        {
            if (!_walkability.IsWalkable(x, y))
                return false;
            byte kind = _grid.GetWasteKind(x, y);
            CorpseSiteSize(out int left, out int width, out int height);
            for (int dy = 0; dy < height; dy++)
            for (int dx = -left; dx < width - left; dx++)
            {
                int cx = x + dx, cy = y + dy;
                if (!_grid.InBounds(cx, cy) || !IsLeafSpot(cx, cy) || _grid.GetWasteKind(cx, cy) != kind)
                    return false;
            }
            return true;
        }

        /// <summary>Campo até os lugares de corpo inteiro juntados por <see cref="BuildWasteField"/> (criado no primeiro uso).</summary>
        void BuildCorpseSiteField()
        {
            _corpseSites = _corpseSiteSources.Count;
            if (_corpseSites == 0)
            {
                if (!_corpseSiteIdle)
                {
                    _corpseSiteField.Invalidate();
                    _corpseSiteIdle = true;
                }
                return;
            }
            _corpseSiteIdle = false;
            _corpseSiteField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            UpdateField(_corpseSiteField, _corpseSiteSources);
            _corpseSiteSources.Clear();
        }

        int CorpseSiteDistance(int x, int y) =>
            _corpseSites > 0 && !_corpseSiteIdle ? _corpseSiteField.Get(x, y) : FlowField.Unreachable;

        /// <summary>
        /// Terminou o trabalho no corpo: se ele está inteiro e há lugar e caminho até uma área de resíduos de restos, a formiga
        /// sai com o corpo todo em vez de uma parte.
        /// </summary>
        bool TryTakeWholeCorpse(Termite corpse, Ant ant)
        {
            if (!WholeCorpseOpen || !IsWholeCorpse(corpse) || corpse.Carrier != null || corpse.Placed ||
                !SectionAllows(WorkSection.WasteRoom, ant) || CorpseSiteDistance(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            corpse.Carrier = ant;
            ant.CarriedCorpse = corpse;
            ant.State = AntState.CarryingCorpse;
            _corpseCarriers++;
            _raidDirty = true;
            return true;
        }

        /// <summary>Desce o campo dos lugares de corpo inteiro e deita o corpo no primeiro que alcança. Sem lugar, larga o corpo ali.</summary>
        void UpdateCarryingCorpse(Ant ant)
        {
            Termite corpse = ant.CarriedCorpse;
            if (corpse == null || !ReferenceEquals(corpse.Carrier, ant))
            {
                ant.CarriedCorpse = null;
                ant.State = AntState.Idle;
                return;
            }
            int d = CorpseSiteDistance(ant.X, ant.Y);
            if (d == FlowField.Unreachable)
            {
                DropCorpse(ant); // a área encheu, sumiu ou ficou sem caminho: o corpo volta ao chão e é desmembrado
                return;
            }
            if (d == 0 && TryPlaceCorpse(ant, corpse))
                return;
            if (d > 0 && StepDownhill(ant, _corpseSiteField))
                return;
            // No lugar, mas ele deixou de servir (outro corpo, um item, água): o campo é refeito.
            _raidDirty = true;
            Hold(ant);
        }

        bool TryPlaceCorpse(Ant ant, Termite corpse)
        {
            int kind = _grid.GetWasteKind(ant.X, ant.Y);
            if (!_grid.IsWasteRoom(ant.X, ant.Y) || kind != RemainsMode && kind != LeavesMode || !IsCorpseSite(ant.X, ant.Y))
                return false;
            ant.CarriedCorpse = null;
            ant.State = AntState.Idle;
            ant.Cooldown = _settings.DropSeconds;
            corpse.Carrier = null;
            corpse.Placed = true;
            corpse.Body.X = ant.X;
            corpse.Body.Y = ant.Y;
            SnapVisual(corpse.Body);
            CorpseSiteSize(out int left, out int width, out int height);
            corpse.Site = new RectInt(ant.X - left, ant.Y, width, height);
            corpse.DecayTimer = RaidSettings.WasteDecaySeconds * Effects.WasteTime;
            corpse.PendingLeaves = RaidSettings.WholeCorpseLeaves;
            ReserveCorpseSite(corpse);
            WholeCorpsesPlaced++;
            WasteDeposited++;
            Emit(SfxId.Drop, ant.X, ant.Y);
            _grid.TouchStore(); // as vagas da área mudaram
            _raidDirty = true;
            return true;
        }

        /// <summary>Larga o corpo inteiro onde a formiga está (luta, morte, sem lugar); ele volta a ser um corpo comum no chão.</summary>
        void DropCorpse(Ant ant)
        {
            Termite corpse = ant.CarriedCorpse;
            if (corpse == null)
                return;
            ant.CarriedCorpse = null;
            if (ant.State == AntState.CarryingCorpse)
                ant.State = AntState.Idle;
            if (!ReferenceEquals(corpse.Carrier, ant))
                return;
            corpse.Carrier = null;
            corpse.Body.X = ant.X;
            corpse.Body.Y = ant.Y;
            SnapVisual(corpse.Body);
            _raidDirty = true;
        }

        /// <summary>O corpo na boca anda com a formiga; se ela largou o estado (seção parada, outro trabalho), o corpo fica no chão.</summary>
        void FollowCarrier(Termite t)
        {
            Ant carrier = t.Carrier;
            if (carrier.State != AntState.CarryingCorpse || !ReferenceEquals(carrier.CarriedCorpse, t))
            {
                if (ReferenceEquals(carrier.CarriedCorpse, t))
                    carrier.CarriedCorpse = null;
                t.Carrier = null;
                _raidDirty = true;
                return;
            }
            if (t.Body.X == carrier.X && t.Body.Y == carrier.Y)
                return;
            t.Body.X = carrier.X;
            t.Body.Y = carrier.Y;
            SnapVisual(t.Body);
        }

        /// <summary>
        /// Corpo inteiro deitado na área: espera a decomposição e vira folhas nas células dele e nas livres em volta, da mesma
        /// área. Sem lugar para todas, as que faltam saem conforme a área abre vaga. <c>true</c> = acabou (sai da lista).
        /// </summary>
        bool UpdatePlacedCorpse(Termite t, float deltaTime)
        {
            // A área foi apagada embaixo do corpo: ele volta a ser um corpo comum, que cai e é desmembrado.
            if (!_grid.IsWasteRoom(t.X, t.Y))
            {
                ReleaseCorpseSite(t);
                t.Placed = false;
                t.Site = default;
                t.PendingLeaves = 0;
                _grid.TouchStore();
                _raidDirty = true;
                return false;
            }
            // REQ-110: área de resíduos incompleta, no corte. Cada lixeira mexendo no corpo soma o ritmo dela (2026-12-06).
            t.DecayTimer -= deltaTime * RoomRate(t.X, t.Y) * CorpseTendRate(t);
            if (t.DecayTimer > 0f)
                return false;
            if (t.Site.width > 0)
            {
                // O corpo some (o desenho para): as células dele recebem as primeiras folhas.
                ReleaseCorpseSite(t);
                t.Site = default;
                _grid.TouchStore();
            }
            EmitCorpseLeaves(t);
            if (t.PendingLeaves > 0)
            {
                t.DecayTimer = RemainsRetrySeconds;
                return false;
            }
            WholeCorpsesRotted++;
            Emit(SfxId.Rot, t.X, t.Y);
            return true;
        }

        /// <summary>
        /// Decomposição de um corpo inteiro deitado na área (0 a 1), para a barra (2026-12-12); negativo se ele não está
        /// deitado. <paramref name="blocked"/>: já se decompôs e espera vaga para as folhas que faltam.
        /// </summary>
        public float CorpseDecayProgress(Termite t, out bool blocked)
        {
            blocked = false;
            if (t.Alive || !t.Placed)
                return -1f;
            if (t.Site.width == 0)
            {
                blocked = t.PendingLeaves > 0;
                return blocked ? 1f : -1f;
            }
            float total = RaidSettings.WasteDecaySeconds * Effects.WasteTime;
            return total > 0f ? Mathf.Clamp01(1f - t.DecayTimer / total) : 1f;
        }

        void EmitCorpseLeaves(Termite t)
        {
            int x = t.X, y = t.Y;
            bool self = IsLeafSpot(x, y);
            FindLeafSpots(x, y, Mathf.Max(0, t.PendingLeaves - (self ? 1 : 0)));
            if (self && t.PendingLeaves > 0)
                _leafSpots.Add(_grid.ToIndex(x, y));
            int w = _grid.Width;
            byte leaf = StoredItems.Of(CellMaterial.PlantLeaf);
            foreach (int cell in _leafSpots)
            {
                if (t.PendingLeaves <= 0)
                    break;
                int lx = cell % w, ly = cell / w;
                // Tom variado e determinístico, como as folhas do resto de cupim.
                _grid.SetStored(lx, ly, leaf, (byte)(104 + (cell * 37 & 47)));
                if (IsConversionInput(lx, ly, leaf))
                    TrackWaste(lx, ly);
                t.PendingLeaves--;
            }
        }

        void ReserveCorpseSite(Termite t)
        {
            for (int y = t.Site.yMin; y < t.Site.yMax; y++)
            for (int x = t.Site.xMin; x < t.Site.xMax; x++)
            {
                if (_grid.InBounds(x, y))
                    _corpseCells.Add(_grid.ToIndex(x, y));
            }
        }

        void ReleaseCorpseSite(Termite t)
        {
            for (int y = t.Site.yMin; y < t.Site.yMax; y++)
            for (int x = t.Site.xMin; x < t.Site.xMax; x++)
            {
                if (_grid.InBounds(x, y))
                    _corpseCells.Remove(_grid.ToIndex(x, y));
            }
        }

        // ---------------------------------------------------------------- lixeira no corpo deitado

        // Pedido do desenvolvedor em 2026-12-06: a lixeira trabalha nos pontos de decomposição (o corpo inteiro deitado na
        // área de resíduos) e acelera a decomposição. Sem lixeira o corpo se decompõe no ritmo de sempre.
        readonly List<int> _corpseTendSources = new List<int>();
        FlowField _corpseTendField;
        bool _corpseTendIdle = true;

        // Restos soltos (decisão do desenvolvedor em 2026-12-06): o resto de cupim guardado numa área de resíduos também é ponto
        // de decomposição, com uma lixeira por resto (célula → lixeiras que o escolheram / que mexem nele neste passo).
        const int RemainsTenders = 1;
        readonly Dictionary<int, int> _remainsTenders = new Dictionary<int, int>();
        readonly Dictionary<int, int> _remainsWorking = new Dictionary<int, int>();
        // Restos soltos agora (recontados a cada passo) e os que o campo viu: quando diferem, o campo é refeito.
        int _rottingRemains;
        int _rottingRemainsField;

        /// <summary>Corpo inteiro deitado numa área de resíduos que ainda não se decompôs.</summary>
        static bool IsRotting(Termite t) => !t.Alive && t.Placed && t.Site.width > 0;

        /// <summary>Resto de cupim guardado na célula de uma área de resíduos (se decompõe ali, em <see cref="TickWaste"/>).</summary>
        bool IsRottingRemains(int x, int y) =>
            _grid.IsWasteRoom(x, y) && _grid.GetStored(x, y) == StoredItems.Of(CellMaterial.TermiteRemains);

        /// <summary>
        /// Quanto cada lixeira mexendo soma ao ritmo: <see cref="RaidSettings.CorpseTendBoost"/>, +10% por nível da Compostagem
        /// (WRT, a mesma melhoria que acelera a folha que ela cuida; decisão do desenvolvedor em 2026-12-06).
        /// </summary>
        float TendBoostPerMidden => RaidSettings.CorpseTendBoost * (1f + Effects.MiddenCareRateBonus);

        /// <summary>Ritmo da decomposição do corpo: 1 + <see cref="TendBoostPerMidden"/> por lixeira mexendo nele.</summary>
        float CorpseTendRate(Termite t) => 1f + TendBoostPerMidden * t.TendersWorking;

        /// <summary>Ritmo da decomposição do resto solto na célula: 1 + <see cref="TendBoostPerMidden"/> por lixeira mexendo nele.</summary>
        float RemainsTendRate(int cell) =>
            _remainsWorking.Count > 0 && _remainsWorking.TryGetValue(cell, out int working) ? 1f + TendBoostPerMidden * working : 1f;

        /// <summary>
        /// Onde a lixeira fica para mexer no corpo: ao lado dele, na célula da base (0 = esquerda, 1 = direita). Sem chão
        /// caminhável ali, a própria base do corpo (caminhável quando ele foi deitado).
        /// </summary>
        bool CorpseStand(Termite t, int side, out Vector2Int cell)
        {
            int y = t.Site.yMin;
            cell = new Vector2Int(side == 0 ? t.Site.xMin - 1 : t.Site.xMax, y);
            if (_grid.InBounds(cell.x, cell.y) && _walkability.IsWalkable(cell.x, cell.y))
                return true;
            cell = new Vector2Int(t.X, t.Y);
            return _walkability.IsWalkable(cell.x, cell.y);
        }

        /// <summary>Campo até os lados dos corpos deitados (refeito com os campos das áreas de resíduos, em <see cref="BuildWasteField"/>).</summary>
        void BuildCorpseTendField()
        {
            _corpseTendSources.Clear();
            if (RaidSettings.CorpseTendBoost > 0f)
            {
                foreach (Termite t in _termites)
                {
                    if (!IsRotting(t))
                        continue;
                    for (int side = 0; side < 2; side++)
                    {
                        if (!CorpseStand(t, side, out Vector2Int cell))
                            continue;
                        int index = _grid.ToIndex(cell.x, cell.y);
                        if (!_corpseTendSources.Contains(index))
                            _corpseTendSources.Add(index);
                    }
                }
                // Restos soltos: a célula dele (o item guardado não bloqueia a passagem) ou as de pé em volta.
                int w = _grid.Width;
                foreach (int cell in _wasteCells)
                {
                    int x = cell % w, y = cell / w;
                    if (!IsRottingRemains(x, y))
                        continue;
                    if (_walkability.IsWalkable(x, y))
                        _corpseTendSources.Add(cell);
                    else
                        AddStandCells(x, y, _corpseTendSources);
                }
            }
            _rottingRemainsField = _rottingRemains;
            if (_corpseTendSources.Count == 0)
            {
                if (!_corpseTendIdle)
                {
                    _corpseTendField.Invalidate();
                    _corpseTendIdle = true;
                }
                return;
            }
            _corpseTendIdle = false;
            _corpseTendField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            UpdateField(_corpseTendField, _corpseTendSources);
            _corpseTendSources.Clear();
        }

        int CorpseTendDistance(int x, int y) => _corpseTendIdle ? FlowField.Unreachable : _corpseTendField.Get(x, y);

        /// <summary>
        /// Zera a contagem das lixeiras em cada corpo deitado e resto solto e reconta os restos soltos, pedindo o campo novo se
        /// mudaram (no começo do passo, com <see cref="ResetCare"/>).
        /// </summary>
        void ResetCorpseTenders()
        {
            foreach (Termite t in _termites)
            {
                t.Tenders = 0;
                t.TendersWorking = 0;
            }
            _remainsTenders.Clear();
            _remainsWorking.Clear();
            int count = 0;
            if (RaidSettings.CorpseTendBoost > 0f)
            {
                int w = _grid.Width;
                foreach (int cell in _wasteCells)
                    count += IsRottingRemains(cell % w, cell / w) ? 1 : 0;
            }
            _rottingRemains = count;
            if (count != _rottingRemainsField)
                _raidDirty = true;
        }

        static void AddCount(Dictionary<int, int> counts, int cell) =>
            counts[cell] = counts.TryGetValue(cell, out int n) ? n + 1 : 1;

        /// <summary>Conta a lixeira que cuida de um corpo deitado ou de um resto solto (chamado por <see cref="CountCare"/>).</summary>
        void CountCorpseTender(Ant ant)
        {
            if (ant.TendedRemains != 0)
            {
                int cell = ant.TendedRemains - 1;
                if (!IsRottingRemains(cell % _grid.Width, cell / _grid.Width))
                    return;
                AddCount(_remainsTenders, cell);
                if (ant.Interacting)
                    AddCount(_remainsWorking, cell);
                return;
            }
            Termite t = ant.TendedCorpse;
            if (t == null || !IsRotting(t))
                return;
            t.Tenders++;
            if (ant.Interacting)
                t.TendersWorking++;
        }

        /// <summary>
        /// Lixeira sem cupim para desmontar (vem antes dos itens soltos e das reposições): vai ao ponto de decomposição mais perto com vaga, o corpo deitado
        /// (<see cref="RaidSettings.CorpseTenders"/> lados) ou o resto solto (<see cref="RemainsTenders"/>), e mexe nele,
        /// acelerando a decomposição.
        /// </summary>
        bool TryStartCorpseCare(Ant ant)
        {
            if (ant.Role != AntRole.Midden || RaidSettings.CorpseTendBoost <= 0f || !SectionAllows(WorkSection.CorpseCare, ant) ||
                CorpseTendDistance(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            Termite best = null;
            int bestDistance = int.MaxValue;
            foreach (Termite t in _termites)
            {
                if (!IsRotting(t) || t.Tenders >= RaidSettings.CorpseTenders)
                    continue;
                int d = CellDistance(ant, t.X, t.Y);
                if (d < bestDistance)
                {
                    best = t;
                    bestDistance = d;
                }
            }
            int bestRemains = -1;
            if (_rottingRemains > 0)
            {
                int w = _grid.Width;
                foreach (int cell in _wasteCells)
                {
                    int x = cell % w, y = cell / w;
                    if (!IsRottingRemains(x, y) || _remainsTenders.TryGetValue(cell, out int n) && n >= RemainsTenders)
                        continue;
                    int d = CellDistance(ant, x, y);
                    if (d < bestDistance)
                    {
                        bestRemains = cell;
                        bestDistance = d;
                    }
                }
            }
            if (best == null && bestRemains < 0)
                return false;
            ant.State = AntState.TendingCorpse;
            ant.Interacting = false;
            if (bestRemains >= 0)
            {
                ant.TendedCorpse = null;
                ant.TendedRemains = bestRemains + 1;
                ant.EggId = 0;
                AddCount(_remainsTenders, bestRemains);
            }
            else
            {
                ant.TendedCorpse = best;
                ant.TendedRemains = 0;
                ant.EggId = best.Tenders % 2 + 1; // a segunda fica do outro lado
                best.Tenders++;
            }
            UpdateTendingCorpse(ant);
            return true;
        }

        void LeaveCorpseCare(Ant ant, bool hold)
        {
            ant.State = AntState.Idle;
            ant.TendedCorpse = null;
            ant.TendedRemains = 0;
            ant.EggId = 0;
            ant.Interacting = false;
            if (hold)
                Hold(ant);
        }

        /// <summary>
        /// Vai ao lado do corpo e mexe nele por uma pausa de cuidado; depois volta ociosa (sem espera) para que os resíduos
        /// a levar, que vêm antes na ordem da lixeira, a tirem dali, e, sem eles, volta ao corpo no mesmo passo.
        /// </summary>
        void UpdateTendingCorpse(Ant ant)
        {
            if (ant.TendedRemains != 0)
            {
                UpdateTendingRemains(ant);
                return;
            }
            Termite t = ant.TendedCorpse;
            if (t == null || !IsRotting(t) || CorpseTendDistance(ant.X, ant.Y) == FlowField.Unreachable)
            {
                LeaveCorpseCare(ant, hold: true);
                return;
            }
            if (ant.Interacting)
            {
                LeaveCorpseCare(ant, hold: false);
                return;
            }
            if (!CorpseStand(t, ant.EggId == 2 ? 1 : 0, out Vector2Int cell) && !CorpseStand(t, ant.EggId == 2 ? 0 : 1, out cell))
            {
                LeaveCorpseCare(ant, hold: true);
                return;
            }
            ant.TargetX = cell.x;
            ant.TargetY = cell.y;
            if (!NearCell(ant, cell))
            {
                WalkToCell(ant, cell, _corpseTendField);
                return;
            }
            ant.Interacting = true;
            ant.FacingX = t.X > ant.X ? 1 : t.X < ant.X ? -1 : ant.FacingX;
            ant.Cooldown = CarePause(ant);
        }

        /// <summary>Como <see cref="UpdateTendingCorpse"/>, no resto solto: vai até a célula dele e mexe por uma pausa de cuidado.</summary>
        void UpdateTendingRemains(Ant ant)
        {
            int w = _grid.Width;
            var cell = new Vector2Int((ant.TendedRemains - 1) % w, (ant.TendedRemains - 1) / w);
            if (!IsRottingRemains(cell.x, cell.y) || CorpseTendDistance(ant.X, ant.Y) == FlowField.Unreachable)
            {
                LeaveCorpseCare(ant, hold: true);
                return;
            }
            if (ant.Interacting)
            {
                LeaveCorpseCare(ant, hold: false);
                return;
            }
            ant.TargetX = cell.x;
            ant.TargetY = cell.y;
            if (!NearCell(ant, cell))
            {
                WalkToCell(ant, cell, _corpseTendField);
                return;
            }
            ant.Interacting = true;
            if (cell.x != ant.X)
                ant.FacingX = cell.x > ant.X ? 1 : -1;
            ant.Cooldown = CarePause(ant);
        }

        // ---------------------------------------------------------------- save

        /// <summary>Corpos para o save (o que estava na boca de uma formiga vai como corpo no chão, onde ela estava).</summary>
        public void ExportCorpses(List<CorpseRecord> result)
        {
            result.Clear();
            foreach (Termite t in _termites)
            {
                if (t.Alive || !t.Placed && t.LeavesLeft + t.RemainsLeft <= 0)
                    continue;
                result.Add(new CorpseRecord
                {
                    X = t.X, Y = t.Y, FacingX = t.Body.FacingX,
                    Leaves = t.LeavesLeft, Remains = t.RemainsLeft, Pieces = t.Pieces, Aphid = t.Aphid,
                    Placed = t.Placed, DecayTimer = t.DecayTimer, PendingLeaves = t.PendingLeaves,
                });
            }
        }

        /// <summary>Põe de volta os corpos de um save (depois de <see cref="RestoreRaids"/>, que esvazia a lista dos cupins).</summary>
        public void RestoreCorpses(IReadOnlyList<CorpseRecord> corpses)
        {
            for (int i = _termites.Count - 1; i >= 0; i--)
            {
                if (!_termites[i].Alive)
                    _termites.RemoveAt(i);
            }
            _corpseCells.Clear();
            if (corpses != null)
            {
                foreach (CorpseRecord r in corpses)
                {
                    if (!_grid.InBounds(r.X, r.Y))
                        continue;
                    Termite t = NewTermite(r.X, r.Y);
                    t.Phase = TermitePhase.Dead;
                    t.Health = 0f;
                    t.Body.FacingX = r.FacingX >= 0 ? 1 : -1;
                    t.Aphid = r.Aphid;
                    t.LeavesLeft = Mathf.Max(0, r.Leaves);
                    t.RemainsLeft = Mathf.Max(0, r.Remains);
                    t.Pieces = Mathf.Max(r.Pieces, t.LeavesLeft + t.RemainsLeft);
                    if (r.Placed)
                    {
                        t.Placed = true;
                        t.DecayTimer = r.DecayTimer;
                        t.PendingLeaves = Mathf.Max(0, r.PendingLeaves);
                        CorpseSiteSize(out int left, out int width, out int height);
                        t.Site = new RectInt(r.X - left, r.Y, width, height);
                        ReserveCorpseSite(t);
                    }
                    _termites.Add(t);
                }
            }
            _grid.TouchStore();
            _raidDirty = true;
        }
    }
}
