using System.Collections.Generic;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Cuidado de região (design 14/18/19/26): o berçário (crias) e a sala de nutrientes (canteiros que brotam, o cultivo)
    /// só avançam com formigas trabalhando dentro deles. No berçário, trabalhar é mover as crias de um ponto a outro; na
    /// sala, é ir de canteiro em canteiro mexendo em cada um. A formiga escolhe blocos variados, e só o bloco com que ela interage recebe o ritmo da especialista (cuidadora 4/3,
    /// jardineira com J1 ×1,3); os demais avançam no ritmo normal enquanto houver cobertura. Quanto mais blocos a
    /// região tem, mais formigas ela chama (<see cref="Desired"/>), escolhendo a região mais carente.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Quem trabalha numa região neste passo (recontado a cada <see cref="Tick"/>).</summary>
        struct RegionLoad
        {
            /// <summary>Blocos que pedem cuidado: crias no berçário, canteiros que brotam na sala de nutrientes.</summary>
            public int Blocks;
            public int Specialists;
            public int Commons;
            /// <summary>Soma da capacidade (blocos cobertos) de quem já está dentro da sala.</summary>
            public int CapacityInside;
        }

        RegionLoad _nursery;
        RegionLoad _garden;
        int _workerCount;
        int _commonTenders;
        readonly List<BlockBoost> _boosts = new List<BlockBoost>();
        // Blocos que alguma formiga já escolheu neste passo: as outras escolhem blocos diferentes.
        readonly HashSet<int> _nurseryTargets = new HashSet<int>();
        readonly HashSet<int> _gardenTargets = new HashSet<int>();

        // Sala de nutrientes: campo até os canteiros que brotam (de onde se cuida deles).
        readonly List<int> _curingSources = new List<int>();
        readonly FlowField _curingField;

        void ResetCare()
        {
            _nursery = new RegionLoad { Blocks = _brood.CaredCount };
            _garden = new RegionLoad { Blocks = _grid.GrowingBedCount };
            CountConvertingLeaves();
            _leafCare = new RegionLoad { Blocks = _leafCareBlocks };
            _leafCareTargets.Clear();
            _leafBoosts.Clear();
            _workerCount = 0;
            _commonTenders = 0;
            _boosts.Clear();
            _nurseryTargets.Clear();
            _gardenTargets.Clear();
            _dewTendedPoints = 0;
            _dewTendCount = 0;
            _dewTendTargets.Clear();
            _school = new RegionLoad { Blocks = CountStudentsInSchool() };
            ResetCorpseTenders();
            _schoolTargets.Clear();
            _schoolBoosts.Clear();
        }

        void CountCare(Ant ant)
        {
            if (ant.State == AntState.TendingDew)
            {
                _dewTendCount++;
                if (ant.EggId > 0)
                {
                    _dewTendTargets.Add(ant.EggId);
                    if (ant.Interacting)
                        _dewTendedPoints += DewBlockSize(ant.EggId - 1);
                }
            }
            if (ant.TaskRole == AntRole.Worker)
                _workerCount++;
            if (ant.State == AntState.TendingCorpse)
            {
                CountCorpseTender(ant);
                return;
            }
            if (ant.State == AntState.TendingLeaves)
            {
                CountLeafCare(ant);
                return;
            }
            if (ant.State == AntState.Teaching)
            {
                CountTeaching(ant);
                return;
            }
            bool nursery = ant.State == AntState.Tending || ant.State == AntState.MovingBrood || ant.State == AntState.FeedingBrood;
            bool garden = ant.State == AntState.Gardening;
            if (!nursery && !garden)
                return;

            ref RegionLoad region = ref (nursery ? ref _nursery : ref _garden);
            if (ant.TaskRole == AntRole.Worker)
            {
                region.Commons++;
                _commonTenders++;
            }
            else
            {
                region.Specialists++;
            }
            // Só quem está dentro da sala faz os blocos avançarem: ir até lá ainda não é cuidar.
            if (nursery ? _grid.IsNurseryRoom(ant.X, ant.Y) : _grid.IsNutrientRoom(ant.X, ant.Y))
                region.CapacityInside += nursery ? CareCapacity(ant.Role) : GardenCapacity(ant);

            if (nursery && ant.EggId != 0)
            {
                _nurseryTargets.Add(ant.EggId);
                if (ant.Interacting)
                    _boosts.Add(new BlockBoost { Id = ant.EggId, Rate = CareRate(ant.Role) });
            }
            if (garden && ant.EggId != 0)
                _gardenTargets.Add(ant.EggId);
        }

        // ---------------------------------------------------------------- prioridade das regiões

        int Desired(int blocks) => blocks <= 0 ? 0 : (blocks + _settings.BlocksPerTender - 1) / _settings.BlocksPerTender;

        /// <summary>Quanto a região precisa de gente: blocos por formiga que já está lá. Quanto mais blocos, mais alto.</summary>
        static float Score(in RegionLoad region) => region.Blocks / (float)(region.Specialists + region.Commons + 1);

        /// <summary>
        /// A formiga entra na região se ela ainda quer gente: a especialista vai até a região ter uma por bloco desejado; a
        /// comum ocupa o que as especialistas não cobrem, sem passar de <see cref="ColonySettings.CommonTenderShare"/> das comuns.
        /// </summary>
        bool WantsTender(Ant ant, in RegionLoad region)
        {
            if (region.Blocks == 0)
                return false;
            int desired = Desired(region.Blocks);
            if (ant.TaskRole != AntRole.Worker)
                return region.Specialists < desired;
            int cap = Mathf.Max(1, Mathf.RoundToInt(_workerCount * _settings.CommonTenderShare));
            return region.Commons < desired - region.Specialists && _commonTenders < cap;
        }

        bool IsSurplus(Ant ant, in RegionLoad region)
        {
            int desired = Desired(region.Blocks);
            return ant.TaskRole != AntRole.Worker ? region.Specialists > desired : region.Commons > Mathf.Max(0, desired - region.Specialists);
        }

        /// <summary>
        /// Ociosa: vai à região (berçário, sala de nutrientes ou sala de folhas em nutrientes) mais carente entre as que o papel
        /// dela cuida e ainda querem gente. No empate, o berçário, depois a sala de nutrientes.
        /// </summary>
        bool TryStartCare(Ant ant)
        {
            bool nursery = AntRoles.Tends(ant.TaskRole) && SectionAllows(WorkSection.Nursery, ant) && _nurserySpots.Count > 0 && WantsTender(ant, _nursery) &&
                           _nurseryField.Get(ant.X, ant.Y) != FlowField.Unreachable;
            bool garden = AntRoles.Gardens(ant.TaskRole) && SectionAllows(WorkSection.Garden, ant) && WantsTender(ant, _garden) &&
                          _curingField.Get(ant.X, ant.Y) != FlowField.Unreachable;
            bool leaves = AntRoles.TendsLeaves(ant.TaskRole) && SectionAllows(WorkSection.LeafRoom, ant) && WantsTender(ant, _leafCare) &&
                          LeafCareReachable(ant);
            // Escola (REQ-112): quem cuida do berçário cuida também das alunas, pela mesma seção do painel.
            bool school = AntRoles.Tends(ant.TaskRole) && SectionAllows(WorkSection.Nursery, ant) && WantsTender(ant, _school) &&
                          SchoolReachable(ant);
            if (!nursery && !garden && !leaves && !school)
                return false;
            // A Escola só ganha das outras regiões quando é a mais carente; no empate, o berçário e as outras salas vêm antes.
            if (school && (!nursery || Score(_school) > Score(_nursery)) && (!garden || Score(_school) > Score(_garden)) &&
                (!leaves || Score(_school) > Score(_leafCare)))
            {
                ant.EggId = 0;
                ant.Interacting = false;
                ant.State = AntState.Teaching;
                Join(ant, ref _school);
                UpdateTeaching(ant);
                return true;
            }
            if (!nursery && !garden && !leaves)
                return false;
            float best = nursery ? Score(_nursery) : garden ? Score(_garden) : Score(_leafCare);
            bool chooseNursery = nursery;
            if (garden && (!nursery || Score(_garden) > best))
            {
                chooseNursery = false;
                best = Score(_garden);
            }
            bool chooseLeaves = leaves && (!nursery && !garden || Score(_leafCare) > best);

            ant.EggId = 0;
            ant.Interacting = false;
            if (chooseLeaves)
            {
                ant.State = AntState.TendingLeaves;
                Join(ant, ref _leafCare);
                UpdateTendingLeaves(ant);
            }
            else if (chooseNursery)
            {
                ant.State = AntState.Tending;
                Join(ant, ref _nursery);
                UpdateTending(ant);
            }
            else
            {
                ant.State = AntState.Gardening;
                Join(ant, ref _garden);
                UpdateGardening(ant);
            }
            return true;
        }

        void Join(Ant ant, ref RegionLoad region)
        {
            if (ant.TaskRole == AntRole.Worker)
            {
                region.Commons++;
                _commonTenders++;
            }
            else
            {
                region.Specialists++;
            }
        }

        void Unjoin(Ant ant, ref RegionLoad region)
        {
            if (ant.TaskRole == AntRole.Worker)
            {
                region.Commons--;
                _commonTenders--;
            }
            else
            {
                region.Specialists--;
            }
        }

        void Leave(Ant ant, ref RegionLoad region)
        {
            Unjoin(ant, ref region);
            ant.State = AntState.Idle;
            ant.EggId = 0;
            ant.Interacting = false;
            Hold(ant);
        }

        float CarePause(Ant ant) =>
            _settings.CarePauseSeconds / Tree.CareRate(ant.Role) * (ant.Role == AntRole.Worker ? _settings.WorkerTaskTimeFactor : 1f);

        /// <summary>Crias que o papel cobre no berçário: 1, e a cuidadora +1 por etapa de NCR (pedido do desenvolvedor em 2026-10-26).</summary>
        public int CareCapacity(AntRole role) => Tree.CareCapacity(role) + (role == AntRole.Nurse ? Effects.NurseCapacityBonus : 0);

        /// <summary>Ritmo da cria que a formiga toca: a cuidadora 4/3 da comum, mais rápida com NQC.</summary>
        float CareRate(AntRole role) => Tree.CareRate(role) / (role == AntRole.Nurse ? Effects.CarePauseFactor : 1f);

        /// <summary>
        /// Tempo com cada cria do berçário: <see cref="ColonySettings.NurseryCareSeconds"/> para a cuidadora (menos com NQC);
        /// as outras levam o tanto a mais que o ritmo delas é menor que o da cuidadora (a comum, 4/3 disso e a penalidade dela).
        /// </summary>
        float NurseryPause(Ant ant) =>
            _settings.NurseryCareSeconds * CareRate(AntRole.Nurse) / CareRate(ant.Role) * (ant.Role == AntRole.Worker ? _settings.WorkerTaskTimeFactor : 1f);

        bool NearCell(Ant ant, Vector2Int cell) => Mathf.Abs(ant.X - cell.x) <= 1 && Mathf.Abs(ant.Y - cell.y) <= 1;

        /// <summary>Células visitadas na busca do caminho de <see cref="WalkToCell"/> (a mesma folga da busca de trabalho livre).</summary>
        const int WalkPathLimit = FreeWorkSearchLimit;

        /// <summary>
        /// Um passo rumo à célula: traça o caminho mais curto até ela (uma vez por alvo) e o segue. O campo da sala leva só à
        /// sala mais perto do tipo, e a linha reta que vinha depois dele travava na parede quando o alvo estava em outra sala do
        /// mesmo tipo: a lixeira e a fazendeira andavam em círculos entre as salas (pedido do desenvolvedor em 2026-12-08).
        /// Sem caminho dentro do limite, desce o campo e, no fundo dele, vai em linha reta; travada, anda a esmo e traça de novo.
        /// </summary>
        void WalkToCell(Ant ant, Vector2Int cell, FlowField entry)
        {
            int target = _grid.ToIndex(cell.x, cell.y);
            int key = target + 1;
            if (ant.DirectTo == key)
            {
                if (StepWalkPath(ant))
                    return;
                ant.DirectTo = 0;
            }
            if (ant.DirectTo != -key)
            {
                ant.ClearWalk();
                int from = _grid.ToIndex(ant.X, ant.Y);
                if (TracePathParents(from, target, WalkPathLimit))
                {
                    // O alvo fechado (cocho, lugar do corpo) fica fora do caminho: quem chama para ao lado dele.
                    for (int c = _pathParent[from]; c >= 0; c = _pathParent[c])
                    {
                        if (c != target || _walkability.IsWalkableAt(target))
                            ant.AddWalkStep(c);
                    }
                    ant.DirectTo = key;
                    if (StepWalkPath(ant))
                        return;
                }
                ant.DirectTo = -key;
            }
            int d = entry.Get(ant.X, ant.Y);
            if (d != FlowField.Unreachable && d > 0 && StepDownhill(ant, entry))
                return;
            if (StepTowardsCell(ant, cell.x, cell.y, keepQueenRoom: false))
                return;
            ant.DirectTo = 0;
            Wander(ant);
        }

        /// <summary>Um passo no caminho de <see cref="WalkToCell"/>; <c>false</c> = chegou ao fim ou o caminho foi cortado.</summary>
        bool StepWalkPath(Ant ant)
        {
            if (ant.WalkArrived)
                return false;
            int w = _grid.Width;
            int nx = ant.WalkNext % w, ny = ant.WalkNext / w;
            int dx = nx - ant.X, dy = ny - ant.Y;
            if (dx < -1 || dx > 1 || dy < -1 || dy > 1 || dx == 0 && dy == 0 || !AntNavigation.IsWalkable(_grid, nx, ny))
                return false;
            ant.AdvanceWalk();
            MoveTo(ant, DirectionOf(dx, dy));
            return true;
        }

        // ---------------------------------------------------------------- berçário

        Vector2Int SpotCell(int slot) => _nurserySpots[slot % _nurserySpots.Count];

        /// <summary>Cria do berçário que outra formiga ainda não escolheu e que não foi a última que esta mexeu (blocos variados).</summary>
        bool PickNurseryTarget(Ant ant, out BroodRecord target)
        {
            int placed = _brood.PlacedCount;
            target = default;
            // A larva com fome vem antes de tudo (e só uma formiga vai alimentá-la); depois, as outras crias, variando.
            for (int pass = _brood.HungryCount > 0 ? -1 : 0; pass < 3; pass++)
            {
                int seen = 0;
                for (int k = 0; k < placed; k++)
                {
                    if (!_brood.TryGetPlaced(k, out BroodRecord b))
                        break;
                    if (pass < 0 && (!_brood.IsHungry(b) || _nurseryTargets.Contains(b.Id)))
                        continue;
                    if (pass >= 0 && pass < 2 && _nurseryTargets.Contains(b.Id) || pass == 0 && b.Id == ant.LastBlock)
                        continue;
                    if (_rng.Next(++seen) == 0)
                        target = b;
                }
                if (seen > 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Cuidando do berçário: escolhe uma cria (variando), vai até o ponto dela, pega-a e a leva para o ponto menos
        /// ocupado. Sem cria, ou com formigas demais para a região, sai e volta a procurar outra tarefa.
        /// </summary>
        void UpdateTending(Ant ant)
        {
            if (_nursery.Blocks == 0 || _nurserySpots.Count == 0 || IsSurplus(ant, _nursery) || RoleWorkWaiting(ant) ||
                _nurseryField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                Leave(ant, ref _nursery);
                return;
            }

            BroodRecord target = default;
            if (ant.EggId == 0 || !_brood.TryGet(ant.EggId, out target) || target.Phase != EggPhase.Placed)
            {
                ant.Interacting = false;
                // A cuidadora vai buscar o ovo que a rainha pôs antes de passar a outra cria (pedido do desenvolvedor em 2026-10-26).
                if (ant.Role == AntRole.Nurse && _brood.HasEggToCarry)
                {
                    Unjoin(ant, ref _nursery);
                    ant.EggId = 0;
                    if (TryStartEggFetch(ant))
                        return;
                    Join(ant, ref _nursery);
                }
                if (!PickNurseryTarget(ant, out target))
                {
                    Leave(ant, ref _nursery);
                    return;
                }
                ant.EggId = target.Id;
                _nurseryTargets.Add(target.Id);
                if (_brood.IsHungry(target))
                {
                    ant.State = AntState.FeedingBrood;
                    ant.HoldsFood = false;
                    UpdateFeedingBrood(ant);
                    return;
                }
            }

            Vector2Int spot = SpotCell(target.Slot);
            if (!NearCell(ant, spot))
            {
                ant.Interacting = false;
                WalkToCell(ant, spot, _nurseryField);
                return;
            }

            ant.Interacting = true;
            int destination = PickMoveDestination(target.Slot);
            if (destination < 0)
            {
                // Um ponto só: atende no lugar e passa para a próxima.
                ant.LastBlock = target.Id;
                ant.EggId = 0;
                ant.Cooldown = NurseryPause(ant);
                return;
            }
            _brood.BeginMove(target.Id);
            ant.State = AntState.MovingBrood;
            ant.DigX = destination;
            ant.Cooldown = NurseryPause(ant);
            _nurseryDirty = true;
        }

        /// <summary>
        /// Alimentando a larva com fome (<see cref="Ant.EggId"/>): vai até a rainha e pega 1 nutriente do saldo dela (tudo o
        /// que a cria gasta sai da rainha, pedido do desenvolvedor em 2026-10-26), leva até a larva e a alimenta. Larva que
        /// sumiu ou já comeu: o nutriente volta à rainha e a formiga volta a cuidar.
        /// </summary>
        void UpdateFeedingBrood(Ant ant)
        {
            if (!_brood.TryGet(ant.EggId, out BroodRecord larva) || !_brood.IsHungry(larva) || _nurserySpots.Count == 0)
            {
                ReturnFood(ant);
                ant.State = AntState.Tending;
                ant.EggId = 0;
                ant.Interacting = false;
                return;
            }
            if (!ant.HoldsFood)
            {
                // A rainha sozinha alimenta com o que ela mesma comeu, sem ir buscar.
                if (!ReferenceEquals(ant, Queen) && (Mathf.Abs(ant.X - Queen.X) > 2 || Mathf.Abs(ant.Y - Queen.Y) > 2))
                {
                    ant.Interacting = false;
                    WalkHomeTowards(ant, Queen.X, Queen.Y);
                    return;
                }
                if (Nutrients < 1)
                {
                    Hold(ant); // espera ao lado da rainha até ela ter nutriente
                    return;
                }
                Nutrients -= 1;
                EmitSpent(1);
                ant.HoldsFood = true;
                ant.Cooldown = _settings.DropSeconds;
                return;
            }
            if (larva.Phase != EggPhase.Placed)
            {
                Hold(ant); // outra formiga a está mudando de ponto: espera ela largar
                return;
            }
            Vector2Int spot = SpotCell(larva.Slot);
            if (!NearCell(ant, spot))
            {
                ant.Interacting = false;
                WalkToCell(ant, spot, _nurseryField);
                return;
            }
            _brood.Feed(larva.Id);
            ant.HoldsFood = false;
            ant.Interacting = true;
            ant.LastBlock = larva.Id;
            ant.State = AntState.Tending;
            ant.EggId = 0;
            ant.Cooldown = NurseryPause(ant);
        }

        /// <summary>O nutriente que a formiga levava para a larva volta ao saldo da rainha (larva perdida, morte, combate, save).</summary>
        void ReturnFood(Ant ant)
        {
            if (!ant.HoldsFood)
                return;
            ant.HoldsFood = false;
            Nutrients += 1;
        }

        /// <summary>Ponto de destino da cria: entre os outros pontos, o de menor ocupação (sorteado no empate); -1 se não há outro.</summary>
        int PickMoveDestination(int currentSlot)
        {
            int current = currentSlot % _nurserySpots.Count;
            int best = -1, ties = 0, bestLoad = int.MaxValue;
            // Só os pontos dos berços (REQ-196): a cria do chão (save antigo) vai para um berço; nunca volta ao chão.
            int targets = NurseryTargetSpots;
            for (int i = 0; i < targets; i++)

            {
                if (i == current)
                    continue;
                int load = _brood.PlacedAt(i);
                if (load < bestLoad)
                {
                    best = i;
                    bestLoad = load;
                    ties = 1;
                }
                else if (load == bestLoad && _rng.Next(++ties) == 0)
                {
                    best = i;
                }
            }
            return best;
        }

        void UpdateMovingBrood(Ant ant)
        {
            if (!_brood.TryGet(ant.EggId, out BroodRecord cria) || cria.Phase != EggPhase.Moving)
            {
                ant.State = AntState.Idle;
                ant.EggId = 0;
                ant.Interacting = false;
                Hold(ant);
                return;
            }
            // Berçário sumiu ou ficou inalcançável: a cria volta ao ponto de onde saiu.
            if (ant.DigX >= _nurserySpots.Count || _nurseryField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                _brood.EndMove(ant.EggId, cria.Slot);
                _nurseryDirty = true;
                ant.State = AntState.Idle;
                ant.EggId = 0;
                ant.Interacting = false;
                Hold(ant);
                return;
            }
            Vector2Int destination = _nurserySpots[ant.DigX];
            ant.Interacting = true; // carregando a cria, é ela o bloco em interação
            if (!NearCell(ant, destination))
            {
                WalkToCell(ant, destination, _nurseryField);
                return;
            }
            // O destino foi escolhido vazio, mas no caminho outra cria pode ter sido largada nele (um ovo recém-trazido,
            // por exemplo): com um ponto menos cheio, vai para ele em vez de empilhar as duas.
            int better = PickMoveDestination(cria.Slot);
            if (better >= 0 && better != ant.DigX && _brood.PlacedAt(better) < _brood.PlacedAt(ant.DigX))
            {
                ant.DigX = better;
                WalkToCell(ant, _nurserySpots[better], _nurseryField);
                return;
            }
            _brood.EndMove(ant.EggId, ant.DigX);
            _nurseryDirty = true;
            ant.LastBlock = ant.EggId;
            ant.State = AntState.Tending;
            ant.EggId = 0;
            ant.Interacting = false;
            ant.Cooldown = NurseryPause(ant);
        }

        // ---------------------------------------------------------------- sala de nutrientes (cultivo)

        /// <summary>Canteiros que o papel cobre: blocos (B) do design vezes as células de um B no protótipo.</summary>
        int GardenCapacity(Ant ant) => Tree.GardenBlocks(ant.Role) * Mathf.Max(1, _settings.CellsPerGardenBlock);

        /// <summary>
        /// Ritmo dos canteiros que brotam sem ninguém em interação: a parte que cabe na cobertura de quem está na sala
        /// avança no ritmo normal e o resto fica parado; sem ninguém na sala, nada brota.
        /// </summary>
        float GardenCureRate()
        {
            int total = _garden.Blocks;
            if (total == 0 || _garden.CapacityInside <= 0)
                return 0f;
            return Mathf.Min(1f, _garden.CapacityInside / (float)total);
        }

        /// <summary>O ritmo da jardineira vale só para o canteiro que ela toca.</summary>
        void ApplyGardenBoosts(float deltaTime)
        {
            ConfigureBeds();
            foreach (Ant ant in _ants)
            {
                if (ant.State != AntState.Gardening || !ant.Interacting || ant.EggId == 0)
                    continue;
                float rate = Tree.GardenRate(ant.Role) * (ant.Role == AntRole.Gardener ? 1f / Effects.GardenerBedTime : 1f);
                if (rate > 1f)
                    GrownNutrients += _grid.ShaveBedGrowth(ant.TargetX, ant.TargetY, deltaTime * (rate - 1f) * RoomRate(ant.TargetX, ant.TargetY));
            }
        }

        /// <summary>Canteiro brotando que outra formiga ainda não escolheu (e não foi o último cuidado por esta): canteiros variados.</summary>
        bool PickGardenTarget(Ant ant, out int x, out int y)
        {
            int count = _grid.BedCount;
            x = y = 0;
            for (int pass = 0; pass < 3; pass++)
            {
                int seen = 0;
                for (int k = 0; k < count; k++)
                {
                    if (!_grid.TryGetBed(k, out int bx, out int by))
                        break;
                    if (_grid.GetBedStage(bx, by) != BedStage.Growing)
                        continue;
                    int key = _grid.ToIndex(bx, by) + 1;
                    if (pass < 2 && _gardenTargets.Contains(key) || pass < 1 && key == ant.LastBlock)
                        continue;
                    if (_rng.Next(++seen) == 0)
                    {
                        x = bx;
                        y = by;
                    }
                }
                if (seen > 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Cuidando da sala: escolhe um canteiro que brota (variando), vai até ele e mexe nele por um instante (o trabalho
        /// visível), depois passa a outro. Sem canteiro brotando, ou com formigas demais para a região, sai e volta a
        /// procurar outra tarefa.
        /// </summary>
        void UpdateGardening(Ant ant)
        {
            if (_garden.Blocks == 0 || IsSurplus(ant, _garden) || RoleWorkWaiting(ant) || _curingField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                Leave(ant, ref _garden);
                return;
            }

            // Terminou de mexer no canteiro (ou ele brotou, ou se desfez): passa a outro.
            if (ant.EggId != 0 && (ant.Interacting || _grid.GetBedStage(ant.TargetX, ant.TargetY) != BedStage.Growing))
            {
                if (ant.Interacting)
                    ant.LastBlock = ant.EggId;
                ant.EggId = 0;
                ant.Interacting = false;
            }
            if (ant.EggId == 0)
            {
                // Canteiro esperando planta ou água guardada num depósito: quem está na sala vai buscá-la antes de passar
                // a outro canteiro (pedido do desenvolvedor em 2026-10-21). Ainda em Gardening, a seção Jardim continua dela.
                if (GardenSupplyOpen)
                {
                    Unjoin(ant, ref _garden);
                    if (TryStartGardenSupply(ant))
                        return;
                    Join(ant, ref _garden);
                }
                if (!PickGardenTarget(ant, out int px, out int py))
                {
                    Leave(ant, ref _garden);
                    return;
                }
                ant.TargetX = px;
                ant.TargetY = py;
                ant.EggId = _grid.ToIndex(px, py) + 1;
                _gardenTargets.Add(ant.EggId);
            }

            var cell = new Vector2Int(ant.TargetX, ant.TargetY);
            if (!NearCell(ant, cell))
            {
                WalkToCell(ant, cell, _curingField);
                return;
            }

            // Ao lado do canteiro: cuida dele por um instante (só ele recebe o ritmo da especialista).
            ant.Interacting = true;
            if (cell.x != ant.X)
                ant.FacingX = cell.x > ant.X ? 1 : -1;
            ant.Cooldown = CarePause(ant);
        }
    }
}
