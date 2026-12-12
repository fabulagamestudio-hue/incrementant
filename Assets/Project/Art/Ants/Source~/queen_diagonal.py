"""Quadros da rainha a 45° (Rainha/Ant_Walk_Diag_0..5 e Ant_Top_Diag_0..5), 2026-12-09.

A Unity gira o sprite com filtro de ponto, e a 45° as patas de 2 texels da rainha somem; por isso ela só girava em
degraus de 90° e não tinha pose na diagonal. Aqui o corpo de cada quadro (sem as patas, de gait_frames.py) é girado 45°
no sentido anti-horário (RotSprite: Scale2x três vezes, giro pelo vizinho mais próximo, volta à grade amostrando o
centro de cada bloco), só com as cores do quadro original e com o contorno refeito; as patas são redesenhadas por
baixo dele, com 2 texels, a partir dos mesmos segmentos girados. O AntSwarmView usa esses quadros nos ângulos ímpares
de 45° e gira o resto em múltiplos de 90°, que não perdem pixel.

Canvas 64 × 64 com o pivô do quadro original no centro (de lado: (32, 24) a partir do alto, o pivô 0,25 do
AntSpriteImporter; de cima: o centro). O importador põe o pivô no centro dos arquivos "_Diag_".

Rode depois de gait_frames.py Rainha (mesmos corpos de Gait/Rainha_*_Body.png e mesmas patas):
    python -I queen_diagonal.py [--sheet prancha.png]
"""
import os
import sys
from math import cos, sin, radians, floor
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)  # python -I não põe a pasta do script no caminho
import gait_frames  # noqa: E402
QUEEN = os.path.join(HERE, "..", "Rainha")
N = 6
SIZE = 64
INK = (27, 24, 21, 255)
CLEAR = (0, 0, 0, 0)
# Pivô de cada vista no quadro reto (x, y a partir do alto, em texels, canto entre pixels).
PIVOTS = {"Walk": (32.0, 24.0), "Top": (32.0, 16.0)}


def scale2x(img):
    """EPX/Scale2x: dobra o tamanho arredondando diagonais sem inventar cores."""
    w, h = img.size
    src = img.load()
    out = Image.new("RGBA", (w * 2, h * 2), CLEAR)
    dst = out.load()

    def px(x, y):
        return src[min(max(x, 0), w - 1), min(max(y, 0), h - 1)]

    for y in range(h):
        for x in range(w):
            p = src[x, y]
            a, b, c, d = px(x, y - 1), px(x + 1, y), px(x - 1, y), px(x, y + 1)
            e0 = c if c == a and c != d and a != b else p
            e1 = a if a == b and a != c and b != d else p
            e2 = c if d == c and d != b and c != a else p
            e3 = b if b == d and b != a and d != c else p
            dst[2 * x, 2 * y], dst[2 * x + 1, 2 * y] = e0, e1
            dst[2 * x, 2 * y + 1], dst[2 * x + 1, 2 * y + 1] = e2, e3
    return out


def rotate45(img, pivot):
    """Gira 45° anti-horário (como na tela) em volta de `pivot`, que vai para o centro do canvas SIZE × SIZE."""
    k = 8
    big = scale2x(scale2x(scale2x(img)))
    bw, bh = big.size
    src = big.load()
    out = Image.new("RGBA", (SIZE, SIZE), CLEAR)
    dst = out.load()
    c, s = cos(radians(45)), sin(radians(45))
    px, py = pivot
    for v in range(SIZE):
        for u in range(SIZE):
            # Centro do texel de saída, em coordenadas y para cima relativas ao pivô.
            dx, dy = u + 0.5 - SIZE / 2, -(v + 0.5 - SIZE / 2)
            # Inverso do giro anti-horário: gira -45°.
            sx, sy = c * dx + s * dy, -s * dx + c * dy
            bx, by = floor((px + sx) * k), floor((py - sy) * k)
            if 0 <= bx < bw and 0 <= by < bh:
                dst[u, v] = src[bx, by]
    return out


def outline(img):
    """Contorno de 1 texel: todo pixel opaco que encosta (4 vizinhos) no vazio vira tinta; tinta solta por dentro some."""
    w, h = img.size
    src = img.load()
    out = img.copy()
    dst = out.load()

    def empty(x, y):
        return not (0 <= x < w and 0 <= y < h) or src[x, y][3] == 0

    for y in range(h):
        for x in range(w):
            if src[x, y][3] == 0:
                continue
            edge = any(empty(x + ox, y + oy) for ox, oy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
            if edge:
                dst[x, y] = INK
    return out


def turn(point, pivot):
    """Centro do texel `point` do quadro reto, girado como em rotate45, em texels do canvas novo."""
    c, s = cos(radians(45)), sin(radians(45))
    dx, dy = point[0] + 0.5 - pivot[0], -(point[1] + 0.5 - pivot[1])
    rx, ry = c * dx - s * dy, s * dx + c * dy
    return round(SIZE / 2 + rx - 0.5), round(SIZE / 2 - ry - 0.5)


def thick_leg(img, a, b):
    """Pata de 2 texels: a linha e uma cópia ao lado, para a esquerda/direita se for mais em pé, para baixo se deitada."""
    steep = abs(b[1] - a[1]) >= abs(b[0] - a[0])
    ox, oy = (1, 0) if steep else (0, 1)
    gait_frames.line(img, a, b)
    gait_frames.line(img, (a[0] + ox, a[1] + oy), (b[0] + ox, b[1] + oy))


def diagonal(view, f):
    base = gait_frames.body("Rainha", view)
    parts = gait_frames.side_queen_parts if view == "Walk" else gait_frames.top_queen_parts
    body, segments = parts(base, f)
    pivot = PIVOTS[view]
    out = Image.new("RGBA", (SIZE, SIZE), CLEAR)
    for a, b in segments:
        thick_leg(out, turn(a, pivot), turn(b, pivot))
    out.alpha_composite(outline(rotate45(body, pivot)))
    return out


def main():
    args = sys.argv[1:]
    sheet = args[args.index("--sheet") + 1] if "--sheet" in args else None
    rows = []
    for view in ("Walk", "Top"):
        row = []
        for i in range(N):
            out = diagonal(view, i)
            out.save(os.path.join(QUEEN, f"Ant_{view}_Diag_{i}.png"))
            row.append(out)
        rows.append(row)
    print(f"Rainha: {N}+{N} quadros a 45°")
    if sheet:
        s, pad, bg = 6, 6, (88, 68, 50, 255)
        im = Image.new("RGBA", (N * (SIZE * s + pad) + pad, len(rows) * (SIZE * s + pad) + pad), bg)
        for r, frames in enumerate(rows):
            for i, f in enumerate(frames):
                im.alpha_composite(f.resize((SIZE * s, SIZE * s), Image.NEAREST),
                                   (pad + i * (SIZE * s + pad), pad + r * (SIZE * s + pad)))
        im.save(sheet)


if __name__ == "__main__":
    main()
