"""Prancha de legibilidade dos ícones da árvore de habilidades (REQ-162).

Monta cada ícone dentro do losango real do nó, no tamanho que ele tem na tela Evolução (canvas 1920x1080):
nó de 56 px do kit desenhado a 112 unidades (PixelScale 2), ícone de 32 unidades na galeria e 44 na câmara,
selo de 22 unidades encostado na borda inferior esquerda do losango (o cadeado fica no inferior direito). Cada nó aparece nos zooms
mínimo, de leitura e máximo do TreeViewport (0,3 / 0,8 / 1,25), aceso e travado, e numa versão "pixel": o ícone
reduzido para a grade de pixels do jogo (16 px na galeria, 22 na câmara, 11 no selo) e ampliado sem filtro, que é
o alvo da conversão para pixel perfect.

Uso (da raiz do projeto):
    python -I "Assets/Project/Art/UI/Source~/SkillTreeIcons/legibility_test.py" <pasta_raw> <saida.png>
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

NODES = "Assets/Project/Art/UI/Sprites/FormigueiroSkillTree/Textures/Nodes"
NODE_UNITS, GALLERY_ICON, CHAMBER_ICON, BADGE = 112, 32, 44, 22
ZOOMS = (0.3, 0.8, 1.25)
BACKGROUND = (34, 24, 18, 255)
DIM = (0.55, 0.55, 0.55, 0.85)
# Cor do fundo do selo por família (o desenho do selo vem na cor da família).
BADGE_BACK = (20, 16, 14, 255)
BADGE_RING = (232, 220, 196, 255)

# Ícone principal de exemplo para cada selo e selo de exemplo para cada ícone principal.
SAMPLE_OWNER = "class_soldier"
SAMPLE_BADGE = {"class": "badge_move_speed", "owner": "badge_damage", "room": "badge_area"}


def trim(im):
    box = im.getbbox()
    return im.crop(box) if box else im


def fit(im, size, pixel):
    """Ícone dentro de um quadrado de `size`; no modo pixel passa pela grade de meio tamanho (PixelScale 2)."""
    im = trim(im.convert("RGBA"))
    w, h = im.size
    if pixel:
        grid = max(1, size // 2)
        s = grid / max(w, h)
        small = im.resize((max(1, round(w * s)), max(1, round(h * s))), Image.BOX)
        # Alfa binário, como no sprite final.
        a = small.getchannel("A").point(lambda v: 255 if v >= 128 else 0)
        small.putalpha(a)
        im = small.resize((small.width * 2, small.height * 2), Image.NEAREST)
    else:
        s = size / max(w, h)
        im = im.resize((max(1, round(w * s)), max(1, round(h * s))), Image.LANCZOS)
    out = Image.new("RGBA", (size, size))
    out.alpha_composite(im, ((size - im.width) // 2, (size - im.height) // 2))
    return out


def dim(im):
    r, g, b, a = im.split()
    r = r.point(lambda v: int(v * DIM[0]))
    g = g.point(lambda v: int(v * DIM[1]))
    b = b.point(lambda v: int(v * DIM[2]))
    a = a.point(lambda v: int(v * DIM[3]))
    return Image.merge("RGBA", (r, g, b, a))


def node(icon, badge, chamber, locked, pixel):
    """Nó em unidades do canvas (zoom 1)."""
    state = "diamond_locked" if locked else "diamond_complete"
    base = Image.open(os.path.join(NODES, state + ".png")).convert("RGBA")
    out = base.resize((NODE_UNITS, NODE_UNITS), Image.NEAREST)
    size = CHAMBER_ICON if chamber else GALLERY_ICON
    ic = fit(icon, size, pixel)
    if locked:
        ic = dim(ic)
    c = NODE_UNITS // 2
    out.alpha_composite(ic, (c - size // 2, c - size // 2))
    if badge is not None:
        r = BADGE // 2 + 3
        # Encostado na borda inferior esquerda do losango (o losango do kit ocupa ~34 unidades do centro à ponta).
        cx, cy = c - 20, c + 24
        d = ImageDraw.Draw(out)
        d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=BADGE_BACK, outline=BADGE_RING, width=2)
        bd = fit(badge, BADGE, pixel)
        if locked:
            bd = dim(bd)
        out.alpha_composite(bd, (cx - BADGE // 2, cy - BADGE // 2))
    return out


def load(folder):
    icons = {}
    for f in sorted(os.listdir(folder)):
        if f.lower().endswith(".png"):
            icons[f[:-4]] = Image.open(os.path.join(folder, f)).convert("RGBA")
    return icons


def cell(name, icon, badge, chamber, font):
    """Uma linha: zooms acesos (suave), zooms acesos (pixel), travado no zoom de leitura (pixel)."""
    tiles = []
    for pixel in (False, True):
        for z in ZOOMS:
            n = node(icon, badge, chamber, False, pixel)
            s = max(1, round(NODE_UNITS * z))
            tiles.append(n.resize((s, s), Image.LANCZOS if not pixel else Image.NEAREST))
    n = node(icon, badge, chamber, True, True)
    s = round(NODE_UNITS * ZOOMS[1])
    tiles.append(n.resize((s, s), Image.NEAREST))
    w = sum(t.width for t in tiles) + 8 * len(tiles) + 200
    h = max(t.height for t in tiles) + 8
    row = Image.new("RGBA", (w, h), BACKGROUND)
    ImageDraw.Draw(row).text((6, h // 2 - 6), name, fill=(230, 220, 200, 255), font=font)
    x = 200
    for t in tiles:
        row.alpha_composite(t, (x, (h - t.height) // 2))
        x += t.width + 8
    return row


def main(raw, dest):
    icons = load(raw)
    font = ImageFont.load_default()
    badges = {k: v for k, v in icons.items() if k.startswith("badge_")}
    owners = {k: v for k, v in icons.items() if not k.startswith("badge_")}
    rows = []
    for name, im in owners.items():
        kind = name.split("_")[0]
        b = badges.get(SAMPLE_BADGE.get(kind, "badge_area"))
        rows.append(cell(name, im, b, kind == "room", font))
    sample = owners.get(SAMPLE_OWNER) or next(iter(owners.values()), None)
    for name, im in badges.items():
        if sample is not None:
            rows.append(cell(name, sample, im, False, font))
    if not rows:
        sys.exit("nenhum PNG em " + raw)
    head = Image.new("RGBA", (rows[0].width, 22), BACKGROUND)
    ImageDraw.Draw(head).text((200, 4), "suave: zoom 0,3 / 0,8 / 1,25    |    pixel: zoom 0,3 / 0,8 / 1,25    |    travado 0,8",
                              fill=(230, 220, 200, 255), font=font)
    rows.insert(0, head)
    sheet = Image.new("RGBA", (max(r.width for r in rows), sum(r.height for r in rows)), BACKGROUND)
    y = 0
    for r in rows:
        sheet.alpha_composite(r, (0, y))
        y += r.height
    sheet.save(dest)
    print(dest, sheet.size, len(rows) - 1, "linhas")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
