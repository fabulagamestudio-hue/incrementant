using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using NUnit.Framework;
using UnityEngine;

namespace Fabula.Incrementant.Tests
{
    /// <summary>
    /// Sala incompleta (REQ-110, decisões do desenvolvedor em 2026-12-04): a sala só fica pronta com o reboco completo e toda
    /// entrada com até <see cref="ColonySettings.MaxEntranceWidth"/> células (a largura da rainha, 3, + 2 = 5, desde 2026-12-05); sem isso a produção corre a
    /// <see cref="ColonySettings.UnfinishedRoomRate"/> (25%) e o depósito perde o bônus de capacidade da árvore.
    /// </summary>
    public sealed class RoomFinishTests
    {
        const int Surface = 20;
        // Berçário cavado: vão de x 50..57, y 5..12. O túnel chega pela esquerda, até x = 49, a partir do piso (y = 5).
        const int RoomLeft = 50, RoomRight = 57, RoomBottom = 5, RoomTop = 12;

        /// <summary>Solo de terra com piso de rocha, o berçário pintado e cavado e um túnel de <paramref name="tunnelHeight"/> células.</summary>
        static PixelGrid MakeWorld(int tunnelHeight)
        {
            var grid = new PixelGrid(80, 30);
            for (int x = 0; x < grid.Width; x++)
            {
                grid.Set(x, 0, CellMaterial.Rock);
                grid.SetSurfaceY(x, Surface);
                for (int y = 1; y <= Surface; y++)
                    grid.Set(x, y, CellMaterial.Dirt);
            }
            for (int y = RoomBottom; y <= Surface; y++)
            for (int x = 39; x <= 40; x++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = 39; x <= RoomLeft - 1; x++)
            for (int y = RoomBottom; y < RoomBottom + tunnelHeight; y++)
                grid.Set(x, y, CellMaterial.Empty);
            for (int x = RoomLeft; x <= RoomRight; x++)
            for (int y = RoomBottom; y <= RoomTop; y++)
            {
                grid.Set(x, y, CellMaterial.Empty);
                Assert.IsTrue(grid.SetNurseryRoom(x, y, true));
            }
            return grid;
        }

        /// <summary>
        /// Configurações com a regra da sala incompleta desligada (ritmo 1 e depósito com o bônus): para os testes cujo assunto
        /// não é a sala pronta e cujos mundos têm salas sem reboco ou entradas largas.
        /// </summary>
        internal static ColonySettings WithoutRoomPenalty(ColonySettings settings = null)
        {
            settings ??= new ColonySettings();
            typeof(ColonySettings).GetField("_unfinishedRoomRate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(settings, 1f);
            return settings;
        }

        static AntColony MakeColony(PixelGrid grid) =>
            new AntColony(grid, new ColonySettings(), new TerrainLayout(40, new Vector2Int(40, 6), 60, 70), seed: 7);

        [TestCase(1, true)]
        [TestCase(5, true)]
        [TestCase(6, false)]
        public void Entrance_UpToTheQueenWidthPlusTwo_LetsTheLinedRoomFinish(int tunnelHeight, bool finished)
        {
            PixelGrid grid = MakeWorld(tunnelHeight);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);
            colony.Tick(1f / 60f);

            Assert.AreEqual(0, colony.LiningPending, "Todas as paredes já estão rebocadas.");
            Assert.AreEqual(finished, grid.IsRoomFinished(54, 6),
                finished ? "Entrada estreita é entrada: a sala fica pronta." : "Entrada de 6 células é buraco na parede: a sala não fica pronta.");
            Assert.AreEqual(finished ? 1f : 0.25f, colony.RoomRate(54, 6), 1e-5f);
        }

        [Test]
        public void SeveralNarrowEntrances_DoNotBlockTheRoom()
        {
            PixelGrid grid = MakeWorld(2);
            // Segunda entrada, um poço de 1 célula descendo pelo teto, e uma terceira de 2 células pela direita.
            for (int y = RoomTop + 1; y <= Surface; y++)
                grid.Set(54, y, CellMaterial.Empty);
            for (int x = RoomRight + 1; x <= RoomRight + 4; x++)
            for (int y = RoomBottom; y <= RoomBottom + 1; y++)
                grid.Set(x, y, CellMaterial.Empty);
            RoomLiningTests.LineAllRooms(grid);
            AntColony colony = MakeColony(grid);
            colony.Tick(1f / 60f);

            Assert.IsTrue(grid.IsRoomFinished(54, 6), "O número de entradas não tem limite; só a largura conta.");
        }

        [Test]
        public void RoomIssuesAt_TellsWhyTheRoomIsUnfinished()
        {
            PixelGrid grid = MakeWorld(6);
            AntColony colony = MakeColony(grid);
            colony.Tick(1f / 60f);
            RoomIssue issues = colony.RoomIssuesAt(54, 6, out int lining);
            Assert.AreEqual(RoomIssue.Lining | RoomIssue.WideEntrance, issues, "Sem reboco e com entrada de 6 células.");
            Assert.AreEqual(colony.LiningPending, lining, "Só uma sala: as paredes sem reboco são todas dela.");

            grid = MakeWorld(6);
            RoomLiningTests.LineAllRooms(grid);
            colony = MakeColony(grid);
            colony.Tick(1f / 60f);
            Assert.AreEqual(RoomIssue.WideEntrance, colony.RoomIssuesAt(54, 6, out lining));
            Assert.AreEqual(0, lining);

            grid = MakeWorld(2);
            RoomLiningTests.LineAllRooms(grid);
            colony = MakeColony(grid);
            colony.Tick(1f / 60f);
            Assert.IsTrue(grid.IsRoomFinished(54, 6));
            Assert.AreEqual(RoomIssue.None, colony.RoomIssuesAt(54, 6, out _), "Sala pronta não tem motivo.");
        }

        [TestCase(Fabula.Incrementant.Menu.GameDifficulty.Easy, 1f)]
        [TestCase(Fabula.Incrementant.Menu.GameDifficulty.Apprentice, 1f)]
        [TestCase(Fabula.Incrementant.Menu.GameDifficulty.Normal, 0.25f)]
        [TestCase(Fabula.Incrementant.Menu.GameDifficulty.Hard, 0.25f)]
        public void UnlinedRoom_IsOnlyRequired_InNormalAndHard(Fabula.Incrementant.Menu.GameDifficulty difficulty, float rate)
        {
            // Pedido de 2026-12-11: no Fácil e no Aprendiz o ambiente não é obrigatório, nunca produzindo a 25%.
            PixelGrid grid = MakeWorld(2);
            AntColony colony = MakeColony(grid);
            colony.Difficulty = difficulty;
            colony.Tick(1f / 60f);
            Assert.IsFalse(grid.IsRoomFinished(54, 6));
            Assert.AreEqual(rate, colony.RoomRate(54, 6), 1e-5f);
            Assert.AreEqual(rate, colony.LayRate, 1e-5f, "A rainha fora de sala pronta segue a mesma regra.");
            Assert.AreEqual(rate < 1f, grid.UnfinishedRoomPenalty, "O depósito incompleto só perde o bônus quando a regra vale.");
        }

        [Test]
        public void UnlinedRoom_RunsAtAQuarter_AndTheBedsGrowAtThatPace()
        {
            PixelGrid grid = MakeWorld(2);
            AntColony colony = MakeColony(grid);
            colony.Tick(1f / 60f);
            Assert.IsFalse(grid.IsRoomFinished(54, 6));
            Assert.AreEqual(0.25f, colony.RoomRate(54, 6), 1e-5f);

            // Canteiro de 10 s: em sala pronta brota em 10 s; incompleta, a 25%, ainda falta.
            var beds = new PixelGrid(4, 4);
            beds.Set(1, 1, CellMaterial.Spoil);
            beds.Set(2, 1, CellMaterial.Spoil);
            Assert.IsTrue(beds.SetBed(1, 1, BedStage.Growing, 10f));
            Assert.IsTrue(beds.SetBed(2, 1, BedStage.Growing, 10f));
            beds.SetRoomFinished(2, 1, true);
            beds.AdvanceBedGrowth(10f, 1f, 0.25f);
            Assert.AreEqual(BedStage.Growing, beds.GetBedStage(1, 1), "Canteiro de sala incompleta cresce a 25%.");
            Assert.AreNotEqual(BedStage.Growing, beds.GetBedStage(2, 1), "Canteiro de sala pronta brota no tempo normal.");
        }

        [Test]
        public void UnfinishedDepot_LosesTheTreeCapacityBonus()
        {
            var grid = new PixelGrid(8, 4);
            for (int x = 0; x < 8; x++)
            {
                grid.SetSurfaceY(x, 3);
                Assert.IsTrue(grid.SetStorageRoom(x, 1, StorageKind.Food, true));
            }
            grid.SetCapacityFactor(2f);
            grid.UnfinishedRoomPenalty = true; // a colônia liga com o ritmo padrão de 25%
            int version = grid.StoreVersion;

            Assert.AreEqual(1, grid.CellCapacity(3, 1, StorageKind.Food), "Sem sala pronta, um item por célula.");
            grid.SetRoomFinished(3, 1, true);
            Assert.AreEqual(2, grid.CellCapacity(3, 1, StorageKind.Food), "Pronta, o bônus da árvore volta.");
            Assert.Greater(grid.StoreVersion, version, "A colônia precisa recontar as vagas.");
        }
    }
}
