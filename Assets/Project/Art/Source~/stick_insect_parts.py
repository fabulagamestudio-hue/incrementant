"""Exporta as peças do bicho-pau (REQ-131) como PNGs para o rig do jogo.

Usa os mesmos desenhos da prancha do concept (stick_insect_concept.py, ART-042): cada peça deitada no eixo x, virada
para a direita, com o ponto de giro na primeira coluna e na linha do meio (o AntSpriteImporter põe o pivô ali).
São 16 desenhos mais as 5 peças das patas do lado de lá, um tom mais escuro.

    python -I "Assets/Project/Art/Source~/stick_insect_parts.py" Assets/Project/Art/Palette/MasterPalette.hex Assets/Project/Art/Ants/BichoPau
"""
import os
import sys

from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stick_insect_concept as concept  # noqa: E402  (lê a paleta de sys.argv[1])

NAMES = {
    'head': 'Head', 'ant1': 'Antenna1', 'ant2': 'Antenna2', 'pro': 'Prothorax', 'meso': 'Mesothorax',
    'meta': 'Metathorax', 'abd1': 'Abdomen1', 'abd2': 'Abdomen2', 'abd3': 'Abdomen3', 'abd4': 'Abdomen4',
    'cerco': 'Cercus', 'femur': 'Femur', 'tibia': 'Tibia', 'tarso': 'Tarsus', 'femur_g': 'ClawFemur', 'garra': 'Claw',
}


def export(part, path):
    # O giro precisa cair no centro de um texel da primeira coluna e da linha do meio: a altura fica ímpar com o
    # giro no meio, acrescentando linhas vazias embaixo.
    h = max(part.h, part.py * 2 + 1)
    assert part.py * 2 + 1 == h, part.name
    shift = part.px  # a cabeça gira 1 texel para dentro; corta a coluna de trás para o giro ficar na borda
    im = Image.new('RGBA', (part.w - shift, h), (0, 0, 0, 0))
    px = im.load()
    for y in range(part.h):
        for x in range(shift, part.w):
            v = part.g[y][x]
            if v >= 0:
                r, g, b = concept.PAL[v]
                px[x - shift, y] = (r, g, b, 255)
    im.save(path)
    return im.size


def main():
    out = sys.argv[2]
    os.makedirs(out, exist_ok=True)
    parts = concept.build_parts()
    for key, name in NAMES.items():
        for side in ('', '_far'):
            if side and key + side not in parts:
                continue
            path = os.path.join(out, f'StickInsect_{name}{"Far" if side else ""}.png')
            print(os.path.basename(path), export(parts[key + side], path))


if __name__ == '__main__':
    main()
