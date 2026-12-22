"""Large rock formations and stone structures (.bgm): signed distance fields with strata, joints and erosion noise, meshed with marching cubes and
textured with the scanned tiling rock sets by box projection. Usage: rocks.py <assets dir> [names]"""
import sys
import numpy as np
from scipy import ndimage
from skimage.measure import marching_cubes
from common import *

def noise(rng, shape, step, f, octaves=3):
    """Smooth 3D noise sampled on the grid; f = feature size in metres."""
    out = np.zeros(shape); amp = 1.0
    for o in range(octaves):
        cells = [max(2, int(np.ceil(n * step / f)) + 3) for n in shape]; g = rng.normal(0, 1, cells); idx = np.meshgrid(*[np.arange(n) * step / f + 1 for n in shape], indexing='ij'); out += amp * ndimage.map_coordinates(g, idx, order=2, mode='nearest'); f /= 2.1; amp *= .5
    return out

def mesh(d, step, org):
    p, f, n, _ = marching_cubes(d, 0, spacing=(step,) * 3); p = p + org; vol = np.einsum('ij,ij->i', p[f[:, 0]], np.cross(p[f[:, 1]], p[f[:, 2]])).sum(); f = f if vol > 0 else f[:, ::-1]
    fn = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]]); n = np.zeros_like(p); [np.add.at(n, f[:, k], fn) for k in range(3)]
    return M(p, norm(n), None, None, f)

def simplify(m, target):
    import fast_simplification
    p, f = m.p.astype(np.float32), m.f.astype(np.int32)
    for agg in (4, 7, 9, 10, 10, 10):   # the first pass stalls on noisy fields: repeat on its own result
        if len(f) <= target * 1.03: break
        p, f = fast_simplification.simplify(p, f, target_reduction=float(1 - target / len(f)), agg=agg)
    p = p.astype(float)
    q = M(p, None, None, None, f); fn = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]]); n = np.zeros_like(q.p)
    for k in range(3): np.add.at(n, f[:, k], fn)
    q.n = norm(n); return q

def boxuv(m, tile):
    """Box projection: each triangle takes its dominant axis, vertices are split between projections."""
    fn = norm(np.cross(m.p[m.f[:, 1]] - m.p[m.f[:, 0]], m.p[m.f[:, 2]] - m.p[m.f[:, 0]])); ax = np.argmax(np.abs(fn) * np.array([1, .8, 1]), 1); out = []
    for a in range(3):
        f = m.f[ax == a]
        if not len(f): continue
        q = compact(M(m.p, m.n, None, m.c, f)); u, v = {0: (2, 1), 1: (0, 2), 2: (0, 1)}[a]; q.uv = np.stack([q.p[:, u], -q.p[:, v]], 1) / tile + a * .37; out.append(q)
    return merge(out)

def occl(m, d, step, org, r):
    """Occlusion from the distance field: how much rock surrounds a point pushed off the surface."""
    o = np.zeros(len(m.p))
    for k in (1, 2, 3): q = (m.p + m.n * r * k / 3 - org) / step; o += np.clip((r * k / 3 - ndimage.map_coordinates(d, q.T, order=1, mode='nearest')) / (r * k / 3), 0, 1) / 3
    m.c = np.tile(np.clip(1.05 - o * .75, .35, 1)[:, None], (1, 3)); m.c *= np.clip(.6 + .4 * np.maximum(m.p[:, 1:2], 0) / .6, .6, 1); return m

SETS = {'sandstone': 'red_sandstone', 'limestone': 'limestone', 'basalt': 'basalt', 'granite': 'granite_cliff', 'lava': 'basalt'}
def field(kind, form, size, rng, res):
    """Distance field of a formation; size = (x, y, z) metres. The base is cut flat below the ground."""
    sx, sy, sz = size; pad = 1.2; step = max(size) / res; org = np.array([-sx / 2 - pad, -1.2, -sz / 2 - pad]); shape = [int((s + 2 * pad) / step) for s in (sx, sy, sz)]
    X, Y, Z = np.meshgrid(*[o + np.arange(n) * step for o, n in zip(org, shape)], indexing='ij'); big = noise(rng, shape, step, max(size) * .33, 2); sm = noise(rng, shape, step, max(size) * .09, 3)
    if form == 'cliff':
        d = np.maximum(np.maximum(np.abs(X) - sx * .42, np.abs(Z) - sz * .34), Y - sy * (.86 + .06 * big)) + big * sz * .07 + sm * sz * .02; d = np.maximum(d, (Z - sz * .30) + (Y / sy) * sz * .22)
    elif form == 'boulder': d = (np.sqrt((X / sx) ** 2 + ((Y - sy * .36) / sy) ** 2 + (Z / sz) ** 2) - .47) * min(size) + big * min(size) * .055 + sm * min(size) * .012
    elif form == 'pillar': r = np.hypot(X, Z); d = r - sx * (.34 - .10 * (Y / sy) + .09 * np.sin(Y / sy * 7 + 1)) + big * sx * .05 + sm * sx * .018; d = np.maximum(d, Y - sy * (.95 + .02 * big))
    elif form == 'arch':
        a = np.arctan2(Y + sy * .05, X); R = sx * .36; r = np.hypot(X, (Y + sy * .05) * R / (sy * .72)); t = sz * (.27 + .16 * np.abs(np.cos(a)) ** 2); d = np.hypot(np.abs(r - R) / 1.25, Z) - t + big * sz * .07 + sm * sz * .022
    if kind in ('sandstone', 'limestone'):
        # strata: hard and soft beds, harder ones stand out; vertical joints split them into blocks
        lv = Y + big * .25; bed = 0
        for th, amp in ((1.55, .20), (.52, .075)): k = lv / th; h = np.sin(np.floor(k) * 12.9898) * 43758.5; h = h - np.floor(h); e = np.minimum(k % 1, 1 - k % 1); bed = bed + amp * (h - .5) * 2 + amp * .8 * np.exp(-(e / .07) ** 2)
        k = .55 if kind == 'limestone' else 1.0; d = d + bed * k * min(1, max(size) / 7)
    if kind in ('sandstone', 'granite', 'limestone') and form == 'cliff':
        jn = np.abs(np.sin((X + big * .8) * 1.35 + np.sin(Y * .5))) ; d = d + .28 * np.exp(-(jn / .10) ** 2)
    if kind == 'lava': d = d + .10 * np.abs(noise(rng, shape, step, .8, 2)) - .05
    return d, step, org, Y

def columns(rng, size, step=1.0):
    """Basalt columns: hexagonal prisms with uneven tops, slightly leaning, broken heads."""
    sx, sy, sz = size; r = .44 * step; ms = []; rows = int(sz / (r * 1.5)); cols = int(sx / (r * 1.732))
    for j in range(rows):
        for i in range(cols):
            x = (i + (j % 2) * .5) * r * 1.732 - sx / 2; z = j * r * 1.5 - sz / 2; e = 1 - (abs(x) / (sx * .52)) ** 3; h = sy * np.clip(.35 + .65 * (1 - j / rows) ** .8, .1, 1) * max(.12, e) * rng.uniform(.82, 1.08); h = round(h / .35) * .35 + .15
            if h < .3: continue
            a = np.arange(6) * np.pi / 3 + np.pi / 6; rr = r * (1.0 - rng.uniform(0, .05, 6)); tilt = rng.normal(0, .02, 2); P, N, U, C, F = [], [], [], [], []; sh = rng.uniform(.78, 1.05)
            for k in range(6):
                k2 = (k + 1) % 6; b = len(P); p0, p1 = np.array([x + np.cos(a[k]) * rr[k], 0, z + np.sin(a[k]) * rr[k]]), np.array([x + np.cos(a[k2]) * rr[k2], 0, z + np.sin(a[k2]) * rr[k2]]); n = norm(np.cross(np.array([0, 1, 0]), p1 - p0)); n = n if np.dot(n, p0 + p1 - 2 * np.array([x, 0, z])) > 0 else -n; up = np.array([tilt[0], h, tilt[1]]); u = rng.uniform(0, 1)
                for q, v, c in ((p0 - (0, .8, 0), 0, .45), (p1 - (0, .8, 0), 0, .45), (p1 + up, 1, 1), (p0 + up, 1, 1)): P.append(q); N.append(n); U.append((u + (0 if q is p0 else 0) + (.22 if len(P) - b in (2, 3) else 0), -(q[1]) / 2)); C.append((c * sh,) * 3)
                F += [(b, b + 2, b + 1), (b, b + 3, b + 2)]
            b = len(P); P.append(np.array([x, h + rng.uniform(-.04, .06), z]) + [tilt[0], 0, tilt[1]]); N.append((0, 1, 0)); U.append((x / 2, z / 2)); C.append((sh,) * 3)
            for k in range(6): P.append(np.array([x + np.cos(a[k]) * rr[k] + tilt[0], h, z + np.sin(a[k]) * rr[k] + tilt[1]])); N.append(norm(np.array([np.cos(a[k]) * .25, 1, np.sin(a[k]) * .25]))); U.append((P[-1][0] / 2, P[-1][2] / 2)); C.append((sh * .9,) * 3)
            F += [(b, b + 1 + (k + 1) % 6, b + 1 + k) for k in range(6)]; ms.append(M(P, N, U, C, F))
    m = merge(ms); fn = np.cross(m.p[m.f[:, 1]] - m.p[m.f[:, 0]], m.p[m.f[:, 2]] - m.p[m.f[:, 0]]); fl = np.einsum('ij,ij->i', fn, m.n[m.f[:, 0]]) < 0; m.f[fl] = m.f[fl][:, ::-1]; return m

def wall(rng, L=4.0, H=1.05, W=.5):
    """Dry stone wall segment (4 m, tiles along X)."""
    ms = []; y = 0; ico = None
    while y < H:
        h = rng.uniform(.13, .22) if y < H - .2 else .14; x = -L / 2
        while x < L / 2 - .02:
            w = min(rng.uniform(.18, .46), L / 2 - x); dz = W * (1 - .25 * y / H)
            for sd in (-1, 1):
                c = np.array([x + w / 2, y + h / 2, sd * dz * .26]); g = np.linspace(-1, 1, 3); P = []; F = []
                for ax in range(3):
                    for s in (-1, 1):
                        if ax == 0 or (ax == 1 and s < 0) or (ax == 2 and s != sd): continue
                        b = len(P)
                        for p in g:
                            for q in g: v = np.zeros(3); v[ax] = s; v[(ax + 1) % 3] = p; v[(ax + 2) % 3] = q; P.append(v)
                        for i in range(2):
                            for j in range(2): k = b + i * 3 + j; F += [(k, k + 1, k + 4), (k, k + 4, k + 3)] if s < 0 else [(k, k + 4, k + 1), (k, k + 3, k + 4)]
                P = np.array(P); r = np.linalg.norm(P, axis=1, keepdims=True); n = norm(P); P = P / r ** .55; wob = np.sin(P @ rng.normal(0, 2.2, (3, 3)) + rng.uniform(0, 6, 3)) * .09; P = (P + wob) * np.array([w * .56, h * .57, dz * .30]) + c; q = M(P, n, None, np.tile(rng.uniform(.62, 1.0) * np.array([1, rng.uniform(.96, 1), rng.uniform(.9, 1)]), (len(P), 1)), F); q.p = q.p @ rot_y(rng.normal(0, .04)).T; ms.append(q)
            x += w
        y += h * .95
    m = merge(ms); fn = np.cross(m.p[m.f[:, 1]] - m.p[m.f[:, 0]], m.p[m.f[:, 2]] - m.p[m.f[:, 0]]); fl = np.einsum('ij,ij->i', fn, m.n[m.f[:, 0]]) < 0; m.f[fl] = m.f[fl][:, ::-1]; return boxuv(m, 1.6)

J = {}   # name: (kind, form, size, resolution, tris, tags)
for i, (a, b) in enumerate((('a', (13, 9, 7)), ('b', (9, 13, 6.5)))):
    J['sandstone_cliff_' + a] = ('sandstone', 'cliff', b, 110, (5200, 1500, 360), ('cliff', 'rock', 'sandstone')); J['limestone_cliff_' + a] = ('limestone', 'cliff', b, 110, (5200, 1500, 360), ('cliff', 'rock', 'limestone')); J['granite_cliff_' + a] = ('granite', 'cliff', b, 110, (5200, 1500, 360), ('cliff', 'rock', 'granite'))
J['sandstone_arch_a'] = ('sandstone', 'arch', (17, 9.5, 4.2), 130, (6500, 1800, 420), ('arch', 'rock', 'sandstone')); J['sandstone_pillar_a'] = ('sandstone', 'pillar', (6, 14, 6), 110, (4200, 1200, 300), ('pillar', 'rock', 'sandstone')); J['limestone_stack_a'] = ('limestone', 'pillar', (8, 14, 8), 110, (4200, 1200, 300), ('pillar', 'rock', 'limestone'))
for k in ('sandstone', 'limestone', 'granite', 'lava'):
    for a, b in (('a', (3.4, 2.6, 2.9)), ('b', (2.5, 1.6, 3.2))): J['%s_boulder_%s' % (k, a)] = (k, 'boulder', b, 56, (1900, 560, 150), ('boulder', 'rock', k))
J['kopje_a'] = ('granite', 'boulder', (9, 7.5, 8), 80, (3200, 900, 220), ('boulder', 'rock', 'granite', 'kopje')); J['kopje_b'] = ('granite', 'boulder', (6.5, 4.6, 7.5), 80, (3200, 900, 220), ('boulder', 'rock', 'granite', 'kopje'))

def main(A, only):
    go = lambda n: not only or any(n.startswith(o) for o in only)
    def mat(kind, tint=(1, 1, 1)): s = SETS[kind]; return dict(name='rock_' + s + ('_l' if kind == 'lava' else ''), albedo='nature/models/tex/rocks_' + s + '_albedo', normal='nature/models/tex/rocks_' + s + '_normal', orm='nature/models/tex/rocks_' + s + '_orm', rough=.9, parallax=.03, tint=tint)
    for i, (n, (kind, form, size, res, tr, tags)) in enumerate(J.items()):
        if not go(n): continue
        rng = np.random.default_rng(400 + i); d, step, org, Y = field(kind, form, size, rng, res); d = np.maximum(d, -(Y + .9)); full = mesh(d, step, org); tile = 3.6 if max(size) > 5 else 2.2; lods = []
        for t in tr: q = occl(simplify(full, t), d, step, org, max(size) * .07); lods.append([(0, boxuv(q, tile))])
        h = full.p[:, 1].max(); low = full.p[(full.p[:, 1] > .1) & (full.p[:, 1] < h * .6)]; r = np.percentile(np.hypot(low[:, 0], low[:, 2]), 60); up = full.p[full.n[:, 1] > .8]; per = [up[np.argmax(up[:, 1])]] + [up[rng.integers(len(up))] for _ in range(3) if len(up)]; per = [p + (0, .02, 0) for p in per if p[1] > h * .4]
        write_bgm('%s/nature/models/%s.bgm' % (A, n), [mat(kind, (.62, .56, .54) if kind == 'lava' else (1, 1, 1))], lods, (30, 75, 9999) if max(size) > 5 else (16, 42, 9999), dict(tags=list(tags), radius=np.linalg.norm(size) * .5, height=h, col_r=0 if form == 'arch' else r, col_h=h, perches=per))
    for i, (n, s) in enumerate((('basalt_columns_a', (8, 7, 4.5)), ('basalt_columns_b', (5, 4, 3.5)))):
        if not go(n): continue
        rng = np.random.default_rng(480 + i); m = columns(rng, s); m2 = columns(np.random.default_rng(480 + i), s, 1.7); m3 = columns(np.random.default_rng(480 + i), s, 3.0); h = m.p[:, 1].max(); write_bgm('%s/nature/models/%s.bgm' % (A, n), [mat('basalt')], [[(0, m)], [(0, m2)], [(0, m3)]], (40, 95, 9999), dict(tags=['cliff', 'rock', 'basalt'], radius=max(s) * .6, height=h, col_r=min(s) * .55, col_h=h, perches=[m.p[np.argmax(m.p[:, 1])] + (0, .02, 0)]))
    for i, n in enumerate(('wall_a', 'wall_b')):
        if not go(n): continue
        m = wall(np.random.default_rng(490 + i)); lo = simplify(M(m.p, m.n, None, m.c, m.f), 10 ** 9); bx = M([(-2, 0, -.22), (2, 0, -.22), (2, 1.05, -.16), (-2, 1.05, -.16), (-2, 0, .22), (2, 0, .22), (2, 1.05, .16), (-2, 1.05, .16)], None, None, np.full((8, 3), .72), [(0, 2, 1), (0, 3, 2), (4, 5, 6), (4, 6, 7), (3, 6, 2), (3, 7, 6), (0, 4, 7), (0, 7, 3), (1, 2, 6), (1, 6, 5)]); fn = np.zeros((8, 3)); fn[:, 2] = np.sign(bx.p[:, 2]); fn[:, 1] = .5 * (bx.p[:, 1] > .5); bx.n = norm(fn)
        write_bgm('%s/nature/models/%s.bgm' % (A, n), [mat('limestone', (.86, .82, .74))], [[(0, m)], [(0, boxuv(bx, 1.6))]], (45, 220), dict(tags=['wall', 'structure'], radius=2.1, height=1.1, col_r=0, col_h=1.1, perches=[(0, 1.12, 0), (1.2, 1.12, 0)]))

if __name__ == '__main__': main(sys.argv[1], sys.argv[2:])
