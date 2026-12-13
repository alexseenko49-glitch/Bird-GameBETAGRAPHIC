"""Phase 2 (BETA FULL) materials: moss, leaf litter, fresh snow, frozen dirt, fern / snowy needles / ivy
cards, frost / moss / ancient bark, hi-res contour feathers."""
import math

import numpy as np

from .core import (hexcol, srgb_to_linear, lerp, smoothstep, ramp, normalize01, rng, spectral_noise,
                   band_noise, ridged, blur, worley, cell_random, warp, height_to_normal, ambient_occlusion,
                   poisson_points, save_srgb, save_gray, save_normal)
from .canvas import WrapCanvas, bezier
from .terrain import _c255, _sample
from .nature import bark_maps, _needle_sprig, _finish_card, _seg_quad
from .birds import _scale_rows

SIZE = 1024


# =========================================================================== TERRAIN
def moss(out, S=SIZE):
    """Cushion moss carpet: domed tufts with star-shaped strands, dead brown patches, dark gaps."""
    seed = 8001
    w1 = worley(S, S, 110, 110, seed + 1, 1.0)
    w2 = worley(S, S, 230, 230, seed + 2, 1.0)
    cell = S / 110
    tuft = np.clip(1 - (w1['f1'] / (cell * 0.75)) ** 2, 0, 1)
    tuft2 = np.clip(1 - (w2['f1'] / (S / 230 * 0.8)) ** 2, 0, 1)
    strands = band_noise(S, S, seed + 3, 150, 380)
    strands = 0.5 + 0.5 * np.tanh(strands * 1.5)
    patch = spectral_noise(S, S, seed + 4, beta=3.0, fmin=3, low_gain=0.6)
    dead = smoothstep(1.0, 1.7, spectral_noise(S, S, seed + 5, beta=2.8, fmin=4))
    height = 0.45 * tuft ** 0.6 * (0.7 + 0.3 * cell_random(w1['id'], seed + 6)) + 0.25 * tuft2 ** 0.7 \
        + 0.18 * strands + 0.10 * patch
    height = blur(height, 0.6)
    hn = normalize01(height)
    tone = normalize01(0.5 * cell_random(w1['id'], seed + 7) + 0.5 * normalize01(patch))
    col = ramp(tone, [(0.0, hexcol('#2e4718')), (0.45, hexcol('#4c6a20')), (0.8, hexcol('#6f8a2a')),
                      (1.0, hexcol('#8f9c3a'))])
    tips = smoothstep(0.55, 0.95, hn) * strands
    col = lerp(col, hexcol('#a3ad4c'), tips * 0.45)
    col = lerp(col, lerp(hexcol('#6b5a32'), hexcol('#8a7646'), strands), dead * 0.8)
    ao = ambient_occlusion(height, 3.0, 3.0) * ambient_occlusion(height, 10.0, 1.2)
    col = col * (0.35 + 0.65 * ao)[..., None]
    col = lerp(hexcol('#141b0c'), col, smoothstep(0.05, 0.35, hn))
    save_srgb(f'{out}/terrain/moss_albedo.png', col)
    save_normal(f'{out}/terrain/moss_normal.png', height_to_normal(height, 9.0))


def leaf_litter(out, S=SIZE):
    """Autumn broadleaf litter (oak/beech/maple-like), fully covering, curled and veined."""
    r = rng(8101)
    base = ramp(normalize01(spectral_noise(S, S, 8102, beta=2.0, fmin=20)),
                [(0.0, hexcol('#1a120b')), (1.0, hexcol('#3a2716'))])
    cv = WrapCanvas(S, S, ss=2, layers={'rgb': ('RGB', (0, 0, 0)), 'h': ('L', 0), 'm': ('L', 0)})
    pal = [hexcol('#7a4a22'), hexcol('#8f5a26'), hexcol('#a2702e'), hexcol('#6a3a1c'), hexcol('#5a4428'),
           hexcol('#9a3e1e'), hexcol('#b0843a'), hexcol('#4e3520')]
    n = 2600
    for i in range(n):
        x, y = r.random() * S, r.random() * S
        a = r.random() * 2 * math.pi
        L = 16 + r.gamma(3.0, 6.0)
        kind = r.integers(3)
        c = pal[r.integers(len(pal))] * (0.6 + 0.5 * r.random())
        age = i / n                                # later leaves lie on top, fresher
        c = c * (0.7 + 0.45 * age)
        pts = []
        lobes = (5, 0, 3)[kind]
        wid = (0.42, 0.34, 0.6)[kind]
        for k in range(26):
            t = k / 25
            env = math.sin(math.pi * t) ** (0.7 if kind != 2 else 0.5)
            lob = 1.0 if lobes == 0 else 0.72 + 0.28 * abs(math.sin(math.pi * lobes * t))
            pts.append((t * L - L / 2, env * lob * L * wid * 0.5))
        outline = pts + [(px, -py * (0.9 + 0.15 * r.random())) for px, py in pts[::-1]]
        ca, sa = math.cos(a), math.sin(a)
        curl = r.random() < 0.35
        hv0 = int(70 + 150 * age)
        # two halves with different shade (leaf folded / curled along the midrib)
        half1 = [(x + px * ca - py * sa, y + px * sa + py * ca) for px, py in pts] + [(x + L / 2 * ca, y + L / 2 * sa)]
        half2 = [(x + px * ca + py * sa, y + px * sa - py * ca) for px, py in pts]
        sh = 0.78 if curl else 0.9
        cv.polygon(half1, {'rgb': _c255(c), 'h': min(255, hv0 + (25 if curl else 8)), 'm': 255})
        cv.polygon(half2, {'rgb': _c255(c * sh), 'h': hv0, 'm': 255})
        vein = _c255(np.minimum(c * 1.35, 1))
        cv.polyline([(x - L / 2 * ca, y - L / 2 * sa), (x + L / 2 * ca, y + L / 2 * sa)], 0.8, {'rgb': vein})
        for k in range(1, 5):
            t = -0.35 + 0.17 * k
            for sg in (-1, 1):
                p0 = (x + t * L * ca, y + t * L * sa)
                q = (t + 0.12) * L
                off = sg * L * wid * 0.32
                cv.polyline([p0, (x + q * ca - off * sa, y + q * sa + off * ca)], 0.45, {'rgb': vein})
        # petiole
        cv.polyline([(x - L / 2 * ca, y - L / 2 * sa), (x - (L / 2 + 5) * ca, y - (L / 2 + 5) * sa)], 0.9,
                    {'rgb': _c255(c * 0.6), 'h': hv0, 'm': 255})
    rgb = srgb_to_linear(cv.get('rgb'))
    m = cv.get('m')
    col = lerp(base, rgb / np.maximum(m[..., None], 1e-3), m)
    col = np.where(m[..., None] > 1e-3, col, base)
    height = blur(np.maximum(cv.get('h'), 0.05), 0.7)
    ao = ambient_occlusion(height, 4.0, 2.5) * ambient_occlusion(height, 14.0, 1.0)
    col = col * (0.45 + 0.55 * ao)[..., None]
    col = col * (1 + 0.08 * spectral_noise(S, S, 8103, beta=2.8, fmin=3, low_gain=0.5))[..., None]
    save_srgb(f'{out}/terrain/leaf_litter_albedo.png', col)
    save_normal(f'{out}/terrain/leaf_litter_normal.png', height_to_normal(height, 5.0))


def snow_fresh(out, S=SIZE):
    """Fresh powder: very bright, soft lumps, fine crystalline grain, glints."""
    r = rng(8201)
    lumps = spectral_noise(S, S, 8202, beta=3.8, fmin=2, low_gain=0.6)
    soft = spectral_noise(S, S, 8203, beta=3.2, fmin=10, fmax=80)
    grain = blur(spectral_noise(S, S, 8204, beta=0.6, fmin=100), 0.6)
    height = 0.55 * lumps + 0.12 * soft + 0.006 * grain
    height = blur(height, 1.0)
    hn = normalize01(height)
    cav = blur(height, 10) - blur(height, 2)
    col = lerp(hexcol('#edf1f5'), hexcol('#f7f8f9'), smoothstep(0.2, 0.85, hn))
    col = lerp(col, hexcol('#dbe5ef'), np.clip(cav * 8, 0, 0.35))
    col = col * (1 + 0.01 * grain)[..., None]
    sp = (r.random((S, S)) > 0.9975).astype(np.float32)
    sp = np.clip(np.maximum(sp, blur(sp, 0.6) * 2), 0, 1)
    col = np.minimum(col + 0.04 * sp[..., None], srgb_to_linear(np.float32(0.965)))
    save_srgb(f'{out}/terrain/snow_fresh_albedo.png', col)
    save_normal(f'{out}/terrain/snow_fresh_normal.png', height_to_normal(height, 5.0))


def frozen_dirt(out, S=SIZE):
    """Frozen forest soil: hard clods, hoarfrost in hollows and on edges, glossy ice films, stones."""
    seed = 8301
    fine = spectral_noise(S, S, seed + 1, beta=1.6, fmin=30)
    cl = worley(S, S, 48, 48, seed + 2, 1.0)
    clod = np.clip(1 - (cl['f1'] / (S / 48 * 0.8)) ** 2, 0, 1) ** 0.6 * (0.5 + 0.5 * cell_random(cl['id'], seed + 3))
    cr = worley(S, S, 220, 220, seed + 4, 1.0)
    crumb = 1 - np.clip(cr['f1'] / 2.6, 0, 1)
    st = worley(S, S, 26, 26, seed + 5, 1.0)
    stone_r = 3 + 7 * cell_random(st['id'], seed + 6)
    stone = (cell_random(st['id'], seed + 7) < 0.35) * np.clip(1 - (st['f1'] / stone_r) ** 2, 0, 1)
    height = 0.35 * clod + 0.08 * crumb + 0.06 * fine + 0.35 * np.sqrt(stone) \
        + 0.10 * spectral_noise(S, S, seed + 8, beta=3.0, fmin=3)
    height = blur(height, 0.6)
    hn = normalize01(height)
    soil = ramp(normalize01(0.6 * fine + 0.8 * cell_random(cr['id'], seed + 9)),
                [(0.0, hexcol('#241b14')), (0.5, hexcol('#3b2f25')), (1.0, hexcol('#584a3d'))])
    soil = lerp(soil, hexcol('#4a4440'), 0.25)            # frozen soil is greyer
    stc = lerp(hexcol('#5c5a56'), hexcol('#7d7870'), cell_random(st['id'], seed + 10))
    col = lerp(soil, stc * (0.7 + 0.4 * stone)[..., None], smoothstep(0.02, 0.15, stone))
    ao = ambient_occlusion(height, 4.0, 2.5)
    col = col * (0.5 + 0.5 * ao)[..., None]
    # hoarfrost: fine white crystals, denser in hollows and on clod rims, patchy overall
    cav = np.clip((blur(height, 6) - height) * 6, 0, 1)
    patch = smoothstep(-0.6, 1.0, spectral_noise(S, S, seed + 11, beta=2.8, fmin=3, low_gain=0.6))
    crystals = smoothstep(0.3, 1.6, band_noise(S, S, seed + 12, 180, 420))
    patch = smoothstep(0.3, 1.0, patch)
    frost = np.clip((0.25 + 0.75 * cav) * patch * crystals + 0.15 * crystals * patch, 0, 1)
    col = lerp(col, hexcol('#e3ebf1'), frost * 0.75)
    # thin ice films in the lowest spots (darker, bluish, glossy in-engine)
    ice = smoothstep(0.32, 0.18, hn) * smoothstep(0.2, 1.0, spectral_noise(S, S, seed + 13, beta=3.0, fmin=4))
    col = lerp(col, hexcol('#5d6e7c'), ice * 0.6)
    height = height + 0.05 * frost * crystals
    save_srgb(f'{out}/terrain/frozen_dirt_albedo.png', col)
    save_normal(f'{out}/terrain/frozen_dirt_normal.png', height_to_normal(height, 7.0))


# =========================================================================== CARDS
def _fern_frond(cv, r, ox, oy, cw, ch, palette, curve):
    m = 6
    bx, by = ox + cw * 0.5 + r.normal(0, 4), oy + ch - m
    tx = ox + cw * 0.5 + curve * cw * 0.28
    ty = oy + m + 6
    mid = ((bx + tx) / 2 - curve * cw * 0.12, (by + ty) / 2)
    axis = bezier((bx, by), mid, (tx, ty), 40)
    stem_c = hexcol('#3e4a1c')
    cv.polyline(axis, 2.2, {'rgb': _c255(stem_c), 'a': 255})
    n = len(axis)
    npin = 15
    for k in range(npin):
        t = 0.12 + 0.86 * k / (npin - 1)
        i = min(int(t * (n - 1)), n - 2)
        px, py = axis[i]
        dx, dy = axis[i + 1][0] - px, axis[i + 1][1] - py
        l = math.hypot(dx, dy) or 1
        dx, dy = dx / l, dy / l
        Lp = cw * 0.36 * (1 - t) ** 0.7 * smoothstep(0.0, 0.25, t) + 3
        for sg in (-1, 1):
            # pinna leaves the rachis at ~70 deg and sweeps toward the tip
            ang = math.atan2(dy, dx) + sg * (1.35 - 0.35 * t)
            ex, ey = px + math.cos(ang) * Lp, py + math.sin(ang) * Lp
            ex = min(max(ex, ox + m), ox + cw - m)
            ey = min(max(ey, oy + m), oy + ch - m)
            c = palette[r.integers(len(palette))] * (0.85 + 0.3 * r.random()) * (0.8 + 0.3 * t)
            pts = bezier((px, py), ((px + ex) / 2 + dx * Lp * 0.25, (py + ey) / 2 + dy * Lp * 0.25), (ex, ey), 10)
            # pinnules: small rounded lobes along the pinna, shrinking to the tip
            npn = 7
            for j in range(npn):
                s = (j + 0.5) / npn
                q = pts[min(int(s * 10), 10)]
                w = Lp * 0.11 * (1 - 0.7 * s) + 0.8
                for sg2 in (-1, 1):
                    a2 = ang + sg2 * 1.05
                    cx2, cy2 = q[0] + math.cos(a2) * w * 0.9, q[1] + math.sin(a2) * w * 0.9
                    shade = 1.08 if sg2 * sg > 0 else 0.86
                    cv.ellipse(cx2, cy2, w * 1.0, w * 0.5, {'rgb': _c255(c * shade), 'a': 255}, angle=a2, n=10)
            cv.polyline(pts, max(0.8, Lp * 0.035), {'rgb': _c255(c * 0.75), 'a': 255})


def fern(out, S=512):
    """2x2 atlas of fern fronds (stipe at the bottom centre of each cell)."""
    r = rng(8401)
    cv = WrapCanvas(S, S, ss=4, layers={'rgb': ('RGB', (0, 0, 0)), 'a': ('L', 0)}, wrap=False)
    greens = [hexcol('#3d6a22'), hexcol('#4a7a28'), hexcol('#365e1e'), hexcol('#55852e')]
    yel = [hexcol('#6a8a2a'), hexcol('#7d8f30'), hexcol('#5a7a26')]
    cs = S // 2
    for idx, (curve, pal) in enumerate([(0.25, greens), (-0.3, greens), (0.05, greens), (0.4, yel)]):
        _fern_frond(cv, r, (idx % 2) * cs, (idx // 2) * cs, cs, cs, pal, curve)
    _finish_card(f'{out}/nature/fern_albedo.png', cv, cells=2)


def snowy_needles(out, S=512):
    """2x2 atlas: same layout as pine_needles, with snow loads on the upper side of the twigs and frost."""
    r = rng(5201)                               # same sprig shapes as pine_needles
    cv = WrapCanvas(S, S, ss=4, layers={'rgb': ('RGB', (0, 0, 0)), 'a': ('L', 0)}, wrap=False)
    greens = [hexcol('#22381f'), hexcol('#2c4526'), hexcol('#27402a'), hexcol('#34502f'), hexcol('#1e331d')]
    cs = S // 2
    rs = rng(8501)
    for idx, style in enumerate([0, 1, 2, 3]):
        ox, oy = (idx % 2) * cs, (idx // 2) * cs
        twigs = _needle_sprig(cv, r, ox, oy, cs, cs, style, greens=greens)
        for pts, w0, _ in twigs:
            for k in range(len(pts) - 1):
                x0, y0 = pts[k]
                x1, y1 = pts[k + 1]
                if abs(x1 - x0) < 1e-3 and abs(y1 - y0) < 1e-3:
                    continue
                for j in range(2):
                    if rs.random() < 0.45:
                        continue
                    t = rs.random()
                    x = x0 + (x1 - x0) * t
                    y = y0 + (y1 - y0) * t
                    rad = (2.5 + 4.0 * rs.random()) * (cs / 256)
                    yy = y - rad * 0.55
                    if not (ox + 4 + rad < x < ox + cs - 4 - rad and oy + 4 + rad < yy < oy + cs - 4):
                        continue
                    # snow clump: shaded white blob, bright top, blue-grey underside
                    ang_s = math.atan2(y1 - y0, x1 - x0)
                    ang_s = ang_s if abs(ang_s) < math.pi / 2 else ang_s - math.pi
                    cv.ellipse(x, yy, rad * 1.6, rad * 0.7, {'rgb': _c255(hexcol('#aebfd0')), 'a': 255}, angle=ang_s * 0.7)
                    cv.ellipse(x - rad * 0.15, yy - rad * 0.2, rad * 1.35, rad * 0.5, {'rgb': _c255(hexcol('#e9eff5')), 'a': 255}, angle=ang_s * 0.7)
                    cv.ellipse(x - rad * 0.3, yy - rad * 0.38, rad * 0.55, rad * 0.28, {'rgb': _c255(hexcol('#fbfcfd')), 'a': 255})
        # frost dusting on needle tips
        for _ in range(900):
            x, y = ox + 6 + rs.random() * (cs - 12), oy + 6 + rs.random() * (cs - 12)
            cv.ellipse(x, y, 0.7, 0.7, {'rgb': _c255(hexcol('#dfe8f0'))})
    _finish_card(f'{out}/nature/snowy_needles_albedo.png', cv, cells=2)


def _ivy_leaf(cv, x, y, ang, size, col):
    """3-5 lobed ivy leaf, petiole attached at (x, y), pointing along ang."""
    pts = []
    for i in range(72):
        t = -math.pi + 2 * math.pi * i / 72          # 0 = leaf tip, +-pi = petiole notch
        g = lambda c, w: math.exp(-((t - c) / w) ** 2)
        rr = 0.58 + 0.5 * g(0, 0.45) + 0.3 * (g(1.25, 0.45) + g(-1.25, 0.45)) + 0.15 * (g(2.3, 0.4) + g(-2.3, 0.4))
        rr *= 1 - 0.55 * math.exp(-((abs(t) - math.pi) / 0.28) ** 2)
        pts.append((rr * size * math.cos(t), rr * size * math.sin(t)))
    ca, sa = math.cos(ang), math.sin(ang)
    cx, cy = x + ca * size * 0.45, y + sa * size * 0.45
    poly = [(cx + px * ca - py * sa, cy + px * sa + py * ca) for px, py in pts]
    cv.polygon(poly, {'rgb': _c255(col), 'a': 255})
    half = [(cx, cy)] + poly[:37]
    cv.polygon(half, {'rgb': _c255(col * 0.82), 'a': 255})
    vc = _c255(np.minimum(col * 1.9 + 0.02, 1))
    for k, ln in ((0, 0.95), (1.25, 0.72), (-1.25, 0.72), (2.3, 0.45), (-2.3, 0.45)):
        a2 = ang + k
        cv.polyline([(cx, cy), (cx + math.cos(a2) * size * ln, cy + math.sin(a2) * size * ln)], 0.7, {'rgb': vc})
    cv.polyline([(x, y), (cx - ca * size * 0.15, cy - sa * size * 0.15)], 1.2, {'rgb': _c255(hexcol('#5a4a2a')), 'a': 255})


def ivy(out, W=512, H=512):
    """Climbing ivy card: vines run bottom->top and TILE VERTICALLY (stack cards up a trunk);
    x is kept inside the card (transparent left/right margins)."""
    r = rng(8601)
    cv = WrapCanvas(W, H, ss=4, layers={'rgb': ('RGB', (0, 0, 0)), 'a': ('L', 0)}, wrap=True)
    pal = [hexcol('#1f3d18'), hexcol('#264a1c'), hexcol('#2e5520'), hexcol('#1a3414'), hexcol('#3a5e26')]
    for v in range(3):
        x0 = W * (0.25 + 0.25 * v) + r.normal(0, 10)
        amp = 30 + 20 * r.random()
        ph = r.random() * 6.28
        pts = [(x0 + amp * math.sin(2 * math.pi * (2 if v != 1 else 1) * k / 60 + ph), H * k / 60) for k in range(61)]
        cv.polyline(pts, 2.6, {'rgb': _c255(hexcol('#4a3a26')), 'a': 255})
        for k in range(2, 60, 3):
            x, y = pts[k]
            sg = 1 if (k // 3) % 2 else -1
            ang = -math.pi / 2 + sg * (0.9 + 0.5 * r.random())
            size = 21 + 10 * r.random()
            ex = x + math.cos(ang) * size * 2
            if not (30 < ex < W - 30):
                ang = -math.pi / 2 - sg * 0.6
            col = pal[r.integers(len(pal))] * (0.85 + 0.35 * r.random())
            _ivy_leaf(cv, x, y, ang, size, col)
    _finish_card(f'{out}/nature/ivy_albedo.png', cv)


# =========================================================================== BARK VARIANTS
def frost_bark(out, W=512, H=1024):
    """Bark (same geometry as bark_albedo -> reuse bark_normal) with hoarfrost on ridges and snow in breaks."""
    col, height, hn, plate = bark_maps(W, H)
    crystals = smoothstep(0.2, 1.4, band_noise(H, W, 8701, 120, 300))
    side = smoothstep(-0.8, 1.0, spectral_noise(H, W, 8702, beta=3.0, fmin=2, stretch=(2.0, 1.0)))
    frost = np.clip(smoothstep(0.45, 0.9, hn) * (0.5 + 0.7 * crystals) * (0.4 + 0.6 * side), 0, 1)
    col = lerp(col, hexcol('#d8e3eb'), frost * 0.6)
    # snow packed into furrows on one side
    furrow = 1 - smoothstep(0.1, 0.5, plate)
    snow = furrow * smoothstep(0.3, 1.2, spectral_noise(H, W, 8703, beta=2.6, fmin=4, stretch=(1.0, 2.0))) * side
    col = lerp(col, hexcol('#e6edf2'), smoothstep(0.2, 1.0, blur(np.clip(snow, 0, 1), 1.5)) * 0.7)
    col = col * np.array([0.97, 0.99, 1.03], np.float32)
    save_srgb(f'{out}/nature/frost_bark_albedo.png', np.clip(col, 0, 1))


def moss_bark(out, W=512, H=1024):
    """Bark (reuse bark_normal) overgrown with moss: furrows first, patches on ridges, denser toward the bottom."""
    col, height, hn, plate = bark_maps(W, H)
    Y = np.arange(H, dtype=np.float32)[:, None] / H
    patches = spectral_noise(H, W, 8801, beta=2.6, fmin=3, stretch=(1.0, 1.5))
    fine = band_noise(H, W, 8802, 90, 260)
    furrow = 1 - smoothstep(0.15, 0.65, plate)
    mm = np.clip(smoothstep(0.0, 1.2, patches) * (0.5 + 0.8 * furrow) + 0.35 * furrow * smoothstep(-0.5, 0.5, patches), 0, 1)
    mm = mm * smoothstep(-0.4, 0.4, fine * 0.5 + mm * 1.2 - 0.3)
    mcol = lerp(hexcol('#3a5418'), hexcol('#6f8a26'), normalize01(fine + 0.5 * hn))
    mcol = lerp(mcol, hexcol('#9aa53c'), smoothstep(0.6, 1.0, hn) * 0.35)
    col = lerp(col, mcol, np.clip(mm, 0, 1) * 0.92)
    save_srgb(f'{out}/nature/moss_bark_albedo.png', col)


def ancient_bark(out, W=512, H=1024):
    """Huge old tree: wide deep furrows, gnarled ridges, burls, grey weathering, moss and lichen."""
    col, height, hn, plate = bark_maps(W, H, seed=8901, f0=6, f1=12, sy=6.0, wamp=20.0)
    # burls: a few big swellings
    bw = worley(H, W, 3, 4, 8902, 0.9)
    burl = np.clip(1 - (bw['f1'] / 70.0) ** 2, 0, 1) ** 1.5 * (cell_random(bw['id'], 8903) < 0.5)
    rings = 0.5 + 0.5 * np.sin(bw['f1'] * 0.45)
    height = height + 0.35 * burl + 0.04 * burl * rings
    hn = normalize01(height)
    col = lerp(col, col * 0.75 + hexcol('#5a5048') * 0.25, burl * (0.6 + 0.4 * rings))
    grey = smoothstep(0.55, 0.9, hn)
    col = lerp(col, hexcol('#6d6862') * (0.8 + 0.3 * normalize01(spectral_noise(H, W, 8904, beta=1.8, fmin=20, stretch=(1, 5))))[..., None],
               grey * 0.45)
    furrow = 1 - smoothstep(0.1, 0.5, plate)
    mm = furrow * smoothstep(0.0, 1.2, spectral_noise(H, W, 8905, beta=2.6, fmin=3))
    col = lerp(col, lerp(hexcol('#2f4515'), hexcol('#5a7222'), normalize01(band_noise(H, W, 8906, 80, 200))), mm * 0.8)
    lich = smoothstep(0.9, 1.8, spectral_noise(H, W, 8907, beta=2.4, fmin=6)) * grey
    col = lerp(col, hexcol('#a4a88e'), lich * 0.6)
    ao = ambient_occlusion(height, 10.0, 1.5)
    col = col * (0.6 + 0.4 * ao)[..., None]
    save_srgb(f'{out}/nature/ancient_bark_albedo.png', col)
    save_normal(f'{out}/nature/ancient_bark_normal.png', height_to_normal(height, 14.0))


# =========================================================================== HI-RES FEATHERS
def feather_detail_hi(out, S=2048):
    """2048^2 version of birds/feather_detail with the SAME layout (16 cols x 22 rows, tips toward +v),
    so it is a drop-in replacement; adds individual barbs, vane splits and a downy base."""
    seed = 6001
    cols, rows = 16, 22
    t, dx, fid = _scale_rows(S, S, cols, rows, seed, a_fac=0.8, b_fac=0.9, jitter=2.6 * S / 512)
    rnd = rng(seed + 1).random(cols * rows).astype(np.float32)
    rnd2 = rng(seed + 2).random(cols * rows).astype(np.float32)
    tn = np.clip(t, 0, 1.6)
    rowH = S / rows
    colW = S / cols
    # individual barbs: chevron lines leaving the rachis toward the tip, ~1.6 px period at 2048
    bp = tn * rowH * 0.62 + np.abs(dx) * colW * 0.66 * 0.62
    barb = 0.5 + 0.5 * np.cos(bp * 2 * math.pi / 3.2)
    barb = barb ** 2
    # vane splits: a few barbs separate (gaps) per feather
    split_phase = (bp / 3.2 + rnd[fid] * 50)
    split = smoothstep(0.93, 0.99, np.sin(split_phase * 2 * math.pi / 9.0 + rnd2[fid] * 6)) * (np.abs(dx) > 0.2) \
        * smoothstep(0.05, 0.4, tn)
    rachis = 0.5 * np.exp(-(dx / 0.014) ** 2) * smoothstep(0.1, 0.6, tn)
    down = smoothstep(0.75, 1.2, tn) * (0.5 + 0.5 * band_noise(S, S, seed + 3, 300, 700))
    shade = 1.0 - 0.22 * smoothstep(0.25, 1.15, tn)
    rim = smoothstep(0.0, 0.05, tn)
    v = shade * (0.93 + 0.07 * rim) - 0.045 * barb - 0.06 * split + 0.035 * rachis - 0.03 * down
    v += 0.03 * (rnd[fid] - 0.5)
    v = blur(v, 0.6)
    v = 0.70 + 0.30 * normalize01(v, 0.2, 99.8)
    h = smoothstep(0.0, 0.22, tn) * (1.0 - 0.55 * smoothstep(0.2, 1.2, tn)) + 0.012 * barb - 0.02 * split + 0.02 * rachis
    h = blur(h, 1.0)
    save_gray(f'{out}/birds/feather_detail_hi.png', v)
    save_normal(f'{out}/birds/feather_normal_hi.png', height_to_normal(h, 16.0))


TEXTURES = {
    'terrain/moss': moss,
    'terrain/leaf_litter': leaf_litter,
    'terrain/snow_fresh': snow_fresh,
    'terrain/frozen_dirt': frozen_dirt,
    'nature/fern': fern,
    'nature/snowy_needles': snowy_needles,
    'nature/ivy': ivy,
    'nature/frost_bark': frost_bark,
    'nature/moss_bark': moss_bark,
    'nature/ancient_bark': ancient_bark,
    'birds/feather_detail_hi': feather_detail_hi,
}
