"""Concept do bicho-pau (chefe que atravessa o mapa), em peças para animar por esqueleto.

Desenha cada peça (cabeça, antenas, segmentos do corpo, fêmur/tíbia/tarso das patas e a garra)
na grade de 8 texels por célula, só com a paleta mestra e contorno de 1 texel por dentro,
e monta três quadros: caminhada, estocada da garra e as peças soltas com o ponto de giro.
As poses saem de rotação das peças (vizinho mais próximo), como o rig faria no jogo.

    python -I "Assets/Project/Art/Source~/stick_insect_concept.py" <MasterPalette.hex> <formiga.png> <saida.png>
"""
import math
import random
import sys

from PIL import Image, ImageDraw, ImageFont

CELL = 8  # texels por célula (arte 8x8)
SCALE = 3  # ampliação da prancha

PAL = [tuple(int(l.strip()[i:i + 2], 16) for i in (0, 2, 4))
       for l in open(sys.argv[1]) if l.strip()]

WOOD = [2, 3, 4, 5, 6]        # escuro -> claro (perto)
WOOD_FAR = [1, 2, 3, 4, 5]    # patas do lado de lá
CLAW = [1, 8, 10, 11, 15]     # quitina avermelhada da garra
MOSS = [23, 24, 25]


class Part:
    """Peça em índices da paleta (-1 = vazio), deitada no eixo x, giro em (px, py)."""

    def __init__(self, name, w, h, px, py):
        self.name, self.w, self.h, self.px, self.py = name, w, h, px, py
        self.g = [[-1] * w for _ in range(h)]
        self.joints = {}


def lerp_profile(profile, f):
    for (f0, t0), (f1, t1) in zip(profile, profile[1:]):
        if f0 <= f <= f1:
            return t0 + (t1 - t0) * (f - f0) / max(1e-6, f1 - f0)
    return profile[-1][1]


def stick(name, length, profile, ramp, seed, knots=(), spines=(), point=False, moss=False):
    """Galho afunilado: profile = [(fração, meia-espessura)], luz no alto."""
    rnd = random.Random(seed)
    hmax = max(t for _, t in profile) + 4
    h = int(hmax * 2 + 1)
    cy = h // 2
    p = Part(name, length, h, 0, cy)
    mask = [[False] * length for _ in range(h)]
    top = [0] * length
    bot = [0] * length
    for x in range(length):
        f = x / max(1, length - 1)
        t = lerp_profile(profile, f)
        for k in knots:  # nós engrossam 1 texel
            if abs(f - k) * length < 2:
                t += 1
        t = max(0.5, t)
        y0, y1 = round(cy - t), round(cy + t) - 1
        if point and f > 0.97:
            y0 = y1 = cy
        top[x], bot[x] = y0, y1
        for y in range(y0, y1 + 1):
            mask[y][x] = True
    for sx in spines:  # espinhos para baixo, apontando para a ponta
        x = int(sx * length)
        for i in range(3):
            for j in range(3 - i):
                if 0 <= x + j + i < length and bot[x] + 1 + i < h:
                    mask[bot[x] + 1 + i][x + j + i] = True
    for y in range(h):
        for x in range(length):
            if not mask[y][x]:
                continue
            ys = [yy for yy in range(h) if mask[yy][x]]
            t = (y - ys[0]) / max(1, ys[-1] - ys[0])
            idx = ramp[4] if t < 0.22 else ramp[3] if t < 0.6 else ramp[2] if t < 0.85 else ramp[1]
            p.g[y][x] = idx
    # veios do lenho
    for _ in range(length // 5):
        x = rnd.randrange(length)
        y = rnd.randint(top[x] + 1, max(top[x] + 1, bot[x] - 1))
        for d in range(rnd.randint(3, 7)):
            if x + d < length and mask[y][x + d] and p.g[y][x + d] == ramp[3]:
                p.g[y][x + d] = ramp[2]
    for k in knots:  # anel escuro do nó com brilho atrás
        x = int(k * length)
        for y in range(h):
            if 0 <= x < length and mask[y][x]:
                p.g[y][x] = ramp[1]
                if x + 1 < length and mask[y][x + 1] and y <= top[x] + 1:
                    p.g[y][x + 1] = ramp[4]
    if moss:
        for _ in range(length // 14):
            x = rnd.randrange(2, length - 2)
            for d in range(rnd.randint(2, 4)):
                if x + d < length:
                    p.g[top[x + d]][x + d] = MOSS[rnd.randint(1, 2)]
                    if top[x + d] + 1 < h and rnd.random() < .5:
                        p.g[top[x + d] + 1][x + d] = MOSS[0]
    thin = {x for x in range(length) if bot[x] - top[x] + 1 <= 3}
    for x in thin:  # peça fina: sem contorno, só luz em cima e sombra embaixo
        for y in range(top[x], bot[x] + 1):
            p.g[y][x] = ramp[4] if y == top[x] else ramp[2]
    outline(p, mask, thin)
    p.joints['end'] = (length - 1, cy)
    return p


def outline(p, mask, skip=()):
    for y in range(p.h):
        for x in range(p.w):
            if not mask[y][x] or x in skip:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                xx, yy = x + dx, y + dy
                if not (0 <= xx < p.w and 0 <= yy < p.h) or not mask[yy][xx]:
                    p.g[y][x] = 0
                    break


def head():
    w, h = 30, 19
    p = Part('cabeca', w, h, 1, 9)
    mask = [[False] * w for _ in range(h)]
    for y in range(h):
        for x in range(w):
            # cabeça alongada, mais alta atrás, focinho baixo à direita
            cx, cy, rx, ry = 13, 9, 13.5, 8.2 - max(0, x - 16) * 0.45
            if ((x - cx) / rx) ** 2 + ((y - cy) / max(2, ry)) ** 2 <= 1 or (16 <= x <= 28 and 9 <= y <= 13 + (x < 23)):
                mask[y][x] = True
    for y in range(h):
        for x in range(w):
            if mask[y][x]:
                ys = [yy for yy in range(h) if mask[yy][x]]
                t = (y - ys[0]) / max(1, ys[-1] - ys[0])
                p.g[y][x] = WOOD[4] if t < .25 else WOOD[3] if t < .6 else WOOD[2] if t < .85 else WOOD[1]
    outline(p, mask)
    for (x, y, c) in ((17, 6, 12), (18, 6, 13), (19, 6, 12), (17, 7, 11), (18, 7, 12), (19, 7, 12),
                      (17, 8, 8), (18, 8, 11), (19, 8, 11), (18, 5, 16)):  # olho âmbar
        p.g[y][x] = c
    for x in range(22, 28):  # mandíbula
        p.g[13][x] = 0
    for x in range(3, 13, 3):  # sulcos da nuca
        p.g[4][x] = WOOD[2]
        p.g[5][x] = WOOD[2]
    p.joints['antena'] = (22, 4)
    return p


def blit(canvas, part, wx, wy, ang, flip_down=False):
    """Põe a peça com o giro em (wx, wy) e ângulo ang (rad, y para baixo).
    Peça apontando para a esquerda é espelhada na vertical para a luz ficar no alto."""
    c, s = math.cos(ang), math.sin(ang)
    mirror = c < 0 or flip_down
    R = int(math.hypot(part.w, part.h)) + 2
    for Y in range(int(wy) - R, int(wy) + R):
        for X in range(int(wx) - R, int(wx) + R):
            rx, ry = X - wx, Y - wy
            lx = rx * c + ry * s
            ly = -rx * s + ry * c
            if mirror:
                ly = -ly
            ix, iy = round(part.px + lx), round(part.py + ly)
            if 0 <= ix < part.w and 0 <= iy < part.h:
                v = part.g[iy][ix]
                if v >= 0 and 0 <= Y < len(canvas) and 0 <= X < len(canvas[0]):
                    canvas[Y][X] = v


def end_of(part, wx, wy, ang, key='end'):
    jx, jy = part.joints[key]
    lx, ly = jx - part.px, jy - part.py
    if math.cos(ang) < 0:
        ly = -ly
    return (wx + lx * math.cos(ang) - ly * math.sin(ang), wy + lx * math.sin(ang) + ly * math.cos(ang))


# ---------------------------------------------------------------- peças
def build_parts():
    P = {}
    P['abd4'] = stick('abdomen_4', 26, [(0, 2), (.6, 3), (1, 3.5)], WOOD, 1, knots=(.98,))
    P['abd3'] = stick('abdomen_3', 30, [(0, 3.5), (1, 4)], WOOD, 2, knots=(.97,), moss=True)
    P['abd2'] = stick('abdomen_2', 30, [(0, 4), (1, 4.5)], WOOD, 3, knots=(.97,))
    P['abd1'] = stick('abdomen_1', 32, [(0, 4.5), (1, 5)], WOOD, 4, knots=(.97,), moss=True)
    P['meta'] = stick('metatorax', 54, [(0, 5), (.5, 5.5), (1, 5)], WOOD, 5, knots=(.5, .98), moss=True)
    P['meso'] = stick('mesotorax', 62, [(0, 5), (.5, 5.5), (1, 4.5)], WOOD, 6, knots=(.98,), moss=True)
    P['pro'] = stick('protorax', 22, [(0, 4), (1, 3.5)], WOOD, 7, knots=(.97,))
    P['cerco'] = stick('cerco', 12, [(0, 1.5), (1, .5)], WOOD, 8, point=True)
    P['head'] = head()
    P['ant1'] = stick('antena_1', 34, [(0, 1.1), (1, 1)], WOOD, 9)
    P['ant2'] = stick('antena_2', 34, [(0, 1), (1, .6)], WOOD, 10, point=True)
    for side, ramp in (('', WOOD), ('_far', WOOD_FAR)):
        P['femur' + side] = stick('femur' + side, 64, [(0, 3), (.15, 3.5), (1, 2.5)], ramp, 11, knots=(.98,), spines=(.35, .6, .82))
        P['tibia' + side] = stick('tibia' + side, 70, [(0, 2.5), (1, 2)], ramp, 12, knots=(.98,))
        P['tarso' + side] = stick('tarso' + side, 22, [(0, 2), (.7, 1.5), (1, 1)], ramp, 13, knots=(.45,), point=True)
        P['femur_g' + side] = stick('femur_garra' + side, 66, [(0, 3.5), (.2, 4.5), (1, 3)], ramp, 14, knots=(.98,), spines=(.25, .45, .65, .85))
        P['garra' + side] = stick('garra' + side, 46, [(0, 3.5), (.35, 4), (1, .5)], CLAW if not side else [1, 8, 9, 10, 11], 15, point=True, spines=(.15, .4))
    return P


def ik(hip, ankle, a, b):
    hx, hy = hip
    ax, ay = ankle
    d = min(a + b - 1, max(1, math.hypot(ax - hx, ay - hy)))
    base = math.atan2(ay - hy, ax - hx)
    off = math.acos(max(-1, min(1, (a * a + d * d - b * b) / (2 * a * d))))
    best = None
    for sg in (1, -1):
        fa = base + sg * off
        kx, ky = hx + a * math.cos(fa), hy + a * math.sin(fa)
        if best is None or ky < best[1][1]:
            best = (fa, (kx, ky))
    fa, knee = best
    ta = math.atan2(ay - knee[1], ax - knee[0])
    return fa, knee, ta


def leg(canvas, P, hip, foot, far, claw=False, tarso_ang=None):
    s = '_far' if far else ''
    fem = P[('femur_g' if claw else 'femur') + s]
    tib = P['tibia' + s]
    tar = P[('garra' if claw else 'tarso') + s]
    if tarso_ang is None:
        tarso_ang = 0.35 if foot[0] >= hip[0] else math.pi - 0.35
    ankle = (foot[0] - (tar.w - 1) * math.cos(tarso_ang), foot[1] - (tar.w - 1) * math.sin(tarso_ang))
    fa, knee, ta = ik(hip, ankle, fem.w - 1, tib.w - 1)
    blit(canvas, tar, ankle[0], ankle[1], tarso_ang)
    blit(canvas, tib, knee[0], knee[1], ta)
    blit(canvas, fem, hip[0], hip[1], fa)


def body_chain(P, tail, tilts):
    """Do rabo para a cabeça; devolve [(peça, x, y, ang)] e as juntas."""
    order = ['abd4', 'abd3', 'abd2', 'abd1', 'meta', 'meso', 'pro']
    out, x, y = [], tail[0], tail[1]
    joints = {}
    for key, a in zip(order, tilts):
        part = P[key]
        out.append((part, x, y, a))
        joints[key] = (x, y, a)
        x, y = x + (part.w - 1) * math.cos(a), y + (part.w - 1) * math.sin(a)
    joints['neck'] = (x, y)
    return out, joints


def along(j, part, f):
    x, y, a = j
    return (x + part.w * f * math.cos(a), y + part.w * f * math.sin(a) + 2)


def ground(canvas, gy, holes=()):
    H, W = len(canvas), len(canvas[0])
    rnd = random.Random(5)
    for y in range(gy, H):
        for x in range(W):
            cx, cy = x // CELL, (y - gy) // CELL
            if (cx, cy) in holes:
                canvas[y][x] = 1 if cy > 0 else -1
                continue
            if cy == 0:
                c = 24 if (y - gy) < 3 else 9
                if (y - gy) == 0:
                    c = 25
            elif cy >= 3 and (cx * 7 + cy * 3) % 11 == 0:
                c = 18  # pedra
            else:
                c = 9 if rnd.random() > .08 else 10
            if (x % CELL == 0 or (y - gy) % CELL == 0) and cy > 0:
                c = {9: 2, 10: 3, 18: 17}.get(c, c)
            canvas[y][x] = c
    # túnel e salas construídas, para mostrar que ele ignora o que há embaixo
    for (cx, cy) in [(i, 2) for i in range(4, 15)] + [(i, 3) for i in range(30, 42)]:
        if (cx, cy) in holes:
            continue
        for y in range(gy + cy * CELL, gy + cy * CELL + CELL):
            for x in range(cx * CELL, cx * CELL + CELL):
                if 0 <= y < H and 0 <= x < W:
                    canvas[y][x] = 1


def put_sprite(canvas, img, x, y):
    img = img.convert('RGBA')
    for yy in range(img.height):
        for xx in range(img.width):
            r, g, b, a = img.getpixel((xx, yy))
            if a > 0 and 0 <= y + yy < len(canvas) and 0 <= x + xx < len(canvas[0]):
                canvas[y + yy][x + xx] = (r, g, b)


def to_image(canvas, bg):
    H, W = len(canvas), len(canvas[0])
    im = Image.new('RGB', (W, H), bg)
    px = im.load()
    for y in range(H):
        for x in range(W):
            v = canvas[y][x]
            if isinstance(v, tuple):
                px[x, y] = v
            elif v >= 0:
                px[x, y] = PAL[v]
    return im.resize((W * SCALE, H * SCALE), Image.NEAREST)


def creature(canvas, P, tail, tilts, feet, claw_near, claw_far, ant_ang):
    parts, J = body_chain(P, tail, tilts)
    hips = {
        'hind': along(J['meta'], P['meta'], .92),
        'mid': along(J['meso'], P['meso'], .9),
        'front': along(J['pro'], P['pro'], .6),
    }
    # lado de lá
    leg(canvas, P, hips['hind'], feet['hind_far'], True)
    leg(canvas, P, hips['mid'], feet['mid_far'], True)
    leg(canvas, P, hips['front'], claw_far[0], True, claw=True, tarso_ang=claw_far[1])
    # corpo
    tx, ty, ta = J['abd4']
    blit(canvas, P['cerco'], tx + 1, ty - 1, math.pi - 0.5)
    for part, x, y, a in parts:
        blit(canvas, part, x, y, a)
    nx, ny = J['neck']
    ha = tilts[-1] + 0.15
    blit(canvas, P['head'], nx - 1, ny, ha)
    ax, ay = end_of(P['head'], nx - 1, ny, ha, 'antena')
    blit(canvas, P['ant1'], ax, ay, ant_ang[0])
    ex, ey = ax + 33 * math.cos(ant_ang[0]), ay + 29 * math.sin(ant_ang[0])
    blit(canvas, P['ant2'], ex, ey, ant_ang[1])
    # lado de cá
    leg(canvas, P, hips['hind'], feet['hind'], False)
    leg(canvas, P, hips['mid'], feet['mid'], False)
    leg(canvas, P, hips['front'], claw_near[0], False, claw=True, tarso_ang=claw_near[1])
    return hips


def main():
    P = build_parts()
    ant = Image.open(sys.argv[2])
    W, H, GY = 420, 216, 168
    font = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 22)
    small = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 17)
    bold = ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf', 30)
    bg = (24, 26, 31)

    tilts = [-0.42, -0.22, -0.1, -0.03, 0.0, 0.0, -0.08]

    # 1) caminhada
    c1 = [[-1] * W for _ in range(H)]
    ground(c1, GY)
    tail = (52, GY - 92)
    feet = {'hind': (70, GY), 'hind_far': (110, GY), 'mid': (230, GY), 'mid_far': (190, GY)}
    creature(c1, P, tail, tilts, feet, ((404, GY - 56), 0.55), ((356, GY), 1.25), (-0.45, -0.15))
    for i, x in enumerate((150, 262, 300)):
        put_sprite(c1, ant, x, GY - 16 + 3)
    # régua de 10 células
    for x in range(8, 8 + 10 * CELL):
        c1[8][x] = 16
    for x in range(8, 8 + 10 * CELL + 1, CELL):
        for y in (6, 7, 9, 10):
            c1[y][x] = 16

    # 2) estocada
    c2 = [[-1] * W for _ in range(H)]
    hole = {(40, 0), (40, 1), (41, 0), (41, 1), (40, 2), (41, 2), (39, 0), (42, 0), (39, 1)}
    ground(c2, GY, hole)
    tail2 = (40, GY - 86)
    tilts2 = [-0.5, -0.3, -0.15, -0.08, -0.04, 0.05, 0.28]
    feet2 = {'hind': (62, GY), 'hind_far': (100, GY), 'mid': (222, GY), 'mid_far': (182, GY)}
    creature(c2, P, tail2, tilts2, feet2, ((327, GY + 18), math.pi / 2 - 0.08), ((350, GY - 20), 0.6), (-0.9, -0.4))
    rnd = random.Random(3)
    for _ in range(26):  # torrões arrancados
        x, y = 328 + rnd.randint(-22, 22), GY - rnd.randint(2, 26)
        c = rnd.choice([9, 9, 10, 2, 24])
        c2[y][x] = c
        if rnd.random() < .5:
            c2[y][x + 1] = 0
    put_sprite(c2, ant.transpose(Image.FLIP_LEFT_RIGHT).rotate(35, expand=True), 334, GY - 34)
    put_sprite(c2, ant.transpose(Image.FLIP_LEFT_RIGHT), 368, GY - 13)

    # 3) peças soltas
    order = ['head', 'ant1', 'ant2', 'pro', 'meso', 'meta', 'abd1', 'abd2', 'abd3', 'abd4', 'cerco',
             'femur', 'tibia', 'tarso', 'femur_g', 'garra']
    labels = {'head': 'cabeça', 'ant1': 'antena 1', 'ant2': 'antena 2', 'pro': 'protórax', 'meso': 'mesotórax',
              'meta': 'metatórax', 'abd1': 'abdômen 1', 'abd2': 'abdômen 2', 'abd3': 'abdômen 3', 'abd4': 'abdômen 4',
              'cerco': 'cerco', 'femur': 'fêmur', 'tibia': 'tíbia', 'tarso': 'tarso', 'femur_g': 'fêmur da garra',
              'garra': 'garra (arma)'}
    PW, PH = W, 96
    c3 = [[-1] * PW for _ in range(PH)]
    x, y, rowh = 6, 6, 0
    pos = []
    for k in order:
        p = P[k]
        if x + p.w > PW - 6:
            x, y = 6, y + rowh + 12
            rowh = 0
        blit(c3, p, x + p.px, y + p.py, 0.0)
        pos.append((k, x, y, p))
        x += p.w + 14
        rowh = max(rowh, p.h)

    sheet_w = W * SCALE + 40
    imgs = [to_image(c1, bg), to_image(c2, bg), to_image(c3, bg)]
    titles = ['1. Caminhada: atravessa o mapa sobre o piso do mundo, por cima de túneis e salas',
              '2. Estocada: ergue a garra e crava no chão onde está a formiga-alvo, abrindo um buraco nos blocos',
              '3. Peças do esqueleto (ponto rosa = giro; à esquerda de cada peça)']
    notes = [
        'Bicho-pau  ·  concept para avaliação  ·  2026-12-06',
        'Escala: corpo de ~34 células (276 texels) e ~20 células de altura; a formiga tem 3 × 2. Régua branca = 10 células.',
        f'{len(order)} desenhos de peça ({len(order) + 5} com as patas do lado de lá), montados em 25 ossos: 7 do corpo, cabeça, cerco, 2 + 2 das antenas e 6 patas × 3.',
        'Só cores da paleta mestra, contorno 1 texel por dentro, luz no alto/esquerda. Musgo no dorso; garra em quitina avermelhada.',
        'Lado de lá das patas um tom mais escuro. Poses por rotação das peças (sem quadros de sprite), como no rig do jogo.',
    ]
    total_h = 160 + sum(i.height + 60 for i in imgs) + 40
    sheet = Image.new('RGB', (sheet_w, total_h), (16, 17, 20))
    d = ImageDraw.Draw(sheet)
    d.text((20, 14), notes[0], font=bold, fill=PAL[16])
    for i, n in enumerate(notes[1:]):
        d.text((20, 54 + i * 0 + (i // 2) * 0), '', font=small)
    yy = 54
    for n in notes[1:]:
        d.text((20, yy), n, font=small, fill=PAL[15])
        yy += 22
    yy += 16
    for t, im in zip(titles, imgs):
        d.text((20, yy), t, font=font, fill=PAL[7])
        sheet.paste(im, (20, yy + 34))
        yy += im.height + 60
    # pontos de giro e nomes das peças
    base3 = 54 + 22 * 4 + 16 + imgs[0].height + 60 + imgs[1].height + 60 + 34
    for k, x, y, p in pos:
        cx, cy = 20 + (x + p.px) * SCALE + 1, base3 + (y + p.py) * SCALE + 1
        d.ellipse((cx - 4, cy - 4, cx + 4, cy + 4), fill=PAL[40], outline=PAL[0])
        d.text((20 + x * SCALE, base3 + (y + p.h) * SCALE - 2), labels[k], font=small, fill=PAL[14])
    sheet.save(sys.argv[3])
    print('ok', sheet.size)


if __name__ == '__main__':
    main()
