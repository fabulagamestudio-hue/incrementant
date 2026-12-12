using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Pincel Reparar (pedido do desenvolvedor em 2026-10-26): dentro da marca de reparo (<see cref="PixelGrid.IsRepairMarked"/>),
    /// todo bloco sólido com dano (<see cref="PixelGrid.GetDamage"/>: golpes largados no meio ou a água parada numa obra da
    /// superfície) e sem marca de cavar é um alvo. A formiga leva um grão de areia até o lado dele e o dano zera
    /// (<see cref="PixelGrid.ClearDamage"/>). A areia vem do depósito de areia ou solta (a mesma da fazendeira) e também da
    /// areia recém-cavada, que passa no reparo antes de ir ao depósito ou ao despejo. Seção Construção.
    /// </summary>
    public sealed partial class AntColony
    {
        // Lugares de onde reparar (vizinhos caminháveis dos alvos), montados na etapa dos depósitos.
        readonly List<int> _repairSiteSources = new List<int>();
        readonly HashSet<int> _repairSourceSet = new HashSet<int>();
        FlowField _repairSiteField;
        FlowField _repairSandField;
        bool _repairSiteIdle = true;
        bool _repairSandIdle = true;
        int _builtRepairVersion = -1;
        // Alvos e grãos de areia ao alcance (última rodada de campos) e quem está buscando ou levando a areia (contados no passo).
        int _repairSites, _repairSandItems;
        int _repairTakers, _repairHaulers;

        /// <summary>Blocos com dano que a areia já reparou desde o começo do mapa (não vai para o save).</summary>
        public int RepairedBlocks { get; private set; }

        /// <summary>Blocos marcados para reparo esperando areia agora (última rodada de campos).</summary>
        public int RepairSites => _repairSites;

        /// <summary>Uma marca de reparo ganhou ou perdeu um alvo desde a última rodada de campos.</summary>
        bool RepairStale => _grid.RepairVersion != _builtRepairVersion;

        /// <summary>Bloco sólido com dano, dentro da marca de reparo e sem marca de cavar (o que vai ser cavado não se repara).</summary>
        bool IsRepairTarget(int x, int y) =>
            _grid.IsRepairMarked(x, y) && _grid.IsSolid(x, y) && !_grid.IsMarked(x, y) && _grid.GetDamage(x, y) > 0f &&
            !CellMaterials.IsAnyPlant(_grid.Get(x, y));

        int RepairOpen => _repairSites - _repairHaulers - _repairTakers;

        void ResetRepairCounts()
        {
            _repairTakers = 0;
            _repairHaulers = 0;
        }

        void CountRepair(Ant ant)
        {
            if (ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.RepairSand)
                _repairTakers++;
            else if (ant.State == AntState.Repairing)
                _repairHaulers++;
        }

        // ---------------------------------------------------------------- campos

        /// <summary>
        /// Campos do reparo, na etapa dos depósitos: até os lugares ao lado dos alvos e até a areia que dá para levar (depósito
        /// de areia ou solta, fora dos cochos). Sem marca de reparo ou sem bloco com dano, não custam nada.
        /// </summary>
        void BuildRepairFields()
        {
            _builtRepairVersion = _grid.RepairVersion;
            _repairSites = 0;
            _repairSiteSources.Clear();
            _repairSourceSet.Clear();
            if (_grid.RepairMarkedCount > 0 && _grid.DamagedCount > 0)
            {
                int w = _grid.Width;
                foreach (int cell in _grid.DamagedCells)
                {
                    int x = cell % w, y = cell / w;
                    if (!IsRepairTarget(x, y))
                        continue;
                    bool reachable = false;
                    for (int k = -1; k < 8; k++)
                    {
                        int nx = k < 0 ? x : x + AntNavigation.Dx[k], ny = k < 0 ? y : y + AntNavigation.Dy[k];
                        if (!_grid.InBounds(nx, ny))
                            continue;
                        int n = _grid.ToIndex(nx, ny);
                        if (!_walkability.IsWalkableAt(n))
                            continue;
                        reachable = true;
                        if (_repairSourceSet.Add(n))
                            _repairSiteSources.Add(n);
                    }
                    if (reachable)
                        _repairSites++;
                }
            }

            if (_repairSiteSources.Count == 0)
            {
                if (!_repairSiteIdle)
                {
                    _repairSiteField.Invalidate();
                    _repairSiteIdle = true;
                }
            }
            else
            {
                _repairSiteIdle = false;
                _repairSiteField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_repairSiteField, _repairSiteSources);
            }

            _repairSandItems = 0;
            if (_repairSites > 0)
            {
                CollectFarmItems(StoredItems.Sand, _sources);
                _repairSandItems = _sources.Count;
                // A areia do monte de fora também serve (pedido do desenvolvedor em 2026-12-12; AntColony.PileItems.cs).
                _repairSandItems += AddPileSources(m => m == CellMaterial.Sand, _sources);
            }
            if (_repairSandItems == 0)
            {
                if (!_repairSandIdle)
                {
                    _repairSandField.Invalidate();
                    _repairSandIdle = true;
                }
            }
            else
            {
                _repairSandIdle = false;
                _repairSandField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_repairSandField, _sources);
            }
            _sources.Clear();
        }

        // ---------------------------------------------------------------- trabalho

        /// <summary>Formiga ociosa: há bloco esperando areia que ninguém foi buscar e areia guardada ao alcance; vai pegá-la.</summary>
        bool TryStartRepairWork(Ant ant)
        {
            if (RepairOpen <= 0 || _repairSandItems - _repairTakers <= 0 || _repairSiteIdle || _repairSandIdle ||
                !SectionAllows(WorkSection.Repair, ant) || _repairSandField.Get(ant.X, ant.Y) == FlowField.Unreachable ||
                _repairSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ReleaseDumpSide(ant);
            ant.State = AntState.TakingStored;
            ant.StoreUse = StoreUse.RepairSand;
            ant.StoreTarget = StorageKind.None;
            _repairTakers++;
            UpdateTaking(ant);
            return true;
        }

        /// <summary>Areia recém-cavada na mão: se há bloco esperando areia ao alcance, vai repará-lo antes do depósito ou do despejo.</summary>
        bool TryStartRepairDelivery(Ant ant)
        {
            if (_skipRepairDelivery || !IsSand(ant.Carried) || RepairOpen <= 0 || _repairSiteIdle || !SectionAllows(WorkSection.Repair, ant) ||
                _repairSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            ReleaseDumpSide(ant);
            ant.State = AntState.Repairing;
            ant.ReturningSoil = false;
            _repairHaulers++;
            return true;
        }

        /// <summary>Pegou a areia guardada para o reparo (<see cref="TryPickStored"/>).</summary>
        void PickRepairSand(Ant ant, byte shade, int from)
        {
            ant.PickUp(CellMaterial.Sand, shade, from);
            ant.ReturningSoil = false;
            ant.State = AntState.Repairing;
        }

        /// <summary>
        /// Com a areia na mão: ao lado de um alvo, repara-o; senão desce o campo dos lugares de reparo. Sem alvo ao alcance, a
        /// areia segue o caminho de sempre (depósito de areia ou despejo).
        /// </summary>
        void UpdateRepairing(Ant ant)
        {
            if (ant.CarriedCount == 0)
            {
                ant.State = AntState.Idle;
                return;
            }
            if (TryRepairAdjacent(ant))
                return;
            int d = _repairSiteIdle ? FlowField.Unreachable : _repairSiteField.Get(ant.X, ant.Y);
            if (d != FlowField.Unreachable && d > 0 && StepDownhill(ant, _repairSiteField))
                return;
            if (d == 0)
            {
                // No lugar, mas o alvo daqui já foi reparado: espera a próxima rodada de campos apontar outro.
                Hold(ant);
                return;
            }
            _repairHaulers--;
            StartDeliveryWithoutRepair(ant);
        }

        bool TryRepairAdjacent(Ant ant)
        {
            for (int k = -1; k < 8; k++)
            {
                int x = k < 0 ? ant.X : ant.X + AntNavigation.Dx[k], y = k < 0 ? ant.Y : ant.Y + AntNavigation.Dy[k];
                if (!IsRepairTarget(x, y))
                    continue;
                _grid.ClearDamage(x, y);
                RepairedBlocks++;
                Emit(SfxId.Build, x, y);
                EmitFx(FxId.Build, x, y, CellMaterial.Sand);
                if (x != ant.X)
                    ant.FacingX = x > ant.X ? 1 : -1;
                ant.DropTop();
                ant.Cooldown = _settings.DropSeconds;
                // Sobrou areia na mão (carregadora): segue para o próximo bloco.
                if (ant.CarriedCount == 0)
                    ant.State = AntState.Idle;
                return true;
            }
            return false;
        }

        /// <summary>A areia que voltou do reparo sem alvo não tenta o reparo de novo neste passo.</summary>
        void StartDeliveryWithoutRepair(Ant ant)
        {
            _skipRepairDelivery = true;
            StartDelivery(ant);
            _skipRepairDelivery = false;
        }

        bool _skipRepairDelivery;
    }
}
