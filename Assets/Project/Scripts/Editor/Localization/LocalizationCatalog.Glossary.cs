using System.Collections.Generic;

namespace Fabula.Incrementant.EditorTools.Localization
{
    /// <summary>
    /// Parcial do catálogo: textos do glossário (ordem e ids em <c>GlossaryContent</c>). Cada entrada tem título e texto; o texto
    /// cabe em umas 49 letras por linha na coluna da direita e rola se passar da altura.
    /// </summary>
    public static partial class LocalizationCatalog
    {
        static void AddGlossary(List<Entry> l)
        {
            Add(l, "glossary.title", "GLOSSÁRIO", "GLOSSARY");
            Add(l, "tip.glossary", "Glossário", "Glossary");

            Add(l, "glossary.cat.basics", "O básico", "Basics");
            Add(l, "glossary.cat.resources", "Mundo", "World");
            Add(l, "glossary.cat.tools", "Ferramentas", "Tools");
            Add(l, "glossary.cat.rooms", "Ambientes", "Rooms");
            Add(l, "glossary.cat.ants", "Formigas", "Ants");
            Add(l, "glossary.cat.queenmenu", "Menu da rainha", "Queen menu");
            Add(l, "glossary.cat.evolution", "Evolução", "Evolution");
            Add(l, "glossary.cat.threats", "Ameaças", "Threats");
            Add(l, "glossary.cat.interface", "Interface", "Interface");

            // --- o básico
            AddGlossaryEntry(l, "goal", "Como se joga", "How to play",
                   "Você não controla cada formiga. Você marca onde cavar e construir, pinta para que serve cada sala e decide que formigas a rainha cria; as formigas escolhem o trabalho sozinhas. A colônia cresce com nutrientes e com o espaço escavado.",
                   "You don't control each ant. You mark where to dig and build, paint what each room is for and decide which ants the queen raises; the ants pick their work on their own. The colony grows with nutrients and dug space.");
            AddGlossaryEntry(l, "camera", "Câmera", "Camera",
                   "WASD, as setas ou arrastar com o botão do meio do mouse movem a vista. A rolagem do mouse (ou Q e E) aproxima e afasta. O formigueiro é a terra embaixo; a superfície fica em cima.",
                   "WASD, the arrow keys or dragging with the middle mouse button move the view. The mouse wheel (or Q and E) zooms in and out. The anthill is the soil below; the surface is on top.");
            AddGlossaryEntry(l, "pause", "Pausa", "Pause",
                   "O botão de pausa, no canto inferior esquerdo, ou a tecla P congelam o jogo. Pausado, você ainda pode marcar e pintar; as formigas começam quando o jogo voltar. O menu do ESC e o glossário também pausam enquanto estão abertos.",
                   "The pause button, in the bottom left corner, or the P key freeze the game. While paused you can still mark and paint; the ants start when the game resumes. The ESC menu and the glossary also pause while they are open.");
            AddGlossaryEntry(l, "save", "Salvar e carregar", "Save and load",
                   "O menu do ESC tem Salvar partida e Carregar partida. Atalhos: F5 salva e F9 carrega o último save. Continuar, no menu principal, abre a partida salva.",
                   "The ESC menu has Save game and Load game. Shortcuts: F5 saves and F9 loads the last save. Continue, in the main menu, opens the saved game.");
            AddGlossaryEntry(l, "gameover", "Fim de partida", "Game over",
                   "Se os cupins matarem a rainha, a partida acaba. Na tela de fim de jogo dá para carregar o último save (F9) ou começar um mapa novo (R).",
                   "If the termites kill the queen, the game is over. The game over screen lets you load the last save (F9) or start a new map (R).");

            // --- recursos e mundo
            AddGlossaryEntry(l, "nutrients", "Nutrientes (N)", "Nutrients (N)",
                   "A moeda da colônia. Saem das folhas na área Folhas em nutrientes e dos canteiros da sala de nutrientes; a cozinha faz o nutriente melhor, que vale 5. A rainha come nutrientes para pôr cada ovo (e guarda uma reserva antes) e você os gasta em Evolução.",
                   "The colony's currency. They come from leaves in the Leaves to nutrients area and from the beds in the nutrient room; the kitchen makes the better nutrient, worth 5. The queen eats nutrients to lay each egg (keeping a reserve first) and you spend them in Evolution.");
            AddGlossaryEntry(l, "slots", "Vagas", "Slots",
                   "Vagas de adulta vêm da área escavada do formigueiro: cavar mais abre espaço para mais formigas. Vagas de cria vêm das células livres do berçário. Sem vaga, a rainha não põe ovos.",
                   "Adult slots come from the dug area of the anthill: digging more makes room for more ants. Brood slots come from the free cells of the nursery. Without a free slot, the queen lays no eggs.");
            AddGlossaryEntry(l, "soil", "Terra, areia e pedra", "Soil, sand and stone",
                   "A terra cavada vira obra, canteiro e orvalho, ou é despejada fora. A areia solta escorre e cai; cavada, vai para o depósito de areia e alimenta os pulgões. A pedra demora mais para cavar.",
                   "Dug soil becomes building work, beds and dew, or is dumped outside. Loose sand slides and falls; once dug it goes to the sand storage and feeds the aphids. Stone takes longer to dig.");
            AddGlossaryEntry(l, "water", "Água", "Water",
                   "Fica em laguinhos, escorre e vem da chuva. As formigas levam água aos canteiros. A sala de orvalho e os pulgões também dão água. A água amolece a terra e uma formiga presa nela pode se afogar.",
                   "It sits in ponds, flows and comes from the rain. Ants carry water to the beds. The dew room and the aphids also give water. Water erodes the soil, and an ant trapped in it can drown.");
            AddGlossaryEntry(l, "rain", "Chuva", "Rain",
                   "A chuva leve dissolve a terra despejada; a forte compacta o que está solto. As duas trazem água para o mapa. Um ataque de cupins espera a chuva passar.",
                   "Light rain dissolves dumped soil; heavy rain packs what is loose. Both bring water to the map. A termite attack waits for the rain to stop.");
            AddGlossaryEntry(l, "plants", "Plantas e folhas", "Plants and leaves",
                   "As plantas da superfície crescem sozinhas. Operárias e cortadeiras cortam pedaços e os levam aos canteiros, à sala de orvalho ou ao depósito de alimentos. Folhas também saem dos resíduos e dos pulgões.",
                   "Surface plants grow on their own. Workers and cutters cut pieces and take them to the beds, the dew room or the food storage. Leaves also come from the waste area and the aphids.");
            AddGlossaryEntry(l, "light", "Luz", "Light",
                   "A luz vem de fora: a superfície é clara e o formigueiro fica na penumbra. Cogumelos luminosos plantados nos túneis iluminam em volta.",
                   "Light comes from outside: the surface is bright and the anthill stays dim. Glowing mushrooms planted in the tunnels light up the area around them.");
            AddGlossaryEntry(l, "rubble", "Entulho", "Rubble",
                   "O que sobra de canteiros, salas e paredes que os cupins destroem. Marque o entulho com Cavar para as formigas o recolherem; com área de resíduos, ele vai para lá.",
                   "What is left of beds, rooms and walls the termites destroy. Mark the rubble with Dig so the ants clear it; with a waste area, it goes there.");

            // --- ferramentas
            AddGlossaryEntry(l, "dig", "Cavar", "Dig",
                   "Menu Ferramentas. Marque a terra que as formigas devem tirar. Botão esquerdo marca, direito desmarca. Escavadoras cavam na metade do tempo, mas outras formigas também cavam.",
                   "Tools menu. Mark the soil the ants must remove. Left button marks, right button unmarks. Diggers dig in half the time, but other ants dig too.");
            AddGlossaryEntry(l, "build", "Construir", "Build",
                   "Menu Ferramentas. Marque células vazias para as formigas preencherem com terra, até acima do solo. Botão direito desmarca.",
                   "Tools menu. Mark empty cells for the ants to fill with soil, even above the ground. Right button unmarks.");
            AddGlossaryEntry(l, "collect", "Coletar", "Collect",
                   "Menu Ferramentas. Marque folhas, a grama do chão, a serapilheira e a água da superfície, fora dos depósitos, para as formigas buscarem. Sem a marca, elas não coletam nada lá fora. Terra e pedra ficam para o Cavar. A grama colhida volta a crescer.",
                   "Tools menu. Mark leaves, the ground grass, leaf litter and water on the surface, outside the storages, for the ants to fetch. Without the mark, they collect nothing outside. Soil and stone are left to Dig. Harvested grass grows back.");
            AddGlossaryEntry(l, "repair", "Reparar", "Repair",
                   "Menu Ferramentas. Pinte a área das construções que quer manter. Bloco rachado ali (golpe largado no meio ou a água de uma poça encostada numa obra da superfície) recebe um grão de areia de uma formiga e volta inteiro. A areia vem do depósito de areia, solta ou recém-cavada. A marca fica no lugar.",
                   "Tools menu. Paint over the buildings you want to keep. A cracked block there (a hit left halfway or water from a puddle touching a surface building) gets a grain of sand from an ant and is whole again. The sand comes from the sand storage, loose or freshly dug. The mark stays in place.");
            AddGlossaryEntry(l, "fortify", "Fortificar", "Fortify",
                   "Botão FORTIFICAR, no menu Ferramenta. Pinte as paredes de terra do formigueiro que a chuva não pode derrubar; as formigas encaixam nelas o material escolhido: terra batida, pedra ou placas de cobre, ferro e ouro, cada etapa liberada na Evolução. A terra batida faz a água demorar o triplo para amolecer a parede; pedra e metal não amolecem mais. Pintar sobre uma parede com outro material troca o material, melhor ou pior, e o anterior volta solto. Feito o serviço, a marca some. O material vem guardado, solto ou recém-cavado. Cavar a parede devolve o material.",
                   "FORTIFY button, in the Tools menu. Paint the anthill's soil walls the rain must not bring down; ants pack the chosen material into them: packed soil, stone or copper, iron and gold plates, each stage unlocked in Evolution. Packed soil makes water take three times as long to soften the wall; stone and metal no longer soften. Painting over a wall with another material swaps it, better or worse, and the old one comes back loose. Once the job is done, the mark disappears. The material comes from storage, loose on the ground or freshly dug. Digging the wall gives the material back.");
            AddGlossaryEntry(l, "glowbrush", "Cogumelo luminoso", "Glowing mushroom",
                   "Menu Ferramentas. Clique numa célula do túnel encostada na terra: uma formiga leva até lá um cogumelo dos pulgões e o planta, e ele ilumina os túneis em volta. Para tirar um cogumelo, cave-o.",
                   "Tools menu. Click a tunnel cell next to the soil: an ant brings a mushroom from the aphids and plants it, and it lights the tunnels around it. To remove a mushroom, dig it.");
            AddGlossaryEntry(l, "finger", "Dedo", "Finger",
                   "Menu Ferramentas. Clique num cupim para feri-lo; não funciona com o jogo pausado. Clicar na rainha força um ovo. Clicar num bloco de terra, areia ou minério encostado no formigueiro o quebra na hora: o bloco fica solto e as formigas só precisam levá-lo. Pedra, obras, reboco e canteiros não quebram. Com o pincel do Dedo, segurar e arrastar quebra os blocos sob o pincel, e Ctrl+rolagem do mouse muda o tamanho; o Dedo livre quebra tudo, menos a rocha-mãe.",
                   "Tools menu. Click a termite to hurt it; it does not work while the game is paused. Clicking the queen forces an egg. Clicking a soil, sand or ore block next to the anthill breaks it at once: the block is left loose and the ants just carry it away. Rock, structures, lining and beds do not break. With the Finger brush, holding and dragging breaks the blocks under the brush, and Ctrl+mouse wheel changes its size; the free Finger breaks everything except bedrock.");

            // --- ambientes (números da cena AntFarm em 2026-12-10; ao mudar ColonySettings, RaidSettings ou as constantes das salas, revise)
            AddGlossaryEntry(l, "queenroom", "Sala da rainha", "Queen room",
                   "Menu Ambientes, liberada desde o início. Onde a rainha fica e põe os ovos; fora dela, não põe.\n\nRitmo: 1 ovo a cada 18 s.\nCusto: a comum custa 4 nutrientes até a colônia ter 6 adultas e depois encarece um pouco a cada adulta; as outras classes custam mais. Depois de pagar o ovo, a rainha guarda uma reserva igual ao custo de um ovo (até 30).\nPrecisa: vaga de cria no berçário e vaga de adulta.\nFormigas: comum, carregadora e cuidadora levam o ovo ao berçário; quem busca nutriente o leva à rainha.\nÁrea inicial: 200 células.",
                   "Rooms menu, unlocked from the start. Where the queen stays and lays eggs; outside it, she does not lay.\n\nPace: 1 egg every 18 s.\nCost: a worker costs 4 nutrients until the colony has 6 adults, then gets a bit pricier with each adult; other classes cost more. After paying for the egg, the queen keeps a reserve equal to one egg's cost (up to 30).\nNeeds: a brood slot in the nursery and an adult slot.\nAnts: workers, carriers and nurses take the egg to the nursery; ants that fetch nutrients bring them to the queen.\nStarting area: 200 cells.");
            AddGlossaryEntry(l, "nutrientroom", "Sala de nutrientes", "Nutrient room",
                   "Menu Ambientes, câmara Sala de nutrientes em Evolução (3 N). O cultivo: as formigas montam canteiros, a 3 células um do outro, com terra fofa, 1 pedaço de planta e 1 água.\n\nProdução: regado, o canteiro brota em 30 s e põe 2 nutrientes nos lados livres. A planta e a água se gastam; a terra fica para o próximo.\nPrecisa: uma formiga dentro da sala; sem ninguém, nada brota (uma já basta).\nFormigas: comum e jardineira cuidam; cortadeira, comum e carregadora trazem planta; comum, jardineira e carregadora trazem água.\nÁrea inicial: 150 células.",
                   "Rooms menu, Nutrient room chamber in Evolution (3 N). The farm: ants build beds, 3 cells apart, with loose soil, 1 piece of plant and 1 water.\n\nOutput: once watered, a bed sprouts in 30 s and puts 2 nutrients on its free sides. The plant and the water are used up; the soil stays for the next one.\nNeeds: an ant inside the room; with nobody there, nothing sprouts (one is enough).\nAnts: workers and gardeners tend; cutters, workers and carriers bring plants; workers, gardeners and carriers bring water.\nStarting area: 150 cells.");
            AddGlossaryEntry(l, "nursery", "Berçário", "Nursery",
                   "Menu Ambientes, câmara Berçário em Evolução (4 N). Onde ovos, larvas e pupas crescem; a rainha precisa dele para pôr ovos.\n\nVagas: 1 vaga de cria a cada 16 células livres.\nTempo: ovo 8 s (conta depois de chegar ao berçário), larva 14 s e pupa 12 s até a adulta. A larva toma 4 mamadas de nutriente e para de crescer com fome.\nFormigas: a cria só cresce com alguém cuidando. Cada cuidadora ou comum dentro da sala cobre 1 cria; com a cuidadora, ela cresce 1/3 mais rápido.\nÁrea inicial: 200 células.",
                   "Rooms menu, Nursery chamber in Evolution (4 N). Where eggs, larvae and pupae grow; the queen needs it to lay eggs.\n\nSlots: 1 brood slot per 16 free cells.\nTime: egg 8 s (counted once it reaches the nursery), larva 14 s and pupa 12 s until the adult. The larva takes 4 feedings of nutrient and stops growing when hungry.\nAnts: the brood only grows with someone tending it. Each nurse or worker inside the room covers 1 brood; with a nurse, it grows 1/3 faster.\nStarting area: 200 cells.");
            AddGlossaryEntry(l, "school", "Escola", "School",
                   "Menu Ambientes, câmara Escola em Evolução (20 N, depois do berçário e da cuidadora). Troca a classe das formigas: na aba ESCOLA do painel da colônia, peça de que classe para qual e quantas.\n\nCarteiras: 1 a cada 12 células, construída pela comum e pela cuidadora com 2 pedras e 1 serapilheira. A aluna assiste à aula sentada na carteira; sem carteira pronta, nenhuma aluna é chamada.\nVagas: 1 aluna a cada 16 células, até 1 por carteira pronta.\nTempo: 24 s de aula, igual para todas as classes.\nFormigas: a aula só anda com cuidadora ou comum dentro da sala, 1 aluna por formiga; a cuidadora ensina 1/3 mais rápido. A aluna não trabalha durante a aula e sai com a classe nova, ficando com o equipamento.\nÁrea inicial: 200 células.",
                   "Rooms menu, School chamber in Evolution (20 N, after the nursery and the nurse). Changes the ants' class: in the SCHOOL tab of the colony panel, ask from which class to which and how many.\n\nDesks: 1 per 12 cells, built by workers and nurses with 2 stones and 1 leaf litter. The student attends class seated at the desk; without a finished desk, no student is called.\nSlots: 1 student per 16 cells, up to 1 per finished desk.\nTime: 24 s of class, the same for every class.\nAnts: class only moves on with a nurse or worker inside the room, 1 student per ant; a nurse teaches 1/3 faster. The student does not work during class and leaves with the new class, keeping its equipment.\nStarting area: 200 cells.");
            AddGlossaryEntry(l, "hospital", "Hospital", "Hospital",
                   "Menu Ambientes, câmara Hospital em Evolução (40 N, depois do berçário e do primeiro ataque de cupins repelido). Traz de volta as formigas mortas em combate.\n\nCamas: 1 a cada 12 células, construída pela comum e pela médica com 3 pedras, 1 areia e 1 nutriente da rainha.\nTratamento: 40 s e 3 doses de 1 nutriente da rainha (começo, meio e fim); no fim, a formiga volta viva, com a mesma classe.\nFormigas: só a médica trata. Comuns, carregadoras, soldados, cuspideiras, lixeiras e médicas levam os corpos. Sem cama pronta, o corpo vai para a rainha comer; com as camas cheias, espera no chão do hospital.\nÁrea inicial: 150 células.",
                   "Rooms menu, Hospital chamber in Evolution (40 N, after the nursery and the first termite attack repelled). Brings back ants killed in combat.\n\nBeds: 1 per 12 cells, built by workers and the medic with 3 stones, 1 sand and 1 queen nutrient.\nTreatment: 40 s and 3 doses of 1 queen nutrient (start, middle and end); at the end, the ant comes back alive, with the same class.\nAnts: only the medic treats. Workers, carriers, soldiers, spitters, midden workers and medics carry the bodies. Without a finished bed, the body goes to the queen to eat; with the beds full, it waits on the hospital floor.\nStarting area: 150 cells.");
            AddGlossaryEntry(l, "dew", "Gotas de orvalho", "Dew drops",
                   "Menu Ambientes, câmara Gotas de orvalho em Evolução (6 N). O teto da sala pinga água para os canteiros.\n\nMontagem: só contam colunas com 4 células de altura ou mais. As formigas cobrem o terço de cima com terra fofa e põem 1 folha embaixo, em colunas alternadas; cada folha é um ponto de queda.\nProdução: cada ponto pinga 1 água a cada 24 s, até a sala encher; cheia, espera as formigas levarem a água.\nFormigas: comum e jardineira montam. Jardineiras sem tarefa aceleram as gotas, 1 a cada 4 pontos; a sala toda coberta pinga no dobro do ritmo.\nÁrea inicial: 100 células.",
                   "Rooms menu, Dew drops chamber in Evolution (6 N). The room's ceiling drips water for the beds.\n\nSetup: only columns 4 cells tall or more count. Ants cover the top third with loose soil and place 1 leaf under it, in every other column; each leaf is a drip point.\nOutput: each point drips 1 water every 24 s, until the room is full; when full, it waits for the ants to take the water.\nAnts: workers and gardeners set it up. Idle gardeners speed up the drops, 1 per 4 points; a fully covered room drips twice as fast.\nStarting area: 100 cells.");
            AddGlossaryEntry(l, "farm", "Fazenda de pulgões", "Aphid farm",
                   "Menu Ambientes, câmara Fazenda de pulgões em Evolução (25 N, depois do berçário).\n\nBaias: 1 a cada 12 células, construída pela comum e pela fazendeira com 1 areia e 1 água; a baia tem cocho de areia e cocho de água embaixo e o lugar do pulgão em cima. Sem baia pronta, nenhum pulgão nasce, come ou é ordenhado.\nPulgões: até 2; nasce 1 a cada 60 s, se houver baia livre.\nProdução: com os dois cochos cheios, o pulgão come. A fazendeira o ordenha em 20 s e rende 2 areias, 1 folha, 2 águas e 25% de chance de um cogumelo luminoso. Sem ordenha, ele só pinga 1 água a cada 40 s.\nFormigas: só a fazendeira enche os cochos e ordenha (seção Fazenda de pulgões); no modo automático, a rainha cria 1 por pulgão.\nÁrea inicial: 120 células.",
                   "Rooms menu, Aphid farm chamber in Evolution (25 N, after the nursery).\n\nStalls: 1 per 12 cells, built by workers and farmers with 1 sand and 1 water; a stall has a sand trough and a water trough below and the aphid's spot above. Without a finished stall, no aphid is born, eats or is milked.\nAphids: up to 2; 1 is born every 60 s if there is a free stall.\nOutput: with both troughs full, the aphid eats. The farmer milks it in 20 s for 2 sand, 1 leaf, 2 water and a 25% chance of a glowing mushroom. Without milking, it only drips 1 water every 40 s.\nAnts: only the farmer fills the troughs and milks; in automatic mode, the queen raises 1 per aphid.\nStarting area: 120 cells.");
            AddGlossaryEntry(l, "kitchen", "Cozinha", "Kitchen",
                   "Menu Ambientes, câmara Cozinha em Evolução (25 N, depois da sala de nutrientes). Faz o nutriente melhor, que vale 5 na rainha.\n\nEstações: 1 a cada 12 células, construída com 3 pedras, 1 areia e 1 água.\nProdução: 1 areia, 1 água e 1 nutriente comum viram 1 nutriente melhor em 12 s. A estação só cozinha com uma formiga mexendo.\nFormigas: cozinheira e comum cozinham; a cozinheira leva 3 insumos por viagem e mantém até 2 estações carregadas por perto. A carregadora abastece. No modo automático, a rainha cria 1 cozinheira e mais 1 por estação.\nÁrea inicial: 150 células.",
                   "Rooms menu, Kitchen chamber in Evolution (25 N, after the nutrient room). Makes the better nutrient, worth 5 to the queen.\n\nStations: 1 per 12 cells, built with 3 stones, 1 sand and 1 water.\nOutput: 1 sand, 1 water and 1 common nutrient become 1 better nutrient in 12 s. A station only cooks with an ant stirring it.\nAnts: cooks and workers cook; the cook carries 3 ingredients per trip and keeps up to 2 nearby loaded stations going. Carriers supply. In automatic mode, the queen raises 1 cook plus 1 per station.\nStarting area: 150 cells.");
            AddGlossaryEntry(l, "smelterroom", "Fundição", "Smelter",
                   "Menu Ambientes, câmara Fundição em Evolução (220 N, depois do depósito de minério).\n\nFornos: 1 a cada 12 células, construído com 3 pedras, 2 areias e 1 água.\nProdução (20 s por carga): 1 serapilheira e 1 minério dão 1 barra de cobre, ferro ou ouro, que vai para a forja. Conversões: 1 planta vira 5 terras, ou 1 terra vira 5 pedras; nelas a serapilheira só acende o forno e não se gasta.\nFormigas: a fundidora carrega os fornos e tira as barras; sem fundidora, a comum faz isso. No modo automático, a rainha cria 1 fundidora a cada 3 fornos.\nO que fazer: aba Produção do painel da colônia.\nÁrea inicial: 150 células.",
                   "Rooms menu, Smelter chamber in Evolution (220 N, after the ore storage).\n\nFurnaces: 1 per 12 cells, built with 3 stones, 2 sand and 1 water.\nOutput (20 s per load): 1 litter and 1 ore give 1 copper, iron or gold bar, which goes to the forge. Conversions: 1 plant becomes 5 soil, or 1 soil becomes 5 stones; in them the litter only lights the furnace and is not used up.\nAnts: the smelter loads the furnaces and takes out the bars; without a smelter, workers do it. In automatic mode, the queen raises 1 smelter per 3 furnaces.\nWhat to make: Production tab of the colony panel.\nStarting area: 150 cells.");
            AddGlossaryEntry(l, "forgeroom", "Forja", "Forge",
                   "Menu Ambientes, câmara Forja em Evolução (800 N, depois da fundição).\n\nBigornas: 1 a cada 12 células, construída com 3 pedras, 1 minério e 1 água. O minério define a bigorna: a de ferro forja 15% mais rápido e a de ouro, 30%.\nProdução (30 s por peça): 2 barras do mesmo metal viram 1 ferramenta, arma ou armadura desse metal. Conversão: 1 pedra vira 5 areias.\nFormigas: a bigorna só trabalha com a ferreira ao lado, 1 por bigorna; a comum só constrói.\nO que fazer: aba Produção do painel da colônia. As peças vão para os armazéns.\nÁrea inicial: 150 células.",
                   "Rooms menu, Forge chamber in Evolution (800 N, after the smelter).\n\nAnvils: 1 per 12 cells, built with 3 stones, 1 ore and 1 water. The ore sets the anvil: an iron one forges 15% faster and a gold one, 30%.\nOutput (30 s per piece): 2 bars of the same metal become 1 tool, weapon or armor of that metal. Conversion: 1 stone becomes 5 sand.\nAnts: an anvil only works with a smith beside it, 1 per anvil; workers only build.\nWhat to make: Production tab of the colony panel. The pieces go to the armories.\nStarting area: 150 cells.");
            AddGlossaryEntry(l, "posts", "Vigias", "Lookouts",
                   "Menu Ambientes, câmaras Vigia do soldado (50 N) e Vigia da cuspideira (55 N) em Evolução. Pintados na superfície.\n\nFuncionam com a melhoria Prontidão de cada classe: no aviso de ataque, todos os soldados ou todas as cuspideiras vão ao posto. O soldado sai quando um cupim chega a 30 células; a cuspideira cospe dali, até 8 células.\nÁrea inicial: 120 células cada.",
                   "Rooms menu, Soldier lookout (50 N) and Spitter lookout (55 N) chambers in Evolution. Painted on the surface.\n\nThey work with each class's Readiness upgrade: on the attack warning, all soldiers or all spitters go to the post. The soldier leaves when a termite gets within 30 cells; the spitter spits from there, up to 8 cells.\nStarting area: 120 cells each.");
            AddGlossaryEntry(l, "waste", "Resíduos", "Waste",
                   "Botão RESÍDUOS, no menu Ambientes: áreas que transformam um item em outro, 1 item por célula. São cinco modos, cada um com o próprio limite de 120 células: Folhas em nutrientes (já vem liberado), Restos em folhas, Folhas em água, Terra em areia e água, e Areia e água em terra fofa.",
                   "WASTE button, in the Rooms menu: areas that turn one item into another, 1 item per cell. There are five modes, each with its own 120-cell limit: Leaves to nutrients (unlocked from the start), Scraps to leaves, Leaves to water, Soil to sand and water, and Sand and water to loose soil.");
            AddGlossaryEntry(l, "leafroom", "Folhas em nutrientes", "Leaves to nutrients",
                   "Submenu RESÍDUOS, liberado desde o início. A primeira fonte de nutrientes.\n\nProdução: cada folha vira 1 nutriente em 30 s, todas ao mesmo tempo.\nPrecisa: alguém cuidando; folha sem formiga por perto fica parada.\nFormigas: cortadeira, comum e carregadora trazem as folhas. A comum cuida de 4 folhas e a lixeira de 6, 1/3 mais rápido. Depois, uma formiga leva o nutriente à rainha, ao depósito ou à cozinha.\nÁrea inicial: 120 células.",
                   "WASTE submenu, unlocked from the start. The first source of nutrients.\n\nOutput: each leaf becomes 1 nutrient in 30 s, all at the same time.\nNeeds: someone tending; a leaf with no ant nearby stays still.\nAnts: cutters, workers and carriers bring the leaves. A worker tends 4 leaves and a midden worker 6, 1/3 faster. Then an ant takes the nutrient to the queen, the storage or the kitchen.\nStarting area: 120 cells.");
            AddGlossaryEntry(l, "scraps", "Restos em folhas", "Scraps to leaves",
                   "Submenu RESÍDUOS, câmara Restos em folhas em Evolução (10 N). Para onde vão o entulho e o que sobra dos cupins.\n\nProdução: o entulho some em 120 s; cada resto de cupim vira 3 folhas em 120 s. Um cupim morto rende 2 folhas e 1 resto. Um corpo inteiro deitado na área vira 20 folhas em 120 s; cada lixeira mexendo nele acelera (uma dobra, duas triplicam).\nFormigas: quem cava traz o entulho; comum, carregadora, soldados, cuspideiras, lixeira e médica trazem os restos.\nÁrea inicial: 120 células.",
                   "WASTE submenu, Scraps to leaves chamber in Evolution (10 N). Where rubble and termite leftovers go.\n\nOutput: rubble vanishes in 120 s; each termite scrap becomes 3 leaves in 120 s. A dead termite gives 2 leaves and 1 scrap. A whole body lying in the area becomes 20 leaves in 120 s; each midden worker handling it speeds it up (one doubles, two triple).\nAnts: diggers bring the rubble; workers, carriers, soldiers, spitters, midden workers and medics bring the scraps.\nStarting area: 120 cells.");
            AddGlossaryEntry(l, "leaveswater", "Folhas em água", "Leaves to water",
                   "Submenu RESÍDUOS, câmara Folhas em água em Evolução (14 N, depois de Restos em folhas).\n\nProdução: cada folha vira 1 água em 60 s, que vai ao depósito de água ou aos canteiros.\nEntrada: recebe as folhas dos restos de cupins; folha cortada na superfície não vem para cá.\nFormigas: as mesmas que levam os restos de cupins.\nÁrea inicial: 120 células.",
                   "WASTE submenu, Leaves to water chamber in Evolution (14 N, after Scraps to leaves).\n\nOutput: each leaf becomes 1 water in 60 s, which goes to the water storage or the beds.\nInput: it takes the leaves from termite scraps; leaves cut on the surface do not come here.\nAnts: the same ones that carry termite scraps.\nStarting area: 120 cells.");
            AddGlossaryEntry(l, "soilsand", "Terra em areia e água", "Soil to sand and water",
                   "Submenu RESÍDUOS, câmara Terra em areia e água em Evolução (16 N, depois do depósito de areia).\n\nProdução: cada terra vira 1 água e 1 areia em 60 s. A areia vai ao depósito de areia; a água, ao depósito de água ou aos canteiros.\nFormigas: quem cava traz a terra que iria para fora; comuns, carregadoras e lixeiras sem tarefa buscam a pilha despejada lá fora.\nÁrea inicial: 120 células.",
                   "WASTE submenu, Soil to sand and water chamber in Evolution (16 N, after the sand storage).\n\nOutput: each soil becomes 1 water and 1 sand in 60 s. The sand goes to the sand storage; the water, to the water storage or the beds.\nAnts: diggers bring the soil that would go outside; idle workers, carriers and midden workers fetch the pile dumped outside.\nStarting area: 120 cells.");
            AddGlossaryEntry(l, "sandsoil", "Areia e água em terra fofa", "Sand and water to loose soil",
                   "Submenu RESÍDUOS, câmara Areia e água em terra fofa em Evolução (18 N, depois de Terra em areia e água).\n\nProdução: 1 areia e 1 água viram 1 terra fofa em 60 s, que vai aos canteiros, à obra ou ao depósito de construção.\nPrecisa: água guardada a até 12 células; sem água, a área espera.\nFormigas: lixeira, comum e carregadora trazem a areia.\nÁrea inicial: 120 células.",
                   "WASTE submenu, Sand and water to loose soil chamber in Evolution (18 N, after Soil to sand and water).\n\nOutput: 1 sand and 1 water become 1 loose soil in 60 s, which goes to the beds, the building work or the building storage.\nNeeds: stored water within 12 cells; without water, the area waits.\nAnts: midden workers, workers and carriers bring the sand.\nStarting area: 120 cells.");
            AddGlossaryEntry(l, "depots", "Depósitos", "Storage",
                   "Botão DEPÓSITO, no menu Ambientes. O que as formigas trazem fica guardado ali e é usado de lá primeiro; as carregadoras os enchem e entregam o que está neles.\n\nTipos e câmaras em Evolução: alimentos, planta cortada (5 N); construção, terra e pedra (6 N); nutrientes (6 N); areia (6 N); água (12 N); cogumelos (40 N); serapilheira (45 N); néctar (50 N); minério (150 N).\nNutrientes: com esse depósito, a rainha come só o que está guardado nele; a cozinha manda para lá primeiro.\nSerapilheira: vem do bioma Serapilheira, de um lado do formigueiro; o Canteiro de flores fica do outro, e o lado muda a cada mundo.\nÁrea inicial: 150 células cada.",
                   "STORAGE button, in the Rooms menu. What the ants bring is kept there and used from there first; carriers fill them and deliver from them.\n\nTypes and chambers in Evolution: food, cut plants (5 N); building, soil and stone (6 N); nutrients (6 N); sand (6 N); water (12 N); mushrooms (40 N); litter (45 N); nectar (50 N); ore (150 N).\nNutrients: with this storage, the queen eats only what is kept in it; the kitchen sends there first.\nLitter: comes from the Leaf Litter biome, on one side of the nest; the Flower Bed is on the other, and the side changes with each world.\nStarting area: 150 cells each.");
            AddGlossaryEntry(l, "armories", "Armazéns de equipamento", "Equipment storage",
                   "Botão DEPÓSITO, câmaras Armazém de ferramentas e armas e Armazém de roupas e armaduras em Evolução (900 N cada, depois da forja). Guardam o que a forja faz.\n\nEscavadoras e comuns pegam ferramentas (cavam mais rápido); soldados e cuspideiras pegam armas e armaduras. A formiga fica com a peça até morrer.\nÁrea inicial: 150 células cada.",
                   "STORAGE button, Tools and weapons storage and Clothing and armor storage chambers in Evolution (900 N each, after the forge). They keep what the forge makes.\n\nDiggers and workers take tools (they dig faster); soldiers and spitters take weapons and armor. The ant keeps the piece until it dies.\nStarting area: 150 cells each.");
            AddGlossaryEntry(l, "roomready", "Sala pronta", "Finished room",
                   "Uma sala fica pronta quando está toda cavada, sem escavação marcada, com as paredes rebocadas pelas formigas (obra) e sem entrada com mais de 5 células de largura. Pronta, ela muda de visual.\n\nSala incompleta produz a 25% do ritmo. Depósito incompleto guarda, mas sem o bônus da Evolução.\nCom Mostrar ambientes ligado, pare o mouse sobre a sala para ver o que falta.",
                   "A room is finished when it is fully dug, with no marked digging, with its walls lined by the ants (building work) and no entrance wider than 5 cells. Once finished, its look changes.\n\nAn unfinished room works at 25% of the pace. An unfinished storage still stores, but without the Evolution bonus.\nWith Show rooms on, rest the mouse over the room to see what is missing.");
            AddGlossaryEntry(l, "area", "Limite de área", "Area limit",
                   "Cada ambiente tem um limite de células para pintar e começa com 1 sala (trecho separado).\n\nBase: rainha, berçário e escola 200; nutrientes, cozinha, fundição, forja, hospital e cada depósito 150; fazenda, vigias e cada modo de resíduos 120; orvalho 100.\nEvolução: a linha Área de cada câmara soma até 1250 células; Mais salas libera até 5 salas separadas, que dividem a mesma área.\nA barra embaixo do botão mostra o que resta: laranja quando está acabando, vermelha quando acabou.",
                   "Each room has a limit of cells you can paint and starts with 1 room (separate stretch).\n\nBase: queen, nursery and school 200; nutrients, kitchen, smelter, forge, hospital and each storage 150; farm, lookouts and each waste mode 120; dew 100.\nEvolution: each chamber's Area line adds up to 1250 cells; More rooms unlocks up to 5 separate rooms, which share the same area.\nThe bar under the button shows what is left: orange when running low, red when used up.");

            // --- formigas
            AddGlossaryEntry(l, "queen", "Rainha", "Queen",
                   "Põe os ovos de onde nascem todas as formigas. Precisa da própria sala, de berçário, de vaga e de nutrientes; o cartão Rainha diz o que está faltando. Se ela morrer, a partida acaba.",
                   "Lays the eggs every ant hatches from. She needs her own room, a nursery, a free slot and nutrients; the Queen card says what is missing. If she dies, the game is over.");
            AddGlossaryEntry(l, "brood", "Ovo, larva e pupa", "Egg, larva and pupa",
                   "As crias. A rainha põe o ovo, uma formiga o leva ao berçário, e ele passa a larva, a pupa e por fim a formiga adulta. Cuidadoras cuidam delas no caminho.",
                   "The brood. The queen lays the egg, an ant carries it to the nursery, and it becomes a larva, a pupa and finally an adult ant. Nurses look after them along the way.");
            AddGlossaryEntry(l, "worker", "Operária", "Worker",
                   "Faz de tudo um pouco e corta plantas quando está sem outra tarefa.",
                   "Does a bit of everything and cuts plants when it has no other task.");
            AddGlossaryEntry(l, "carrier", "Carregadora", "Carrier",
                   "A mais rápida: leva o dobro por viagem, enche os depósitos e entrega o que está neles.",
                   "The fastest: hauls twice as much per trip, fills the storages and delivers from them.");
            AddGlossaryEntry(l, "cutter", "Cortadeira", "Cutter",
                   "Corta as plantas da superfície na metade do tempo e as leva à sala de nutrientes.",
                   "Cuts surface plants in half the time and takes them to the nutrient room.");
            AddGlossaryEntry(l, "digger", "Escavadora", "Digger",
                   "Cava a terra marcada na metade do tempo e a despeja fora.",
                   "Digs the marked soil in half the time and dumps it outside.");
            AddGlossaryEntry(l, "gardener", "Jardineira", "Gardener",
                   "Leva terra e água aos canteiros e cuida do cultivo.",
                   "Brings soil and water to the beds and tends the farm.");
            AddGlossaryEntry(l, "nurse", "Cuidadora", "Nurse",
                   "Cuida das crias no berçário e leva os ovos para lá.",
                   "Looks after the brood in the nursery and carries eggs there.");
            AddGlossaryEntry(l, "soldier", "Soldado", "Soldier",
                   "Combate os cupins e recolhe os corpos. Liberado ao repelir o primeiro ataque.",
                   "Fights the termites and clears the bodies. Unlocked when you repel the first attack.");
            AddGlossaryEntry(l, "spitter", "Cuspideira", "Spitter",
                   "Cospe ácido nos cupins de longe, sem chegar perto da mordida deles.",
                   "Spits acid at termites from afar, out of reach of their bite.");
            AddGlossaryEntry(l, "midden", "Lixeira", "Midden worker",
                   "Tira os corpos dos cupins, leva os itens soltos e abastece a área de resíduos.",
                   "Clears termite bodies, hauls loose items and supplies the waste area.");
            AddGlossaryEntry(l, "farmer", "Fazendeira", "Farmer",
                   "Enche os cochos dos pulgões com areia e água e os ordenha na fazenda.",
                   "Fills the aphids' troughs with sand and water and milks them on the farm.");
            AddGlossaryEntry(l, "smelter", "Fundidora", "Smelter",
                   "Abastece a fundição com minério e serapilheira. Liberada na Evolução, depois da fundição e da quebra de rocha.",
                   "Supplies the smelter with ore and litter. Unlocked in Evolution, after the smelter and rock breaking.");
            AddGlossaryEntry(l, "smith", "Ferreira", "Smith",
                   "Sem ferreira, a forja não trabalha. Liberada na Evolução, depois da forja.",
                   "Without a smith, the forge does not work. Unlocked in Evolution, after the forge.");
            AddGlossaryEntry(l, "cook", "Cozinheira", "Cook",
                   "Constrói e carrega as estações da cozinha e cozinha areia, água e nutriente no nutriente melhor, que vale 5 na rainha. A operária comum também trabalha na cozinha.",
                   "Builds and loads the kitchen stations and cooks sand, water and nutrient into the better nutrient, worth 5 to the queen. Common workers also work in the kitchen.");
            AddGlossaryEntry(l, "medic", "Médica", "Medic",
                   "Leva as formigas mortas em combate às camas do hospital e dá a cada uma 3 doses de 1 nutriente da rainha (no começo, no meio e no fim do tratamento); na última, a formiga volta viva. Sem médica, quem está na cama espera. Liberada na Evolução, depois do hospital.",
                   "Takes ants killed in combat to the hospital beds and gives each one 3 doses of 1 queen nutrient (at the start, middle and end of the treatment); after the last one, the ant comes back alive. Without a medic, those in bed wait. Unlocked in Evolution, after the hospital.");

            // --- menu da rainha
            AddGlossaryEntry(l, "mode", "Modo de postura", "Laying mode",
                   "Automático: a rainha escolhe o tipo do próximo ovo para equilibrar a colônia. Tipo específico: ela só põe o tipo escolhido na lista. Pausado: ela não põe ovos novos, mas as crias seguem crescendo.",
                   "Automatic: the queen picks the next egg's type to balance the colony. Specific type: she lays only the type chosen in the list. Paused: she lays no new eggs, but the brood keeps growing.");
            AddGlossaryEntry(l, "stance", "Postura diante dos cupins", "Stance against termites",
                   "Defensiva: a rainha só se defende de quem a morde. Ofensiva: com cupim dentro do formigueiro, ela sai da sala atrás dele e depois volta.",
                   "Defensive: the queen only fights back against whoever bites her. Offensive: with a termite inside the anthill, she leaves her room to chase it and then comes back.");

            // --- evolução
            AddGlossaryEntry(l, "tree", "Árvore de evolução", "Evolution tree",
                   "Botão EVOLUÇÃO, no menu Colônia. Gaste nutrientes em novas classes de formiga, câmaras e melhorias. Arraste para mover, role para aproximar e clique num nó para ver efeito, custo e requisitos. A tecla C centraliza a árvore.",
                   "EVOLUTION button, in the Colony menu. Spend nutrients on new ant classes, chambers and upgrades. Drag to move, scroll to zoom and click a node to see its effect, cost and requirements. The C key recenters the tree.");
            AddGlossaryEntry(l, "unlocks", "Botões apagados", "Greyed-out buttons",
                   "Botões apagados ainda não foram liberados; a dica do botão diz o que falta. Classes e câmaras vêm da Evolução; algumas, como o Soldado e o Hospital, também pedem o primeiro ataque de cupins repelido.",
                   "Greyed-out buttons are not unlocked yet; the button's tip says what is missing. Classes and chambers come from Evolution; some, like the Soldier and the Hospital, also need the first termite attack repelled.");

            // --- ameaças
            AddGlossaryEntry(l, "raids", "Ataques de cupins", "Termite attacks",
                   "Começam quando a colônia chega a 15 formigas adultas e voltam de tempos em tempos. Um alerta no alto da tela avisa alguns segundos antes; cada cupim ganha um círculo vermelho, ou uma seta na borda quando está fora da vista.",
                   "They begin once the colony reaches 15 adult ants and come back from time to time. An alert at the top of the screen warns a few seconds before; each termite gets a red circle, or an arrow on the edge when it is out of view.");
            AddGlossaryEntry(l, "raidtargets", "O que os cupins atacam", "What termites attack",
                   "Em ordem: as crias, os pulgões, os canteiros, o que está dentro do berçário, da sala de nutrientes e dos resíduos, e as paredes em volta deles. O alerta mostra o objetivo atual. Soldados, cuspideiras, a rainha e o Dedo os combatem.",
                   "In order: the brood, the aphids, the beds, what is inside the nursery, the nutrient room and the waste area, and the walls around them. The alert shows the current goal. Soldiers, spitters, the queen and the Finger fight them.");
            AddGlossaryEntry(l, "blackaphid", "Pulgão preto", "Black aphid",
                   "Um pulgão mordido por um cupim fica preto: sai da fazenda e luta do lado dos cupins até morrer. As formigas o caçam como a um cupim.",
                   "An aphid bitten by a termite turns black: it leaves the farm and fights on the termites' side until it dies. The ants hunt it like a termite.");

            // --- interface
            AddGlossaryEntry(l, "cards", "Cartões do topo", "Top cards",
                   "Nutrientes: saldo e quanto foi consumido. Formigas: adultas sobre vagas, e ovos, larvas e pupas. Rainha: o estado dela e o que falta para pôr ovos. Pare o mouse sobre um cartão para ver os detalhes.",
                   "Nutrients: balance and how much was consumed. Ants: adults over slots, and eggs, larvae and pupae. Queen: her state and what she needs to lay eggs. Rest the mouse over a card for details.");
            AddGlossaryEntry(l, "colonypanel", "Painel da colônia", "Colony panel",
                   "Segundo botão da barra inferior. Estatísticas das formigas e da produção, e quais trabalhos ficam ativos: dá para parar uma seção ou limitar quantas formigas trabalham nela. Na aba Produção, você escolhe o que a fundição e a forja fazem.",
                   "Second button of the bottom bar. Ant and production statistics, and which jobs stay active: you can stop a section or limit how many ants work in it. In the Production tab, you choose what the smelter and the forge make.");
            AddGlossaryEntry(l, "bell", "Sino", "Bell",
                   "Chama as formigas de volta ao formigueiro: elas terminam o que carregam e param. Toque de novo para mandá-las de volta ao trabalho.",
                   "Calls the ants back to the anthill: they finish what they carry and stop. Ring again to send them back to work.");
            AddGlossaryEntry(l, "showrooms", "Mostrar ambientes", "Show rooms",
                   "Esconde ou mostra a pintura das salas no terreno. As salas continuam funcionando; é só para ver melhor a terra e as formigas.",
                   "Hides or shows the room paint on the ground. The rooms keep working; it is just to see the soil and the ants better.");
            AddGlossaryEntry(l, "tips", "Dicas e menu", "Tips and menu",
                   "Pare o mouse sobre qualquer botão ou cartão para ver o que ele faz e o que falta. O menu Colônia, à esquerda, se recolhe e volta quando o mouse chega perto. Em qualquer pincel, o botão esquerdo marca ou pinta e o direito desmarca ou apaga. Com o Dedo, clique numa sala para abrir a ficha dela; clique em outra sala para trocar ou fora dela para fechar. O ESC abre o menu do jogo e fecha janelas.",
                   "Rest the mouse over any button or card to see what it does and what is missing. The Colony menu, on the left, tucks away and comes back when the mouse gets close. With any brush, the left button marks or paints and the right button unmarks or erases. With the Finger, click a room to open its card; click another room to switch, or outside it to close. ESC opens the game menu and closes windows.");
        }

        /// <summary>Título e texto de uma entrada do glossário (chaves de <c>GlossaryContent</c>).</summary>
        static void AddGlossaryEntry(List<Entry> l, string id, string titlePt, string titleEn, string textPt, string textEn)
        {
            Add(l, "glossary." + id + ".title", titlePt, titleEn);
            Add(l, "glossary." + id, textPt, textEn);
        }
    }
}
