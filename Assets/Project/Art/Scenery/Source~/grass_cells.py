"""Recria Grass a partir dos originais de 8 PPU e tira o contorno pintado de Tufts. Requer Pillow, NumPy e SciPy."""
from pathlib import Path
from collections import Counter

import numpy as np
from PIL import Image
from scipy.ndimage import label

# Contorno pintado nos originais. O shader SceneryCells já desenha a linha fina na silhueta, como no terreno, então uma
# célula inteira dessa cor viraria um contorno grosso ao lado do fino.
OUTLINE = (15, 33, 5)
# Divisão entre folhas: um tom médio da paleta, contínuo, para ler como dobra e não como contorno.
FOLD = (50, 85, 14, 255)


def convert(path):
    return Image.fromarray(strip_outline(convert_cells(path)))


def convert_cells(path):
    """Reduz o original de 8 PPU a uma célula por pixel, ainda com o contorno pintado."""
    src = np.asarray(Image.open(path).convert("RGBA"))
    h, w = src.shape[:2]
    blocks = src.reshape(h // 8, 8, w // 8, 8, 4).transpose(0, 2, 1, 3, 4)
    mask = (blocks[..., 3] == 255).sum(axis=(2, 3)) > 32
    groups, _ = label(mask, np.ones((3, 3)))
    sizes = np.bincount(groups.ravel())
    cells = np.zeros((*mask.shape, 4), dtype=np.uint8)
    for y, x in zip(*np.where(mask)):
        if sizes[groups[y, x]] == 1:
            continue
        colors = Counter(tuple(c) for c in blocks[y, x].reshape(-1, 4)
                         if c[3] and tuple(c[:3]) != (27, 24, 21))
        if colors:
            cells[y, x] = colors.most_common(1)[0][0]

    # Troca uma cor isolada só quando a vizinhança concorda na substituição.
    result = cells.copy()
    for y, x in zip(*np.where(cells[..., 3])):
        area = cells[max(0, y-1):y+2, max(0, x-1):x+2]
        tones = Counter(tuple(c) for c in area.reshape(-1, 4) if c[3])
        color, votes = tones.most_common(1)[0]
        if votes >= 4 and tones[tuple(cells[y, x])] == 1:
            result[y, x] = color
    return result


def strip_outline(cells):
    """Troca as células de contorno: na silhueta, pela cor mais comum da vizinhança; entre folhas, por FOLD."""
    cells = cells.copy()
    h, w = cells.shape[:2]
    opaque = cells[..., 3] > 0
    padded = np.pad(opaque, 1)
    # Interna só longe do vazio, inclusive na diagonal: a ponta da folha fica com a cor dela.
    inner = np.ones_like(opaque)
    for dy in range(3):
        for dx in range(3):
            inner &= padded[dy:dy + h, dx:dx + w]
    todo = set(zip(*np.where(opaque & np.all(cells[..., :3] == OUTLINE, axis=-1))))
    for y, x in [c for c in todo if inner[c]]:
        cells[y, x] = FOLD
    todo = {c for c in todo if not inner[c]}
    while todo:
        found = {}
        for y, x in todo:
            around = [tuple(int(v) for v in cells[j, i]) for j in range(max(0, y-1), min(h, y+2))
                      for i in range(max(0, x-1), min(w, x+2)) if (j, i) not in todo and cells[j, i, 3]]
            if around:
                found[(y, x)] = Counter(around).most_common(1)[0][0]
        if not found:
            break
        for (y, x), color in found.items():
            cells[y, x] = color
        todo -= set(found)
    return cells


if __name__ == "__main__":
    root = Path(__file__).resolve().parent
    for source in sorted((root / "Grass8PPU").glob("Grass_*.png")):
        convert(source).save(root.parent / "Grass" / source.name)
    # Os tufos também são grama colhível (PlantSprites) e já estão em uma célula por pixel: só perdem o contorno.
    for tuft in sorted((root / "Tufts6PPU").glob("Tuft_*.png")):
        cells = np.asarray(Image.open(tuft).convert("RGBA"))
        Image.fromarray(strip_outline(cells)).save(root.parent / "Tufts" / tuft.name)
