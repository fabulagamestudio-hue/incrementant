"""Ícone dos nutrientes (icons/nutrient), 40x40, no estilo de hud_equip_icons.py: a bolinha amarela do nutriente pronto,
ampliada de Art/Ants/Item_Nutrient.png (mesma paleta: brilho e2ea7a, corpo f4b815, sombra d6872f).

Uso: python -I "Assets/Project/Art/UI/Source~/nutrient_icon.py"   (grava Art/UI/Sprites/icons/nutrient.png)
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hud_equip_icons import Icon, OUT, blob, rgb

NUTRIENT = (rgb("d6872f"), rgb("f4b815"), rgb("e2ea7a"))

def nutrient():
    i = Icon()
    i.shape(blob(20, 21, 14.5, 32), NUTRIENT, 3)
    i.shape(blob(15, 15, 3.2, 12), (rgb("fff6c8"),) * 3, 0)   # reflexo
    return i

nutrient().done().save(OUT + "nutrient.png")
