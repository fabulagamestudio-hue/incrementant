using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>Pedido do jogador na Escola (REQ-112): trocar <see cref="Count"/> formigas de <see cref="From"/> para <see cref="To"/>.</summary>
    public struct SchoolOrder
    {
        public AntRole From;
        public AntRole To;
        /// <summary>Quantas ainda faltam trocar, contando as alunas já chamadas para o pedido.</summary>
        public int Count;
    }

    /// <summary>
    /// Escola (REQ-112, documento 50): troca a classe das formigas sem reembolso. O jogador pede "N formigas de A → B"; a
    /// colônia chama as formigas de A (primeiro as que não fazem o trabalho da classe, depois as que fazem) enquanto há vaga
    /// na sala. A aluna vai à Escola, anda por ela e não trabalha; cada aluna é um bloco de cuidado, como a cria no berçário:
    /// a aula só avança com quem cuida dentro da sala (a cuidadora e, mais devagar, a comum), e a aluna tocada anda no ritmo
    /// de quem a toca. Com a aula completa, a formiga sai com a classe nova.
    /// </summary>
    public sealed partial class AntColony
    {
        readonly List<SchoolOrder> _schoolOrders = new List<SchoolOrder>();
        RegionLoad _school;
        // Alunas que alguma formiga já escolheu neste passo: as outras escolhem alunas diferentes.
        readonly HashSet<int> _schoolTargets = new HashSet<int>();
        readonly List<BlockBoost> _schoolBoosts = new List<BlockBoost>();
        // Células da Escola alcançáveis (origens do campo e lugares por onde a aluna anda) e o campo até elas.
        readonly List<int> _schoolCells = new List<int>();
        FlowField _schoolField;
        int _schoolCellCount;
        int _nextSchoolId;

        /// <summary>Pedidos da Escola, na ordem em que são atendidos.</summary>
        public IReadOnlyList<SchoolOrder> SchoolOrders => _schoolOrders;

        /// <summary>
        /// Vagas de aluna: o menor entre a conta da área (<see cref="SchoolAreaSlots"/>) e as vagas das carteiras prontas
        /// (<see cref="Desk.Capacity"/> por carteira; REQ-196 etapa 2, a carteira é obrigatória).
        /// </summary>
        public int SchoolSlots => Mathf.Min(SchoolAreaSlots, BuiltDesks * Desk.Capacity);

        /// <summary>
        /// Vagas de aluna pela área: células vazias e alcançáveis da Escola divididas por <see cref="ColonySettings.CellsPerSchoolSlot"/>,
        /// menos 2 células por etapa da Turma maior (ETM).
        /// </summary>
        public int SchoolAreaSlots => _schoolCellCount / Mathf.Max(1, _settings.CellsPerSchoolSlot - Effects.SchoolSlotCellsCut);

        /// <summary>Segundos de uma troca com cobertura: <see cref="ColonySettings.SchoolSeconds"/>, menos com o Cheiro forte (EQT).</summary>
        public float SchoolSeconds => InstantProduction
            ? _settings.SchoolSeconds * Menu.GameDifficultyScales.InstantTime // Aprendiz: forma no passo seguinte
            : Mathf.Max(0.1f, _settings.SchoolSeconds * Effects.SchoolTime * WorkshopTimeScale); // Fácil: 50% mais rápido

        /// <summary>Alunas que a formiga cobre na Escola: as crias do berçário (<see cref="CareCapacity"/>) e, na cuidadora, +1 por etapa da Mestra (EMS).</summary>
        public int TeachCapacity(AntRole role) => CareCapacity(role) + (role == AntRole.Nurse ? Effects.TeacherCapacityBonus : 0);

        /// <summary>Alunas chamadas (a caminho ou já na Escola).</summary>
        public int SchoolStudents
        {
            get
            {
                int count = 0;
                foreach (Ant ant in _ants)
                    count += ant.SchoolTarget >= 0 ? 1 : 0;
                return count;
            }
        }

        /// <summary>Formigas do papel contando a aluna como a classe de destino dela (o automático da rainha usa esta conta).</summary>
        int PlannedCountOf(AntRole role)
        {
            int count = 0;
            foreach (Ant ant in _ants)
                count += (ant.SchoolTarget >= 0 ? ant.SchoolTarget == (int)role : ant.Role == role) ? 1 : 0;
            return count;
        }

        /// <summary>Alunas dentro da Escola agora (os blocos de cuidado da sala).</summary>
        public int SchoolBlocks => _school.Blocks;

        /// <summary>Quem cuida da Escola neste passo (cuidadoras e comuns).</summary>
        public int SchoolTenders => _school.Specialists + _school.Commons;

        // ---------------------------------------------------------------- pedidos

        /// <summary>
        /// Pede a troca de <paramref name="count"/> formigas de <paramref name="from"/> para <paramref name="to"/>. A classe de
        /// destino precisa estar liberada e diferente da de origem; a quantidade é limitada às formigas de origem que ainda não
        /// estão em outro pedido. Um pedido com o mesmo par soma ao que já existe. Devolve quantas entraram.
        /// </summary>
        public int AddSchoolOrder(AntRole from, AntRole to, int count)
        {
            if (from == to || count <= 0 || !Tree.IsRoleUnlocked(to))
                return 0;
            int added = Mathf.Min(count, SchoolFreeOf(from));
            if (added <= 0)
                return 0;
            for (int i = 0; i < _schoolOrders.Count; i++)
            {
                SchoolOrder order = _schoolOrders[i];
                if (order.From != from || order.To != to)
                    continue;
                order.Count += added;
                _schoolOrders[i] = order;
                return added;
            }
            _schoolOrders.Add(new SchoolOrder { From = from, To = to, Count = added });
            return added;
        }

        /// <summary>
        /// Muda a quantidade do pedido <paramref name="index"/> (0 cancela). Diminuindo, as alunas que sobram voltam ao trabalho
        /// com a classe antiga, primeiro as que ainda não começaram, e perdem o progresso (documento 50, decisão 5).
        /// </summary>
        public void SetSchoolOrderCount(int index, int count)
        {
            if (index < 0 || index >= _schoolOrders.Count)
                return;
            SchoolOrder order = _schoolOrders[index];
            count = Mathf.Max(0, count);
            if (count >= order.Count)
                return;
            int enrolled = EnrolledFor(order.From, order.To);
            for (int extra = enrolled - count; extra > 0; extra--)
            {
                Ant leaving = LeastAdvancedStudent(order.From, order.To);
                if (leaving == null)
                    break;
                Dismiss(leaving);
            }
            if (count == 0)
            {
                _schoolOrders.RemoveAt(index);
                return;
            }
            order.Count = count;
            _schoolOrders[index] = order;
        }

        /// <summary>Cancela o pedido <paramref name="index"/>: as alunas dele voltam com a classe antiga.</summary>
        public void CancelSchoolOrder(int index) => SetSchoolOrderCount(index, 0);

        /// <summary>Formigas de <paramref name="from"/> que ainda não estão em nenhum pedido (o máximo que um pedido novo aceita).</summary>
        public int SchoolFreeOf(AntRole from)
        {
            int free = CountOf(from);
            foreach (SchoolOrder order in _schoolOrders)
                free -= order.From == from ? order.Count : 0;
            return Mathf.Max(0, free);
        }

        /// <summary>Progresso médio (0 a 1) das alunas chamadas para o par; 0 sem alunas.</summary>
        public float SchoolProgressFor(AntRole from, AntRole to)
        {
            float sum = 0f;
            int count = 0;
            foreach (Ant ant in _ants)
            {
                if (ant.SchoolTarget != (int)to || ant.Role != from)
                    continue;
                sum += ant.SchoolProgress;
                count++;
            }
            return count > 0 ? sum / count : 0f;
        }

        /// <summary>Alunas chamadas para o par (a caminho ou na Escola).</summary>
        public int EnrolledFor(AntRole from, AntRole to)
        {
            int count = 0;
            foreach (Ant ant in _ants)
                count += ant.SchoolTarget == (int)to && ant.Role == from ? 1 : 0;
            return count;
        }

        Ant LeastAdvancedStudent(AntRole from, AntRole to)
        {
            Ant best = null;
            foreach (Ant ant in _ants)
            {
                if (ant.SchoolTarget != (int)to || ant.Role != from)
                    continue;
                if (best == null || ant.SchoolProgress < best.SchoolProgress)
                    best = ant;
            }
            return best;
        }

        /// <summary>
        /// A aluna volta ao trabalho com a classe antiga e perde o progresso; com a Memória (EME), ela o guarda para a próxima
        /// vez que for chamada para a mesma classe.
        /// </summary>
        void Dismiss(Ant ant)
        {
            if (Effects.SchoolMemory && ant.SchoolProgress > 0f)
            {
                ant.SchoolMemoryTarget = ant.SchoolTarget;
                ant.SchoolMemory = ant.SchoolProgress;
            }
            ant.SchoolTarget = -1;
            ant.SchoolProgress = 0f;
            ant.SchoolId = 0;
            ant.DeskMouth = 0;
            if (ant.State == AntState.Studying)
            {
                ant.State = AntState.Idle;
                ant.Interacting = false;
                ant.DirectTo = 0;
            }
        }

        // ---------------------------------------------------------------- chamada das alunas

        /// <summary>
        /// Com vaga na Escola, chama a próxima formiga do pedido da frente da fila: primeiro as que não fazem o trabalho da
        /// classe (ociosas ou emprestadas à comum), depois as que fazem; no empate, a mais perto da Escola. Pedido sem formiga
        /// de origem que possa atendê-lo encolhe até as que existem.
        /// </summary>
        void AssignStudents()
        {
            if (_schoolOrders.Count == 0)
                return;
            int free = SchoolSlots - SchoolStudents;
            for (int i = 0; i < _schoolOrders.Count; i++)
            {
                SchoolOrder order = _schoolOrders[i];
                int enrolled = EnrolledFor(order.From, order.To);
                // A formiga do pedido pode ter morrido: o pedido não passa das que existem.
                int available = enrolled + CountUnenrolled(order.From);
                if (order.Count > available)
                {
                    order.Count = available;
                    if (order.Count <= 0)
                    {
                        _schoolOrders.RemoveAt(i--);
                        continue;
                    }
                    _schoolOrders[i] = order;
                }
                while (free > 0 && enrolled < order.Count)
                {
                    Ant pick = PickStudent(order.From, order.To);
                    if (pick == null)
                        break;
                    pick.SchoolTarget = (int)order.To;
                    pick.SchoolProgress = 0f;
                    if (pick.SchoolMemoryTarget == (int)order.To)
                    {
                        // Memória (EME): volta com o que já tinha aprendido para esta classe.
                        pick.SchoolProgress = pick.SchoolMemory;
                        pick.SchoolMemoryTarget = -1;
                        pick.SchoolMemory = 0f;
                    }
                    pick.SchoolId = ++_nextSchoolId;
                    enrolled++;
                    free--;
                }
                if (free <= 0)
                    return;
            }
        }

        int CountUnenrolled(AntRole role)
        {
            int count = 0;
            foreach (Ant ant in _ants)
                count += ant.Role == role && ant.SchoolTarget < 0 ? 1 : 0;
            return count;
        }

        Ant PickStudent(AntRole from, AntRole to)
        {
            Ant best = null;
            int bestTier = int.MaxValue, bestDistance = int.MaxValue;
            bool bestMemory = false;
            foreach (Ant ant in _ants)
            {
                if (ant.Role != from || ant.SchoolTarget >= 0 || ant.Buried)
                    continue;
                int distance = _schoolField != null ? _schoolField.Get(ant.X, ant.Y) : FlowField.Unreachable;
                if (distance == FlowField.Unreachable)
                    continue;
                // Fora da função: sem trabalho nenhum ou fazendo o da comum (a segunda função também é trabalho da comum).
                bool offRole = ant.State == AntState.Idle && ant.CarriedCount == 0 && ant.Errand == AntErrand.None || ant.ActingAsWorker;
                int tier = offRole ? 0 : 1;
                // No mesmo grupo, a que guardou progresso para esta classe (Memória) vem antes da mais perto.
                bool memory = ant.SchoolMemoryTarget == (int)to;
                if (tier < bestTier || tier == bestTier && (memory && !bestMemory || memory == bestMemory && distance < bestDistance))
                {
                    best = ant;
                    bestTier = tier;
                    bestDistance = distance;
                    bestMemory = memory;
                }
            }
            return best;
        }

        /// <summary>
        /// A aluna chamada larga o cuidado na hora (cuidado não tem o que terminar); os outros trabalhos ela termina, e na
        /// próxima vez que ficar ociosa vai à Escola (<see cref="TryGoToSchool"/>). Devolve true se o passo foi gasto nisso.
        /// </summary>
        bool LeaveCareForSchool(Ant ant)
        {
            if (ant.SchoolTarget < 0)
                return false;
            switch (ant.State)
            {
                case AntState.Tending: Leave(ant, ref _nursery); return true;
                case AntState.Gardening: Leave(ant, ref _garden); return true;
                case AntState.TendingLeaves: Leave(ant, ref _leafCare); return true;
                case AntState.TendingCorpse: LeaveCorpseCare(ant, hold: true); return true;
                case AntState.Teaching: Leave(ant, ref _school); return true;
                case AntState.TendingDew: LeaveDewCare(ant); return true;
                case AntState.TendingAphid: LeaveAphid(ant); return true;
                default: return false;
            }
        }

        /// <summary>Ociosa e chamada para a Escola (de mãos vazias): vira aluna e vai até a sala.</summary>
        bool TryGoToSchool(Ant ant)
        {
            if (ant.SchoolTarget < 0 || ant.CarriedCount > 0)
                return false;
            ant.State = AntState.Studying;
            ant.ActingAsWorker = false;
            ant.SecondFunction = -1;
            ant.Errand = AntErrand.None;
            ant.ClearSeek();
            ant.Interacting = false;
            ant.DirectTo = 0;
            UpdateStudying(ant);
            return true;
        }

        // ---------------------------------------------------------------- aluna

        bool InSchool(Ant ant) => _grid.IsSchoolRoom(ant.X, ant.Y);

        /// <summary>
        /// A aluna desce o campo até a Escola e, dentro dela, vai à carteira dela (sem carteira livre, anda de um ponto a outro da
        /// sala, sem trabalhar) até alguém cuidar dela; quem cuida a segura parada pelo tempo do cuidado (<see cref="Ant.Cooldown"/>).
        /// </summary>
        void UpdateStudying(Ant ant)
        {
            if (ant.SchoolTarget < 0)
            {
                ant.State = AntState.Idle;
                Hold(ant);
                return;
            }
            if (_schoolCells.Count == 0 || _schoolField == null)
            {
                // Escola apagada ou inalcançável: espera chamada, sem trabalhar.
                _idleStroll = true;
                WanderHome(ant);
                _idleStroll = false;
                return;
            }
            int d = _schoolField.Get(ant.X, ant.Y);
            if (!InSchool(ant))
            {
                ant.DirectTo = 0;
                if (d != FlowField.Unreachable && d > 0 && StepDownhill(ant, _schoolField))
                    return;
                WanderHome(ant);
                return;
            }
            // Dentro da sala: fica na carteira (REQ-196 etapa 2). Sem carteira livre (aluna de save antigo), escolhe um ponto
            // da Escola e anda até ele, devagar, como quem espera.
            if (TrySitAtDesk(ant))
                return;
            int target = ant.DirectTo - 1;
            if (target < 0 || target >= _grid.Width * _grid.Height || !_grid.IsSchoolRoom(target % _grid.Width, target / _grid.Width) ||
                Mathf.Abs(ant.X - target % _grid.Width) <= 1 && Mathf.Abs(ant.Y - target / _grid.Width) <= 1)
            {
                int cell = _schoolCells[_rng.Next(_schoolCells.Count)];
                ant.DirectTo = cell + 1;
                ant.Cooldown = 0.5f + (float)_rng.NextDouble();
                return;
            }
            _idleStroll = true;
            if (!StepTowardsCell(ant, target % _grid.Width, target / _grid.Width, keepQueenRoom: false))
            {
                ant.DirectTo = 0;
                Wander(ant, _schoolField);
            }
            _idleStroll = false;
        }

        // ---------------------------------------------------------------- quem cuida

        /// <summary>Aluna dentro da Escola que outra formiga ainda não escolheu neste passo (e não foi a última que esta cuidou).</summary>
        bool PickStudentTarget(Ant teacher, out Ant target)
        {
            target = null;
            for (int pass = 0; pass < 3; pass++)
            {
                int seen = 0;
                foreach (Ant ant in _ants)
                {
                    if (ant.State != AntState.Studying || ant.SchoolId == 0 || !InSchool(ant))
                        continue;
                    if (pass < 2 && _schoolTargets.Contains(ant.SchoolId) || pass == 0 && ant.SchoolId == teacher.LastBlock)
                        continue;
                    if (_rng.Next(++seen) == 0)
                        target = ant;
                }
                if (seen > 0)
                    return true;
            }
            return false;
        }

        Ant StudentById(int id)
        {
            if (id == 0)
                return null;
            foreach (Ant ant in _ants)
            {
                if (ant.SchoolId == id && ant.State == AntState.Studying)
                    return ant;
            }
            return null;
        }

        /// <summary>
        /// Cuidando da Escola: escolhe uma aluna (variando), vai até ela e a limpa, parada ao lado dela pelo tempo do cuidado
        /// (o mesmo do berçário). Sem aluna, ou com formigas demais para a sala, sai e volta a procurar outra tarefa.
        /// </summary>
        void UpdateTeaching(Ant ant)
        {
            if (_school.Blocks == 0 || _schoolField == null || IsSurplus(ant, _school) || RoleWorkWaiting(ant) ||
                _schoolField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                Leave(ant, ref _school);
                return;
            }
            // Terminou o cuidado da aluna anterior: passa para outra.
            if (ant.Interacting)
            {
                ant.LastBlock = ant.EggId;
                ant.EggId = 0;
                ant.Interacting = false;
            }
            Ant student = StudentById(ant.EggId);
            if (student == null || !InSchool(student))
            {
                if (!PickStudentTarget(ant, out student))
                {
                    Leave(ant, ref _school);
                    return;
                }
                ant.EggId = student.SchoolId;
                _schoolTargets.Add(student.SchoolId);
            }
            var cell = new Vector2Int(student.X, student.Y);
            if (!NearCell(ant, cell))
            {
                WalkToCell(ant, cell, _schoolField);
                return;
            }
            // Ao lado da aluna: as duas ficam paradas pelo tempo do cuidado.
            float pause = NurseryPause(ant);
            ant.Interacting = true;
            ant.Cooldown = pause;
            student.Cooldown = Mathf.Max(student.Cooldown, pause);
            ant.FacingX = student.X >= ant.X ? 1 : -1;
        }

        // ---------------------------------------------------------------- aula

        /// <summary>
        /// Avança a aula das alunas dentro da Escola: a tocada por quem cuida, no ritmo dela (<see cref="CareRate"/>); as demais,
        /// no ritmo normal enquanto houver cobertura (<see cref="RegionLoad.CapacityInside"/>); sem ninguém cuidando, nada avança.
        /// A sala incompleta corta o ritmo (REQ-110). Com a aula completa, a formiga troca de classe.
        /// </summary>
        void AdvanceSchool(float deltaTime)
        {
            AssignStudents();
            if (_school.Blocks == 0)
                return;
            int left = _school.CapacityInside;
            float seconds = SchoolSeconds;
            // As tocadas primeiro (ocupam a cobertura), como no berçário.
            foreach (BlockBoost boost in _schoolBoosts)
            {
                Ant student = StudentById(boost.Id);
                if (student == null || !InSchool(student))
                    continue;
                student.SchoolProgress += deltaTime * boost.Rate * RoomRate(student.X, student.Y) / seconds;
                student.SchoolBoosted = true;
                left--;
            }
            for (int i = _ants.Count - 1; i >= 0; i--)
            {
                Ant student = _ants[i];
                if (student.State != AntState.Studying || !InSchool(student))
                    continue;
                if (student.SchoolBoosted)
                    student.SchoolBoosted = false;
                else if (left-- > 0 || InstantProduction) // Aprendiz: sem esperar a cobertura da sala
                    student.SchoolProgress += deltaTime * RoomRate(student.X, student.Y) / seconds;
                if (student.SchoolProgress >= 1f)
                    Graduate(student);
            }
        }

        /// <summary>A aula terminou: a formiga sai com a classe nova, com a vida na mesma proporção, e o pedido diminui.</summary>
        void Graduate(Ant ant)
        {
            var from = ant.Role;
            var to = (AntRole)ant.SchoolTarget;
            float ratio = MaxHealthOf(to) / Mathf.Max(0.01f, MaxHealthOf(from));
            ant.Wounds *= ratio;
            _roleCensus[(int)from]--;
            _roleCensus[(int)to]++;
            ant.Role = to;
            ant.SchoolTarget = -1;
            ant.SchoolProgress = 0f;
            ant.SchoolId = 0;
            ant.SchoolMemoryTarget = -1;
            ant.SchoolMemory = 0f;
            ant.DeskMouth = 0;
            ant.State = AntState.Idle;
            ant.Interacting = false;
            ant.DirectTo = 0;
            for (int i = 0; i < _schoolOrders.Count; i++)
            {
                SchoolOrder order = _schoolOrders[i];
                if (order.From != from || order.To != to)
                    continue;
                order.Count--;
                if (order.Count <= 0)
                    _schoolOrders.RemoveAt(i);
                else
                    _schoolOrders[i] = order;
                break;
            }
            EmitFx(FxId.Hatch, ant.X, ant.Y);
            Emit(SfxId.AntBorn, ant.X, ant.Y);
        }

        // ---------------------------------------------------------------- contagem e campo

        /// <summary>Alunas dentro da Escola no começo do passo (os blocos de cuidado da sala).</summary>
        int CountStudentsInSchool()
        {
            if (_grid.SchoolRoomCount == 0)
                return 0;
            int count = 0;
            foreach (Ant ant in _ants)
                count += ant.State == AntState.Studying && InSchool(ant) ? 1 : 0;
            return count;
        }

        /// <summary>Quem cuida da Escola entra na contagem da região (chamado por <see cref="CountCare"/>).</summary>
        void CountTeaching(Ant ant)
        {
            if (ant.TaskRole == AntRole.Worker)
            {
                _school.Commons++;
                _commonTenders++;
            }
            else
            {
                _school.Specialists++;
            }
            if (InSchool(ant))
                _school.CapacityInside += TeachCapacity(ant.Role);
            if (ant.EggId != 0)
            {
                _schoolTargets.Add(ant.EggId);
                if (ant.Interacting)
                    _schoolBoosts.Add(new BlockBoost { Id = ant.EggId, Rate = CareRate(ant.Role) });
            }
        }

        /// <summary>
        /// Células da Escola alcançáveis pelo formigueiro (as vagas de aluna contam as vazias) e o campo até elas. Refeito na
        /// rodada de campos, depois do campo de casa (que refaz a região alcançável).
        /// </summary>
        void BuildSchoolField()
        {
            _schoolCells.Clear();
            _schoolCellCount = 0;
            if (_grid.SchoolRoomCount == 0)
            {
                _schoolField?.Invalidate();
                return;
            }
            RectInt area = _grid.Active;
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if (_grid.GetChunkSchoolRoomCount(cx, cy) == 0)
                    continue;
                int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift);
                int x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift);
                int y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    if (!_grid.IsSchoolRoom(x, y) || _colonyField.Get(x, y) == FlowField.Unreachable)
                        continue;
                    _schoolCellCount++;
                    if (_walkability.IsWalkable(x, y))
                        _schoolCells.Add(_grid.ToIndex(x, y));
                }
            }
            if (_schoolCells.Count == 0)
            {
                _schoolField?.Invalidate();
                return;
            }
            _schoolField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            UpdateField(_schoolField, _schoolCells);
        }

        bool SchoolReachable(Ant ant) =>
            _schoolField != null && _schoolCells.Count > 0 && _schoolField.Get(ant.X, ant.Y) != FlowField.Unreachable;

        // ---------------------------------------------------------------- save

        /// <summary>Aluna de um save (versão 33): índice em <see cref="Ants"/>, classe de destino e progresso.</summary>
        public struct SchoolStudentRecord
        {
            public int Ant;
            public byte To;
            public float Progress;
        }

        /// <summary>Exporta as alunas (índice em <see cref="Ants"/>) para o save.</summary>
        public void ExportSchoolStudents(List<SchoolStudentRecord> students)
        {
            students.Clear();
            for (int i = 0; i < _ants.Count; i++)
            {
                Ant ant = _ants[i];
                if (ant.SchoolTarget >= 0)
                    students.Add(new SchoolStudentRecord { Ant = i, To = (byte)ant.SchoolTarget, Progress = ant.SchoolProgress });
            }
        }

        /// <summary>Exporta o progresso guardado pela Memória (EME) para o save (versão 34), no mesmo formato das alunas.</summary>
        public void ExportSchoolMemories(List<SchoolStudentRecord> memories)
        {
            memories.Clear();
            for (int i = 0; i < _ants.Count; i++)
            {
                Ant ant = _ants[i];
                if (ant.SchoolMemoryTarget >= 0)
                    memories.Add(new SchoolStudentRecord { Ant = i, To = (byte)ant.SchoolMemoryTarget, Progress = ant.SchoolMemory });
            }
        }

        /// <summary>
        /// Restaura os pedidos e as alunas de um save (depois de <see cref="RestoreState"/>). A aluna volta ociosa e, de mãos
        /// vazias, vai de novo à Escola com o progresso que tinha.
        /// </summary>
        public void RestoreSchool(IEnumerable<SchoolOrder> orders, IEnumerable<SchoolStudentRecord> students,
                                  IEnumerable<SchoolStudentRecord> memories = null)
        {
            _schoolOrders.Clear();
            foreach (SchoolOrder order in orders)
            {
                if (order.Count > 0 && order.From != order.To)
                    _schoolOrders.Add(order);
            }
            foreach (SchoolStudentRecord record in students)
            {
                if (record.Ant < 0 || record.Ant >= _ants.Count)
                    continue;
                Ant ant = _ants[record.Ant];
                ant.SchoolTarget = record.To;
                ant.SchoolProgress = Mathf.Clamp01(record.Progress);
                ant.SchoolId = ++_nextSchoolId;
            }
            if (memories == null)
                return;
            foreach (SchoolStudentRecord record in memories)
            {
                if (record.Ant < 0 || record.Ant >= _ants.Count)
                    continue;
                Ant ant = _ants[record.Ant];
                ant.SchoolMemoryTarget = record.To;
                ant.SchoolMemory = Mathf.Clamp01(record.Progress);
            }
        }
    }
}
