"""Draw the placeholder sprites and sound for the buff items and hunting horns. Needs Python 3 and Pillow.

python tools/support_sprites.py

Overwrites the PNGs in Content/Items/Support and Content/Buffs. Once a sprite is redrawn by hand,
take it out of ITEMS so this does not replace it.
"""
import math
import struct
import wave
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
ITEM_DIR = ROOT / "Content" / "Items" / "Support"
BUFF_DIR = ROOT / "Content" / "Buffs"
SOUND = ROOT / "Assets" / "Sounds" / "Horn.wav"

# Each ramp runs from outline to highlight.
RED = ["3a0d16", "7d1a22", "b92d2c", "e25a3f", "ffb08a"]
CRIMSON = ["2c0718", "6b0f2c", "b0173a", "f03a4a", "ffc0a8"]
AMBER = ["3b1d0c", "7d4315", "b96d1f", "e6a337", "ffe08a"]
GOLD = ["3a2508", "86560f", "cf951f", "f8cf4a", "fff6b8"]
BONE = ["33261f", "75604a", "ab9370", "d8c59a", "f6ecca"]
GREEN = ["0f2a1b", "1f5a33", "35904a", "6cc765", "c4f29a"]
VIOLET = ["21143a", "47307a", "7150b4", "a68ae0", "e0d2ff"]
STEEL = ["1d2430", "465263", "72849a", "a9bacb", "e6f0f6"]
CORK = ["33200f", "6d4826", "a0733f", "c89a5c", "e7c68c"]
GLASS = ["26323f", "5d7c8c", "8fb4bf", "c6e2e4", "f4ffff"]


def rgba(code):
    return tuple(int(code[i:i + 2], 16) for i in (0, 2, 4)) + (255,)


class Canvas:
    """A small grid at normal size. Saving doubles it to match Terraria's 2x2 pixels."""

    def __init__(self, width, height):
        self.image = Image.new("RGBA", (width, height))

    def dot(self, x, y, ramp, shade):
        if 0 <= x < self.image.width and 0 <= y < self.image.height:
            self.image.putpixel((x, y), rgba(ramp[max(0, min(4, shade))]))

    def ball(self, cx, cy, r, ramp):
        """An outlined sphere lit from the top left."""
        for y in range(self.image.height):
            for x in range(self.image.width):
                dx, dy = x - cx, y - cy
                far = math.hypot(dx, dy)
                if far > r:
                    continue
                light = (-dx - dy) / (r * 1.42)
                self.dot(x, y, ramp, 0 if far > r - 0.9 else 4 if light > 0.5 else 3 if light > 0.1 else
                         2 if light > -0.35 else 1)


def berry(ramp):
    c = Canvas(13, 14)
    c.ball(4, 8, 3.6, ramp)
    c.ball(9, 7.5, 3.5, ramp)
    c.ball(6.5, 10, 3.6, ramp)
    for x, y, shade in [(6, 4, 0), (6, 3, 1), (7, 2, 1), (7, 1, 0), (8, 2, 2), (9, 1, 3), (10, 1, 3), (11, 1, 2),
                        (9, 2, 2), (10, 2, 2), (11, 2, 1), (9, 3, 1), (10, 3, 1),
                        (5, 2, 2), (4, 1, 3), (3, 1, 3), (4, 2, 2), (3, 2, 1), (5, 3, 1)]:
        c.dot(x, y, GREEN, shade)
    return c


def bottle(widths, ramp, fill, collar=None, mark=None):
    """A flask from a list of half widths, top to bottom. Liquid starts at row `fill` of the glass."""
    half = max(widths)
    c = Canvas(half * 2 + 1, len(widths) + 3)
    for y, row in enumerate(["c0c0c0c0c0", "c1c3c2c2c1", "c1c3c2c1c0"]):
        for i in range(5):
            c.dot(half - 2 + i, y, CORK, int(row[i * 2 + 1]))
    for row, width in enumerate(widths):
        y = row + 3
        wider = widths[row + 1] if row + 1 < len(widths) else 0
        above = widths[row - 1] if row else width
        for x in range(half - width, half + width + 1):
            off = x - half
            edge = abs(off) == width or row == len(widths) - 1 or abs(off) > max(above, 0) or abs(off) > wider and wider
            if edge:
                c.dot(x, y, ramp if row >= fill else GLASS, 0)
            elif row < fill:
                c.dot(x, y, GLASS, 4 if off == 1 - width else 2)
            elif row == fill:
                c.dot(x, y, ramp, 4)
            else:
                side = off / max(width - 1, 1)
                c.dot(x, y, ramp, 4 if off == 1 - width and row < len(widths) - 3 else
                      3 if side < -0.2 else 2 if side < 0.55 else 1)
    if collar:
        for off in range(-3, 4):
            c.dot(half + off, 4, collar, 0 if abs(off) == 3 else 4 if off == -1 else 3)
            c.dot(half + off, 5, collar, 0 if abs(off) == 3 else 1)
    for dx, dy, shade in mark or []:
        c.dot(half + dx, dy, GOLD, shade)
    return c


def horn(ramp, trim, bands, spikes=(), studs=()):
    """A curved horn: mouthpiece bottom left, bell top right. The player blows the bottom left corner."""
    size = 23
    c = Canvas(size, size)
    path = []
    for i in range(121):
        t = i / 120
        # A quarter bend that sags below the straight line from mouth to bell.
        x = (1 - t) ** 2 * 1.5 + 2 * t * (1 - t) * 14 + t * t * 16.5
        y = (1 - t) ** 2 * 20.5 + 2 * t * (1 - t) * 20.5 + t * t * 5
        path.append((t, x, y, 1.1 + 3.9 * t ** 1.25))
    for y in range(size):
        for x in range(size):
            best = min(path, key=lambda p: math.hypot(x - p[1], y - p[2]) - p[3])
            t, px, py, r = best
            far = math.hypot(x - px, y - py)
            if far > r + 0.35 or t >= 0.995 and y < 5:
                continue
            light = ((px - x) + (py - y)) / (r * 1.42)
            band = any(a <= t <= b for a, b in bands) or t < 0.07
            shade = 4 if light > 0.45 else 3 if light > 0.05 else 2 if light > -0.45 else 1
            c.dot(x, y, trim if band else ramp, 0 if far > r - 0.65 else shade)
    # The open bell, seen slightly from above.
    for y in range(1, 9):
        for x in range(size):
            far = math.hypot((x - 16.5) / 5.6, (y - 4.5) / 2.9)
            if far <= 1:
                c.dot(x, y, trim if far > 0.62 else ramp, 0 if far > 0.9 else (3 if x < 17 else 2) if far > 0.62 else
                      1 if y > 5 else 0)
    for x, y in spikes:
        for dx, dy, shade in [(0, -1, 0), (1, -1, 0), (2, 0, 0), (0, 1, 0), (1, 1, 0), (0, 0, 3), (1, 0, 4)]:
            c.dot(x + dx, y + dy, BONE, shade)
    for x, y in studs:
        c.dot(x, y, trim, 4)
        c.dot(x + 1, y + 1, trim, 0)
    return c


ROUND = [1, 1, 2, 4, 5, 5, 5, 5, 5, 4, 3]
TALL = [1, 1, 3, 4, 4, 4, 4, 4, 4, 4, 4]
BIG_ROUND = [2, 2, 2, 4, 5, 6, 6, 6, 6, 6, 6, 5, 4]
BIG_TALL = [2, 2, 3, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5]
FLAME = [(0, 9, 3), (0, 10, 3), (-1, 11, 3), (0, 11, 4), (1, 11, 2), (-1, 12, 3), (0, 12, 4), (1, 12, 2), (0, 13, 2)]
SHIELD = [(-2, 9, 2), (-1, 9, 3), (0, 9, 4), (1, 9, 3), (2, 9, 2), (-2, 10, 2), (-1, 10, 3), (0, 10, 4), (1, 10, 3),
          (2, 10, 1), (-1, 11, 3), (0, 11, 4), (1, 11, 1), (0, 12, 2)]

ITEMS = {
    "MightBerry": berry(RED),
    "DemonDrug": bottle(ROUND, RED, 4),
    "MegaDemonDrug": bottle(BIG_ROUND, CRIMSON, 3, GOLD, FLAME),
    "AdamantBerry": berry(AMBER),
    "ArmorJuice": bottle(TALL, AMBER, 4),
    "MegaArmorskinPotion": bottle(BIG_TALL, STEEL, 3, GOLD, SHIELD),
    "FieldHorn": horn(BONE, CORK, [(0.45, 0.53)]),
    "HealthHorn": horn(GREEN, BONE, [(0.35, 0.42), (0.62, 0.69)]),
    "AntidoteHorn": horn(VIOLET, STEEL, [(0.45, 0.55)], studs=[(13, 13), (15, 10)]),
    "DemonHorn": horn(RED, GOLD, [(0.5, 0.57)], spikes=[(19, 11), (17, 16)]),
    "ArmorHorn": horn(AMBER, STEEL, [(0.25, 0.36), (0.5, 0.62), (0.76, 0.84)]),
}

# The cooldown after the Health Horn has no item of its own.
BUFFS = {"MightBerry": RED, "DemonDrug": RED, "MegaDemonDrug": CRIMSON, "AdamantBerry": AMBER, "ArmorJuice": AMBER,
         "MegaArmorskinPotion": STEEL, "FieldHorn": BONE, "DemonHorn": RED, "ArmorHorn": AMBER, "HornFatigue": STEEL}


def icon(name, ramp):
    """A 16x16 tile with the middle of the item's sprite on it."""
    tile = Image.new("RGBA", (16, 16))
    for y in range(16):
        for x in range(16):
            edge = min(x, y, 15 - x, 15 - y)
            if edge == 0 and (x in (0, 15)) and (y in (0, 15)):
                continue
            tile.putpixel((x, y), rgba(ramp[0] if edge == 0 else ramp[3] if edge == 1 and (x == 1 or y == 1) else
                                       ramp[1] if edge == 1 else GLASS[0]))
    art = ITEMS.get(name, ITEMS["HealthHorn"]).image
    art = art.crop(art.getbbox())
    if max(art.size) > 14:
        scale = 13 / max(art.size)
        art = art.resize((round(art.width * scale), round(art.height * scale)), Image.NEAREST)
    if name == "HornFatigue":
        gray = art.convert("LA").convert("RGBA")
        art = gray
    tile.alpha_composite(art, ((16 - art.width) // 2, (16 - art.height) // 2))
    if name == "HornFatigue":
        for i in range(3, 13):
            tile.putpixel((i, i), rgba(RED[3]))
            tile.putpixel((i, i - 1), rgba(RED[2]))
    return tile


def save(image, path):
    path.parent.mkdir(parents=True, exist_ok=True)
    image.resize((image.width * 2, image.height * 2), Image.NEAREST).save(path)


def horn_sound():
    """One long, slightly rough horn note. The items change its pitch."""
    rate, seconds, base = 22050, 1.5, 146.8
    samples, phase = [], 0.0
    for i in range(int(rate * seconds)):
        t = i / rate
        phase += 2 * math.pi * base * (0.94 + 0.06 * min(t / 0.12, 1) + 0.004 * math.sin(2 * math.pi * 5 * t)) / rate
        swell = min(t / 0.1, 1) * min((seconds - t) / 0.5, 1)
        bright = 0.55 + 0.35 * min(t / 0.3, 1)
        samples.append(swell * sum(bright ** n * math.sin(n * phase) / n ** 0.5 for n in range(1, 12)))
    peak = max(map(abs, samples))
    SOUND.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(SOUND), "wb") as out:
        out.setparams((1, 2, rate, 0, "NONE", ""))
        out.writeframes(b"".join(struct.pack("<h", int(s / peak * 22000)) for s in samples))


if __name__ == "__main__":
    for item, canvas in ITEMS.items():
        save(canvas.image, ITEM_DIR / f"{item}.png")
    for buff, colors in BUFFS.items():
        save(icon(buff, colors), BUFF_DIR / f"{buff}Buff.png")
    horn_sound()
