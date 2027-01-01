"""Make the bowgun item sprites. Needs Python 3 and Pillow.

python tools/bowgun_sprites.py

Doubles the light bowgun drawings from Art/Weapons and draws a plain stand-in for the heavy bowgun. Once a real
heavy bowgun exists, give it its own item class and delete the trial one.
"""
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
WEAPONS = ROOT / "Content" / "Items" / "Weapons"


def save(image, path):
    image.resize((image.width * 2, image.height * 2), Image.NEAREST).save(path)


def heavy(body, trim):
    """A boxy cannon: thick barrel, front shield plate, drum magazine and a shoulder stock."""
    dark, mid, light, shine = body
    image = Image.new("RGBA", (68, 28))
    draw = ImageDraw.Draw(image)

    def block(x0, y0, x1, y1, fill, edge=dark, top=None):
        draw.rectangle((x0, y0, x1, y1), fill=fill, outline=edge)
        if top:
            draw.line((x0 + 1, y0 + 1, x1 - 1, y0 + 1), fill=top)

    draw.polygon([(1, 9), (12, 8), (12, 16), (5, 19), (1, 19)], fill=mid, outline=dark)
    draw.line((2, 10, 11, 9), fill=light)
    block(40, 8, 62, 14, mid, top=shine)          # barrel
    block(61, 6, 66, 16, trim[0], top=trim[1])    # muzzle brake
    block(12, 6, 42, 16, mid, top=light)          # receiver
    block(18, 3, 32, 6, dark, top=light)          # sight rail
    block(15, 9, 26, 13, trim[0], top=trim[1])
    draw.polygon([(22, 16), (28, 16), (26, 23), (21, 23)], fill=trim[0], outline=dark)
    draw.ellipse((30, 13, 41, 24), fill=mid, outline=dark)
    draw.ellipse((34, 17, 37, 20), fill=trim[1], outline=dark)
    block(45, 3, 49, 24, light, top=shine)        # shield plate, seen edge on
    for y in (6, 13, 20):
        draw.point((47, y), fill=trim[1])
    return image


IRON = ("#1c1f26", "#4b515c", "#7c8592", "#b7c0ca")
BLACK = ("#101014", "#33343f", "#5b5d6d", "#9a9db0")

for suffix in ("", "_Lv6"):
    save(Image.open(ROOT / "Art" / "Weapons" / "Rathalos" / f"LightBowgun{suffix}.png").convert("RGBA"),
         WEAPONS / "Rathalos" / f"RathalosLightBowgun{suffix}.png")
save(heavy(IRON, ("#7a5a2c", "#c99a4b")), WEAPONS / "Trial" / "TrialHeavyBowgun.png")
save(heavy(BLACK, ("#8f6a1e", "#f0c04c")), WEAPONS / "Trial" / "TrialHeavyBowgun_Lv6.png")
