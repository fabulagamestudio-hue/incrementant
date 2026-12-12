"""Arte da água (REQ-173, variante B aprovada em 2026-12-09), 8 texels por célula, só paleta mestra.

Gera:
  WaterArt.png (64 x 120, RGBA), de cima para baixo, faixas de 8 texels de altura:
    0..7  superfície, 8 quadros: contorno (0) em cima, crista clara (31) com espuma (45), corpo 30 com riscos de luz (31)
          e um brilho branco (46) que pisca. A crista ondula 1 texel numa onda de 16 texels que anda 2 texels por quadro.
    8     corpo fundo (29 com riscos 30), para as células com água em cima; o shader o faz derivar devagar.
    9     respingo da chuva, 3 quadros de 8 x 8 em x = 0, 8, 16.
    10..14 água guardada (opção 2 aprovada em 2026-12-09): cuia de casca de semente (barro 9, 10, 11, contorno 0) com
          1 a 5 linhas de água (faixa 10 + nível - 1), 8 quadros de 8 x 8 em x = 0, 8, ..., 56: crista 31 com espuma 45
          e brilho 46 que piscam, corpo 30, fundo 29. Tudo opaco.
  Alfa: 255 = opaco (contorno, espuma, brilho, respingo), 128 = água (o shader usa a opacidade da água), 0 = nada.
  Item_Water.png (8 x 8, RGBA): a gota que a formiga leva na boca.

Uso:
  python -I "Assets/Project/Art/Terrain/Source~/water_art.py" Assets/Project/Art/Palette/MasterPalette.hex \
      Assets/Project/Art/Terrain/WaterArt.png Assets/Project/Art/Ants/Item_Water.png [prévia.png]
"""
import math
import sys

from PIL import Image

C = 8
WIDTH = 64
FRAMES = 8
OUTLINE, W_DEEP, W_MID, W_LIGHT, FOAM, SPARK = 0, 29, 30, 31, 45, 46
OPAQUE, WATER = 255, 128


def h(x, y, s=0):
    return ((x * 73856093) ^ (y * 19349663) ^ (s * 83492791)) & 0xFFFF


def body_texel(x, y, deep):
    """Corpo: riscos de luz de 3 texels a cada ~18, em linhas alternadas (x já no espaço da textura, 0..63)."""
    if y % 4 == 2 and h((x % WIDTH) // 3, y // 4, 7) % 6 == 0:
        return W_MID if deep else W_LIGHT
    return W_DEEP if deep else W_MID


def surface_dip(x, t):
    """1 onde a crista afunda 1 texel. Onda de 16 texels, anda 2 texels por quadro: 8 quadros fecham o ciclo."""
    return 1 if math.sin(2 * math.pi * ((x - t * 2) / 16.0)) < -0.35 else 0


def surface_frame(t):
    rows = [[None] * WIDTH for _ in range(C)]
    for x in range(WIDTH):
        top = surface_dip(x, t)
        for y in range(top, C):
            if y == top:
                rows[y][x] = (OUTLINE, OPAQUE)
            elif y == top + 1:
                rows[y][x] = (FOAM, OPAQUE) if h(x, 3, t // 2) % 11 == 0 else (W_LIGHT, WATER)
            else:
                rows[y][x] = (body_texel(x, y, False), WATER)
    # brilho que pisca: um por célula, em 1 de cada 3 células, muda de lugar a cada 2 quadros
    for gx in range(WIDTH // C):
        if h(gx, t // 2, 9) % 3 != 0:
            continue
        sx = gx * C + h(gx, t // 2, 5) % (C - 1)
        sy = surface_dip(sx, t) + 3
        rows[sy][sx] = (SPARK, OPAQUE)
        rows[sy][sx + 1] = (W_LIGHT, WATER)
    return rows


def deep_band():
    return [[(body_texel(x, y, True), WATER) for x in range(WIDTH)] for y in range(C)]


SPLASH = [
    ["........", "........", "........", "........", "........", "...33...", "..3113..", "........"],
    ["........", "........", "........", "..3..3..", ".3....3.", "........", "..1111..", "........"],
    ["........", "........", ".3....3.", "........", "3......3", "........", "........", "........"],
]
SPLASH_MAP = {"1": W_MID, "3": W_LIGHT}


def splash_band():
    rows = [[None] * WIDTH for _ in range(C)]
    for f, art in enumerate(SPLASH):
        for y, line in enumerate(art):
            for x, ch in enumerate(line):
                if ch != ".":
                    rows[y][f * C + x] = (SPLASH_MAP[ch], OPAQUE)
    return rows


CUP = [
    "........",
    "........",
    "0b....d0",
    "0b....d0",
    "0b....d0",
    "0b....d0",
    ".0cccc0.",
    "..0000..",
]
CUP_MAP = {"0": OUTLINE, "b": 11, "c": 10, "d": 9}
CUP_LEVELS = 5


def cup_band(level):
    """Cuia com level linhas de água (de baixo para cima: linhas 5..1 da célula), 8 quadros lado a lado."""
    rows = [[None] * WIDTH for _ in range(C)]
    for t in range(FRAMES):
        ox = t * C
        for y, line in enumerate(CUP):
            for x, ch in enumerate(line):
                if ch != ".":
                    rows[y][ox + x] = (CUP_MAP[ch], OPAQUE)
        top = CUP_LEVELS + 1 - level
        spark_x = 2 + h(level, t // 2, 3) % 4 if h(level, t // 2, 4) % 3 == 0 else -1
        for y in range(top, CUP_LEVELS + 1):
            x0, x1 = (1, 7) if y == 1 else (2, 6)
            for x in range(x0, x1):
                if y == top:
                    v = FOAM if h(x, level, t // 2) % 9 == 0 else W_LIGHT
                    if x == spark_x:
                        v = SPARK
                elif y == CUP_LEVELS:
                    v = W_DEEP
                else:
                    v = W_MID
                rows[y][ox + x] = (v, OPAQUE)
    return rows


DROP = [
    "...0....",
    "..030...",
    ".03110..",
    "0341110.",
    "0311110.",
    "0311210.",
    ".02220..",
    "..000...",
]
DROP_MAP = {"0": OUTLINE, "1": W_MID, "2": W_DEEP, "3": W_LIGHT, "4": SPARK}


def main():
    pal = [tuple(int(l[i:i + 2], 16) for i in (0, 2, 4)) for l in open(sys.argv[1]).read().split()]
    bands = [surface_frame(t) for t in range(FRAMES)] + [deep_band(), splash_band()]         + [cup_band(level) for level in range(1, CUP_LEVELS + 1)]
    art = Image.new("RGBA", (WIDTH, C * len(bands)), (0, 0, 0, 0))
    for b, band in enumerate(bands):
        for y, row in enumerate(band):
            for x, v in enumerate(row):
                if v is not None:
                    art.putpixel((x, b * C + y), pal[v[0]] + (v[1],))
    art.save(sys.argv[2])

    drop = Image.new("RGBA", (C, C), (0, 0, 0, 0))
    for y, line in enumerate(DROP):
        for x, ch in enumerate(line):
            if ch != ".":
                drop.putpixel((x, y), pal[DROP_MAP[ch]] + (255,))
    drop.save(sys.argv[3])

    # Conferência: nenhuma cor fora da paleta.
    for im in (art, drop):
        for p in im.getdata():
            if p[3] and p[:3] not in pal:
                raise SystemExit(f"cor fora da paleta: {p}")

    if len(sys.argv) > 4:
        # Prévia: a textura sobre o tom do túnel, com a água a 0,7, ampliada 8x, e a gota ao lado.
        tunnel = pal[1]
        prev = Image.new("RGB", (WIDTH + 2 * C, art.height), tunnel)
        for y in range(art.height):
            for x in range(WIDTH):
                r, g, b, a = art.getpixel((x, y))
                k = 1.0 if a == OPAQUE else 0.7 if a else 0.0
                prev.putpixel((x, y), tuple(int(tunnel[i] * (1 - k) + (r, g, b)[i] * k) for i in range(3)))
        prev.paste(drop, (WIDTH + C // 2, 0), drop)
        prev.resize((prev.width * 8, prev.height * 8), Image.NEAREST).save(sys.argv[4])
    print("ok")


if __name__ == "__main__":
    main()
