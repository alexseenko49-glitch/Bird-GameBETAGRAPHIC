"""Phase 2 (BETA FULL) UI art: new ability icons, combat icons, minimap markers + frame, shop art,
network icons, BETA FULL launcher banner. Same glossy-blue family as ui_icons.py.

All symbols are designed on a 128-unit grid (`s` = pixels per unit on the 4x/8x canvas) and
box-filtered to the output size.
"""
import math

import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

from .core import hexcol, linear_to_srgb, lerp, smoothstep, normalize01, rng, blur, save_image, spectral_noise
from . import ui_icons
from .ui_icons import Canvas, _fill, ellipsoid

FONT = None
WHITE = np.array([1.0, 1.0, 1.0], np.float32)


def _save(path, cv, size, **kw):
    rgb, a = cv.result(size, **kw)
    out = np.dstack([linear_to_srgb(np.clip(rgb, 0, 1)), a])
    save_image(path, Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA'))


def _mask(cv, fn):
    s = cv.n / 128.0
    im = Image.new('L', (cv.n, cv.n), 0)
    fn(ImageDraw.Draw(im), s)
    return np.asarray(im, np.float32) / 255.0


# --------------------------------------------------------------------------- frames
def _frame(cv, shape='square', rim_top='#9fd4ff', rim_bot='#1a4f9a', well_in='#1d4f8f', well_out='#06162e'):
    s = cv.n / 128.0
    X, Y = cv.X / s, cv.Y / s

    def sdf(m, r):
        if shape == 'round':
            return np.sqrt((X - 64) ** 2 + (Y - 64) ** 2) - (64 - m)
        dx = np.maximum(np.abs(X - 64) - (64 - m - r), 0)
        dy = np.maximum(np.abs(Y - 64) - (64 - m - r), 0)
        return np.sqrt(dx * dx + dy * dy) - r
    outer, inner = sdf(4, 22), sdf(12, 15)
    a_out = smoothstep(0.6, -0.6, outer)
    a_in = smoothstep(0.6, -0.6, inner)
    t = (Y - 4) / 120.0
    fr = lerp(hexcol(rim_top), hexcol(rim_bot), smoothstep(0.0, 1.0, t))
    fr = lerp(fr, hexcol('#f0f8ff'), smoothstep(-4.0, -1.0, outer) * (1 - t) * 0.7)
    cv.over(fr, a_out)
    rr = np.sqrt((X - 64) ** 2 + (Y - 58) ** 2) / 70
    cv.over(lerp(hexcol(well_in), hexcol(well_out), smoothstep(0.0, 1.0, rr)), a_in)
    cv.over(_fill(cv, hexcol('#020814')), a_in * smoothstep(-6, 0, inner) * smoothstep(64, 20, Y) * 0.6)
    return a_in, X, Y, sdf


def _frame_finish(path, cv, sym, a_in, X, Y, sdf, glow='#5fc0ff', sym_col=None, size=128):
    g = blur(sym, 5.0 * cv.n / 128, wrap=False)
    cv.over(_fill(cv, hexcol(glow)), np.clip(g * 1.6, 0, 1) * a_in * 0.85)
    cv.over(_fill(cv, WHITE if sym_col is None else sym_col), sym * a_in)
    gl = smoothstep(0.6, -0.6, sdf(13, 14)) * smoothstep(66, 20, Y)
    cv.over(_fill(cv, WHITE), gl * 0.20)
    _save(path, cv, size, shadow_off=(2, 3), shadow_blur=2.5, shadow_a=0.45)


def _framed_icon(path, draw, shape='square', glow='#5fc0ff', sym_col=None, **frame_kw):
    cv = Canvas(512)
    a_in, X, Y, sdf = _frame(cv, shape, **frame_kw)
    _frame_finish(path, cv, _mask(cv, draw), a_in, X, Y, sdf, glow, sym_col)


# --------------------------------------------------------------------------- free-standing glyphs
def _glyph(cv, mask, top, bot, outline='#0a1a33', outline_px=2.0, gloss=0.25):
    s = cv.n / 128.0
    o = smoothstep(0.02, 0.25, blur(mask, outline_px * s, wrap=False))
    cv.over(_fill(cv, hexcol(outline)), o * 0.92)
    Y = cv.Y / s
    cv.over(lerp(hexcol(top), hexcol(bot), smoothstep(10, 118, Y)), mask)
    hl = mask * smoothstep(70, 30, Y) * gloss
    cv.over(_fill(cv, WHITE), hl)


# =========================================================================== ABILITIES (square frame)
def ab_stoop_strike(d, s):
    # steep diving arrow (falcon stoop) ending in an impact burst
    d.polygon([(30 * s, 18 * s), (44 * s, 14 * s), (80 * s, 70 * s), (88 * s, 62 * s), (94 * s, 96 * s),
               (62 * s, 86 * s), (71 * s, 78 * s)], fill=255)
    for i in range(8):
        a = i * math.pi / 4 + 0.2
        r0, r1 = 14, 22 + (i % 2) * 6
        cx, cy = 94, 100
        d.line([((cx + math.cos(a) * r0) * s, (cy + math.sin(a) * r0) * s), ((cx + math.cos(a) * r1) * s, (cy + math.sin(a) * r1) * s)],
               fill=210, width=int(3 * s))
    for x0, y0 in ((22, 34), (16, 48)):
        d.line([(x0 * s, y0 * s), ((x0 + 22) * s, (y0 + 32) * s)], fill=150, width=int(2.5 * s))


def ab_silent_swoop(d, s):
    # swooping arc with an owl-feather (soft fringe) and a muted wave (struck through)
    d.arc([18 * s, -10 * s, 110 * s, 86 * s], 25, 155, fill=255, width=int(7 * s))
    d.polygon([(22 * s, 50 * s), (8 * s, 40 * s), (30 * s, 36 * s)], fill=255)
    for i in range(5):     # soft fringe along the arc (silent feather edge)
        a = math.radians(40 + i * 25)
        x, y = 64 + 46 * math.cos(a), 38 + 46 * math.sin(a)
        d.line([(x * s, y * s), ((x + 4 * math.cos(a)) * s, (y + 8 * math.sin(a)) * s)], fill=200, width=int(2.5 * s))
    for i, r in enumerate((10, 17)):
        d.arc([(64 - r) * s, (98 - r) * s, (64 + r) * s, (98 + r) * s], 200, 340, fill=150 - 30 * i, width=int(3 * s))
    d.line([(46 * s, 112 * s), (82 * s, 84 * s)], fill=255, width=int(4 * s))


def ab_belly_slide(d, s):
    # rounded body sliding on a ground line with speed streaks and spray
    d.ellipse([46 * s, 54 * s, 104 * s, 84 * s], fill=255)
    d.ellipse([92 * s, 56 * s, 112 * s, 74 * s], fill=255)
    d.polygon([(110 * s, 62 * s), (122 * s, 66 * s), (110 * s, 70 * s)], fill=255)
    d.line([(14 * s, 92 * s), (114 * s, 92 * s)], fill=255, width=int(4 * s))
    for y, x0, L in ((58, 16, 22), (68, 10, 30), (78, 18, 22)):
        d.line([(x0 * s, y * s), ((x0 + L) * s, y * s)], fill=180, width=int(3 * s))
    for i in range(6):
        x = 26 + i * 6
        d.ellipse([(x - 2) * s, (100 + (i % 2) * 5 - 2) * s, (x + 2) * s, (100 + (i % 2) * 5 + 2) * s], fill=200)


def ab_beak_bash(d, s):
    # strong beak wedge striking an impact star
    d.polygon([(14 * s, 44 * s), (58 * s, 50 * s), (82 * s, 64 * s), (58 * s, 78 * s), (14 * s, 84 * s)], fill=255)
    d.line([(22 * s, 64 * s), (70 * s, 64 * s)], fill=0, width=int(2.5 * s))
    pts = []
    for i in range(16):
        a = i * math.pi / 8
        r = 26 if i % 2 == 0 else 11
        pts.append(((98 + math.cos(a) * r) * s, (64 + math.sin(a) * r) * s))
    d.polygon(pts, fill=220)
    d.ellipse([90 * s, 56 * s, 106 * s, 72 * s], fill=0)


# =========================================================================== COMBAT (round frame)
def cb_attack(d, s):
    for i in range(3):
        x0 = 34 + i * 18
        d.polygon([((x0 + 4) * s, 22 * s), ((x0 + 9) * s, 24 * s), ((x0 + 4 + 22) * s, 104 * s), ((x0 - 2 + 22) * s, 100 * s)], fill=255)


def cb_charged(d, s):
    d.ellipse([46 * s, 46 * s, 82 * s, 82 * s], fill=255)
    d.arc([24 * s, 24 * s, 104 * s, 104 * s], -80, 200, fill=255, width=int(6 * s))
    a = math.radians(200)
    x, y = 64 + 40 * math.cos(a), 64 + 40 * math.sin(a)
    d.polygon([(x * s, (y - 9) * s), ((x - 9) * s, (y + 6) * s), ((x + 8) * s, (y + 6) * s)], fill=255)
    for i in range(8):
        b = i * math.pi / 4
        d.line([((64 + 22 * math.cos(b)) * s, (64 + 22 * math.sin(b)) * s), ((64 + 30 * math.cos(b)) * s, (64 + 30 * math.sin(b)) * s)],
               fill=170, width=int(3 * s))


def cb_dodge(d, s):
    d.arc([22 * s, 30 * s, 106 * s, 98 * s], 160, 380, fill=255, width=int(7 * s))
    d.polygon([(94 * s, 40 * s), (112 * s, 64 * s), (86 * s, 66 * s)], fill=255)
    for i, a in enumerate((95, 120, 145)):
        r = 42
        x, y = 64 + r * math.cos(math.radians(a)), 64 + 34 * math.sin(math.radians(a))
        d.ellipse([(x - 3) * s, (y - 3) * s, (x + 3) * s, (y + 3) * s], fill=220 - 50 * i)


def _star(d, s, cx, cy, r, val, k=5, inner=0.45, rot=-math.pi / 2):
    pts = []
    for i in range(2 * k):
        a = rot + i * math.pi / k
        rr = r if i % 2 == 0 else r * inner
        pts.append(((cx + rr * math.cos(a)) * s, (cy + rr * math.sin(a)) * s))
    d.polygon(pts, fill=val)


def cb_stun(d, s):
    d.ellipse([22 * s, 52 * s, 106 * s, 84 * s], outline=255, width=int(4 * s))
    _star(d, s, 30, 66, 13, 255)
    _star(d, s, 70, 50, 15, 255)
    _star(d, s, 100, 74, 11, 200)
    d.arc([46 * s, 84 * s, 82 * s, 108 * s], 200, 520, fill=170, width=int(3 * s))


def cb_crit(d, s):
    _star(d, s, 64, 64, 50, 255, k=8, inner=0.55, rot=0.0)
    d.rectangle([58 * s, 34 * s, 70 * s, 72 * s], fill=0)
    d.ellipse([57 * s, 80 * s, 71 * s, 94 * s], fill=0)


# =========================================================================== MINIMAP (64 px, no frame)
def _mm(path, draw, top, bot, outline='#08142a', size=64, outline_px=3.0):
    cv = Canvas(512)
    m = _mask(cv, draw)
    _glyph(cv, m, top, bot, outline, outline_px)
    _save(path, cv, size, shadow_off=(1, 2), shadow_blur=1.5, shadow_a=0.5)


def mm_arrow(d, s):
    d.polygon([(64 * s, 10 * s), (104 * s, 112 * s), (64 * s, 88 * s), (24 * s, 112 * s)], fill=255)


def mm_dot(d, s):
    d.ellipse([30 * s, 30 * s, 98 * s, 98 * s], fill=255)


def mm_hostile(d, s):
    _star(d, s, 64, 64, 50, 255, k=8, inner=0.72, rot=0.0)


def mm_item(d, s):
    _star(d, s, 64, 66, 52, 255, k=4, inner=0.38)
    d.ellipse([46 * s, 48 * s, 82 * s, 84 * s], fill=255)


def mm_nest(d, s):
    d.chord([14 * s, 30 * s, 114 * s, 112 * s], 0, 180, fill=255)
    for x in (44, 64, 84):
        d.ellipse([(x - 12) * s, 44 * s, (x + 12) * s, 76 * s], fill=255)


def mm_water(d, s):
    pts = []
    for i in range(60):
        t = 2 * math.pi * i / 60
        pts.append(((64 + math.sin(t) * math.sin(t / 2) * 46) * s, (70 - math.cos(t) * 56 + 6) * s))
    d.polygon(pts, fill=255)


def minimap_frame(path, S=512):
    """Circular minimap bezel: transparent centre (radius 0.86 of half-size), glossy blue/silver ring,
    compass ticks at the 4 cardinal points (rotate the frame image or ignore if the map rotates)."""
    cv = Canvas(S * 2)
    n = cv.n
    X, Y = cv.X / n * 2 - 1, cv.Y / n * 2 - 1
    r = np.sqrt(X * X + Y * Y)
    px = 2.0 / n
    ring = smoothstep(0.995, 0.995 - px * 2, r) * smoothstep(0.86 - px * 2, 0.86, r)
    t = smoothstep(-1, 1, Y)
    col = lerp(hexcol('#cfe8ff'), hexcol('#123f80'), t)
    band = np.abs(r - 0.93) / 0.065
    col = col * (0.75 + 0.35 * (1 - band ** 2))[..., None]
    cv.over(col, ring)
    for rr_, c in ((0.995, '#04122a'), (0.86, '#04122a'), (0.905, '#8fc8ff')):
        cv.over(_fill(cv, hexcol(c)), smoothstep(px * 3, 0, np.abs(r - rr_)) * 0.9)
    ang = np.arctan2(Y, X)
    for k in range(4):
        a0 = k * math.pi / 2
        d = np.abs(((ang - a0 + math.pi) % (2 * math.pi)) - math.pi)
        tick = smoothstep(0.05, 0.03, d) * smoothstep(0.86, 0.875, r) * smoothstep(0.985, 0.97, r)
        cv.over(_fill(cv, WHITE), tick)
    gl = ring * smoothstep(0.2, -0.8, Y) * 0.3
    cv.over(_fill(cv, WHITE), gl)
    # faint inner shadow on the map area
    cv.over(_fill(cv, hexcol('#000000')), smoothstep(0.70, 0.86, r) * (r < 0.86) * 0.35)
    _save(path, cv, S, shadow=False)


# =========================================================================== SHOP
def shop_category(path, kind):
    cv = Canvas(512)
    a_in, X, Y, sdf = _frame(cv, 'round')
    s = 4.0
    if kind == 'colors':
        # paint palette with colour wells
        m = _mask(cv, lambda d, s: (d.ellipse([20 * s, 30 * s, 108 * s, 100 * s], fill=255),
                                    d.ellipse([70 * s, 70 * s, 92 * s, 90 * s], fill=0)))
        _glyph(cv, m * a_in, '#f6ead4', '#c8b48e', outline='#3a2a14', outline_px=1.5)
        for (x, y), c in zip(((40, 52), (58, 42), (78, 44), (38, 74), (94, 60)),
                             ('#e0302c', '#f2c21c', '#3cb043', '#2f7fe0', '#a040d0')):
            rgb, a, _, _ = ellipsoid(cv, x * s, y * s, 9 * s, 8 * s, hexcol(c), spec=0.8, shin=50, amb=0.5)
            cv.over(rgb, a)
    elif kind == 'accessories':
        # top hat with a ribbon
        m = _mask(cv, lambda d, s: (d.rounded_rectangle([40 * s, 26 * s, 88 * s, 84 * s], radius=4 * s, fill=255),
                                    d.ellipse([18 * s, 74 * s, 110 * s, 98 * s], fill=255)))
        _glyph(cv, m, '#4a4f5c', '#14161c', outline='#02040a', outline_px=1.2)
        rib = _mask(cv, lambda d, s: d.rectangle([40 * s, 66 * s, 88 * s, 76 * s], fill=255))
        cv.over(lerp(hexcol('#ff6a7a'), hexcol('#b0162c'), smoothstep(66, 76, Y)), rib)
        cv.over(_fill(cv, WHITE), _mask(cv, lambda d, s: d.rectangle([44 * s, 30 * s, 50 * s, 62 * s], fill=255)) * 0.18)
    else:
        # trophy cup
        m = _mask(cv, lambda d, s: (d.chord([34 * s, 4 * s, 94 * s, 76 * s], 0, 180, fill=255),
                                    d.rectangle([34 * s, 22 * s, 94 * s, 40 * s], fill=255),
                                    d.arc([16 * s, 28 * s, 46 * s, 62 * s], 90, 270, fill=255, width=int(6 * s)),
                                    d.arc([82 * s, 28 * s, 112 * s, 62 * s], 270, 450, fill=255, width=int(6 * s)),
                                    d.rectangle([58 * s, 74 * s, 70 * s, 92 * s], fill=255),
                                    d.rounded_rectangle([40 * s, 90 * s, 88 * s, 104 * s], radius=3 * s, fill=255)))
        _glyph(cv, m, '#fff2a8', '#c88a10', outline='#3a2400', outline_px=1.2)
        st = _mask(cv, lambda d, s: _star(d, s, 64, 46, 13, 255))
        cv.over(_fill(cv, WHITE), st * 0.85)
    gl = smoothstep(0.6, -0.6, sdf(13, 14)) * smoothstep(66, 20, Y)
    cv.over(_fill(cv, WHITE), gl * 0.18)
    _save(path, cv, 128, shadow_off=(2, 3), shadow_blur=2.5, shadow_a=0.45)


RARITY = {
    'common': ('#e6e9ee', '#7d8590', '#b8c0ca'),
    'rare': ('#a8dcff', '#1a5fb8', '#4aa8ff'),
    'epic': ('#e8b8ff', '#5a1a9a', '#b25cff'),
    'legendary': ('#fff0a0', '#a8640a', '#ffc23a'),
}


def rarity_frame(path, kind, S=256):
    """Card border for shop items: transparent centre (inner rect 22..234 px, radius 18), coloured bevel,
    corner gems, outer glow (epic/legendary)."""
    top, bot, glow = RARITY[kind]
    cv = Canvas(S * 2)
    n = cv.n
    X, Y = cv.X * S / n, cv.Y * S / n

    def rbox(m, r):
        dx = np.maximum(np.abs(X - S / 2) - (S / 2 - m - r), 0)
        dy = np.maximum(np.abs(Y - S / 2) - (S / 2 - m - r), 0)
        return np.sqrt(dx * dx + dy * dy) - r
    outer, inner = rbox(10, 24), rbox(22, 18)
    if kind in ('epic', 'legendary'):
        g = smoothstep(14, 0, outer) * (outer > 0) * (0.55 if kind == 'legendary' else 0.4)
        cv.over(_fill(cv, hexcol(glow)), g)
    ring = smoothstep(0.5, -0.5, outer) * smoothstep(-0.5, 0.5, inner)
    t = smoothstep(10, S - 10, Y)
    col = lerp(hexcol(top), hexcol(bot), t)
    bev = np.clip(1 - np.abs(outer + 6) / 6, 0, 1)
    col = lerp(col, WHITE, bev * (1 - t) * 0.5)
    cv.over(col, ring)
    cv.over(_fill(cv, hexcol('#04101e')), smoothstep(0.8, 0, np.abs(inner)) * 0.8)
    cv.over(_fill(cv, hexcol('#04101e')), smoothstep(0.8, 0, np.abs(outer)) * 0.8)
    # corner gems (round, not diamond-shaped)
    for cx, cy in ((24, 24), (S - 24, 24), (24, S - 24), (S - 24, S - 24)):
        rgb, a, _, _ = ellipsoid(cv, cx * n / S, cy * n / S, 9 * n / S, 9 * n / S, hexcol(glow), spec=1.0, shin=60, amb=0.5)
        cv.over(rgb, a)
    if kind == 'legendary':
        # filigree arcs on the top/bottom edges
        for cy, sgn in ((16, 1), (S - 16, -1)):
            arc = cv.mask_draw(lambda d: d.arc([(S / 2 - 46) * n / S, (cy - 10) * n / S, (S / 2 + 46) * n / S, (cy + 10) * n / S],
                                               200 if sgn > 0 else 20, 340 if sgn > 0 else 160, fill=255, width=int(3 * n / S)))
            cv.over(_fill(cv, hexcol('#fff6c8')), arc)
    _save(path, cv, S, shadow=False)


def shop_banner(path, W=1024, H=256):
    """Shop header background: deep blue gradient, diagonal light rays, soft bokeh, subtle hex-free pattern."""
    ss = 2
    w, h = W * ss, H * ss
    Y, X = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = X / w, Y / h
    col = lerp(hexcol('#0d3a7a'), hexcol('#04122e'), smoothstep(0.0, 1.0, v * 0.8 + 0.2 * np.abs(u - 0.5)))
    rays = 0.5 + 0.5 * np.sin((u * 3.0 - v * 1.2) * 2 * math.pi * 3.0)
    rays = rays ** 6 * smoothstep(1.0, 0.0, v)
    col = col + rays[..., None] * hexcol('#3a8ae0') * 0.25
    glow = np.exp(-(((u - 0.5) / 0.35) ** 2 + ((v - 0.0) / 0.6) ** 2))
    col = col + glow[..., None] * hexcol('#4aa0ff') * 0.35
    r = rng(9901)
    bok = np.zeros((h, w), np.float32)
    im = Image.new('L', (w, h), 0)
    d = ImageDraw.Draw(im)
    for _ in range(60):
        x, y = r.random() * w, r.random() * h
        rad = (6 + r.random() * 28) * ss
        d.ellipse([x - rad, y - rad, x + rad, y + rad], fill=int(30 + 60 * r.random()))
    bok = np.asarray(im.filter(ImageFilter.GaussianBlur(3 * ss)), np.float32) / 255
    col = col + bok[..., None] * hexcol('#9fd0ff') * 0.5
    # fine feather-vane line texture
    vane = 0.5 + 0.5 * np.sin((X * 0.9 + np.abs(Y - h / 2) * 0.5) / ss * 0.6)
    col = col * (0.96 + 0.04 * vane)[..., None]
    # bottom gloss line
    col = col + (smoothstep(3 * ss, 0, np.abs(Y - (h - 6 * ss))) * 0.5)[..., None] * hexcol('#8fd0ff')
    col = col * (1 - 0.35 * smoothstep(0.55, 1.0, np.abs(u - 0.5) * 2))[..., None]
    rgb = (linear_to_srgb(np.clip(col, 0, 1)) * 255 + 0.5).astype(np.uint8)
    save_image(path, Image.fromarray(rgb, 'RGB').resize((W, H), Image.LANCZOS))


# =========================================================================== NETWORK (64 px)
def net_server(d, s):
    for i in range(3):
        y = 16 + i * 34
        d.rounded_rectangle([16 * s, y * s, 112 * s, (y + 28) * s], radius=5 * s, fill=255)
        d.ellipse([86 * s, (y + 9) * s, 96 * s, (y + 19) * s], fill=0)
        d.rectangle([28 * s, (y + 11) * s, 70 * s, (y + 17) * s], fill=0)


def net_lock(d, s):
    d.arc([36 * s, 12 * s, 92 * s, 74 * s], 180, 360, fill=255, width=int(11 * s))
    d.rectangle([36 * s, 42 * s, 47 * s, 56 * s], fill=255)
    d.rectangle([81 * s, 42 * s, 92 * s, 56 * s], fill=255)
    d.rounded_rectangle([24 * s, 52 * s, 104 * s, 116 * s], radius=10 * s, fill=255)
    d.ellipse([56 * s, 70 * s, 72 * s, 86 * s], fill=0)
    d.rectangle([61 * s, 82 * s, 67 * s, 100 * s], fill=0)


def net_players(d, s):
    for cx, cy, sc, v in ((44, 40, 0.85, 255), (80, 34, 1.0, 255)):
        d.ellipse([(cx - 15 * sc) * s, (cy - 15 * sc) * s, (cx + 15 * sc) * s, (cy + 15 * sc) * s], fill=v)
        d.chord([(cx - 30 * sc) * s, (cy + 20 * sc) * s, (cx + 30 * sc) * s, (cy + 80 * sc) * s], 180, 360, fill=v)
        d.rectangle([(cx - 30 * sc) * s, (cy + 49 * sc) * s, (cx + 30 * sc) * s, (cy + 52 * sc) * s], fill=v)


def _ping(bars):
    def f(d, s):
        for i in range(3):
            x = 18 + i * 34
            top = 84 - i * 30
            d.rounded_rectangle([x * s, top * s, (x + 24) * s, 112 * s], radius=4 * s, fill=255 if i < bars else 70)
    return f


def net_crown(d, s):
    d.polygon([(14 * s, 40 * s), (40 * s, 66 * s), (64 * s, 22 * s), (88 * s, 66 * s), (114 * s, 40 * s),
               (104 * s, 100 * s), (24 * s, 100 * s)], fill=255)
    d.rounded_rectangle([22 * s, 100 * s, 106 * s, 114 * s], radius=3 * s, fill=255)
    for x, y in ((14, 36), (64, 18), (114, 36)):
        d.ellipse([(x - 7) * s, (y - 7) * s, (x + 7) * s, (y + 7) * s], fill=255)


def net_lan(d, s):
    d.rounded_rectangle([40 * s, 10 * s, 88 * s, 44 * s], radius=5 * s, fill=255)
    d.rectangle([60 * s, 44 * s, 68 * s, 70 * s], fill=255)
    d.rectangle([20 * s, 66 * s, 108 * s, 74 * s], fill=255)
    for x in (24, 104):
        d.rectangle([(x - 4) * s, 70 * s, (x + 4) * s, 88 * s], fill=255)
        d.rounded_rectangle([(x - 18) * s, 86 * s, (x + 18) * s, 116 * s], radius=5 * s, fill=255)
    d.rectangle([60 * s, 70 * s, 68 * s, 88 * s], fill=255)
    d.rounded_rectangle([46 * s, 86 * s, 82 * s, 116 * s], radius=5 * s, fill=255)


def net_direct(d, s):
    # globe with an arrow going straight into it
    d.ellipse([40 * s, 24 * s, 120 * s, 104 * s], fill=255)
    for k in (0.0, 0.55):
        d.ellipse([(80 - 40 * k) * s, 24 * s, (80 + 40 * k) * s, 104 * s] if k else [76 * s, 24 * s, 84 * s, 104 * s], outline=0, width=int(3 * s))
    d.line([(42 * s, 64 * s), (118 * s, 64 * s)], fill=0, width=int(3 * s))
    d.arc([46 * s, 6 * s, 114 * s, 58 * s], 50, 130, fill=0, width=int(3 * s))
    d.arc([46 * s, 70 * s, 114 * s, 122 * s], 230, 310, fill=0, width=int(3 * s))
    d.polygon([(4 * s, 56 * s), (36 * s, 56 * s), (36 * s, 44 * s), (60 * s, 64 * s), (36 * s, 84 * s), (36 * s, 72 * s), (4 * s, 72 * s)], fill=255)


# =========================================================================== registry
def _abilities(out):
    for name, fn in (('stoop_strike', ab_stoop_strike), ('silent_swoop', ab_silent_swoop),
                     ('belly_slide', ab_belly_slide), ('beak_bash', ab_beak_bash)):
        _framed_icon(f'{out}/ui/abilities/{name}.png', fn)


def _combat(out):
    for name, fn in (('attack', cb_attack), ('charged', cb_charged), ('dodge', cb_dodge), ('stun', cb_stun)):
        _framed_icon(f'{out}/ui/combat/{name}.png', fn, shape='round')
    _framed_icon(f'{out}/ui/combat/crit.png', cb_crit, shape='round', glow='#ffc23a', sym_col=hexcol('#fff3c0'),
                 rim_top='#ffe7a0', rim_bot='#a8640a', well_in='#5a3a10', well_out='#1e1204')


def _minimap(out):
    d = f'{out}/ui/minimap'
    _mm(f'{d}/player_arrow.png', mm_arrow, '#fff7c0', '#ffc21a')
    _mm(f'{d}/other_player.png', mm_arrow, '#c8ecff', '#2a8cff')
    _mm(f'{d}/npc.png', mm_dot, '#c8f7b0', '#3caa2a', size=32, outline_px=6.0)
    _mm(f'{d}/npc_hostile.png', mm_hostile, '#ffb0a0', '#d01a10', size=32, outline_px=6.0)
    _mm(f'{d}/item.png', mm_item, '#fff8d0', '#f0b020', size=32, outline_px=6.0)
    _mm(f'{d}/nest.png', mm_nest, '#e8c890', '#8a5a28')
    _mm(f'{d}/water.png', mm_water, '#c0eaff', '#1a78d8')
    minimap_frame(f'{d}/frame.png')


def _shop(out):
    d = f'{out}/ui/shop'
    for k in ('colors', 'accessories', 'challenges'):
        shop_category(f'{d}/cat_{k}.png', k)
    for k in RARITY:
        rarity_frame(f'{d}/rarity_{k}.png', k)
    shop_banner(f'{d}/banner_bg.png')


def _net(out):
    d = f'{out}/ui/net'
    _mm(f'{d}/server.png', net_server, '#ffffff', '#a8c8e8', outline_px=2.5)
    _mm(f'{d}/lock.png', net_lock, '#fff2b0', '#d0901a', outline_px=2.5)
    _mm(f'{d}/players.png', net_players, '#ffffff', '#a8c8e8', outline_px=2.5)
    _mm(f'{d}/ping_good.png', _ping(3), '#c8ffb0', '#2aa82a', outline_px=2.5)
    _mm(f'{d}/ping_ok.png', _ping(2), '#fff0a0', '#e0a010', outline_px=2.5)
    _mm(f'{d}/ping_bad.png', _ping(1), '#ffb8a8', '#d02a1a', outline_px=2.5)
    _mm(f'{d}/host_crown.png', net_crown, '#fff6c0', '#e0a010', outline='#3a2400', outline_px=2.5)
    _mm(f'{d}/lan.png', net_lan, '#ffffff', '#8fc0f0', outline_px=2.5)
    _mm(f'{d}/direct.png', net_direct, '#ffffff', '#8fc0f0', outline_px=2.5)


TEXTURES = {
    'ui/abilities_p2': _abilities,
    'ui/combat': _combat,
    'ui/minimap': _minimap,
    'ui/shop': _shop,
    'ui/net': _net,
}
