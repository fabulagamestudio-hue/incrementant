"""Exporta as peças da lagarta (REQ-234) como PNGs para o jogo.

Usa os desenhos da prancha do concept aprovado (prey_creatures_concept.py, REQ-232): cauda com o chifre, corpo com
falsas pernas, corpo sem pernas, cabeça; cada uma viva e morta (tons de terra, como no concept), mais o pedaço que a
formiga leva na boca (morto, do tamanho de um item). Todas viradas para a direita, com os pés na última linha do PNG e
o ponto de encaixe no meio da largura: o AntSpriteImporter põe o pivô em (meio, base), e o jogo encaixa as peças em
fila a cada passo do concept (17 texels). A cabeça ganha colunas vazias à direita para o encaixe cair no meio.

    python -I "Assets/Project/Art/Source~/caterpillar_parts.py" Assets/Project/Art/Palette/MasterPalette.hex Assets/Project/Art/Terrain/TerrainAtlas.png Assets/Project/Art/Ants/Ant_Walk_0.png Assets/Project/Art/Ants/Lagarta
"""
import os
import sys

from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import prey_creatures_concept as concept  # noqa: E402  (lê paleta, atlas e formiga de sys.argv[1..3])

FEET = 22  # linha dos pés no concept: do alto do corpo (dy 0) até o pé
# ponto de encaixe (coluna) de cada peça: o meio dos 20 texels do corpo; a cabeça encaixa 11 texels para dentro
PIECES = {
    'Tail': (concept.lag_tail(), concept.LAGARTA, -7, 10),
    'Body': (concept.lag_body(), concept.LAGARTA, 0, 10),
    'BodyBare': (concept.lag_body(False), concept.LAGARTA, 0, 10),
    'Head': (concept.lag_head(), concept.CABECA, 3, 11),
}


def color(ch, colors, dead):
    if ch == '.':
        return None
    v = 0 if ch == '0' else colors.get(ch)
    if v is None:
        return None
    if dead:
        v = concept.DEAD.get(v, v)
    r, g, b = concept.PAL[v]
    return r, g, b, 255


def export(grid, colors, dy, anchor, dead, path):
    # linhas do concept de cima até a dos pés; a peça fica com os pés na última linha
    rows = FEET - dy
    half = max(anchor, grid.w - anchor)
    w = half * 2
    left = half - anchor
    im = Image.new('RGBA', (w, rows), (0, 0, 0, 0))
    px = im.load()
    for y in range(min(rows, grid.h)):
        for x in range(grid.w):
            c = color(grid.g[y][x], colors, dead)
            if c:
                px[left + x, y] = c
    im.save(path)
    return im.size


def main():
    out = sys.argv[4]
    os.makedirs(out, exist_ok=True)
    for name, (grid, colors, dy, anchor) in PIECES.items():
        for dead in (False, True):
            path = os.path.join(out, f'Caterpillar_{name}{"Dead" if dead else ""}.png')
            print(os.path.basename(path), export(grid, colors, dy, anchor, dead, path))
    chunk = concept.CHUNK['lagarta']
    path = os.path.join(out, 'Caterpillar_Chunk.png')
    im = Image.new('RGBA', (chunk.w, chunk.h), (0, 0, 0, 0))
    px = im.load()
    for y in range(chunk.h):
        for x in range(chunk.w):
            c = color(chunk.g[y][x], concept.LAGARTA, True)
            if c:
                px[x, y] = c
    im.save(path)
    print(os.path.basename(path), im.size)


if __name__ == '__main__':
    main()
