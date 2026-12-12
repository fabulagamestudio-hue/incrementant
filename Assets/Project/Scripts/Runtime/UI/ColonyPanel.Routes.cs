using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using Fabula.Incrementant.World;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Aba Destinos do painel da colônia (REQ-116): um bloco por recurso (duas colunas; REQ-149 pôs o nutriente melhor sob o comum) de <see cref="ResourceRouting.Resources"/>, com os
    /// destinos em ordem de prioridade. Cada linha tem o número da posição, o interruptor (liga/desliga), o nome (apagado e com
    /// SEM SALA quando o destino não existe) e as setas que sobem e descem o destino. Só lê e muda
    /// <see cref="AntColony.Routing"/>. Guia: StorageGuide, "Destinos dos recursos".
    /// </summary>
    public sealed partial class ColonyPanel
    {
        [Header("Destinos: uma coluna por recurso, MaxTargets linhas cada (linha = recurso * MaxTargets + posição)")]
        [SerializeField] Button _routesTab;
        [SerializeField] Image _routesTabImage;
        [SerializeField] GameObject _routesPage;
        [SerializeField] Text[] _routeHeaders;
        [SerializeField] GameObject[] _routeRows;
        [SerializeField] Text[] _routeRanks;
        [SerializeField] Button[] _routeToggles;
        [SerializeField] Image[] _routeToggleImages;
        [SerializeField] Text[] _routeLabels;
        [SerializeField] Button[] _routeUp;
        [SerializeField] Button[] _routeDown;
        [Tooltip("ORDEM PADRÃO: todos os recursos voltam à ordem padrão, com os destinos ligados.")]
        [SerializeField] Button _routesReset;
        [Tooltip("Fundo verde de cada linha: o destino que recebe agora (1º ligado, com sala e vaga; REQ-206, etapa 6).")]
        [SerializeField] Image[] _routeCurrent;
        [Tooltip("Rodapé: o primeiro depósito cheio da lista e PINTAR, que escolhe o pincel dele.")]
        [SerializeField] Text _routesFullText;
        [SerializeField] Button _routesPaint;

        /// <summary>Linhas da aba: <see cref="ResourceRouting.MaxTargets"/> por recurso.</summary>
        public static int RouteRows => ResourceRouting.Resources.Length * ResourceRouting.MaxTargets;

        UnityAction[] _routeToggleHandlers, _routeUpHandlers, _routeDownHandlers;

        bool RoutesValid() =>
            _routesTab != null && _routesTabImage != null && _routesPage != null && _routesReset != null &&
            Has(_routeHeaders, ResourceRouting.Resources.Length) && Has(_routeRows, RouteRows) && Has(_routeRanks, RouteRows) &&
            Has(_routeToggles, RouteRows) && Has(_routeToggleImages, RouteRows) && Has(_routeLabels, RouteRows) &&
            Has(_routeUp, RouteRows) && Has(_routeDown, RouteRows) && Has(_routeCurrent, RouteRows) && _routesFullText != null &&
            _routesPaint != null;

        PaintRoom _routesFullRoom;
        // PINTAR, ou EVOLUÇÃO quando a área do depósito cheio já está no teto (REQ-206 etapa 7).
        AlertAction _routesFullAction = AlertAction.Paint;

        void InitRoutes()
        {
            int n = RouteRows;
            _routeToggleHandlers = new UnityAction[n];
            _routeUpHandlers = new UnityAction[n];
            _routeDownHandlers = new UnityAction[n];
            for (int i = 0; i < n; i++)
            {
                int row = i;
                _routeToggleHandlers[i] = () => ToggleRoute(row);
                _routeUpHandlers[i] = () => MoveRoute(row, -1);
                _routeDownHandlers[i] = () => MoveRoute(row, +1);
            }
        }

        void BindRoutes(bool bind)
        {
            Bind(_routesTab, ShowRoutes, bind);
            Bind(_routesReset, ResetRoutes, bind);
            Bind(_routesPaint, PaintFullDepot, bind);
            for (int i = 0; i < RouteRows; i++)
            {
                Bind(_routeToggles[i], _routeToggleHandlers[i], bind);
                Bind(_routeUp[i], _routeUpHandlers[i], bind);
                Bind(_routeDown[i], _routeDownHandlers[i], bind);
            }
        }

        void AttachRouteTooltips(HudTooltips tooltips)
        {
            for (int i = 0; i < RouteRows; i++)
            {
                int row = i;
                tooltips.Attach(_routeToggles[i], () => RouteTip(row) + "\n" + Loc.T("tip.colony.route.toggle"));
                tooltips.Attach(_routeUp[i], () => Loc.T("tip.colony.route.up"));
                tooltips.Attach(_routeDown[i], () => Loc.T("tip.colony.route.down"));
            }
            tooltips.Attach(_routesReset, () => Loc.T("tip.colony.route.reset"));
        }

        void ShowRoutes() => ShowPage(Page.Routes);

        /// <summary>Destino mostrado na linha (recurso e posição); <c>false</c> se a lista do recurso é mais curta.</summary>
        bool TryGetRoute(AntColony colony, int row, out RouteTarget target)
        {
            var resource = ResourceRouting.Resources[row / ResourceRouting.MaxTargets];
            int rank = row % ResourceRouting.MaxTargets;
            var order = colony.Routing.Order(resource);
            target = rank < order.Count ? order[rank] : default;
            return rank < order.Count;
        }

        void ToggleRoute(int row)
        {
            AntColony colony = _game.Colony;
            if (colony == null || !TryGetRoute(colony, row, out RouteTarget target))
                return;
            colony.Routing.SetEnabled(target, !colony.Routing.IsEnabled(target));
            _nextRefresh = 0f;
        }

        void MoveRoute(int row, int step)
        {
            AntColony colony = _game.Colony;
            if (colony == null || !TryGetRoute(colony, row, out RouteTarget target))
                return;
            colony.Routing.Move(target, step);
            _nextRefresh = 0f;
        }

        void ResetRoutes()
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            colony.Routing.Reset();
            _nextRefresh = 0f;
        }

        string RouteTip(int row)
        {
            AntColony colony = _game.Colony;
            return colony != null && TryGetRoute(colony, row, out RouteTarget target) ? Loc.T(RouteTipKey(target)) : "";
        }

        /// <summary>Redesenha as linhas: ordem, interruptores, nomes e setas (a primeira não sobe, a última não desce).</summary>
        void PaintFullDepot() => ActionRequested?.Invoke(_routesFullAction, _routesFullRoom);

        /// <summary>Depósito do destino (cheio = sem vaga); os outros destinos não enchem.</summary>
        static bool TryGetDepot(RouteTarget target, out StorageKind kind, out PaintRoom room)
        {
            switch (target)
            {
                case RouteTarget.BlockDepot: kind = StorageKind.Blocks; room = PaintRoom.BlockStore; return true;
                case RouteTarget.NutrientDepot:
                case RouteTarget.RichDepot: kind = StorageKind.Nutrients; room = PaintRoom.NutrientStore; return true;
                case RouteTarget.SandDepot: kind = StorageKind.Sand; room = PaintRoom.SandStore; return true;
                case RouteTarget.WaterDepot: kind = StorageKind.Water; room = PaintRoom.WaterStore; return true;
                default: kind = default; room = default; return false;
            }
        }

        static bool RouteFull(AntColony colony, RouteTarget target) =>
            TryGetDepot(target, out StorageKind kind, out _) && colony.RouteExists(target) && colony.DepotFree(kind) == 0;

        void RefreshRoutes(AntColony colony)
        {
            ResourceRouting routing = colony.Routing;
            bool anyFull = false;
            for (int r = 0; r < ResourceRouting.Resources.Length; r++)
                _routeHeaders[r].text = Loc.T(RouteResourceKey(ResourceRouting.Resources[r])).ToUpperInvariant();
            for (int row = 0; row < RouteRows; row++)
            {
                bool shown = TryGetRoute(colony, row, out RouteTarget target);
                _routeRows[row].SetActive(shown);
                if (!shown)
                    continue;
                int rank = row % ResourceRouting.MaxTargets;
                var order = routing.Order(ResourceRouting.ResourceOf(target));
                int count = order.Count;
                bool on = routing.IsEnabled(target);
                bool exists = colony.RouteExists(target);
                bool full = RouteFull(colony, target);
                // Recebe agora: o primeiro da lista ligado, com sala e vaga.
                bool current = false;
                for (int k = 0; k < count; k++)
                {
                    RouteTarget t = order[k];
                    if (routing.IsEnabled(t) && colony.RouteExists(t) && !RouteFull(colony, t))
                    {
                        current = t == target;
                        break;
                    }
                }
                _routeCurrent[row].enabled = current;
                Color ink = on && exists ? Ink : InkOff;
                _routeRanks[row].text = (rank + 1).ToString();
                _routeRanks[row].color = ink;
                _routeToggleImages[row].sprite = on ? _toggleOn : _toggleOff;
                string label = Loc.T(RouteTargetKey(target));
                if (!exists)
                    label += "\n<size=11><color=#8c7a64>" + Loc.T("colony.route.tag.noroom") + "</color></size>";
                else if (full)
                    label += "\n<size=11><color=#c06a12>" + Loc.T("colony.route.tag.full") + "</color></size>";
                _routeLabels[row].text = label;
                _routeLabels[row].color = ink;
                if (full && on && !anyFull && TryGetDepot(target, out StorageKind kind, out PaintRoom depot))
                {
                    anyFull = true;
                    _routesFullRoom = depot;
                    _routesFullText.text = Loc.T(HudTooltipTexts.RoomNameKey(depot)) + ": " + Loc.T("colony.route.tag.full");
                    _routesFullAction = _game.Colony.PaintBudget.Available(depot) > 0 ? AlertAction.Paint : AlertAction.EvolutionArea;
                    Text paintLabel = _routesPaint.GetComponentInChildren<Text>();
                    if (paintLabel != null)
                        paintLabel.text = AlertsPanel.ActionLabel(_routesFullAction);
                }
                _routeUp[row].interactable = rank > 0;
                _routeDown[row].interactable = rank < count - 1;
            }
            _routesFullText.gameObject.SetActive(anyFull);
            _routesPaint.gameObject.SetActive(anyFull);
        }

        // ---------------------------------------------------------------- chaves (switch: o teste de chaves lê os literais)

        public static string RouteResourceKey(RouteResource resource)
        {
            switch (resource)
            {
                case RouteResource.Soil: return "colony.route.soil";
                case RouteResource.Sand: return "colony.route.sand";
                case RouteResource.Water: return "colony.route.water";
                case RouteResource.RichNutrient: return "colony.route.richnutrient";
                case RouteResource.Mushroom: return "colony.route.mushroom";
                default: return "colony.route.nutrient";
            }
        }

        public static string RouteTargetKey(RouteTarget target)
        {
            switch (target)
            {
                case RouteTarget.Build: return "colony.route.build";
                case RouteTarget.BlockDepot: return "colony.route.blockdepot";
                case RouteTarget.DirtRoom: return "colony.route.dirtroom";
                case RouteTarget.NutrientDepot:
                case RouteTarget.RichDepot: return "colony.route.nutrientdepot";
                case RouteTarget.Kitchen:
                case RouteTarget.KitchenSand:
                case RouteTarget.KitchenWater: return "colony.route.kitchen";
                case RouteTarget.SoilRoomSand:
                case RouteTarget.SoilRoomWater: return "colony.route.soilroom";
                case RouteTarget.SandDepot: return "colony.route.sanddepot";
                case RouteTarget.WaterDepot: return "colony.route.waterdepot";
                default: return "colony.route.queen";
            }
        }

        static string RouteTipKey(RouteTarget target)
        {
            switch (target)
            {
                case RouteTarget.Build: return "tip.colony.route.build";
                case RouteTarget.BlockDepot: return "tip.colony.route.blockdepot";
                case RouteTarget.DirtRoom: return "tip.colony.route.dirtroom";
                case RouteTarget.NutrientDepot: return "tip.colony.route.nutrientdepot";
                case RouteTarget.Kitchen: return "tip.colony.route.kitchen";
                case RouteTarget.KitchenSand: return "tip.colony.route.kitchensand";
                case RouteTarget.KitchenWater: return "tip.colony.route.kitchenwater";
                case RouteTarget.SoilRoomSand: return "tip.colony.route.soilroomsand";
                case RouteTarget.SoilRoomWater: return "tip.colony.route.soilroomwater";
                case RouteTarget.SandDepot: return "tip.colony.route.sanddepot";
                case RouteTarget.WaterDepot: return "tip.colony.route.waterdepot";
                case RouteTarget.RichDepot: return "tip.colony.route.richdepot";
                case RouteTarget.RichQueen: return "tip.colony.route.richqueen";
                case RouteTarget.MushroomQueen: return "tip.colony.route.mushroomqueen";
                default: return "tip.colony.route.queen";
            }
        }
    }
}
