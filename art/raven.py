"""Witcher Resume art: an original ink-splatter raven on parchment (Pillow + NumPy).

Outputs in art/out/:
  raven_art.png        transparent hero raven (2400 px)
  scene.png            1920x1080 parchment with ink-wash hills, pines and distant crows
  icon_<n>.png         app icon sizes (parchment disc + raven), simplified below 40 px
  WitcherResume.ico    multi-size icon with classic BMP entries (readable by .NET Framework)
  app_bg.jpg           1280x720 backdrop of the app window (scene + raven)
The silhouette is drawn from scratch; only the general ink-splatter style is shared with
the user's reference picture.
"""
import math
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
OUT = HERE / 'out'
INK = (18, 18, 20)
PAPER = (233, 228, 214)


# ------------------------------------------------------------------ helpers

def smooth_noise(w, h, cell, seed):
    """Value noise in [-1, 1]: random grid upscaled bicubically."""
    rng = np.random.default_rng(seed)
    gw, gh = max(2, w // cell + 2), max(2, h // cell + 2)
    grid = Image.fromarray(((rng.random((gh, gw)) * 255)).astype(np.uint8), 'L')
    return np.asarray(grid.resize((w, h), Image.BICUBIC), dtype=np.float32) / 127.5 - 1.0


def fractal(w, h, cell, seed, octaves=4):
    total, amp, norm = np.zeros((h, w), np.float32), 1.0, 0.0
    for o in range(octaves):
        total += amp * smooth_noise(w, h, max(2, cell >> o), seed + o)
        norm += amp
        amp *= 0.5
    return total / norm


def bezier(p0, p1, p2, t):
    a = (1 - t) ** 2
    b = 2 * (1 - t) * t
    c = t * t
    return (a * p0[0] + b * p1[0] + c * p2[0], a * p0[1] + b * p1[1] + c * p2[1])


def stroke(draw, s, p0, p1, p2, w0, w1, blob=0.0):
    """Tapered quadratic stroke in 1000-unit space, scaled by s; optional ink blob at the end."""
    left, right, steps = [], [], 48
    for i in range(steps + 1):
        t = i / steps
        x, y = bezier(p0, p1, p2, t)
        x2, y2 = bezier(p0, p1, p2, min(1, t + 0.01))
        x1, y1 = bezier(p0, p1, p2, max(0, t - 0.01))
        dx, dy = x2 - x1, y2 - y1
        n = math.hypot(dx, dy) or 1
        nx, ny = -dy / n, dx / n
        w = (w0 + (w1 - w0) * t) / 2
        left.append(((x + nx * w) * s, (y + ny * w) * s))
        right.append(((x - nx * w) * s, (y - ny * w) * s))
    draw.polygon(left + right[::-1], fill=255)
    if blob:
        x, y = p2
        r = blob * s
        draw.ellipse((x * s - r, y * s - r, x * s + r, y * s + r), fill=255)


def catmull(points, steps=14):
    out, n = [], len(points)
    for i in range(n):
        p0, p1, p2, p3 = points[i - 1], points[i], points[(i + 1) % n], points[(i + 2) % n]
        for k in range(steps):
            t = k / steps
            t2, t3 = t * t, t * t * t
            out.append(tuple(0.5 * ((2 * p1[j]) + (-p0[j] + p2[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t2 +
                                    (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * t3) for j in range(2)))
    return out


# ------------------------------------------------------------------ the raven
# Painted feather by feather: solid cores, dry-brush bristles at every tip, drips running off
# the primaries and directional sprays. Own pose (facing right, wings in a V, talons forward).

def lerp(a, b, t):
    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)


def curve(base, tip, bend):
    dx, dy = tip[0] - base[0], tip[1] - base[1]
    L = math.hypot(dx, dy) or 1
    mid = lerp(base, tip, 0.5)
    return (mid[0] - dy / L * bend * L, mid[1] + dx / L * bend * L), L


def at(base, ctrl, tip, t, L):
    """Point on the feather curve; beyond t=1 continue straight along the end tangent."""
    if t <= 1:
        return bezier(base, ctrl, tip, t)
    tx, ty = tip[0] - ctrl[0], tip[1] - ctrl[1]
    n = math.hypot(tx, ty) or 1
    return (tip[0] + tx / n * (t - 1) * L, tip[1] + ty / n * (t - 1) * L)


def normal(base, ctrl, tip, t):
    a = bezier(base, ctrl, tip, max(0, min(1, t) - 0.01))
    b = bezier(base, ctrl, tip, min(1, max(0, t) + 0.01))
    dx, dy = b[0] - a[0], b[1] - a[1]
    n = math.hypot(dx, dy) or 1
    return (-dy / n, dx / n)


def drop(d, s, x, y, r, ang, elong, fill=255):
    pts = []
    for k in range(14):
        a = 2 * math.pi * k / 14
        px, py = math.cos(a) * r * elong, math.sin(a) * r
        pts.append(((x + px * math.cos(ang) - py * math.sin(ang)) * s, (y + px * math.sin(ang) + py * math.cos(ang)) * s))
    d.polygon(pts, fill=fill)


def feather(d, s, rng, base, tip, width, bend, brush=True, reach=0.30, n=None, core=0.82):
    """One feather: solid core to `core` of its length, then bristles fraying past the tip."""
    ctrl, L = curve(base, tip, bend)
    stroke(d, s, base, ctrl, at(base, ctrl, tip, core, L), width, width * 0.55)
    if not brush:
        stroke(d, s, base, ctrl, tip, width, width * 0.35, blob=width * 0.18)
        return
    for _ in range(n or int(10 + width * 0.9)):
        u = rng.uniform(-0.5, 0.5)
        t0 = rng.uniform(0.35, 0.75)
        t1 = 1.0 + rng.uniform(-0.25, reach) * (1 - abs(u) * 0.9)
        w_here = width * (1 - 0.45 * min(t0, 1))
        nx, ny = normal(base, ctrl, tip, t0)
        p0 = at(base, ctrl, tip, t0, L)
        p0 = (p0[0] + nx * u * w_here, p0[1] + ny * u * w_here)
        p1 = at(base, ctrl, tip, t1, L)
        fan = 1.25 + rng.uniform(0, 0.5)
        p1 = (p1[0] + nx * u * w_here * fan, p1[1] + ny * u * w_here * fan)
        mid = lerp(p0, p1, 0.5)
        mid = (mid[0] + rng.uniform(-1.5, 1.5), mid[1] + rng.uniform(-1.5, 1.5))
        bw = rng.uniform(1.0, 3.4)
        stroke(d, s, p0, mid, p1, bw, 0.25)


def drip(d, s, rng, base, tip, length):
    """A run of ink leaving a feather tip, pulled partly upwards, sometimes ending in a bead."""
    ang = math.atan2(tip[1] - base[1], tip[0] - base[0])
    ang = math.atan2(math.sin(ang) * 0.5 - 0.5, math.cos(ang) * 0.5)        # blend with straight up
    start = (tip[0] - math.cos(ang) * 10, tip[1] - math.sin(ang) * 10)
    end = (tip[0] + math.cos(ang) * length, tip[1] + math.sin(ang) * length)
    mid = lerp(start, end, rng.uniform(0.35, 0.65))
    mid = (mid[0] + rng.uniform(-7, 7), mid[1] + rng.uniform(-7, 7))
    stroke(d, s, start, mid, end, rng.uniform(6, 10), rng.uniform(1.2, 2.4))
    if rng.random() < 0.6:
        drop(d, s, end[0], end[1], rng.uniform(3, 6.5), ang, rng.uniform(1.1, 1.7))


def spray(d, s, rng, cx, cy, ang, spread, count, reach, big=9.0):
    for _ in range(count):
        a = ang + rng.gauss(0, spread)
        dist = reach * rng.random() ** 0.7
        x, y = cx + math.cos(a) * dist, cy + math.sin(a) * dist
        r = max(0.6, big * (rng.random() ** 3.2) * (1.15 - dist / reach))
        drop(d, s, x, y, r, a, 1 + rng.random() * (1.8 if r < 3 else 0.6), fill=rng.randint(200, 255))


def wing_geometry(shoulder, elbow, wrist, hand_tip, prim_tips, sec_from, sec_to, sec_bulge, n_sec):
    prim = []
    for i, tip in enumerate(prim_tips):           # outer -> inner
        base = lerp(hand_tip, wrist, i / max(1, len(prim_tips) - 1))
        prim.append((base, tip))
    sec = []
    for j in range(n_sec):
        t = j / max(1, n_sec - 1)
        base = lerp(wrist, elbow, min(1, t * 2)) if t < 0.5 else lerp(elbow, shoulder, (t - 0.5) * 2)
        tip = lerp(sec_from, sec_to, t)
        k = math.sin(math.pi * t)
        sec.append((base, (tip[0] + sec_bulge[0] * k, tip[1] + sec_bulge[1] * k)))
    return prim, sec


NEAR = wing_geometry(shoulder=(592, 476), elbow=(522, 402), wrist=(446, 306), hand_tip=(338, 196),
                     prim_tips=[(262, 62), (214, 84), (176, 118), (150, 160), (138, 206), (140, 252), (152, 296), (172, 336), (198, 370), (228, 400)],
                     sec_from=(262, 428), sec_to=(486, 586), sec_bulge=(-34, 30), n_sec=10)
FAR = wing_geometry(shoulder=(642, 452), elbow=(650, 380), wrist=(654, 300), hand_tip=(664, 212),
                    prim_tips=[(700, 58), (738, 70), (770, 96), (792, 132), (802, 172), (800, 212), (788, 248)],
                    sec_from=(770, 282), sec_to=(700, 404), sec_bulge=(22, 4), n_sec=6)
TAIL_TIPS = [(316, 598), (306, 624), (302, 652), (308, 680), (320, 704), (338, 724), (360, 738)]
FEET = [((598, 612), (662, 652)), ((628, 600), (694, 632))]


def paint_wing(d, s, rng, wing, coverts_t, detail):
    prim, sec = wing
    # coverts: solid mass up to coverts_t of every feather
    pts = [prim[0][0]]
    for base, tip in prim + sec:
        pts.append(lerp(base, tip, coverts_t))
    pts += [sec[-1][0]] + [b for b, _ in reversed(sec)] + [b for b, _ in reversed(prim)]
    d.polygon([(x * s, y * s) for x, y in pts], fill=255)
    for k, (base, tip) in enumerate(sec[::-1] + prim[::-1]):     # paint inner first, outer on top
        outer = k >= len(sec)
        width = 30 if outer else 34
        feather(d, s, rng, base, tip, width * (1 if detail else 1.5), 0.05 if outer else -0.03,
                brush=detail, reach=0.42 if outer else 0.26)
    bones = [sec[-1][0], lerp(sec[-1][0], prim[-1][0], 0.5), prim[-1][0], prim[0][0]]
    widths = [50, 44, 38, 24]
    for a, b, w0, w1 in zip(bones, bones[1:], widths, widths[1:]):
        stroke(d, s, a, lerp(a, b, 0.5), b, w0, w1)


def raven_alpha(size, seed=3, detail=True):
    """Ink density (L image) of the whole raven at `size` px."""
    s = size / 1000
    rng = random.Random(seed)
    img = Image.new('L', (size, size), 0)
    d = ImageDraw.Draw(img)
    paint_wing(d, s, rng, FAR, 0.5, detail)
    # body, head and open beak
    body = catmull([(676, 424), (708, 414), (738, 432), (750, 468), (738, 508), (710, 545), (676, 585), (630, 618),
                    (578, 644), (522, 652), (470, 652), (440, 640), (456, 610), (500, 574), (546, 528), (588, 488), (628, 452)])
    d.polygon([(x * s, y * s) for x, y in body], fill=255)
    def big(p):   # head and beak drawn 1.22x around the head centre
        return (700 + (p[0] - 700) * 1.22, 456 + (p[1] - 456) * 1.22)
    hx0, hy0 = big((656, 418)); hx1, hy1 = big((748, 492))
    d.ellipse((hx0 * s, hy0 * s, hx1 * s, hy1 * s), fill=255)
    upper = catmull([(728, 436), (772, 446), (812, 464), (832, 482), (812, 476), (772, 468), (734, 472)], 8)
    lower = catmull([(734, 484), (772, 492), (808, 510), (800, 516), (764, 506), (730, 502)], 8)
    d.polygon([(x * s, y * s) for x, y in map(big, upper)], fill=255)
    d.polygon([(x * s, y * s) for x, y in map(big, lower)], fill=255)
    # tail fan, frayed
    for tip in TAIL_TIPS:
        feather(d, s, rng, (462, 630), tip, 30 * (1 if detail else 1.4), rng.uniform(-0.05, 0.05),
                brush=detail, reach=0.5, n=22, core=0.7)
    # legs and open talons reaching forward
    for hip, foot in FEET:
        stroke(d, s, hip, lerp(hip, foot, 0.5), foot, 20, 12)
        for length, deg in [(58, 18), (62, 44), (52, 72), (34, 196)]:
            a = math.radians(deg)
            end = (foot[0] + math.cos(a) * length, foot[1] + math.sin(a) * length)
            stroke(d, s, foot, lerp(foot, end, 0.5), end, 11, 7)
            ca = a + math.radians(70)
            claw = (end[0] + math.cos(ca) * 20, end[1] + math.sin(ca) * 20)
            stroke(d, s, end, (end[0] + math.cos(a) * 10, end[1] + math.sin(a) * 10), claw, 7, 0.6)
    paint_wing(d, s, rng, NEAR, 0.52, detail)
    if not detail:
        return img
    # shaggy throat, thighs and back
    for k in range(16):
        b = (722 - k * 4, 492 + k * 3)
        feather(d, s, rng, b, (b[0] - 18 + rng.uniform(-6, 6), b[1] + 34 + rng.uniform(0, 14)), 8, 0.1, n=4, reach=0.2)
    for k in range(18):
        b = (590 + rng.uniform(-30, 30), 612 + rng.uniform(-8, 8))
        feather(d, s, rng, b, (b[0] - 22 + rng.uniform(-8, 8), b[1] + 30 + rng.uniform(0, 16)), 9, 0.1, n=4, reach=0.2)
    belly = catmull([(746, 488), (738, 508), (710, 545), (676, 585), (630, 618), (578, 644), (522, 652)], 10)
    for a, b, direction, n in [((628, 452), (456, 612), (-0.75, 0.66), 34), (None, None, (-0.5, 0.87), 80)]:
        for k in range(n):
            if a is None:
                i = rng.randrange(len(belly) - 1)
                p = lerp(belly[i], belly[i + 1], rng.random())
                p = (p[0] - direction[0] * 14, p[1] - direction[1] * 14)
            else:
                p = lerp(a, b, rng.random())
            L = rng.uniform(20, 52) * (0.6 + 0.4 * rng.random())
            feather(d, s, rng, (p[0] + direction[1] * -6, p[1] + direction[0] * 6),
                    (p[0] + direction[0] * L, p[1] + direction[1] * L), rng.uniform(6, 12), rng.uniform(-0.1, 0.1), n=4, reach=0.35)
    # drips running off the primaries
    for base, tip in NEAR[0][:4]:
        if rng.random() < 0.75:
            drip(d, s, rng, base, tip, rng.uniform(18, 80))
    for base, tip in FAR[0][:4]:
        if rng.random() < 0.7:
            drip(d, s, rng, base, tip, rng.uniform(16, 70))
    # directional sprays
    for cx, cy, deg, spread, count, reach in [(220, 100, -125, 0.55, 130, 150), (770, 90, -55, 0.55, 110, 130),
                                              (300, 430, 150, 0.5, 90, 120), (430, 250, -100, 0.7, 70, 120),
                                              (330, 680, 175, 0.4, 60, 90), (560, 640, 100, 0.6, 40, 70),
                                              (720, 300, -20, 0.5, 40, 90)]:
        spray(d, s, rng, cx, cy, math.radians(deg), spread, count, reach)
    for _ in range(140):   # fine dust
        x, y = rng.uniform(100, 900), rng.uniform(40, 800)
        r = rng.uniform(0.5, 1.6)
        drop(d, s, x, y, r, 0, 1, fill=rng.randint(150, 255))
    return img


def ink(mask, seed, rough=0.45, blur=0.004):
    """Ragged ink edges: blur, perturb with fractal noise, threshold."""
    w, h = mask.size
    soft = np.asarray(mask.filter(ImageFilter.GaussianBlur(max(1, w * blur))), np.float32) / 255
    noise = fractal(w, h, max(4, w // 60), seed)
    ragged = soft + noise * rough * (1 - np.abs(soft * 2 - 1)) * 0.9
    return Image.fromarray((np.clip((ragged - 0.5) * 14 + 0.5, 0, 1) * 255).astype(np.uint8), 'L')


def bleed(mask, seed):
    """Slight wet-edge bleed and paper grain showing through the ink."""
    w, h = mask.size
    a = np.asarray(mask, np.float32) / 255
    soft = np.asarray(mask.filter(ImageFilter.GaussianBlur(w * 0.0009)), np.float32) / 255
    a = np.maximum(a * 0.92, soft * 0.98)
    grain = np.random.default_rng(seed).random((h, w)).astype(np.float32)
    density = 0.95 + 0.05 * (fractal(w, h, max(6, w // 40), seed + 9) * 0.5 + 0.5)
    a = a * density * (0.975 + 0.025 * grain)
    return Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8), 'L')


def colourise(mask, seed):
    """Ink RGBA with a faint grey sheen varying inside the black."""
    w, h = mask.size
    a = np.asarray(mask, np.float32) / 255
    wash = fractal(w, h, max(8, w // 10), seed + 50) * 9 + 2
    rgb = np.stack([np.clip(INK[i] - 6 + wash, 0, 50) for i in range(3)], -1)
    return Image.fromarray(np.dstack([rgb, a * 255]).astype(np.uint8), 'RGBA')


def raven_art(size=2400, seed=3):
    big = size * 2                      # supersample, then downscale for clean anti-aliasing
    m = raven_alpha(big, seed, True)
    m = ink(m, seed, rough=0.18, blur=0.0012)
    m = bleed(m, seed)
    s = big / 1000   # eye: a soft grey glint, not a hole
    glint = Image.new('L', m.size, 0)
    ImageDraw.Draw(glint).ellipse(((725 - 7) * s, (446 - 6) * s, (725 + 7) * s, (446 + 6) * s), fill=70)
    glint = glint.filter(ImageFilter.GaussianBlur(3 * s))
    m = Image.fromarray(np.clip(np.asarray(m, np.int16) - np.asarray(glint, np.int16), 0, 255).astype(np.uint8), 'L')
    return colourise(m, seed).resize((size, size), Image.LANCZOS)


# ------------------------------------------------------------------ paper and scene

def paper(w, h, seed):
    base = np.ones((h, w, 3), np.float32) * np.array(PAPER, np.float32)
    low = fractal(w, h, max(8, w // 6), seed) * 9
    grain = (np.random.default_rng(seed).random((h, w)) - 0.5) * 7
    base += (low + grain)[..., None]
    yy, xx = np.mgrid[0:h, 0:w]
    vig = ((xx / w - 0.55) ** 2 + (yy / h - 0.45) ** 2) ** 0.5
    base -= (vig * 34)[..., None]
    img = Image.fromarray(np.clip(base, 0, 255).astype(np.uint8), 'RGB')
    stains = Image.new('L', (w, h), 0)
    sd = ImageDraw.Draw(stains)
    rng = random.Random(seed)
    for _ in range(9):
        x, y, r = rng.uniform(0, w), rng.uniform(0, h), rng.uniform(w * 0.05, w * 0.18)
        sd.ellipse((x - r, y - r * 0.7, x + r, y + r * 0.7), outline=rng.randint(18, 40), width=int(r * 0.08))
        sd.ellipse((x - r, y - r * 0.7, x + r, y + r * 0.7), fill=rng.randint(4, 12))
    stains = stains.filter(ImageFilter.GaussianBlur(w * 0.01))
    brown = Image.new('RGB', (w, h), (150, 128, 96))
    return Image.composite(brown, img, stains)


def wash_layer(w, h, seed, base_y, amp, grey, alpha):
    rng = random.Random(seed)
    mask = Image.new('L', (w, h), 0)
    d = ImageDraw.Draw(mask)
    pts, y = [(0, h)], base_y
    for x in range(0, w + 40, 30):
        y = min(base_y + amp * 0.3, max(base_y - amp, y + rng.uniform(-amp * 0.18, amp * 0.18)))
        pts.append((x, y))
    pts.append((w, h))
    d.polygon(pts, fill=alpha)
    # soft ink wash: blurred edge, gentle tonal drift inside, darker rim along the ridge
    soft = np.asarray(mask.filter(ImageFilter.GaussianBlur(5)), np.float32) / 255
    drift = 0.88 + 0.12 * fractal(w, h, max(8, w // 5), seed)
    rim = np.asarray(mask.filter(ImageFilter.GaussianBlur(14)), np.float32) / 255
    rim = np.clip((soft - rim) * 3, 0, 0.25)
    mask = Image.fromarray(np.clip((soft * drift + rim) * alpha, 0, 255).astype(np.uint8), 'L')
    return Image.new('RGB', (w, h), grey), mask


def scene(w=1920, h=1080, seed=11):
    img = paper(w, h, seed)
    for i, (by, amp, grey, alpha) in enumerate([(700, 160, (150, 146, 136), 90), (800, 120, (110, 106, 98), 120),
                                                  (900, 90, (60, 58, 55), 170)]):
        col, m = wash_layer(w, h, seed + i * 7, by, amp, grey, alpha)
        img = Image.composite(col, img, m)
    rng = random.Random(seed + 99)
    birds = Image.new('L', (w, h), 0)
    d = ImageDraw.Draw(birds)
    for _ in range(9):
        cx, cy, sz = rng.uniform(760, 1010), rng.uniform(320, 480), rng.uniform(8, 16)
        d.line([(cx - sz, cy - sz * 0.35), (cx - sz * 0.4, cy - sz * 0.6), (cx, cy), (cx + sz * 0.4, cy - sz * 0.6), (cx + sz, cy - sz * 0.35)],
               fill=210, width=3, joint='curve')
    img = Image.composite(Image.new('RGB', (w, h), INK), img, birds.filter(ImageFilter.GaussianBlur(0.6)))
    return img


# ------------------------------------------------------------------ icon

def icon(n, seed=3):
    big = 1024
    canvas = Image.new('RGBA', (big, big), (0, 0, 0, 0))
    disc = Image.new('L', (big, big), 0)
    ImageDraw.Draw(disc).ellipse((16, 16, big - 16, big - 16), fill=255)
    pap = paper(big, big, seed + 20).convert('RGBA')
    canvas.paste(pap, (0, 0), disc)
    detail = n >= 40
    if n >= 32:   # brushed ink ring
        ring = Image.new('L', (big, big), 0)
        ImageDraw.Draw(ring).ellipse((40, 40, big - 40, big - 40), outline=255, width=46 if n >= 64 else 70)
        ring = ink(ring, seed + 30, rough=0.5, blur=0.006)
        canvas.paste(Image.new('RGBA', (big, big), INK + (255,)), (0, 0), ring)
    else:         # plain dark edge so the disc reads on light and dark taskbars
        ImageDraw.Draw(canvas).ellipse((16, 16, big - 16, big - 16), outline=INK + (255,), width=90)
    m = raven_alpha(2048, seed, detail)
    m = ink(m, seed, rough=0.18 if detail else 0.08, blur=0.0015)
    if not detail:
        m = m.filter(ImageFilter.MaxFilter(15))
    bbox = m.getbbox()
    crop = m.crop(bbox)
    box = int(big * (0.70 if n >= 32 else 0.86))
    scale = box / max(crop.size)
    crop = crop.resize((max(1, int(crop.width * scale)), max(1, int(crop.height * scale))), Image.LANCZOS)
    inside = Image.new('L', (big, big), 0)
    inside.paste(crop, ((big - crop.width) // 2, (big - crop.height) // 2 + int(big * 0.02)))
    inside = Image.fromarray(np.minimum(np.asarray(inside), np.asarray(disc)), 'L')
    canvas.paste(Image.new('RGBA', (big, big), INK + (255,)), (0, 0), inside)
    return canvas.resize((n, n), Image.LANCZOS)


def build():
    OUT.mkdir(exist_ok=True)
    sizes = [16, 20, 24, 32, 40, 48, 64, 256]
    icons = {n: icon(n) for n in sizes}
    for n, im in icons.items():
        im.save(OUT / f'icon_{n}.png')
    icons[256].save(OUT / 'WitcherResume.ico', sizes=[(n, n) for n in sizes],
                    append_images=[icons[n] for n in sizes if n != 256], bitmap_format='bmp')
    art = raven_art()
    art.save(OUT / 'raven_art.png')
    sc = scene()
    sc.save(OUT / 'scene.png')
    app_background(sc, art).save(OUT / 'app_bg.jpg', quality=90, optimize=True)
    return OUT


def app_background(sc, art, w=1280, h=720):
    """Backdrop of the app window: the scene with the raven to the right of the side panel."""
    bg = sc.resize((w, h), Image.LANCZOS).convert('RGBA')
    side = 560
    bird = art.resize((side, side), Image.LANCZOS)
    bg.alpha_composite(bird, (800 - side // 2, 410 - side // 2))
    return bg.convert('RGB')


if __name__ == '__main__':
    print(build())
