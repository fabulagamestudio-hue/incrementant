# Áudio — Acompanhamento de produção

**Projeto:** Incrementant
**Setor:** AUDIO
**Última avaliação:** 2026-12-09

## Resumo

Os efeitos sonoros existem e são sintetizados em código (`SfxSynth`), tocados por `GameAudio` com os volumes das configurações (AUD-001). Desde 2026-10-20 os sons da colônia são espaciais: volume pela distância ao centro da câmera e pelo zoom, e lado no estéreo (AUD-002, REQ-041), aprovado pelo desenvolvedor em 2026-10-20. Desde 2026-10-26 o menu e a partida têm música própria, gerada no ElevenLabs e escolhida pelo desenvolvedor (AUD-003, REQ-094). Em 2026-12-09 os eventos da colônia e do mundo que não tinham som ganharam 14 sons sintetizados (AUD-004, REQ-168) e a chuva passou a soar pela câmera (AUD-005, REQ-169), ambos aprovados pelo desenvolvedor no mesmo dia.

## Itens

| ID | Título | Estado | Prioridade | Evidência | Dependências | Verificado em |
|---|---|---|---|---|---|---|
| AUD-001 | Efeitos sonoros (SFX) do jogo, respeitando o volume de efeitos das configurações | IMPLEMENTED | UNDEFINED | [GameAudio.cs](../Assets/Project/Scripts/Runtime/Audio/GameAudio.cs), [SfxSynth.cs](../Assets/Project/Scripts/Runtime/Audio/SfxSynth.cs), [SfxSynthTests.cs](../Assets/Project/Scripts/Tests/EditMode/SfxSynthTests.cs); guia [AudioGuide.md](../Assets/Project/Scripts/Runtime/Audio/AudioGuide.md) | REQ-023, PRG-031 | 2026-10-20 |
| AUD-002 | Som espacial da colônia: volume pela distância ao centro da câmera e pelo zoom, lado no estéreo | DONE | UNDEFINED | [AntColony.Audio.cs](../Assets/Project/Scripts/Runtime/Colony/AntColony.Audio.cs), `AntFarmGame.SpatialSfxVolume`; curva conferida no editor com a câmera da cena; suíte EditMode 320/327 na Unity (as 7 falhas são as de KI-022); aprovado pelo desenvolvedor em 2026-10-20 | REQ-041, AUD-001 | 2026-10-20 |
| AUD-003 | Música do menu e da partida (ElevenLabs Music v2.5, clima de savana/floresta, menu ~4 min e partida ~3 min, de vez em quando com silêncio de 1 a 3 min e sorteio entre ela e seis faixas do `Tribal Jungle Music Free Pack`, crossfade entre cenas) | VERIFIED | UNDEFINED | [Music_Menu.mp3](../Assets/Project/Audio/Music/Music_Menu.mp3), [Music_Gameplay.mp3](../Assets/Project/Audio/Music/Music_Gameplay.mp3), `SceneMusic` nas cenas `MainMenu` e `AntFarm`; versões escolhidas pelo desenvolvedor em 2026-10-26 (a 1ª escolha, alegre demais no jogo, foi trocada no mesmo dia pela v2 de savana/floresta); Play Mode pelo agente em 2026-10-26: o `MusicPlayer` tocou `Music_Menu` no `MainMenu` e, ao carregar `AntFarm`, passou para `Music_Gameplay` com crossfade (a do menu parou), sem erro no console; guia [AudioGuide.md](../Assets/Project/Scripts/Runtime/Audio/AudioGuide.md) ("Música"); sorteio das faixas extras conferido em Play Mode pelo agente em 2026-10-26 com faixas de teste | REQ-094 | 2026-10-26 |
| AUD-004 | Sons dos eventos da colônia e do mundo que não tinham nenhum: nutriente na rainha, corpo comido, equipamento vestido, cria destruída, inimigo fugindo, gotas (orvalho, água, melada, néctar), conversões das salas, apodrecer, queda de folha e de minério, começo da chuva e trovão | VERIFIED | UNDEFINED | [SfxId.cs](../Assets/Project/Scripts/Runtime/Audio/SfxId.cs), [SfxSynth.cs](../Assets/Project/Scripts/Runtime/Audio/SfxSynth.cs), `GameAudio.BuildRules`, `Emit` nos `AntColony*.cs`, eventos `LitterFall.Fell`/`NectarDrip.Dripped`/`LooseOreFall.Landed`, `AntFarmGame.PlayWeatherCue`; guia [AudioGuide.md](../Assets/Project/Scripts/Runtime/Audio/AudioGuide.md) ("Onde cada som toca"); compilado na Unity sem erros; suíte EditMode em 2026-12-09: 801 de 866 passaram, 63 ignorados e 2 falhas, as duas de KI-082 (`TerrainRenderCacheTests`, sem relação com áudio); `SfxSynthTests` e `LooseOreFallTests` 8/8 (teste novo do aviso de queda do minério); aprovado pelo desenvolvedor em jogo em 2026-12-09 | REQ-168, AUD-001, AUD-002 | 2026-12-09 |
| AUD-006 | Trovão a cada raio da tempestade (o `SfxId.Thunder` existente, também no Desligado dos efeitos visuais), além do que já tocava quando a tempestade começa | VERIFIED | UNDEFINED | `AntFarmGame.Update` e `PlayWeatherCue` com `StormAtmosphere.Step`/`Strike`; guia [AudioGuide.md](../Assets/Project/Scripts/Runtime/Audio/AudioGuide.md); compilado na Unity sem erros; não ouvido pelo agente; aprovado pelo desenvolvedor em jogo em 2026-12-09 ("tudo aprovado") (REQ-171) | AUD-004, ART-045 | 2026-12-09 |
| AUD-005 | Volume da chuva pela câmera: cheio com o chão da superfície na tela, abafado no fundo do formigueiro e mais baixo com o zoom afastado | VERIFIED | UNDEFINED | `AntFarmGame.RainListenFactor`, campo `Rain Deep Volume`; guia [AudioGuide.md](../Assets/Project/Scripts/Runtime/Audio/AudioGuide.md) ("Chuva"); compilado na Unity sem erros; aprovado pelo desenvolvedor em jogo em 2026-12-09 | REQ-169, AUD-002 | 2026-12-09 |

## Detalhes

- Nenhum.

## Riscos e bloqueios

- Nenhum.

## Não verificado

- Os sons em si (AUD-001) não têm aprovação registrada; em 2026-10-26 a troca por SFX gravados (REQ-095) foi desfeita a pedido; o som espacial (AUD-002) foi aprovado.
- A emenda do laço das músicas (AUD-003) não foi ouvida: o fim de cada faixa pode não casar com o começo.
- Seguem com som emprestado de outro evento (fogão, fornalha, bigorna, hospital, escola, pulgão, rainha, bicho-pau) e sem som na interface (hover, painéis, pausa, velocidade, salvar, alertas); lista no [AudioGuide.md](../Assets/Project/Scripts/Runtime/Audio/AudioGuide.md) ("Pendências"). Proposta feita em 2026-12-09, o desenvolvedor escolheu só os sem som fora da interface.
- REQ-023 segue PLANNED no registro, embora os SFX existam; falta o desenvolvedor dizer se a parte de SFX está atendida.
