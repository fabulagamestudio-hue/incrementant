using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Carga máxima também na obra (pedido do desenvolvedor em 2026-10-26): ao buscar blocos no depósito de construção, toda
    /// formiga enche a mão até a carga de terra do papel (a mesma da escavação, com as melhorias e a escavadora acima de
    /// carregadora e operária), em vez de um bloco por viagem, e não pega mais do que a obra ainda pede.
    /// </summary>
    public sealed class BuildLoadTests
    {
        const float Dt = 0.1f;
        static readonly TerrainLayout Layout = new TerrainLayout(50, new Vector2Int(50, 2), 60, 70);

        /// <summary>Solo de terra até y = 20, corredor de x 10 a 100 (y 1..3), poço em x 50..51 e depósito de construção em x 30..36 cheio.</summary>
        static PixelGrid MakeWorld()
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
            for (int y = 1; y <= 3; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 50; x <= 51; x++)
            for (int y = 4; y <= 20; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 88; x <= 98; x++)
            for (int y = 1; y <= 3; y++)
                Assert.IsTrue(grid.SetQueenRoom(x, y, true));
            for (int x = 30; x <= 36; x++)
            for (int y = 1; y <= 3; y++)
            {
                Assert.IsTrue(grid.SetStorageRoom(x, y, StorageKind.Blocks, true));
                Assert.IsTrue(grid.SetStored(x, y, StoredItems.Of(CellMaterial.Spoil)));
            }
            // Salas já rebocadas: a medida é a obra marcada, não o reboco.
            RoomLiningTests.LineAllRooms(grid);
            return grid;
        }

        /// <summary>Marca de obra no teto do corredor, de x 70 em diante.</summary>
        static void MarkBuild(PixelGrid grid, int cells)
        {
            for (int x = 70; x < 70 + cells; x++)
                Assert.IsTrue(grid.SetBuildMarked(x, 3, true));
        }

        /// <summary>Só uma formiga do papel dado, com as habilidades compradas; as iniciais morrem antes.</summary>
        static (AntColony colony, Ant ant) OnlyOne(PixelGrid grid, AntRole role, params (string id, int level)[] skills)
        {
            var colony = new AntColony(grid, new ColonySettings(), Layout, seed: 5) { RaidsEnabled = false };
            colony.RestoreQueen(95, 2, 1);
            var ids = new string[skills.Length];
            var levels = new int[skills.Length];
            for (int i = 0; i < skills.Length; i++)
                (ids[i], levels[i]) = skills[i];
            colony.RestoreGalleries(ids, levels);
            foreach (Ant initial in colony.Ants)
                initial.Wounds = 1000f;
            colony.Tick(Dt);
            Assert.AreEqual(0, colony.Ants.Count);
            return (colony, colony.SpawnAt(role, 40, 1));
        }

        /// <summary>Maior número de blocos que a formiga levou à obra numa viagem, até a primeira célula ser construída mais um tempo.</summary>
        static int FirstTripLoad(PixelGrid grid, AntColony colony, Ant ant)
        {
            int most = 0;
            for (float t = 0f; t < 240f; t += Dt)
            {
                colony.Tick(Dt);
                if (ant.State == AntState.Hauling || ant.State == AntState.Placing)
                    most = Mathf.Max(most, ant.CarriedCount);
                if (grid.IsBuilt(70, 3) || grid.IsBuilt(71, 3) || most > 0 && ant.CarriedCount == 0)
                    break;
            }
            Assert.Greater(most, 0, $"A {ant.Role} deveria levar blocos do depósito à obra.");
            return most;
        }

        static int StoredBlocks(PixelGrid grid)
        {
            int n = 0;
            for (int x = 30; x <= 36; x++)
            for (int y = 1; y <= 3; y++)
                n += grid.GetStored(x, y) != StoredItems.None ? 1 : 0;
            return n;
        }

        [Test]
        public void TheLooseBlock_GoesToTheBuildBeforeTheDepot()
        {
            PixelGrid grid = MakeWorld();
            MarkBuild(grid, 15);
            // Bloco solto (o que o dedo deixa) mais longe da formiga que o depósito (pedido do desenvolvedor em 2026-12-03).
            Assert.IsTrue(grid.SetStored(60, 1, StoredItems.Of(CellMaterial.Dirt)));
            (AntColony colony, Ant worker) = OnlyOne(grid, AntRole.Worker);
            int depot = StoredBlocks(grid);

            for (float t = 0f; t < 60f && worker.State != AntState.Hauling; t += Dt)
                colony.Tick(Dt);

            Assert.AreEqual(AntState.Hauling, worker.State, "A operária leva bloco à obra.");
            Assert.AreEqual(StoredItems.None, grid.GetStored(60, 1), "O bloco solto vai primeiro.");
            Assert.AreEqual(depot, StoredBlocks(grid), "O depósito fica para depois.");
        }

        [Test]
        public void Worker_TakesItsFullSoilLoad_FromTheDepotToTheBuild()
        {
            PixelGrid grid = MakeWorld();
            MarkBuild(grid, 15);
            (AntColony colony, Ant worker) = OnlyOne(grid, AntRole.Worker);
            Assert.Greater(colony.WorkerSoilLoad, 1);
            Assert.AreEqual(colony.WorkerSoilLoad, FirstTripLoad(grid, colony, worker), "A operária leva a carga de terra dela, como ao escavar.");
        }

        [Test]
        public void Digger_TakesOneMoreThanTheWorker_AndTheLoadUpgradeCounts()
        {
            PixelGrid grid = MakeWorld();
            MarkBuild(grid, 15);
            (AntColony colony, Ant digger) = OnlyOne(grid, AntRole.Digger);
            int load = FirstTripLoad(grid, colony, digger);
            Assert.AreEqual(colony.DiggerSoilLoad, load, "A escavadora leva a carga de terra dela.");
            Assert.Greater(load, colony.WorkerSoilLoad, "A escavadora é a especialista em terra.");

            // Com a linha Carga de terra (ECT), a carga da obra sobe junto com a da escavação.
            grid = MakeWorld();
            MarkBuild(grid, 15);
            var stages = new (string, int)[5];
            for (int k = 1; k <= 5; k++)
                stages[k - 1] = ("ECT" + k, UpgradeCatalog.Get("ECT" + k).Cap);
            (colony, digger) = OnlyOne(grid, AntRole.Digger, stages);
            Assert.Greater(colony.DiggerSoilLoad, load, "A linha aumenta a carga de terra.");
            Assert.AreEqual(colony.DiggerSoilLoad, FirstTripLoad(grid, colony, digger), "A obra usa a carga com a melhoria.");
        }

        [Test]
        public void Builder_TakesOnlyWhatTheBuildStillNeeds()
        {
            PixelGrid grid = MakeWorld();
            MarkBuild(grid, 2);
            (AntColony colony, Ant digger) = OnlyOne(grid, AntRole.Digger);
            int before = StoredBlocks(grid);
            Assert.AreEqual(2, FirstTripLoad(grid, colony, digger), "Duas marcas: dois blocos, sem sobra para devolver.");
            Assert.AreEqual(before - 2, StoredBlocks(grid));
        }
    }
}
