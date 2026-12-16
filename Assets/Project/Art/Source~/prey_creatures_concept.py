"""Concept da lagarta, da minhoca e da lagarta-amiga (REQ-232, documento 56).

Tamanho perto do real, com a mesma compressão do bicho-pau (~0,7 do real em relação à formiga):
lagarta ~13 x 2,5 células, minhoca ~30 x 1,75, lagarta-amiga ~6 x 1,5. O corpo continua uma fila
de segmentos que segue a cabeça (6, 8 e 3), cada um ocupando várias células. Os segmentos saem
de uma forma arredondada com luz no alto/esquerda em faixas da rampa, vinco escuro na emenda com
o segmento de trás e contorno preto de 1 texel; os detalhes (pintas, anéis, olho) vão por cima.
Grade de 8 texels por célula, só com a paleta mestra. O cenário usa as texturas do atlas do
terreno e o contorno preto entre materiais, como o shader faz.

    python -I "Assets/Project/Art/Source~/prey_creatures_concept.py" <MasterPalette.hex> <TerrainAtlas.png> <formiga.png> <saida.png>
"""
import sys

from PIL import Image, ImageDraw, ImageFont

CELL = 8
SCALE = 4

PAL = [tuple(int(l.strip()[i:i + 2], 16) for i in (0, 2, 4))
       for l in open(sys.argv[1]) if l.strip()]
ATLAS = Image.open(sys.argv[2]).convert('RGB')
ANT = Image.open(sys.argv[3]).convert('RGBA')
BG = (24, 26, 31)

# linha do atlas contada de cima para baixo no PNG (a tabela do README conta de baixo para cima)
MAT = {'dirt': 68, 'grass': 67, 'leaf': 58, 'stem': 56, 'fofa': 64, 'wall': 69}
SOLID = {'dirt', 'grass', 'leaf', 'stem', 'fofa'}

# rampas: d s m l h = vinco, sombra, meio, luz, brilho; as outras letras são detalhes
LAGARTA = dict(d=22, s=23, m=25, l=26, h=27, Y=13, y=12, w=28, p=22, K=0, H=34, T=12)
CABECA = dict(d=2, s=3, m=10, l=11, h=7, K=0, E=16, M=1, p=1)
MINHOCA = dict(d=38, s=39, m=39, l=40, h=16, r=38)
CLITELO = dict(d=32, s=33, m=34, l=11, h=7, r=33)
AMIGA = dict(d=25, s=25, m=26, l=27, h=28, P=40, G=13, g=12, f=15, K=1)
PUPA = dict(d=2, s=3, m=4, l=5, h=14)
# morto: perde a cor e vira tons de terra; o olho apaga
DEAD = {22: 1, 23: 2, 25: 3, 26: 4, 27: 5, 28: 5, 13: 10, 12: 9, 34: 9, 2: 1, 3: 2, 10: 3, 11: 4, 7: 5,
        38: 1, 39: 3, 40: 4, 16: 5, 32: 1, 33: 2, 15: 5, 14: 5}


# ---------------------------------------------------------------- forma dos segmentos
class Grid:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.g = [['.'] * w for _ in range(h)]

    def get(self, x, y):
        return self.g[y][x] if 0 <= x < self.w and 0 <= y < self.h else '.'

    def put(self, x, y, ch, only_inside=True):
        if 0 <= x < self.w and 0 <= y < self.h and (not only_inside or self.g[y][x] not in '.0'):
            self.g[y][x] = ch

    def grow(self, extra):
        self.g += [['.'] * self.w for _ in range(extra)]
        self.h += extra


def segment(w, h, p=2.4, taper=0.0, flat=None, crease=True, body_h=None):
    """Forma arredondada (superelipse) com faixas de luz, contorno e vinco à esquerda.
    taper < 0 afina a esquerda (cauda), > 0 afina a direita (cabeça). flat corta a base."""
    g = Grid(w, h)
    cx, cy, rx, ry = w / 2, h / 2, w / 2, h / 2
    nrm = {}
    for y in range(h):
        for x in range(w):
            nx, ny = (x + .5 - cx) / rx, (y + .5 - cy) / ry
            side = max(0.0, nx if taper > 0 else -nx)
            k = 1 - abs(taper) * side ** 1.5
            ny2 = ny / max(.2, k)
            if abs(nx) ** p + abs(ny2) ** p <= 1 and (flat is None or ny <= flat):
                lum = -.85 * ny2 - .3 * nx
                g.g[y][x] = 'h' if lum > .62 and abs(nx) < .7 else 'l' if lum > .12 else 'm' if lum > -.38 else 's'
                nrm[(x, y)] = (nx, ny2)
    out = [(x, y) for (x, y) in nrm if any(g.get(x + dx, y + dy) == '.' for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))]
    for x, y in out:
        g.g[y][x] = '0'
    if crease:  # na emenda com o segmento de trás: vinco escuro no lugar do contorno
        for (x, y), (nx, ny) in nrm.items():
            if g.g[y][x] == '0' and nx < 0 and abs(ny) < .72:
                g.g[y][x] = 'd'
                if g.get(x + 1, y) not in '.0d':
                    g.g[y][x + 1] = 's'
    g.nrm = nrm
    return g


def where(g, f):
    """Pixels de dentro (sem contorno) que satisfazem f(nx, ny)."""
    return [(x, y) for (x, y), (nx, ny) in g.nrm.items() if g.g[y][x] not in '0d' and f(nx, ny)]


def legs(g, xs, kind='pro'):
    """Pernas embaixo do segmento: falsas pernas (grossas) ou pernas verdadeiras (finas)."""
    base = max(y for (x, y) in g.nrm) + 1
    g.grow(4)
    for x0 in xs:
        if kind == 'pro':
            for yy, row in enumerate(("0ppp0", "0ppp0", ".000.")):
                for k, ch in enumerate(row):
                    if ch != '.':
                        g.put(x0 - 2 + k, base - 1 + yy, ch, only_inside=False)
        else:
            for yy, row in enumerate(("p", "p", "0")):
                g.put(x0, base - 1 + yy + 1, row, only_inside=False)
    return g


# ---- lagarta: 20 x 18 por segmento
def lag_body(with_legs=True):
    g = segment(20, 18, 2.4)
    for x, y in where(g, lambda nx, ny: .52 < ny < .78):
        g.g[y][x] = 'w'  # faixa clara de baixo
    for x, y in where(g, lambda nx, ny: abs(nx + .05) < .2 and .12 < ny < .42):
        g.g[y][x] = 'Y'  # pinta amarela com o espiráculo
    for x, y in where(g, lambda nx, ny: abs(nx + .05) < .2 and .42 <= ny < .52):
        g.g[y][x] = 'y'
    for x, y in where(g, lambda nx, ny: abs(nx + .05) < .07 and .2 < ny < .34):
        g.g[y][x] = 'K'
    for x, y in where(g, lambda nx, ny: abs(nx - .35) < .08 and -.75 < ny < -.55):
        g.g[y][x] = 'm'  # verruga do dorso
    return legs(g, (6, 13)) if with_legs else g


def lag_tail():
    g = segment(20, 18, 2.4, taper=-.45, crease=False)
    for x, y in where(g, lambda nx, ny: .52 < ny < .78):
        g.g[y][x] = 'w'
    for x, y in where(g, lambda nx, ny: abs(nx - .15) < .2 and .12 < ny < .42):
        g.g[y][x] = 'Y'
    g = legs(g, (10,))
    # chifre laranja para trás e para cima
    horn = Grid(g.w, g.h + 7)
    horn.g = [['.'] * g.w for _ in range(7)] + g.g
    for k in range(7):
        x, y = 9 - k // 2, 8 - k
        for dx, ch in ((-1, '0'), (0, 'H' if k < 5 else 'T'), (1, 'H' if k < 3 else '0'), (2, '0')):
            if horn.g[y][x + dx] in '.0':
                horn.g[y][x + dx] = ch if not (k >= 3 and dx == 1) else '0'
    horn.g[0][5] = '0'
    horn.nrm = {}
    return horn


def lag_head():
    g = segment(16, 16, 2.2, taper=.15)
    for x, y in where(g, lambda nx, ny: .18 < nx < .58 and -.55 < ny < -.12):
        g.g[y][x] = 'K'  # olho
    for x, y in where(g, lambda nx, ny: .18 < nx < .32 and -.55 < ny < -.38):
        g.g[y][x] = 'E'
    for x, y in where(g, lambda nx, ny: nx > .55 and ny > .25):
        g.g[y][x] = 'M'  # mandíbula
    for x, y in where(g, lambda nx, ny: -.2 < nx < .15 and abs(ny + .6) < .08):
        g.g[y][x] = 's'  # sutura do alto da cabeça
    return legs(g, (6, 9), kind='true')


# ---- minhoca: 32 x 14 por segmento, anéis a cada 4 texels
def rings(g):
    for (x, y), (nx, ny) in g.nrm.items():
        if g.g[y][x] in '0d':
            continue
        if x % 4 == 2 and ny > -.25:
            g.g[y][x] = 'r'
        elif x % 4 == 2 and g.g[y][x] in 'hl':
            g.g[y][x] = 'm'
    for x, y in where(g, lambda nx, ny: abs(ny + .5) < .12 and -.6 < nx < .5 and (x % 4 != 2)):
        g.g[y][x] = 'h'  # brilho úmido
    return g


def min_body():
    return rings(segment(32, 14, 4))


def min_tail():
    return rings(segment(32, 14, 3.2, taper=-.6, crease=False))


def min_head():
    g = rings(segment(32, 14, 3, taper=.55))
    for x, y in where(g, lambda nx, ny: nx > .82 and ny > -.1):
        g.g[y][x] = 'r'  # boca
    return g


def min_clitelo():
    g = segment(32, 16, 4)
    for x, y in where(g, lambda nx, ny: abs(ny + .5) < .12 and -.6 < nx < .5):
        g.g[y][x] = 'h'
    return g


# ---- lagarta-amiga: 18 x 12 por segmento, base chata e franja
def amiga(seg, taper=0.0, crease=True):
    g = segment(18, 12, 2.2, taper=taper, flat=.62, crease=crease)
    for x, y in where(g, lambda nx, ny: ny < -.55 and abs(nx) < .75):
        g.g[y][x] = 'P'  # faixa rosada do dorso
    bottom = max(y for (x, y) in g.nrm) - 1
    for x in range(g.w):
        if g.g[bottom][x] not in '.0d':
            g.g[bottom][x] = 'f' if x % 2 else 's'  # franja de pelos claros
    if seg == 'tail':
        for x, y in where(g, lambda nx, ny: ny < -.4 and -.25 < nx < .2):
            g.g[y][x] = 'G' if g.nrm[(x, y)][1] < -.6 else 'g'  # glândula do néctar
    if seg == 'head':
        for x, y in where(g, lambda nx, ny: nx > .55 and ny > .2):
            g.g[y][x] = 'K'  # cabeça escondida embaixo da frente
    return g


def pupa_grid():
    g = segment(18, 12, 2.0, taper=.35, crease=False)
    for x, y in where(g, lambda nx, ny: abs(nx + .1) < .05):
        g.g[y][x] = 's'
    return g


# (grade, cores, deslocamento vertical, passo até o próximo)
KINDS = {
    'lagarta': [(lag_tail(), LAGARTA, -7, 17), (lag_body(), LAGARTA, 0, 17), (lag_body(), LAGARTA, 0, 17),
                (lag_body(False), LAGARTA, 0, 17), (lag_body(), LAGARTA, 0, 16), (lag_head(), CABECA, 3, 0)],
    'minhoca': [(min_tail(), MINHOCA, 0, 30)] + [(min_body(), MINHOCA, 0, 30)] * 4
               + [(min_clitelo(), CLITELO, -1, 30), (min_body(), MINHOCA, 0, 30), (min_head(), MINHOCA, 0, 0)],
    'amiga': [(amiga('tail', -.3, False), AMIGA, 0, 15), (amiga('body'), AMIGA, 0, 15), (amiga('head', .3), AMIGA, 0, 0)],
}
CHUNK = {k: segment(10, 8, 2.2, crease=False) for k in ('lagarta', 'minhoca', 'amiga')}
CHUNK_C = {'lagarta': LAGARTA, 'minhoca': MINHOCA, 'amiga': AMIGA}

DROP = ["..0..", ".0d0.", "0dhd0", "0ddb0", "0bbm0", ".000."]
DROP_C = dict(d=13, h=16, b=12, m=11)
FLY_OPEN = [  # azul das licenídeas, asas abertas (vista de cima)
    "..k.....k..",
    "...k...k...",
    ".00.k.k.00.",
    "0LL0.k.0LL0",
    "0LLL0k0LLL0",
    "0bLLLkLLLb0",
    ".0bLLkLLb0.",
    "..0bbkbb0..",
    ".0Lb0k0bL0.",
    ".0LL0.0LL0.",
    "..00...00..",
]
FLY_UP = [  # asas fechadas para cima (de lado)
    "..0.....",
    ".0L0....",
    "0LLL0...",
    "0LLb0.0.",
    "0Lbb00..",
    ".0bb0k..",
    "..0kkk0.",
    "...000..",
]
FLY_C = dict(b=30, L=31, k=0)
LEAF = ["..000.", ".0hd0.", "0hdd0.", "0ddm0.", ".0mm0.", "..00.."]
LEAF_C = dict(h=26, d=25, m=23)


def double(rows):
    return [''.join(ch * 2 for ch in r) for r in rows for _ in range(2)]


# ---------------------------------------------------------------- tela
def canvas(w, h):
    return [[None] * w for _ in range(h)]


def setp(c, x, y, v):
    if 0 <= y < len(c) and 0 <= x < len(c[0]) and v is not None:
        c[y][x] = PAL[v] if isinstance(v, int) else v


def stamp(c, rows, colors, x, y, flip=False, dead=False, dim=None):
    for yy, row in enumerate(rows):
        if flip:
            row = row[::-1]
        for xx, ch in enumerate(row):
            if ch == '.':
                continue
            if dim is not None:
                if ch in '0d':
                    setp(c, x + xx, y + yy, dim)
                continue
            v = 0 if ch == '0' else colors.get(ch)
            if v is None:
                continue
            if dead:
                v = DEAD.get(v, v)
            setp(c, x + xx, y + yy, v)


def terrain(c, cells):
    """cells: {(cx, cy): material}. Textura do atlas + contorno preto onde o sólido encosta no vazio."""
    for (cx, cy), m in cells.items():
        row = MAT[m]
        for yy in range(CELL):
            for xx in range(CELL):
                x, y = cx * CELL + xx, cy * CELL + yy
                setp(c, x, y, ATLAS.getpixel((x % 64, row * 64 + y % 64)))
    for (cx, cy), m in cells.items():
        if m not in SOLID:
            continue
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if cells.get((cx + dx, cy + dy)) in SOLID:
                continue
            for k in range(CELL):
                xx = CELL - 1 if dx == 1 else 0 if dx == -1 else k
                yy = CELL - 1 if dy == 1 else 0 if dy == -1 else k
                setp(c, cx * CELL + xx, cy * CELL + yy, 0)


def ant(c, x, ground, flip=False):
    """Formiga 24 x 16 com os pés na linha ground. Devolve a boca (onde vai o item)."""
    img = ANT.transpose(Image.FLIP_LEFT_RIGHT) if flip else ANT
    for yy in range(img.height):
        for xx in range(img.width):
            r, g, b, a = img.getpixel((xx, yy))
            if a:
                setp(c, x + xx, ground - 16 + yy, (r, g, b))
    return (x + 1, ground - 8) if flip else (x + 23, ground - 8)


def creature(c, kind, x, y, dys=None, left=False, dead=False, skip=0, ghost=()):
    """Fila de segmentos da cauda (em x) para a cabeça; y = linha de cima do corpo.
    skip: segmentos da cauda já arrancados; ghost: enterrados, só o contorno."""
    segs = KINDS[kind]
    dys = dys or [0] * len(segs)
    off = 0
    for i, (g, cols, dy, step) in enumerate(segs):
        sx = x + off if not left else x - off - g.w + 1
        off += step
        if i < skip:
            continue
        rows = [''.join(r) for r in g.g]
        stamp(c, rows, cols, sx, y + dys[i] + dy, flip=left, dead=dead, dim=4 if i in ghost else None)


def length(kind):
    segs = KINDS[kind]
    return sum(s[3] for s in segs[:-1]) + segs[-1][0].w


def chunk(c, kind, cx, cy, dead=True):
    """Pedaço que a formiga leva na boca (do tamanho de um item)."""
    g = CHUNK[kind]
    stamp(c, [''.join(r) for r in g.g], CHUNK_C[kind], cx - g.w // 2, cy - g.h // 2, dead=dead)


def ruler(c, x, y, n=10):
    for xx in range(x, x + n * CELL + 1):
        setp(c, xx, y, 16)
    for xx in range(x, x + n * CELL + 1, CELL):
        for yy in (y - 2, y - 1, y + 1, y + 2):
            setp(c, xx, yy, 16)


def ground_cells(w, h, gy):
    cells = {}
    for cx in range(w // CELL + 1):
        cells[(cx, gy)] = 'grass'
        for cy in range(gy + 1, h // CELL + 1):
            cells[(cx, cy)] = 'dirt'
    return cells


# ---------------------------------------------------------------- quadros
W = 320
LAG_H = 22  # do alto do corpo até o pé


def panel_lagarta():
    H = 160
    c = canvas(W, H)
    gy = 17
    cells = ground_cells(W, H, gy)
    for cy in range(7, gy):  # caule
        cells[(37, cy)] = 'stem'
        cells[(38, cy)] = 'stem'
    for cx in range(20, 40):
        for cy in range(3, 7):
            if cy > 3 or cx >= 21:
                cells[(cx, cy)] = 'leaf'
    for p in ((23, 3), (24, 3), (25, 3), (24, 4)):  # já comidas
        cells.pop(p, None)
    terrain(c, cells)
    g = gy * CELL
    # 1) comendo: deitada na folha, a cabeça desce na beirada mordida
    creature(c, 'lagarta', 312, 3 * CELL - 18, dys=[0, 0, 0, 0, 1, 4], left=True)
    for k, (x, y) in enumerate(((190, 44), (194, 52), (188, 60), (196, 68))):  # migalhas caindo
        setp(c, x, y, 26 if k % 2 else 24)
    # 2) fugindo da mordida, com um soldado na cauda
    creature(c, 'lagarta', 174, g - LAG_H, dys=[0, -1, -1, 0, 0, 0])
    ant(c, 152, g)
    for k in range(3):
        for xx in range(140 - k * 3, 148 - k * 3):
            setp(c, xx, g - 26 + k * 5, 15)
    # 3) morta e desmontada: faltam 2 segmentos; uma formiga morde, outra leva o pedaço
    creature(c, 'lagarta', 0, g - LAG_H, dead=True, skip=2)
    ant(c, 12, g)
    m = ant(c, 112, g, flip=True)
    chunk(c, 'lagarta', m[0] - 3, m[1])
    ruler(c, 8, 6)
    return c, [('come a folha', 240, 0), ('foge da mordida', 170, 96), ('morta, sem 2 pedaços', 22, 96)]


def panel_minhoca():
    H = 152
    c = canvas(W, H)
    cells = ground_cells(W, H, 0)
    for cx in range(0, 26):  # túnel onde ela aparece
        cells[(cx, 12)] = 'wall'
        cells[(cx, 13)] = 'wall'
    cells[(26, 13)] = 'wall'
    for cx in range(0, 34):  # túnel de baixo, com a morta
        cells[(cx, 16)] = 'wall'
        cells[(cx, 17)] = 'wall'
    for p in ((6, 11), (7, 10), (8, 10), (9, 9), (10, 9), (11, 8), (12, 8), (13, 7)):
        cells[p] = 'fofa'  # rastro da que fugiu
    terrain(c, cells)
    # sai da parede: metade no túnel, metade ainda na terra (contorno)
    floor = 14 * CELL
    creature(c, 'minhoca', 319, floor - 14, dys=[-52, -40, -27, -12, 0, 0, 0, 0], left=True, ghost=(0, 1, 2, 3))
    ant(c, 48, floor)
    for yy in range(80, 88):  # aviso curto
        setp(c, 96, yy, 16)
    setp(c, 96, 90, 16)
    # a que fugiu: escondida na terra no fim do rastro de terra fofa
    creature(c, 'minhoca', 112 - length('minhoca'), 44, dys=[0, 1, 2, 2, 1, 0, 0, 0], ghost=range(8))
    # morta no túnel de baixo: faltam 3 segmentos; formiga leva um pedaço para a rainha
    floor2 = 18 * CELL
    creature(c, 'minhoca', 8, floor2 - 14, dead=True, skip=3)
    ant(c, 74, floor2)
    m = ant(c, 30, floor2, flip=True)
    chunk(c, 'minhoca', m[0] - 3, m[1])
    return c, [('sai da parede', 100, 70), ('fugiu: rastro de terra fofa', 4, 20), ('morta, sem 3 pedaços', 100, 114)]


def panel_amiga():
    H = 152
    c = canvas(W, H)
    gy = 6
    cells = ground_cells(W, H, gy)
    for cx in range(1, 10):
        cells[(cx, 4)] = 'leaf'
    for cx in range(2, 9):
        cells[(cx, 3)] = 'leaf'
    cells[(5, 5)] = 'stem'
    for cy in range(gy, 12):  # entrada e poço até a sala
        cells[(21, cy)] = 'wall'
        cells[(22, cy)] = 'wall'
    for cx in range(22, 40):  # sala: 18 x 5 células de vão
        for cy in range(12, 17):
            cells[(cx, cy)] = 'wall'
    terrain(c, cells)
    surface = gy * CELL
    creature(c, 'amiga', 14, 3 * CELL - 11)  # esperando na planta
    m = ant(c, 96, surface)  # arrastada pela fazendeira
    creature(c, 'amiga', m[0] - 2, surface - 11)
    floor = 17 * CELL  # na sala: néctar, folhas do depósito, fazendeira levando gota
    stamp(c, [''.join(r) for r in pupa_grid().g], PUPA, 179, floor - 11)
    for x in (200, 208):
        stamp(c, LEAF, LEAF_C, x, floor - 6)
    creature(c, 'amiga', 218, floor - 11)
    for x in (270, 279):
        stamp(c, DROP, DROP_C, x, floor - 6)
    m = ant(c, 292, floor)
    stamp(c, DROP, DROP_C, m[0] - 3, m[1] - 3)
    stamp(c, double(FLY_UP), FLY_C, 190, 18)  # borboleta saindo
    stamp(c, double(FLY_OPEN), FLY_C, 214, 0)
    return c, [('espera na planta', 2, 0), ('arrastada pela fazendeira', 80, 22), ('sai borboleta', 240, 6),
               ('sala: néctar, folhas e pupa', 182, 100)]


def panel_pecas():
    H = 76
    c = canvas(W, H)
    labels = []
    x, y = 4, 10
    for kind, name in (('lagarta', 'lagarta'), ('minhoca', 'minhoca'), ('amiga', 'amiga')):
        segs = KINDS[kind]
        pick = [segs[0], segs[1], segs[-1]] + ([segs[5]] if kind == 'minhoca' else [])
        x0 = x
        for g, cols, dy, _ in pick:
            stamp(c, [''.join(r) for r in g.g], cols, x, y + dy + (7 if kind == 'lagarta' else 0))
            x += g.w + 3
        labels.append((name + ': cauda, corpo, cabeça' + (', clitelo' if kind == 'minhoca' else ''), x0, y + 26))
        x += 8
    y = 58
    for k, kind in enumerate(('lagarta', 'minhoca', 'amiga')):
        m = ant(c, 4 + k * 40, y)
        chunk(c, kind, m[0] + 3, m[1])
    labels.append(('pedaço na boca (lagarta, minhoca, amiga)', 4, y + 2))
    stamp(c, DROP, DROP_C, 136, y - 7)
    labels.append(('néctar', 128, y + 2))
    stamp(c, [''.join(r) for r in pupa_grid().g], PUPA, 160, y - 12)
    labels.append(('pupa', 160, y + 2))
    stamp(c, double(FLY_UP), FLY_C, 190, y - 18)
    stamp(c, double(FLY_OPEN), FLY_C, 212, y - 22)
    labels.append(('borboleta (2 vezes o item)', 190, y + 2))
    return c, labels


def to_image(c):
    H, W_ = len(c), len(c[0])
    im = Image.new('RGB', (W_, H), BG)
    px = im.load()
    for y in range(H):
        for x in range(W_):
            if c[y][x] is not None:
                px[x, y] = c[y][x]
    return im.resize((W_ * SCALE, H * SCALE), Image.NEAREST)


def main():
    font = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 22)
    small = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 17)
    bold = ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf', 30)
    panels = [panel_lagarta(), panel_minhoca(), panel_amiga(), panel_pecas()]
    titles = [
        '1. Lagarta: come a folha de cima para baixo, foge rápida quando mordida, morta vira pedaços',
        '2. Minhoca: sai da parede quando a formiga cava perto; a fuga deixa terra fofa; morta no túnel',
        '3. Lagarta-amiga: espera na planta, é levada pela fazendeira, solta néctar na sala, vira pupa e borboleta',
        '4. Segmentos soltos e itens',
    ]
    cells = {k: (length(k) / CELL, max(s[0].h for s in KINDS[k]) / CELL) for k in KINDS}
    notes = [
        'Lagarta, minhoca e lagarta-amiga  ·  concept, tamanho perto do real  ·  2026-12-16',
        f"Escala como a do bicho-pau (~0,7 do real em relação à formiga, que tem 3 × 2 células). Lagarta {cells['lagarta'][0]:.0f} células, "
        f"minhoca {cells['minhoca'][0]:.0f}, lagarta-amiga {cells['amiga'][0]:.0f}. Régua = 10 células.",
        'Mesmo número de segmentos (6, 8 e 3), cada um com várias células. Só cores da paleta mestra; luz no alto, vinco escuro entre os segmentos.',
        'Lagarta verde com pintas amarelas, cabeça castanha e chifre laranja; minhoca rosada com anéis e clitelo laranja; lagarta-amiga clara, dorso rosado.',
        'Morta: o corpo perde a cor (tons de terra) e some da cauda para a cabeça; a formiga leva na boca um pedaço do tamanho de um item.',
    ]
    imgs = [to_image(p[0]) for p in panels]
    sheet_w = W * SCALE + 40
    head_h = 54 + 22 * (len(notes) - 1) + 16
    total_h = head_h + sum(i.height + 60 for i in imgs) + 20
    sheet = Image.new('RGB', (sheet_w, total_h), (16, 17, 20))
    d = ImageDraw.Draw(sheet)
    d.text((20, 14), notes[0], font=bold, fill=PAL[16])
    yy = 54
    for n in notes[1:]:
        d.text((20, yy), n, font=small, fill=PAL[15])
        yy += 22
    yy += 16
    for (c, labels), t, im in zip(panels, titles, imgs):
        d.text((20, yy), t, font=font, fill=PAL[7])
        sheet.paste(im, (20, yy + 34))
        for lab, lx, ly in labels:
            d.text((20 + lx * SCALE, yy + 34 + ly * SCALE), lab, font=small, fill=PAL[14])
        yy += im.height + 60
    sheet.save(sys.argv[4])
    print('ok', sheet.size)


if __name__ == '__main__':
    main()
