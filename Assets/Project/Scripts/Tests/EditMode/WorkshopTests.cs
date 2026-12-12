using Fabula.Incrementant.Menu;
using System;
using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Fundição, forja e equipamento (documento 45, REQ-071): minério + serapilheira viram barra; duas barras viram o
    /// equipamento que falta; a formiga veste o do papel dela, que acelera ou protege e, gasto, volta como barra.
    /// </summary>
    public sealed class WorkshopTests
    {
        const float Dt = 0.1f;

        // ---------------------------------------------------------------- fornos (REQ-114, etapa 3 do documento 51)

        /// <summary>Piso fundo (y 1-2 de terra) sob o túnel: a fundição pintada em y 3-5 tem onde embutir os fornos.</summary>
        const int Deep = 3;

        [Test]
        public void SmelterWithoutFurnace_DoesNotSmelt()
        {
            PixelGrid grid = MakeWorld();
            PaintRoom(grid, StorageKind.Smelter, 20);
            Assert.IsTrue(grid.SetStored(21, 1, StoredItems.Of(CellMaterial.IronOre)));
            Assert.IsTrue(grid.SetStored(23, 1, StoredItems.Litter), "Fica onde vai o lugar do forno: sai para perto.");
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);

            TickFor(colony, AntColony.SmeltSeconds * 2f);
            Assert.AreEqual(1, colony.Furnaces.Count, "21 células de vão: 1 lugar, em obra (não há pedra no mapa).");
            Assert.AreEqual(0, colony.BuiltFurnaces);
            Assert.AreEqual(0, colony.BarsSmelted, "Só os fornos prontos fundem.");
            Assert.AreEqual(1, Count(grid, CellMaterial.IronOre), "A sala continua guardando o minério.");
            Assert.AreEqual(1, Count(grid, CellMaterial.Litter) + Carrying(colony, CellMaterial.Litter), "A serapilheira não some.");
            Assert.IsNotNull(colony.FurnaceAt(23, 1), "O lugar fica no meio da sala.");
            Assert.AreEqual(StoredItems.None, grid.GetStored(23, 1), "A célula do forno não guarda item.");
        }

        [Test]
        public void FurnaceSites_GoInsideTheSmelter_OnePerTwelveCells()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Smelter, 28, Deep);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            colony.Tick(Dt);

            Assert.AreEqual(1, colony.Furnaces.Count, "21 células de vão: 1 forno.");
            Furnace f = colony.Furnaces[0];
            Assert.AreEqual(FurnaceSide.Room, f.Side);
            Assert.AreEqual(new Vector2Int(31, Deep + 1), f.Mouth, "Solto no vão, no meio da sala (folga igual dos dois lados).");
            Assert.AreEqual(new Vector2Int(31, Deep + 2), f.Access);
            Assert.AreEqual(new Vector2Int(31, Deep), f.Cell(4), "Chaminé embaixo da boca.");
            Assert.IsFalse(f.Built);
            Assert.AreEqual(FurnaceNeed.Stone, f.Need);
            Assert.AreSame(f, colony.FurnaceAt(30, Deep));
            Assert.IsNull(colony.FurnaceAt(29, Deep - 1), "O piso não é mais lugar de forno.");
        }

        [Test]
        public void FurnaceSites_SpreadThroughABigSmelter_WithoutTouching()
        {
            PixelGrid grid = MakeWorld(Deep);
            for (int x = 12; x <= 27; x++)
            for (int y = Deep; y <= Deep + 5; y++)
            {
                grid.Set(x, y, CellMaterial.Empty);
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Smelter, true));
            }
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            colony.Tick(Dt);

            int count = colony.Furnaces.Count;
            string where = string.Join(" ", System.Linq.Enumerable.Select(colony.Furnaces, f => f.Mouth.ToString()));
            Assert.GreaterOrEqual(count, 4, "96 células: até 8; cabem pelo menos 4 com folga. Bocas: " + where);
            int minX = int.MaxValue, maxX = int.MinValue;
            bool raised = false;
            for (int i = 0; i < count; i++)
            {
                Furnace f = colony.Furnaces[i];
                Assert.AreEqual(FurnaceSide.Room, f.Side);
                minX = Mathf.Min(minX, f.MouthX);
                maxX = Mathf.Max(maxX, f.MouthX);
                raised |= f.MouthY > Deep + 1;
                for (int j = i + 1; j < count; j++)
                for (int a = 0; a < 6; a++)
                for (int b = 0; b < 6; b++)
                {
                    Vector2Int d = f.Cell(a) - colony.Furnaces[j].Cell(b);
                    Assert.Greater(Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)), 1, "Fornos não se encostam.");
                }
            }
            Assert.Greater(maxX - minX, 8, "Espalhados pela largura da sala.");
            Assert.IsTrue(raised, "Também ocupam o alto da sala.");
        }

        [Test]
        public void Furnace_IsBuiltWithStoneSandAndWater_ThenSmelts()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Blocks, 12, Deep);
            PaintRoom(grid, StorageKind.Sand, 20, Deep);
            PaintRoom(grid, StorageKind.Smelter, 28, Deep);
            PaintRoom(grid, StorageKind.Water, 36, Deep);
            for (int i = 0; i < 3; i++)
                Assert.IsTrue(grid.SetStored(13 + i * 2, Deep, StoredItems.Of(CellMaterial.Rock)));
            Assert.IsTrue(grid.SetStored(21, Deep, StoredItems.Sand));
            Assert.IsTrue(grid.SetStored(23, Deep, StoredItems.Sand));
            Assert.IsTrue(grid.SetStored(37, Deep, StoredItems.Water));
            Assert.IsTrue(grid.SetStored(33, Deep, StoredItems.Of(CellMaterial.CopperOre)));
            Assert.IsTrue(grid.SetStored(34, Deep, StoredItems.Litter));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);

            Assert.IsTrue(TickUntil(colony, () => colony.FurnacesBuilt == 1, 300f), "As comuns levam 3 pedras, 2 areias e 1 água ao lugar.");
            Assert.AreEqual(1, colony.BuiltFurnaces);
            Assert.IsTrue(TickUntil(colony, () => colony.BarsSmelted == 1, 200f), "Sem fundidora, a comum carrega o forno, que funde.");
            Assert.IsTrue(TickUntil(colony, () => colony.Furnaces[0].Bar == CellMaterial.Empty, 100f), "Alguém tira a barra da boca.");
            Assert.AreEqual(1, Count(grid, CellMaterial.CopperBar) + Carrying(colony, CellMaterial.CopperBar));
        }

        [Test]
        public void BuiltFurnace_SmeltsOneLoadAtATime_AndTheBarWaitsInTheMouth()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Smelter, 28, Deep);
            Assert.IsTrue(grid.SetStored(32, Deep, StoredItems.Of(CellMaterial.IronOre)));
            Assert.IsTrue(grid.SetStored(33, Deep, StoredItems.Litter));
            Assert.IsTrue(grid.SetStored(34, Deep, StoredItems.Of(CellMaterial.GoldOre)), "Minério sem combustível espera.");
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            RestoreBuiltFurnace(colony);

            Assert.IsTrue(TickUntil(colony, () => colony.Furnaces[0].Lit, 100f), "A comum põe serapilheira e minério pela boca.");
            Assert.IsTrue(TickUntil(colony, () => colony.BarsSmelted == 1, AntColony.SmeltSeconds + 5f));
            Assert.IsTrue(TickUntil(colony, () => colony.Furnaces[0].Bar == CellMaterial.Empty, 100f));
            TickFor(colony, 10f);
            Assert.AreEqual(1, Count(grid, CellMaterial.IronBar) + Carrying(colony, CellMaterial.IronBar), "O ferro virou barra de ferro.");
            Assert.AreEqual(0, Count(grid, CellMaterial.Litter), "A serapilheira queimou.");
            Assert.AreEqual(1, Count(grid, CellMaterial.GoldOre) + Carrying(colony, CellMaterial.GoldOre), "O ouro espera mais combustível.");
            Assert.AreEqual(1, colony.BarsSmelted);
        }

        [Test]
        public void DugFurnace_ComesApart_AndReturnsItsMaterial()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Smelter, 28, Deep);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            RestoreBuiltFurnace(colony, ore: CellMaterial.CopperOre);
            colony.Tick(Dt);
            Assert.AreEqual(1, colony.BuiltFurnaces);

            grid.Set(28, Deep - 2, CellMaterial.Empty);
            colony.Tick(Dt);
            Assert.AreEqual(0, colony.BuiltFurnaces, "Uma célula cavada desfaz o forno.");
            Assert.AreEqual(3, Count(grid, CellMaterial.Rock) + Carrying(colony, CellMaterial.Rock), "As pedras voltam ao chão.");
            Assert.AreEqual(2, Count(grid, CellMaterial.Sand) + Carrying(colony, CellMaterial.Sand));
            Assert.AreEqual(1, Count(grid, CellMaterial.CopperOre) + Carrying(colony, CellMaterial.CopperOre), "O minério da boca também.");
        }

        [Test]
        public void Apprentice_FurnaceAndAnvil_AreBornBuilt_AndReturnNothingWhenDug()
        {
            // Pedido de 2026-12-11: no Aprendiz as obras já vêm construídas (a bigorna no nível do ouro).
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Smelter, 28, Deep);
            PaintRoom(grid, StorageKind.Forge, 60, Deep);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            colony.Difficulty = Fabula.Incrementant.Menu.GameDifficulty.Apprentice;
            colony.Tick(Dt);

            Assert.AreEqual(1, colony.Furnaces.Count);
            Assert.IsTrue(colony.Furnaces[0].Built, "O forno nasce pronto.");
            Assert.AreEqual(1, colony.Anvils.Count);
            Assert.IsTrue(colony.Anvils[0].Built, "A bigorna nasce pronta.");
            Assert.AreEqual(CellMaterial.GoldOre, colony.Anvils[0].Metal);
            Assert.AreEqual(1, colony.FurnacesBuilt);

            grid.Set(28, Deep - 2, CellMaterial.Empty);
            colony.Tick(Dt);
            Assert.IsTrue(System.Linq.Enumerable.All(colony.Furnaces, f => f.Built), "O forno refeito pela sala também nasce pronto.");
            Assert.AreEqual(0, Count(grid, CellMaterial.Rock) + Carrying(colony, CellMaterial.Rock), "A obra pronta não devolve material.");
            Assert.AreEqual(0, Count(grid, CellMaterial.Sand) + Carrying(colony, CellMaterial.Sand));
        }

        [Test]
        public void Furnaces_GoThroughTheSave()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Smelter, 28, Deep);
            AntColony colony = MakeColony(grid, Deep);
            RestoreBuiltFurnace(colony, ore: CellMaterial.GoldOre);
            var records = new System.Collections.Generic.List<AntColony.FurnaceRecord>();
            colony.ExportFurnaces(records);

            var snapshot = new GameSnapshot { Furnaces = records.ToArray() };
            AntColony loaded = MakeColony(grid, Deep);
            loaded.RestoreFurnaces(snapshot.Furnaces);
            Assert.AreEqual(1, loaded.Furnaces.Count);
            Furnace f = loaded.Furnaces[0];
            Assert.IsTrue(f.Built);
            Assert.IsTrue(f.Fuel);
            Assert.AreEqual(CellMaterial.GoldOre, f.Ore);
            Assert.AreEqual(new Vector2Int(29, Deep - 1), f.Mouth);
            Assert.GreaterOrEqual(GameSnapshot.CurrentVersion, 35); // os fornos entraram na versão 35
        }

        [Test]
        public void FullChain_OreAndLitterFromTheDepots_BecomeAToolThatAWorkerEquips()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Ore, 12, Deep);
            PaintRoom(grid, StorageKind.Litter, 20, Deep);
            PaintRoom(grid, StorageKind.Smelter, 28, Deep);
            PaintRoom(grid, StorageKind.Forge, 36, Deep);
            PaintRoom(grid, StorageKind.Armory, 44, Deep);
            Assert.IsTrue(grid.SetStored(13, Deep, StoredItems.Of(CellMaterial.CopperOre)));
            Assert.IsTrue(grid.SetStored(15, Deep, StoredItems.Of(CellMaterial.CopperOre)));
            Assert.IsTrue(grid.SetStored(21, Deep, StoredItems.Litter));
            Assert.IsTrue(grid.SetStored(23, Deep, StoredItems.Litter));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            RestoreBuiltFurnace(colony, fuel: false);
            RestoreBuiltAnvil(colony);
            colony.SpawnAt(AntRole.Smith, 40, Deep); // sem ferreira, ninguém forja (REQ-114)

            Assert.IsTrue(TickUntil(colony, () => colony.BarsSmelted == 2, 300f), "As formigas carregam o forno com o minério e a serapilheira.");
            Assert.IsTrue(TickUntil(colony, () => colony.ItemsForged == 1, 300f), "A ferreira carrega a bigorna com as barras e forja o equipamento que falta.");
            Assert.IsTrue(TickUntil(colony, () => Equipped(colony) > 0, 200f), "A ferramenta vai ao armazém e uma operária a veste.");
            foreach (Ant ant in colony.Ants)
                if (ant.Tool != CellMaterial.Empty)
                    Assert.AreEqual(CellMaterial.CopperTool, ant.Tool, "Comum ganha ferramenta (não arma nem armadura).");
        }

        /// <summary>Forno pronto no piso da fundição de <see cref="PaintRoom"/> em x 28 (boca em 29), como viria de um save.</summary>
        static void RestoreBuiltFurnace(AntColony colony, bool fuel = false, CellMaterial ore = CellMaterial.Empty)
        {
            colony.RestoreFurnaces(new[]
            {
                new AntColony.FurnaceRecord
                {
                    X = 29, Y = Deep - 1, Side = (byte)FurnaceSide.Floor, Stone = Furnace.StoneCost, Sand = Furnace.SandCost,
                    Water = Furnace.WaterCost, Fuel = fuel || ore != CellMaterial.Empty, Ore = (byte)ore,
                },
            });
        }

        /// <summary>Bigorna pronta no piso da forja de <see cref="PaintRoom"/> em x 36 (boca em 37), como viria de um save.</summary>
        static void RestoreBuiltAnvil(AntColony colony, CellMaterial metal = CellMaterial.CopperOre, int bars = 0,
                                      CellMaterial barMetal = CellMaterial.Empty)
        {
            colony.RestoreAnvils(new[]
            {
                new AntColony.AnvilRecord
                {
                    X = 37, Y = Deep - 1, Side = (byte)FurnaceSide.Floor, Stone = Anvil.StoneCost, Water = Anvil.WaterCost,
                    Metal = (byte)metal, Bars = (byte)bars, BarMetal = (byte)barMetal,
                },
            });
        }

        // ---------------------------------------------------------------- bigornas (REQ-114, etapa 4 do documento 51)

        [Test]
        public void AnvilSites_GoInsideTheForge_AndForgeWithoutAnvilDoesNotForge()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Forge, 36, Deep);
            Assert.IsTrue(grid.SetStored(40, Deep, StoredItems.Of(CellMaterial.CopperBar)));
            Assert.IsTrue(grid.SetStored(41, Deep, StoredItems.Of(CellMaterial.CopperBar)));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            colony.SpawnAt(AntRole.Smith, 40, Deep);
            colony.Tick(Dt);

            Assert.AreEqual(1, colony.Anvils.Count, "21 células de vão: 1 bigorna.");
            Anvil a = colony.Anvils[0];
            Assert.AreEqual(FurnaceSide.Room, a.Side);
            Assert.AreEqual(new Vector2Int(39, Deep + 1), a.Mouth);
            Assert.AreEqual(AnvilNeed.Stone, a.Need);
            Assert.AreSame(a, colony.AnvilAt(38, Deep));
            Assert.AreEqual(0, colony.Furnaces.Count, "A forja não ganha fornos.");
            TickFor(colony, AntColony.ForgeSeconds * 2f);
            Assert.AreEqual(0, colony.ItemsForged, "Só as bigornas forjam: a sala só guarda as barras.");
            Assert.AreEqual(1, colony.AutomaticNeed(AntRole.Smith), "Com a forja pintada, uma ferreira para construir.");
        }

        [Test]
        public void Anvil_IsBuiltWithStoneOreAndWater_AndTheOreSetsItsTier()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Blocks, 12, Deep);
            PaintRoom(grid, StorageKind.Ore, 20, Deep);
            PaintRoom(grid, StorageKind.Water, 28, Deep);
            PaintRoom(grid, StorageKind.Forge, 36, Deep);
            for (int i = 0; i < 3; i++)
                Assert.IsTrue(grid.SetStored(13 + i * 2, Deep, StoredItems.Of(CellMaterial.Rock)));
            Assert.IsTrue(grid.SetStored(21, Deep, StoredItems.Of(CellMaterial.IronOre)));
            Assert.IsTrue(grid.SetStored(29, Deep, StoredItems.Water));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);

            Assert.IsTrue(TickUntil(colony, () => colony.AnvilsBuilt == 1, 300f), "As comuns levam 3 pedras, 1 minério e 1 água ao lugar.");
            Anvil a = colony.Anvils[0];
            Assert.AreEqual(CellMaterial.IronOre, a.Metal);
            Assert.AreEqual(1, a.Tier);
            Assert.AreEqual(0.85f, a.TimeFactor, 1e-5f, "Bigorna de ferro forja em ×0,85 do tempo.");
            Assert.AreEqual(AnvilNeed.Bar, a.Need);
            Assert.AreEqual(1, colony.AutomaticNeed(AntRole.Smith), "Uma ferreira por bigorna pronta.");
        }

        [Test]
        public void Anvil_ForgesOnlyWithTheSmithBeside_AndTheItemGoesToTheArmory()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Forge, 36, Deep);
            PaintRoom(grid, StorageKind.Armory, 44, Deep);
            Assert.IsTrue(grid.SetStored(40, Deep, StoredItems.Of(CellMaterial.IronBar)));
            Assert.IsTrue(grid.SetStored(41, Deep, StoredItems.Of(CellMaterial.IronBar)));
            Assert.IsTrue(grid.SetStored(42, Deep, StoredItems.Of(CellMaterial.CopperBar)), "Barra sozinha de outro metal fica.");
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            RestoreBuiltAnvil(colony, metal: CellMaterial.GoldOre);

            TickFor(colony, AntColony.ForgeSeconds * 2f);
            Assert.AreEqual(0, colony.Anvils[0].Bars, "Sem ferreira, ninguém carrega a bigorna.");
            Assert.AreEqual(0, colony.ItemsForged, "Sem ferreira, ninguém forja.");

            colony.SpawnAt(AntRole.Smith, 40, Deep);
            Assert.IsTrue(TickUntil(colony, () => colony.Anvils[0].Hot, 100f), "A ferreira põe as 2 barras de ferro e começa a forjar.");
            Assert.AreEqual(1, colony.Anvils[0].Bars, "A segunda barra é gasta quando ela começa.");
            Assert.AreEqual(CellMaterial.IronBar, colony.Anvils[0].BarMetal);
            float started = 0f;
            Assert.IsTrue(TickUntil(colony, () => { started += Dt; return colony.ItemsForged == 1; }, AntColony.ForgeSeconds));
            Assert.Less(started, AntColony.ForgeSeconds * 0.75f, "Bigorna de ouro forja em ×0,7 do tempo.");
            Assert.IsTrue(TickUntil(colony, () => Count(grid, CellMaterial.IronTool) == 1 || Equipped(colony) > 0, 100f),
                          "A ferramenta de ferro sai da boca para o armazém.");
            Assert.AreEqual(CellMaterial.Empty, colony.Anvils[0].Item);
            Assert.AreEqual(1, Count(grid, CellMaterial.CopperBar) + Carrying(colony, CellMaterial.CopperBar));
        }

        [Test]
        public void DugAnvil_ComesApart_AndAnvilsGoThroughTheSave()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Forge, 36, Deep);
            AntColony colony = MakeColony(grid, Deep);
            RestoreBuiltAnvil(colony, metal: CellMaterial.IronOre, bars: 1, barMetal: CellMaterial.GoldBar);
            var records = new System.Collections.Generic.List<AntColony.AnvilRecord>();
            colony.ExportAnvils(records);
            AntColony loaded = MakeColony(grid, Deep);
            loaded.RestoreAnvils(new GameSnapshot { Anvils = records.ToArray() }.Anvils);
            Assert.AreEqual(1, loaded.Anvils.Count);
            Anvil a = loaded.Anvils[0];
            Assert.IsTrue(a.Built);
            Assert.AreEqual(CellMaterial.IronOre, a.Metal);
            Assert.AreEqual(1, a.Bars);
            Assert.AreEqual(CellMaterial.GoldBar, a.BarMetal);

            loaded.Tick(Dt);
            Assert.AreEqual(1, loaded.BuiltAnvils);
            grid.Set(38, Deep - 2, CellMaterial.Empty);
            loaded.Tick(Dt);
            Assert.AreEqual(0, loaded.BuiltAnvils, "Uma célula cavada desfaz a bigorna.");
            Assert.AreEqual(3, Count(grid, CellMaterial.Rock) + Carrying(loaded, CellMaterial.Rock));
            Assert.AreEqual(1, Count(grid, CellMaterial.IronOre) + Carrying(loaded, CellMaterial.IronOre), "O minério da obra volta.");
            Assert.AreEqual(1, Count(grid, CellMaterial.GoldBar) + Carrying(loaded, CellMaterial.GoldBar), "A barra da boca também.");
        }

        // ---------------------------------------------------------------- escolha da produção (REQ-150)

        [Test]
        public void ChosenBar_TheFurnaceSmeltsOnlyThatMetal()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Smelter, 28, Deep);
            Assert.IsTrue(grid.SetStored(31, Deep, StoredItems.Of(CellMaterial.IronOre)));
            Assert.IsTrue(grid.SetStored(32, Deep, StoredItems.Litter));
            Assert.IsTrue(grid.SetStored(33, Deep, StoredItems.Litter));
            Assert.IsTrue(grid.SetStored(34, Deep, StoredItems.Of(CellMaterial.GoldOre)));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            colony.Production.SetRecipe(SmeltRecipe.GoldBar);
            RestoreBuiltFurnace(colony);

            Assert.IsTrue(TickUntil(colony, () => colony.Furnaces[0].Lit, 100f), "A comum carrega o forno.");
            Assert.AreEqual(CellMaterial.GoldOre, colony.Furnaces[0].Ore, "O forno só aceita o ouro, mesmo com o ferro mais perto.");
            Assert.IsTrue(TickUntil(colony, () => colony.BarsSmelted == 1, AntColony.SmeltSeconds + 5f));
            TickFor(colony, AntColony.SmeltSeconds * 2f);
            Assert.AreEqual(1, colony.BarsSmelted, "Sem mais ouro, o forno não funde o ferro.");
            Assert.AreEqual(1, Count(grid, CellMaterial.IronOre) + Carrying(colony, CellMaterial.IronOre));

            colony.Production.SetRecipe(SmeltRecipe.Auto);
            Assert.IsTrue(TickUntil(colony, () => colony.BarsSmelted == 2, 200f), "No automático, o ferro também vira barra.");
        }

        // ---------------------------------------------------------------- conversões da fundição (REQ-151)

        [Test]
        public void FoodToDirt_TheFurnaceTurnsAPlantPieceIntoSoil_ThatGoesToTheBuildingStorage()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Smelter, 28, Deep);
            PaintRoom(grid, StorageKind.Food, 36, Deep);
            PaintRoom(grid, StorageKind.Blocks, 44, Deep);
            Assert.IsTrue(grid.SetStored(31, Deep, StoredItems.Of(CellMaterial.CopperOre)));
            Assert.IsTrue(grid.SetStored(32, Deep, StoredItems.Litter));
            Assert.IsTrue(grid.SetStored(37, Deep, StoredItems.Of(CellMaterial.PlantGrass)));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            colony.Production.SetRecipe(SmeltRecipe.FoodToDirt);
            RestoreBuiltFurnace(colony);

            Assert.IsTrue(TickUntil(colony, () => colony.Furnaces[0].Lit, 100f), "A comum carrega o forno com a planta e a serapilheira.");
            Assert.AreEqual(CellMaterial.PlantGrass, colony.Furnaces[0].Ore, "Na conversão o forno não aceita o minério.");
            Assert.IsTrue(TickUntil(colony, () => colony.FurnaceConversions == 1, AntColony.SmeltSeconds + 5f));
            Assert.AreEqual(0, colony.BarsSmelted, "Terra não conta como barra.");
            Assert.AreEqual(WorkshopProduction.ConversionYield, colony.Furnaces[0].BarCount + Carrying(colony, CellMaterial.Spoil) +
                            Count(grid, CellMaterial.Spoil), "1 planta rende 5 terras.");
            Assert.IsTrue(TickUntil(colony, () => Count(grid, CellMaterial.Spoil, StorageKind.Blocks) == WorkshopProduction.ConversionYield, 300f),
                          "As 5 terras soltas saem da boca, uma por viagem, e vão ao depósito de construção.");
            Assert.AreEqual(CellMaterial.Empty, colony.Furnaces[0].Bar, "A boca fica vazia depois da última.");
            Assert.AreEqual(0, Count(grid, CellMaterial.PlantGrass) + Carrying(colony, CellMaterial.PlantGrass), "A planta foi gasta.");
            Assert.AreEqual(1, Count(grid, CellMaterial.CopperOre) + Carrying(colony, CellMaterial.CopperOre), "O minério fica.");
            Assert.IsTrue(colony.Furnaces[0].Fuel, "Na conversão a serapilheira dura: só a planta é consumida.");
        }

        [Test]
        public void DirtToStone_TheFurnaceTurnsSoilIntoStone_AndALoadedFurnaceComesBackFromTheSave()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Smelter, 28, Deep);
            PaintRoom(grid, StorageKind.Blocks, 36, Deep);
            Assert.IsTrue(grid.SetStored(32, Deep, StoredItems.Litter));
            // A terra como o depósito de construção a guarda: terra solta.
            Assert.IsTrue(grid.SetStored(37, Deep, StoredItems.Of(CellMaterial.Spoil)));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            colony.Production.SetRecipe(SmeltRecipe.DirtToStone);
            // Forno de um save, já aceso com terra: a carga de conversão volta do save.
            RestoreBuiltFurnace(colony, ore: CellMaterial.Dirt);
            Assert.IsTrue(colony.Furnaces[0].Lit, "A terra na boca volta do save.");

            Assert.IsTrue(TickUntil(colony, () => colony.FurnaceConversions == 2, 2f * AntColony.SmeltSeconds + 100f),
                          "A pedra sai da terra do save e da terra que a comum busca no depósito de construção.");
            Assert.AreEqual(0, colony.BarsSmelted);
            Assert.IsTrue(TickUntil(colony, () => Count(grid, CellMaterial.Rock, StorageKind.Blocks) == 2 * WorkshopProduction.ConversionYield, 400f),
                          "Cada terra rende 5 pedras, que vão ao depósito de construção.");
            Assert.AreEqual(0, Count(grid, CellMaterial.Spoil) + Carrying(colony, CellMaterial.Spoil), "A terra foi gasta.");
            Assert.AreEqual(1, Count(grid, CellMaterial.Litter) + Carrying(colony, CellMaterial.Litter),
                            "A serapilheira do save durou as duas cargas: a da sala não foi gasta.");
            Assert.IsTrue(colony.Furnaces[0].Fuel);
        }

        [Test]
        public void ChosenEquipment_TheForgeMakesThatKindFromThatMetal()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Forge, 36, Deep);
            PaintRoom(grid, StorageKind.Wardrobe, 44, Deep);
            Assert.IsTrue(grid.SetStored(40, Deep, StoredItems.Of(CellMaterial.IronBar)));
            Assert.IsTrue(grid.SetStored(41, Deep, StoredItems.Of(CellMaterial.IronBar)));
            Assert.IsTrue(grid.SetStored(42, Deep, StoredItems.Of(CellMaterial.CopperBar)));
            Assert.IsTrue(grid.SetStored(42, Deep + 1, StoredItems.Of(CellMaterial.CopperBar)));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            RestoreBuiltAnvil(colony);
            // No automático sairia o que mais falta (a ferramenta das operárias) do melhor metal (ferro).
            colony.Production.SetForgeKind(EquipKind.Armor);
            colony.Production.SetForgeMetal(0);
            colony.SpawnAt(AntRole.Smith, 40, Deep);
            Assert.IsTrue(TickUntil(colony, () => colony.Anvils[0].Hot, 100f),
                          "Com o tipo escolhido e vaga no armazém de roupas, a ferreira forja mesmo sem guerreira.");
            Assert.AreEqual(EquipKind.Armor, colony.Anvils[0].Making);
            Assert.AreEqual(CellMaterial.CopperBar, colony.Anvils[0].BarMetal, "Usa o cobre escolhido, não o ferro (melhor).");
            Assert.IsTrue(TickUntil(colony, () => colony.ItemsForged == 1, AntColony.ForgeSeconds + 5f));
            Assert.IsTrue(TickUntil(colony, () => Count(grid, CellMaterial.CopperArmor, StorageKind.Wardrobe) == 1, 100f),
                          "A armadura de cobre vai ao armazém de roupas.");
            Assert.AreEqual(2, Count(grid, CellMaterial.IronBar) + Carrying(colony, CellMaterial.IronBar), "O ferro fica.");
        }

        [Test]
        public void ForgeSand_TheSmithTurnsOneStoneIntoFiveSand_ThatGoToTheSandStorage()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Forge, 36, Deep);
            PaintRoom(grid, StorageKind.Sand, 44, Deep);
            Assert.IsTrue(grid.SetStored(41, Deep, StoredItems.Of(CellMaterial.Rock)));
            // Barras ao alcance: na conversão a forja não as usa.
            Assert.IsTrue(grid.SetStored(42, Deep, StoredItems.Of(CellMaterial.CopperBar)));
            Assert.IsTrue(grid.SetStored(42, Deep + 1, StoredItems.Of(CellMaterial.CopperBar)));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            RestoreBuiltAnvil(colony);
            colony.Production.SetForgeSand();
            colony.SpawnAt(AntRole.Smith, 40, Deep);

            Assert.IsTrue(TickUntil(colony, () => colony.Anvils[0].Crushing, 100f), "A ferreira põe a pedra na bigorna e bate.");
            Assert.IsTrue(colony.Anvils[0].HoldsStone);
            Assert.IsTrue(TickUntil(colony, () => colony.SandCrushed == 1, AntColony.ForgeSeconds + 5f));
            Assert.AreEqual(0, colony.ItemsForged, "Areia não conta como equipamento.");
            Assert.AreEqual(WorkshopProduction.ConversionYield, colony.Anvils[0].ItemCount);
            Assert.IsTrue(TickUntil(colony, () => colony.Anvils[0].ItemCount < WorkshopProduction.ConversionYield, 100f));
            Assert.AreEqual(WorkshopProduction.ConversionYield - colony.Tree.SoilCapacity(AntRole.Smith), colony.Anvils[0].ItemCount,
                            "A ferreira leva de uma vez a carga de terra dela (3), não uma areia por viagem.");
            Assert.IsTrue(TickUntil(colony, () => Count(grid, CellMaterial.Sand, StorageKind.Sand) == WorkshopProduction.ConversionYield, 300f),
                          "As 5 areias saem da boca e vão ao depósito de areia.");
            Assert.AreEqual(0, Count(grid, CellMaterial.Rock) + Carrying(colony, CellMaterial.Rock), "A pedra foi gasta.");
            Assert.AreEqual(2, Count(grid, CellMaterial.CopperBar) + Carrying(colony, CellMaterial.CopperBar), "As barras ficam.");

            // Escolher um equipamento tira a forja da areia.
            colony.Production.SetForgeKind(EquipKind.None);
            Assert.IsFalse(colony.Production.ForgeSand);
        }

        [Test]
        public void Easy_TheFurnaceMakesTwoBars_FromOneOre()
        {
            // REQ-185: no Fácil, cada 1 de entrada rende 2 do resultado.
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Smelter, 28, Deep);
            Assert.IsTrue(grid.SetStored(32, Deep, StoredItems.Of(CellMaterial.IronOre)));
            Assert.IsTrue(grid.SetStored(33, Deep, StoredItems.Litter));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            colony.Difficulty = GameDifficulty.Easy;
            RestoreBuiltFurnace(colony);

            Assert.IsTrue(TickUntil(colony, () => colony.BarsSmelted == 1, 100f + AntColony.SmeltSeconds));
            Assert.AreEqual(2, colony.Furnaces[0].BarCount, "Duas barras na boca.");
            Assert.IsTrue(TickUntil(colony, () => colony.Furnaces[0].Bar == CellMaterial.Empty, 200f));
            TickFor(colony, 10f);
            Assert.AreEqual(2, Count(grid, CellMaterial.IronBar) + Carrying(colony, CellMaterial.IronBar));
        }

        [Test]
        public void Easy_TheAnvilMakesTwoItems_AndOneStoneMakesTenSand()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Forge, 36, Deep);
            PaintRoom(grid, StorageKind.Armory, 44, Deep);
            Assert.IsTrue(grid.SetStored(40, Deep, StoredItems.Of(CellMaterial.IronBar)));
            Assert.IsTrue(grid.SetStored(41, Deep, StoredItems.Of(CellMaterial.IronBar)));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            colony.Difficulty = GameDifficulty.Easy;
            RestoreBuiltAnvil(colony);
            colony.SpawnAt(AntRole.Smith, 40, Deep);

            Assert.IsTrue(TickUntil(colony, () => colony.ItemsForged == 1, 100f + AntColony.ForgeSeconds));
            Assert.AreEqual(2, colony.Anvils[0].ItemCount, "As 2 barras rendem 2 equipamentos.");
            Assert.IsTrue(TickUntil(colony, () => colony.Anvils[0].Item == CellMaterial.Empty, 300f), "Os dois saem da boca, um por viagem.");

            colony.Production.SetForgeSand();
            Assert.IsTrue(grid.SetStored(42, Deep, StoredItems.Of(CellMaterial.Rock)));
            Assert.IsTrue(TickUntil(colony, () => colony.SandCrushed == 1, 100f + AntColony.ForgeSeconds));
            Assert.AreEqual(WorkshopProduction.ConversionYield * 2, colony.Anvils[0].ItemCount, "1 pedra rende 10 areias.");
        }

        [Test]
        public void ConversionProducts_GoThroughTheSave()
        {
            PixelGrid grid = MakeWorld(Deep);
            AntColony colony = MakeColony(grid, Deep);
            colony.RestoreFurnaces(new[]
            {
                new AntColony.FurnaceRecord
                {
                    X = 29, Y = Deep - 1, Side = (byte)FurnaceSide.Floor, Stone = Furnace.StoneCost, Sand = Furnace.SandCost,
                    Water = Furnace.WaterCost, Bar = (byte)CellMaterial.Rock, BarCount = 3,
                },
            });
            colony.RestoreAnvils(new[]
            {
                new AntColony.AnvilRecord
                {
                    X = 37, Y = Deep - 1, Side = (byte)FurnaceSide.Floor, Stone = Anvil.StoneCost, Water = Anvil.WaterCost,
                    Metal = (byte)CellMaterial.CopperOre, Bars = 1, BarMetal = (byte)CellMaterial.Rock, Crushing = true,
                },
            });
            var furnaces = new List<AntColony.FurnaceRecord>();
            var anvils = new List<AntColony.AnvilRecord>();
            colony.ExportFurnaces(furnaces);
            colony.ExportAnvils(anvils);
            Assert.AreEqual(3, furnaces[0].BarCount);
            Assert.IsTrue(anvils[0].Crushing && colony.Anvils[0].Hot, "A pedra sendo quebrada volta do save.");

            // Save anterior à versão 52: sem contagem, o produto na boca vale 1.
            colony.RestoreFurnaces(new[]
            {
                new AntColony.FurnaceRecord
                {
                    X = 29, Y = Deep - 1, Side = (byte)FurnaceSide.Floor, Stone = Furnace.StoneCost, Sand = Furnace.SandCost,
                    Water = Furnace.WaterCost, Bar = (byte)CellMaterial.CopperBar,
                },
            });
            Assert.AreEqual(1, colony.Furnaces[0].BarCount);
        }

        [Test]
        public void Production_GoesThroughTheSave_AndOldSavesComeBackOnAutomatic()
        {
            var production = new WorkshopProduction();
            production.SetRecipe(SmeltRecipe.IronBar);
            production.SetForgeKind(EquipKind.Weapon);
            production.SetForgeMetal(2);
            production.Export(out byte recipe, out byte kind, out byte metal);

            var loaded = new WorkshopProduction();
            loaded.Restore(recipe, kind, metal, false);
            Assert.AreEqual(SmeltRecipe.IronBar, loaded.Recipe);
            Assert.AreEqual(1, loaded.SmeltMetal);
            Assert.AreEqual(EquipKind.Weapon, loaded.ForgeKind);
            Assert.AreEqual(2, loaded.ForgeMetal);

            loaded.Restore(recipe, kind, metal, true);
            Assert.IsTrue(loaded.ForgeSand, "A areia da forja vai à parte (versão 52) e guarda o tipo escolhido.");
            Assert.AreEqual(EquipKind.Weapon, loaded.ForgeKind);

            loaded.Restore(0, 0, 0, false); // campos de um save anterior à versão 51
            Assert.AreEqual(SmeltRecipe.Auto, loaded.Recipe);
            Assert.AreEqual(EquipKind.None, loaded.ForgeKind);
            Assert.AreEqual(-1, loaded.ForgeMetal);
            Assert.IsTrue(loaded.SmeltsOre(CellMaterial.GoldOre) && loaded.SmeltsOre(CellMaterial.CopperOre));

            loaded.Restore(200, 9, 9, false); // valores desconhecidos voltam ao automático
            Assert.AreEqual(SmeltRecipe.Auto, loaded.Recipe);
            Assert.AreEqual(EquipKind.None, loaded.ForgeKind);
            Assert.AreEqual(-1, loaded.ForgeMetal);
            Assert.GreaterOrEqual(GameSnapshot.CurrentVersion, 52);
        }

        [Test]
        public void WornEquipment_AndWorkshopLining_GoThroughTheSave()
        {
            var settings = new TerrainSettings();
            var grid = new PixelGrid(settings.Width, settings.Height);
            TerrainLayout layout = TerrainGenerator.Generate(grid, settings, 99);
            var colony = new AntColony(grid, new ColonySettings(), layout, 99);
            Assert.Greater(colony.Ants.Count, 0);
            Ant first = colony.Ants[0];
            first.Tool = CellMaterial.IronTool;
            first.Weapon = CellMaterial.GoldWeapon;
            first.Armor = CellMaterial.CopperArmor;
            // Reboco da forja e dos armazéns (KI-061): passa de 15 e não cabia nos 4 bits de Marked.
            var lined = new System.Collections.Generic.List<(int x, int y, byte kind)>();
            RectInt active = grid.Active;
            var rooms = new Queue<Colony.PaintRoom>(new[] { Colony.PaintRoom.Forge, Colony.PaintRoom.Armory, Colony.PaintRoom.Wardrobe });
            for (int y = active.yMin; y < active.yMax && rooms.Count > 0; y++)
            for (int x = active.xMin; x < active.xMax && rooms.Count > 0; x += 7)
            {
                if (grid.Get(x, y) == CellMaterial.Empty)
                    continue;
                byte kind = RoomLining.KindOf(rooms.Dequeue());
                Assert.IsTrue(grid.SetLining(x, y, kind));
                lined.Add((x, y, kind));
            }
            Assert.AreEqual(3, lined.Count, "Achou três células sólidas para o reboco.");

            var stream = new System.IO.MemoryStream();
            GameSnapshot.Capture(grid, colony, new RainSimulation(new RainSettings(), 99),
                new WaterSimulation(new WaterSettings(), grid, 99), 0, 99, 1.0).Write(stream);
            stream.Position = 0;
            GameSnapshot loaded = GameSnapshot.Read(stream);

            var grid2 = new PixelGrid(settings.Width, settings.Height);
            TerrainLayout layout2 = TerrainGenerator.Generate(grid2, settings, 99);
            loaded.ApplyTo(grid2);
            var colony2 = new AntColony(grid2, new ColonySettings(), layout2, 99);
            loaded.ApplyTo(colony2);

            Ant back = colony2.Ants[0];
            Assert.AreEqual(CellMaterial.IronTool, back.Tool);
            Assert.AreEqual(CellMaterial.GoldWeapon, back.Weapon);
            Assert.AreEqual(CellMaterial.CopperArmor, back.Armor);
            for (int i = 1; i < colony2.Ants.Count; i++)
                Assert.AreEqual(CellMaterial.Empty, colony2.Ants[i].Tool, "Quem não vestia nada volta sem nada.");
            foreach ((int x, int y, byte kind) in lined)
                Assert.AreEqual(kind, grid2.GetLining(x, y), $"Reboco {kind} em ({x},{y}).");
        }

        // ---------------------------------------------------------------- fundidora e ferreira (REQ-114, documento 51)

        [Test]
        public void Smelters_SupplyTheSmelter_FromTheDepots()
        {
            PixelGrid grid = MakeWorld(Deep);
            PaintRoom(grid, StorageKind.Ore, 12, Deep);
            PaintRoom(grid, StorageKind.Litter, 20, Deep);
            PaintRoom(grid, StorageKind.Smelter, 28, Deep);
            Assert.IsTrue(grid.SetStored(13, Deep, StoredItems.Of(CellMaterial.IronOre)));
            Assert.IsTrue(grid.SetStored(21, Deep, StoredItems.Litter));
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid, Deep);
            RestoreBuiltFurnace(colony);
            // Só fundidoras: a comum também abastece, então ela sai do teste.
            foreach (Ant ant in colony.Ants)
                ant.Role = AntRole.Smelter;

            Assert.IsTrue(TickUntil(colony, () => colony.BarsSmelted == 1, 200f), "As fundidoras carregam o forno.");
            Assert.AreEqual(1, colony.AutomaticNeed(AntRole.Smelter), "Com a fundição, o automático cria uma fundidora.");
            Assert.AreEqual(0, colony.AutomaticNeed(AntRole.Smith), "Sem forja, nenhuma ferreira.");
        }

        [Test]
        public void SmelterAndSmith_AreUnlockedBySmelterRockBreakingAndForge()
        {
            UpgradeDef smelter = UpgradeCatalog.Get("U0"), smith = UpgradeCatalog.Get("H0");
            CollectionAssert.AreEquivalent(new[] { "FU", "ER" }, Ids(smelter), "A fundidora pede a fundição e a quebra de rocha.");
            CollectionAssert.AreEquivalent(new[] { "FO" }, Ids(smith), "A ferreira pede a forja.");
            Assert.AreEqual(QueenNode.U0, smelter.QueenNode);
            Assert.AreEqual(QueenNode.H0, smith.QueenNode);
            Assert.LessOrEqual(UpgradeCatalog.Get("FU").Tier, smelter.Tier);
            Assert.LessOrEqual(UpgradeCatalog.Get("FO").Tier, smith.Tier);

            var tree = new QueenTree();
            Assert.IsFalse(tree.IsRoleUnlocked(AntRole.Smelter) || tree.IsRoleUnlocked(AntRole.Smith));
            tree.Restore((1UL << (int)QueenNode.U0) | (1UL << (int)QueenNode.H0));
            Assert.IsTrue(tree.IsRoleUnlocked(AntRole.Smelter) && tree.IsRoleUnlocked(AntRole.Smith));
            Assert.Greater(AntRoles.FoodCost(AntRole.Smith), AntRoles.FoodCost(AntRole.Smelter));
            Assert.IsFalse(AntRoles.FetchesNutrients(AntRole.Smelter) || AntRoles.FetchesNutrients(AntRole.Smith));
        }

        // ---------------------------------------------------------------- habilidades (REQ-114, seção 4 do documento 51)

        /// <summary>Compra as linhas inteiras (todas as etapas no nível máximo).</summary>
        static void Buy(AntColony colony, params string[] lines)
        {
            var ids = new System.Collections.Generic.List<string>();
            var levels = new System.Collections.Generic.List<int>();
            foreach (string line in lines)
                for (int k = 1; UpgradeCatalog.Find(line + k) is UpgradeDef def; k++)
                {
                    ids.Add(def.Id);
                    levels.Add(def.Cap);
                }
            colony.RestoreGalleries(ids.ToArray(), levels.ToArray());
        }

        [Test]
        public void SkillLines_FeedTheWorkshopEffects()
        {
            PixelGrid grid = MakeWorld();
            AntColony colony = MakeColony(grid);
            Assert.AreEqual(1f, colony.Effects.SmeltTime);
            Buy(colony, "UVL", "UFO", "UCG", "UEC", "HVL", "HMA", "HAP");
            UpgradeEffects e = colony.Effects;
            Assert.AreEqual(1.5f, e.SmelterSpeedRate, 1e-4f, "UVL: +5% por nível somado.");
            Assert.AreEqual(1.5f, e.SmithSpeedRate, 1e-4f, "HVL: +5% por nível somado.");
            Assert.AreEqual(Mathf.Pow(0.9f, 5), e.SmeltTime, 1e-4f, "UFO: −5% por nível (−10% por etapa de 2 níveis).");
            Assert.AreEqual(Mathf.Pow(0.9f, 5), e.ForgeTime, 1e-4f, "HMA: −5% por nível (−10% por etapa de 2 níveis).");
            Assert.AreEqual(3, e.SmelterOreBonus, "UCG: +1 minério por etapa.");
            Assert.AreEqual(0.3f, e.FuelKeepChance, 1e-4f, "UEC: +10 pontos por etapa.");
            Assert.AreEqual(0.24f, e.BarReturnChance, 1e-4f, "HAP: +8 pontos por etapa.");
            Assert.AreEqual(1.5f, colony.RoleSpeedFactor(AntRole.Smelter) / AntRoles.SpeedFactor(AntRole.Smelter), 1e-3f);
            Assert.AreEqual(1.5f, colony.RoleSpeedFactor(AntRole.Smith) / AntRoles.SpeedFactor(AntRole.Smith), 1e-3f);
            foreach (string id in new[] { "UEC1", "HAP1" })
                Assert.AreEqual(2, UpgradeCatalog.Get(id).Requires[0].Level, $"{id} pede a 2ª etapa do fole ou do martelo completa.");
            Assert.IsNull(UpgradeCatalog.Find("HTE1"), "A têmpera saiu com a durabilidade (2026-12-08).");
        }

        [Test]
        public void Bellows_UFO_TheFurnaceSmeltsFaster()
        {
            float Smelt(bool bellows)
            {
                PixelGrid grid = MakeWorld(Deep);
                PaintRoom(grid, StorageKind.Smelter, 28, Deep);
                RoomLiningTests.LineAllRooms(grid);
                AntColony colony = MakeColony(grid, Deep);
                if (bellows)
                    Buy(colony, "UFO");
                RestoreBuiltFurnace(colony, ore: CellMaterial.CopperOre);
                float t = 0f;
                Assert.IsTrue(TickUntil(colony, () => { t += Dt; return colony.BarsSmelted == 1; }, AntColony.SmeltSeconds * 2f));
                return t;
            }
            float slow = Smelt(false), fast = Smelt(true);
            Assert.AreEqual(Mathf.Pow(0.9f, 5), fast / slow, 0.03f, $"sem UFO {slow:0.0} s, com {fast:0.0} s");
        }

        [Test]
        public void HeavyHammer_HMA_TheAnvilForgesFaster()
        {
            float Forge(bool hammer)
            {
                PixelGrid grid = MakeWorld(Deep);
                PaintRoom(grid, StorageKind.Forge, 36, Deep);
                RoomLiningTests.LineAllRooms(grid);
                AntColony colony = MakeColony(grid, Deep);
                if (hammer)
                    Buy(colony, "HMA");
                RestoreBuiltAnvil(colony, bars: 2, barMetal: CellMaterial.CopperBar);
                colony.SpawnAt(AntRole.Smith, 40, Deep);
                Assert.IsTrue(TickUntil(colony, () => colony.Anvils[0].Hot, 50f), "A ferreira começa a forjar.");
                float t = 0f;
                Assert.IsTrue(TickUntil(colony, () => { t += Dt; return colony.ItemsForged == 1; }, AntColony.ForgeSeconds * 2f));
                return t;
            }
            float slow = Forge(false), fast = Forge(true);
            Assert.AreEqual(Mathf.Pow(0.9f, 5), fast / slow, 0.04f, $"sem HMA {slow:0.0} s, com {fast:0.0} s");
        }

        [Test]
        public void DoubleLoad_UCG_TheSmelterCarriesMoreOreToTheSmelter()
        {
            int PeakOre(bool upgrade)
            {
                PixelGrid grid = MakeWorld(); // sem fundo: nenhum forno, só o abastecimento da sala
                PaintRoom(grid, StorageKind.Ore, 12);
                PaintRoom(grid, StorageKind.Smelter, 28);
                for (int x = 13; x <= 17; x++)
                for (int y = 1; y <= 2; y++)
                    Assert.IsTrue(grid.SetStored(x, y, StoredItems.Of(CellMaterial.CopperOre)));
                RoomLiningTests.LineAllRooms(grid);
                AntColony colony = MakeColony(grid);
                if (upgrade)
                    Buy(colony, "UCG");
                foreach (Ant ant in colony.Ants)
                    ant.Role = AntRole.Smelter;
                int peak = 0;
                for (float t = 0f; t < 60f; t += Dt)
                {
                    colony.Tick(Dt);
                    foreach (Ant ant in colony.Ants)
                        if (CellMaterials.IsOre(ant.Carried))
                            peak = Mathf.Max(peak, ant.CarriedCount);
                }
                Assert.Greater(Count(grid, CellMaterial.CopperOre, StorageKind.Smelter), 0, "As fundidoras levaram minério à fundição.");
                return peak;
            }
            Assert.AreEqual(1, PeakOre(false), "Sem a carga dupla, 1 minério por viagem.");
            Assert.AreEqual(4, PeakOre(true), "Com as 3 etapas, 4 minérios por viagem.");
        }

        [Test]
        public void BankedEmbers_UEC_SomeLoadsKeepTheirLitter()
        {
            int Bars(bool upgrade)
            {
                PixelGrid grid = MakeWorld(Deep);
                PaintRoom(grid, StorageKind.Ore, 12, Deep);
                PaintRoom(grid, StorageKind.Litter, 20, Deep);
                PaintRoom(grid, StorageKind.Smelter, 28, Deep);
                for (int x = 13; x <= 18; x++)
                for (int y = Deep; y <= Deep + 1; y++)
                    Assert.IsTrue(grid.SetStored(x, y, StoredItems.Of(CellMaterial.CopperOre)));
                for (int x = 21; x <= 26; x++)
                    Assert.IsTrue(grid.SetStored(x, Deep, StoredItems.Litter));
                RoomLiningTests.LineAllRooms(grid);
                AntColony colony = MakeColony(grid, Deep);
                if (upgrade)
                    Buy(colony, "UEC");
                RestoreBuiltFurnace(colony);
                TickFor(colony, 600f);
                return colony.BarsSmelted;
            }
            Assert.AreEqual(6, Bars(false), "Sem a brasa, 1 serapilheira por barra.");
            Assert.Greater(Bars(true), 6, "Com 30% de chance de guardar a serapilheira, as 6 rendem mais barras.");
        }

        [Test]
        public void Thrift_HAP_SomeItemsSpendOnlyOneBar()
        {
            (int items, int spent) Forge(bool upgrade)
            {
                PixelGrid grid = MakeWorld(Deep);
                PaintRoom(grid, StorageKind.Forge, 36, Deep);
                PaintRoom(grid, StorageKind.Armory, 44, Deep);
                const int bars = 15;
                for (int x = 38; x <= 42; x++)
                for (int y = Deep; y <= Deep + 2; y++)
                    Assert.IsTrue(grid.SetStored(x, y, StoredItems.Of(CellMaterial.CopperBar)));
                RoomLiningTests.LineAllRooms(grid);
                AntColony colony = MakeColony(grid, Deep);
                if (upgrade)
                    Buy(colony, "HAP");
                RestoreBuiltAnvil(colony);
                colony.SpawnAt(AntRole.Smith, 40, Deep + 1);
                TickFor(colony, 500f);
                Anvil a = colony.Anvils[0];
                int items = colony.ItemsForged + (a.Hot ? 1 : 0);
                int left = Count(grid, CellMaterial.CopperBar) + Carrying(colony, CellMaterial.CopperBar) + (a.Hot ? 0 : a.Bars);
                return (items, bars - left);
            }
            (int items, int spent) plain = Forge(false), thrift = Forge(true);
            Assert.Greater(plain.items, 3);
            Assert.AreEqual(plain.items * 2, plain.spent, "Sem aproveitamento, 2 barras por equipamento.");
            Assert.Greater(thrift.items, 3);
            Assert.Less(thrift.spent, thrift.items * 2, "Com 24% de chance, algumas segundas barras voltam.");
        }

        [Test]
        public void Strides_UVL_HVL_SmelterAndSmithWalkFaster()
        {
            float SmelterWalk(bool upgrade)
            {
                PixelGrid grid = MakeWorld(Deep);
                PaintRoom(grid, StorageKind.Smelter, 28, Deep);
                RoomLiningTests.LineAllRooms(grid);
                AntColony colony = MakeColony(grid, Deep);
                if (upgrade)
                    Buy(colony, "UVL");
                colony.RestoreFurnaces(new[]
                {
                    new AntColony.FurnaceRecord
                    {
                        X = 29, Y = Deep - 1, Side = (byte)FurnaceSide.Floor, Stone = Furnace.StoneCost, Sand = Furnace.SandCost,
                        Water = Furnace.WaterCost, Bar = (byte)CellMaterial.CopperBar,
                    },
                });
                colony.SpawnAt(AntRole.Smelter, 95, Deep);
                float t = Walk(colony, () => colony.Furnaces[0].Bar == CellMaterial.Empty);
                Assert.Less(t, 120f, "A fundidora vai tirar a barra da boca.");
                return t;
            }
            float SmithWalk(bool upgrade)
            {
                PixelGrid grid = MakeWorld(Deep);
                PaintRoom(grid, StorageKind.Forge, 36, Deep);
                RoomLiningTests.LineAllRooms(grid);
                AntColony colony = MakeColony(grid, Deep);
                if (upgrade)
                    Buy(colony, "HVL");
                RestoreBuiltAnvil(colony, bars: 2, barMetal: CellMaterial.CopperBar);
                colony.SpawnAt(AntRole.Smith, 95, Deep);
                float t = Walk(colony, () => colony.Anvils[0].Hot);
                Assert.Less(t, 120f, "A ferreira vai forjar.");
                return t;
            }
            // Passo curto: com 0,1 s a formiga anda no máximo 1 célula por passo e as duas velocidades empatam.
            float Walk(AntColony colony, Func<bool> done)
            {
                float t = 0f;
                for (; t < 120f && !done(); t += 0.02f)
                    colony.Tick(0.02f);
                return t;
            }
            float slow = SmelterWalk(false), fast = SmelterWalk(true);
            Assert.AreEqual(1f / 1.5f, fast / slow, 0.1f, $"fundidora: sem UVL {slow:0.0} s, com {fast:0.0} s");
            slow = SmithWalk(false);
            fast = SmithWalk(true);
            Assert.AreEqual(1f / 1.5f, fast / slow, 0.1f, $"ferreira: sem HVL {slow:0.0} s, com {fast:0.0} s");
        }

        static string[] Ids(UpgradeDef def)
        {
            var ids = new string[def.Requires.Count];
            for (int i = 0; i < ids.Length; i++)
                ids[i] = def.Requires[i].Id;
            return ids;
        }

        [Test]
        public void Tool_DoesNotWearOut()
        {
            // Sem durabilidade (decisão do desenvolvedor em 2026-12-08): cavar não tira a ferramenta nem solta barra.
            PixelGrid grid = MakeWorld();
            for (int x = 58; x <= 62; x++)
            {
                grid.Set(x, 4, CellMaterial.Dirt);
                Assert.IsTrue(grid.SetMarked(x, 4, true));
            }
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);
            foreach (Ant ant in colony.Ants)
                ant.Tool = CellMaterial.IronTool;

            Assert.IsTrue(TickUntil(colony, () =>
            {
                for (int x = 58; x <= 62; x++)
                    if (grid.Get(x, 4) != CellMaterial.Empty)
                        return false;
                return true;
            }, 120f));
            foreach (Ant ant in colony.Ants)
                Assert.AreEqual(CellMaterial.IronTool, ant.Tool, "A ferramenta não gasta.");
            Assert.AreEqual(0, Count(grid, CellMaterial.IronBar) + Carrying(colony, CellMaterial.IronBar), "Nada volta como barra.");
        }

        [Test]
        public void Equipment_TableFollowsTheMetal()
        {
            Assert.AreEqual(0, Equipment.TierOf(CellMaterial.CopperOre));
            Assert.AreEqual(1, Equipment.TierOf(CellMaterial.IronWeapon));
            Assert.AreEqual(2, Equipment.TierOf(CellMaterial.GoldArmor));
            Assert.AreEqual(-1, Equipment.TierOf(CellMaterial.Dirt));
            Assert.AreEqual(CellMaterial.GoldBar, Equipment.BarOf(2));
            Assert.AreEqual(CellMaterial.IronArmor, Equipment.ItemOf(EquipKind.Armor, 1));
            Assert.AreEqual(StorageKind.Forge, StoredItems.KindOf(StoredItems.Of(CellMaterial.CopperBar)));
            Assert.AreEqual(StorageKind.Armory, StoredItems.KindOf(StoredItems.Of(CellMaterial.GoldWeapon)));
            Assert.AreEqual(StorageKind.Wardrobe, StoredItems.KindOf(StoredItems.Of(CellMaterial.CopperArmor)));
            Assert.Less(Equipment.ToolTimeFactor(2), Equipment.ToolTimeFactor(0), "Ouro cava mais rápido que cobre.");
            Assert.Greater(Equipment.WeaponDamageFactor(1), 1f);
            Assert.Less(Equipment.ArmorTakenFactor(0), 1f);
            Assert.IsTrue(AntColony.UsesEquip(AntRole.Digger, EquipKind.Tool));
            Assert.IsTrue(AntColony.UsesEquip(AntRole.Soldier, EquipKind.Armor));
            Assert.IsFalse(AntColony.UsesEquip(AntRole.Nurse, EquipKind.Weapon));
        }

        // ---------------------------------------------------------------- mundo de teste

        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        /// <summary>Túnel de 3 células de altura a partir de <paramref name="floor"/>; abaixo dele, terra até a pedra em y 0.</summary>
        static PixelGrid MakeWorld(int floor = 1)
        {
            var grid = new PixelGrid(120, 40);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, 20);
                for (int y = 1; y <= 20; y++)
                    grid.Set(x, y, CellMaterial.Dirt);
            }
            for (int x = 10; x <= 100; x++)
            for (int y = floor; y <= floor + 2; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 50; x <= 51; x++)
            for (int y = floor + 3; y <= 20; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 88; x <= 98; x++)
            for (int y = floor; y <= floor + 2; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            return grid;
        }

        static void PaintRoom(PixelGrid grid, StorageKind kind, int minX, int floor = 1)
        {
            for (int x = minX; x <= minX + 6; x++)
            for (int y = floor; y <= floor + 2; y++)
                Assert.IsTrue(grid.SetStorageRoom(x, y, kind, true));
        }

        static AntColony MakeColony(PixelGrid grid, int floor = 1)
        {
            var colony = new AntColony(grid, RoomFinishTests.WithoutRoomPenalty(), Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, floor + 1, 1);
            return colony;
        }

        static int Count(PixelGrid grid, CellMaterial item)
        {
            int n = 0;
            for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
                if (grid.GetStored(x, y) == StoredItems.Of(item))
                    n++;
            return n;
        }

        static int Count(PixelGrid grid, CellMaterial item, StorageKind room)
        {
            int n = 0;
            for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
                if (grid.GetStored(x, y) == StoredItems.Of(item) && grid.GetStorageRoom(x, y) == room)
                    n++;
            return n;
        }

        static int Carrying(AntColony colony, CellMaterial item)
        {
            int n = 0;
            foreach (Ant ant in colony.Ants)
                if (ant.Carried == item)
                    n += ant.CarriedCount;
            return n;
        }

        static int Equipped(AntColony colony)
        {
            int n = 0;
            foreach (Ant ant in colony.Ants)
                if (ant.Tool != CellMaterial.Empty)
                    n++;
            return n;
        }

        static void TickFor(AntColony colony, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
                colony.Tick(Dt);
        }

        static bool TickUntil(AntColony colony, Func<bool> done, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                colony.Tick(Dt);
                if (done())
                    return true;
            }
            return false;
        }
    }
}
