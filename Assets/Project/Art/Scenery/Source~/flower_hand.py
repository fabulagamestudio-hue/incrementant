"""Flores com um pixel por célula, no padrão do Tuft_00 (tuft_00_hand.py).

Parte dos originais de 8 PPU em Flowers8PPU/ (convert_cells de grass_cells.py) e repinta cada parte:
- caule: liso, luz à esquerda e sombra à direita em tons vizinhos (nervura e vinco deixavam o caule metálico);
- folhas: lisas como o caule, luz à esquerda e sombra à direita em tons vizinhos, sombra de contato só nas três
  linhas de baixo;
- pétalas: lisas, contorno arredondado, as de trás na sombra, luz em cima e à esquerda (linhas entre pétalas e
  recortes nas pontas deixavam a flor pontiaguda, reprovados em 2026-12-13);
- miolo: cúpula com luz no alto à esquerda, borda de baixo tostada e algumas sementes.
O contorno pintado sai (o shader SceneryCells desenha a linha). Uso, nesta pasta:
python flower_hand.py [pasta_de_prévia]   (sem pasta, sobrescreve ../Flowers/Flower_*.png).
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import binary_fill_holes, label

from grass_cells import OUTLINE, convert_cells

# Rampa da grama (a mesma do Tuft_00).
D, S, M, B, L, H, T = (23, 55, 9), (50, 85, 14), (67, 113, 34), (99, 137, 41), (145, 177, 59), (179, 207, 81), (226, 234, 122)
GREEN = [D, S, M, B, L, H, T]
PETAL = [(150, 138, 124), (196, 178, 150), (226, 212, 182), (245, 237, 217), (255, 252, 240)]
CORE = [(120, 62, 24), (186, 112, 38), (230, 160, 30), (248, 196, 40), (255, 232, 120)]

CORE_SRC = {(244, 184, 21), (214, 135, 47), (158, 101, 52), (130, 58, 16), (98, 62, 35), (56, 36, 20), (70, 49, 35),
            (123, 79, 46), (197, 131, 62), (120, 90, 64)}
PETAL_SRC = {(245, 237, 217), (228, 210, 174), (207, 182, 145), (165, 150, 133), (154, 127, 94), (187, 178, 159),
             (185, 152, 109), (125, 118, 118), (80, 77, 85)}
NONE, GRN, PET, COR = 0, 1, 2, 3


def classify(cells):
    h, w = cells.shape[:2]
    kind = np.zeros((h, w), int)
    fold = np.zeros((h, w), bool)
    outline = []
    for y, x in zip(*np.where(cells[..., 3] > 0)):
        c = tuple(int(v) for v in cells[y, x, :3])
        if c == OUTLINE:
            outline.append((y, x))
        elif c in CORE_SRC or (c == T and y < 24):
            kind[y, x] = COR
        elif c in PETAL_SRC:
            kind[y, x] = PET
        else:
            kind[y, x] = GRN
    opaque = cells[..., 3] > 0
    # Contorno: na silhueta vira a parte vizinha; por dentro, dobra (tom escuro) da parte mais comum em volta.
    todo = set(outline)
    while todo:
        found = {}
        for y, x in todo:
            around = [kind[j, i] for j in range(max(0, y - 1), min(h, y + 2)) for i in range(max(0, x - 1), min(w, x + 2))
                      if kind[j, i] != NONE]
            if around:
                found[(y, x)] = max(set(around), key=around.count)
        if not found:
            break
        for (y, x), k in found.items():
            kind[y, x] = k
            inner = all(opaque[j, i] for j in range(y - 1, y + 2) for i in range(x - 1, x + 2) if 0 <= j < h and 0 <= i < w) \
                and 0 < y < h - 1 and 0 < x < w - 1
            fold[y, x] = inner
        todo -= set(found)
    return kind, fold


def runs(row):
    """Trechos contínuos de True numa linha: (início, fim inclusivo)."""
    out, x, n = [], 0, len(row)
    while x < n:
        if row[x]:
            s = x
            while x + 1 < n and row[x + 1]:
                x += 1
            out.append((s, x))
        x += 1
    return out


def paint(cells):
    kind, fold = classify(cells)
    # Célula de pétala solta abaixo da cabeça (cor do original perdida na conversão) vira folha.
    blobs, nb = label(kind == PET, np.ones((3, 3)))
    for i in range(1, nb + 1):
        blob = blobs == i
        if blob.sum() <= 3 and np.where(blob)[0].min() > np.where(kind == COR)[0].max() + 6:
            kind[blob] = GRN
    h, w = kind.shape
    img = np.zeros((h, w, 4), np.uint8)
    rows = np.where(kind.any(axis=1))[0]
    bottom = rows[-1]

    # Caule: o trecho verde logo abaixo da cabeça, seguido linha a linha enquanto não engrossa ao encontrar as folhas.
    green = (kind == GRN) & ~fold
    anygreen = kind == GRN
    stem = np.zeros_like(green)
    # começa na primeira linha com verde em seis linhas seguidas (pula célula solta perto da cabeça)
    filled = anygreen.any(axis=1)
    top = next((y for y in range(h - 6) if filled[y:y + 6].all()), None)
    prev, widths = None, []
    for y in range(top if top is not None else h, h):
        rs = runs(anygreen[y])
        touching = [r for r in rs if prev is None or (r[0] <= prev[1] + 1 and r[1] >= prev[0] - 1)]
        if not touching:
            break
        r = min(touching, key=lambda r: r[1] - r[0])
        # engrossou de repente: chegou às folhas
        if len(widths) >= 5 and r[1] - r[0] + 1 > np.median(widths) + 3:
            break
        widths.append(r[1] - r[0] + 1)
        stem[y, r[0]:r[1] + 1] = True
        prev = r

    # O caule é redondo e liso: redesenhado sobre a linha central suavizada (polinômio), com largura constante,
    # luz à esquerda e sombra à direita em tons vizinhos da rampa. Seguir o degrau do original deixava o caule metálico.
    sy = np.where(stem.any(axis=1))[0]
    if len(sy) > 4:
        centers = np.array([np.where(stem[y])[0].mean() + 0.5 for y in sy])
        fit = np.poly1d(np.polyfit(sy, centers, 3))
        widths = stem[sy].sum(axis=1)
        half = max(1.0, float(np.median(widths))) / 2 + 0.15
        green &= ~stem
        fold &= ~stem
        kind[stem] = NONE
        stem[:] = False
        # Abaixo do ponto em que as folhas se juntam, o caule segue por cima delas até o chão (curva de Hermite que
        # parte da direção do caule e chega ao centro do pé no original); parar ali deixava um bloco na base.
        y0, y1 = sy[-1], bottom
        foot = np.where(anygreen[y1])[0]
        cb = foot.mean() + 0.5 if len(foot) else fit(y0)
        c0, m0, m1 = fit(y0), fit.deriv()(y0) * max(1, y1 - y0), cb - fit(y0)

        def center(y):
            if y <= y0:
                return fit(y)
            t = (y - y0) / max(1, y1 - y0)
            return (2 * t ** 3 - 3 * t ** 2 + 1) * c0 + (t ** 3 - 2 * t ** 2 + t) * m0 + (-2 * t ** 3 + 3 * t ** 2) * cb \
                + (t ** 3 - t ** 2) * m1

        for y in range(sy[0], y1 + 1):
            c = center(y)
            for x in range(int(np.floor(c - half - 1)), int(np.ceil(c + half + 1))):
                u = (x + 0.5 - c) / half
                if abs(u) <= 1 and 0 <= x < w and kind[y, x] in (NONE, GRN):
                    stem[y, x] = True
                    kind[y, x] = GRN
                    i = 4 if u < -0.35 else 3 if u <= 0.35 else 2
                    if y >= bottom - 2:  # mesma sombra de contato das folhas
                        i -= (y - (bottom - 3))
                    img[y, x] = (*GREEN[max(0, i)], 255)

    # Folhas: lisas como o caule (pedido do desenvolvedor em 2026-12-13): em cada linha, o terço da esquerda na luz,
    # o meio no tom base e o terço da direita na sombra, em tons vizinhos. Sombra de contato só nas três linhas de baixo.
    for y in range(h):
        for a, b in runs((kind[y] == GRN) & ~stem[y]):  # dobras do original entram na folha: folha lisa
            n = b - a + 1
            for k in range(n):
                u = (k + 0.5) / n
                i = 3 if n == 1 else 4 if u < 0.34 else 3 if u <= 0.66 else 2
                if y >= bottom - 2:
                    i -= (y - (bottom - 3))
                img[y, a + k] = (*GREEN[max(0, min(6, i))], 255)
    # Onde a folha encosta no caule, a célula da folha fica na sombra: separa as peças como o contorno do original
    # (a conversão para 6 PPU perde essas linhas e a base virava uma mancha verde só).
    sp = np.pad(stem, 1)
    touch = (sp[:-2, 1:-1] | sp[2:, 1:-1] | sp[1:-1, :-2] | sp[1:-1, 2:]) & (kind == GRN) & ~stem
    img[touch] = (*S, 255)

    # Miolo: o maior grupo de células do miolo; o resto do miolo do original (pontas tostadas) vira pétala.
    core = kind == COR
    groups, count = label(core, np.ones((3, 3)))
    if count:
        biggest = 1 + int(np.argmax(np.bincount(groups.ravel())[1:]))
        kind[core & (groups != biggest)] = PET
        # o brilho do miolo no original tem a cor das pétalas: grupo pequeno de pétala encostado no miolo vira miolo
        near = np.zeros_like(core)
        near[1:-1, 1:-1] = sum(((groups == biggest)[1 + dy:h - 1 + dy, 1 + dx:w - 1 + dx]).astype(int)
                               for dy in (-1, 0, 1) for dx in (-1, 0, 1)) > 0
        blobs, nb = label(kind == PET)
        for b in range(1, nb + 1):
            blob = blobs == b
            if blob.sum() < 40 and (blob & near).any():
                kind[blob] = COR
        # brilho do original pintado como pétala dentro do miolo volta a ser miolo
        kind[binary_fill_holes(groups == biggest) & (kind != NONE)] = COR
        # e o da borda de cima, encostado no miolo por dois lados
        for _ in range(2):
            c = np.pad(kind == COR, 1).astype(int)
            sides = sum(c[1 + dy:1 + dy + h, 1 + dx:1 + dx + w] for dy in (-1, 0, 1) for dx in (-1, 0, 1) if dy or dx)
            top = np.arange(h)[:, None] < np.where(kind == COR)[0].mean()
            kind[(kind == PET) & (sides >= 3) & top] = COR
    pet = kind == PET
    ys, xs = np.where(kind == COR)
    y0, y1, x0, x1 = ys.min(), ys.max(), xs.min(), xs.max()
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    rx = (x1 - x0) / 2 + 1

    # Contorno das pétalas: fecha o dente de uma célula; as pontas do original ficam.
    for _ in range(2):
        filled = (kind != NONE)
        pad = np.pad(filled, 1)
        cross = pad[:-2, 1:-1].astype(int) + pad[2:, 1:-1] + pad[1:-1, :-2] + pad[1:-1, 2:]
        head = np.arange(h)[:, None] <= y1 + 6
        kind[~filled & (cross >= 3) & head] = PET
    pet = kind == PET

    # Pétalas: sem linhas. As de trás (acima do meio do miolo) um tom abaixo; perto do miolo, sombra;
    # a borda de cima e a da esquerda pegam luz, a de baixo das da frente fica na sombra.
    # Cada pétala (fatia de STEP graus a partir do miolo) é clara no meio e um tom abaixo nas bordas, sem linha.
    STEP = 22.0
    ang = np.degrees(np.arctan2(np.arange(h)[:, None] - cy, (np.arange(w)[None, :] - cx) * 0.8)) + 7
    frac = (ang / STEP) % 1.0
    for y, x in zip(*np.where(pet)):
        back = y < cy
        i = 2 if back else 3
        r = ((x - cx) ** 2 + ((y - cy) * 1.6) ** 2) ** 0.5
        if r < rx + 1.5: i -= 1
        elif not 0.2 < frac[y, x] < 0.8: i -= 1
        up = y == 0 or kind[y - 1, x] == NONE
        left = x == 0 or kind[y, x - 1] == NONE
        down = y == h - 1 or kind[y + 1, x] == NONE
        if (up or left) and r >= rx + 1.5: i += 1
        if down and not back: i -= 1
        img[y, x] = (*PETAL[max(0, min(4, i))], 255)

    # Miolo: cúpula com luz no alto à esquerda, borda de baixo tostada e algumas sementes.
    for y, x in zip(ys, xs):
        u = (x - x0) / max(1, x1 - x0)
        v = (y - y0) / max(1, y1 - y0)
        d = ((u - 0.35) ** 2 + ((v - 0.15) * 0.8) ** 2) ** 0.5
        i = 4 if d < 0.12 else 3 if d < 0.4 else 2 if d < 0.65 else 1
        if y == y1 or (x == x1 and v > 0.3): i = 0
        elif y == y1 - 1 and i > 1: i = 1
        if i in (2, 3) and (3 * x + 5 * y) % 7 == 0: i -= 1            # sementes
        img[y, x] = (*CORE[i], 255)

    # Célula solta, sem vizinha em cruz, sai.
    a = img[..., 3] > 0
    p = np.pad(a, 1)
    alone = a & ~(p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:])
    img[alone] = 0
    return img


if __name__ == "__main__":
    root = Path(__file__).resolve().parent
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else root.parent / "Flowers"
    out.mkdir(parents=True, exist_ok=True)
    for source in sorted((root / "Flowers8PPU").glob("Flower_*.png")):
        Image.fromarray(paint(convert_cells(source))).save(out / source.name)
