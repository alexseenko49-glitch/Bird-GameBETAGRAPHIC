"""UI art: item icons, ability icons, menu vignette, app icon (.ico), launcher banner.

Icons are rendered at 4x with numpy shading + PIL shapes, then box-filtered down
(premultiplied) so edges are clean at 128 px and still read at 48 px.
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

from .core import (hexcol, srgb_to_linear, linear_to_srgb, lerp, smoothstep, normalize01, rng,
                   blur, save_image)

FONT = None       # set by generate_textures.py
ICON_DIR = None

SS = 4


# --------------------------------------------------------------------------- compositing helpers
class Canvas:
    """Premultiplied linear RGBA float canvas."""

    def __init__(self, n):
        self.n = n
        self.c = np.zeros((n, n, 4), np.float32)
        Y, X = np.mgrid[0:n, 0:n].astype(np.float32)
        self.X, self.Y = X + 0.5, Y + 0.5

    def over(self, rgb, a):
        a = np.clip(a, 0, 1)[..., None]
        self.c[..., :3] = rgb * a + self.c[..., :3] * (1 - a)
        self.c[..., 3:] = a + self.c[..., 3:] * (1 - a)

    def mask_poly(self, pts, blur_px=0.0):
        im = Image.new('L', (self.n, self.n), 0)
        ImageDraw.Draw(im).polygon([tuple(p) for p in pts], fill=255)
        if blur_px:
            im = im.filter(ImageFilter.GaussianBlur(blur_px))
        return np.asarray(im, np.float32) / 255.0

    def mask_draw(self, fn, blur_px=0.0):
        im = Image.new('L', (self.n, self.n), 0)
        fn(ImageDraw.Draw(im))
        if blur_px:
            im = im.filter(ImageFilter.GaussianBlur(blur_px))
        return np.asarray(im, np.float32) / 255.0

    def result(self, out_size, shadow=True, shadow_off=(3, 4), shadow_blur=3.0, shadow_a=0.5):
        n, s = self.n, self.n // out_size
        c = self.c.reshape(out_size, s, out_size, s, 4).mean((1, 3))
        if shadow:
            a = c[..., 3]
            sh = np.zeros_like(a)
            oy, ox = shadow_off[1], shadow_off[0]
            sh[oy:, ox:] = a[:a.shape[0] - oy, :a.shape[1] - ox]
            sh = blur(sh, shadow_blur, wrap=False) * shadow_a
            na = a + sh * (1 - a)
            c[..., :3] = c[..., :3]          # shadow is black: premultiplied colour unchanged
            c[..., 3] = na
        a = c[..., 3]
        rgb = c[..., :3] / np.maximum(a[..., None], 1e-4)
        return rgb, a


def ellipsoid(cv, cx, cy, rx, ry, col, ang=0.0, light=(-0.45, -0.6, 0.66), spec=0.6, shin=40, rim=0.25,
              amb=0.35):
    """Shaded ellipsoid blob. Returns (rgb, alpha, local nx, ny)."""
    ca, sa = math.cos(ang), math.sin(ang)
    dx, dy = cv.X - cx, cv.Y - cy
    lx = (dx * ca + dy * sa) / rx
    ly = (-dx * sa + dy * ca) / ry
    r2 = lx * lx + ly * ly
    z = np.sqrt(np.clip(1 - r2, 0, 1))
    nx = lx * ca - ly * sa
    ny = lx * sa + ly * ca
    L = np.array(light, np.float32)
    L /= np.linalg.norm(L)
    ndl = np.clip(nx * L[0] + ny * L[1] + z * L[2], 0, 1)
    H = L + np.array([0, 0, 1], np.float32)
    H /= np.linalg.norm(H)
    sp = np.clip(nx * H[0] + ny * H[1] + z * H[2], 0, 1) ** shin * spec
    rimv = (1 - z) ** 3 * rim
    rgb = col * (amb + (1 - amb) * ndl)[..., None] + (sp + rimv * 0.4)[..., None]
    edge = 1.5 / max(rx, ry)
    a = smoothstep(1.0, 1.0 - edge, np.sqrt(r2))
    return rgb, a, nx, ny


def _finish(path, cv, **kw):
    rgb, a = cv.result(128, **kw)
    out = np.dstack([linear_to_srgb(np.clip(rgb, 0, 1)), a])
    save_image(path, Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA'))


def _leaf(cv, base, tip, width, col, vein=True):
    bx, by = base
    tx, ty = tip
    L = math.hypot(tx - bx, ty - by)
    ux, uy = (tx - bx) / L, (ty - by) / L
    px, py = -uy, ux
    pts_l, pts_r = [], []
    for i in range(21):
        t = i / 20
        w = width * 0.5 * math.sin(math.pi * t) ** 0.8 * (1 - 0.3 * t)
        pts_l.append((bx + ux * L * t + px * w, by + uy * L * t + py * w))
        pts_r.append((bx + ux * L * t - px * w, by + uy * L * t - py * w))
    ml = cv.mask_poly(pts_l + pts_r[::-1][1:])
    mr = cv.mask_poly(pts_r + [(bx, by)])
    shade_l = col * 1.15
    cv.over(np.broadcast_to(col * 0.8, cv.c[..., :3].shape), ml)
    cv.over(np.broadcast_to(shade_l, cv.c[..., :3].shape), cv.mask_poly(pts_l + [(tx, ty), (bx, by)]))
    if vein:
        vm = cv.mask_draw(lambda d: d.line([(bx, by), (tx - ux * L * 0.08, ty - uy * L * 0.08)],
                                            fill=255, width=max(2, int(width * 0.06))))
        cv.over(np.broadcast_to(np.minimum(col * 1.7, 1), cv.c[..., :3].shape), vm * 0.7)


def _fill(cv, col):
    return np.broadcast_to(np.asarray(col, np.float32), cv.c[..., :3].shape)


# --------------------------------------------------------------------------- items
def icon_berries(path):
    cv = Canvas(128 * SS)
    s = SS
    # stem + leaves behind
    stem = cv.mask_draw(lambda d: d.line([(64 * s, 30 * s), (60 * s, 52 * s), (48 * s, 66 * s)], fill=255, width=3 * s))
    cv.over(_fill(cv, hexcol('#4a3a22')), stem)
    _leaf(cv, (64 * s, 32 * s), (100 * s, 14 * s), 22 * s, hexcol('#3f7a2a'))
    _leaf(cv, (62 * s, 34 * s), (30 * s, 16 * s), 18 * s, hexcol('#4c8a30'))
    berries = [(46, 66, 19), (76, 60, 18), (60, 88, 20), (88, 86, 17), (34, 92, 15)]
    cols = [hexcol('#b01226'), hexcol('#c4182c'), hexcol('#9c0f22'), hexcol('#b8162a'), hexcol('#a01024')]
    for (x, y, r), c in sorted(zip(berries, cols), key=lambda b: b[0][1]):
        rgb, a, nx, ny = ellipsoid(cv, x * s, y * s, r * s, r * s * 0.96, c, spec=0.9, shin=60, rim=0.4)
        cv.over(rgb, a)
        # small dark calyx at the bottom-right
        cm = cv.mask_draw(lambda d: d.ellipse([(x + r * 0.35 - 2.5) * s, (y + r * 0.45 - 2.5) * s,
                                               (x + r * 0.35 + 2.5) * s, (y + r * 0.45 + 2.5) * s], fill=255))
        cv.over(_fill(cv, hexcol('#3a0a0e')), cm * 0.8)
    _finish(path, cv)


def icon_water(path):
    cv = Canvas(128 * SS)
    s = SS
    X, Y = cv.X / s, cv.Y / s

    def drop(cx, cy, R, alpha_mul=1.0):
        # teardrop: circle below, point above
        dx, dy = X - cx, Y - cy
        pts = []
        for i in range(120):
            tt = 2 * math.pi * i / 120
            px = math.sin(tt) * math.sin(tt / 2) ** 1.1 * R * 1.12
            py = -math.cos(tt) * R * 1.45 + R * 0.45
            pts.append(((cx + px) * s, (cy + py) * s))
        inside = cv.mask_poly(pts, blur_px=0.6 * s)
        r = np.sqrt(dx * dx + (dy - R * 0.25) ** 2)
        t = np.clip(r / (R * 1.05), 0, 1)
        deep = hexcol('#0b4a9e')
        light = hexcol('#58b6f0')
        col = lerp(light, deep, smoothstep(0.1, 1.0, t))
        # bright caustic at the bottom, inner glow
        caus = np.exp(-(((X - cx - R * 0.15) / (R * 0.5)) ** 2 + ((Y - cy - R * 0.55) / (R * 0.25)) ** 2))
        col = col + caus[..., None] * hexcol('#a8e4ff') * 0.8
        rim = smoothstep(0.82, 1.0, t)
        col = lerp(col, hexcol('#06306e'), rim * 0.6)
        hl = np.exp(-(((X - cx + R * 0.38) / (R * 0.16)) ** 2 + ((Y - cy + R * 0.05) / (R * 0.38)) ** 2) ** 1.5)
        hl2 = np.exp(-(((X - cx + R * 0.15) / (R * 0.10)) ** 2 + ((Y - cy + R * 0.62) / (R * 0.10)) ** 2))
        col = col + (hl * 0.95 + hl2 * 0.8)[..., None]
        cv.over(col, inside * alpha_mul)

    drop(56, 64, 28)
    drop(98, 98, 12)
    _finish(path, cv)


def icon_seeds(path):
    cv = Canvas(128 * SS)
    s = SS
    seeds = [(44, 58, -0.5), (80, 50, 0.4), (62, 82, -0.1), (92, 84, 0.9), (34, 92, -1.1)]
    r = rng(91)
    for x, y, ang in seeds:
        rx, ry = 13 * s, 24 * s
        base = hexcol('#2b2a2a')
        rgb, a, nx, ny = ellipsoid(cv, x * s, y * s, rx, ry, base, ang=ang, spec=0.35, shin=25, amb=0.45)
        # longitudinal stripes (sunflower seed)
        ca, sa = math.cos(ang), math.sin(ang)
        lx = ((cv.X - x * s) * ca + (cv.Y - y * s) * sa) / rx
        ly = (-(cv.X - x * s) * sa + (cv.Y - y * s) * ca) / ry
        stripe = smoothstep(0.75, 0.95, np.cos(lx * math.pi * 3.0 + 0.4 * ly)) * (np.abs(ly) < 0.92)
        lit = rgb / np.maximum(base, 1e-3)
        col = lerp(rgb, hexcol('#bdb7aa') * lit * 0.85, stripe * 0.85)
        # tapered (teardrop) outline: narrower at the top
        taper = smoothstep(1.0, 0.96, np.sqrt((lx / (0.55 + 0.45 * smoothstep(-1, 0.6, ly))) ** 2 + ly ** 2))
        cv.over(col, np.minimum(a, taper))
    _finish(path, cv)


def icon_acorns(path):
    cv = Canvas(128 * SS)
    s = SS

    def acorn(cx, cy, sc, ang):
        ca, sa = math.cos(ang), math.sin(ang)
        rot = lambda x, y: (cx * s + (x * ca - y * sa) * sc * s, cy * s + (x * sa + y * ca) * sc * s)
        nx_, ny_ = rot(0, 6)
        rgb, a, nx, ny = ellipsoid(cv, nx_, ny_, 17 * sc * s, 23 * sc * s, hexcol('#8a5422'), ang=ang,
                                   spec=0.7, shin=35, amb=0.4)
        # darker vertical streaks + lighter tip
        cv.over(rgb, a)
        tx, ty = rot(0, 30)
        tip = cv.mask_draw(lambda d: d.ellipse([tx - 2.5 * s, ty - 3 * s, tx + 2.5 * s, ty + 3 * s], fill=255))
        cv.over(_fill(cv, hexcol('#5a3a1a')), tip)
        # cap: half ellipsoid with scale cross-hatch
        cx2, cy2 = rot(0, -10)
        rgb, a, nx, ny = ellipsoid(cv, cx2, cy2, 20 * sc * s, 13 * sc * s, hexcol('#7a6440'), ang=ang, spec=0.1, amb=0.45)
        lx = (cv.X - cx2) * ca + (cv.Y - cy2) * sa
        ly = -(cv.X - cx2) * sa + (cv.Y - cy2) * ca
        cut = smoothstep(4 * sc * s, 1 * sc * s, ly)
        hatch = (0.5 + 0.5 * np.sin((lx + ly) * 0.55 / sc)) * (0.5 + 0.5 * np.sin((lx - ly) * 0.55 / sc))
        rgb = rgb * (0.65 + 0.5 * hatch)[..., None]
        cv.over(rgb, a * cut)
        # stalk
        sx, sy = rot(0, -21)
        ex, ey = rot(5, -31)
        st = cv.mask_draw(lambda d: d.line([(sx, sy), (ex, ey)], fill=255, width=int(4 * sc * s)))
        cv.over(_fill(cv, hexcol('#4e3a22')), st)

    acorn(46, 64, 1.15, -0.35)
    acorn(84, 72, 1.0, 0.45)
    _finish(path, cv)


def icon_ice_crystals(path):
    cv = Canvas(128 * SS)
    s = SS
    shards = [(64, 108, 0.0, 70, 15), (46, 108, -0.45, 52, 12), (84, 108, 0.42, 56, 12),
              (32, 110, -0.85, 34, 9), (98, 110, 0.85, 36, 9), (64, 110, 0.15, 30, 10)]
    for bx, by, ang, L, w in shards:
        ca, sa = math.sin(ang), -math.cos(ang)        # direction (pointing up)
        px, py = -sa, ca
        tip = (bx + ca * L, by + sa * L)
        sh = (bx + ca * (L - w * 1.2), by + sa * (L - w * 1.2))
        p_l0 = (bx + px * w, by + py * w)
        p_r0 = (bx - px * w, by - py * w)
        p_l1 = (sh[0] + px * w, sh[1] + py * w)
        p_r1 = (sh[0] - px * w, sh[1] - py * w)
        c0 = (bx, by)
        c1 = sh
        S_ = lambda pts: [(x * s, y * s) for x, y in pts]
        faces = [([p_l0, p_l1, c1, c0], hexcol('#bfe6ff')), ([c0, c1, p_r1, p_r0], hexcol('#5aa8e0')),
                 ([p_l1, tip, c1], hexcol('#eaf8ff')), ([c1, tip, p_r1], hexcol('#7cc0ee'))]
        for pts, col in faces:
            m = cv.mask_poly(S_(pts))
            Yg = smoothstep(by * s, (by - L) * s, cv.Y)
            cv.over(col * (0.75 + 0.35 * Yg)[..., None], m * 0.94)
        edge = cv.mask_draw(lambda d: d.line(S_([c0, c1, tip]), fill=255, width=s))
        cv.over(_fill(cv, np.array([1.0, 1.0, 1.0])), edge * 0.8)
        outl = cv.mask_draw(lambda d: d.line(S_([p_l0, p_l1, tip, p_r1, p_r0]), fill=255, width=s))
        cv.over(_fill(cv, hexcol('#2a6aa8')), outl * 0.6)
    # sparkle
    for x, y, r in ((40, 40, 7), (92, 34, 5)):
        sp = cv.mask_draw(lambda d: (d.polygon([((x - r) * s, y * s), (x * s, (y - 1) * s), ((x + r) * s, y * s), (x * s, (y + 1) * s)], fill=255),
                                     d.polygon([(x * s, (y - r) * s), ((x + 1) * s, y * s), (x * s, (y + r) * s), ((x - 1) * s, y * s)], fill=255)))
        cv.over(_fill(cv, np.array([1.0, 1.0, 1.0])), sp)
    _finish(path, cv)


def icon_feathers(path):
    cv = Canvas(128 * SS)
    s = SS

    def feather(p0, p1, bend, w, col_base, col_tip):
        # rachis along a quadratic curve from quill p0 to tip p1
        mx, my = (p0[0] + p1[0]) / 2 + bend[0], (p0[1] + p1[1]) / 2 + bend[1]
        n = 40
        pts = []
        for i in range(n + 1):
            t = i / n
            pts.append(((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * mx + t * t * p1[0],
                        (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * my + t * t * p1[1]))
        left, right = [], []
        for i, (x, y) in enumerate(pts):
            t = i / n
            j0, j1 = max(i - 1, 0), min(i + 1, n)
            dx, dy = pts[j1][0] - pts[j0][0], pts[j1][1] - pts[j0][1]
            l = math.hypot(dx, dy)
            nx, ny = -dy / l, dx / l
            vane = 0.0 if t < 0.22 else w * math.sin(math.pi * min((t - 0.22) / 0.8, 1.0)) ** 0.55
            left.append((x + nx * vane * 0.8, y + ny * vane * 0.8))
            right.append((x - nx * vane, y - ny * vane))
        poly = [(x * s, y * s) for x, y in left + right[::-1]]
        m = cv.mask_poly(poly)
        # gradient along the feather, dark band near the tip, barbs
        t_field = smoothstep(p0[1] * s, p1[1] * s, cv.Y) if p1[1] != p0[1] else 0
        col = lerp(col_base, col_tip, t_field)
        barbs = 0.5 + 0.5 * np.sin((cv.X * 0.7 + cv.Y * 0.7) / s * 1.6)
        col = col * (0.85 + 0.2 * barbs)[..., None]
        cv.over(col, m)
        # notch splits in the vane
        for t0 in (0.5, 0.72):
            k = int(t0 * n)
            x, y = right[k]
            xr, yr = pts[k]
            sm = cv.mask_draw(lambda d: d.line([(x * s, y * s), ((xr * 0.6 + x * 0.4) * s, (yr * 0.6 + y * 0.4 - 4) * s)], fill=255, width=2 * s))
            cv.over(_fill(cv, col_base * 0.4), sm * 0.8)
        rm = cv.mask_draw(lambda d: d.line([(x * s, y * s) for x, y in pts[:-2]], fill=255, width=int(2.2 * s)))
        cv.over(_fill(cv, hexcol('#f2f0e8')), rm)

    feather((22, 116), (100, 10), (18, 12), 26, hexcol('#3c6fb4'), hexcol('#1d2f55'))
    feather((50, 120), (118, 44), (10, 8), 18, hexcol('#e8e6df'), hexcol('#8a8a88'))
    _finish(path, cv)


# --------------------------------------------------------------------------- abilities
def _ability_frame(cv):
    n = cv.n
    s = SS
    X, Y = cv.X / s, cv.Y / s

    def rbox(m, r):
        dx = np.maximum(np.abs(X - 64) - (64 - m - r), 0)
        dy = np.maximum(np.abs(Y - 64) - (64 - m - r), 0)
        return np.sqrt(dx * dx + dy * dy) - r       # <0 inside
    outer = rbox(4, 22)
    inner = rbox(12, 15)
    a_out = smoothstep(0.6, -0.6, outer)
    a_in = smoothstep(0.6, -0.6, inner)
    t = (Y - 4) / 120.0
    frame = lerp(hexcol('#9fd4ff'), hexcol('#1a4f9a'), smoothstep(0.0, 1.0, t))
    bevel = smoothstep(-4.0, -1.0, outer)        # bright outer lip
    frame = lerp(frame, hexcol('#e2f2ff'), bevel * (1 - t) * 0.7)
    cv.over(frame, a_out)
    # inner well: dark navy radial gradient
    rr = np.sqrt((X - 64) ** 2 + (Y - 58) ** 2) / 70
    well = lerp(hexcol('#1d4f8f'), hexcol('#06162e'), smoothstep(0.0, 1.0, rr))
    cv.over(well, a_in)
    # inner shadow at top of the well
    ish = smoothstep(-6, 0, inner) * smoothstep(64, 20, Y)
    cv.over(_fill(cv, hexcol('#020814')), a_in * ish * 0.6)
    return a_in, X, Y, rbox


def _ability_finish(path, cv, sym_mask, a_in, X, Y, rbox):
    glow = blur(sym_mask, 5.0 * SS, wrap=False)
    cv.over(_fill(cv, hexcol('#5fc0ff')), np.clip(glow * 1.6, 0, 1) * a_in * 0.85)
    cv.over(_fill(cv, np.array([1.0, 1.0, 1.0])), sym_mask * a_in)
    # glass gloss over the upper half
    gl = smoothstep(0.6, -0.6, rbox(13, 14)) * smoothstep(66, 20, Y) * smoothstep(0, 4, (Y - 14) - ((X - 64) / 52) ** 2 * 6 + 0)
    cv.over(_fill(cv, np.array([1.0, 1.0, 1.0])), gl * 0.20)
    _finish(path, cv, shadow_off=(2, 3), shadow_blur=2.5, shadow_a=0.45)


def _sym(cv, fn):
    s = SS
    im = Image.new('L', (cv.n, cv.n), 0)
    fn(ImageDraw.Draw(im), s)
    return np.asarray(im, np.float32) / 255.0


def ability_echo_call(path):
    cv = Canvas(128 * SS)
    a_in, X, Y, rbox = _ability_frame(cv)

    def f(d, s):
        d.ellipse([34 * s, 54 * s, 46 * s, 66 * s], fill=255)
        for i, r in enumerate((16, 27, 38)):
            w = int((5 - i * 0.6) * s)
            d.arc([(40 - r) * s, (60 - r) * s, (40 + r) * s, (60 + r) * s], -48, 48, fill=255, width=w)
    _ability_finish(path, cv, _sym(cv, f), a_in, X, Y, rbox)


def ability_quick_dash(path):
    cv = Canvas(128 * SS)
    a_in, X, Y, rbox = _ability_frame(cv)

    def f(d, s):
        d.polygon([(60 * s, 36 * s), (92 * s, 64 * s), (60 * s, 92 * s), (60 * s, 76 * s), (76 * s, 64 * s), (60 * s, 52 * s)], fill=255)
        d.polygon([(48 * s, 40 * s), (72 * s, 64 * s), (48 * s, 88 * s), (48 * s, 76 * s), (60 * s, 64 * s), (48 * s, 52 * s)], fill=170)
        for y, x0 in ((50, 26), (64, 20), (78, 26)):
            d.line([(x0 * s, y * s), ((x0 + 16) * s, y * s)], fill=200, width=3 * s)
    _ability_finish(path, cv, _sym(cv, f), a_in, X, Y, rbox)


def ability_sky_dive(path):
    cv = Canvas(128 * SS)
    a_in, X, Y, rbox = _ability_frame(cv)

    def f(d, s):
        d.polygon([(54 * s, 30 * s), (74 * s, 30 * s), (74 * s, 66 * s), (88 * s, 66 * s), (64 * s, 96 * s),
                   (40 * s, 66 * s), (54 * s, 66 * s)], fill=255)
        for x, y0, L in ((36, 28, 22), (92, 30, 18), (30, 56, 12), (98, 56, 12)):
            d.line([(x * s, y0 * s), (x * s, (y0 + L) * s)], fill=190, width=3 * s)
    _ability_finish(path, cv, _sym(cv, f), a_in, X, Y, rbox)


def ability_shadow_flight(path):
    cv = Canvas(128 * SS)
    a_in, X, Y, rbox = _ability_frame(cv)

    def wing(d, s, ox, val):
        # stylised wing made of fanned feathers
        for k in range(5):
            ang = math.radians(-60 + k * 17)
            L = 44 - k * 5
            bx, by = (46 + ox) * s, 78 * s
            ex, ey = bx + math.cos(ang) * L * s, by + math.sin(ang) * L * s
            px, py = -math.sin(ang) * 5.5 * s, math.cos(ang) * 5.5 * s
            d.polygon([(bx + px, by + py), (ex + px * 0.6, ey + py * 0.6), (ex, ey), (bx - px * 0.4, by - py * 0.4)], fill=val)
        d.ellipse([(38 + ox) * s, 70 * s, (56 + ox) * s, 88 * s], fill=val)

    def f(d, s):
        wing(d, s, -14, 60)
        wing(d, s, -7, 120)
        wing(d, s, 2, 255)
        # crescent moon
        d.ellipse([74 * s, 26 * s, 98 * s, 50 * s], fill=255)
        d.ellipse([80 * s, 22 * s, 104 * s, 46 * s], fill=0)
    _ability_finish(path, cv, _sym(cv, f), a_in, X, Y, rbox)


def ability_power_sprint(path):
    cv = Canvas(128 * SS)
    a_in, X, Y, rbox = _ability_frame(cv)

    def f(d, s):
        d.polygon([(70 * s, 24 * s), (44 * s, 68 * s), (62 * s, 68 * s), (54 * s, 104 * s), (86 * s, 54 * s),
                   (67 * s, 54 * s), (78 * s, 24 * s)], fill=255)
    _ability_finish(path, cv, _sym(cv, f), a_in, X, Y, rbox)


def ability_air_brake(path):
    cv = Canvas(128 * SS)
    a_in, X, Y, rbox = _ability_frame(cv)

    def f(d, s):
        # downward arrow stopped by a bar, air cushion arcs below
        d.polygon([(58 * s, 24 * s), (70 * s, 24 * s), (70 * s, 46 * s), (82 * s, 46 * s), (64 * s, 64 * s),
                   (46 * s, 46 * s), (58 * s, 46 * s)], fill=255)
        d.rounded_rectangle([34 * s, 70 * s, 94 * s, 78 * s], radius=4 * s, fill=255)
        for i, (r, y) in enumerate(((30, 104), (22, 112))):
            d.arc([(64 - r) * s, (y - 18) * s, (64 + r) * s, (y + 18) * s], 200, 340, fill=200 - 40 * i, width=3 * s)
    _ability_finish(path, cv, _sym(cv, f), a_in, X, Y, rbox)


# --------------------------------------------------------------------------- vignette
def menu_vignette(out):
    S = 512
    Y, X = np.mgrid[0:S, 0:S].astype(np.float32)
    dx, dy = (X - S / 2 + 0.5) / (S / 2), (Y - S / 2 + 0.5) / (S / 2)
    r = np.sqrt(dx * dx * 0.9 + dy * dy * 1.1)
    a = smoothstep(0.45, 1.35, r) ** 1.3 * 0.85
    img = np.dstack([np.zeros((S, S, 3)), a])
    save_image(f'{out}/ui/menu_vignette.png', Image.fromarray((img * 255 + 0.5).astype(np.uint8), 'RGBA'))


# --------------------------------------------------------------------------- app icon
def _emblem(size):
    """Glossy blue/white emblem with 'BG' lettering (no bird symbol)."""
    ss = 8 if size < 64 else 4
    n = size * ss
    cv = Canvas(n)
    X, Y = cv.X / n, cv.Y / n            # 0..1
    simple = size <= 24

    def rbox(m, r):
        dx = np.maximum(np.abs(X - 0.5) - (0.5 - m - r), 0)
        dy = np.maximum(np.abs(Y - 0.5) - (0.5 - m - r), 0)
        return (np.sqrt(dx * dx + dy * dy) - r) * n
    m0 = 0.02 if simple else 0.04
    outer = rbox(m0, 0.2)
    edge = 0.6 * ss
    cv.over(lerp(hexcol('#f4f9ff'), hexcol('#9fb8d4'), smoothstep(0.0, 1.0, Y)), smoothstep(edge, -edge, outer))
    ring = 0.035 if simple else 0.05
    inner = rbox(m0 + ring, 0.2 - ring)
    body = lerp(hexcol('#3aa0ff'), hexcol('#0a3a8c'), smoothstep(0.05, 1.0, Y))
    rr = np.sqrt((X - 0.5) ** 2 + (Y - 0.38) ** 2)
    body = lerp(body, hexcol('#7cc6ff'), smoothstep(0.45, 0.0, rr) * 0.45)
    cv.over(body, smoothstep(edge, -edge, inner))
    # text
    im = Image.new('L', (n, n), 0)
    d = ImageDraw.Draw(im)
    fs = int(n * (0.62 if simple else 0.50))
    font = ImageFont.truetype(FONT, fs)
    txt = 'BG'
    bb = d.textbbox((0, 0), txt, font=font)
    tw, th = bb[2] - bb[0], bb[3] - bb[1]
    tx, ty = (n - tw) / 2 - bb[0], (n - th) / 2 - bb[1] + n * 0.01
    if not simple:
        sh = Image.new('L', (n, n), 0)
        ImageDraw.Draw(sh).text((tx + n * 0.012, ty + n * 0.02), txt, font=font, fill=255)
        sh = np.asarray(sh.filter(ImageFilter.GaussianBlur(n * 0.012)), np.float32) / 255
        cv.over(_fill(cv, hexcol('#021a44')), sh * 0.7 * smoothstep(edge, -edge, inner))
    d.text((tx, ty), txt, font=font, fill=255)
    tm = np.asarray(im, np.float32) / 255
    tcol = lerp(np.array([1.0, 1.0, 1.0], np.float32), hexcol('#cfe3f7'), smoothstep(0.3, 0.75, Y))
    cv.over(tcol, tm)
    if not simple:
        # gloss sweep on the upper half
        gl = smoothstep(edge, -edge, rbox(m0 + ring + 0.01, 0.2 - ring)) * smoothstep(0.52, 0.10, Y + 0.12 * (X - 0.5) ** 2 * 4)
        cv.over(_fill(cv, np.array([1.0, 1.0, 1.0])), gl * 0.22)
    c = cv.c.reshape(size, ss, size, ss, 4).mean((1, 3))
    a = c[..., 3]
    rgb = linear_to_srgb(np.clip(c[..., :3] / np.maximum(a[..., None], 1e-4), 0, 1))
    return Image.fromarray((np.dstack([rgb, a]) * 255 + 0.5).astype(np.uint8), 'RGBA')


def app_icon(out):
    icon_dir = ICON_DIR or os.path.join(out, '..', 'icons')
    os.makedirs(icon_dir, exist_ok=True)
    sizes = [16, 24, 32, 48, 64, 128, 256]
    imgs = {s: _emblem(s) for s in sizes}
    save_image(os.path.join(icon_dir, 'birdgame_256.png'), imgs[256])
    imgs[256].save(os.path.join(icon_dir, 'birdgame.ico'), format='ICO', sizes=[(s, s) for s in sizes],
                   append_images=[imgs[s] for s in sizes[:-1]])


# --------------------------------------------------------------------------- launcher banner
def _ridge(w, seed, octaves, base, amp, rough=0.5):
    r = rng(seed)
    x = np.arange(w, dtype=np.float32)
    y = np.zeros(w, np.float32)
    a, f = amp, 1.0 / 260
    for o in range(octaves):
        ph = r.random() * 100
        y += a * np.abs(np.sin(x * f * math.pi + ph) + 0.5 * np.sin(x * f * 2.1 * math.pi + ph * 1.7)) * (1 if o == 0 else 1)
        a *= rough
        f *= 2.1
    y = (y - y.min()) / (y.max() - y.min())
    return base - amp * y


def launcher_banner(out, subtitle='BETA FULL'):
    W, H = 900, 240
    ss = 2
    w, h = W * ss, H * ss
    Y, X = np.mgrid[0:h, 0:w].astype(np.float32)
    v = Y / h
    u = X / w
    sky = lerp(hexcol('#3f78c4'), hexcol('#cfe2f2'), smoothstep(0.0, 0.62, v))
    sun = np.exp(-(((u - 0.62) / 0.12) ** 2 + ((v - 0.30) / 0.22) ** 2))
    img = sky + sun[..., None] * hexcol('#fff2d0') * 0.35
    # soft clouds
    from .core import spectral_noise
    cn = spectral_noise(h, w, 8801, beta=3.2, fmin=2)
    cl = smoothstep(0.6, 1.8, cn) * smoothstep(0.65, 0.15, v)
    img = lerp(img, hexcol('#f4f7fa'), cl * 0.6)
    haze = hexcol('#b7cde0')

    def layer(ridge, col_top, col_bot, snow_line=None, haze_amt=0.0, tex_seed=None):
        nonlocal img
        top = ridge[None, :]
        m = smoothstep(top - 1.0, top + 1.0, Y)
        t = np.clip((Y - top) / (h * 0.3), 0, 1)
        col = lerp(col_top, col_bot, t)
        if tex_seed is not None:
            tx = spectral_noise(h, w, tex_seed, beta=2.4, fmin=8)
            col = col * (1 + 0.08 * tx)[..., None]
        if snow_line is not None:
            sn = smoothstep(snow_line + 8 * ss, snow_line - 8 * ss, Y + 10 * ss * spectral_noise(h, w, 8802, beta=2.6, fmin=6))
            sn = sn * smoothstep(top + 40 * ss, top, Y)
            lit = smoothstep(-1, 1, blur(np.gradient(ridge)[None, :].repeat(8, 0), 6.0)[:1] * -3)   # sunlit slopes brighter
            col = lerp(col, lerp(hexcol('#b9cbe0'), hexcol('#f6f9fc'), lit), sn)
        col = lerp(col, haze, haze_amt)
        img = lerp(img, col, m)

    far = _ridge(w, 8811, 6, h * 0.60, h * 0.34, 0.45)
    layer(far, hexcol('#7d95b4'), hexcol('#9fb4cb'), snow_line=h * 0.42, haze_amt=0.35)
    mid = _ridge(w, 8812, 6, h * 0.72, h * 0.16, 0.5)
    layer(mid, hexcol('#5f7a8f'), hexcol('#7f96a6'), snow_line=h * 0.62, haze_amt=0.2)
    # ground band: forest (left) -> snow (centre) -> plains (right)
    ground_top = h * 0.74 + 6 * ss * np.sin(np.arange(w) / w * 9.0)
    gt = ground_top[None, :]
    gm = smoothstep(gt - 1, gt + 1, Y)
    forest_c = hexcol('#20391f')
    snow_c = lerp(hexcol('#dfe8f0'), hexcol('#f3f6f9'), smoothstep(gt, gt + 60 * ss, Y))
    plains_c = lerp(hexcol('#8f9a45'), hexcol('#6f8a36'), smoothstep(gt, gt + 60 * ss, Y))
    wf = 1 - smoothstep(0.30, 0.40, u)
    wp = smoothstep(0.62, 0.72, u)
    ws = 1 - wf - wp
    ground = forest_c * wf[..., None] + snow_c * ws[..., None] + plains_c * wp[..., None]
    img = lerp(img, ground, gm)
    # conifer silhouettes (forest left, snowy firs centre)
    tim = Image.new('L', (w, h), 0)
    cim = Image.new('L', (w, h), 0)
    d = ImageDraw.Draw(tim)
    dc = ImageDraw.Draw(cim)
    r = rng(8820)
    trees = []
    for _ in range(420):
        x = r.random() * w
        uu = x / w
        dens = 1.0 if uu < 0.33 else (0.25 if uu < 0.66 else 0.0)
        if r.random() > dens:
            continue
        base = ground_top[int(x)] + r.random() * 70 * ss
        hh = (30 + 55 * r.random()) * ss * (0.6 + 0.6 * (base - h * 0.72) / (h * 0.3))
        trees.append((base, x, hh))
    trees.sort()
    for base, x, hh in trees:
        wd = hh * 0.32
        val = int(255 * (0.35 + 0.65 * (base - h * 0.72) / (h * 0.3)))
        pts = []
        for k in range(5):
            y0 = base - hh * k / 5
            ww = wd * (1 - k / 5)
            pts.append([(x - ww, y0), (x, y0 - hh * 0.32), (x + ww, y0)])
        for p in pts:
            d.polygon(p, fill=255)
            dc.polygon(p, fill=max(40, min(255, val)))
        d.rectangle([x - 1.5 * ss, base - 2, x + 1.5 * ss, base + 4 * ss], fill=255)
    tm = np.asarray(tim, np.float32) / 255
    near = np.asarray(cim, np.float32) / 255
    tree_c = lerp(hexcol('#3d5a4a'), hexcol('#132816'), near)
    snowy = ws[..., None] > 0.5
    tree_c = np.where(snowy, lerp(tree_c, hexcol('#dfe8ef'), 0.12 + 0.3 * normalize01(spectral_noise(h, w, 8803, beta=1.5, fmin=40))), tree_c)
    img = lerp(img, tree_c, tm)
    # plains grass strokes
    gim = Image.new('L', (w, h), 0)
    gd = ImageDraw.Draw(gim)
    for _ in range(2600):
        x = (0.64 + 0.36 * r.random()) * w
        y = ground_top[int(min(x, w - 1))] + r.random() * (h - ground_top[int(min(x, w - 1))])
        L = (3 + 7 * (y / h) ** 2) * ss
        gd.line([(x, y), (x + r.normal(0, 1.5), y - L)], fill=int(80 + 175 * r.random()), width=ss)
    gs = np.asarray(gim, np.float32) / 255 * wp
    img = lerp(img, hexcol('#c2b066'), gs * 0.5)
    # foreground darkening + gentle vignette for text contrast
    img = img * (1 - 0.25 * smoothstep(0.8, 1.0, v))[..., None]
    vig = np.sqrt(((u - 0.5) / 0.7) ** 2 + ((v - 0.5) / 0.9) ** 2)
    img = img * (1 - 0.3 * smoothstep(0.5, 1.0, vig))[..., None]
    rgb = (linear_to_srgb(np.clip(img, 0, 1)) * 255 + 0.5).astype(np.uint8)
    im = Image.fromarray(rgb, 'RGB').resize((W, H), Image.LANCZOS).convert('RGBA')
    # title
    font = ImageFont.truetype(FONT, 72)
    txt = 'BIRD GAME'
    lay = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ld = ImageDraw.Draw(lay)
    bb = ld.textbbox((0, 0), txt, font=font)
    tx = (W - (bb[2] - bb[0])) // 2 - bb[0]
    ty = (34 if subtitle else 62) - bb[1]
    sh = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(sh).text((tx + 3, ty + 5), txt, font=font, fill=(4, 18, 40, 200), stroke_width=4, stroke_fill=(4, 18, 40, 200))
    sh = sh.filter(ImageFilter.GaussianBlur(5))
    im = Image.alpha_composite(im, sh)
    ld.text((tx, ty), txt, font=font, fill=(255, 255, 255, 255), stroke_width=3, stroke_fill=(20, 70, 140, 255))
    if subtitle:
        f2 = ImageFont.truetype(FONT, 30)
        sub = ' '.join(subtitle)           # letter-spaced
        b2 = ld.textbbox((0, 0), sub, font=f2)
        sx = (W - (b2[2] - b2[0])) // 2 - b2[0]
        sy = ty + bb[3] + 14 - b2[1]
        sh2 = Image.new('RGBA', (W, H), (0, 0, 0, 0))
        ImageDraw.Draw(sh2).text((sx + 2, sy + 3), sub, font=f2, fill=(4, 18, 40, 190), stroke_width=3, stroke_fill=(4, 18, 40, 190))
        im = Image.alpha_composite(im, sh2.filter(ImageFilter.GaussianBlur(3)))
        ld.text((sx, sy), sub, font=f2, fill=(255, 224, 140, 255), stroke_width=2, stroke_fill=(110, 60, 0, 255))
    im = Image.alpha_composite(im, lay)
    save_image(f'{out}/ui/launcher_banner.png', im.convert('RGB'))


# --------------------------------------------------------------------------- registry
def _items(out):
    for name, fn in (('berries', icon_berries), ('water', icon_water), ('seeds', icon_seeds), ('acorns', icon_acorns),
                     ('ice_crystals', icon_ice_crystals), ('feathers', icon_feathers)):
        fn(f'{out}/ui/items/{name}.png')


def _abilities(out):
    for name, fn in (('echo_call', ability_echo_call), ('quick_dash', ability_quick_dash), ('sky_dive', ability_sky_dive),
                     ('shadow_flight', ability_shadow_flight), ('power_sprint', ability_power_sprint),
                     ('air_brake', ability_air_brake)):
        fn(f'{out}/ui/abilities/{name}.png')


TEXTURES = {
    'ui/items': _items,
    'ui/abilities': _abilities,
    'ui/menu_vignette': menu_vignette,
    'ui/launcher_banner': launcher_banner,
    'icons/app_icon': app_icon,
}
