# Efeitos sonoros — guia

Como os SFX funcionam e como ligar um som novo. Onde estão os arquivos: [Runtime/README.md](../README.md). Os volumes vêm das configurações: [SettingsGuide.md](../Settings/SettingsGuide.md).

## Como funciona

- **Sem arquivos de áudio.** `SfxSynth` sintetiza cada `SfxId` em código (tons com envelope, ruído filtrado, arpejos), mono a 32 kHz, normalizado a 0,9 e determinístico. `GameAudio` cria o `AudioClip` na primeira vez que o som toca.
- **Serviço.** `GameAudio` (estático) toca por um conjunto fixo de 20 `AudioSource` num objeto `GameAudio` que sobrevive às cenas (`DontDestroyOnLoad`). Sem fonte livre, rouba a que toca há mais tempo. Cada som tem uma regra (volume, intervalo mínimo, variação de tom) em `GameAudio.BuildRules`; sons que a colônia dispara várias vezes por segundo (escavar, despejar) têm intervalo mínimo e volume baixo.
- **Slider.** Volume geral = `AudioListener.volume` (vale na hora, até no que já toca). Volume de efeitos = `GameSettings.SfxVolume`, aplicado ao tocar e **reaplicado a cada `GameSettings.Changed`** nos sons em andamento e na chuva. Arrastar os sliders de geral e efeitos toca um tique (`UiTick`) para ouvir o nível. O slider de música é aplicado pelo `MusicPlayer`.
- **Chuva.** `SetLoop(SfxId.Rain, nível)` liga/regula o laço com fade de 0,8 s; `AntFarmGame` chama conforme o clima e zera ao sair da cena. Desde 2026-12-09 o nível acompanha a câmera todo quadro (`AntFarmGame.RainListenFactor`): cheio com o chão da superfície na tela, cai até `Rain Deep Volume` (0,15) quando o chão fica `Sfx Hearing Range` meias-telas além da borda da vista (câmera no fundo do formigueiro) e ainda abaixa com o zoom afastado, na mesma proporção dos sons da colônia.
- **Colônia.** A simulação não toca nada: `AntColony.Sfx` (`AntColony.Audio.cs`) avisa o que aconteceu e onde (`Vector2Int?`), e `AntFarmGame` escuta (`PlayColonySfx`), exceto no fundo mudo do menu.
- **Som espacial (2026-10-20, KI-027).** Sons com célula (escavar, construir, largar, plantar, ovo na rainha, nascimento, mordida, morte, cupim atingido, entulho) tocam pela vista: `AntFarmGame.SpatialSfxVolume` mede a distância da célula ao centro da câmera em meias-telas (elipse da vista: 1 = borda), volume cheio até `Sfx Full Volume Radius` (0,3) e cai suave até zero em `Sfx Hearing Range` (1,5). Como a medida é em telas, o zoom define o alcance em células. O zoom afastado abaixa tudo na proporção (`Sfx Near Half Height` ÷ meia altura da vista: o dobro da vista, metade do volume; mínimo `Sfx Far Zoom Volume`, 0,1; era a raiz com mínimo 0,35 até o pedido de 2026-10-20 de cair mais), e o lado da tela vai para o `panStereo` (`Sfx Pan Amount`, 0,6). Sem `AudioListener` novo nem `spatialBlend`: as fontes continuam 2D e o volume é calculado ao tocar (o som não acompanha a câmera depois de começar). Sons da colônia inteira saem sem célula e no mesmo volume em todo o mapa: compra, aviso, início e fim de ataque, game over e o fim do ataque que mata todos os cupins. Som abaixo do audível não gasta o intervalo mínimo da regra, para o distante não calar o mesmo som perto da câmera. Configuração no `AntFarmGame` (seção "Som espacial da colônia").
- **Música.** `MusicPlayer` (estático) tem dois `AudioSource` num objeto `MusicPlayer` (`DontDestroyOnLoad`) que se revezam: pedir outra faixa faz crossfade de 2,5 s (a atual some enquanto a nova entra), sem corte; pedir a que já toca não faz nada. Cada cena declara a sua com o componente `SceneMusic` (faixa + duração do fade), posto pelos setups: menu = `Music_Menu.mp3`, partida = `Music_Gameplay.mp3` (pasta `Assets/Project/Audio/Music`, geradas no ElevenLabs Music v2.5 em 2026-10-26, clima de savana/floresta em tom menor, menu ~4 min e partida ~3 min, importadas como Streaming/Vorbis; trocar a faixa pelo mesmo nome de arquivo preserva o GUID e dispensa remontar as cenas). As faixas do `Assets/Tribal Jungle Music Free Pack` entram como extras do sorteio (abaixo). Trocar de faixa: mude `MenuMusicPath`/`GameMusicPath` em `AntFarmHudSetup` e remonte menu e HUD. O fade usa tempo não escalado, então não para na pausa. **De vez em quando, não em laço** (pedido do desenvolvedor em 2026-10-26): com `Sporadic` no `SceneMusic` (padrão ligado, menu e partida), a faixa toca uma vez do começo ao fim (nos últimos segundos some com o mesmo fade do crossfade, sem o corte seco do fim do arquivo, pedido de 2026-12-10), fica em silêncio por um tempo sorteado em `Silence Seconds` (60 a 180 s) e volta com fade de entrada; desligado, fica em laço. **Sorteio de faixas** (pedido de 2026-10-26): a primeira vez é sempre a faixa da cena; cada volta depois do silêncio sorteia entre ela e `Extra Tracks` do `SceneMusic`, sem repetir a que acabou de tocar. Os setups põem nas duas cenas seis faixas do pack (`AntFarmHudSetup.ExtraMusicPaths`, `.ogg`; "Lost in the Jungle" com ambiência fica de fora por repetir a sem ambiência) e forçam o import em Streaming. Mudou a lista: `Incrementant/Setup/Atualizar músicas extras` com a cena aberta (sem remontar menu e HUD), depois salve a cena. Recarregar a cena com a mesma faixa segue de onde estava, inclusive no meio do silêncio. Com o editor sem foco o `Update` não roda, então o silêncio só é notado quando ele volta ao foco.
- **Mundo (2026-12-09).** Queda de folhas, néctar e minério solto são simulações puras de `World/` sem áudio: cada uma tem um evento com a célula (`Fell`, `Dripped`, `Landed`) e `AntFarmGame` o toca pela vista com `PlayColonySfx`, como os sons da colônia. As simulações são recriadas a cada mapa, então a inscrição é refeita junto; o fundo do menu não se inscreve.
- **Família da "moeda" (2026-12-10).** O som de entrega de nutriente à rainha ficou mais baixo (`NutrientGain` 0,18, `NutrientGainRich` 0,24; eram 0,3/0,38). Ele e os blips curtos e afinados parecidos com ele (`UiConfirm`, `Buy`, `EggLaid`, `AntBorn`, `Equip`, `SweetDrip`) tocam com variação de tom sorteada de ±6% a ±10% na regra, para não soarem como o mesmo clipe repetido. Som novo nesse estilo (blips de quadrada/triângulo em notas fixas) entra com variação de tom na regra. No mesmo dia os sons de quebrar e colocar blocos ganharam faixa maior: `Dig` ±20%, `BlockHit` ±15%, `Build` e `Drop` ±16% (eram 15/8/10/12%).
- **Pincel.** `AntFarmGame.PlayStrokeSound` toca `Mark`/`Unmark` no clique e a cada célula nova sob a mira ao arrastar; a regra (intervalo 0,09 s, variação de tom 8%) segura o ritmo.
- **Botões.** `ButtonSfx.AttachAll(raiz)` põe o clique em todos os botões da tela (feito em `AntFarmHud.Awake` e `MainMenu.Awake`).

## Onde cada som toca

| Som | Origem |
|---|---|
| `Dig`, `Drop`, `Build`, `Plant` | escavar/pegar, despejar (também canteiro, orvalho, resíduo), obra, plantar (`AntColony*.cs`) |
| `BlockHit` | cada golpe de 0,1 s da formiga num bloco que racha (`AntColony.UpdateHits`, `Ant.HitsDone`), antes do `Dig` da saída; planta não golpeia. Regra baixa (0,16, intervalo 0,07 s, tom ±15%) porque várias formigas golpeiam juntas. |
| `EggLaid`, `AntBorn`, `AntDie` | postura (relógio e clique na rainha), nascimento, combate |
| `RaidWarning`, `RaidStart`, `RaidEnd`, `TermiteHit`, `TermiteKilled`, `AntHurt`, `Crumble`, `GameOver` | `AntColony.Raids.cs` |
| `Buy` | `AntColony.TryBuy`; `UiDeny` quando a compra é recusada (`SkillTreeScreen`) |
| `Mark`/`Unmark` | início do traço do pincel (`AntFarmGame.HandleInput`) |
| `UiClick`, `UiTick`, `UiDeny` | botões, sliders, clique na rainha recusado |
| `Rain` | clima (`AntFarmGame.ApplyWeatherSound`) |
| `NutrientGain`, `NutrientGainRich` | a rainha recebe nutriente (`TryQueenEatNutrient`/`UpdateDelivering` em `AntColony.cs`): "moeda" de dois blips de quadrada; com nutriente poderoso na carga, três. Um som por entrega, não por nutriente |
| `Munch` | a rainha termina de comer um corpo de formiga (`AntColony.AntCorpses.cs`) |
| `Equip` | a formiga veste ferramenta, arma ou armadura (`TryPickEquip`) |
| `BroodLost` | cria destruída por cupim (`AntColony.Raids.cs`) ou pela garra do bicho-pau (um som por golpe) |
| `Escape` | cupim que vai embora (na célula dele) e bicho-pau que sai do mapa (sem célula) |
| `Drip` | gota de orvalho que se forma na sala de orvalho e água coletada pela formiga |
| `SweetDrip` | gota de melada do pulgão e gota de néctar da flor (`NectarDrip.Dripped`) |
| `Bubble` | conversões da área de resíduos e da sala de terra: folha em água, folha em nutriente, terra em areia, areia em terra fofa |
| `Rot` | resto de cupim e corpo inteiro que apodrecem em folhas |
| `LeafFall`, `OreFall` | folha que repõe a serapilheira (`LitterFall.Fell`) e minério solto que para de cair (`LooseOreFall.Landed`, um aviso por queda) |
| `RainStart`, `Thunder` | mudança de clima na partida (`AntFarmGame.PlayWeatherCue`): primeiras gotas quando começa a chuva leve, trovão quando começa a tempestade e a cada raio dela, de 8 a 20 s, tocado pelo `AntFarmGame.Update` quando `StormAtmosphere.Step` devolve true (o sorteio dá uma ou outra, ver [RaidGuide.md](../Colony/RaidGuide.md), "Tempestades"). O fim da chuva é o laço sumindo; carregar um save já chovendo não avisa |
| `Whip` | chicotada aceita (`AntColony.WhipAt`, posicional no centro da área): zunido abafado da tira e o estalo seco na ponta, um por clique (2026-12-14, aprovado pelo desenvolvedor) |
| `EmergencyBell` | sino do HUD ao ligar ou desligar o recolhimento (`AntFarmHud.ToggleRecall`). Sino de aldeia tocado por corda: 11 batidas de badalo (lados alternados, tempo e força levemente irregulares) com parciais inarmônicos e cauda de ~1,3 s (`SfxSynth.EmergencyBell` / `Buffer.BellStrike`) |

## Como adicionar um som

1. Valor novo em `SfxId` (antes de `Count`).
2. `case` em `SfxSynth.Render` e duração em `SfxSynth.Seconds`.
3. Regra em `GameAudio.BuildRules`.
4. Dispare com `GameAudio.Play(id)` (UI/jogo) ou, na colônia, `Emit(id, x, y)` (som com local) ou `Emit(id)` (colônia inteira). O teste `SfxSynthTests` cobre faixa, determinismo e fim sem estalo.

## O que evitar

- Não toque som direto da simulação; use `Emit`.
- Não crie `AudioSource` soltos: passam por cima do slider.
- Se o áudio migrar para `AudioMixer`, troque só a aplicação dos volumes (veja o SettingsGuide).

## Pendências

- Sem sons de tutorial/pop-up nem de passos.
- Os 14 sons de 2026-12-09 (da `NutrientGain` ao `Thunder`, com o `RainStart` refeito) e o volume da chuva pela câmera foram aprovados pelo desenvolvedor em jogo em 2026-12-09.
- Ainda com som emprestado de outro evento: refeição do fogão, barra da fornalha, forja e britagem (`Build`/`Dig`), cura no hospital (`Build`), formatura da escola e nascimento do pulgão (`AntBorn`), ordenha (`Plant`), pulgão corrompido (`TermiteHit`), queda e volta da rainha (`AntDie`/`AntBorn`), aviso e morte do bicho-pau (`RaidWarning`/`TermiteKilled`). Sem som na interface: hover, abrir e fechar painel, pausa, velocidade, salvar e carregar, alerta novo; `UiConfirm` existe e nunca toca.
- Não ouvido em Play Mode por mim: os níveis relativos (regras de volume) pedem ajuste de ouvido. O `EmergencyBell` foi só renderizado fora da Unity (pico, fim sem estalo, envelope); timbre (`baseHz` 760, tabela `BellPartials`) e volume pedem ouvido.
