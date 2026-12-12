"""Desenha as cinco linhas da parede fortificada (REQ-104) no TerrainAtlas.png, 8x8 texels por célula, só cores da paleta mestra.

As linhas ficam depois do cogumelo de terra (CellTileArt.FortifyRow(valor) = SoilGlowRow + valor), uma por valor de
Fortification: 1 terra batida, 2 pedra, 3 a 5 placa de cobre, ferro e ouro. Como as salas construídas, cada desenho é
feito de unidades alinhadas à grade das células, para o trabalho das formigas se distinguir da terra natural; uma parede
isolada mostra unidades inteiras. Luz de cima à esquerda.
Se o PNG ainda tem as 61 linhas de antes, as cinco são acrescentadas em cima (a linha 0 fica embaixo); rodar de novo só redesenha.
Uso: python -I fortified_walls.py <MasterPalette.hex> <TerrainAtlas.png> [prévia.png]
"""
import sys

import numpy as np
from PIL import Image

TILE = 64
CELL = 8
OLD_ROWS = 63  # linhas do atlas antes da fortificação (com a pedra solta, 2026-12-04, e a Escola, 2026-12-05) (a última é o cogumelo de terra)
COUNT = 5

# Placas de metal: aro (fresta entre placas), sombra, face, luz, brilho e mancha (pátina, ferrugem ou nada).
METALS = [
    dict(rim=32, shadow=8, face=34, light=12, shine=7, spot=42),   # cobre, com pátina verde
    dict(rim=0, shadow=17, face=18, light=44, shine=45, spot=8),   # ferro, com ferrugem
    dict(rim=8, shadow=11, face=12, light=13, shine=16, spot=None),  # ouro, limpo
]


def load_palette(path):
    return np.array([[int(l.strip()[i:i + 2], 16) for i in (0, 2, 4)] for l in open(path) if l.strip()], np.uint8)


def rng_for(seed):
    return np.random.default_rng(seed)


def earth(rng):
    """Terra batida: um bloco de taipa por célula, em camadas socadas, junta escura embaixo e à direita."""
    idx = np.zeros((TILE, TILE), np.uint8)
    for cy in range(TILE // CELL):
        for cx in range(TILE // CELL):
            band = rng.integers(0, 2)  # a linha de socagem sobe ou desce um texel de bloco para bloco
            for y in range(CELL):
                for x in range(CELL):
                    if x == CELL - 1 or y == CELL - 1:
                        c = 2
                    elif y == 0 or x == 0:
                        c = 10
                    elif y == 3 + band:
                        c = 3
                    elif y == CELL - 2 or x == CELL - 2:
                        c = 4
                    else:
                        c = 9
                    idx[cy * CELL + y, cx * CELL + x] = c
            for _ in range(rng.integers(0, 3)):  # pedrinhas na massa
                x, y = rng.integers(1, CELL - 2), rng.integers(1, CELL - 2)
                if idx[cy * CELL + y, cx * CELL + x] == 9:
                    idx[cy * CELL + y, cx * CELL + x] = rng.choice([18, 20])
    return idx


def stone(rng):
    """Pedra: silhares de 8 x 4 texels em amarração corrida (meia célula), argamassa escura, luz no alto."""
    idx = np.zeros((TILE, TILE), np.uint8)
    half = CELL // 2
    for y in range(TILE):
        course, iy = y // half, y % half
        shift = (course % 2) * half
        for x in range(TILE):
            bx = (x + shift) % TILE
            brick, ix = bx // CELL, bx % CELL
            r = rng_for(course * 97 + brick)
            face = 19 if r.random() < 0.5 else 18
            if iy == half - 1 or ix == CELL - 1:
                c = 1
            elif iy == 0 or ix == 0:
                c = 20
            elif iy == half - 2 or ix == CELL - 2:
                c = 17 if face == 18 else 18
            else:
                c = face
            idx[y, x] = c
    return idx


def plate(rng, m):
    """Placa de metal de uma célula: bisel claro no alto e à esquerda, fresta escura embaixo e à direita, quatro rebites."""
    idx = np.zeros((TILE, TILE), np.uint8)
    rivets = {(1, 1), (5, 1), (1, 5), (5, 5)}
    for cy in range(TILE // CELL):
        for cx in range(TILE // CELL):
            streak = rng.random() < 0.4
            for y in range(CELL):
                for x in range(CELL):
                    if x == CELL - 1 or y == CELL - 1:
                        c = m['rim']
                    elif (x, y) in rivets:
                        c = m['shine']
                    elif y == 0 or x == 0:
                        c = m['light']
                    elif y == CELL - 2 or x == CELL - 2:
                        c = m['shadow']
                    elif streak and x - y == 1 and 2 <= x <= 4:
                        c = m['light']
                    else:
                        c = m['face']
                    idx[cy * CELL + y, cx * CELL + x] = c
            if m['spot'] is not None and rng.random() < 0.35:
                x, y = rng.integers(2, 5), rng.integers(2, 5)
                idx[cy * CELL + y, cx * CELL + x] = m['spot']
    return idx


def build():
    return [earth(rng_for(104)), stone(rng_for(204))] + [plate(rng_for(304 + i), m) for i, m in enumerate(METALS)]


def row_slice(row, rows):
    top = TILE * (rows - 1 - row)  # linha 0 embaixo no PNG
    return slice(top, top + TILE)


if __name__ == '__main__':
    pal = load_palette(sys.argv[1])
    atlas = np.array(Image.open(sys.argv[2]).convert('RGB'))
    rows = atlas.shape[0] // TILE
    if rows * TILE != atlas.shape[0] or atlas.shape[1] != TILE:
        raise SystemExit(f'tamanho inesperado: {atlas.shape}')
    if rows == OLD_ROWS:
        atlas = np.concatenate([np.zeros((TILE * COUNT, TILE, 3), np.uint8), atlas], axis=0)
        rows += COUNT
    elif rows != OLD_ROWS + COUNT:
        raise SystemExit(f'esperava {OLD_ROWS} ou {OLD_ROWS + COUNT} linhas, achei {rows}')
    tiles = build()
    for i, idx in enumerate(tiles):
        atlas[row_slice(OLD_ROWS + i, rows)] = pal[idx]
    palset = {tuple(int(v) for v in c) for c in pal}
    assert all(tuple(int(v) for v in c) in palset for c in np.unique(atlas.reshape(-1, 3), axis=0)), 'cor fora da paleta'
    Image.fromarray(atlas).save(sys.argv[2])
    if len(sys.argv) > 3:
        # Prévia: cada linha num recorte de 4 x 3 células sobre a terra do atlas, para ver a parede encostada no natural.
        dirt = atlas[row_slice(1, rows)]
        strips = []
        for i in range(COUNT):
            img = dirt[:CELL * 4].copy()
            img[CELL:CELL * 3, CELL * 2:CELL * 6] = atlas[row_slice(OLD_ROWS + i, rows)][CELL:CELL * 3, CELL * 2:CELL * 6]
            strips.append(img)
            strips.append(np.zeros((CELL * 4, 4, 3), np.uint8) + pal[0])
        both = np.concatenate(strips[:-1], axis=1)
        Image.fromarray(both).resize((both.shape[1] * 6, both.shape[0] * 6), Image.NEAREST).save(sys.argv[3])
    print('ok', atlas.shape, 'linhas', rows)
