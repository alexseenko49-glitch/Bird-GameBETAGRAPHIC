"""Loot cases (7 chests), case-opening UI pieces, reward icons, bird skin pattern textures and two
ability icons (vampire_drain, fire_nova).

Chests are modelled as a tiny 3D solid (box + half-elliptic barrel lid) in an oblique 3/4 projection.
Every visible face (front, right side, lid strips, lid end cap) is filled as a projected polygon with a
half-Lambert shade, so trims, straps and ornaments sit correctly on the faces. Canvas 1024 -> 512.
Skin patterns are 512^2 and tile seamlessly (periodic noise only, shapes stamped with wrapped offsets).
No text anywhere. All content is procedural and original; fixed seeds.
"""
import math

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

from .core import (hexcol, lerp, smoothstep, blur, spectral_noise, band_noise, rng,
                   save_image, normalize01)
from .ui_icons import Canvas, _fill, ellipsoid
from .ui_phase2 import _save, _framed_icon
from .ui_ranked import feather_poly

CN = 1024          # chest canvas (2x of 512)
SC = CN / 512.0    # px per design unit
WHITE = np.array([1.0, 1.0, 1.0], np.float32)


def _norm(v):
    v = np.asarray(v, np.float32)
    return v / np.linalg.norm(v)


LT = _norm((-0.45, -0.75, -0.5))     # direction TO the light: left, up, toward the viewer (-z)


def _shade(n):
    """Half-Lambert shade (0.24..0.84) for a face normal (x right, y down, z away from viewer)."""
    ndl = float(np.dot(_norm(n), LT))
    return 0.24 + 0.6 * (0.5 + 0.5 * ndl)


def _arr(im):
    return np.asarray(im, np.float32) / 255.0


def _aa(im, r=0.6):
    return im.filter(ImageFilter.GaussianBlur(r))


def _outline(mask_im, w):
    """Dilated, soft-edged copy of a mask image (outline under a part). w in design units."""
    g = mask_im.filter(ImageFilter.GaussianBlur(w * SC * 0.55))
    return smoothstep(0.03, 0.3, _arr(g))


def metal(shade, cols, spec=0.7, noise=None):
    dark, mid, light = (hexcol(c) for c in cols)
    t = shade if noise is None else shade * (1.0 + noise)
    col = np.where((t < 0.6)[..., None], lerp(dark, mid, np.clip(t / 0.6, 0, 1)),
                   lerp(mid, light, np.clip((t - 0.6) / 0.4, 0, 1)))
    return col + (smoothstep(0.86, 1.0, t) * spec)[..., None]


# =========================================================================== chest geometry
class Chest:
    def __init__(self, W=250.0, H=128.0, D=140.0, LH=64.0, kx=0.42, ky=0.30, cy=272.0):
        self.W, self.H, self.D, self.LH, self.kx, self.ky = W, H, D, LH, kx, ky
        self.b = D / 2
        self.thmax = math.pi - math.atan(LH / (ky * self.b))     # last lid angle facing the viewer
        th = np.linspace(0, math.pi, 200)
        top = float(np.min(-LH * np.sin(th) - self.b * (1 - np.cos(th)) * ky))
        self.ox = 256 - (W + D * kx) / 2
        self.oy = cy - (top + H) / 2

    def p(self, x, y, z):
        return ((self.ox + x + z * self.kx) * SC, (self.oy + y - z * self.ky) * SC)

    def lid(self, x, th, r=0.0):
        a, b = self.LH + r, self.b + r
        return self.p(x, -a * math.sin(th), self.b - b * math.cos(th))

    def lid_n(self, th):
        a, b = self.LH, self.b
        return (0.0, -b * math.sin(th), -a * math.cos(th))

    # ---- regions: list of (polygon, shade)
    def front(self, x0, x1, y0, y1, z=0.0):
        return [([self.p(x0, y0, z), self.p(x1, y0, z), self.p(x1, y1, z), self.p(x0, y1, z)], _shade((0, 0, -1)))]

    def side(self, z0, z1, y0, y1, r=0.0):
        x = self.W + r
        return [([self.p(x, y0, z0), self.p(x, y0, z1), self.p(x, y1, z1), self.p(x, y1, z0)], _shade((1, 0, 0)))]

    def lid_strip(self, x0, x1, th0=0.0, th1=None, r=0.0, n=72):
        th1 = self.thmax if th1 is None else min(th1, self.thmax)
        out = []
        for i in range(n):
            a = th0 + (th1 - th0) * i / n
            c = th0 + (th1 - th0) * (i + 1) / n
            pts = [self.lid(x0, a, r), self.lid(x1, a, r), self.lid(x1, c, r), self.lid(x0, c, r)]
            out.append((pts, _shade(self.lid_n((a + c) / 2))))
        return out

    def lid_cap(self, inset=0.0, r=0.0):
        x = self.W + r
        a, b = self.LH - inset, self.b - inset
        pts = [self.p(x, -inset * 0.6 - a * math.sin(t), self.b - b * math.cos(t))
               for t in np.linspace(0, math.pi, 48)]
        return [(pts, _shade((1, 0, 0)))]


def _regions(regs):
    """Rasterise [(poly, shade)] -> (mask image, shade array)."""
    m = Image.new('L', (CN, CN), 0)
    s = Image.new('L', (CN, CN), 0)
    dm, ds = ImageDraw.Draw(m), ImageDraw.Draw(s)
    for pts, sh in regs:
        dm.polygon(pts, fill=255)
        ds.polygon(pts, fill=int(np.clip(sh, 0, 1) * 255))
    # extend shade a little beyond the mask so the anti-aliased edge has a valid value
    s = s.filter(ImageFilter.MaxFilter(3))
    return _aa(m), _arr(s)


class Painter:
    def __init__(self, seed):
        self.cv = Canvas(CN)
        self.noise = spectral_noise(CN, CN, seed, beta=1.8, fmin=4) * 0.022
        self.grain = band_noise(CN, CN, seed + 7, 60, 200, stretch=(0.25, 1.0)) * 0.025
        self.vgrad = 1.0 - 0.18 * smoothstep(300 * SC, 470 * SC, self.cv.Y)

    def part(self, regs, cols, spec=0.6, outline='#07060a', ow=2.4, grain=False):
        mi, sh = _regions(regs)
        m = _arr(mi)
        if ow > 0:
            self.cv.over(_fill(self.cv, hexcol(outline)), np.maximum(_outline(mi, ow), m) * 0.95)
        nz = self.noise + (self.grain if grain else 0)
        self.cv.over(np.clip(metal(sh * self.vgrad, cols, spec, nz), 0, 4), m)
        return mi

    def flat(self, mask, col, a=1.0):
        self.cv.over(_fill(self.cv, hexcol(col) if isinstance(col, str) else col), mask * a)

    def mask(self, fn):
        im = Image.new('L', (CN, CN), 0)
        fn(ImageDraw.Draw(im))
        return _aa(im)

    def gem(self, x, y, r, col, setting=('#3a2404', '#d89a20', '#fff0b0')):
        cv = self.cv
        o = self.mask(lambda d: d.ellipse([x - r * 1.45, y - r * 1.45, x + r * 1.45, y + r * 1.45], fill=255))
        cv.over(_fill(cv, hexcol('#0a0608')), _outline(o, 1.6))
        rgb, a, _, _ = ellipsoid(cv, x, y, r * 1.3, r * 1.3, hexcol(setting[1]), spec=0.9, shin=20, amb=0.35, rim=0.3)
        cv.over(rgb, a)
        rgb, a, _, _ = ellipsoid(cv, x, y, r, r, hexcol(col), spec=1.5, shin=60, amb=0.45, rim=0.7)
        cv.over(rgb, a)
        rgb, a, _, _ = ellipsoid(cv, x - r * 0.35, y - r * 0.4, r * 0.3, r * 0.2, WHITE, amb=1.0, spec=0)
        cv.over(rgb, a * 0.85)


def _sparkle(d, x, y, r, val=255, thin=0.16):
    pts = []
    for i in range(8):
        a = -math.pi / 2 + i * math.pi / 4
        rr = r if i % 2 == 0 else r * thin
        pts.append((x + rr * math.cos(a), y + rr * math.sin(a)))
    d.polygon(pts, fill=val)


def _radial(n, cx, cy, sigma):
    Y, X = np.mgrid[0:n, 0:n].astype(np.float32)
    return np.exp(-((X + 0.5 - cx) ** 2 + (Y + 0.5 - cy) ** 2) / (2 * sigma * sigma))


def rays_alpha(n, seed=5, nrays=20, core=0.18):
    """Light-ray burst alpha (0..1), centre of an n x n image."""
    Y, X = np.mgrid[0:n, 0:n].astype(np.float32)
    dx, dy = (X + 0.5) / n - 0.5, (Y + 0.5) / n - 0.5
    r = np.sqrt(dx * dx + dy * dy) * 2.0          # 1 at the edge midpoints
    ang = np.arctan2(dy, dx)
    rr = rng(seed)
    acc = np.zeros_like(r)
    for k in range(nrays):
        c = 2 * math.pi * (k + rr.uniform(-0.25, 0.25)) / nrays
        w = rr.uniform(0.05, 0.12) if k % 2 == 0 else rr.uniform(0.025, 0.06)
        ln = rr.uniform(0.75, 0.98) if k % 2 == 0 else rr.uniform(0.5, 0.75)
        st = rr.uniform(0.75, 1.0) if k % 2 == 0 else rr.uniform(0.45, 0.7)
        da = np.abs((ang - c + math.pi) % (2 * math.pi) - math.pi)
        prof = smoothstep(w, w * 0.15, da * (0.6 + 0.4 * r))        # rays narrow slightly outward
        acc = np.maximum(acc, prof * smoothstep(ln, ln * 0.35, r) * st)
    a = acc * smoothstep(0.0, 0.12, r) + np.exp(-(r / core) ** 2) * 0.9
    return np.clip(a, 0, 1)


# =========================================================================== case art
CASES = {
    #               body ramp (dark, mid, light)            trim ramp                              lock ramp
    'case_common': dict(body=('#141a24', '#4a5a70', '#a8b8cc'), trim=('#0e1218', '#5c6878', '#e4ecf6'),
                        lock=('#141820', '#7a8698', '#ffffff'), glow='#8cb0dc', glow_a=0.35, seed=101),
    'case_uncommon': dict(body=('#06200e', '#2a8a44', '#a8f0b8'), trim=('#12161c', '#8a96a4', '#ffffff'),
                          lock=('#12161c', '#9aa6b4', '#ffffff'), glow='#5cff8a', glow_a=0.45, seed=102),
    'case_epic': dict(body=('#16052a', '#6a2aa8', '#d8a8ff'), trim=('#2a1608', '#c89030', '#fff0b8'),
                      lock=('#2a1608', '#d8a030', '#fff4c0'), glow='#b45cff', glow_a=0.6, seed=103),
    'case_mythic': dict(body=('#1c0204', '#8a0c18', '#ff6a6a'), trim=('#020204', '#24242c', '#8a8a9a'),
                        lock=('#020204', '#2a2a32', '#a0a0b0'), glow='#ff2a2a', glow_a=0.6, seed=104),
    'case_legendary': dict(body=('#3a2002', '#d89418', '#fff0a0'), trim=('#4a3008', '#f4d070', '#ffffff'),
                           lock=('#4a3008', '#ffe08a', '#ffffff'), glow='#ffc23a', glow_a=0.75, seed=105),
    'case_newyear': dict(body=('#2a0206', '#b8142a', '#ff9a9a'), trim=('#3a2406', '#e0b040', '#fff6c8'),
                         lock=('#3a2406', '#e0b040', '#fff6c8'), glow='#ffd890', glow_a=0.5, seed=106),
    'case_halloween': dict(body=('#06030a', '#2a1838', '#8a6aa8'), trim=('#2a0e00', '#f07010', '#ffd090'),
                           lock=('#2a0e00', '#f07010', '#ffd090'), glow='#a040ff', glow_a=0.6, seed=107),
}


def _chest_body(pt, c, cfg, straps=True, lock=True, panel_inset=12.0):
    W, H, D = c.W, c.H, c.D
    m = panel_inset
    tm = 0.2  # lid trim margin in radians
    # 1. trims (full faces), then inset panels
    pt.part(c.front(0, W, 0, H) + c.side(0, D, 0, H) + c.lid_strip(0, W) + c.lid_cap(), cfg['trim'], 0.6, ow=4.5)
    pt.part(c.front(m, W - m, m, H - m) + c.side(m * 0.9, D - m * 0.9, m, H - m)
            + c.lid_strip(m, W - m, tm, math.pi) + c.lid_cap(inset=m * 0.8, r=0.01), cfg['body'], 0.25,
            ow=1.2, outline='#000000', grain=True)
    # seam between lid and body (dark line)
    seam = pt.mask(lambda d: d.line([c.p(0, 0, 0), c.p(W, 0, 0), c.p(W, 0, D)], fill=255, width=int(3 * SC)))
    pt.flat(_arr(seam), '#050307', 0.9)
    sx = []
    if straps:
        sw = 24.0
        for x0 in (W * 0.17, W * 0.83 - sw):
            pt.part(c.front(x0, x0 + sw, -1, H + 1, z=-3) + c.lid_strip(x0, x0 + sw, 0, None, r=3), cfg['trim'], 0.8)
            sx.append(x0 + sw / 2)
            for y in (16, H / 2, H - 16):
                px, py = c.p(x0 + sw / 2, y, -3)
                rgb, a, _, _ = ellipsoid(pt.cv, px, py, 4.2 * SC, 4.2 * SC, hexcol(cfg['trim'][1]), spec=1.0, shin=30,
                                         amb=0.4, rim=0.4)
                pt.cv.over(rgb, a)
            for th in (0.55, 1.2):
                px, py = c.lid(x0 + sw / 2, th, 3)
                rgb, a, _, _ = ellipsoid(pt.cv, px, py, 4.0 * SC, 3.6 * SC, hexcol(cfg['trim'][1]), spec=1.0, shin=30,
                                         amb=0.4, rim=0.4)
                pt.cv.over(rgb, a)
    if lock:
        _lock(pt, c, cfg)
    return sx


def _lock(pt, c, cfg, keyhole=True):
    W = c.W
    cx, cy = c.p(W / 2, 0, -6)
    s = SC

    def shield(d):
        pts = [(cx - 28 * s, cy - 22 * s), (cx + 28 * s, cy - 22 * s), (cx + 28 * s, cy + 18 * s),
               (cx, cy + 50 * s), (cx - 28 * s, cy + 18 * s)]
        d.polygon(pts, fill=255)
    hasp = pt.mask(lambda d: d.rounded_rectangle([cx - 13 * s, cy - 40 * s, cx + 13 * s, cy - 10 * s], radius=5 * s, fill=255))
    pt.cv.over(_fill(pt.cv, hexcol('#06050a')), _outline(hasp, 2.4))
    pt.cv.over(np.clip(metal(_shade((0, -0.5, -1)) * np.ones((CN, CN), np.float32) * (1.12 - 0.5 * smoothstep(cy - 40 * s, cy - 8 * s, pt.cv.Y)),
                             cfg['lock'], 0.8), 0, 4), _arr(hasp))
    sm = pt.mask(shield)
    pt.cv.over(_fill(pt.cv, hexcol('#06050a')), _outline(sm, 2.6))
    # domed shading of the plate: brighter at the upper left
    t = 0.95 - 0.35 * smoothstep(cy - 22 * s, cy + 50 * s, pt.cv.Y) - 0.15 * smoothstep(cx - 30 * s, cx + 30 * s, pt.cv.X)
    pt.cv.over(np.clip(metal(t, cfg['lock'], 0.9), 0, 4), _arr(sm))
    inner = pt.mask(lambda d: d.polygon([(cx - 21 * s, cy - 15 * s), (cx + 21 * s, cy - 15 * s), (cx + 21 * s, cy + 14 * s),
                                         (cx, cy + 40 * s), (cx - 21 * s, cy + 14 * s)], fill=255))
    edge = np.clip(_arr(sm) - _arr(inner), 0, 1)
    pt.cv.over(_fill(pt.cv, WHITE), edge * smoothstep(cy + 20 * s, cy - 22 * s, pt.cv.Y) * 0.25)
    if keyhole:
        kh = pt.mask(lambda d: (d.ellipse([cx - 7 * s, cy - 6 * s, cx + 7 * s, cy + 8 * s], fill=255),
                                d.polygon([(cx - 4 * s, cy + 4 * s), (cx + 4 * s, cy + 4 * s), (cx + 6 * s, cy + 24 * s),
                                           (cx - 6 * s, cy + 24 * s)], fill=255)))
        pt.flat(_arr(kh), '#050208')
    return cx, cy


def _ground(pt, c):
    cx, cy = c.p(c.W / 2 + 10, c.H + 4, c.D / 2)
    sh = pt.mask(lambda d: d.ellipse([cx - 190 * SC, cy - 34 * SC, cx + 190 * SC, cy + 30 * SC], fill=255))
    sh = sh.filter(ImageFilter.GaussianBlur(14 * SC))
    pt.flat(_arr(sh), '#000000', 0.55)


def _backglow(pt, c, cfg, sigma=150.0, rays=False):
    cx, cy = c.p(c.W / 2, -10, c.D / 2)
    Y, X = np.mgrid[0:CN, 0:CN].astype(np.float32)
    win = smoothstep(250 * SC, 175 * SC, np.sqrt((X - cx) ** 2 + (Y - cy) ** 2))     # fades out before the edges
    g = _radial(CN, cx, cy, sigma * SC) * cfg['glow_a'] * win
    if rays:
        ra = rays_alpha(CN, seed=cfg['seed'], nrays=22, core=0.12)
        ra = np.roll(np.roll(ra, int(cy - CN / 2), 0), int(cx - CN / 2), 1)
        pt.cv.over(_fill(pt.cv, hexcol('#fff0b0')), ra * 0.55 * win)
    pt.cv.over(_fill(pt.cv, hexcol(cfg['glow'])), np.clip(g, 0, 1))


def _seam_glow(pt, c, col, amount=1.0):
    W, D = c.W, c.D
    ln = pt.mask(lambda d: d.line([c.p(0, 0, -1), c.p(W, 0, -1), c.p(W, 0, D)], fill=255, width=int(4 * SC)))
    g = blur(_arr(ln), 9 * SC, wrap=False)
    pt.flat(np.clip(g * 2.2 * amount, 0, 1), col)
    pt.flat(_arr(ln), '#ffffff', 0.35 * amount)


def _sparkles(pt, pts, col='#ffffff', glow_col=None):
    m = pt.mask(lambda d: [_sparkle(d, x * SC, y * SC, r * SC) for x, y, r in pts])
    if glow_col:
        pt.flat(np.clip(blur(_arr(m), 5 * SC, wrap=False) * 2.5, 0, 1), glow_col)
    pt.flat(_arr(m), col)


def _sigil(d, cx, cy, sz, seed, w):
    """Abstract runic sigil from geometric primitives (circle, triangle, bars, chevrons, dots); no letters."""
    r = rng(seed)
    kind = seed % 4
    if kind == 0:     # circle crossed by a vertical bar with two dots
        d.ellipse([cx - sz * 0.55, cy - sz * 0.55, cx + sz * 0.55, cy + sz * 0.55], outline=255, width=w)
        d.line([(cx, cy - sz), (cx, cy + sz)], fill=255, width=w)
        for s in (-1, 1):
            d.ellipse([cx + s * sz * 0.85 - w, cy - w, cx + s * sz * 0.85 + w, cy + w], fill=255)
    elif kind == 1:   # inverted triangle with an inner dot and a crown of three spikes
        d.polygon([(cx - sz * 0.7, cy - sz * 0.5), (cx + sz * 0.7, cy - sz * 0.5), (cx, cy + sz * 0.75)], outline=255, width=w)
        d.line([(cx - sz * 0.7, cy - sz * 0.5), (cx - sz * 0.5, cy - sz), (cx, cy - sz * 0.5), (cx + sz * 0.5, cy - sz),
                (cx + sz * 0.7, cy - sz * 0.5)], fill=255, width=w)
        d.ellipse([cx - w * 1.2, cy - w * 1.2, cx + w * 1.2, cy + w * 1.2], fill=255)
    elif kind == 2:   # stacked chevrons in a diamond
        d.polygon([(cx, cy - sz), (cx + sz * 0.7, cy), (cx, cy + sz), (cx - sz * 0.7, cy)], outline=255, width=w)
        for k in (-0.35, 0.15):
            d.line([(cx - sz * 0.35, cy + k * sz), (cx, cy + (k + 0.3) * sz), (cx + sz * 0.35, cy + k * sz)], fill=255, width=w)
    else:             # eye-like lens with radiating ticks
        d.arc([cx - sz * 0.8, cy - sz * 0.9, cx + sz * 0.8, cy + sz * 0.5], 20, 160, fill=255, width=w)
        d.arc([cx - sz * 0.8, cy - sz * 0.5, cx + sz * 0.8, cy + sz * 0.9], 200, 340, fill=255, width=w)
        d.ellipse([cx - sz * 0.2, cy - sz * 0.2, cx + sz * 0.2, cy + sz * 0.2], fill=255)
        for a in (-2.3, -1.57, -0.84):
            d.line([(cx + math.cos(a) * sz * 0.75, cy + math.sin(a) * sz * 0.75),
                    (cx + math.cos(a) * sz * 1.05, cy + math.sin(a) * sz * 1.05)], fill=255, width=w)
    _ = r


def _snowflake(d, x, y, r, w, val=255):
    for k in range(6):
        a = k * math.pi / 3 + math.pi / 6
        ex, ey = x + math.cos(a) * r, y + math.sin(a) * r
        d.line([(x, y), (ex, ey)], fill=val, width=w)
        for t, l in ((0.5, 0.32), (0.75, 0.22)):
            bx, by = x + math.cos(a) * r * t, y + math.sin(a) * r * t
            for s in (-1, 1):
                b = a + s * 0.75
                d.line([(bx, by), (bx + math.cos(b) * r * l, by + math.sin(b) * r * l)], fill=val, width=max(1, w - 1))
    d.ellipse([x - w, y - w, x + w, y + w], fill=val)


def _bat(d, x, y, s, val=255, flip=1):
    """Bat silhouette, wings spread, scalloped trailing edge."""
    pts = [(0, -6), (4, -12), (6, -5), (14, -9), (30, -16), (46, -10), (54, 0), (44, 2), (38, 10), (30, 4), (22, 12),
           (14, 4), (6, 8), (0, 10)]
    full = [(x + flip * px * s, y + py * s) for px, py in pts] + [(x - flip * px * s, y + py * s) for px, py in pts[::-1]]
    d.polygon(full, fill=val)
    d.ellipse([x - 7 * s, y - 9 * s, x + 7 * s, y + 12 * s], fill=val)


def _pumpkin(pt, cx, cy, r):
    cv = pt.cv
    o = pt.mask(lambda d: d.ellipse([cx - r * 1.35, cy - r * 1.0, cx + r * 1.35, cy + r * 1.0], fill=255))
    pt.flat(_outline(o, 2.6), '#100404')
    for dx, sc, col in ((-0.62, 0.62, '#d85a08'), (0.62, 0.62, '#d85a08'), (-0.3, 0.8, '#f07a10'), (0.3, 0.8, '#f07a10'),
                        (0.0, 0.86, '#ff8c1a')):
        rgb, a, _, _ = ellipsoid(cv, cx + dx * r, cy, r * sc * 0.78, r * 0.98, hexcol(col), spec=0.5, shin=20, amb=0.35, rim=0.3)
        o2 = smoothstep(0.0, 0.25, a) - a
        cv.over(_fill(cv, hexcol('#5a1a00')), np.clip(o2 * 3, 0, 1) * 0.6)
        cv.over(rgb, a)
    st = pt.mask(lambda d: d.polygon([(cx - 0.12 * r, cy - 0.9 * r), (cx + 0.14 * r, cy - 0.9 * r), (cx + 0.3 * r, cy - 1.4 * r),
                                      (cx + 0.12 * r, cy - 1.45 * r)], fill=255))
    pt.flat(_outline(st, 1.6), '#100404')
    pt.flat(_arr(st), '#4a6a1a')
    face = pt.mask(lambda d: (
        d.polygon([(cx - 0.62 * r, cy - 0.05 * r), (cx - 0.22 * r, cy - 0.05 * r), (cx - 0.42 * r, cy - 0.42 * r)], fill=255),
        d.polygon([(cx + 0.62 * r, cy - 0.05 * r), (cx + 0.22 * r, cy - 0.05 * r), (cx + 0.42 * r, cy - 0.42 * r)], fill=255),
        d.polygon([(cx - 0.7 * r, cy + 0.2 * r), (cx - 0.45 * r, cy + 0.32 * r), (cx - 0.3 * r, cy + 0.22 * r),
                   (cx - 0.12 * r, cy + 0.36 * r), (cx + 0.05 * r, cy + 0.24 * r), (cx + 0.24 * r, cy + 0.38 * r),
                   (cx + 0.42 * r, cy + 0.26 * r), (cx + 0.7 * r, cy + 0.2 * r), (cx + 0.5 * r, cy + 0.6 * r),
                   (cx, cy + 0.68 * r), (cx - 0.5 * r, cy + 0.6 * r)], fill=255)))
    fm = _arr(face)
    pt.flat(np.clip(blur(fm, 0.18 * r, wrap=False) * 1.4, 0, 1), '#ffb020', 0.8)
    pt.flat(fm, '#fff070')


def _bow(pt, x, y, s, col=('#3a2406', '#f0f0f0', '#ffffff'), edge='#e0b040'):
    cv = pt.cv

    def loops(d):
        for side in (-1, 1):
            d.polygon([(x, y), (x + side * 44 * s, y - 34 * s), (x + side * 58 * s, y - 14 * s), (x + side * 46 * s, y + 8 * s)], fill=255)
            d.polygon([(x, y), (x + side * 22 * s, y + 44 * s), (x + side * 10 * s, y + 46 * s), (x + side * 2 * s, y + 30 * s)], fill=255)
    lm = pt.mask(loops)
    pt.flat(_outline(lm, 2.2), edge)
    t = 0.95 - 0.4 * smoothstep(y - 34 * s, y + 46 * s, cv.Y)
    cv.over(np.clip(metal(t, ('#8a8a96', '#e8e8f0', '#ffffff'), 0.6), 0, 4), _arr(lm))
    inner = pt.mask(lambda d: [d.polygon([(x + sd * 8 * s, y - 2 * s), (x + sd * 40 * s, y - 24 * s), (x + sd * 48 * s, y - 12 * s),
                                          (x + sd * 38 * s, y + 2 * s)], fill=255) for sd in (-1, 1)])
    pt.flat(_arr(inner), '#9aa0b4', 0.45)
    k = pt.mask(lambda d: d.ellipse([x - 11 * s, y - 10 * s, x + 11 * s, y + 10 * s], fill=255))
    pt.flat(_outline(k, 1.8), edge)
    rgb, a, _, _ = ellipsoid(cv, x, y, 10 * s, 9 * s, hexcol('#f4f4f8'), spec=0.6, shin=20, amb=0.45)
    cv.over(rgb, a)


def _pine_sprig(pt, x, y, s, ang, seed):
    rr = rng(seed)
    ux, uy = math.cos(ang), math.sin(ang)
    L = 70 * s
    m = Image.new('L', (CN, CN), 0)
    d = ImageDraw.Draw(m)
    d.line([(x, y), (x + ux * L, y + uy * L)], fill=255, width=int(3 * s))
    for i in range(26):
        t = 0.08 + 0.9 * i / 26
        bx, by = x + ux * L * t, y + uy * L * t
        for side in (-1, 1):
            a = ang + side * rr.uniform(0.7, 1.1)
            ln = (18 - 8 * t) * s * rr.uniform(0.8, 1.1)
            d.line([(bx, by), (bx + math.cos(a) * ln, by + math.sin(a) * ln)], fill=255, width=max(2, int(2.2 * s)))
    m = _aa(m)
    pt.flat(_outline(m, 1.4), '#04140a')
    t = smoothstep(y - 40 * s, y + 40 * s, pt.cv.Y)
    pt.cv.over(lerp(hexcol('#3aa050'), hexcol('#0e4a22'), t), _arr(m))


def _bauble(pt, x, y, r, col):
    o = pt.mask(lambda d: d.ellipse([x - r, y - r, x + r, y + r], fill=255))
    pt.flat(_outline(o, 1.6), '#120406')
    rgb, a, _, _ = ellipsoid(pt.cv, x, y, r, r, hexcol(col), spec=1.4, shin=40, amb=0.35, rim=0.6)
    pt.cv.over(rgb, a)
    cap = pt.mask(lambda d: d.rectangle([x - r * 0.3, y - r * 1.2, x + r * 0.3, y - r * 0.82], fill=255))
    pt.flat(_arr(cap), hexcol('#e0b040'))


def case_art(path, cid):
    cfg = CASES[cid]
    c = Chest()
    pt = Painter(cfg['seed'])
    W, H, D = c.W, c.H, c.D
    theme = cid.split('_', 1)[1]
    _backglow(pt, c, cfg, sigma=170 if theme in ('legendary', 'mythic') else 150, rays=theme in ('legendary',))
    if theme == 'halloween':
        bm = pt.mask(lambda d: [_bat(d, x * SC, y * SC, s * SC, flip=f) for x, y, s, f in
                                ((92, 120, 1.0, 1), (420, 92, 1.25, -1), (446, 210, 0.75, 1), (60, 238, 0.7, -1))])
        pt.flat(np.clip(blur(_arr(bm), 6 * SC, wrap=False) * 2.0, 0, 1), '#b050ff', 0.8)
        pt.flat(_arr(bm), '#0a0610')
    if theme == 'newyear':
        fl = pt.mask(lambda d: [_snowflake(d, x * SC, y * SC, r * SC, int(2.6 * SC)) for x, y, r in
                                ((70, 110, 20), (440, 96, 26), (468, 236, 14), (46, 250, 13), (400, 30, 11), (120, 40, 10))])
        pt.flat(np.clip(blur(_arr(fl), 4 * SC, wrap=False) * 2.0, 0, 1), '#a0d8ff', 0.7)
        pt.flat(_arr(fl), '#ffffff')
    _ground(pt, c)
    lock = theme not in ('newyear', 'halloween')
    _chest_body(pt, c, cfg, straps=True, lock=False)
    seam = {'epic': ('#c070ff', 0.8), 'mythic': ('#ff2010', 1.0), 'legendary': ('#ffe080', 1.2),
            'halloween': ('#ff8a10', 0.9)}.get(theme)
    if seam:     # light leaking from under the lid (drawn below the lock)
        _seam_glow(pt, c, *seam)
    if lock:
        _lock(pt, c, cfg)

    if theme == 'epic':
        for x in (W * 0.17 + 12, W * 0.83 - 12):
            px, py = c.p(x, H / 2, -3)
            pt.gem(px, py, 7 * SC, '#40e0ff')
        px, py = c.lid(W / 2, 0.9, 1)
        pt.gem(px, py, 11 * SC, '#ff40e0')
        lx, ly = c.p(W / 2, 0, -6)
        pt.gem(lx, ly - 30 * SC, 6 * SC, '#ff40e0')
        _sparkles(pt, ((70, 150, 14), (450, 120, 18), (430, 300, 10), (96, 330, 9)), glow_col='#c070ff')
    elif theme == 'mythic':
        # horns on the lid ends (black steel)
        for x, f in ((0, -1), (W, 1)):
            bx, by = c.lid(x, 0.35, 0)
            hm = pt.mask(lambda d: d.polygon([(bx - 10 * SC * f, by + 8 * SC), (bx + 10 * SC * f, by - 14 * SC),
                                              (bx + 40 * SC * f, by - 46 * SC), (bx + 6 * SC * f, by + 12 * SC)], fill=255))
            pt.flat(_outline(hm, 2.4), '#000000')
            t = 0.9 - 0.5 * smoothstep(by - 46 * SC, by + 12 * SC, pt.cv.Y)
            pt.cv.over(np.clip(metal(t, cfg['trim'], 0.9), 0, 4), _arr(hm))
        # glowing sigils on the front panels and the lid
        w = int(2.6 * SC)
        sig = pt.mask(lambda d: [
            _sigil(d, *c.p(x, y, -0.5), 15 * SC, s, w) for x, y, s in
            ((W * 0.085, H * 0.5, 1), (W * 0.37, H * 0.55, 2), (W * 0.63, H * 0.55, 3), (W * 0.915, H * 0.5, 0))])
        sm = _arr(sig)
        pt.flat(np.clip(blur(sm, 5 * SC, wrap=False) * 2.4, 0, 1), '#ff3010', 0.9)
        pt.flat(sm, '#ffb070')
        lsig = pt.mask(lambda d: [_sigil(d, *c.lid(x, 1.05, 0), 13 * SC, s, w) for x, s in ((W * 0.37, 4), (W * 0.63, 5))])
        lm = _arr(lsig)
        pt.flat(np.clip(blur(lm, 5 * SC, wrap=False) * 2.4, 0, 1), '#ff3010', 0.9)
        pt.flat(lm, '#ffb070')
        lx, ly = c.p(W / 2, 0, -6)
        pt.gem(lx, ly + 10 * SC, 7 * SC, '#ff1a1a', setting=('#020204', '#2a2a32', '#a0a0b0'))
        _sparkles(pt, ((80, 140, 12), (448, 128, 15), (440, 320, 9)), col='#ffd0c0', glow_col='#ff3020')
    elif theme == 'legendary':
        px, py = c.lid(W / 2, 0.95, 1)
        pt.gem(px, py, 12 * SC, '#fff6e0', setting=cfg['trim'])
        for x in (W * 0.17 + 12, W * 0.83 - 12):
            qx, qy = c.p(x, H / 2, -3)
            pt.gem(qx, qy, 7 * SC, '#ff9a20', setting=cfg['trim'])
        lx, ly = c.p(W / 2, 0, -6)
        pt.gem(lx, ly - 30 * SC, 6 * SC, '#ff4040', setting=cfg['trim'])
        _sparkles(pt, ((64, 120, 18), (456, 110, 22), (440, 300, 12), (80, 320, 11), (250, 36, 14), (360, 50, 9),
                       (150, 60, 9)), glow_col='#ffd040')
    elif theme == 'uncommon':
        lx, ly = c.p(W / 2, 0, -6)
        pt.gem(lx, ly - 30 * SC, 6 * SC, '#30e060', setting=cfg['lock'])
        _sparkles(pt, ((76, 150, 11), (446, 130, 13)), glow_col='#60ff90')
    elif theme == 'newyear':
        # white ribbon with gold edges: vertical over the front + lid, horizontal around the body
        rw = 15.0
        x0, x1 = W / 2 - rw, W / 2 + rw
        rib = ('#7a7a88', '#e6e6ee', '#ffffff')
        pt.part(c.front(0, W, H / 2 - rw, H / 2 + rw, z=-3) + c.side(0, D, H / 2 - rw, H / 2 + rw, r=2), rib, 0.5, ow=1.6,
                outline='#c89a30')
        pt.part(c.front(x0, x1, -1, H + 1, z=-4) + c.lid_strip(x0, x1, 0, None, r=4), rib, 0.5, ow=1.6, outline='#c89a30')
        gl = pt.mask(lambda d: [d.line([c.p(x, H + 1, -4), c.p(x, 0, -4)] + [c.lid(x, t, 4) for t in np.linspace(0, c.thmax, 24)],
                                       fill=255, width=int(2.4 * SC)) for x in (x0 + 3.5, x1 - 3.5)]
                     + [d.line([c.p(0, y, -3), c.p(W, y, -3), c.p(W + 2, y, D)], fill=255, width=int(2.4 * SC))
                        for y in (H / 2 - rw + 3.5, H / 2 + rw - 3.5)])
        pt.flat(_arr(gl), hexcol('#e8b840'))
        # snow resting on the lid top
        th0 = 0.95
        snow = []
        rr = rng(61)
        n = 40
        for i in range(n + 1):
            x = W * i / n
            snow.append(c.lid(x, th0 + rr.uniform(-0.12, 0.12) + 0.08 * math.sin(i * 0.9), 5))
        top = [c.lid(x, c.thmax, 5) for x in np.linspace(W, 0, 12)]
        cap = [c.lid(W + 4, t, 5) for t in np.linspace(c.thmax, th0, 8)]
        sm = pt.mask(lambda d: d.polygon(snow + cap[::-1][:0] + top, fill=255))
        pt.flat(_outline(sm, 1.4), '#8aa0c0')
        t = 1.0 - 0.25 * smoothstep(c.lid(0, c.thmax)[1], c.lid(0, th0)[1], pt.cv.Y)
        pt.cv.over(lerp(hexcol('#c8d8f0'), hexcol('#ffffff'), t), _arr(sm))
        bx, by = c.lid(W / 2, 1.05, 6)
        _pine_sprig(pt, bx - 10 * SC, by + 6 * SC, SC, math.radians(200), 7)
        _pine_sprig(pt, bx + 10 * SC, by + 6 * SC, SC, math.radians(-25), 8)
        _bow(pt, bx, by - 4 * SC, SC)
        _bauble(pt, bx - 52 * SC, by + 10 * SC, 9 * SC, '#e01a2a')
        _bauble(pt, bx + 56 * SC, by + 4 * SC, 9 * SC, '#f0c040')
        _bauble(pt, bx - 76 * SC, by + 2 * SC, 7 * SC, '#c0d0ff')
        _sparkles(pt, ((90, 300, 10), (430, 330, 9), (380, 140, 8)), glow_col='#ffe090')
    elif theme == 'halloween':
        lx, ly = c.p(W / 2, 6, -8)
        _pumpkin(pt, lx, ly, 26 * SC)
        # purple wisps rising from the seam
        _sparkles(pt, ((120, 150, 9), (400, 140, 11)), col='#ffd0ff', glow_col='#b050ff')
    elif theme == 'common':
        pass
    _save(path, pt.cv, 512, shadow=False)


# =========================================================================== case-opening UI
def _save_white(path, alpha):
    n = alpha.shape[0]
    rgb = np.full((n, n, 3), 255, np.uint8)
    save_image(path, Image.fromarray(np.dstack([rgb, (np.clip(alpha, 0, 1) * 255 + 0.5).astype(np.uint8)]), 'RGBA'))


def ui_rays(path):
    _save_white(path, rays_alpha(512, seed=31, nrays=24))


def ui_glow(path):
    n = 256
    Y, X = np.mgrid[0:n, 0:n].astype(np.float32)
    r = np.sqrt((X + 0.5 - n / 2) ** 2 + (Y + 0.5 - n / 2) ** 2) / (n / 2)
    a = np.exp(-(r / 0.42) ** 2) * 0.85 + np.exp(-(r / 0.14) ** 2) * 0.15
    a *= smoothstep(1.0, 0.8, r)
    _save_white(path, a)


def ui_reel_frame(path):
    n = 1024
    s = n / 256.0
    Y, X = np.mgrid[0:n, 0:n].astype(np.float32)
    X, Y = (X + 0.5) / s, (Y + 0.5) / s

    def sdf(m, r):
        dx = np.maximum(np.abs(X - 128) - (128 - m - r), 0)
        dy = np.maximum(np.abs(Y - 128) - (128 - m - r), 0)
        return np.sqrt(dx * dx + dy * dy) - r
    outer, inner = sdf(6, 26), sdf(16, 17)
    a_out = smoothstep(0.7, -0.7, outer)
    a_in = smoothstep(0.7, -0.7, inner)
    ring = a_out * (1 - a_in)
    # border: light at the top, mid grey at the bottom, bright outer lip
    g = lerp(np.float32(1.0), np.float32(0.72), smoothstep(10, 250, Y))
    g = np.maximum(g, smoothstep(-4.0, -1.0, outer) * smoothstep(140, 20, Y))
    g = g * (1 - 0.18 * smoothstep(-2.5, 0.5, inner) * a_out)        # inner edge groove
    # inner well: faint white wash (tint shows through), bottom rarity band fully opaque
    wash = 0.16 + 0.12 * smoothstep(120, 20, Y)
    band = smoothstep(196, 199, Y) * a_in
    col = np.where(ring[..., None] > 0, g[..., None], 1.0) * np.ones((1, 1, 3), np.float32)
    col = np.where(band[..., None] > 0, (0.95 - 0.12 * smoothstep(200, 236, Y))[..., None], col)
    col = np.where((ring < 0.01)[..., None] & (band < 0.01)[..., None], 1.0, col)
    alpha = np.maximum(ring, a_in * np.maximum(wash, band * 0.95))
    col = col.reshape(256, 4, 256, 4, 3).mean((1, 3))
    alpha = alpha.reshape(256, 4, 256, 4).mean((1, 3))
    save_image(path, Image.fromarray(np.dstack([(np.clip(col, 0, 1) * 255 + 0.5).astype(np.uint8),
                                                (np.clip(alpha, 0, 1) * 255 + 0.5).astype(np.uint8)]), 'RGBA'))


# =========================================================================== reward icons (256)
def _diamond(cv, cx, cy, w, col, tilt=0.0):
    """Brilliant-cut gem, side view: table, crown facets, girdle, pavilion facets."""
    h1, h2 = w * 0.32, w * 0.62
    ca, sa = math.cos(tilt), math.sin(tilt)

    def T(pts):
        return [(cx + x * ca - y * sa, cy + x * sa + y * ca) for x, y in pts]
    hw, tw = w / 2, w * 0.27
    gird = [(-hw, 0), (-hw * 0.5, 0), (0, 0), (hw * 0.5, 0), (hw, 0)]
    out = T([(-tw, -h1), (tw, -h1), (hw, 0), (0, h2), (-hw, 0)])
    o = cv.mask_poly(out)
    cv.over(_fill(cv, hexcol('#06142a')), smoothstep(0.03, 0.3, blur(o, w * 0.035, wrap=False)))
    base = hexcol(col)
    facets = [
        ([(-tw, -h1), (tw, -h1), (hw * 0.5, 0), (-hw * 0.5, 0)], 1.25),      # table + front crown
        ([(-tw, -h1), (-hw * 0.5, 0), (-hw, 0)], 1.0),
        ([(tw, -h1), (hw, 0), (hw * 0.5, 0)], 0.6),
        ([(-hw, 0), (-hw * 0.5, 0), (0, h2)], 0.75),
        ([(-hw * 0.5, 0), (0, 0), (0, h2)], 1.05),
        ([(0, 0), (hw * 0.5, 0), (0, h2)], 0.55),
        ([(hw * 0.5, 0), (hw, 0), (0, h2)], 0.38),
    ]
    for pts, k in facets:
        cv.over(_fill(cv, np.minimum(base * k + (0.15 if k > 1.1 else 0), 1.6)), cv.mask_poly(T(pts)))
    # table highlight + girdle line
    cv.over(_fill(cv, WHITE), cv.mask_poly(T([(-tw * 0.8, -h1 * 0.9), (tw * 0.1, -h1 * 0.9), (-hw * 0.2, -h1 * 0.25),
                                              (-hw * 0.55, -h1 * 0.2)])) * 0.6)
    gl = cv.mask_draw(lambda d: d.line(T(gird), fill=255, width=max(2, int(w * 0.02))))
    cv.over(_fill(cv, hexcol('#e8fbff')), gl * 0.7)


def reward_diamonds(path):
    cv = Canvas(1024)
    g = _radial(1024, 512, 560, 300) * 0.55
    cv.over(_fill(cv, hexcol('#40c8ff')), g)
    for x, y, w, t, col in ((330, 470, 300, -0.25, '#4ab8ff'), (700, 480, 290, 0.22, '#2a98f0'),
                            (520, 400, 330, 0.02, '#64d4ff'), (300, 700, 360, -0.12, '#3aa8ff'),
                            (730, 700, 370, 0.14, '#58c8ff'), (515, 690, 430, 0.0, '#7ae0ff')):
        _diamond(cv, x, y, w, col, t)
    sm = cv.mask_draw(lambda d: [_sparkle(d, x, y, r, thin=0.13) for x, y, r in
                                 ((250, 330, 70), (800, 310, 56), (640, 560, 48), (180, 800, 40), (870, 820, 46))])
    cv.over(_fill(cv, hexcol('#bff4ff')), np.clip(blur(sm, 14, wrap=False) * 2, 0, 1) * 0.7)
    cv.over(_fill(cv, WHITE), sm)
    _save(path, cv, 256, shadow_off=(2, 4), shadow_blur=3.0, shadow_a=0.45)


def reward_skin(path):
    cv = Canvas(1024)
    g = _radial(1024, 512, 520, 320) * 0.45
    cv.over(_fill(cv, hexcol('#ff8ad0')), g)
    # palette: blob with thumb hole and notch
    pal = cv.mask_draw(lambda d: d.ellipse([110, 250, 900, 860], fill=255))
    cut = cv.mask_draw(lambda d: (d.ellipse([250, 600, 380, 720], fill=255), d.ellipse([60, 520, 300, 760], fill=255)))
    pal = np.clip(pal - cut, 0, 1)
    cv.over(_fill(cv, hexcol('#1a0c04')), smoothstep(0.03, 0.3, blur(pal, 14, wrap=False)))
    rgb, a, _, _ = ellipsoid(cv, 505, 555, 395, 305, hexcol('#e8c088'), spec=0.4, shin=16, amb=0.5, rim=0.25)
    cv.over(rgb, pal)
    for x, y, r, col in ((380, 380, 62, '#ff2a3a'), (560, 330, 60, '#ffcc1a'), (730, 400, 58, '#20b0ff'),
                         (780, 580, 56, '#38d860'), (640, 720, 56, '#b048ff'), (470, 760, 46, '#ffffff')):
        o = cv.mask_draw(lambda d: d.ellipse([x - r * 1.1, y - r, x + r * 1.1, y + r], fill=255))
        cv.over(_fill(cv, hexcol('#3a2410')), smoothstep(0.03, 0.3, blur(o, 6, wrap=False)) * 0.8)
        rgb, a, _, _ = ellipsoid(cv, x, y, r * 1.05, r * 0.92, hexcol(col), spec=1.2, shin=40, amb=0.45, rim=0.4)
        cv.over(rgb, a)
    # feather lying across the palette as the brush
    bx, by, ang, ln, wd = 250, 880, -0.95, 760, 190
    fp = feather_poly(bx, by, ang, ln, wd, curl=-0.1)
    fm = cv.mask_poly(fp)
    cv.over(_fill(cv, hexcol('#06101a')), smoothstep(0.03, 0.3, blur(fm, 10, wrap=False)))
    t = np.clip(((cv.X - bx) * math.cos(ang) + (cv.Y - by) * math.sin(ang)) / ln, 0, 1)
    cv.over(lerp(hexcol('#10c0c0'), hexcol('#ff40c0'), smoothstep(0.1, 0.95, t)) * (0.85 + 0.3 * smoothstep(0.6, 0.0, t))[..., None], fm)
    ux, uy = math.cos(ang), math.sin(ang)
    px, py = -uy, ux
    barbs = cv.mask_draw(lambda d: [d.line([(bx + ux * ln * k, by + uy * ln * k),
                                             (bx + ux * ln * (k + 0.1) + s * px * wd * 0.42, by + uy * ln * (k + 0.1) + s * py * wd * 0.42)],
                                            fill=255, width=6) for k in np.linspace(0.2, 0.8, 7) for s in (-1, 1)])
    cv.over(_fill(cv, hexcol('#04121c')), barbs * fm * 0.35)
    q = cv.mask_draw(lambda d: d.line([(bx - ux * 40, by - uy * 40), (bx + ux * ln * 0.92, by + uy * ln * 0.92)], fill=255, width=12))
    cv.over(_fill(cv, hexcol('#fff6e0')), q)
    _save(path, cv, 256, shadow_off=(2, 4), shadow_blur=3.0, shadow_a=0.45)


def reward_bird(path):
    cv = Canvas(1024)
    cv.over(_fill(cv, hexcol('#80d0ff')), _radial(1024, 512, 520, 300) * 0.5)
    def body(d):     # generic perched songbird facing right: body, head, beak, tail, legs
        ca, sa = math.cos(-0.38), math.sin(-0.38)
        d.polygon([(480 + 235 * math.cos(t) * ca - 160 * math.sin(t) * sa, 580 + 235 * math.cos(t) * sa + 160 * math.sin(t) * ca)
                   for t in np.linspace(0, 2 * math.pi, 64)], fill=255)
        d.ellipse([545, 265, 775, 495], fill=255)
        d.polygon([(750, 345), (888, 392), (752, 432)], fill=255)
        d.polygon([(330, 610), (92, 770), (112, 815), (196, 812), (372, 700)], fill=255)
        for x0, x1 in ((452, 432), (536, 540)):
            d.line([(x0, 700), (x1, 860)], fill=255, width=20)
            d.line([(x1 - 46, 868), (x1 + 52, 868)], fill=255, width=18)
    bm = cv.mask_draw(body)
    wing = cv.mask_poly(feather_poly(640, 470, math.radians(158), 430, 210, curl=0.12))
    wing *= bm
    cv.over(_fill(cv, hexcol('#061428')), smoothstep(0.03, 0.3, blur(bm, 12, wrap=False)))
    cv.over(lerp(hexcol('#ffffff'), hexcol('#5ab4ff'), smoothstep(250, 860, cv.Y)), bm)
    cv.over(_fill(cv, WHITE), bm * smoothstep(560, 250, cv.Y) * 0.25)
    cv.over(_fill(cv, hexcol('#0a2a5a')), np.clip(blur(wing, 6, wrap=False) * 1.4 - wing, 0, 1) * 0.6)
    cv.over(lerp(hexcol('#9ad4ff'), hexcol('#2a78d8'), smoothstep(380, 760, cv.Y)), wing)
    cuts = cv.mask_draw(lambda d: [d.line([(640 - 120 * k, 470 + 30 * k), (640 - 120 * k - 230 + 40 * k, 470 + 30 * k + 120 - 10 * k)],
                                          fill=255, width=9) for k in (0.6, 1.2, 1.8)])
    cv.over(_fill(cv, hexcol('#0a2a5a')), cuts * wing * 0.55)
    eye = cv.mask_draw(lambda d: d.ellipse([672, 344, 708, 380], fill=255))
    cv.over(_fill(cv, hexcol('#061428')), eye)
    cv.over(_fill(cv, WHITE), cv.mask_draw(lambda d: d.ellipse([682, 350, 694, 362], fill=255)))
    sm = cv.mask_draw(lambda d: [_sparkle(d, x, y, r, thin=0.14) for x, y, r in
                                 ((830, 230, 110), (180, 230, 60), (880, 560, 55), (700, 860, 44), (230, 820, 38))])
    cv.over(_fill(cv, hexcol('#ffd040')), np.clip(blur(sm, 16, wrap=False) * 2.2, 0, 1) * 0.8)
    cv.over(lerp(hexcol('#fffbe0'), hexcol('#ffd040'), 0.3) * np.ones((1024, 1024, 1), np.float32), sm)
    _save(path, cv, 256, shadow_off=(2, 4), shadow_blur=3.0, shadow_a=0.45)


# =========================================================================== ability icons (128, square frame)
def ab_vampire_drain(d, s):
    # heart (prey) at the lower right, a hummingbird at the upper left with its beak in it,
    # blood droplets drawn up along the beak toward the bird
    hx, hy, r = 86, 84, 17
    d.ellipse([(hx - r) * s, (hy - r * 0.95) * s, (hx + 2) * s, (hy + r * 0.1) * s], fill=255)
    d.ellipse([(hx - 2) * s, (hy - r * 0.95) * s, (hx + r) * s, (hy + r * 0.1) * s], fill=255)
    d.polygon([((hx - r + 0.6) * s, (hy - 3) * s), ((hx + r - 0.6) * s, (hy - 3) * s), (hx * s, (hy + r + 3) * s)], fill=255)
    # hummingbird: body, head, long beak, raised wings, forked tail
    d.ellipse([28 * s, 34 * s, 54 * s, 50 * s], fill=255)
    d.ellipse([46 * s, 28 * s, 60 * s, 42 * s], fill=255)
    d.polygon([(57 * s, 36 * s), (60 * s, 33 * s), (80 * s, 66 * s), (78 * s, 68 * s)], fill=255)
    d.polygon([(30 * s, 46 * s), (14 * s, 56 * s), (20 * s, 48 * s), (12 * s, 46 * s), (28 * s, 41 * s)], fill=255)
    for k, (ang, ln) in enumerate(((-1.95, 30), (-2.3, 26), (-2.65, 20))):
        bx, by = 42, 38
        d.polygon([(bx * s, by * s), ((bx + math.cos(ang - 0.12) * ln) * s, (by + math.sin(ang - 0.12) * ln) * s),
                   ((bx + math.cos(ang + 0.12) * ln) * s, (by + math.sin(ang + 0.12) * ln) * s)], fill=200 - k * 30)
    d.ellipse([51.5 * s, 32 * s, 55.5 * s, 36 * s], fill=0)
    # droplets: teardrops travelling from the heart toward the bird (points face the heart)
    for t, rd in ((0.25, 3.6), (0.5, 3.0), (0.75, 2.4)):
        x, y = 100 - 52 * t * 0 + (64 - 100) * t + 0, 58 + (24 - 58) * t
        x = 104 - 44 * t
        y = 64 - 40 * t
        d.ellipse([(x - rd) * s, (y - rd) * s, (x + rd) * s, (y + rd) * s], fill=230)
        d.polygon([((x - rd * 0.8) * s, (y + rd * 0.4) * s), ((x + rd * 0.3) * s, (y + rd * 0.9) * s),
                   ((x - rd * 0.2 + 3.5) * s, (y + rd + 3.5) * s)], fill=230)
    # siphon arc
    d.arc([70 * s, 18 * s, 118 * s, 70 * s], 200, 300, fill=150, width=int(2.4 * s))


def ab_fire_nova(d, s):
    cx, cy = 64, 64
    # ring of fire: flame tongues pointing outward around a burning ring, bright core
    n = 12
    for i in range(n):
        a = 2 * math.pi * i / n + 0.12
        for k, (r0, ln, w, v) in enumerate(((22, 26 if i % 2 == 0 else 18, 7.5, 255),)):
            ux, uy = math.cos(a), math.sin(a)
            px, py = -uy, ux
            bx, by = cx + ux * r0, cy + uy * r0
            tipx, tipy = bx + ux * ln + px * 4, by + uy * ln + py * 4
            pts = [(bx + px * w, by + py * w)]
            for t in np.linspace(0.2, 0.9, 5):
                cxp, cyp = bx + ux * ln * t, by + uy * ln * t
                ww = w * (1 - t) ** 0.8
                pts.append((cxp + px * ww + px * 3 * t, cyp + py * ww + py * 3 * t))
            pts.append((tipx, tipy))
            for t in np.linspace(0.9, 0.2, 5):
                cxp, cyp = bx + ux * ln * t, by + uy * ln * t
                ww = w * (1 - t) ** 0.8
                pts.append((cxp - px * ww + px * 2 * t, cyp - py * ww + py * 2 * t))
            pts.append((bx - px * w, by - py * w))
            d.polygon([(x * s, y * s) for x, y in pts], fill=v)
    d.ellipse([(cx - 25) * s, (cy - 25) * s, (cx + 25) * s, (cy + 25) * s], outline=255, width=int(6 * s))
    d.ellipse([(cx - 15) * s, (cy - 15) * s, (cx + 15) * s, (cy + 15) * s], outline=150, width=int(2.5 * s))
    d.ellipse([(cx - 7) * s, (cy - 7) * s, (cx + 7) * s, (cy + 7) * s], fill=220)
    for i in range(8):
        a = 2 * math.pi * i / 8 + 0.4
        r0, r1 = 52, 58
        d.line([((cx + math.cos(a) * r0) * s, (cy + math.sin(a) * r0) * s), ((cx + math.cos(a) * r1) * s, (cy + math.sin(a) * r1) * s)],
               fill=170, width=int(2.4 * s))


# =========================================================================== skin patterns (512, tileable)
SN = 512


def hx(s):
    s = s.lstrip('#')
    return np.array([int(s[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], np.float32)


def grad(t, cols):
    """Evenly spaced sRGB colour ramp."""
    t = np.clip(t, 0, 1) * (len(cols) - 1)
    i = np.clip(np.floor(t).astype(np.int32), 0, len(cols) - 2)
    f = (t - i)[..., None]
    c = np.stack([hx(x) for x in cols])
    return c[i] * (1 - f) + c[i + 1] * f


def fbm(seed, beta=2.0, fmin=1.0, fmax=None, stretch=(1.0, 1.0)):
    return spectral_noise(SN, SN, seed, beta=beta, fmin=fmin, fmax=fmax, stretch=stretch)


def wdraw(fn, ss=2, mode='L'):
    """Draw with 3x3 wrapped offsets on a supersampled tile; fn(d, ox, oy, s) draws at offset (ox,oy) in tile px."""
    n = SN * ss
    im = Image.new(mode, (n, n), 0)
    d = ImageDraw.Draw(im)
    for oy in (-SN, 0, SN):
        for ox in (-SN, 0, SN):
            fn(d, ox, oy, ss)
    return _arr(im.resize((SN, SN), Image.BOX))


def _UV():
    Y, X = np.mgrid[0:SN, 0:SN].astype(np.float32)
    return (X + 0.5) / SN, (Y + 0.5) / SN


def _save_skin(path, rgb, alpha=None):
    """Light wrapped blur (pixel noise is pointless under the feather detail) and 64 colour levels per
    channel, which keeps the 12 skins at about 4 MB in total."""
    a = np.ones(rgb.shape[:2], np.float32) if alpha is None else alpha
    rgb = np.round(np.clip(blur(np.clip(rgb, 0, 1), 0.6), 0, 1) * 63.0) / 63.0
    out = np.dstack([rgb, np.clip(a, 0, 1)])
    save_image(path, Image.fromarray((out * 255 + 0.5).astype(np.uint8), 'RGBA'))


def _points(seed, n):
    r = rng(seed)
    return r.random((n, 2)) * SN, r.random(n)


def skin_galaxy(path):
    u, v = _UV()
    n1 = normalize01(fbm(201, beta=2.6))
    n2 = normalize01(fbm(202, beta=2.2, fmin=2))
    n3 = normalize01(fbm(203, beta=1.8, fmin=3))
    base = grad(n1 * 0.85, ['#060a24', '#0e1650', '#26207a', '#4a2a9a'])
    neb = smoothstep(0.55, 0.85, n2)[..., None]
    base = base * (1 - neb * 0.7) + (grad(n3, ['#7a2ab0', '#c040c8', '#50a0ff'])) * neb * 0.7
    base += hx('#2a60ff') * (smoothstep(0.7, 0.95, n3) * 0.25)[..., None]
    pts, b = _points(204, 520)
    st = wdraw(lambda d, ox, oy, s: [d.ellipse([(x + ox - 0.5 - 1.4 * k) * s, (y + oy - 0.5 - 1.4 * k) * s,
                                                (x + ox + 0.5 + 1.4 * k) * s, (y + oy + 0.5 + 1.4 * k) * s], fill=int(150 + 105 * k))
                                     for (x, y), k in zip(pts, b ** 3)])
    big, _ = _points(205, 14)
    sp = wdraw(lambda d, ox, oy, s: [_sparkle(d, (x + ox) * s, (y + oy) * s, 9 * s, thin=0.12) for x, y in big], ss=3)
    glow = blur(st + sp, 2.0)
    rgb = base + (st + sp)[..., None] * (1 - base) + glow[..., None] * hx('#a0c0ff') * 0.6
    _save_skin(path, rgb)


def skin_bee(path):
    u, v = _UV()
    warp = fbm(211, beta=2.4, fmin=2) * 0.018
    fur = band_noise(SN, SN, 212, 40, 160, stretch=(1.0, 0.12)) * 0.5       # streaks along v (fur hairs)
    ph = (v + warp + fur * 0.006) * 4.0
    st = 0.5 + 0.5 * np.cos(2 * math.pi * ph)
    m = smoothstep(0.38, 0.62, st + fur * 0.08)
    yel = grad(normalize01(fbm(213, beta=2.0, fmin=3)), ['#e8a808', '#ffd21a', '#ffe060'])
    blk = grad(normalize01(fbm(214, beta=2.0, fmin=3)), ['#0c0a06', '#1e1a10', '#2c2614'])
    rgb = blk * (1 - m[..., None]) + yel * m[..., None]
    rgb *= (0.86 + 0.14 * np.clip(fur * 0.5 + 0.5, 0, 1))[..., None]
    _save_skin(path, rgb)


def skin_rainbow(path):
    u, v = _UV()
    n = fbm(221, beta=2.6, fmin=1) * 0.12
    h = (u * 1.0 + v * 2.0 + n * 0.6) % 1.0
    k = np.array([0.0, 2 / 3, 1 / 3], np.float32)
    rgb = 0.5 + 0.5 * np.cos(2 * math.pi * (h[..., None] - k))
    rgb = 0.18 + 0.78 * rgb
    sheen = 0.5 + 0.5 * np.cos(2 * math.pi * (v * 6 + u * 2 + n * 2))
    rgb = rgb * (0.82 + 0.18 * sheen[..., None]) + (smoothstep(0.85, 1.0, sheen) * 0.18)[..., None]
    _save_skin(path, rgb)


def skin_santa(path):
    u, v = _UV()
    weave = (np.sin(2 * math.pi * (u * 128 + v * 128)) * 0.5 + 0.5) * 0.06
    tw = band_noise(SN, SN, 231, 90, 220) * 0.03
    cloth = grad(normalize01(fbm(232, beta=2.2, fmin=2)), ['#123a8a', '#1c4fb0', '#2a62c8'])
    cloth = cloth * (0.92 + weave + tw)[..., None]
    # white fur trim bands with fluffy edges (one wide, one narrow)
    fl = fbm(233, beta=1.6, fmin=8) * 0.022
    d1 = np.abs(((v - 0.72 + fl) + 0.5) % 1.0 - 0.5)
    d2 = np.abs(((v - 0.22 + fl * 0.8) + 0.5) % 1.0 - 0.5)
    m = np.maximum(smoothstep(0.085, 0.07, d1), smoothstep(0.035, 0.024, d2))
    tufts = normalize01(band_noise(SN, SN, 234, 30, 90) + 0.6 * band_noise(SN, SN, 235, 90, 200))
    fur = grad(tufts, ['#c8d0dc', '#eef2f6', '#ffffff'])
    edge_shadow = smoothstep(0.0, 1.0, blur(m, 6.0)) - m
    rgb = cloth * (1 - np.clip(edge_shadow * 1.5, 0, 0.4))[..., None]
    rgb = rgb * (1 - m[..., None]) + fur * m[..., None]
    _save_skin(path, rgb)


def skin_acid(path):
    u, v = _UV()
    base = grad(normalize01(fbm(241, beta=2.2, fmin=2)), ['#040605', '#0c120c', '#141c12'])
    r = rng(242)
    drips = []
    for i in range(16):
        x = (i + r.uniform(0.1, 0.9)) * SN / 16
        y0 = r.uniform(0, SN)
        ln = r.uniform(80, 300)
        w = r.uniform(5, 13)
        drips.append((x, y0, ln, w))

    def dr(d, ox, oy, s):
        for x, y0, ln, w in drips:
            xs, ys = (x + ox) * s, (y0 + oy) * s
            d.rounded_rectangle([xs - w * s * 0.5, ys, xs + w * s * 0.5, ys + ln * s], radius=w * s * 0.5, fill=255)
            d.ellipse([xs - w * s * 0.85, ys + (ln - w * 1.4) * s, xs + w * s * 0.85, ys + (ln + w * 0.3) * s], fill=255)
            # splash pool at the drip origin
            d.ellipse([xs - w * 2.6 * s, ys - w * 1.2 * s, xs + w * 2.6 * s, ys + w * 1.0 * s], fill=255)
    m = wdraw(dr)
    blobs = smoothstep(0.62, 0.68, normalize01(fbm(243, beta=2.4, fmin=3)))
    m = np.maximum(m, blobs)
    pts, b = _points(244, 60)
    bub = wdraw(lambda d, ox, oy, s: [d.ellipse([(x + ox - 3 - 4 * k) * s, (y + oy - 3 - 4 * k) * s, (x + ox + 3 + 4 * k) * s,
                                                 (y + oy + 3 + 4 * k) * s], outline=255, width=int(1.5 * s)) for (x, y), k in zip(pts, b)])
    g = blur(m, 7.0)
    inner = grad(normalize01(fbm(245, beta=2.0, fmin=4)), ['#46d010', '#7aff20', '#c8ff60'])
    rgb = base + hx('#3aff20') * (g * 0.6)[..., None]
    rgb = rgb * (1 - m[..., None]) + inner * m[..., None]
    hl = np.clip(m - blur(m, 1.5) * 0.9, 0, 1)
    rgb += (hl * 0.35)[..., None]
    rgb = rgb * (1 - bub[..., None] * 0.8) + hx('#9aff40') * bub[..., None] * 0.8
    _save_skin(path, rgb)


def _lights(d, ox, oy, s, seed, phase, amp, cols, rows=2, n=10, wire=70):
    """Garland of small round lights on a sagging wire (periodic in x)."""
    r = rng(seed)
    for row in range(rows):
        y0 = phase + row * SN / rows
        pts = [((x + ox) * s, (y0 + amp * abs(math.sin(math.pi * x / (SN / 2))) + oy) * s) for x in np.linspace(0, SN, 65)]
        d.line(pts, fill=wire, width=int(2 * s))
        for i in range(n):
            x = (i + 0.5) * SN / n
            y = y0 + amp * abs(math.sin(math.pi * x / (SN / 2))) + 7
            c = cols[(i + row) % len(cols)]
            d.ellipse([(x + ox - 5) * s, (y + oy - 7) * s, (x + ox + 5) * s, (y + oy + 7) * s], fill=c)
    _ = r


def _festive(path, seed, variant):
    u, v = _UV()
    rgb = np.zeros((SN, SN, 3), np.float32)
    nz = normalize01(fbm(seed, beta=2.0, fmin=3))
    if variant == 'eagle':
        # red field with a gold diamond lattice, white dots in the cells
        red = grad(nz, ['#8a0a14', '#b8142a', '#d02a3a'])
        a = (u * 8 + v * 8) % 1.0
        b = (u * 8 - v * 8) % 1.0
        line = np.minimum(np.minimum(a, 1 - a), np.minimum(b, 1 - b))
        lat = smoothstep(0.045, 0.02, line)
        rgb = red * (1 - lat[..., None]) + grad(nz, ['#b07a18', '#f0c040', '#fff0a0']) * lat[..., None]
        cx = ((u * 8 + v * 8) // 1 + (u * 8 - v * 8) // 1)
        dots = wdraw(lambda d, ox, oy, s: [d.ellipse([((i + 0.5) * 64 + ox - 4) * s, ((j + 0.0) * 64 + oy - 4) * s,
                                                      ((i + 0.5) * 64 + ox + 4) * s, ((j + 0.0) * 64 + oy + 4) * s], fill=255)
                                           for i in range(8) for j in range(8)])
        rgb = rgb * (1 - dots[..., None]) + dots[..., None] * hx('#ffffff')
        _ = cx
    else:
        # knit-sweater bands: white / red rows, gold pin-stripes, zig-zag and snowflake-dot motifs
        stitch = (0.92 + 0.08 * np.cos(2 * math.pi * u * 128) * np.cos(2 * math.pi * v * 64))[..., None]
        band = (v * 4) % 1.0
        white = grad(nz, ['#e4e6ec', '#f4f4f8', '#ffffff'])
        red = grad(nz, ['#9a0c18', '#c4162a', '#d8303e'])
        zig = np.abs(((u * 16) % 1.0) - 0.5) * 0.16
        red_m = smoothstep(0.02, 0.0, np.abs(band - 0.5 - zig + 0.08) - 0.16)
        rgb = white * (1 - red_m[..., None]) + red * red_m[..., None]
        gold_m = smoothstep(0.012, 0.004, np.abs(band - 0.07)) + smoothstep(0.012, 0.004, np.abs(band - 0.93))
        rgb = rgb * (1 - gold_m[..., None]) + hx('#e8b838') * gold_m[..., None]
        fl = wdraw(lambda d, ox, oy, s: [_snowflake(d, ((i + 0.5) * 64 + ox) * s, ((j + 0.5) * 128 + 64 + oy - 6) * s, 9 * s,
                                                    int(2 * s)) for i in range(8) for j in range(4)])
        rgb = rgb * (1 - fl[..., None] * 0.9) + hx('#c4162a') * fl[..., None] * 0.9
        rgb = rgb * stitch
    cols = [1, 2, 3, 4]
    pal = {0: hx('#000000'), 1: hx('#ffe060'), 2: hx('#40ff80'), 3: hx('#40c0ff'), 4: hx('#ff60d0')}
    ss = 2
    n = SN * ss
    im = Image.new('L', (n, n), 0)
    d = ImageDraw.Draw(im)
    wire_im = Image.new('L', (n, n), 0)
    dw = ImageDraw.Draw(wire_im)
    for oy in (-SN, 0, SN):
        for ox in (-SN, 0, SN):
            _lights(dw, ox, oy, ss, seed + 1, 40 if variant == 'eagle' else 100, 26, [0], n=0, wire=255)
            _lights(d, ox, oy, ss, seed + 1, 40 if variant == 'eagle' else 100, 26, cols)
    idx = np.asarray(im.resize((SN, SN), Image.NEAREST))
    wire = _arr(wire_im.resize((SN, SN), Image.BOX))
    lm = _arr(Image.fromarray(((idx > 0) * 255).astype(np.uint8)).resize((SN * ss, SN * ss)).resize((SN, SN), Image.BOX))
    lc = np.zeros((SN, SN, 3), np.float32)
    for k, c in pal.items():
        lc[idx == k] = c
    lc = blur(lc, 0.8)
    rgb = rgb * (1 - wire[..., None] * 0.85) + hx('#1a3a12') * wire[..., None] * 0.85
    glow = blur(lc * lm[..., None], 4.0) * 1.6
    rgb = np.clip(rgb + glow * 0.7, 0, 1)
    lm = smoothstep(0.1, 0.6, blur(lm, 0.6))
    rgb = rgb * (1 - lm[..., None]) + np.clip(lc * 1.1 + 0.25, 0, 1) * lm[..., None]
    _save_skin(path, rgb)


def skin_pumpkin(path):
    u, v = _UV()
    w = fbm(251, beta=2.6, fmin=1) * 0.02
    ph = (u + w) * 8
    rib = 0.5 - 0.5 * np.cos(2 * math.pi * ph)          # 0 in the grooves, 1 on the rib crests
    groove = smoothstep(0.25, 0.0, rib)
    base = grad(normalize01(fbm(252, beta=2.0, fmin=2)), ['#c84a06', '#ee7210', '#ff9a2a'])
    rgb = base * (0.7 + 0.35 * rib ** 0.6)[..., None]
    rgb = rgb * (1 - groove[..., None] * 0.45) + hx('#7a3a06') * (groove * 0.3)[..., None]
    streak = band_noise(SN, SN, 253, 20, 120, stretch=(1.0, 0.15)) * 0.04
    speck = smoothstep(2.4, 3.2, band_noise(SN, SN, 254, 80, 200)) * 0.25
    rgb = rgb * (1 + streak - speck)[..., None]
    rgb += hx('#ffe0a0') * (smoothstep(0.85, 1.0, rib) * 0.12)[..., None]
    _save_skin(path, rgb)


def skin_robot(path):
    u, v = _UV()
    brushed = band_noise(SN, SN, 261, 60, 250, stretch=(0.06, 1.0)) * 0.05 + fbm(262, beta=2.0, fmin=3) * 0.03
    # 4 rows of panels, row widths alternate (brick offset), all on integer subdivisions -> tiles
    rows = 4
    rv = v * rows
    ri = np.floor(rv).astype(np.int32)
    off = (ri % 2) * 0.5 / 3
    cu = (u + off) * 3
    ci = np.floor(cu).astype(np.int32)
    fu, fv = cu % 1.0, rv % 1.0
    du = np.minimum(fu, 1 - fu) * SN / 3
    dv = np.minimum(fv, 1 - fv) * SN / rows
    dist = np.minimum(du, dv)
    tone = ((ci * 7 + ri * 3) % 5) / 5.0
    steel = grad(np.clip(0.35 + 0.3 * tone + brushed * 4, 0, 1), ['#4a5260', '#8a94a2', '#c4ccd6'])
    seam = smoothstep(2.6, 1.2, dist)
    bevel = smoothstep(9, 2.6, dist) * (1 - seam)
    up = (fv < 0.5) | (fu < 0.5)
    rgb = steel * (1 + np.where(up, 0.12, -0.12)[..., None] * bevel[..., None])
    cyan = hx('#20f0ff')
    rgb = rgb * (1 - seam[..., None]) + cyan * seam[..., None]
    rgb += cyan * (blur(seam, 3.0) * 0.35)[..., None]

    def rv_(d, ox, oy, s):
        for j in range(rows):
            for i in range(4):
                for fx, fy in ((0.07, 0.12), (0.93, 0.12), (0.07, 0.88), (0.93, 0.88)):
                    x = ((i + fx) / 3 - ((j % 2) * 0.5 / 3)) * SN + ox
                    y = (j + fy) / rows * SN + oy
                    d.ellipse([(x - 4.5) * s, (y - 4.5) * s, (x + 4.5) * s, (y + 4.5) * s], fill=255)
    rm = wdraw(rv_, ss=3)
    ri_hl = wdraw(lambda d, ox, oy, s: rv_(d, ox - 1.4, oy - 1.4, s), ss=3) * 0 + rm
    rivet = grad(np.clip(0.5 + 0.0 * rm, 0, 1), ['#3a404a', '#a8b2be', '#ffffff'])
    shade = np.clip(rm - np.roll(np.roll(rm, 2, 0), 2, 1), -1, 1)
    rgb = rgb * (1 - rm[..., None]) + (rivet + (shade * 0.3)[..., None]) * rm[..., None]
    rgb = rgb * (1 - (np.clip(np.roll(np.roll(rm, 2, 0), 2, 1) - rm, 0, 1) * 0.5)[..., None])
    _ = ri_hl
    _save_skin(path, rgb)


def skin_ghost(path):
    u, v = _UV()
    wx = fbm(271, beta=2.6, fmin=1) * 0.06
    wy = fbm(272, beta=2.6, fmin=1) * 0.06
    # wisps: noise stretched along v (flowing down the body), domain-warped
    n = spectral_noise(SN, SN, 273, beta=2.2, fmin=2, stretch=(1.0, 0.25))
    Y, X = np.mgrid[0:SN, 0:SN]
    xi = ((X + wx * SN).astype(np.int32)) % SN
    yi = ((Y + wy * SN).astype(np.int32)) % SN
    n = normalize01(n[yi, xi])
    mist = normalize01(fbm(274, beta=1.8, fmin=2))
    s2 = spectral_noise(SN, SN, 275, beta=2.0, fmin=3, stretch=(1.0, 0.2))[yi, xi]
    streams = smoothstep(0.55, 0.95, 1 - np.abs(s2) / 1.6)        # thin flowing wisp lines
    t = np.clip(n * 0.6 + mist * 0.2 + streams * 0.35, 0, 1)
    rgb = grad(t, ['#8a9cbc', '#b8c8e2', '#e6eefc', '#ffffff'])
    rgb += hx('#80b0ff') * (smoothstep(0.7, 0.95, mist) * 0.12)[..., None]
    alpha = 0.6 + 0.35 * smoothstep(0.2, 0.9, t)
    _save_skin(path, rgb, alpha)


def _zombie(path, seed, base_cols, patch_cols, thread):
    u, v = _UV()
    rgb = grad(normalize01(fbm(seed, beta=2.2, fmin=2)), base_cols)
    mottle = normalize01(fbm(seed + 1, beta=1.6, fmin=6))
    rgb *= (0.85 + 0.25 * mottle)[..., None]
    rgb = rgb * (1 - (smoothstep(0.7, 0.9, normalize01(fbm(seed + 2, beta=2.4, fmin=3))) * 0.35)[..., None]) \
        + hx('#3a4a1a') * (smoothstep(0.7, 0.9, normalize01(fbm(seed + 2, beta=2.4, fmin=3))) * 0.35)[..., None]
    r = rng(seed + 3)
    patches = []
    for i in range(6):
        cx, cy = r.uniform(0, SN), r.uniform(0, SN)
        w, h = r.uniform(110, 180), r.uniform(90, 160)
        pts = []
        for k in range(14):
            a = 2 * math.pi * k / 14 + r.uniform(-0.15, 0.15)
            q = abs(math.cos(a)) ** 3 + abs(math.sin(a)) ** 3      # boxy patch outline
            rr = (1.0 / q ** (1 / 3)) * r.uniform(0.86, 1.05)
            pts.append((cx + math.cos(a) * w * 0.5 * rr, cy + math.sin(a) * h * 0.5 * rr))
        patches.append((pts, i % len(patch_cols)))
    for pi, (pts, ci) in enumerate(patches):
        m = wdraw(lambda d, ox, oy, s: d.polygon([((x + ox) * s, (y + oy) * s) for x, y in pts], fill=255))
        rag = band_noise(SN, SN, seed + 10 + pi, 20, 70) * 0.22
        m = smoothstep(0.35, 0.65, np.clip(blur(m, 1.5) + rag * (1 - m) * (m > 0.02), 0, 1))
        pc = grad(normalize01(band_noise(SN, SN, seed + 20 + pi, 6, 40)), patch_cols[ci])
        weave = (0.9 + 0.1 * np.cos(2 * math.pi * (u * 96 + v * 96)) * np.cos(2 * math.pi * (u * 96 - v * 96)))[..., None]
        sh = np.clip(blur(m, 3.0) - m, 0, 1)
        rgb = rgb * (1 - sh[..., None] * 0.8)
        rgb = rgb * (1 - m[..., None]) + pc * weave * m[..., None]
        # stitches across the patch border
        st = []
        n = len(pts)
        for k in range(n):
            x0, y0 = pts[k]
            x1, y1 = pts[(k + 1) % n]
            L = math.hypot(x1 - x0, y1 - y0)
            nx, ny = -(y1 - y0) / L, (x1 - x0) / L
            for t in np.arange(0.2, 1.0, 11.0 / L):
                px, py = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
                st.append((px - nx * 5, py - ny * 5, px + nx * 5, py + ny * 5))
        sm = wdraw(lambda d, ox, oy, s: [d.line([((a + ox) * s, (b + oy) * s), ((c + ox) * s, (e + oy) * s)], fill=255,
                                                width=int(2.2 * s)) for a, b, c, e in st])
        rgb = rgb * (1 - np.clip(blur(sm, 1.2) * 0.6, 0, 0.6)[..., None])
        rgb = rgb * (1 - sm[..., None]) + hx(thread) * sm[..., None]
    _save_skin(path, rgb)


# =========================================================================== registry
CASE_IDS = list(CASES)
SKINS = {
    'skin_hummingbird_galaxy': skin_galaxy,
    'skin_hummingbird_bee': skin_bee,
    'skin_hummingbird_rainbow': skin_rainbow,
    'skin_hummingbird_santa': skin_santa,
    'skin_eagle_acid': skin_acid,
    'skin_eagle_newyear': lambda p: _festive(p, 281, 'eagle'),
    'skin_penguin_newyear': lambda p: _festive(p, 291, 'penguin'),
    'skin_eagle_pumpkin': skin_pumpkin,
    'skin_woodpecker_robot': skin_robot,
    'skin_pigeon_ghost': skin_ghost,
    'skin_raven_zombie': lambda p: _zombie(p, 301, ['#3a4038', '#545c4e', '#6a7060'],
                                           [['#2e2a3a', '#40384e', '#524862'], ['#4a5232', '#5e6a3a', '#748044'],
                                            ['#3a3a3a', '#4e4e4c', '#62625e']], '#14100c'),
    'skin_crow_zombie': lambda p: _zombie(p, 311, ['#4a5a38', '#647a46', '#7a8e58'],
                                          [['#5a4a32', '#6e5a3c', '#84704a'], ['#3e4a40', '#52604e', '#66765e'],
                                           ['#6a6a4a', '#80805a', '#96966a']], '#1c140a'),
}


def _cases(out):
    for cid in CASE_IDS:
        case_art(f'{out}/ui/cases/{cid}.png', cid)


def _cases_ui(out):
    d = f'{out}/ui/cases'
    ui_rays(f'{d}/rays.png')
    ui_reel_frame(f'{d}/reel_frame.png')
    ui_glow(f'{d}/rarity_glow.png')
    reward_diamonds(f'{d}/reward_diamonds.png')
    reward_skin(f'{d}/reward_skin.png')
    reward_bird(f'{d}/reward_bird.png')


def _skins(out):
    for sid, fn in SKINS.items():
        fn(f'{out}/birds/skins/{sid}.png')


def _abilities(out):
    _framed_icon(f'{out}/ui/abilities/vampire_drain.png', ab_vampire_drain, glow='#ff3a4e')
    _framed_icon(f'{out}/ui/abilities/fire_nova.png', ab_fire_nova, glow='#ff8a20')


TEXTURES = {
    'ui/cases/art': _cases,
    'ui/cases/ui': _cases_ui,
    'birds/skins': _skins,
    'ui/cases/abilities': _abilities,
}
