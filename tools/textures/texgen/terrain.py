"""Terrain layer materials: grass, snow, rock (granite), dirt (forest soil).

All 1024x1024, seamless, sampled in-engine with world-XZ planar UVs at 0.05-0.08 tiles/m,
so one tile covers ~12-20 m.  Low-frequency content (1-2 cycles/tile) is kept weak to
avoid visible repetition; most variation lives at 3-60 cycles/tile.
"""
import math

import numpy as np

from . import core
from .core import (grid, rand_field, hexcol, srgb_to_linear, lerp, smoothstep, ramp, normalize01, rng,
                   spectral_noise, band_noise, ridged, blur, blur_aniso, worley, cell_random,
                   warp, height_to_normal, ambient_occlusion, poisson_points,
                   save_srgb, save_gray, save_normal)
from .canvas import WrapCanvas, bezier

SIZE = 1024


def _c255(lin):
    """linear rgb -> sRGB 0..255 int tuple (for PIL drawing)."""
    from .core import linear_to_srgb
    s = linear_to_srgb(np.asarray(lin, np.float32))
    return tuple(int(round(float(v) * 255)) for v in s)


def _sample(field, x, y):
    h, w = field.shape
    return field[int(y * core.K) % h, int(x * core.K) % w]


# =========================================================================== GRASS
def grass(out, size=SIZE):
    W = H = size
    r = rng(1001)
    soilmask = spectral_noise(H, W, 11, beta=2.6, fmin=6, low_gain=0.6)
    soilmask = soilmask + 0.45 * spectral_noise(H, W, 14, beta=2.0, fmin=16)
    hue = spectral_noise(H, W, 12, beta=2.6, fmin=2, low_gain=0.5)
    dry = spectral_noise(H, W, 13, beta=2.6, fmin=3, low_gain=0.6)

    # ---- underlayer: dark soil + old thatch, numpy
    fine = spectral_noise(H, W, 15, beta=1.2, fmin=40)
    crumbs = worley(H, W, 220, 220, 16, 1.0)
    crumb_v = cell_random(crumbs['id'], 17)
    soil_col = ramp(normalize01(0.6 * fine + 0.8 * (crumb_v - 0.5)), [
        (0.0, hexcol('#2a1f15')), (0.5, hexcol('#45331f')), (1.0, hexcol('#6a5236'))])
    soil_h = 0.25 + 0.08 * fine + 0.10 * (1 - np.clip(crumbs['f1'] / 3.0, 0, 1))

    cv = WrapCanvas(W, H, ss=2, layers={'rgb': ('RGB', (0, 0, 0)), 'h': ('L', 0), 'm': ('L', 0)})
    # thatch (dead grass lying flat)
    thatch_cols = [hexcol('#6b5a35'), hexcol('#857043'), hexcol('#5a4a2b'), hexcol('#4b4a28')]
    for _ in range(9000):
        x, y = r.random() * W, r.random() * H
        a = r.random() * 2 * math.pi
        L = 6 + r.random() * 16
        bend = (r.random() - 0.5) * L * 0.5
        p2 = (x + math.cos(a) * L, y + math.sin(a) * L)
        p1 = ((x + p2[0]) / 2 - math.sin(a) * bend, (y + p2[1]) / 2 + math.cos(a) * bend)
        c = thatch_cols[r.integers(len(thatch_cols))] * (0.6 + 0.5 * r.random())
        cv.polyline(bezier((x, y), p1, p2, 3), 0.9, {'rgb': _c255(c), 'h': int(70 + 40 * r.random()), 'm': 110})

    # living blades in clumps
    lush = [hexcol('#3f5f22'), hexcol('#4b6c27'), hexcol('#365420'), hexcol('#56772c')]
    yellow = hexcol('#7f8a3a')
    straw = hexcol('#a39459')
    pts = poisson_points(W, H, 8.5, 1002)
    order = r.permutation(len(pts))
    for idx in order:
        cx, cy = pts[idx]
        sm = _sample(soilmask, cx, cy)
        if sm > 1.35 and r.random() < 0.85:
            continue
        if sm > 0.9 and r.random() < 0.45:
            continue
        base = lush[r.integers(len(lush))].copy()
        hv = _sample(hue, cx, cy)
        dv = _sample(dry, cx, cy)
        base = lerp(base, yellow, float(np.clip(0.18 + 0.18 * hv + r.normal(0, 0.08), 0, 0.7)))
        nb = int(r.integers(5, 12))
        clump_dir = r.random() * 2 * math.pi
        for _ in range(nb):
            a = clump_dir + r.normal(0, 1.2)
            L = 7 + r.random() * 14
            c = base * (0.8 + 0.4 * r.random())
            if r.random() < 0.05 + 0.10 * max(dv, 0):
                c = lerp(c, straw, 0.6 + 0.4 * r.random())
            x0 = cx + r.normal(0, 1.5)
            y0 = cy + r.normal(0, 1.5)
            bend = (r.random() - 0.5) * L * 0.6
            p2 = (x0 + math.cos(a) * L, y0 + math.sin(a) * L)
            p1 = ((x0 + p2[0]) / 2 - math.sin(a) * bend, (y0 + p2[1]) / 2 + math.cos(a) * bend)
            seg = bezier((x0, y0), p1, p2, 3)
            cols = [_c255(c * 0.45), _c255(c * 0.8), _c255(c * 1.12)]
            hs = [120, 215, 235]
            cv.polyline(seg, [1.7, 1.4, 1.0], {'rgb': cols, 'h': hs, 'm': [255, 255, 255]})

    blade_rgb = srgb_to_linear(cv.get('rgb'))
    blade_h = cv.get('h')
    m = cv.get('m')
    m_any = np.clip(m / 0.43, 0, 1)
    albedo = lerp(soil_col, blade_rgb / np.maximum(m_any[..., None], 1e-3), m_any)
    albedo = np.where(m_any[..., None] > 0, albedo, soil_col)
    height = np.maximum(soil_h, blade_h) + 0.03 * fine
    height = blur(height, 0.6)
    ao = ambient_occlusion(height, 4.0, 2.2)
    ao2 = ambient_occlusion(height, 12.0, 1.0)
    albedo = albedo * (0.45 + 0.55 * ao * ao2)[..., None]
    # gentle macro tint (kept weak to avoid tiling patterns)
    macro = spectral_noise(H, W, 18, beta=2.8, fmin=2, low_gain=0.4)
    albedo *= (1.0 + 0.07 * macro)[..., None]
    albedo[..., 0] *= (1.0 + 0.04 * hue)
    rough = np.clip(0.62 + 0.25 * (1 - m_any) + 0.08 * np.maximum(dry, 0) + 0.04 * fine, 0, 1)
    save_srgb(f'{out}/terrain/grass_albedo.png', albedo)
    save_normal(f'{out}/terrain/grass_normal.png', height_to_normal(height, 6.0))
    save_gray(f'{out}/terrain/grass_roughness.png', rough)


# =========================================================================== SNOW
def snow(out, size=SIZE):
    W = H = size
    r = rng(2001)
    warp1 = spectral_noise(H, W, 21, beta=3.0, fmin=1, fmax=5)
    warp2 = spectral_noise(H, W, 22, beta=2.5, fmin=4, fmax=14)
    Y, X = grid(H, W)
    u, v = X / W, Y / H

    def ripple(kx, ky, wamp, seed):
        ph = 2 * math.pi * (kx * u + ky * v) + wamp * (warp1 + 0.25 * warp2)
        s = (ph / (2 * math.pi)) % 1.0
        # asymmetric sastrugi profile: long gentle windward slope, short steep lee face
        prof = np.where(s < 0.78, smoothstep(0.0, 0.78, s), 1.0 - smoothstep(0.78, 1.0, s))
        return prof

    amp_mask = smoothstep(-0.9, 0.9, spectral_noise(H, W, 23, beta=3.0, fmin=2, low_gain=0.6))
    rip = 0.6 * ripple(3, 11, 2.0, 0) + 0.4 * ripple(4, 15, 2.4, 1)
    rip_fine = ripple(7, 29, 2.0, 2) * smoothstep(-0.5, 1.0, band_noise(H, W, 26, 3, 8))
    drifts = spectral_noise(H, W, 24, beta=4.0, fmin=2, stretch=(2.0, 1.0), low_gain=0.5)
    soft = spectral_noise(H, W, 25, beta=3.4, fmin=8, fmax=60)
    grain = spectral_noise(H, W, 29, beta=0.5, fmin=80)
    height = 0.30 * drifts + (0.25 + 0.75 * amp_mask) * (0.55 * rip + 0.10 * rip_fine) + 0.04 * soft
    height = blur(height, 1.2)
    hn = normalize01(height)
    # albedo: bright, very slightly blue in lee hollows, warm-white on crests
    cav = blur(height, 8) - blur(height, 2.0)
    base = lerp(hexcol('#e9edf2'), hexcol('#f4f5f6'), smoothstep(0.2, 0.9, hn))
    base = lerp(base, hexcol('#d5dfeb'), np.clip(cav * 10.0, 0, 0.4))
    dust = smoothstep(0.9, 2.2, spectral_noise(H, W, 28, beta=3.0, fmin=6))
    base = lerp(base, hexcol('#e0e0dd'), 0.3 * dust)
    base *= (1.0 + 0.012 * blur(grain, 0.7) / 0.5)[..., None]
    sparkle = (rand_field(r, H, W) > 0.997).astype(np.float32)
    sparkle = np.clip(np.maximum(sparkle, blur(sparkle, 0.6) * 2.0), 0, 1)
    albedo = np.clip(base + 0.05 * sparkle[..., None], 0, 1)
    albedo = np.minimum(albedo, srgb_to_linear(np.float32(0.95)))
    rough = np.clip(0.80 - 0.12 * hn - 0.5 * sparkle + 0.03 * soft, 0.15, 1.0)
    height = height + 0.004 * blur(grain, 0.6)
    save_srgb(f'{out}/terrain/snow_albedo.png', albedo)
    save_normal(f'{out}/terrain/snow_normal.png', height_to_normal(height, 7.0))
    save_gray(f'{out}/terrain/snow_roughness.png', rough)


# =========================================================================== ROCK
def _warp_nearest(arr, dx, dy):
    h, w = arr.shape[:2]
    Y, X = np.mgrid[0:h, 0:w]
    xi = np.round(X + dx * core.K).astype(np.int64) % w
    yi = np.round(Y + dy * core.K).astype(np.int64) % h
    return arr[yi, xi]


def granite_maps(W, H, seed, plates=(5, 5), crack_scale=1.0, lichen=0.6, strata=0.35, tint=None,
                 grain_cells=520, moss=0.5):
    """Shared granite generator (terrain rock + boulder detail).
    Returns (albedo linear HxWx3, height HxW (unnormalised), roughness HxW)."""
    r = rng(seed)
    gs = max(W, H)
    wx = spectral_noise(H, W, seed + 1, beta=3.0, fmin=3) * 10 + spectral_noise(H, W, seed + 31, beta=3.0, fmin=12) * 2.0
    wy = spectral_noise(H, W, seed + 2, beta=3.0, fmin=3) * 10 + spectral_noise(H, W, seed + 32, beta=3.0, fmin=12) * 2.0
    # ---- fine mineral speckle (crystals are ~pixel sized at terrain scale -> low contrast)
    g = worley(H, W, int(W / gs * grain_cells), int(H / gs * grain_cells), seed + 3, 1.0)
    gr = cell_random(g['id'], seed + 4)
    speck = np.where(gr > 0.82, 0.8, 0.0) + np.where(gr < 0.14, -1.0, 0.0) + (gr - 0.5) * 0.3
    speck = blur(speck.astype(np.float32), 0.45)
    # ---- tonal fields
    tone_mid = spectral_noise(H, W, seed + 5, beta=2.2, fmin=6)
    tone_low = spectral_noise(H, W, seed + 6, beta=3.0, fmin=2, low_gain=0.5)
    warm = smoothstep(-1.0, 1.5, spectral_noise(H, W, seed + 7, beta=2.6, fmin=3))
    base = lerp(hexcol('#7a7874'), hexcol('#8e877f'), warm)
    col = base * (1 + 0.13 * speck)[..., None] * (1 + 0.12 * tone_mid + 0.07 * tone_low)[..., None]
    # ---- blocks with faceted tilt, separated by joints/cracks
    pw = worley(H, W, plates[0], plates[1], seed + 8, 0.9)
    f2f1 = warp(pw['f2'] - pw['f1'], wx, wy)
    pid = _warp_nearest(pw['id'], wx, wy)
    pvx = warp(pw['vx'], wx, wy)
    pvy = warp(pw['vy'], wx, wy)
    nplates = plates[0] * plates[1]
    rnd = rng(seed + 9)
    tilt = (rnd.random((nplates, 2)) - 0.5).astype(np.float32)
    plate_h = rnd.random(nplates).astype(np.float32)[pid]
    facet = (pvx * tilt[pid, 0] + pvy * tilt[pid, 1]) / (gs / max(plates))
    cw = (1.4 + 1.6 * smoothstep(-1, 1.5, band_noise(H, W, seed + 10, 4, 12))) * crack_scale
    open_j = smoothstep(-0.6, 0.4, band_noise(H, W, seed + 26, 2, 6))
    crack = (1 - smoothstep(0.0, cw, f2f1)) * open_j
    bevel = 1 - (1 - smoothstep(0.0, 18.0, f2f1)) * open_j
    fc = worley(H, W, plates[0] * 4, plates[1] * 4, seed + 11, 1.0)
    fcw = warp(fc['f2'] - fc['f1'], wx * 0.6, wy * 0.6)
    fmask = smoothstep(0.3, 1.0, band_noise(H, W, seed + 12, 3, 9))
    fcrack = (1 - smoothstep(0.0, 1.1 * crack_scale, fcw)) * fmask
    # ---- strata (subtle banding)
    Y, X = grid(H, W)
    ph = 2 * math.pi * (1 * X / W + 6 * Y / H) + 2.0 * spectral_noise(H, W, seed + 13, beta=3.0, fmin=2)
    bands = (0.5 + 0.5 * np.sin(ph)) * (0.5 + 0.5 * np.sin(ph * 3.0 + 1.3))
    # ---- height
    rid = ridged(H, W, seed + 14, octaves=5, f0=5, gain=0.55)
    height = (0.45 * rid + 0.14 * plate_h * bevel + 0.10 * bevel + 0.25 * facet * bevel
              + strata * 0.10 * bands + 0.012 * speck
              + 0.03 * spectral_noise(H, W, seed + 15, beta=1.8, fmin=40)
              - 0.28 * crack - 0.07 * fcrack)
    height = blur(height, 0.5)
    hn = normalize01(height)
    cav = np.clip((blur(height, 5) - height) * 6, 0, 1)
    # ---- colour composition
    col = col * (1 - 0.18 * strata * bands)[..., None]
    col = col * (0.6 + 0.4 * (1 - cav))[..., None]
    halo = np.clip(blur(crack, 3.0) * 1.5, 0, 1)
    col = col * (1 - 0.25 * halo)[..., None]
    col = lerp(col, hexcol('#1e1c1a'), np.clip(crack * 0.92 + fcrack * 0.5, 0, 1))
    # moss / dirt collecting in joints
    if moss > 0:
        mm = smoothstep(0.2, 0.8, blur(crack, 2.5) * 2) * smoothstep(-0.2, 1.0, spectral_noise(H, W, seed + 16, beta=2.4, fmin=4)) * moss
        mcol = lerp(hexcol('#3c4a22'), hexcol('#5b6430'), normalize01(band_noise(H, W, seed + 17, 60, 200)))
        col = lerp(col, mcol, mm * 0.85)
        height = height + 0.04 * mm
    rough = 0.74 + 0.10 * (1 - hn) + 0.08 * crack
    # ---- lichen colonies
    if lichen > 0:
        lm = spectral_noise(H, W, seed + 18, beta=2.4, fmin=4)
        lw = worley(H, W, max(1, int(W / gs * 46)), max(1, int(H / gs * 46)), seed + 19, 1.0)
        lrad = 3.5 + 10.0 * cell_random(lw['id'], seed + 20) ** 1.5
        edge_n = band_noise(H, W, seed + 21, 50, 140) * 1.3 + band_noise(H, W, seed + 22, 12, 40) * 1.5
        spot = smoothstep(0.6, -0.6, lw['f1'] - lrad + edge_n)
        present = (cell_random(lw['id'], seed + 23) < (lichen * smoothstep(-0.3, 1.3, lm))) * smoothstep(0.3, 0.55, hn)
        spot = spot * present * (1 - crack)
        kind = cell_random(lw['id'], seed + 24)
        c1, c2, c3 = hexcol('#a4a993'), hexcol('#9c9a5a'), hexcol('#a87542')
        lc = np.where((kind < 0.6)[..., None], c1, np.where((kind < 0.9)[..., None], c2, c3))
        lc = lc * (0.82 + 0.3 * normalize01(band_noise(H, W, seed + 25, 80, 220)))[..., None]
        ring = smoothstep(0.0, 1.5, lrad - lw['f1']) * (1 - smoothstep(1.5, 3.5, lrad - lw['f1']))
        lc = lc * (1 - 0.15 * ring)[..., None]
        col = lerp(col, lc, spot * 0.9)
        height = height + 0.02 * spot
        rough = rough + 0.1 * spot
    if tint is not None:
        col = col * np.asarray(tint, np.float32)
    return np.clip(col, 0, 1), height, np.clip(rough, 0, 1)


def rock(out, size=SIZE):
    alb, h, rough = granite_maps(size, size, 3001, plates=(4, 4), lichen=0.55)
    save_srgb(f'{out}/terrain/rock_albedo.png', alb)
    save_normal(f'{out}/terrain/rock_normal.png', height_to_normal(normalize01(h), 14.0))
    save_gray(f'{out}/terrain/rock_roughness.png', rough)


# =========================================================================== DIRT
def dirt(out, size=SIZE):
    W = H = size
    r = rng(4001)
    moist = spectral_noise(H, W, 41, beta=2.8, fmin=2, low_gain=0.5)
    fine = spectral_noise(H, W, 42, beta=1.4, fmin=30)
    cr = worley(H, W, 260, 260, 43, 1.0)
    crv = cell_random(cr['id'], 44)
    clods = worley(H, W, 70, 70, 45, 1.0)
    clod = np.clip(1 - clods['f1'] / 9.0, 0, 1) * cell_random(clods['id'], 46)
    base = ramp(normalize01(0.5 * fine + 0.7 * (crv - 0.5) + 0.6 * clod), [
        (0.0, hexcol('#21170f')), (0.45, hexcol('#3a2919')), (0.8, hexcol('#563d26')), (1.0, hexcol('#6c533a'))])
    base = base * (1.0 - 0.18 * smoothstep(-0.5, 1.2, moist))[..., None]
    base_h = 0.30 + 0.06 * fine + 0.06 * (1 - np.clip(cr['f1'] / 2.5, 0, 1)) + 0.12 * clod

    cv = WrapCanvas(W, H, ss=2, layers={'rgb': ('RGB', (0, 0, 0)), 'h': ('L', 0), 'm': ('L', 0)})
    # decaying broad leaves (lowest layer of litter)
    leaf_cols = [hexcol('#5e4226'), hexcol('#6f5030'), hexcol('#4f3820'), hexcol('#7d6440'), hexcol('#45331f')]
    for _ in range(520):
        x, y = r.random() * W, r.random() * H
        if _sample(moist, x, y) > 0.9 and r.random() < 0.6:
            continue
        a = r.random() * math.pi * 2
        L = 11 + r.random() * 14
        wd = L * (0.26 + 0.14 * r.random())
        c = leaf_cols[r.integers(len(leaf_cols))] * (0.7 + 0.5 * r.random())
        pts = []
        for i in range(14):
            t = i / 13.0
            pts.append((t, math.sin(math.pi * t) ** 0.8 * wd * (1 + 0.08 * math.sin(t * 20 + r.random()))))
        outline = [(p[0] * L - L / 2, p[1]) for p in pts] + [(p[0] * L - L / 2, -p[1]) for p in pts[::-1]]
        ca, sa = math.cos(a), math.sin(a)
        poly = [(x + px * ca - py * sa, y + px * sa + py * ca) for px, py in outline]
        hv = int(120 + 50 * r.random())
        cv.polygon(poly, {'rgb': _c255(c), 'h': hv, 'm': 255})
        cv.polyline([(x - L / 2 * ca, y - L / 2 * sa), (x + L / 2 * ca, y + L / 2 * sa)], 0.7,
                    {'rgb': _c255(c * 0.65), 'h': hv - 15})
    # pebbles
    peb_cols = [hexcol('#6a6258'), hexcol('#776d61'), hexcol('#57514a'), hexcol('#7d6f5e'), hexcol('#5e5246')]
    peb_centers = poisson_points(W, H, 60, 4002)
    for _ in range(380):
        cx0, cy0 = peb_centers[r.integers(len(peb_centers))]
        x, y = cx0 + r.normal(0, 22), cy0 + r.normal(0, 22)
        rx = 2.0 + r.gamma(2.0, 1.3)
        ry = rx * (0.6 + 0.35 * r.random())
        a = r.random() * math.pi
        c = peb_cols[r.integers(len(peb_cols))] * (0.8 + 0.35 * r.random())
        for k in range(6):
            s = 1.0 - k / 6.0
            cv.ellipse(x - rx * 0.12 * (1 - s), y - ry * 0.12 * (1 - s), rx * s, ry * s,
                       {'rgb': _c255(c * (0.5 + 0.45 * (1 - s) ** 0.5)), 'h': int(140 + 100 * (1 - s * s)), 'm': 255},
                       angle=a, n=18)
    # pine needles
    nd_cols = [hexcol('#8a5a2e'), hexcol('#6b4424'), hexcol('#a7773f'), hexcol('#5c3d22'), hexcol('#93683a')]
    for _ in range(5200):
        x, y = r.random() * W, r.random() * H
        a = r.random() * math.pi * 2
        L = 10 + r.random() * 20
        bend = (r.random() - 0.5) * 3
        p2 = (x + math.cos(a) * L, y + math.sin(a) * L)
        p1 = ((x + p2[0]) / 2 - math.sin(a) * bend, (y + p2[1]) / 2 + math.cos(a) * bend)
        c = nd_cols[r.integers(len(nd_cols))] * (0.65 + 0.55 * r.random())
        hv = int(150 + 80 * r.random())
        cv.polyline(bezier((x, y), p1, p2, 3), 0.8, {'rgb': _c255(c), 'h': hv, 'm': 255})
    # twigs
    for _ in range(55):
        x, y = r.random() * W, r.random() * H
        a = r.random() * math.pi * 2
        L = 25 + r.random() * 45
        pts = [(x, y)]
        for i in range(5):
            a += r.normal(0, 0.18)
            x += math.cos(a) * L / 5
            y += math.sin(a) * L / 5
            pts.append((x, y))
        c = hexcol('#4f3b29') * (0.8 + 0.4 * r.random())
        wd = 1.6 + r.random() * 1.6
        cv.polyline(pts, wd, {'rgb': _c255(c), 'h': 200, 'm': 255})
        cv.polyline([(p[0] - 0.3, p[1] - 0.3) for p in pts], wd * 0.35, {'rgb': _c255(c * 1.5)})

    lit_rgb = srgb_to_linear(cv.get('rgb'))
    mh = cv.get('h')
    m = cv.get('m')
    albedo = lerp(base, lit_rgb / np.maximum(m[..., None], 1e-3), m)
    albedo = np.where(m[..., None] > 1e-3, albedo, base)
    height = np.maximum(base_h, mh * 0.85 + 0.15 * m * base_h)
    height = blur(height, 0.6)
    ao = ambient_occlusion(height, 3.0, 2.0) * ambient_occlusion(height, 10.0, 0.8)
    albedo = albedo * (0.5 + 0.5 * ao)[..., None]
    albedo = albedo * (1.0 + 0.06 * spectral_noise(H, W, 47, beta=2.8, fmin=2, low_gain=0.4))[..., None]
    rough = np.clip(0.88 - 0.15 * smoothstep(-0.3, 1.2, moist) - 0.1 * m + 0.04 * fine, 0, 1)
    save_srgb(f'{out}/terrain/dirt_albedo.png', albedo)
    save_normal(f'{out}/terrain/dirt_normal.png', height_to_normal(height, 7.0))
    save_gray(f'{out}/terrain/dirt_roughness.png', rough)


TEXTURES = {
    'grass': grass,
    'snow': snow,
    'rock': rock,
    'dirt': dirt,
}
