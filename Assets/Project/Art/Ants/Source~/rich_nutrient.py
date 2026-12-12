"""Gera Item_RichNutrient.png (8 x 8): o nutriente melhor da cozinha (REQ-118).

Maior e mais quente que o comum (Item_Nutrient: 12, 13, 28), com miolo claro (16) e borda tostada (34). O brilho
pulsante não está no PNG: é a emissão do shader do terreno (chão) e a cor do AntSwarmView (boca).

Uso: python -I rich_nutrient.py <MasterPalette.hex> <saída.png>
"""
import sys

from PIL import Image

# Índices da paleta mestra; None = transparente. Linha 0 em cima.
_ = None
ART = [
    [_, _, _, 0, 0, _, _, _],
    [_, _, 0, 16, 28, 0, _, _],
    [_, 0, 16, 28, 13, 13, 0, _],
    [0, 28, 28, 13, 13, 12, 34, 0],
    [0, 13, 13, 13, 12, 12, 34, 0],
    [_, 0, 12, 12, 34, 34, 0, _],
    [_, _, 0, 0, 0, 0, _, _],
    [_, _, _, _, _, _, _, _],
]


def main(palette_path, out_path):
    with open(palette_path, encoding="utf-8") as f:
        colors = [line.strip() for line in f if line.strip()]
    image = Image.new("RGBA", (8, 8), (0, 0, 0, 0))
    for y, row in enumerate(ART):
        for x, index in enumerate(row):
            if index is not None:
                c = colors[index]
                image.putpixel((x, y), (int(c[0:2], 16), int(c[2:4], 16), int(c[4:6], 16), 255))
    image.save(out_path)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
