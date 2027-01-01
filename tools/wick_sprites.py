"""Draws the Wick companion sheets: python3 tools/wick_sprites.py

Wick is an original lantern cat in a ranger's hat and coat, with a bedroll on his back. Every pose is built from the parts below on a 32x26 grid,
then doubled to Terraria's 2x2 pixels. Frames run top to bottom in the order of ANIMATIONS,
which must match the ranges in Content/Projectiles/Pets/Wick.cs.
"""
import math
import pathlib
from PIL import Image

W, H, FLOOR = 32, 26, 24          # FLOOR is the lowest row of the feet
ROOT = pathlib.Path(__file__).resolve().parent.parent
PAL = {
    "k": (43, 24, 34), "r": (230, 156, 78), "R": (166, 92, 50), "l": (250, 194, 116),
    "c": (250, 226, 188), "C": (214, 174, 138), "p": (232, 128, 118), "n": (122, 48, 52),
    "e": (255, 214, 72), "E": (46, 24, 40), "w": (255, 250, 232),
    "t": (38, 156, 150), "T": (22, 102, 112), "u": (92, 212, 190),
    "b": (122, 82, 50), "B": (82, 52, 40), "m": (112, 104, 122), "M": (70, 62, 84),
    "g": (116, 146, 74), "G": (74, 102, 62), "h": (152, 180, 94), "f": (240, 104, 92), "F": (186, 62, 72),
    "y": (255, 196, 72), "Y": (255, 244, 176), "o": (244, 128, 44),
}
GLOWING = "yYo"

EARS = ["rR.....rR.",
        "rpr...rpr."]
EARS_BACK = ["..........",
             "rrR..rrR.."]
FACE = {
    "open":  ["lrRrRrRrrl", "rrrrRrrrrr", "RrrrEwrrEw", "rrrrEerrEe", "RrrrrccncR", ".rrrcCcCc."],
    "blink": ["lrRrRrRrrl", "rrrrRrrrrr", "Rrrrrrrrrr", "rrrrEErrEE", "RrrrrccncR", ".rrrcCcCc."],
    "happy": ["lrRrRrRrrl", "rrrrRrrrrr", "RrrrErrrEr", "rrrErErErE", "RrrrrcpncR", ".rrrcnnnc."],
    "sleep": ["lrRrRrRrrl", "rrrrRrrrrr", "Rrrrrrrrrr", "rrrEErrEEr", "RrrrrccncR", ".rrrcCcCc."],
}


class Frame:
    def __init__(self):
        self.px = {}

    def stamp(self, rows, x, y, outline=True):
        part = {(x + i, y + j): c for j, row in enumerate(rows) for i, c in enumerate(row) if c != "."}
        self.put(part, outline)

    def put(self, part, outline=True):
        if outline:
            for (x, y) in part:
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    if (x + dx, y + dy) not in part:
                        self.px[x + dx, y + dy] = "k"
        self.px.update(part)

    def images(self):
        base, glow = (Image.new("RGBA", (W, H)) for _ in range(2))
        for (x, y), c in self.px.items():
            if not (0 <= x < W and 0 <= y < H):
                raise ValueError(f"pixel {x},{y} falls outside the frame")
            base.putpixel((x, y), PAL[c] + (255,))
            if c in GLOWING:
                glow.putpixel((x, y), PAL[c] + (255,))
        return [im.resize((W * 2, H * 2), Image.NEAREST) for im in (base, glow)]


def lantern(f, x, y, flicker=0):
    """x, y is the ring the lantern hangs from."""
    f.stamp([".M.", "mmm", "yYy" if flicker % 2 else "yYo", "oYy" if flicker % 2 else "yYy", "MmM"], x - 1, y)


def tail(f, x, y, bend, lift, flicker, carry=True):
    """A striped tail that curls up behind the back, with the lantern on its tip."""
    part, tip = {}, None
    for i in range(15):
        s = i / 14
        px = x - 8 * math.sin(s * 1.8) + bend * s * s
        py = y + 1.5 * math.sin(s * 3.1) - lift * s ** 1.6
        q = (round(px), round(py))
        c = "R" if i in (5, 6, 10, 11) else "c" if i > 12 else "r"
        part[q] = c
        part.setdefault((q[0], q[1] + 1), "R" if c == "R" else "C" if c == "c" else "r")
        tip = q
    f.put(part)
    if carry:
        lantern(f, tip[0] - 1, tip[1] + 1, flicker)


def scarf(f, x, y, sway, stream=0):
    """Knot on the chest and a tail of cloth behind. stream raises the cloth in the wind."""
    part = {}
    for i in range(5):
        wave = round(math.sin(i * 1.1 + sway) * (.8 if i > 1 else 0))
        yy = y + 1 + round(i * (1 - stream) * .7) + wave
        part[x - i, yy] = "t"
        part[x - i, yy + 1] = "T"
    f.put(part)


def torso(f, x, y, squash=0):
    f.stamp([".fc", "fFc", "fFC", ".FC"], x - 3, y - squash)          # bedroll
    rows = ["gggghc", "gGgghc", "bbbyBb", "GgggGC"]                  # coat and belt
    f.stamp(rows[: 4 - squash], x, y)


def head(f, x, y, face="open", back=False):
    f.stamp((EARS_BACK if back else EARS) + FACE[face], x, y)
    f.stamp(EARS_BACK if back else EARS, x, y - 1)           # the ears poke through the hat
    f.stamp([".hg.", "gggG", "gggG", "bbbb"], x + 3, y - 2)
    f.put({(x + 4, y): "F", (x + 3, y - 1): "f", (x + 2, y - 2): "f"}, False)      # feather
    f.stamp(["Ghgggggggggh"], x - 1, y + 2)


def collar(f, x, y):
    f.stamp(["Ttttttu"], x, y, False)


def leg(f, x, y, foot, lift=0, far=False):
    """Hip at x, y. The foot lands foot pixels ahead, lift pixels off the floor."""
    a, b = ("R", "C") if far else ("r", "c")
    part, end = {}, FLOOR - lift
    for yy in range(y, end):
        s = (yy - y) / max(1, end - y)
        xx = x + round(foot * s)
        part[xx, yy] = part[xx + 1, yy] = a
    for i in range(3):
        part[x + foot + i, end] = b
    f.put(part)


def arm(f, x, y, dx, dy, far=False):
    a, b = ("G", "C") if far else ("h", "c")
    part = {}
    n = max(abs(dx), abs(dy), 1)
    for i in range(n + 1):
        xx, yy = x + round(dx * i / n), y + round(dy * i / n)
        c = b if i >= n - 1 else a
        part[xx, yy] = c
        part[xx + (abs(dy) >= abs(dx)), yy + (abs(dy) < abs(dx))] = c
    f.put(part)


def stand(bob=0, legs=((0, 0), (0, 0)), arms=((0, 2), (1, 2)), face="open", bend=0., lift=8., sway=0.,
          stream=0., back=False, flicker=0, rise=0, lean=0, tail_on=True):
    """Upright pose. rise lifts the whole cat off the floor, bob lowers the body onto the legs."""
    f = Frame()
    x, y = 15, 18 + bob - rise
    if tail_on:
        tail(f, x, y + 2, bend, lift, flicker)
    arm(f, x + 5 + lean, y + 1, *arms[1], far=True)
    leg(f, x + 3, y + 4, legs[1][0], legs[1][1] + rise, far=True)
    leg(f, x, y + 4, legs[0][0], legs[0][1] + rise)
    scarf(f, x - 1 + lean, y - 1, sway, stream)
    torso(f, x, y)
    hx, hy = x - 1 + lean, y - 8
    head(f, hx, hy, face, back)
    collar(f, x + lean, y)
    arm(f, x + 1 + lean, y + 1, *arms[0])
    return f


def idle(i):
    a = i / 8 * math.tau
    return stand(bob=int(3 <= i <= 6), face="blink" if i == 5 else "open", bend=1.2 * math.sin(a),
                 sway=a, flicker=i // 2)


def walk(i):
    a = i / 8 * math.tau
    def foot(p):
        return round(3 * math.cos(p)), max(0, round(2 * -math.sin(p)))
    swing = round(3 * math.cos(a))
    return stand(bob=int(i % 4 in (0, 1)), legs=(foot(a), foot(a + math.pi)),
                 arms=((-swing, 2), (swing, 2)), bend=-1 + math.sin(2 * a), lift=7 + math.cos(2 * a),
                 sway=-2 * a, stream=.8, flicker=i // 2, lean=1)


def jump(i):
    return stand(rise=1, legs=((-3, 0), (2, 1 + i)), arms=((3, -2), (3, -3)), lift=3 + i, bend=-1,
                 sway=i * 2, stream=.3, flicker=i)


def fall(i):
    return stand(rise=1, legs=((-2, 1), (2, 0)), arms=((-3, -2 + i), (3, -2 + i)), lift=10 - i, bend=1,
                 sway=i * 3, stream=1.5, flicker=i, back=True)


def glide(i):
    """Hangs from the lantern with both paws while it floats after the player."""
    a = i / 6 * math.tau
    f = Frame()
    x, y = 12, 16
    kick = round(1.4 * math.sin(a))
    part = {}
    for j in range(8):                                   # free tail streams behind
        part[x - 1 - j, y + 3 + round(1.3 * math.sin(a - j * .7))] = "R" if j in (3, 4) else "c" if j > 5 else "r"
        part.setdefault((x - 1 - j, y + 4 + round(1.3 * math.sin(a - j * .7))), "R")
    f.put(part)
    leg(f, x + 3, y + 4, -2 + kick, 2, far=True)
    leg(f, x, y + 4, -3 - kick, 2)
    scarf(f, x - 1, y - 1, -2 * a, 1.1)
    torso(f, x, y)
    head(f, x - 1, y - 8, "happy" if i in (2, 3) else "open", True)
    collar(f, x, y)
    f.put({(x + 11, yy): "M" for yy in range(y - 8, y - 5)}, False)
    arm(f, x + 5, y, 6, -5, far=True)
    arm(f, x + 4, y + 1, 6, -5)
    f.stamp([".MMM.", "MyYoM", "MYYyM" if i % 2 else "MyYYM", "MoYyM", ".mmm."], x + 9, y - 11 + round(.6 * math.sin(a)))
    return f


def curl(i):
    """Asleep in a ball, with the lantern set down in front."""
    f = Frame()
    up = int(i in (1, 2))
    rows = ["...rRrrRrr...", ".rrRrrRrrRrr.", "rrrGggGggGrrr", "rrggggggggggr", "RrrrrrrrrrrrR", ".CCrrrrrrrCC."]
    if up:
        rows = rows[:3] + [rows[3]] + rows[3:]
    f.stamp(rows, 7, FLOOR + 1 - len(rows))
    f.stamp(["Ttttttt", ".TTTTTT"], 14, FLOOR - 4)
    f.stamp(["rrRRrrRRccc", ".rrrrrrrcC."], 7, FLOOR - 1)
    head(f, 13, FLOOR - 7, "sleep")
    lantern(f, 26, FLOOR - 4, i)
    return f


def sit(i):
    """Settling down, and getting up when played backwards."""
    f = Frame()
    x, y = 15, 19 + i
    tail(f, x, y + 2 - i, 0, 7 - 2 * i, i)
    scarf(f, x - 1, y - 1, 0)
    f.stamp(["rrRrrr.", "rrrrccc"], x - 1, FLOOR - 1)
    torso(f, x, y, i)
    head(f, x - 1, y - 8, "blink" if i else "open")
    collar(f, x, y)
    arm(f, x + 4, y + 2, 1, FLOOR - y - 2)
    return f


def cheer(i):
    """A victory hop with both paws up."""
    rise = (0, 2, 3, 3, 2, 0)[i]
    return stand(bob=int(i in (0, 5)), rise=rise, legs=((-1, 0), (1, 0)) if rise else ((0, 0), (0, 0)),
                 arms=((-3, 1), (3, 1)) if not rise else ((-4, -4), (4, -4)), face="happy",
                 bend=1.5 * math.sin(i), lift=8 + rise * .7, sway=i, stream=.6 - rise * .4, flicker=i)


ANIMATIONS = [("idle", idle, 8), ("walk", walk, 8), ("jump", jump, 2), ("fall", fall, 2),
              ("glide", glide, 6), ("sit", sit, 2), ("sleep", curl, 4), ("cheer", cheer, 6)]


def frames():
    return [(name, *draw(i).images()) for name, draw, n in ANIMATIONS for i in range(n)]


def icon(rows, path):
    f = Frame()
    f.stamp(rows, 1, 1)
    w, h = max(map(len, rows)) + 2, len(rows) + 2
    im = Image.new("RGBA", (w, h))
    for (x, y), c in f.px.items():
        im.putpixel((x, y), PAL[c] + (255,))
    im.resize((w * 2, h * 2), Image.NEAREST).save(path)


def main():
    pets, items, buffs = (ROOT / "Content" / p for p in ("Projectiles/Pets", "Items/Pets", "Buffs"))
    pets.mkdir(parents=True, exist_ok=True)
    items.mkdir(parents=True, exist_ok=True)
    made = frames()
    for k, name in ((1, "Wick.png"), (2, "Wick_Glow.png")):
        sheet = Image.new("RGBA", (W * 2, H * 2 * len(made)))
        for i, fr in enumerate(made):
            sheet.paste(fr[k], (0, i * H * 2))
        sheet.save(pets / name)
    icon(["...MMM...", "..M...M..", "..M...M..", ".mmmmmmm.", "mMMMMMMMm", ".MyYYyoM.", ".MYYwYyM.",
          ".MYwwYyM.", ".MyYYyoM.", ".MoyyooM.", "mMMMMMMMm", ".mmmmmmm.", ".tT......", "tT......."],
         items / "TrailLantern.png")
    face = Image.new("RGBA", (16, 16), PAL["T"] + (255,))
    f = Frame()
    head(f, 3, 4)
    collar(f, 4, 12)
    for (x, y), c in f.px.items():
        if 0 <= x < 16 and 0 <= y < 16:
            face.putpixel((x, y), PAL[c] + (255,))
    for i in range(16):
        for q in ((i, 0), (i, 15), (0, i), (15, i)):
            face.putpixel(q, PAL["k"] + (255,))
    face.resize((32, 32), Image.NEAREST).save(buffs / "WickBuff.png")


if __name__ == "__main__":
    main()
