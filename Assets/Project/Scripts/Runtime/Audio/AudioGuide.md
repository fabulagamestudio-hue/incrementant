# Efeitos sonoros — guia

Como os SFX funcionam e como ligar um som novo. Onde estão os arquivos: [Runtime/README.md](../README.md). Os volumes vêm das configurações: [SettingsGuide.md](../Settings/SettingsGuide.md).

## Como funciona

- **Sem arquivos de áudio.** `SfxSynth` sintetiza cada `SfxId` em código (tons com envelope, ruído filtrado, arpejos), mono a 32 kHz, normalizado a 0,9 e determinístico. `GameAudio` cria o `AudioClip` na primeira vez que o som toca.
- **Serviço.** `GameAudio` (estático) toca por um conjunto fixo de 20 `AudioSource` num objeto `GameAudio` que sobrevive às cenas (`DontDestroyOnLoad`). Sem fonte livre, rouba a que toca há mais tempo. Cada som tem uma regra (volume, intervalo mínimo, variação de tom) em `GameAudio.BuildRules`; sons que a colônia dispara várias vezes por segundo (escavar, despejar) têm intervalo mínimo e volume baixo.
- **Slider.** Volume geral = `AudioListener.volume` (vale na hora, até no que já toca). Volume de efeitos = `GameSettings.SfxVolume`, aplicado ao tocar e **reaplicado a cada `GameSettings.Changed`** nos sons em andamento e na chuva. Arrastar os sliders de geral e efeitos toca um tique (`UiTick`) para ouvir o nível. O slider de música é aplicado pelo `MusicPlayer`.
- **Chuva.** `SetLoop(SfxId.Rain, nível)` liga/regula o laço com fade de 0,8 s; `AntFarmGame` chama conforme o clima e zera ao sair da cena.
- **Colônia.** A simulação não toca nada: `AntColony.Sfx` (`AntColony.Audio.cs`) avisa o que aconteceu e onde (`Vector2Int?`), e `AntFarmGame` escuta (`PlayColonySfx`), exceto no fundo mudo do menu.
- **Som espacial (2026-10-20, KI-027).** Sons com célula (escavar, construir, largar, plantar, ovo na rainha, nascimento, mordida, morte, cupim atingido, entulho) tocam pela vista: `AntFarmGame.SpatialSfxVolume` mede a distância da célula ao centro da câmera em meias-telas (elipse da vista: 1 = borda), volume cheio até `Sfx Full Volume Radius` (0,3) e cai suave até zero em `Sfx Hearing Range` (1,5). Como a medida é em telas, o zoom define o alcance em células. O zoom afastado abaixa tudo na proporção (`Sfx Near Half Height` ÷ meia altura da vista: o dobro da vista, metade do volume; mínimo `Sfx Far Zoom Volume`, 0,1; era a raiz com mínimo 0,35 até o pedido de 2026-10-20 de cair mais), e o lado da tela vai para o `panStereo` (`Sfx Pan Amount`, 0,6). Sem `AudioListener` novo nem `spatialBlend`: as fontes continuam 2D e o volume é calculado ao tocar (o som não acompanha a câmera depois de começar). Sons da colônia inteira saem sem célula e no mesmo volume em todo o mapa: compra, aviso, início e fim de ataque, game over e o fim do ataque que mata todos os cupins. Som abaixo do audível não gasta o intervalo mínimo da regra, para o distante não calar o mesmo som perto da câmera. Configuração no `AntFarmGame` (seção "Som espacial da colônia").
- **Música.** `MusicPlayer` (estático) tem dois `AudioSource` num objeto `MusicPlayer` (`DontDestroyOnLoad`) que se revezam: pedir outra faixa faz crossfade de 2,5 s (a atual some enquanto a nova entra), sem corte; pedir a que já toca não faz nada. Cada cena declara a sua com o componente `SceneMusic` (faixa + duração do fade), posto pelos setups: menu = `Music_Menu.mp3`, partida = `Music_Gameplay.mp3` (pasta `Assets/Project/Audio/Music`, geradas no ElevenLabs Music v2.5 em 2026-10-26, clima de savana/floresta em tom menor, menu ~4 min e partida ~3 min, importadas como Streaming/Vorbis; trocar a faixa pelo mesmo nome de arquivo preserva o GUID e dispensa remontar as cenas). As faixas do `Assets/Tribal Jungle Music Free Pack` entram como extras do sorteio (abaixo). Trocar de faixa: mude `MenuMusicPath`/`GameMusicPath` em `AntFarmHudSetup` e remonte menu e HUD. O fade usa tempo não escalado, então não para na pausa. **De vez em quando, não em laço** (pedido do desenvolvedor em 2026-10-26): com `Sporadic` no `SceneMusic` (padrão ligado, menu e partida), a faixa toca uma vez do começo ao fim, fica em silêncio por um tempo sorteado em `Silence Seconds` (60 a 180 s) e volta com fade de entrada; desligado, fica em laço. **Sorteio de faixas** (pedido de 2026-10-26): a primeira vez é sempre a faixa da cena; cada volta depois do silêncio sorteia entre ela e `Extra Tracks` do `SceneMusic`, sem repetir a que acabou de tocar. Os setups põem nas duas cenas seis faixas do pack (`AntFarmHudSetup.ExtraMusicPaths`, `.ogg`; "Lost in the Jungle" com ambiência fica de fora por repetir a sem ambiência) e forçam o import em Streaming. Mudou a lista: `Incrementant/Setup/Atualizar músicas extras` com a cena aberta (sem remontar menu e HUD), depois salve a cena. Recarregar a cena com a mesma faixa segue de onde estava, inclusive no meio do silêncio. Com o editor sem foco o `Update` não roda, então o silêncio só é notado quando ele volta ao foco.
- **Pincel.** `AntFarmGame.PlayStrokeSound` toca `Mark`/`Unmark` no clique e a cada célula nova sob a mira ao arrastar; a regra (intervalo 0,09 s, variação de tom 8%) segura o ritmo.
- **Botões.** `ButtonSfx.AttachAll(raiz)` põe o clique em todos os botões da tela (feito em `AntFarmHud.Awake` e `MainMenu.Awake`).

## Onde cada som toca

| Som | Origem |
|---|---|
| `Dig`, `Drop`, `Build`, `Plant` | escavar/pegar, despejar (também canteiro, orvalho, resíduo), obra, plantar (`AntColony*.cs`) |
| `BlockHit` | cada golpe de 0,1 s da formiga num bloco que racha (`AntColony.UpdateHits`, `Ant.HitsDone`), antes do `Dig` da saída; planta não golpeia. Regra baixa (0,16, intervalo 0,07 s, tom ±8%) porque várias formigas golpeiam juntas. |
| `EggLaid`, `AntBorn`, `AntDie` | postura (relógio e clique na rainha), nascimento, combate |
| `RaidWarning`, `RaidStart`, `RaidEnd`, `TermiteHit`, `TermiteKilled`, `AntHurt`, `Crumble`, `GameOver` | `AntColony.Raids.cs` |
| `Buy` | `AntColony.TryBuy`; `UiDeny` quando a compra é recusada (`SkillTreeScreen`) |
| `Mark`/`Unmark` | início do traço do pincel (`AntFarmGame.HandleInput`) |
| `UiClick`, `UiTick`, `UiDeny` | botões, sliders, clique na rainha recusado |
| `Rain` | clima (`AntFarmGame.ApplyWeatherSound`) |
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

- Sem posição no espaço: tudo toca centrado, sem atenuar por distância da câmera.
- Sem sons de tutorial/pop-up nem de passos.
- Não ouvido em Play Mode por mim: os níveis relativos (regras de volume) pedem ajuste de ouvido. O `EmergencyBell` foi só renderizado fora da Unity (pico, fim sem estalo, envelope); timbre (`baseHz` 760, tabela `BellPartials`) e volume pedem ouvido.
