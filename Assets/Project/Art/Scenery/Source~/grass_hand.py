"""Repinta as 18 variantes de grama colhível (Grass e Tufts) no padrão do Tuft_00 desenhado à mão (REQ-212, 2026-12-13).

Cada pixel do PNG é uma célula; o contorno fino e a fibra vêm do shader SceneryCells. O script separa as folhas dos
originais acompanhando cada uma da ponta até a base, decide quem está na frente pelo brilho médio e pinta cada uma
com a mesma rampa: fio de luz na borda esquerda, lado claro, nervura clara que cruza a folha em diagonal (mais à esquerda
na ponta, mais à direita na base), vinco escuro logo depois dela, lado escuro em dois tons, escurecimento em degraus
diagonais da metade para baixo e sombra de contato só nas três linhas de baixo. Folha atrás de outra fica um ou dois
degraus mais escura, e a célula de trás encostada à direita de uma da frente vira sombra funda.

Uso, nesta pasta: python grass_hand.py [pasta_de_prévia]. Lê Grass8PPU e Tufts6PPU e sobrescreve Grass/ e Tufts/.
Requer Pillow, NumPy e SciPy (este para o grass_cells).
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from grass_cells import convert_cells

RAMP = [(23, 55, 9), (50, 85, 14), (67, 113, 34), (99, 137, 41), (145, 177, 59), (179, 207, 81), (226, 234, 122)]


def leaves(cells):
    """Folhas (id > 0 por célula) e a profundidade de cada uma (0 frente, 1 meio, 2 trás).

    Acompanha as folhas da ponta para baixo: cada trecho contínuo de uma linha continua a folha de cima que ele toca.
    Onde duas ou mais se juntam (o contorno pintado não chega até a base), as bordas de cada uma seguem a inclinação
    que tinham, cada vez mais na vertical, e a mais clara do original fica na frente, com a largura inteira.
    """
    opaque = cells[..., 3] > 0
    lum = cells[..., :3].astype(float) @ [0.3, 0.59, 0.11]
    h, w = opaque.shape
    ids = np.zeros((h, w), int)
    state = {}   # id -> [pl, pr, dl, dr, soma do brilho, células sozinha, última linha]
    for r in range(h):
        xs = np.where(opaque[r])[0]
        if not len(xs):
            continue
        for run in np.split(xs, np.where(np.diff(xs) > 1)[0] + 1):
            s0, s1 = run[0], run[-1]
            touching = [i for i, st in state.items()
                        if st[6] == r - 1 and st[0] - 1 <= s1 and st[1] + 1 >= s0]
            if not touching:
                nid = len(state) + 1
                state[nid] = [s0, s1, 0.0, 0.0, lum[r, s0:s1 + 1].sum(), s1 - s0 + 1, r]
                ids[r, s0:s1 + 1] = nid
                continue
            if len(touching) == 1:
                i = touching[0]; st = state[i]
                st[2] = 0.6 * st[2] + 0.4 * (s0 - st[0]); st[3] = 0.6 * st[3] + 0.4 * (s1 - st[1])
                st[0], st[1], st[6] = s0, s1, r
                st[4] += lum[r, s0:s1 + 1].sum(); st[5] += s1 - s0 + 1
                ids[r, s0:s1 + 1] = i
                continue
            # Junção: prevê as bordas e divide o trecho; a da frente (mais clara) fica com a largura prevista.
            for i in touching:
                st = state[i]
                st[0] += st[2]; st[1] += st[3]; st[2] *= 0.85; st[3] *= 0.85
            touching.sort(key=lambda i: state[i][0] + state[i][1])
            bright = {i: state[i][4] / max(1, state[i][5]) for i in touching}
            cuts = [s0]
            for a, b in zip(touching, touching[1:]):
                edge = state[a][1] + 1 if bright[a] >= bright[b] else state[b][0]
                cuts.append(int(round(min(max(edge, cuts[-1] + 1), s1))))
            cuts.append(s1 + 1)
            for i, c0, c1 in zip(touching, cuts, cuts[1:]):
                if c1 > c0:
                    ids[r, c0:c1] = i
                    state[i][6] = r
    count = len(state)
    bright = {i: state[i][4] / max(1, state[i][5]) for i in range(1, count + 1) if (ids == i).any()}
    order = sorted(bright, key=bright.get, reverse=True)   # mais clara = mais à frente
    depth = {}
    for rank, i in enumerate(order):
        depth[i] = 0 if rank == 0 else (1 if rank <= max(1, len(order) // 2) else 2)
    return ids, depth


def paint(cells, seed):
    ids, depth = leaves(cells)
    h, w = ids.shape
    out = np.zeros((h, w, 4), np.uint8)
    rows = np.where((ids > 0).any(axis=1))[0]
    top, bottom = rows.min(), rows.max()
    dark_from = top + 0.55 * (bottom - top)
    rng = np.random.default_rng(seed)
    for leaf, base in depth.items():
        mask = ids == leaf
        lrows = np.where(mask.any(axis=1))[0]
        r0, r1 = lrows.min(), lrows.max()
        for r in lrows:
            t = (r - r0) / max(1, r1 - r0)
            xs = np.where(mask[r])[0]
            # Trechos contínuos da linha (a folha pode passar duas vezes na mesma linha numa curva).
            for run in np.split(xs, np.where(np.diff(xs) > 1)[0] + 1):
                n = len(run)
                rib = round((0.25 + 0.35 * t) * (n - 1))
                for k, x in enumerate(run):
                    if n == 1: i = 4
                    elif n == 2: i = 5 if k == 0 else 3
                    elif k == 0: i = 6 if t < 0.45 else 5
                    elif k < rib: i = 4
                    elif k == rib: i = 5 if t < 0.45 else 4
                    elif k == rib + 1 and n > 4: i = 1
                    elif k == n - 1: i = 1
                    else: i = 2
                    if k > 0 and r >= dark_from + 2 * k: i -= 1
                    if r >= bottom - 2: i -= (r - (bottom - 3)) if k > 0 else 1
                    i = min(6, max(0 if base or r >= bottom - 2 else 1, i - base))
                    if base and k == 0: i = max(i, 3)
                    out[r, x] = (*RAMP[i], 255)
        # Poucos brilhos soltos subindo a nervura da folha da frente.
        if base == 0:
            for r in rng.choice(lrows[: max(1, len(lrows) // 2)], size=min(2, len(lrows)), replace=False):
                xs = np.where(mask[r])[0]
                if len(xs) >= 4:
                    out[r, xs[0] + 1, :3] = RAMP[5]
    # Sombra funda: célula de folha mais atrás com uma da frente logo à esquerda.
    for r in range(h):
        for x in range(1, w):
            a, b = ids[r, x - 1], ids[r, x]
            if a and b and a != b and depth[b] > depth[a]:
                out[r, x, :3] = RAMP[0]
    return out


def render(cells, texels=8):
    """Prévia aproximada do shader: célula em 8 x 8 com contorno de 1 texel por dentro."""
    big = np.repeat(np.repeat(cells, texels, 0), texels, 1)
    op = big[..., 3] > 0
    pad = np.pad(op, 1)
    edge = op & ~(pad[:-2, 1:-1] & pad[2:, 1:-1] & pad[1:-1, :-2] & pad[1:-1, 2:])
    rgb = np.where(op[..., None], big[..., :3], (140, 160, 130)).astype(np.uint8)
    rgb[edge] = (27, 24, 21)
    return Image.fromarray(rgb)


if __name__ == "__main__":
    root = Path(__file__).resolve().parent
    preview = Path(sys.argv[1]) if len(sys.argv) > 1 else None
    jobs = [(p, root.parent / "Grass" / p.name, convert_cells(p)) for p in sorted((root / "Grass8PPU").glob("Grass_*.png"))]
    jobs += [(p, root.parent / "Tufts" / p.name, np.asarray(Image.open(p).convert("RGBA")))
             for p in sorted((root / "Tufts6PPU").glob("Tuft_*.png"))]
    for n, (source, target, cells) in enumerate(jobs):
        if target.name == "Tuft_00.png":
            continue   # desenhado à mão (protótipo aprovado): não é regerado
        out = paint(cells, seed=n)
        Image.fromarray(out).save(target)
        if preview:
            a, b = render(cells), render(out)
            sheet = Image.new("RGB", (a.width * 2 + 16, a.height), (255, 255, 255))
            sheet.paste(a, (0, 0)); sheet.paste(b, (a.width + 16, 0))
            sheet.save(preview / target.name)
