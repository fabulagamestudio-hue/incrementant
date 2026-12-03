# Áudio — Acompanhamento de produção

**Projeto:** Incrementant
**Setor:** AUDIO
**Última avaliação:** 2026-10-26

## Resumo

Os efeitos sonoros existem e são sintetizados em código (`SfxSynth`), tocados por `GameAudio` com os volumes das configurações (AUD-001). Desde 2026-10-20 os sons da colônia são espaciais: volume pela distância ao centro da câmera e pelo zoom, e lado no estéreo (AUD-002, REQ-041), aprovado pelo desenvolvedor em 2026-10-20. Desde 2026-10-26 o menu e a partida têm música própria, gerada no ElevenLabs e escolhida pelo desenvolvedor (AUD-003, REQ-094).

## Itens

| ID | Título | Estado | Prioridade | Evidência | Dependências | Verificado em |
|---|---|---|---|---|---|---|
| AUD-001 | Efeitos sonoros (SFX) do jogo, respeitando o volume de efeitos das configurações | IMPLEMENTED | UNDEFINED | [GameAudio.cs](../Assets/Project/Scripts/Runtime/Audio/GameAudio.cs), [SfxSynth.cs](../Assets/Project/Scripts/Runtime/Audio/SfxSynth.cs), [SfxSynthTests.cs](../Assets/Project/Scripts/Tests/EditMode/SfxSynthTests.cs); guia [AudioGuide.md](../Assets/Project/Scripts/Runtime/Audio/AudioGuide.md) | REQ-023, PRG-031 | 2026-10-20 |
| AUD-002 | Som espacial da colônia: volume pela distância ao centro da câmera e pelo zoom, lado no estéreo | DONE | UNDEFINED | [AntColony.Audio.cs](../Assets/Project/Scripts/Runtime/Colony/AntColony.Audio.cs), `AntFarmGame.SpatialSfxVolume`; curva conferida no editor com a câmera da cena; suíte EditMode 320/327 na Unity (as 7 falhas são as de KI-022); aprovado pelo desenvolvedor em 2026-10-20 | REQ-041, AUD-001 | 2026-10-20 |
| AUD-003 | Música do menu e da partida (ElevenLabs Music v2.5, clima de savana/floresta, menu ~4 min e partida ~3 min, de vez em quando com silêncio de 1 a 3 min e sorteio entre ela e seis faixas do `Tribal Jungle Music Free Pack`, crossfade entre cenas) | VERIFIED | UNDEFINED | [Music_Menu.mp3](../Assets/Project/Audio/Music/Music_Menu.mp3), [Music_Gameplay.mp3](../Assets/Project/Audio/Music/Music_Gameplay.mp3), `SceneMusic` nas cenas `MainMenu` e `AntFarm`; versões escolhidas pelo desenvolvedor em 2026-10-26 (a 1ª escolha, alegre demais no jogo, foi trocada no mesmo dia pela v2 de savana/floresta); Play Mode pelo agente em 2026-10-26: o `MusicPlayer` tocou `Music_Menu` no `MainMenu` e, ao carregar `AntFarm`, passou para `Music_Gameplay` com crossfade (a do menu parou), sem erro no console; guia [AudioGuide.md](../Assets/Project/Scripts/Runtime/Audio/AudioGuide.md) ("Música"); sorteio das faixas extras conferido em Play Mode pelo agente em 2026-10-26 com faixas de teste | REQ-094 | 2026-10-26 |

## Detalhes

- Nenhum.

## Riscos e bloqueios

- Nenhum.

## Não verificado

- Os sons em si (AUD-001) não têm aprovação registrada; em 2026-10-26 a troca por SFX gravados (REQ-095) foi desfeita a pedido; o som espacial (AUD-002) foi aprovado.
- A emenda do laço das músicas (AUD-003) não foi ouvida: o fim de cada faixa pode não casar com o começo.
- REQ-023 segue PLANNED no registro, embora os SFX existam; falta o desenvolvedor dizer se a parte de SFX está atendida.
