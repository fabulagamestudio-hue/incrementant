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
        /// <summary>Equipamento vestido (<see cref="CellMaterial"/> como byte, 0 = nenhum; versão 53). Saves anteriores voltam sem equipamento.</summary>
        public byte Tool, Weapon, Armor;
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
        /// 32: material escolhido em cada marca de fortificação (<see cref="FortifyTargets"/>), depois de <see cref="Corpses"/>.
        /// Antes dela a marca era o bit 3 de <see cref="Water"/> (<see cref="FortifyMarkBit"/>) e volta como terra batida.
        /// 33: Escola (REQ-112): células pintadas (<see cref="SchoolCells"/>), pedidos (<see cref="SchoolOrders"/>) e alunas
        /// (<see cref="SchoolStudents"/>), depois de <see cref="FortifyTargets"/>. Saves anteriores voltam sem Escola.
        /// 34: progresso guardado pela Memória da Escola (<see cref="SchoolMemories"/>, nó EME), depois de <see cref="SchoolStudents"/>.
        /// Saves anteriores voltam sem progresso guardado.
        /// 35: fornos da fundição (<see cref="Furnaces"/>, REQ-114), depois de <see cref="SchoolMemories"/>. Saves anteriores voltam
        /// sem fornos: a fundição pintada guarda o que tem e só volta a fundir quando as formigas constroem um forno.
        /// 36: bigornas da forja (<see cref="Anvils"/>, REQ-114), depois de <see cref="Furnaces"/>. Saves anteriores voltam sem
        /// bigornas: a forja pintada guarda o que tem e só volta a forjar quando as formigas constroem uma bigorna.
        /// 37: destinos dos recursos (REQ-116): ordem (<see cref="RouteOrder"/>) e ligados (<see cref="RouteEnabled"/>), depois de
        /// <see cref="Anvils"/>. Saves anteriores voltam com a ordem padrão e tudo ligado.
        /// 38: cozinha (REQ-117): estações (<see cref="Stoves"/>), depois de <see cref="RouteEnabled"/>, e o nutriente melhor no
        /// bit 2 de <see cref="NutrientRoom"/>. Saves anteriores voltam sem estações e com todo nutriente comum.
        /// 39: bit alto do modo da área de resíduos (o modo 4, areia e água em terra fofa) no bit 1 de <see cref="QueenRoom"/>; o
        /// formato não muda e saves anteriores têm o bit em 0.
        /// 40: bicho-pau no mapa (REQ-128): <see cref="HasStickInsect"/> e, com ele, posição, direção e vida, depois de
        /// <see cref="Stoves"/>. Saves anteriores voltam sem bicho-pau.
        /// 41: estocada do bicho-pau (REQ-130): com ele, o descanso até a próxima, a garra erguida e a área mirada, e as
        /// estocadas que cada parede fortificada aguentou (<see cref="ClawDamageCells"/>). Saves 40 voltam com a garra baixada,
        /// o descanso cheio e as paredes sem dano.
        /// 42: corpo do bicho-pau morto (REQ-133): células de serapilheira dele ainda no chão (<see cref="StickCarcassCells"/>),
        /// depois do bicho-pau. Saves anteriores voltam sem corpo (a serapilheira que estiver no chão fica, sem marca automática).
        /// 43: com o bicho-pau, se ele já ergueu a garra (<see cref="StickInsectProvoked"/>), no fim do arquivo. Saves anteriores
        /// voltam com ele provocado (as formigas já lutavam desde a entrada).
        /// 44: relógio próprio do bicho-pau (REQ-137): segundos até o alerta ou, no alerta, até ele entrar
        /// (<see cref="StickInsectClock"/>, &lt; 0 = não sorteado) e se o alerta corre, no fim do arquivo. Saves anteriores
        /// sorteiam um intervalo novo.
        /// 45: corpo do bicho-pau como entidade (REQ-138): <see cref="HasStickCorpse"/> e, com ele, centro, direção, peças, peças
        /// restantes e serapilheira, no fim do arquivo; <see cref="StickCarcassCells"/> fica vazio. Saves 42 a 44 com células do
        /// corpo as tiram do chão e voltam com um corpo inteiro no meio delas.
        /// 46: cerco do bicho-pau (REQ-139): com ele, se está no cerco, golpes dados, quanto a cabeça desceu e o caminho da
        /// descida (<see cref="StickInsectDivePath"/>); com o corpo, o caminho de quando morreu no túnel. No fim do arquivo.
        /// Saves anteriores voltam com ele andando até o ponto de onde cava (a garra erguida da versão 41 não existe mais) e o
        /// corpo deitado no chão.
        /// 47: corpos de formiga (REQ-141, <see cref="AntCorpses"/>): célula, lado, papel, valor e se a rainha o está comendo,
        /// no fim do arquivo. Saves anteriores voltam sem corpos de formiga.
        /// 48: hospital (REQ-142): de cada corpo de formiga, se está na cama, as doses e o tempo de tratamento; depois, as camas
        /// (<see cref="HospitalBeds"/>). No fim do arquivo. Saves anteriores voltam sem camas (o hospital as põe de novo).
        /// 49: obra das camas (pedido do desenvolvedor em 2026-12-07): de cada cama, pedras, areia e nutriente entregues, no fim
        /// do arquivo. As camas da versão 48 não tinham obra e voltam prontas.
        /// 50: rainha morta à espera do sacrifício (pedido do desenvolvedor em 2026-12-07): se está morta, formigas pedidas e
        /// que faltam; com o bicho-pau, se ele está fugindo. No fim do arquivo. Saves anteriores voltam com a rainha viva.
        /// 51: escolha da produção da fundição e da forja (REQ-150): receita, tipo e metal + 1 (<see cref="ProductionRecipe"/>,
        /// <see cref="ProductionForgeKind"/>, <see cref="ProductionForgeMetal"/>), no fim do arquivo. Saves anteriores voltam no
        /// automático.
        /// 52: rendimento das conversões (pedido do desenvolvedor em 2026-12-07): se a forja converte pedra em areia
        /// (<see cref="ProductionForgeSand"/>); de cada forno, os produtos na boca; de cada bigorna, os produtos na boca e se
        /// quebra pedra. No fim do arquivo. Saves anteriores voltam com 1 produto na boca e a forja no equipamento.
        /// 53: equipamento vestido de cada formiga (ferramenta, arma e armadura), no fim do arquivo. Saves anteriores voltam com
        /// as formigas sem equipamento (o que elas vestiam se perde). Depois, o reboco inteiro de cada célula
        /// (<see cref="Linings"/>, KI-061): a forja e os armazéns de ferramentas/armas e de roupas/armaduras voltam com o reboco
        /// certo; saves anteriores ainda voltam com o reboco errado nessas salas.
        /// 54: areias ocultas das áreas de terra em areia e água (pedido do desenvolvedor em 2026-12-10): a terra convertida sem
        /// vaga para a areia (<see cref="PendingDirtSandX"/>), no fim do arquivo. Saves anteriores voltam sem nenhuma.
        /// 55: cesta das chuvas (pedido do desenvolvedor em 2026-12-10): quantas chuvas já saíram da cesta atual e se a
        /// tempestade já saiu (<see cref="StormBagDrawn"/>), no fim do arquivo. Saves anteriores voltam com a cesta cheia.
        /// 56: dificuldade da colônia (<see cref="Difficulty"/>, pedido do desenvolvedor em 2026-12-10), no fim do arquivo.
        /// Saves anteriores voltam no Normal.
        /// 57: prioridade das abas Trabalho e Depósitos do painel da colônia (<see cref="WorkJobOrder"/>, REQ-193), no fim do
        /// arquivo. Saves anteriores voltam na ordem padrão.
        /// 58: berços do berçário (REQ-196, <see cref="Cribs"/>): boca, folhas e terra fofa entregues, no fim do arquivo. Saves
        /// anteriores voltam sem berço: os lugares aparecem em obra e a cria que já estava no berçário termina o ciclo no chão.
        /// 59: carteiras da Escola (REQ-196 etapa 2, <see cref="Desks"/>): boca, pedras e serapilheira entregues, no fim do
        /// arquivo. Saves anteriores voltam sem carteira: os lugares aparecem em obra e a aluna que já estava na Escola termina a aula.
        /// 60: baias da fazenda de pulgões (REQ-196 etapa 3, <see cref="Stalls"/>): boca, areia e água entregues, no fim do
        /// arquivo. Saves anteriores voltam sem baia gravada: no primeiro corte, o lugar mais perto de cada pulgão volta pronto
        /// (<see cref="LegacyStalls"/>) e os outros aparecem em obra.
        /// 61: modo em que a tela Evolução abre (<see cref="TreeListMode"/>, REQ-206), no fim do arquivo. Saves anteriores
        /// abrem no GRÁFICO.
        /// 62: sem mudança no arquivo; marca os saves feitos com o espaçamento das plantas (<see cref="PlantSpacing"/>, REQ-213).
        /// 63: sem mudança no arquivo; marca os saves em que a planta nasce no chão mais baixo da base
        /// (<see cref="PlantRootOnLowestBase"/>, REQ-215).
        /// 64: colunas abertas pela colônia (<see cref="ColonyOpenings"/>, KI-111), no fim do arquivo. Saves anteriores
        /// (<see cref="LegacyOpenings"/>) contam como boca só o buraco no solo original ligado ao ninho, à rainha ou a uma formiga.
        /// 65: contadores do bloco DEFESA das Estatísticas (<see cref="DefenseCounters"/>), no fim do arquivo. Saves anteriores
        /// (<see cref="LegacyDefense"/>) voltam com todo ataque terminado como repelido e o resto zerado.
        /// 66: corpos e pedaços de presa (REQ-233, <see cref="PreyCorpses"/>, <see cref="PreyPieces"/>), no fim do arquivo.
        /// Saves anteriores voltam sem nenhum; a seção Presas entra logo acima do desmembramento na fila do Trabalho.
        /// 67: lagarta (REQ-234): liberação, relógio e a lagarta no mapa (<see cref="CaterpillarUnlocked"/>,
        /// <see cref="CaterpillarTimer"/>, <see cref="Caterpillar"/>), no fim do arquivo. Saves anteriores voltam sem lagarta,
        /// e a liberação vem no primeiro passo com 10 adultas.
        /// 68: corpo de presa em blocos de uma célula (REQ-234): o lado e os blocos que restam de cada corpo, e a pose e o bloco
        /// de cada pedaço, no fim do arquivo. Nos saves anteriores, os segmentos que restavam viram a pose, recortada de novo
        /// em blocos a 1 nutriente, e o pedaço volta sem recorte.
        /// 69: minhocas (REQ-235, <see cref="Earthworms"/>): estado, vida e a linha do corpo de cada uma, no fim do arquivo
        /// (-1 = ainda não sorteadas). Saves anteriores sorteiam as minhocas no primeiro passo, só na terra ainda inteira.
        /// 70: minhoca que atravessa o formigueiro (pedido de 2026-12-16): depois das minhocas, o relógio dela e, de cada uma,
        /// o lado, a linha da onda e as colunas de começo e fim. As minhocas escondidas da versão 69 são descartadas.
        /// 71: lagarta-amiga (REQ-236): o relógio, cada lagarta e se cada pedaço de presa era gota de néctar, no fim do arquivo.
        /// 72: lagarta-amiga removida (2026-12-16): o arquivo volta ao formato da 70. Da 71, esses dados são lidos e descartados;
        /// de qualquer versão, a pintura da sala dela (depósito 17) e os corpos e pedaços dela (presa 2) somem.
        /// </summary>
        public const int CurrentVersion = 72;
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
        /// <summary>
        /// Bit 3 de <see cref="Water"/>: marca do pincel Fortificar até a versão 31 (depois, <see cref="FortifyTargets"/>; o bit
        /// sai 0); bits 4-6: valor da fortificação da parede (<c>PixelGrid.GetFortify</c>, REQ-104). Sem mudar a versão: saves
        /// anteriores têm 0 (sem marca e sem fortificação).
        /// </summary>
        const int FortifyMarkBit = 8;
        const int FortifyShift = 4;
        const int FortifyMask = 7;
        /// <summary>Bit 7 de <see cref="Water"/>: ruína de obra desfeita (<c>PixelGrid.IsRuin</c>; sem mudar a versão, antes sempre 0).</summary>
        const int RuinBit = 128;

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
        /// <summary>Por célula: bit 0 = sala de nutrientes pintada, bit 1 = nutriente guardado, bit 2 = é o nutriente melhor (versão 38).</summary>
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
        /// <summary>
        /// O save é da versão 62 ou mais nova: as plantas dele nasceram com o espaçamento de laguinhos e vizinhas
        /// (<see cref="VegetationSimulation.MarkPopulated"/>). Antes, toda planta sorteada da área estava no mapa. Não é gravado.
        /// </summary>
        public bool PlantSpacing = true;
        /// <summary>
        /// O save é da versão 63 ou mais nova: a linha da raiz das plantas dele é o chão mais baixo sob a base
        /// (<see cref="VegetationSimulation.RootOnLowestBase"/>). Antes, era a de cima do chão da coluna da raiz. Não é gravado.
        /// </summary>
        public bool PlantRootOnLowestBase = true;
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
        /// <summary>
        /// Por célula: reboco inteiro (<c>PixelGrid.GetLining</c>; versão 53, KI-061). Os 4 bits de <see cref="Marked"/> não
        /// cabem a forja e os armazéns; vazio antes da versão 53, quando vale só o que está em <see cref="Marked"/>.
        /// </summary>
        public byte[] Linings = Array.Empty<byte>();
        /// <summary>Versão 27: itens na pilha de cada célula (0 = sem item). Vazio antes: um item por célula com item.</summary>
        public byte[] StoredAmounts = Array.Empty<byte>();
        /// <summary>Versão 18: galerias com nível (id textual, ex.: "O+1") e os níveis. Vazios antes: nenhuma galeria comprada.</summary>
        /// <summary>Teto de níveis de galeria/câmara aceitos na leitura (sanidade contra arquivo corrompido).</summary>
        const int MaxSavedGalleries = 4096;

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
        /// <summary>Versão 47: corpos das formigas mortas, no chão ou sendo comidos pela rainha (REQ-141).</summary>
        public AntCorpseRecord[] AntCorpses = Array.Empty<AntCorpseRecord>();
        /// <summary>Versão 48: camas do hospital (REQ-142).</summary>
        public AntColony.HospitalBedRecord[] HospitalBeds = Array.Empty<AntColony.HospitalBedRecord>();
        /// <summary>Versão 50: a rainha está morta, à espera do sacrifício, com quantas formigas ele pediu e quantas faltam.</summary>
        public bool QueenDown;
        public int QueenSacrificesNeeded;
        public int QueenSacrificesLeft;
        /// <summary>Versão 50: o bicho-pau no mapa está fugindo (a rainha morreu).</summary>
        public bool StickInsectFleeing;
        /// <summary>Versão 51: o que a fundição e a forja produzem (<see cref="WorkshopProduction.Export"/>); 0 = automático.</summary>
        public byte ProductionRecipe;
        public byte ProductionForgeKind;
        public byte ProductionForgeMetal;
        /// <summary>Versão 52: a forja converte pedra em areia (<see cref="WorkshopProduction.ForgeSand"/>).</summary>
        public bool ProductionForgeSand;
        /// <summary>Versão 54: areias ocultas das áreas de terra (<c>AntColony.ExportPendingDirtSand</c>): origem e tom.</summary>
        public int[] PendingDirtSandX = Array.Empty<int>();
        public int[] PendingDirtSandY = Array.Empty<int>();
        public byte[] PendingDirtSandShades = Array.Empty<byte>();
        /// <summary>Versão 55: cesta das chuvas (<see cref="RainSimulation.StormBagDrawn"/>). Antes dela, cesta cheia.</summary>
        public int StormBagDrawn;
        public bool StormBagStormDrawn;
        /// <summary>Versão 56: dificuldade da colônia (<c>Menu.GameDifficulty</c> como byte; 0 = Normal). Antes dela, Normal.</summary>
        public byte Difficulty;
        /// <summary>Versão 57: prioridade da aba Trabalho (valores de <see cref="WorkSection"/>, de cima para baixo). Antes, a padrão.</summary>
        public byte[] WorkJobOrder = Array.Empty<byte>();
        /// <summary>Versão 57: prioridade da aba Depósitos, como <see cref="WorkJobOrder"/>.</summary>
        public byte[] WorkDepotOrder = Array.Empty<byte>();
        /// <summary>Versão 58: berços do berçário (REQ-196).</summary>
        public AntColony.CribRecord[] Cribs = Array.Empty<AntColony.CribRecord>();
        /// <summary>Versão 59: carteiras da Escola (REQ-196, etapa 2).</summary>
        public AntColony.DeskRecord[] Desks = Array.Empty<AntColony.DeskRecord>();
        /// <summary>Versão 60: baias da fazenda de pulgões (REQ-196, etapa 3).</summary>
        public AntColony.StallRecord[] Stalls = Array.Empty<AntColony.StallRecord>();
        /// <summary>
        /// Lido de um save anterior à versão 60 (não vai para o arquivo): as baias com pulgão voltam prontas no primeiro corte.
        /// </summary>
        public bool LegacyStalls;
        /// <summary>Versão 61: a tela Evolução abre na LISTA (<c>AntColony.TreeListMode</c>). Antes dela, no GRÁFICO.</summary>
        public bool TreeListMode;
        /// <summary>Versão 64: colunas cuja célula do solo original a colônia abriu (<c>PixelGrid.WasOpenedByColony</c>).</summary>
        public int[] ColonyOpenings = Array.Empty<int>();
        /// <summary>Lido de um save anterior à versão 64 (não vai para o arquivo): as bocas saem da ligação com o ninho.</summary>
        public bool LegacyOpenings;
        /// <summary>Versão 65: contadores da DEFESA, na ordem de <c>AntColony.DefenseCounters</c>.</summary>
        public int[] DefenseCounters = Array.Empty<int>();
        /// <summary>Lido de um save anterior à versão 65 (não vai para o arquivo): ataques terminados contam como repelidos.</summary>
        public bool LegacyDefense;
        /// <summary>Versão 66: corpos de presa no chão (REQ-233): a pose; versão 68: o lado e os blocos que restam.</summary>
        public PreyCorpseRecord[] PreyCorpses = Array.Empty<PreyCorpseRecord>();
        /// <summary>Versão 66: pedaços de presa no chão ou junto da rainha (o que estava na boca volta no chão).</summary>
        public PreyPieceRecord[] PreyPieces = Array.Empty<PreyPieceRecord>();
        /// <summary>Versão 67: a lagarta já foi liberada (10 adultas alguma vez).</summary>
        public bool CaterpillarUnlocked;
        /// <summary>Versão 67: segundos até a próxima lagarta (&lt; 0 = ainda não sorteado).</summary>
        public float CaterpillarTimer = -1f;
        /// <summary>Versão 67: a lagarta no mapa (<see cref="CaterpillarRecord.Present"/> = false sem nenhuma).</summary>
        public CaterpillarRecord Caterpillar;
        /// <summary>Versão 69: as minhocas; desde a 70, só as que atravessam o formigueiro (as da 69 são descartadas).</summary>
        public EarthwormRecord[] Earthworms;
        /// <summary>Versão 70: segundos até a próxima minhoca (&lt; 0 = ainda não sorteado).</summary>
        public float EarthwormTimer = -1f;
        /// <summary>
        /// Versão 32: marcas de fortificação, uma por célula marcada: índice na área ativa × 8 + material escolhido
        /// (<c>PixelGrid.GetFortifyTarget</c>). Saves anteriores: montadas do bit 3 de <see cref="Water"/> ao ler.
        /// </summary>
        public int[] FortifyTargets = Array.Empty<int>();
        /// <summary>Versão 33: células da Escola (índice na área ativa).</summary>
        public int[] SchoolCells = Array.Empty<int>();
        /// <summary>Versão 33: pedidos da Escola, na ordem da fila.</summary>
        public SchoolOrder[] SchoolOrders = Array.Empty<SchoolOrder>();
        /// <summary>Versão 33: alunas (índice em <see cref="Ants"/>, classe de destino e progresso da aula).</summary>
        public AntColony.SchoolStudentRecord[] SchoolStudents = Array.Empty<AntColony.SchoolStudentRecord>();
        /// <summary>Versão 34: progresso guardado pela Memória (índice em <see cref="Ants"/>, classe de destino e progresso).</summary>
        public AntColony.SchoolStudentRecord[] SchoolMemories = Array.Empty<AntColony.SchoolStudentRecord>();
        /// <summary>Versão 35: fornos da fundição e lugares em obra (boca, lado, obra entregue e o que está na boca).</summary>
        public AntColony.FurnaceRecord[] Furnaces = Array.Empty<AntColony.FurnaceRecord>();
        /// <summary>Versão 36: bigornas da forja e lugares em obra (boca, lado, obra entregue, barras, forja em curso e equipamento).</summary>
        public AntColony.AnvilRecord[] Anvils = Array.Empty<AntColony.AnvilRecord>();
        /// <summary>Versão 38: estações da cozinha e lugares em obra (boca, obra entregue e carga).</summary>
        public AntColony.StoveRecord[] Stoves = Array.Empty<AntColony.StoveRecord>();
        // Versão 40: bicho-pau no meio da travessia (o piso do mundo vem do relevo, que volta da seed).
        public bool HasStickInsect;
        public float StickInsectX;
        public sbyte StickInsectDirection;
        public float StickInsectHealth;
        public float StickInsectMaxHealth;
        // Versão 41: estocada (só com o bicho-pau no mapa). Sem ela (save 40), a garra volta baixada e com o descanso cheio.
        public bool HasStickInsectStrike;
        public float StickInsectStrikeCooldown;
        /// <summary>Garra erguida das versões 41 a 45 (lida e ignorada; gravada como 0 para manter o formato).</summary>
        public float StickInsectWindupLeft;
        public RectInt StickInsectClawArea;
        /// <summary>Versão 46: no cerco (com <see cref="StickInsectDivePath"/>), os golpes dados e quanto a cabeça desceu.</summary>
        public bool StickInsectSieging;
        public int StickInsectStrikes;
        public float StickInsectHeadS;
        public Vector2[] StickInsectDivePath = Array.Empty<Vector2>();
        /// <summary>Versão 46: corpo morto no túnel (caminho vazio = deitado no chão).</summary>
        public float StickCorpseHeadS;
        public Vector2[] StickCorpseDivePath = Array.Empty<Vector2>();
        /// <summary>O bicho-pau já ergueu a garra nesta travessia (as formigas lutam). Padrão true para saves anteriores à 43.</summary>
        public bool StickInsectProvoked = true;
        /// <summary>Versão 41: paredes fortificadas que aguentaram estocadas (índice da célula), em paralelo com <see cref="ClawDamageValues"/>.</summary>
        public int[] ClawDamageCells = Array.Empty<int>();
        public byte[] ClawDamageValues = Array.Empty<byte>();
        /// <summary>Versão 44: relógio do bicho-pau (segundos; &lt; 0 = ainda não sorteado).</summary>
        public float StickInsectClock = -1f;
        /// <summary>Versão 44: o alerta do bicho-pau corre (<see cref="StickInsectClock"/> conta até ele entrar).</summary>
        public bool StickInsectWarning;
        /// <summary>Versões 42 a 44: células do corpo do bicho-pau morto ainda no chão (índice da célula). Vazio desde a 45.</summary>
        public int[] StickCarcassCells = Array.Empty<int>();
        /// <summary>Versão 45: corpo do bicho-pau morto no chão (<see cref="AntColony.StickCorpse"/>).</summary>
        public bool HasStickCorpse;
        public float StickCorpseX;
        public sbyte StickCorpseDirection;
        public int StickCorpsePieces;
        public int StickCorpsePiecesLeft;
        public int StickCorpseLitter;
        /// <summary>Versão 37: destinos de todos os recursos em sequência, na ordem de prioridade (valores de <see cref="RouteTarget"/>).</summary>
        public byte[] RouteOrder = Array.Empty<byte>();
        /// <summary>Versão 37: destino ligado, um por valor de <see cref="RouteTarget"/>.</summary>
        public bool[] RouteEnabled = Array.Empty<bool>();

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
                StormBagDrawn = rain.StormBagDrawn,
                StormBagStormDrawn = rain.StormBagStormDrawn,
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
                Linings = new byte[count],
                RaidsUnlocked = colony.RaidsUnlocked,
                RaidsSurvived = colony.RaidsSurvived,
                QueenStance = (byte)colony.QueenStance,
                QueenJob = (byte)colony.QueenJob,
                WorkEnabled = new bool[WorkPolicy.Count],
                WorkLimits = new int[WorkPolicy.Count],
                WorkJobOrder = new byte[WorkPolicy.DefaultJobOrder.Length],
                WorkDepotOrder = new byte[WorkPolicy.Depots.Length],
                SecondsToNextRaid = colony.RaidState == RaidState.Calm ? colony.SecondsToNextRaid : 0f,
                TreeListMode = colony.TreeListMode,
                DefenseCounters = colony.DefenseCounters(),
            };
            var openings = new List<int>();
            for (int x = 0; x < grid.Width; x++)
            {
                if (grid.WasOpenedByColony(x))
                    openings.Add(x);
            }
            snapshot.ColonyOpenings = openings.ToArray();
            colony.Work.CopyTo(snapshot.WorkEnabled, snapshot.WorkLimits);
            colony.Work.CopyOrderTo(snapshot.WorkJobOrder, snapshot.WorkDepotOrder);
            var cribs = new List<AntColony.CribRecord>();
            colony.ExportCribs(cribs);
            snapshot.Cribs = cribs.ToArray();
            var desks = new List<AntColony.DeskRecord>();
            colony.ExportDesks(desks);
            snapshot.Desks = desks.ToArray();
            var stalls = new List<AntColony.StallRecord>();
            colony.ExportStalls(stalls);
            snapshot.Stalls = stalls.ToArray();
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
            var antCorpses = new List<AntCorpseRecord>();
            colony.ExportAntCorpses(antCorpses);
            snapshot.AntCorpses = antCorpses.ToArray();
            var preyCorpses = new List<PreyCorpseRecord>();
            colony.ExportPreyCorpses(preyCorpses);
            snapshot.PreyCorpses = preyCorpses.ToArray();
            var preyPieces = new List<PreyPieceRecord>();
            colony.ExportPreyPieces(preyPieces);
            snapshot.PreyPieces = preyPieces.ToArray();
            snapshot.CaterpillarUnlocked = colony.CaterpillarUnlocked;
            snapshot.CaterpillarTimer = colony.SecondsToCaterpillar;
            snapshot.Caterpillar = colony.ExportCaterpillar();
            snapshot.Earthworms = colony.ExportEarthworms().ToArray();
            snapshot.EarthwormTimer = colony.SecondsToEarthworm;
            var hospitalBeds = new List<AntColony.HospitalBedRecord>();
            colony.ExportBeds(hospitalBeds);
            snapshot.HospitalBeds = hospitalBeds.ToArray();
            snapshot.QueenDown = colony.QueenDown;
            snapshot.QueenSacrificesNeeded = colony.QueenSacrificesNeeded;
            snapshot.QueenSacrificesLeft = colony.QueenSacrificesLeft;
            snapshot.StickInsectFleeing = colony.StickInsect != null && colony.StickInsect.Fleeing;
            colony.Production.Export(out snapshot.ProductionRecipe, out snapshot.ProductionForgeKind, out snapshot.ProductionForgeMetal);
            snapshot.ProductionForgeSand = colony.Production.ForgeSand;
            var pendingSandX = new List<int>();
            var pendingSandY = new List<int>();
            var pendingSandShades = new List<byte>();
            colony.ExportPendingDirtSand(pendingSandX, pendingSandY, pendingSandShades);
            snapshot.PendingDirtSandX = pendingSandX.ToArray();
            snapshot.PendingDirtSandY = pendingSandY.ToArray();
            snapshot.PendingDirtSandShades = pendingSandShades.ToArray();

            int i = 0;
            var fortifyTargets = new List<int>();
            var schoolCells = new List<int>();
            for (int y = area.yMin; y < area.yMax; y++)
            for (int x = area.xMin; x < area.xMax; x++, i++)
            {
                byte fortifyTarget = grid.GetFortifyTarget(x, y);
                if (fortifyTarget != 0)
                    fortifyTargets.Add(i * 8 + fortifyTarget);
                if (grid.IsSchoolRoom(x, y))
                    schoolCells.Add(i);
                snapshot.Cells[i] = (byte)grid.Get(x, y);
                snapshot.Shades[i] = grid.GetShade(x, y);
                int mark = grid.IsMarked(x, y) ? 1 : grid.IsGlowMushroomMarked(x, y) ? 3 : grid.IsBuildMarked(x, y) ? 2 : 0;
                snapshot.Marked[i] = (byte)(mark | (grid.IsBuilt(x, y) ? BuiltBit : 0) | (grid.GetLining(x, y) & LiningMask) << LiningShift |
                                            (grid.IsFleetingGlow(x, y) ? FleetingBit : 0));
                snapshot.Linings[i] = grid.GetLining(x, y);
                snapshot.Wetness[i] = grid.GetWetness(x, y);
                bool collect = grid.IsCollectMarked(x, y) || CellMaterials.IsPlant(grid.Get(x, y)) && grid.IsMarked(x, y);
                snapshot.Water[i] = (byte)((grid.HasWater(x, y) ? 1 : 0) | (collect ? CollectBit : 0) |
                                           (grid.IsRepairMarked(x, y) ? RepairBit : 0) |
                                           (grid.GetFortify(x, y) & FortifyMask) << FortifyShift |
                                           (grid.IsRuin(x, y) ? RuinBit : 0));
                // Bit 0 sala da rainha; bit 1 o bit alto do modo da área de resíduos (versão 39: os bits 3-4 do berçário só cabem 0 a 3).
                snapshot.QueenRoom[i] = (byte)((grid.IsQueenRoom(x, y) ? 1 : 0) | (grid.GetWasteKind(x, y) & 4) >> 1);
                // Bit 0 berçário, bit 1 área de resíduos (versão 13), bit 2 sala Gotas de Orvalho (saves antigos têm 0: sem sala),
                // bits 3-4 modo da área de resíduos (versão 22), bit 5 fazenda (versão 24), bits 6-7 posto de vigia (versão 31).
                snapshot.NurseryRoom[i] = (byte)((grid.IsNurseryRoom(x, y) ? 1 : 0) | (grid.IsWasteRoom(x, y) ? 2 : 0) |
                                                 (grid.IsDewRoom(x, y) ? 4 : 0) | (grid.GetWasteKind(x, y) & 3) << 3 |
                                                 (grid.IsFarmRoom(x, y) ? 32 : 0) | (grid.GetGuardPost(x, y) & 3) << 6);
                snapshot.Behind[i] = (byte)grid.GetBehind(x, y);
                snapshot.BehindShades[i] = grid.GetBehindShade(x, y);
                // Bits 2-7 eram a cura que faltava (até a versão 11); hoje vão sempre 0 e são ignorados ao ler.
                snapshot.NutrientRoom[i] = (byte)((grid.IsNutrientRoom(x, y) ? 1 : 0) | (grid.HasNutrient(x, y) ? 2 : 0) |
                                                  (grid.IsRichNutrient(x, y) ? 4 : 0));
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
                    Tool = (byte)ant.Tool, Weapon = (byte)ant.Weapon, Armor = (byte)ant.Armor,
                };
            }
            snapshot.FortifyTargets = fortifyTargets.ToArray();
            snapshot.SchoolCells = schoolCells.ToArray();
            var orders = new List<SchoolOrder>(colony.SchoolOrders);
            snapshot.SchoolOrders = orders.ToArray();
            var students = new List<AntColony.SchoolStudentRecord>();
            colony.ExportSchoolStudents(students);
            snapshot.SchoolStudents = students.ToArray();
            colony.ExportSchoolMemories(students);
            snapshot.SchoolMemories = students.ToArray();
            var furnaces = new List<AntColony.FurnaceRecord>();
            colony.ExportFurnaces(furnaces);
            snapshot.Furnaces = furnaces.ToArray();
            var anvils = new List<AntColony.AnvilRecord>();
            colony.ExportAnvils(anvils);
            snapshot.Anvils = anvils.ToArray();
            var stoves = new List<AntColony.StoveRecord>();
            colony.ExportStoves(stoves);
            snapshot.Stoves = stoves.ToArray();
            colony.Routing.Export(out snapshot.RouteOrder, out snapshot.RouteEnabled);
            if (colony.StickInsect != null)
            {
                snapshot.HasStickInsect = true;
                snapshot.StickInsectX = colony.StickInsect.X;
                snapshot.StickInsectDirection = (sbyte)colony.StickInsect.Direction;
                snapshot.StickInsectHealth = colony.StickInsect.Health;
                snapshot.StickInsectMaxHealth = colony.StickInsect.MaxHealth;
                snapshot.HasStickInsectStrike = true;
                snapshot.StickInsectStrikeCooldown = colony.StickInsect.StrikeCooldown;
                snapshot.StickInsectClawArea = colony.StickInsect.ClawArea;
                snapshot.StickInsectProvoked = colony.StickInsect.Provoked;
                snapshot.StickInsectSieging = colony.StickInsect.Sieging;
                snapshot.StickInsectStrikes = colony.StickInsect.Strikes;
                snapshot.StickInsectHeadS = colony.StickInsect.HeadS;
                snapshot.StickInsectDivePath = colony.StickInsect.DivePath.ToArray();
                var damageCells = new List<int>();
                var damageValues = new List<byte>();
                colony.ExportClawDamage(damageCells, damageValues);
                snapshot.ClawDamageCells = damageCells.ToArray();
                snapshot.ClawDamageValues = damageValues.ToArray();
            }
            StickInsectCorpse corpse = colony.StickCorpse;
            if (corpse != null)
            {
                snapshot.HasStickCorpse = true;
                snapshot.StickCorpseX = corpse.X;
                snapshot.StickCorpseDirection = (sbyte)corpse.Direction;
                snapshot.StickCorpsePieces = corpse.Pieces;
                snapshot.StickCorpsePiecesLeft = corpse.PiecesLeft;
                snapshot.StickCorpseLitter = corpse.Litter;
                snapshot.StickCorpseHeadS = corpse.HeadS;
                snapshot.StickCorpseDivePath = corpse.DivePath.ToArray();
            }
            snapshot.StickInsectClock = colony.SecondsToStickInsect;
            snapshot.StickInsectWarning = colony.StickInsectWarning;
            return snapshot;
        }

        /// <summary>
        /// Escreve o terreno salvo na grade (que já tem o mapa regenerado). Amplia a área ativa até a salva e sobrescreve
        /// todas as células dela, então o que o gerador ainda não tinha criado ali também vem do save.
        /// </summary>
        /// <summary>
        /// Saves de antes da REQ-177 (2026-12-10): a pedra solta e a terra despejada (solta ou batida) acima do solo original,
        /// sem obra, ganham a marca de ruína ao carregar. Só as formigas e as pilhas da entrada as põem ali; a areia antiga fica
        /// de fora (não dá para separar da natural).
        /// </summary>
        static bool IsUnmarkedDump(PixelGrid grid, int x, int y)
        {
            CellMaterial material = grid.Get(x, y);
            return (material == CellMaterial.LooseRock || material == CellMaterial.Spoil || material == CellMaterial.PackedSpoil) &&
                   y > grid.GetSurfaceY(x) && !grid.IsBuilt(x, y);
        }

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
                int lining = Linings.Length == Cells.Length ? Linings[i] : (Marked[i] >> LiningShift) & LiningMask;
                if (lining != 0)
                    grid.SetLining(x, y, (byte)lining);
                if (Wetness[i] != 0)
                    grid.SetWetness(x, y, Wetness[i]);
                // Sobrescreve também a água que o gerador pôs (laguinhos) ou que Set empurrou para cima.
                grid.SetWater(x, y, (Water[i] & 1) != 0);
                if (collectMark && !CellMaterials.IsPlant((CellMaterial)Cells[i]))
                    grid.SetCollectMarked(x, y, true, skipPlacementCheck: true);
                grid.SetRepairMarked(x, y, (Water[i] & RepairBit) != 0);
                grid.SetFortifyTarget(x, y, 0);
                grid.SetFortify(x, y, (byte)((Water[i] >> FortifyShift) & FortifyMask));
                grid.SetRuin(x, y, (Water[i] & RuinBit) != 0 || IsUnmarkedDump(grid, x, y));
                if (QueenRoom.Length != 0)
                    grid.SetQueenRoom(x, y, (QueenRoom[i] & 1) != 0);
                if (NutrientRoom.Length != 0)
                {
                    grid.SetNutrientRoom(x, y, (NutrientRoom[i] & 1) != 0);
                    // Até a versão 11 o nutriente podia estar curando (bits 2-7): volta pronto.
                    if ((NutrientRoom[i] & 2) != 0)
                        grid.PutNutrient(x, y, (NutrientRoom[i] & 4) != 0);
                    else
                        grid.SetNutrient(x, y, false);
                }
                if (NurseryRoom.Length != 0)
                {
                    grid.SetNurseryRoom(x, y, (NurseryRoom[i] & 1) != 0);
                    // Bits 3-4: modo da área (versão 22); na 21 o modo era um só para todas.
                    // Bit 1 da sala da rainha: o bit alto do modo (versão 39).
                    int wasteKind = (NurseryRoom[i] >> 3) & 3 | (QueenRoom.Length != 0 ? (QueenRoom[i] & 2) << 1 : 0);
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
                // A sala da lagarta-amiga (17, removida em 2026-12-16) ou um tipo de versão futura: sem pintura.
                if (!Enum.IsDefined(typeof(StorageKind), savedRoom))
                    savedRoom = StorageKind.None;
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
            int width = Active.width, cells = Active.width * Active.height;
            foreach (int index in SchoolCells)
            {
                if (index >= 0 && index < cells)
                    grid.SetSchoolRoom(Active.xMin + index % width, Active.yMin + index / width, true);
            }
            foreach (int entry in FortifyTargets)
            {
                int index = entry >> 3;
                if (index >= 0 && index < cells)
                    grid.SetFortifyTarget(Active.xMin + index % width, Active.yMin + index / width, (byte)(entry & 7));
            }
            // Bocas do formigueiro: as do save trocam as do gerador (o poço pode ter sido tapado). Save antigo: a colônia
            // refaz pela ligação com o ninho (AntColony.NoteConnectedOpenings, chamado em ApplyTo(colony)).
            for (int x = 0; x < grid.Width; x++)
                grid.SetOpenedByColony(x, false);
            foreach (int x in ColonyOpenings)
                grid.SetOpenedByColony(x, true);
            // Saves de antes da folha solta ao apagar a sala: as folhas que ficaram fora dela voltam a ser recolhidas.
            grid.ReleaseStrayDewLeaves();
        }

        /// <summary>O item salvo, se for um equipamento do tipo; senão nenhum (save corrompido ou de versão futura).</summary>
        static CellMaterial EquipOrEmpty(byte item, EquipKind kind) =>
            Equipment.KindOf((CellMaterial)item) == kind ? (CellMaterial)item : CellMaterial.Empty;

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
                    Tool = EquipOrEmpty(r.Tool, EquipKind.Tool), Weapon = EquipOrEmpty(r.Weapon, EquipKind.Weapon),
                    Armor = EquipOrEmpty(r.Armor, EquipKind.Armor),
                });
            }
            colony.RestoreState(StoredPixels, TotalDelivered, SimulationTime, ants);
            colony.RestoreNutrients(Nutrients, TotalNutrients, HarvestedPixels);
            if (HasQueen)
                colony.RestoreQueen(QueenX, QueenY, QueenFacingX);
            colony.SetQueenPolicy((QueenMode)QueenMode, (AntRole)QueenTarget);
            colony.RestoreCribs(Cribs); // antes da cria: ela volta aos pontos dos berços
            colony.RestoreDesks(Desks);
            colony.RestoreBrood(Brood, LayTimer);
            colony.Tree.Restore(TreeMask);
            colony.RestoreGalleries(GalleryIds, GalleryLevels);
            colony.RestoreRaids(RaidsUnlocked, RaidsSurvived, SecondsToNextRaid);
            if (LegacyDefense)
                colony.RestoreLegacyDefense();
            else
                colony.RestoreDefense(DefenseCounters);
            colony.QueenStance = (QueenStance)QueenStance;
            // Valor desconhecido (save de versão futura ou corrompido): rainha no ninho.
            colony.QueenJob = Enum.IsDefined(typeof(QueenJob), (QueenJob)QueenJob) ? (QueenJob)QueenJob : Colony.QueenJob.Nest;
            colony.Work.Restore(WorkEnabled, WorkLimits);
            colony.Work.RestoreOrder(WorkJobOrder, WorkDepotOrder);
            colony.TreeListMode = TreeListMode;
            colony.RestoreFarm(Aphids, AphidBreedTimer, AphidFed);
            colony.RestoreStalls(Stalls, LegacyStalls);
            colony.RestoreCorpses(Corpses);
            colony.RestoreBeds(HospitalBeds); // antes dos corpos: o corpo deitado volta à cama
            colony.RestoreAntCorpses(AntCorpses);
            colony.RestorePrey(PreyCorpses, PreyPieces);
            colony.RestoreCaterpillar(CaterpillarUnlocked, CaterpillarTimer, Caterpillar);
            colony.RestoreEarthworms(EarthwormTimer, Earthworms);
            colony.RestoreSchool(SchoolOrders, SchoolStudents, SchoolMemories);
            colony.RestoreFurnaces(Furnaces);
            colony.RestoreAnvils(Anvils);
            colony.Routing.Restore(RouteOrder, RouteEnabled);
            colony.Production.Restore(ProductionRecipe, ProductionForgeKind, ProductionForgeMetal, ProductionForgeSand);
            colony.RestoreStoves(Stoves);
            colony.RestoreStickInsect(HasStickInsect, StickInsectX, StickInsectDirection, StickInsectHealth, StickInsectMaxHealth,
                StickInsectProvoked);
            if (HasStickInsect && HasStickInsectStrike)
                colony.RestoreStickInsectStrike(StickInsectStrikeCooldown, StickInsectClawArea, ClawDamageCells, ClawDamageValues);
            if (HasStickInsect)
                colony.RestoreStickInsectSiege(StickInsectSieging, StickInsectStrikes, StickInsectHeadS, StickInsectDivePath);
            // O corpo da versão 45 antes das células das 42 a 44 (que montam um corpo a partir delas).
            colony.RestoreStickCorpse(HasStickCorpse, StickCorpseX, StickCorpseDirection, StickCorpsePieces, StickCorpsePiecesLeft,
                StickCorpseLitter, StickCorpseDivePath, StickCorpseHeadS);
            colony.RestoreStickCarcass(StickCarcassCells);
            colony.RestoreStickInsectClock(StickInsectClock, StickInsectWarning);
            colony.RestoreStickInsectRetreat(HasStickInsect && StickInsectFleeing);
            colony.RestoreQueenDown(QueenDown, QueenSacrificesNeeded, QueenSacrificesLeft);
            colony.RestorePendingDirtSand(PendingDirtSandX, PendingDirtSandY, PendingDirtSandShades);
            if (LegacyOpenings)
                colony.NoteConnectedOpenings();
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
            rain.RestoreStormBag(StormBagDrawn, StormBagStormDrawn);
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
                w.Write(FortifyTargets.Length);
                foreach (int entry in FortifyTargets)
                    w.Write(entry);
                w.Write(SchoolCells.Length);
                foreach (int index in SchoolCells)
                    w.Write(index);
                w.Write(SchoolOrders.Length);
                foreach (SchoolOrder order in SchoolOrders)
                {
                    w.Write((byte)order.From); w.Write((byte)order.To); w.Write(order.Count);
                }
                w.Write(SchoolStudents.Length);
                foreach (AntColony.SchoolStudentRecord student in SchoolStudents)
                {
                    w.Write(student.Ant); w.Write(student.To); w.Write(student.Progress);
                }
                w.Write(SchoolMemories.Length);
                foreach (AntColony.SchoolStudentRecord memory in SchoolMemories)
                {
                    w.Write(memory.Ant); w.Write(memory.To); w.Write(memory.Progress);
                }
                w.Write(Furnaces.Length);
                foreach (AntColony.FurnaceRecord f in Furnaces)
                {
                    w.Write(f.X); w.Write(f.Y); w.Write(f.Side); w.Write(f.Stone); w.Write(f.Sand); w.Write(f.Water);
                    w.Write(f.Fuel); w.Write(f.Ore); w.Write(f.Bar);
                }
                w.Write(Anvils.Length);
                foreach (AntColony.AnvilRecord a in Anvils)
                {
                    w.Write(a.X); w.Write(a.Y); w.Write(a.Side); w.Write(a.Stone); w.Write(a.Water); w.Write(a.Metal);
                    w.Write(a.Bars); w.Write(a.BarMetal); w.Write(a.Making); w.Write(a.Item);
                }
                w.Write(RouteOrder.Length);
                w.Write(RouteOrder);
                w.Write(RouteEnabled.Length);
                foreach (bool enabled in RouteEnabled)
                    w.Write(enabled);
                w.Write(Stoves.Length);
                foreach (AntColony.StoveRecord st in Stoves)
                {
                    w.Write(st.X); w.Write(st.Y); w.Write(st.Stone); w.Write(st.BuildSand); w.Write(st.BuildWater); w.Write(st.Load);
                }
                w.Write(HasStickInsect);
                if (HasStickInsect)
                {
                    w.Write(StickInsectX); w.Write(StickInsectDirection); w.Write(StickInsectHealth); w.Write(StickInsectMaxHealth);
                    w.Write(StickInsectStrikeCooldown); w.Write(StickInsectWindupLeft);
                    w.Write(StickInsectClawArea.x); w.Write(StickInsectClawArea.y);
                    w.Write(StickInsectClawArea.width); w.Write(StickInsectClawArea.height);
                    int damaged = Math.Min(ClawDamageCells.Length, ClawDamageValues.Length);
                    w.Write(damaged);
                    for (int i = 0; i < damaged; i++)
                    {
                        w.Write(ClawDamageCells[i]); w.Write(ClawDamageValues[i]);
                    }
                }
                w.Write(StickCarcassCells.Length);
                foreach (int cell in StickCarcassCells)
                    w.Write(cell);
                if (HasStickInsect)
                    w.Write(StickInsectProvoked);
                w.Write(StickInsectClock);
                w.Write(StickInsectWarning);
                w.Write(HasStickCorpse);
                if (HasStickCorpse)
                {
                    w.Write(StickCorpseX); w.Write(StickCorpseDirection);
                    w.Write(StickCorpsePieces); w.Write(StickCorpsePiecesLeft); w.Write(StickCorpseLitter);
                }
                if (HasStickInsect)
                {
                    w.Write(StickInsectSieging); w.Write(StickInsectStrikes); w.Write(StickInsectHeadS);
                    WritePath(w, StickInsectDivePath);
                }
                if (HasStickCorpse)
                {
                    w.Write(StickCorpseHeadS);
                    WritePath(w, StickCorpseDivePath);
                }
                w.Write(AntCorpses.Length);
                foreach (AntCorpseRecord c in AntCorpses)
                {
                    w.Write(c.X); w.Write(c.Y); w.Write((sbyte)c.FacingX); w.Write(c.Role);
                    w.Write(c.Value); w.Write(c.Eating); w.Write(c.EatTimer);
                }
                foreach (AntCorpseRecord c in AntCorpses)
                {
                    w.Write(c.InBed); w.Write(c.Doses); w.Write(c.Treated);
                }
                w.Write(HospitalBeds.Length);
                foreach (AntColony.HospitalBedRecord b in HospitalBeds)
                {
                    w.Write(b.X); w.Write(b.Y);
                }
                foreach (AntColony.HospitalBedRecord b in HospitalBeds)
                {
                    w.Write(b.Stone); w.Write(b.Sand); w.Write(b.Nutrient);
                }
                w.Write(QueenDown); w.Write(QueenSacrificesNeeded); w.Write(QueenSacrificesLeft);
                if (HasStickInsect)
                    w.Write(StickInsectFleeing);
                w.Write(ProductionRecipe); w.Write(ProductionForgeKind); w.Write(ProductionForgeMetal);
                w.Write(ProductionForgeSand);
                foreach (AntColony.FurnaceRecord f in Furnaces)
                    w.Write(f.BarCount);
                foreach (AntColony.AnvilRecord a in Anvils)
                {
                    w.Write(a.ItemCount); w.Write(a.Crushing);
                }
                foreach (AntRecord a in Ants)
                {
                    w.Write(a.Tool); w.Write(a.Weapon); w.Write(a.Armor);
                }
                w.Write(Linings.Length == Cells.Length ? Linings : new byte[Cells.Length]);
                int pendingSand = Mathf.Min(PendingDirtSandX.Length, Mathf.Min(PendingDirtSandY.Length, PendingDirtSandShades.Length));
                w.Write(pendingSand);
                for (int i = 0; i < pendingSand; i++)
                {
                    w.Write(PendingDirtSandX[i]); w.Write(PendingDirtSandY[i]); w.Write(PendingDirtSandShades[i]);
                }
                w.Write(StormBagDrawn); w.Write(StormBagStormDrawn);
                w.Write(Difficulty);
                w.Write(WorkJobOrder.Length); w.Write(WorkJobOrder);
                w.Write(WorkDepotOrder.Length); w.Write(WorkDepotOrder);
                w.Write(Cribs.Length);
                foreach (AntColony.CribRecord c in Cribs)
                {
                    w.Write(c.X); w.Write(c.Y); w.Write(c.Leaf); w.Write(c.Soil);
                }
                w.Write(Desks.Length);
                foreach (AntColony.DeskRecord d in Desks)
                {
                    w.Write(d.X); w.Write(d.Y); w.Write(d.Stone); w.Write(d.Litter);
                }
                w.Write(Stalls.Length);
                foreach (AntColony.StallRecord b in Stalls)
                {
                    w.Write(b.X); w.Write(b.Y); w.Write(b.Sand); w.Write(b.Water);
                }
                w.Write(TreeListMode);
                w.Write(ColonyOpenings.Length);
                foreach (int x in ColonyOpenings)
                    w.Write(x);
                w.Write(DefenseCounters.Length);
                foreach (int n in DefenseCounters)
                    w.Write(n);
                w.Write(PreyCorpses.Length);
                foreach (PreyCorpseRecord c in PreyCorpses)
                {
                    int[] cells = c.Cells ?? Array.Empty<int>();
                    w.Write(c.Kind); w.Write(c.Value); w.Write(cells.Length);
                    foreach (int v in cells)
                        w.Write(v);
                }
                w.Write(PreyPieces.Length);
                foreach (PreyPieceRecord p in PreyPieces)
                {
                    w.Write(p.Kind); w.Write(p.Value); w.Write(p.X); w.Write(p.Y); w.Write(p.Eating); w.Write(p.EatTimer);
                }
                w.Write(CaterpillarUnlocked);
                w.Write(CaterpillarTimer);
                w.Write(Caterpillar.Present);
                w.Write(Caterpillar.HeadX); w.Write(Caterpillar.Direction); w.Write(Caterpillar.Health);
                w.Write(Caterpillar.MaxHealth); w.Write(Caterpillar.Eaten); w.Write(Caterpillar.Leaving);
                foreach (PreyCorpseRecord c in PreyCorpses)
                {
                    w.Write(c.Facing);
                    WriteInts(w, c.Blocks ?? Array.Empty<int>());
                }
                foreach (PreyPieceRecord p in PreyPieces)
                {
                    WriteInts(w, p.Pose ?? Array.Empty<int>());
                    w.Write(p.Facing); w.Write(p.BlockX); w.Write(p.BlockY);
                }
                w.Write(Earthworms != null ? Earthworms.Length : -1);
                if (Earthworms != null)
                {
                    foreach (EarthwormRecord e in Earthworms)
                    {
                        float[] trail = e.Trail ?? Array.Empty<float>();
                        w.Write(e.State); w.Write(e.Health); w.Write(e.MaxHealth); w.Write(e.FleeTimer); w.Write(e.HeadLeads);
                        w.Write(trail.Length);
                        foreach (float v in trail)
                            w.Write(v);
                    }
                }
                w.Write(EarthwormTimer);
                if (Earthworms != null)
                {
                    foreach (EarthwormRecord e in Earthworms)
                    {
                        w.Write(e.Direction); w.Write(e.BaseRow); w.Write(e.StartX); w.Write(e.EndX);
                    }
                }
            }
        }

        static void WriteInts(BinaryWriter w, int[] values)
        {
            w.Write(values.Length);
            foreach (int v in values)
                w.Write(v);
        }

        static int[] ReadPreyCells(BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count < 0 || count > 4096)
                throw new InvalidDataException("O save tem um corpo de presa inválido.");
            var values = new int[count];
            for (int i = 0; i < count; i++)
                values[i] = r.ReadInt32();
            return values;
        }

        static void WritePath(BinaryWriter w, Vector2[] path)
        {
            w.Write(path.Length);
            foreach (Vector2 p in path)
            {
                w.Write(p.x); w.Write(p.y);
            }
        }

        static Vector2[] ReadPath(BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count < 0 || count > 1 << 16)
                throw new InvalidDataException("O save tem um caminho do bicho-pau inválido.");
            var path = new Vector2[count];
            for (int i = 0; i < count; i++)
                path[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
            return path;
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
                        PlantSpacing = version >= 62,
                        PlantRootOnLowestBase = version >= 63,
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
                    // Até a versão 11 os bits 2-7 eram a cura do nutriente; o bit 2 só é o nutriente melhor desde a 38.
                    if (version < 38)
                        for (int i = 0; i < s.NutrientRoom.Length; i++)
                            s.NutrientRoom[i] &= 3;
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
                        // Limite de sanidade contra arquivo corrompido, folgado sobre o catálogo (589 nós em 2026-12-11): o
                        // Aprendiz salva todas as câmaras e galerias compradas, e o antigo 256 recusava esse save.
                        if (galleries < 0 || galleries > MaxSavedGalleries)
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
                    if (version >= 32)
                    {
                        int targets = r.ReadInt32();
                        if (targets < 0 || targets > count)
                            throw new InvalidDataException("O save tem uma contagem de marcas de fortificação inválida.");
                        s.FortifyTargets = new int[targets];
                        for (int i = 0; i < targets; i++)
                            s.FortifyTargets[i] = r.ReadInt32();
                    }
                    else
                    {
                        // Até a 31 a marca não guardava o material: volta como terra batida, e some na parede já fortificada
                        // (o pedido dela já foi atendido).
                        var targets = new List<int>();
                        for (int i = 0; i < s.Water.Length; i++)
                            if ((s.Water[i] & FortifyMarkBit) != 0 && ((s.Water[i] >> FortifyShift) & FortifyMask) == 0)
                                targets.Add(i * 8 + Fortification.Earth);
                        s.FortifyTargets = targets.ToArray();
                    }
                    if (version >= 33)
                    {
                        int schoolCells = r.ReadInt32();
                        if (schoolCells < 0 || schoolCells > count)
                            throw new InvalidDataException("O save tem uma contagem de células da Escola inválida.");
                        s.SchoolCells = new int[schoolCells];
                        for (int i = 0; i < schoolCells; i++)
                            s.SchoolCells[i] = r.ReadInt32();
                        int orders = r.ReadInt32();
                        if (orders < 0 || orders > 1000)
                            throw new InvalidDataException("O save tem uma contagem de pedidos da Escola inválida.");
                        s.SchoolOrders = new SchoolOrder[orders];
                        for (int i = 0; i < orders; i++)
                            s.SchoolOrders[i] = new SchoolOrder { From = (AntRole)r.ReadByte(), To = (AntRole)r.ReadByte(), Count = r.ReadInt32() };
                        int students = r.ReadInt32();
                        if (students < 0 || students > s.Ants.Length)
                            throw new InvalidDataException("O save tem uma contagem de alunas da Escola inválida.");
                        s.SchoolStudents = new AntColony.SchoolStudentRecord[students];
                        for (int i = 0; i < students; i++)
                            s.SchoolStudents[i] = new AntColony.SchoolStudentRecord { Ant = r.ReadInt32(), To = r.ReadByte(), Progress = r.ReadSingle() };
                    }
                    if (version >= 34)
                    {
                        int memories = r.ReadInt32();
                        if (memories < 0 || memories > s.Ants.Length)
                            throw new InvalidDataException("O save tem uma contagem de memórias da Escola inválida.");
                        s.SchoolMemories = new AntColony.SchoolStudentRecord[memories];
                        for (int i = 0; i < memories; i++)
                            s.SchoolMemories[i] = new AntColony.SchoolStudentRecord { Ant = r.ReadInt32(), To = r.ReadByte(), Progress = r.ReadSingle() };
                    }
                    if (version >= 35)
                    {
                        int furnaces = r.ReadInt32();
                        if (furnaces < 0 || furnaces > count)
                            throw new InvalidDataException("O save tem uma contagem de fornos inválida.");
                        s.Furnaces = new AntColony.FurnaceRecord[furnaces];
                        for (int i = 0; i < furnaces; i++)
                            s.Furnaces[i] = new AntColony.FurnaceRecord
                            {
                                X = r.ReadInt32(), Y = r.ReadInt32(), Side = r.ReadByte(), Stone = r.ReadByte(), Sand = r.ReadByte(),
                                Water = r.ReadByte(), Fuel = r.ReadBoolean(), Ore = r.ReadByte(), Bar = r.ReadByte(),
                            };
                    }
                    if (version >= 36)
                    {
                        int anvils = r.ReadInt32();
                        if (anvils < 0 || anvils > count)
                            throw new InvalidDataException("O save tem uma contagem de bigornas inválida.");
                        s.Anvils = new AntColony.AnvilRecord[anvils];
                        for (int i = 0; i < anvils; i++)
                            s.Anvils[i] = new AntColony.AnvilRecord
                            {
                                X = r.ReadInt32(), Y = r.ReadInt32(), Side = r.ReadByte(), Stone = r.ReadByte(), Water = r.ReadByte(),
                                Metal = r.ReadByte(), Bars = r.ReadByte(), BarMetal = r.ReadByte(), Making = r.ReadByte(),
                                Item = r.ReadByte(),
                            };
                    }
                    if (version >= 37)
                    {
                        int routes = r.ReadInt32();
                        if (routes < 0 || routes > 255)
                            throw new InvalidDataException("O save tem uma contagem de destinos de recursos inválida.");
                        s.RouteOrder = r.ReadBytes(routes);
                        int flags = r.ReadInt32();
                        if (flags < 0 || flags > 255)
                            throw new InvalidDataException("O save tem uma contagem de destinos ligados inválida.");
                        s.RouteEnabled = new bool[flags];
                        for (int i = 0; i < flags; i++)
                            s.RouteEnabled[i] = r.ReadBoolean();
                    }
                    if (version >= 38)
                    {
                        int stoves = r.ReadInt32();
                        if (stoves < 0 || stoves > count)
                            throw new InvalidDataException("O save tem uma contagem de estações da cozinha inválida.");
                        s.Stoves = new AntColony.StoveRecord[stoves];
                        for (int i = 0; i < stoves; i++)
                            s.Stoves[i] = new AntColony.StoveRecord
                            {
                                X = r.ReadInt32(), Y = r.ReadInt32(), Stone = r.ReadByte(), BuildSand = r.ReadByte(),
                                BuildWater = r.ReadByte(), Load = r.ReadByte(),
                            };
                    }
                    if (version >= 40)
                    {
                        s.HasStickInsect = r.ReadBoolean();
                        if (s.HasStickInsect)
                        {
                            s.StickInsectX = r.ReadSingle();
                            s.StickInsectDirection = r.ReadSByte();
                            s.StickInsectHealth = r.ReadSingle();
                            s.StickInsectMaxHealth = r.ReadSingle();
                            if (version >= 41)
                            {
                                s.HasStickInsectStrike = true;
                                s.StickInsectStrikeCooldown = r.ReadSingle();
                                s.StickInsectWindupLeft = r.ReadSingle();
                                s.StickInsectClawArea = new RectInt(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                                int damaged = r.ReadInt32();
                                if (damaged < 0)
                                    throw new InvalidDataException("O save tem uma contagem de paredes golpeadas pelo bicho-pau inválida.");
                                s.ClawDamageCells = new int[damaged];
                                s.ClawDamageValues = new byte[damaged];
                                for (int i = 0; i < damaged; i++)
                                {
                                    s.ClawDamageCells[i] = r.ReadInt32();
                                    s.ClawDamageValues[i] = r.ReadByte();
                                }
                            }
                        }
                    }
                    if (version >= 42)
                    {
                        int carcass = r.ReadInt32();
                        if (carcass < 0 || carcass > count)
                            throw new InvalidDataException("O save tem uma contagem de células do corpo do bicho-pau inválida.");
                        s.StickCarcassCells = new int[carcass];
                        for (int i = 0; i < carcass; i++)
                            s.StickCarcassCells[i] = r.ReadInt32();
                    }
                    if (version >= 43 && s.HasStickInsect)
                        s.StickInsectProvoked = r.ReadBoolean();
                    if (version >= 44)
                    {
                        s.StickInsectClock = r.ReadSingle();
                        s.StickInsectWarning = r.ReadBoolean();
                    }
                    if (version >= 45)
                    {
                        s.HasStickCorpse = r.ReadBoolean();
                        if (s.HasStickCorpse)
                        {
                            s.StickCorpseX = r.ReadSingle();
                            s.StickCorpseDirection = r.ReadSByte();
                            s.StickCorpsePieces = r.ReadInt32();
                            s.StickCorpsePiecesLeft = r.ReadInt32();
                            s.StickCorpseLitter = r.ReadInt32();
                        }
                    }
                    if (version >= 46)
                    {
                        if (s.HasStickInsect)
                        {
                            s.StickInsectSieging = r.ReadBoolean();
                            s.StickInsectStrikes = r.ReadInt32();
                            s.StickInsectHeadS = r.ReadSingle();
                            s.StickInsectDivePath = ReadPath(r);
                        }
                        if (s.HasStickCorpse)
                        {
                            s.StickCorpseHeadS = r.ReadSingle();
                            s.StickCorpseDivePath = ReadPath(r);
                        }
                    }
                    if (version >= 47)
                    {
                        int antCorpses = r.ReadInt32();
                        if (antCorpses < 0 || antCorpses > 100000)
                            throw new InvalidDataException("O save tem uma contagem de corpos de formiga inválida.");
                        s.AntCorpses = new AntCorpseRecord[antCorpses];
                        for (int i = 0; i < antCorpses; i++)
                        {
                            s.AntCorpses[i] = new AntCorpseRecord
                            {
                                X = r.ReadInt32(), Y = r.ReadInt32(), FacingX = r.ReadSByte(), Role = r.ReadByte(),
                                Value = r.ReadInt32(), Eating = r.ReadBoolean(), EatTimer = r.ReadSingle(),
                            };
                        }
                    }
                    if (version >= 48)
                    {
                        for (int i = 0; i < s.AntCorpses.Length; i++)
                        {
                            s.AntCorpses[i].InBed = r.ReadBoolean();
                            s.AntCorpses[i].Doses = r.ReadByte();
                            s.AntCorpses[i].Treated = r.ReadSingle();
                        }
                        int beds = r.ReadInt32();
                        if (beds < 0 || beds > 100000)
                            throw new InvalidDataException("O save tem uma contagem de camas inválida.");
                        s.HospitalBeds = new AntColony.HospitalBedRecord[beds];
                        for (int i = 0; i < beds; i++)
                        {
                            int x = r.ReadInt32(), y = r.ReadInt32();
                            s.HospitalBeds[i] = AntColony.HospitalBedRecord.Built(x, y); // 48: sem obra, a cama já era pronta
                        }
                        if (version >= 49)
                        {
                            for (int i = 0; i < beds; i++)
                            {
                                s.HospitalBeds[i].Stone = r.ReadByte();
                                s.HospitalBeds[i].Sand = r.ReadByte();
                                s.HospitalBeds[i].Nutrient = r.ReadByte();
                            }
                        }
                    }
                    if (version >= 50)
                    {
                        s.QueenDown = r.ReadBoolean();
                        s.QueenSacrificesNeeded = r.ReadInt32();
                        s.QueenSacrificesLeft = r.ReadInt32();
                        if (s.HasStickInsect)
                            s.StickInsectFleeing = r.ReadBoolean();
                    }
                    if (version >= 51)
                    {
                        s.ProductionRecipe = r.ReadByte();
                        s.ProductionForgeKind = r.ReadByte();
                        s.ProductionForgeMetal = r.ReadByte();
                    }
                    if (version >= 52)
                    {
                        s.ProductionForgeSand = r.ReadBoolean();
                        for (int i = 0; i < s.Furnaces.Length; i++)
                            s.Furnaces[i].BarCount = r.ReadByte();
                        for (int i = 0; i < s.Anvils.Length; i++)
                        {
                            s.Anvils[i].ItemCount = r.ReadByte();
                            s.Anvils[i].Crushing = r.ReadBoolean();
                        }
                    }
                    if (version >= 53)
                    {
                        for (int i = 0; i < s.Ants.Length; i++)
                        {
                            s.Ants[i].Tool = r.ReadByte();
                            s.Ants[i].Weapon = r.ReadByte();
                            s.Ants[i].Armor = r.ReadByte();
                        }
                        s.Linings = ReadBlock(r, s.Cells.Length);
                    }
                    if (version >= 54)
                    {
                        int pendingSand = r.ReadInt32();
                        if (pendingSand < 0 || pendingSand > s.Cells.Length)
                            throw new InvalidDataException("O save tem areias ocultas inválidas.");
                        s.PendingDirtSandX = new int[pendingSand];
                        s.PendingDirtSandY = new int[pendingSand];
                        s.PendingDirtSandShades = new byte[pendingSand];
                        for (int i = 0; i < pendingSand; i++)
                        {
                            s.PendingDirtSandX[i] = r.ReadInt32();
                            s.PendingDirtSandY[i] = r.ReadInt32();
                            s.PendingDirtSandShades[i] = r.ReadByte();
                        }
                    }
                    if (version >= 55)
                    {
                        s.StormBagDrawn = r.ReadInt32();
                        s.StormBagStormDrawn = r.ReadBoolean();
                    }
                    if (version >= 56)
                    {
                        s.Difficulty = r.ReadByte();
                        if (s.Difficulty > (byte)Menu.GameDifficultyScales.Last)
                            throw new InvalidDataException("O save tem uma dificuldade inválida.");
                    }
                    if (version >= 57)
                    {
                        s.WorkJobOrder = ReadOrder(r);
                        s.WorkDepotOrder = ReadOrder(r);
                    }
                    if (version >= 58)
                    {
                        int cribs = r.ReadInt32();
                        if (cribs < 0 || cribs > 100000)
                            throw new InvalidDataException("O save tem uma contagem de berços inválida.");
                        s.Cribs = new AntColony.CribRecord[cribs];
                        for (int i = 0; i < cribs; i++)
                            s.Cribs[i] = new AntColony.CribRecord
                            {
                                X = r.ReadInt32(), Y = r.ReadInt32(), Leaf = r.ReadByte(), Soil = r.ReadByte(),
                            };
                    }
                    if (version >= 59)
                    {
                        int desks = r.ReadInt32();
                        if (desks < 0 || desks > 100000)
                            throw new InvalidDataException("O save tem uma contagem de carteiras inválida.");
                        s.Desks = new AntColony.DeskRecord[desks];
                        for (int i = 0; i < desks; i++)
                            s.Desks[i] = new AntColony.DeskRecord
                            {
                                X = r.ReadInt32(), Y = r.ReadInt32(), Stone = r.ReadByte(), Litter = r.ReadByte(),
                            };
                    }
                    if (version >= 60)
                    {
                        int stalls = r.ReadInt32();
                        if (stalls < 0 || stalls > 100000)
                            throw new InvalidDataException("O save tem uma contagem de baias inválida.");
                        s.Stalls = new AntColony.StallRecord[stalls];
                        for (int i = 0; i < stalls; i++)
                            s.Stalls[i] = new AntColony.StallRecord
                            {
                                X = r.ReadInt32(), Y = r.ReadInt32(), Sand = r.ReadByte(), Water = r.ReadByte(),
                            };
                    }
                    else
                    {
                        s.LegacyStalls = true;
                    }
                    if (version >= 61)
                        s.TreeListMode = r.ReadBoolean();
                    if (version >= 64)
                    {
                        int openings = r.ReadInt32();
                        if (openings < 0 || openings > s.GridWidth)
                            throw new InvalidDataException("O save tem uma contagem de bocas do formigueiro inválida.");
                        s.ColonyOpenings = new int[openings];
                        for (int i = 0; i < openings; i++)
                            s.ColonyOpenings[i] = r.ReadInt32();
                    }
                    else
                    {
                        s.LegacyOpenings = true;
                    }
                    if (version >= 65)
                    {
                        int counters = r.ReadInt32();
                        if (counters < 0 || counters > 64)
                            throw new InvalidDataException("O save tem uma contagem de números da defesa inválida.");
                        s.DefenseCounters = new int[counters];
                        for (int i = 0; i < counters; i++)
                            s.DefenseCounters[i] = r.ReadInt32();
                    }
                    else
                    {
                        s.LegacyDefense = true;
                    }
                    if (version >= 66)
                    {
                        int preyCorpses = r.ReadInt32();
                        if (preyCorpses < 0 || preyCorpses > 4096)
                            throw new InvalidDataException("O save tem uma contagem de corpos de presa inválida.");
                        s.PreyCorpses = new PreyCorpseRecord[preyCorpses];
                        for (int i = 0; i < preyCorpses; i++)
                        {
                            byte kind = r.ReadByte();
                            int value = r.ReadInt32();
                            int cells = r.ReadInt32();
                            if (cells < 0 || cells > 4096)
                                throw new InvalidDataException("O save tem um corpo de presa inválido.");
                            var values = new int[cells];
                            for (int c = 0; c < cells; c++)
                                values[c] = r.ReadInt32();
                            s.PreyCorpses[i] = new PreyCorpseRecord { Kind = kind, Value = value, Cells = values };
                        }
                        int preyPieces = r.ReadInt32();
                        if (preyPieces < 0 || preyPieces > 4096)
                            throw new InvalidDataException("O save tem uma contagem de pedaços de presa inválida.");
                        s.PreyPieces = new PreyPieceRecord[preyPieces];
                        for (int i = 0; i < preyPieces; i++)
                        {
                            s.PreyPieces[i] = new PreyPieceRecord
                            {
                                Kind = r.ReadByte(), Value = r.ReadInt32(), X = r.ReadInt32(), Y = r.ReadInt32(),
                                Eating = r.ReadBoolean(), EatTimer = r.ReadSingle(),
                            };
                        }
                    }
                    if (version >= 67)
                    {
                        s.CaterpillarUnlocked = r.ReadBoolean();
                        s.CaterpillarTimer = r.ReadSingle();
                        s.Caterpillar = new CaterpillarRecord
                        {
                            Present = r.ReadBoolean(), HeadX = r.ReadSingle(), Direction = r.ReadInt32(), Health = r.ReadSingle(),
                            MaxHealth = r.ReadSingle(), Eaten = r.ReadInt32(), Leaving = r.ReadBoolean(),
                        };
                    }
                    if (version >= 68)
                    {
                        for (int i = 0; i < s.PreyCorpses.Length; i++)
                        {
                            s.PreyCorpses[i].Facing = r.ReadInt32();
                            s.PreyCorpses[i].Blocks = ReadPreyCells(r);
                        }
                        for (int i = 0; i < s.PreyPieces.Length; i++)
                        {
                            int[] pose = ReadPreyCells(r);
                            s.PreyPieces[i].Pose = pose.Length > 0 ? pose : null;
                            s.PreyPieces[i].Facing = r.ReadInt32();
                            s.PreyPieces[i].BlockX = r.ReadInt32();
                            s.PreyPieces[i].BlockY = r.ReadInt32();
                        }
                    }
                    if (version >= 69)
                    {
                        int worms = r.ReadInt32();
                        if (worms < -1 || worms > 4096)
                            throw new InvalidDataException("O save tem uma contagem de minhocas inválida.");
                        if (worms >= 0)
                        {
                            s.Earthworms = new EarthwormRecord[worms];
                            for (int i = 0; i < worms; i++)
                            {
                                var e = new EarthwormRecord
                                {
                                    State = r.ReadByte(), Health = r.ReadSingle(), MaxHealth = r.ReadSingle(),
                                    FleeTimer = r.ReadSingle(), HeadLeads = r.ReadBoolean(),
                                };
                                int length = r.ReadInt32();
                                if (length < 0 || length > 4096)
                                    throw new InvalidDataException("O save tem uma minhoca inválida.");
                                e.Trail = new float[length];
                                for (int k = 0; k < length; k++)
                                    e.Trail[k] = r.ReadSingle();
                                s.Earthworms[i] = e;
                            }
                        }
                    }
                    if (version >= 70)
                    {
                        s.EarthwormTimer = r.ReadSingle();
                        if (s.Earthworms != null)
                        {
                            for (int i = 0; i < s.Earthworms.Length; i++)
                            {
                                s.Earthworms[i].Direction = r.ReadInt32();
                                s.Earthworms[i].BaseRow = r.ReadInt32();
                                s.Earthworms[i].StartX = r.ReadSingle();
                                s.Earthworms[i].EndX = r.ReadSingle();
                            }
                        }
                    }
                    if (version == 71)
                    {
                        // Lagarta-amiga (removida em 2026-12-16): o relógio, cada lagarta e a marca de gota de cada pedaço,
                        // lidos só para chegar ao fim do arquivo.
                        r.ReadSingle();
                        int friends = r.ReadInt32();
                        if (friends < 0 || friends > 4096)
                            throw new InvalidDataException("O save tem uma contagem de lagartas-amigas inválida.");
                        // Estado (1 byte), 11 valores de 4 bytes e o "já buscada" (1 byte).
                        for (int i = 0; i < friends; i++)
                            r.ReadBytes(1 + 4 * 4 + 1 + 4 * 8);
                        for (int i = 0; i < s.PreyPieces.Length; i++)
                            r.ReadBoolean();
                    }

                    return s;
                }
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("O save está incompleto.", e);
            }
        }

        /// <summary>Uma prioridade do painel da colônia (versão 57): contagem e um byte por seção.</summary>
        static byte[] ReadOrder(BinaryReader r)
        {
            int n = r.ReadInt32();
            if (n < 0 || n > 64)
                throw new InvalidDataException("O save tem uma prioridade de trabalho inválida.");
            return r.ReadBytes(n);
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
