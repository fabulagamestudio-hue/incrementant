"""Tuft_00 desenhado à mão (REQ-212, aprovado em 2026-12-13): o modelo das outras variantes (grass_hand.py).

Bordas de cada folha escolhidas degrau a degrau; nervura diagonal, sombra em dois tons, base aberta e alguns detalhes
pontuais. Uso, nesta pasta: python tuft_00_hand.py (sobrescreve ../Tufts/Tuft_00.png).
"""
import numpy as np
from PIL import Image
from pathlib import Path

D, S, M, B, L, H, T = (23,55,9), (50,85,14), (67,113,34), (99,137,41), (145,177,59), (179,207,81), (226,234,122)
RAMP = [D, S, M, B, L, H, T]

def runs(start_row, steps):
    rows, r = {}, start_row
    for x, n in steps:
        for _ in range(n):
            rows[r] = x; r += 1
    return rows

W, HGT = 31, 62
img = np.zeros((HGT, W, 4), np.uint8)
owner = np.full((HGT, W), -1)

def leaf(idx, left, right, base, rib_top, rib_bot, shine_rows=0, dark_from=34):
    """base: deslocamento da rampa (0 frente, -1 meio, -2 trás).
    rib_top/rib_bot: fração da largura onde a nervura passa no topo e na base."""
    rows = sorted(left)
    r0, r1 = rows[0], rows[-1]
    for r in rows:
        l, rr = left[r], right[r]
        n = rr - l + 1
        t = (r - r0) / max(1, r1 - r0)
        rib = round((rib_top + (rib_bot - rib_top) * t) * (n - 1))
        for k in range(n):
            if n == 1: i = 4
            elif n == 2: i = 5 if k == 0 else 3
            elif k == 0: i = 6 if r < shine_rows else 5          # fio de luz
            elif k < rib: i = 4                                      # lado claro
            elif k == rib: i = 5 if t < 0.45 else 4                  # nervura pega luz
            elif k == rib + 1 and n > 4: i = 1                       # vinco logo depois da nervura
            elif k >= n - 1: i = 1                                   # sombra funda da borda
            else: i = 2                                              # lado escuro
            # escurece um passo da metade para baixo, em diagonal (sem faixa horizontal)
            if k > 0 and r >= dark_from + 2 * k: i -= 1
            # sombra de contato só nas três linhas de baixo
            if r >= HGT - 3: i -= (r - (HGT - 4))  if k > 0 else 1
            i = min(6, max(0, i + base))
            if base < 0 and k == 0: i = max(i, 3)
            img[r, l + k] = (*RAMP[i], 255); owner[r, l + k] = idx

# folha de trás, no vão do V
back_l = runs(24, [(18, 1), (17, 2), (16, 3), (15, 5), (14, 27)])
back_r = runs(24, [(18, 1), (18, 2), (18, 3), (18, 5), (18, 27)])
leaf(0, back_l, back_r, -2, 0.5, 0.5)

# folha da direita (meio): nervura cruza da esquerda (topo) para a direita (base)
right_l = runs(15, [(29,1),(28,1),(27,1),(26,1),(25,2),(24,1),(23,2),(22,2),(21,2),(20,2),(19,3),(18,3),(17,4),(16,6),(15,16)])
right_r = runs(15, [(30,1),(29,2),(28,2),(27,2),(26,2),(25,3),(24,3),(23,3),(22,4),(21,4),(20,6),(19,10),(20,5)])
leaf(1, right_l, right_r, -1, 0.3, 0.65)

# folha da esquerda (frente)
left_l = runs(0, [(0,3),(1,4),(2,10),(3,11),(4,8),(5,14),(4,12)])
left_r = runs(0, [(0,1),(1,2),(2,2),(3,2),(4,2),(5,3),(6,3),(7,3),(8,3),(9,4),(10,5),(11,6),(12,8),(13,18)])
leaf(2, left_l, left_r, 0, 0.25, 0.6, shine_rows=26)

# oclusão: folha de trás encostada numa da frente fica na sombra funda
for r in range(HGT):
    for x in range(1, W):
        if owner[r, x] in (0, 1) and owner[r, x - 1] > owner[r, x]:
            img[r, x, :3] = D

# detalhes à mão
def put(r, x, c):
    if img[r, x, 3]: img[r, x, :3] = c
put(9, 3, H); put(17, 4, L)            # brilhos soltos subindo a nervura
put(38, 7, B); put(39, 8, B)           # reflexo no lado escuro da frente
put(31, 22, B)                          # brilho na dobra da folha do meio
put(44, 10, S); put(45, 10, S)          # mancha/arranhão
for r in range(36, 55):                  # fibra clara descendo o lado iluminado
    x = left_l[r] + 3 + (r > 47)
    if owner[r, x] == 2 and r % 7 != 3: put(r, x, L)
img[22, 9, 3] = 0 if owner[22, 9] == 2 and owner[22, 10] == -1 else img[22, 9, 3]  # entalhe na borda

Image.fromarray(img).save(Path(__file__).resolve().parent.parent / 'Tufts' / 'Tuft_00.png')
