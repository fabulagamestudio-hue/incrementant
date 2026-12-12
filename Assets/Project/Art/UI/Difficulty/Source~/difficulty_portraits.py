"""Monta as quatro imagens da escolha de dificuldade do Novo jogo (640x360, o mesmo formato do glossário).

Aprendiz = ovo, Fácil = larva, Normal = rainha, Difícil = bicho-pau. O fundo é a foto da sala iluminada do glossário (light.png) e os
sprites entram ampliados por fator inteiro (vizinho mais próximo). O bicho-pau não tem sprite inteiro no jogo (é montado
por esqueleto): a pose de caminhada sai do script do conceito aprovado (Art/Source~/stick_insect_concept.py), com a
paleta mestra. Rode da raiz do projeto:

    python "Assets/Project/Art/UI/Difficulty/Source~/difficulty_portraits.py"

Grava Apprentice.png, Easy.png, Normal.png e Hard.png em Assets/Project/Art/UI/Difficulty.
"""
import os
import sys

from PIL import Image

ART = 'Assets/Project/Art'
OUT = os.path.join(ART, 'UI/Difficulty')
sys.argv = [sys.argv[0], os.path.join(ART, 'Palette/MasterPalette.hex')]
sys.path.insert(0, os.path.join(ART, 'UI/Glossary/Source~'))
sys.path.insert(0, os.path.join(ART, 'Source~'))
import compose_sprites as glossary  # noqa: E402
import stick_insect_concept as concept  # noqa: E402


def save(im, name):
    im.convert('RGB').save(os.path.join(OUT, name + '.png'))
    print(name)


def place(sprite_img, floor):
    bg = glossary.background()
    bg.alpha_composite(sprite_img, ((bg.width - sprite_img.width) // 2, floor - sprite_img.height))
    return bg


def stick_insect(scale, front_width):
    """
    Pose de caminhada do conceito, sem chão nem formigas, recortada no contorno e ampliada. Só a frente do corpo
    (<front_width> texels a partir da ponta da garra) cabe na imagem com o bicho grande o bastante para ler no botão.
    """
    P = concept.build_parts()
    W, H, GY = 420, 216, 168
    canvas = [[-1] * W for _ in range(H)]
    tilts = [-0.42, -0.22, -0.1, -0.03, 0.0, 0.0, -0.08]
    feet = {'hind': (70, GY), 'hind_far': (110, GY), 'mid': (230, GY), 'mid_far': (190, GY)}
    concept.creature(canvas, P, (52, GY - 92), tilts, feet, ((404, GY - 56), 0.55), ((356, GY), 1.25), (-0.45, -0.15))
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    px = im.load()
    for y in range(H):
        for x in range(W):
            v = canvas[y][x]
            if isinstance(v, tuple):
                px[x, y] = v + (255,)
            elif v >= 0:
                px[x, y] = concept.PAL[v] + (255,)
    left, top, right, bottom = im.getbbox()
    im = im.crop((max(left, right - front_width), top, right, bottom))
    return im.resize((im.width * scale, im.height * scale), Image.NEAREST)


if __name__ == '__main__':
    save(place(glossary.sprite('Ants/Egg_Idle_0.png', 12), 260), 'Apprentice')
    save(place(glossary.sprite('Ants/Larva_Idle_0.png', 8), 260), 'Easy')
    save(place(glossary.sprite('Ants/Rainha/Ant_Walk_0.png', 4), 300), 'Normal')
    save(place(stick_insect(2, 300), 360), 'Hard')
