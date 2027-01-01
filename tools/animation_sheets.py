"""Builds the animation sheets from the still sprites: python tools/animation_sheets.py

Every sheet is a vertical strip, worked out at 1x and saved at 2x like the rest of the art. Run it again
after changing a still sprite. Needs Pillow and numpy.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
SWORDS = ROOT / "Content/Items/Weapons/Rathalos"
BOSS = ROOT / "Content/Bosses/Rathalos"
SHOTS = ROOT / "Content/Projectiles/Rathalos"
EFFECTS = ROOT / "Content/Effects"

# Coldest to hottest. Flames are always drawn from this ramp, so every effect matches.
FIRE = np.array([(58, 10, 12), (122, 20, 16), (196, 44, 14), (240, 106, 18), (255, 176, 48), (255, 232, 150),
                 (255, 252, 232)], np.uint8)


def load(path):
    return np.array(Image.open(path).convert("RGBA"))[::2, ::2]


def save(path, frames):
    path.parent.mkdir(parents=True, exist_ok=True)
    strip = np.concatenate(frames).repeat(2, 0).repeat(2, 1)
    Image.fromarray(strip, "RGBA").save(path, optimize=True)
    print(f"{path.relative_to(ROOT)}: {len(frames)} frames of {frames[0].shape[1] * 2}x{frames[0].shape[0] * 2}")


def noise(x, y, seed, wrap_x=None, wrap_y=None):
    """Smooth 0..1 noise. Wrapping makes it loop."""
    x, y = np.broadcast_arrays(np.asarray(x, float), np.asarray(y, float))
    grid = np.random.default_rng(seed).random((64, 64))
    ix, iy = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = x - ix, y - iy
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    at = lambda a, b: grid[(b % (wrap_y or 64)), (a % (wrap_x or 64))]
    return ((at(ix, iy) * (1 - fx) + at(ix + 1, iy) * fx) * (1 - fy)
            + (at(ix, iy + 1) * (1 - fx) + at(ix + 1, iy + 1) * fx) * fy)


def paint(heat):
    """Heat 0..1 to fire colours. Zero and below is empty."""
    out = np.zeros(heat.shape + (4,), np.uint8)
    level = np.clip((heat * len(FIRE)).astype(int), 0, len(FIRE) - 1)
    out[..., :3] = FIRE[level]
    out[..., 3] = 255
    out[heat <= 0] = 0
    return out


def polygon(shape, points):
    mask = Image.new("1", (shape[1], shape[0]))
    ImageDraw.Draw(mask).polygon([(x / 2, y / 2) for x, y in points], fill=1)
    return np.array(mask)


# --- Greatswords: a heat wave runs up the lit parts, and flames lick off the burning edge. ---

def sword_glow(name, lit, burning, licks, count=8, pad=8):
    art = np.pad(load(SWORDS / f"{name}.png"), ((pad, pad), (pad, pad), (0, 0)))
    h, w = art.shape[:2]
    y, x = np.mgrid[:h, :w]
    along = (x - y + h) / (w + h)  # 0 at the pommel, 1 at the tip
    rgb = art[..., :3].astype(int)
    solid = art[..., 3] > 0
    blade = solid & (along > 0.40)  # the grip never burns
    glow = blade & lit(*np.moveaxis(rgb, 2, 0))
    source = blade & burning(*np.moveaxis(rgb, 2, 0))
    base = rgb.sum(2) / 765
    frames = []
    for f in range(count):
        t = f / count
        wave = 0.5 + 0.5 * np.cos(2 * np.pi * (along * 3 - t))
        flicker = noise(x / 3, (y + f * 32 / count) / 4, 5, wrap_y=8)
        frame = paint(np.where(glow, 0.16 + 0.40 * base + 0.26 * wave + 0.16 * (flicker - 0.5), 0))
        # Flames start on the burning pixels and stream up and out from the tip.
        reach = np.zeros((h, w))
        for step in range(1, licks + 1):
            # Each step leans up and right, with a sideways wobble that differs by row and frame.
            wobble = np.round(1.2 * np.sin(2 * np.pi * (t + step / 7 + along * 5))).astype(int)
            sy = np.clip(y + step, 0, h - 1)
            sx = np.clip(x - step // 2 - wobble, 0, w - 1)
            reach = np.maximum(reach, source[sy, sx] * (1 - step / (licks + 1)))
        tongue = noise(x / 2.2, (y + f * 32 / count) / 4, 9, wrap_y=8)
        heat = reach * 0.95 + (tongue - 0.58) * 0.9
        flames = paint(np.where((heat > 0.12) & (reach > 0) & ~solid, heat, 0))
        frame = np.where(frame[..., 3:] > 0, frame, flames)
        frames.append(frame)
    save(SWORDS / f"{name}_Glow.png", frames)


# --- Slash arc: the blade edge is at angle 0 and the arc trails behind it, counter-clockwise. ---

def slash(size=132, radius=62):
    y, x = np.mgrid[:size, :size] - (size - 1) / 2
    r = np.hypot(x, y) / radius
    behind = -np.degrees(np.arctan2(y, x)) % 360
    frames = []
    for f, sweep in enumerate([40, 80, 120, 165, 165, 165, 165, 165]):
        fade = max(0, f - 3) / 5
        age = behind / sweep
        # Thick at the blade, drawn out to a thin rim at the back.
        inner = 0.40 + 0.56 * np.clip(age, 0, 1) ** 0.75
        depth = (r - inner) / np.maximum(1 - inner, 0.02)
        streak = noise(r * 17, behind / 26 + f * 0.7, 3) * 0.65 + noise(r * 34, behind / 12 + f, 4) * 0.35
        heat = 0.30 + 0.62 * depth - 0.42 * age + 0.75 * (streak - 0.5)
        heat += 0.35 * np.clip(1 - behind / 14, 0, 1)
        heat = np.where(depth > 0.86, heat + 0.18, heat)
        # Once the swing is over the arc burns out from the inside and the back.
        tear = noise(x / 5 + 20, y / 5 + 20, 8)
        heat -= fade * (0.55 + 0.9 * tear)
        # The blade has left, so its straight edge frays too.
        heat -= (fade > 0) * 1.5 * np.clip(1 - behind / (6 + 30 * tear * (0.4 + fade)), 0, 1)
        keep = (age < 1) & (r < 1) & (depth > 0) & (heat > 0.07)
        frames.append(paint(np.where(keep, heat, 0)))
    save(EFFECTS / "FireSlash.png", frames)


# --- Longsword: a wing of fire. Red scales ride on it, and its trailing edge splits into claws of flame. ---

def spin_slash(size=156, radius=62, wide=0.60, claws=6, grow=5, fade=9):
    y, x = np.mgrid[:size, :size] - (size - 1) / 2
    r = np.hypot(x, y) / radius
    behind = -np.degrees(np.arctan2(y, x)) % 360
    frames = []
    for f in range(grow + fade):
        sweep = [50, 95, 140, 180, 215][min(f, grow - 1)]
        life = max(0, f - grow + 1) / (fade + 1)
        a = behind / sweep
        # The wing is deepest a little behind the blade, and it lifts off outwards as it fades.
        rim = 1.0 + 0.10 * life - 0.05 * a ** 2
        depth = wide * np.clip(0.55 + 2.2 * a, 0, 1) * np.clip(1 - a, 0, 1) ** 0.75 * (1 - 0.45 * life)
        claw = 0.5 + 0.5 * np.cos(np.pi * 2 * (a * claws - r * 2.2 + f * 0.12))
        depth *= 0.62 + 0.55 * claw ** 2
        k = (rim - r) / np.maximum(depth, 0.004)  # 0 on the outer edge, 1 on the inner one
        inside = (k > 0) & (k < 1) & (a < 1)
        k = np.clip(k, 0, 1)
        # Rows of scales, each row half a scale along from the last.
        row = np.floor(r * 13)
        u, v = r * 13 - row - 0.5, (behind / 10 + row * 0.5) % 1 - 0.5
        scale = np.hypot(u * 0.9 + 0.25, v * 1.1)
        plate = np.where(scale < 0.42, 0.10, np.where(scale < 0.56, -0.02, -0.14))
        lick = noise(r * 14 + f * 0.5, behind / 13 + f * 0.9, 41) - 0.5
        heat = 1.02 - 0.95 * k ** 0.6 - 0.30 * a + plate * np.clip(k * 3, 0, 1) + 0.28 * lick - 0.35 * life
        heat = np.maximum(heat, 0.16 * (1 - life))  # the inner part stays a deep red
        heat = np.where(k < 0.14, np.maximum(heat, 0.92 - 0.45 * a - 0.4 * life), heat)
        # Whole scales let go, the oldest first.
        cell = np.random.default_rng(37).random((64, 64))
        gone = cell[row.astype(int) % 64, np.floor(behind / 10 + row * 0.5).astype(int) % 64] < life * (0.55 + 0.9 * a)
        # Short flames lean out over the edge.
        out = (r - rim) / 0.16
        tongue = noise(behind / 7 + f * 1.3, np.full_like(r, 3.5 + f * 0.4), 43)
        flame = np.where((out >= 0) & (out < (tongue - 0.42) * 2 * (1 - a) * (1 - life)) & (a < 1), 0.62 - 0.5 * out - 0.3 * life, 0)
        heat = np.where(inside & ~gone, heat, flame)
        frames.append(paint(np.where(heat > 0.06, heat, 0)))
    save(EFFECTS / "SpinSlash.png", frames)


def wing_slash(name, wide, hooks, size=160, radius=64):
    """One cut, aimed right and swung downwards, around the player in the middle. All of it is there at once."""
    y, x = np.mgrid[:size, :size] - (size - 1) / 2
    r, angle = np.hypot(x, y), np.degrees(np.arctan2(y, x))
    s = (angle + 118) / 213  # 0 where the cut starts, 1 where it ends
    along = np.clip(s, 0, 1)
    frames = []
    # How much of the start has burnt away, how thick it is, and how hot.
    for f, (gone, thick, hot) in enumerate([(0, 0.16, 0.5), (0, 1, 0.42), (0, 1, 0.16), (0.30, 0.9, 0.05), (0.52, 0.68, -0.04),
                                            (0.68, 0.48, -0.12), (0.80, 0.32, -0.2), (0.88, 0.2, -0.3)]):
        left = np.clip((along - gone) / (1 - gone), 0, 1)
        body = np.sin(np.pi * left ** (0.85 + 0.12 * f)) ** 0.75
        claw = 0.5 + 0.5 * np.cos(2 * np.pi * (along * 5.5 + r / 40))
        depth = radius * wide * thick * body * (0.72 + 0.4 * claw ** 2)
        k = (radius - r) / np.maximum(depth, 0.01)
        inside = (k > 0) & (k < 1) & (s > gone) & (s < 1)
        k = np.clip(k, 0, 1)
        # Long streaks along the cut, over rows of scales.
        streak = noise(r / 1.7, angle / 42 - f * 0.8, 51) - 0.5
        row = np.floor(r / 5)
        u, v = r / 5 - row - 0.5, (angle / 9 + row * 0.5) % 1 - 0.5
        plate = np.where(np.hypot(u * 0.9 + 0.25, v * 1.1) < 0.45, 0.09, -0.11)
        heat = 0.86 - 0.86 * k ** 0.65 + hot + plate * np.clip(k * 2.5, 0, 1) + 0.42 * streak
        heat = np.maximum(heat, 0.17 + 0.1 * (f < 3))
        # The burnt end is torn along the streaks.
        ragged = gone + 0.22 * (noise(r / 2.2, np.full_like(r, f * 1.7), 53)) * (gone > 0)
        heat = np.where(inside & (s > ragged), heat, 0)
        # Hooked spines of flame lean out over the rim and back against the cut, like a wyvern's wing claws.
        if 0 < f < 5:
            for i in range(hooks):
                at = 0.2 + 0.68 * i / max(hooks - 1, 1)
                if at < gone + 0.08:
                    continue
                tall = (15 if i % 2 else 10) * (1 - 0.16 * (f - 1))
                up = (r - radius) / tall
                lean = (along - at) * 62 + 7 * np.clip(up, 0, 1) ** 1.6
                heat = np.maximum(heat, np.where((up > -0.1) & (up < 1) & (np.abs(lean) < 3.6 * (1 - up)), 0.95 - 0.5 * up + 0.5 * hot, 0))
        frames.append(paint(np.where(heat > 0.06, np.minimum(heat, 1), 0)))
    save(EFFECTS / f"{name}.png", frames)


def heat_burst(count=7, size=54):
    """The ball of fire where a blade bites: a white core that swells, hollows out and is gone."""
    y, x = np.mgrid[:size, :size] - (size - 1) / 2
    r, angle = np.hypot(x, y), np.degrees(np.arctan2(y, x)) % 360
    frames = []
    for f in range(count):
        life = f / (count - 1)
        ragged = noise(angle / 20, np.full_like(r, f * 0.7), 57, wrap_x=18)
        edge = (12 + 13 * (1 - (1 - life) ** 2)) * (0.72 + 0.5 * ragged)
        hollow = edge * np.clip(life * 1.5 - 0.35, 0, 1)
        heat = 1.25 - 0.8 * r / edge - 0.75 * life
        frames.append(paint(np.where((r < edge) & (r >= hollow), np.clip(heat, 0.1, 1), 0)))
    save(EFFECTS / "HeatBurst.png", frames)


def scale_shard(count=6, size=9):
    """A single red scale that turns over as it falls, glowing at first."""
    y, x = np.mgrid[:size, :size] - (size - 1) / 2
    frames = []
    for f in range(count):
        turn, life = f * 0.9, f / (count - 1)
        u, v = x * np.cos(turn) + y * np.sin(turn), -x * np.sin(turn) + y * np.cos(turn)
        flat = 0.35 + 0.65 * abs(np.cos(f * 1.1))
        d = np.hypot(u / 3.9, v / (2.9 * flat)) + np.clip(-u, 0, 9) * 0.06
        heat = 0.62 - 0.32 * d - 0.35 * life + 0.25 * (np.abs(d - 0.8) < 0.18) * (1 - life)
        frames.append(paint(np.where(d < 1 - 0.3 * life, np.maximum(heat, 0.12), 0)))
    save(EFFECTS / "ScaleShard.png", frames)


def spirit_thrust(count=7, w=90, h=25):
    """Points right, from the chest at the left end."""
    y, x = np.mgrid[:h, :w]
    along, off = x / (w - 1), np.abs(y - (h - 1) / 2)
    frames = []
    for f in range(count):
        life = f / count
        # Widest near the tip, like a leaf, and the tail lets go first.
        half = (h / 2) * np.clip(1 - along, 0, 1) ** 0.5 * np.clip(along - life * 0.75, 0, 1) ** 1.3 * 1.9 * (1 - 0.5 * life)
        heat = np.where(off < half, 1.05 - 0.6 * off / np.maximum(half, 0.1) - 0.4 * life, 0)
        frames.append(paint(heat - 0.25 * (noise(x / 5 - f, y / 2, 45) > 0.55) * (heat > 0.3)))
    save(EFFECTS / "SpiritThrust.png", frames)


def sheath(w=52, h=8):
    """A plain lacquered sheath with its mouth at the left."""
    art = np.zeros((h, w, 4), np.uint8)
    for cx in range(w):
        top = int(round(cx * cx / 1500))  # a slight curve
        rows = range(top, min(h, top + 7 - (cx > 44) - (cx > 49)))
        for cy in rows:
            k = cy - top
            colour = (44, 30, 38) if k < 2 else (30, 20, 28) if k < 4 else (20, 13, 20)
            if cx < 3 or cx > 47:
                colour = (196, 140, 84) if k < 3 else (132, 84, 52)
            elif 11 <= cx < 16:
                colour = (150, 42, 40) if (cx + k) % 2 else (104, 26, 30)
            if k == 0 or k == len(rows) - 1 or cx in (0, w - 1):
                colour = (12, 8, 12)
            art[cy, cx] = (*colour, 255)
    save(EFFECTS / "LongSwordSheath.png", [art])


# --- Small effects, one column each. ---

def flame_lick(count=6, w=9, h=12):
    y, x = np.mgrid[:h, :w]
    frames = []
    for f in range(count):
        life = f / (count - 1)
        cx = (w - 1) / 2 + np.sin(y * 0.8 + f * 1.3) * (1 - y / h) * 1.4
        tall = h * (0.95 - 0.5 * life)
        up = (h - 1 - y) / tall
        half = (w / 2 - 0.3) * (1 - 0.55 * life) * np.sqrt(np.clip(1 - up, 0, 1)) * np.clip(0.55 + up * 1.6, 0, 1)
        core = 1 - np.abs(x - cx) / np.maximum(half, 0.01)
        frames.append(paint(np.where((core > 0) & (up <= 1), 0.25 + core * 0.75 - up * 0.25 - life * 0.55, 0)))
    save(EFFECTS / "FlameLick.png", frames)


def spark():
    y, x = np.mgrid[:3, :16]
    heat = np.where(y == 1, 0.2 + x / 15 * 0.8, np.where(x > 9, x / 15 * 0.55, 0))
    save(EFFECTS / "SlashSpark.png", [paint(heat)])


def ring(count=6, size=72):
    y, x = np.mgrid[:size, :size] - (size - 1) / 2
    r = np.hypot(x, y)
    angle = (np.degrees(np.arctan2(y, x)) % 360) / 15
    frames = []
    for f in range(count):
        life = f / (count - 1)
        outer = (size / 2 - 1) * (0.30 + 0.70 * (1 - (1 - life) ** 2))
        thick = 5 * (1 - life) + 1.5
        depth = 1 - (outer - r) / thick
        ragged = noise(angle, np.full_like(angle, f * 0.6), 6, wrap_x=24)
        heat = 1.0 * depth + 0.25 - life * 0.55 + (ragged - 0.5) * (0.3 + 0.9 * life)
        frames.append(paint(np.where((r <= outer) & (depth > 0) & (heat > 0.1), heat, 0)))
    save(EFFECTS / "ShockRing.png", frames)


def impact(count=5, size=60):
    y, x = np.mgrid[:size, :size] - (size - 1) / 2
    frames = []
    for f in range(count):
        life = f / (count - 1)
        heat = np.zeros((size, size))
        # One long cut with a short cross, which thins out as it fades.
        for turn, length, width in [(0, 29, 4.5), (70, 17, 3), (118, 13, 2.4)]:
            a = np.radians(turn)
            u, v = x * np.cos(a) + y * np.sin(a), -x * np.sin(a) + y * np.cos(a)
            reach = length * (0.55 + 0.45 * min(1, life * 3))
            thin = width * (1 - 0.85 * life) * np.clip(1 - np.abs(u) / reach, 0, 1)
            heat = np.maximum(heat, np.where(np.abs(v) < thin, 1.05 - np.abs(v) / np.maximum(thin, 0.1) * 0.5 - life * 0.45, 0))
        frames.append(paint(heat))
    save(EFFECTS / "Impact.png", frames)


# --- Boss fire ---

def fireball(count=6, w=48, h=26):
    """Flies to the right; the ball sits at the right end."""
    y, x = np.mgrid[:h, :w]
    cx, cy = w - 12.5, (h - 1) / 2
    frames = []
    for f in range(count):
        scroll = f * 8 / count
        r = np.hypot(x - cx, y - cy)
        ball = 1.15 - r / 10.5
        back = np.clip((cx - x) / cx, 0, 1)
        sway = np.sin(back * 7 + 2 * np.pi * f / count) * 2.4 * back
        half = 10 * (1 - back) ** 0.8
        tail = np.where(x < cx, 1 - np.abs(y - cy - sway) / np.maximum(half, 0.01) - back * 0.75, 0)
        lick = noise(x / 5 + scroll, y / 2.6, 12, wrap_x=8)
        heat = np.maximum(ball, tail * 0.95) + (lick - 0.5) * (0.3 + 0.9 * back)
        edge = np.maximum(ball, tail)
        frames.append(paint(np.where((edge > 0) & (heat > 0.07), heat, 0)))
    save(SHOTS / "RathalosFireball.png", frames)


def ground_fire(count=6, w=26, h=30):
    y, x = np.mgrid[:h, :w]
    frames = []
    for f in range(count):
        up = (h - 1 - y) / (h - 1)
        heat = np.zeros((h, w))
        for cx, tall, wide, beat in [(12.5, 0.95, 6.5, 0), (6.5, 0.62, 5, 0.37), (19, 0.7, 5, 0.66)]:
            pulse = np.sin(2 * np.pi * (f / count + beat))
            top = tall * (0.86 + 0.14 * pulse)
            mid = cx + np.sin(up * 6 - 2 * np.pi * (f / count + beat)) * 2.4 * up
            half = wide * np.clip(1 - up / top, 0, 1) ** 0.7
            heat = np.maximum(heat, np.where(half > 0.4, 1 - np.abs(x - mid) / np.maximum(half, 0.4), 0) * (1.1 - up * 0.55))
        lick = noise(x / 3, (y + f * 32 / count) / 4, 15, wrap_y=8)
        heat = np.where(heat > 0, heat + (lick - 0.5) * 0.45, 0)
        frames.append(paint(np.where(heat > 0.08, heat, 0)))
    save(SHOTS / "RathalosGroundFire.png", frames)


# --- Rathalos: the still picture is cut into wings, tail and body, which then move against each other. ---

def wyvern(count=8, pad=18):
    art = load(BOSS / "Rathalos.png")
    near = polygon(art.shape, [(102, 36), (108, 6), (180, 4), (180, 52), (150, 84), (136, 64), (108, 62), (103, 56)])
    far = polygon(art.shape, [(0, 0), (48, 0), (46, 28), (40, 40), (30, 50), (24, 52), (18, 46), (6, 46)])
    tail = polygon(art.shape, [(36, 134), (100, 138), (122, 139), (126, 150), (112, 176), (36, 178)])
    near &= ~((art[..., 0] > 90) & (art[..., 1] < 40))  # the red scales next to the wing are body
    tail &= ~near
    far &= ~near
    body = ~(near | far | tail)
    art = np.pad(art, ((pad, pad), (0, 0), (0, 0)))
    near, far, tail, body = (np.pad(m, ((pad, pad), (0, 0))) for m in (near, far, tail, body))
    h, w = art.shape[:2]
    y, x = np.mgrid[:h, :w]

    def moved(mask, pivot, span, lift, squash):
        """Shifts whole columns, more the further they are from the joint, so the pixels stay crisp."""
        out_x = np.clip((x - pivot[0]) / span, 0, 1.2)
        shift = lift(out_x)
        k = 1 - squash * np.clip(out_x, 0, 1)
        py = pivot[1] + pad
        sy = np.round(py + (y - py - shift) / k).astype(int)
        ok = (sy >= 0) & (sy < h)
        sy = np.clip(sy, 0, h - 1)
        return np.where((mask[sy, x] & ok)[..., None], art[sy, x], 0)

    hidden = (art[..., 3] > 0) & ((near & (x < 64) & (y > 26 + pad)) | (far & (x > 12) & (y > 19 + pad)) | (tail & (x > 48)))
    frames, glows = [], []
    for f in range(count):
        t = 2 * np.pi * f / count
        # Wings rise slowly and beat down hard; the tips follow a little late.
        beat = lambda lag: np.sin(t - lag + 0.35 * np.sin(t - lag))
        flap = lambda u: -12 * beat(0.9 * u) * u ** 1.3 + 2 * u
        squash = 0.16 * max(0, -np.sin(t - 0.4))
        layers = [moved(far, (24, 19), -24, flap, squash), moved(near, (52, 24), 37, flap, squash),
                  moved(tail, (62, 72), -44, lambda u: 3.6 * np.sin(t - 2.0 * u) * u, 0), np.where(body[..., None], art, 0)]
        frame = np.zeros_like(art)
        # Something dark behind the joints, or the sky shows through where a part has moved away.
        frame[hidden] = (42, 8, 6, 255)
        for layer in layers:
            frame = np.where(layer[..., 3:] > 0, layer, frame)
        # The body sinks as the wings rise and is pushed up as they beat down.
        frame = np.roll(frame, int(round(1.4 * np.sin(t - 0.5))), 0)
        frames.append(frame)

        rgb = frame[..., :3].astype(int)
        scales = (rgb[..., 0] > 190) & (rgb[..., 1] < 40) & (frame[..., 3] > 0)
        eye = (rgb[..., 2] > rgb[..., 0] + 20) & (frame[..., 3] > 0)
        wave = 0.5 + 0.5 * np.cos((x + y) / 9 - t)
        glow = paint(np.where(scales, 0.22 + 0.42 * wave + 0.25 * (noise(x / 3, y / 3, 21) - 0.5), 0))
        glow[eye] = (150, 235, 255, 255)
        glows.append(glow)
    save(BOSS / "Rathalos_Fly.png", frames)
    save(BOSS / "Rathalos_Fly_Glow.png", glows)


if __name__ == "__main__":
    sword_glow("RathalosGreatSword", lambda r, g, b: (r > 170) & (g > 70) & (g < 180) & (b < 140),
               lambda r, g, b: (r > 215) & (g > 110) & (b < 140), 3)
    sword_glow("RathalosGreatSword_Lv6", lambda r, g, b: (r > 190) & (b < 200) & (r - b > 90) & ((g > 75) | (r > 205)),
               lambda r, g, b: (r > 225) & (g > 130) & (r - b > 20), 8)
    sword_glow("RathalosLongSword", lambda r, g, b: (r > 170) & (g > 100) & (b < 190) & (r - b > 40),
               lambda r, g, b: (r > 235), 3)
    sword_glow("RathalosLongSword_Lv6", lambda r, g, b: (r > 110) & (r - g > 80),
               lambda r, g, b: (r > 160) & (r - g > 80), 6)
    slash()
    wing_slash("WingSlash", wide=0.46, hooks=3)
    wing_slash("WingSlashBig", wide=0.66, hooks=6)
    spin_slash()
    heat_burst()
    scale_shard()
    spirit_thrust()
    sheath()
    flame_lick()
    spark()
    ring()
    impact()
    fireball()
    ground_fire()
    wyvern()
