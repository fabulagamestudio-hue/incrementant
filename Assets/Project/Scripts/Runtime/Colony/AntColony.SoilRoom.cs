using Fabula.Incrementant.Audio;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Área de resíduos de areia e água em terra fofa (<see cref="WasteMode.SandWaterToSoil"/>; REQ-120, pedido do
    /// desenvolvedor em 2026-12-06): o caminho de volta da terra em areia e água. A área recebe areia e água como itens
    /// guardados; cada areia, com uma água da mesma área, vira 1 terra fofa solta depois de um tempo (a água some). A terra fofa
    /// segue a logística dos itens soltos (canteiros, obra, depósito de construção, despejo). Guia: <c>Colony/RaidGuide.md</c> ("Areia e água em terra fofa").
    /// </summary>
    public sealed partial class AntColony
    {
        // Areia e água guardadas na área (contadas na rodada dos campos).
        int _soilSand, _soilWater;
        // A caminho (na mão, na boca ou indo buscar) e quem saiu para buscar no depósito ou no chão (recontados a cada Tick).
        int _soilSandIncoming, _soilWaterIncoming, _soilTakers;
        // Campos até a areia e a água que podem ir para a área (depósitos e soltas), só enquanto a área pede cada uma.
        FlowField _soilSandField, _soilWaterField;
        bool _soilSandIdle = true, _soilWaterIdle = true;

        /// <summary>Areias guardadas na área esperando uma água.</summary>
        public int SoilRoomSand => _soilSand;

        /// <summary>Águas guardadas na área esperando uma areia.</summary>
        public int SoilRoomWater => _soilWater;

        /// <summary>Terras fofas feitas de areia e água desde o começo do mapa (não vai para o save).</summary>
        public int SoilMixed { get; private set; }

        int SoilSandTotal => _soilSand + _soilSandIncoming;
        int SoilWaterTotal => _soilWater + _soilWaterIncoming;

        /// <summary>Vagas livres da área ainda sem dona (as que vão sendo levadas ocupam uma cada).</summary>
        int SoilFreeSpots => _wasteSpots[SoilMode] - _wasteCarriers[SoilMode] - _soilTakers;

        /// <summary>
        /// A área pede areia: até metade das células, e sobrando vaga para ela e para a água de cada areia que ainda não tem a
        /// sua. Sem a reserva da água, a área enchia de areia e travava. Desligada na lista da areia, não pede.
        /// </summary>
        bool SoilWantsSand =>
            Routing.IsEnabled(RouteTarget.SoilRoomSand) && !_wasteFieldIdle[SoilMode] && SoilSandTotal < Mathf.Max(1, _wasteRoomCells[SoilMode] / 2) &&
            SoilFreeSpots - Mathf.Max(0, SoilSandTotal - SoilWaterTotal) >= 2;

        /// <summary>A área pede água: só para a areia que já está nela ou a caminho, e com vaga (e ligada na lista da água).</summary>
        bool SoilWantsWater => Routing.IsEnabled(RouteTarget.SoilRoomWater) && !_wasteFieldIdle[SoilMode] && SoilWaterTotal < SoilSandTotal && SoilFreeSpots >= 1;

        void CountSoilInput(byte item)
        {
            if (item == StoredItems.Sand)
                _soilSand++;
            else if (item == StoredItems.Water)
                _soilWater++;
        }

        /// <summary>A formiga leva água na boca para a área (não areia na mão).</summary>
        static bool IsSoilWaterTrip(Ant ant) => ant.FarmItem == StoredItems.Water && ant.CarriedCount == 0;

        void CountSoilCarrier(Ant ant)
        {
            if (ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.SoilRoom)
            {
                _soilTakers++;
                if (ant.FarmItem == StoredItems.Water)
                    _soilWaterIncoming++;
                else
                    _soilSandIncoming++;
            }
            else if (ant.State == AntState.CarryingWaste && ant.WasteTarget == SoilMode)
            {
                if (IsSoilWaterTrip(ant))
                    _soilWaterIncoming += Mathf.Max(1, ant.WaterLoad);
                else
                    _soilSandIncoming += Mathf.Max(1, ant.CarriedCount);
            }
        }

        // ---------------------------------------------------------------- campos

        /// <summary>
        /// Campos até a areia e a água guardadas ou soltas (fora dos cochos e da conversão), só com pedido da área. Pela lista de
        /// destinos: com a cozinha antes e pedindo o mesmo item, a área espera; com o depósito antes, ela não tira dele.
        /// </summary>
        void BuildSoilItemFields()
        {
            BuildSoilItemField(StoredItems.Sand, SoilWantsSand && !KitchenFirst(StoredItems.Sand), ref _soilSandField, ref _soilSandIdle);
            BuildSoilItemField(StoredItems.Water, SoilWantsWater && !KitchenFirst(StoredItems.Water), ref _soilWaterField, ref _soilWaterIdle);
        }

        static RouteTarget SoilRouteOf(byte item) => item == StoredItems.Water ? RouteTarget.SoilRoomWater : RouteTarget.SoilRoomSand;

        /// <summary>A cozinha (ligada) vem antes da área na lista do item e tem estação pedindo ele para cozinhar.</summary>
        bool KitchenFirst(byte item)
        {
            RouteTarget kitchen = KitchenRouteOf(item);
            return Routing.IsEnabled(kitchen) && Routing.Before(kitchen, SoilRouteOf(item)) &&
                   (item == StoredItems.Water ? _stoveWantsWater : _stoveWantsSand);
        }

        void BuildSoilItemField(byte item, bool wanted, ref FlowField field, ref bool idle)
        {
            if (wanted)
            {
                CollectFarmItems(item, _sources);
                // Fora o que está no depósito, se ele vem antes da área na lista.
                int w = _grid.Width, kept = 0;
                RouteTarget route = SoilRouteOf(item);
                for (int i = 0; i < _sources.Count; i++)
                {
                    int cell = _sources[i];
                    if (RouteTakes(route, item, cell % w, cell / w))
                        _sources[kept++] = cell;
                }
                _sources.RemoveRange(kept, _sources.Count - kept);
            }
            if (!wanted || _sources.Count == 0)
            {
                _sources.Clear();
                if (!idle)
                {
                    field.Invalidate();
                    idle = true;
                }
                return;
            }
            idle = false;
            field ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            UpdateField(field, _sources);
            _sources.Clear();
        }

        FlowField SoilItemField(byte item) =>
            item == StoredItems.Water ? (_soilWaterIdle ? null : _soilWaterField) : (_soilSandIdle ? null : _soilSandField);

        // ---------------------------------------------------------------- abastecer

        /// <summary>
        /// Ociosa da seção de resíduos: busca a água (primeiro, para fechar um par) ou a areia que a área pede, no depósito ou
        /// solta no chão, e a leva para lá.
        /// </summary>
        bool TryStartSoilRoomSupply(Ant ant)
        {
            if (_wasteFieldIdle[SoilMode] || !SectionAllows(WorkSection.SoilRoom, ant) ||
                WasteDistance(SoilMode, ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            if (SoilWantsWater && TryStartSoilTake(ant, StoredItems.Water))
                return true;
            return SoilWantsSand && TryStartSoilTake(ant, StoredItems.Sand);
        }

        bool TryStartSoilTake(Ant ant, byte item)
        {
            FlowField field = SoilItemField(item);
            if (field == null || field.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ReleaseDumpSide(ant);
            ant.FarmItem = item;
            ant.State = AntState.TakingStored;
            ant.StoreUse = StoreUse.SoilRoom;
            ant.StoreTarget = StorageKind.None;
            // Conta já neste passo, para as formigas que decidem depois não buscarem a mesma falta.
            CountSoilCarrier(ant);
            UpdateTaking(ant);
            return true;
        }

        /// <summary>A areia na mão (cavada ou solta) vai para a área, se ela pede e tem caminho (antes do depósito de areia).</summary>
        bool TryStartSoilRoomSand(Ant ant)
        {
            if (!IsSand(ant.Carried) || !SoilWantsSand || !SectionAllows(WorkSection.SoilRoom, ant) ||
                WasteDistance(SoilMode, ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ReleaseDumpSide(ant);
            ant.FarmItem = StoredItems.None;
            ant.State = AntState.CarryingWaste;
            ant.WasteTarget = SoilMode;
            _wasteCarriers[SoilMode]++;
            CountSoilCarrier(ant);
            return true;
        }

        /// <summary>Pega a areia ou a água do pedido (<see cref="TryPickStored"/>): guardada ou solta, fora dos cochos e da conversão.</summary>
        bool TryPickSoilRoomItem(Ant ant, int x, int y, byte item)
        {
            if (item != ant.FarmItem || !TakesFarmItem(item, x, y) || !RouteTakes(SoilRouteOf(item), item, x, y))
                return false;
            byte shade = _grid.GetStoredShade(x, y);
            _grid.SetStored(x, y, StoredItems.None);
            Emit(SfxId.Dig, x, y);
            if (x != ant.X)
                ant.FacingX = x > ant.X ? 1 : -1;
            ant.Cooldown = _settings.DropSeconds;
            ant.StoreUse = StoreUse.None;
            // A água vai na boca, como a da fazendeira; a areia, na mão.
            if (item != StoredItems.Water)
                ant.PickUp(CellMaterial.Sand, shade, _grid.ToIndex(x, y));
            ant.WaterLoad = item == StoredItems.Water ? 1 : 0;
            ant.ReturningSoil = false;
            TakeMoreSoilItems(ant, item);
            ant.State = AntState.CarryingWaste;
            ant.WasteTarget = SoilMode;
            return true;
        }

        /// <summary>
        /// A carregadora pega mais areias (na mão) ou águas (na boca) em volta, até <see cref="TakeMoreReach"/> células, até a
        /// carga dela (<see cref="CarryCapacityOf"/>) e só quantas a área ainda pede (pedido do desenvolvedor em 2026-12-07). As contas da área já
        /// incluem o primeiro item dela (<see cref="CountSoilCarrier"/>); cada item a mais ocupa mais uma vaga e, sendo areia,
        /// precisa da vaga da água dele, como em <see cref="SoilWantsSand"/>.
        /// </summary>
        void TakeMoreSoilItems(Ant ant, byte item)
        {
            if (ant.Role != AntRole.Carrier)
                return;
            bool water = item == StoredItems.Water;
            int sand = SoilSandTotal, wet = SoilWaterTotal, free = SoilFreeSpots, sandLimit = Mathf.Max(1, _wasteRoomCells[SoilMode] / 2);
            int extra = 0;
            int capacity = CarryCapacityOf(ant, item);
            while (extra < capacity - 1)
            {
                int n = extra + 1;
                bool fits = water
                    ? wet + n <= sand && free - n >= 0
                    : sand + n <= sandLimit && free - n - Mathf.Max(0, sand + n - wet) >= 0;
                if (!fits)
                    break;
                extra = n;
            }
            RouteTarget route = SoilRouteOf(item);
            for (int i = 0; i < TakeMoreOffsets.Length && extra > 0; i++)
            {
                int x = ant.X + TakeMoreOffsets[i].x, y = ant.Y + TakeMoreOffsets[i].y;
                if (!_grid.InBounds(x, y) || _grid.GetStored(x, y) != item || !TakesFarmItem(item, x, y) || !RouteTakes(route, item, x, y))
                    continue;
                byte shade = _grid.GetStoredShade(x, y);
                _grid.SetStored(x, y, StoredItems.None);
                if (water)
                    ant.WaterLoad++;
                else
                    ant.PickUp(CellMaterial.Sand, shade, _grid.ToIndex(x, y));
                ant.Cooldown += _settings.DropSeconds;
                extra--;
            }
        }

        /// <summary>Desce o campo das vagas da área e põe a areia ou a água numa vaga ao lado. Sem caminho, desiste.</summary>
        void UpdateCarryingSoilInput(Ant ant)
        {
            bool water = IsSoilWaterTrip(ant);
            if (!water && !IsSand(ant.Carried))
            {
                ant.FarmItem = StoredItems.None;
                StartDelivery(ant);
                return;
            }
            int d = WasteDistance(SoilMode, ant.X, ant.Y);
            if (d == FlowField.Unreachable)
            {
                GiveUpSoilInput(ant, water);
                return;
            }
            if (d <= 1 && TryPlaceSoilInput(ant, water))
                return;
            if (d > 0 && StepDownhill(ant, _wasteFields[SoilMode]))
                return;
            // No ponto, mas outra formiga já o ocupou: espera o campo ser refeito.
            Hold(ant);
        }

        /// <summary>
        /// A área sumiu, encheu ou ficou sem caminho: a água volta ao depósito de água, ou fica no chão como item solto
        /// (<see cref="ReturnWaterLoad"/>); a areia buscada para a área volta ao depósito de areia ou fica no chão
        /// (<see cref="ReturnHeldItem"/>; pedido do desenvolvedor em 2026-12-07); a areia cavada segue o caminho de sempre.
        /// </summary>
        void GiveUpSoilInput(Ant ant, bool water)
        {
            bool fetched = ant.FarmItem == StoredItems.Sand;
            ant.FarmItem = StoredItems.None;
            if (!water)
            {
                if (fetched)
                {
                    ReturnHeldItem(ant);
                    return;
                }
                ant.State = AntState.Carrying;
                StartDelivery(ant);
                return;
            }
            ReturnWaterLoad(ant, ant.WaterLoad);
        }

        bool TryPlaceSoilInput(Ant ant, bool water)
        {
            for (int k = -1; k < 8; k++)
            {
                int x = k < 0 ? ant.X : ant.X + AntNavigation.Dx[k];
                int y = k < 0 ? ant.Y : ant.Y + AntNavigation.Dy[k];
                if (!IsWasteSpot(x, y) || _grid.GetWasteKind(x, y) != SoilMode)
                    continue;
                if (!_grid.SetStored(x, y, water ? StoredItems.Water : StoredItems.Sand, water ? (byte)128 : ant.CarriedShade))
                    continue;
                Emit(SfxId.Drop, x, y);
                WasteDeposited++;
                ant.Cooldown = _settings.DropSeconds;
                if (x != ant.X)
                    ant.FacingX = x > ant.X ? 1 : -1;
                if (water)
                {
                    _soilWater++;
                    // Sobrou água na boca (a carregadora pegou várias): a próxima vai para outra vaga.
                    if (--ant.WaterLoad > 0)
                        return true;
                    ant.WaterLoad = 0;
                    ant.FarmItem = StoredItems.None;
                    ant.State = AntState.Idle;
                    return true;
                }
                _soilSand++;
                TrackWaste(x, y);
                ant.DropTop();
                // Sobrou areia na mão: a próxima vai para outra vaga. A buscada para a área (a carregadora pegou várias, e a
                // área já contava com elas) segue enquanto houver vaga; a cavada, só se a área ainda pede; senão, a entrega normal.
                if (ant.CarriedCount == 0)
                {
                    ant.FarmItem = StoredItems.None;
                    ant.State = AntState.Idle;
                }
                else if (ant.FarmItem != StoredItems.Sand && !SoilWantsSand)
                {
                    ant.FarmItem = StoredItems.None;
                    ant.State = AntState.Carrying;
                    StartDelivery(ant);
                }
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- conversão

        /// <summary>
        /// A areia em (<paramref name="x"/>, <paramref name="y"/>) gasta a água mais perto da mesma área e vira 1 terra fofa
        /// solta na própria célula. Sem água, nada muda e devolve false (tenta de novo depois).
        /// </summary>
        bool TryMixSoil(int x, int y)
        {
            int water = NearestSoilWater(x, y);
            if (water < 0)
                return false;
            int w = _grid.Width;
            byte shade = _grid.GetStoredShade(x, y);
            _grid.SetStored(water % w, water / w, StoredItems.None);
            _grid.SetStored(x, y, StoredItems.None);
            _grid.SetStored(x, y, StoredItems.Of(CellMaterial.Spoil), shade);
            _soilSand = Mathf.Max(0, _soilSand - 1);
            _soilWater = Mathf.Max(0, _soilWater - 1);
            SoilMixed++;
            Emit(SfxId.Bubble, x, y);
            return true;
        }

        /// <summary>Célula com água guardada da mesma área de terra fofa, da mais perto para a mais longe (em xadrez); -1 sem.</summary>
        int NearestSoilWater(int x, int y)
        {
            for (int r = 1; r <= RemainsLeafReach; r++)
            for (int dy = r; dy >= -r; dy--)
            for (int dx = -r; dx <= r; dx++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r)
                    continue;
                int lx = x + dx, ly = y + dy;
                if (_grid.InBounds(lx, ly) && _grid.IsWasteRoom(lx, ly) && _grid.GetWasteKind(lx, ly) == SoilMode &&
                    _grid.GetStored(lx, ly) == StoredItems.Water)
                    return _grid.ToIndex(lx, ly);
            }
            return -1;
        }
    }
}
