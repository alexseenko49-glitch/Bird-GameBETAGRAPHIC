"""Converts scanned CC0 glTF models (rocks, stumps, logs, plants) to the engine's .bgm format with decimated LODs, bakes grass / litter
cards from scans. Usage: gltf_to_bgm.py <raw dir> <repo assets dir> [names]. Raw layout: see fetch list at the end of the file."""
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'nature'))
import numpy as np
from scipy import ndimage
from common import *
from twigs import Sheet, leafset

P = 'nature/models/tex/'
def parts(raw, a): return load_gltf('%s/m/%s/%s.gltf' % (raw, a, a))
def tx(raw, a, k):
    for f in ('%s/m/%s/textures/%s_%s_1k.jpg' % (raw, a, a, k),):
        if os.path.exists(f): return img(f)
    return None

def solid(raw, A, name, src, node, height=None, size=None, tris=(2600, 750, 190), dist=(14, 38, 90), tags=('rock',), sink=.08, rot=None, tint=(1, 1, 1), col=None, log=False, crop=None, pale=False, tex=None):
    """Closed scan (rock, stump, log)."""
    g = parts(raw, src); ms = [m for k, v in g.items() if node is None or k.endswith(node) for _, m in v]; m = merge(ms)
    if rot is not None: m.p = m.p @ rot.T; m.n = m.n @ rot.T
    ext = np.ptp(m.p, axis=0); s = height / ext[1] if height else size / ext.max() if size else 1; m.p = m.p * s
    if log and np.ptp(m.p[:, 0]) > np.ptp(m.p[:, 2]): R = rot_y(np.pi / 2); m.p = m.p @ R.T; m.n = m.n @ R.T
    lo, hi = m.p.min(0), m.p.max(0); m.p -= ((lo[0] + hi[0]) / 2, lo[1] + (hi[1] - lo[1]) * sink, (lo[2] + hi[2]) / 2); lo, hi = m.p.min(0), m.p.max(0)
    # contact shade at the ground
    m.c = m.c * np.clip(.62 + .38 * np.maximum(m.p[:, 1:2], 0) / max(.12, hi[1] * .3), .62, 1)
    if not tex: texname(raw, A, src)
    if pale: t = tx(raw, src, 'diff'); g = t.mean(2, keepdims=True); save('%s/%s%s_pale_albedo.jpg' % (A, P, src), np.clip((g + (t - g) * .35) * np.array([.60, .56, .50]) / g.mean(), 0, 1), 88)
    lods = [decimate(m, t) for t in tris]
    top = m.p[np.argmax(m.p[:, 1] - .3 * np.hypot(m.p[:, 0], m.p[:, 2]))]; r = np.sort(np.hypot(m.p[:, 0], m.p[:, 2]))[int(len(m.p) * .8)]
    info = dict(tags=tags, radius=float(np.linalg.norm(hi - lo) / 2 if not log else (hi - lo)[2] * .55), height=hi[1], col_r=r if col is None else col, col_h=hi[1], sphere=False, perches=[top + (0, .01, 0)])
    if log: info['col_r'] = min(hi[0] - lo[0], hi[1]) * .55
    write_bgm('%s/nature/models/%s.bgm' % (A, name), [dict(name=(tex or src) + ('_pale' if pale else ''), albedo=P + (tex or src) + ('_pale' if pale else '') + '_albedo.jpg', normal=P + (tex or src) + '_normal.jpg', orm=P + (tex or src) + '_orm.jpg', rough=.9, tint=tint)], [[(0, l)] for l in lods], list(dist[:-1]) + [dist[-1] if 'boulder' not in tags and 'cliff' not in tags else 9999], info)

done = set()
def texname(raw, A, src, size=1024):
    if src in done or os.path.exists('%s/%s%s_albedo.jpg' % (A, P, src)): return
    done.add(src); save('%s/%s%s_albedo.jpg' % (A, P, src), resize(tx(raw, src, 'diff'), size), 88); save('%s/%s%s_normal.jpg' % (A, P, src), resize(tx(raw, src, 'nor_gl'), size), 88)
    o = tx(raw, src, 'arm'); r = tx(raw, src, 'rough')
    if o is None: o = np.ones(r.shape); o[..., 1] = r[..., 0]
    o[..., 2] = .5; save('%s/%s%s_orm.jpg' % (A, P, src), resize(o, size // 2), 85)

def rgba(raw, src, gain=1.0):
    a = [f for f in ('%s/alpha/%s_Alpha.png' % (raw, src),) if os.path.exists(f)][0]; al = img(a, 'L'); c = tx(raw, src, 'diff')
    if al.shape != c.shape[:2]: al = resize(al, c.shape[1])
    return np.dstack([np.clip(dilate(c, al) * gain, 0, 1), al]), tx(raw, src, 'nor_gl')

def lift(t, target):
    """Green parts of a plant scan brought to a leaf-like mean brightness (the scans are lit very differently); hue is kept."""
    c = t[..., :3]; g = (t[..., 3] > .5) & (c[..., 1] > c[..., 0] * .95) & (c[..., 1] > c[..., 2]); m = c[g].mean() if g.any() else .3; return np.clip(c * np.where(g[..., None], np.clip(target / m, .6, 2.6), 1), 0, 1)

def fol(name, cut=.38, wind=.8, rough=.65, transl=.5, shadow=False): return dict(name=name, kind='foliage', albedo=P + name + '_albedo.png', normal=P + name + '_normal.jpg', cutoff=cut, wind=wind, rough=rough, double=True, transl=transl, shadow=shadow)

def upnormals(m, k=.6):
    """Ground plants are lit like the ground they cover: normals lean up and outwards."""
    c = m.p.mean(0); m = m.copy(); f = m.n.copy(); f[f[:, 1] < 0] *= -1; o = norm((m.p - [c[0], -.3, c[2]])); m.n = norm(f * (1 - k) + (o * .5 + np.array([0, .8, 0])) * k); return m

def shade(m, h): m.c = m.c * np.clip(.55 + .45 * np.maximum(m.p[:, 1:2] / h, 0) ** .7, .35, 1); return m

def plant(raw, A, name, src, nodes, tris=700, dist=(9, 26), scale=1.0, tags=('plant',), wind=.8, gain=.33, cards=3, count=1, spread=0, seed=1, shadow=False):
    """Scanned plant: LOD0 = (decimated) scan, LOD1 = crossed cards baked from it. count > 1 scatters several nodes into one clump."""
    g = parts(raw, src); t, n = rgba(raw, src, 1.0); t[..., :3] = lift(t, gain); rng = np.random.default_rng(seed); keys = [k for k in g if any(k.endswith(q) or k.endswith(q + '_LOD0') for q in nodes)]; out = []
    for i in range(count):
        m = upnormals(merge([q for _, q in g[keys[i % len(keys)]]])); m = decimate(m, int(tris / count)); s = scale * (rng.uniform(.75, 1.1) if count > 1 else 1)
        a, r = rng.uniform(0, 6.28), spread * np.sqrt(rng.uniform(0, 1)); out.append(transform(m, rot_y(rng.uniform(0, 6.28)), (np.cos(a) * r, 0, np.sin(a) * r) if count > 1 else (0, 0, 0), s))
    m = merge(out); h = np.percentile(m.p[:, 1], 99.5); shade(m, h); R = np.abs(m.p[:, [0, 2]]).max(); C, Al, N, q = [], [], [], []
    for k in range(cards):
        rgb, al, nn, _ = bake([(m, t, n)], rot_y(k * np.pi / cards), -R, R, 0, h * 1.02, 256, 256, 4); C.append(rgb); Al.append(al); N.append(nn); Rm = rot_y(k * np.pi / cards)
        q.append(M(np.array([(-R, 0, 0), (R, 0, 0), (R, h * 1.02, 0), (-R, h * 1.02, 0)]) @ Rm, norm(np.array([[0, .9, 0]] * 4) + np.array([0, 0, .4]) @ Rm), [((k + .01) / cards, .99), ((k + .99) / cards, .99), ((k + .99) / cards, .01), ((k + .01) / cards, .01)], None, [(0, 1, 2), (0, 2, 3)]))
    if not os.path.exists('%s/%s%s_albedo.png' % (A, P, src)) or src not in done: done.add(src); save('%s/%s%s_albedo.png' % (A, P, src), t); save('%s/%s%s_normal.jpg' % (A, P, src), resize(n, 512), 88)
    im = 'card_' + name; save('%s/%s%s_albedo.png' % (A, P, im), np.dstack([np.hstack(C), np.clip(np.hstack(Al) * 1.4, 0, 1)])); save('%s/%s%s_normal.jpg' % (A, P, im), np.hstack(N), 88)
    write_bgm('%s/nature/models/%s.bgm' % (A, name), [fol(src, wind=wind, shadow=shadow), fol(im, wind=wind, transl=.35)], [[(0, m)], [(1, merge(q))]], dist, dict(tags=tags, radius=R, height=h))

def grass(raw, A):
    """Grass clump atlas (4x2 cells, 512 px for 0.42 m) baked from the scanned blades; patches of about 1 m2 built from bent cards."""
    g = parts(raw, 'grass_medium_01'); g2 = parts(raw, 'grass_medium_02'); n = tx(raw, 'grass_medium_01', 'nor_gl'); key = lambda q: merge([m for _, m in g['grass_medium_01_%s_LOD0' % q]]); rng = np.random.default_rng(3)
    for col, src in (('green', 'grass_green'), ('golden', 'grass_golden'), ('frost', 'grass_golden')):
        t = img('%s/nature/foliage/%s_albedo.png' % (A, src), 'RGBA'); C, Al, N = [], [], []; t[..., :3] = lift(t, .36) if col == 'green' else t[..., :3]
        for i in range(8):
            tall = i >= 4; ms = []
            for j in range(9 if tall else 7):
                q = key(['tall_a', 'tall_b', 'tall_c', 'large_a'][rng.integers(4)] if tall else ['large_a', 'large_b', 'large_c', 'mid_a', 'mid_c'][rng.integers(5)]); q = q.copy(); q.p[:, 1] *= rng.uniform(.85, 1.25) * (1.25 if tall else 1.3); f = rng.uniform(.62, 1.08); q.c *= f
                ms.append(transform(upnormals(q, .35), rot_y(rng.uniform(0, 6.28)), (rng.uniform(-.13, .13), 0, rng.uniform(-.12, .12))))
            m = merge(ms); h = .42; m.c = np.clip(m.c, 0, 1); m.c *= np.clip(.6 + .4 * (m.p[:, 1:2] / .2), .6, 1.0); rgb, al, nn, _ = bake([(m, t, n)], np.eye(3), -.24, .24, 0, h, 512, 448, 3, .35); C.append(rgb); Al.append(al); N.append(nn)
        T = lambda L: np.vstack([np.hstack(L[:4]), np.hstack(L[4:])]); nm = 'grass_' + col
        if col == 'frost': C = [q + (np.array([.80, .83, .88]) - q) * np.clip(np.linspace(1.0, -.15, len(q))[:, None, None] + (nn_[..., 1:2] - .5) * .5, 0, .85) for q, nn_ in zip(C, N)]
        save('%s/%s%s_albedo.png' % (A, P, nm), np.dstack([T(C), np.clip(T(Al) * 1.5, 0, 1)])); save('%s/%s%s_normal.jpg' % (A, P, nm), resize(T(N), 1024, 448), 88)
        for v, (kind, rows, cnt, hs) in enumerate((('short', 0, 15, .72), ('short', 0, 15, .8), ('tall', 1, 14, 1.25), ('tall', 1, 14, 1.4))):
            r = np.random.default_rng(50 + v); L0, L1 = [], []
            for i in range(cnt):
                # stratified positions inside a 1.15 m tile
                k = int(np.ceil(np.sqrt(cnt))); x = ((i % k) + r.uniform(.05, .95)) / k - .5; z = ((i // k) + r.uniform(.05, .95)) / k - .5; x *= 1.15; z *= 1.15; a0 = r.uniform(0, 3.14); s = hs * r.uniform(.7, 1.15)
                for e in range(2):
                    a = a0 + e * 1.57; d = np.array([np.cos(a), 0, np.sin(a)]); lean = np.array([-d[2], 0, d[0]]) * r.uniform(-.13, .13) * s; w, h = .25 * s, .42 * s; c = r.integers(4); u0 = c / 4; v1 = (rows + 1) / 2 - .002; v0 = rows / 2 + .002; b = np.array([x, -.02, z]); f = r.uniform(.8, 1.05)
                    nrm = norm(np.array([0, 1, 0]) + lean * .5); q = M([b - d * w, b + d * w, b + d * w + lean + (0, h, 0), b - d * w + lean + (0, h, 0)], np.tile(nrm, (4, 1)), [(u0 + .003, v1), (u0 + .247, v1), (u0 + .247, v0), (u0 + .003, v0)], [(f * .85,) * 3] * 2 + [(f,) * 3] * 2, [(0, 1, 2), (0, 2, 3)])
                    L0.append(q)
                    if e == 0 and i % 2 == 0: q2 = q.copy(); q2.p = b + (q2.p - b) * np.array([1.9, 1.12, 1.9]); L1.append(q2)
            write_bgm('%s/nature/models/grass_%s_%s_%s.bgm' % (A, col, kind, 'ab'[v % 2]), [fol(nm, .34, 1.1, .7, .55)], [[(0, merge(L0))], [(0, merge(L1))]], (16, 60), dict(tags=['grass', col, kind], radius=.8, height=.42 * hs))

def flatten(c, sig=40):
    """Removes the slow brightness / colour drift inside a tiling scan (it shows as rows from the air), keeps the fine detail."""
    b = np.stack([ndimage.gaussian_filter(c[..., k], sig, mode='wrap') for k in range(3)], 2); return np.clip(c * (c.mean((0, 1)) / np.maximum(b, .02)), 0, 1)

def moss_tex(raw, A):
    """Tileable moss (0.35 m) from the scanned sprigs seen from above."""
    g = parts(raw, 'moss_01'); t, n = rgba(raw, 'moss_01'); t[..., :3] = lift(t, .34); rng = np.random.default_rng(12); ks = [merge([m for _, m in v]) for v in g.values()]; ms = []; Rm = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]], float); w = .175
    for i in range(2600):
        x, z = rng.uniform(-w, w, 2); q = transform(upnormals(ks[rng.integers(len(ks))], .3), rot_y(rng.uniform(0, 6.28)) @ rot_x(rng.uniform(-1.2, 1.2)), (0, 0, 0), rng.uniform(.7, 1.2)); q.c = np.clip(.45 + 22 * q.p[:, 1:2], .3, 1) * rng.uniform(.75, 1.15) * np.array([rng.uniform(.9, 1.25), 1, .85])
        for ox in (-2 * w, 0, 2 * w):
            for oz in (-2 * w, 0, 2 * w):
                if abs(x + ox) < w * 1.2 and abs(z + oz) < w * 1.2: ms.append(transform(q, None, (x + ox, 0, z + oz)))
    c, a, nn, _ = bake([(merge(ms), t, n)], Rm, -w, w, -w, w, 512, 512, 2, .4); c = c * a[..., None] + np.array([.10, .12, .05]) * (1 - a[..., None]); save('%s/%smoss_albedo.jpg' % (A, P), c, 92); save('%s/%smoss_normal.jpg' % (A, P), nn, 90); save('%s/%smoss_orm.jpg' % (A, P), np.dstack([.5 + .5 * a, np.full(a.shape, .95), a * .6]), 85)

def floor(raw, A):
    """Small forest floor pieces: moss cushions, leaf drifts, cones, seedlings, snow drifts, roots."""
    moss_tex(raw, A); T = lambda n, **k: dict(name=n, albedo=P + n + '_albedo.jpg', normal=P + n + '_normal.jpg', orm=P + n + '_orm.jpg', **k)
    def dome(r, cx, cz, rx, rz, h, n, uv, rough=.12, yaw=0.0, edge=.03):
        R, K = n, n * 3; P_, C = [np.array([0, h, 0])], [1.0]; ph = r.uniform(0, 6.28, 3)
        for i in range(1, R + 1):
            for k in range(K): a = 6.2832 * k / K; q = i / R; w = 1 + rough * (np.sin(2 * a + ph[0]) + .6 * np.sin(5 * a + ph[1])); P_.append(np.array([np.cos(a) * q * w, h * (1 - q ** 2.2) - edge * q ** 4 + rough * h * .5 * np.sin(6 * q + 3 * a + ph[2]) * (1 - q), np.sin(a) * q * w])); C.append(.62 + .38 * (1 - q) ** .5 if edge < .1 else 1.0)
        F = [(0, 1 + (k + 1) % K, 1 + k) for k in range(K)]
        for i in range(R - 1):
            for k in range(K): a, b = 1 + i * K + k, 1 + i * K + (k + 1) % K; F += [(a, b, b + K), (a, b + K, a + K)]
        p = np.array(P_) * np.array([rx, 1, rz]); p = p @ rot_y(yaw).T; F = np.array(F); fn = np.cross(p[F[:, 1]] - p[F[:, 0]], p[F[:, 2]] - p[F[:, 0]]); F = np.where((fn[:, 1] < 0)[:, None], F[:, ::-1], F); nn = np.zeros_like(p); fn = np.cross(p[F[:, 1]] - p[F[:, 0]], p[F[:, 2]] - p[F[:, 0]]); [np.add.at(nn, F[:, k], fn) for k in range(3)]
        p = p + np.array([cx, 0, cz]); return M(p, norm(nn), p[:, [0, 2]] / uv, np.repeat(np.array(C)[:, None], 3, 1), F)
    for v in range(2):
        r = np.random.default_rng(800 + v); L = [[], []]
        for i in range(6): a = i * 2.4; d = .32 * np.sqrt(i / 6) * 1.6; s = r.uniform(.10, .24) * (1.25 if i == 0 else 1); pr = r.uniform(0, 6.28); st = r.bit_generator.state; L[0].append(dome(r, np.cos(a) * d, np.sin(a) * d, s, s * r.uniform(.7, 1), s * r.uniform(.28, .45), 3, .35, .10, pr)); r2 = np.random.default_rng(i); L[1].append(dome(r2, np.cos(a) * d, np.sin(a) * d, s, s, s * .35, 1, .35, .05, pr))
        write_bgm('%s/nature/models/moss_%s.bgm' % (A, 'ab'[v]), [dict(T('moss', rough=.95), shadow=False)], [[(0, merge(L[0]))], [(0, merge(L[1]))]], (7, 26), dict(tags=['moss'], radius=.6, height=.1))
    lv = Sheet(leafset(raw, '012', 1) + leafset(raw, '011')[:6], 256)
    for v in range(2):   # leaves blown together against roots and logs
        r = np.random.default_rng(820 + v); ms, l1 = [], []
        for i in range(170):
            o = r.normal(0, 1, 2) * np.array([.30, .20]); h = .09 * np.exp(-(o[0] / .4) ** 2 - (o[1] / .28) ** 2); a = r.uniform(0, 6.28); d = norm(np.array([np.cos(a), r.normal(0, .35), np.sin(a)])); sd = norm(np.cross(d, (r.normal(0, .4), 1, r.normal(0, .4)))); q = lv.quad(r.integers(lv.k), np.array([o[0], .004 + h * r.uniform(.3, 1.1), o[1]]), d, sd, r.uniform(.036, .062), r.uniform(-.25, .3), 1); q.f = np.array([(0, 2, 11), (0, 11, 9)]); q.n[q.n[:, 1] < 0] *= -1; q.c *= r.uniform(.42, .8) * (.6 + .4 * h / .09); q = compact(q); q.p[:, 1] = np.maximum(q.p[:, 1], .003); ms.append(q); l1 += [q] if i % 3 == 0 else []
        bed = dome(r, 0, 0, .55, .38, .07, 2, 1.6, .15); bed.c *= .8; write_bgm('%s/nature/models/leaf_drift_%s.bgm' % (A, 'ab'[v]), [dict(fol('litter', .4, 0, .8, .15)), dict(name='drift_bed', albedo=P + 'litter_ground_albedo.jpg', normal=P + 'litter_ground_normal.jpg', orm=P + 'litter_ground_orm.jpg', shadow=False)], [[(0, merge(ms)), (1, bed)], [(0, merge(l1)), (1, bed)]], (9, 30), dict(tags=['litter', 'drift'], radius=.8, height=.12))
    r = np.random.default_rng(830); PP, C, N, F = [], [], [], []   # spruce / pine cones: spiral scales
    for c in range(5):
        o = np.array([r.uniform(-.35, .35), .016, r.uniform(-.35, .35)]); a = r.uniform(0, 6.28); ax = norm(np.array([np.cos(a), r.uniform(-.1, .2), np.sin(a)])); u = norm(np.cross(ax, (0, 1, 0))); w = np.cross(ax, u); L = r.uniform(.055, .10)
        for i in range(34): t = i / 34; g = i * 2.39996; rd = .017 * np.sin(np.pi * (.12 + .84 * t)) ** .6; q = u * np.cos(g) + w * np.sin(g); tn = np.cross(ax, q); b = o + ax * L * t; k = len(PP); s = .011; PP += [b + tn * s * .7, b - tn * s * .7, b + q * rd * 1.25 + ax * L * .10 - tn * s * .6, b + q * rd * 1.25 + ax * L * .10 + tn * s * .6]; N += [norm(q + ax * .5)] * 4; sh = r.uniform(.8, 1.15); C += [np.array([.20, .13, .085]) * sh] * 2 + [np.array([.44, .30, .19]) * sh] * 2; F += [(k, k + 1, k + 2), (k, k + 2, k + 3)]
    save('%s/%swhite_albedo.jpg' % (A, P), np.ones((8, 8, 3))); write_bgm('%s/nature/models/cones_a.bgm' % A, [dict(name='cones', albedo=P + 'white_albedo.jpg', double=True, shadow=False, rough=.85)], [[(0, M(PP, N, np.zeros((len(PP), 2)), C, F))]], (14,), dict(tags=['cone', 'litter'], radius=.5, height=.04))
    for v, tw in enumerate(('spruce', 'beech')):   # seedlings: one or two years old
        r = np.random.default_rng(840 + v); ms = []
        for i in range(4):
            o = np.array([r.uniform(-.4, .4), -.01, r.uniform(-.4, .4)]); s = r.uniform(.14, .34); a0 = r.uniform(0, 3)
            for e in range(2): a = a0 + 1.57 * e; d = np.array([np.cos(a), 0, np.sin(a)]) * s * .42; c = r.integers(4); u0, v0 = (c % 2) * .5, (c // 2) * .5; ms.append(M([o - d, o + d, o + d + (0, s, 0), o - d + (0, s, 0)], np.tile(norm(np.array([-d[2], .5, d[0]])), (4, 1)), [(u0 + .04, v0 + .5), (u0 + .46, v0 + .5), (u0 + .46, v0 + .003), (u0 + .04, v0 + .003)], [(.7,) * 3] * 2 + [(1,) * 3] * 2, [(0, 1, 2), (0, 2, 3)]))
        write_bgm('%s/nature/models/seedling_%s.bgm' % (A, 'ab'[v]), [fol('twig_' + tw, .36, .5, .65, .5)], [[(0, merge(ms))]], (30,), dict(tags=['plant', 'seedling'], radius=.6, height=.34))
    for v, (rx, rz, h) in enumerate(((1.9, 1.1, .34), (1.2, 1.0, .26))): r = np.random.default_rng(850 + v); write_bgm('%s/nature/models/snow_drift_%s.bgm' % (A, 'ab'[v]), [dict(name='snow_drift', albedo=P + 'snow_drift_albedo.jpg', normal=P + 'snow_drift_normal.jpg', orm=P + 'snow_drift_orm.jpg', shadow=False)], [[(0, dome(r, 0, 0, rx, rz, h, n, 1.8, .10, 0, .14))] for n in (6, 3)], (22, 90), dict(tags=['snow', 'drift'], radius=rx, height=h))
    g = merge([m for v in parts(raw, 'root_cluster_01').values() for _, m in v]); g.p -= (g.p.min(0) + g.p.max(0)) / 2 * np.array([1, 0, 1]) + np.array([0, np.percentile(g.p[:, 1], 35), 0]); g.p *= 2.6 / np.ptp(g.p, axis=0).max(); texname(raw, A, 'root_cluster_01'); write_bgm('%s/nature/models/roots_a.bgm' % A, [T('root_cluster_01')], [[(0, decimate(g, t))] for t in (2600, 700, 200)], (12, 30, 60), dict(tags=['roots', 'deadwood'], radius=1.3, height=float(g.p[:, 1].max())))

def meadow(raw, A):
    """Tileable 2 m meadow / undergrowth ground (albedo, normal, occlusion-roughness-height) baked from above from the scanned grass, so the
    ground keeps the colour of the grass where the 3D ground cover ends."""
    g = parts(raw, 'grass_medium_01'); t = img('%s/nature/foliage/grass_green_albedo.png' % A, 'RGBA'); t[..., :3] = lift(t, .36); n = tx(raw, 'grass_medium_01', 'nor_gl'); rng = np.random.default_rng(21); Rm = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]], float); N = 1024
    f2 = parts(raw, 'weed_plant_02'); w = parts(raw, 'celandine_01'); wt, wn = rgba(raw, 'celandine_01'); wt[..., :3] = lift(wt, .30)
    for name, base, cnt, wc, tall in (('meadow', 'short_grass', 3400, 30, 1.0), ('undergrowth', 'mossy_ground', 1500, 150, .8), ('litter', 'forest_floor', 0, 0, 1), ('moss_floor', 'mossy_ground', 0, 0, 1)):
        if not cnt: d = flatten(resize(img('%s/nature/ground/%s_albedo.jpg' % (A, base)), N)); d = tone(d, np.ones(d.shape[:2]), {'litter': (76, 61, 45), 'moss_floor': (62, 70, 34)}[name], .8); save('%s/nature/models/ground/%s_albedo.jpg' % (A, name), d, 90); [save('%s/nature/models/ground/%s_%s.jpg' % (A, name, k), (lambda q: np.dstack([q[..., 0], np.clip(q[..., 1], .88, 1), q[..., 2]]) if k == 'orm' else q)(resize(img('%s/nature/ground/%s_%s.jpg' % (A, base, k)), N)), 88) for k in ('normal', 'orm')]; [save('%s/%s%s_ground_%s.jpg' % (A, P, name, k), resize(img('%s/nature/models/ground/%s_%s.jpg' % (A, name, k)), 512), 88) for k in ('albedo', 'normal', 'orm')]; continue
        ms, ws = [], []; keys = ['large_a', 'large_b', 'mid_a', 'mid_b', 'mid_c', 'small_a', 'small_b']; src = {k: decimate(merge([m for _, m in g['grass_medium_01_%s_LOD0' % k]]), 420) for k in keys}; wk = [decimate(merge([m for _, m in v]), 400) for v in w.values()]
        def put(lst, m, s):
            x, z = rng.uniform(-1, 1, 2); f = rng.uniform(.75, 1.25) * np.array([rng.uniform(.9, 1.2), 1, .9]); q = transform(m, rot_y(rng.uniform(0, 6.28)), (x, 0, z), s); q.c = np.clip(.45 + .55 * q.p[:, 1:2] / .12, .4, 1) * f
            for ox in (-2, 0, 2):
                for oz in (-2, 0, 2):
                    if abs(x + ox) < 1.25 and abs(z + oz) < 1.25: lst.append(transform(q, None, (ox, 0, oz)))
        for i in range(cnt): put(ms, src[keys[rng.integers(7)]], rng.uniform(.8, 1.3) * tall)
        for i in range(wc): put(ws, wk[rng.integers(len(wk))], rng.uniform(.8, 1.2))
        c, a, nn, dep = bake([(merge(ms), t, n), (merge(ws), wt, wn)], Rm, -1, 1, -1, 1, N, N, 2, .4); d = dep.reshape(N, 2, N, 2).mean((1, 3)); h = np.clip(d / (N * .5) / .16, 0, 1); a = a[..., None]
        c = tone(c, a[..., 0], (66, 80, 36) if name == 'meadow' else (54, 74, 34), 1.0)
        b = lambda k: resize(img('%s/nature/ground/%s_%s.jpg' % (A, base, k)), N); o = b('orm'); H = .45 * o[..., 2] * (1 - a[..., 0]) + (.4 + .6 * h) * a[..., 0]
        save('%s/nature/models/ground/%s_albedo.jpg' % (A, name), (tone(flatten(b('albedo')), np.ones((N, N)), (54, 58, 32), .75) if name == 'undergrowth' else flatten(b('albedo'))) * (1 - a) + flatten(c, 60) * a, 90); save('%s/nature/models/ground/%s_normal.jpg' % (A, name), norm((b('normal') * 2 - 1) * (1 - a) + (nn * 2 - 1) * a) * .5 + .5, 88)
        save('%s/nature/models/ground/%s_orm.jpg' % (A, name), np.dstack([np.clip(.45 + .7 * H, 0, 1), np.full((N, N), .92), H]), 85); print('ground', name, 'cover %.2f' % a.mean())

def snow(raw, A):
    """Clean snow grounds: the fresh-snow scan without its dark pits, and a wind-packed crust with ripples (the old-snow scan shows boot prints)."""
    N = 1024; rng = np.random.default_rng(5); src = img('%s/nature/ground/fresh_snow_albedo.jpg' % A); c = resize(src, N); g = c.mean(2); d = g - ndimage.gaussian_filter(g, 6, mode='wrap'); d = np.clip(d, -.03, .03)
    def nz(sx, sy, s): q = ndimage.gaussian_filter(rng.normal(0, 1, (N, N)), (sy, sx), mode='wrap'); return q / q.std() * s
    warp = nz(60, 60, 26.0); y, x = np.mgrid[0:N, 0:N]
    for name, h in (('snow', nz(90, 60, .5) + nz(30, 22, .22) + nz(9, 7, .05)), ('snow_wind', nz(110, 70, .35) + ndimage.map_coordinates(nz(46, 9, .5) + nz(20, 4, .22), [(y + warp) % N, x], order=1, mode='wrap') + nz(5, 3, .05))):
        h = h + d * 4 + nz(1.2, 1.2, .012); gy, gx = np.gradient(np.pad(h, 2, 'wrap')); gy, gx = gy[2:-2, 2:-2], gx[2:-2, 2:-2]; n = norm(np.dstack([-gx * 9, gy * 9, np.ones((N, N))])); h01 = np.clip((h - h.mean()) / (h.std() * 5) + .5, 0, 1); t = .895 + .035 * (h01 - .5) * 2 + d * .8
        save('%s/nature/models/ground/%s_albedo.jpg' % (A, name), t[..., None] * np.array([.985, .995, 1.01]), 92); save('%s/nature/models/ground/%s_normal.jpg' % (A, name), n * .5 + .5, 92); save('%s/nature/models/ground/%s_orm.jpg' % (A, name), np.dstack([.8 + .2 * h01, np.full((N, N), .68), h01]), 88); print('ground', name)
    for k in ('albedo', 'normal', 'orm'): save('%s/%ssnow_drift_%s.jpg' % (A, P, k), resize(img('%s/nature/models/ground/snow_%s.jpg' % (A, k)), 512), 90)

def reeds(raw, A):
    """Lake shore reeds: scanned long blades stretched to 1.9 m, dry and green mixed."""
    g = parts(raw, 'grass_medium_02'); t = np.dstack([tx(raw, 'grass_medium_02', 'diff'), img('%s/alpha/grass_medium_02_Alpha.png' % raw, 'L')]); n = tx(raw, 'grass_medium_02', 'nor_gl'); rng = np.random.default_rng(8); src = merge([m for v in g.values() for _, m in v]); print('reed nodes', {k: np.ptp(v[0][1].p, axis=0).round(2).tolist() for k, v in g.items()}); keys = list(g); C, Al, N = [], [], []
    for i in range(4):
        ms = []
        for j in range(13):
            q = upnormals(merge([m for _, m in g[keys[rng.integers(len(keys))]]]), .3); h = q.p[:, 1].max(); s = 1.8 * rng.uniform(.38, 1) ** .8 / h; q.p = q.p * np.array([min(s, 1.0), s, min(s, 1.0)]); q.c *= np.array([rng.uniform(.8, 1.05), 1, .9]) * rng.uniform(.55, 1.0); ms.append(transform(q, rot_y(rng.uniform(0, 6.28)), (np.clip(rng.normal(0, .13), -.27, .27), 0, np.clip(rng.normal(0, .12), -.25, .25))))
        m = merge(ms); m.c *= np.clip(.4 + .6 * m.p[:, 1:2] / .8, .4, 1); rgb, al, nn, _ = bake([(m, t, n)], np.eye(3), -.5, .5, 0, 1.9, 512, 1000, 2, .4); C.append(rgb); Al.append(al); N.append(nn)
    C = [tone(np.hstack(C), np.hstack(Al), (98, 104, 58), .85)]
    save('%s/%sreeds_albedo.png' % (A, P), np.dstack([np.hstack(C), np.clip(np.hstack(Al) * 1.4, 0, 1)])); save('%s/%sreeds_normal.jpg' % (A, P), resize(np.hstack(N), 1024, 500), 88)
    for v in range(2):
        r = np.random.default_rng(90 + v); L0, L1 = [], []
        for i in range(6):
            a0 = r.uniform(0, 3.14); b = np.array([r.uniform(-.5, .5), -.05, r.uniform(-.5, .5)]); s = r.uniform(.75, 1.1)
            for e in range(2):
                a = a0 + 1.57 * e; d = np.array([np.cos(a), 0, np.sin(a)]); c = r.integers(4); f = r.uniform(.85, 1.05); nm = norm(np.array([-d[2] * .4, .8, d[0] * .4])); q = M([b - d * .5 * s, b + d * .5 * s, b + d * .5 * s + (0, 1.9 * s, 0), b - d * .5 * s + (0, 1.9 * s, 0)], np.tile(nm, (4, 1)), [(c / 4 + .003, .998), (c / 4 + .247, .998), (c / 4 + .247, .002), (c / 4 + .003, .002)], [(f * .7,) * 3] * 2 + [(f,) * 3] * 2, [(0, 1, 2), (0, 2, 3)]); L0.append(q)
                if i % 2 == 0: L1.append(q)
        write_bgm('%s/nature/models/reeds_%s.bgm' % (A, 'ab'[v]), [fol('reeds', .36, .5, .7, .5)], [[(0, merge(L0))], [(0, merge(L1))]], (40, 150), dict(tags=['reeds'], radius=1, height=1.9))

def snowcopy(raw, A, src, out, nodes, name, size, tris, dist, tags, **k):
    """Snow-covered copy of a scan: snow painted into the texture where the surface looks up."""
    from common import _raster
    g = parts(raw, src); t = tx(raw, src, 'diff'); S = t.shape[0]; w = np.zeros((S, S, 3), np.float32); nr = np.zeros_like(w); d = np.full((S, S), -1e9); W = np.ones((2, 2, 4), np.float32); R = k.get('rot', np.eye(3))
    for v in g.values():
        for _, m in v: n = m.n @ R.T; up = np.repeat(n[:, 1:2], 3, 1) * .5 + .5; _raster(np.stack([(m.uv[:, 0] % 1.0) * S, (m.uv[:, 1] % 1.0) * S, np.zeros(len(m.p))], 1), np.zeros((len(m.p), 2)), m.n, up, m.f.astype(np.int64), W, W[..., :3], False, S, S, w, nr, d, .1)
    w = dilate(w, (d > -1).astype(float)); e = ndimage.gaussian_filter(np.random.default_rng(1).normal(0, 1, (S, S)), 6); e /= e.std(); b = t.mean(2) - ndimage.gaussian_filter(t.mean(2), 8); q = np.clip(((w[..., 0] * 2 - 1) - .45 + e * .12 + b * 1.2) * 6, 0, 1)[..., None]
    save('%s/%s%s_albedo.jpg' % (A, P, out), t * (1 - q) + np.array([.86, .89, .93]) * q, 90); n = tx(raw, src, 'nor_gl'); save('%s/%s%s_normal.jpg' % (A, P, out), n * (1 - q * .7) + np.array([.5, .5, 1]) * q * .7, 88); o = tx(raw, src, 'arm').copy(); o[..., 2] = .5; save('%s/%s%s_orm.jpg' % (A, P, out), o * (1 - q) + np.array([1, .75, .8]) * q, 85); solid(raw, A, name, src, None, size=size, tris=tris, dist=dist, tags=tags, tex=out, **k)

def snowrock(raw, A):
    snowcopy(raw, A, 'dead_tree_trunk_02', 'log_snow', None, 'log_snow_a', 4.6, (2400, 700, 200), (16, 42, 130), ('log', 'snow'), log=True, sink=.18); snowcopy(raw, A, 'tree_stump_01', 'stump_snow', None, 'stump_snow_a', 1.6, (2000, 600, 180), (14, 36, 90), ('stump', 'snow'), sink=.06, col=.42); snowcopy(raw, A, 'boulder_01', 'boulder_snow', None, 'boulder_snow_a', 3.2, (3000, 900, 260), (22, 55, 9999), ('rock', 'boulder', 'snow'), sink=.14)

    """Snow-capped copies of the granite set: snow painted into the texture wherever the surface looks up."""
    src = 'rock_moss_set_02'; g = parts(raw, src); t = tx(raw, src, 'diff'); S = t.shape[0]; w = np.zeros((S, S, 3), np.float32); nr = np.zeros((S, S, 3), np.float32); d = np.full((S, S), -1e9)
    from common import _raster
    for k, v in g.items():
        for _, m in v:
            q = np.stack([(m.uv[:, 0] % 1.0) * S, (m.uv[:, 1] % 1.0) * S, np.zeros(len(m.p))], 1); up = np.repeat(m.n[:, 1:2], 3, 1) * .5 + .5; h = (m.p[:, 1:2] - m.p[:, 1].min()) / np.ptp(m.p[:, 1]); up[:, 1:2] = h; W = np.ones((2, 2, 4), np.float32); _raster(q, np.zeros((len(m.p), 2)), m.n, up, m.f.astype(np.int64), W, W[..., :3], False, S, S, w, nr, d, .1)
    w = dilate(w, (d > -1).astype(float)); e = ndimage.gaussian_filter(np.random.default_rng(1).normal(0, 1, (S, S)), 6); e /= e.std(); b = t.mean(2) - ndimage.gaussian_filter(t.mean(2), 8); k = np.clip(((w[..., 0] * 2 - 1) - .52 + e * .10 + b * 1.2) * 6, 0, 1)[..., None]; k *= np.clip(w[..., 1:2] * 4 - .3, 0, 1)
    save('%s/%srock_snow_albedo.jpg' % (A, P), t * (1 - k) + np.array([.86, .89, .93]) * k, 90); n = tx(raw, src, 'nor_gl'); save('%s/%srock_snow_normal.jpg' % (A, P), n * (1 - k * .7) + np.array([.5, .5, 1]) * k * .7, 88); o = tx(raw, src, 'rough'); o = np.ones(o.shape) * np.array([1, 1, .5]) * np.dstack([np.ones((S, S)), o[..., 0], np.ones((S, S))]); save('%s/%srock_snow_orm.jpg' % (A, P), o, 85); done.add('rock_snow')
    for i, kk in enumerate(list(g)[:3]):
        m = merge([q for _, q in g[kk]]); m.p *= 1.9 / np.ptp(m.p, axis=0).max(); lo, hi = m.p.min(0), m.p.max(0); m.p -= ((lo[0] + hi[0]) / 2, lo[1] + (hi[1] - lo[1]) * .15, (lo[2] + hi[2]) / 2); hi = m.p.max(0); r = np.sort(np.hypot(m.p[:, 0], m.p[:, 2]))[int(len(m.p) * .8)]
        write_bgm('%s/nature/models/rock_snow_%s.bgm' % (A, 'abc'[i]), [dict(name='rock_snow', albedo=P + 'rock_snow_albedo.jpg', normal=P + 'rock_snow_normal.jpg', orm=P + 'rock_snow_orm.jpg')], [[(0, decimate(m, t_))] for t_ in (2400, 700, 180)], (18, 45, 180), dict(tags=['rock', 'snow'], radius=1.2, height=hi[1], col_r=r, col_h=hi[1], perches=[(0, hi[1], 0)]))

def turf(raw, A):
    """Real grass geometry: 1 m patches of bent, tapered blades (4-25 cm) in tufts, mixed with straw and clover; colours follow the meadow
    ground texture so the patch fades into it. LOD0 every blade, LOD1 / LOD2 fewer and wider ones."""
    save('%s/%swhite_albedo.jpg' % (A, P), np.ones((8, 8, 3))); mat = dict(name='turf', kind='foliage', albedo=P + 'white_albedo.jpg', wind=1.0, rough=.72, double=True, transl=.45, shadow=False)
    for nm, base, tip, straw, hs in (('green', (.20, .25, .105), (.42, .50, .22), .10, 1.0), ('dry', (.30, .27, .15), (.66, .57, .35), .45, 1.5)):
        for v in range(2):
            r = np.random.default_rng(860 + v); tufts = [(r.uniform(-.5, .5, 2), r.uniform(.5, 1.25), r.uniform(0, 1)) for _ in range(34)]; blades = []
            for i in range(430):
                c, q, sp = tufts[r.integers(34)] if r.random() < .8 else (r.uniform(-.5, .5, 2), .7, r.uniform(0, 1)); o = c + r.normal(0, .035, 2); a = r.uniform(0, 6.28); L = np.clip(.115 * q * r.lognormal(0, .38), .035, .25) * hs; w = (.0016 if sp < .55 else .0030) * r.uniform(.8, 1.3); st = r.random() < straw
                k = r.uniform(.78, 1.15) * np.array([r.uniform(.88, 1.18), 1, r.uniform(.85, 1.1)]); cb, ct = np.array(base) * k, np.array(tip) * k
                if st: cb, ct = np.array([.36, .30, .19]) * k, np.array([.62, .53, .35]) * k
                blades.append((o, a, L, w, r.uniform(.25, 1.0), cb, ct, r.uniform(-.5, .5)))
            lods = []
            for n, seg, fat in ((430, 3, 1.0), (150, 2, 2.1), (62, 1, 3.6)):
                PP, N, C, F = [], [], [], []
                for o, a, L, w, bend, cb, ct, tw in blades[:n]:
                    d = np.array([np.cos(a), 0, np.sin(a)]); s = np.array([-np.sin(a + tw), 0, np.cos(a + tw)]); b = len(PP); L2 = L * (1.0 if seg > 1 else 1.1)
                    for j in range(seg + 1):
                        t = j / seg; p = np.array([o[0], -.012, o[1]]) + d * L2 * bend * .75 * t * t + np.array([0, 1, 0]) * L2 * t * (1 - .28 * bend * t); hw = w * fat * (1 - t ** 1.6) + .0003; nn = norm(np.array([0, .9, 0]) - d * .35 * t); c = cb + (ct - cb) * t ** .8
                        if j < seg: PP += [p - s * hw, p + s * hw]; N += [norm(nn - s * .35), norm(nn + s * .35)]; C += [c, c]
                        else: PP.append(p); N.append(nn); C.append(c)
                    for j in range(seg - 1): e = b + j * 2; F += [(e, e + 1, e + 3), (e, e + 3, e + 2)]
                    e = b + (seg - 1) * 2; F.append((e, e + 1, e + 2))
                if nm == 'green':
                    r2 = np.random.default_rng(880 + v); cc = r2.uniform(-.42, .42, (3, 2))   # clover
                    for i in range({3: 34, 2: 14, 1: 0}[seg]):
                        o = cc[r2.integers(3)] + r2.normal(0, .06, 2); h = r2.uniform(.025, .06); a0 = r2.uniform(0, 6.28); k = r2.uniform(.8, 1.1)
                        for e in range(3): a = a0 + e * 2.094; d = np.array([np.cos(a), .12, np.sin(a)]); s = np.array([-np.sin(a), 0, np.cos(a)]); b = len(PP); c0 = np.array([o[0], h, o[1]]); z = r2.uniform(.008, .013); PP += [c0, c0 + d * z - s * z * .65, c0 + d * z * 1.7, c0 + d * z + s * z * .65]; N += [np.array([0, 1, 0])] * 4; C += [np.array([.24, .35, .15]) * k, np.array([.30, .42, .19]) * k, np.array([.33, .45, .21]) * k, np.array([.30, .42, .19]) * k]; F += [(b, b + 1, b + 2), (b, b + 2, b + 3)]
                lods.append([(0, M(PP, N, np.zeros((len(PP), 2)), C, F))])
            write_bgm('%s/nature/models/turf_%s_%s.bgm' % (A, nm, 'ab'[v]), [mat], lods, (5.5, 11, 40), dict(tags=['grass', 'turf', nm], radius=.75, height=.2))

def litter(raw, A):
    """Fallen leaves lying at all angles on the forest floor, 1.2 m tiles."""
    lv = Sheet(leafset(raw, '012', 1) + leafset(raw, '011')[:6], 256); save('%s/%slitter_albedo.png' % (A, P), lv.t); save('%s/%slitter_normal.jpg' % (A, P), lv.n, 88)
    for v in range(3):
        r = np.random.default_rng(70 + v); ms, l1 = [], []; cl = r.uniform(-.45, .45, (3, 2))
        for i in range(15):
            a = r.uniform(0, 6.28); d = np.array([np.cos(a), r.uniform(-.1, .35), np.sin(a)]); d = norm(d); sd = norm(np.cross(d, (r.normal(0, .3), 1, r.normal(0, .3)))); L = r.uniform(.034, .055); k = r.integers(lv.k); o = cl[r.integers(3)] + r.normal(0, .09, 2); q = lv.quad(k, np.array([o[0], r.uniform(-.006, .008), o[1]]), d, sd, L, r.uniform(-.25, .3), 1)
            q.f = np.array([(0, 2, 8), (0, 8, 6), (6, 8, 11), (6, 11, 9)]); q.n[q.n[:, 1] < 0] *= -1; q.c *= r.uniform(.38, .75) * np.array([.92, .95, .95]); q = compact(q); ms.append(q)
            if i % 3 == 0: q = transform(q, None, (0, 0, 0)); l1.append(q)
        write_bgm('%s/nature/models/litter_%s.bgm' % (A, 'abc'[v]), [dict(fol('litter', .4, 0, .8, .15))], [[(0, merge(ms))], [(0, merge(l1))]], (8, 20), dict(tags=['litter'], radius=.8, height=.05))

def main(raw, A, only):
    go = lambda n: not only or any(n.startswith(o) for o in only)
    B = {'boulder_a': ('boulder_01', None, dict(height=2.3, tags=('rock', 'boulder', 'granite'), dist=(24, 60, 140), tris=(4200, 1100, 260), sink=.12))}
    for i, k in enumerate(list(parts(raw, 'rock_moss_set_02'))[:3]): B['boulder_' + 'bcd'[i]] = ('rock_moss_set_02', k, dict(size=3.4, tags=('rock', 'boulder', 'granite', 'mossy'), dist=(24, 60, 140), tris=(3400, 900, 220), sink=.15))
    for i, k in enumerate(list(parts(raw, 'rock_moss_set_01'))[:4]): B['rock_moss_' + 'abcd'[i]] = ('rock_moss_set_01', k, dict(size=1.7, tags=('rock', 'mossy'), tris=(1800, 520, 130), sink=.15))
    for i, k in enumerate(list(parts(raw, 'rock_moss_set_02'))[3:6]): B['rock_' + 'abc'[i]] = ('rock_moss_set_02', k, dict(size=1.6, tags=('rock', 'granite'), tris=(1800, 520, 130), sink=.15))
    B['rock_d'] = ('rock_09', None, dict(size=1.9, tags=('rock',), tris=(1800, 520, 130), sink=.1)); B['cliff_a'] = ('rock_face_01', None, dict(tags=('cliff', 'rock'), tris=(5000, 1400, 320), dist=(40, 90, 200), sink=.03)); B['cliff_b'] = ('rock_face_02', None, dict(tags=('cliff', 'rock'), tris=(5000, 1400, 320), dist=(40, 90, 200), sink=.03))
    for i, k in enumerate(list(parts(raw, 'rock_moss_set_01'))[4:7]): B['stone_' + 'abc'[i]] = ('rock_moss_set_01', k, dict(size=.36, tags=('stone',), tris=(420, 110, 40), dist=(9, 22, 45), sink=.2, col=0))
    B['stump_a'] = ('tree_stump_01', None, dict(height=.75, tags=('stump', 'deadwood'), tris=(3000, 800, 200), sink=.05, col=.42)); B['stump_b'] = ('tree_stump_02', None, dict(height=.8, tags=('stump', 'deadwood'), tris=(3000, 800, 200), sink=.05, col=.42))
    B['giant_log_a'] = ('dead_tree_trunk_02', None, dict(tags=('log', 'deadwood', 'giant'), size=12.0, log=True, tris=(4200, 1200, 320), dist=(26, 65, 200), sink=.12))
    B['log_a'] = ('dead_tree_trunk', None, dict(tags=('log', 'deadwood'), size=5.0, log=True, tris=(3200, 900, 220), dist=(18, 48, 130), sink=.12)); B['log_b'] = ('dead_tree_trunk_02', None, dict(tags=('log', 'deadwood'), size=4.6, log=True, tris=(3200, 900, 220), dist=(18, 48, 130), sink=.12))
    for i, k in enumerate(list(parts(raw, 'dry_branches_medium_01'))[:4]): B['branch_' + 'abcd'[i]] = ('dry_branches_medium_01', k, dict(tags=('branch', 'deadwood'), tris=(700, 220, 60), dist=(10, 24, 45), sink=.06, col=0))
    B['driftwood_a'] = ('dead_quiver_trunk', None, dict(tags=('log', 'driftwood', 'deadwood'), size=3.2, log=True, rot=np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]], float), tris=(1800, 520, 130), dist=(16, 42, 120), sink=.15)); B['driftwood_b'] = ('dead_tree_trunk', None, dict(tags=('log', 'driftwood', 'deadwood'), size=3.4, log=True, tris=(1800, 520, 130), dist=(16, 42, 120), sink=.15, pale=True))
    B['desert_rock_a'] = ('namaqualand_boulder_05', None, dict(size=2.6, tags=('rock', 'sandstone', 'desert'), tris=(2000, 560, 140), sink=.12)); B['desert_rock_b'] = ('namaqualand_boulder_03', None, dict(size=2.2, tags=('rock', 'sandstone', 'desert'), tris=(2000, 560, 140), sink=.12)); B['coast_rock_a'] = ('coast_rocks_05', None, dict(tags=('rock', 'coast'), tris=(3200, 900, 240), dist=(20, 50, 160), sink=.1))
    for n, (s, k, kw) in B.items():
        if go(n):
            try: solid(raw, A, n, s, k, **kw)
            except Exception as e: print('!!', n, repr(e))
    if go('fern'):
        for i, q in enumerate(('a', 'b', 'c')): plant(raw, A, 'fern_' + q, 'fern_02', [q], (800, 1100, 1100)[i], (12, 34), 1.0 if i else 1.25, ('fern', 'plant'), .5, .32)
    for n, s, nodes, t, sc, c, sp in (('nettle_a', 'nettle_plant', ['a', 'b', 'c', 'd'], 900, 1.0, 3, .22), ('dock_a', 'weed_plant_02', ['a', 'b', 'c'], 700, 1.0, 2, .2), ('periwinkle_a', 'periwinkle_plant', ['_01', '_03', '_05'], 900, 1.0, 2, .2), ('celandine_a', 'celandine_01', ['a', 'b', 'c', 'd'], 900, .95, 4, .25), ('dandelion_a', 'dandelion_01', ['a', 'b', 'c', 'd'], 900, 1.2, 3, .3), ('herb_a', 'shrub_03', ['a', 'b', 'c', 'd'], 1000, 1.1, 4, .22), ('herb_b', 'shrub_04', ['shrub_04'], 1000, 1.0, 1, 0)):
        if go(n):
            try: plant(raw, A, n, s, nodes, t, (9, 26), sc, ('flower' if s[:4] in ('cela', 'dand', 'peri') else 'plant',), .7, .33, count=c, spread=sp)
            except Exception as e: print('!!', n, repr(e))
    for n, s in (('anthurium_a', 'anthurium_botany_01'), ('calathea_a', 'calathea_orbifolia_01')):
        if go(n):
            try: plant(raw, A, n, s, list(parts(raw, s))[:3], 1600, (14, 40), 1.0, ('plant', 'tropical'), .3, .34, count=1)
            except Exception as e: print('!!', n, repr(e))
    if go('grass'): grass(raw, A)
    if go('turf'): turf(raw, A)
    if go('litter'): litter(raw, A)
    if go('meadow'): meadow(raw, A)
    if go('snow') or go('floor'): snow(raw, A)
    if go('floor'): floor(raw, A)
    if go('reeds'): reeds(raw, A)
    if go('rock_snow'): snowrock(raw, A)

if __name__ == '__main__': main(sys.argv[1], sys.argv[2], sys.argv[3:])
