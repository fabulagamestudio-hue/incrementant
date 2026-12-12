"""Desenha os fornos e as bigornas da fundição e da forja (REQ-114, etapa 5 do documento 51) e as estações da cozinha
(REQ-118), as camas do hospital (REQ-145) e os postos das salas antigas (REQ-197: berço do berçário, carteira da
Escola e baia da fazenda), 8 texels por célula.

Cada estrutura ocupa 3 x 2 células: 24 x 16 texels no piso (a fileira da frente em cima, onde a formiga pisa) e 16 x 24
na parede da esquerda (a frente à direita, virada para o vão). A parede da direita usa o mesmo desenho espelhado
(WorkshopView.flipX). Só cores da paleta mestra; contorno no índice 0; luz de cima à esquerda.

Folha (WorkshopStructures.png, 384 x 48, a linha 0 da imagem em cima):
  y 0-15   piso, 16 quadros de 24 x 16: forno vazio, forno com serapilheira (apagado), forno aceso 1 e 2,
           bigorna de cobre, de ferro e de ouro, contorno do lugar em obra; estação da cozinha vazia, carregada,
           cozinhando 1 e 2; cama do hospital; berço, carteira e baia (13 a 15, só piso; móveis soltos
           com o contorno em volta da silhueta, não da célula)
  y 16-39  parede, os 8 primeiros quadros em 16 x 24 (a estação só fica solta na sala: não tem parede)
  y 40-47  ícones de 8 x 8: pedra, areia, água, minério, faísca 1 e 2, o ponto de contagem (2 x 2 no canto do 7º),
           vapor 1 e 2 (8º e 9º), nutriente (10º, a obra da cama)
O minério, a barra e o equipamento na boca não estão aqui: o WorkshopView usa os sprites Art/Ants/Item_*.
A ordem e os tamanhos são os de WorkshopView (constantes Floor*, Wall*, Icon*); mudar um lado pede mudar o outro.

Uso: python -I workshop_structures.py <MasterPalette.hex> <WorkshopStructures.png> [prévia.png]
"""
import sys

import numpy as np
from PIL import Image

CELL = 8
FW, FH = 3 * CELL, 2 * CELL   # piso
WW, WH = 2 * CELL, 3 * CELL   # parede
SHEET_W, SHEET_H = 16 * FW, FH + WH + CELL
T = -1  # transparente

# Metal da bigorna: aro, sombra, face, luz, brilho (as mesmas rampas das placas da fortificação).
METALS = [
    dict(rim=32, shadow=8, face=34, light=12, shine=7),    # cobre
    dict(rim=0, shadow=17, face=18, light=44, shine=45),   # ferro
    dict(rim=8, shadow=11, face=12, light=13, shine=16),   # ouro
]


def load_palette(path):
    return np.array([[int(l.strip()[i:i + 2], 16) for i in (0, 2, 4)] for l in open(path) if l.strip()], np.uint8)


def canvas(w, h, fill=T):
    return np.full((h, w), fill, np.int16)


def rect(c, x0, y0, x1, y1, v):
    """Preenche [x0, x1] x [y0, y1] (inclusive)."""
    c[y0:y1 + 1, x0:x1 + 1] = v


def put(c, x, y, v):
    if 0 <= y < c.shape[0] and 0 <= x < c.shape[1]:
        c[y, x] = v


def border(c):
    """Contorno de 1 texel na volta toda: a estrutura é um bloco do terreno, como o contorno que o shader põe na terra."""
    c[0, :] = 0
    c[-1, :] = 0
    c[:, 0] = 0
    c[:, -1] = 0


def masonry(c, seed):
    """Pedra com rejunte de barro claro: silhares de 8 x 4 em amarração corrida, luz no alto/esquerda."""
    h, w = c.shape
    rng = np.random.default_rng(seed)
    faces = {}
    for y in range(h):
        course, iy = y // 4, y % 4
        shift = (course % 2) * 4
        for x in range(w):
            bx = x + shift
            brick, ix = bx // CELL, bx % CELL
            key = (course, brick)
            if key not in faces:
                faces[key] = 19 if rng.random() < 0.55 else 18
            face = faces[key]
            if iy == 3 or ix == CELL - 1:
                v = 14   # rejunte (barro claro: areia e água)
            elif iy == 0 or ix == 0:
                v = 20
            elif iy == 2 and ix >= 5:
                v = 17 if face == 18 else 18
            else:
                v = face
            c[y, x] = v
    # Sombra do rejunte embaixo de cada fiada (o barro fica um pouco fundo).
    for y in range(h):
        for x in range(w):
            if c[y, x] == 14 and y + 1 < h and y % 4 == 3 and (x + (y // 4 % 2) * 4) % CELL == 3:
                c[y, x] = 5
    return c


# ---------------------------------------------------------------- forno

def furnace_floor(state):
    """state: 'empty', 'fuel', 'lit0', 'lit1'. Boca (cadinho) no meio da fileira de cima, fornalha em arco embaixo."""
    c = masonry(canvas(FW, FH), 11)
    lit = state.startswith('lit')
    flick = state == 'lit1'
    # Boca: cadinho de barro num nicho escuro aberto para cima.
    rect(c, 9, 0, 14, 6, 1)
    rect(c, 9, 0, 9, 6, 0)
    rect(c, 10, 4, 13, 6, 4)          # cadinho
    rect(c, 10, 6, 13, 6, 3)
    put(c, 10, 4, 5)
    put(c, 13, 4, 3)
    for x in (8, 15):                 # pedras da borda da boca
        rect(c, x, 0, x, 2, 20)
    put(c, 8, 3, 18)
    put(c, 15, 3, 17)
    # Respiro do cadinho até a fornalha.
    rect(c, 11, 7, 12, 8, 1)
    # Fornalha: arco de aduelas claras com o vão escuro.
    ring = [(7, 9, 16), (6, 10, 17)]
    for y in range(9, 15):
        x0, x1 = (7, 16) if y == 9 else (6, 17) if y == 10 else (5, 18)
        rect(c, x0 - 1, y, x1 + 1, y, 20)
        rect(c, x0, y, x1, y, 0 if y < 11 else 1)
    rect(c, 6, 8, 17, 8, 20)
    put(c, 5, 8, 19)
    put(c, 18, 8, 19)
    rect(c, 11, 8, 12, 8, 1)
    rect(c, 5, 14, 18, 14, 17)        # soleira com cinza
    put(c, 8, 14, 18)
    put(c, 14, 14, 18)
    if state == 'fuel':
        # Serapilheira empilhada: folhas secas e gravetos.
        rect(c, 7, 13, 16, 13, 9)
        rect(c, 8, 12, 15, 12, 10)
        for x in (9, 12, 15):
            put(c, x, 12, 3)
        put(c, 10, 11, 10)
        put(c, 13, 11, 9)
        put(c, 7, 13, 3)
        put(c, 11, 13, 4)
    if lit:
        # Brasa embaixo, chamas que trocam de forma entre os dois quadros, aduelas e cadinho tingidos pelo fogo.
        rect(c, 6, 13, 17, 13, 8)
        for x in range(6, 18):
            if (x + flick) % 3 == 0:
                put(c, x, 13, 12)
        tongues = [7, 10, 13, 16] if not flick else [8, 11, 14]
        for i, x in enumerate(tongues):
            top = 10 + (i + flick) % 2
            rect(c, x, top, x + 1, 12, 12)
            put(c, x, top, 13)
            put(c, x + (i % 2), 12, 16)
        for y in range(9, 14):
            for x in range(4, 20):
                if c[y, x] == 20 and (c[y, x - 1] in (0, 1, 12, 13, 8) or c[y, x + 1] in (0, 1, 12, 13, 8)):
                    c[y, x] = 11
        rect(c, 11, 7, 12, 8, 12 if flick else 11)
        rect(c, 10, 6, 13, 6, 8)
        put(c, 11 + flick, 3, 13)     # calor subindo da boca
    border(c)
    return c


def furnace_wall(state):
    """Parede da esquerda: boca no meio da coluna da direita, fornalha embaixo dela, chaminé na coluna de trás."""
    c = masonry(canvas(WW, WH), 23)
    lit = state.startswith('lit')
    flick = state == 'lit1'
    # Chaminé: duto escuro subindo pela coluna de trás, forrado de fuligem.
    rect(c, 3, 1, 5, 19, 17)
    rect(c, 4, 1, 4, 19, 0)
    # Ligação da fornalha à chaminé.
    rect(c, 4, 19, 9, 20, 1)
    # Boca: nicho aberto para a direita com o cadinho.
    rect(c, 9, 9, 15, 14, 1)
    rect(c, 9, 14, 15, 14, 0)
    rect(c, 10, 11, 13, 13, 4)
    rect(c, 10, 13, 13, 13, 3)
    put(c, 10, 11, 5)
    rect(c, 9, 8, 15, 8, 20)
    rect(c, 9, 15, 15, 15, 18)
    # Fornalha: boca de alimentação com verga clara.
    rect(c, 8, 16, 15, 16, 20)
    rect(c, 9, 17, 15, 22, 1)
    rect(c, 9, 17, 15, 17, 0)
    rect(c, 9, 22, 15, 22, 17)
    put(c, 12, 22, 18)
    if state == 'fuel':
        rect(c, 10, 21, 15, 21, 9)
        rect(c, 11, 20, 14, 20, 10)
        put(c, 12, 20, 3)
        put(c, 14, 21, 3)
        put(c, 12, 19, 10)
    if lit:
        rect(c, 10, 21, 15, 21, 8)
        for x in range(10, 16):
            if (x + flick) % 3 == 0:
                put(c, x, 21, 12)
        tongues = [10, 13] if not flick else [11, 14]
        for i, x in enumerate(tongues):
            top = 18 + (i + flick) % 2
            rect(c, x, top, x + 1, 20, 12)
            put(c, x, top, 13)
            put(c, x + i % 2, 20, 16)
        # Brilho do fogo subindo pela chaminé e no cadinho.
        for y in range(12, 20):
            put(c, 4, y, 12 if y >= 17 else 8)
        rect(c, 5, 19, 8, 20, 8)
        rect(c, 10, 13, 13, 13, 8)
        rect(c, 8, 16, 15, 16, 11)
        put(c, 14, 10 + flick, 13)
    border(c)
    return c


# ---------------------------------------------------------------- bigorna

ANVIL = [  # 18 x 7, a face na linha 0: chifre afinando à esquerda, furo da talhadeira à direita
    "....LLsLLsLLLLLoLL",
    "rLLFFFFFFFFFFFFFFF",
    ".rSSFFFFFFFFFFFFr.",
    "....SSSSSSSSSSSS..",
    ".......SSSSS......",
    ".....FFFFFFFFF....",
    ".....rrrrrrrrr....",
]


def anvil_shape(c, m, ox, oy):
    """Bigorna de 18 x 7 com a face na linha oy, nas cores do metal."""
    colors = dict(L=m['light'], F=m['face'], S=m['shadow'], r=m['rim'], s=m['shine'], o=0)
    for y, row in enumerate(ANVIL):
        for x, ch in enumerate(row):
            if ch != '.':
                put(c, ox + x, oy + y, colors[ch])


def anvil_floor(m):
    """Piso: a bigorna embutida na fileira de cima, face rente ao chão; pedestal de pedra e tina de água embaixo."""
    c = masonry(canvas(FW, FH), 37)
    rect(c, 1, 0, 22, 7, 2)               # nicho escuro em volta da bigorna
    rect(c, 1, 7, 22, 7, 1)
    anvil_shape(c, m, 3, 1)
    # Tina de têmpera (a água da obra) na direita da fileira de baixo.
    rect(c, 16, 9, 22, 13, 17)
    rect(c, 17, 9, 21, 12, 30)
    rect(c, 17, 9, 21, 9, 31)
    rect(c, 17, 12, 21, 12, 29)
    put(c, 18, 10, 31)
    # Tenaz encostada à esquerda.
    for y in range(9, 14):
        put(c, 3 + (y - 9) // 2, y, 17)
        put(c, 6 - (y - 9) // 2, y, 18)
    border(c)
    return c


def anvil_wall(m):
    """Parede da esquerda: a bigorna presa à parede por uma braçadeira, no meio da coluna da frente, chifre para o vão."""
    c = masonry(canvas(WW, WH), 41)
    # Coluna da frente: nicho escuro em cima e no meio (tenaz pendurada em cima), mísula de pedra embaixo.
    rect(c, 8, 1, 14, 15, 2)
    rect(c, 8, 1, 8, 15, 1)
    for y in range(2, 7):                  # tenaz
        put(c, 11, y, 17)
        put(c, 12, y, 18)
    put(c, 10, 6, 17)
    put(c, 13, 6, 18)
    put(c, 11, 1, 18)
    # Bigorna pequena (12 x 6) com a face na linha 9 da imagem.
    face, shade = m['face'], m['shadow']
    rect(c, 8, 9, 15, 9, m['light'])
    rect(c, 8, 10, 15, 10, face)
    put(c, 10, 9, m['shine'])
    put(c, 11, 9, m['shine'])
    put(c, 15, 10, m['rim'])               # chifre para o vão
    rect(c, 9, 11, 13, 11, face)
    rect(c, 9, 12, 13, 12, shade)
    rect(c, 10, 13, 12, 13, shade)
    rect(c, 9, 14, 13, 14, m['rim'])
    # Braçadeira de ferro presa à parede.
    rect(c, 6, 11, 9, 12, 17)
    put(c, 6, 11, 18)
    put(c, 7, 12, 0)
    # Mísula: pedra em degraus embaixo da bigorna.
    rect(c, 8, 16, 14, 16, 20)
    for y in range(17, 23):
        rect(c, 8, y, 8 + max(0, 6 - (y - 17)), y, 19 if y % 2 else 18)
    border(c)
    return c


# ---------------------------------------------------------------- estação da cozinha

def stove_floor(state):
    """state: 'empty', 'loaded', 'cook0', 'cook1'. Fogareiro baixo de pedra: panela de barro larga na boca (fileira de cima),
    concha de madeira encostada à direita, fornalha pequena embaixo da panela."""
    c = masonry(canvas(FW, FH), 53)
    cooking = state.startswith('cook')
    flick = state == 'cook1'
    # Nicho da panela, aberto para cima.
    rect(c, 4, 0, 19, 7, 1)
    rect(c, 4, 0, 4, 7, 0)
    # Panela de barro: boca larga com borda clara, bojo arredondado, sombra à direita.
    rect(c, 6, 2, 17, 2, 6)
    put(c, 6, 2, 4)
    put(c, 17, 2, 4)
    rect(c, 7, 3, 16, 3, 2)               # dentro vazio
    put(c, 6, 3, 4)
    put(c, 17, 3, 3)
    rect(c, 6, 4, 17, 4, 4)
    put(c, 7, 4, 5)
    put(c, 8, 4, 5)
    put(c, 17, 4, 3)
    rect(c, 7, 5, 16, 5, 4)
    put(c, 8, 5, 5)
    rect(c, 14, 5, 16, 5, 3)
    rect(c, 8, 6, 15, 6, 3)
    # Grelha de pedra escura sob a panela.
    for x in range(7, 17):
        put(c, x, 7, 17 if x % 2 else 0)
    if state == 'loaded':
        # Areia, água e o grão do nutriente na panela, ainda separados.
        for x, v in zip(range(7, 17), [6, 7, 6, 30, 31, 30, 6, 13, 28, 6]):
            put(c, x, 3, v)
    if cooking:
        # Mistura dourada borbulhando: as bolhas trocam de lugar entre os dois quadros e uma sobe acima da borda.
        rect(c, 7, 3, 16, 3, 12)
        for x in range(7, 17):
            if (x + flick) % 3 == 0:
                put(c, x, 3, 13)
        for x in ((9, 14) if not flick else (11, 16)):
            put(c, x, 3, 28)
        put(c, 10 + 3 * flick, 1, 16)
        put(c, 12 - 2 * flick, 1 + flick, 15)
    # Concha de madeira encostada na borda direita do nicho.
    for i, y in enumerate(range(0, 5)):
        put(c, 18 + (i + 1) // 2 - 1, y, 10 if i % 2 == 0 else 9)
    rect(c, 18, 5, 19, 6, 9)
    put(c, 18, 5, 10)
    # Fornalha: boca baixa com verga clara, embaixo da panela.
    rect(c, 7, 9, 16, 9, 20)
    rect(c, 8, 10, 15, 13, 1)
    rect(c, 8, 10, 15, 10, 0)
    rect(c, 7, 14, 16, 14, 17)
    put(c, 10, 14, 18)
    put(c, 13, 14, 18)
    if cooking:
        # Brasa baixa (o fogo da cozinha é fraco: só esquenta a panela).
        rect(c, 8, 13, 15, 13, 8)
        for x in range(8, 16):
            if (x + flick) % 2 == 0:
                put(c, x, 13, 12)
        for i, x in enumerate((9, 12) if not flick else (10, 13)):
            rect(c, x, 12 - (i + flick) % 2, x + 1, 12, 12)
            put(c, x, 12 - (i + flick) % 2, 13)
        rect(c, 8, 7, 15, 7, 11)          # grelha tingida pelo fogo
        for x in range(7, 17, 2):
            put(c, x, 7, 8)
    else:
        # Cinza e dois gravetos apagados.
        rect(c, 8, 13, 15, 13, 18)
        put(c, 9, 12, 3)
        put(c, 10, 12, 9)
        put(c, 13, 12, 9)
        put(c, 14, 12, 3)
    border(c)
    return c


# ---------------------------------------------------------------- cama do hospital

def bed_floor():
    """Cama do hospital (REQ-145): nicho aberto para cima na fileira de cima (onde o corpo deita, na boca), com cabeceira e
    pé de madeira, colchão de pano claro, travesseiro à esquerda e coberta vermelha dobrada à direita; embaixo, na pedra,
    a placa branca com a cruz vermelha. Só fica solta na sala (como a estação): não tem quadro de parede."""
    c = masonry(canvas(FW, FH), 67)
    rect(c, 1, 0, 22, 7, 1)               # nicho escuro
    rect(c, 1, 0, 1, 7, 0)
    # Cabeceira e pé: postes de madeira com o topo claro.
    for x in (2, 21):
        rect(c, x, 1, x, 7, 9)
        put(c, x, 1, 10)
    rect(c, 3, 3, 3, 7, 10)
    rect(c, 20, 3, 20, 7, 3)
    # Colchão: pano claro com a sombra embaixo e as costuras.
    rect(c, 3, 5, 20, 6, 16)
    rect(c, 3, 7, 20, 7, 15)
    for x in (8, 13):
        put(c, x, 6, 15)
    # Travesseiro à esquerda.
    rect(c, 4, 3, 7, 4, 16)
    put(c, 4, 3, 15)
    put(c, 7, 4, 15)
    rect(c, 4, 5, 7, 5, 15)
    # Coberta vermelha dobrada no pé.
    rect(c, 15, 4, 19, 6, 33)
    rect(c, 15, 4, 19, 4, 34)
    rect(c, 15, 6, 19, 6, 32)
    put(c, 15, 5, 34)
    # Estrado escuro sob o colchão.
    rect(c, 2, 8, 21, 8, 9)
    for x in range(3, 21, 3):
        put(c, x, 8, 3)
    # Placa com a cruz na pedra.
    rect(c, 9, 9, 14, 14, 0)
    rect(c, 10, 10, 13, 13, 16)
    rect(c, 11, 10, 12, 13, 33)
    rect(c, 10, 11, 13, 12, 33)
    border(c)
    return c


def outline(c, skip=()):
    """Contorno de 1 texel (índice 0) em volta da silhueta, por fora: o móvel solto na sala lê sobre o fundo dela."""
    h, w = c.shape
    out = c.copy()
    for y in range(h):
        for x in range(w):
            if c[y, x] != T:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and c[ny, nx] not in (T, 0) + tuple(skip):
                    out[y, x] = 0
                    break
    c[:, :] = out
    return c


# ---------------------------------------------------------------- berço do berçário (REQ-197)

def crib_floor():
    """Berço do berçário (REQ-196/197): móvel solto na sala, nas almofadas creme do berçário (5, 6, 14-16). Embaixo, a
    banheira acolchoada com os dois ninhos redondos nas pontas (Crib.Spot: as células 3 e 5, onde a BroodView deita a cria),
    forrados de folha (23-26) sobre a terra fofa (3, 4); no meio, a costura da almofada. Em cima, a cabeceira com a borda em
    gomos e o favo no centro, e um raminho de folha em cada ponta."""
    c = canvas(FW, FH)
    # Cabeceira: almofada creme com a borda de cima em gomos.
    rect(c, 2, 3, 21, 7, 15)
    for x0 in (2, 7, 12, 17):
        rect(c, x0 + 1, 2, x0 + 3, 2, 16)
    rect(c, 2, 3, 21, 3, 16)
    rect(c, 2, 7, 21, 7, 6)
    for x in (6, 11, 16):
        rect(c, x, 4, x, 6, 14)          # costuras
    # Favo no meio da cabeceira (o desenho do fundo do berçário).
    for x, y, v in ((11, 4, 6), (12, 4, 6), (10, 5, 6), (11, 5, 5), (12, 5, 5), (13, 5, 6), (11, 6, 6), (12, 6, 6)):
        put(c, x, y, v)
    # Raminhos de folha nas pontas, caindo por cima da cabeceira.
    for x, y, v in ((1, 2, 25), (2, 2, 26), (1, 3, 24), (2, 3, 25), (3, 4, 24), (1, 4, 23), (2, 5, 24),
                    (22, 2, 25), (21, 2, 26), (22, 3, 24), (21, 3, 25), (20, 4, 24), (22, 4, 23), (21, 5, 24)):
        put(c, x, y, v)
    # Banheira: almofada larga, luz em cima à esquerda, sombra embaixo à direita, base de terra.
    rect(c, 1, 8, 22, 14, 15)
    rect(c, 1, 8, 22, 8, 16)
    rect(c, 1, 8, 1, 13, 16)
    rect(c, 22, 9, 22, 14, 6)
    rect(c, 2, 14, 21, 14, 6)
    rect(c, 3, 15, 20, 15, 4)
    put(c, 2, 15, 3)
    put(c, 21, 15, 3)
    # Ninhos nas pontas: concha escura forrada de folha sobre a terra fofa.
    for x0 in (1, 16):
        rect(c, x0 + 1, 9, x0 + 5, 13, 2)
        rect(c, x0 + 2, 9, x0 + 4, 9, 1)
        put(c, x0 + 1, 9, 5)
        put(c, x0 + 5, 9, 5)
        rect(c, x0 + 1, 12, x0 + 5, 12, 25)
        rect(c, x0 + 2, 13, x0 + 4, 13, 24)
        put(c, x0 + 1, 13, 4)
        put(c, x0 + 5, 13, 3)
        put(c, x0 + 2, 11, 26)
        put(c, x0 + 4, 11, 24)
        put(c, x0 + 3, 12, 26)
        rect(c, x0 + 1, 14, x0 + 5, 14, 5)
    # Meio: costura em cruz da almofada e uma folhinha.
    rect(c, 9, 11, 14, 11, 14)
    rect(c, 11, 9, 12, 13, 14)
    put(c, 11, 11, 6)
    put(c, 12, 11, 6)
    put(c, 9, 10, 25)
    put(c, 10, 10, 26)
    return outline(c)


# ---------------------------------------------------------------- carteira da Escola (REQ-197)

def desk_floor():
    """Carteira da Escola (REQ-196/197): mesa de pedra (2 pedras da obra) com o tampo na fileira de cima, onde a aluna
    estuda de pé (Desk.Access, a célula de cima); no tampo, a lousinha de madeira com giz e um maço de folhas secas. Embaixo,
    dois pés de pedra e, entre eles, o banco de serapilheira trançada (1 serapilheira da obra). Cores da Escola: madeira
    (9, 10, 3), lousa (21, 22), giz (14-16), pedra (17-20)."""
    c = canvas(FW, FH)
    # Lousinha em pé, encostada no tampo à esquerda, moldura de madeira.
    rect(c, 3, 0, 11, 5, 10)
    rect(c, 3, 0, 11, 0, 10)
    rect(c, 4, 1, 10, 4, 22)
    rect(c, 4, 4, 10, 4, 21)
    put(c, 11, 1, 9)
    rect(c, 11, 2, 11, 5, 9)
    for x, y in ((5, 2), (6, 2), (7, 3), (8, 2), (9, 2)):   # conta de giz
        put(c, x, y, 15)
    put(c, 5, 3, 16)
    put(c, 9, 3, 14)
    # Maço de folhas secas e o toco de giz à direita.
    rect(c, 14, 3, 19, 5, 10)
    rect(c, 14, 3, 19, 3, 11)
    rect(c, 15, 4, 18, 4, 9)
    put(c, 19, 5, 3)
    put(c, 14, 5, 3)
    rect(c, 15, 2, 17, 2, 11)
    put(c, 16, 1, 12)
    rect(c, 20, 5, 21, 5, 16)
    # Tampo de pedra: aresta clara em cima, frente em sombra.
    rect(c, 1, 6, 22, 6, 20)
    rect(c, 1, 7, 22, 8, 19)
    rect(c, 1, 9, 22, 9, 17)
    put(c, 1, 6, 19)
    put(c, 22, 6, 19)
    for x in (6, 13, 18):
        put(c, x, 8, 18)
    # Pés de pedra.
    for x0 in (2, 17):
        rect(c, x0, 10, x0 + 4, 15, 18)
        rect(c, x0, 10, x0, 15, 19)
        rect(c, x0 + 4, 10, x0 + 4, 15, 17)
        rect(c, x0 + 1, 12, x0 + 3, 12, 17)
        put(c, x0 + 1, 13, 19)
    # Banco de serapilheira trançada entre os pés.
    rect(c, 8, 12, 15, 14, 9)
    for x in range(8, 16):
        put(c, x, 12, 10 if x % 2 else 11)
        put(c, x, 13, 3 if x % 2 else 10)
    rect(c, 8, 14, 15, 14, 3)
    put(c, 9, 15, 3)
    put(c, 14, 15, 3)
    return outline(c)


# ---------------------------------------------------------------- baia da fazenda de pulgões (REQ-197)

def stall_floor():
    """Baia da fazenda (REQ-196/197): cerca de fibra trançada (palha clara 9-11, 14, 15, para ler sobre o musgo da fazenda) em volta do lugar do pulgão.
    O meio de cima (a boca, AphidStall.Mouth) fica aberto, só com a esteira de folha onde ele fica; os cantos de baixo são
    os cochos (SandTrough à esquerda, WaterTrough à direita): só a borda trançada, o miolo transparente, porque a areia e a
    água guardadas no cocho são desenhadas pelo terreno atrás da baia. No meio de baixo, o painel trançado com um pingo de
    melada (7, 13)."""
    c = canvas(FW, FH)

    def weave(x0, y0, x1, y1):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                c[y, x] = 14 if (x // 2 + y // 2) % 2 == 0 else 11
        for x in range(x0, x1 + 1):
            if (x // 2 + y1 // 2) % 2:
                c[y1, x] = 10

    # Postes das pontas, do alto até o chão.
    for x0 in (1, 21):
        rect(c, x0, 1, x0 + 1, 14, 9)
        rect(c, x0, 1, x0, 14, 10)
        put(c, x0, 1, 11)
        put(c, x0 + 1, 1, 10)
    # Cerca de cima, dos lados do lugar do pulgão (o meio fica aberto).
    weave(3, 3, 7, 6)
    weave(16, 3, 20, 6)
    rect(c, 3, 3, 7, 3, 15)
    rect(c, 16, 3, 20, 3, 15)
    # Arco de fibra por cima do lugar do pulgão, preso nas duas cercas.
    for x, y in ((7, 2), (8, 1), (9, 1), (10, 0), (11, 0), (12, 0), (13, 0), (14, 1), (15, 1), (16, 2)):
        put(c, x, y, 11)
    for x, y in ((9, 0), (14, 0)):
        put(c, x, y, 14)
    # Esteira de folha onde o pulgão fica.
    rect(c, 8, 7, 15, 7, 25)
    for x in (9, 12, 14):
        put(c, x, 7, 26)
    put(c, 7, 7, 24)
    put(c, 16, 7, 24)
    # Cochos: borda trançada em U, miolo aberto para a areia e a água guardadas aparecerem.
    HOLE = 99  # miolo do cocho: fica transparente depois do contorno, para o contorno não escurecer por dentro
    for x0 in (0, 16):
        rect(c, x0 + 2, 9, x0 + 5, 13, HOLE)
        rect(c, x0 + 1, 9, x0 + 1, 14, 10)
        rect(c, x0 + 6, 9, x0 + 6, 14, 9)
        rect(c, x0 + 1, 14, x0 + 6, 14, 11)
        rect(c, x0 + 1, 15, x0 + 6, 15, 9)
        put(c, x0 + 1, 9, 11)
        put(c, x0 + 6, 9, 10)
        for x in (x0 + 2, x0 + 4):
            put(c, x, 14, 14)
    # Painel do meio de baixo, com o pingo de melada.
    weave(8, 10, 15, 14)
    rect(c, 8, 9, 15, 9, 15)
    rect(c, 8, 15, 15, 15, 3)
    put(c, 11, 11, 13)
    put(c, 11, 12, 7)
    put(c, 12, 12, 7)
    put(c, 11, 13, 7)
    outline(c, skip=(HOLE,))
    c[c == HOLE] = T
    return c


def site_outline(w, h):
    """Lugar em obra: contorno tracejado claro (2 ligados, 2 desligados), com os cantos sempre ligados."""
    c = canvas(w, h)
    for x in range(w):
        for y in (0, h - 1):
            if x % 4 < 2 or x in (0, w - 1):
                c[y, x] = 15
    for y in range(h):
        for x in (0, w - 1):
            if y % 4 < 2 or y in (0, h - 1):
                c[y, x] = 15
    # Sombra por dentro, para o traço ler sobre a terra clara.
    inner = canvas(w, h)
    for y in range(h):
        for x in range(w):
            if c[y, x] == 15:
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if 0 < nx < w - 1 and 0 < ny < h - 1 and c[ny, nx] == T:
                        inner[ny, nx] = 0
    c[inner == 0] = 0
    return c


# ---------------------------------------------------------------- ícones

def icon(rows, colors):
    c = canvas(CELL, CELL)
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch != '.':
                c[y, x] = colors[ch]
    return c


ICON_STONE = icon(["........", "..oooo..", ".oLLMMo.", "oLMMMMSo", "oMMMMSSo", "oMMMSSSo", ".oSSSSo.", "..oooo.."],
                  dict(o=0, L=20, M=19, S=17))
ICON_SAND = icon(["........", "........", "...oo...", "..oLMo..", ".oLMMMo.", ".oMMgMSo", "oMgMMSSo", "oooooooo"],
                 dict(o=0, L=7, M=6, S=5, g=14))
ICON_WATER = icon(["...oo...", "...oLo..", "..oLMo..", ".oLMMMo.", ".oMMMMo.", ".oMMMSo.", "..oSSo..", "...oo..."],
                  dict(o=0, L=31, M=30, S=29))
ICON_ORE = icon(["........", "..oooo..", ".oLcMMo.", "oLMMgMSo", "oMcMMMSo", "oMMMgSSo", ".oScSSo.", "..oooo.."],
                dict(o=0, L=20, M=18, S=17, c=34, g=13))
SPARK_0 = icon(["...a....", ".b......", "......a.", "..c.....", "....b...", ".a....c.", "...c....", "........"],
               dict(a=16, b=13, c=12))
STEAM_0 = icon(["...a....", "..a..b..", "..a.b...", "...a.b..", "..a..b..", "...a.b..", "...a....", "........"],
               dict(a=16, b=15))
STEAM_1 = icon(["....a...", ".b..a...", "..b.a...", ".b...a..", "..b.a...", "..b..a..", "....a...", "........"],
               dict(a=16, b=15))
# O grão do nutriente (Item_Nutrient: 12, 13, 28), para a obra da cama do hospital.
ICON_NUTRIENT = icon(["........", "...oo...", "..oLLo..", ".oLMMSo.", ".oMMMSo.", ".oMMSSo.", "..oSSo..", "...oo..."],
                     dict(o=0, L=13, M=12, S=28))
SPARK_1 = icon(["......b.", "..a.....", "........", "a....c..", "..b.....", "....a...", "..c...b.", "........"],
               dict(a=16, b=13, c=12))


def build():
    sheet = canvas(SHEET_W, SHEET_H)
    floors = [furnace_floor('empty'), furnace_floor('fuel'), furnace_floor('lit0'), furnace_floor('lit1')]
    floors += [anvil_floor(m) for m in METALS] + [site_outline(FW, FH)]
    floors += [stove_floor('empty'), stove_floor('loaded'), stove_floor('cook0'), stove_floor('cook1')]
    floors += [bed_floor(), crib_floor(), desk_floor(), stall_floor()]
    walls = [furnace_wall('empty'), furnace_wall('fuel'), furnace_wall('lit0'), furnace_wall('lit1')]
    walls += [anvil_wall(m) for m in METALS] + [site_outline(WW, WH)]
    for i, f in enumerate(floors):
        sheet[0:FH, i * FW:(i + 1) * FW] = f
    for i, w in enumerate(walls):
        sheet[FH:FH + WH, i * WW:(i + 1) * WW] = w
    for i, ic in enumerate([ICON_STONE, ICON_SAND, ICON_WATER, ICON_ORE, SPARK_0, SPARK_1]):
        sheet[FH + WH:, i * CELL:(i + 1) * CELL] = ic
    y = FH + WH
    sheet[y:y + 2, 6 * CELL:6 * CELL + 2] = 16  # ponto de contagem
    for i, ic in enumerate([STEAM_0, STEAM_1, ICON_NUTRIENT]):
        sheet[y:, (7 + i) * CELL:(8 + i) * CELL] = ic
    return sheet


def to_rgba(idx, palette):
    out = np.zeros(idx.shape + (4,), np.uint8)
    opaque = idx >= 0
    out[opaque, :3] = palette[idx[opaque]]
    out[opaque, 3] = 255
    return out


def preview(sheet_rgba, palette):
    """Cada quadro sobre o fundo do túnel (índice 1), ampliado 6x, com 2 texels de folga."""
    bg = np.zeros((SHEET_H + 8, SHEET_W + 16, 4), np.uint8)
    bg[:, :, :3] = palette[2]
    bg[:, :, 3] = 255
    a = sheet_rgba[:, :, 3:4] / 255.0
    region = bg[4:4 + SHEET_H, 8:8 + SHEET_W]
    region[:, :, :3] = (sheet_rgba[:, :, :3] * a + region[:, :, :3] * (1 - a)).astype(np.uint8)
    return Image.fromarray(bg).resize((bg.shape[1] * 6, bg.shape[0] * 6), Image.NEAREST)


def main():
    palette = load_palette(sys.argv[1])
    sheet = build()
    used = set(np.unique(sheet[sheet >= 0]).tolist())
    if max(used) >= len(palette):
        raise SystemExit(f"índice fora da paleta: {max(used)}")
    rgba = to_rgba(sheet, palette)
    Image.fromarray(rgba).save(sys.argv[2])
    print(f"{sys.argv[2]}: {SHEET_W} x {SHEET_H}, cores {sorted(used)}")
    if len(sys.argv) > 3:
        preview(rgba, palette).save(sys.argv[3])


if __name__ == "__main__":
    main()
