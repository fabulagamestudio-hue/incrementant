"""Gera o fundo desfocado da tela Evolução a partir do fundo de terra do kit.

Pedido do desenvolvedor em 2026-10-26: o fundo menos nítido, para não se misturar com os nós e as linhas da árvore radial.
Desfoque gaussiano e um escurecimento leve; o original fica intacto (outras telas podem usá-lo).

Uso: python blur_background.py   (na pasta Source~; grava ../skill_tree_earth_1920x1080_blur.png)
"""
from pathlib import Path

from PIL import Image, ImageEnhance, ImageFilter

BLUR_RADIUS = 7      # px na resolução do arquivo (1920x1080)
BRIGHTNESS = 0.78    # 1 = igual ao original
CONTRAST = 0.8

here = Path(__file__).resolve().parent
source = here.parent / "skill_tree_earth_1920x1080.png"
target = here.parent / "skill_tree_earth_1920x1080_blur.png"

image = Image.open(source).convert("RGBA")
image = image.filter(ImageFilter.GaussianBlur(BLUR_RADIUS))
image = ImageEnhance.Brightness(image).enhance(BRIGHTNESS)
image = ImageEnhance.Contrast(image).enhance(CONTRAST)
image.save(target)
print(f"{target.name}: {image.size[0]}x{image.size[1]}")
