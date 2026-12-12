using System.Collections.Generic;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Leituras para a janela de avisos (pedido do desenvolvedor em 2026-12-06: ver por que a forja, a fundição, a cozinha etc.
    /// não produzem). Só leem o estado da última rodada de campos e da última varredura das salas; não mudam a simulação.
    /// </summary>
    public sealed partial class AntColony
    {
        readonly HashSet<int> _alertParts = new HashSet<int>();

        /// <summary>
        /// Há item ao alcance para o pedido do forno (da última rodada de campos). Só vale para um pedido que algum forno com a
        /// frente caminhável faz agora: o campo do item só existe enquanto alguém o pede.
        /// </summary>
        public bool FurnaceItemReachable(FurnaceNeed need)
        {
            int k = (int)need;
            return k > 0 && k < FurnaceNeedKinds && need != FurnaceNeed.Bar && !_furnaceItemIdle[k];
        }

        /// <summary>Há item ao alcance para o pedido de obra da bigorna (pedra, minério ou água), da última rodada de campos.</summary>
        public bool AnvilItemReachable(AnvilNeed need)
        {
            switch (need)
            {
                case AnvilNeed.Stone: return !_anvilItemIdle[0];
                case AnvilNeed.Ore: return !_anvilItemIdle[1];
                case AnvilNeed.Water: return !_anvilItemIdle[2];
                default: return false;
            }
        }

        /// <summary>Barras do metal (0 cobre, 1 ferro, 2 ouro) guardadas ou soltas ao alcance das bigornas na última rodada de campos.</summary>
        public int AnvilBarsReachable(int tier) => tier >= 0 && tier < _anvilBarStock.Length ? _anvilBarStock[tier] : 0;

        /// <summary>Há item ao alcance para o pedido da estação (obra ou carga), da última rodada de campos.</summary>
        public bool StoveItemReachable(StoveNeed need)
        {
            switch (need)
            {
                case StoveNeed.BuildStone: return !_stoveItemIdle[0];
                case StoveNeed.BuildSand:
                case StoveNeed.Sand: return !_stoveItemIdle[1];
                case StoveNeed.BuildWater:
                case StoveNeed.Water: return !_stoveItemIdle[2];
                case StoveNeed.Nutrient: return !_stoveNutrientIdle;
                default: return false;
            }
        }

        /// <summary>A estação pode pedir a areia ou a água de cozinhar pela lista de destinos (o resto sempre pode).</summary>
        public bool StoveNeedAllowed(StoveNeed need) => StoveNeedRouted(need);

        /// <summary>A cozinha recebe nutriente pela lista de destinos (ligada e antes da rainha, ou a rainha desligada).</summary>
        public bool KitchenGetsNutrient => KitchenRouted;

        /// <summary>A célula da frente de uma estrutura é caminhável (sem isso, ninguém leva nada a ela).</summary>
        public bool CanStandAt(Vector2Int cell) => _grid.InBounds(cell.x, cell.y) && _walkability.IsWalkable(cell.x, cell.y);

        /// <summary>O tipo de equipamento que mais falta na colônia (None = ninguém precisa); é o que a forja faria agora.</summary>
        public EquipKind WantedEquip => MostWantedEquip();

        /// <summary>
        /// Trechos de sala incompletos (REQ-110) por ambiente, da última varredura das salas: <paramref name="parts"/> recebe a
        /// contagem por <see cref="PaintRoom"/>, <paramref name="issues"/> o motivo somado e <paramref name="lining"/> as
        /// paredes sem reboco. Os vetores têm <see cref="PaintBudget.RoomCount"/> posições e são zerados aqui.
        /// </summary>
        public void CountUnfinishedRooms(int[] parts, RoomIssue[] issues, int[] lining)
        {
            System.Array.Clear(parts, 0, parts.Length);
            System.Array.Clear(issues, 0, issues.Length);
            System.Array.Clear(lining, 0, lining.Length);
            _alertParts.Clear();
            int w = _grid.Width;
            foreach (KeyValuePair<int, int> pair in _roomIssueAt)
            {
                if (!_alertParts.Add(pair.Value))
                    continue;
                if (!PaintBudget.TryGetRoomAt(_grid, pair.Key % w, pair.Key / w, out PaintRoom room) || (int)room >= parts.Length)
                    continue;
                (RoomIssue partIssues, int partLining) = _roomIssues[pair.Value];
                parts[(int)room]++;
                issues[(int)room] |= partIssues;
                lining[(int)room] += partLining;
            }
        }
    }
}
