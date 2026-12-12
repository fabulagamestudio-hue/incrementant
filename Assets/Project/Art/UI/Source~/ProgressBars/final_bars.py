"""python -B final_bars.py (Pillow). Coordenadas de desenho a partir do topo esquerdo."""
import json
from PIL import Image, ImageDraw, ImageColor
from proposal import ROOT, P, N, ink, paper, bark, muted, atlas, zoom, label, sprite, sliced, center, box

OUT = ROOT / "final"
assets = {}
spec = {}
zero = (0, 0, 0, 0)


def add(name, image, border=zero, pivot=(.5, .5)):
    assets[name] = image
    spec[name + ".png"] = dict(border=border, pivot=pivot)


def rail(name, width, height, dx, dy, colors):
    track = Image.new("RGBA", (width, height))
    d = ImageDraw.Draw(track)
    wood = P["wood"]
    if name == "world":
        box(d, 0, 1, width-1, 14, ink, 3)
        box(d, 1, 2, width-2, 13, wood[0], 2)
        box(d, 1, 2, width-2, 11, wood[1], 2)
        d.line((3, 2, width-4, 2), wood[2])
        for x in (4, width-7):
            d.line((x, 13, x+2, 13), wood[1])
            d.point((x+2, 2), wood[0])
        box(d, 2, 3, width-3, 12, ink, 1)
        border = (7, 5, 7, 5)
    else:
        box(d, 0, 0, width-1, height-1, ink)
        border = (1, 1, 1, 1)
    w, h = width-2*dx, height-2*dy
    d.rectangle((dx, dy, dx+w-1, dy+h-1), "#59351f")
    d.line((dx, dy, dx+w-1, dy), P["dark"][1])
    add(name+"_track", track, border)
    for key, ramp in colors.items():
        lo, mid, hi = P[ramp]
        fill = Image.new("RGBA", (w, h), mid)
        f = ImageDraw.Draw(fill)
        f.line((0, 0, w-1, 0), hi)
        f.rectangle((0, h-(2 if h == 8 else 1), w-1, h-1), lo)
        # Só a ponta ocupa uma coluna fixa. Com 1 px ela ainda cabe inteira.
        f.line((w-1, 0, w-1, h-2), hi)
        if h == 8:
            f.point((w-1, 0), (0, 0, 0, 0))
            f.point((w-1, h-1), (0, 0, 0, 0))
            f.point((w-1, h-2), lo)
        add(name+"_fill_"+key, fill, (0, 1, 1, 1), (0, .5))


def motif(rows, colors, size):
    im = Image.new("RGBA", size)
    for y, row in enumerate(rows):
        for x, key in enumerate(row):
            if key != ".":
                im.putpixel((x, y), ImageColor.getcolor(colors[key], "RGBA"))
    return im


def ornaments():
    add("world_sprout", motif(("...ooo", ".ooglo", "oglloo", "olgoo.", "ogo...", "oo...."),
        dict(o=ink, g=P["green"][0], l=P["lime"][1]), (6, 6)), pivot=(0, 1))
    frame = Image.new("RGBA", (16, 16))
    d = ImageDraw.Draw(frame)
    for y, pad in enumerate((7, 6, 6, 5, 4, 3, 2, 2, 1, 1, 1, 1, 2, 2, 3, 5)):
        d.line((pad, y, 15-pad, y), ink)
        if 1 <= y <= 14:
            d.line((pad+1, y, 14-pad, y), P["wood"][0 if y >= 12 else 1])
            d.point((pad+1, y), P["wood"][2])
    for suffix, ramp in (("", "teal"), ("_gray", "steel")):
        fill = Image.new("RGBA", (16, 16))
        f = ImageDraw.Draw(fill)
        lo, mid, hi = P[ramp]
        for y, x in enumerate((7, 7, 6, 5, 5, 4, 4, 4, 4, 5, 6), 3):
            d.line((x-1, y, 16-x, y), ink)
            d.line((x, y, 15-x, y), "#59351f")
            f.line((x, y, 15-x, y), mid)
            f.point((15-x, y), lo)
            f.point((x, y), hi)
        f.line((6, 13, 9, 13), hi)
        f.line((6, 8, 6, 9), P["cream"][2])
        f.point((7, 7), hi)
        add("world_drop_fill"+suffix, fill)
    add("world_drop_frame", frame)


def stretch(name, width):
    # Altura nativa: as três faixas horizontais têm a mesma transformação em X.
    src = assets[name]
    l, _, r, _ = spec[name+".png"]["border"]
    assert width >= l+r
    out = Image.new("RGBA", (width, src.height))
    for a, b, u, v in ((0, l, 0, l), (l, src.width-r, l, width-r),
                       (src.width-r, src.width, width-r, width)):
        if v > u:
            out.paste(src.crop((a, 0, b, src.height)).resize((v-u, src.height), N), (u, 0))
    return out


def meter(kind, width, color, pct):
    im = stretch(kind+"_track", width)
    key = kind+"_fill_"+color
    dx = (assets[kind+"_track"].width-assets[key].width)//2
    dy = (im.height-assets[key].height)//2
    n = round((width-2*dx)*pct/100)
    if n:
        im.alpha_composite(stretch(key, n), (dx, dy))
    if kind == "world" and width >= 48:
        im.alpha_composite(assets["world_sprout"])
    return im


def drop(pct, locked):
    im = assets["world_drop_frame"].copy()
    fill = assets["world_drop_fill"+("_gray" if locked else "")]
    top = 14-round(11*pct/100)
    im.alpha_composite(fill.crop((0, top, 16, 14)), (0, top))
    return im


def button(pct, color):
    im = sliced(sprite("buttons/button_normal"), 184, 21, 7)
    center(im, 13, 10, sprite("icons/egg").resize((14, 14), N))
    label(im, 25, 6, "ESCOLA" if color == "gold" else "BERÇÁRIO", 7, ink, True)
    im.alpha_composite(meter("hud", 153, color, pct), (25, 12))
    return im


def sheet():
    board = Image.new("RGBA", (2440, 1880), paper)
    d = ImageDraw.Draw(board)
    d.rectangle((0, 0, 2439, 91), ink)
    label(board, 42, 44, "INCREMENTANT    /    Trilho de madeira", 42, paper, True)
    label(board, 2396, 44, "REQ-200     •     1×   +   6×", 26, P["wood"][2], True, "rm")
    ground = Image.new("RGBA", (72, 24), bark)
    for x in (0, 64):
        ground.alpha_composite(atlas.crop((0, 60*64+16, 64, 60*64+40)), (x, 0))
    for j, (title, pct) in enumerate(zip(("0%", "10%", "50%", "100%", "Bloqueado"), (0, 10, 50, 100, 100))):
        x = 190+j*448
        label(board, x+216, 127, title, 29, bark, True, "mm")
        locked = j == 4
        rows = [("Produção", 16, "gold"), ("Cria", 48, "magenta"), ("Oficina", 64, "gold"),
                ("Água", 48, "teal"), ("Orvalho", 16, None), ("HP", 14, None)]
        for i, (title, w, color) in enumerate(rows):
            y = 156+i*188
            if j == 0:
                label(board, 32, y+74, title, 25, ink, True)
                label(board, 32, y+107, f"{w} px", 20, muted)
            if title == "HP":
                if locked:
                    label(board, x+216, y+90, "HP sem bloqueio", 23, muted, False, "mm")
                    continue
                obj = meter("world_hp", w, "green" if pct > 50 else "yellow" if pct == 50 else "red", pct)
            elif title == "Orvalho":
                obj = drop(pct, locked)
            else:
                obj = meter("world", w, "gray" if locked else color, pct)
            tile = ground.copy()
            center(tile, 36, 12, obj)
            center(board, x+216, y+12, tile)
            board.alpha_composite(zoom(tile, 6), (x, y+30))
    d.rectangle((0, 1290, 2439, 1879), bark)
    label(board, 42, 1324, "HUD    /    Área livre     •     153 × 6 px     •     306 × 12 px no botão", 28, paper, True)
    for i, pct in enumerate((0, 10, 18, 50, 100, 100)):
        x, y = 54+(i%2)*1220, 1366+(i//2)*170
        color = "gold" if i == 5 else "amber" if pct < 20 else "green"
        caption = "Escola" if i == 5 else f"{pct}%"
        label(board, x, y+11, caption, 20, paper, True)
        obj = button(pct, color)
        board.alpha_composite(obj, (x+110, y))
        board.alpha_composite(zoom(obj, 6), (x, y+26))
    return board


if __name__ == "__main__":
    OUT.mkdir(exist_ok=True)
    rail("world", 16, 16, 3, 4, dict(gold="gold", magenta="pink", teal="teal", gray="steel"))
    rail("world_hp", 14, 5, 1, 1, dict(green="green", yellow="gold", red="red"))
    rail("hud", 16, 6, 1, 1, dict(green="green", amber="fire", gold="gold"))
    ornaments()
    for name, im in assets.items():
        assert not any(im.getchannel("A").histogram()[1:255])
        im.save(OUT / (name+".png"))
    (OUT/"borders.json").write_text(json.dumps(spec, indent=2)+"\n", encoding="utf-8")
    sheet().save(OUT/"validation.png")
