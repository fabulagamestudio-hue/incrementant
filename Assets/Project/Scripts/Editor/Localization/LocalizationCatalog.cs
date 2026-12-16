using System.Collections.Generic;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.UI;
using Fabula.Incrementant.Upgrades;

namespace Fabula.Incrementant.EditorTools.Localization
{
    /// <summary>
    /// Todos os textos do jogo com o português (idioma de origem, como o jogo foi escrito) e o inglês. É a fonte da tabela
    /// de strings <c>Game</c>: <see cref="LocalizationSetup"/> grava estas entradas nos Locales. Para um texto novo, acrescente a
    /// linha aqui, use a chave com <c>Loc.T</c> e rode <c>Incrementant/Setup/Configurar localização</c>.
    /// Textos de UI estáticos (rótulos montados pelo setup do HUD) são achados pelo português: o mesmo texto repetido em
    /// telas diferentes usa a mesma chave. Modelos com <c>{0}</c> são preenchidos por <c>Loc.T(chave, args)</c>.
    /// </summary>
    public static partial class LocalizationCatalog
    {
        public readonly struct Entry
        {
            public readonly string Key, Pt, En;

            public Entry(string key, string pt, string en)
            {
                Key = key;
                Pt = pt;
                En = en;
            }
        }

        static List<Entry> _all;

        public static IReadOnlyList<Entry> All => _all ?? (_all = Build());

        /// <summary>Texto em português de uma chave (a fonte do jogo), para o setup montar os rótulos estáticos.</summary>
        public static string Pt(string key)
        {
            foreach (Entry e in All)
            {
                if (e.Key == key)
                    return e.Pt;
            }
            throw new System.ArgumentException($"Chave '{key}' não existe em LocalizationCatalog.", nameof(key));
        }

        static void Add(List<Entry> list, string key, string pt, string en) => list.Add(new Entry(key, pt, en));

        static List<Entry> Build()
        {
            var l = new List<Entry>();

            // ---------------------------------------------------------------- menu principal e títulos
            Add(l, "menu.title", "IncrementAnt", "IncrementAnt");
            Add(l, "menu.tagline", "Um formigueiro que cresce pelo que você cava", "An anthill that grows as you dig");
            Add(l, "menu.tagline.dot", "Um formigueiro que cresce pelo que você cava.", "An anthill that grows as you dig.");
            Add(l, "menu.new", "INICIAR NOVA COLÔNIA", "START NEW COLONY");
            Add(l, "menu.continue", "CONTINUAR", "CONTINUE");
            Add(l, "menu.settings", "CONFIGURAÇÕES", "SETTINGS");
            Add(l, "menu.about", "SOBRE O JOGO", "ABOUT THE GAME");
            Add(l, "menu.quit", "SAIR", "QUIT");
            Add(l, "menu.name", "INCREMENTANT", "INCREMENTANT");
            Add(l, "menu.about.body", "Marque onde cavar e o que cada sala vai ser. As formigas fazem o resto.", "Mark where to dig and what each room will be. The ants do the rest.");
            Add(l, "menu.newcolony", "NOVA COLÔNIA", "NEW COLONY");
            Add(l, "menu.tutorial.ask", "Quer aprender o básico antes de começar?", "Want to learn the basics before you start?");
            Add(l, "menu.tutorial.hint", "O tutorial começa a colônia do zero.", "The tutorial starts the colony from scratch.");
            Add(l, "menu.tutorial.play", "JOGAR TUTORIAL", "PLAY TUTORIAL");
            Add(l, "menu.tutorial.skip", "PULAR TUTORIAL", "SKIP TUTORIAL");
            Add(l, "menu.difficulty.ask", "Escolha a dificuldade da colônia.", "Choose the colony's difficulty.");
            Add(l, "menu.difficulty.apprentice", "APRENDIZ", "APPRENTICE");
            Add(l, "menu.difficulty.easy", "FÁCIL", "EASY");
            Add(l, "menu.difficulty.normal", "NORMAL", "NORMAL");
            Add(l, "menu.difficulty.hard", "DIFÍCIL", "HARD");
            Add(l, "menu.difficulty.apprentice.body", "Sem restrições: nenhum ataque, produção instantânea e todas as evoluções já compradas para experimentar.",
                "No restrictions: no raids, instant production and every evolution already bought to experiment with.");
            Add(l, "menu.difficulty.easy.body", "Ataques mais espaçados e com metade dos cupins; produção mais rápida e rendendo o dobro.", "Raids come less often with half the termites; production is faster and yields double.");
            Add(l, "menu.difficulty.normal.body", "Ataques e produção no ritmo padrão.", "Raids and production at the standard pace.");
            Add(l, "menu.difficulty.hard.body", "Ataques duas vezes mais frequentes, com o dobro de cupins, e produção mais lenta.", "Raids come twice as often with twice the termites, and production is slower.");
            Add(l, "menu.difficulty.info", "I", "I");
            Add(l, "menu.difficulty.info.sub", "Diferenças para o modo Normal.", "Differences from Normal mode.");
            Add(l, "menu.difficulty.info.normal", "Modo de referência: os outros são comparados com ele.", "Reference mode: the others are compared to it.");
            Add(l, "menu.difficulty.info.interval", "Intervalo entre ataques", "Time between attacks");
            Add(l, "menu.difficulty.info.termites", "Cupins por ataque", "Termites per attack");
            Add(l, "menu.difficulty.info.production", "Velocidade da produção", "Production speed");
            Add(l, "menu.difficulty.info.workshops", "Velocidade das oficinas", "Workshop speed");
            Add(l, "menu.difficulty.info.yield", "Rendimento das conversões", "Conversion yield");
            Add(l, "menu.difficulty.info.dig", "Velocidade de escavação", "Digging speed");
            Add(l, "menu.difficulty.info.room", "Exige sala pronta", "Requires finished room");
            Add(l, "menu.difficulty.info.brush", "Dedo arrasta e muda de tamanho", "Finger drags and resizes");
            Add(l, "menu.difficulty.info.finger", "Dedo quebra qualquer bloco", "Finger breaks any block");
            Add(l, "menu.difficulty.info.upgrades", "Evoluções já compradas", "Upgrades already bought");
            Add(l, "menu.difficulty.info.prebuilt", "Oficinas já construídas", "Workshops already built");
            Add(l, "menu.difficulty.info.sandbox", "Botões de sandbox", "Sandbox buttons");
            Add(l, "menu.difficulty.info.noattacks", "SEM ATAQUES", "NO ATTACKS");
            Add(l, "menu.difficulty.info.instant", "INSTANTÂNEA", "INSTANT");
            Add(l, "menu.difficulty.info.yes", "SIM", "YES");
            Add(l, "menu.difficulty.info.no", "NÃO", "NO");
            Add(l, "menu.difficulty.info.all", "TODAS", "ALL");
            Add(l, "menu.nosave", "Nenhuma colônia salva para continuar.", "No saved colony to continue.");
            Add(l, "ui.back", "VOLTAR", "BACK");
            Add(l, "version.title", "VERSÕES", "VERSIONS");
            Add(l, "version.current", "ATUAL", "CURRENT");
            Add(l, "version.added", "NOVIDADES", "NEW");
            Add(l, "version.modified", "AJUSTES E CORREÇÕES", "CHANGES AND FIXES");
            Add(l, "version.removed", "REMOVIDO", "REMOVED");
            Add(l, "version.bugs", "BUGS CONHECIDOS", "KNOWN BUGS");
            Add(l, "version.nonotes", "Esta versão não tem notas.", "This version has no notes.");
            Add(l, "version.empty", "Nenhuma versão publicada ainda.", "No version released yet.");

            // ---------------------------------------------------------------- HUD: cartões e menus
            Add(l, "ui.nutrients", "NUTRIENTES", "NUTRIENTS");
            Add(l, "ui.ants", "FORMIGAS", "ANTS");
            Add(l, "ui.queen", "RAINHA", "QUEEN");
            Add(l, "ui.colony", "COLÔNIA", "COLONY");
            Add(l, "ui.paint", "FERRAMENTAS", "TOOLS");
            Add(l, "ui.orders", "ORDENS", "ORDERS");
            Add(l, "ui.evolution", "EVOLUÇÃO", "EVOLUTION");
            Add(l, "ui.environments", "AMBIENTES", "ENVIRONMENTS");
            Add(l, "ui.alerts", "AVISOS", "ALERTS");
            // Aprendiz: botões de sandbox abaixo do cartão de nutrientes (REQ-189).
            Add(l, "sandbox.nutrients", "+100 NUTRIENTES", "+100 NUTRIENTS");
            Add(l, "sandbox.termites", "CUPINS", "TERMITES");
            Add(l, "sandbox.stickinsect", "BICHO-PAU", "STICK BUG");
            Add(l, "sandbox.rain", "CHUVA", "RAIN");
            Add(l, "sandbox.storm", "TEMPESTADE", "STORM");
            Add(l, "sandbox.nutrients.tip", "Põe 100 nutrientes no saldo da rainha.", "Adds 100 nutrients to the queen's balance.");
            Add(l, "sandbox.termites.tip", "Invoca um ataque de cupins, com o alerta de sempre. Bloqueado enquanto o ataque acontece.", "Summons a termite raid, with the usual warning. Locked while the raid is underway.");
            Add(l, "sandbox.stickinsect.tip", "Invoca o bicho-pau, que entra por uma borda do mapa. Bloqueado enquanto ele estiver no mapa.", "Summons the stick bug, which enters from one edge of the map. Locked while it is on the map.");
            Add(l, "sandbox.rain.tip", "Chama uma chuva leve, que passa sozinha.", "Calls a light rain that passes on its own.");
            Add(l, "sandbox.storm.tip", "Chama uma tempestade, que passa sozinha.", "Calls a storm that passes on its own.");
            Add(l, "brush.dig", "Cavar", "Dig");
            Add(l, "brush.build", "Construir", "Build");
            Add(l, "brush.collect", "Coletar", "Collect");
            Add(l, "brush.repair", "Reparar", "Repair");
            Add(l, "brush.fortify", "Fortificar", "Fortify");
            Add(l, "brush.queenroom", "Sala da rainha", "Queen room");
            Add(l, "brush.nutrientroom", "Sala de nutrientes", "Nutrient room");
            Add(l, "brush.nursery", "Berçário", "Nursery");
            Add(l, "brush.waste", "Resíduos", "Waste");
            Add(l, "brush.finger", "Dedo", "Finger");
            Add(l, "brush.whip", "Chicote", "Whip");
            Add(l, "brush.dew", "Gotas de orvalho", "Dew drops");
            Add(l, "brush.foodstore", "Depósito de alimentos", "Food storage");
            Add(l, "brush.blockstore", "Depósito de construção", "Building storage");
            Add(l, "brush.glowmushroom", "Cogumelo luminoso", "Glowing mushroom");
            Add(l, "brush.waterstore", "Depósito de água", "Water storage");
            Add(l, "brush.farm", "Fazenda de pulgões", "Aphid farm");
            Add(l, "brush.school", "Escola", "School");
            Add(l, "brush.sandstore", "Depósito de areia", "Sand storage");
            Add(l, "brush.nutrientstore", "Depósito de nutrientes", "Nutrient storage");
            Add(l, "brush.kitchen", "Cozinha", "Kitchen");
            Add(l, "brush.hospital", "Hospital", "Hospital");
            Add(l, "brush.mushroomstore", "Depósito de cogumelos", "Mushroom storage");
            Add(l, "brush.litterstore", "Depósito de serapilheira", "Leaf litter storage");
            Add(l, "brush.nectarstore", "Depósito de néctar", "Nectar storage");
            Add(l, "brush.orestore", "Depósito de minério", "Ore storage");
            Add(l, "brush.smelter", "Fundição", "Smelter");
            Add(l, "brush.forge", "Forja", "Forge");
            Add(l, "brush.armory", "Armazém de ferramentas e armas", "Tools and weapons storage");
            Add(l, "brush.wardrobe", "Armazém de roupas e armaduras", "Clothing and armor storage");
            Add(l, "brush.soldierpost", "Vigia do soldado", "Soldier lookout");
            Add(l, "brush.spitterpost", "Vigia da cuspideira", "Spitter lookout");
            Add(l, "ui.depots", "DEPÓSITO", "STORAGE");
            Add(l, "queen.mode.auto", "Automático", "Automatic");
            Add(l, "queen.mode.specific", "Tipo específico", "Specific type");
            Add(l, "queen.mode.paused", "Pausado", "Paused");
            Add(l, "queen.stance.offensive", "Ofensiva", "Offensive");
            Add(l, "queen.stance.defensive", "Defensiva", "Defensive");
            Add(l, "role.worker", "Operária", "Worker");
            Add(l, "role.carrier", "Carregadora", "Carrier");
            Add(l, "role.cutter", "Cortadeira", "Cutter");
            Add(l, "role.digger", "Escavadora", "Digger");
            Add(l, "role.gardener", "Jardineira", "Gardener");
            Add(l, "role.nurse", "Cuidadora", "Nurse");
            Add(l, "role.soldier", "Soldado", "Soldier");
            Add(l, "role.spitter", "Cuspideira", "Spitter");
            Add(l, "role.midden", "Lixeira", "Midden worker");
            Add(l, "role.farmer", "Fazendeira", "Farmer");
            Add(l, "role.smelter", "Fundidora", "Smelter");
            Add(l, "role.smith", "Ferreira", "Smith");
            Add(l, "role.cook", "Cozinheira", "Cook");
            Add(l, "role.medic", "Médica", "Medic");

            // ---------------------------------------------------------------- HUD: textos que mudam durante o jogo
            Add(l, "hud.nutrients.value", "{0} N", "{0} N");
            Add(l, "hud.ants.adults", "ADULTAS {0} / {1}", "ADULTS {0} / {1}");
            Add(l, "hud.type.locked", "Bloq. ({0})", "Locked ({0})");
            Add(l, "hud.type.count", "{0} · {1} N", "{0} · {1} N");
            Add(l, "hud.stats", "FPS {0}\nTEMPO {1}", "FPS {0}\nTIME {1}");
            Add(l, "queen.status.noroom", "SEM SALA", "NO ROOM");
            Add(l, "breed.paused", "Pausada: sem ovos novos", "Paused: no new eggs");
            Add(l, "breed.noqueenroom", "Sem sala da rainha: pinte e escave", "No queen room: paint and dig");
            Add(l, "breed.queenout", "Rainha fora da sala", "Queen outside her room");
            Add(l, "breed.nonursery", "Sem berçário: pinte e escave", "No nursery: paint and dig");
            Add(l, "breed.nurseryfull", "Berçário cheio", "Nursery full");
            Add(l, "breed.nocrib", "Sem berço pronto", "No crib ready");
            Add(l, "breed.expand", "Sem vaga adulta: amplie", "No adult slot: expand");
            Add(l, "breed.resources", "Esperando nutrientes (reserva {0} N)", "Waiting for nutrients (reserve {0} N)");
            Add(l, "breed.next", "Em {0} s", "In {0} s");
            Add(l, "queen.field.job", "Ocupação", "Occupation");
            Add(l, "queen.field.mode", "Reprodução", "Breeding");
            Add(l, "queen.field.stance", "Postura", "Stance");
            Add(l, "queen.job.desc.nest", "Fica na sala dela pondo ovos.", "Stays in her room laying eggs.");
            Add(l, "queen.job.desc.role", "Trabalha como {0}.", "Works as a {0}.");
            Add(l, "queen.job.desc.away", "Fora da sala não põe ovos.", "Lays no eggs outside her room.");
            Add(l, "queen.mode.desc.auto", "O ovo vai para a classe que mais falta.", "The egg goes to the class most needed.");
            Add(l, "queen.mode.desc.specific", "Sempre a classe que você escolher.", "Always the class you choose.");
            Add(l, "queen.mode.desc.paused", "Nenhum ovo novo; as crias seguem.", "No new eggs; the brood keeps growing.");
            Add(l, "queen.stance.desc.defensive", "Só se defende.", "Only defends herself.");
            Add(l, "queen.stance.desc.offensive", "Ataca os cupins.", "Attacks the termites.");
            Add(l, "queen.section.next", "PRÓXIMO OVO", "NEXT EGG");
            Add(l, "queen.next.none", "Nenhum", "None");
            Add(l, "queen.slots", "Vagas", "Slots");
            Add(l, "queen.slots.split", "{0} adultas + {1} crias", "{0} adults + {1} brood");
            Add(l, "queen.slots.inline", "{0} adultas + {1} crias = vagas {2}/{3}", "{0} adults + {1} brood = slots {2}/{3}");
            Add(l, "raid.warning", "ATAQUE DE CUPINS IMINENTE! CHEGAM EM {0} S", "TERMITE ATTACK INCOMING! ARRIVING IN {0} S");
            Add(l, "raid.storm", "ATAQUE DE CUPINS IMINENTE! ESPERANDO A CHUVA PASSAR", "TERMITE ATTACK INCOMING! WAITING OUT THE RAIN");
            Add(l, "raid.active", "CUPINS ATACANDO: {0} · {1}", "TERMITES ATTACKING: {0} · {1}");
            Add(l, "raid.over.first", "ATAQUE REPELIDO! SOLDADO E ÁREA DE RESÍDUOS LIBERADOS", "ATTACK REPELLED! SOLDIER AND WASTE AREA UNLOCKED");
            Add(l, "raid.over", "ATAQUE DE CUPINS TERMINOU", "TERMITE ATTACK OVER");
            Add(l, "stick.warning", "BICHO-PAU SE APROXIMANDO! CHEGA EM {0} S", "STICK INSECT APPROACHING! ARRIVING IN {0} S");
            Add(l, "stick.active", "BICHO-PAU ATACANDO O FORMIGUEIRO", "STICK INSECT ATTACKING THE NEST");
            Add(l, "worm.sight", "MINHOCA NO FORMIGUEIRO", "EARTHWORM IN THE NEST");
            Add(l, "raid.obj.brood", "ATRÁS DAS CRIAS", "AFTER THE BROOD");
            Add(l, "raid.obj.aphids", "ATRÁS DOS PULGÕES", "AFTER THE APHIDS");
            Add(l, "raid.obj.farms", "DESTRUINDO CANTEIROS", "DESTROYING BEDS");
            Add(l, "raid.obj.sectors", "DESTRUINDO OS SETORES", "DESTROYING THE SECTORS");
            Add(l, "raid.obj.walls", "DERRUBANDO PAREDES", "BREAKING WALLS");
            Add(l, "raid.obj.queen", "ATRÁS DA RAINHA", "AFTER THE QUEEN");
            Add(l, "raid.obj.leave", "INDO EMBORA", "LEAVING");

            // ---------------------------------------------------------------- HUD: dicas (tooltips) dos botões e das seções
            Add(l, "tip.menu.paint", "O Dedo quebra blocos e fere cupins. O Chicote apressa as formigas e tira vida delas.", "The Finger breaks blocks and hurts termites. The Whip speeds up ants and costs them health.");
            Add(l, "tip.menu.orders", "Marque o que as formigas cavam, constroem, coletam e reparam.", "Mark what the ants dig, build, collect and repair.");
            Add(l, "tip.menu.environments", "Pinte para que serve cada câmara cavada.", "Paint what each dug chamber is for.");
            Add(l, "tip.menu.depots", "O que as formigas trazem fica guardado aqui e sai daqui primeiro, sem fechar a passagem.", "What the ants bring is kept here and used from here first, without blocking the way.");
            Add(l, "tip.menu.queen", "Que formiga nasce e como a rainha reage aos cupins.", "Which ant hatches and how the queen reacts to termites.");
            Add(l, "tip.menu.evolution", "Gaste nutrientes em classes novas e melhorias.", "Spend nutrients on new classes and upgrades.");
            Add(l, "tip.recall.on", "Volte para o formigueiro: as formigas terminam o que carregam e param de trabalhar.", "Back to the nest: ants finish what they carry and stop working.");
            Add(l, "tip.recall.off", "Volte ao trabalho: as formigas retomam as tarefas.", "Back to work: ants resume their tasks.");
            Add(l, "tip.menu.colony", "Pare ou limite cada trabalho e veja a produção por segundo.", "Stop or cap each job and see production per second.");
            // ---------------------------------------------------------------- janela de avisos (2026-12-06)
            Add(l, "tip.menu.alerts", "O que está parado ou faltando, por sala e por classe.", "What is stopped or missing, by room and by class.");
            Add(l, "alerts.tab.rooms", "AMBIENTES", "ENVIRONMENTS");
            Add(l, "alerts.tab.ants", "FORMIGAS", "ANTS");
            Add(l, "alerts.summary", "Parados: {0} · Atenção: {1} · Dicas: {2}", "Stopped: {0} · Warnings: {1} · Tips: {2}");
            Add(l, "alerts.none", "Nenhum aviso nesta aba: tudo funcionando.", "No alerts on this tab: everything is working.");
            Add(l, "alerts.filter.all", "TODOS", "ALL");
            Add(l, "alerts.filter.production", "PRODUÇÃO", "PRODUCTION");
            Add(l, "alerts.filter.storage", "ESTOQUES", "STORAGE"); // sem "Ó": a fonte não tem o maiúsculo
            Add(l, "alerts.filter.waste", "LIXO", "WASTE");
            Add(l, "alerts.filter.lookout", "VIGIAS", "LOOKOUTS");
            Add(l, "alerts.filter.nohints", "SEM DICAS", "HIDE TIPS");
            Add(l, "alerts.filter.none", "Nenhum aviso com este filtro.", "No alerts with this filter.");
            // Marcas inalcançáveis (REQ-180): uma linha por região, com VER PROBLEMA.
            Add(l, "alerts.reach.region", "Marcas que nenhuma formiga alcança: {0} células (cave até elas ou apague).", "Marks no ant can reach: {0} cells (dig to them or erase).");
            Add(l, "alerts.reach.region.one", "Marca que nenhuma formiga alcança: 1 célula (cave até ela ou apague).", "Mark no ant can reach: 1 cell (dig to it or erase).");
            Add(l, "alerts.reach.more", "Mais {0} regiões de marcas que nenhuma formiga alcança.", "{0} more regions of marks no ant can reach.");
            Add(l, "alerts.reach.see", "VER PROBLEMA", "SHOW ME");
            Add(l, "alerts.act.focus", "VER", "SHOW");
            Add(l, "alerts.act.paint", "PINTAR", "PAINT");
            Add(l, "alerts.act.work", "TRABALHO", "WORK");
            Add(l, "alerts.act.depots", "DEPÓSITOS", "DEPOTS");
            Add(l, "alerts.act.routes", "DESTINOS", "ROUTES");
            Add(l, "alerts.act.production", "PRODUÇÃO", "PRODUCTION");
            Add(l, "alerts.act.queen", "RAINHA", "QUEEN");
            Add(l, "alerts.act.evolution", "EVOLUÇÃO", "EVOLUTION");
            Add(l, "colony.prod.bar", "Fazer barra de", "Make bars of");
            Add(l, "colony.prod.make", "Fazer", "Make");
            Add(l, "colony.prod.metal", "Metal", "Metal");
            Add(l, "colony.prod.or", "ou converter", "or convert");
            Add(l, "colony.prod.state.blocked", "PARADA", "STOPPED");
            Add(l, "colony.prod.state.warning", "ATENÇÃO", "WARNING");
            Add(l, "colony.prod.state.waiting", "ESPERANDO", "WAITING");
            Add(l, "colony.prod.state.ok", "PRODUZINDO", "WORKING");
            Add(l, "colony.prod.state.off", "DESLIGADA", "OFF");
            Add(l, "colony.prod.col.section", "SEÇÃO", "SECTION");
            Add(l, "colony.prod.col.now", "AGORA", "NOW");
            Add(l, "colony.prod.col.needs", "PRECISA (GUARDADO)", "NEEDS (STORED)");
            Add(l, "colony.prod.col.ants", "FORMIGAS", "ANTS");
            Add(l, "colony.prod.hidden", "{0} seções sem pedido agora", "{0} sections with nothing to do now");
            Add(l, "colony.prod.hidden.one", "{0} seção sem pedido agora", "{0} section with nothing to do now");
            Add(l, "colony.prod.show", "MOSTRAR", "SHOW");
            Add(l, "colony.prod.hide", "ESCONDER", "HIDE");
            Add(l, "colony.prod.more", "E mais {0} na sala.", "{0} more in the room.");
            Add(l, "colony.prod.now.furnace", "Fornos prontos: {0} de {1}. Acesos: {2}.", "Furnaces built: {0} of {1}. Lit: {2}.");
            Add(l, "colony.prod.now.anvil", "Bigornas prontas: {0} de {1}. Forjando: {2}.", "Anvils built: {0} of {1}. Forging: {2}.");
            Add(l, "colony.prod.now.kitchen", "Estações prontas: {0} de {1}. Cozinhando: {2}.", "Stations built: {0} of {1}. Cooking: {2}.");
            Add(l, "colony.prod.now.hospital", "Camas prontas: {0} de {1}. Pacientes: {2}.", "Beds built: {0} of {1}. Patients: {2}.");
            Add(l, "colony.prod.now.farm", "Baias prontas: {0} de {1}.", "Stalls built: {0} of {1}.");
            Add(l, "colony.prod.now.cribs", "Berços prontos: {0} de {1}.", "Cribs built: {0} of {1}.");
            Add(l, "colony.prod.now.desks", "Carteiras prontas: {0} de {1}.", "Desks built: {0} of {1}.");
            Add(l, "colony.prod.now.repair", "Blocos com dano: {0}", "Damaged blocks: {0}");
            Add(l, "colony.prod.now.build", "Células para construir: {0}", "Cells to build: {0}");
            Add(l, "colony.prod.now.fortify", "Paredes marcadas: {0}", "Marked walls: {0}");
            Add(l, "colony.prod.now.dig", "Células para cavar: {0}", "Cells to dig: {0}");
            Add(l, "colony.prod.now.pickitems", "Itens no chão: {0}", "Items on the ground: {0}");
            Add(l, "colony.prod.now.harvest", "Pedaços de planta pedidos: {0}", "Plant pieces wanted: {0}");
            Add(l, "colony.prod.now.queenfeed", "Nutrientes prontos: {0}", "Nutrients ready: {0}");
            Add(l, "colony.prod.now.nursery", "Crias: {0}", "Brood: {0}");
            Add(l, "colony.prod.now.waste", "Partes de cupim no chão: {0}", "Termite parts on the ground: {0}");
            Add(l, "colony.prod.now.prey", "Pedaços de presa no chão: {0}", "Prey pieces on the ground: {0}");
            Add(l, "colony.prod.now.wanted", "Pedidos: {0}", "Requests: {0}");
            Add(l, "colony.prod.now.busy", "Em andamento", "In progress");
            Add(l, "colony.prod.now.idle", "Sem pedido", "Nothing to do");
            Add(l, "colony.prod.item.stone", "pedra", "stone");
            Add(l, "colony.prod.item.sand", "areia", "sand");
            Add(l, "colony.prod.item.water", "água", "water");
            Add(l, "colony.prod.item.litter", "serapilheira", "leaf litter");
            Add(l, "colony.prod.item.ore", "minério", "ore");
            Add(l, "colony.prod.item.leaf", "folha", "leaf");
            Add(l, "colony.prod.item.soil", "terra", "soil");
            Add(l, "colony.prod.item.nutrient", "nutriente", "nutrient");
            Add(l, "colony.prod.item.bar", "barra", "bar");
            Add(l, "colony.prod.item.plant", "planta", "plant");
            Add(l, "colony.prod.site.furnace", "Forno {0}", "Furnace {0}");
            Add(l, "colony.prod.site.anvil", "Bigorna {0}", "Anvil {0}");
            Add(l, "colony.prod.site.stove", "Estação {0}", "Station {0}");
            Add(l, "colony.prod.site.bed", "Cama {0}", "Bed {0}");
            Add(l, "colony.prod.site.stall", "Baia {0}", "Stall {0}");
            Add(l, "colony.prod.site.crib", "Berço {0}", "Crib {0}");
            Add(l, "colony.prod.site.desk", "Carteira {0}", "Desk {0}");
            Add(l, "colony.prod.site.smelting", "Fundindo", "Smelting");
            Add(l, "colony.prod.site.bar", "Barra pronta, esperando alguém levar", "Bar ready, waiting to be carried off");
            Add(l, "colony.prod.site.forging", "Forjando", "Forging");
            Add(l, "colony.prod.site.item", "Equipamento pronto, esperando alguém levar", "Equipment ready, waiting to be carried off");
            Add(l, "colony.prod.site.cooking", "Cozinhando", "Cooking");
            Add(l, "colony.prod.site.cookwait", "Carregada, esperando a cozinheira", "Loaded, waiting for a cook");
            Add(l, "colony.prod.site.patient", "Com paciente", "Has a patient");
            Add(l, "colony.prod.site.student", "Com aluna", "Has a student");
            Add(l, "colony.prod.site.idle", "Sem pedido", "Nothing needed");
            Add(l, "colony.prod.site.build", "Obra {0}/{1}: pede {2}", "Building {0}/{1}: needs {2}");
            Add(l, "colony.prod.site.need", "Pede {0}", "Needs {0}");
            Add(l, "colony.prod.site.coming", "Uma formiga está levando", "An ant is bringing it");
            Add(l, "colony.prod.site.nostock", "Nada guardado", "None stored");
            Add(l, "colony.route.tag.noroom", "SEM SALA", "NO ROOM");
            Add(l, "colony.route.tag.full", "CHEIO", "FULL");
            Add(l, "alerts.level.blocked", "[PARADO]", "[STOPPED]");
            Add(l, "alerts.level.warning", "[ATENÇÃO]", "[WARNING]");
            Add(l, "alerts.level.hint", "[DICA]", "[TIP]");
            Add(l, "alerts.group.general", "GERAL", "GENERAL");
            Add(l, "alerts.group.queen", "RAINHA", "QUEEN");
            Add(l, "alerts.room.unpainted", "Liberado na Evolução, mas ainda não pintado.", "Unlocked in Evolution, but not painted yet.");
            Add(l, "alerts.room.unfinished", "{0} trecho(s) incompleto(s): produz a {1}%. Falta: {2}.", "{0} unfinished part(s): works at {1}%. Missing: {2}.");
            Add(l, "alerts.room.unfinished.depot", "{0} trecho(s) incompleto(s): guarda sem o bônus da Evolução. Falta: {1}.", "{0} unfinished part(s): stores without the Evolution bonus. Missing: {1}.");
            Add(l, "alerts.section.stopped", "Seção {0} parada no painel da colônia: ninguém novo entra nela.", "{0} section stopped in the colony panel: nobody new joins it.");
            Add(l, "alerts.depot.full", "Cheio: {0} guardados e nenhuma vaga. Cave ou pinte mais depósito.", "Full: {0} stored and no free slot. Dig or paint more storage.");
            Add(l, "alerts.depot.full.limit", "Cheio: {0} guardados e nenhuma vaga. A área está no limite: compre mais na Evolução.", "Full: {0} stored and no free slot. The area is at its limit: buy more in Evolution.");
            Add(l, "alerts.struct.furnace", "forno", "furnace");
            Add(l, "alerts.struct.anvil", "bigorna", "anvil");
            Add(l, "alerts.struct.stove", "estação", "station");
            Add(l, "alerts.struct.nosite", "Nenhum lugar de {0}: cave a sala e deixe um vão livre de 3 × 2 com folga em volta ({1} células de vão por {0}).", "No {0} spot: dig the room and leave a free 3 × 2 gap with space around it ({1} open cells per {0}).");
            Add(l, "alerts.struct.noaccess", "{0} lugar(es) com a frente bloqueada: nenhuma formiga chega à boca.", "{0} spot(s) with the front blocked: no ant can reach the mouth.");
            Add(l, "alerts.struct.buildstopped", "Obra parada: a seção {0} está desligada e não há {1} para construir.", "Building stopped: the {0} section is off and there is no {1} to build.");
            Add(l, "alerts.need.build", "Obra parada: {0} pedido(s) de {1} e nenhum ao alcance, solto ou guardado. {2}", "Building stopped: {0} request(s) for {1} and none within reach, loose or stored. {2}");
            Add(l, "alerts.need.load", "Carga parada: {0} pedido(s) de {1} e nenhum ao alcance, solto ou guardado. {2}", "Loading stopped: {0} request(s) for {1} and none within reach, loose or stored. {2}");
            Add(l, "alerts.item.stone", "pedra", "stone");
            Add(l, "alerts.item.sand", "areia", "sand");
            Add(l, "alerts.item.water", "água", "water");
            Add(l, "alerts.item.litter", "serapilheira", "leaf litter");
            Add(l, "alerts.item.ore", "minério", "ore");
            Add(l, "alerts.item.nutrient", "nutriente comum", "plain nutrient");
            Add(l, "alerts.item.stone.hint", "A pedra sai da rocha quebrada ao cavar.", "Stone comes from rock broken while digging.");
            Add(l, "alerts.item.stone.locked", "Ninguém quebra rocha ainda: libere a quebra de rocha na Evolução.", "Nobody breaks rock yet: unlock rock breaking in Evolution.");
            Add(l, "alerts.item.sand.hint", "A areia sai ao cavar areia; guarde-a no depósito de areia.", "Sand comes from digging sand; keep it in the sand storage.");
            Add(l, "alerts.item.water.hint", "A água vem do mapa, da chuva ou das gotas de orvalho; guarde-a no depósito de água.", "Water comes from the map, the rain or the dew drops; keep it in the water storage.");
            Add(l, "alerts.item.litter.hint", "A serapilheira sai ao cavar o bioma de serapilheira.", "Leaf litter comes from digging the leaf litter biome.");
            Add(l, "alerts.item.ore.hint", "O minério sai ao cavar os veios de cobre, ferro e ouro.", "Ore comes from digging the copper, iron and gold veins.");
            Add(l, "alerts.item.food", "pedaço de planta", "plant piece");
            Add(l, "alerts.item.food.hint", "Os pedaços de planta saem da colheita na superfície; guarde-os no depósito de alimentos. Ou escolha outra receita na aba Produção.", "Plant pieces come from harvesting on the surface; keep them in the food storage. Or choose another recipe in the Production tab.");
            Add(l, "alerts.item.dirt", "terra", "soil");
            Add(l, "alerts.item.dirt.hint", "A terra sai ao cavar; guarde-a no depósito de construção. Ou escolha outra receita na aba Produção.", "Soil comes from digging; keep it in the building storage. Or choose another recipe in the Production tab.");
            Add(l, "alerts.item.nutrient.hint", "O nutriente comum brota nos canteiros da sala de nutrientes.", "Plain nutrient grows in the nutrient room beds.");
            Add(l, "alerts.furnace.bars", "{0} barra(s) pronta(s) presas nos fornos: sem fundidora nem comum para tirá-las.", "{0} finished bar(s) stuck in the furnaces: no smelter or worker to take them out.");
            Add(l, "alerts.smelter.noforge", "Sem forja pintada: as barras ficam no chão.", "No forge painted: the bars stay on the ground.");
            Add(l, "alerts.smelter.nosmelter", "Sem fundidora: a operária comum carrega e esvazia os fornos.", "No smelter: the worker loads and empties the furnaces.");
            Add(l, "alerts.forge.nosmith", "Sem ferreira viva: ninguém carrega nem forja nas bigornas (a comum só as constrói).", "No smith alive: nobody loads or forges at the anvils (the worker only builds them).");
            Add(l, "alerts.forge.nowant", "Nenhuma formiga precisa de equipamento agora: a forja espera.", "No ant needs equipment right now: the forge waits.");
            Add(l, "alerts.forge.nobars", "Bigornas esperando barras: precisam de 2 do mesmo metal ao alcance (cobre {0}, ferro {1}, ouro {2}). As barras vêm dos fornos da fundição.", "Anvils waiting for bars: they need 2 of the same metal within reach (copper {0}, iron {1}, gold {2}). Bars come from the smelter furnaces.");
            Add(l, "alerts.forge.nostore", "Sem {0}: o equipamento pronto fica no chão.", "No {0}: finished equipment stays on the ground.");
            Add(l, "alerts.kitchen.route.off", "A Cozinha está desligada nos destinos do nutriente (painel da colônia, aba Destinos).", "The Kitchen is off in the nutrient routes (colony panel, Routes tab).");
            Add(l, "alerts.kitchen.route.queen", "A Rainha vem antes da Cozinha nos destinos do nutriente: ela come tudo e a cozinha não recebe (aba Destinos).", "The Queen comes before the Kitchen in the nutrient routes: she eats everything and the kitchen gets none (Routes tab).");
            Add(l, "alerts.kitchen.route.item", "Estações sem {0}: a Cozinha está desligada nos destinos desse item ou a área de terra fofa vem antes dela (aba Destinos).", "Stations without {0}: the Kitchen is off in that item's routes or the loose soil area comes before it (Routes tab).");
            Add(l, "alerts.kitchen.nocook", "Sem cozinheira: a operária comum carrega e cozinha nas estações.", "No cook: the worker loads and cooks at the stations.");
            Add(l, "alerts.role.unlock", "Libere a classe {0} no nó {1} da Evolução.", "Unlock the {0} class at node {1} in Evolution.");
            Add(l, "alerts.role.ask", "Peça uma {0} à rainha (menu Rainha) ou deixe-a no automático.", "Ask the queen for a {0} (Queen menu) or leave her on automatic.");
            Add(l, "alerts.role.needed", "A colônia precisa de {0} desta classe, mas ela está bloqueada.", "The colony needs {0} of this class, but it is locked.");
            Add(l, "alerts.role.short", "Há {0} de {1} necessárias (mais {2} crias a caminho).", "There are {0} of {1} needed (plus {2} brood on the way).");
            Add(l, "alerts.role.short.mode", "A rainha não está no automático: escolha esta classe no menu Rainha.", "The queen is not on automatic: choose this class in the Queen menu.");
            Add(l, "alerts.ants.recalled", "Sino ligado: as formigas voltaram ao formigueiro e não trabalham. Desligue o sino na barra de baixo.", "Bell on: the ants went back to the anthill and do not work. Turn the bell off in the bottom bar.");
            Add(l, "alerts.ants.capacity", "Adultas no limite: {0}/{1}. Cave mais formigueiro para a rainha criar mais.", "Adults at the limit: {0}/{1}. Dig more anthill for the queen to raise more.");
            Add(l, "alerts.ants.idle", "{0} formigas sem trabalho agora.", "{0} ants without work right now.");
            Add(l, "alerts.ants.idle.one", "{0} formiga sem trabalho agora.", "{0} ant without work right now.");
            Add(l, "alerts.queen.job", "A rainha está trabalhando como {0}: fora da sala, não põe ovos.", "The queen is working as {0}: outside her room, she lays no eggs.");
            Add(l, "alerts.equip.tool", "{0} sem ferramenta (cavam mais devagar).", "{0} without a tool (they dig slower).");
            Add(l, "alerts.equip.weapon", "{0} sem arma.", "{0} without a weapon.");
            Add(l, "alerts.equip.armor", "{0} sem armadura.", "{0} without armor.");
            Add(l, "tip.rooms.hide", "Com um pincel de ambiente na mão, a pintura volta.", "With a room brush in hand, the paint shows again.");

            // ---------------------------------------------------------------- painel da colônia
            Add(l, "colony.title", "PAINEL DA COLÔNIA", "COLONY PANEL");
            Add(l, "colony.tab.stats", "ESTATÍSTICAS", "STATISTICS");
            Add(l, "colony.tab.work", "TRABALHO", "WORK");
            Add(l, "colony.tab.depots", "DEPÓSITOS", "STORAGE");
            Add(l, "colony.tab.attributes", "ATRIBUTOS", "ATTRIBUTES");
            Add(l, "colony.tab.routes", "DESTINOS", "ROUTES");
            Add(l, "colony.route.intro", "Cada recurso vai ao 1º destino ligado, com sala e vaga; o destaque verde mostra qual é agora.", "Each resource goes to the first destination that is on, built and not full; the green highlight shows which one it is now.");
            Add(l, "colony.route.soil", "Terra cavada", "Dug soil");
            Add(l, "colony.route.nutrient", "Nutriente", "Nutrient");
            Add(l, "colony.route.richnutrient", "Nutriente melhor", "Better nutrient");
            Add(l, "colony.route.build", "Obra e canteiros", "Building and beds");
            Add(l, "colony.route.blockdepot", "Dep. de construção", "Building depot");
            Add(l, "colony.route.dirtroom", "Terra em areia", "Soil to sand");
            Add(l, "colony.route.nutrientdepot", "Dep. de nutrientes", "Nutrient depot");
            Add(l, "colony.route.queen", "Rainha", "Queen");
            Add(l, "colony.route.kitchen", "Cozinha", "Kitchen");
            Add(l, "colony.route.sand", "Areia", "Sand");
            Add(l, "colony.route.water", "Água", "Water");
            Add(l, "colony.route.soilroom", "Terra fofa", "Soft soil");
            Add(l, "colony.route.sanddepot", "Dep. de areia", "Sand depot");
            Add(l, "colony.route.waterdepot", "Dep. de água", "Water depot");
            Add(l, "colony.route.mushroom", "Cogumelo luminoso", "Glowing mushroom");
            Add(l, "colony.route.reset", "ORDEM PADRÃO", "DEFAULT ORDER");
            Add(l, "colony.tab.production", "PRODUÇÃO", "PRODUCTION");
            Add(l, "colony.prod.intro", "As formigas livres atendem de cima para baixo, na mesma ordem da aba Trabalho.", "Free ants work from the top down, in the same order as the Work tab.");
            Add(l, "colony.prod.foodtodirt", "PLANTA EM TERRA", "PLANT TO SOIL");
            Add(l, "colony.prod.dirttostone", "TERRA EM PEDRA", "SOIL TO STONE");
            Add(l, "colony.prod.stonetosand", "PEDRA EM AREIA", "STONE TO SAND");
            Add(l, "colony.prod.auto", "AUTOMÁTICO", "AUTOMATIC");
            Add(l, "colony.prod.copper", "COBRE", "COPPER");
            Add(l, "colony.prod.iron", "FERRO", "IRON");
            Add(l, "colony.prod.gold", "OURO", "GOLD");
            Add(l, "colony.prod.tool", "FERRAMENTA", "TOOL");
            Add(l, "colony.prod.weapon", "ARMA", "WEAPON");
            Add(l, "colony.prod.armor", "ARMADURA", "ARMOR");
            Add(l, "colony.school.locked", "Compre a Escola na Evolução (Berçário, nível 2) para trocar a classe das formigas.", "Buy the School in Evolution (Nursery, level 2) to change your ants' class.");
            Add(l, "colony.school.state", "VAGAS {0}/{1}  NA SALA {2}  CUIDANDO {3}", "SEATS {0}/{1}  IN CLASS {2}  TEACHING {3}");
            Add(l, "colony.school.noroom", "Pinte a Escola para abrir vagas.", "Paint the School to open seats.");
            Add(l, "colony.school.nodesk", "Falta uma carteira pronta ({0} pedras e {1} serapilheira) para abrir vagas.", "A finished desk ({0} stones and {1} leaf litter) is needed to open seats.");
            Add(l, "colony.school.empty", "Nenhum pedido na fila.", "No orders queued.");
            Add(l, "colony.school.more", "+{0} pedidos", "+{0} orders");
            Add(l, "colony.school.add", "ADICIONAR", "ADD");
            Add(l, "colony.school.col.order", "PEDIDO", "ORDER");
            Add(l, "colony.school.col.left", "FALTAM", "LEFT");
            Add(l, "colony.school.col.class", "AULA", "CLASS");
            Add(l, "colony.school.waiting", "NA FILA", "QUEUED");
            Add(l, "colony.school.progress", "{0} ALUNAS  {1}%", "{0} STUDENTS  {1}%");
            Add(l, "colony.school.progress.one", "{0} ALUNA  {1}%", "{0} STUDENT  {1}%");
            Add(l, "colony.col.section", "SEÇÃO DE TRABALHO", "WORK SECTION");
            Add(l, "colony.col.depot", "DEPÓSITO OU SALA", "STORAGE OR ROOM");
            Add(l, "colony.col.now", "TRABALHANDO", "WORKING");
            Add(l, "colony.col.priority", "PRIORIDADE", "PRIORITY");
            Add(l, "colony.col.active", "ATIVA", "ON");
            Add(l, "colony.col.limit", "LIMITE DE FORMIGAS", "ANT LIMIT");
            Add(l, "colony.queen.nest", "Botar ovos", "Lay eggs");
            Add(l, "colony.stats.ants", "FORMIGAS", "ANTS");
            Add(l, "colony.stats.adults", "Adultas", "Adults");
            Add(l, "colony.stats.brood", "Crias", "Brood");
            Add(l, "colony.stats.idle", "Sem trabalho", "Without a job");
            Add(l, "colony.stats.fighting", "Lutando", "Fighting");
            Add(l, "colony.stats.depots", "Nos depósitos", "In storage");
            Add(l, "colony.stats.roles", "POR TIPO", "BY TYPE");
            Add(l, "colony.stats.work", "TRABALHANDO EM", "WORKING ON");
            Add(l, "colony.stats.queen", "RAINHA", "QUEEN");
            Add(l, "colony.stats.recalled", "Sino tocado: recolhidas", "Bell rung: called back");
            Add(l, "colony.stats.places", "ONDE ESTÃO", "WHERE THEY ARE");
            Add(l, "colony.stats.rates", "PRODUÇÃO POR SEGUNDO", "PRODUCTION PER SECOND");
            Add(l, "colony.stats.defense", "DEFESA", "DEFENSE");
            Add(l, "colony.stats.defense.repelled", "Ataques repelidos", "Raids repelled");
            Add(l, "colony.stats.defense.queendeaths", "Mortes da rainha", "Queen deaths");
            Add(l, "colony.stats.defense.antscombat", "Mortas em combate", "Killed in combat");
            Add(l, "colony.stats.defense.antswhip", "Mortas pelo chicote", "Killed by the whip");
            Add(l, "colony.stats.defense.termiteskilled", "Cupins mortos", "Termites killed");
            Add(l, "colony.stats.defense.termitesfled", "Cupins que fugiram", "Termites that fled");
            Add(l, "colony.stats.defense.stickkilled", "Bichos-pau mortos", "Stick insects killed");
            Add(l, "colony.section.dig", "Escavação", "Digging");
            Add(l, "colony.section.build", "Construção", "Building");
            Add(l, "colony.section.harvest", "Coleta de plantas", "Plant gathering");
            Add(l, "colony.section.queenfeed", "Alimentar a rainha", "Feeding the queen");
            Add(l, "colony.section.nursery", "Berçário", "Nursery");
            Add(l, "colony.section.garden", "Sala de nutrientes", "Nutrient room");
            Add(l, "colony.section.dew", "Gotas de orvalho", "Dew drops");
            Add(l, "colony.section.waste", "Cupins mortos", "Dead termites");
            Add(l, "colony.section.fooddepot", "Alimentos", "Food");
            Add(l, "colony.section.blockdepot", "Construção", "Building");
            Add(l, "colony.section.waterdepot", "Água", "Water");
            Add(l, "colony.section.sanddepot", "Areia", "Sand");
            Add(l, "colony.section.mushroomdepot", "Cogumelos", "Mushrooms");
            Add(l, "colony.section.litterdepot", "Serapilheira", "Leaf litter");
            Add(l, "colony.section.nectardepot", "Néctar", "Nectar");
            Add(l, "colony.section.oredepot", "Minério", "Ore");
            Add(l, "colony.section.nutrientdepot", "Nutrientes", "Nutrients");
            Add(l, "colony.section.wasteroom", "Sala de resíduos", "Waste room");
            Add(l, "colony.section.furnace", "Fundição", "Smelter");
            Add(l, "colony.section.anvil", "Forja", "Forge");
            Add(l, "colony.section.kitchen", "Cozinha", "Kitchen");
            Add(l, "colony.section.hospital", "Hospital", "Hospital");
            Add(l, "colony.section.fortify", "Fortificação", "Fortifying");
            Add(l, "colony.section.repair", "Reparo", "Repair");
            Add(l, "colony.section.leafroom", "Folhas em nutrientes", "Leaves to nutrients");
            Add(l, "colony.section.soilroom", "Areia e água em terra", "Sand & water to soil");
            Add(l, "colony.section.corpsecare", "Cuidar dos restos", "Tending remains");
            Add(l, "colony.section.pickitems", "Pegar itens", "Pick up items");
            Add(l, "colony.section.farm", "Fazenda de pulgões", "Aphid farm");
            Add(l, "colony.section.cribs", "Obra dos berços", "Crib building");
            Add(l, "colony.section.desks", "Obra das carteiras", "Desk building");
            Add(l, "colony.section.prey", "Presas", "Prey");
            Add(l, "colony.place.outdoor", "Exterior", "Outdoors");
            Add(l, "colony.place.tunnels", "Túneis", "Tunnels");
            Add(l, "colony.place.queenroom", "Sala da rainha", "Queen's room");
            Add(l, "colony.place.nursery", "Berçário", "Nursery");
            Add(l, "colony.place.nutrientroom", "Sala de nutrientes", "Nutrient room");
            Add(l, "colony.place.dewroom", "Gotas de orvalho", "Dew drops");
            Add(l, "colony.place.farmroom", "Fazenda", "Farm");
            Add(l, "colony.place.school", "Escola", "School");
            Add(l, "colony.place.wasteroom", "Resíduos", "Waste");
            Add(l, "colony.rate.toqueen", "Nutriente à rainha", "Nutrient to queen");
            Add(l, "colony.rate.grown", "Nutriente brotado", "Nutrient sprouted");
            Add(l, "colony.rate.harvest", "Planta colhida", "Plant harvested");
            Add(l, "colony.rate.soil", "Terra escavada", "Soil dug out");
            Add(l, "colony.attr.yield", "CHANCE DE RENDER", "YIELD CHANCE");
            Add(l, "colony.block.dirt", "Terra", "Dirt");
            Add(l, "colony.block.spoil", "Terra solta", "Loose soil");
            Add(l, "colony.block.grass", "Grama", "Grass");
            Add(l, "colony.block.sand", "Areia", "Sand");
            Add(l, "colony.block.compost", "Terra adubada", "Compost");
            Add(l, "colony.block.litter", "Serapilheira", "Leaf litter");
            Add(l, "colony.block.rock", "Pedra", "Stone");
            Add(l, "colony.block.copper", "Cobre", "Copper");
            Add(l, "colony.block.iron", "Ferro", "Iron");
            Add(l, "colony.block.gold", "Ouro", "Gold");
            Add(l, "colony.attr.nutrients", "NUTRIENTES", "NUTRIENTS");
            Add(l, "colony.attr.delivery", "Por entrega", "Per delivery");
            Add(l, "colony.attr.bedyield", "Por canteiro", "Per garden bed");
            Add(l, "colony.attr.bedtime", "Tempo do canteiro", "Garden bed time");
            Add(l, "colony.attr.keepplant", "Planta fica", "Plant stays");
            Add(l, "colony.attr.dewdouble", "Orvalho em dobro", "Double dew");
            Add(l, "colony.attr.milkmushroom", "Cogumelo na ordenha", "Mushroom on milking");
            Add(l, "colony.attr.storage", "Espaço nos depósitos", "Storage space");
            Add(l, "colony.attr.speed", "VELOCIDADE", "SPEED");
            Add(l, "colony.attr.worktime", "TEMPO DE TRABALHO", "WORK TIME");
            Add(l, "colony.attr.worker.block", "Operária: bloco", "Worker: block");
            Add(l, "colony.attr.worker.leaf", "Operária: folha", "Worker: leaf");
            Add(l, "colony.attr.cutter.leaf", "Cortadeira: folha", "Cutter: leaf");
            Add(l, "colony.attr.digger.block", "Escavadora: bloco", "Digger: block");
            Add(l, "colony.attr.load", "CARGA FOLHA/ÁGUA/TERRA", "LOAD LEAF/WATER/SOIL");
            Add(l, "colony.attr.brood", "CRIAS", "BROOD");
            Add(l, "colony.attr.laytime", "Tempo de postura", "Laying time");
            Add(l, "colony.attr.larvatime", "Tempo de larva", "Larva time");
            Add(l, "colony.attr.pupatime", "Tempo de pupa", "Pupa time");
            Add(l, "colony.attr.eggcost", "Custo do ovo", "Egg cost");
            Add(l, "colony.attr.extraegg", "Ovo a mais", "Extra egg");
            Add(l, "colony.attr.queenhealth", "Vida da rainha", "Queen's health");
            Add(l, "colony.attr.combat", "COMBATE (TODAS)", "COMBAT (ALL)");
            Add(l, "colony.attr.antdamage", "Dano causado", "Damage dealt");
            Add(l, "colony.attr.anttaken", "Dano recebido", "Damage taken");
            Add(l, "colony.attr.anthealth", "Vida", "Health");
            Add(l, "colony.stopped", "PARADA", "STOPPED");
            Add(l, "colony.limit.max", "Máx. {0}", "Max {0}");
            Add(l, "colony.queen.nesting", "No ninho, pondo ovos", "In the nest, laying eggs");
            Add(l, "colony.queen.working", "Trabalhando como {0}", "Working as a {0}");
            Add(l, "tip.colony.toggle", "Parada, nenhuma formiga nova entra; quem já está termina o que carrega.", "Stopped, no new ant joins; those in it finish what they carry.");
            Add(l, "tip.colony.plus", "Aumenta o limite; acima do total de formigas, fica sem limite.", "Raises the limit; above the total number of ants, there is no limit.");
            Add(l, "tip.colony.up", "Sobe na prioridade. As formigas livres completam a linha de cima antes de ir à de baixo.", "Moves up in priority. Free ants fill the row above before moving to the one below.");
            Add(l, "tip.colony.down", "Desce na prioridade. As formigas livres completam a linha de cima antes de ir à de baixo.", "Moves down in priority. Free ants fill the row above before moving to the one below.");
            Add(l, "tip.colony.slider", "No fim do trilho, fica sem limite.", "At the end of the track, there is no limit.");
            Add(l, "tip.colony.school.from", "Classe de origem. Só aparecem as que você tem, com quantas adultas.", "Source class. Only classes you have, with how many adults.");
            Add(l, "tip.colony.school.to", "Classe de destino. Só aparecem as liberadas na Evolução.", "Target class. Only classes unlocked in Evolution.");
            Add(l, "tip.colony.school.count", "Quantas formigas trocar. O jogo escolhe quais, primeiro as que estão sem trabalho.", "How many ants to change. The game picks which, idle ones first.");
            Add(l, "tip.colony.school.add", "Põe o pedido na fila da Escola. Se o mesmo pedido já existe, soma a ele.", "Queues the order at the School. If the same order exists, adds to it.");
            Add(l, "tip.colony.school.minus", "Uma formiga a menos neste pedido. Se uma aluna sair, volta à classe antiga e perde o progresso.", "One ant fewer in this order. A student who leaves goes back to her old class and loses her progress.");
            Add(l, "tip.colony.school.cancel", "Cancela o pedido. As alunas voltam à classe antiga e perdem o progresso.", "Cancels the order. Students go back to their old class and lose their progress.");
            Add(l, "tip.colony.route.toggle", "Desligado, as formigas pulam para o próximo da lista.", "When off, ants skip to the next one on the list.");
            Add(l, "tip.colony.route.up", "Sobe o destino na lista: ele passa a receber antes.", "Moves the destination up the list: it gets the resource first.");
            Add(l, "tip.colony.route.down", "Desce o destino na lista: ele passa a receber depois.", "Moves the destination down the list: it gets the resource later.");
            Add(l, "tip.colony.prod.smelter.auto", "Os fornos fundem qualquer minério que chegar.", "Furnaces smelt any ore that arrives.");
            Add(l, "tip.colony.prod.smelter.metal", "Os fornos só fundem minério deste metal. O de outro metal sai da fundição e volta ao depósito de minério.", "Furnaces only smelt ore of this metal. Other ore leaves the smelter and goes back to the ore storage.");
            Add(l, "tip.colony.prod.foodtodirt", "Os fornos transformam 1 pedaço de planta do depósito de alimentos em 5 terras, que vão ao depósito de construção. A serapilheira só acende o forno e não é gasta. Não fundem minério.", "Furnaces turn 1 plant piece from the food storage into 5 soil, which goes to the building storage. Leaf litter only lights the furnace and is not used up. They smelt no ore.");
            Add(l, "tip.colony.prod.dirttostone", "Os fornos transformam 1 terra do depósito de construção em 5 pedras, que voltam ao depósito de construção. A serapilheira só acende o forno e não é gasta. Não fundem minério.", "Furnaces turn 1 soil from the building storage into 5 stones, which go back to the building storage. Leaf litter only lights the furnace and is not used up. They smelt no ore.");
            Add(l, "tip.colony.prod.reset", "Volta a fila do Trabalho à ordem padrão. Interruptores e limites não mudam.", "Puts the Work queue back in the default order. Switches and limits stay as they are.");
            Add(l, "tip.colony.prod.kind.auto", "A forja faz o equipamento que mais falta na colônia.", "The forge makes the equipment the colony needs most.");
            Add(l, "tip.colony.prod.kind", "A forja só faz este equipamento, enquanto faltar para alguma formiga ou o armazém dele tiver vaga.", "The forge only makes this equipment, while some ant lacks it or its storage has room.");
            Add(l, "tip.colony.prod.metal.auto", "A forja usa o melhor metal que tiver 2 barras.", "The forge uses the best metal with 2 bars available.");
            Add(l, "tip.colony.prod.stonetosand", "A ferreira põe 1 pedra na bigorna e a quebra em 5 areias, que vão ao depósito de areia. A forja não faz equipamento enquanto isso; escolher um equipamento volta ao normal.", "The smith puts 1 stone on the anvil and breaks it into 5 sand, which goes to the sand storage. The forge makes no equipment meanwhile; choosing an equipment goes back to normal.");
            Add(l, "tip.colony.prod.metal", "A forja só usa barras deste metal; sem 2 delas, espera.", "The forge only uses bars of this metal; without 2 of them, it waits.");
            Add(l, "tip.colony.route.reset", "Volta todos os recursos à ordem padrão, com os destinos ligados (menos o cogumelo para a rainha, que começa desligado).", "Puts every resource back in the default order, with all destinations on (except the mushroom to the queen, which starts off).");
            Add(l, "tip.colony.route.build", "Obra marcada, canteiro novo e teto da sala Gotas de Orvalho que pedem terra agora.", "Marked building work, new beds and the Dew Drops room roof that need soil now.");
            Add(l, "tip.colony.route.blockdepot", "Guarda a terra (e a pedra) no depósito de construção. Também vale para a terra da pilha de fora e para a sobra das obras.", "Stores soil (and stone) in the building depot. Also applies to soil from the outside pile and building leftovers.");
            Add(l, "tip.colony.route.dirtroom", "Leva a terra à área de resíduos no modo terra em areia e água. Também vale para a terra da pilha de fora.", "Takes soil to the waste area set to soil to sand and water. Also applies to soil from the outside pile.");
            Add(l, "tip.colony.route.nutrientdepot", "Guarda o nutriente comum pronto no depósito de nutrientes. Com ele antes da rainha, ela só come o comum que está guardado.", "Stores ready common nutrients in the nutrient depot. With it before the queen, she only eats the common ones that are stored.");
            Add(l, "tip.colony.route.kitchen", "Leva o nutriente comum às estações da cozinha que pedem. Com a cozinha antes do depósito, ela também tira o que está guardado.", "Takes common nutrients to the kitchen stations that need them. With the kitchen before the depot, it also takes what is stored.");
            Add(l, "tip.colony.route.kitchensand", "As estações da cozinha buscam a areia de cozinhar. Com a cozinha antes do depósito de areia, ela também tira o que está guardado.", "Kitchen stations fetch sand for cooking. With the kitchen before the sand depot, it also takes what is stored.");
            Add(l, "tip.colony.route.kitchenwater", "As estações da cozinha buscam a água de cozinhar. Com a cozinha antes do depósito de água, ela também tira o que está guardado.", "Kitchen stations fetch water for cooking. With the kitchen before the water depot, it also takes what is stored.");
            Add(l, "tip.colony.route.soilroomsand", "Leva a areia à área de resíduos no modo areia e água em terra fofa: a cavada vai direto e a guardada é buscada se a área vier antes do depósito.", "Takes sand to the waste area set to sand and water to loose soil: dug sand goes straight there, and stored sand is fetched if the area comes before the depot.");
            Add(l, "tip.colony.route.soilroomwater", "Leva a água à área de resíduos no modo areia e água em terra fofa, uma para cada areia que está lá. A guardada é buscada se a área vier antes do depósito.", "Takes water to the waste area set to sand and water to loose soil, one for each sand there. Stored water is fetched if the area comes before the depot.");
            Add(l, "tip.colony.route.sanddepot", "Guarda a areia cavada e a solta no depósito de areia. Desligado, ninguém o enche, mas o que está guardado continua saindo.", "Stores dug and loose sand in the sand depot. When off, nobody fills it, but what is stored still goes out.");
            Add(l, "tip.colony.route.waterdepot", "Enche o depósito de água com a água do mapa e a solta. Desligado, ninguém o enche, mas o que está guardado continua saindo.", "Fills the water depot with map and loose water. When off, nobody fills it, but what is stored still goes out.");
            Add(l, "tip.colony.route.queen", "Leva o nutriente comum à rainha, que o soma ao saldo. Desligada, ninguém a alimenta com o comum.", "Takes common nutrients to the queen, who adds them to the balance. When off, nobody feeds her common ones.");
            Add(l, "tip.colony.route.richdepot", "Guarda o nutriente melhor da cozinha no depósito de nutrientes. Com ele antes da rainha, ela só come o melhor que está guardado.", "Stores the kitchen's better nutrient in the nutrient depot. With it before the queen, she only eats the better ones that are stored.");
            Add(l, "tip.colony.route.richqueen", "Leva o nutriente melhor à rainha (vale 5 vezes o comum), mesmo com a rainha desligada na lista do nutriente comum. Desligada, ninguém a alimenta com o melhor.", "Takes the better nutrient to the queen (worth 5 common ones), even with the queen off in the common nutrient list. When off, nobody feeds her better ones.");
            Add(l, "tip.colony.route.mushroomqueen", "Leva o cogumelo luminoso guardado ou solto à rainha, que o come como 15 nutrientes. As marcas do pincel Cogumelo luminoso vêm antes. Começa desligado: ligado, sobram menos cogumelos para iluminar os túneis.", "Takes stored or loose glowing mushrooms to the queen, who eats each as 15 nutrients. Glowing mushroom brush marks come first. Starts off: when on, fewer mushrooms are left to light the tunnels.");
            Add(l, "tip.colony.queen.nest", "A rainha fica na sala dela e põe ovos.", "The queen stays in her room and lays eggs.");
            Add(l, "tip.colony.queen.choose", "Escolha o que a rainha faz: botar ovos ou trabalhar como uma das classes já liberadas.", "Choose what the queen does: lay eggs or work as one of the classes already unlocked.");
            Add(l, "tip.colony.queen.role", "A rainha trabalha como {0}, com o mesmo comportamento dessa classe (sem trabalho dela, faz o da operária). Respeita as seções paradas, mas não os limites. Fora da sala, não põe ovos.", "The queen works as a {0}, with the same behavior as that class (with nothing of its own to do, she does the worker's job). She respects stopped sections, but not limits. Outside her room, she lays no eggs.");
            Add(l, "tip.colony.section.dig", "Cavar a terra marcada e levá-la para fora.", "Dig the marked soil and carry it outside.");
            Add(l, "tip.colony.section.build", "Buscar terra na pilha de fora e montar as obras marcadas.", "Fetch soil from the outside pile and raise the marked structures.");
            Add(l, "tip.colony.section.harvest", "Cortar plantas de fora e levar os pedaços aos canteiros.", "Cut outside plants and carry the pieces to the beds.");
            Add(l, "tip.colony.section.queenfeed", "Levar o nutriente guardado até ela.", "Carry stored nutrient to her.");
            Add(l, "tip.colony.section.nursery", "Levar os ovos e cuidar das crias.", "Carry the eggs and tend the brood.");
            Add(l, "tip.colony.section.garden", "Montar canteiros, regar e cuidar do que brota.", "Build beds, water them and tend what sprouts.");
            Add(l, "tip.colony.section.dew", "Terra fofa no teto e cuidado das gotas.", "Loose soil on the ceiling and care of the drops.");
            Add(l, "tip.colony.section.waste", "Desmembrar os corpos (levar as partes é da sala de resíduos).", "Dismember the bodies (carrying the parts belongs to the waste room).");
            Add(l, "tip.colony.section.fooddepot", "Levar a planta cortada e a solta para o depósito. Parado, a planta vai direto aos canteiros.", "Carry cut and loose plants to the storage. Stopped, plants go straight to the beds.");
            Add(l, "tip.colony.section.blockdepot", "Levar a terra cavada e a da pilha de fora para o depósito. Parado, a terra vai ao canteiro ou ao despejo.", "Carry dug soil and soil from the outside pile to the storage. Stopped, soil goes to a bed or to the dump.");
            Add(l, "tip.colony.section.waterdepot", "Buscar água do mapa e a solta e guardá-la. Parado, a água só vai aos canteiros.", "Fetch water from the map and loose water and store it. Stopped, water only goes to the beds.");
            Add(l, "tip.colony.section.sanddepot", "Levar a areia cavada e a solta para o depósito. Parado, a areia vai ao despejo.", "Carry dug and loose sand to the storage. Stopped, sand goes to the dump.");
            Add(l, "tip.colony.section.mushroomdepot", "Guardar os cogumelos que a ordenha dos pulgões solta. Parado, eles ficam no chão.", "Store the mushrooms the aphid milking drops. Stopped, they stay on the ground.");
            Add(l, "tip.colony.section.litterdepot", "Levar a serapilheira cavada para o depósito. Parado, ela segue como terra.", "Carry dug leaf litter to the storage. Stopped, it goes on as soil.");
            Add(l, "tip.colony.section.nectardepot", "Guardar as gotas que as flores soltam. Parado, elas ficam no chão.", "Store the drops the flowers release. Stopped, they stay on the ground.");
            Add(l, "tip.colony.section.oredepot", "Levar o minério cavado para o depósito. Parado, ele fica onde foi cavado.", "Carry dug ore to the storage. Stopped, it stays where it was dug.");
            Add(l, "tip.colony.section.nutrientdepot", "Levar o nutriente pronto para o depósito. Parado, ele vai direto à rainha.", "Carry ready nutrients to the storage. Stopped, they go straight to the queen.");
            Add(l, "tip.colony.section.wasteroom", "Levar entulho, restos de cupim e terra para as áreas de resíduos. Parada, vão ao despejo.", "Carry rubble, termite remains and soil to the waste areas. Stopped, they go to the dump.");
            Add(l, "tip.colony.section.furnace", "Todo o trabalho nos fornos: construir, carregar, tirar as barras e levar minério e serapilheira à fundição. Parada, a fundidora faz o trabalho da comum.", "All work at the furnaces: building, loading, taking out bars and carrying ore and leaf litter to the smelter. Stopped, the smelter does the worker's job.");
            Add(l, "tip.colony.section.anvil", "Todo o trabalho nas bigornas: construir, carregar e forjar. Parada, a ferreira faz o trabalho da comum.", "All work at the anvils: building, loading and forging. Stopped, the smith does the worker's job.");
            Add(l, "tip.colony.section.kitchen", "Todo o trabalho nas estações: construir, carregar e cozinhar. Parada, a cozinheira faz o trabalho da comum.", "All work at the stations: building, loading and cooking. Stopped, the cook does the worker's job.");
            Add(l, "tip.colony.section.hospital", "Construir as camas e dar as doses às feridas. Parado, quem está na cama espera.", "Build the beds and give doses to the wounded. Stopped, those in bed wait.");
            Add(l, "tip.colony.section.fortify", "Levar terra, pedra ou barra às paredes marcadas pelo pincel Fortificar.", "Carry soil, stone or bars to the walls marked with the Fortify brush.");
            Add(l, "tip.colony.section.repair", "Levar areia aos blocos marcados pelo pincel Reparar.", "Carry sand to the blocks marked with the Repair brush.");
            Add(l, "tip.colony.section.leafroom", "Levar folhas à área de resíduos desse modo (da mão ou do depósito de alimentos) e cuidar delas até virarem nutriente.", "Carry leaves to waste areas of that mode (in hand or from the food storage) and tend them until they become nutrient.");
            Add(l, "tip.colony.section.soilroom", "Levar areia e água à área de resíduos desse modo, onde viram terra fofa.", "Carry sand and water to waste areas of that mode, where they become loose soil.");
            Add(l, "tip.colony.section.corpsecare", "A lixeira mexe nos corpos e restos das áreas de resíduos e acelera a decomposição.", "The midden worker turns over the bodies and scraps in the waste areas and speeds up decay.");
            Add(l, "tip.colony.section.cribs", "Levar folha e terra fofa aos berços em obra. Sem berço pronto, a rainha não põe ovos.", "Bring leaves and soft soil to the cribs being built. Without a finished crib, the queen lays no eggs.");
            Add(l, "tip.colony.section.desks", "Levar pedra e serapilheira às carteiras em obra da Escola.", "Bring stone and leaf litter to the School desks being built.");
            Add(l, "tip.colony.section.prey", "Arrancar pedaços de lagarta e minhoca mortas e levar à rainha, que os come como nutriente.", "Tear pieces off dead caterpillars and earthworms and bring them to the queen, who eats them as nutrients.");
            Add(l, "tip.colony.section.farm", "Construir as baias, encher os cochos e ordenhar os pulgões. Parada, a fazendeira faz o trabalho da comum e os pulgões só pingam água.", "Build the stalls, fill the troughs and milk the aphids. Stopped, the farmer does the worker's job and the aphids only drip water.");
            Add(l, "tip.colony.section.pickitems", "Recolher os itens soltos no chão (blocos quebrados, pedra, planta, água) e levá-los ao depósito do tipo ou ao destino de sempre. Parado, eles ficam no chão.", "Collect the loose items on the ground (broken blocks, stone, plants, water) and carry them to their storage or usual destination. Stopped, they stay on the ground.");
            Add(l, "tip.brush.dig", "Marque a terra que as escavadoras devem tirar.", "Mark the soil the diggers must remove.");
            Add(l, "tip.brush.collect", "Marque folhas, grama, serapilheira e água da superfície. Sem marca, ninguém coleta lá fora. A grama colhida volta a crescer.", "Mark surface leaves, grass, leaf litter and water. Without a mark, nobody collects outside. Harvested grass grows back.");
            Add(l, "tip.brush.build", "Marque células vazias para as formigas levantarem terra, até acima do solo.", "Mark empty cells for the ants to fill with soil, even above the ground.");
            Add(l, "tip.brush.repair", "Pinte as obras que quer manter. Bloco rachado ali recebe 1 areia e volta inteiro. A marca fica.", "Paint the structures you want to keep. A cracked block there gets 1 sand and is whole again. The mark stays.");
            Add(l, "tip.brush.glowmushroom", "Clique numa célula do túnel encostada na terra. Uma formiga leva até lá um cogumelo colhido dos pulgões e o planta; ele ilumina os túneis em volta. Para tirar um cogumelo, cave-o.", "Click a tunnel cell next to the soil. An ant brings a mushroom harvested from the aphids and plants it; it lights the tunnels around it. To remove a mushroom, dig it.");
            Add(l, "tip.st.repair", "Blocos marcados esperando areia: {0}. Reparados: {1}.", "Marked blocks waiting for sand: {0}. Repaired: {1}.");
            Add(l, "tip.menu.fortify", "Material das paredes que a chuva não derruba. Cada um é liberado na Evolução.", "Material for the walls the rain can't bring down. Each one unlocks in Evolution.");
            Add(l, "tip.brush.fortify", "Pinte as paredes que a chuva não pode derrubar. Terra batida: a água leva o triplo do tempo; pedra e metal não amolecem.", "Paint the walls the rain must not bring down. Packed soil: water takes three times as long; stone and metal don't soften.");
            Add(l, "tip.st.fortify", "Levando agora: {0}. Paredes marcadas esperando: {1}. Fortificadas: {2}.", "Bringing now: {0}. Marked walls waiting: {1}. Fortified: {2}.");
            Add(l, "tip.st.fortify.value0", "nada", "nothing");
            Add(l, "tip.st.fortify.value1", "terra", "soil");
            Add(l, "tip.st.fortify.value2", "pedra", "stone");
            Add(l, "tip.st.fortify.value3", "barras de cobre", "copper bars");
            Add(l, "tip.st.fortify.value4", "barras de ferro", "iron bars");
            Add(l, "tip.st.fortify.value5", "barras de ouro", "gold bars");
            Add(l, "brush.fortify.earth", "Terra batida", "Packed soil");
            Add(l, "brush.fortify.stone", "Pedra", "Stone");
            Add(l, "brush.fortify.copper", "Placa de cobre", "Copper plate");
            Add(l, "brush.fortify.iron", "Placa de ferro", "Iron plate");
            Add(l, "brush.fortify.gold", "Placa de ouro", "Gold plate");
            Add(l, "tip.st.mushroom.stock", "Cogumelos guardados: {0}. Eles vêm da ordenha dos pulgões na fazenda e ficam no depósito de cogumelos.", "Mushrooms stored: {0}. They come from milking the aphids on the farm and are kept in mushroom storage.");
            Add(l, "tip.brush.finger", "Clique num cupim para feri-lo. Clicar na rainha força um ovo. Clicar num bloco encostado no formigueiro o quebra na hora, e as formigas só levam o bloco solto.", "Click a termite to hurt it. Clicking the queen forces an egg. Clicking a block next to the anthill breaks it at once, and the ants just carry the loose block away.");
            Add(l, "tip.brush.finger.brush", "Fere cupins e, na rainha, força um ovo. Quebra os blocos sob o pincel encostados no formigueiro; cada um vira item solto.", "Hurts termites and, on the queen, forces an egg. Breaks the blocks under the brush next to the anthill; each becomes a loose item.");
            Add(l, "tip.brush.finger.free", "Fere cupins e, na rainha, força um ovo. Quebra tudo sob o pincel, menos a rocha-mãe; cada bloco vira item solto.", "Hurts termites and, on the queen, forces an egg. Breaks everything under the brush except bedrock; each block becomes a loose item.");
            Add(l, "tip.brush.whip", "Cada formiga na área perde 25% da vida e faz tudo 50% mais rápido por 10 s. Formiga muito ferida pode morrer. Recarga de 2 s.", "Each ant in the area loses 25% of its health and does everything 50% faster for 10 s. A badly hurt ant can die. 2 s cooldown.");
            Add(l, "tip.room.area", "Área: {0}/{1} células · salas: {2}/{3}.", "Area: {0}/{1} cells · rooms: {2}/{3}.");
            // Ficha da sala (REQ-206 etapa 7): clique do Dedo numa sala pintada.
            Add(l, "room.sheet.ok", "EM DIA", "ALL GOOD");
            Add(l, "room.sheet.smelter.title", "O QUE OS FORNOS FAZEM", "WHAT THE FURNACES MAKE");
            Add(l, "room.sheet.forge.title", "O QUE AS BIGORNAS FAZEM", "WHAT THE ANVILS MAKE");
            Add(l, "room.sheet.arealimit", "No limite: a área só cresce com melhorias na Evolução.", "At the limit: the area only grows with Evolution upgrades.");
            Add(l, "tip.room.area.full", "Sem área livre: apague uma parte ou compre mais área na Evolução.",
                "No free area: erase some or buy more area in Evolution.");
            Add(l, "tip.room.finished", "Sala pronta: produz no ritmo normal.", "Finished room: works at full pace.");
            Add(l, "tip.room.finished.depot", "Sala pronta: guarda com o bônus da Evolução.", "Finished room: stores with the Evolution bonus.");
            Add(l, "tip.room.unfinished", "Sala incompleta: produz a {0}%. Falta:", "Unfinished room: works at {0}%. Missing:");
            Add(l, "tip.room.unfinished.depot", "Sala incompleta: guarda sem o bônus da Evolução. Falta:", "Unfinished room: stores without the Evolution bonus. Missing:");
            Add(l, "tip.room.issue.dig", "cavar a sala", "dig the room");
            Add(l, "tip.room.issue.digging", "terminar a escavação marcada", "finish the marked digging");
            Add(l, "tip.room.issue.lining", "rebocar {0} paredes (obra das formigas)", "line {0} walls (ants' building work)");
            Add(l, "tip.room.issue.entrance", "estreitar a entrada: túneis de até {0} células", "narrow the entrance: tunnels up to {0} cells wide");
            Add(l, "tip.brush.queenroom", "Onde ela fica e põe os ovos.", "Where she stays and lays eggs.");
            Add(l, "tip.brush.nutrientroom", "O cultivo. As formigas montam canteiros (terra fofa, planta e água) e deles brotam os nutrientes.", "The farm. Ants build beds (loose soil, plant and water) and nutrients sprout from them.");
            Add(l, "tip.brush.nursery", "Onde ovos, larvas e pupas se desenvolvem. As formigas constroem berços nele (2 folhas e 1 terra fofa); cada berço pronto guarda 2 crias, até o limite das células livres.", "Where eggs, larvae and pupae develop. Ants build cribs in it (2 leaves and 1 loose soil); each finished crib holds 2 brood, up to the limit of its free cells.");
            Add(l, "tip.brush.waste", "Onde as formigas deixam entulho e restos para se decomporem.", "Where ants leave rubble and scraps to decompose.");
            Add(l, "tip.brush.waste.locked", "Liberado ao repelir o primeiro ataque de cupins.", "Unlocks when you repel the first termite attack.");
            Add(l, "tip.brush.foodstore", "Guarda os pedaços de planta cortados. Com ele, os canteiros e a sala de orvalho só recebem planta daqui.", "Keeps the cut plant pieces. With it, the beds and the dew room only get plants from here.");
            Add(l, "tip.brush.blockstore", "Guarda a terra cavada. Com ele, obras, canteiros e a sala de orvalho só usam a terra daqui.", "Keeps the dug soil. With it, builds, beds and the dew room only use the soil from here.");
            Add(l, "tip.brush.waterstore", "Guarda a água tirada do mapa. Com ele, os canteiros só são regados com a água daqui.", "Keeps the water taken from the map. With it, the beds are only watered with the water from here.");
            Add(l, "tip.brush.sandstore", "Guarda a areia cavada e a que sai da fazenda e dos resíduos. É a comida dos pulgões.", "Keeps the dug sand and the sand from the farm and the waste area. It is the aphids' food.");
            Add(l, "tip.brush.hospital", "1 cama a cada 12 células (3 pedras, 1 areia, 1 nutriente da rainha). Formiga morta em combate vem para cá e a médica a traz de volta com 3 doses.", "1 bed per 12 cells (3 stones, 1 sand, 1 queen nutrient). Ants killed in combat come here and the medic brings them back with 3 doses.");
            Add(l, "tip.hospital.status", "Camas: {0} prontas, {5} em obra ({1} ocupadas). Esperando cama: {2}. Esperando a médica: {3}. Voltaram: {4}.", "Beds: {0} ready, {5} being built ({1} taken). Waiting for a bed: {2}. Waiting for the medic: {3}. Came back: {4}.");
            Add(l, "tip.brush.kitchen", "As formigas constroem estações nela (3 pedras, 1 areia e 1 água) e misturam 1 areia, 1 água e 1 nutriente num nutriente melhor, que vale 5 na rainha e volta ao depósito de nutrientes.", "Ants build stations in it (3 stones, 1 sand and 1 water) and mix 1 sand, 1 water and 1 nutrient into a better nutrient, worth 5 to the queen, which goes back to the nutrient storage.");
            Add(l, "tip.kitchen.status", "Estações prontas: {0} de {1} · cozinhados: {2}.", "Stations ready: {0} of {1} · cooked: {2}.");
            Add(l, "tip.brush.nutrientstore", "Guarda o nutriente pronto; as formigas levam daqui à rainha. Sem ele, ou cheio, o nutriente vai direto à rainha.", "Keeps ready nutrients; ants take them from here to the queen. Without it, or when full, nutrients go straight to the queen.");
            Add(l, "tip.brush.mushroomstore", "Guarda os cogumelos luminosos que os pulgões dão na ordenha. O pincel Cogumelo luminoso busca os cogumelos daqui.", "Keeps the glowing mushrooms the aphids give when milked. The Glowing mushroom brush takes them from here.");
            Add(l, "tip.brush.litterstore", "Guarda as folhas secas e os gravetos miúdos coletados no bioma Serapilheira.", "Keeps the dry leaves and small twigs collected in the Leaf Litter biome.");
            Add(l, "tip.brush.nectarstore", "Guarda as gotas que as flores do Canteiro de flores, do lado oposto ao da Serapilheira, soltam no chão. Sem ele, as gotas ficam onde caíram.", "Keeps the drops that the flowers of the Flower Bed, on the side opposite the Leaf Litter, let fall. Without it, the drops stay where they fell.");
            Add(l, "tip.brush.orestore", "Guarda o cobre, o ferro e o ouro cavados dos veios. Sem ele, o minério fica onde foi cavado.", "Keeps the copper, iron and gold dug from the veins. Without it, the ore stays where it was dug.");
            Add(l, "tip.brush.smelter", "As formigas trazem minério e serapilheira; cada minério com uma serapilheira vira uma barra do mesmo metal em 20 s.", "Ants bring ore and leaf litter; each ore with one leaf litter becomes a bar of the same metal in 20 s.");
            Add(l, "tip.brush.forge", "As formigas trazem as barras; duas barras do mesmo metal viram, em 30 s, a ferramenta, a arma ou a armadura que mais falta (ou a escolhida na aba Produção do painel da colônia).", "Ants bring the bars; two bars of the same metal become, in 30 s, the tool, weapon or armor most needed (or the one chosen in the colony panel's Production tab).");
            Add(l, "tip.brush.armory", "A escavadora e a operária buscam aqui a ferramenta; soldado e cuspideira, a arma.", "Diggers and workers fetch their tool here; soldiers and spitters, their weapon.");
            Add(l, "tip.brush.wardrobe", "Soldado e cuspideira buscam aqui a armadura.", "Soldiers and spitters fetch their armor here.");
            Add(l, "tip.brush.farm", "As formigas constroem as baias (1 areia e 1 água), cada uma com um cocho de areia e um de água, e os pulgões nascem nelas. Sozinhos, só pingam água; ordenhados pela fazendeira, comem e dão areia, folhas, água e às vezes cogumelos luminosos.", "The ants build the stalls (1 sand and 1 water), each with a sand trough and a water trough, and the aphids are born in them. On their own they only drip water; milked by the farmer, they eat and give sand, leaves, water and sometimes glowing mushrooms.");
            Add(l, "tip.brush.school", "As cuidadoras ensinam a função nova às formigas pedidas na troca de classe. A aula só avança com quem cuida dentro da sala; a comum também ajuda, mais devagar.", "Nurses teach the new job to the ants picked for a class change. Lessons only advance while someone tends inside the room; workers help too, more slowly.");
            Add(l, "tip.brush.orestore.locked", "Compre a câmara Depósito de minério na Evolução.", "Buy the Ore storage chamber in Evolution.");
            Add(l, "tip.brush.smelter.locked", "Compre a câmara Fundição na Evolução.", "Buy the Smelter chamber in Evolution.");
            Add(l, "tip.brush.forge.locked", "Compre a câmara Forja na Evolução.", "Buy the Forge chamber in Evolution.");
            Add(l, "tip.brush.armory.locked", "Compre a câmara Armazém de ferramentas e armas na Evolução.", "Buy the Tools and weapons storage chamber in Evolution.");
            Add(l, "tip.brush.wardrobe.locked", "Compre a câmara Armazém de roupas e armaduras na Evolução.", "Buy the Clothing and armor storage chamber in Evolution.");
            Add(l, "tip.brush.locked", "Compre a câmara {0} na Evolução.", "Buy the {0} chamber in Evolution.");
            Add(l, "tip.brush.soldierpost", "Pinte na superfície, fora do formigueiro. Com a Prontidão do soldado, no aviso de ataque os soldados vêm esperar aqui e só saem quando um cupim chega perto.", "Paint it on the surface, outside the anthill. With Soldier readiness, on the attack warning soldiers come and wait here, leaving only when a termite gets close.");
            Add(l, "tip.brush.spitterpost", "Pinte na superfície, fora do formigueiro. Com a Prontidão da cuspideira, no aviso de ataque as cuspideiras esperam aqui e cospem nos cupins que chegam ao alcance.", "Paint it on the surface, outside the anthill. With Spitter readiness, on the attack warning spitters wait here and spit at the termites that come into range.");
            Add(l, "tip.post.noreadiness", "Ainda sem uso: compre {0} em Evolução.", "Not used yet: buy {0} in Evolution.");
            Add(l, "tip.post.ready", "No aviso e no ataque, esperam aqui. No posto agora: {0}.", "On the warning and during the attack, they wait here. On the post now: {0}.");
            Add(l, "tip.brush.farm.locked", "Compre a câmara Fazenda de pulgões na Evolução.", "Buy the Aphid farm chamber in Evolution.");
            Add(l, "tip.st.farm.paint", "Falta: pintar a fazenda (Ambientes > Fazenda de pulgões).", "Missing: paint the farm (Environments > Aphid farm).");
            Add(l, "tip.st.farm.nospot", "Falta: lugar para baia. A baia ocupa 3 × 2 células livres no meio da fazenda, com 1 livre em cima; cave a sala mais alta (1 baia a cada {0} células).", "Missing: room for a stall. A stall takes 3 × 2 free cells in the middle of the farm, with 1 free cell above it; dig the room taller (1 stall per {0} cells).");
            Add(l, "tip.st.farm.stall", "Falta: uma baia pronta ({0} areia e {1} água). Sem baia, nenhum pulgão nasce, come ou é ordenhado.", "Missing: a finished stall ({0} sand and {1} water). Without a stall, no aphid is born, eats or is milked.");
            Add(l, "tip.st.farm.breeding", "O primeiro pulgão nasce em {0} s.", "The first aphid is born in {0} s.");
            Add(l, "tip.st.farm.ok", "Pulgões: {0}/{1} em {2} baias; {3} cochos vazios.", "Aphids: {0}/{1} in {2} stalls; {3} empty troughs.");
            Add(l, "tip.st.farm.nofarmer", "Sem fazendeira, os pulgões só pingam água.", "Without a farmer, the aphids only drip water.");
            Add(l, "tip.st.school.paint", "Falta: pintar a Escola (Ambientes > Escola).", "Missing: paint the School (Environments > School).");
            Add(l, "tip.st.school.noslot", "Falta: espaço livre na Escola para as alunas.", "Missing: free space in the School for the students.");
            Add(l, "tip.st.school.notender", "{0} alunas esperando: sem cuidadora ou comum na sala, a aula não avança.", "{0} students waiting: with no nurse or worker in the room, lessons do not advance.");
            Add(l, "tip.st.school.notender.one", "{0} aluna esperando: sem cuidadora ou comum na sala, a aula não avança.", "{0} student waiting: with no nurse or worker in the room, lessons do not advance.");
            Add(l, "tip.st.school.ok", "Alunas: {0}/{1} vagas · carteiras: {2} prontas, {3} em obra.", "Students: {0}/{1} slots · desks: {2} ready, {3} being built.");
            Add(l, "tip.st.school.desk", "Falta: uma carteira pronta ({0} pedras e {1} serapilheira). Sem carteira, nenhuma aluna é chamada.", "Missing: a finished desk ({0} stones and {1} leaf litter). Without a desk, no student is called.");
            Add(l, "tip.st.depot.paint", "Falta: pintar o depósito (Ambientes > Depósito).", "Missing: paint the storage (Environments > Storage).");
            Add(l, "tip.st.depot.nospot", "Falta: espaço livre. Cave o depósito; qualquer célula vazia guarda um item.", "Missing: free space. Dig the storage; any empty cell holds one item.");
            Add(l, "tip.st.depot.ok", "Funcionando: {0} guardados, {1} vagas livres.", "Working: {0} stored, {1} free slots.");
            Add(l, "tip.brush.dew", "As formigas põem terra fofa e folhas no teto da sala, e dela pingam gotas de água para regar os canteiros.", "Ants place loose soil and leaves on the room's ceiling, and water drops fall from it to water the beds.");
            Add(l, "tip.card.nutrients", "A moeda das formigas novas. A rainha consome o que as formigas guardam na sala de nutrientes.", "The currency for new ants. The queen eats what the ants store in the nutrient room.");
            Add(l, "tip.card.nutrients.balance", "Saldo {0} N; a rainha preserva {1} N antes de pôr um ovo.", "Balance {0} N; the queen keeps {1} N in reserve before laying an egg.");
            Add(l, "tip.card.ants", "Vagas de adulta vêm da área escavada.", "Adult slots come from the dug area.");
            Add(l, "tip.card.ants.capacity", "Agora: {0} de {1} vagas; {2} crias em {3} vagas de berçário.", "Now: {0} of {1} slots; {2} brood in {3} nursery slots.");
            Add(l, "tip.role.worker", "Faz de tudo um pouco e corta plantas quando está sem outra tarefa.", "Does a bit of everything and cuts plants when it has no other task.");
            Add(l, "tip.role.carrier", "A mais rápida; leva o dobro por viagem, enche os depósitos e entrega o que está neles.", "The fastest; hauls twice as much per trip, fills the depots and delivers from them.");
            Add(l, "tip.role.cutter", "Corta as plantas da superfície na metade do tempo e as leva à sala de nutrientes.", "Cuts surface plants in half the time and takes them to the nutrient room.");
            Add(l, "tip.role.digger", "Cava a terra marcada na metade do tempo e a despeja fora.", "Digs the marked soil in half the time and dumps it outside.");
            Add(l, "tip.role.gardener", "Leva terra e água aos canteiros e cuida do cultivo.", "Brings soil and water to the beds and tends the farm.");
            Add(l, "tip.role.nurse", "Cuida das crias no berçário e leva os ovos para lá.", "Looks after the brood in the nursery and carries eggs there.");
            Add(l, "tip.role.soldier", "Combate os cupins e recolhe os corpos.", "Fights the termites and clears the bodies.");
            Add(l, "tip.role.spitter", "Cospe ácido nos cupins de longe, sem chegar perto da mordida deles.", "Spits acid at termites from afar, out of reach of their bite.");
            Add(l, "tip.role.midden", "Tira os corpos dos cupins, leva os itens soltos e abastece a área de resíduos.", "Clears termite bodies, hauls loose items and supplies the waste area.");
            Add(l, "tip.role.farmer", "Enche os cochos dos pulgões com areia e água e os ordenha na fazenda.", "Fills the aphids' troughs with sand and water and milks them on the farm.");
            Add(l, "tip.role.smelter", "Abastece a fundição com minério e serapilheira dos depósitos.", "Supplies the smelter with ore and litter from the depots.");
            Add(l, "tip.role.smith", "Sem ela, a forja não trabalha.", "Without one, the forge does not work.");
            Add(l, "tip.role.cook", "Constrói e carrega as estações da cozinha e cozinha o nutriente melhor.", "Builds and loads the kitchen stations and cooks the better nutrient.");
            Add(l, "tip.role.medic", "Leva as formigas mortas às camas do hospital e dá as doses de nutriente da rainha até elas voltarem; sem dose para dar, constrói as camas. Sem médica, quem está na cama espera.", "Takes dead ants to the hospital beds and gives them doses of the queen's nutrient until they come back; with no dose to give, builds the beds. Without a medic, those in bed wait.");
            Add(l, "tip.role.locked", "Bloqueada: libere o nó {0} em Evolução.", "Locked: unlock node {0} in Evolution.");
            Add(l, "tip.stance.defensive", "A rainha só se defende dos cupins que chegam perto.", "The queen only defends herself from termites that come close.");
            Add(l, "tip.stance.offensive", "A rainha vai atrás dos cupins para atacá-los.", "The queen goes after the termites to attack them.");
            Add(l, "tip.st.queen.paint", "Falta: pintar a sala da rainha (menu Ambientes).", "Missing: paint the queen room (Environments menu).");
            Add(l, "tip.st.queen.dig", "Falta: cavar a sala pintada, que ainda é terra maciça.", "Missing: dig out the painted room, which is still solid soil.");
            Add(l, "tip.st.queen.path", "Falta: ligar a sala da rainha ao resto do formigueiro por um túnel.", "Missing: connect the queen room to the rest of the anthill with a tunnel.");
            Add(l, "tip.st.queen.ok", "Sala pronta: a rainha está nela ({0} células).", "Room ready: the queen is in it ({0} cells).");
            Add(l, "tip.st.queen.going", "Sala pronta ({0} células): a rainha está indo para lá.", "Room ready ({0} cells): the queen is heading there.");
            Add(l, "tip.st.nutrient.paint", "Falta: pintar a sala de nutrientes (menu Ambientes).", "Missing: paint the nutrient room (Environments menu).");
            Add(l, "tip.st.nutrient.nobeds", "Sem canteiros ainda: as formigas montam um quando trazem terra fofa ao cavar. Nutrientes prontos: {0}.", "No beds yet: ants build one when they bring loose soil while digging. Nutrients ready: {0}.");
            Add(l, "tip.st.nutrient.nospot", "Falta: espaço para canteiro. Cave a sala com chão firme e 2 células de altura. Nutrientes prontos: {0}.", "Missing: room for a bed. Dig the room with solid floor and 2 cells of height. Nutrients ready: {0}.");
            Add(l, "tip.st.nutrient.ok", "Produzindo: {0} canteiros ({1} esperam planta, {2} esperam água, {3} brotando). Nutrientes prontos: {4}.", "Producing: {0} beds ({1} awaiting a plant, {2} awaiting water, {3} sprouting). Nutrients ready: {4}.");
            Add(l, "tip.st.nutrient.paused", "Colheita pausada: nenhum canteiro pede planta.", "Harvest paused: no bed needs a plant.");
            Add(l, "tip.st.nursery.paint", "Falta: pintar o berçário (menu Ambientes).", "Missing: paint the nursery (Environments menu).");
            Add(l, "tip.st.nursery.dig", "Falta: cavar o berçário; ainda não há vaga de cria.", "Missing: dig the nursery; there is no brood slot yet.");
            Add(l, "tip.st.nursery.ok", "Funcionando: {0} crias em {1} vagas · berços: {2} prontos, {3} em obra.", "Working: {0} brood in {1} slots · cribs: {2} ready, {3} being built.");
            Add(l, "tip.st.nursery.crib", "Falta: um berço pronto ({0} folhas e {1} terra fofa). A rainha só põe ovo com berço vago.", "Missing: a finished crib ({0} leaves and {1} loose soil). The queen only lays with a free crib.");
            Add(l, "tip.st.waste.paint", "Falta: pintar a área de resíduos (menu Ambientes).", "Missing: paint the waste area (Environments menu).");
            Add(l, "tip.st.waste.nospot", "Falta: espaço livre. Cave a área; qualquer célula vazia guarda um resíduo.", "Missing: free space. Dig the area; any empty cell holds one piece of waste.");
            Add(l, "tip.st.waste.ok", "Funcionando: {0} lugares livres, {1} resíduos se decompondo, {2} já depositados.", "Working: {0} free spots, {1} waste pieces decomposing, {2} already deposited.");
            Add(l, "tip.st.waste.mode", "O pincel pinta: {0}. Cada área guarda o próprio modo.", "The brush paints: {0}. Each area keeps its own mode.");
            Add(l, "waste.mode.remains", "Restos em folhas", "Scraps to leaves");
            Add(l, "waste.mode.leaves", "Folhas em água", "Leaves to water");
            Add(l, "waste.mode.dirt", "Terra em areia e água", "Soil to sand and water");
            Add(l, "waste.mode.nutrient", "Folhas em nutrientes", "Leaves to nutrients");
            Add(l, "waste.mode.nutrient.tip", "Pinte uma área e as formigas levam para lá as folhas que cortam (depois dos canteiros e do depósito de alimentos). Cada folha vira um bloco de nutriente depois de um tempo (1 folha, 1 bloco), sem canteiro nem água; as formigas levam o bloco à rainha, que o come.", "Paint an area and the ants carry the leaves they cut there (after the beds and the food storage). Each leaf turns into one nutrient block after a while (1 leaf, 1 block), with no bed or water; the ants carry the block to the queen, who eats it.");
            Add(l, "tip.st.leafroom.paint", "Falta: pintar a sala de folhas (menu Ambientes, Resíduos).", "Missing: paint the leaf room (Environments menu, Waste).");
            Add(l, "tip.st.leafroom.ok", "Funcionando: {0} lugares livres, {1} blocos de nutriente já feitos de folhas.", "Working: {0} free spots, {1} nutrient blocks already made from leaves.");
            Add(l, "waste.mode.soil", "Areia e água em terra fofa", "Sand & water to loose soil");
            Add(l, "waste.mode.soil.tip", "Pinta uma área para areia e água: as formigas trazem a areia (a cavada, a solta e a do depósito de areia) e a água (a solta e a do depósito de água), e cada 1 areia com 1 água vira 1 terra fofa depois de um tempo. A terra fofa sai como item solto e vai aos canteiros, à obra, ao depósito de construção ou ao despejo.", "Paints an area for sand and water: ants bring sand (dug, loose and from sand storage) and water (loose and from water storage), and each 1 sand with 1 water turns into 1 loose soil after a while. The loose soil comes out as a loose item and goes to the beds, construction, construction storage or the dump.");
            Add(l, "tip.st.soilroom.paint", "Falta: pintar a área de areia e água em terra fofa (menu Ambientes, Resíduos).", "Missing: paint the sand and water to loose soil area (Environments menu, Waste).");
            Add(l, "tip.st.soilroom.ok", "Funcionando: {0} lugares livres, {1} areias e {2} águas esperando, {3} terras fofas já feitas.", "Working: {0} free spots, {1} sand and {2} water waiting, {3} loose soil already made.");
            Add(l, "waste.mode.remains.tip", "Pinta uma área para entulho e restos de cupim. O entulho some; os restos viram folhas, que as formigas levam ao depósito de alimentos ou aos canteiros.", "Paints an area for rubble and termite scraps. Rubble disappears; scraps become leaves, which the ants carry to food storage or to the beds.");
            Add(l, "waste.mode.leaves.tip", "Pinta uma área só para restos de cupim. As folhas deles ficam na área e viram água (1 folha, 1 água). A água vai ao depósito de água ou aos canteiros.", "Paints an area only for termite scraps. Their leaves stay in the area and turn into water (1 leaf, 1 water). The water goes to water storage or to the beds.");
            Add(l, "waste.mode.dirt.tip", "Pinta uma área só para terra: as formigas trazem a terra solta de fora e a cavada que iria ao despejo, e ela vira areia e água (1 terra, 1 areia e 1 água). A areia vai ao depósito de areia (ou ao despejo); a água, ao depósito de água ou aos canteiros.", "Paints an area only for soil: ants bring loose soil from outside and dug soil that would go to the dump, and it turns into sand and water (1 soil, 1 sand and 1 water). The sand goes to sand storage (or the dump); the water to water storage or to the beds.");
            Add(l, "tip.st.dew.paint", "Falta: pintar a sala (menu Ambientes).", "Missing: paint the room (Environments menu).");
            Add(l, "tip.st.dew.soil", "Etapa 1 de 3: levar terra fofa ({0} pontos). As formigas a tiram da pilha de fora ou do que cavam.", "Step 1 of 3: bringing loose soil ({0} spots). Ants take it from the pile outside or from what they dig.");
            Add(l, "tip.st.dew.leaf", "Etapa 2 de 3: levar folhas ({0} pontos). Cortadeiras e jardineiras as cortam; é preciso haver plantas na superfície.", "Step 2 of 3: bringing leaves ({0} spots). Cutters and gardeners cut them; there must be plants on the surface.");
            Add(l, "tip.st.dew.ok", "Produzindo: etapa 3 de 3, a sala pinga água. Gotas até agora: {0}.", "Producing: step 3 of 3, the room drips water. Drops so far: {0}.");
            Add(l, "tip.st.dew.next", "Produzindo: próxima gota em {0} s, uma em cada folha ({1} folhas). Jardineiras ao lado das folhas aceleram. Gotas até agora: {2}.", "Producing: next drop in {0} s, one under each leaf ({1} leaves). Gardeners next to the leaves speed it up. Drops so far: {2}.");
            Add(l, "tip.st.dew.full", "Cheia: a gota está pronta e cai assim que as formigas levarem água da sala para os canteiros ou para o depósito de água.", "Full: the drop is ready and falls as soon as the ants carry water from the room to the beds or the water storage.");
            Add(l, "tip.st.dew.stale", "Ajustando: a sala mudou de forma. As formigas tiram {0} peça(s) de terra fofa ou folha fora do lugar antes de voltar a pingar.", "Adjusting: the room changed shape. The ants are removing {0} misplaced piece(s) of loose soil or leaf before it drips again.");
            Add(l, "tip.st.dew.paused", "Parada: a seção Gotas de Orvalho está desligada no painel da colônia.", "Stopped: the Dew Drops section is turned off in the colony panel.");
            Add(l, "tip.st.dew.nospot", "Falta: espaço para a terra fofa. Cave a sala com pelo menos 4 células de altura.", "Missing: room for the loose soil. Dig the room at least 4 cells high.");
            Add(l, "tip.st.breed.paused", "Rainha pausada: nenhum ovo novo.", "Queen paused: no new eggs.");
            Add(l, "tip.st.breed.noqueenroom", "Falta: pintar e cavar a sala da rainha.", "Missing: paint and dig the queen room.");
            Add(l, "tip.st.breed.queenout", "A rainha está fora da sala dela.", "The queen is outside her room.");
            Add(l, "tip.st.breed.nonursery", "Falta: pintar e cavar um berçário.", "Missing: paint and dig a nursery.");
            Add(l, "tip.st.breed.nurseryfull", "Berçário cheio: amplie-o.", "Nursery full: expand it.");
            Add(l, "tip.st.breed.nocrib", "Falta: um berço pronto no berçário.", "Missing: a finished crib in the nursery.");

            Add(l, "tip.st.breed.expand", "Sem vaga de adulta: cave mais formigueiro.", "No adult slot: dig more anthill.");
            Add(l, "tip.st.breed.resources", "Esperando nutrientes (reserva mínima de {0} N).", "Waiting for nutrients (minimum reserve of {0} N).");
            Add(l, "tip.st.breed.next", "Produzindo: próximo ovo em {0} s.", "Producing: next egg in {0} s.");

            // ---------------------------------------------------------------- menu do ESC e configurações
            Add(l, "pause.title", "MENU", "MENU");
            Add(l, "pause.resume", "CONTINUAR", "CONTINUE");
            Add(l, "pause.settings", "CONFIGURAÇÕES", "SETTINGS");
            Add(l, "pause.save", "SALVAR PARTIDA", "SAVE GAME");
            Add(l, "pause.load", "CARREGAR PARTIDA", "LOAD GAME");
            Add(l, "pause.mainmenu", "MENU PRINCIPAL", "MAIN MENU");
            Add(l, "pause.quit", "SAIR DO JOGO", "QUIT GAME");
            Add(l, "pause.quitnote", "SAIR SÓ FECHA O JOGO COMPILADO", "QUIT ONLY CLOSES THE BUILT GAME");
            Add(l, "settings.master", "VOLUME GERAL", "MASTER VOLUME");
            Add(l, "settings.music", "MÚSICA", "MUSIC");
            Add(l, "settings.sfx", "EFEITOS SONOROS", "SOUND EFFECTS");
            Add(l, "settings.vfx", "EFEITOS VISUAIS", "VISUAL EFFECTS");
            Add(l, "settings.bloom", "BRILHO (BLOOM)", "BLOOM");
            Add(l, "settings.fullscreen", "TELA CHEIA", "FULLSCREEN");
            Add(l, "settings.resolution", "RESOLUÇÃO", "RESOLUTION");
            Add(l, "settings.vsync", "VSYNC", "VSYNC");
            Add(l, "settings.fps", "LIMITE DE FPS", "FPS LIMIT");
            Add(l, "settings.stats", "MOSTRAR FPS E TEMPO", "SHOW FPS AND TIME");
            Add(l, "settings.language", "IDIOMA", "LANGUAGE");
            Add(l, "settings.blockbuild", "BLOQUEAR OBRA EM SALAS", "BLOCK BUILDING ON ROOMS");
            Add(l, "settings.unreachable", "DESTACAR INALCANÇÁVEIS", "HIGHLIGHT UNREACHABLE");
            Add(l, "settings.title", "CONFIGURAÇÕES", "SETTINGS");
            Add(l, "settings.defaults", "PADRÃO", "DEFAULT");
            Add(l, "settings.native", "NATIVA", "NATIVE");
            Add(l, "settings.nolimit", "SEM LIMITE", "NO LIMIT");
            Add(l, "settings.vfx.full", "COMPLETO", "FULL");
            Add(l, "settings.vfx.reduced", "REDUZIDO", "REDUCED");
            Add(l, "settings.vfx.off", "DESLIGADO", "OFF");

            // ---------------------------------------------------------------- tela de evolução
            Add(l, "tree.title", "EVOLUÇÃO DA COLÔNIA", "COLONY EVOLUTION");
            Add(l, "tree.tab.hive", "FORMIGUEIRO", "ANTHILL");
            Add(l, "tree.tab.queen", "RAINHA E CLASSES", "QUEEN AND CLASSES");
            Add(l, "tree.unlock", "DESBLOQUEAR", "UNLOCK");
            Add(l, "tree.unlock.cost", "DESBLOQUEAR · {0} N", "UNLOCK · {0} N");
            Add(l, "tree.acquired", "ADQUIRIDO", "ACQUIRED");
            Add(l, "tree.available", "DISPONÍVEL", "AVAILABLE");
            Add(l, "tree.selected", "SELECIONADO", "SELECTED");
            Add(l, "tree.locked", "BLOQUEADO", "LOCKED");
            Add(l, "tree.soon", "EM BREVE", "COMING SOON");
            Add(l, "tree.requires", "REQUISITO: {0}", "REQUIREMENT: {0}");
            Add(l, "tree.requires.cost", "REQUISITO: {0}  ·  CUSTO: {1} N", "REQUIREMENT: {0}  ·  COST: {1} N");
            Add(l, "tree.none", "NENHUM", "NONE");
            Add(l, "tree.and", "E", "AND");
            Add(l, "tree.firstraid", "PRIMEIRO ATAQUE DE CUPINS", "FIRST TERMITE ATTACK");
            Add(l, "tree.branch.hive.cultivation", "CULTIVO", "CULTIVATION");
            Add(l, "tree.branch.hive.nursery", "BERÇÁRIO", "NURSERY");
            Add(l, "tree.branch.hive.storage", "DEPÓSITO", "STORAGE");
            Add(l, "tree.branch.hive.waste", "RESÍDUOS", "WASTE");
            Add(l, "tree.branch.hive.dew", "ORVALHO", "DEW");
            Add(l, "tree.branch.hive.works", "OBRA", "WORKS");
            Add(l, "tree.branch.hive.outside", "EXTERIOR", "OUTSIDE");
            Add(l, "tree.branch.hive.defense", "DEFESA", "DEFENSE");
            Add(l, "tree.root.hive", "CÂMARA REAL", "ROYAL CHAMBER");
            // Formigueiro em níveis (documento 46): nível do formigueiro e nome de cada domínio (coluna).
            Add(l, "tree.tier", "NÍVEL {0}", "LEVEL {0}");
            Add(l, "domain.farm", "FAZENDA", "FARM");
            Add(l, "domain.foraging", "COLETA", "FORAGING");
            Add(l, "domain.cultivation", "CULTIVO", "CULTIVATION");
            Add(l, "domain.dew", "ORVALHO", "DEW");
            Add(l, "domain.nursery", "BERÇÁRIO", "NURSERY");
            Add(l, "domain.queen", "RAINHA", "QUEEN");
            Add(l, "domain.ants", "FORMIGAS", "ANTS");
            Add(l, "domain.common", "OPERÁRIA", "WORKER");
            Add(l, "domain.works", "OBRA", "WORKS");
            Add(l, "domain.digging", "ESCAVAÇÃO", "DIGGING");
            Add(l, "domain.storage", "DEPÓSITOS", "STORAGE");
            Add(l, "domain.waste", "RESÍDUOS", "WASTE");
            Add(l, "domain.guard", "GUARDA", "GUARD");
            Add(l, "domain.ores", "MINÉRIOS", "ORES");
            Add(l, "domain.forge", "FORJA", "FORGE");
            Add(l, "domain.spit", "CUSPIDEIRA", "SPITTER");
            Add(l, "domain.blocks", "BLOCOS", "BLOCKS");
            Add(l, "domain.school", "ESCOLA", "SCHOOL");
            Add(l, "domain.kitchen", "COZINHA", "KITCHEN");
            Add(l, "domain.hospital", "HOSPITAL", "HOSPITAL");
            Add(l, "tree.recenter", "CENTRALIZAR", "RECENTER");
            Add(l, "tree.search", "BUSCAR: NOME OU EFEITO", "SEARCH: NAME OR EFFECT");
            Add(l, "tree.search.none", "NADA ACHADO", "NOTHING FOUND");
            // Lista da busca do EXPLORAR e modos da tela (REQ-206, etapa 5).
            Add(l, "tree.search.header", "{0} ACHADOS · {1} PARA COMPRAR", "{0} FOUND · {1} TO BUY");
            Add(l, "tree.search.hidden", "+{0} OCULTOS (FALTA REQUISITO)", "+{0} HIDDEN (MISSING REQUIREMENT)");
            Add(l, "tree.search.bought", "COMPRADO", "BOUGHT");
            Add(l, "tree.search.locked", "FECHADO", "LOCKED");
            Add(l, "tree.mode.upgrades", "LISTA", "LIST");
            Add(l, "tree.mode.explore", "GRÁFICO", "GRAPH");
            Add(l, "tree.filter.all", "TUDO", "ALL");
            Add(l, "tree.filter.new", "NOVO", "NEW");
            Add(l, "tree.filter.area", "ÁREA", "AREA");
            Add(l, "tree.filter.speed", "RAPIDEZ", "SPEED");
            Add(l, "tree.filter.load", "CARGA", "LOAD");
            Add(l, "tree.filter.economy", "ECONOMIA", "ECONOMY");
            Add(l, "tree.filter.combat", "COMBATE", "COMBAT");
            Add(l, "tree.row.new", "NOVO", "NEW");
            Add(l, "tree.upgrades.empty", "NADA PARA COMPRAR COM ESSE FILTRO", "NOTHING TO BUY WITH THIS FILTER");
            Add(l, "tree.seeintree", "VER NA ÁRVORE", "SEE IN TREE");
            Add(l, "tree.depth", "PROFUNDIDADE {0}", "DEPTH {0}");
            Add(l, "tree.ring.closed", "TERRA NÃO ESCAVADA: ABRE NA PROFUNDIDADE {0}", "UNDUG SOIL: OPENS AT DEPTH {0}");
            Add(l, "tree.kind.chamber", "CÂMARA", "CHAMBER");
            Add(l, "tree.kind.gallery", "GALERIA", "GALLERY");
            Add(l, "tree.level", "NV {0}/{1}", "LV {0}/{1}");
            Add(l, "tree.level.open", "NV {0}", "LV {0}");
            Add(l, "tree.value", "TOTAL {0} → {1}", "TOTAL {0} → {1}");
            Add(l, "tree.value.full", "TOTAL {0} (COMPLETA)", "TOTAL {0} (COMPLETE)");
            Add(l, "tree.milestone", "MARCO NO NV {0}", "MILESTONE AT LV {0}");
            Add(l, "tree.cost", "CUSTO: {0} N", "COST: {0} N");
            Add(l, "tree.cost.levels", "+{0} NV: {1} N", "+{0} LV: {1} N");
            Add(l, "tree.fiveraids", "5 ATAQUES VENCIDOS", "5 ATTACKS SURVIVED");
            Add(l, "tree.fiftyadults", "50 ADULTAS", "50 ADULTS");
            Add(l, "buy.owned", "JÁ COMPRADO", "ALREADY BOUGHT");
            Add(l, "buy.missing", "FALTA UM PRÉ-REQUISITO", "A PREREQUISITE IS MISSING");
            Add(l, "buy.soon", "EM BREVE", "COMING SOON");
            Add(l, "buy.insufficient", "NUTRIENTES INSUFICIENTES", "NOT ENOUGH NUTRIENTS");
            Add(l, "buy.raid", "LIBERA DEPOIS DO PRIMEIRO ATAQUE DE CUPINS", "UNLOCKS AFTER THE FIRST TERMITE ATTACK");
            Add(l, "buy.depth", "PROFUNDIDADE INSUFICIENTE PARA ESTE NÍVEL", "NOT ENOUGH DEPTH FOR THIS LEVEL");
            Add(l, "buy.done", "COMPRADO", "BOUGHT");
            string[] branchPt = { "RAINHA", "OPERÁRIA", "CARREGADORA", "CORTADEIRA", "ESCAVADORA", "JARDINEIRA", "CUIDADORA", "SOLDADO" };
            string[] branchEn = { "QUEEN", "WORKER", "CARRIER", "CUTTER", "DIGGER", "GARDENER", "NURSE", "SOLDIER" };
            for (int i = 0; i < branchPt.Length; i++)
                Add(l, "tree.branch." + ((QueenBranch)i).ToString().ToLowerInvariant(), branchPt[i], branchEn[i]);

            // ---------------------------------------------------------------- partida: salvar, carregar, fim de jogo
            Add(l, "save.loaded", "Partida carregada ({0}).", "Game loaded ({0}).");
            Add(l, "save.saved", "Partida salva ({0}).", "Game saved ({0}).");
            Add(l, "save.autosaved", "Salvo automaticamente ({0}).", "Autosaved ({0}).");
            Add(l, "save.failsave", "Falha ao salvar: {0}", "Failed to save: {0}");
            Add(l, "save.failload", "Falha ao carregar: {0}", "Failed to load: {0}");
            Add(l, "save.none", "Nenhum save encontrado.", "No save found.");
            Add(l, "save.othermode", "O save é de outro tipo de mapa.", "The save is from another map type.");
            Add(l, "save.otherworld", "O save é de um mundo {0}x{1}; o atual é {2}x{3}.", "The save is from a {0}x{1} world; the current one is {2}x{3}.");
            Add(l, "gameover.title", "GAME OVER", "GAME OVER");
            Add(l, "gameover.body", "Os cupins mataram a rainha.\nTempo de partida: {0}", "The termites killed the queen.\nMatch time: {0}");
            Add(l, "gameover.load", "Carregar o último save", "Load the last save");
            Add(l, "gameover.new", "Novo mapa", "New map");

            // ---------------------------------------------------------------- tutorial guiado (REQ-182)
            Add(l, "tutorial.title.welcome", "Bem-vindo ao formigueiro", "Welcome to the anthill");
            Add(l, "tutorial.title.farewell", "Por sua conta", "On your own");
            Add(l, "tutorial.start", "Começar", "Start");
            Add(l, "tutorial.explore", "Explorar", "Explore");
            Add(l, "tutorial.skip", "Pular tutorial", "Skip tutorial");
            Add(l, "tutorial.objective", "Ver objetivo", "Show objective");
            Add(l, "tutorial.status.count", "Progresso: {0}/{1}", "Progress: {0}/{1}");
            Add(l, "tutorial.welcome", "Uma rainha e seis operárias acabaram de chegar e ainda não há formigueiro: você vai construí-lo. Você não controla cada formiga: marca onde cavar, o que coletar e para que serve cada sala, e elas fazem o resto. Mova a vista com WASD ou as setas e use a roda do mouse para o zoom. Se se perder, o botão Ver objetivo leva você à tarefa atual.",
                "A queen and six workers have just arrived and there is no anthill yet: you will build it. You don't control each ant: you mark where to dig, what to collect and what each room is for, and they do the rest. Move the view with WASD or the arrow keys and use the mouse wheel to zoom. If you get lost, the Show objective button takes you to the current task.");
            Add(l, "tutorial.finger.title", "O Dedo",
                "The Finger");
            Add(l, "tutorial.finger", "Com poucas formigas, você ajuda com o próprio dedo. Abra FERRAMENTAS, escolha o Dedo e clique na terra logo abaixo da rainha para quebrar blocos.",
                "With few ants, you help with your own finger. Open TOOL, pick the Finger and click the soil right below the queen to break blocks.");
            Add(l, "tutorial.whip.title", "O chicote",
                "The whip");
            Add(l, "tutorial.whip", "Embaixo do Dedo, em FERRAMENTAS, fica o Chicote. Clique sobre as formigas: cada uma perde 25% da vida, mas faz tudo 50% mais rápido por 10 segundos. Formiga muito ferida morre com o golpe. Chicoteie as operárias perto da rainha.",
                "Below the Finger, in TOOL, is the Whip. Click on the ants: each one loses 25% of its health but does everything 50% faster for 10 seconds. A badly hurt ant dies from the blow. Whip the workers near the queen.");
            Add(l, "tutorial.profession.title", "Função da rainha",
                "The queen's job");
            Add(l, "tutorial.profession", "Sem sala própria, a rainha pode trabalhar como as outras formigas. Abra o menu RAINHA (no menu Colônia, à esquerda) e, em Ocupação, troque Botar ovos por Operária: ela passa a cavar e coletar junto com as operárias.",
                "Without a room of her own, the queen can work like the other ants. Open the QUEEN menu (in the Colony menu, on the left) and, under Occupation, change Lay eggs to Worker: she starts digging and collecting with the workers.");
            Add(l, "tutorial.dig.title", "Cavar",
                "Digging");
            Add(l, "tutorial.dig", "Cavar muito é trabalho das formigas. Escolha o pincel Cavar e arraste sobre a terra, a partir do buraco, para marcar um túnel e uma câmara. O botão direito desmarca.",
                "Digging a lot is the ants' job. Pick the Dig brush and drag over the soil, starting at the hole, to mark a tunnel and a chamber. The right button unmarks.");
            Add(l, "tutorial.leafroom.title", "Sala de folhas",
                "Leaf room");
            Add(l, "tutorial.leafroom", "As folhas viram comida numa sala. Abra AMBIENTES, depois RESÍDUOS, escolha \"Folhas em nutrientes\" e pinte uma parte da câmara já cavada. O botão direito apaga a pintura.",
                "Leaves turn into food in a room. Open ENVIRONMENTS, then WASTE, pick \"Leaves to nutrients\" and paint part of the chamber you already dug. The right button erases the paint.");
            Add(l, "tutorial.collect.title", "Coletar grama",
                "Collect grass");
            Add(l, "tutorial.collect", "As formigas só buscam na superfície o que você marca. Em ORDENS, escolha Coletar e pinte a grama do chão: elas a cortam e levam as folhas para a sala de folhas.",
                "Ants only fetch on the surface what you mark. In ORDERS, pick Collect and paint the grass on the ground: they cut it and carry the leaves to the leaf room.");
            Add(l, "tutorial.firstnutrient.title", "Primeiro nutriente",
                "First nutrient");
            Add(l, "tutorial.firstnutrient", "Com uma formiga cuidando, cada folha vira um nutriente em 30 segundos. Depois uma formiga o leva à rainha, que o come. Nutrientes pagam os ovos e a Evolução. Espere o primeiro chegar.",
                "With an ant tending it, each leaf becomes a nutrient in 30 seconds. Then an ant carries it to the queen, who eats it. Nutrients pay for eggs and for Evolution. Wait for the first one to arrive.");
            Add(l, "tutorial.priority.title", "Ordem do trabalho",
                "Job order");
            Add(l, "tutorial.priority", "Abra COLÔNIA no menu Colônia e vá à aba TRABALHO. As formigas livres preenchem a linha de cima antes de ir para a de baixo, e a Escavação está perto do fim. Use as setas à esquerda para subir a Escavação: o túnel que você marcou sai mais rápido.",
                "Open COLONY in the Colony menu and go to the WORK tab. Free ants fill the row above before moving to the one below, and Digging is near the bottom. Use the arrows on the left to move Digging up: the tunnel you marked gets dug faster.");
            Add(l, "tutorial.queenroom.title", "Sala da rainha",
                "Queen room");
            Add(l, "tutorial.queenroom", "Formigas novas nascem de ovos, e a rainha só bota dentro da sala dela. Em AMBIENTES, pinte a Sala da rainha numa câmara cavada. Para botar, ela precisa voltar a Botar ovos no painel da colônia, de nutrientes (cada ovo custa alguns) e de um berçário, liberado na Evolução: lá o ovo vira larva, pupa e formiga adulta.",
                "New ants hatch from eggs, and the queen only lays inside her room. In ENVIRONMENTS, paint the Queen room in a dug chamber. To lay, she needs to be set back to Lay eggs in the colony panel, nutrients (each egg costs some) and a nursery, unlocked in Evolution: there the egg becomes a larva, a pupa and an adult ant.");
            Add(l, "tutorial.farewell", "O formigueiro tem o básico: túneis, comida e a sala da rainha. Para ter formigas novas, compre o Berçário na Evolução, pinte-o e volte a rainha para Botar ovos. Os cupins atacam quando a colônia cresce. Na dúvida, o glossário (botão ? embaixo) explica tudo.", "The anthill has the basics: tunnels, food and the queen's room. To get new ants, buy the Nursery in Evolution, paint it and set the queen back to Lay eggs. Termites attack as the colony grows. When in doubt, the glossary (? button below) explains everything.");

            AddQueenNodes(l);
            AddHiveNodes(l);
            AddUpgradeNodes(l);
            AddGlossary(l);
            return l;
        }

        // Inglês dos nós da árvore da rainha, na ordem de QueenNode; o português vem de QueenTree (não repete aqui).
        static readonly (string Name, string Effect)[] QueenEn =
        {
            ("Initial laying", "With the nursery ready, the queen lays 1 egg every 18 s"),
            ("Faster laying", "The queen lays an egg every 12 s instead of 18 s"),
            ("Batch laying", "Up to 3 eggs per laying, if there is food and nursery space"),
            ("Worker", "Does every basic task in the colony"),
            ("Larger load", "Workers carry 3 plant pieces instead of 2 and 4 soil instead of 3"),
            ("Fast movement", "Workers walk 25% faster"),
            ("Rescuing nestmates", "Workers rescue buried nestmates near the tunnel edge"),
            ("Carrier", "New class: carries 4 plant pieces per trip and walks 17% faster than a worker"),
            ("Bigger loads", "Carriers carry 6 plant pieces instead of 4"),
            ("Cooperative transport", "Two carriers carry a big piece together"),
            ("Carrier speed", "Carriers walk 25% faster"),
            ("Cutter", "New class: cuts plants 2× faster than a worker"),
            ("Bigger cuts", "Cutters cut 33% faster"),
            ("Digger", "New class: digs 2× faster than a worker and carries 6 soil per trip"),
            ("Wider removal", "Diggers dig 50% faster and carry 9 soil instead of 6"),
            ("Rock breaking", "Diggers can break rock"),
            ("Gardener", "New class: tends the beds and covers an area 50% larger than a worker"),
            ("Quick fungus", "Beds tended by gardeners are ready 30% faster"),
            ("Fungus transplant", "Gardeners set up new beds in half the time"),
            ("Nurse", "New class: tends the brood 33% faster than a worker"),
            ("Batch feeding", "Nurses tend 8 brood at once instead of 4"),
            ("Brood rescue", "In danger, nurses carry the brood away, 2 per trip"),
            ("Soldier", "New class, after the first termite attack: fights with 3× a worker's damage and health"),
            ("Strong mandibles", "Soldiers deal 50% more damage"),
            ("Tough carapace", "Soldiers have 50% more health"),
            ("Containment", "Soldiers push termites back every 3 s"),
            ("Spitter", "New class, after the first termite attack: spits acid at termites up to 8 cells away"),
            ("Midden worker", "New class, after the first termite attack: clears bodies, hauls loose items and supplies the waste area before anything else"),
            ("Farmer", "New class, with the aphid farm: fills the sand and water troughs and milks the aphids, which then give sand, leaves and water"),
            ("Smelter", "New class, with the smelter and rock breaking: supplies the smelter with ore and litter"),
            ("Smith", "New class, with the forge: without a smith, the forge does not work"),
            ("Cook", "New class, with the kitchen: builds and loads the stations and cooks sand, water and nutrient into the better nutrient"),
            ("Medic", "New class, with the hospital: takes the dead to the beds and treats them with the queen's nutrient until they come back"),
        };

        // Inglês dos nós da árvore do formigueiro, na ordem de HiveTreeInfo.All.
        static readonly (string Name, string Effect)[] HiveEn =
        {
            ("Initial cultivation", "Unlocks the nutrient room, where beds turn plants into nutrients"),
            ("Bed rows", "Beds produce 30% faster"),
            ("Preparation area", "Unlocks an area where ants chop plants and keep a reserve for the beds"),
            ("Rich plants", "Each plant yields 20% more nutrients"),
            ("Bed reserve", "Ants bring the prepared reserve to beds that are running low"),
            ("Initial nursery", "Unlocks the nursery: without it, the queen lays no eggs"),
            ("Rearing beds", "Larvae grow 25% faster"),
            ("Maturation area", "Pupae become adults 25% faster"),
            ("Snug nursery", "The nursery holds 50% more brood in the same space"),
            ("Initial storage", "Unlocks the food storage to keep plants"),
            ("Tall piles", "Storages hold 50% more in the same space"),
            ("Room for big loads", "Storages keep big pieces whole"),
            ("Waste area", "Unlocks the waste area, where scraps and bodies go"),
            ("Accelerated decomposition", "Waste disappears 2× faster"),
        };

        static void AddQueenNodes(List<Entry> l)
        {
            for (int i = 0; i < QueenTree.All.Count; i++)
            {
                QueenNodeDef def = QueenTree.All[i];
                Add(l, QueenKey(def.Node, "name"), def.Name, QueenEn[i].Name);
                Add(l, QueenKey(def.Node, "effect"), def.Effect, QueenEn[i].Effect);
            }
        }

        static void AddHiveNodes(List<Entry> l)
        {
            for (int i = 0; i < HiveTreeInfo.All.Count; i++)
            {
                HiveTreeInfo.Node node = HiveTreeInfo.All[i];
                Add(l, "hive." + node.Id + ".name", node.Name, HiveEn[i].Name);
                Add(l, "hive." + node.Id + ".effect", node.Effect, HiveEn[i].Effect);
            }
        }

        // Nós novos do documento 39 (câmaras e galerias que não existiam nas árvores da rainha e do formigueiro).
        static readonly (string Id, string NamePt, string EffectPt, string NameEn, string EffectEn)[] UpgradeTexts =
        {
            // Câmara central do formigueiro (documento 39): sem texto, os requisitos "P0"/"T0" apareciam como chave crua.
            ("P0", "Câmara real", "O centro do formigueiro: daqui saem todas as salas", "Royal chamber", "The center of the anthill: every room branches from here"),
            // Árvore experimental (documento 49, REQ-079): cada câmara libera o pincel de uma sala.
            ("QR", "Sala da rainha", "Pincel da sala da rainha, onde ela fica e põe os ovos. Já vem liberada", "Queen room", "Queen room brush, where she stays and lays her eggs. Unlocked from the start"),
            ("FN", "Folhas em nutrientes", "Pincel da sala de resíduo de folha: cada folha cortada vira 1 nutriente. Já vem liberada", "Leaves to nutrients", "Leaf waste room brush: each cut leaf becomes 1 nutrient. Unlocked from the start"),
            ("NU", "Sala de nutrientes", "Libera o pincel da sala de nutrientes, onde os canteiros transformam plantas em nutrientes", "Nutrient room", "Unlocks the nutrient room brush, where beds turn plants into nutrients"),
            ("BE", "Berçário", "Libera o pincel do berçário: sem ele a rainha não põe ovos", "Nursery", "Unlocks the nursery brush: without it the queen lays no eggs"),
            ("DA", "Depósito de alimentos", "Libera o pincel do depósito de alimentos, para guardar plantas", "Food storage", "Unlocks the food storage brush, to keep plants"),
            ("DC", "Depósito de construção", "Libera o pincel do depósito de construção, para guardar terra e blocos", "Building storage", "Unlocks the building storage brush, to keep soil and blocks"),
            ("OR", "Gotas de orvalho", "Libera o pincel da sala de gotas de orvalho, que junta água", "Dew drops", "Unlocks the dew drop room brush, which gathers water"),
            ("DW", "Depósito de água", "Libera o pincel do depósito de água", "Water storage", "Unlocks the water storage brush"),
            ("RF", "Restos em folhas", "Libera o pincel da área de resíduos que transforma entulho e restos em folhas", "Remains into leaves", "Unlocks the waste area brush that turns rubble and remains into leaves"),
            ("FA", "Folhas em água", "Libera o pincel da área de resíduos que transforma folhas em água", "Leaves into water", "Unlocks the waste area brush that turns leaves into water"),
            ("TA", "Terra em areia e água", "Libera o pincel da área de resíduos que transforma terra em areia e água", "Soil into sand and water", "Unlocks the waste area brush that turns soil into sand and water"),
            ("TF", "Areia e água em terra fofa", "Libera o pincel da área de resíduos que junta 1 areia e 1 água em 1 terra fofa", "Sand and water into loose soil", "Unlocks the waste area brush that joins 1 sand and 1 water into 1 loose soil"),
            ("DS", "Depósito de areia", "Libera o pincel do depósito de areia", "Sand storage", "Unlocks the sand storage brush"),
            ("DU", "Depósito de nutrientes", "Libera o pincel do depósito de nutrientes, onde o nutriente pronto espera antes de ir à rainha", "Nutrient storage", "Unlocks the nutrient storage brush, where ready nutrients wait before going to the queen"),
            ("CZ", "Cozinha", "Libera o pincel da cozinha: as formigas constroem estações e cozinham areia, água e nutriente num nutriente melhor, que vale 5 na rainha", "Kitchen", "Unlocks the kitchen brush: ants build stations and cook sand, water and nutrient into a better nutrient, worth 5 to the queen"),
            ("PU", "Fazenda de pulgões", "Libera o pincel da fazenda: os pulgões nascem nas baias e, ordenhados, dão areia, folhas, água e cogumelos luminosos", "Aphid farm", "Unlocks the farm brush: aphids are born in the stalls and, when milked, give sand, leaves, water and glowing mushrooms"),
            ("HO", "Hospital", "Libera o pincel do hospital, depois do primeiro ataque de cupim: as formigas mortas em combate são deitadas nas camas e a médica as trata com nutriente da rainha até voltarem", "Hospital", "Unlocks the hospital brush, after the first termite attack: ants killed in combat are laid in the beds and the medic treats them with the queen's nutrient until they come back"),
            ("ES", "Escola", "Libera o pincel da Escola: as cuidadoras ensinam outra classe às formigas, sem custo além do tempo", "School", "Unlocks the School brush: nurses teach ants another class, costing only time"),
            ("DM", "Depósito de cogumelos", "Libera o pincel do depósito de cogumelos", "Mushroom storage", "Unlocks the mushroom storage brush"),
            ("DL", "Depósito de serapilheira", "Libera o pincel do depósito de serapilheira", "Litter storage", "Unlocks the litter storage brush"),
            ("DN", "Depósito de néctar", "Libera o pincel do depósito de néctar", "Nectar storage", "Unlocks the nectar storage brush"),
            ("MI", "Depósito de minério", "Libera o pincel do depósito de minério", "Ore storage", "Unlocks the ore storage brush"),
            ("FU", "Fundição", "Libera o pincel da fundição, que transforma minério e serapilheira em barras", "Smelter", "Unlocks the smelter brush, which turns ore and litter into bars"),
            ("FO", "Forja", "Libera o pincel da forja, que transforma barras em equipamento", "Forge", "Unlocks the forge brush, which turns bars into equipment"),
            ("AF", "Armazém de ferramentas e armas", "Libera o pincel do armazém de ferramentas e armas", "Tools and weapons storage", "Unlocks the tools and weapons storage brush"),
            ("OP", "Passo", "Operárias andam 2,5% mais rápido por nível, sem passar da formiga mais lenta das outras classes", "Stride", "Workers walk 2.5% faster per level, never faster than the slowest ant of the other classes"),
            // Ovos (2026-10-25): ovo mais barato de cada classe.
            ("VO", "Ovo de operária", "O ovo de operária custa 6% menos por nível", "Worker egg", "Worker eggs cost 6% less per level"),
            ("VF", "Ovo de cortadeira", "O ovo de cortadeira custa 6% menos por nível", "Cutter egg", "Cutter eggs cost 6% less per level"),
            ("VL", "Ovo de carregadora", "O ovo de carregadora custa 6% menos por nível", "Carrier egg", "Carrier eggs cost 6% less per level"),
            ("VE", "Ovo de escavadora", "O ovo de escavadora custa 6% menos por nível", "Digger egg", "Digger eggs cost 6% less per level"),
            ("VJ", "Ovo de jardineira", "O ovo de jardineira custa 6% menos por nível", "Gardener egg", "Gardener eggs cost 6% less per level"),
            ("VN", "Ovo de cuidadora", "O ovo de cuidadora custa 6% menos por nível", "Nurse egg", "Nurse eggs cost 6% less per level"),
            ("VS", "Ovo de soldado", "O ovo de soldado custa 6% menos por nível", "Soldier egg", "Soldier eggs cost 6% less per level"),
            ("VK", "Ovo de cuspideira", "O ovo de cuspideira custa 6% menos por nível", "Spitter egg", "Spitter eggs cost 6% less per level"),
            ("VW", "Ovo de lixeira", "O ovo de lixeira custa 6% menos por nível", "Midden egg", "Midden eggs cost 6% less per level"),
            ("VZ", "Ovo de fazendeira", "O ovo de fazendeira custa 6% menos por nível", "Farmer egg", "Farmer eggs cost 6% less per level"),
            ("VU", "Ovo da fundidora", "O ovo de fundidora custa 6% menos por nível", "Smelter egg", "Smelter eggs cost 6% less per level"),
            ("VH", "Ovo da ferreira", "O ovo de ferreira custa 6% menos por nível", "Smith egg", "Smith eggs cost 6% less per level"),
            ("VC", "Ovo da cozinheira", "O ovo de cozinheira custa 6% menos por nível", "Cook egg", "Cook eggs cost 6% less per level"),
            ("VM", "Ovo da médica", "O ovo de médica custa 6% menos por nível", "Medic egg", "Medic eggs cost 6% less per level"),
            // Postos de vigia e prontidão (2026-10-26).
            ("GS", "Vigia do soldado", "Libera o pincel da vigia do soldado, pintada na superfície, onde os soldados esperam o ataque", "Soldier lookout", "Unlocks the soldier lookout brush, painted on the surface, where soldiers wait for the attack"),
            ("GK", "Vigia da cuspideira", "Libera o pincel da vigia da cuspideira, pintada na superfície, onde as cuspideiras esperam o ataque", "Spitter lookout", "Unlocks the spitter lookout brush, painted on the surface, where spitters wait for the attack"),
            ("SPT", "Prontidão do soldado", "No aviso de ataque, os soldados vão à vigia do soldado e esperam lá até um cupim chegar perto", "Soldier readiness", "On the attack warning, soldiers go to the soldier lookout and wait there until a termite gets close"),
            ("KPT", "Prontidão da cuspideira", "No aviso de ataque, as cuspideiras vão à vigia da cuspideira e cospem de lá nos cupins que chegam ao alcance", "Spitter readiness", "On the attack warning, spitters go to the spitter lookout and spit from there at the termites that come into range"),
            ("AR", "Armazém de roupas e armaduras", "Libera o pincel do armazém de roupas e armaduras", "Clothing and armor storage", "Unlocks the clothing and armor storage brush"),
            ("T0", "Túnel comum", "Ligam as salas do formigueiro.", "Common tunnel", "Connect the anthill's rooms."),
            ("C5", "Jardim da rainha", "Nutrientes prontos perto da rainha entram direto no saldo, sem transporte", "Queen's garden", "Ready nutrients near the queen go straight to the balance, with no carrying"),
            ("B4", "Ninhada gêmea", "10% dos ovos viram duas larvas pelo preço de uma", "Twin brood", "10% of eggs become two larvae for the price of one"),
            ("D3", "Depósito de construção", "Libera o pincel do depósito de construção", "Building storage", "Unlocks the building storage brush"),
            ("D4", "Depósito de água", "Libera o pincel do depósito de água", "Water storage", "Unlocks the water storage brush"),
            ("D5", "Depósito vizinho", "Formigas sem tarefa levam os itens para o depósito mais perto de quem vai usar", "Nearby storage", "Idle ants move items to the storage closest to whoever will use them"),
            ("R2", "Filtragem da terra", "A terra vira areia e água 2× mais rápido na área de resíduos", "Soil filtering", "Soil turns into sand and water 2× faster in the waste area"),
            ("G0", "Sala Gotas de orvalho", "Libera o pincel da sala de orvalho", "Dew drop room", "Unlocks the dew room brush"),
            ("G1", "Folhas coletoras", "Cada gota de orvalho rende o dobro de água", "Collecting leaves", "Each dew drop yields twice the water"),
            ("G2", "Neblina do amanhecer", "As gotas também regam os canteiros vizinhos da sala", "Dawn mist", "Drops also water the beds next to the room"),
            ("T1", "Mais saídas", "Mais 2 saídas para despejar terra (4 → 6)", "More exits", "2 more exits to dump soil (4 → 6)"),
            ("T2", "Rotas batidas", "Túneis muito usados viram trilhas: +10% de velocidade dentro do formigueiro", "Beaten paths", "Busy tunnels become trails: +10% speed inside the anthill"),
            ("X0", "Trilha de forrageio", "Formigas andam 10% mais rápido fora do formigueiro", "Foraging trail", "Ants walk 10% faster outside the anthill"),
            ("X1", "Jardim cultivado", "Plantas cortadas perto da entrada voltam a crescer no mesmo lugar", "Tended garden", "Plants cut near the entrance grow back in the same spot"),
            ("M0", "Entradas vigiadas", "O aviso de ataque chega 4 s mais cedo (8 → 12 s)", "Guarded entrances", "The attack warning comes 4 s earlier (8 → 12 s)"),
            ("M1", "Câmara de refúgio", "Libera o pincel de refúgio: no aviso de ataque, crias e cuidadoras vão para lá", "Refuge chamber", "Unlocks the refuge brush: on the attack warning, brood and nurses go there"),
            ("M2", "Postos de guarda", "No ataque, soldados guardam as entradas até um cupim chegar", "Guard posts", "On attack, soldiers guard the entrances until a termite arrives"),
            ("Q3", "Postura em campo", "A rainha também põe ovos quando está coletando ou na sala de nutrientes", "Field laying", "The queen also lays eggs while foraging or in the nutrient room"),
            ("O4", "Operária versátil", "Sem especialista por perto, a operária faz a tarefa dela com metade do bônus", "Versatile worker", "With no specialist nearby, a worker does its task with half the bonus"),
            ("L4", "Comboio", "Grupos de carregadoras levam peças grandes inteiras direto ao depósito", "Convoy", "Groups of carriers bring big pieces whole straight to storage"),
            ("F2", "Poda seletiva", "Plantas cortadas por cortadeiras voltam a crescer 50% mais rápido", "Selective pruning", "Plants cut by cutters grow back 50% faster"),
            ("E3", "Frente larga", "Escavadoras cavam 2 células vizinhas de cada vez", "Wide front", "Diggers dig 2 neighboring cells at a time"),
            ("J3", "Simbiose", "Canteiros cuidados por jardineiras não deixam resíduo de fungo velho", "Symbiosis", "Beds tended by gardeners leave no old fungus waste"),
            ("N3", "Ama de leite", "Cada cria custa 10% menos alimento (com Geleia real, no máximo 40% menos)", "Wet nurse", "Each brood costs 10% less food (with Royal jelly, at most 40% less)"),
            ("S4", "Guarda real", "No aviso de ataque, até 4 soldados cercam a rainha", "Royal guard", "On the attack warning, up to 4 soldiers surround the queen"),
            ("H+1", "Câmara real ampliada", "Cada adulta ocupa 4% menos espaço por nível: cabem mais formigas", "Enlarged royal chamber", "Each adult takes 4% less space per level: more ants fit"),
            ("C+1", "Fungo vigoroso", "Canteiros ficam prontos 8% mais rápido por nível", "Vigorous fungus", "Beds are ready 8% faster per level"),
            ("C+2", "Colheita nutritiva", "Cada entrega de nutriente vale 5% mais por nível", "Nutritious harvest", "Each nutrient delivery is worth 5% more per level"),
            ("C+3", "Cura rápida", "Nutrientes ficam prontos para levar 4% mais rápido por nível", "Quick curing", "Nutrients are ready to carry 4% faster per level"),
            ("B+1", "Leitos aquecidos", "Larvas e pupas crescem 3% mais rápido por nível", "Warm beds", "Larvae and pupae grow 3% faster per level"),
            ("B+2", "Vagas extras", "Cada cria ocupa 5% menos espaço no berçário por nível", "Extra slots", "Each brood takes 5% less nursery space per level"),
            ("D+1", "Empilhamento", "Depósitos guardam 25% mais por nível", "Stacking", "Storages hold 25% more per level"),
            ("D+2", "Conservação", "Alimentos estragam 5% mais devagar no depósito por nível", "Preservation", "Food spoils 5% slower in storage per level"),
            ("G+1", "Orvalho farto", "Gotas de orvalho caem 5% mais rápido por nível", "Plentiful dew", "Dew drops fall 5% faster per level"),
            ("G+2", "Reservatório", "A sala de orvalho guarda +4 de água por nível", "Reservoir", "The dew room holds +4 water per level"),
            ("G+3", "Sala de orvalho ampla", "Pode pintar +20 células de sala de orvalho por nível", "Wide dew room", "You can paint +20 more dew room cells per level"),
            ("C+4", "Sala de nutrientes ampla", "Pode pintar +30 células de sala de nutrientes por nível", "Wide nutrient room", "You can paint +30 more nutrient room cells per level"),
            ("B+3", "Berçário amplo", "Pode pintar +40 células de berçário por nível", "Wide nursery", "You can paint +40 more nursery cells per level"),
            ("D+3", "Depósitos amplos", "Pode pintar +30 células de cada depósito por nível", "Wide storages", "You can paint +30 more cells of each storage per level"),
            ("R+1", "Área de resíduos ampla", "Pode pintar +24 células de área de resíduos por nível", "Wide waste area", "You can paint +24 more waste area cells per level"),
            ("T+3", "Salas extras", "Cada ambiente pode ter +1 sala separada por nível", "Extra rooms", "Each room type can have +1 separate room per level"),
            ("D6", "Depósito de areia", "Libera o pincel do depósito de areia, a comida dos pulgões", "Sand storage", "Unlocks the sand storage brush, the aphids' food"),
            ("V0", "Depósito de minério", "Libera o pincel do depósito de minério, onde ficam o cobre, o ferro e o ouro cavados", "Ore storage", "Unlocks the ore storage brush, where the dug copper, iron and gold are kept"),
            ("V1", "Fundição", "Libera o pincel da fundição: minério com serapilheira vira barra do mesmo metal", "Smelter", "Unlocks the smelter brush: ore with leaf litter becomes a bar of the same metal"),
            ("V+1", "Fundição rápida", "As barras ficam prontas 5% mais rápido por nível", "Fast smelting", "Bars are ready 5% faster per level"),
            ("Y0", "Forja", "Libera o pincel da forja: duas barras do mesmo metal viram a ferramenta, a arma ou a armadura que mais falta", "Forge", "Unlocks the forge brush: two bars of the same metal become the tool, weapon or armor that is most needed"),
            ("Y1", "Armazém de ferramentas e armas", "Libera o pincel do armazém onde a escavadora e a operária buscam a ferramenta, e o soldado e a cuspideira, a arma", "Tools and weapons storage", "Unlocks the storage brush where diggers and workers fetch their tool, and soldiers and spitters their weapon"),
            ("Y2", "Armazém de roupas e armaduras", "Libera o pincel do armazém onde o soldado e a cuspideira buscam a armadura", "Clothing and armor storage", "Unlocks the storage brush where soldiers and spitters fetch their armor"),
            ("Y+1", "Forja rápida", "O equipamento fica pronto 4% mais rápido por nível", "Fast forging", "Equipment is ready 4% faster per level"),
            ("O+4", "Armadura reforçada", "Quem veste armadura recebe 2% menos dano por nível", "Reinforced armor", "Ants wearing armor take 2% less damage per level"),
            ("E+4", "Ferramentas afiadas", "Quem usa ferramenta cava 3% mais rápido por nível", "Sharpened tools", "Ants using a tool dig 3% faster per level"),
            ("S+5", "Armas balanceadas", "Quem empunha arma dá 4% mais dano por nível", "Balanced weapons", "Ants wielding a weapon deal 4% more damage per level"),
            ("D7", "Depósito de cogumelos", "Libera o pincel do depósito de cogumelos, onde ficam os cogumelos luminosos dos pulgões", "Mushroom storage", "Unlocks the mushroom storage brush, where the aphids' glowing mushrooms are kept"),
            ("A0", "Fazenda de pulgões", "Libera o pincel da fazenda: os pulgões nascem nas baias e, ordenhados, dão areia, folhas, água e cogumelos luminosos", "Aphid farm", "Unlocks the farm brush: aphids are born in the stalls and, when milked, give sand, leaves, water and glowing mushrooms"),
            ("A1", "Ninhada de pulgões", "Os pulgões nascem 2× mais rápido", "Aphid brood", "Aphids are born 2× faster"),
            ("A+1", "Rebanho", "A fazenda cria +1 pulgão por nível", "Herd", "The farm raises +1 aphid per level"),
            ("A+2", "Ordenha", "A ordenha dos pulgões fica 5% mais rápida por nível", "Milking", "Milking the aphids is 5% faster per level"),
            ("A+3", "Fazenda ampla", "Pode pintar +20 células de fazenda por nível", "Wide farm", "You can paint +20 more farm cells per level"),
            ("Z+1", "Passo de pastora", "Fazendeiras andam 4% mais rápido por nível", "Herder's stride", "Farmers walk 4% faster per level"),
            ("Q+4", "Sala real ampla", "Pode pintar +40 células de sala da rainha por nível", "Wide royal room", "You can paint +40 more queen room cells per level"),
            ("T+1", "Obra barata", "Pintar ambientes custa 3% menos por nível", "Cheap works", "Painting rooms costs 3% less per level"),
            ("T+2", "Frentes de obra", "Todas as formigas cavam 5% mais rápido por nível", "Work fronts", "Every ant digs 5% faster per level"),
            ("X+1", "Brotação", "Plantas de fora crescem 6% mais rápido por nível", "Sprouting", "Outdoor plants grow 6% faster per level"),
            ("X+2", "Feromônio de trilha", "Formigas andam 3% mais rápido fora do formigueiro por nível", "Trail pheromone", "Ants walk 3% faster outside the anthill per level"),
            ("X+3", "Faro", "Formigas acham plantas 5% mais longe por nível", "Scent", "Ants find plants 5% farther away per level"),
            ("M+1", "Paredes reforçadas", "Cupins levam 10% mais tempo para quebrar paredes por nível", "Reinforced walls", "Termites take 10% longer to break walls per level"),
            ("M+2", "Vigias", "O aviso de ataque chega 1 s mais cedo por nível", "Lookouts", "The attack warning comes 1 s earlier per level"),
            ("Q+1", "Fertilidade", "A rainha põe ovos 3% mais rápido por nível", "Fertility", "The queen lays eggs 3% faster per level"),
            ("Q+2", "Geleia real", "Cada cria custa 2% menos alimento por nível", "Royal jelly", "Each brood costs 2% less food per level"),
            ("Q+3", "Vigor real", "A rainha tem 10% mais vida por nível", "Royal vigor", "The queen has 10% more health per level"),
            ("O+1", "Passo firme", "Operárias andam 4% mais rápido por nível", "Steady stride", "Workers walk 4% faster per level"),
            ("O+2", "Vitalidade", "Todas as adultas têm 10% mais vida em combate por nível", "Vitality", "Every adult has 10% more health in combat per level"),
            ("O+3", "Mandíbula de trabalho", "Operárias cortam plantas 3% mais rápido por nível", "Work mandible", "Workers cut plants 3% faster per level"),
            ("L+1", "Costas largas", "Carregadoras levam +1 pedaço de planta por nível", "Broad back", "Carriers carry +1 plant piece per level"),
            ("L+2", "Passo de carga", "Carregadoras andam 4% mais rápido por nível", "Hauling stride", "Carriers walk 4% faster per level"),
            ("L+3", "Corrida com carga", "Carregadoras com carga na mão andam 4% mais rápido por nível", "Loaded sprint", "Carriers walk 4% faster while carrying a load, per level"),
            ("F+1", "Serrilha", "Cortadeiras cortam 4% mais rápido por nível", "Serration", "Cutters cut 4% faster per level"),
            ("E+1", "Mandíbulas de pá", "Escavadoras cavam 4% mais rápido por nível", "Shovel mandibles", "Diggers dig 4% faster per level"),
            ("E+2", "Carga de terra", "Escavadoras levam +1 de terra por viagem por nível", "Soil load", "Diggers carry +1 soil per trip per level"),
            ("E+3", "Britador", "Escavadoras quebram rocha 6% mais rápido por nível", "Crusher", "Diggers break rock 6% faster per level"),
            ("J+1", "Mãos verdes", "Jardineiras deixam os canteiros 5% mais rápidos por nível", "Green thumb", "Gardeners make beds 5% faster per level"),
            ("J+2", "Orvalheira", "Jardineiras fazem as gotas de orvalho cair 10% mais rápido por nível", "Dew keeper", "Gardeners make dew drops fall 10% faster per level"),
            ("N+1", "Ninhada atenta", "Cuidadoras param 5% menos entre um cuidado e outro por nível", "Attentive care", "Nurses pause 5% less between tasks per level"),
            ("N+2", "Turno dobrado", "Cada cuidadora atende +1 parte do berçário por nível", "Double shift", "Each nurse covers +1 nursery section per level"),
            ("S+1", "Mandíbulas afiadas", "Soldados causam 8% mais dano por nível", "Sharp mandibles", "Soldiers deal 8% more damage per level"),
            ("S+2", "Carapaça grossa", "Soldados têm 8% mais vida por nível", "Thick carapace", "Soldiers have 8% more health per level"),
            ("S+3", "Recuperação", "Soldados feridos começam a se curar 5% mais cedo por nível", "Recovery", "Wounded soldiers start healing 5% sooner per level"),
            ("S+4", "Fúria de batalha", "Soldados andam 5% mais rápido enquanto estão em batalha, por nível", "Battle fury", "Soldiers walk 5% faster while in battle, per level"),
            ("OQ", "Ofício da quebra", "Abre as melhorias de corte de folha, coleta de folha e quebra de bloco da operária", "Breaking craft", "Opens the worker's leaf cutting, leaf gathering and block breaking upgrades"),
            ("OL", "Ofício da carga", "Abre as melhorias de carga de folha, água e terra da operária", "Hauling craft", "Opens the worker's leaf, water and soil load upgrades"),
            ("BL", "Aproveitamento", "Abre as melhorias que tiram a chance de terra, terra solta, grama, areia e terra adubada quebradas não renderem nada", "Salvage", "Opens the upgrades that cut the chance of broken dirt, loose soil, grass, sand and compost yielding nothing"),
            ("ER", "Quebra de rocha", "Escavadoras conseguem quebrar a rocha marcada", "Rock breaking", "Diggers can break marked rock"),
            ("FT", "Paredes de terra", "Libera o pincel Fortificar: as formigas encaixam terra nas paredes marcadas, que a água leva o triplo do tempo para amolecer", "Soil walls", "Unlocks the Fortify brush: ants pack soil into the marked walls, which water takes three times as long to soften"),
            ("FP", "Paredes de pedra", "As formigas encaixam pedra nas paredes marcadas: a água não as amolece mais", "Stone walls", "Ants pack stone into the marked walls: water no longer softens them"),
            ("EME", "Memória", "A aluna cancelada guarda o progresso e o retoma se voltar à Escola para a mesma classe", "Memory", "A dismissed student keeps her progress and resumes it if she returns to the School for the same class"),
            ("FM", "Paredes de metal", "As formigas encaixam barras da fundição nas paredes marcadas: a água não as amolece", "Metal walls", "Ants set foundry bars into the marked walls: water does not soften them"),
        };

        /// <summary>
        /// Linhas de 5 etapas da árvore (REQ-080): o nome ganha I a V por etapa; o efeito é o mesmo em todas. Ids "OQF1" a
        /// "OQF5" etc. (<see cref="Upgrades.UpgradeCatalog.LineOf"/>).
        /// </summary>
        static readonly (string Line, string NamePt, string EffectPt, string NameEn, string EffectEn)[] StageLines =
        {
            ("OQF", "Corte de folha", "Operárias cortam folha 4% mais rápido por nível, sem chegar à velocidade das outras classes", "Leaf cutting", "Workers cut leaves 4% faster per level, never as fast as the other classes"),
            ("OQC", "Coleta de folha", "Operárias pegam a folha caída 4% mais rápido por nível, sem chegar à velocidade das outras classes", "Leaf gathering", "Workers pick up fallen leaves 4% faster per level, never as fast as the other classes"),
            ("OQB", "Quebra de bloco", "Operárias quebram blocos 4% mais rápido por nível, sem chegar à velocidade das outras classes", "Block breaking", "Workers break blocks 4% faster per level, never as fast as the other classes"),
            ("OCF", "Carga de folha", "Operárias levam +1 folha por viagem, sempre 1 a menos que a carregadora", "Leaf load", "Workers carry +1 leaf per trip, always 1 less than the carrier"),
            ("OCA", "Carga de água", "Operárias levam +1 bloco de água por viagem, sempre 1 a menos que a carregadora", "Water load", "Workers carry +1 water block per trip, always 1 less than the carrier"),
            ("OCT", "Carga de terra", "Operárias levam +1 de terra por viagem, sempre 1 a menos que a escavadora", "Soil load", "Workers carry +1 soil per trip, always 1 less than the digger"),
            ("LCF", "Cesto de folha", "Carregadoras levam +1 folha por viagem", "Leaf basket", "Carriers carry +1 leaf per trip"),
            ("LCA", "Cântaro", "Carregadoras levam +1 bloco de água por viagem", "Water jar", "Carriers carry +1 water block per trip"),
            ("LCT", "Caçamba", "Carregadoras levam +1 de terra por viagem, sempre 1 a menos que a escavadora", "Soil bucket", "Carriers carry +1 soil per trip, always 1 less than the digger"),
            ("FQF", "Lâmina", "Cortadeiras cortam folha 5% mais rápido por nível", "Blade", "Cutters cut leaves 5% faster per level"),
            ("FQC", "Recolha", "Cortadeiras pegam a folha caída 5% mais rápido por nível", "Gathering", "Cutters pick up fallen leaves 5% faster per level"),
            ("EQB", "Pá", "Escavadoras quebram blocos 5% mais rápido por nível", "Shovel", "Diggers break blocks 5% faster per level"),
            ("ECT", "Carga de terra", "Escavadoras levam +1 de terra por viagem", "Soil load", "Diggers carry +1 soil per trip"),
            ("ERQ", "Britador", "Escavadoras quebram rocha 8% mais rápido por nível", "Crusher", "Diggers break rock 8% faster per level"),
            // Mais salas (2026-12-06): só 4 etapas, a chave V sobra sem uso.
            // Melhorias globais da rainha (REQ-152, 2026-12-07): 5 etapas de 1 nível.
            ("RVL", "Passo da colônia", "Todas as formigas andam 3% mais rápido por nível", "Colony stride", "All ants walk 3% faster per level"),
            ("RQB", "Mandíbulas da colônia", "Todas as formigas quebram blocos 3% mais rápido por nível", "Colony mandibles", "All ants break blocks 3% faster per level"),
            ("RDF", "Couraça da colônia", "Todas as formigas e a rainha recebem 3% menos dano por nível", "Colony shell", "All ants and the queen take 3% less damage per level"),
            ("RAT", "Fúria da colônia", "Todas as formigas causam 3% mais dano com mordida e cuspe por nível", "Colony fury", "All ants deal 3% more bite and spit damage per level"),
            ("RVD", "Vigor da colônia", "Todas as formigas e a rainha têm 3% mais vida por nível", "Colony vigor", "All ants and the queen have 3% more health per level"),
            ("TSL", "Mais salas", "Cada ambiente pode ter +1 sala separada; todas dividem a área dele", "More rooms", "Each room type can have +1 separate room; they all share its area"),
            ("VCC", "Câmaras amplas", "Cada célula do formigueiro abriga 5% mais formigas por nível", "Roomy chambers", "Each anthill cell houses 5% more ants per level"),
            ("VEF", "Formigas encolhidas", "Cada formiga ocupa 4% menos espaço no formigueiro por nível", "Tucked in", "Each ant takes up 4% less anthill space per level"),
            // Cuidadora (2026-10-26). NAL tem só 3 etapas: as chaves IV e V sobram sem uso.
            ("NCR", "Colo cheio", "Cada cuidadora cuida de +1 cria ao mesmo tempo", "Full arms", "Each nurse tends +1 more brood at a time"),
            ("NQC", "Mãos ágeis", "Cuidadoras cuidam de cada cria 5% mais rápido por nível", "Nimble hands", "Nurses tend each brood 5% faster per level"),
            // Escola (REQ-112, 2026-12-05). ETM e EMS têm só 3 etapas: as chaves IV e V sobram sem uso.
            ("ETM", "Turma maior", "Cada vaga de aluna da Escola pede 2 células a menos (de 16 para 10 com as 3 etapas)", "Bigger class", "Each School student slot needs 2 fewer cells (from 16 to 10 with all 3 stages)"),
            ("EQT", "Cheiro forte", "A troca de classe na Escola leva 4% menos tempo por nível", "Strong scent", "Changing class at the School takes 4% less time per level"),
            ("EMS", "Mestra", "Cada cuidadora cobre +1 aluna ao mesmo tempo na Escola", "Teacher", "Each nurse covers +1 more student at a time at the School"),
            ("NOV", "Ninhada farta", "+5% de chance de a rainha pôr um ovo a mais em cada postura", "Bountiful clutch", "+5% chance for the queen to lay one extra egg each time"),
            // Jardineira (2026-10-26). JNR tem só 2 etapas: as chaves III a V sobram sem uso.
            ("JNR", "Colheita farta", "Cada canteiro rende +1 nutriente ao brotar (até 4, um por lado livre)", "Bountiful harvest", "Each bed yields +1 nutrient when it sprouts (up to 4, one per free side)"),
            ("JPL", "Raiz firme", "+10% de chance de a planta ficar no canteiro depois de brotar: ele só precisa de água de novo", "Firm roots", "+10% chance the plant stays in the bed after sprouting: it only needs water again"),
            ("JQC", "Mãos verdes", "O canteiro que a jardineira cuida brota 5% mais rápido por nível", "Green thumb", "The bed a gardener tends sprouts 5% faster per level"),
            ("JAG", "Gota dupla", "+10% de chance de cada folha da sala de orvalho render o dobro de água", "Double drop", "+10% chance that each dew room leaf yields twice the water"),
            ("JQO", "Ritmo do orvalho", "Jardineiras aceleram as gotas da sala de orvalho 10% mais por nível", "Dew rhythm", "Gardeners speed up the dew room drops 10% more per level"),
            ("SDN", "Mandíbulas fortes", "Soldados causam 10% mais dano por nível", "Strong mandibles", "Soldiers deal 10% more damage per level"),
            ("SVD", "Carapaça", "Soldados têm 10% mais vida por nível", "Carapace", "Soldiers have 10% more health per level"),
            ("SRG", "Recuperação", "Soldados feridos começam a se curar 10% mais cedo por nível", "Recovery", "Wounded soldiers start healing 10% sooner per level"),
            ("SVB", "Investida", "Soldados andam 5% mais rápido em batalha por nível", "Charge", "Soldiers walk 5% faster in battle per level"),
            ("KDN", "Ácido forte", "O cuspe das cuspideiras causa 10% mais dano por nível", "Strong acid", "Spitters' spit deals 10% more damage per level"),
            ("KCD", "Cadência", "Cuspideiras cospem 5% mais depressa por nível", "Fire rate", "Spitters spit 5% faster per level"),
            ("KAL", "Alcance", "Cuspideiras cospem 1 célula mais longe", "Range", "Spitters spit 1 cell farther"),
            ("KVD", "Couraça leve", "Cuspideiras têm 10% mais vida por nível", "Light armor", "Spitters have 10% more health per level"),
            // Dedo (2026-12-07).
            ("DDN", "Dedo forte", "Seu clique causa 20% mais dano nos cupins e no bicho-pau por nível", "Strong finger", "Your click deals 20% more damage to termites and the stick insect per level"),
            // Lixeira e fazendeira (REQ-102, 2026-12-03).
            ("WCF", "Mãos cheias", "Cada lixeira cuida de +1 folha ao mesmo tempo na sala de folhas", "Full hands", "Each midden tends +1 more leaf at a time in the leaf room"),
            ("WRT", "Compostagem", "A folha que a lixeira cuida vira nutriente, e o cupim em que ela mexe se decompõe, 10% mais rápido por nível", "Composting", "A leaf a midden tends turns into nutrient, and a termite it works on rots, 10% faster per level"),
            ("WDS", "Desmanche", "Lixeiras desmancham os corpos de cupim 8% mais rápido por nível", "Butchering", "Middens take termite bodies apart 8% faster per level"),
            ("WCR", "Carga de resíduos", "Lixeiras levam +1 folha, água e terra por viagem, sempre 1 a menos que a carregadora e a escavadora", "Refuse load", "Middens carry +1 leaf, water and soil per trip, always 1 less than the carrier and the digger"),
            ("ZOR", "Ordenha", "Fazendeiras ordenham 5% mais rápido por nível", "Milking", "Farmers milk 5% faster per level"),
            ("ZVL", "Passo da fazendeira", "Fazendeiras andam 5% mais rápido por nível", "Farmer stride", "Farmers walk 5% faster per level"),
            ("ZCG", "Cogumelo", "+5% de chance de cada ordenha render um cogumelo luminoso", "Mushroom", "+5% chance for each milking to yield a glowing mushroom"),
            ("ARB", "Digestão", "Depois da ordenha, o pulgão volta a comer 8% mais cedo por nível", "Digestion", "After milking, aphids can eat again 8% sooner per level"),
            ("ANH", "Ninhada", "Os pulgões da fazenda nascem 8% mais rápido por nível", "Brood", "The farm's aphids are born 8% faster per level"),
            // Fundidora e ferreira (REQ-114, documento 51). UCG, UEC e HAP têm só 3 etapas: as chaves IV e V sobram sem uso.
            ("UVL", "Passo quente", "Fundidoras andam 5% mais rápido por nível", "Hot stride", "Smelters walk 5% faster per level"),
            ("UFO", "Fole", "Os fornos fundem 5% mais rápido por nível", "Bellows", "Furnaces smelt 5% faster per level"),
            ("UCG", "Carga dupla", "Fundidoras levam +1 minério por viagem à fundição", "Double load", "Smelters carry +1 ore per trip to the smelter"),
            ("UEC", "Brasa guardada", "+10% de chance de o forno não gastar a serapilheira ao fundir", "Banked embers", "+10% chance that a furnace keeps its leaf litter when it smelts"),
            ("HVL", "Passo firme", "Ferreiras andam 5% mais rápido por nível", "Steady stride", "Smiths walk 5% faster per level"),
            ("HMA", "Martelo pesado", "As bigornas forjam 5% mais rápido por nível", "Heavy hammer", "Anvils forge 5% faster per level"),
            ("HAP", "Aproveitamento", "+8% de chance de a bigorna devolver a segunda barra", "Thrift", "+8% chance that the anvil gives back the second bar"),
            // Equipamento (pedido do desenvolvedor em 2026-12-07): ferramenta, arma e armadura, na coluna Forja.
            ("EAF", "Ferramenta afiada", "Quem usa ferramenta cava 3% mais rápido por nível", "Sharpened tools", "Ants using a tool dig 3% faster per level"),
            ("ERO", "Ponta de rocha", "Quem usa ferramenta quebra rocha 5% mais rápido por nível. Operárias comuns com ferramenta também quebram rocha", "Rock point", "Ants using a tool break rock 5% faster per level. Common workers with a tool can break rock too"),
            ("EGU", "Gume", "Quem empunha arma dá 5% mais dano por nível", "Keen edge", "Ants wielding a weapon deal 5% more damage per level"),
            ("EVA", "Roubo de vida", "Quem acerta com arma recupera 2% do dano causado por nível", "Lifesteal", "Ants hitting with a weapon heal 2% of the damage dealt per level"),
            ("EBL", "Blindagem", "Quem veste armadura recebe 3% menos dano por nível", "Plating", "Ants wearing armor take 3% less damage per level"),
            ("EES", "Espelho", "Quem fere uma formiga de armadura leva de volta 5% do dano por nível", "Mirror", "Whoever wounds an armored ant takes back 5% of the damage per level"),
            // Cozinheira (REQ-119, 2026-12-06). CEC tem só 3 etapas: as chaves IV e V sobram sem uso.
            ("CVL", "Passo da cozinheira", "Cozinheiras andam 5% mais rápido por nível", "Cook stride", "Cooks walk 5% faster per level"),
            ("CMX", "Colher ágil", "As estações da cozinha cozinham 5% mais rápido por nível", "Nimble spoon", "Kitchen stations cook 5% faster per level"),
            ("CTP", "Tempero", "+8% de chance de cada panela render 2 nutrientes melhores", "Seasoning", "+8% chance for each pot to yield 2 better nutrients"),
            ("CEC", "Receita econômica", "+10% de chance de a estação não gastar a areia e a água ao cozinhar", "Thrifty recipe", "+10% chance that a station keeps its sand and water when it cooks"),
            // Médica (REQ-144, 2026-12-07). MDE tem só 3 etapas: as chaves IV e V sobram sem uso.
            ("MVL", "Passo da médica", "Médicas andam 5% mais rápido por nível", "Medic stride", "Medics walk 5% faster per level"),
            ("MRP", "Repouso", "As formigas no hospital se curam 5% mais rápido por nível", "Bed rest", "Ants in the hospital heal 5% faster per level"),
            ("MDE", "Dose econômica", "+10% de chance de a dose da médica não gastar o nutriente da rainha", "Thrifty dose", "+10% chance that the medic's dose doesn't spend the queen's nutrient"),
            // Aproveitamento dos blocos (2026-10-26): cada bloco quebrado começa com 80% de chance de não render nada.
            ("BTE", "Aproveitar terra", "Bloco de terra quebrado: −6 pontos por nível na chance de não render nada (80% → 20%)", "Dirt salvage", "Broken dirt block: −6 points per level on the chance of yielding nothing (80% → 20%)"),
            ("BTS", "Aproveitar terra solta", "Bloco de terra solta quebrado: −6 pontos por nível na chance de não render nada (80% → 20%)", "Loose soil salvage", "Broken loose soil block: −6 points per level on the chance of yielding nothing (80% → 20%)"),
            ("BGR", "Aproveitar grama", "Bloco de grama quebrado: −6 pontos por nível na chance de não render nada (80% → 20%)", "Grass salvage", "Broken grass block: −6 points per level on the chance of yielding nothing (80% → 20%)"),
            ("BAR", "Aproveitar areia", "Bloco de areia quebrado: −6 pontos por nível na chance de não render nada (80% → 20%)", "Sand salvage", "Broken sand block: −6 points per level on the chance of yielding nothing (80% → 20%)"),
            ("BAD", "Aproveitar terra adubada", "Bloco de terra adubada quebrado: −6 pontos por nível na chance de não render nada (80% → 20%)", "Compost salvage", "Broken compost block: −6 points per level on the chance of yielding nothing (80% → 20%)"),
            ("BSE", "Aproveitar serapilheira", "Bloco de serapilheira quebrado: −6 pontos por nível na chance de não render nada (80% → 20%)", "Leaf litter salvage", "Broken leaf litter block: −6 points per level on the chance of yielding nothing (80% → 20%)"),
            ("BRO", "Aproveitar rocha", "Bloco de rocha quebrado: −6 pontos por nível na chance de não render nada (80% → 20%)", "Rock salvage", "Broken rock block: −6 points per level on the chance of yielding nothing (80% → 20%)"),
            ("BCO", "Aproveitar cobre", "Bloco de minério de cobre quebrado: −6 pontos por nível na chance de não render nada (80% → 20%)", "Copper salvage", "Broken copper ore block: −6 points per level on the chance of yielding nothing (80% → 20%)"),
            ("BFE", "Aproveitar ferro", "Bloco de minério de ferro quebrado: −6 pontos por nível na chance de não render nada (80% → 20%)", "Iron salvage", "Broken iron ore block: −6 points per level on the chance of yielding nothing (80% → 20%)"),
            ("BOU", "Aproveitar ouro", "Bloco de minério de ouro quebrado: −6 pontos por nível na chance de não render nada (80% → 20%)", "Gold salvage", "Broken gold ore block: −6 points per level on the chance of yielding nothing (80% → 20%)"),
            ("NAL", "Larva econômica", "A larva pede uma mamada a menos (1 nutriente). A do fim, antes de virar pupa, sempre fica", "Thrifty larva", "Larvae need one feeding less (1 nutrient). The last one, before pupating, always stays"),
        };

        static readonly string[] StageNumerals = { "I", "II", "III", "IV", "V" };

        static void AddUpgradeNodes(List<Entry> l)
        {
            foreach ((string id, string namePt, string effectPt, string nameEn, string effectEn) in UpgradeTexts)
            {
                Add(l, "upgrade." + id + ".name", namePt, nameEn);
                Add(l, "upgrade." + id + ".effect", effectPt, effectEn);
            }
            foreach ((string line, string namePt, string effectPt, string nameEn, string effectEn) in StageLines)
            for (int k = 1; k <= StageNumerals.Length; k++)
            {
                Add(l, "upgrade." + line + k + ".name", namePt + " " + StageNumerals[k - 1], nameEn + " " + StageNumerals[k - 1]);
                Add(l, "upgrade." + line + k + ".effect", effectPt, effectEn);
            }
            // Área (REQ-124): uma linha por câmara de sala, com o nome da sala tirado do texto da câmara.
            foreach ((string id, string namePt, string _, string nameEn, string _) in UpgradeTexts)
            {
                if (!(UpgradeCatalog.Find(id) is UpgradeDef room) || !room.Unlocks.HasValue)
                    continue;
                string line = UpgradeCatalog.AreaLinePrefix + id;
                for (int k = 1; k <= StageNumerals.Length; k++)
                {
                    Add(l, "upgrade." + line + k + ".name", "Área: " + namePt + " " + StageNumerals[k - 1],
                        "Area: " + nameEn + " " + StageNumerals[k - 1]);
                    Add(l, "upgrade." + line + k + ".effect",
                        "+" + UpgradeCatalog.AreaCellsPerLevel + " células de área por nível",
                        "+" + UpgradeCatalog.AreaCellsPerLevel + " area cells per level");
                }
            }
        }

        /// <summary>Chave de um campo (<c>name</c> ou <c>effect</c>) de um nó da árvore da rainha.</summary>
        public static string QueenKey(QueenNode node, string field) => "queen." + node + "." + field;
    }
}
