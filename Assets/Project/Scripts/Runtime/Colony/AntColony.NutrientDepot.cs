using System.Collections.Generic;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Depósito de nutrientes (REQ-115, pedido do desenvolvedor em 2026-12-05): com ele pintado e a seção ativa, o nutriente
    /// pronto (dos canteiros, da sala de folhas, o que caiu da boca) vai primeiro para o depósito e a rainha só é alimentada
    /// com o que está guardado. Sem depósito, ou com ele cheio ou parado, as formigas levam direto à rainha, como antes. O
    /// nutriente guardado continua na camada de nutrientes da grade (<see cref="PixelGrid.HasNutrient"/>): um por célula.
    /// Ver StorageGuide, "Depósito de nutrientes".
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Nutrientes fora do depósito de nutrientes (origens do campo de quem os guarda).</summary>
        readonly List<int> _looseNutrientSources = new List<int>();
        /// <summary>Nutrientes que alimentam a rainha: só os guardados, quando o depósito recebe; senão, todos.</summary>
        readonly List<int> _queenNutrientSources = new List<int>();
        FlowField _nutrientStockField;
        bool _nutrientStockFieldIdle = true;

        /// <summary>O depósito recebe o comum (pintado, seção ativa, com vaga e pela lista): a rainha só come o comum guardado nele.</summary>
        bool _nutrientDepotFeeds;
        /// <summary>O depósito recebe o melhor (REQ-149, lista própria): a rainha só come o melhor guardado nele.</summary>
        bool _richDepotFeeds;

        /// <summary>O depósito recebe este tipo de nutriente nesta rodada.</summary>
        bool DepotFeeds(bool rich) => rich ? _richDepotFeeds : _nutrientDepotFeeds;
        /// <summary>Nutrientes que a rainha pode receber (os das origens do campo dela), na última rodada de campos.</summary>
        int _queenNutrientCount;
        /// <summary>Nutrientes fora do depósito, na última rodada de campos.</summary>
        int _looseNutrientCount;
        /// <summary>Formigas indo buscar nutriente para guardar e nutrientes na boca indo ao depósito (contados no Tick).</summary>
        int _nutrientStockers, _nutrientStockLoad;

        /// <summary>Nutrientes guardados no depósito de nutrientes.</summary>
        public int NutrientDepotStock => DepotStock(StorageKind.Nutrients);

        /// <summary>
        /// Separa os nutrientes prontos (<paramref name="ready"/>, os caminháveis) entre os do depósito e os de fora, monta o
        /// campo de quem guarda e devolve em <see cref="_queenNutrientSources"/> as origens do campo da rainha. Roda depois de
        /// <see cref="BuildStorageFields"/>, que contou as vagas do depósito.
        /// </summary>
        void SplitNutrientSources(List<int> ready)
        {
            int w = _grid.Width;
            _looseNutrientSources.Clear();
            _queenNutrientSources.Clear();
            // REQ-116: o depósito só recebe se a lista de destinos do nutriente o põe antes da rainha (ou a rainha está desligada);
            // com a rainha desligada, ninguém a alimenta.
            bool depotOpen = StockOpen(StorageKind.Nutrients) && _storeFree[(int)StorageKind.Nutrients] > 0;
            _nutrientDepotFeeds = NutrientDepotRouted && depotOpen;
            // REQ-149: o nutriente melhor segue a lista dele (depósito e rainha), independente da do comum.
            _richDepotFeeds = RichDepotRouted && depotOpen;
            // REQ-117: com a cozinha antes da rainha, os nutrientes comuns que as estações pedem ficam fora do campo dela.
            int reserve = KitchenNutrientReserve;
            foreach (int i in ready)
            {
                int x = i % w, y = i / w;
                bool inDepot = _grid.GetStorageRoom(x, y) == StorageKind.Nutrients;
                bool rich = _grid.IsRichNutrient(x, y);
                bool feeds = DepotFeeds(rich);
                if (!inDepot && feeds)
                    _looseNutrientSources.Add(i);
                if (!QueenTakes(rich) || feeds && !inDepot)
                    continue;
                if (reserve > 0 && StoveCanTakeNutrient(x, y))
                {
                    reserve--;
                    continue;
                }
                _queenNutrientSources.Add(i);
            }
            BuildStoveNutrientField(ready);
            _looseNutrientCount = _looseNutrientSources.Count;
            _queenNutrientCount = _queenNutrientSources.Count;
            if (_looseNutrientSources.Count > 0)
            {
                _nutrientStockField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_nutrientStockField, _looseNutrientSources);
                _nutrientStockFieldIdle = false;
            }
            else if (!_nutrientStockFieldIdle)
            {
                _nutrientStockField.Invalidate();
                _nutrientStockFieldIdle = true;
            }
        }

        /// <summary>
        /// A formiga pode pegar o nutriente da célula: quem guarda pega só os de fora que o depósito recebe; quem alimenta a
        /// rainha, só os que ela recebe, e guardados quando o depósito recebe aquele tipo (REQ-149: cada tipo pela sua lista).
        /// </summary>
        bool CanTakeNutrient(Ant ant, int x, int y)
        {
            bool inDepot = _grid.GetStorageRoom(x, y) == StorageKind.Nutrients;
            bool rich = _grid.IsRichNutrient(x, y);
            if (ant.StoreTarget == StorageKind.Nutrients)
                return !inDepot && DepotFeeds(rich);
            return QueenTakes(rich) && (!DepotFeeds(rich) || inDepot);
        }

        /// <summary>Campo que a formiga segue até um nutriente: o dos de fora (guardando) ou o da rainha.</summary>
        FlowField NutrientFieldOf(Ant ant) =>
            ant.StoreTarget == StorageKind.Nutrients ? (_nutrientStockFieldIdle ? null : _nutrientStockField) : _nutrientField;

        /// <summary>
        /// Ociosa: com o depósito recebendo, vai buscar um nutriente de fora para guardar, se há mais nutrientes e vagas do que
        /// formigas já nisso e a seção do depósito aceita mais uma.
        /// </summary>
        bool TryStartNutrientStock(Ant ant)
        {
            const int k = (int)StorageKind.Nutrients;
            if (_nutrientStockFieldIdle || ReferenceEquals(ant, Queen) && QueenJob == QueenJob.Nest)
                return false;
            if (_looseNutrientCount <= _nutrientStockers || _storeFree[k] <= _nutrientStockers + _nutrientStockLoad)
                return false;
            if (StockSectionRoom(StorageKind.Nutrients) <= 0)
                return false;
            if (_nutrientStockField.Get(ant.X, ant.Y) == FlowField.Unreachable || _putFields[k].Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ant.State = AntState.Fetching;
            ant.StoreTarget = StorageKind.Nutrients;
            _nutrientStockers++;
            UpdateFetching(ant);
            return true;
        }

        /// <summary>
        /// Leva os nutrientes da boca ao depósito: desce o campo das vagas e, chegando, põe um em cada vaga em volta. Sem vaga
        /// alcançável (encheu, parou, apagaram o depósito), segue para a rainha, o destino de quando não há depósito.
        /// </summary>
        void UpdateNutrientStocking(Ant ant)
        {
            const int k = (int)StorageKind.Nutrients;
            FlowField field = _storeFieldIdle[k] ? null : _putFields[k];
            int d = field == null || !StockOpen(StorageKind.Nutrients) ? FlowField.Unreachable : field.Get(ant.X, ant.Y);
            if (d == FlowField.Unreachable)
            {
                ant.StoreTarget = StorageKind.None;
                if (!QueenTakesLoad(ant))
                {
                    // Rainha desligada na aba Destinos (REQ-116): larga a carga ali mesmo, como nutriente solto.
                    DropNutrientLoad(ant);
                    ant.State = AntState.Idle;
                }
                return;
            }
            if (d <= 1)
            {
                PutNutrientsNear(ant);
                if (ant.NutrientLoad <= 0)
                {
                    ant.NutrientLoad = 0;
                    ant.RichLoad = 0;
                    ant.StoreTarget = StorageKind.None;
                    ant.State = AntState.Idle;
                    return;
                }
            }
            if (d > 0 && StepDownhill(ant, field))
                return;
            // Vagas em volta ocupadas e o campo ainda não refeito: espera a próxima rodada.
            Hold(ant);
        }

        /// <summary>A rainha recebe toda a carga da boca (os comuns e os melhores, cada um pela sua lista).</summary>
        bool QueenTakesLoad(Ant ant) =>
            (ant.RichLoad <= 0 || RichQueenRouted) && (ant.NutrientLoad <= ant.RichLoad || QueenRouted);

        /// <summary>Põe a carga nas vagas do depósito na célula da formiga, nas 8 vizinhas e nas de até <see cref="TakeMoreReach"/> células.</summary>
        void PutNutrientsNear(Ant ant)
        {
            for (int k = -1; k < 8 + TakeMoreOffsets.Length && ant.NutrientLoad > 0; k++)
            {
                int x, y;
                if (k < 0)
                {
                    x = ant.X;
                    y = ant.Y;
                }
                else if (k < 8)
                {
                    x = ant.X + AntNavigation.Dx[k];
                    y = ant.Y + AntNavigation.Dy[k];
                }
                else
                {
                    x = ant.X + TakeMoreOffsets[k - 8].x;
                    y = ant.Y + TakeMoreOffsets[k - 8].y;
                }
                // O melhor (REQ-117) sai primeiro e continua melhor no depósito.
                if (!_grid.InBounds(x, y) || !IsPutSpot(x, y, StorageKind.Nutrients) || !_grid.PutNutrient(x, y, ant.RichLoad > 0))
                    continue;
                TakeRichFromLoad(ant);
                ant.NutrientLoad--;
                ant.Cooldown += _settings.DropSeconds;
            }
        }

        /// <summary>Conta quem está guardando nutrientes (no começo do Tick).</summary>
        void CountNutrientStock(Ant ant)
        {
            if (ant.StoreTarget != StorageKind.Nutrients)
                return;
            if (ant.State == AntState.Fetching)
                _nutrientStockers++;
            else if (ant.State == AntState.Delivering)
                _nutrientStockLoad += Mathf.Max(1, ant.NutrientLoad);
        }
    }
}
