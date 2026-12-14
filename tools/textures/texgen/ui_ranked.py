"""Ranked / Duel UI art: 16 rank emblems, two mode cards, small HUD icons.

Emblems are built on a 256-unit grid (canvas 1024 px = 4x), part by part from back to front.
Each part is a PIL mask shaded as bevelled metal / enamel / iridescent material with its own dark
outline, so overlapping parts stay readable at 48 px. Tiers I-III are shown by 1-3 stars under the
emblem; tier III also gets extra ornament. No text anywhere (the game draws all labels).
All content is procedural and original; fixed seeds.
"""
import math

import numpy as np
from PIL import Image, ImageDraw

from .core import hexcol, linear_to_srgb, lerp, smoothstep, normalize01, blur, spectral_noise, _ensure_dir
from .ui_icons import Canvas, _fill, ellipsoid
from .ui_phase2 import _save, _mm, _star, _glyph, _mask

N = 1024          # emblem canvas (4x of 256)
G = 0.9           # design scale: the 256-unit design is drawn at 90 % around the centre -> ~12 px margin
S = N / 256.0 * G  # px per unit
O = N / 2 - 128 * S  # px offset so unit (128,128) is the canvas centre
LIGHT = np.array([-0.5, -0.7, 0.55], np.float32)
LIGHT /= np.linalg.norm(LIGHT)
HALF = (LIGHT + np.array([0, 0, 1], np.float32))
HALF /= np.linalg.norm(HALF)

RANKS = ['novice_1', 'novice_2', 'novice_3', 'silver_1', 'silver_2', 'silver_3', 'gold_1', 'gold_2', 'gold_3',
         'pro_1', 'pro_2', 'pro_3', 'grandmaster_1', 'grandmaster_2', 'grandmaster_3', 'elite']


# --------------------------------------------------------------------------- mask helpers
def M(fn):
    im = Image.new('L', (N, N), 0)
    fn(ImageDraw.Draw(im))
    return np.asarray(im, np.float32) / 255.0


def P(v):
    return v * S + O


def U(pts):
    return [(P(x), P(y)) for x, y in pts]


def star(d, cx, cy, r, val, k=5, inner=0.45, rot=-math.pi / 2):
    _star(d, 1.0, P(cx), P(cy), r * S, val, k=k, inner=inner, rot=rot)


def mirror(m):
    """Mirror about the vertical centre line and union."""
    return np.maximum(m, m[:, ::-1])


def circle(d, cx, cy, r, val=255):
    d.ellipse([P(cx - r), P(cy - r), P(cx + r), P(cy + r)], fill=val)


def feather_poly(bx, by, ang, length, width, curl=0.0):
    """Leaf-shaped feather from base (bx,by) toward angle ang (radians, image coords)."""
    ux, uy = math.cos(ang), math.sin(ang)
    px, py = -uy, ux
    l_pts, r_pts = [], []
    for i in range(17):
        t = i / 16
        w = width * 0.5 * (math.sin(math.pi * min(1.0, t * 1.08)) ** 0.7) * (1 - 0.25 * t)
        bend = curl * length * t * t
        cx, cy = bx + ux * length * t + px * bend, by + uy * length * t + py * bend
        l_pts.append((cx + px * w, cy + py * w))
        r_pts.append((cx - px * w, cy - py * w))
    return l_pts + r_pts[::-1]


def wing(d, sx, sy, span, rise, n, flen0, flen1, fw, a_in, a_out, covert=True):
    """Heraldic wing on the RIGHT side (mirror for the left). Feathers hang from an arm that runs
    from the shoulder (sx,sy) outward and up; inner feathers point down, tip feathers point out/up."""
    ex, ey = sx + span, sy - rise
    for i in range(n):
        t = i / (n - 1)
        bx = sx + (ex - sx) * (0.15 + 0.85 * t)
        by = sy + (ey - sy) * (0.15 + 0.85 * t) + math.sin(math.pi * t) * -6
        ang = a_in + (a_out - a_in) * t
        ln = flen0 + (flen1 - flen0) * t ** 0.8
        d.polygon(U(feather_poly(bx, by, ang, ln, fw, curl=-0.08)), fill=255)
    if covert:
        d.polygon(U([(sx - 4, sy - 10), (ex - 2, ey - 6), (ex + 4, ey + 6), (sx + span * 0.55, sy + 22),
                     (sx, sy + 26)]), fill=255)


def gaps(d, sx, sy, span, rise, n, flen0, flen1, a_in, a_out, w=1.4):
    """Dark separation lines between wing feathers (drawn as 0 into a mask copy)."""
    ex, ey = sx + span, sy - rise
    for i in range(n):
        t = (i + 0.5) / (n - 1)
        if t > 1:
            break
        bx = sx + (ex - sx) * (0.15 + 0.85 * t)
        by = sy + (ey - sy) * (0.15 + 0.85 * t) + math.sin(math.pi * t) * -6
        ang = a_in + (a_out - a_in) * t
        ln = (flen0 + (flen1 - flen0) * t ** 0.8) * 0.85
        d.line([(P(bx), P(by)), (P(bx + math.cos(ang) * ln), P(by + math.sin(ang) * ln))],
               fill=255, width=int(w * S))


def heater(cx, y0, w, h, peak=0.0):
    """Heater shield outline: flat-ish top (optional centre peak), straight sides, curved point."""
    right = []
    for i in range(25):
        t = i / 24
        y = y0 + h * t
        k = max(0.0, (t - 0.32) / 0.68)
        x = cx + w / 2 * (1 - k ** 2.0) ** 0.75
        right.append((x, y))
    left = [(2 * cx - x, y) for x, y in right[::-1]]
    top = [(cx - w / 2, y0), (cx, y0 - peak), (cx + w / 2, y0)]
    return top[1:] + right[1:] + left[:-1] + top[:1]


def crest(cx, cy, r, k=8, inner=0.86, rot=-math.pi / 2):
    """Scalloped / pointed crest outline (rounded star)."""
    pts = []
    for i in range(k * 8):
        a = rot + 2 * math.pi * i / (k * 8)
        f = 0.5 + 0.5 * math.cos(a * k - rot * k)
        rr = r * (inner + (1 - inner) * f ** 3)
        pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
    return pts


# --------------------------------------------------------------------------- materials
def _normals(mask, bevel):
    h = blur(mask, bevel * S, wrap=False)
    h = np.minimum(h, mask * 2.0)       # keep the bevel inside the shape
    gy, gx = np.gradient(h)
    k = bevel * S * 1.6
    nx, ny = -gx * k, -gy * k
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + 1.0)
    return nx * inv, ny * inv, inv


def metal(mask, dark, mid, light, bevel=5.0, spec=0.9, shin=24, sheen=0.35):
    nx, ny, nz = _normals(mask, bevel)
    ndl = np.clip(nx * LIGHT[0] + ny * LIGHT[1] + nz * LIGHT[2], 0, 1)
    sp = np.clip(nx * HALF[0] + ny * HALF[1] + nz * HALF[2], 0, 1) ** shin * spec
    Y = np.linspace(0, 1, N, dtype=np.float32)[:, None]
    X = np.linspace(0, 1, N, dtype=np.float32)[None, :]
    band = smoothstep(0.05, 0.0, np.abs((X + Y) - 0.95)) * sheen     # polished diagonal sheen
    t = np.clip(0.15 + 0.75 * ndl + band - 0.35 * (Y - 0.5), 0, 1.2)
    col = np.where((t < 0.55)[..., None], lerp(dark, mid, np.clip(t / 0.55, 0, 1)),
                   lerp(mid, light, np.clip((t - 0.55) / 0.45, 0, 1)))
    return col + sp[..., None]


def enamel(mask, top, bot, y0, y1, bevel=3.0, spec=0.5):
    nx, ny, nz = _normals(mask, bevel)
    ndl = np.clip(nx * LIGHT[0] + ny * LIGHT[1] + nz * LIGHT[2], 0, 1)
    Y = ((np.arange(N, dtype=np.float32)[:, None] - O) / S - y0) / max(1.0, y1 - y0)
    base = lerp(hexcol(top), hexcol(bot), np.clip(Y, 0, 1))
    sp = np.clip(nx * HALF[0] + ny * HALF[1] + nz * HALF[2], 0, 1) ** 40 * spec
    return base * (0.55 + 0.75 * ndl / LIGHT[2] * 0.6)[..., None] + sp[..., None]


def iridescent(mask, bevel=5.0, phase=0.0, sat=0.75, bright=1.0):
    nx, ny, nz = _normals(mask, bevel)
    ndl = np.clip(nx * LIGHT[0] + ny * LIGHT[1] + nz * LIGHT[2], 0, 1)
    Y, X = np.mgrid[0:N, 0:N].astype(np.float32) / N
    t = phase + 0.9 * (X * 0.6 + Y * 0.8) + 0.6 * nx - 0.4 * ny
    pal = 0.5 + 0.5 * np.cos(2 * math.pi * (t[..., None] + np.array([0.0, 0.33, 0.67], np.float32)))
    pal = lerp(np.full(3, 0.75, np.float32), pal, sat)
    lin = pal ** 2.2
    sp = np.clip(nx * HALF[0] + ny * HALF[1] + nz * HALF[2], 0, 1) ** 30 * 1.1
    return lin * (0.35 + 1.0 * ndl)[..., None] * bright + sp[..., None]


def put(cv, mask, rgb, outline='#0b0a10', ow=3.2, oa=0.95):
    """Outline (dilated, dark) then the shaded fill."""
    if ow > 0:
        o = smoothstep(0.03, 0.3, blur(mask, ow * S * 0.55, wrap=False))
        cv.over(_fill(cv, hexcol(outline)), np.maximum(o, mask) * oa)
    cv.over(np.clip(rgb, 0, 4), mask)


def glow(cv, mask, col, sigma, amount):
    g = blur(mask, sigma * S, wrap=False)
    cv.over(_fill(cv, hexcol(col)), np.clip(g * amount, 0, 1))


def gem(cv, cx, cy, r, col, outline='#100818'):
    o = M(lambda d: circle(d, cx, cy, r + 2.2))
    cv.over(_fill(cv, hexcol(outline)), o)
    rgb, a, _, _ = ellipsoid(cv, P(cx), P(cy), r * S, r * S, hexcol(col), spec=1.4, shin=50, amb=0.45, rim=0.6)
    cv.over(rgb, a)
    rgb, a, _, _ = ellipsoid(cv, P(cx - r * 0.35), P(cy - r * 0.4), r * 0.28 * S, r * 0.2 * S,
                             np.array([1.0, 1.0, 1.0], np.float32), amb=1.0, spec=0)
    cv.over(rgb, a * 0.8)


def tier_stars(cv, tier, fill_top, fill_bot, y=224, r=21.0, gap=42):
    xs = [128 + (i - (tier - 1) / 2) * gap for i in range(tier)]
    m = M(lambda d: [star(d, x, y, r, 255, inner=0.47) for x in xs])
    mo = M(lambda d: [star(d, x, y, r + 6.5, 255, inner=0.52) for x in xs])
    cv.over(_fill(cv, hexcol('#0a0810')), mo)
    put(cv, m, metal(m, hexcol(fill_bot), hexcol(fill_top), hexcol('#ffffff'), bevel=2.0, spec=0.6), ow=0)


# --------------------------------------------------------------------------- symbols
def feather_symbol(d, cx, cy, length, width, ang=-math.pi / 2 - 0.55):
    bx = cx - math.cos(ang) * length * 0.5
    by = cy - math.sin(ang) * length * 0.5
    d.polygon(U(feather_poly(bx, by, ang, length, width, curl=0.06)), fill=255)


def feather_cuts(d, cx, cy, length, width, ang=-math.pi / 2 - 0.55, val=0):
    """Quill + two barb notches cut into the feather symbol."""
    bx = cx - math.cos(ang) * length * 0.5
    by = cy - math.sin(ang) * length * 0.5
    ux, uy = math.cos(ang), math.sin(ang)
    d.line([(P(bx - ux * 6), P(by - uy * 6)), (P(bx + ux * length * 0.85), P(by + uy * length * 0.85))],
           fill=val, width=int(2.6 * S))
    px, py = -uy, ux
    for t, side in ((0.45, 1), (0.62, -1)):
        x0, y0 = bx + ux * length * t, by + uy * length * t
        d.line([(P(x0), P(y0)), (P(x0 + px * side * width * 0.6 + ux * 7), P(y0 + py * side * width * 0.6 + uy * 7))],
               fill=val, width=int(2.2 * S))


def eagle_symbol(d, cx, cy, sc):
    """Small frontal eagle: head, spread wings, tail fan (heraldic)."""
    for side in (-1, 1):
        for i in range(4):
            a = math.radians(-35 + i * 22)
            bx, by = cx + side * 6 * sc, cy - 4 * sc + i * 3 * sc
            ln = (26 - i * 3) * sc
            ang = math.pi - a if side < 0 else a
            d.polygon(U(feather_poly(bx, by, ang, ln, 9 * sc)), fill=255)
    d.ellipse([P(cx - 8 * sc), P(cy - 10 * sc), P(cx + 8 * sc), P(cy + 16 * sc)], fill=255)
    circle(d, cx, cy - 15 * sc, 6.5 * sc)
    d.polygon(U([(cx + 4 * sc, cy - 17 * sc), (cx + 12 * sc, cy - 14 * sc), (cx + 4 * sc, cy - 11 * sc)]), fill=255)
    d.polygon(U([(cx - 7 * sc, cy + 12 * sc), (cx + 7 * sc, cy + 12 * sc), (cx + 11 * sc, cy + 26 * sc),
                 (cx, cy + 22 * sc), (cx - 11 * sc, cy + 26 * sc)]), fill=255)


def phoenix_symbol(d, cx, cy, sc):
    """Rising phoenix: raised flame-wings, slim body, head with crest, flame tail."""
    for side in (-1, 1):
        for i in range(5):
            a = -math.pi / 2 + side * (0.25 + i * 0.27)
            bx, by = cx + side * 5 * sc, cy - 2 * sc + i * 2.5 * sc
            ln = (44 - i * 6) * sc
            d.polygon(U(feather_poly(bx, by, a, ln, 10 * sc, curl=side * 0.12)), fill=255)
    d.ellipse([P(cx - 7 * sc), P(cy - 12 * sc), P(cx + 7 * sc), P(cy + 16 * sc)], fill=255)
    circle(d, cx, cy - 17 * sc, 6 * sc)
    for i, a in enumerate((-2.0, -1.75, -1.5)):
        d.polygon(U(feather_poly(cx - 1 * sc, cy - 20 * sc, a, (11 - i * 2) * sc, 4 * sc)), fill=255)
    d.polygon(U([(cx + 4 * sc, cy - 19 * sc), (cx + 12 * sc, cy - 16 * sc), (cx + 4 * sc, cy - 13 * sc)]), fill=255)
    for i, a in enumerate((math.pi / 2 - 0.45, math.pi / 2, math.pi / 2 + 0.45)):
        d.polygon(U(feather_poly(cx, cy + 12 * sc, a, (30 - abs(i - 1) * 8) * sc, 9 * sc, curl=0.25 * (i - 1))), fill=255)


def crown(d, cx, by, w, h, points=5):
    pts = [(cx - w / 2, by)]
    for i in range(points * 2 - 1):
        t = i / (points * 2 - 2)
        x = cx - w / 2 + w * t
        y = by - h if i % 2 == 0 else by - h * 0.45
        pts.append((x, y))
    pts.append((cx + w / 2, by))
    d.polygon(U(pts), fill=255)
    d.rectangle([P(cx - w / 2), P(by - 2), P(cx + w / 2), P(by + 7)], fill=255)
    for i in range(points):
        t = i / (points - 1)
        circle(d, cx - w / 2 + w * t, by - h - 3, 4.2)


def laurel(d, cx, cy, r, a0=105, a1=250, n=9, leaf=17, side=1):
    """Leaves along an arc (left side; mirror for right)."""
    d.arc([P(cx - r), P(cy - r), P(cx + r), P(cy + r)], a0, a1, fill=255, width=int(3 * S))
    for i in range(n):
        a = math.radians(a0 + (a1 - a0) * (i + 0.5) / n)
        x, y = cx + r * math.cos(a), cy + r * math.sin(a)
        tang = a + math.pi / 2          # pointing along the arc toward the top
        for off in (-0.55, 0.55):
            d.polygon(U(feather_poly(x, y, tang + off, leaf * (0.75 + 0.25 * (i / n)), leaf * 0.5)), fill=255)


# --------------------------------------------------------------------------- families
BRONZE = (hexcol('#3a1e0c'), hexcol('#a8682e'), hexcol('#ffd8a0'))
SILVER = (hexcol('#3a4250'), hexcol('#aeb8c6'), hexcol('#ffffff'))
GOLD = (hexcol('#4a2a04'), hexcol('#e0a020'), hexcol('#fff4b8'))
DARKGOLD = (hexcol('#2a1604'), hexcol('#b47a18'), hexcol('#ffe08a'))
BLACKSTEEL = (hexcol('#050508'), hexcol('#26262e'), hexcol('#9a9aac'))


def novice(cv, tier):
    cx, cy = 128, 112
    if tier == 3:   # small notched outer rim
        m = M(lambda d: d.polygon(U(crest(cx, cy, 98, k=16, inner=0.93)), fill=255))
        put(cv, m, metal(m, *BRONZE, bevel=3))
    ring = M(lambda d: circle(d, cx, cy, 88))
    put(cv, ring, metal(ring, *BRONZE, bevel=6))
    field = M(lambda d: circle(d, cx, cy, 68))
    # wood grain field
    n = normalize01(spectral_noise(N, N, 9101, beta=3.0, stretch=(8.0, 1.0)))
    Y = (cv.Y - O) / S
    grain = 0.5 + 0.5 * np.sin(Y * 0.55 + n * 9.0)
    wood = lerp(hexcol('#4a2810'), hexcol('#8a5228'), grain[..., None] * 0.7 + 0.15)
    nx, ny, nz = _normals(field, 4)
    shade = np.clip(0.55 + 0.8 * (nx * LIGHT[0] + ny * LIGHT[1]), 0.2, 1.3)
    cv.over(_fill(cv, hexcol('#120804')), smoothstep(0.0, 0.25, blur(field, 6, wrap=False)) * 0.9)
    cv.over(wood * shade[..., None], field)
    if tier >= 2:   # inner bronze bead ring
        bead = M(lambda d: [circle(d, cx + 60 * math.cos(a), cy + 60 * math.sin(a), 3.4)
                            for a in np.linspace(0, 2 * math.pi, 24, endpoint=False)])
        put(cv, bead, metal(bead, *BRONZE, bevel=1.5), ow=1.2)
    fm = M(lambda d: feather_symbol(d, cx, cy, 96, 34))
    cuts = M(lambda d: feather_cuts(d, cx, cy, 96, 34, val=255))
    put(cv, fm, enamel(fm, '#fffaf0', '#d8c8a8', cy - 48, cy + 48, bevel=3), outline='#1a0c04', ow=3.0)
    cv.over(_fill(cv, hexcol('#6a4a2a')), cuts * fm * 0.85)
    tier_stars(cv, tier, '#ffd8a0', '#8a5020', y=222)


def _shield_family(cv, tier, mat, field_top, field_bot, wing_scale, gem_col=None, sym='feather'):
    cx = 128
    # wings
    span = 62 * wing_scale
    nf = 6 if tier < 3 else 7
    wargs = (cx + 22, 104, span, 30 * wing_scale, nf, 34 * wing_scale, 58 * wing_scale, 17, 1.55, -0.35)
    w = mirror(M(lambda d: wing(d, *wargs)))
    gp = mirror(M(lambda d: gaps(d, *(wargs[:7] + wargs[8:]))))
    put(cv, w, metal(w, *mat, bevel=3.5, sheen=0.2))
    cv.over(_fill(cv, hexcol('#0b0a10')), gp * w * 0.8)
    # shield
    sh = heater(cx, 52, 112, 152, peak=8)
    m = M(lambda d: d.polygon(U(sh), fill=255))
    put(cv, m, metal(m, *mat, bevel=7))
    fi = M(lambda d: d.polygon(U(heater(cx, 66, 86, 124, peak=5)), fill=255))
    cv.over(_fill(cv, hexcol('#050408')), smoothstep(0.0, 0.3, blur(fi, 5, wrap=False)) * 0.9)
    cv.over(enamel(fi, field_top, field_bot, 60, 190, bevel=4), fi)
    if tier == 3:   # rivets on the rim
        rv = M(lambda d: [circle(d, x, y, 3.6) for x, y in ((cx - 49, 62), (cx + 49, 62), (cx - 50, 110), (cx + 50, 110),
                                                             (cx - 34, 160), (cx + 34, 160))])
        put(cv, rv, metal(rv, *mat, bevel=1.5), ow=1.0)
    if sym == 'feather':
        fm = M(lambda d: feather_symbol(d, cx, 122, 92, 32))
        cuts = M(lambda d: feather_cuts(d, cx, 122, 92, 32, val=255))
        put(cv, fm, metal(fm, *mat, bevel=3), ow=2.6)
        cv.over(_fill(cv, hexcol('#14161e')), cuts * fm * 0.8)
    else:
        em = M(lambda d: eagle_symbol(d, cx, 128, 1.45))
        put(cv, em, metal(em, *mat, bevel=3), ow=2.6)
    if gem_col:
        gem(cv, cx, 54, 13 if tier < 3 else 15, gem_col)
    return m


def silver(cv, tier):
    _shield_family(cv, tier, SILVER, '#24426e', '#0c1830', wing_scale=0.78)
    tier_stars(cv, tier, '#ffffff', '#7a8698', y=224)


def gold(cv, tier):
    _shield_family(cv, tier, GOLD, '#a01828', '#3c0610', wing_scale=0.92, gem_col='#30a0ff', sym='eagle')
    if tier == 3:
        for x in (128 - 44, 128 + 44):
            gem(cv, x, 168, 6.5, '#30a0ff')
    tier_stars(cv, tier, '#fff4b8', '#c08010', y=225)


def pro(cv, tier):
    cx, cy = 128, 116
    lw = M(lambda d: laurel(d, cx, cy + 4, 98, n=8 if tier < 3 else 10, leaf=20))
    lw = mirror(lw)
    put(cv, lw, metal(lw, *DARKGOLD, bevel=2.5, sheen=0.15), outline='#100a02', ow=2.4)
    m = M(lambda d: d.polygon(U(crest(cx, cy, 80, k=6, inner=0.84)), fill=255))
    put(cv, m, metal(m, hexcol('#1a0838'), hexcol('#7a3ad8'), hexcol('#f0d8ff'), bevel=7))
    fi = M(lambda d: d.polygon(U(crest(cx, cy, 60, k=6, inner=0.86)), fill=255))
    cv.over(_fill(cv, hexcol('#06020e')), smoothstep(0.0, 0.3, blur(fi, 5, wrap=False)) * 0.9)
    cv.over(enamel(fi, '#2a3aa8', '#0a0c40', cy - 60, cy + 60, bevel=4), fi)
    em = M(lambda d: eagle_symbol(d, cx, cy + 2, 1.35))
    put(cv, em, metal(em, *DARKGOLD, bevel=3), ow=2.6)
    gem(cv, cx, cy - 72, 12 if tier < 3 else 14, '#3a6aff')
    if tier >= 2:
        for a in (math.radians(150), math.radians(30)):
            gem(cv, cx + 74 * math.cos(a), cy + 74 * math.sin(a), 7, '#b070ff')
    tier_stars(cv, tier, '#f0d8ff', '#7a3ad8', y=225)


def grandmaster(cv, tier):
    cx, cy = 128, 128
    sc = 1.0 if tier < 3 else 1.03
    wargs = (cx + 26, 112, 64 * sc, 46 * sc, 8 if tier < 3 else 9, 30 * sc, 56 * sc, 15, 1.45, -0.75)
    w = mirror(M(lambda d: wing(d, *wargs)))
    gp = mirror(M(lambda d: gaps(d, *(wargs[:7] + wargs[8:]))))
    put(cv, w, metal(w, *BLACKSTEEL, bevel=3.5, sheen=0.25), outline='#000000')
    # crimson feather tips
    tips = w * smoothstep(70, 104, np.abs((cv.X - O) / S - 128)) * 0.7
    cv.over(_fill(cv, hexcol('#8a0612')), tips)
    cv.over(_fill(cv, hexcol('#000000')), gp * w * 0.85)
    m = M(lambda d: d.polygon(U(heater(cx, 72, 100, 140, peak=0)), fill=255))
    m = np.maximum(m, M(lambda d: d.polygon(U(crest(cx, 128, 62, k=4, inner=0.8, rot=-math.pi / 4)), fill=255)))
    put(cv, m, metal(m, hexcol('#1a0004'), hexcol('#b01020'), hexcol('#ffb0b0'), bevel=7), outline='#000000')
    fi = M(lambda d: d.polygon(U(heater(cx, 86, 76, 112, peak=0)), fill=255))
    cv.over(_fill(cv, hexcol('#000000')), smoothstep(0.0, 0.3, blur(fi, 5, wrap=False)) * 0.9)
    cv.over(enamel(fi, '#26262e', '#050508', 80, 200, bevel=4), fi)
    em = M(lambda d: eagle_symbol(d, cx, 140, 1.4))
    put(cv, em, metal(em, hexcol('#3a0006'), hexcol('#e02030'), hexcol('#ffd0c0'), bevel=3), outline='#000000', ow=2.4)
    cr = M(lambda d: crown(d, cx, 64, 70, 30))
    put(cv, cr, metal(cr, *GOLD, bevel=3), outline='#120800')
    gem(cv, cx, 56, 6, '#ff2030')
    if tier == 3:
        for x in (cx - 22, cx + 22):
            gem(cv, x, 58, 4.5, '#ff2030')
    tier_stars(cv, tier, '#ffd0c0', '#c01020', y=226)


def elite(cv):
    cx, cy = 128, 128
    # aura: soft radial glow + rays
    Y, X = (cv.Y - O) / S - cy, (cv.X - O) / S - cx
    rr = np.sqrt(X * X + Y * Y)
    ang = np.arctan2(Y, X)
    rays = (0.5 + 0.5 * np.cos(ang * 16)) ** 6
    aura = smoothstep(116, 40, rr) * (0.45 + 0.55 * rays) * smoothstep(20, 60, rr)
    pal = 0.5 + 0.5 * np.cos(2 * math.pi * ((ang / (2 * math.pi))[..., None] * 2 + np.array([0.0, 0.33, 0.67])))
    cv.over((pal ** 2.2 * 0.6 + 0.4).astype(np.float32), np.clip(aura * 0.85, 0, 1))
    # wings of the phoenix crest
    wargs = (cx + 24, 120, 64, 46, 9, 32, 58, 16, 1.3, -0.95)
    w = mirror(M(lambda d: wing(d, *wargs)))
    gp = mirror(M(lambda d: gaps(d, *(wargs[:7] + wargs[8:]))))
    put(cv, w, iridescent(w, bevel=3.5, phase=0.1), outline='#0a0418')
    cv.over(_fill(cv, hexcol('#0a0418')), gp * w * 0.7)
    m = M(lambda d: d.polygon(U(crest(cx, cy, 70, k=8, inner=0.8)), fill=255))
    put(cv, m, iridescent(m, bevel=7, phase=0.55), outline='#0a0418')
    fi = M(lambda d: circle(d, cx, cy, 52))
    cv.over(_fill(cv, hexcol('#04020c')), smoothstep(0.0, 0.3, blur(fi, 5, wrap=False)) * 0.9)
    cv.over(enamel(fi, '#1a1048', '#04020e', cy - 52, cy + 52, bevel=4), fi)
    ph = M(lambda d: phoenix_symbol(d, cx, cy + 4, 1.05))
    glow(cv, ph * fi, '#ffb040', 5, 1.6)
    put(cv, ph * fi, metal(ph, hexcol('#a02000'), hexcol('#ffa020'), hexcol('#fffbe0'), bevel=2.5), outline='#200400', ow=1.6)
    cr = M(lambda d: crown(d, cx, 62, 78, 34))
    glow(cv, cr, '#fff0c0', 6, 1.0)
    put(cv, cr, iridescent(cr, bevel=3, phase=0.3, sat=0.45, bright=1.25), outline='#0a0418')
    gem(cv, cx, 52, 7, '#ff60ff')
    for x in (cx - 26, cx + 26):
        gem(cv, x, 56, 5, '#60e0ff')
    # sparkles
    sp = M(lambda d: [star(d, x, y, r, 255, k=4, inner=0.18) for x, y, r in
                      ((40, 60, 9), (216, 70, 11), (30, 176, 7), (226, 188, 8), (128, 236, 10))])
    cv.over(_fill(cv, hexcol('#ffffff')), sp)


def emblem(path, rid):
    cv = Canvas(N)
    fam, _, t = rid.partition('_')
    tier = int(t) if t else 1
    {'novice': novice, 'silver': silver, 'gold': gold, 'pro': pro, 'grandmaster': grandmaster}.get(
        fam, lambda c, _t: elite(c))(cv, tier)
    _save(path, cv, 256, shadow_off=(2, 3), shadow_blur=2.5, shadow_a=0.4)


def _ranks(out):
    for rid in RANKS:
        emblem(f'{out}/ui/ranks/{rid}.png', rid)


# --------------------------------------------------------------------------- mode cards
def bird_sil(d, x, y, sz, facing=1, phase=0.0, val=255):
    """Flying bird silhouette in profile, wings raised (attack pose). facing=+1 -> heading right.
    Body, head, hooked beak, fanned tail; each wing is a fan of primaries from the shoulder.
    phase (0..1) opens the wings from half-raised to fully raised."""
    f = facing
    q = sz / 100.0

    def pt(u, v):
        return (x + f * u * q, y + v * q)

    def fpoly(bu, bv, ang, ln, wd, curl=0.0):
        a = ang if f > 0 else math.pi - ang
        return [(px, py) for px, py in feather_poly(x + f * bu * q, y + bv * q, a, ln * q, wd * q, curl * f)]
    # body (teardrop) + head + beak + tail
    d.polygon([pt(-34, 2), pt(-10, -9), pt(22, -11), pt(36, -6), pt(40, 2), pt(20, 10), pt(-10, 9)], fill=val)
    d.ellipse([min(pt(30, -16)[0], pt(50, 4)[0]), y - 16 * q, max(pt(30, -16)[0], pt(50, 4)[0]), y + 4 * q], fill=val)
    d.polygon([pt(48, -9), pt(62, -4), pt(56, 0), pt(48, 0)], fill=val)
    for k, ang in enumerate((math.radians(172), math.radians(186), math.radians(160))):
        d.polygon(fpoly(-30, 2 + k * 2, ang, 34 - k * 4, 12), fill=val)
    # wings: far wing (slightly ahead, thinner) then near wing
    open_ = 0.75 + 0.25 * math.sin(phase)
    for wing_i, (su, sv, sc, shade) in enumerate(((6, -8, 0.82, 1.0), (-2, -6, 1.0, 1.0))):
        v = int(val * shade)
        a0 = math.radians(-78 - 12 * open_)      # leading primaries: up and forward-ish
        a1 = math.radians(-148 + 8 * open_)     # trailing secondaries: back
        for i in range(7):
            t = i / 6
            ang = a0 + (a1 - a0) * t
            ln = (74 - 30 * t ** 1.3) * sc
            bu = su - 14 * t * sc
            d.polygon(fpoly(bu, sv - 4 * (1 - t), ang, ln, 25 * sc, curl=-0.05), fill=v)
        d.polygon([pt(su + 10, sv + 6), pt(su + 2, sv - 30 * sc), pt(su - 26 * sc, sv - 24 * sc), pt(su - 24 * sc, sv + 6)], fill=v)


def _card_base(W, H, top, mid, bot, seed):
    Y = np.linspace(0, 1, H, dtype=np.float32)[:, None, None]
    sky = np.where(Y < 0.5, lerp(hexcol(top), hexcol(mid), Y / 0.5), lerp(hexcol(mid), hexcol(bot), (Y - 0.5) / 0.5))
    sky = np.broadcast_to(sky, (H, W, 3)).copy()
    n = normalize01(spectral_noise(H, W, seed, beta=3.2, stretch=(3.0, 1.0)))
    return sky, n


def _card_save(path, rgb):
    _ensure_dir(path)
    out = linear_to_srgb(np.clip(rgb, 0, 1))
    Image.fromarray((out * 255 + 0.5).astype(np.uint8), 'RGB').save(path, format='JPEG', quality=92, subsampling=0, optimize=True)


def _sil_layer(W, H, draw, ss=3):
    im = Image.new('L', (W * ss, H * ss), 0)
    draw(ImageDraw.Draw(im), ss)
    return np.asarray(im.resize((W, H), Image.BOX), np.float32) / 255.0


def _bottom_calm(rgb, H, start=0.62, depth=0.72):
    Y = np.linspace(0, 1, H, dtype=np.float32)[:, None, None]
    k = smoothstep(start - 0.06, start + 0.12, Y)
    return rgb * (1 - k * depth) + hexcol('#04060c') * k * depth * 0.5


def ranked_card(path, W=640, H=360):
    sky, n = _card_base(W, H, '#05081a', '#1a1030', '#06060e', 7301)
    Y, X = np.mgrid[0:H, 0:W].astype(np.float32)
    # arena lights: two cones from top
    rgb = sky.copy()
    for lx, col in ((W * 0.28, '#3c8cff'), (W * 0.72, '#ff4646')):
        dx = (X - lx) / (40 + Y * 0.9)
        cone = np.exp(-dx * dx * 1.6) * smoothstep(H * 0.9, 0, Y) * (0.55 + 0.45 * n)
        rgb += hexcol(col) * cone[..., None] * 0.55
    c = np.exp(-(((X - W / 2) / 120) ** 2 + ((Y - H * 0.38) / 90) ** 2))
    rgb += hexcol('#ffe0a0') * c[..., None] * 0.5
    # clouds / haze
    rgb += hexcol('#8090c0') * (smoothstep(0.55, 0.9, n) * 0.12 * smoothstep(H * 0.7, 0, Y))[..., None]
    # flocks
    rr = np.random.default_rng(7302)

    def flock(side):
        def dr(d, ss):
            # V formation pointing at the centre: leader in front, wingmen behind and smaller
            slots = [(0.36, 0.40, 1.25), (0.26, 0.24, 0.9), (0.25, 0.55, 0.95), (0.16, 0.13, 0.7), (0.15, 0.63, 0.75),
                     (0.08, 0.05, 0.55), (0.07, 0.36, 0.6), (0.05, 0.72, 0.55)]
            for fx, fy, k in slots:
                fx += rr.uniform(-0.015, 0.015)
                fy += rr.uniform(-0.02, 0.02)
                x = (fx if side < 0 else 1 - fx) * W
                bird_sil(d, x * ss, (fy * 0.85 + 0.12) * H * ss, 95 * k * ss, facing=-side, phase=rr.uniform(0, 6.28))
        return dr
    for side, col, rim in ((-1, '#0a1e48', '#8cc4ff'), (1, '#480a0e', '#ffa0a0')):
        m = _sil_layer(W, H, flock(side))
        rimm = np.clip(m - np.roll(m, (1, side), (0, 1)), 0, 1)
        rgb = rgb * (1 - m[..., None]) + hexcol(col) * m[..., None]
        rgb += hexcol(rim) * rimm[..., None] * 0.9
    # crossed feathers in the centre
    def cross(d, ss):
        for a in (-0.78, 0.78):
            ang = -math.pi / 2 + a
            cx, cy, L = W / 2, H * 0.4, 150
            bx, by = cx - math.cos(ang) * L / 2, cy - math.sin(ang) * L / 2
            d.polygon([(px * ss, py * ss) for px, py in feather_poly(bx, by, ang, L, 34)], fill=255)
    fm = _sil_layer(W, H, cross)
    gl = blur(fm, 10, wrap=False)
    rgb += hexcol('#ffd070') * np.clip(gl * 1.4, 0, 1)[..., None] * 0.7
    shade = lerp(hexcol('#fff6d0'), hexcol('#d08a20'), np.clip((Y - H * 0.22) / (H * 0.38), 0, 1)[..., None])
    rgb = rgb * (1 - fm[..., None]) + shade * fm[..., None]
    qm = _sil_layer(W, H, lambda d, ss: [d.line([((W / 2 - math.cos(-math.pi / 2 + a) * 70) * ss, (H * 0.4 - math.sin(-math.pi / 2 + a) * 70) * ss),
                                                  ((W / 2 + math.cos(-math.pi / 2 + a) * 62) * ss, (H * 0.4 + math.sin(-math.pi / 2 + a) * 62) * ss)],
                                                 fill=255, width=2 * ss) for a in (-0.78, 0.78)])
    rgb = rgb * (1 - qm[..., None] * 0.7) + hexcol('#6a3a08') * qm[..., None] * 0.7
    # vignette + calm bottom
    v = ((X / W - 0.5) ** 2 * 1.4 + (Y / H - 0.45) ** 2)
    rgb *= (1 - np.clip(v * 1.1, 0, 0.6))[..., None]
    _card_save(path, _bottom_calm(rgb, H))


def duel_card(path, W=640, H=360):
    sky, n = _card_base(W, H, '#1a1440', '#c0482a', '#ffb060', 7401)
    Y, X = np.mgrid[0:H, 0:W].astype(np.float32)
    rgb = sky
    # sun low on the horizon
    sd = np.sqrt((X - W / 2) ** 2 + (Y - H * 0.6) ** 2)
    rgb = rgb + hexcol('#fff0b0') * (smoothstep(46, 40, sd) + np.exp(-sd / 70) * 0.5)[..., None]
    # streaky dusk clouds
    cl = smoothstep(0.5, 0.85, n) * smoothstep(H * 0.65, H * 0.1, Y)
    rgb = lerp(rgb, hexcol('#5a1a3a') * 0.8 + rgb * 0.25, (cl * 0.7)[..., None])
    rgb += hexcol('#ffc080') * (smoothstep(0.82, 0.95, n) * smoothstep(H * 0.62, H * 0.3, Y) * 0.35)[..., None]
    # ridge silhouettes
    xs = np.arange(W, dtype=np.float32)
    r1 = H * 0.66 + 18 * np.sin(xs / 90 + 1.0) + 10 * np.sin(xs / 31) + 30 * np.abs((xs - W / 2) / W) * 2
    m1 = smoothstep(-1, 1, Y - r1[None, :])
    rgb = lerp(rgb, hexcol('#2a0e20'), m1[..., None])
    r2 = H * 0.76 + 12 * np.sin(xs / 60 + 2.5) + 6 * np.sin(xs / 17)
    m2 = smoothstep(-1, 1, Y - r2[None, :])
    rgb = lerp(rgb, hexcol('#0c0410'), m2[..., None])
    # two birds facing each other
    def birds(d, ss):
        bird_sil(d, W * 0.27 * ss, H * 0.40 * ss, 150 * ss, facing=1, phase=1.2)
        bird_sil(d, W * 0.73 * ss, H * 0.40 * ss, 150 * ss, facing=-1, phase=0.3)
    bm = _sil_layer(W, H, birds)
    rim = np.clip(bm - np.roll(bm, (2, 0), (0, 1)), 0, 1)
    rgb = rgb * (1 - bm[..., None]) + hexcol('#0a0410') * bm[..., None]
    rgb += hexcol('#ffb070') * rim[..., None] * 0.8
    # small spark between them
    sp = _sil_layer(W, H, lambda d, ss: _star(d, ss, W / 2, H * 0.33, 16, 255, k=4, inner=0.2))
    rgb += hexcol('#fff4d0') * (blur(sp, 4, wrap=False) * 1.5 + sp)[..., None]
    v = ((X / W - 0.5) ** 2 * 1.2 + (Y / H - 0.45) ** 2)
    rgb *= (1 - np.clip(v * 1.0, 0, 0.55))[..., None]
    _card_save(path, _bottom_calm(rgb, H))


# --------------------------------------------------------------------------- HUD icons (64 px)
def ic_ranked(d, s):
    for side in (-1, 1):   # two spread wings behind the shield
        for i in range(5):
            a = math.radians(-55 + i * 22)
            a = a if side > 0 else math.pi - a
            bx, by = 64 + side * 16, 56 + i * 3
            pts = feather_poly(bx, by, a, 54 - i * 5, 17)
            d.polygon([(x * s, y * s) for x, y in pts], fill=255)
    d.polygon([(x * s, y * s) for x, y in heater(64, 26, 64, 88, peak=5)], fill=0)
    d.polygon([(x * s, y * s) for x, y in heater(64, 33, 50, 72, peak=4)], fill=255)


def ic_duel(d, s):
    for a in (-0.72, 0.72):
        ang = -math.pi / 2 + a
        L = 112
        bx, by = 64 - math.cos(ang) * L / 2, 64 - math.sin(ang) * L / 2
        d.polygon([(x * s, y * s) for x, y in feather_poly(bx, by, ang, L, 30)], fill=255)
    for a in (-0.72, 0.72):   # quills cut
        ang = -math.pi / 2 + a
        d.line([((64 - math.cos(ang) * 58) * s, (64 - math.sin(ang) * 58) * s), ((64 + math.cos(ang) * 40) * s, (64 + math.sin(ang) * 40) * s)],
               fill=0, width=int(3 * s))


def ic_elo(d, s):
    _star(d, s, 64, 68, 58, 255, inner=0.48)
    _star(d, s, 64, 68, 26, 0, inner=0.48)
    _star(d, s, 64, 68, 18, 255, inner=0.48)


def ic_team(d, s):
    d.polygon([(x * s, y * s) for x, y in heater(64, 12, 100, 108, peak=6)], fill=255)
    d.polygon([(x * s, y * s) for x, y in heater(64, 24, 78, 84, peak=4)], fill=0)
    d.polygon([(x * s, y * s) for x, y in heater(64, 30, 66, 72, peak=3)], fill=255)
    pts = feather_poly(44, 92, -math.pi / 2 + 0.6, 66, 22)
    d.polygon([(x * s, y * s) for x, y in pts], fill=0)


def ic_crown(d, s):
    d.polygon([(14 * s, 40 * s), (40 * s, 66 * s), (64 * s, 22 * s), (88 * s, 66 * s), (114 * s, 40 * s),
               (104 * s, 98 * s), (24 * s, 98 * s)], fill=255)
    d.rounded_rectangle([22 * s, 102 * s, 106 * s, 116 * s], radius=3 * s, fill=255)
    for x, y in ((14, 36), (64, 18), (114, 36)):
        d.ellipse([(x - 8) * s, (y - 8) * s, (x + 8) * s, (y + 8) * s], fill=255)
    for x in (44, 64, 84):
        d.ellipse([(x - 5) * s, 80 * s, (x + 5) * s, 90 * s], fill=0)


def round_pip(path, filled, size=32):
    cv = Canvas(512)
    n = cv.n
    if filled:
        o = cv.mask_draw(lambda d: d.ellipse([n * 0.06, n * 0.06, n * 0.94, n * 0.94], fill=255))
        cv.over(_fill(cv, hexcol('#2a1800')), o)
        rgb, a, _, _ = ellipsoid(cv, n / 2, n / 2, n * 0.38, n * 0.38, hexcol('#ffc030'), spec=1.2, shin=30, amb=0.45, rim=0.5)
        cv.over(rgb, a)
    else:
        o = cv.mask_draw(lambda d: d.ellipse([n * 0.06, n * 0.06, n * 0.94, n * 0.94], fill=255))
        cv.over(_fill(cv, hexcol('#d8e0ec')), o)
        i = cv.mask_draw(lambda d: d.ellipse([n * 0.16, n * 0.16, n * 0.84, n * 0.84], fill=255))
        cv.over(_fill(cv, hexcol('#0c1018')), i)
        i2 = cv.mask_draw(lambda d: d.ellipse([n * 0.2, n * 0.2, n * 0.8, n * 0.8], fill=255))
        cv.over(_fill(cv, hexcol('#1c2230')), i2 * smoothstep(n * 0.7, n * 0.2, cv.Y) * 0.8)
    _save(path, cv, size, shadow_off=(1, 1), shadow_blur=1.0, shadow_a=0.5)


def _modes(out):
    d = f'{out}/ui/modes'
    ranked_card(f'{d}/ranked5v5.jpg')
    duel_card(f'{d}/duel.jpg')
    _mm(f'{d}/icon_ranked.png', ic_ranked, '#ffffff', '#a8c8e8', outline_px=2.5)
    _mm(f'{d}/icon_duel.png', ic_duel, '#fff2d0', '#e0a040', outline='#2a1400', outline_px=2.5)
    _mm(f'{d}/elo.png', ic_elo, '#fff6c0', '#e0a010', outline='#3a2400', outline_px=2.5)
    _mm(f'{d}/team_blue.png', ic_team, '#a8d0ff', '#3c8cff', outline='#061a3a', outline_px=2.5)
    _mm(f'{d}/team_red.png', ic_team, '#ffc0c0', '#ff4646', outline='#3a0606', outline_px=2.5)
    _mm(f'{d}/crown.png', ic_crown, '#fff6c0', '#e0a010', outline='#3a2400', outline_px=2.5)
    round_pip(f'{d}/round_win.png', True)
    round_pip(f'{d}/round_empty.png', False)


TEXTURES = {
    'ui/ranks': _ranks,
    'ui/modes': _modes,
}
