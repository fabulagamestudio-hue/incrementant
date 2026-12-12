using Fabula.Incrementant.Audio;
using System.Collections.Generic;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Cultivo da sala de nutrientes (pedido do desenvolvedor em 2026-10-18): a formiga monta um canteiro com terra fofa
    /// (o <see cref="CellMaterial.Spoil"/> que ela tirou ao cavar), outra põe o pedaço de planta nele e outra o rega com um
    /// bloco de água tirado do mapa. Regado, o canteiro brota no tempo de <see cref="ColonySettings.NutrientCureSeconds"/>
    /// (com formiga cuidando da sala) e põe um nutriente pronto em cada lado livre; a terra fica para o próximo ciclo.
    /// </summary>
    public sealed partial class AntColony
    {
        // Campos do cultivo: até os pontos onde cabe um canteiro novo, até os canteiros com planta esperando água e até
        // as células ao lado de água. Os canteiros com terra esperando planta usam _storeField; os que brotam, _curingField.
        readonly FlowField _bedSpotField;
        readonly FlowField _waterBedField;
        // Só os canteiros esperando planta (sem a folha da sala Gotas de Orvalho), montado com depósito de alimentos.
        readonly FlowField _bedPlantField;
        readonly FlowField _waterField;
        // Até a terra fofa solta de fora (a pilha do despejo), para quando não há terra cavada a caminho dos canteiros.
        readonly FlowField _soilPileField;
        int _builtSoilPileVersion = -1;
        readonly List<int> _bedSpotCells = new List<int>();
        readonly List<int> _waterBedSources = new List<int>();
        readonly List<int> _waterSources = new List<int>();
        readonly HashSet<int> _waterSeen = new HashSet<int>();
        int _bedsAwaitingPlant;
        int _bedsAwaitingWater;
        // Canteiros dentro da sala de nutrientes (os de fora, depois de apagada a pintura, não produzem).
        int _activeBeds;
        // Terra fofa que a sala já não quer (canteiro fora da sala, terra do teto que sobrou ao mudar a sala): as formigas a
        // cavam como qualquer marca e a terra segue para um canteiro, para o teto da sala Gotas de Orvalho ou para o despejo.
        readonly HashSet<int> _reclaimSoil = new HashSet<int>();
        // Marcas de escavação postas pela colônia em _reclaimSoil, para tirar as que deixarem de valer.
        readonly HashSet<int> _reclaimMarked = new HashSet<int>();
        readonly List<int> _reclaimDrop = new List<int>();
        int _soilCarriers;
        int _waterCarriers;
        int _builtWaterVersion = -1;
        // Origens do campo da água da última varredura e o tempo (de jogo) desde ela: a água que escorre só pede outra
        // varredura depois de ColonySettings.WaterFieldRefreshSeconds (ver WaterFieldStale).
        readonly List<int> _waterFieldSources = new List<int>();
        float _waterFieldAge;
        // Blocos de água e canteiros com planta que uma formiga reservou (Ant.SeekTarget) ao sair para buscá-los ou regá-los:
        // saem dos campos da água para as outras irem a outro. Recontados a cada Tick.
        readonly HashSet<int> _waterClaims = new HashSet<int>();
        long _waterClaimHash;
        long _builtWaterClaimHash;

        /// <summary>Canteiros só com terra, com lado livre e alcançáveis: cada um recebe um pedaço de planta.</summary>
        public int BedsAwaitingPlant => _bedsAwaitingPlant;

        /// <summary>Canteiros com planta, alcançáveis, esperando um bloco de água.</summary>
        public int BedsAwaitingWater => _bedsAwaitingWater;

        /// <summary>Células da sala de nutrientes onde ainda cabe um canteiro novo (vizinhas entre si contam todas).</summary>
        public int BedSpots => _bedSpotCells.Count;

        /// <summary>Nutrientes que já brotaram dos canteiros desde o começo do mapa (não vai para o save).</summary>
        public int GrownNutrients { get; private set; }

        /// <summary>Pixels de terra fofa que as formigas tiraram da pilha de fora para os canteiros (não vai para o save).</summary>
        public int SoilFromPile { get; private set; }

        /// <summary>Blocos de água que as formigas tiraram do mapa para regar (não vai para o save).</summary>
        public int WaterCollected { get; private set; }

        /// <summary>Distância mínima (Chebyshev) entre dois canteiros: assim os lados de um nunca são os de outro.</summary>
        const int BedSpacing = 3;

        /// <summary>Formigas levando terra ou água, recontadas a cada <see cref="Tick"/>.</summary>
        void CountCultivation(Ant ant)
        {
            // Terra da pilha de fora para o depósito de construção (CountStorage a conta) ou para a área de resíduos
            // (CountWasteDirtFetcher) não é de canteiro.
            bool soilTrip = ant.State == AntState.BringingSoil || ant.StoreTarget == StorageKind.None && !ant.WasteDirtJob &&
                            (ant.State == AntState.FetchingSoil || ant.State == AntState.GatheringSoil) ||
                            ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.Soil;
            if (soilTrip)
            {
                if (ant.DewJob)
                    _dewCarriers++;
                else
                    _soilCarriers++;
            }
            else if ((ant.State == AntState.FetchingWater || ant.State == AntState.CarryingWater) && ant.StoreTarget == StorageKind.None &&
                     !ant.StallWaterJob)
                _waterCarriers += ant.State == AntState.CarryingWater ? Mathf.Max(1, ant.WaterLoad) : 1;
        }

        void AdvanceBeds(float deltaTime)
        {
            ConfigureBeds();
            // Aprendiz: o canteiro regado brota no passo seguinte, mesmo sem jardineira na sala.
            float rate = InstantProduction ? InstantStep : GardenCureRate() / Effects.BedTime;
            GrownNutrients += _grid.AdvanceBedGrowth(deltaTime, rate, UnfinishedRoomRate);
        }

        /// <summary>Nutrientes que cada canteiro brota: ColonySettings + JNR, de 1 a 4.</summary>
        public int BedNutrientYield => Mathf.Clamp((_settings.BedNutrients + Effects.BedYieldBonus) * YieldScale, 1, 4);

        /// <summary>
        /// Rendimento do canteiro (pedido do desenvolvedor em 2026-10-26): <see cref="ColonySettings.BedNutrients"/> (2) mais a
        /// galeria JNR, até os 4 lados; e a chance de a planta ficar depois de brotar (JPL).
        /// </summary>
        void ConfigureBeds()
        {
            _grid.BedYield = BedNutrientYield;
            _grid.BedKeepPlantChance = Effects.BedKeepPlantChance;
            _grid.BedRandom = _rng;
        }

        // ---------------------------------------------------------------- campos

        /// <summary>
        /// Campos do cultivo: nutrientes prontos (busca para a rainha), canteiros por etapa (planta, água, cuidado) e pontos
        /// livres para canteiros novos. Conta os canteiros que esperam planta ou água e vê se algum nutriente chega à rainha.
        /// </summary>
        void BuildNutrientFields()
        {
            _sources.Clear();
            _buildSources.Clear();
            _curingSources.Clear();
            _waterBedSources.Clear();
            _bedSpotCells.Clear();
            _dewStoreSources.Clear();
            _bedsAwaitingPlant = 0;
            _bedsAwaitingWater = 0;
            _activeBeds = 0;
            bool waterClaimsChanged = _waterClaimHash != _builtWaterClaimHash;
            _builtWaterClaimHash = _waterClaimHash;
            _reclaimSoil.Clear();
            int bedPlants = 0;
            int w = _grid.Width;
            if (_grid.NutrientRoomCount > 0 || _grid.NutrientCount > 0)
            {
                RectInt area = _grid.Active;
                int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
                int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
                for (int cy = cyMin; cy <= cyMax; cy++)
                for (int cx = cxMin; cx <= cxMax; cx++)
                {
                    if (_grid.GetChunkNutrientRoomCount(cx, cy) == 0 && _grid.GetChunkNutrientCount(cx, cy) == 0)
                        continue;
                    int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift);
                    int x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                    int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift);
                    int y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                    for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        int i = y * w + x;
                        if (_grid.HasNutrient(x, y))
                        {
                            if (_walkability.IsWalkableAt(i))
                                _buildSources.Add(i);
                        }
                        else if (IsBedSpot(x, y))
                        {
                            _bedSpotCells.Add(i);
                        }
                    }
                }
            }
            // De baixo para cima e da esquerda para a direita: quem chega escolhe sempre na mesma ordem.
            _bedSpotCells.Sort();

            for (int k = 0; k < _grid.BedCount; k++)
            {
                if (!_grid.TryGetBed(k, out int bx, out int by))
                    break;
                // Apagaram a sala por baixo do canteiro: ele não planta, não rega nem brota; só a terra sobra para reaproveitar.
                if (!_grid.IsNutrientRoom(bx, by))
                {
                    _reclaimSoil.Add(_grid.ToIndex(bx, by));
                    continue;
                }
                _activeBeds++;
                switch (_grid.GetBedStage(bx, by))
                {
                    case BedStage.Soil:
                        // Sem lado livre o canteiro não teria onde pôr o nutriente: espera alguém levar os que já brotaram.
                        if (_grid.FreeBedSides(bx, by) > 0 && AddStandCells(bx, by, _sources))
                            _bedsAwaitingPlant++;
                        break;
                    case BedStage.Planted:
                        bedPlants++;
                        // Já tem formiga indo regá-lo: continua esperando água, mas sai do campo para as outras irem a outro.
                        if (_waterClaims.Contains(_grid.ToIndex(bx, by)))
                            _bedsAwaitingWater++;
                        else if (AddStandCells(bx, by, _waterBedSources))
                            _bedsAwaitingWater++;
                        break;
                    case BedStage.Growing:
                        bedPlants++;
                        AddStandCells(bx, by, _curingSources);
                        break;
                }
            }

            // Os pontos de folha da sala Gotas de Orvalho disputam a planta com os canteiros (mesmo campo): a sala com
            // menos plantas postas leva a próxima (empate: os canteiros).
            // Com depósito de alimentos, a planta dos canteiros vem de quem trabalha na sala, por um campo só dos canteiros
            // (_bedPlantField); o campo de entrega fica com a folha da sala Gotas de Orvalho sempre que ela pede.
            if (FoodDepot)
                UpdateField(_bedPlantField, _sources);
            else
                _bedPlantField.Invalidate();
            BuildDewSpots(_dewStoreSources);
            if (_dewStoreSources.Count > 0 && (FoodDepot || _sources.Count == 0 || _dewLeavesPlaced < bedPlants))
            {
                _sources.Clear();
                _sources.AddRange(_dewStoreSources);
            }
            UpdateField(_storeField, _sources);
            // REQ-115: com o depósito de nutrientes recebendo, a rainha só recebe os guardados; os de fora vão para ele.
            SplitNutrientSources(_buildSources);
            UpdateField(_nutrientField, _queenNutrientSources);
            UpdateField(_curingField, _curingSources);
            UpdateField(_waterBedField, _waterBedSources);
            UpdateField(_bedSpotField, _bedSpotCells);
            SyncReclaimMarks();
            BuildSoilPileField();
            BuildWaterField(waterClaimsChanged);

            _nutrientsReachQueen = false;
            foreach (int i in _queenNutrientSources)
                _nutrientsReachQueen |= _homeField.Get(i % w, i / w) != FlowField.Unreachable;
            // _buildSources é da construção: devolve vazio (BuildConstructionFields o refaz quando precisa).
            _buildSources.Clear();
        }

        /// <summary>
        /// Marca para escavar a terra que sobrou (<see cref="_reclaimSoil"/>) e tira as marcas que a colônia pôs e já não valem
        /// (a sala voltou a querer a terra, ou ela foi levada). A terra cavada segue o caminho normal de entrega
        /// (<see cref="StartDelivery"/>): canteiro novo ou teto da sala Gotas de Orvalho, se pedirem, senão o despejo.
        /// </summary>
        void SyncReclaimMarks()
        {
            foreach (int i in _reclaimSoil)
            {
                if (_reclaimMarked.Contains(i))
                    continue;
                int x = i % _grid.Width, y = i / _grid.Width;
                if (_grid.IsMarked(x, y))
                    continue; // já era uma marca do jogador: não é nossa para tirar depois
                if (_grid.SetMarked(x, y, true))
                    _reclaimMarked.Add(i);
            }
            if (_reclaimMarked.Count == 0)
                return;
            _reclaimDrop.Clear();
            foreach (int i in _reclaimMarked)
            {
                if (!_reclaimSoil.Contains(i))
                    _reclaimDrop.Add(i);
            }
            foreach (int i in _reclaimDrop)
            {
                _reclaimMarked.Remove(i);
                _grid.SetMarked(i % _grid.Width, i / _grid.Width, false);
            }
        }

        /// <summary>Algo ainda quer planta: canteiro esperando, folha da sala Gotas de Orvalho, sala em obra ou canteiro na sala (voltará a pedir).</summary>
        bool PlantStillWanted => PlantDemand > 0 || _dewSoilSpots > 0 || _activeBeds > 0;

        /// <summary>
        /// Sem destino para o que leva (a sala foi apagada, mudou de forma): solta o pixel de planta numa célula livre vizinha,
        /// como pixel solto marcado. Ele fica no chão até alguma sala pedir planta de novo (<see cref="IsWorkTarget"/>).
        /// </summary>
        void DropCarriedPlant(Ant ant)
        {
            for (int k = 0; k < 8; k++)
            {
                int x = ant.X + AntNavigation.Dx[k], y = ant.Y + AntNavigation.Dy[k];
                if (!_grid.InBounds(x, y) || _grid.Get(x, y) != CellMaterial.Empty || _grid.HasWater(x, y) || AntAt(x, y))
                    continue;
                _grid.Set(x, y, CellMaterials.ToDebris(ant.Carried), ant.CarriedShade);
                _grid.SetMarked(x, y, true);
                ant.DropTop();
                if (x != ant.X)
                    ant.FacingX = x > ant.X ? 1 : -1;
                if (ant.CarriedCount == 0)
                    ant.State = AntState.Idle;
                ant.Cooldown = _settings.DropSeconds;
                return;
            }
            Hold(ant); // sem célula livre ao lado: tenta de novo no próximo passo
        }

        /// <summary>Células caminháveis encostadas no canteiro (de onde a formiga o alcança); falso se não há nenhuma.</summary>
        bool AddStandCells(int bx, int by, List<int> into)
        {
            bool any = false;
            int w = _grid.Width;
            for (int k = 0; k < 8; k++)
            {
                int nx = bx + AntNavigation.Dx[k], ny = by + AntNavigation.Dy[k];
                if (!_grid.InBounds(nx, ny) || !_walkability.IsWalkableAt(ny * w + nx))
                    continue;
                into.Add(ny * w + nx);
                any = true;
            }
            return any;
        }

        /// <summary>
        /// Campo até a água do mapa (laguinhos, poças da chuva, água nos túneis): as células caminháveis e secas ao lado
        /// dela. Ao lado da água marcada com Coletar vale também a célula caminhável com água: a formiga anda pelo fundo do
        /// lago e pega a água marcada de dentro dela (pedido do desenvolvedor em 2026-12-10, REQ-178). Só é montado com canteiro esperando água. A água que escorre só pede outra varredura depois de
        /// <see cref="ColonySettings.WaterFieldRefreshSeconds"/>: na chuva forte ela muda a cada passo, e refazer as origens
        /// em toda rodada custava a maior parte da rodada. Entre varreduras o campo segue as mudanças de caminhabilidade com
        /// as origens de antes (sem as que viraram parede). Reserva nova também não varre o mapa: só saem as origens que ficaram
        /// sem água livre ao lado (a reserva solta volta na próxima varredura). A formiga que chega e não acha mais água
        /// espera a próxima.
        /// </summary>
        void BuildWaterField(bool claimsChanged)
        {
            // Marca de coleta posta ou tirada muda quais blocos valem: varre de novo na hora.
            bool waterMoved = _grid.WaterVersion != _builtWaterVersion &&
                              _waterFieldAge >= _settings.WaterFieldRefreshSeconds ||
                              _grid.CollectMarkVersion != _builtCollectMarkVersion;
            if (!waterMoved && MapWaterWanted && _waterFieldSources.Count > 0)
            {
                int kept = 0;
                for (int k = 0; k < _waterFieldSources.Count; k++)
                {
                    int i = _waterFieldSources[k];
                    if (_walkability.IsWalkableAt(i) && (!claimsChanged || ServesWater(i)))
                        _waterFieldSources[kept++] = i;
                }
                _waterFieldSources.RemoveRange(kept, _waterFieldSources.Count - kept);
                UpdateField(_waterField, _waterFieldSources);
                return;
            }
            _waterFieldAge = 0f;
            _builtWaterVersion = _grid.WaterVersion;
            _builtCollectMarkVersion = _grid.CollectMarkVersion;
            List<int> sources = _waterFieldSources;
            sources.Clear();
            _waterSeen.Clear();
            if (!MapWaterWanted || _grid.WaterCount == 0)
            {
                UpdateField(_waterField, sources);
                return;
            }
            int w = _grid.Width;
            RectInt area = _grid.Active;
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if (_grid.GetChunkWaterCount(cx, cy) == 0)
                    continue;
                int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift);
                int x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift);
                int y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    // Bloco reservado por outra formiga só chama mais alguém pelos vizinhos que ele libera (PlanWaterFetch).
                    if (!IsCollectableWater(x, y) || _waterClaims.Contains(y * w + x) && !HasFreeWaterAround(y * w + x))
                        continue;
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                        if (!_grid.InBounds(nx, ny) || !_walkability.IsWalkableAt(ny * w + nx) ||
                            _grid.HasWater(nx, ny) && !_grid.IsCollectWater(x, y))
                            continue;
                        if (_waterSeen.Add(ny * w + nx))
                            sources.Add(ny * w + nx);
                    }
                }
            }
            UpdateField(_waterField, sources);
        }

        /// <summary>
        /// A célula ainda serve de origem do campo da água: ao lado dela há água livre, ou água reservada que libera um
        /// vizinho livre (liberação por vizinhança, ver <see cref="PlanWaterFetch"/>).
        /// </summary>
        bool ServesWater(int index)
        {
            int w = _grid.Width;
            int x = index % w, y = index / w;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                if (!IsCollectableWater(nx, ny))
                    continue;
                int n = ny * w + nx;
                if (!_waterClaims.Contains(n) || HasFreeWaterAround(n))
                    return true;
            }
            return false;
        }

        /// <summary>Alguma vizinha da célula tem água que nenhuma formiga reservou.</summary>
        bool HasFreeWaterAround(int index)
        {
            int w = _grid.Width;
            int x = index % w, y = index / w;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                if (IsCollectableWater(nx, ny) && !_waterClaims.Contains(ny * w + nx))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Campo até a terra fofa solta de fora: células caminháveis encostadas em terra despejada ou lama acima do solo
        /// original (a pilha de fora, a mesma da obra, sem a areia). Só é montado com ponto para canteiro ou com o depósito de
        /// construção pedindo terra (vaga livre ou obra marcada) ou com a área de resíduos pedindo terra (modo terra → água);
        /// muda com a estrutura.
        /// </summary>
        void BuildSoilPileField()
        {
            _builtWastePileWanted = WastePileWanted;
            if (_bedSpotCells.Count == 0 && _dewSoilSpots == 0 && !_builtWastePileWanted && !_cribSoilWanted &&
                !(BlockDepot && (BuildWorkCount > 0 || _storeFree[(int)StorageKind.Blocks] > 0)))
            {
                // Parado, o campo deixa de acompanhar as mudanças de caminhabilidade: refaz do zero quando voltar.
                _soilPileField.Invalidate();
                _builtSoilPileVersion = -1;
                _pileSpots = 0;
                return;
            }
            if (_builtSoilPileVersion == _grid.StructureVersion)
                return;
            _builtSoilPileVersion = _grid.StructureVersion;
            _waterSources.Clear();
            _pileSpots = 0;
            RectInt area = _grid.Active;
            int w = _grid.Width;
            for (int x = area.xMin; x < area.xMax; x++)
            {
                for (int y = Mathf.Max(area.yMin, _grid.GetSurfaceY(x) + 1); y < area.yMax && IsPileCell(x, y); y++)
                {
                    if (!IsSoilPileCell(x, y))
                        continue;
                    bool exposed = false;
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                        if (!_walkability.IsWalkable(nx, ny))
                            continue;
                        _waterSources.Add(ny * w + nx);
                        exposed = true;
                    }
                    if (exposed)
                        _pileSpots++;
                }
            }
            UpdateField(_soilPileField, _waterSources);
            _waterSources.Clear();
        }

        // Blocos de terra da pilha de fora com um lado livre (da última montagem do campo) e as formigas indo ou pegando terra
        // dela neste passo, de qualquer trabalho (canteiro, teto da sala de orvalho, depósito de construção, área de resíduos).
        int _pileSpots;
        int _pileFetchers;

        /// <summary>
        /// A pilha de fora ainda tem bloco para mais uma formiga: uma por bloco exposto. Sem isso, as vagas do depósito de
        /// construção (centenas) chamavam todas as ociosas para um único bloco despejado na superfície (relato do
        /// desenvolvedor em 2026-12-08: 76 formigas saíram atrás de 1 bloco).
        /// </summary>
        bool PileHasRoom => _pileFetchers < _pileSpots;

        void CountPileFetcher(Ant ant)
        {
            if (ant.State == AntState.FetchingSoil || ant.State == AntState.GatheringSoil)
                _pileFetchers++;
        }

        /// <summary>Terra fofa solta de fora que dá para levar a um canteiro: terra despejada ou lama (a areia não vira canteiro).</summary>
        bool IsSoilPileCell(int x, int y)
        {
            if (!IsOutdoor(x, y))
                return false;
            CellMaterial material = _grid.Get(x, y);
            return material == CellMaterial.Spoil || material == CellMaterial.Mud;
        }

        int _builtCollectMarkVersion = -1;

        /// <summary>
        /// Bloco de água que as formigas podem buscar: o de dentro do formigueiro (no solo original ou abaixo, como a sala
        /// Gotas de Orvalho e as poças dos túneis) sempre; o da superfície (laguinhos, poças da chuva) só com a marca da
        /// ferramenta Coletar. As formigas não coletam recursos da superfície sozinhas (pedido do desenvolvedor em 2026-10-25).
        /// A poça no buraco que a colheita da cobertura do bioma deixa (serapilheira, grama) também é da superfície, mesmo
        /// no solo original ou abaixo (<see cref="IsSurfacePitWater"/>). A marca vale só para a célula pintada
        /// (<see cref="PixelGrid.IsCollectWater"/>); a água do lago que escorre para ela depois também é buscada.
        /// </summary>
        bool IsCollectableWater(int x, int y) =>
            _grid.HasWater(x, y) && (_grid.IsCollectWater(x, y) || y <= _grid.GetSurfaceY(x) && !IsSurfacePitWater(x, y));

        /// <summary>
        /// Água dentro da cobertura do bioma (as <see cref="TerrainGenerator.GroundCoverDepth"/> linhas de cima do solo
        /// original) e a céu aberto até a linha do solo: a poça que a chuva deixa no buraco da serapilheira ou da grama
        /// colhida. Relato do desenvolvedor em 2026-12-09: depois da chuva, as formigas iam buscar sozinhas a água da
        /// região de serapilheira coletada. Mais fundo, ou com teto, é água do formigueiro.
        /// </summary>
        bool IsSurfacePitWater(int x, int y)
        {
            int surface = _grid.GetSurfaceY(x);
            if (y <= surface - TerrainGenerator.GroundCoverDepth)
                return false;
            for (int k = y + 1; k <= surface; k++)
            {
                if (_grid.IsSolid(x, k))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Alguém precisa da água do mapa: com depósito de água, ele tem vaga (os canteiros pegam de lá); sem ele, há
        /// canteiro esperando água.
        /// </summary>
        bool MapWaterWanted => WaterDepot ? _storeFree[(int)StorageKind.Water] > 0 || _stallMapWater : _bedsAwaitingWater > 0 || _stallMapWater;

        /// <summary>
        /// As reservas mudaram, ou a água mudou há mais de <see cref="ColonySettings.WaterFieldRefreshSeconds"/>, e há canteiro
        /// esperando água: os campos da água precisam de outra rodada.
        /// </summary>
        bool WaterFieldStale =>
            MapWaterWanted && (_waterClaimHash != _builtWaterClaimHash || _grid.CollectMarkVersion != _builtCollectMarkVersion ||
                                       _grid.WaterVersion != _builtWaterVersion && _waterFieldAge >= _settings.WaterFieldRefreshSeconds);

        /// <summary>
        /// Cabe um canteiro novo na célula: na sala de nutrientes, livre (sem material, nutriente nem água), caminhável e
        /// sem canteiro a menos de <see cref="BedSpacing"/> células. Pode ser no chão, na parede ou no meio da sala (a formiga
        /// anda pelo fundo do formigueiro e põe o bloco como na obra): montado, o canteiro fica preso ali, porque a física
        /// granular não o move. Para não fechar a passagem, as células livres em volta precisam continuar ligadas entre si
        /// (<see cref="KeepsPassage"/>).
        /// </summary>
        bool IsBedSpot(int x, int y)
        {
            if (!_grid.IsNutrientRoom(x, y) || _grid.IsSolid(x, y) || _grid.HasNutrient(x, y) || _grid.HasWater(x, y) ||
                _grid.GetStored(x, y) != StoredItems.None || !_walkability.IsWalkable(x, y))
                return false;
            for (int dy = -(BedSpacing - 1); dy < BedSpacing; dy++)
            for (int dx = -(BedSpacing - 1); dx < BedSpacing; dx++)
            {
                if (_grid.GetBedStage(x + dx, y + dy) != BedStage.None)
                    return false;
            }
            return KeepsPassage(x, y);
        }

        // As 8 vizinhas em volta da célula, em sequência (cada uma encosta na seguinte).
        static readonly int[] RingDx = { -1, 0, 1, 1, 1, 0, -1, -1 };
        static readonly int[] RingDy = { -1, -1, -1, 0, 1, 1, 1, 0 };

        /// <summary>
        /// Encher a célula não separa caminhos: as vizinhas livres formam um só trecho seguido na volta dela (no chão de
        /// um túnel de 1 de altura, ou no meio de um poço de 1 de largura, ficariam dois trechos e a passagem fecharia).
        /// </summary>
        bool KeepsPassage(int x, int y)
        {
            int runs = 0, free = 0;
            for (int k = 0; k < 8; k++)
            {
                bool open = !_grid.IsSolid(x + RingDx[k], y + RingDy[k]);
                int prev = (k + 7) % 8;
                bool prevOpen = !_grid.IsSolid(x + RingDx[prev], y + RingDy[prev]);
                if (open)
                {
                    free++;
                    if (!prevOpen)
                        runs++;
                }
            }
            return free > 0 && runs <= 1;
        }

        /// <summary>
        /// Quantas formigas levando terra a sala chama: um canteiro tira os pontos da volta dele (até 5x5), então uma a cada
        /// <see cref="BedSpacing"/>² pontos, pelo menos uma.
        /// </summary>
        int WantedSoilCarriers => Mathf.Max(1, (_bedSpotCells.Count + BedSpacing * BedSpacing - 1) / (BedSpacing * BedSpacing));

        // ---------------------------------------------------------------- terra fofa

        /// <summary>
        /// Ao sair para entregar terra: se a sala de nutrientes tem ponto para canteiro novo, alcançável, e ainda falta
        /// quem leve terra, a formiga leva a terra para lá em vez do despejo. Só a terra que vira terra fofa serve (areia não).
        /// </summary>
        bool TryStartBedSoil(Ant ant)
        {
            // Restos de cupim não viram canteiro (sem área de resíduos, vão ao despejo).
            if (ant.Carried == CellMaterial.TermiteRemains || ant.Carried == CellMaterial.Refuse || CellMaterials.ToDumped(ant.Carried) != CellMaterial.Spoil)
                return false;
            ChooseSoilRoom(ant, false, out bool toBed, out bool toDew);
            if (!toBed && !toDew)
                return false;
            ReleaseDumpSide(ant);
            ant.DewJob = toDew;
            ant.CribJob = false;
            ant.State = AntState.BringingSoil;
            if (toDew)
                _dewCarriers++;
            else
                _soilCarriers++;
            return true;
        }

        /// <summary>
        /// Terra fofa tem dois destinos: o canteiro novo e o teto da sala Gotas de Orvalho. Quando os dois pedem, vai para o que
        /// tem menos terra posta ou a caminho (empate: o canteiro), para as duas salas andarem juntas.
        /// </summary>
        void ChooseSoilRoom(Ant ant, bool dewOnly, out bool toBed, out bool toDew)
        {
            bool bedWants = !dewOnly && SectionAllows(WorkSection.Garden, ant) && WantsBedSoil(ant);
            bool dewWants = SectionAllows(WorkSection.Dew, ant) && WantsDewSoil(ant);
            toDew = dewWants && (!bedWants || _dewSoilPlaced + _dewCarriers < _activeBeds + _soilCarriers);
            toBed = bedWants && !toDew;
        }

        /// <summary>Ainda falta quem leve terra a um canteiro novo, e o ponto é alcançável de onde a formiga está.</summary>
        bool WantsBedSoil(Ant ant) =>
            _bedSpotCells.Count > 0 && _soilCarriers < WantedSoilCarriers &&
            _bedSpotField.Get(ant.X, ant.Y) != FlowField.Unreachable;

        /// <summary>Ainda falta quem leve terra fofa ao teto da sala Gotas de Orvalho, e o ponto é alcançável de onde a formiga está.</summary>
        bool WantsDewSoil(Ant ant) =>
            _dewSoilSpots > 0 && _dewCarriers < WantedDewCarriers && _dewSoilField.Get(ant.X, ant.Y) != FlowField.Unreachable;

        /// <summary>
        /// Levando terra para a sala de nutrientes: desce o campo dos pontos livres e, ao lado de um que ainda vale (e sem
        /// formiga em cima), larga a terra ali; ela vira canteiro. Sem ponto alcançável, leva a terra ao despejo.
        /// </summary>
        void UpdateBringingSoil(Ant ant)
        {
            // A terra vai ao canteiro novo ou ao teto da sala Gotas de Orvalho, conforme o destino escolhido ao pegá-la; a da
            // sala reserva o ponto dela.
            if (ant.DewJob)
            {
                UpdateBringingDewSoil(ant);
                return;
            }
            FlowField field = _bedSpotField;
            int d = field == null ? FlowField.Unreachable : field.Get(ant.X, ant.Y);
            if (d == FlowField.Unreachable)
            {
                SendSoilToDump(ant);
                return;
            }
            if (d <= 1 && TryPlaceBed(ant))
                return;
            if (d > 0 && StepDownhill(ant, field))
                return;
            if (d == 0)
            {
                // Em cima do ponto (a terra não cai na própria formiga): sai para o lado e larga dali.
                Wander(ant);
                return;
            }
            SendSoilToDump(ant);
        }

        bool TryPlaceBed(Ant ant)
        {
            for (int k = 0; k < 8; k++)
            {
                int x = ant.X + AntNavigation.Dx[k], y = ant.Y + AntNavigation.Dy[k];
                if (!IsBedSpot(x, y) || AntAt(x, y))
                    continue;
                _grid.Set(x, y, CellMaterial.Spoil, ant.CarriedShade);
                _grid.SetBed(x, y, BedStage.Soil);
                Emit(SfxId.Drop, x, y);
                ant.DropTop();
                ant.Cooldown = _settings.DropSeconds;
                if (x != ant.X)
                    ant.FacingX = x > ant.X ? 1 : -1;
                // Sobrou terra na mão: entrega o resto (outro canteiro ou o despejo).
                if (ant.CarriedCount > 0)
                    StartDelivery(ant);
                else
                    ant.State = AntState.Idle;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Ociosa e de mão vazia (comum, carregadora, escavadora): se a sala tem ponto para canteiro e ainda falta quem leve
        /// terra, vai buscar terra fofa na pilha de fora, que já existe desde o primeiro despejo.
        /// </summary>
        bool TryStartSoilFetch(Ant ant, bool dewOnly = false)
        {
            ant.WasteDirtJob = false;
            ant.CribJob = false;
            // O bloco solto (o do dedo) vem antes do depósito e da pilha de fora (pedido do desenvolvedor em 2026-12-03).
            ChooseSoilRoom(ant, dewOnly, out bool looseBed, out bool looseDew);
            if (looseBed || looseDew)
            {
                ant.DewJob = looseDew;
                if (TryStartTake(ant, StoreUse.Soil, looseBlock: true))
                    return true;
                ant.DewJob = false;
            }
            // Com depósito de construção, a terra fofa sai dele, não da pilha de fora.
            if (BlockDepot)
            {
                ChooseSoilRoom(ant, dewOnly, out bool bed, out bool dew);
                if (!bed && !dew)
                    return false;
                ant.DewJob = dew;
                if (TryStartTake(ant, StoreUse.Soil))
                    return true;
                ant.DewJob = false;
                return false;
            }
            if (_builtSoilPileVersion < 0 || !PileHasRoom || _soilPileField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ChooseSoilRoom(ant, dewOnly, out bool toBed, out bool toDew);
            if (!toBed && !toDew)
                return false;
            ant.DewJob = toDew;
            ant.State = AntState.FetchingSoil;
            _pileFetchers++;
            if (toDew)
                _dewCarriers++;
            else
                _soilCarriers++;
            UpdateFetchingSoil(ant);
            return true;
        }

        /// <summary>Desce o campo da pilha de fora e, encostada nela, começa a pegar um pixel de terra fofa.</summary>
        void UpdateFetchingSoil(Ant ant)
        {
            bool wanted = ant.CribJob ? _cribSoilWanted
                : ant.WasteDirtJob ? _wasteSpots[DirtMode] > 0
                : ant.StoreTarget == StorageKind.Blocks ? BlockDepot
                : ant.DewJob ? _dewSoilSpots > 0 : _bedSpotCells.Count > 0;
            int d = wanted && _builtSoilPileVersion >= 0 ? _soilPileField.Get(ant.X, ant.Y) : FlowField.Unreachable;
            if (d == 0)
            {
                int count = 0;
                for (int k = 0; k < 8; k++)
                {
                    // Tirar o pixel de baixo desmonta o próprio apoio: só se não houver outro.
                    if (k != 3 && IsSoilPileCell(ant.X + AntNavigation.Dx[k], ant.Y + AntNavigation.Dy[k]))
                        _candidates[count++] = k;
                }
                if (count == 0 && IsSoilPileCell(ant.X, ant.Y - 1))
                    _candidates[count++] = 3;
                if (count > 0)
                {
                    int pick = _candidates[_rng.Next(count)];
                    ant.DigX = ant.X + AntNavigation.Dx[pick];
                    ant.DigY = ant.Y + AntNavigation.Dy[pick];
                    if (ant.DigX != ant.X)
                        ant.FacingX = ant.DigX > ant.X ? 1 : -1;
                    ant.State = AntState.GatheringSoil;
                    ant.Cooldown = CellMaterials.DigSeconds(_grid.Get(ant.DigX, ant.DigY)) * _settings.DigTimeMultiplier * WorkTimeFactor(ant, _grid.Get(ant.DigX, ant.DigY));
                    StartHits(ant);
                    return;
                }
                // Outra formiga levou a terra daqui: espera o campo ser refeito.
                ant.State = AntState.Idle;
                Hold(ant);
                return;
            }
            if (d != FlowField.Unreachable && StepDownhill(ant, _soilPileField))
                return;
            ant.State = AntState.Idle;
            Hold(ant);
        }

        /// <summary>Pega o pixel de terra fofa da pilha e o leva a um canteiro (ou ao despejo, se não houver mais ponto).</summary>
        void FinishSoilGather(Ant ant)
        {
            bool adjacent = Mathf.Abs(ant.DigX - ant.X) <= 1 && Mathf.Abs(ant.DigY - ant.Y) <= 1;
            if (!adjacent || !IsSoilPileCell(ant.DigX, ant.DigY))
            {
                ant.State = AntState.Idle;
                return;
            }
            ant.PickUp(_grid.Get(ant.DigX, ant.DigY), _grid.GetShade(ant.DigX, ant.DigY), _grid.ToIndex(ant.DigX, ant.DigY));
            _grid.Set(ant.DigX, ant.DigY, CellMaterial.Empty, 0);
            SoilFromPile++;
            // Terra para o berço em obra: leva para lá; sem berço pedindo terra, entrega como terra.
            if (ant.CribJob)
            {
                ant.CribJob = false;
                if (!TryStartCribSoil(ant, fromPile: true))
                    StartDelivery(ant);
                return;
            }
            // Terra para a área de resíduos (modo terra → água): leva para lá; sem lugar ou caminho, entrega como terra.
            if (ant.WasteDirtJob)
            {
                // A marca sai depois de tentar: até lá ela ainda conta na sala de resíduos (o limite não a barra).
                bool placed = TryStartWaste(ant, dirt: true);
                ant.WasteDirtJob = false;
                if (!placed)
                    StartDelivery(ant);
                return;
            }
            // Reposição do depósito de construção: guarda a terra lá (UpdateStocking); senão leva ao canteiro.
            ant.State = ant.StoreTarget == StorageKind.Blocks ? AntState.Carrying : AntState.BringingSoil;
        }

        void SendSoilToDump(Ant ant)
        {
            ant.DewJob = false;
            ant.State = AntState.Carrying;
            // Com depósito de construção, a terra que sobrou volta para ele.
            if (!(BlockDepotRouted && IsBlockDepotItem(ant.Carried) && TryStartStock(ant, StorageKind.Blocks)))
                AssignDumpSide(ant);
        }

        // ---------------------------------------------------------------- planta

        /// <summary>
        /// Carregando um pixel de planta: vai até um canteiro que só tem terra e o planta. Sem canteiro alcançável nem vaga
        /// no depósito de alimentos, larga a planta no chão como pixel solto (<see cref="DropCarriedPlant"/>).
        /// </summary>
        void UpdateStoring(Ant ant)
        {
            if (ant.GardenSupply)
            {
                if (StepToBedWithPlant(ant))
                    return;
                ant.GardenSupply = false; // nenhum canteiro esperando planta: segue o caminho de sempre
            }
            // Planta colhida com o berço em obra pedindo folha e nenhuma guardada: a folha vai para ele.
            if (TryStartCribLeaf(ant))
                return;

            // Planta colhida (não a do depósito, que já tem destino): vai ao ambiente menos cheio entre os canteiros e a sala
            // de folhas em nutrientes (pedido do desenvolvedor em 2026-10-26).
            if (!ant.FromStore && PlantGoesToLeafRoom && TryStartLeafRoom(ant))
                return;
            if (!PlantStillWanted)
            {
                if (FoodDepot && TryStartStock(ant, StorageKind.Food))
                    return;
                if (TryStartLeafRoom(ant))
                    return;
                DropCarriedPlant(ant);
                return;
            }
            int d = _storeField.Get(ant.X, ant.Y);
            if (d == 0)
            {
                if (!TryStore(ant) && !TryStoreDewLeaf(ant))
                    Hold(ant); // o canteiro foi plantado por outra formiga: o próximo recálculo manda esta para outro
                return;
            }
            if (d != FlowField.Unreachable && StepDownhill(ant, _storeField))
                return;
            // Nenhum canteiro alcançável agora: com depósito de alimentos (com vaga), a planta volta para ele.
            if (FoodDepot && TryStartStock(ant, StorageKind.Food))
                return;
            if (TryStartLeafRoom(ant))
                return;
            // Sem destino nenhum (canteiros sem pedido ou fora de alcance, depósito cheio): larga a planta como pixel solto,
            // que volta quando algum destino pedir (IsWorkTarget). Segurá-la deixava a formiga presa com a folha na mão para
            // sempre (relato de 2026-10-19). Campo existente mas passo bloqueado: só espera perto de casa.
            if (d == FlowField.Unreachable)
            {
                DropCarriedPlant(ant);
                return;
            }
            WanderHome(ant);
        }

        /// <summary>
        /// Planta do depósito buscada por quem trabalha na sala de nutrientes: desce o campo só dos canteiros e planta no
        /// primeiro que encostar. <c>false</c> sem canteiro esperando planta alcançável.
        /// </summary>
        bool StepToBedWithPlant(Ant ant)
        {
            int d = FoodDepot && _bedsAwaitingPlant > 0 ? _bedPlantField.Get(ant.X, ant.Y) : FlowField.Unreachable;
            if (d == FlowField.Unreachable)
                return false;
            if (d == 0)
            {
                if (!TryStore(ant))
                    Hold(ant); // o canteiro foi plantado por outra formiga: o próximo recálculo manda esta para outro
                return true;
            }
            if (!StepDownhill(ant, _bedPlantField))
                Hold(ant);
            return true;
        }

        bool TryStore(Ant ant)
        {
            for (int k = 0; k < 8; k++)
            {
                int x = ant.X + AntNavigation.Dx[k], y = ant.Y + AntNavigation.Dy[k];
                if (_grid.GetBedStage(x, y) != BedStage.Soil || _grid.FreeBedSides(x, y) == 0)
                    continue;
                _grid.SetBed(x, y, BedStage.Planted);
                _bedsAwaitingPlant = Mathf.Max(0, _bedsAwaitingPlant - 1);
                if (ant.FromStore)
                    _plantsToBeds = Mathf.Max(0, _plantsToBeds - 1);
                else
                    _plantsInFlight = Mathf.Max(0, _plantsInFlight - 1);
                if (ant.GardenSupply)
                    _gardenPlants = Mathf.Max(0, _gardenPlants - 1);
                HarvestedPixels++;
                Emit(SfxId.Plant, x, y);
                ant.DropTop();
                if (x != ant.X)
                    ant.FacingX = x > ant.X ? 1 : -1;
                // Ainda tem planta na mão: segue plantando (um pixel por canteiro) antes de voltar ao trabalho.
                ant.State = ant.CarriedCount > 0 ? AntState.Carrying : AntState.Idle;
                ant.Cooldown = _settings.DropSeconds;
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- água

        /// <summary>
        /// Ociosa: se há canteiro com planta esperando água sem ninguém levando, e água e canteiro são alcançáveis, vai
        /// buscar um bloco de água. Ao sair, reserva o bloco (<see cref="PlanWaterFetch"/>), para as outras irem a outro.
        /// </summary>
        bool TryStartWaterFetch(Ant ant)
        {
            if (!SectionAllows(WorkSection.Garden, ant))
                return false;
            // Com depósito de água, os canteiros só recebem a água guardada nele, e quem a busca é quem trabalha na sala
            // (TryStartGardenSupply).
            if (WaterDepot)
                return false;
            if (_bedsAwaitingWater - _waterCarriers <= 0)
                return false;
            if (_waterField.Get(ant.X, ant.Y) == FlowField.Unreachable || _waterBedField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ant.StallWaterJob = false;
            ant.State = AntState.FetchingWater;
            _waterCarriers++;
            ant.ClearSeek();
            UpdateFetchingWater(ant);
            return true;
        }

        /// <summary>Trava o bloco de água ou o canteiro para as outras formigas; os campos da água o tiram na próxima rodada.</summary>
        void ClaimWater(int index)
        {
            if (_waterClaims.Add(index))
                _waterClaimHash += index * 2654435761L;
        }

        /// <summary>A célula está reservada por outra formiga (a reserva da própria não conta).</summary>
        bool WaterClaimedByOther(Ant ant, int index) => index != ant.SeekTarget && _waterClaims.Contains(index);

        /// <summary>
        /// Traça o caminho pelo campo da água até a célula ao lado dela e reserva ali um bloco de água livre
        /// (<see cref="Ant.SeekTarget"/>). Sem bloco livre ao lado, usa a liberação por vizinhança (pedido do desenvolvedor
        /// em 2026-10-19): o bloco reservado por outra formiga já conta como fora do caminho, então um vizinho livre dele,
        /// ainda obstruído, pode ser reservado, chegando por ele (<see cref="Ant.WaterVia"/>). Assim a água que só tem
        /// poucos blocos expostos (poça funda, água que escorre) ocupa mais formigas de uma vez.
        /// <c>false</c> sem reserva: a formiga segue o campo como antes.
        /// </summary>
        bool PlanWaterFetch(Ant ant)
        {
            if (!TracePath(ant, _waterField, out int x, out int y, out _))
                return false;
            int count = 0;
            for (int k = 0; k < 8; k++)
            {
                int tx = x + AntNavigation.Dx[k], ty = y + AntNavigation.Dy[k];
                if (IsCollectableWater(tx, ty) && !_waterClaims.Contains(_grid.ToIndex(tx, ty)))
                    _candidates[count++] = k;
            }
            if (count > 0)
                return ReserveWaterTarget(ant, x, y, count);
            return ReserveReleasedWater(ant, x, y);
        }

        /// <summary>
        /// Liberação por vizinhança: entre os blocos de água reservados ao lado de (<paramref name="x"/>, <paramref name="y"/>),
        /// sorteia um vizinho livre de um deles e o reserva, guardando o reservado como <see cref="Ant.WaterVia"/>.
        /// </summary>
        bool ReserveReleasedWater(Ant ant, int x, int y)
        {
            int w = _grid.Width;
            int picked = -1, via = -1, seen = 0;
            for (int k = 0; k < 8; k++)
            {
                int ax = x + AntNavigation.Dx[k], ay = y + AntNavigation.Dy[k];
                if (!IsCollectableWater(ax, ay) || !_waterClaims.Contains(ay * w + ax))
                    continue;
                for (int j = 0; j < 8; j++)
                {
                    int bx = ax + AntNavigation.Dx[j], by = ay + AntNavigation.Dy[j];
                    if (!IsCollectableWater(bx, by) || _waterClaims.Contains(by * w + bx) || _rng.Next(++seen) != 0)
                        continue;
                    picked = by * w + bx;
                    via = ay * w + ax;
                }
            }
            if (picked < 0)
            {
                ant.ClearSeek();
                return false;
            }
            ant.SeekTarget = picked;
            ant.WaterVia = via;
            ClaimWater(picked);
            return true;
        }

        /// <summary>
        /// Chegou ao lado do bloco reservado ou do bloco por onde passa (<see cref="Ant.WaterVia"/>) e tenta pegar a água:
        /// o próprio bloco, se já está ao alcance; senão, com o bloco do meio ainda na água (a formiga dele não chegou),
        /// pega esse e passa o seu para ela; com o bloco do meio já tirado, entra no lugar dele para alcançar o seu.
        /// <c>true</c> = pegou água ou deu o passo.
        /// </summary>
        bool TakeReservedWater(Ant ant)
        {
            int w = _grid.Width;
            int target = ant.SeekTarget, via = ant.WaterVia;
            if (TakeWater(ant, target % w, target / w))
                return true;
            if (via < 0)
                return false;
            int vx = via % w, vy = via / w;
            if (IsCollectableWater(vx, vy))
            {
                Ant owner = WaterClaimant(ant, via);
                if (!TakeWater(ant, vx, vy))
                    return false;
                // A formiga que ia tirar o bloco do meio fica com o que esta ia pegar, chegando pelo mesmo lugar.
                if (owner != null)
                {
                    owner.SeekTarget = target;
                    owner.WaterVia = via;
                }
                return true;
            }
            if (Mathf.Abs(vx - ant.X) > 1 || Mathf.Abs(vy - ant.Y) > 1 || !AntNavigation.IsWalkable(_grid, vx, vy))
                return false;
            // O bloco do meio saiu: o lugar dele vira o último passo do caminho e o alvo fica ao lado.
            ant.AddSeekStep(via);
            ant.WaterVia = -1;
            return StepPath(ant) > 0;
        }

        /// <summary>A outra formiga indo buscar o bloco de água reservado em <paramref name="index"/>, se houver.</summary>
        Ant WaterClaimant(Ant except, int index)
        {
            for (int i = 0; i < _ants.Count; i++)
            {
                Ant other = _ants[i];
                if (other != except && other.State == AntState.FetchingWater && other.SeekTarget == index)
                    return other;
            }
            return null;
        }

        /// <summary>
        /// A água escorreu de onde a formiga esperava: reserva um bloco livre que fica a um passo, com uma célula seca e
        /// caminhável entre os dois, em vez de esperar o campo da água ser refeito. <c>true</c> = reservou.
        /// </summary>
        bool ChaseNearbyWater(Ant ant)
        {
            int w = _grid.Width;
            for (int k = 0; k < 8; k++)
            {
                int sx = ant.X + AntNavigation.Dx[k], sy = ant.Y + AntNavigation.Dy[k];
                if (_grid.HasWater(sx, sy) || !AntNavigation.IsWalkable(_grid, sx, sy))
                    continue;
                for (int j = 0; j < 8; j++)
                {
                    int tx = sx + AntNavigation.Dx[j], ty = sy + AntNavigation.Dy[j];
                    if (!IsCollectableWater(tx, ty) || _waterClaims.Contains(ty * w + tx))
                        continue;
                    ant.BeginSeekPath();
                    ant.AddSeekStep(sy * w + sx);
                    ant.SeekTarget = ty * w + tx;
                    ClaimWater(ant.SeekTarget);
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Traça o caminho pelo campo dos canteiros com planta e reserva um deles, livre, ao lado da chegada.
        /// <c>false</c> sem reserva: a formiga segue o campo como antes.
        /// </summary>
        bool PlanWaterDelivery(Ant ant)
        {
            if (!TracePath(ant, _waterBedField, out int x, out int y, out _))
                return false;
            int count = 0;
            for (int k = 0; k < 8; k++)
            {
                int tx = x + AntNavigation.Dx[k], ty = y + AntNavigation.Dy[k];
                if (_grid.GetBedStage(tx, ty) == BedStage.Planted && !_waterClaims.Contains(_grid.ToIndex(tx, ty)))
                    _candidates[count++] = k;
            }
            return ReserveWaterTarget(ant, x, y, count);
        }

        /// <summary>Reserva um dos <paramref name="count"/> vizinhos candidatos de (<paramref name="x"/>, <paramref name="y"/>).</summary>
        bool ReserveWaterTarget(Ant ant, int x, int y, int count)
        {
            if (count == 0)
            {
                ant.ClearSeek();
                return false;
            }
            int pick = _candidates[_rng.Next(count)];
            ant.SeekTarget = _grid.ToIndex(x + AntNavigation.Dx[pick], y + AntNavigation.Dy[pick]);
            ClaimWater(ant.SeekTarget);
            return true;
        }

        /// <summary>
        /// Segue o caminho até o alvo reservado (bloco de água ou canteiro). <c>true</c> = andou ou está ao lado dele (ou do
        /// bloco por onde chega, <see cref="Ant.WaterVia"/>); <c>false</c> = sem reserva, ou caminho cortado (a reserva cai
        /// e ela segue o campo).
        /// </summary>
        bool FollowWaterPath(Ant ant)
        {
            if (ant.SeekTarget < 0)
                return false;
            int step = StepPath(ant);
            if (step > 0)
                return true;
            // Caminho fechado por um bloco que outra formiga ia cavar: as duas trocam de função (quem chamou confere o estado).
            if (step < 0 && TrySwapWithObstacle(ant))
                return true;
            int w = _grid.Width;
            int anchor = ant.WaterVia >= 0 ? ant.WaterVia : ant.SeekTarget;
            int tx = anchor % w, ty = anchor / w;
            if (step == 0 && Mathf.Abs(tx - ant.X) <= 1 && Mathf.Abs(ty - ant.Y) <= 1)
                return true;
            ant.ClearSeek();
            return false;
        }

        /// <summary>
        /// Troca de função no obstáculo (pedido do desenvolvedor em 2026-10-20, REQ-043): a formiga que vai buscar água por uma
        /// ordem (vaga do depósito travada) encontra o caminho fechado por um bloco marcado para cavar. Se outra formiga já
        /// reservou esse bloco e também carrega água, quem chegou cava o bloco e a dona dele assume a ordem da água (mesma
        /// vaga; o bloco de água é escolhido de novo de onde ela está). Se ninguém tem o bloco, não cava: segue como antes
        /// (traça outro caminho). Só de mão vazia: com a água na boca não se cava.
        /// </summary>
        bool TrySwapWithObstacle(Ant ant)
        {
            if (ant.State != AntState.FetchingWater || ant.StoreTarget != StorageKind.Water || ant.OrderSlot < 0 || ant.SeekArrived)
                return false;
            int w = _grid.Width;
            int cell = ant.SeekNext;
            int cx = cell % w, cy = cell / w;
            if (Mathf.Abs(cx - ant.X) > 1 || Mathf.Abs(cy - ant.Y) > 1 || !_grid.IsMarked(cx, cy) ||
                !CellMaterials.IsDiggable(_grid.Get(cx, cy)))
                return false;
            Ant owner = null;
            foreach (Ant other in _ants)
            {
                if (other != ant && other.State == AntState.Idle && other.SeekTarget == cell && !other.SeekRock &&
                    other.CarriedCount == 0 && AntRoles.CarriesWater(other.TaskRole))
                {
                    owner = other;
                    break;
                }
            }
            if (owner == null)
                return false;
            // A ordem inteira passa para a dona do bloco: a mesma vaga e o mesmo bloco de água travados, com um caminho dela
            // até onde quem chegou ia ficar para pegar a água. Sem caminho, ela segue o campo da água e reserva outro bloco.
            int slot = ant.OrderSlot, water = ant.SeekTarget, via = ant.WaterVia, stand = ant.SeekLast;
            owner.ClearSeek();
            owner.Errand = AntErrand.None;
            owner.State = AntState.FetchingWater;
            owner.StoreTarget = StorageKind.Water;
            owner.OrderSlot = slot;
            if (stand >= 0 && AppendPathTo(owner, _grid.ToIndex(owner.X, owner.Y), stand, SwapPathLimit))
            {
                owner.SeekTarget = water;
                owner.WaterVia = via;
            }
            // Quem chegou fica com o bloco: está ao lado dele.
            ant.OrderSlot = -1;
            ant.StoreTarget = StorageKind.None;
            ant.ClearSeek();
            ant.State = AntState.Idle;
            BeginDig(ant, cx, cy, rock: false);
            ObstacleSwaps++;
            return true;
        }

        /// <summary>Teto da busca do caminho da nova dona da ordem até a água (troca rara, pode ser longa).</summary>
        const int SwapPathLimit = 40000;

        /// <summary>Trocas de função no obstáculo desde o começo do mapa (não vai para o save; para teste e diagnóstico).</summary>
        public int ObstacleSwaps { get; private set; }

        /// <summary>Volta a ficar ociosa largando a reserva da água.</summary>
        void EndWaterTrip(Ant ant)
        {
            ant.StallWaterJob = false;
            ant.ClearSeek();
            ant.State = AntState.Idle;
        }

        /// <summary>
        /// Vai ao bloco de água reservado (ou, sem reserva, desce o campo da água) e, ao lado dele, o tira: a célula de
        /// água some do mapa e a formiga já reserva o canteiro que vai regar.
        /// </summary>
        void UpdateFetchingWater(Ant ant)
        {
            if (ant.StallWaterJob ? !_stallMapWater : ant.StoreTarget == StorageKind.Water ? !WaterDepot : _bedsAwaitingWater == 0)
            {
                ant.StoreTarget = StorageKind.None;
                EndWaterTrip(ant);
                return;
            }
            if (ant.SeekTarget < 0 && !PlanWaterFetch(ant) && ant.StoreTarget == StorageKind.Water)
            {
                // Ordem de depósito sem bloco de água travado (perdeu o seu e não há outro livre): a ordem cai e a vaga se
                // solta, em vez de seguir o campo procurando a cada passo.
                ReleaseSlot(ant);
                ant.StoreTarget = StorageKind.None;
                EndWaterTrip(ant);
                return;
            }
            if (FollowWaterPath(ant))
            {
                if (!ant.SeekArrived || ant.State != AntState.FetchingWater)
                    return;
                // Chegou: pega o bloco reservado (ou troca com a formiga do bloco do meio); se ele escorreu, qualquer
                // outro livre ao lado, ou um a um passo dali.
                if (TakeReservedWater(ant) || TakeAdjacentWater(ant) || ChaseNearbyWater(ant))
                    return;
                ant.ClearSeek();
            }
            int d = _waterField.Get(ant.X, ant.Y);
            if (d == 0)
            {
                if (TakeAdjacentWater(ant) || ChaseNearbyWater(ant))
                    return;
                // A água escorreu dali: espera o campo ser refeito.
                EndWaterTrip(ant);
                Hold(ant);
                return;
            }
            if (d != FlowField.Unreachable && StepDownhill(ant, _waterField))
                return;
            EndWaterTrip(ant);
            Hold(ant);
        }

        bool TakeAdjacentWater(Ant ant)
        {
            for (int k = 0; k < 8; k++)
            {
                int x = ant.X + AntNavigation.Dx[k], y = ant.Y + AntNavigation.Dy[k];
                if (_grid.InBounds(x, y) && !WaterClaimedByOther(ant, _grid.ToIndex(x, y)) && TakeWater(ant, x, y))
                    return true;
            }
            return false;
        }

        /// <summary>Tira o bloco de água vizinho em (<paramref name="x"/>, <paramref name="y"/>), se ainda houver água ali.</summary>
        bool TakeWater(Ant ant, int x, int y)
        {
            if (Mathf.Abs(x - ant.X) > 1 || Mathf.Abs(y - ant.Y) > 1 || !IsCollectableWater(x, y))
                return false;
            _grid.SetWater(x, y, false);
            WaterCollected++;
            Emit(SfxId.Drip, x, y);
            if (x != ant.X)
                ant.FacingX = x > ant.X ? 1 : -1;
            ant.State = AntState.CarryingWater;
            ant.WaterLoad = 1;
            ant.Cooldown = _settings.DropSeconds;
            ant.ClearSeek();
            // Água do mapa para a obra de uma baia (REQ-196, etapa 3): um bloco, na boca, direto para a baia.
            if (ant.StallWaterJob)
            {
                TakeStallWater(ant);
                return true;
            }
            if (WaterCapacity(ant) > 1)
                TakeMoreWater(ant);
            // Indo encher o depósito de água: UpdateStocking leva a água para lá; senão reserva o canteiro.
            if (ant.StoreTarget == StorageKind.None)
                PlanWaterDelivery(ant);
            return true;
        }

        /// <summary>
        /// Blocos de água que a formiga leva por viagem: a carregadora e a operária pelas linhas de carga de água (REQ-080), a
        /// lixeira pela WCR (REQ-102); as demais, 1.
        /// </summary>
        int WaterCapacity(Ant ant) =>
            ant.Role == AntRole.Carrier ? CarrierWaterLoad : ant.Role == AntRole.Worker ? WorkerWaterLoad
            : ant.Role == AntRole.Midden ? MiddenWaterLoad : 1;

        /// <summary>
        /// Quem leva mais de 1 (carregadora; operária com a linha de água) tira mais blocos de água do mapa encostados nela (a até 2 células, sem os reservados por outra), até a
        /// carga do papel e só o que o destino ainda aceita: as vagas do depósito na ordem de depósito, os canteiros esperando
        /// água na rega direta.
        /// </summary>
        void TakeMoreWater(Ant ant)
        {
            const int water = (int)StorageKind.Water;
            int wanted = ant.StoreTarget == StorageKind.Water ? _storeFree[water] - _storeIncoming[water] : _bedsAwaitingWater - _waterCarriers;
            int extra = Mathf.Min(WaterCapacity(ant) - 1, wanted);
            for (int i = 0; i < TakeMoreOffsets.Length && extra > 0; i++)
            {
                int x = ant.X + TakeMoreOffsets[i].x, y = ant.Y + TakeMoreOffsets[i].y;
                if (!_grid.InBounds(x, y) || !IsCollectableWater(x, y) || _waterClaims.Contains(_grid.ToIndex(x, y)))
                    continue;
                _grid.SetWater(x, y, false);
                WaterCollected++;
                ant.WaterLoad++;
                ant.Cooldown += _settings.DropSeconds;
                extra--;
            }
            if (ant.StoreTarget == StorageKind.Water)
                _storeIncoming[water] += ant.WaterLoad - 1;
            else
                _waterCarriers += ant.WaterLoad - 1;
        }

        /// <summary>
        /// Leva o bloco de água ao canteiro com planta reservado (ou, sem reserva, desce o campo dos canteiros) e o rega:
        /// ele começa a brotar.
        /// </summary>
        void UpdateCarryingWater(Ant ant)
        {
            // Nenhum canteiro na sala para regar (a sala foi apagada): a água volta ao mapa em vez de esperar para sempre.
            if (_activeBeds == 0)
            {
                // Com depósito de água, a água volta para ele em vez de voltar ao mapa.
                if (!TryStartStock(ant, StorageKind.Water))
                    PourOutWater(ant);
                return;
            }
            if (ant.SeekTarget < 0)
                PlanWaterDelivery(ant);
            if (FollowWaterPath(ant))
            {
                if (!ant.SeekArrived || TryWater(ant))
                    return;
                // O canteiro deixou de esperar água (foi apagado ou regado): procura outro.
                ant.ClearSeek();
            }
            int d = _waterBedField.Get(ant.X, ant.Y);
            if (d == 0)
            {
                if (!TryWater(ant))
                    Hold(ant); // outra formiga regou este: o próximo recálculo manda esta para outro
                return;
            }
            if (d != FlowField.Unreachable && StepDownhill(ant, _waterBedField))
                return;
            // Nenhum canteiro esperando água agora: com depósito, a água volta para ele (ordem nova, com vaga reservada);
            // sem depósito, espera com a água perto de casa.
            if (WaterDepot && TryStartStock(ant, StorageKind.Water))
                return;
            WanderHome(ant);
        }

        /// <summary>Despeja os blocos de água nas células livres vizinhas; o que não couber se perde.</summary>
        void PourOutWater(Ant ant)
        {
            int left = Mathf.Max(1, ant.WaterLoad);
            for (int k = 0; k < 8 && left > 0; k++)
            {
                int x = ant.X + AntNavigation.Dx[k], y = ant.Y + AntNavigation.Dy[k];
                if (!_grid.IsOpen(x, y))
                    continue;
                _grid.SetWater(x, y, true);
                left--;
            }
            ant.WaterLoad = 0;
            EndWaterTrip(ant);
            ant.Cooldown = _settings.DropSeconds;
        }

        /// <summary>Rega um canteiro com planta vizinho: o reservado por ela primeiro; nunca o reservado por outra.</summary>
        bool TryWater(Ant ant)
        {
            int w = _grid.Width;
            if (ant.SeekTarget >= 0 && WaterBed(ant, ant.SeekTarget % w, ant.SeekTarget / w))
                return true;
            for (int k = 0; k < 8; k++)
            {
                int x = ant.X + AntNavigation.Dx[k], y = ant.Y + AntNavigation.Dy[k];
                if (_grid.InBounds(x, y) && !WaterClaimedByOther(ant, _grid.ToIndex(x, y)) && WaterBed(ant, x, y))
                    return true;
            }
            return false;
        }

        bool WaterBed(Ant ant, int x, int y)
        {
            if (Mathf.Abs(x - ant.X) > 1 || Mathf.Abs(y - ant.Y) > 1 || _grid.GetBedStage(x, y) != BedStage.Planted)
                return false;
            _grid.SetBed(x, y, BedStage.Growing, NutrientCureSeconds);
            _bedsAwaitingWater = Mathf.Max(0, _bedsAwaitingWater - 1);
            if (x != ant.X)
                ant.FacingX = x > ant.X ? 1 : -1;
            ant.Cooldown = _settings.DropSeconds;
            // Com mais água na boca (carregadora), segue para o próximo canteiro; sem nenhum esperando, UpdateCarryingWater a
            // devolve ao depósito.
            if (ant.WaterLoad > 1)
            {
                ant.WaterLoad--;
                ant.ClearSeek();
                PlanWaterDelivery(ant);
                return true;
            }
            ant.WaterLoad = 0;
            EndWaterTrip(ant);
            return true;
        }
    }
}
