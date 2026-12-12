using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Material do monte de fora para as obras (pedido do desenvolvedor em 2026-12-12: "tudo que estiver no monte solto deve
    /// fazer parte das obras"). O monte do despejo (terra, lama, areia e pedra solta acima do solo original) entra nos campos de
    /// item dos fornos, bigornas, estações, camas, carteiras, do reparo e da fortificação como mais uma fonte, ao lado dos itens
    /// guardados ou soltos. A formiga que chega ao monte em <see cref="AntState.TakingStored"/> cava a célula (com golpes, no
    /// tempo de cavar dela, <see cref="Ant.PileDig"/>) e segue para a obra como se tivesse pego o item. A reserva da obra não
    /// muda: a viagem continua em TakingStored com o mesmo <see cref="StoreUse"/>.
    /// </summary>
    public sealed partial class AntColony
    {
        // Células do monte de fora com um lado caminhável, da última varredura (refeita quando a estrutura muda).
        readonly List<int> _loosePileCells = new List<int>();
        int _loosePileVersion = -1;

        /// <summary>Célula do monte de fora: terra despejada, lama, areia ou pedra solta acima do solo original da coluna.</summary>
        bool IsLoosePileCell(int x, int y)
        {
            if (!_grid.InBounds(x, y) || !IsOutdoor(x, y))
                return false;
            CellMaterial material = _grid.Get(x, y);
            return material == CellMaterial.Spoil || material == CellMaterial.Mud || material == CellMaterial.Sand ||
                   material == CellMaterial.LooseRock;
        }

        /// <summary>Item que a célula do monte vira na mão (a pedra solta vira pedra).</summary>
        static byte PileItemOf(CellMaterial material) => StoredItems.Of(CellMaterials.ToCarried(material));

        void RefreshLoosePile()
        {
            if (_loosePileVersion == _grid.StructureVersion)
                return;
            _loosePileVersion = _grid.StructureVersion;
            _loosePileCells.Clear();
            RectInt area = _grid.Active;
            for (int x = area.xMin; x < area.xMax; x++)
            {
                for (int y = Mathf.Max(area.yMin, _grid.GetSurfaceY(x) + 1); y < area.yMax && IsLoosePileCell(x, y); y++)
                {
                    for (int k = 0; k < 8; k++)
                    {
                        if (_walkability.IsWalkable(x + AntNavigation.Dx[k], y + AntNavigation.Dy[k]))
                        {
                            _loosePileCells.Add(_grid.ToIndex(x, y));
                            break;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Acrescenta aos campos de item de uma obra os pontos ao lado das células do monte que servem a cada pedido
        /// (<paramref name="indexOf"/> dá o campo do item; -1 = não serve).
        /// </summary>
        void AddPileSources(System.Func<byte, int> indexOf, bool[] wanted, List<int>[] into)
        {
            RefreshLoosePile();
            int w = _grid.Width;
            foreach (int cell in _loosePileCells)
            {
                int x = cell % w, y = cell / w;
                if (!IsLoosePileCell(x, y))
                    continue;
                int k = indexOf(PileItemOf(_grid.Get(x, y)));
                if (k >= 0 && k < wanted.Length && wanted[k])
                    AddPileSpots(x, y, into[k]);
            }
        }

        /// <summary>Acrescenta os pontos ao lado das células do monte de que <paramref name="serves"/> gosta; devolve quantas células são.</summary>
        int AddPileSources(System.Predicate<CellMaterial> serves, List<int> into)
        {
            RefreshLoosePile();
            int w = _grid.Width, cells = 0;
            foreach (int cell in _loosePileCells)
            {
                int x = cell % w, y = cell / w;
                if (!IsLoosePileCell(x, y) || !serves(_grid.Get(x, y)))
                    continue;
                AddPileSpots(x, y, into);
                cells++;
            }
            return cells;
        }

        void AddPileSpots(int x, int y, List<int> into)
        {
            int w = _grid.Width;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + AntNavigation.Dx[k], ny = y + AntNavigation.Dy[k];
                if (_walkability.IsWalkable(nx, ny))
                    into.Add(ny * w + nx);
            }
        }

        /// <summary>A célula do monte serve à viagem da formiga (o item da obra, o material da fortificação ou a areia do reparo).</summary>
        bool PileServes(Ant ant, int x, int y)
        {
            if (!IsLoosePileCell(x, y))
                return false;
            CellMaterial material = _grid.Get(x, y);
            switch (ant.StoreUse)
            {
                case StoreUse.Furnace:
                case StoreUse.Anvil:
                case StoreUse.Stove:
                case StoreUse.HospitalBed:
                case StoreUse.SchoolDesk:
                case StoreUse.FarmStall:
                    return ant.FarmItem != StoredItems.None && ant.FarmItem != StoredItems.Water &&
                           PileItemOf(material) == ant.FarmItem;
                case StoreUse.FortifyItem:
                    return _fortifyValue > 0 && Fortification.ValueOf(CellMaterials.ToCarried(material)) == _fortifyValue;
                case StoreUse.RepairSand:
                    return material == CellMaterial.Sand;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Ao lado do monte, sem item guardado ou solto para pegar: começa a cavar uma célula que serve à obra (a de baixo só se
        /// não houver outra, para não tirar o próprio apoio).
        /// </summary>
        bool TryStartPileDig(Ant ant)
        {
            int count = 0;
            for (int k = 0; k < 8; k++)
            {
                if (k != 3 && PileServes(ant, ant.X + AntNavigation.Dx[k], ant.Y + AntNavigation.Dy[k]))
                    _candidates[count++] = k;
            }
            if (count == 0 && PileServes(ant, ant.X, ant.Y - 1))
                _candidates[count++] = 3;
            if (count == 0)
                return false;
            int pick = _candidates[_rng.Next(count)];
            ant.DigX = ant.X + AntNavigation.Dx[pick];
            ant.DigY = ant.Y + AntNavigation.Dy[pick];
            if (ant.DigX != ant.X)
                ant.FacingX = ant.DigX > ant.X ? 1 : -1;
            ant.PileDig = _grid.ToIndex(ant.DigX, ant.DigY);
            CellMaterial material = _grid.Get(ant.DigX, ant.DigY);
            ant.Cooldown = CellMaterials.DigSeconds(material) * _settings.DigTimeMultiplier * WorkTimeFactor(ant, material);
            StartHits(ant);
            return true;
        }

        /// <summary>
        /// Terminou de cavar a célula do monte: pega o material e segue para a obra, como quem pega o item guardado. Se a célula
        /// sumiu ou já não serve (outra formiga a levou), volta a procurar.
        /// </summary>
        bool FinishPileDig(Ant ant)
        {
            int cell = ant.PileDig;
            ant.PileDig = -1;
            ant.HitCell = -1;
            int x = cell % _grid.Width, y = cell / _grid.Width;
            if (Mathf.Abs(x - ant.X) > 1 || Mathf.Abs(y - ant.Y) > 1 || !PileServes(ant, x, y))
                return false;
            CellMaterial carried = CellMaterials.ToCarried(_grid.Get(x, y));
            ant.PickUp(carried, _grid.GetShade(x, y), cell);
            _grid.Set(x, y, CellMaterial.Empty, 0);
            Emit(SfxId.Dig, x, y);
            StoreUse use = ant.StoreUse;
            ant.StoreUse = StoreUse.None;
            ant.ReturningSoil = false;
            switch (use)
            {
                case StoreUse.Furnace:
                    ant.State = AntState.TendingFurnace;
                    break;
                case StoreUse.Anvil:
                    ant.State = AntState.TendingAnvil;
                    break;
                case StoreUse.Stove:
                    ant.State = AntState.TendingStove;
                    ant.StoveLoad = 1;
                    break;
                case StoreUse.HospitalBed:
                    ant.State = AntState.TendingBed;
                    break;
                case StoreUse.SchoolDesk:
                    ant.State = AntState.TendingDesk;
                    break;
                case StoreUse.FarmStall:
                    ant.State = AntState.TendingStall;
                    break;
                case StoreUse.FortifyItem:
                    ant.State = AntState.Fortifying;
                    break;
                case StoreUse.RepairSand:
                    ant.State = AntState.Repairing;
                    break;
            }
            return true;
        }
    }
}
