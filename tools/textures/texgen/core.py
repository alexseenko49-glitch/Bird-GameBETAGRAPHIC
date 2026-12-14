"""Core helpers for the BIRD GAME procedural texture generator.

Everything here is numpy + Pillow only.  All noise functions are *periodic* on the
image torus (integer frequencies / wrapped distances), so every map built from them
tiles seamlessly.
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

# --------------------------------------------------------------------------- colour

def srgb_to_linear(c):
    c = np.asarray(c, dtype=np.float32)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4).astype(np.float32)


def linear_to_srgb(c):
    c = np.clip(np.asarray(c, dtype=np.float32), 0.0, 1.0)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1.0 / 2.4) - 0.055).astype(np.float32)


def hexcol(s):
    """'#rrggbb' -> linear RGB float array."""
    s = s.lstrip('#')
    v = np.array([int(s[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], dtype=np.float32)
    return srgb_to_linear(v)


def lerp(a, b, t):
    t = np.asarray(t, dtype=np.float32)
    if np.ndim(t) == 2 and (np.ndim(a) >= 1 or np.ndim(b) >= 1):
        t = t[..., None]
    return a + (b - a) * t


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def ramp(t, stops):
    """Colour ramp. stops = [(pos, linear_rgb), ...] sorted by pos. t: HxW -> HxWx3."""
    t = np.asarray(t, dtype=np.float32)
    out = np.zeros(t.shape + (3,), np.float32)
    out[:] = stops[0][1]
    for (p0, c0), (p1, c1) in zip(stops[:-1], stops[1:]):
        k = np.clip((t - p0) / max(p1 - p0, 1e-6), 0.0, 1.0)[..., None]
        m = (t >= p0)[..., None]
        out = np.where(m, c0 + (c1 - c0) * k, out)
    return out


def normalize01(a, lo_pct=0.5, hi_pct=99.5):
    lo, hi = np.percentile(a, [lo_pct, hi_pct])
    return np.clip((a - lo) / max(hi - lo, 1e-8), 0.0, 1.0).astype(np.float32)


# --------------------------------------------------------------------------- HD mode
# K = raster scale. Generators always work in *logical* (base) pixel units; with K=2 every core
# function returns rasters K times larger, distances/sigmas/strengths are scaled accordingly and
# noise spectra keep the base coefficients (same layout) plus new, finer octaves. Output files get
# the suffix '@hd' (e.g. grass_albedo@hd.png).
K = 1
HD_SKIP = ('_roughness',)
HD_PNG = ('_normal',)          # @hd files that stay lossless PNG
HD_JPEG_Q = 93     # maps the engine does not read are not written in HD mode


def grid(h, w):
    """(Y, X) float coordinate grids in logical pixel units for an h x w logical image."""
    Y, X = np.mgrid[0:h * K, 0:w * K].astype(np.float32)
    return Y / K, X / K


def rand_field(r, h, w):
    return r.random((h * K, w * K))


def _spec_random(seed, shape, as32):
    r = rng(seed)
    if as32:
        return r.standard_normal(shape).astype(np.float32) + 1j * r.standard_normal(shape).astype(np.float32)
    return r.standard_normal(shape) + 1j * r.standard_normal(shape)


def _spectrum(seed, h, w, as32):
    """Random complex rfft2 coefficients for a logical h x w image at raster scale K.
    Low frequencies are identical to the K=1 draw, so the HD map has the same layout."""
    base = _spec_random(seed, (h, w // 2 + 1), as32)
    if K == 1:
        return base
    H, Wc = h * K, w * K // 2 + 1
    big = _spec_random(seed + 7919, (H, Wc), as32)
    hp = h // 2
    big[:hp, :base.shape[1]] = base[:hp]
    big[H - (h - hp):, :base.shape[1]] = base[hp:]
    return big


# --------------------------------------------------------------------------- noise

def rng(seed):
    return np.random.default_rng(seed)


def _freq_grid(h, w):
    ky = np.fft.fftfreq(h, 1.0 / h).astype(np.float32)     # integer cycles / image
    kx = np.fft.rfftfreq(w, 1.0 / w).astype(np.float32)
    KX, KY = np.meshgrid(kx, ky)
    s = float(max(h, w))
    # cycles per 'S' pixels so non-square images keep isotropic features
    return KX * s / w, KY * s / h


def spectral_noise(h, w, seed, beta=2.0, fmin=1.0, fmax=None, stretch=(1.0, 1.0), angle=0.0,
                   low_gain=1.0):
    return _spectral_noise(h, w, seed, beta, fmin, fmax, stretch, angle, low_gain)


def _spectral_noise(h, w, seed, beta=2.0, fmin=1.0, fmax=None, stretch=(1.0, 1.0), angle=0.0,
                    low_gain=1.0):
    lh, lw = h, w
    h, w = h * K, w * K
    """Periodic power-law (1/f^beta) noise by spectral synthesis. Zero mean, unit std.

    stretch=(sx, sy) > 1 compresses frequencies along that axis -> features elongated
    along the *other* axis, e.g. stretch=(1, 4) gives vertical streaks... (sx scales x freq).
    low_gain scales the amplitude of the lowest octave (f<2*fmin) to control macro content.
    """
    fx, fy = _freq_grid(h, w)
    if angle:
        ca, sa = math.cos(angle), math.sin(angle)
        fx, fy = fx * ca - fy * sa, fx * sa + fy * ca
    fx = fx * stretch[0]
    fy = fy * stretch[1]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1.0
    amp = np.power(f, -beta / 2.0)
    amp[f < fmin] = 0.0
    if low_gain != 1.0:
        amp = np.where(f < 2 * fmin, amp * low_gain, amp)
    if fmax is not None:
        amp *= np.exp(-np.square(np.maximum(f - fmax, 0) / (0.35 * fmax)))
    amp[0, 0] = 0.0
    spec = _spectrum(seed, lh, lw, True) * amp
    out = np.fft.irfft2(spec, s=(h, w)).astype(np.float32)
    out -= out.mean()
    sd = out.std()
    return out / (sd if sd > 0 else 1.0)


def band_noise(h, w, seed, f0, f1, stretch=(1.0, 1.0), angle=0.0):
    """Flat-spectrum band-limited periodic noise between f0..f1 cycles. unit std."""
    lh, lw = h, w
    h, w = h * K, w * K
    fx, fy = _freq_grid(h, w)
    if angle:
        ca, sa = math.cos(angle), math.sin(angle)
        fx, fy = fx * ca - fy * sa, fx * sa + fy * ca
    f = np.sqrt((fx * stretch[0]) ** 2 + (fy * stretch[1]) ** 2)
    amp = smoothstep(f0 * 0.8, f0, f) * (1.0 - smoothstep(f1, f1 * 1.25, f))
    amp[0, 0] = 0
    spec = _spectrum(seed, lh, lw, False) * amp
    out = np.fft.irfft2(spec, s=(h, w)).astype(np.float32)
    out -= out.mean()
    return out / max(out.std(), 1e-8)


def ridged(h, w, seed, octaves=5, f0=4.0, lac=2.0, gain=0.5, stretch=(1.0, 1.0), angle=0.0):
    """Ridged multifractal built from band-limited periodic noise. ~0..1"""
    total = np.zeros((h * K, w * K), np.float32)
    a, f, norm = 1.0, f0, 0.0
    prev = np.ones((h * K, w * K), np.float32)
    for o in range(octaves):
        n = band_noise(h, w, seed + 101 * o, f, f * lac, stretch, angle)
        r = 1.0 - np.abs(n) / 2.2
        r = np.clip(r, 0, 1) ** 2
        total += r * a * (0.5 + 0.5 * prev)
        prev = r
        norm += a
        a *= gain
        f *= lac
    return total / norm


def blur(img, sigma, wrap=True):
    """Gaussian blur via FFT (periodic). img HxW or HxWxC."""
    if sigma <= 0:
        return img
    sigma = sigma * K
    img = np.asarray(img, np.float32)
    h, w = img.shape[:2]
    if not wrap:
        p = int(3 * sigma) + 1
        pads = ((p, p), (p, p)) + (((0, 0),) if img.ndim == 3 else ())
        return blur(np.pad(img, pads, mode='edge'), sigma / K, True)[p:-p, p:-p]
    ky = np.fft.fftfreq(h).astype(np.float32)
    kx = np.fft.rfftfreq(w).astype(np.float32)
    KX, KY = np.meshgrid(kx, ky)
    g = np.exp(-2 * (math.pi ** 2) * sigma * sigma * (KX * KX + KY * KY))
    if img.ndim == 3:
        out = np.empty_like(img)
        for c in range(img.shape[2]):
            out[..., c] = np.fft.irfft2(np.fft.rfft2(img[..., c]) * g, s=(h, w))
        return out
    return np.fft.irfft2(np.fft.rfft2(img) * g, s=(h, w)).astype(np.float32)


def blur_aniso(img, sx, sy):
    sx, sy = sx * K, sy * K
    h, w = img.shape[:2]
    ky = np.fft.fftfreq(h).astype(np.float32)
    kx = np.fft.rfftfreq(w).astype(np.float32)
    KX, KY = np.meshgrid(kx, ky)
    g = np.exp(-2 * (math.pi ** 2) * (sx * sx * KX * KX + sy * sy * KY * KY))
    return np.fft.irfft2(np.fft.rfft2(img) * g, s=(h, w)).astype(np.float32)


def worley(h, w, nx, ny, seed, jitter=0.9, scale=(1.0, 1.0), radius=1):
    """Periodic Worley / Voronoi on an nx x ny jittered grid.

    Returns dict: f1, f2 (pixel distances), id (cell index of nearest), vx, vy (vector
    from feature point to pixel, pixels), px, py (feature point position in pixels).
    scale=(sx, sy) weights distances (anisotropic cells).
    """
    r = rng(seed)
    pts = (r.random((ny, nx, 2)) - 0.5) * jitter + 0.5
    h, w = h * K, w * K
    cw, ch = w / nx, h / ny
    ys = (np.arange(h, dtype=np.float32) + 0.5) / ch
    xs = (np.arange(w, dtype=np.float32) + 0.5) / cw
    X, Y = np.meshgrid(xs, ys)
    cx = np.floor(X).astype(np.int32)
    cy = np.floor(Y).astype(np.int32)
    f1 = np.full((h, w), np.inf, np.float32)
    f2 = np.full((h, w), np.inf, np.float32)
    ids = np.zeros((h, w), np.int32)
    vx = np.zeros((h, w), np.float32)
    vy = np.zeros((h, w), np.float32)
    for dy in range(-radius, radius + 1):
        for dx in range(-radius, radius + 1):
            ncx = cx + dx
            ncy = cy + dy
            ix = ncx % nx
            iy = ncy % ny
            px = ncx + pts[iy, ix, 0]
            py = ncy + pts[iy, ix, 1]
            ddx = (X - px) * cw
            ddy = (Y - py) * ch
            d = np.sqrt((ddx * scale[0]) ** 2 + (ddy * scale[1]) ** 2)
            closer = d < f1
            f2 = np.where(closer, f1, np.minimum(f2, d))
            f1 = np.where(closer, d, f1)
            ids = np.where(closer, iy * nx + ix, ids)
            vx = np.where(closer, ddx, vx)
            vy = np.where(closer, ddy, vy)
    if K != 1:     # distances in logical pixels
        f1, f2, vx, vy = f1 / K, f2 / K, vx / K, vy / K
    return {'f1': f1, 'f2': f2, 'id': ids, 'vx': vx, 'vy': vy}


def cell_random(ids, seed, n=None):
    """Random value 0..1 per Worley cell id."""
    n = int(ids.max()) + 1 if n is None else n
    vals = rng(seed).random(n).astype(np.float32)
    return vals[ids]


def warp(img, dx, dy):
    """Bilinear wrapped resample: out(x,y) = img(x+dx, y+dy). dx/dy in pixels."""
    h, w = img.shape[:2]
    Y, X = np.mgrid[0:h, 0:w].astype(np.float32)
    x = X + dx * K
    y = Y + dy * K
    x0 = np.floor(x)
    y0 = np.floor(y)
    fx = x - x0
    fy = y - y0
    x0 = x0.astype(np.int64) % w
    y0 = y0.astype(np.int64) % h
    x1 = (x0 + 1) % w
    y1 = (y0 + 1) % h
    if img.ndim == 3:
        fx = fx[..., None]
        fy = fy[..., None]
    a = img[y0, x0]
    b = img[y0, x1]
    c = img[y1, x0]
    d = img[y1, x1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


# --------------------------------------------------------------------------- maps

def height_to_normal(hgt, strength=1.0):
    """Tangent-space normal map from a periodic height map (OpenGL convention: +X right,
    +Y = towards the TOP of the image, i.e. bumps appear lit from above).  `strength`
    multiplies the slope measured in height-units per pixel.  Returns HxWx3 in 0..1."""
    h = np.asarray(hgt, np.float32)
    strength = strength * K
    # Sobel with wrap
    def sh(a, oy, ox):
        return np.roll(np.roll(a, oy, axis=0), ox, axis=1)
    gx = (sh(h, 1, -1) + 2 * sh(h, 0, -1) + sh(h, -1, -1) - sh(h, 1, 1) - 2 * sh(h, 0, 1) - sh(h, -1, 1)) / 8.0
    gy = (sh(h, -1, 1) + 2 * sh(h, -1, 0) + sh(h, -1, -1) - sh(h, 1, 1) - 2 * sh(h, 1, 0) - sh(h, 1, -1)) / 8.0
    # gx = dh/dx (x right), gy = dh/dy_img (y down)
    nx = -gx * strength
    ny = gy * strength          # green = up in image
    nz = np.ones_like(h)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    n = np.stack([nx / l, ny / l, nz / l], axis=-1)
    return n * 0.5 + 0.5


def combine_normals(n1, n2):
    """Whiteout blend of two normal maps (0..1 encoded)."""
    a = n1 * 2 - 1
    b = n2 * 2 - 1
    n = np.stack([a[..., 0] + b[..., 0], a[..., 1] + b[..., 1], a[..., 2] * b[..., 2]], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * 0.5 + 0.5


def ambient_occlusion(hgt, radius=8.0, strength=1.0):
    """Cheap cavity/AO term: how much lower than its blurred neighbourhood a pixel is."""
    d = blur(hgt, radius) - hgt
    return np.clip(1.0 - np.maximum(d, 0) * strength, 0.0, 1.0)


def lambert_preview(albedo_lin, normal01, light=(-0.5, 0.6, 0.62)):
    l = np.array(light, np.float32)
    l /= np.linalg.norm(l)
    n = normal01 * 2 - 1
    ndl = np.clip((n * l).sum(-1), 0, 1)
    return albedo_lin * (0.25 + 0.95 * ndl)[..., None]


# --------------------------------------------------------------------------- cut-out helpers

def dilate_color(rgb, alpha, iters=(1, 2, 4, 8, 16, 32, 64)):
    """Fill RGB of transparent pixels with nearby opaque colours (avoids dark mip halos)."""
    a = (alpha > 0.02).astype(np.float32)
    out = rgb.copy()
    filled = a > 0
    prem = rgb * a[..., None]
    for s in iters:
        ba = blur(a, s, wrap=False)
        bc = blur(prem, s, wrap=False)
        ok = (ba > 1e-3) & ~filled
        out[ok] = bc[ok] / ba[ok][..., None]
        filled |= ok
    if (~filled).any():
        out[~filled] = (prem.sum((0, 1)) / max(a.sum(), 1))
    return out


# --------------------------------------------------------------------------- PIL drawing

def supersample_canvas(w, h, ss, mode='L', fill=0):
    return Image.new(mode, (w * ss, h * ss), fill)


def pil_to_np(img):
    return np.asarray(img, dtype=np.float32) / 255.0


def wrapped_offsets(x0, y0, x1, y1, W, H):
    """Offsets (ox, oy) needed to draw a shape with bbox (x0,y0,x1,y1) seamlessly on a WxH torus."""
    oxs = [0]
    oys = [0]
    if x0 < 0:
        oxs.append(W)
    if x1 >= W:
        oxs.append(-W)
    if y0 < 0:
        oys.append(H)
    if y1 >= H:
        oys.append(-H)
    return [(ox, oy) for ox in oxs for oy in oys]


def poisson_points(w, h, r, seed, k=20, wrap=True, max_points=200000):
    """Bridson Poisson-disc sampling on a (wrapped) rectangle. Returns Nx2 float array."""
    rg = rng(seed)
    cell = r / math.sqrt(2)
    gw, gh = int(math.ceil(w / cell)), int(math.ceil(h / cell))
    grid = -np.ones((gh, gw), np.int64)
    pts = []
    active = []
    p0 = rg.random(2) * (w, h)
    pts.append(p0)
    active.append(0)
    grid[int(p0[1] / cell) % gh, int(p0[0] / cell) % gw] = 0
    r2 = r * r
    while active and len(pts) < max_points:
        i = active[rg.integers(len(active))]
        base = pts[i]
        found = False
        ang = rg.random(k) * 2 * math.pi
        rad = r * (1 + rg.random(k))
        for a, rr in zip(ang, rad):
            q = base + rr * np.array([math.cos(a), math.sin(a)])
            if wrap:
                q = np.array([q[0] % w, q[1] % h])
            elif not (0 <= q[0] < w and 0 <= q[1] < h):
                continue
            gx, gy = int(q[0] / cell), int(q[1] / cell)
            ok = True
            for yy in range(gy - 2, gy + 3):
                for xx in range(gx - 2, gx + 3):
                    if wrap:
                        j = grid[yy % gh, xx % gw]
                    else:
                        if not (0 <= yy < gh and 0 <= xx < gw):
                            continue
                        j = grid[yy, xx]
                    if j >= 0:
                        d = pts[j] - q
                        if wrap:
                            d[0] = (d[0] + w / 2) % w - w / 2
                            d[1] = (d[1] + h / 2) % h - h / 2
                        if d[0] * d[0] + d[1] * d[1] < r2:
                            ok = False
                            break
                if not ok:
                    break
            if ok:
                pts.append(q)
                active.append(len(pts) - 1)
                grid[gy % gh, gx % gw] = len(pts) - 1
                found = True
                break
        if not found:
            active.remove(i)
    return np.array(pts, np.float32)


# --------------------------------------------------------------------------- IO

def _ensure_dir(path):
    d = os.path.dirname(path)
    if d:
        os.makedirs(d, exist_ok=True)


def _q8(a):
    return (np.clip(a, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8)


def save_srgb(path, lin_rgb, alpha=None):
    """Save linear-RGB float image as sRGB PNG (optionally with alpha)."""
    rgb = _q8(linear_to_srgb(lin_rgb))
    if alpha is not None:
        img = Image.fromarray(np.dstack([rgb, _q8(alpha)]), 'RGBA')
    else:
        img = Image.fromarray(rgb, 'RGB')
    _save(img, path)


def save_raw_rgb(path, rgb01, alpha=None):
    rgb = _q8(rgb01)
    if alpha is not None:
        img = Image.fromarray(np.dstack([rgb, _q8(alpha)]), 'RGBA')
    else:
        img = Image.fromarray(rgb, 'RGB')
    _save(img, path)


def save_gray(path, g01, as_rgb=False, alpha=None):
    g = _q8(g01)
    if alpha is not None:
        img = Image.fromarray(np.dstack([g, g, g, _q8(alpha)]), 'RGBA')
    elif as_rgb:
        img = Image.fromarray(np.dstack([g, g, g]), 'RGB')
    else:
        img = Image.fromarray(g, 'L')
    _save(img, path)


def save_normal(path, n01):
    _save(Image.fromarray(_q8(n01), 'RGB'), path)


def save_image(path, img):
    _save(img, path)


def _save(img, path):
    if K != 1:
        if any(t in path for t in HD_SKIP):
            return
        path = path[:-4] + '@hd' + path[-4:]
        if img.mode in ('RGB', 'L') and not any(t in path for t in HD_PNG):
            # Opaque colour/grey @hd maps: JPEG (4:4:4) keeps the Extreme set within its size budget.
            # AssetManager looks for <name>@hd.png first, then <name>@hd.jpg (content-sniffed loader).
            if os.path.exists(path):
                os.remove(path)
            path = path[:-4] + '.jpg'
            _ensure_dir(path)
            img.save(path, format='JPEG', quality=HD_JPEG_Q, subsampling=0, optimize=True)
            return
    _ensure_dir(path)
    img.save(path, format='PNG', optimize=True, compress_level=9)
