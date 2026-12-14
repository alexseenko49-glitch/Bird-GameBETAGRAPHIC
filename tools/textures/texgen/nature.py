"""Nature materials: bark, birch bark, foliage cut-out cards, boulder detail, snow cover."""
import math

import numpy as np

from .core import (rand_field, hexcol, srgb_to_linear, linear_to_srgb, lerp, smoothstep, ramp, normalize01, rng,
                   spectral_noise, band_noise, blur, blur_aniso, worley, cell_random, warp,
                   height_to_normal, ambient_occlusion, dilate_color, poisson_points,
                   save_srgb, save_gray, save_normal)
from .canvas import WrapCanvas, bezier, tapered_blade
from .terrain import granite_maps, _c255


# =========================================================================== BARK
def bark_maps(W=512, H=1024, seed=5001, f0=10, f1=20, sy=9.0, wamp=12.0):
    """Furrowed bark maps (shared by bark / frost_bark / moss_bark / ancient_bark).
    Returns (albedo linear, height, normalised height, ridge mask)."""
    wx = spectral_noise(H, W, seed + 1, beta=3.4, fmin=1, fmax=6, stretch=(1.0, 3.0)) * wamp
    wy = spectral_noise(H, W, seed + 2, beta=3.4, fmin=1, fmax=6) * 6
    # meandering vertical ridges: zero crossings of anisotropic band noise are the furrows
    n = band_noise(H, W, seed + 3, f0, f1, stretch=(1.0, sy))
    n = warp(n, wx, wy)
    n = n + 0.22 * band_noise(H, W, seed + 4, 24, 48, stretch=(1.0, 6.0))
    an = np.abs(n) + 0.16 * band_noise(H, W, seed + 12, 40, 110, stretch=(1.0, 3.0))
    # ridges form a connected network along the zero set of n; lens-shaped furrows between them
    plate = 1.0 - smoothstep(0.55, 1.7, an)
    # short horizontal breaks across ridge tops
    hb = band_noise(H, W, seed + 6, 30, 60, stretch=(7.0, 1.0))
    split = smoothstep(1.9, 2.5, hb) * smoothstep(0.5, 0.9, plate) * 0.6
    # surface: vertical fibres + terraced flakes
    fib = spectral_noise(H, W, seed + 8, beta=2.4, fmin=4, stretch=(1.0, 8.0))
    fib2 = spectral_noise(H, W, seed + 9, beta=1.8, fmin=20, stretch=(1.0, 6.0))
    fl = spectral_noise(H, W, seed + 10, beta=3.0, fmin=4, stretch=(1.0, 2.0))
    terr = (fl * 2.5) % 1.0
    terr = smoothstep(0.0, 0.15, terr) * (1 - terr) * 0.6 + 0.4 * terr
    height = (0.62 * plate ** 0.7 + 0.09 * fib * (0.3 + plate) + 0.035 * fib2 + 0.09 * terr * plate - 0.15 * split)
    height = blur(height, 0.7)
    hn = normalize01(height)
    ao = ambient_occlusion(height, 7.0, 2.5)
    # colours: grey weathered ridge tops, red-brown flanks/fresh layers, near-black furrow bottoms
    top = lerp(hexcol('#6a5f55'), hexcol('#4a4038'), normalize01(fib + 0.5 * fib2))
    flank = lerp(hexcol('#46342a'), hexcol('#5e4231'), normalize01(fl))
    col = lerp(flank, top, smoothstep(0.45, 0.85, hn))
    fresh = smoothstep(0.55, 0.95, terr) * smoothstep(0.5, 0.8, hn) * smoothstep(0.4, 1.2, fl)
    col = lerp(col, hexcol('#7c4c34'), fresh * 0.5)
    col = lerp(lerp(hexcol('#140e0a'), hexcol('#2e1f16'), smoothstep(0.0, 0.25, plate)), col,
               smoothstep(0.1, 0.65, plate))
    col = lerp(col, hexcol('#1c140f'), split * 0.7)
    col *= (0.6 + 0.4 * ao)[..., None]
    col *= (1 + 0.10 * fib2)[..., None]
    lich = smoothstep(1.0, 2.0, spectral_noise(H, W, seed + 11, beta=2.6, fmin=4)) * smoothstep(0.6, 0.85, hn)
    col = lerp(col, hexcol('#7c8467'), lich * 0.5)
    return col, height, hn, plate


def bark(out, W=512, H=1024):
    """Furrowed pine/oak bark. Tiles in U and V. Grain/furrows run along V (vertical)."""
    col, height, hn, plate = bark_maps(W, H)
    save_srgb(f'{out}/nature/bark_albedo.png', col)
    save_normal(f'{out}/nature/bark_normal.png', height_to_normal(height, 12.0))


def birch_bark(out, W=512, H=1024):
    """White birch with horizontal lenticels, dark scars and peeling strips. Tiles in U and V."""
    seed = 5101
    r = rng(seed)
    tone = spectral_noise(H, W, seed + 1, beta=2.8, fmin=2, stretch=(3.0, 1.0))
    fine = spectral_noise(H, W, seed + 2, beta=1.6, fmin=20, stretch=(4.0, 1.0))
    base = lerp(hexcol('#e6e2d8'), hexcol('#d4cfc4'), normalize01(tone))
    base = lerp(base, hexcol('#e9dcd2'), 0.3 * smoothstep(0.6, 1.6, spectral_noise(H, W, seed + 3, beta=2.6, fmin=3)))
    base *= (1 + 0.04 * fine)[..., None]
    cv = WrapCanvas(W, H, ss=3, layers={'d': ('L', 0), 'p': ('L', 0), 'l': ('L', 0)})
    # lenticels: thin horizontal dark dashes
    for _ in range(800):
        x, y = r.random() * W, r.random() * H
        L = 6 + r.gamma(1.8, 8.0)
        th = 0.7 + r.random() * 1.1
        v = int(110 + 145 * r.random())
        cv.ellipse(x, y, L / 2, th / 2, {'l': v})
    # peeling horizontal strips (slightly lighter, faint shadow below)
    for _ in range(40):
        x, y = r.random() * W, r.random() * H
        L = 30 + r.random() * 110
        th = 2 + r.random() * 4
        cv.polygon([(x, y), (x + L, y + r.normal(0, 1.0)), (x + L - 4, y + th), (x + 3, y + th + r.normal(0, 0.8))], {'p': 255})
        cv.polyline([(x + 4, y + th + 0.8), (x + L - 6, y + th + 0.8)], 0.8, {'l': 60})
    # branch scars: broad dark horizontal mark with drooping 'whiskers'
    for _ in range(5):
        x, y = r.random() * W, r.random() * H
        wdt = 25 + r.random() * 40
        hgt = 5 + r.random() * 6
        cv.ellipse(x, y, wdt, hgt, {'d': 255})
        cv.ellipse(x - wdt * 0.7, y + hgt * 0.8, wdt * 0.45, hgt * 0.55, {'d': 255}, angle=0.35)
        cv.ellipse(x + wdt * 0.7, y + hgt * 0.8, wdt * 0.45, hgt * 0.55, {'d': 255}, angle=-0.35)
    d = cv.get('d')
    p = cv.get('p')
    lent = cv.get('l')
    # big dark irregular patches, horizontally stretched
    patch = spectral_noise(H, W, seed + 4, beta=2.4, fmin=3, stretch=(3.5, 1.0))
    patch = smoothstep(1.55, 1.9, patch + 0.35 * band_noise(H, W, seed + 5, 30, 90, stretch=(3.0, 1.0)))
    rough_edge = band_noise(H, W, seed + 6, 40, 120, stretch=(2.5, 1.0))
    dark = np.clip(smoothstep(0.25, 0.75, blur(d, 1.2) + 0.25 * rough_edge * (blur(d, 3) > 0.05)) + patch, 0, 1)
    dark = np.maximum(dark, lent * 0.85)
    darkcol = lerp(hexcol('#211d1a'), hexcol('#4a4038'), normalize01(fine))
    col = lerp(base, hexcol('#efebe4'), p * 0.25)
    col = lerp(col, darkcol, dark * 0.95)
    # warm orange inner bark peeking beside a few peels
    inner = blur(p, 2.0) - p
    col = lerp(col, hexcol('#b98a62'), np.clip(inner * 2, 0, 0.3))
    height = 0.5 + 0.08 * tone + 0.03 * fine - 0.25 * dark + 0.15 * p
    height = blur(height, 0.7)
    save_srgb(f'{out}/nature/birch_bark_albedo.png', col)
    save_normal(f'{out}/nature/birch_bark_normal.png', height_to_normal(height, 6.0))


# =========================================================================== CARDS
def _finish_card(path, cv, rgb_layer='rgb', a_layer='a', alpha_gamma=1.0, cells=1, margin=3):
    rgb = srgb_to_linear(cv.get(rgb_layer))
    a = cv.get(a_layer)
    if cells > 1:
        # keep every atlas cell inside its own rect (no bleed into neighbours / across the wrap)
        h, w = a.shape
        yy = np.arange(h) % (h // cells)
        xx = np.arange(w) % (w // cells)
        my = smoothstep(margin - 1, margin + 1, np.minimum(yy, h // cells - 1 - yy))
        mx = smoothstep(margin - 1, margin + 1, np.minimum(xx, w // cells - 1 - xx))
        a = a * my[:, None] * mx[None, :]
    # canvas RGB is drawn over black -> un-premultiply
    col = rgb / np.maximum(a[..., None], 1e-3)
    col = np.clip(col, 0, 1)
    col = dilate_color(col, a)
    if alpha_gamma != 1.0:
        a = a ** alpha_gamma
    save_srgb(path, col, alpha=a)


def _needle_sprig(cv, r, ox, oy, cw, ch, style, greens=None):
    """Draw a conifer sprig in cell (ox,oy,cw,ch). Grows from bottom centre upward. Returns twig polylines."""
    greens = greens or [hexcol('#1f3a1c'), hexcol('#2a4a22'), hexcol('#24421f'), hexcol('#33532a'), hexcol('#1b3319')]
    twig_c = hexcol('#4a3626')
    m = 6
    bx, by = ox + cw * 0.5 + r.normal(0, 6), oy + ch - m
    if style == 2:     # drooping spruce-like: main axis from left-top, twigs hanging
        tx, ty = ox + cw * 0.5 + r.normal(0, 10), oy + m + 10
    else:
        tx, ty = ox + cw * (0.5 + r.normal(0, 0.06)), oy + m + 8
    cxm, cym = (bx + tx) / 2 + r.normal(0, 14), (by + ty) / 2
    main = bezier((bx, by), (cxm, cym), (tx, ty), 14)
    twigs = [(main, 2.6, 1.0)]
    nside = {0: 9, 1: 12, 2: 8, 3: 6}[style]
    for i in range(nside):
        t = 0.18 + 0.75 * (i + r.random() * 0.5) / nside
        k = int(t * (len(main) - 1))
        px, py = main[k]
        side = -1 if i % 2 == 0 else 1
        dx = main[min(k + 1, len(main) - 1)][0] - main[max(k - 1, 0)][0]
        dy = main[min(k + 1, len(main) - 1)][1] - main[max(k - 1, 0)][1]
        ang = math.atan2(dy, dx) + side * (0.75 + 0.35 * r.random())
        if style == 2:
            ang = math.atan2(dy, dx) + side * (1.2 + 0.3 * r.random())
        L = (cw * (0.26 + 0.24 * (1 - t)) if style != 3 else cw * 0.3) * (0.85 + 0.3 * r.random())
        ex, ey = px + math.cos(ang) * L, py + math.sin(ang) * L
        if style == 2:
            ey += L * 0.35
        ex = min(max(ex, ox + m + 12), ox + cw - m - 12)
        ey = min(max(ey, oy + m + 12), oy + ch - m - 12)
        cpx, cpy = (px + ex) / 2 + r.normal(0, 5), (py + ey) / 2 + r.normal(0, 5) + (6 if style == 2 else 0)
        twigs.append((bezier((px, py), (cpx, cpy), (ex, ey), 8), 1.6, 0.8))
    # twigs first
    for pts, w0, _ in twigs:
        cv.polyline(pts, w0, {'rgb': _c255(twig_c), 'a': 255})
    # needles, inner/older first then outer
    dens = {0: 1.0, 1: 1.35, 2: 0.9, 3: 1.2}[style]
    for pts, w0, lscale in twigs:
        n = len(pts)
        total = sum(math.hypot(pts[i + 1][0] - pts[i][0], pts[i + 1][1] - pts[i][1]) for i in range(n - 1))
        count = int(total * 2.4 * dens)
        for j in range(count):
            t = r.random()
            k = min(int(t * (n - 1)), n - 2)
            f = t * (n - 1) - k
            px = pts[k][0] + (pts[k + 1][0] - pts[k][0]) * f
            py = pts[k][1] + (pts[k + 1][1] - pts[k][1]) * f
            dx = pts[k + 1][0] - pts[k][0]
            dy = pts[k + 1][1] - pts[k][1]
            base_a = math.atan2(dy, dx)
            side = 1 if r.random() < 0.5 else -1
            a = base_a + side * (0.55 + 0.6 * r.random())
            L = (14 + 10 * r.random()) * (0.65 + 0.45 * (1 - t * 0.6)) * (lscale ** 0.3) * (cw / 256.0)
            ex, ey = px + math.cos(a) * L, py + math.sin(a) * L
            c = greens[r.integers(len(greens))] * (0.75 + 0.5 * r.random())
            if r.random() < 0.04:
                c = hexcol('#6b6a2e') * (0.8 + 0.3 * r.random())
            shade = 0.55 + 0.45 * t
            mx, my = (px + ex) / 2, (py + ey) / 2
            cv.polyline([(px, py), (mx, my)], 1.5, {'rgb': _c255(c * shade * 0.8), 'a': 255})
            cv.polyline([(mx, my), (ex, ey)], 1.2, {'rgb': _c255(c * shade * 1.15), 'a': 255})
            # tiny highlight along the needle
            if r.random() < 0.35:
                cv.polyline([(mx, my), (ex, ey)], 0.45, {'rgb': _c255(np.minimum(c * 2.0, 1.0))})
    return twigs


def pine_needles(out, S=512):
    """2x2 atlas of conifer sprigs (each cell 256x256, stem at bottom centre)."""
    r = rng(5201)
    cv = WrapCanvas(S, S, ss=4, layers={'rgb': ('RGB', (0, 0, 0)), 'a': ('L', 0)}, wrap=False)
    cs = S // 2
    for idx, style in enumerate([0, 1, 2, 3]):
        ox, oy = (idx % 2) * cs, (idx // 2) * cs
        _needle_sprig(cv, r, ox, oy, cs, cs, style)
    _finish_card(f'{out}/nature/pine_needles_albedo.png', cv, cells=2)


def _oak_leaf_outline(L, Wd, lobes, r, n=90):
    """Lobed oak leaf in local coords: base at (0,0), tip at (L,0)."""
    pts_l, pts_r = [], []
    ph = r.random() * 0.4
    for i in range(n + 1):
        t = i / n
        env = math.sin(math.pi * min(t * 1.05, 1.0) ** 0.75) ** 0.9 * (0.55 + 0.45 * t ** 0.5)
        lob = 0.55 + 0.45 * abs(math.sin(math.pi * (lobes * t + ph))) ** 0.6
        w = Wd * 0.5 * env * (lob if 0.12 < t < 0.92 else 1.0)
        pts_l.append((t * L, w))
        pts_r.append((t * L, -w * (0.92 + 0.1 * r.random())))
    return pts_l + pts_r[::-1]


def _leaf_cluster(cv, r, ox, oy, cw, ch, palette, nleaves):
    twig_c = hexcol('#4b3a2a')
    m = 4
    bx, by = ox + cw * 0.5, oy + ch - m
    tx, ty = ox + cw * (0.5 + r.normal(0, 0.08)), oy + ch * 0.42
    main = bezier((bx, by), ((bx + tx) / 2 + r.normal(0, 12), (by + ty) / 2), (tx, ty), 10)
    cv.polyline(main, 2.4, {'rgb': _c255(twig_c), 'a': 255})
    leaves = []
    for i in range(nleaves):
        t = 0.12 + 0.88 * i / max(nleaves - 1, 1)
        k = min(int(t * (len(main) - 1)), len(main) - 1)
        px, py = main[k]
        if i == nleaves - 1:
            ang = -math.pi / 2 + r.normal(0, 0.2)
        else:
            side = -1 if i % 2 == 0 else 1
            ang = -math.pi / 2 + side * (0.35 + 0.95 * r.random())
        L = cw * (0.30 + 0.12 * r.random())
        leaves.append((px, py, ang, L))
    order = sorted(range(len(leaves)), key=lambda j: -leaves[j][1])  # lower leaves first
    for j in order:
        px, py, ang, L = leaves[j]
        Wd = L * (0.55 + 0.12 * r.random())
        stem = 5 + r.random() * 4
        sx, sy = px + math.cos(ang) * stem, py + math.sin(ang) * stem
        # clamp the leaf so it stays inside its atlas cell
        ex, ey = sx + math.cos(ang) * L, sy + math.sin(ang) * L
        if not (ox + m < ex < ox + cw - m and oy + m < ey < oy + ch - m):
            sc = 1.0
            for _ in range(20):
                sc *= 0.92
                ex, ey = sx + math.cos(ang) * L * sc, sy + math.sin(ang) * L * sc
                if ox + m + Wd * 0.2 < ex < ox + cw - m - Wd * 0.2 and oy + m + 4 < ey < oy + ch - m:
                    break
            L *= sc
            Wd *= sc
        cv.polyline([(px, py), (sx, sy)], 1.4, {'rgb': _c255(twig_c * 1.2), 'a': 255})
        outline = _oak_leaf_outline(L, Wd, 4 + int(r.integers(0, 2)), r)
        ca, sa = math.cos(ang), math.sin(ang)
        tf = lambda x, y: (sx + x * ca - y * sa, sy + x * sa + y * ca)
        c = palette[r.integers(len(palette))] * (0.8 + 0.4 * r.random())
        half_l = [p for p in outline if p[1] >= 0]
        half_r = [p for p in outline if p[1] <= 0]
        light = 1.0 + 0.18 * (1 if r.random() < 0.5 else -1)
        cv.polygon([tf(x, y) for x, y in [(0, 0)] + half_l + [(L, 0)]], {'rgb': _c255(c * light), 'a': 255})
        cv.polygon([tf(x, y) for x, y in [(0, 0)] + half_r[::-1] + [(L, 0)]], {'rgb': _c255(c * (2 - light) * 0.92), 'a': 255})
        # veins
        vc = _c255(np.minimum(c * 1.45 + 0.01, 1.0))
        cv.polyline([tf(0, 0), tf(L * 0.95, 0)], 1.1 * cw / 256, {'rgb': vc})
        for v in range(4):
            t = 0.2 + 0.18 * v
            for sgn in (-1, 1):
                cv.polyline([tf(L * t, 0), tf(L * (t + 0.12), sgn * Wd * 0.3)], 0.6 * cw / 256, {'rgb': vc})


def leaves(out, S=512):
    """2x2 atlas of oak-like leaf clusters. Cells 0-2 summer greens, cell 3 sun-bleached/yellowing."""
    r = rng(5301)
    cv = WrapCanvas(S, S, ss=4, layers={'rgb': ('RGB', (0, 0, 0)), 'a': ('L', 0)}, wrap=False)
    cs = S // 2
    summer = [hexcol('#3f6424'), hexcol('#4a6f2a'), hexcol('#365a20'), hexcol('#55782e'), hexcol('#2f5220')]
    late = [hexcol('#6f7a2c'), hexcol('#8a8a32'), hexcol('#4f6a26'), hexcol('#9a7f2e'), hexcol('#5d7428')]
    for idx in range(4):
        ox, oy = (idx % 2) * cs, (idx // 2) * cs
        _leaf_cluster(cv, r, ox, oy, cs, cs, late if idx == 3 else summer, [11, 13, 10, 12][idx])
    _finish_card(f'{out}/nature/leaves_albedo.png', cv, cells=2)


def grass_blades(out, W=256, H=512):
    """Tall grass card, roots at the bottom edge. Roots darker, tips lighter/dry."""
    r = rng(5401)
    cv = WrapCanvas(W, H, ss=4, layers={'rgb': ('RGB', (0, 0, 0)), 'a': ('L', 0)}, wrap=False)
    greens = [hexcol('#4d6e2a'), hexcol('#5a7a30'), hexcol('#3f6124'), hexcol('#6a8236')]
    dry = hexcol('#b8a868')
    blades = []
    for i in range(95):
        x0 = 10 + r.random() * (W - 20)
        hgt = H * (0.35 + 0.62 * r.random() ** 0.8)
        lean = r.normal(0, 0.22) * hgt
        x2 = min(max(x0 + lean, 6), W - 6)
        y2 = H - hgt
        x1 = x0 + lean * 0.25 + r.normal(0, 6)
        y1 = H - hgt * 0.55
        wid = 4.5 + 4.0 * r.random()
        blades.append((r.random(), x0, x1, y1, x2, y2, wid))
    blades.sort()
    for depth, x0, x1, y1, x2, y2, wid in blades:
        c = greens[r.integers(len(greens))] * (0.8 + 0.35 * r.random())
        shade = 0.65 + 0.35 * depth
        pts = bezier((x0, H + 2), (x1, y1), (x2, y2), 16)
        for s in range(16):
            t0, t1 = s / 16, (s + 1) / 16
            w0, w1 = wid * (1 - t0) ** 0.8 + 0.3, wid * (1 - t1) ** 0.8 + 0.3
            poly = _seg_quad(pts[s], pts[s + 1], w0, w1)
            tc = t0
            col = lerp(c * 0.35, c, smoothstep(0.0, 0.35, tc))
            col = lerp(col, dry, smoothstep(0.55, 1.0, tc) * (0.55 + 0.4 * r.random()))
            cv.polygon(poly, {'rgb': _c255(col * shade), 'a': 255})
        # midrib highlight
        cv.polyline(pts[3:14], 0.6, {'rgb': _c255(np.minimum(c * 1.4 * shade, 1))})
    # a few seed-head stalks
    for _ in range(5):
        x0 = 30 + r.random() * (W - 60)
        hgt = H * (0.8 + 0.18 * r.random())
        x2 = x0 + r.normal(0, 16)
        stem = bezier((x0, H), (x0 + (x2 - x0) * 0.3, H - hgt * 0.5), (x2, H - hgt), 12)
        cv.polyline(stem, 1.3, {'rgb': _c255(hexcol('#8a8a4a')), 'a': 255})
        tipx, tipy = stem[-1]
        for k in range(22):
            yy = tipy + k * 2.6
            for sgn in (-1, 1):
                ex, ey = tipx + sgn * (3.5 + r.random() * 2.5), yy - 4 - r.random() * 3
                cv.polyline([(tipx, yy), (ex, ey)], 1.4,
                            {'rgb': _c255(hexcol('#b5a46a') * (0.75 + 0.35 * r.random())), 'a': 255})
    _finish_card(f'{out}/nature/grass_blades_albedo.png', cv)


def _seg_quad(p0, p1, w0, w1):
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    l = math.hypot(dx, dy) or 1
    nx, ny = -dy / l, dx / l
    return [(p0[0] + nx * w0 / 2, p0[1] + ny * w0 / 2), (p1[0] + nx * w1 / 2, p1[1] + ny * w1 / 2),
            (p1[0] - nx * w1 / 2, p1[1] - ny * w1 / 2), (p0[0] - nx * w0 / 2, p0[1] - ny * w0 / 2)]


def bush(out, S=512):
    """Dense small-leaf bush card: dome silhouette, inner leaves darker, ground at bottom edge."""
    r = rng(5501)
    cv = WrapCanvas(S, S, ss=4, layers={'rgb': ('RGB', (0, 0, 0)), 'a': ('L', 0)}, wrap=False)
    greens = [hexcol('#2f5020'), hexcol('#3b5e26'), hexcol('#466a2c'), hexcol('#2a461c'), hexcol('#557532')]
    cx, cy = S * 0.5, S * 0.58
    rx, ry = S * 0.44, S * 0.40
    ks = [3, 4, 5, 7, 9, 11, 13, 16]
    ang_n = r.random(len(ks)) * 2 * math.pi
    amp_n = r.random(len(ks)) * np.array([0.05, 0.04, 0.035, 0.03, 0.025, 0.02, 0.02, 0.015])

    def rad(a):
        v = 1.0
        for k, am, ph in zip(ks, amp_n, ang_n):
            v += am * math.sin(k * a + ph)
        return v

    def pos(a, d):
        R = rad(a)
        x = cx + math.cos(a) * rx * R * d
        y = cy + math.sin(a) * ry * R * d
        return x, min(y, S - 8)
    # dark inner mass so the card reads as dense foliage, not confetti
    core = [pos(2 * math.pi * i / 64, 0.80) for i in range(64)]
    cv.polygon(core, {'rgb': _c255(hexcol('#16260f')), 'a': 255})
    for _ in range(7):
        x0 = cx + r.normal(0, 18)
        a = -math.pi / 2 + r.normal(0, 0.5)
        L = S * (0.18 + 0.12 * r.random())
        cv.polyline(bezier((x0, S - 2), (x0 + math.cos(a) * L * 0.5, S - 2 - L * 0.5),
                           (x0 + math.cos(a) * L, S - 2 + math.sin(a) * L), 8), 3.5, {'rgb': _c255(hexcol('#3a2c20')), 'a': 255})
    leaves = []
    for _ in range(9000):
        a = r.random() * 2 * math.pi
        d = r.random() ** 0.35 * 1.02
        x, y = pos(a, d)
        lit = 0.5 + 0.5 * (-math.sin(a) * 0.6 + math.cos(a) * 0.25)     # top-left lit
        depth = d ** 2 * (0.55 + 0.45 * lit)
        leaves.append((depth, x, y))
    leaves.sort()
    for depth, x, y in leaves:
        L = 8 + 6 * r.random()
        c = greens[r.integers(len(greens))] * (0.75 + 0.4 * r.random())
        light = 0.30 + 0.95 * depth ** 1.3
        a = r.random() * math.pi
        cv.ellipse(x, y, L / 2, L * 0.26, {'rgb': _c255(c * light), 'a': 255}, angle=a, n=12)
        if depth > 0.55 and r.random() < 0.6:
            ca, sa = math.cos(a), math.sin(a)
            cv.polyline([(x - ca * L * 0.42, y - sa * L * 0.42), (x + ca * L * 0.42, y + sa * L * 0.42)], 0.5,
                        {'rgb': _c255(np.minimum(c * light * 1.45, 1))})
    _finish_card(f'{out}/nature/bush_albedo.png', cv)


# =========================================================================== ROCK DETAIL / SNOW COVER
def rock_detail(out, S=512):
    alb, h, rough = granite_maps(S, S, 5601, plates=(3, 3), crack_scale=0.8, lichen=0.45, strata=0.5,
                                 grain_cells=300, moss=0.35)
    save_srgb(f'{out}/nature/rock_detail_albedo.png', alb)
    save_normal(f'{out}/nature/rock_detail_normal.png', height_to_normal(normalize01(h), 10.0))


def snow_cover(out, S=512):
    seed = 5701
    r = rng(seed)
    lumps = spectral_noise(S, S, seed + 1, beta=3.6, fmin=2)
    soft = spectral_noise(S, S, seed + 2, beta=3.0, fmin=8, fmax=90)
    hgt = 0.6 * lumps + 0.2 * soft
    cav = blur(hgt, 6) - blur(hgt, 1.5)
    hn = normalize01(hgt)
    col = lerp(hexcol('#e7ebf0'), hexcol('#f5f6f7'), smoothstep(0.2, 0.85, hn))
    col = lerp(col, hexcol('#d8e1eb'), np.clip(cav * 6, 0, 0.3))
    sp = (rand_field(r, S, S) > 0.996).astype(np.float32)
    col = np.minimum(col + 0.05 * sp[..., None], srgb_to_linear(np.float32(0.96)))
    save_srgb(f'{out}/nature/snow_cover_albedo.png', col)
    save_normal(f'{out}/nature/snow_cover_normal.png', height_to_normal(hgt, 3.0))


TEXTURES = {
    'bark': bark,
    'birch_bark': birch_bark,
    'pine_needles': pine_needles,
    'leaves': leaves,
    'grass_blades': grass_blades,
    'bush': bush,
    'rock_detail': rock_detail,
    'snow_cover': snow_cover,
}
