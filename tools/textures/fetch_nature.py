#!/usr/bin/env python3
"""BIRD GAME - fetch and process CC0 photo-scanned nature materials (Poly Haven, ambientCG).

Raw downloads go to a cache OUTSIDE the repo (default ~/.cache/birdgame_nature_raw). Only processed files are
written to assets/nature/{ground,rock,bark,foliage}/ and the source list to assets/nature/SOURCES.json.
Re-running is repeatable: same sources, same processing, fixed seeds for the twig builder.

Usage:
    python3 tools/textures/fetch_nature.py                    # everything
    python3 tools/textures/fetch_nature.py --group temperate  # temperate-forest sets only
    python3 tools/textures/fetch_nature.py --only spruce      # sets whose name contains 'spruce'
    python3 tools/textures/fetch_nature.py --list

Surface sets  <kind>/<name>_albedo.jpg   sRGB albedo, calibrated to a physical mean (linear), seamless
              <kind>/<name>_normal.jpg   tangent space, OpenGL convention (+Y up), from the scan's nor_gl / NormalGL
              <kind>/<name>_orm.jpg      R = ambient occlusion, G = roughness, B = height (0..1, normalised)
Foliage       foliage/<name>_albedo.png  RGBA, colour dilated under alpha
              foliage/<name>_normal.png  RGB tangent normal (OpenGL)
              foliage/<name>_trans.png   L, transmission strength (thin lit leaf = bright); tint with albedo in the shader
"""
import argparse
import io
import json
import math
import os
import sys
import urllib.request
import zipfile

import numpy as np
from PIL import Image, ImageDraw, ImageFile, ImageFilter

ImageFile.MAXBLOCK = 1 << 26     # large optimized JPEGs

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
OUT = os.path.join(ROOT, 'assets', 'nature')
UA = 'GameAssetFetcher/1.0'
RAW = os.environ.get('BIRDGAME_NATURE_RAW', os.path.join(os.path.expanduser('~'), '.cache', 'birdgame_nature_raw'))
CC0 = 'CC0-1.0'
SOURCES = {}

# --------------------------------------------------------------------------- manifest
# Surface sets: name -> (kind, source, id, res, target linear mean albedo, options)
#   source 'ph' = Poly Haven texture, 'phm:<prefix>' = map prefix of a Poly Haven model, 'acg' = ambientCG material
S = {
    # ---- temperate forest (delivered first)
    'forest_floor':        ('ground', 'ph', 'forest_leaves_04', 2048, 0.085, {}),
    'mossy_ground':        ('ground', 'ph', 'forest_leaves_02', 2048, 0.075, {}),
    'short_grass':         ('ground', 'ph', 'leafy_grass', 2048, 0.08, {}),
    'dirt_path':           ('ground', 'ph', 'forest_ground_04', 2048, 0.12, {}),
    'mud':                 ('ground', 'ph', 'mud_forest', 1024, 0.07, {}),
    'gravel':              ('ground', 'ph', 'gravel_ground_01', 1024, 0.20, {'wb': 0.4}),
    'dry_grass':           ('ground', 'ph', 'withered_grass', 1024, 0.18, {}),
    'autumn_leaves':       ('ground', 'ph', 'dry_decay_leaves', 1024, 0.12, {}),
    'granite_cliff':       ('rock', 'ph', 'rock_face', 2048, 0.25, {'wb': 0.8}),
    'mossy_rock':          ('rock', 'ph', 'mossy_rock', 2048, 0.12, {}),
    'spruce':              ('bark', 'phm:bark', 'fir_tree_01', 2048, 0.10, {}),
    'pine':                ('bark', 'ph', 'pine_bark', 1024, 0.11, {}),
    'birch':               ('bark', 'acg', 'Bark009', 1024, 0.45, {}),
    'oak':                 ('bark', 'ph', 'jolcham_oak_bark_01', 2048, 0.12, {}),
    'maple':               ('bark', 'ph', 'trident_maple_bark', 1024, 0.15, {}),
    # ---- other biomes
    'fresh_snow':          ('ground', 'ph', 'snow_02', 1024, 0.80, {'wb': 0.8}),
    'old_snow':            ('ground', 'ph', 'snow_01', 1024, 0.65, {'wb': 0.5}),
    'sand_beach':          ('ground', 'ph', 'coast_sand_01', 1024, 0.35, {}),
    'wet_sand':            ('ground', 'ph', 'damp_beach_sand', 1024, 0.18, {}),
    'red_sand':            ('ground', 'ph', 'red_sand', 1024, 0.28, {}),
    'cracked_earth':       ('ground', 'ph', 'mud_cracked_dry_03', 1024, 0.30, {}),
    'volcanic_ash':        ('ground', 'ph', 'moon_01', 1024, 0.05, {'wb': 1.0, 'sat': 0.3}),
    'lava_rock':           ('ground', 'ph', 'dark_rock', 1024, 0.06, {'wb': 0.6}),
    'savanna_soil':        ('ground', 'ph', 'red_laterite_soil_stones', 1024, 0.22, {}),
    'coral_sand':          ('ground', 'ph', 'coral_gravel', 1024, 0.50, {}),
    'red_sandstone':       ('rock', 'ph', 'cliff_side', 2048, 0.25, {}),
    'basalt':              ('rock', 'ph', 'dark_rock_02', 1024, 0.07, {'wb': 0.6}),
    'limestone':           ('rock', 'ph', 'rock_boulder_dry', 1024, 0.45, {'wb': 0.5}),
    'palm':                ('bark', 'ph', 'palm_bark', 1024, 0.15, {}),
    'acacia':              ('bark', 'ph', 'fever_tree_bark', 1024, 0.20, {}),
    'burnt':               ('bark', 'ph', 'knotted_pine_bark', 1024, 0.03, {'char': True}),
}
TEMPERATE_SURF = ['forest_floor', 'mossy_ground', 'short_grass', 'dirt_path', 'mud', 'gravel', 'dry_grass',
                  'granite_cliff', 'mossy_rock', 'spruce', 'pine', 'birch', 'oak', 'maple']

# Foliage: name -> (builder, args, target linear mean albedo)
F = {
    'spruce_needles':  ('model', dict(id='fir_tree_01', prefix='twig'), 0.06),
    'pine_needles':    ('model', dict(id='pine_tree_01', prefix='twig'), 0.065),
    'fern':            ('model', dict(id='fern_02', prefix=''), 0.07),
    'grass_green':     ('model', dict(id='grass_medium_01', prefix=''), 0.08),
    'grass_golden':    ('model', dict(id='grass_medium_01', prefix='', diff='dry_diff'), 0.24),
    'birch_leaves':    ('twig', dict(acg='LeafSet014', bark='Bark009', seed=11, leaves=13, size=0.30, spread=1.05), 0.085),
    'oak_leaves':      ('twig', dict(acg='LeafSet016', bark='Bark012', seed=12, leaves=11, size=0.36, spread=0.95), 0.075),
    'maple_green':     ('twig', dict(acg='LeafSet025', bark='Bark004', seed=13, leaves=9, size=0.42, spread=1.0), 0.085),
    'maple_autumn':    ('twig', dict(acg='LeafSet028', bark='Bark004', seed=14, leaves=9, size=0.40, spread=1.0), 0.12),
    'wild_flowers':    ('pack', dict(ids=['celandine_01', 'dandelion_01', 'flower_gazania', 'flower_ursinia']), 0.12),
    'grass_dune':      ('model', dict(id='grass_medium_02', prefix='', sat=0.55), 0.20),
    'palm_frond':      ('frond', dict(acg='LeafSet013', seed=21), 0.09),
    'acacia':          ('model', dict(id='tree_small_02', prefix='leaves'), 0.08),
    'lavender':        ('lavender', dict(acg='LeafSet013', flowers='flower_heliophila', seed=31), 0.12),
}
TEMPERATE_FOL = ['spruce_needles', 'pine_needles', 'fern', 'grass_green', 'birch_leaves', 'oak_leaves',
                 'maple_green', 'wild_flowers']


# --------------------------------------------------------------------------- download + cache
def fetch(url, sub):
    d = os.path.join(RAW, sub)
    os.makedirs(d, exist_ok=True)
    fn = os.path.join(d, url.split('/')[-1].split('?')[-1].replace('file=', ''))
    if not os.path.exists(fn):
        req = urllib.request.Request(url, headers={'User-Agent': UA})
        with urllib.request.urlopen(req, timeout=300) as r:
            data = r.read()
        with open(fn + '.part', 'wb') as f:
            f.write(data)
        os.replace(fn + '.part', fn)
    return fn


def fetch_json(url, name):
    fn = os.path.join(RAW, 'api', name + '.json')
    os.makedirs(os.path.dirname(fn), exist_ok=True)
    if not os.path.exists(fn):
        req = urllib.request.Request(url, headers={'User-Agent': UA})
        with urllib.request.urlopen(req, timeout=120) as r:
            open(fn, 'wb').write(r.read())
    return json.load(open(fn))


def ph_info(pid):
    info = fetch_json(f'https://api.polyhaven.com/info/{pid}', 'ph_info_' + pid)
    files = fetch_json(f'https://api.polyhaven.com/files/{pid}', 'ph_files_' + pid)
    return info, files


def ph_map(files, key, res, fmt='jpg'):
    """Download one Poly Haven map; falls back to lower resolutions/other formats."""
    if key not in files:
        return None
    for r in (res, '2k', '1k'):
        e = files[key].get(r)
        if not e:
            continue
        for f in (fmt, 'jpg', 'png'):
            if f in e:
                return fetch(e[f]['url'], 'polyhaven')
    return None


def note_ph(name, pid, info, kind):
    SOURCES[name] = dict(kind=kind, source='Poly Haven', asset=pid, title=info.get('name', pid),
                         url=f'https://polyhaven.com/a/{pid}', authors=sorted(info.get('authors', {}).keys()),
                         license=CC0, real_size_m=[round(x / 1000.0, 2) for x in info.get('dimensions', [])][:2] or None)


def acg_zip(aid, res='1K'):
    url = f'https://ambientcg.com/get?file={aid}_{res}-JPG.zip'
    fn = fetch(url, 'ambientcg')
    z = zipfile.ZipFile(fn)
    out = {}
    for n in z.namelist():
        for k in ('Color', 'NormalGL', 'Roughness', 'AmbientOcclusion', 'Displacement', 'Opacity'):
            if n.endswith(f'_{k}.jpg') or n.endswith(f'_{k}.png'):
                out[k] = Image.open(io.BytesIO(z.read(n)))
    return out


def note_acg(name, aid, kind):
    SOURCES[name] = dict(kind=kind, source='ambientCG', asset=aid, url=f'https://ambientcg.com/view?id={aid}',
                         authors=['ambientCG (Lennart Demes)'], license=CC0)


# --------------------------------------------------------------------------- image helpers
def s2l(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def l2s(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def arr(im, mode='RGB'):
    return np.asarray(im.convert(mode), np.float32) / 255.0


def load_gray(path_or_im):
    im = Image.open(path_or_im) if isinstance(path_or_im, str) else path_or_im
    a = np.asarray(im, np.float32)
    if a.ndim == 3:
        a = a[..., 0]
    return a / (65535.0 if a.max() > 255 else 255.0)


def resize_wrap(a, n):
    """Resize a tileable HxW(xC) float image to n x n keeping it seamless (wrap padding)."""
    h = a.shape[0]
    p = max(4, h // 64)
    pads = ((p, p), (p, p)) + (((0, 0),) if a.ndim == 3 else ())
    big = np.pad(a, pads, mode='wrap')
    s = n / h
    m = int(round(big.shape[0] * s))
    chans = [big] if a.ndim == 2 else [big[..., c] for c in range(a.shape[2])]
    out = []
    for c in chans:
        im = Image.fromarray(c.astype(np.float32), 'F').resize((m, m), Image.LANCZOS)
        out.append(np.asarray(im))
    r = out[0] if a.ndim == 2 else np.stack(out, -1)
    q = int(round(p * s))
    return r[q:q + n, q:q + n]


def calibrate(srgb, target, wb=0.0, sat=1.0, weight=None):
    """Scale linear albedo so its (weighted) mean luminance equals target; optional partial grey-world white balance
    and saturation scale. Soft shoulder above 0.85 instead of a hard clip."""
    lin = s2l(np.clip(srgb, 0, 1))
    w = np.ones(lin.shape[:2], np.float32) if weight is None else weight
    ws = max(float(w.sum()), 1.0)
    mean = (lin * w[..., None]).reshape(-1, 3).sum(0) / ws
    if wb:
        g = mean.mean()
        lin = lin * (1 - wb + wb * (g / np.maximum(mean, 1e-4)))
    Y = lin @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    if sat != 1.0:
        lin = Y[..., None] + (lin - Y[..., None]) * sat
    ym = float((Y * w).sum() / ws)
    lin = lin * (target / max(ym, 1e-4))
    k = 0.85
    lin = np.where(lin > k, k + (1 - k) * np.tanh((lin - k) / (1 - k)), lin)
    return l2s(lin)


def save_jpg(path, a, q, mode='RGB'):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im = Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8), mode)
    im.save(path, 'JPEG', quality=q, subsampling=0 if q >= 92 else 2, optimize=True)


def save_png(path, a, mode):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8), mode).save(path, 'PNG', optimize=True)


def dilate(rgb, alpha, iters=(1, 2, 4, 8, 16, 32, 64)):
    """Fill RGB under transparent pixels from nearby opaque colour (no dark mip halos)."""
    w = (alpha > 0.5).astype(np.float32)
    acc = rgb * w[..., None]
    for r in iters:
        if w.min() > 0:
            break
        sh_c = np.zeros_like(acc)
        sh_w = np.zeros_like(w)
        for dy, dx in ((r, 0), (-r, 0), (0, r), (0, -r)):
            sh_c += np.roll(np.roll(acc, dy, 0), dx, 1)
            sh_w += np.roll(np.roll(w, dy, 0), dx, 1)
        fill = (w == 0) & (sh_w > 0)
        acc[fill] = sh_c[fill] / sh_w[fill][..., None]
        w = np.where(fill, 1.0, w)
    if w.min() == 0:      # far from any leaf: mean opaque colour
        m = (rgb * (alpha[..., None] > 0.5)).reshape(-1, 3).sum(0) / max(float((alpha > 0.5).sum()), 1.0)
        acc[w == 0] = m
    return np.where(alpha[..., None] > 0.5, rgb, acc)


def height_from(albedo):
    y = albedo.mean(-1)
    b = np.asarray(Image.fromarray(y.astype(np.float32), 'F').filter(ImageFilter.GaussianBlur(3)))
    return y * 0.6 + b * 0.4


def norm01(a):
    lo, hi = np.percentile(a, 0.5), np.percentile(a, 99.5)
    return np.clip((a - lo) / max(hi - lo, 1e-6), 0, 1)


# --------------------------------------------------------------------------- surface sets
def surface(name):
    kind, src, sid, res, target, opt = S[name]
    rk = '2k' if res >= 2048 else '1k'
    if src == 'acg':
        m = acg_zip(sid, '2K' if res >= 2048 else '1K')
        note_acg(name, sid, kind)
        alb = arr(m['Color'])
        nrm = arr(m['NormalGL'])
        rough = load_gray(m['Roughness']) if 'Roughness' in m else np.full(alb.shape[:2], 0.8, np.float32)
        ao = load_gray(m['AmbientOcclusion']) if 'AmbientOcclusion' in m else None
        hgt = load_gray(m['Displacement']) if 'Displacement' in m else None
    else:
        info, files = ph_info(sid)
        note_ph(name, sid, info, kind)
        pre = src.split(':')[1] + '_' if src.startswith('phm:') else ''
        dk = pre + 'diff' if pre else 'Diffuse'
        alb = arr(Image.open(ph_map(files, dk, rk)))
        nrm = arr(Image.open(ph_map(files, pre + 'nor_gl', rk)))
        armp = ph_map(files, pre + 'arm', rk)
        arm = arr(Image.open(armp)) if armp else None
        rough = arm[..., 1] if arm is not None else load_gray(ph_map(files, pre + 'rough' if pre else 'Rough', rk))
        ao = arm[..., 0] if arm is not None else None
        dp = ph_map(files, pre + 'disp' if pre else 'Displacement', rk, 'png')
        hgt = load_gray(dp) if dp else None
    n = res
    alb = resize_wrap(alb, n)
    nrm = resize_wrap(nrm, n)
    rough = resize_wrap(rough, n)
    ao = resize_wrap(ao, n) if ao is not None else np.ones((n, n), np.float32)
    hgt = norm01(resize_wrap(hgt, n)) if hgt is not None else norm01(height_from(alb))
    if opt.get('char'):      # burnt bark: char the ridges, keep the scan's structure
        y = alb.mean(-1, keepdims=True)
        alb = y * np.array([0.9, 0.85, 0.8], np.float32) * (0.4 + 0.6 * hgt[..., None])
        rough = np.clip(rough * 0.8 + 0.15, 0, 1)
    alb = calibrate(alb, target, wb=opt.get('wb', 0.0), sat=opt.get('sat', 1.0))
    # renormalise normals
    v = nrm * 2 - 1
    v /= np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-4)
    nrm = v * 0.5 + 0.5
    d = os.path.join(OUT, kind)
    q = 88 if res >= 2048 else 90
    save_jpg(f'{d}/{name}_albedo.jpg', alb, q)
    save_jpg(f'{d}/{name}_normal.jpg', nrm, q + 2)
    save_jpg(f'{d}/{name}_orm.jpg', np.dstack([ao, rough, hgt]), q)
    SOURCES[name].update(files=[f'{kind}/{name}_{m}.jpg' for m in ('albedo', 'normal', 'orm')], resolution=n,
                         albedo_mean_linear=target)


# --------------------------------------------------------------------------- foliage helpers
def leaf_components(alpha, min_frac=0.002):
    """Connected components of alpha>0.5 on a 256 grid (label propagation). Returns bboxes in full-res pixels."""
    H, W = alpha.shape
    g = 256
    small = np.asarray(Image.fromarray((alpha * 255).astype(np.uint8)).resize((g, g), Image.BOX)) > 100
    lab = np.where(small, np.arange(g * g).reshape(g, g) + 1, 0).astype(np.int64)
    big = g * g + 10
    for _ in range(2000):
        L = np.where(lab > 0, lab, big)
        m = L.copy()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            m = np.minimum(m, np.roll(np.roll(L, dy, 0), dx, 1))
        new = np.where(small, m, 0)
        if np.array_equal(new, lab):
            break
        lab = new
    out = []
    for v in np.unique(lab[lab > 0]):
        ys, xs = np.nonzero(lab == v)
        if len(ys) < min_frac * g * g:
            continue
        sy, sx = H / g, W / g
        out.append((int(xs.min() * sx), int(ys.min() * sy), int((xs.max() + 1) * sx), int((ys.max() + 1) * sy)))
    return out


def rot_normal(nrm, ang):
    """Rotate tangent-space normal xy by ang (radians, image rotation counter-clockwise)."""
    v = nrm * 2 - 1
    c, s = math.cos(ang), math.sin(ang)
    x, y = v[..., 0], v[..., 1]
    return np.dstack([x * c - y * s, x * s + y * c, v[..., 2]]) * 0.5 + 0.5


def extract_leaves(src, max_leaves=12):
    """Cut single leaves out of an ambientCG leaf set; each is rotated to point UP with its stem at the bottom.
    Returns list of (rgba float, normal float)."""
    col, op, nr = arr(src['Color']), load_gray(src['Opacity']), arr(src['NormalGL'])
    leaves = []
    for x0, y0, x1, y1 in leaf_components(op)[:max_leaves]:
        p = 6
        x0, y0, x1, y1 = max(0, x0 - p), max(0, y0 - p), min(op.shape[1], x1 + p), min(op.shape[0], y1 + p)
        a = op[y0:y1, x0:x1]
        ys, xs = np.nonzero(a > 0.5)
        if len(xs) < 50:
            continue
        cx, cy = xs.mean(), ys.mean()
        cov = np.cov(np.stack([xs - cx, ys - cy]))
        ev, evec = np.linalg.eigh(cov)
        ax = evec[:, 1]                       # major axis (x, y)
        ang = math.degrees(math.atan2(ax[1], ax[0]))
        rot = -90 - ang                       # PIL rotate is counter-clockwise; bring major axis to vertical
        rgba = np.dstack([col[y0:y1, x0:x1], a])
        imgs = [Image.fromarray((rgba[..., i] * 255).astype(np.uint8)).rotate(rot, Image.BICUBIC, expand=True) for i in range(4)]
        nimg = [Image.fromarray((nr[y0:y1, x0:x1, i] * 255).astype(np.uint8)).rotate(rot, Image.BICUBIC, expand=True,
                                                                                         fillcolor=128 if i < 2 else 255)
                for i in range(3)]
        R = np.dstack([np.asarray(i, np.float32) / 255 for i in imgs])
        N = rot_normal(np.dstack([np.asarray(i, np.float32) / 255 for i in nimg]), math.radians(rot))
        al = R[..., 3]
        rows = np.nonzero(al.max(1) > 0.5)[0]
        if len(rows) == 0:
            continue
        R, N = R[rows[0]:rows[-1] + 1], N[rows[0]:rows[-1] + 1]
        al = R[..., 3]
        # stem end = the end with the longer thin segment (petiole)
        wid = (al > 0.5).sum(1).astype(np.float32)
        thin = wid < 0.12 * wid.max()
        k = max(3, len(wid) // 5)
        if thin[-k:].sum() < thin[:k].sum():
            R, N = R[::-1], N[::-1]
            N = N.copy()
            N[..., 1] = 1 - N[..., 1]
        leaves.append((R, N))
    return leaves


def paste(dst_c, dst_n, dst_a, leaf, x, y, h, ang, shade=1.0):
    """Paste a leaf (stem at bottom) with its stem base at (x,y), height h px, rotated ang (rad, 0 = up, + = right)."""
    R, N = leaf
    s = h / R.shape[0]
    w = max(2, int(R.shape[1] * s))
    hh = max(2, int(R.shape[0] * s))
    deg = -math.degrees(ang)
    ims = [Image.fromarray((R[..., i] * 255).astype(np.uint8)).resize((w, hh), Image.LANCZOS) for i in range(4)]
    nms = [Image.fromarray((N[..., i] * 255).astype(np.uint8)).resize((w, hh), Image.LANCZOS) for i in range(3)]
    # rotate about the stem base: pad so that the base is the image centre
    pad = hh
    def rp(im, fill):
        c = Image.new('L', (w + 2 * pad, 2 * hh), fill)
        c.paste(im, (pad, 0))
        return c.rotate(deg, Image.BICUBIC, fillcolor=fill)
    ims = [rp(im, 0) for im in ims]
    nms = [rp(im, 128 if i < 2 else 255) for i, im in enumerate(nms)]
    Rr = np.dstack([np.asarray(i, np.float32) / 255 for i in ims])
    Nr = rot_normal(np.dstack([np.asarray(i, np.float32) / 255 for i in nms]), -ang)
    cx, cy = (w + 2 * pad) // 2, hh
    X0, Y0 = int(x - cx), int(y - cy)
    H, W = dst_a.shape
    xa, ya = max(0, X0), max(0, Y0)
    xb, yb = min(W, X0 + Rr.shape[1]), min(H, Y0 + Rr.shape[0])
    if xb <= xa or yb <= ya:
        return
    sub = Rr[ya - Y0:yb - Y0, xa - X0:xb - X0]
    a = sub[..., 3:4]
    dst_c[ya:yb, xa:xb] = sub[..., :3] * shade * a + dst_c[ya:yb, xa:xb] * (1 - a)
    dst_n[ya:yb, xa:xb] = Nr[ya - Y0:yb - Y0, xa - X0:xb - X0] * a + dst_n[ya:yb, xa:xb] * (1 - a)
    dst_a[ya:yb, xa:xb] = a[..., 0] + dst_a[ya:yb, xa:xb] * (1 - a[..., 0])


def stem(dst_c, dst_n, dst_a, pts, w0, w1, bark):
    """Draw a tapered twig along pts with bark colour sampled from a bark scan."""
    H, W = dst_a.shape
    m = Image.new('L', (W, H), 0)
    d = ImageDraw.Draw(m)
    for i in range(len(pts) - 1):
        t = i / (len(pts) - 1)
        d.line([pts[i], pts[i + 1]], fill=255, width=max(2, int(w0 + (w1 - w0) * t)))
    a = np.asarray(m.filter(ImageFilter.GaussianBlur(0.7)), np.float32) / 255
    bk = np.asarray(Image.fromarray((bark * 255).astype(np.uint8)).resize((W, H)), np.float32) / 255
    col = bk * 0.8
    dst_c[:] = col * a[..., None] + dst_c * (1 - a[..., None])
    dst_n[:] = np.array([0.5, 0.5, 1.0]) * a[..., None] + dst_n * (1 - a[..., None])
    dst_a[:] = np.maximum(dst_a, a)


def twig_atlas(leaves, bark, seed, n_leaves, size, spread, N=1024):
    """2x2 atlas of whole twigs built from single scanned leaves (stem base at the bottom centre of each cell)."""
    rr = np.random.default_rng(seed)
    C = np.zeros((N, N, 3), np.float32)
    Nn = np.tile(np.array([0.5, 0.5, 1.0], np.float32), (N, N, 1))
    A = np.zeros((N, N), np.float32)
    cs = N // 2
    for cell in range(4):
        ox, oy = (cell % 2) * cs, (cell // 2) * cs
        c = np.zeros((cs, cs, 3), np.float32)
        nn = np.tile(np.array([0.5, 0.5, 1.0], np.float32), (cs, cs, 1))
        a = np.zeros((cs, cs), np.float32)
        bend = rr.uniform(-0.25, 0.25)
        L = cs * rr.uniform(0.78, 0.9)
        pts = []
        for i in range(25):
            t = i / 24
            pts.append((cs / 2 + math.sin(t * 1.6) * bend * L * 0.35, cs - 4 - t * L))
        stem(c, nn, a, pts, cs * 0.022, cs * 0.008, bark)
        nl = n_leaves - (cell % 2) * 2
        for k in range(nl):
            t = 0.18 + 0.82 * (k + 0.5) / nl
            i = int(t * 24)
            px, py = pts[i]
            side = 1 if k % 2 == 0 else -1
            ang = side * rr.uniform(0.55, 0.95) * spread + bend * 0.5
            if k == nl - 1:
                ang = bend * 0.4
            h = cs * size * rr.uniform(0.75, 1.05) * (0.8 + 0.25 * (1 - abs(t - 0.6)))
            leaf = leaves[rr.integers(len(leaves))]
            paste(c, nn, a, leaf, px, py, h, ang, shade=rr.uniform(0.85, 1.08))
        a[:2] = a[-2:] = 0
        a[:, :2] = a[:, -2:] = 0
        C[oy:oy + cs, ox:ox + cs] = c
        Nn[oy:oy + cs, ox:ox + cs] = nn
        A[oy:oy + cs, ox:ox + cs] = a
    return C, Nn, A


def bark_color(acg_id):
    m = acg_zip(acg_id, '1K')
    return arr(m['Color'])


def model_maps(pid, prefix, diff_key=None):
    info, files = ph_info(pid)
    pre = prefix + '_' if prefix else ''
    dk = diff_key or (pre + 'diff' if pre else 'Diffuse')
    col = arr(Image.open(ph_map(files, dk, '1k')))
    ak = pre + 'alpha' if pre else 'Alpha'
    alpha = load_gray(ph_map(files, ak, '1k', 'png'))
    nrm = arr(Image.open(ph_map(files, pre + 'nor_gl', '1k')))
    return info, col, alpha, nrm


def finish_foliage(name, col, nrm, alpha, target, sat=1.0, note=None):
    n = 1024
    if col.shape[0] != n:
        col = np.asarray(Image.fromarray((col * 255).astype(np.uint8)).resize((n, n), Image.LANCZOS), np.float32) / 255
        nrm = np.asarray(Image.fromarray((nrm * 255).astype(np.uint8)).resize((n, n), Image.LANCZOS), np.float32) / 255
        alpha = np.asarray(Image.fromarray((alpha * 255).astype(np.uint8)).resize((n, n), Image.LANCZOS), np.float32) / 255
    w = (alpha > 0.5).astype(np.float32)
    col = calibrate(col, target, sat=sat, weight=w)
    col = dilate(col, alpha)
    nrm = dilate(nrm, alpha)
    y = s2l(col) @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    trans = np.clip((y / max(target, 1e-3)) ** 0.5 * 0.6, 0, 1) * (alpha > 0.02)
    d = os.path.join(OUT, 'foliage')
    save_png(f'{d}/{name}_albedo.png', np.dstack([col, alpha]), 'RGBA')
    save_png(f'{d}/{name}_normal.png', nrm, 'RGB')
    save_png(f'{d}/{name}_trans.png', trans, 'L')
    SOURCES[name].update(files=[f'foliage/{name}_{m}.png' for m in ('albedo', 'normal', 'trans')], resolution=n,
                         albedo_mean_linear=target)
    if note:
        SOURCES[name]['layout'] = note


def foliage(name):
    kind, a, target = F[name]
    if kind == 'model':
        info, col, alpha, nrm = model_maps(a['id'], a['prefix'], a.get('diff'))
        note_ph(name, a['id'], info, 'foliage')
        finish_foliage(name, col, nrm, alpha, target, sat=a.get('sat', 1.0),
                       note=f"source UV layout of the Poly Haven model '{a['id']}' (use with its glTF or cut cards from it)")
    elif kind == 'twig':
        src = acg_zip(a['acg'], '2K')
        leaves = extract_leaves(src)
        bark = bark_color(a['bark'])
        note_acg(name, a['acg'], 'foliage')
        SOURCES[name]['also'] = [dict(source='ambientCG', asset=a['bark'], url=f"https://ambientcg.com/view?id={a['bark']}",
                                      license=CC0, use='twig bark colour')]
        C, Nn, A = twig_atlas(leaves, bark, a['seed'], a['leaves'], a['size'], a['spread'])
        finish_foliage(name, C, Nn, A, target,
                       note='2x2 atlas of whole twigs (cells 512 px), stem base at the bottom centre of each cell, '
                            f"built from {len(leaves)} single scanned leaves")
    elif kind == 'pack':
        n = 1024
        cs = n // 2
        C = np.zeros((n, n, 3), np.float32)
        Nn = np.tile(np.array([0.5, 0.5, 1.0], np.float32), (n, n, 1))
        A = np.zeros((n, n), np.float32)
        srcs = []
        for i, pid in enumerate(a['ids']):
            info, col, alpha, nrm = model_maps(pid, '')
            srcs.append(dict(source='Poly Haven', asset=pid, url=f'https://polyhaven.com/a/{pid}',
                             authors=sorted(info.get('authors', {}).keys()), license=CC0))
            ox, oy = (i % 2) * cs, (i // 2) * cs
            rs = lambda x, m: np.asarray(Image.fromarray((x * 255).astype(np.uint8), m).resize((cs, cs), Image.LANCZOS), np.float32) / 255
            C[oy:oy + cs, ox:ox + cs] = rs(col, 'RGB')
            Nn[oy:oy + cs, ox:ox + cs] = rs(nrm, 'RGB')
            A[oy:oy + cs, ox:ox + cs] = rs(alpha, 'L')
        SOURCES[name] = dict(kind='foliage', source='Poly Haven', asset='+'.join(a['ids']), license=CC0, parts=srcs,
                             url=srcs[0]['url'], authors=sorted({x for s in srcs for x in s['authors']}))
        finish_foliage(name, C, Nn, A, target,
                       note='2x2 atlas: each cell is the full texture atlas of one Poly Haven flower model, in order ' + ', '.join(a['ids']))
    elif kind == 'frond':
        src = acg_zip(a['acg'], '2K')
        leaves = extract_leaves(src)
        note_acg(name, a['acg'], 'foliage')
        rr = np.random.default_rng(a['seed'])
        n = 1024
        C = np.zeros((n, n, 3), np.float32)
        Nn = np.tile(np.array([0.5, 0.5, 1.0], np.float32), (n, n, 1))
        A = np.zeros((n, n), np.float32)
        rach = np.full((64, 64, 3), [0.42, 0.40, 0.22], np.float32)
        pts = [(n / 2 + 60 * math.sin(t * 1.4) * t, n - 6 - t * (n - 30)) for t in np.linspace(0, 1, 40)]
        stem(C, Nn, A, pts, 14, 3, rach)
        for k in range(46):
            t = 0.08 + 0.9 * k / 46
            i = min(39, int(t * 39))
            px, py = pts[i]
            for side in (-1, 1):
                ang = side * (1.25 - 0.55 * t) + rr.uniform(-0.06, 0.06)
                h = n * 0.30 * (1 - 0.65 * t) * rr.uniform(0.9, 1.05)
                paste(C, Nn, A, leaves[rr.integers(len(leaves))], px, py, h, ang, shade=rr.uniform(0.9, 1.05))
        finish_foliage(name, C, Nn, A, target, note='one pinnate palm frond: rachis base at the bottom centre, tip at the top; '
                                                   'leaflets are single scanned narrow leaves')
    elif kind == 'lavender':
        src = acg_zip(a['acg'], '2K')
        leaves = extract_leaves(src)
        info, fcol, falpha, fnrm = model_maps(a['flowers'], '')
        note_acg(name, a['acg'], 'foliage')
        SOURCES[name]['also'] = [dict(source='Poly Haven', asset=a['flowers'], url=f"https://polyhaven.com/a/{a['flowers']}",
                                      authors=sorted(info.get('authors', {}).keys()), license=CC0,
                                      use='floret colour/shape, hue shifted to lavender violet')]
        # florets: small purple-ish blobs from the flower atlas, hue shifted toward lavender violet
        fl_bb = leaf_components(falpha, min_frac=0.0005)
        flor = []
        for x0, y0, x1, y1 in fl_bb[:40]:
            if (x1 - x0) * (y1 - y0) > 0.02 * falpha.size:
                continue
            c = fcol[y0:y1, x0:x1]
            yy = c.mean(-1, keepdims=True)
            c = yy * np.array([0.78, 0.62, 1.0], np.float32) * 1.15     # lavender hue, keeps the scan's shading
            flor.append((np.dstack([c, falpha[y0:y1, x0:x1]]), fnrm[y0:y1, x0:x1]))
        rr = np.random.default_rng(a['seed'])
        n = 1024
        cs = n // 2
        C = np.zeros((n, n, 3), np.float32)
        Nn = np.tile(np.array([0.5, 0.5, 1.0], np.float32), (n, n, 1))
        A = np.zeros((n, n), np.float32)
        stalk = np.full((64, 64, 3), [0.36, 0.42, 0.30], np.float32)
        for cell in range(4):
            ox, oy = (cell % 2) * cs, (cell // 2) * cs
            c = np.zeros((cs, cs, 3), np.float32)
            nn = np.tile(np.array([0.5, 0.5, 1.0], np.float32), (cs, cs, 1))
            al = np.zeros((cs, cs), np.float32)
            for s_i in range(5):
                bx = cs / 2 + (s_i - 2) * cs * 0.12
                lean = (s_i - 2) * 0.08 + rr.uniform(-0.05, 0.05)
                L = cs * rr.uniform(0.75, 0.92)
                pts = [(bx + math.sin(lean) * L * t, cs - 4 - math.cos(lean) * L * t) for t in np.linspace(0, 1, 20)]
                stem(c, nn, al, pts, 4, 2, stalk)
                for k in range(4):
                    px, py = pts[2 + k * 2]
                    paste(c, nn, al, leaves[rr.integers(len(leaves))], px, py, cs * 0.14, (1 if k % 2 else -1) * 0.5)
                if flor:
                    for k in range(22):
                        t = 0.7 + 0.3 * k / 22
                        px, py = pts[min(19, int(t * 19))]
                        fr = flor[rr.integers(len(flor))]
                        paste(c, nn, al, fr, px + rr.uniform(-6, 6), py + 8, cs * 0.05, rr.uniform(-1.5, 1.5))
            al[:2] = al[-2:] = 0
            al[:, :2] = al[:, -2:] = 0
            C[oy:oy + cs, ox:ox + cs], Nn[oy:oy + cs, ox:ox + cs], A[oy:oy + cs, ox:ox + cs] = c, nn, al
        finish_foliage(name, C, Nn, A, target, note='2x2 atlas of lavender clumps (5 stalks each), base at the bottom centre; '
                                                   'leaves scanned, florets cut from a scanned flower and hue shifted')


# --------------------------------------------------------------------------- main
def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--group', choices=['temperate', 'rest', 'all'], default='all')
    ap.add_argument('--only', action='append')
    ap.add_argument('--list', action='store_true')
    a = ap.parse_args()
    names = [('s', k) for k in S] + [('f', k) for k in F]
    if a.group == 'temperate':
        names = [x for x in names if x[1] in TEMPERATE_SURF + TEMPERATE_FOL]
    elif a.group == 'rest':
        names = [x for x in names if x[1] not in TEMPERATE_SURF + TEMPERATE_FOL]
    if a.only:
        names = [x for x in names if any(o in x[1] for o in a.only)]
    if a.list:
        print('\n'.join(f'{t} {k}' for t, k in names))
        return
    sp = os.path.join(OUT, 'SOURCES.json')
    old = json.load(open(sp)) if os.path.exists(sp) else {}
    old = old.get('sets', old)
    for t, k in names:
        print('...', k, flush=True)
        (surface if t == 's' else foliage)(k)
    old.update(SOURCES)
    os.makedirs(OUT, exist_ok=True)
    with open(sp, 'w') as f:
        json.dump({'license_note': 'All sets are CC0-1.0 (public domain). Processed by tools/textures/fetch_nature.py.',
                   'sets': dict(sorted(old.items()))}, f, indent=1)
    print('done', len(names))


if __name__ == '__main__':
    main()
