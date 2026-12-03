using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Save
{
    /// <summary>Estado de uma formiga no arquivo de save (só o que a simulação precisa para continuar).</summary>
    public struct AntRecord
    {
        public int X, Y, FacingX;
        public byte State;
        public float Cooldown;
        public int DigX, DigY, DumpTargetX;
        public byte Carried, CarriedShade;
        public float UnderwaterSeconds;
        /// <summary><see cref="AntRole"/> como byte. Saves anteriores à versão 7 não têm: voltam todas comuns e a colônia promove jardineiras.</summary>
        public byte Role;
        /// <summary>Idade e tempo de vida em segundos (versão 10). Saves anteriores voltam com vida 0 e a colônia sorteia uma nova.</summary>
        public float Age, Lifespan;
    }

    /// <summary>
    /// Retrato da partida: terreno (com a água) da área ativa, colônia, chuva e cronômetro. Não guarda configuração (Inspector),
    /// relevo nem cenário: o mapa procedural volta da mesma seed e o da imagem volta da imagem da cena, e o retrato é
    /// aplicado por cima. Fica de fora o que se refaz sozinho: gotas no ar, campos de navegação, o estado do sorteio
    /// das formigas (o sorteio recomeça da seed) e o tempo de contato da terra com a água (a erosão recomeça a contar).
    /// As plantas da superfície são células comuns (vão em <see cref="Cells"/>); a fase de crescimento delas recomeça.
    /// </summary>
    /// <summary>Um canteiro da sala de nutrientes (versão 12): célula, etapa e segundos que faltam para brotar.</summary>
    public struct BedRecord
    {
        public int X, Y;
        public BedStage Stage;
        public float Grow;
    }

    public sealed class GameSnapshot
    {
        /// <summary>
        /// 2: água (camada, contadores e tempo debaixo d'água das formigas). 3: rainha e sala da rainha.
        /// 4: plantas, sala de nutrientes, nutrientes guardados e economia de nutrientes.
        /// 5: linhas ainda enterradas de cada planta (crescimento pela base).
        /// 6: plantas cobertas por terra (<c>PixelGrid.GetBehind</c>).
        /// 7: papel de cada formiga.
        /// 8: berçário pintado, ovos/larvas/pupas, relógio da postura e política da rainha.
        /// 9: nós comprados da árvore da rainha (saves anteriores já tinham as classes: voltam com elas liberadas).
        /// 10: idade e tempo de vida de cada formiga.
        /// 11: obra (<c>PixelGrid.IsBuilt</c>) no bit 4 de <see cref="Marked"/>.
        /// 12: canteiros da sala de nutrientes (<see cref="Beds"/>); os nutrientes não curam mais (todo nutriente é pronto).
        /// 13: ataques de cupins e área de resíduos.
        /// 14: postura da rainha diante dos cupins (<see cref="QueenStance"/>).
        /// 15: relógio das tempestades automáticas (<see cref="SecondsToStormRoll"/>, <see cref="StormRemaining"/>).
        /// 16: painel da colônia: trabalho da rainha (<see cref="QueenJob"/>) e seções ativas e limites (<see cref="WorkEnabled"/>, <see cref="WorkLimits"/>).
        /// 17: depósitos (<see cref="StorageRoom"/>) e itens guardados (<see cref="Stored"/>, <see cref="StoredShades"/>), inclusive os resíduos.
        /// 18: níveis das galerias do catálogo de melhorias, por id textual (<see cref="GalleryIds"/>, <see cref="GalleryLevels"/>).
        /// 19: feromônio por célula (sistema removido em 2026-10-20: o bloco é lido e descartado).
        /// 20: sem o bloco do feromônio.
        /// 21: modo de conversão da área de resíduos, um só para todas (<see cref="WasteMode"/>).
        /// 22: modo por célula da área de resíduos (bits 3-4 de <see cref="NurseryRoom"/>); sem o byte da versão 21.
        /// 23: cogumelo luminoso (material 17) e a marca dele (3 em <see cref="Marked"/>); o formato não muda.
        /// 24: fazenda de pulgões (bit 5 de <see cref="NurseryRoom"/>), os pulgões (<see cref="Aphids"/>) e o relógio do próximo
        /// (<see cref="AphidBreedTimer"/>); o depósito de areia (5 em <see cref="StorageRoom"/>) e os itens areia e cogumelo não mudam o formato.
        /// 25: reboco de sala construída (<c>PixelGrid.GetLining</c>, <c>RoomLining</c>) nos bits 3-6 de <see cref="Marked"/>.
        /// 26: fome de cada pulgão (<see cref="AphidFed"/>), um bool por pulgão depois de <see cref="AphidBreedTimer"/>.
        /// 27: itens na pilha de cada célula (<see cref="StoredAmounts"/>, preenchimento vertical do REQ-072), depois de
        /// <see cref="AphidFed"/>. Antes dela, cada célula com item tem um.
        /// 28: marca da ferramenta Coletar no bit 1 de <see cref="Water"/> (<see cref="CollectBit"/>): a da água
        /// (<c>PixelGrid.IsCollectMarked</c>) e a da planta em pé. Antes dela a planta em pé não guardava marca.
        /// 29: corpos de cupim (<see cref="Corpses"/>), depois de <see cref="StoredAmounts"/>. Antes dela os corpos sumiam ao carregar.
        /// 30: mamadas de cada cria (<see cref="BroodRecord.Feeds"/>), um byte depois de <see cref="BroodRecord.Remaining"/>.
        /// 31: postos de vigia do soldado e da cuspideira (<c>GuardPosts</c>) nos bits 6-7 de <see cref="NurseryRoom"/>; o formato não muda.
        /// </summary>
        public const int CurrentVersion = 31;
        /// <summary>
        /// Versão mais antiga que ainda carrega (a 2 volta sem sala pintada e com a rainha no ninho; a 2 e a 3 voltam sem
        /// sala de nutrientes e com 0 nutrientes).
        /// </summary>
        const int OldestReadableVersion = 2;
        const int Magic = 0x544E4349;
        /// <summary>
        /// Em <see cref="Marked"/>: os 2 bits de baixo são a marca (1 = escavar, 2 = construir, 3 = cogumelo luminoso, versão 23);
        /// o bit 4 é obra (versão 11); os bits 3-6 são o reboco de sala construída (versão 25; antes sempre 0).
        /// </summary>
        const int MarkMask = 3;
        const int BuiltBit = 4;
        const int LiningShift = 3;
        const int LiningMask = 15;
        /// <summary>Bit 7 de <see cref="Marked"/>: cogumelo luminoso de terra, que some sozinho (sem mudar a versão; volta com 1 minuto cheio).</summary>
        const int FleetingBit = 128;
        /// <summary>Bit 0 de <see cref="Water"/> é a água; o bit 1 é a marca da ferramenta Coletar (versão 28; antes sempre 0).</summary>
        const int CollectBit = 2;
        /// <summary>Bit 2 de <see cref="Water"/>: marca do pincel Reparar (<c>PixelGrid.IsRepairMarked</c>; sem mudar a versão, antes sempre 0).</summary>
        const int RepairBit = 4;

        /// <summary>Origem do mapa (<c>MapSource</c> como int): um save não carrega em outro modo.</summary>
        public int MapSource;
        public int Seed;
        public int GridWidth;
        public int GridHeight;
        public RectInt Active;
        public double MatchSeconds;

        public int Weather;
        public int DissolvedCells;
        public int PackedCells;
        public int RainWaterCells;
        public int ErodedCells;
        /// <summary>Legado: a água não evapora mais (só é consumida no formigueiro). Mantido no arquivo, sempre 0.</summary>
        public int EvaporatedCells;
        public int AbsorbedCells;
        /// <summary>Legado: o afogamento foi removido (KI-025). Mantido no arquivo, sempre 0.</summary>
        public int DrownedAnts;

        public int StoredPixels;
        public int TotalDelivered;
        public float SimulationTime;
        public int Nutrients;
        public int TotalNutrients;
        public int HarvestedPixels;
        public AntRecord[] Ants = Array.Empty<AntRecord>();
        /// <summary>False em saves da versão 2 (sem rainha): ela fica onde a colônia nova a pôs.</summary>
        public bool HasQueen;
        public int QueenX, QueenY, QueenFacingX;

        // Células da área ativa, linha a linha (y de baixo para cima).
        public byte[] Cells = Array.Empty<byte>();
        public byte[] Shades = Array.Empty<byte>();
        public byte[] Marked = Array.Empty<byte>();
        public byte[] Wetness = Array.Empty<byte>();
        public byte[] Water = Array.Empty<byte>();
        /// <summary>Sala da rainha pintada (1) por célula.</summary>
        public byte[] QueenRoom = Array.Empty<byte>();
        /// <summary>Por célula: bit 0 = sala de nutrientes pintada, bit 1 = nutriente guardado.</summary>
        public byte[] NutrientRoom = Array.Empty<byte>();
        /// <summary>
        /// Por célula: bit 0 berçário, bit 1 área de resíduos, bit 2 sala Gotas de Orvalho, bits 3-4 modo da área de resíduos,
        /// bit 5 fazenda de pulgões (versão 24). Vazio antes da versão 8.
        /// </summary>
        public byte[] NurseryRoom = Array.Empty<byte>();
        /// <summary><see cref="QueenMode"/> e o papel do modo específico (versão 8).</summary>
        public byte QueenMode, QueenTarget;
        /// <summary>Segundos até a próxima postura (versão 8).</summary>
        public float LayTimer;
        /// <summary>Bit por nó comprado da árvore da rainha (<see cref="QueenTree.Mask"/>, versão 9).</summary>
        public ulong TreeMask = QueenTree.LegacyMask;
        /// <summary>Crias reservadas (versão 8).</summary>
        public BroodRecord[] Brood = Array.Empty<BroodRecord>();
        /// <summary>
        /// Por coluna da área ativa: linhas da forma da planta com raiz ali ainda enterradas (até 255). Vazio em saves
        /// anteriores à versão 5: as plantas voltam todas para fora (a que só tiver a linha do chão reinicia).
        /// </summary>
        public byte[] PlantSunk = Array.Empty<byte>();
        /// <summary>Por célula: planta atrás do material (material como byte, 0 = nenhuma) e o tom dela. Vazios antes da versão 6.</summary>
        public byte[] Behind = Array.Empty<byte>();
        public byte[] BehindShades = Array.Empty<byte>();
        /// <summary>Canteiros (versão 12). Vazio antes: a sala volta sem canteiros e as formigas os montam de novo.</summary>
        public BedRecord[] Beds = Array.Empty<BedRecord>();
        // Versão 13: ataques de cupins (o ataque em curso não vai; volta sem cupins). A área de resíduos é o bit 1 do bloco do berçário.
        public bool RaidsUnlocked;
        public int RaidsSurvived;
        public float SecondsToNextRaid;
        // Versão 14: postura da rainha (<see cref="Colony.QueenStance"/>).
        public byte QueenStance;
        // Versão 15: tempestades. Antes dela, -1 (sorteia o primeiro período ao carregar) e sem tempestade em curso.
        public float SecondsToStormRoll = -1f;
        public float StormRemaining;
        // Versão 16: painel da colônia. Antes dela, rainha no ninho e todas as seções ativas e sem limite.
        public byte QueenJob;
        /// <summary>Por célula: depósito pintado (<see cref="StorageKind"/>, 0 = nenhum). Vazio antes da versão 17.</summary>
        public byte[] StorageRoom = Array.Empty<byte>();
        /// <summary>
        /// Por célula: item guardado (<see cref="StoredItems"/>) e o tom dele. Vazios antes da versão 17: o resíduo da área
        /// era material sólido e vira item ao carregar (<c>AntColony.RescanWaste</c>).
        /// </summary>
        public byte[] Stored = Array.Empty<byte>();
        public byte[] StoredShades = Array.Empty<byte>();
        /// <summary>Versão 27: itens na pilha de cada célula (0 = sem item). Vazio antes: um item por célula com item.</summary>
        public byte[] StoredAmounts = Array.Empty<byte>();
        /// <summary>Versão 18: galerias com nível (id textual, ex.: "O+1") e os níveis. Vazios antes: nenhuma galeria comprada.</summary>
        public string[] GalleryIds = Array.Empty<string>();
        public int[] GalleryLevels = Array.Empty<int>();
        public bool[] WorkEnabled = Array.Empty<bool>();
        public int[] WorkLimits = Array.Empty<int>();
        /// <summary>
        /// Só na versão 21: o modo único de todas as áreas de resíduos (<see cref="Colony.WasteMode"/>), aplicado a cada célula da
        /// área ao carregar. Desde a 22 o modo vai por célula no <see cref="NurseryRoom"/>.
        /// </summary>
        public byte WasteMode;
        /// <summary>Versão 24: célula de cada pulgão saudável (o pulgão preto, como os cupins, não vai). Vazio antes: sem pulgões.</summary>
        public Vector2Int[] Aphids = Array.Empty<Vector2Int>();
        /// <summary>Versão 24: segundos já contados para o próximo pulgão nascer.</summary>
        public float AphidBreedTimer;
        /// <summary>Versão 26: o pulgão de mesmo índice em <see cref="Aphids"/> já comeu (<c>Aphid.Fed</c>). Vazio antes: todos com fome.</summary>
        public bool[] AphidFed = Array.Empty<bool>();
        /// <summary>Versão 29: corpos de cupim e de pulgão preto, no chão ou deitados inteiros numa área de resíduos.</summary>
        public CorpseRecord[] Corpses = Array.Empty<CorpseRecord>();

        public static GameSnapshot Capture(PixelGrid grid, AntColony colony, RainSimulation rain, WaterSimulation water,
                                           int mapSource, int seed, double matchSeconds, VegetationSimulation vegetation = null)
        {
            RectInt area = grid.Active;
            int count = area.width * area.height;
            var snapshot = new GameSnapshot
            {
                MapSource = mapSource,
                Seed = seed,
                GridWidth = grid.Width,
                GridHeight = grid.Height,
                Active = area,
                MatchSeconds = matchSeconds,
                Weather = (int)rain.Weather,
                SecondsToStormRoll = rain.SecondsToStormRoll,
                StormRemaining = rain.StormRemaining,
                DissolvedCells = rain.DissolvedCells,
                PackedCells = rain.PackedCells,
                RainWaterCells = rain.WaterCells,
                ErodedCells = water.ErodedCells,
                AbsorbedCells = water.AbsorbedCells,
                StoredPixels = colony.StoredPixels,
                TotalDelivered = colony.TotalDelivered,
                SimulationTime = colony.SimulationTime,
                Nutrients = colony.Nutrients,
                TotalNutrients = colony.TotalNutrients,
                HarvestedPixels = colony.HarvestedPixels,
                HasQueen = true,
                QueenX = colony.Queen.X,
                QueenY = colony.Queen.Y,
                QueenFacingX = colony.Queen.FacingX,
                Cells = new byte[count],
                Shades = new byte[count],
                Marked = new byte[count],
                Wetness = new byte[count],
                Water = new byte[count],
                QueenRoom = new byte[count],
                NutrientRoom = new byte[count],
                NurseryRoom = new byte[count],
                QueenMode = (byte)colony.QueenMode,
                QueenTarget = (byte)colony.QueenTarget,
                LayTimer = colony.Brood.SecondsToNextLay,
                TreeMask = colony.Tree.Mask,
                Brood = new List<BroodRecord>(colony.Brood.Brood).ToArray(),
                Behind = new byte[count],
                BehindShades = new byte[count],
                StorageRoom = new byte[count],
                Stored = new byte[count],
                StoredShades = new byte[count],
                StoredAmounts = new byte[count],
                RaidsUnlocked = colony.RaidsUnlocked,
                RaidsSurvived = colony.RaidsSurvived,
                QueenStance = (byte)colony.QueenStance,
                QueenJob = (byte)colony.QueenJob,
                WorkEnabled = new bool[WorkPolicy.Count],
                WorkLimits = new int[WorkPolicy.Count],
                SecondsToNextRaid = colony.RaidState == RaidState.Calm ? colony.SecondsToNextRaid : 0f,
            };
            colony.Work.CopyTo(snapshot.WorkEnabled, snapshot.WorkLimits);
            colony.Galleries.Export(out snapshot.GalleryIds, out snapshot.GalleryLevels);
            snapshot.Aphids = new Vector2Int[colony.Aphids.Count];
            snapshot.AphidFed = new bool[colony.Aphids.Count];
            for (int a = 0; a < colony.Aphids.Count; a++)
            {
                snapshot.Aphids[a] = new Vector2Int(colony.Aphids[a].X, colony.Aphids[a].Y);
                snapshot.AphidFed[a] = colony.Aphids[a].Fed;
            }
            snapshot.AphidBreedTimer = colony.AphidBreedTimer;
            var corpses = new List<CorpseRecord>();
            colony.ExportCorpses(corpses);
            snapshot.Corpses = corpses.ToArray();

            int i = 0;
            for (int y = area.yMin; y < area.yMax; y++)
            for (int x = area.xMin; x < area.xMax; x++, i++)
            {
                snapshot.Cells[i] = (byte)grid.Get(x, y);
                snapshot.Shades[i] = grid.GetShade(x, y);
                int mark = grid.IsMarked(x, y) ? 1 : grid.IsGlowMushroomMarked(x, y) ? 3 : grid.IsBuildMarked(x, y) ? 2 : 0;
                snapshot.Marked[i] = (byte)(mark | (grid.IsBuilt(x, y) ? BuiltBit : 0) | (grid.GetLining(x, y) & LiningMask) << LiningShift |
                                            (grid.IsFleetingGlow(x, y) ? FleetingBit : 0));
                snapshot.Wetness[i] = grid.GetWetness(x, y);
                bool collect = grid.IsCollectMarked(x, y) || CellMaterials.IsPlant(grid.Get(x, y)) && grid.IsMarked(x, y);
                snapshot.Water[i] = (byte)((grid.HasWater(x, y) ? 1 : 0) | (collect ? CollectBit : 0) |
                                           (grid.IsRepairMarked(x, y) ? RepairBit : 0));
                snapshot.QueenRoom[i] = grid.IsQueenRoom(x, y) ? (byte)1 : (byte)0;
                // Bit 0 berçário, bit 1 área de resíduos (versão 13), bit 2 sala Gotas de Orvalho (saves antigos têm 0: sem sala),
                // bits 3-4 modo da área de resíduos (versão 22), bit 5 fazenda (versão 24), bits 6-7 posto de vigia (versão 31).
                snapshot.NurseryRoom[i] = (byte)((grid.IsNurseryRoom(x, y) ? 1 : 0) | (grid.IsWasteRoom(x, y) ? 2 : 0) |
                                                 (grid.IsDewRoom(x, y) ? 4 : 0) | (grid.GetWasteKind(x, y) & 3) << 3 |
                                                 (grid.IsFarmRoom(x, y) ? 32 : 0) | (grid.GetGuardPost(x, y) & 3) << 6);
                snapshot.Behind[i] = (byte)grid.GetBehind(x, y);
                snapshot.BehindShades[i] = grid.GetBehindShade(x, y);
                // Bits 2-7 eram a cura que faltava (até a versão 11); hoje vão sempre 0 e são ignorados ao ler.
                snapshot.NutrientRoom[i] = (byte)((grid.IsNutrientRoom(x, y) ? 1 : 0) | (grid.HasNutrient(x, y) ? 2 : 0));
                snapshot.StorageRoom[i] = (byte)grid.GetStorageRoom(x, y);
                snapshot.Stored[i] = grid.GetStored(x, y);
                snapshot.StoredShades[i] = grid.GetStoredShade(x, y);
                snapshot.StoredAmounts[i] = (byte)grid.GetStoredAmount(x, y);
            }

            var beds = new List<BedRecord>(grid.BedCount);
            for (int k = 0; k < grid.BedCount; k++)
            {
                if (grid.TryGetBed(k, out int bx, out int by))
                    beds.Add(new BedRecord { X = bx, Y = by, Stage = grid.GetBedStage(bx, by), Grow = grid.GetBedGrow(bx, by) });
            }
            snapshot.Beds = beds.ToArray();

            snapshot.PlantSunk = new byte[area.width];
            if (vegetation != null)
            {
                for (int x = area.xMin; x < area.xMax; x++)
                    snapshot.PlantSunk[x - area.xMin] = (byte)Mathf.Min(255, vegetation.GetSunkRows(x));
            }

            IReadOnlyList<Ant> ants = colony.Ants;
            snapshot.Ants = new AntRecord[ants.Count];
            for (int a = 0; a < ants.Count; a++)
            {
                Ant ant = ants[a];
                snapshot.Ants[a] = new AntRecord
                {
                    X = ant.X, Y = ant.Y, FacingX = ant.FacingX, State = (byte)ant.State, Cooldown = ant.Cooldown,
                    DigX = ant.DigX, DigY = ant.DigY, DumpTargetX = ant.DumpTargetX,
                    Carried = (byte)ant.Carried, CarriedShade = ant.CarriedShade, UnderwaterSeconds = ant.UnderwaterSeconds,
                    Role = (byte)ant.Role, Age = ant.Age, Lifespan = ant.Lifespan,
                };
            }
            return snapshot;
        }

        /// <summary>
        /// Escreve o terreno salvo na grade (que já tem o mapa regenerado). Amplia a área ativa até a salva e sobrescreve
        /// todas as células dela, então o que o gerador ainda não tinha criado ali também vem do save.
        /// </summary>
        public void ApplyTo(PixelGrid grid)
        {
            if (grid.Width != GridWidth || grid.Height != GridHeight)
                throw new InvalidDataException($"O save é de um mundo {GridWidth}x{GridHeight}, mas o atual é {grid.Width}x{grid.Height}.");

            grid.ExpandActive(Active);
            int i = 0;
            for (int y = Active.yMin; y < Active.yMax; y++)
            for (int x = Active.xMin; x < Active.xMax; x++, i++)
            {
                // Esvazia antes (sem planta atrás para voltar): Set sobre planta a guardaria atrás, e o que fica atrás vem do save.
                grid.SetBehind(x, y, CellMaterial.Empty);
                grid.Set(x, y, CellMaterial.Empty, 0);
                grid.Set(x, y, (CellMaterial)Cells[i], Shades[i]);
                if (Behind.Length != 0 && Behind[i] != 0)
                    grid.SetBehind(x, y, (CellMaterial)Behind[i], BehindShades[i]);
                // Planta em pé só volta marcada com a marca da ferramenta Coletar (versão 28): a marca dela nos saves antigos é
                // de quando as jardineiras escolhiam sozinhas o que cortar e não vale mais.
                int mark = Marked[i] & MarkMask;
                bool collectMark = (Water[i] & CollectBit) != 0;
                if (mark == 1 && (!CellMaterials.IsPlant((CellMaterial)Cells[i]) || collectMark))
                    grid.SetMarked(x, y, true);
                else if (mark == 2)
                    grid.SetBuildMarked(x, y, true);
                else if (mark == 3)
                    grid.SetGlowMushroomMarked(x, y, true, skipPlacementCheck: true);
                if ((Marked[i] & BuiltBit) != 0)
                    grid.SetBuilt(x, y, true);
                if ((Marked[i] & FleetingBit) != 0)
                    grid.SetFleetingGlow(x, y);
                int lining = (Marked[i] >> LiningShift) & LiningMask;
                if (lining != 0)
                    grid.SetLining(x, y, (byte)lining);
                if (Wetness[i] != 0)
                    grid.SetWetness(x, y, Wetness[i]);
                // Sobrescreve também a água que o gerador pôs (laguinhos) ou que Set empurrou para cima.
                grid.SetWater(x, y, (Water[i] & 1) != 0);
                if (collectMark && !CellMaterials.IsPlant((CellMaterial)Cells[i]))
                    grid.SetCollectMarked(x, y, true, skipPlacementCheck: true);
                grid.SetRepairMarked(x, y, (Water[i] & RepairBit) != 0);
                if (QueenRoom.Length != 0)
                    grid.SetQueenRoom(x, y, QueenRoom[i] != 0);
                if (NutrientRoom.Length != 0)
                {
                    grid.SetNutrientRoom(x, y, (NutrientRoom[i] & 1) != 0);
                    // Até a versão 11 o nutriente podia estar curando (bits 2-7): volta pronto.
                    grid.SetNutrient(x, y, (NutrientRoom[i] & 2) != 0);
                }
                if (NurseryRoom.Length != 0)
                {
                    grid.SetNurseryRoom(x, y, (NurseryRoom[i] & 1) != 0);
                    // Bits 3-4: modo da área (versão 22); na 21 o modo era um só para todas.
                    int wasteKind = (NurseryRoom[i] >> 3) & 3;
                    grid.SetWasteRoom(x, y, (NurseryRoom[i] & 2) != 0, (byte)(wasteKind != 0 ? wasteKind : WasteMode));
                    grid.SetDewRoom(x, y, (NurseryRoom[i] & 4) != 0);
                    grid.SetFarmRoom(x, y, (NurseryRoom[i] & 32) != 0);
                    // Bits 6-7: posto de vigia (versão 31); saves anteriores têm 0 (sem posto).
                    byte post = (byte)(NurseryRoom[i] >> 6);
                    if (post != GuardPosts.None)
                        grid.SetGuardPost(x, y, post, true);
                    else
                        grid.SetGuardPost(x, y, grid.GetGuardPost(x, y), false);
                }
                // Depósitos e itens: troca o que o mapa tinha pelo do save (item só entra em célula sem material).
                StorageKind room = grid.GetStorageRoom(x, y);
                StorageKind savedRoom = StorageRoom.Length != 0 ? (StorageKind)StorageRoom[i] : StorageKind.None;
                if (room != savedRoom)
                {
                    grid.SetStorageRoom(x, y, room, false);
                    grid.SetStorageRoom(x, y, savedRoom, true);
                }
                grid.ClearStored(x, y);
                if (Stored.Length != 0 && Stored[i] != StoredItems.None)
                    grid.RestoreStored(x, y, Stored[i], StoredShades[i], StoredAmounts.Length != 0 ? Mathf.Max(1, (int)StoredAmounts[i]) : 1);
            }
            // Depois das células: só terra fofa vira canteiro.
            foreach (BedRecord bed in Beds)
                grid.SetBed(bed.X, bed.Y, bed.Stage, bed.Grow);
        }

        public void ApplyTo(AntColony colony)
        {
            var ants = new List<Ant>(Ants.Length);
            foreach (AntRecord r in Ants)
            {
                ants.Add(new Ant
                {
                    X = r.X, Y = r.Y, FacingX = r.FacingX, State = (AntState)r.State, Cooldown = r.Cooldown,
                    DigX = r.DigX, DigY = r.DigY, DumpTargetX = r.DumpTargetX,
                    Carried = (CellMaterial)r.Carried, CarriedShade = r.CarriedShade, UnderwaterSeconds = r.UnderwaterSeconds,
                    Role = (AntRole)r.Role, Age = r.Age, Lifespan = r.Lifespan,
                });
            }
            colony.RestoreState(StoredPixels, TotalDelivered, SimulationTime, ants);
            colony.RestoreNutrients(Nutrients, TotalNutrients, HarvestedPixels);
            if (HasQueen)
                colony.RestoreQueen(QueenX, QueenY, QueenFacingX);
            colony.SetQueenPolicy((QueenMode)QueenMode, (AntRole)QueenTarget);
            colony.RestoreBrood(Brood, LayTimer);
            colony.Tree.Restore(TreeMask);
            colony.RestoreGalleries(GalleryIds, GalleryLevels);
            colony.RestoreRaids(RaidsUnlocked, RaidsSurvived, SecondsToNextRaid);
            colony.QueenStance = (QueenStance)QueenStance;
            // Valor desconhecido (save de versão futura ou corrompido): rainha no ninho.
            colony.QueenJob = Enum.IsDefined(typeof(QueenJob), (QueenJob)QueenJob) ? (QueenJob)QueenJob : Colony.QueenJob.Nest;
            colony.Work.Restore(WorkEnabled, WorkLimits);
            colony.RestoreFarm(Aphids, AphidBreedTimer, AphidFed);
            colony.RestoreCorpses(Corpses);
        }

        /// <summary>Linhas enterradas das plantas (chame depois de <c>MarkPopulated</c>; as células já vêm da grade).</summary>
        public void ApplyTo(VegetationSimulation vegetation)
        {
            for (int i = 0; i < PlantSunk.Length; i++)
                vegetation.SetSunkRows(Active.xMin + i, PlantSunk[i]);
        }

        public void ApplyTo(RainSimulation rain)
        {
            rain.Weather = (Weather)Weather;
            rain.RestoreStorm(SecondsToStormRoll, StormRemaining);
            rain.RestoreCounters(DissolvedCells, PackedCells, RainWaterCells);
        }

        public void ApplyTo(WaterSimulation water) => water.RestoreCounters(ErodedCells, AbsorbedCells);

        // ---------------------------------------------------------------- arquivo

        public void Write(Stream stream)
        {
            using (var header = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                header.Write(Magic);
                header.Write(CurrentVersion);
            }
            using (var gzip = new GZipStream(stream, System.IO.Compression.CompressionLevel.Fastest, true))
            using (var w = new BinaryWriter(gzip))
            {
                w.Write(MapSource);
                w.Write(Seed);
                w.Write(GridWidth);
                w.Write(GridHeight);
                w.Write(Active.x); w.Write(Active.y); w.Write(Active.width); w.Write(Active.height);
                w.Write(MatchSeconds);
                w.Write(Weather);
                w.Write(DissolvedCells);
                w.Write(PackedCells);
                w.Write(RainWaterCells);
                w.Write(ErodedCells);
                w.Write(EvaporatedCells);
                w.Write(AbsorbedCells);
                w.Write(DrownedAnts);
                w.Write(StoredPixels);
                w.Write(TotalDelivered);
                w.Write(SimulationTime);

                w.Write(Ants.Length);
                foreach (AntRecord a in Ants)
                {
                    w.Write(a.X); w.Write(a.Y); w.Write(a.FacingX); w.Write(a.State); w.Write(a.Cooldown);
                    w.Write(a.DigX); w.Write(a.DigY); w.Write(a.DumpTargetX); w.Write(a.Carried); w.Write(a.CarriedShade);
                    w.Write(a.UnderwaterSeconds); w.Write(a.Role);
                    w.Write(a.Age); w.Write(a.Lifespan);
                }
                w.Write(QueenX); w.Write(QueenY); w.Write(QueenFacingX);
                w.Write(Nutrients); w.Write(TotalNutrients); w.Write(HarvestedPixels);

                w.Write(Cells);
                w.Write(Shades);
                w.Write(Marked);
                w.Write(Wetness);
                w.Write(Water);
                w.Write(QueenRoom);
                w.Write(NutrientRoom);
                w.Write(PlantSunk);
                w.Write(Behind);
                w.Write(BehindShades);
                w.Write(NurseryRoom);
                w.Write(QueenMode); w.Write(QueenTarget); w.Write(LayTimer);
                w.Write(Brood.Length);
                foreach (BroodRecord b in Brood)
                {
                    w.Write((byte)b.Role); w.Write((byte)b.Stage); w.Write(b.Remaining); w.Write(b.Feeds);
                }
                w.Write(TreeMask);
                w.Write(Beds.Length);
                foreach (BedRecord b in Beds)
                {
                    w.Write(b.X); w.Write(b.Y); w.Write((byte)b.Stage); w.Write(b.Grow);
                }
                w.Write(RaidsUnlocked); w.Write(RaidsSurvived); w.Write(SecondsToNextRaid);
                w.Write(QueenStance);
                w.Write(SecondsToStormRoll); w.Write(StormRemaining);
                w.Write(QueenJob);
                w.Write(WorkEnabled.Length);
                for (int i = 0; i < WorkEnabled.Length; i++)
                {
                    w.Write(WorkEnabled[i]); w.Write(WorkLimits[i]);
                }
                w.Write(StorageRoom);
                w.Write(Stored);
                w.Write(StoredShades);
                w.Write(GalleryIds.Length);
                for (int i = 0; i < GalleryIds.Length; i++)
                {
                    w.Write(GalleryIds[i]); w.Write(GalleryLevels[i]);
                }
                w.Write(Aphids.Length);
                foreach (Vector2Int aphid in Aphids)
                {
                    w.Write(aphid.x); w.Write(aphid.y);
                }
                w.Write(AphidBreedTimer);
                for (int i = 0; i < Aphids.Length; i++)
                    w.Write(i < AphidFed.Length && AphidFed[i]);
                // Snapshot lido de um save antigo (sem a pilha): um item em cada célula com item.
                if (StoredAmounts.Length == Stored.Length)
                    w.Write(StoredAmounts);
                else
                    foreach (byte item in Stored)
                        w.Write(item != StoredItems.None ? (byte)1 : (byte)0);
                w.Write(Corpses.Length);
                foreach (CorpseRecord c in Corpses)
                {
                    w.Write(c.X); w.Write(c.Y); w.Write((sbyte)c.FacingX);
                    w.Write((byte)c.Leaves); w.Write((byte)c.Remains); w.Write((byte)c.Pieces); w.Write(c.Aphid);
                    w.Write(c.Placed); w.Write(c.DecayTimer); w.Write(c.PendingLeaves);
                }
            }
        }

        /// <exception cref="InvalidDataException">Arquivo que não é um save, de outra versão ou corrompido.</exception>
        public static GameSnapshot Read(Stream stream)
        {
            int version;
            try
            {
                using (var header = new BinaryReader(stream, Encoding.UTF8, true))
                {
                    if (header.ReadInt32() != Magic)
                        throw new InvalidDataException("O arquivo não é um save do Incrementant.");
                    version = header.ReadInt32();
                    if (version < OldestReadableVersion || version > CurrentVersion)
                        throw new InvalidDataException(
                            $"Versão de save {version} não suportada (esperada de {OldestReadableVersion} a {CurrentVersion}).");
                }

                using (var gzip = new GZipStream(stream, CompressionMode.Decompress, true))
                using (var r = new BinaryReader(gzip))
                {
                    var s = new GameSnapshot
                    {
                        MapSource = r.ReadInt32(),
                        Seed = r.ReadInt32(),
                        GridWidth = r.ReadInt32(),
                        GridHeight = r.ReadInt32(),
                    };
                    s.Active = new RectInt(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                    if (s.GridWidth < 3 || s.GridHeight < 3 || s.Active.width < 0 || s.Active.height < 0 ||
                        s.Active.xMin < 0 || s.Active.yMin < 0 || s.Active.xMax > s.GridWidth || s.Active.yMax > s.GridHeight)
                        throw new InvalidDataException("O save tem dimensões inválidas.");

                    s.MatchSeconds = r.ReadDouble();
                    s.Weather = r.ReadInt32();
                    s.DissolvedCells = r.ReadInt32();
                    s.PackedCells = r.ReadInt32();
                    s.RainWaterCells = r.ReadInt32();
                    s.ErodedCells = r.ReadInt32();
                    s.EvaporatedCells = r.ReadInt32();
                    s.AbsorbedCells = r.ReadInt32();
                    s.DrownedAnts = r.ReadInt32();
                    s.StoredPixels = r.ReadInt32();
                    s.TotalDelivered = r.ReadInt32();
                    s.SimulationTime = r.ReadSingle();

                    int antCount = r.ReadInt32();
                    if (antCount < 0 || antCount > 100000)
                        throw new InvalidDataException("O save tem uma contagem de formigas inválida.");
                    s.Ants = new AntRecord[antCount];
                    for (int i = 0; i < antCount; i++)
                    {
                        s.Ants[i] = new AntRecord
                        {
                            X = r.ReadInt32(), Y = r.ReadInt32(), FacingX = r.ReadInt32(), State = r.ReadByte(), Cooldown = r.ReadSingle(),
                            DigX = r.ReadInt32(), DigY = r.ReadInt32(), DumpTargetX = r.ReadInt32(),
                            Carried = r.ReadByte(), CarriedShade = r.ReadByte(), UnderwaterSeconds = r.ReadSingle(),
                            Role = version >= 7 ? r.ReadByte() : (byte)0,
                        };
                        if (version >= 10)
                        {
                            s.Ants[i].Age = r.ReadSingle();
                            s.Ants[i].Lifespan = r.ReadSingle();
                        }
                    }
                    if (version >= 3)
                    {
                        s.HasQueen = true;
                        s.QueenX = r.ReadInt32();
                        s.QueenY = r.ReadInt32();
                        s.QueenFacingX = r.ReadInt32();
                    }
                    if (version >= 4)
                    {
                        s.Nutrients = r.ReadInt32();
                        s.TotalNutrients = r.ReadInt32();
                        s.HarvestedPixels = r.ReadInt32();
                    }

                    int count = s.Active.width * s.Active.height;
                    s.Cells = ReadBlock(r, count);
                    s.Shades = ReadBlock(r, count);
                    s.Marked = ReadBlock(r, count);
                    s.Wetness = ReadBlock(r, count);
                    s.Water = ReadBlock(r, count);
                    s.QueenRoom = version >= 3 ? ReadBlock(r, count) : Array.Empty<byte>();
                    s.NutrientRoom = version >= 4 ? ReadBlock(r, count) : Array.Empty<byte>();
                    s.PlantSunk = version >= 5 ? ReadBlock(r, s.Active.width) : Array.Empty<byte>();
                    s.Behind = version >= 6 ? ReadBlock(r, count) : Array.Empty<byte>();
                    s.BehindShades = version >= 6 ? ReadBlock(r, count) : Array.Empty<byte>();
                    if (version >= 8)
                    {
                        s.NurseryRoom = ReadBlock(r, count);
                        s.QueenMode = r.ReadByte();
                        s.QueenTarget = r.ReadByte();
                        s.LayTimer = r.ReadSingle();
                        int broodCount = r.ReadInt32();
                        if (broodCount < 0 || broodCount > 100000)
                            throw new InvalidDataException("O save tem uma contagem de crias inválida.");
                        s.Brood = new BroodRecord[broodCount];
                        for (int i = 0; i < broodCount; i++)
                            s.Brood[i] = new BroodRecord
                            {
                                Role = (AntRole)r.ReadByte(), Stage = (BroodStage)r.ReadByte(), Remaining = r.ReadSingle(),
                                Feeds = version >= 30 ? r.ReadByte() : (byte)0,
                            };
                    }
                    if (version >= 9)
                        s.TreeMask = r.ReadUInt64();
                    if (version >= 12)
                    {
                        int bedCount = r.ReadInt32();
                        if (bedCount < 0 || bedCount > count)
                            throw new InvalidDataException("O save tem uma contagem de canteiros inválida.");
                        s.Beds = new BedRecord[bedCount];
                        for (int i = 0; i < bedCount; i++)
                            s.Beds[i] = new BedRecord { X = r.ReadInt32(), Y = r.ReadInt32(), Stage = (BedStage)r.ReadByte(), Grow = r.ReadSingle() };
                    }
                    if (version >= 13)
                    {
                        s.RaidsUnlocked = r.ReadBoolean();
                        s.RaidsSurvived = r.ReadInt32();
                        s.SecondsToNextRaid = r.ReadSingle();
                    }
                    if (version >= 14)
                        s.QueenStance = r.ReadByte();
                    if (version >= 15)
                    {
                        s.SecondsToStormRoll = r.ReadSingle();
                        s.StormRemaining = r.ReadSingle();
                    }
                    if (version >= 16)
                    {
                        s.QueenJob = r.ReadByte();
                        int sections = r.ReadInt32();
                        if (sections < 0 || sections > 64)
                            throw new InvalidDataException("O save tem uma contagem de seções de trabalho inválida.");
                        s.WorkEnabled = new bool[sections];
                        s.WorkLimits = new int[sections];
                        for (int i = 0; i < sections; i++)
                        {
                            s.WorkEnabled[i] = r.ReadBoolean();
                            s.WorkLimits[i] = r.ReadInt32();
                        }
                    }
                    if (version >= 17)
                    {
                        s.StorageRoom = ReadBlock(r, count);
                        s.Stored = ReadBlock(r, count);
                        s.StoredShades = ReadBlock(r, count);
                    }
                    if (version >= 18)
                    {
                        int galleries = r.ReadInt32();
                        if (galleries < 0 || galleries > 256)
                            throw new InvalidDataException("O save tem uma contagem de galerias inválida.");
                        s.GalleryIds = new string[galleries];
                        s.GalleryLevels = new int[galleries];
                        for (int i = 0; i < galleries; i++)
                        {
                            s.GalleryIds[i] = r.ReadString();
                            s.GalleryLevels[i] = r.ReadInt32();
                        }
                    }
                    if (version == 19)
                        ReadBlock(r, count); // feromônio por célula, sistema removido: descartado
                    if (version == 21)
                        s.WasteMode = r.ReadByte();
                    if (version >= 24)
                    {
                        int aphids = r.ReadInt32();
                        if (aphids < 0 || aphids > 100000)
                            throw new InvalidDataException("O save tem uma contagem de pulgões inválida.");
                        s.Aphids = new Vector2Int[aphids];
                        for (int i = 0; i < aphids; i++)
                            s.Aphids[i] = new Vector2Int(r.ReadInt32(), r.ReadInt32());
                        s.AphidBreedTimer = r.ReadSingle();
                        if (version >= 26)
                        {
                            s.AphidFed = new bool[aphids];
                            for (int i = 0; i < aphids; i++)
                                s.AphidFed[i] = r.ReadBoolean();
                        }
                    }
                    if (version >= 27)
                        s.StoredAmounts = ReadBlock(r, count);
                    if (version >= 29)
                    {
                        int corpses = r.ReadInt32();
                        if (corpses < 0 || corpses > 100000)
                            throw new InvalidDataException("O save tem uma contagem de corpos inválida.");
                        s.Corpses = new CorpseRecord[corpses];
                        for (int i = 0; i < corpses; i++)
                        {
                            s.Corpses[i] = new CorpseRecord
                            {
                                X = r.ReadInt32(), Y = r.ReadInt32(), FacingX = r.ReadSByte(),
                                Leaves = r.ReadByte(), Remains = r.ReadByte(), Pieces = r.ReadByte(), Aphid = r.ReadBoolean(),
                                Placed = r.ReadBoolean(), DecayTimer = r.ReadSingle(), PendingLeaves = r.ReadInt32(),
                            };
                        }
                    }
                    return s;
                }
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("O save está incompleto.", e);
            }
        }

        static byte[] ReadBlock(BinaryReader r, int count)
        {
            // Read pode devolver menos que o pedido num GZipStream: lê até completar.
            var data = new byte[count];
            int read = 0;
            while (read < count)
            {
                int n = r.Read(data, read, count - read);
                if (n <= 0)
                    throw new EndOfStreamException();
                read += n;
            }
            return data;
        }
    }
}
