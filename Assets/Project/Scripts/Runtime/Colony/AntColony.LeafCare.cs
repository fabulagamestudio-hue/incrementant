using System.Collections.Generic;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Cuidado da sala de folhas em nutrientes (pedido do desenvolvedor em 2026-10-26): a folha guardada nela só vira nutriente
    /// com formiga trabalhando na sala, como a cria no berçário e o canteiro na sala de nutrientes. A lixeira é a especialista;
    /// a comum cuida enquanto não há lixeira (ou para completar). Cada formiga dentro da sala cobre <see cref="LeafCareCapacity"/>
    /// folhas; a folha que a lixeira toca anda no ritmo dela (<see cref="LeafCareRate"/>).
    /// </summary>
    public sealed partial class AntColony
    {
        RegionLoad _leafCare;
        // Folhas que alguma formiga já escolheu neste passo: as outras escolhem folhas diferentes.
        readonly HashSet<int> _leafCareTargets = new HashSet<int>();
        // Campo até as folhas que se convertem (de onde se cuida delas), refeito com os campos das áreas de resíduos.
        readonly List<int> _leafCareSources = new List<int>();
        FlowField _leafCareField;
        // Folhas que se convertem agora (recontadas a cada passo) e as que o campo viu na última rodada: quando diferem, o
        // campo é refeito (a folha que chega ou vira nutriente não muda a estrutura, então nada mais pediria a rodada).
        int _leafCareBlocks;
        int _leafCareFieldCount;

        /// <summary>Folhas na sala de folhas em nutrientes esperando virar nutriente (recontadas com os campos das áreas).</summary>
        public int LeavesConverting => _leafCareBlocks;

        /// <summary>Reconta as folhas que se convertem (pela lista de resíduos acompanhados) e pede o campo novo se mudou.</summary>
        void CountConvertingLeaves()
        {
            int count = 0, w = _grid.Width;
            foreach (int cell in _wasteCells)
                count += IsConvertingLeaf(cell % w, cell / w) ? 1 : 0;
            _leafCareBlocks = count;
            if (count != _leafCareFieldCount)
                _raidDirty = true;
        }

        // Formigas buscando planta no depósito de alimentos para a sala (StoreUse.LeafRoomPlant), recontadas a cada Tick.
        int _leafRoomTakers;

        /// <summary>Vagas da sala de folhas que ainda pedem planta (sem contar as que já têm formiga a caminho).</summary>
        int LeafRoomWanted => LeafRoomSpots - _wasteCarriers[LeafNutrientMode] - _leafRoomTakers;

        /// <summary>Preenchimento da sala de folhas (0 a 1): folhas que se convertem e as a caminho sobre as vagas da sala.</summary>
        float LeafRoomFill
        {
            get
            {
                int capacity = _leafCareBlocks + _wasteSpots[LeafNutrientMode];
                if (capacity <= 0)
                    return 1f;
                return Mathf.Clamp01((_leafCareBlocks + _wasteCarriers[LeafNutrientMode] + _leafRoomTakers) / (float)capacity);
            }
        }

        /// <summary>Preenchimento dos canteiros (0 a 1): canteiros com planta (ou com a planta a caminho) sobre os da sala.</summary>
        float BedFill => _activeBeds <= 0 ? 1f : Mathf.Clamp01(1f - Mathf.Max(0, _bedsAwaitingPlant - _gardenPlants) / (float)_activeBeds);

        /// <summary>
        /// A próxima planta vai à sala de folhas em nutrientes, não aos canteiros (pedido do desenvolvedor em 2026-10-26): os dois
        /// recebem de forma igual, para ficarem com o mesmo preenchimento; vai à sala quando ela está menos cheia ou quando os
        /// canteiros não pedem planta. No empate, os canteiros.
        /// </summary>
        bool PlantGoesToLeafRoom =>
            LeafRoomWanted > 0 && (_bedsAwaitingPlant - _gardenPlants <= 0 || LeafRoomFill < BedFill);

        /// <summary>
        /// Com depósito de alimentos, quem cuida da sala de folhas (lixeira, comum) e a carregadora buscam nele a planta da
        /// sala quando ela é a vez dela (<see cref="PlantGoesToLeafRoom"/>).
        /// </summary>
        bool TryStartLeafRoomSupply(Ant ant)
        {
            const int food = (int)StorageKind.Food;
            if (!FoodDepot || !PlantGoesToLeafRoom || !AntRoles.TendsLeaves(ant.TaskRole) && ant.TaskRole != AntRole.Carrier ||
                !SectionAllows(WorkSection.LeafRoom, ant) || _storeStock[food] - _storeOutgoing[food] <= 0 ||
                WasteDistance(LeafNutrientMode, ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            return TryStartTake(ant, StoreUse.LeafRoomPlant);
        }

        /// <summary>
        /// Folhas que o papel cobre na sala: a lixeira 6 (+1 por etapa da WCF, REQ-102), a comum 4 (como os canteiros da sala
        /// de nutrientes).
        /// </summary>
        public int LeafCareCapacity(AntRole role) =>
            role == AntRole.Midden ? 6 + Effects.MiddenLeafCareBonus : role == AntRole.Worker ? 4 : 0;

        /// <summary>Ritmo da folha que a formiga toca: a lixeira 4/3 da comum, +10% por nível da WRT (REQ-102).</summary>
        public float LeafCareRate(AntRole role) => role == AntRole.Midden ? 4f / 3f + Effects.MiddenCareRateBonus : 1f;

        /// <summary>A célula é da sala de folhas em nutrientes.</summary>
        bool IsLeafNutrientRoom(int x, int y) => _grid.IsWasteRoom(x, y) && _grid.GetWasteKind(x, y) == LeafNutrientMode;

        /// <summary>A folha guardada na célula está se convertendo em nutriente.</summary>
        bool IsConvertingLeaf(int x, int y) =>
            IsLeafNutrientRoom(x, y) && _grid.GetStored(x, y) == StoredItems.Of(CellMaterial.PlantLeaf);

        /// <summary>Junta as folhas que se convertem e as células de onde se cuida delas (chamado por <see cref="BuildWasteField"/>).</summary>
        void CollectLeafCare(int x, int y)
        {
            if (!IsConvertingLeaf(x, y))
                return;
            if (_walkability.IsWalkable(x, y))
                _leafCareSources.Add(_grid.ToIndex(x, y));
            else
                AddStandCells(x, y, _leafCareSources);
        }

        void BuildLeafCareField()
        {
            _leafCareFieldCount = _leafCareBlocks;
            if (_leafCareSources.Count == 0)
            {
                _leafCareField?.Invalidate();
                return;
            }
            _leafCareField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            UpdateField(_leafCareField, _leafCareSources);
            _leafCareSources.Clear();
        }

        bool LeafCareReachable(Ant ant) =>
            _leafCareField != null && _leafCareBlocks > 0 && _leafCareField.Get(ant.X, ant.Y) != FlowField.Unreachable;

        /// <summary>
        /// Ritmo das folhas sem ninguém em interação: a parte que cabe na cobertura de quem está na sala anda no ritmo normal e o
        /// resto fica parado; sem ninguém na sala, nenhuma folha vira nutriente.
        /// </summary>
        float LeafCureRate()
        {
            int total = _leafCare.Blocks;
            if (total == 0 || _leafCare.CapacityInside <= 0)
                return 0f;
            return Mathf.Min(1f, _leafCare.CapacityInside / (float)total);
        }

        /// <summary>Quanto a folha da célula anda neste passo: o ritmo de quem a toca, ou a parte coberta da sala.</summary>
        float LeafCareStep(int cell, float deltaTime)
        {
            float rate = LeafCureRate();
            if (_leafBoosts.TryGetValue(cell, out float touched))
                rate = Mathf.Max(rate, touched);
            return deltaTime * rate;
        }

        // Folhas em interação neste passo (célula → ritmo de quem a toca), recontadas a cada Tick em CountCare.
        readonly Dictionary<int, float> _leafBoosts = new Dictionary<int, float>();

        /// <summary>Conta a formiga que cuida da sala de folhas (chamado por <see cref="CountCare"/>).</summary>
        void CountLeafCare(Ant ant)
        {
            if (ant.TaskRole == AntRole.Worker)
            {
                _leafCare.Commons++;
                _commonTenders++;
            }
            else
            {
                _leafCare.Specialists++;
            }
            if (IsLeafNutrientRoom(ant.X, ant.Y))
                _leafCare.CapacityInside += LeafCareCapacity(ant.Role);
            if (ant.EggId == 0)
                return;
            _leafCareTargets.Add(ant.EggId);
            if (ant.Interacting)
            {
                int cell = ant.EggId - 1;
                float rate = LeafCareRate(ant.Role);
                _leafBoosts[cell] = _leafBoosts.TryGetValue(cell, out float other) ? Mathf.Max(other, rate) : rate;
            }
        }

        /// <summary>
        /// Folgas, em células (Chebyshev), da folha sorteada sobre a mais perto da formiga, e do alvo até ela quando o campo
        /// acaba: mantêm o cuidado na sala de folhas onde ela está (ou na mais perto).
        /// </summary>
        const int LeafPickReach = 12;

        static int CellDistance(Ant ant, int x, int y) => Mathf.Max(Mathf.Abs(ant.X - x), Mathf.Abs(ant.Y - y));

        /// <summary>
        /// Folha da sala que outra formiga ainda não escolheu (e não foi a última que esta tocou): folhas variadas, mas só
        /// entre as perto da formiga (até <see cref="LeafPickReach"/> além da mais perto). Com duas salas de folhas, o campo
        /// leva à folha mais perto de qualquer sala e o passo reto não atravessa a terra até a outra: sorteando no mapa
        /// inteiro, a formiga ia e voltava entre o fundo do campo e a parede, sem nunca chegar (save de 2026-12-04).
        /// </summary>
        bool PickLeafTarget(Ant ant, out int x, out int y)
        {
            x = y = 0;
            int w = _grid.Width;
            int nearest = int.MaxValue;
            foreach (int cell in _wasteCells)
            {
                int cx = cell % w, cy = cell / w;
                if (IsConvertingLeaf(cx, cy))
                    nearest = Mathf.Min(nearest, CellDistance(ant, cx, cy));
            }
            if (nearest == int.MaxValue)
                return false;
            int limit = nearest + LeafPickReach;
            for (int pass = 0; pass < 3; pass++)
            {
                int seen = 0;
                foreach (int cell in _wasteCells)
                {
                    int cx = cell % w, cy = cell / w;
                    if (!IsConvertingLeaf(cx, cy) || CellDistance(ant, cx, cy) > limit)
                        continue;
                    int key = cell + 1;
                    if (pass < 2 && _leafCareTargets.Contains(key) || pass < 1 && key == ant.LastBlock)
                        continue;
                    if (_rng.Next(++seen) == 0)
                    {
                        x = cx;
                        y = cy;
                    }
                }
                if (seen > 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Cuidando da sala de folhas: escolhe uma folha que se converte (variando), vai até ela e mexe nela por um instante,
        /// depois passa a outra. Sem folha, ou com formigas demais para a sala, sai e volta a procurar outra tarefa.
        /// </summary>
        void UpdateTendingLeaves(Ant ant)
        {
            if (_leafCare.Blocks == 0 || IsSurplus(ant, _leafCare) || RoleWorkWaiting(ant) || !LeafCareReachable(ant))
            {
                Leave(ant, ref _leafCare);
                return;
            }
            // No fundo do campo (ao lado de uma folha) com o alvo longe: o alvo é de outra sala, que o passo reto não alcança;
            // troca por uma folha desta sala.
            bool strandedTarget = ant.EggId != 0 && !ant.Interacting && _leafCareField.Get(ant.X, ant.Y) == 0 &&
                                  CellDistance(ant, ant.TargetX, ant.TargetY) > LeafPickReach;
            if (ant.EggId != 0 && (ant.Interacting || strandedTarget || !IsConvertingLeaf(ant.TargetX, ant.TargetY)))
            {
                if (ant.Interacting)
                    ant.LastBlock = ant.EggId;
                ant.EggId = 0;
                ant.Interacting = false;
            }
            if (ant.EggId == 0)
            {
                if (!PickLeafTarget(ant, out int px, out int py))
                {
                    Leave(ant, ref _leafCare);
                    return;
                }
                ant.TargetX = px;
                ant.TargetY = py;
                ant.EggId = _grid.ToIndex(px, py) + 1;
                _leafCareTargets.Add(ant.EggId);
            }
            var cell = new Vector2Int(ant.TargetX, ant.TargetY);
            if (!NearCell(ant, cell))
            {
                WalkToCell(ant, cell, _leafCareField);
                return;
            }
            ant.Interacting = true;
            if (cell.x != ant.X)
                ant.FacingX = cell.x > ant.X ? 1 : -1;
            ant.Cooldown = CarePause(ant);
        }
    }
}
