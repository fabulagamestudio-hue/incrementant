"""Ícone do chicote (pincel Chicote, abaixo do Dedo no submenu FERRAMENTAS), 24x28, no estilo de icons/eye.png:
silhueta lisa na tinta da HUD, desenhada em blocos de 2x2 px. Cabo grosso embaixo à esquerda e a tira curvando para cima.
Uso: python -I whip_icon.py   (grava Art/UI/Sprites/icons/whip.png)
"""
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.dirname(HERE) + "/Sprites/icons/whip.png"
INK = (43, 16, 6, 255)
ROWS = [
    "............",
    "......###...",
    ".....#...#..",
    "..........#.",
    "..........#.",
    ".........#..",
    "........#...",
    ".......#....",
    "......#.....",
    "....##......",
    "...###......",
    "..###.......",
    ".###........",
    ".##.........",
]

def main():
    im = Image.new("RGBA", (24, 28), (0, 0, 0, 0))
    for y, row in enumerate(ROWS):
        for x, c in enumerate(row):
            if c == "#":
                for dy in (0, 1):
                    for dx in (0, 1):
                        im.putpixel((x * 2 + dx, y * 2 + dy), INK)
    im.save(OUT)

if __name__ == "__main__":
    main()
