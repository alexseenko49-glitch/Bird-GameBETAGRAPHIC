"""Water small-wave normal map, frozen-lake ice, sky cloud cover."""
import math

import numpy as np

from .core import (hexcol, lerp, smoothstep, normalize01, rng, spectral_noise, band_noise, blur,
                   blur_aniso, worley, cell_random, warp, height_to_normal, combine_normals,
                   poisson_points, save_srgb, save_gray, save_normal)
from .canvas import WrapCanvas


def water_normal(out, S=512):
    """Seamless small waves: a longer directional swell mixed with fine capillary ripples."""
    seed = 7001
    big = band_noise(S, S, seed + 1, 3, 9, stretch=(1.0, 2.2), angle=0.35)
    mid = band_noise(S, S, seed + 2, 10, 24, stretch=(1.0, 1.6), angle=-0.4)
    small = spectral_noise(S, S, seed + 3, beta=3.4, fmin=20, fmax=60)
    n1 = height_to_normal(big, 3.0)
    n2 = height_to_normal(0.7 * mid + 0.25 * small, 1.2)
    save_normal(f'{out}/water/water_normal.png', combine_normals(n1, n2))


def ice(out, S=1024):
    """Frozen lake: dark clear ice and milky frosted ice, white cracks, bubbles, snow dust."""
    seed = 7101
    r = rng(seed)
    wx = spectral_noise(S, S, seed + 1, beta=3.2, fmin=2, fmax=12) * 8
    wy = spectral_noise(S, S, seed + 2, beta=3.2, fmin=2, fmax=12) * 8
    cloud = spectral_noise(S, S, seed + 3, beta=3.0, fmin=3, low_gain=0.6)
    frost = smoothstep(-0.4, 1.3, cloud)
    clear = lerp(hexcol('#4e6c80'), hexcol('#6f8ea2'), normalize01(spectral_noise(S, S, seed + 4, beta=2.8, fmin=4)))
    milky = lerp(hexcol('#b4c7d4'), hexcol('#cfdce6'), normalize01(spectral_noise(S, S, seed + 5, beta=2.4, fmin=8)))
    col = lerp(clear, milky, frost)
    # cracks: two scales of warped voronoi edges, partially present; white, with depth halo
    big = worley(S, S, 5, 5, seed + 6, 0.95)
    e1 = warp(big['f2'] - big['f1'], wx, wy)
    sm = worley(S, S, 16, 16, seed + 7, 1.0)
    e2 = warp(sm['f2'] - sm['f1'], wx * 0.5, wy * 0.5)
    m1 = smoothstep(-0.8, 0.2, band_noise(S, S, seed + 8, 2, 6))
    m2 = smoothstep(0.2, 1.0, band_noise(S, S, seed + 9, 3, 9))
    c1 = (1 - smoothstep(0.0, 2.6, e1)) * m1
    c2 = (1 - smoothstep(0.0, 1.5, e2)) * m2 * 0.8
    crack = np.clip(c1 + c2, 0, 1)
    halo = np.clip(blur(crack, 4.0) * 2.0, 0, 1)
    col = lerp(col, col * 0.75 + hexcol('#9fb8c8') * 0.25, halo * 0.6)
    col = lerp(col, hexcol('#eef4f8'), crack * 0.9)
    # trapped air bubbles (clustered, only visible in clear ice)
    cv = WrapCanvas(S, S, ss=2, layers={'b': ('L', 0), 'c': ('L', 0)})
    centers = poisson_points(S, S, 90, seed + 10)
    for cx, cy in centers:
        if r.random() < 0.45:
            continue
        for _ in range(int(r.integers(10, 45))):
            x, y = cx + r.normal(0, 22), cy + r.normal(0, 22)
            rad = 0.8 + r.gamma(1.5, 1.0)
            v = int(120 + 135 * r.random())
            cv.ellipse(x, y, rad, rad * (0.8 + 0.3 * r.random()), {'b': v})
            cv.ellipse(x - rad * 0.2, y - rad * 0.2, rad * 0.55, rad * 0.5, {'c': v})
    ring = np.clip(cv.get('b') - 0.7 * cv.get('c'), 0, 1)
    col = lerp(col, hexcol('#e6eef4'), ring * (1 - frost * 0.7) * 0.85)
    # wind-blown snow dust in streaks
    dust = spectral_noise(S, S, seed + 11, beta=2.6, fmin=4, stretch=(1.0, 3.0), angle=0.3)
    dust = smoothstep(0.9, 2.0, dust + 0.15 * band_noise(S, S, seed + 12, 30, 80))
    col = lerp(col, hexcol('#eef1f4'), dust * 0.9)
    h = 0.5 - 0.25 * crack + 0.12 * dust + 0.02 * spectral_noise(S, S, seed + 13, beta=2.6, fmin=8)
    h = blur(h, 0.7)
    save_srgb(f'{out}/water/ice_albedo.png', col)
    save_normal(f'{out}/water/ice_normal.png', height_to_normal(h, 3.0))


def clouds(out, S=1024):
    """Seamless cumulus/stratocumulus cover, greyscale density (0 = clear sky)."""
    seed = 7201
    wx = spectral_noise(S, S, seed + 1, beta=3.4, fmin=2, fmax=10) * 18
    wy = spectral_noise(S, S, seed + 2, beta=3.4, fmin=2, fmax=10) * 18
    base = spectral_noise(S, S, seed + 3, beta=3.2, fmin=2, low_gain=0.8)
    detail = spectral_noise(S, S, seed + 4, beta=3.0, fmin=6)
    f = warp(base + 0.45 * detail, wx * 0.3, wy * 0.3)
    billow = 1 - np.abs(band_noise(S, S, seed + 5, 10, 24))
    f = f + 0.12 * billow
    d = smoothstep(0.1, 2.1, f) ** 0.85
    d = blur(d, 1.0)
    save_gray(f'{out}/sky/clouds.png', np.clip(d, 0, 1))


TEXTURES = {
    'water/water_normal': water_normal,
    'water/ice': ice,
    'sky/clouds': clouds,
}
