"""Conversão dos ícones brutos da árvore de habilidades (REQ-162) para pixel perfect.

Cada ícone bruto (1254 px, ImageGen) vira um sprite na grade de pixels do jogo, desenhado a PixelScale 2:
16 px na galeria (32 unidades na tela), 22 na câmara (44) e 11 no selo (22).

Processo:
1. Recorta o ícone pela caixa do alfa e centraliza num quadrado.
2. Reduz para a grade menos 1 px de contorno de cada lado. Cada pixel novo recebe a cor MAIS FREQUENTE do bloco de origem
   (não a média), para não embarrar as cores; o bloco só fica opaco se mais da metade dele for opaca.
3. Encaixa cada cor na paleta do kit (rampas escuro/médio/claro de hud_equip_icons.py mais as rampas de cor das classes).
   Quase-preto vira o marrom do contorno do kit.
4. Remove pixels soltos e desenha o contorno externo de 1 px (vizinhança de 4, que dá a quina arredondada dos ícones do kit).
5. Ícones que a redução não resolve têm o desenho à mão em HAND (um caractere por pixel, legenda em HAND_KEYS).

Uso (da raiz do projeto):
    python -I "Assets/Project/Art/UI/Source~/SkillTreeIcons/pixelize.py" <pasta_raw> <pasta_saida> [nome ...]
Sem nomes, converte todos os PNG da pasta.
"""
import os
import sys
from collections import Counter

from PIL import Image


def rgb(h):
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


OUTLINE = rgb("1f0801")
# Rampas escuro/médio/claro. As sete primeiras são as de hud_equip_icons.py; as demais cobrem as cores das classes e selos.
RAMPS = {
    "steel": ("5a5d68", "8c8e96", "c4c6cc"),
    "wood": ("7a4018", "b2682e", "dc9650"),
    "stone": ("4a4850", "77747c", "a5a2a8"),
    "copper": ("8a4a22", "c8743a", "f0b27a"),
    "gold": ("b98310", "f4b815", "fff08a"),
    "iron": ("7a2410", "b8402a", "e07050"),
    "fire": ("c8400c", "f08a1c", "ffe060"),
    "dark": ("2a0d03", "3a1a08", "5a3418"),
    "green": ("2f6b1e", "4fa83a", "9be06a"),
    "lime": ("6a9a10", "a8d820", "e8ff70"),
    "teal": ("1d5e5a", "2fa39a", "7fe0d0"),
    "blue": ("1d3f7a", "3a73c8", "8cc0f0"),
    "purple": ("4a2370", "7a45b0", "b48ae0"),
    "pink": ("8a2050", "d04880", "f39ac0"),
    "red": ("8a1c1c", "d04040", "f08080"),
    "cream": ("a08a6a", "e0cfa8", "fff6e0"),
}
PALETTE = [OUTLINE] + [rgb(c) for ramp in RAMPS.values() for c in ramp]

CONTRAST = 4.0   # peso do bônus de contraste na escolha da cor do bloco
INK = {OUTLINE} | {rgb(c) for c in RAMPS["dark"]}   # cores de traço
SIZES = {"class": 16, "owner": 16, "room": 22, "badge": 11}

# Selos desenhados à mão: a 11 px a redução automática não lê (a espada virava um palito, a seta de quatro pontas um "+").
# Cada selo é o miolo de 9 x 9; o contorno de 1 px entra depois, como nos outros ícones.
# Legenda: . transparente, o traço escuro interno, d/m/l escuro/médio/claro da rampa da família do selo (luz no alto à esquerda).
BADGE_FAMILY = {
    "cream": ["badge_new_room", "badge_new_class", "badge_new_ability"],
    "green": ["badge_area", "badge_more_rooms", "badge_capacity"],
    "gold": ["badge_move_speed", "badge_ant_speed", "badge_room_speed", "badge_load"],
    "blue": ["badge_yield", "badge_block_salvage", "badge_save", "badge_cheap_egg"],
    "red": ["badge_damage", "badge_health", "badge_defense", "badge_heal", "badge_range", "badge_mirror"],
}
HAND_KEYS = {name: ramp for ramp, names in BADGE_FAMILY.items() for name in names}
HAND = {
    "badge_new_room": [      # arco de porta com +
        ".......l.",
        "......lll",
        ".......l.",
        ".llll....",
        "lmmmmd...",
        "lmoomd...",
        "lmoomd...",
        "lmoomd...",
        "lmoomd...",
    ],
    "badge_new_class": [     # cabeça de formiga com +
        ".d..d..l.",
        "..dd..lll",
        ".llll..l.",
        "lmmmmd...",
        "lommod...",
        "lmmmmd...",
        ".mmmd....",
        ".d..d....",
        "d....d...",
    ],
    "badge_new_ability": [   # raio
        "....llll.",
        "...lmmd..",
        "..lmmd...",
        ".lmmmmmd.",
        "....lmd..",
        "...lmd...",
        "..lmd....",
        ".lmd.....",
        ".d.......",
    ],
    "badge_area": [          # seta de quatro pontas
        "....l....",
        "...lml...",
        "....m....",
        ".l..m..l.",
        "lmmmmmmmd",
        ".d..m..d.",
        "....m....",
        "...dmd...",
        "....d....",
    ],
    "badge_more_rooms": [    # duas salas com +
        "......l..",
        ".....lll.",
        "......l..",
        ".........",
        "llll.llll",
        "lmmd.lmmd",
        "lmmd.lmmd",
        "lmmd.lmmd",
        "dddd.dddd",
    ],
    "badge_capacity": [      # caixa com dois +
        ".........",
        "lllllllll",
        "lmmmmmmmd",
        "lmlmmmlmd",
        "llllmllld",
        "lmlmmmlmd",
        "lmmmmmmmd",
        "ddddddddd",
        ".........",
    ],
    "badge_move_speed": [    # bota com asa
        "...llll..",
        "l..lmmd..",
        "ll.lmmd..",
        ".llmmmd..",
        "..lmmmd..",
        "..lmmmmll",
        "..lmmmmmd",
        "..ddddddd",
        ".........",
    ],
    "badge_ant_speed": [     # cabeça de formiga com riscos de velocidade
        "....d..d.",
        ".....dd..",
        "ll..llll.",
        "...lmmmmd",
        "lll.momod",
        "...lmmmmd",
        "ll..mmmd.",
        "....d..d.",
        "...d....d",
    ],
    "badge_room_speed": [    # engrenagem
        "....l....",
        ".l.lll.d.",
        "..lmmmd..",
        ".lmooomd.",
        "llmooomdd",
        ".lmooomd.",
        "..mmmmd..",
        ".m.ddd.d.",
        "....d....",
    ],
    "badge_load": [          # caixa com seta para cima
        "....l....",
        "...lml...",
        "..lmmmd..",
        "....m....",
        ".lllmlll.",
        ".lmmmmmd.",
        ".lmmmmmd.",
        ".lmmmmmd.",
        ".ddddddd.",
    ],
    "badge_yield": [         # seta grossa para cima sobre base
        "....l....",
        "...lmm...",
        "..lmmmd..",
        ".lmmmmmd.",
        "...lmd...",
        "...lmd...",
        "...lmd...",
        ".llmmmdd.",
        ".ddddddd.",
    ],
    "badge_block_salvage": [ # blocos: degrau e um bloco solto
        "......ll.",
        "......md.",
        ".........",
        "lll......",
        "lmd......",
        "lmllll...",
        "lmmmmd...",
        "lmmmmd...",
        "dddddd...",
    ],
    "badge_save": [          # cofrinho
        ".........",
        ".l.lllll.",
        ".lmmoomm.",
        "lmmmmmoml",
        "lmmmmmmmd",
        ".mmmmmmd.",
        ".ld..ld..",
        ".........",
        ".........",
    ],
    "badge_cheap_egg": [     # ovo com seta para baixo
        ".ll......",
        "llmm.....",
        "lmmmd..l.",
        "lmmmd..m.",
        "lmmmd..m.",
        "lmmmd.lmd",
        ".mmd...d.",
        "..dd.....",
        ".........",
    ],
    "badge_damage": [        # espada
        "........l",
        ".......lm",
        "......lm.",
        ".....lm..",
        "..d.lm...",
        "...dm....",
        "..m.d....",
        ".m.......",
        "d........",
    ],
    "badge_health": [        # coração
        ".........",
        ".ll...ll.",
        "llml.lmmd",
        "lmmmmmmmd",
        "lmmmmmmmd",
        ".mmmmmmd.",
        "..mmmmd..",
        "...mmd...",
        "....d....",
    ],
    "badge_defense": [       # escudo de topo reto com faixa clara: a redução virava um coração
        "lllllllll",
        "lmmmlmmmd",
        "lmmmlmmmd",
        "lmmmlmmmd",
        "lmmmlmmmd",
        ".lmmlmmd.",
        ".lmmlmmd.",
        "..lmlmd..",
        "...lmd...",
    ],
    "badge_heal": [          # cruz
        "...lll...",
        "...lmd...",
        "...lmd...",
        "lllmmmlll",
        "lmmmmmmmd",
        "dddmmmddd",
        "...lmd...",
        "...lmd...",
        "...ddd...",
    ],
    "badge_range": [         # seta dupla horizontal
        ".........",
        ".........",
        "..l...l..",
        ".lm...ml.",
        "lmmmmmmmd",
        ".dm...md.",
        "..d...d..",
        ".........",
        ".........",
    ],
    "badge_mirror": [        # seta de retorno
        "..l......",
        ".lm......",
        "lmmmmmll.",
        ".lm...lmd",
        "..l....md",
        ".......md",
        "......lmd",
        "..lmmmmd.",
        "..ddddd..",
    ],
}


# Ícones principais redesenhados à mão: a redução perdia o rosto (soldado, rainha, cortadeira), embarrava a fundidora e a
# cuspidora e apagava os gomos da larva. Cada um tem a própria legenda de cores (hex); "." é transparente e "o" o contorno.
MAIN_HAND = {
    "class_soldier": ({"a": "2a0d03", "b": "b48ae0", "c": "7a45b0", "e": "4a2370", "f": "fff6e0"}, [
        "...o........o...",
        "....o......o....",
        ".....o....o.....",
        "....oooooooo....",
        "...obbbccccco...",
        "..obbccccccceo..",
        "..obfffccfffeo..",
        "..obcfaccafceo..",
        "..obcccccccceo..",
        "...obcceecceo...",
        ".obbo.oeeo.obbo.",
        ".obbo..oo..obbo.",
        ".obbbo....obbbo.",
        "..obbbo..obbbo..",
        "...obbo..obbo...",
        "....oo....oo....",
    ]),
    "class_queen": ({"g": "b98310", "h": "f4b815", "i": "fff08a", "r": "7a2410", "s": "b8402a", "t": "e07050",
                     "y": "ffe060"}, [
        "................",
        ".o.....oo.....o.",
        "oio...oiho...oho",
        "oiho.oihhgo.ohgo",
        "oihhoihhhhgohhgo",
        "oihhhhhhhhhhhhgo",
        "oggggggggggggggo",
        "..otssssssssro..",
        "..otsyyssyysro..",
        "..otssssssssro..",
        "...otssrrssro...",
        "...ossohhosso...",
        "....osrhhrso....",
        ".....orhhro.....",
        "......oooo......",
        "................",
    ]),
    "class_cutter": ({"a": "2fa39a", "b": "2a0d03", "c": "1d5e5a", "e": "7fe0d0"}, [
        "................",
        "..........ooo...",
        ".........oaao...",
        "........oao.....",
        "....ooooao......",
        "...oeeeaao......",
        "..oeeboaaco.....",
        ".oeeaaaaacco...o",
        ".oeaaaaacco..oeo",
        "..oaaaacccco.oeo",
        "...occcccooooeeo",
        "....oooeeeeeeeo.",
        "......oeeeeeeo..",
        ".......oooooo...",
        "................",
        "................",
    ]),
    "class_smelter": ({"d": "8a4a22", "m": "c8743a", "l": "f0b27a", "x": "d04040", "y": "f08a1c", "a": "2a0d03",
                       "w": "fff6e0"}, [
        "................",
        "........o....o..",
        ".........o..o...",
        "........oooooo..",
        ".......olmmmmmo.",
        "...o..olmmmmmmdo",
        "..oxo.oaaamaaado",
        ".oxyxoawwamawwao",
        "oxyyyxoaaamaaado",
        ".oxyxo.lmmmmmmdo",
        "..oxo..odmmmmddo",
        "...o....odmmddo.",
        ".........oddoo..",
        "..........oo....",
        "................",
        "................",
    ]),
    "class_spitter": ({"g": "2f6b1e", "h": "4fa83a", "i": "9be06a", "w": "fff6e0", "a": "2a0d03", "f": "6a9a10",
                       "e": "a8d820", "c": "e8ff70"}, [
        "........o...o...",
        ".........o.o....",
        "........ooooo...",
        ".......ohhhhho..",
        "......oihhhhhgo.",
        "......ohwahhhgo.",
        "......ohhhhhhgo.",
        "..oooooghhhhggo.",
        ".oceeeeegggggo..",
        "oceeeeeeoooooo..",
        "oeeeeeefo.......",
        "oeeeeeffo.......",
        ".offffoo........",
        "..oooo..........",
        "................",
        "................",
    ]),
    "owner_larva": ({"d": "a08a6a", "m": "e0cfa8", "l": "fff6e0", "a": "2a0d03"}, [
        "................",
        ".....oooooo.....",
        "....olllllmo....",
        "...ollmmmmmdo...",
        "...olmmmmamdo...",
        "...odddddddo....",
        "..ollmmmo.......",
        "..olmmmo........",
        "..odddddo.......",
        "..olmmmmmo......",
        "..olmmmmmmooo...",
        "...olmmmmmmmmdo.",
        "....oddddddddo..",
        ".....oooooooo...",
        "................",
        "................",
    ]),
    "room_ES": ({"g": "b98310", "h": "f4b815", "i": "fff08a", "k": "2f6b1e", "w": "fff6e0", "m": "e0cfa8",
                 "a": "2a0d03"}, [   # quadro com capelo: a redução virava uma mancha branca
        "oooooooooooooooooooooo",
        "oihhhhhhhhhhhhhhhhhhgo",
        "ohkkkkkkkkkkkkkkkkkkgo",
        "ohkkkkkkkkkkkkkkkkkkgo",
        "ohkkkkkkkkwwkkkkkkkkgo",
        "ohkkkkkkwwwwwwkkkkkkgo",
        "ohkkkkwwwwwwwwwwkkkkgo",
        "ohkkwwwwwwwwwwwwwwkkgo",
        "ohkkkkmmmwwwwmmmkhkkgo",
        "ohkkkkkkmmmmmmkkkhkkgo",
        "ohkkkkkammmmmmakkhkkgo",
        "ohkkkkkammmmmmakkhkkgo",
        "ohkkkkkaaaaaaaakkhhkgo",
        "ohkkkkkkkkkkkkkkkkkkgo",
        "oggggggggggggggggggggo",
        "oooooooooooooooooooooo",
    ]),
    "room_BE": ({"l": "fff6e0", "m": "e0cfa8", "d": "a08a6a", "n": "7a4018", "p": "b2682e", "q": "dc9650"}, [
        "..........oo..........",   # ninho trançado com três ovos: a redução embolava os gravetos
        ".....o...ollo...o.....",
        "....olo.olllmo.olo....",
        "...ollmoolllmoollmo...",
        "...olmmoollmmoolmmo...",
        "...ommdoolmmdoommdo...",
        ".oqpqqpqqpqqpqqpqqpqo.",
        "oqpppnpppnpppnpppnpppo",
        "opnpppnpppnpppnpppnpno",
        ".opppnpppnpppnpppnppo.",
        "..onppnppnppnppnppno..",
        "...onnnnnnnnnnnnnno...",
        "....oooooooooooooo....",
    ]),
}


def nearest(c):
    r, g, b = c
    best, bd = None, 1e18
    for p in PALETTE:
        # Distância ponderada pela sensibilidade do olho (verde pesa mais).
        d = 2 * (r - p[0]) ** 2 + 4 * (g - p[1]) ** 2 + 3 * (b - p[2]) ** 2
        if d < bd:
            best, bd = p, d
    return best


def square(im):
    im = im.crop(im.getbbox())
    s = max(im.size)
    out = Image.new("RGBA", (s, s))
    out.alpha_composite(im, ((s - im.width) // 2, (s - im.height) // 2))
    return out


def reduce(im, grid):
    """Cada pixel novo fica com a cor da paleta que vence no bloco de origem.

    O placar de uma cor é a área dela no bloco vezes um bônus de contraste com a cor média do bloco: assim um detalhe pequeno
    e forte (o fogo da lareira, o olho da formiga) não some para a cor de fundo, como aconteceria com a moda pura.
    """
    src = square(im)
    s = src.width
    px = src.load()
    out = Image.new("RGBA", (grid, grid))
    step = s / grid
    sub = max(1, int(step // 8))
    cache = {}
    for gy in range(grid):
        for gx in range(grid):
            x0, x1 = int(gx * step), int((gx + 1) * step)
            y0, y1 = int(gy * step), int((gy + 1) * step)
            colors, total, opaque, acc = Counter(), 0, 0, [0, 0, 0]
            for y in range(y0, y1, sub):
                for x in range(x0, x1, sub):
                    total += 1
                    r, g, b, a = px[x, y]
                    if a >= 128:
                        opaque += 1
                        key = (r >> 3, g >> 3, b >> 3)
                        if key not in cache:
                            cache[key] = nearest((r, g, b))
                        colors[cache[key]] += 1
                        acc[0] += r; acc[1] += g; acc[2] += b
            if opaque * 2 <= total:
                continue
            mean = [v / opaque for v in acc]
            def score(item):
                c, n = item
                # O contorno do bruto não ganha bônus: senão as linhas pretas internas engolem o desenho na redução.
                contrast = 0 if c in INK else sum(abs(c[i] - mean[i]) for i in range(3)) / 765
                return n * (1 + CONTRAST * contrast)
            out.putpixel((gx, gy), max(colors.items(), key=score)[0] + (255,))
    return out


def clean(im):
    """Remove pixel opaco sem vizinho opaco na vizinhança de 4."""
    w, h = im.size
    a = im.load()
    drop = []
    for y in range(h):
        for x in range(w):
            if a[x, y][3] and not any(0 <= x + dx < w and 0 <= y + dy < h and a[x + dx, y + dy][3]
                                      for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                drop.append((x, y))
    for p in drop:
        im.putpixel(p, (0, 0, 0, 0))
    return im


def outline(content, size):
    out = Image.new("RGBA", (size, size))
    off = (size - content.width) // 2
    out.alpha_composite(content, (off, off))
    a = out.load()
    ring = [(x, y) for y in range(size) for x in range(size)
            if not a[x, y][3] and any(0 <= x + dx < size and 0 <= y + dy < size and a[x + dx, y + dy][3]
                                      for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))]
    for p in ring:
        out.putpixel(p, OUTLINE + (255,))
    return out


def hand(name):
    rows = HAND[name]
    dark, mid, light = (rgb(c) for c in RAMPS[HAND_KEYS[name]])
    key = {"o": OUTLINE, "d": dark, "m": mid, "l": light}
    content = Image.new("RGBA", (len(rows[0]), len(rows)))
    for y, row in enumerate(rows):
        assert len(row) == len(rows[0]), f"{name}: linha {y} com {len(row)} caracteres"
        for x, ch in enumerate(row):
            if ch in key:
                content.putpixel((x, y), key[ch] + (255,))
    return outline(content, SIZES["badge"])


def main_hand(name):
    legend, rows = MAIN_HAND[name]
    key = {ch: rgb(h) for ch, h in legend.items()}
    key["o"] = OUTLINE
    size = SIZES[name.split("_")[0]]
    out = Image.new("RGBA", (size, size))
    assert len(rows) <= size, f"{name}: {len(rows)} linhas"
    top = (size - len(rows)) // 2   # desenho mais baixo que a grade fica centralizado
    for y, row in enumerate(rows, top):
        assert len(row) == size, f"{name}: linha {y - top} com {len(row)} caracteres"
        for x, ch in enumerate(row):
            if ch != ".":
                out.putpixel((x, y), key[ch] + (255,))
    return out


def convert(path, name):
    if name in HAND:
        return hand(name)
    if name in MAIN_HAND:
        return main_hand(name)
    size = SIZES[name.split("_")[0]]
    content = clean(reduce(Image.open(path).convert("RGBA"), size - 2))
    return outline(content, size)


def main(raw, dest, names):
    os.makedirs(dest, exist_ok=True)
    files = names or [f[:-4] for f in sorted(os.listdir(raw)) if f.lower().endswith(".png")]
    for name in files:
        im = convert(os.path.join(raw, name + ".png"), name)
        im.save(os.path.join(dest, name + ".png"))
        print(f"{name}.png  {im.width}x{im.height}  {len(im.getcolors(256) or [])} cores" + ("  (à mão)" if name in HAND or name in MAIN_HAND else ""))


if __name__ == "__main__":
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2], sys.argv[3:])
