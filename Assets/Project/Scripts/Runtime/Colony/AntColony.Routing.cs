using Fabula.Incrementant.World;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Destinos dos recursos (REQ-116): aplica a lista de <see cref="ResourceRouting"/> à terra cavada, à terra da pilha de
    /// fora e ao nutriente pronto. Ver StorageGuide, "Destinos dos recursos".
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Destinos de cada recurso (ordem e ligado/desligado). Vai para o save (versão 37).</summary>
        public ResourceRouting Routing { get; } = new ResourceRouting();

        /// <summary>Versão da lista na última rodada dos campos dos depósitos (mudar a lista pede uma rodada nova).</summary>
        int _builtRoutingVersion = -1;

        /// <summary>A lista mudou desde a última rodada: sem isso, ligar ou mover um destino esperava outra mudança no mapa.</summary>
        bool RoutingStale => Routing.Version != _builtRoutingVersion;

        /// <summary>O destino existe na colônia agora (sala pintada); a obra e a rainha sempre existem.</summary>
        public bool RouteExists(RouteTarget target)
        {
            switch (target)
            {
                case RouteTarget.BlockDepot: return BlockDepot;
                case RouteTarget.DirtRoom: return _wasteRoomCells[DirtMode] > 0;
                case RouteTarget.NutrientDepot:
                case RouteTarget.RichDepot: return HasDepot(StorageKind.Nutrients);
                case RouteTarget.Kitchen:
                case RouteTarget.KitchenSand:
                case RouteTarget.KitchenWater: return BuiltStoves > 0;
                case RouteTarget.SoilRoomSand:
                case RouteTarget.SoilRoomWater: return _wasteRoomCells[SoilMode] > 0;
                case RouteTarget.SandDepot: return HasDepot(StorageKind.Sand);
                case RouteTarget.WaterDepot: return HasDepot(StorageKind.Water);
                default: return true;
            }
        }

        /// <summary>
        /// Terra (e o que vai ao depósito de construção) na mão, depois dos pedidos marcados (fortificar, reparo): segue a lista
        /// da terra. Areia e serapilheira vão ao depósito delas logo depois da obra, como antes, ou antes do primeiro depósito se a
        /// obra vier depois. <c>false</c>: nenhum destino aceitou (vai ao despejo).
        /// </summary>
        bool TryRouteSoil(Ant ant)
        {
            bool ownDepotTried = false;
            foreach (RouteTarget target in Routing.Order(RouteResource.Soil))
            {
                if (target != RouteTarget.Build && !ownDepotTried)
                {
                    ownDepotTried = true;
                    if (TryStartOwnDepot(ant))
                        return true;
                }
                if (!Routing.IsEnabled(target))
                    continue;
                switch (target)
                {
                    case RouteTarget.Build:
                        if (TryStartCribSoil(ant) || TryStartDeskFresh(ant) || TryStartStallFresh(ant) || TryStartBedSoil(ant) || TryStartBuildDelivery(ant))

                            return true;
                        break;
                    case RouteTarget.BlockDepot:
                        if (BlockDepot && IsBlockDepotItem(ant.Carried) && TryStartStock(ant, StorageKind.Blocks))
                            return true;
                        break;
                    case RouteTarget.DirtRoom:
                        // Modo terra → água da área de resíduos (com vaga para a areia).
                        if (TryStartWaste(ant, dirt: true))
                            return true;
                        break;
                }
            }
            return !ownDepotTried && TryStartOwnDepot(ant);
        }

        /// <summary>
        /// Areia à área de areia e água em terra fofa, se ela pede (REQ-120), e ao depósito de areia (a comida dos pulgões), na
        /// ordem da lista da areia (cada um só se ligado; a cozinha não recebe na mão, ela busca); serapilheira ao dela; sem eles
        /// (ou cheios), seguem como terra.
        /// </summary>
        bool TryStartOwnDepot(Ant ant)
        {
            if (IsSand(ant.Carried))
                return Routing.Before(RouteTarget.SandDepot, RouteTarget.SoilRoomSand)
                    ? TryStartSandStock(ant) || TryStartSoilRoomSand(ant)
                    : TryStartSoilRoomSand(ant) || TryStartSandStock(ant);
            return ant.Carried == CellMaterial.Litter && LitterDepot && TryStartStock(ant, StorageKind.Litter);
        }

        bool TryStartSandStock(Ant ant) => SandDepot && TryStartStock(ant, StorageKind.Sand);

        /// <summary>Depósito de construção pintado e ligado na lista da terra (a sobra de obra e canteiro só volta a ele assim).</summary>
        bool BlockDepotRouted => BlockDepot && Routing.IsEnabled(RouteTarget.BlockDepot);

        /// <summary>Terra da pilha de fora: ao depósito de construção e à sala TA, na ordem da lista (cada um só se ligado).</summary>
        bool TryStartPileRestock(Ant ant) =>
            Routing.Before(RouteTarget.DirtRoom, RouteTarget.BlockDepot)
                ? TryStartWasteRestock(ant) || TryStartRestock(ant)
                : TryStartRestock(ant) || TryStartWasteRestock(ant);

        /// <summary>
        /// O depósito de nutrientes recebe pela lista: ligado, com a rainha desligada ou depois dele. Com a rainha antes, ela
        /// come tudo (inclusive o guardado) e o depósito só esvazia.
        /// </summary>
        bool NutrientDepotRouted =>
            Routing.IsEnabled(RouteTarget.NutrientDepot) &&
            (!Routing.IsEnabled(RouteTarget.Queen) || Routing.Before(RouteTarget.NutrientDepot, RouteTarget.Queen));

        /// <summary>A rainha recebe nutriente comum (destino ligado).</summary>
        bool QueenRouted => Routing.IsEnabled(RouteTarget.Queen);

        /// <summary>O depósito de nutrientes recebe o nutriente melhor pela lista dele (REQ-149), na mesma regra do comum.</summary>
        bool RichDepotRouted =>
            Routing.IsEnabled(RouteTarget.RichDepot) &&
            (!Routing.IsEnabled(RouteTarget.RichQueen) || Routing.Before(RouteTarget.RichDepot, RouteTarget.RichQueen));

        /// <summary>A rainha recebe o nutriente melhor (REQ-149), independente da lista do comum.</summary>
        bool RichQueenRouted => Routing.IsEnabled(RouteTarget.RichQueen);

        /// <summary>A rainha recebe este tipo de nutriente.</summary>
        bool QueenTakes(bool rich) => rich ? RichQueenRouted : QueenRouted;

        /// <summary>A rainha recebe o cogumelo luminoso como nutriente (pedido do desenvolvedor em 2026-12-09; começa desligado).</summary>
        bool MushroomQueenRouted => Routing.IsEnabled(RouteTarget.MushroomQueen);

        /// <summary>Alguém leva nutriente à rainha (comum ou melhor ligado na lista).</summary>
        bool QueenFedAtAll => QueenRouted || RichQueenRouted;

        // ---------------------------------------------------------------- areia e água (pedido do desenvolvedor em 2026-12-06)

        /// <summary>
        /// Depósito de areia ou de água desligado na lista: ninguém o enche, como com a seção dele parada (o que viria segue o
        /// caminho de quando não há depósito); quem consome continua pegando o que está guardado.
        /// </summary>
        bool DepotRoutedOff(StorageKind kind) =>
            kind == StorageKind.Sand ? !Routing.IsEnabled(RouteTarget.SandDepot)
            : kind == StorageKind.Water && !Routing.IsEnabled(RouteTarget.WaterDepot);

        /// <summary>
        /// O consumidor (cozinha ou área de terra fofa) pode tirar o item desta célula: solto, sempre; guardado no depósito do
        /// tipo, só se o depósito (ligado) não vem antes dele na lista. Com o depósito na frente, ele fica com o que tem.
        /// </summary>
        bool RouteTakes(RouteTarget consumer, byte item, int x, int y) =>
            _grid.GetStorageRoom(x, y) != StoredItems.KindOf(item) || RouteTakesFromDepot(consumer);

        /// <summary>O consumidor de areia ou água tira do depósito do tipo: o depósito está desligado ou vem depois dele.</summary>
        bool RouteTakesFromDepot(RouteTarget consumer)
        {
            RouteTarget depot = ResourceRouting.ResourceOf(consumer) == RouteResource.Water ? RouteTarget.WaterDepot : RouteTarget.SandDepot;
            return !Routing.IsEnabled(depot) || Routing.Before(consumer, depot);
        }
    }
}
