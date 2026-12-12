#!/usr/bin/env python
"""
Classes por troca de rampa (REQ-114, 2026-12-05): copia os 12 quadros da operária (Operaria/Ant_Walk_0..5 e Ant_Top_0..5)
trocando a rampa vermelha dela (sombra, base, luz) pela rampa da classe, sem traço próprio de silhueta. O resto (contorno,
olho, brilho) fica igual. Idempotente: lê sempre de Operaria/ e regrava as pastas da tabela.
A cozinheira (REQ-118, 2026-12-06) ganha ainda o chapéu de cozinheiro e a médica (REQ-145, 2026-12-07) a touca branca
com a cruz vermelha (HATS), postos por cima em cada quadro seguindo o balanço do corpo; as antenas passam na frente deles.

  python -I Source~/role_recolor.py                 # grava os PNGs
  python -I Source~/role_recolor.py --sheet p.png   # grava e salva uma prancha de conferência
  python -I Source~/role_recolor.py --dry --sheet p.png
"""
import argparse
import sys
from pathlib import Path

from PIL import Image

HERE = Path(__file__).resolve().parent
ANTS = HERE.parent


def rgb(h):
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16))


WORKER = ("5C1408", "9E311E", "D3592A")
# Rampas da paleta mestra (Art/Palette/MasterPalette.hex), as mesmas do README de Art/Ants.
RAMPS = {
    "Fundidora": ("7B4F2E", "C5833E", "DEB06D"),  # ferrugem/brasa, índices 10, 12, 8
    "Ferreira": ("504D55", "9A9AA8", "E8E8EE"),   # ferro cinza-azulado, índices 18, 45, 46
    "Cozinheira": ("623E23", "785A40", "B9986D"),  # pão tostado, índices 3, 4, 6 (REQ-118)
    "Medica": ("A59685", "CFB691", "F5EDD9"),      # creme de avental, índices 19, 14, 16 (REQ-145)
}

# Chapéu de cozinheiro por vista: (x, y) no quadro 0 da operária -> cor; o = contorno, W = pano (16), L = dobra (15).
# De lado, o chapéu fica no alto da cabeça puxado para trás (a cabeça está em x 17-21, topo em y 7); de cima, uma copa
# redonda sobre a nuca, deixando os olhos e as mandíbulas à vista.
HAT_ROWS = {
    "Walk": (15, 2, [
        ".ooo.",
        "oWWWo",
        "oWLWWo",
        "oWWLWo",
        ".oLLo",
    ]),
    "Top": (15, 5, [
        ".ooo.",
        "oWWWo",
        "oWLWo",
        ".ooo.",
    ]),
}
# Touca da médica (REQ-145): pano branco (46) com a cruz vermelha (33), mais baixa que o chapéu de cozinheiro.
NURSE_ROWS = {
    "Walk": (15, 3, [
        ".ooo.",
        "oWRWo",
        "oRRRo",
        "oWRWo",
    ]),
    "Top": (15, 5, [
        ".ooo.",
        "oWRWo",
        "oRRRo",
        "oWRWo",
        ".ooo.",
    ]),
}
HAT_COLORS = {"o": "1B1815", "W": "F5EDD9", "L": "E4D2AE", "R": "9E311E"}
NURSE_COLORS = {"o": "1B1815", "W": "FFFFFF", "R": "9E311E"}
HATS = {"Cozinheira": (HAT_ROWS, HAT_COLORS), "Medica": (NURSE_ROWS, NURSE_COLORS)}
# Pixels da operária que podem ficar embaixo do chapéu (contorno e corpo); o chapéu de lado não cobre as antenas.
BODY = {rgb(h) for h in WORKER}
FRAMES = [(v, i) for v in ("Walk", "Top") for i in range(6)]


def recolor(image, ramp):
    swap = {rgb(a): rgb(b) for a, b in zip(WORKER, ramp)}
    out = image.copy()
    px = out.load()
    for y in range(out.height):
        for x in range(out.width):
            r, g, b, a = px[x, y]
            if a and (r, g, b) in swap:
                px[x, y] = swap[(r, g, b)] + (a,)
    return out


def head_anchor(image):
    """Canto de cima à esquerda dos pixels de corpo (rampa) na metade da frente (x >= 15): segue o balanço do quadro."""
    px = image.load()
    pts = [(x, y) for y in range(image.height) for x in range(15, image.width)
           if px[x, y][3] and px[x, y][:3] in BODY]
    return min(p[0] for p in pts), min(p[1] for p in pts)


def put_hat(image, view, dx, dy, hat):
    shapes, colors = hat
    ox, oy, rows = shapes[view]
    px = image.load()
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch == ".":
                continue
            tx, ty = ox + x + dx, oy + y + dy
            if not (0 <= tx < image.width and 0 <= ty < image.height):
                continue
            # De lado, as antenas (contorno fora do corpo) ficam na frente do chapéu.
            if view == "Walk" and px[tx, ty][3] and ch != "o":
                continue
            if view == "Walk" and px[tx, ty][3] and ch == "o":
                continue
            px[tx, ty] = rgb(colors[ch]) + (255,)


def build():
    result = {}
    anchors = {}
    for v, i in FRAMES:
        base = Image.open(ANTS / "Operaria" / f"Ant_{v}_{i}.png").convert("RGBA")
        if i == 0:
            anchors[v] = head_anchor(base)
        ax, ay = head_anchor(base)
        for folder, ramp in RAMPS.items():
            im = recolor(base, ramp)
            if folder in HATS:
                put_hat(im, v, ax - anchors[v][0], ay - anchors[v][1], HATS[folder])
            result[(folder, v, i)] = im
    return result


def sheet(images, path, scale=8):
    folders = list(RAMPS)
    w, h = next(iter(images.values())).size
    out = Image.new("RGBA", (len(FRAMES) * (w * scale + 6), len(folders) * (h * scale + 6)), (58, 68, 58, 255))
    for r, folder in enumerate(folders):
        for c, (v, i) in enumerate(FRAMES):
            im = images[(folder, v, i)].resize((w * scale, h * scale), Image.NEAREST)
            out.alpha_composite(im, (c * (w * scale + 6), r * (h * scale + 6)))
    out.save(path)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--sheet", help="salva a prancha de conferência neste caminho")
    parser.add_argument("--dry", action="store_true", help="não grava os PNGs do projeto")
    args = parser.parse_args()
    images = build()
    if not args.dry:
        for (folder, v, i), im in images.items():
            (ANTS / folder).mkdir(exist_ok=True)
            im.save(ANTS / folder / f"Ant_{v}_{i}.png")
        print(f"{len(images)} PNGs gravados")
    if args.sheet:
        sheet(images, args.sheet)
        print("prancha:", args.sheet)


if __name__ == "__main__":
    sys.exit(main())
