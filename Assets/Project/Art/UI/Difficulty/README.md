# Difficulty — retratos da escolha de dificuldade

Imagens dos cartões do Novo jogo (REQ-184), 640 × 360, no mesmo formato das imagens do glossário (fundo `Glossary/light.png`).

| Arquivo | Dificuldade | Conteúdo |
| --- | --- | --- |
| `Apprentice.png` | Aprendiz | Ovo (`Ants/Egg_Idle_0.png`, 12×) |
| `Easy.png` | Fácil | Larva (`Ants/Larva_Idle_0.png`, 8×) |
| `Normal.png` | Normal | Rainha (`Ants/Rainha/Ant_Walk_0.png`, 4×) |
| `Hard.png` | Difícil | Frente do bicho-pau caminhando (pose do conceito aprovado, `Art/Source~/stick_insect_concept.py`, 2×) |

Para refazer, da raiz do projeto: `python "Assets/Project/Art/UI/Difficulty/Source~/difficulty_portraits.py"`. O setup do menu (`Incrementant/Setup/Criar cena MainMenu`) importa os PNGs como sprite.
