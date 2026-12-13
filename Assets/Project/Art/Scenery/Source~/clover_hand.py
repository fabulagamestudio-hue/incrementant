"""Trevos com um pixel por célula, redesenhados em blocos limpos sobre a silhueta do original.

Parte dos originais de 8 PPU em Clovers8PPU/ (convert_cells de grass_cells.py). De cada original fica só a
silhueta (suavizada) e a divisão em três folíolos; a pintura é refeita:
- folíolo dividido pela nervura central: a metade de cima na luz, a de baixo na sombra, cada uma em blocos sólidos,
  com a borda um tom abaixo;
- nervuras em traços de uma célula, irregulares como à mão: a central com curva leve, de dois a quatro pares de
  laterais por lado, cada uma com posição, ângulo, curva e comprimento próprios (semente fixa por trevo);
- o folíolo de trás leva sombra de contato onde os da frente o cobrem;
- caule liso como o das flores, sobre a linha central suavizada.
Histórico (2026-12-13): a cúpula lisa sem nervura foi reprovada ("bolha"); manter as manchas do original ficou
"irregular demais para pixel art feita à mão". O contorno pintado sai: o shader SceneryCells desenha a linha.
Uso, nesta pasta:
python clover_hand.py [pasta_de_prévia]   (sem pasta, sobrescreve ../Clovers/Clover_*.png).
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import binary_erosion, distance_transform_cdt, distance_transform_edt, gaussian_filter, label

from flower_hand import GREEN, runs
from grass_cells import OUTLINE, convert_cells

D, S, M, B, L, H, T = range(7)


def find_stem(opaque):
    """Da linha de baixo para cima, enquanto o trecho não engrossa ao encontrar os folíolos."""
    h, w = opaque.shape
    stem = np.zeros((h, w), bool)
    prev, widths = None, []
    for y in range(h - 1, -1, -1):
        touching = [r for r in runs(opaque[y]) if prev is None or (r[0] <= prev[1] + 1 and r[1] >= prev[0] - 1)]
        if not touching:
            break
        r = min(touching, key=lambda r: r[1] - r[0])
        if len(widths) >= 5 and r[1] - r[0] + 1 > np.median(widths) + 2:
            break
        widths.append(r[1] - r[0] + 1)
        stem[y, r[0]:r[1] + 1] = True
        prev = r
    return stem


def leaflets(cells, stem):
    """Máscara de cada folíolo: separa pelo contorno de dentro e afina até aparecerem três."""
    opaque = cells[..., 3] > 0
    outline = opaque & np.all(cells[..., :3] == OUTLINE, axis=-1)
    leaf = opaque & ~stem
    core = leaf & ~outline
    for _ in range(6):
        groups, n = label(core)
        sizes = np.bincount(groups.ravel())
        keep = [g for g in range(1, n + 1) if sizes[g] >= 30]
        if len(keep) >= 3:
            break
        core = binary_erosion(core)
    seeds = np.where(np.isin(groups, keep), groups, 0)
    # silhueta suavizada; cada célula vai para o folíolo mais próximo
    smooth = gaussian_filter(leaf.astype(float), 1.0) > 0.5
    _, (iy, ix) = distance_transform_edt(seeds == 0, return_indices=True)
    owner = np.where(smooth, seeds[iy, ix], 0)
    return [owner == g for g in keep], owner


def paint(cells, seed=0):
    h, w = cells.shape[:2]
    stem = find_stem(cells[..., 3] > 0)
    sy = np.where(stem.any(axis=1))[0]
    centers = np.array([np.where(stem[y])[0].mean() + 0.5 for y in sy])
    fit = np.poly1d(np.polyfit(sy, centers, 3))
    hub = np.array([sy[0] - 1.0, fit(sy[0])])         # onde os três folíolos se encontram (y, x)
    parts, owner = leaflets(cells, stem)
    tone = np.full((h, w), -1)
    back = min(range(len(parts)), key=lambda k: np.where(parts[k])[0].min())   # o mais alto fica atrás
    light = np.array([-0.8, -0.6])                    # luz de cima, um pouco da esquerda (y, x)

    for k, part in enumerate(parts):
        ys, xs = np.where(part)
        pts = np.stack([ys, xs], 1).astype(float)
        base = pts[np.argmin(((pts - hub) ** 2).sum(1))]
        tip = pts[np.argmax(((pts - base) ** 2).sum(1))]
        axis = (tip - base) / np.linalg.norm(tip - base)
        normal = np.array([-axis[1], axis[0]])
        if normal @ light < 0:
            normal = -normal                          # normal aponta para a metade da luz
        length = np.linalg.norm(tip - base)
        thick = 0.5 * (abs(axis[0]) + abs(axis[1]))   # meia espessura de uma linha contínua de uma célula
        dist = distance_transform_cdt(np.pad(part, 1), metric="taxicab")[1:-1, 1:-1]
        other = np.pad((owner > 0) & ~part, 1)
        touch = part & (other[:-2, 1:-1] | other[2:, 1:-1] | other[1:-1, :-2] | other[1:-1, 2:])
        # Nervuras desenhadas como traços, irregulares como à mão (pedido em 2026-12-13): a central com uma curva
        # leve; dois a quatro pares de laterais por lado, cada uma com posição, ângulo, curva e comprimento próprios.
        rng = np.random.default_rng(seed * 10 + k)
        bend = rng.uniform(-1.6, 1.6)
        for (y, x) in zip(ys, xs):
            rel = np.array([y, x]) - base
            a, b = rel @ axis, rel @ normal           # ao longo da nervura e para o lado da luz
            lit = b > bend * np.sin(np.pi * min(1.0, max(0.0, a / length)))   # a divisão segue a nervura curva
            i = L if lit else M
            if dist[y, x] == 1:
                i -= 1
            if touch[y, x] and k == back:
                i = D
            tone[y, x] = i


        def plot(y, x, value, margin):
            j, i = int(round(y)), int(round(x))
            if 0 <= j < h and 0 <= i < w and part[j, i] and dist[j, i] >= margin and not (touch[j, i] and k == back):
                tone[j, i] = value

        for a in np.arange(0.06 * length, 0.86 * length, 0.25):
            u = a / length
            q = base + axis * a + normal * bend * np.sin(np.pi * u)
            plot(q[0], q[1], T, 2)
        for side in (1, -1):
            count = rng.integers(2, 5)
            spots = np.sort(rng.uniform(0.18, 0.78, count))
            for a0 in spots:
                slope = rng.uniform(0.55, 1.25)          # quanto a nervura sobe em direção à ponta
                curl = rng.uniform(0.0, 0.08)            # curva para a ponta, mais forte longe da central
                reach = rng.uniform(0.55, 0.95)          # até onde vai antes da borda
                start = base + axis * a0 * length + normal * bend * np.sin(np.pi * a0)
                trail, wobble = [], 0.0
                for t in np.arange(1.0, 40.0, 0.3):
                    wobble = float(np.clip(wobble + rng.normal(0, 0.12), -0.6, 0.6))   # tremor de mão
                    q = start + normal * side * t + axis * (t * slope + curl * t * t + wobble)
                    j, i = int(round(q[0])), int(round(q[1]))
                    if not (0 <= j < h and 0 <= i < w and part[j, i] and dist[j, i] >= 3):
                        break
                    trail.append(q)
                for q in trail[:int(len(trail) * reach)]:
                    plot(q[0], q[1], (L + 1) if side > 0 else B, 3)

    img = np.zeros((h, w, 4), np.uint8)
    for i in range(7):
        img[tone == i] = (*GREEN[i], 255)

    # Caule liso sobre a linha central suavizada, por cima dos folíolos onde se encontram.
    half = max(1.0, float(np.median(stem[sy].sum(axis=1)))) / 2 + 0.15
    for y in range(sy[0] - 2, sy[-1] + 1):
        c = fit(y)
        for x in range(int(np.floor(c - half - 1)), int(np.ceil(c + half + 1))):
            u = (x + 0.5 - c) / half
            if abs(u) <= 1 and 0 <= x < w and (y >= sy[0] or img[y, x, 3]):
                i = B if u < -0.35 else M if u <= 0.35 else S
                img[y, x] = (*GREEN[i], 255)

    # Célula solta, sem vizinha em cruz, sai.
    a = img[..., 3] > 0
    p = np.pad(a, 1)
    img[a & ~(p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:])] = 0
    return img


if __name__ == "__main__":
    root = Path(__file__).resolve().parent
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else root.parent / "Clovers"
    out.mkdir(parents=True, exist_ok=True)
    for n, source in enumerate(sorted((root / "Clovers8PPU").glob("Clover_*.png"))):
        Image.fromarray(paint(convert_cells(source), seed=n)).save(out / source.name)
