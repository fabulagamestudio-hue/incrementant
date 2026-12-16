"""Exporta as peças da minhoca (REQ-235) como PNGs para o jogo.

Usa os desenhos da prancha do concept aprovado (prey_creatures_concept.py, REQ-232): cauda, corpo com anéis, clitelo
(o anel laranja, sexto segmento) e cabeça com a boca; cada uma viva e morta (tons de terra, como no concept), mais o
pedaço que a formiga leva na boca (morto, do tamanho de um item). Todas viradas para a direita, com a base do corpo na
última linha do PNG e o ponto de encaixe no meio da largura: o AntSpriteImporter põe o pivô em (meio, base), e o jogo
encaixa as peças em fila a cada passo do concept (30 texels).

    python -I "Assets/Project/Art/Source~/earthworm_parts.py" Assets/Project/Art/Palette/MasterPalette.hex Assets/Project/Art/Terrain/TerrainAtlas.png Assets/Project/Art/Ants/Ant_Walk_0.png Assets/Project/Art/Ants/Minhoca
"""
import os
import sys

from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import prey_creatures_concept as concept  # noqa: E402  (lê paleta, atlas e formiga de sys.argv[1..3])

FEET = 14  # base do corpo no concept: do alto do segmento (dy 0) até a última linha
PIECES = {
    'Tail': (concept.min_tail(), concept.MINHOCA, 0),
    'Body': (concept.min_body(), concept.MINHOCA, 0),
    'Clitellum': (concept.min_clitelo(), concept.CLITELO, -1),
    'Head': (concept.min_head(), concept.MINHOCA, 0),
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


def export(grid, colors, dy, dead, path):
    # linhas do concept de cima até a base; o clitelo, um texel mais alto, perde a linha que passaria da base
    rows = FEET - dy
    im = Image.new('RGBA', (grid.w, rows), (0, 0, 0, 0))
    px = im.load()
    for y in range(min(rows, grid.h)):
        for x in range(grid.w):
            c = color(grid.g[y][x], colors, dead)
            if c:
                px[x, y] = c
    im.save(path)
    return im.size


def main():
    out = sys.argv[4]
    os.makedirs(out, exist_ok=True)
    for name, (grid, colors, dy) in PIECES.items():
        for dead in (False, True):
            path = os.path.join(out, f'Earthworm_{name}{"Dead" if dead else ""}.png')
            print(os.path.basename(path), export(grid, colors, dy, dead, path))
    chunk = concept.CHUNK['minhoca']
    path = os.path.join(out, 'Earthworm_Chunk.png')
    im = Image.new('RGBA', (chunk.w, chunk.h), (0, 0, 0, 0))
    px = im.load()
    for y in range(chunk.h):
        for x in range(chunk.w):
            c = color(chunk.g[y][x], concept.MINHOCA, True)
            if c:
                px[x, y] = c
    im.save(path)
    print(os.path.basename(path), im.size)


if __name__ == '__main__':
    main()
