using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Textos das dicas do HUD: o que cada botão faz e, nas seções (cartões e salas), como está a produção ou o que falta
    /// para ela começar. Lê o estado da colônia na hora de mostrar; as chaves <c>tip.*</c> estão em <c>LocalizationCatalog</c>.
    /// </summary>
    public static class HudTooltipTexts
    {
        // Índices de AntFarmGame.BrushLabels (os mesmos de AntFarmGame.BrushMode).
        const int BrushDig = 0, BrushBuild = 1, BrushQueenRoom = 2, BrushNutrientRoom = 3, BrushNursery = 4, BrushWaste = 5,
            BrushFinger = 6, BrushDew = 7, BrushFoodStore = 8, BrushBlockStore = 9, BrushWaterStore = 10, BrushGlowMushroom = 11,
            BrushFarm = 12, BrushSandStore = 13, BrushMushroomStore = 14, BrushLitterStore = 15, BrushNectarStore = 16, BrushOreStore = 17, BrushSmelter = 18, BrushForge = 19, BrushArmory = 20, BrushWardrobe = 21,
            BrushWasteLeaves = 22, BrushWasteDirt = 23, BrushWasteNutrient = 24, BrushCollect = 25, BrushSoldierPost = 26,
            BrushSpitterPost = 27, BrushRepair = 28, BrushSchool = 34, BrushNutrientStore = 35, BrushKitchen = 36, BrushWasteSoil = 37, BrushHospital = 38, BrushWhip = 39;

        static string Join(string description, string status) =>
            string.IsNullOrEmpty(status) ? description : description + "\n\n" + status;

        /// <summary>Dica do pincel; nos ambientes, com a área usada e as salas (limite do KI-043) no fim.</summary>
        public static string Brush(AntFarmGame game, int index)
        {
            string text = BrushDescription(game, index);
            AntColony colony = game.Colony;
            if (text == null || colony == null || !game.IsBrushUnlocked(index) || !AntFarmGame.TryGetPaintRoom(index, out PaintRoom room))
                return text;
            PaintBudget budget = colony.PaintBudget;
            string area = Loc.T("tip.room.area", budget.Used(room), budget.Limit(room), budget.Rooms(room), budget.MaxRooms);
            if (budget.Available(room) <= 0)
                area += " " + Loc.T("tip.room.area.full");
            return Join(text, area);
        }

        /// <summary>
        /// Dica curta do ambiente pintado sob o mouse no mapa (REQ-206 etapa 7): o nome, o status da colônia para aquele
        /// ambiente. Área, acabamento e avisos ficam na ficha da sala (<see cref="RoomArea"/>,
        /// <see cref="RoomFinish"/>).
        /// </summary>
        public static string PaintedRoom(AntFarmGame game, PaintRoom room)
        {
            AntColony colony = game.Colony;
            if (colony == null)
                return null;
            return Join(Loc.T(RoomNameKey(room)), RoomStatus(colony, game.Grid, room));
        }

        /// <summary>Área usada do ambiente e salas, como na dica do pincel.</summary>
        public static string RoomArea(AntColony colony, PaintRoom room)
        {
            PaintBudget budget = colony.PaintBudget;
            return Loc.T("tip.room.area", budget.Used(room), budget.Limit(room), budget.Rooms(room), budget.MaxRooms);
        }

        /// <summary>
        /// REQ-110: se o trecho de sala sob o mouse está pronto e, se não, o efeito (produção a 25% ou depósito sem o bônus da
        /// árvore) e o que falta, da última varredura das salas (<see cref="AntColony.RoomIssuesAt"/>). Nulo nos postos de vigia
        /// e com a regra desligada.
        /// </summary>
        public static string RoomFinish(AntColony colony, PixelGrid grid, PaintRoom room, int x, int y)
        {
            if (RoomLining.IsGuardPost(room) || colony.UnfinishedRoomRate >= 1f)
                return null;
            bool produces = RoomLining.Produces(room);
            if (grid.IsRoomFinished(x, y))
                return Loc.T(produces ? "tip.room.finished" : "tip.room.finished.depot");
            RoomIssue issues = colony.RoomIssuesAt(x, y, out int lining);
            string text = produces
                ? Loc.T("tip.room.unfinished", Mathf.RoundToInt(colony.UnfinishedRoomRate * 100f))
                : Loc.T("tip.room.unfinished.depot");
            if ((issues & RoomIssue.NotDug) != 0)
                text += "\n- " + Loc.T("tip.room.issue.dig");
            if ((issues & RoomIssue.Digging) != 0)
                text += "\n- " + Loc.T("tip.room.issue.digging");
            if ((issues & RoomIssue.Lining) != 0)
                text += "\n- " + Loc.T("tip.room.issue.lining", lining);
            if ((issues & RoomIssue.WideEntrance) != 0)
                text += "\n- " + Loc.T("tip.room.issue.entrance", colony.MaxEntranceWidth);
            return text;
        }

        internal static string RoomNameKey(PaintRoom room)
        {
            switch (room)
            {
                case PaintRoom.Queen: return "brush.queenroom";
                case PaintRoom.Nutrient: return "brush.nutrientroom";
                case PaintRoom.Nursery: return "brush.nursery";
                case PaintRoom.Waste: return AntFarmHud.WasteModeKey(Colony.WasteMode.RemainsToLeaves);
                case PaintRoom.WasteLeaves: return AntFarmHud.WasteModeKey(Colony.WasteMode.LeavesToWater);
                case PaintRoom.WasteDirt: return AntFarmHud.WasteModeKey(Colony.WasteMode.DirtToWater);
                case PaintRoom.WasteNutrient: return AntFarmHud.WasteModeKey(Colony.WasteMode.LeavesToNutrient);
                case PaintRoom.WasteSoil: return AntFarmHud.WasteModeKey(Colony.WasteMode.SandWaterToSoil);
                case PaintRoom.Dew: return "brush.dew";
                case PaintRoom.FoodStore: return "brush.foodstore";
                case PaintRoom.BlockStore: return "brush.blockstore";
                case PaintRoom.WaterStore: return "brush.waterstore";
                case PaintRoom.Farm: return "brush.farm";
                case PaintRoom.SandStore: return "brush.sandstore";
                case PaintRoom.MushroomStore: return "brush.mushroomstore";
                case PaintRoom.LitterStore: return "brush.litterstore";
                case PaintRoom.NectarStore: return "brush.nectarstore";
                case PaintRoom.OreStore: return "brush.orestore";
                case PaintRoom.Smelter: return "brush.smelter";
                case PaintRoom.Forge: return "brush.forge";
                case PaintRoom.Armory: return "brush.armory";
                case PaintRoom.SoldierPost: return "brush.soldierpost";
                case PaintRoom.SpitterPost: return "brush.spitterpost";
                case PaintRoom.School: return "brush.school";
                case PaintRoom.NutrientStore: return "brush.nutrientstore";
                case PaintRoom.Kitchen: return "brush.kitchen";
                case PaintRoom.Hospital: return "brush.hospital";
                default: return "brush.wardrobe";
            }
        }

        public static string RoomStatus(AntColony colony, PixelGrid grid, PaintRoom room)
        {
            switch (room)
            {
                case PaintRoom.Queen: return QueenRoomStatus(colony, grid);
                case PaintRoom.Nutrient: return NutrientRoomStatus(colony, grid);
                case PaintRoom.Nursery: return NurseryStatus(colony, grid);
                case PaintRoom.Waste:
                case PaintRoom.WasteLeaves:
                case PaintRoom.WasteDirt: return WasteStatus(colony, grid);
                case PaintRoom.WasteNutrient: return LeafRoomStatus(colony, grid);
                case PaintRoom.WasteSoil: return SoilRoomStatus(colony, grid);
                case PaintRoom.Dew: return DewStatus(colony, grid);
                case PaintRoom.Farm: return FarmStatus(colony, grid);
                case PaintRoom.School: return SchoolStatus(colony, grid);
                case PaintRoom.SoldierPost: return PostStatus(colony, AntRole.Soldier);
                case PaintRoom.SpitterPost: return PostStatus(colony, AntRole.Spitter);
                case PaintRoom.Hospital: return HospitalStatus(colony);
                default: return DepotStatus(colony, PaintBudget.StorageOf(room));
            }
        }

        /// <summary>Hospital (REQ-142): camas prontas e em obra, quem está deitado e quem espera cama ou dose, e quantas já voltaram.</summary>
        static string HospitalStatus(AntColony colony)
        {
            if (colony == null)
                return null;
            int lying = 0;
            foreach (Bed b in colony.Beds)
                lying += b.Patient != null ? 1 : 0;
            int built = colony.BuiltBeds;
            return Loc.T("tip.hospital.status", built, lying, colony.PatientsWaitingBed, colony.PatientsWaitingDose,
                         colony.AntsHealed, colony.Beds.Count - built);
        }

        /// <summary>
        /// Posto de vigia: sem a câmara de prontidão da classe (SPT, KPT), diz que a área ainda não é usada; com ela, quantas da
        /// classe estão no posto agora (só no aviso e no ataque).
        /// </summary>
        static string PostStatus(AntColony colony, AntRole role)
        {
            if (colony == null)
                return null;
            bool ready = role == AntRole.Soldier ? colony.Effects.SoldierReadiness : colony.Effects.SpitterReadiness;
            if (!ready)
                return Loc.T("tip.post.noreadiness", Loc.UpgradeName(role == AntRole.Soldier ? "SPT" : "KPT"));
            int onPost = 0;
            foreach (Ant ant in colony.Ants)
                onPost += ant.Role == role && ant.OnGuard ? 1 : 0;
            return Loc.T("tip.post.ready", onPost);
        }

        static string BrushDescription(AntFarmGame game, int index)
        {
            AntColony colony = game.Colony;
            PixelGrid grid = game.Grid;
            // Documento 49: pincel de sala travado diz qual câmara da árvore o libera.
            if (colony != null && AntFarmGame.TryGetPaintRoom(index, out PaintRoom locked) && !colony.RoomUnlocked(locked) &&
                UpgradeCatalog.UnlockerOf(locked) is UpgradeDef unlocker)
                return Loc.T("tip.brush.locked", Loc.UpgradeName(unlocker.Id));
            // Fortificar (REQ-104): cada material travado até a câmara da etapa dele (FT, FP, FM).
            if (AntFarmGame.IsFortifyBrush(index))
            {
                byte value = AntFarmGame.FortifyValueOf(index);
                if (colony != null && !AntFarmGame.BrushUnlocked(colony, index))
                    return Loc.T("tip.brush.locked", Loc.UpgradeName(FortifyUnlocker(value)));
                return Join(Loc.T("tip.brush.fortify", Loc.T(FortifyBrushKey(value))), FortifyStatus(colony, grid));
            }
            switch (index)
            {
                case BrushDig: return Loc.T("tip.brush.dig");
                case BrushSoldierPost: return Join(Loc.T("tip.brush.soldierpost"), PostStatus(colony, AntRole.Soldier));
                case BrushSpitterPost: return Join(Loc.T("tip.brush.spitterpost"), PostStatus(colony, AntRole.Spitter));
                case BrushBuild: return Loc.T("tip.brush.build");
                case BrushCollect: return Loc.T("tip.brush.collect");
                case BrushRepair: return Join(Loc.T("tip.brush.repair"), RepairStatus(colony));
                case BrushFinger: return Loc.T(colony == null || !colony.FingerBrush ? "tip.brush.finger"
                                         : colony.FreeFinger ? "tip.brush.finger.free" : "tip.brush.finger.brush");
                case BrushWhip: return Loc.T("tip.brush.whip");
                case BrushGlowMushroom: return Join(Loc.T("tip.brush.glowmushroom"), MushroomStatus(colony));
                case BrushQueenRoom: return Join(Loc.T("tip.brush.queenroom"), QueenRoomStatus(colony, grid));
                case BrushNutrientRoom: return Join(Loc.T("tip.brush.nutrientroom"), NutrientRoomStatus(colony, grid));
                case BrushNursery: return Join(Loc.T("tip.brush.nursery"), NurseryStatus(colony, grid));
                case BrushWaste:
                case BrushWasteLeaves:
                case BrushWasteDirt:
                    return colony != null && !colony.WasteUnlocked
                        ? Loc.T("tip.brush.waste.locked")
                        : Join(WasteMode(index == BrushWasteLeaves ? Colony.WasteMode.LeavesToWater :
                                         index == BrushWasteDirt ? Colony.WasteMode.DirtToWater : Colony.WasteMode.RemainsToLeaves),
                               WasteStatus(colony, grid));
                case BrushWasteNutrient:
                    return Join(WasteMode(Colony.WasteMode.LeavesToNutrient), LeafRoomStatus(colony, grid));
                case BrushWasteSoil:
                    return Join(WasteMode(Colony.WasteMode.SandWaterToSoil), SoilRoomStatus(colony, grid));
                case BrushSchool: return Join(Loc.T("tip.brush.school"), SchoolStatus(colony, grid));
                case BrushDew: return Join(Loc.T("tip.brush.dew"), DewStatus(colony, grid));
                case BrushFoodStore: return Join(Loc.T("tip.brush.foodstore"), DepotStatus(colony, StorageKind.Food));
                case BrushBlockStore: return Join(Loc.T("tip.brush.blockstore"), DepotStatus(colony, StorageKind.Blocks));
                case BrushWaterStore: return Join(Loc.T("tip.brush.waterstore"), DepotStatus(colony, StorageKind.Water));
                case BrushSandStore: return Join(Loc.T("tip.brush.sandstore"), DepotStatus(colony, StorageKind.Sand));
                case BrushNutrientStore:
                    return Join(Loc.T("tip.brush.nutrientstore"), DepotStatus(colony, StorageKind.Nutrients));
                case BrushKitchen:
                    return Join(Loc.T("tip.brush.kitchen"),
                                colony == null ? null : Loc.T("tip.kitchen.status", colony.BuiltStoves, colony.Stoves.Count, colony.MealsCooked));
                case BrushHospital:
                    return Join(Loc.T("tip.brush.hospital"), HospitalStatus(colony));
                case BrushMushroomStore:
                    return Join(Loc.T("tip.brush.mushroomstore"), DepotStatus(colony, StorageKind.Mushroom));
                case BrushLitterStore:
                    return Join(Loc.T("tip.brush.litterstore"), DepotStatus(colony, StorageKind.Litter));
                case BrushNectarStore:
                    return Join(Loc.T("tip.brush.nectarstore"), DepotStatus(colony, StorageKind.Nectar));
                case BrushOreStore:
                    return colony != null && !colony.OreStoreUnlocked
                        ? Loc.T("tip.brush.orestore.locked")
                        : Join(Loc.T("tip.brush.orestore"), DepotStatus(colony, StorageKind.Ore));
                case BrushSmelter:
                    return colony != null && !colony.SmelterUnlocked
                        ? Loc.T("tip.brush.smelter.locked")
                        : Join(Loc.T("tip.brush.smelter"), DepotStatus(colony, StorageKind.Smelter));
                case BrushForge:
                    return colony != null && !colony.ForgeUnlocked
                        ? Loc.T("tip.brush.forge.locked")
                        : Join(Loc.T("tip.brush.forge"), DepotStatus(colony, StorageKind.Forge));
                case BrushArmory:
                    return colony != null && !colony.ArmoryUnlocked
                        ? Loc.T("tip.brush.armory.locked")
                        : Join(Loc.T("tip.brush.armory"), DepotStatus(colony, StorageKind.Armory));
                case BrushWardrobe:
                    return colony != null && !colony.WardrobeUnlocked
                        ? Loc.T("tip.brush.wardrobe.locked")
                        : Join(Loc.T("tip.brush.wardrobe"), DepotStatus(colony, StorageKind.Wardrobe));
                case BrushFarm:
                    return colony != null && !colony.FarmUnlocked
                        ? Loc.T("tip.brush.farm.locked")
                        : Join(Loc.T("tip.brush.farm"), FarmStatus(colony, grid));
                default: return null;
            }
        }

        public static string NutrientsCard(AntColony colony, PixelGrid grid)
        {
            if (colony == null)
                return null;
            string balance = Loc.T("tip.card.nutrients.balance", colony.Nutrients, colony.MinNutrientReserve);
            return Join(Loc.T("tip.card.nutrients") + " " + balance, NutrientRoomStatus(colony, grid));
        }

        public static string AntsCard(AntColony colony)
        {
            if (colony == null)
                return null;
            string capacity = Loc.T("tip.card.ants.capacity", colony.Ants.Count, colony.AdultCapacity, colony.Brood.Count, colony.NurserySlots);
            return Join(Loc.T("tip.card.ants") + " " + capacity, BreedingStatus(colony));
        }

        public static string QueenCard(AntColony colony, PixelGrid grid)
        {
            if (colony == null)
                return null;
            return Join(Loc.T("tip.card.queen"), QueenRoomStatus(colony, grid) + "\n" + BreedingStatus(colony));
        }

        public static string Role(AntColony colony, AntRole role)
        {
            string text = Loc.T(RoleKey(role));
            if (colony != null && !colony.Tree.IsRoleUnlocked(role))
                return Join(text, Loc.T("tip.role.locked", QueenTree.UnlockNodeOf(role).Value));
            return text;
        }

        public static string Mode(QueenMode mode) =>
            Loc.T(mode == QueenMode.Automatic ? "queen.mode.desc.auto" : mode == QueenMode.Specific ? "queen.mode.desc.specific" : "queen.mode.desc.paused");

        /// <summary>Dica de um botão do submenu RESÍDUOS (modo de conversão da área).</summary>
        public static string WasteMode(WasteMode mode) => Loc.T(AntFarmHud.WasteModeKey(mode) + ".tip");

        public static string Stance(QueenStance stance) =>
            Loc.T(stance == QueenStance.Offensive ? "tip.stance.offensive" : "tip.stance.defensive");

        static string RoleKey(AntRole role)
        {
            switch (role)
            {
                case AntRole.Carrier: return "tip.role.carrier";
                case AntRole.Cutter: return "tip.role.cutter";
                case AntRole.Digger: return "tip.role.digger";
                case AntRole.Gardener: return "tip.role.gardener";
                case AntRole.Nurse: return "tip.role.nurse";
                case AntRole.Soldier: return "tip.role.soldier";
                case AntRole.Spitter: return "tip.role.spitter";
                case AntRole.Midden: return "tip.role.midden";
                case AntRole.Farmer: return "tip.role.farmer";
                case AntRole.Smelter: return "tip.role.smelter";
                case AntRole.Smith: return "tip.role.smith";
                case AntRole.Cook: return "tip.role.cook";
                case AntRole.Medic: return "tip.role.medic";
                default: return "tip.role.worker";
            }
        }

        // ------------------------------------------------------------------ produção de cada seção

        static string QueenRoomStatus(AntColony colony, PixelGrid grid)
        {
            if (colony == null)
                return null;
            if (colony.QueenRoomSize == 0)
                return Loc.T(grid.QueenRoomCount == 0 ? "tip.st.queen.paint" : "tip.st.queen.dig");
            if (!colony.QueenInRoom && !colony.QueenCanReachRoom)
                return Loc.T("tip.st.queen.path");
            return Loc.T(colony.QueenInRoom ? "tip.st.queen.ok" : "tip.st.queen.going", colony.QueenRoomSize);
        }

        static string NutrientRoomStatus(AntColony colony, PixelGrid grid)
        {
            if (colony == null)
                return null;
            if (grid.NutrientRoomCount == 0 && grid.NutrientCount == 0)
                return Loc.T("tip.st.nutrient.paint");
            if (grid.BedCount == 0)
                return Loc.T(colony.BedSpots > 0 ? "tip.st.nutrient.nobeds" : "tip.st.nutrient.nospot", grid.NutrientCount);
            string text = Loc.T("tip.st.nutrient.ok", grid.BedCount, colony.BedsAwaitingPlant, colony.BedsAwaitingWater,
                grid.GrowingBedCount, grid.NutrientCount);
            return colony.HarvestPaused ? text + " " + Loc.T("tip.st.nutrient.paused") : text;
        }

        static string NurseryStatus(AntColony colony, PixelGrid grid)
        {
            if (colony == null)
                return null;
            if (grid.NurseryRoomCount == 0)
                return Loc.T("tip.st.nursery.paint");
            int built = colony.BuiltCribs;
            if (colony.NurseryNeedsCrib)
                return Loc.T("tip.st.nursery.crib", Crib.LeafCost, Crib.SoilCost);
            if (colony.NurserySlots == 0)
                return Loc.T("tip.st.nursery.dig");
            return Loc.T("tip.st.nursery.ok", colony.Brood.Count, colony.NurserySlots, built, colony.Cribs.Count - built);
        }

        /// <summary>Estado de um depósito: sem pintura, sem vaga nem item (falta cavar) ou guardado e vagas.</summary>
        static string DepotStatus(AntColony colony, StorageKind kind)
        {
            if (colony == null)
                return null;
            if (!colony.HasDepot(kind))
                return Loc.T("tip.st.depot.paint");
            if (colony.DepotFree(kind) == 0 && colony.DepotStock(kind) == 0)
                return Loc.T("tip.st.depot.nospot");
            return Loc.T("tip.st.depot.ok", colony.DepotStock(kind), colony.DepotFree(kind));
        }

        /// <summary>Estado da fazenda de pulgões (mesmas regras de <c>AntFarmGame.FarmStatus</c>, no painel F2).</summary>
        static string FarmStatus(AntColony colony, PixelGrid grid)
        {
            if (colony == null)
                return null;
            if (grid.FarmRoomCount == 0)
                return Loc.T("tip.st.farm.paint");
            if (colony.StallSites.Count == 0)
                return Loc.T("tip.st.farm.nospot", AntColony.CellsPerStall);
            if (colony.FarmNeedsStall)
                return Loc.T("tip.st.farm.stall", AphidStall.SandCost, AphidStall.WaterCost);
            if (colony.Aphids.Count == 0)
                return Loc.T("tip.st.farm.breeding", Mathf.CeilToInt(Mathf.Max(0f, colony.SecondsToNextAphid)));
            string status = Loc.T("tip.st.farm.ok", colony.Aphids.Count, colony.AphidCap, colony.StallCount, colony.TroughsWaiting);
            if (!colony.Tree.IsRoleUnlocked(AntRole.Farmer) || colony.CountOf(AntRole.Farmer) == 0)
                status += " " + Loc.T("tip.st.farm.nofarmer");
            return status;
        }

        static string FortifyStatus(AntColony colony, PixelGrid grid) =>
            colony == null || grid == null ? null
            : Loc.T("tip.st.fortify", Loc.T(FortifyValueKey(colony.FortifyValue)), colony.FortifySites,
                    grid.FortifiedCount);

        /// <summary>O que as formigas estão levando (chaves inteiras: o teste de localização procura as chaves no código).</summary>
        static string FortifyValueKey(int value)
        {
            switch (value)
            {
                case Fortification.Earth: return "tip.st.fortify.value1";
                case Fortification.Stone: return "tip.st.fortify.value2";
                case Fortification.CopperBar: return "tip.st.fortify.value3";
                case Fortification.IronBar: return "tip.st.fortify.value4";
                case Fortification.GoldBar: return "tip.st.fortify.value5";
                default: return "tip.st.fortify.value0";
            }
        }

        /// <summary>Nome do material do pincel Fortificar (o mesmo do botão).</summary>
        static string FortifyBrushKey(byte value) =>
            value == Fortification.Earth ? "brush.fortify.earth" : value == Fortification.Stone ? "brush.fortify.stone"
            : value == Fortification.CopperBar ? "brush.fortify.copper" : value == Fortification.IronBar ? "brush.fortify.iron"
            : "brush.fortify.gold";

        /// <summary>Câmara da árvore que libera a etapa do material (UpgradeEffects.FortifyTier).</summary>
        static string FortifyUnlocker(byte value) =>
            Fortification.TierOf(value) == 1 ? "FT" : Fortification.TierOf(value) == 2 ? "FP" : "FM";

        static string RepairStatus(AntColony colony) =>
            colony == null ? null : Loc.T("tip.st.repair", colony.RepairSites, colony.RepairedBlocks);

        static string MushroomStatus(AntColony colony) =>
            colony == null ? null : Loc.T("tip.st.mushroom.stock", colony.MushroomItems);

        static string WasteStatus(AntColony colony, PixelGrid grid)
        {
            if (colony == null)
                return null;
            if (grid.WasteRoomCount == 0)
                return Loc.T("tip.st.waste.paint");
            if (colony.WasteSpots == 0 && colony.WasteCells == 0)
                return Loc.T("tip.st.waste.nospot");
            return Loc.T("tip.st.waste.ok", colony.WasteSpots, colony.WasteCells, colony.WasteDeposited);
        }

        static string LeafRoomStatus(AntColony colony, PixelGrid grid)
        {
            if (colony == null)
                return null;
            if (grid.GetWasteKindCount((byte)Colony.WasteMode.LeavesToNutrient) == 0)
                return Loc.T("tip.st.leafroom.paint");
            return Loc.T("tip.st.leafroom.ok", colony.WasteSpotsOf(Colony.WasteMode.LeavesToNutrient), colony.LeavesToNutrients);
        }

        /// <summary>Sala de areia e água em terra fofa (REQ-120): sem sala, ou vagas, areia e água esperando e terra feita.</summary>
        static string SoilRoomStatus(AntColony colony, PixelGrid grid)
        {
            if (colony == null)
                return null;
            if (grid.GetWasteKindCount((byte)Colony.WasteMode.SandWaterToSoil) == 0)
                return Loc.T("tip.st.soilroom.paint");
            return Loc.T("tip.st.soilroom.ok", colony.WasteSpotsOf(Colony.WasteMode.SandWaterToSoil), colony.SoilRoomSand,
                         colony.SoilRoomWater, colony.SoilMixed);
        }

        /// <summary>Escola (REQ-112): sem sala, sem vaga, sem quem cuide ou quantas alunas há.</summary>
        static string SchoolStatus(AntColony colony, PixelGrid grid)
        {
            if (colony == null)
                return null;
            if (grid.SchoolRoomCount == 0)
                return Loc.T("tip.st.school.paint");
            if (colony.SchoolNeedsDesk)
                return Loc.T("tip.st.school.desk", Desk.StoneCost, Desk.LitterCost);
            if (colony.SchoolSlots == 0)
                return Loc.T("tip.st.school.noslot");
            if (colony.SchoolBlocks > 0 && colony.SchoolTenders == 0)
                return Loc.T(colony.SchoolBlocks == 1 ? "tip.st.school.notender.one" : "tip.st.school.notender", colony.SchoolBlocks);
            int built = colony.BuiltDesks;
            return Loc.T("tip.st.school.ok", colony.SchoolStudents, colony.SchoolSlots, built, colony.Desks.Count - built);
        }

        static string DewStatus(AntColony colony, PixelGrid grid)
        {
            if (colony == null)
                return null;
            switch (colony.DewState)
            {
                case DewRoomState.None: return Loc.T("tip.st.dew.paint");
                case DewRoomState.Soil: return Loc.T("tip.st.dew.soil", colony.DewSoilSpots);
                case DewRoomState.Leaf: return Loc.T("tip.st.dew.leaf", colony.DewLeafSpots);
                case DewRoomState.Stale: return Loc.T("tip.st.dew.stale", colony.DewStaleCount);
                case DewRoomState.NoSpot: return Loc.T("tip.st.dew.nospot");
                case DewRoomState.Paused: return Loc.T("tip.st.dew.paused");
                case DewRoomState.Full: return Loc.T("tip.st.dew.full");
                default:
                    return Loc.T("tip.st.dew.next", Mathf.CeilToInt(colony.DewSecondsToDrop), colony.DewDropPoints, colony.DewDrops);
            }
        }

        /// <summary>Por que a rainha está (ou não) pondo ovos, em frase corrida (a do cartão da rainha usa maiúsculas).</summary>
        static string BreedingStatus(AntColony colony)
        {
            switch (colony.Breeding)
            {
                case BreedingState.Paused: return Loc.T("tip.st.breed.paused");
                case BreedingState.WaitingQueenRoom:
                    return Loc.T(colony.QueenRoomSize == 0 ? "tip.st.breed.noqueenroom" : "tip.st.breed.queenout");
                case BreedingState.WaitingNursery:
                    if (colony.NurseryNeedsCrib)
                        return Loc.T("tip.st.breed.nocrib");
                    return Loc.T(colony.NurserySlots == 0 ? "tip.st.breed.nonursery" : "tip.st.breed.nurseryfull");

                case BreedingState.WaitingExpansion: return Loc.T("tip.st.breed.expand");
                case BreedingState.WaitingResources: return Loc.T("tip.st.breed.resources", colony.MinNutrientReserve);
                default: return Loc.T("tip.st.breed.next", UnityEngine.Mathf.CeilToInt(colony.Brood.SecondsToNextLay));
            }
        }
    }
}
