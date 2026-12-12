"""Ícones dos pincéis Fortificar (REQ-104, 2026-12-03), recortados das linhas da parede fortificada do atlas.

Cada ícone é um recorte de 2 x 2 células (16 x 16 texels no 8x8) da linha do material, ampliado 2x (pixel art, vizinho mais
próximo) e com contorno escuro de 2 px, como os ícones do kit de UI. A terra batida também é o ícone do botão FORTIFICAR.

Uso:
    python -I "Assets/Project/Art/UI/Source~/fortify_icons.py" Assets/Project/Art/Terrain/TerrainAtlas.png Assets/Project/Art/UI/Sprites/icons
"""
import sys
from pathlib import Path

from PIL import Image

ROW = 64            # altura de uma linha do atlas (8 células de 8 texels)
FIRST_ROW = 63      # CellTileArt.FortifyRow(Fortification.Earth) (com a pedra solta e a Escola, 2026-12-05)
NAMES = ["fortify_earth", "fortify_stone", "fortify_copper", "fortify_iron", "fortify_gold"]
PATCH = 16          # 2 x 2 células
SCALE = 2
OUTLINE = (36, 22, 18, 255)   # o marrom quase preto do contorno dos ícones do kit
BORDER = 2


def main(atlas_path: str, out_dir: str) -> None:
    atlas = Image.open(atlas_path).convert("RGBA")
    height = atlas.size[1]
    if height % ROW != 0 or height // ROW < FIRST_ROW + len(NAMES):
        raise SystemExit(f"Atlas com {height // ROW} linhas: esperava as linhas {FIRST_ROW}-{FIRST_ROW + len(NAMES) - 1}.")
    out = Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    size = PATCH * SCALE + 2 * BORDER
    for k, name in enumerate(NAMES):
        row = FIRST_ROW + k
        top = height - (row + 1) * ROW  # linhas contadas de baixo para cima
        patch = atlas.crop((0, top, PATCH, top + PATCH)).resize((PATCH * SCALE, PATCH * SCALE), Image.NEAREST)
        icon = Image.new("RGBA", (size, size), OUTLINE)
        icon.paste(patch, (BORDER, BORDER))
        # Cantos de fora transparentes, para o contorno ficar arredondado como o dos ícones do kit.
        for x, y in ((0, 0), (size - 1, 0), (0, size - 1), (size - 1, size - 1)):
            icon.putpixel((x, y), (0, 0, 0, 0))
        icon.save(out / f"{name}.png")
        print(f"{name}.png  ({size}x{size}, linha {row})")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    main(sys.argv[1], sys.argv[2])
