"""Palms, cacti, lavender, dune grass and the windmill (.bgm). Usage: exotic.py <raw dir> <work assets dir> [names]"""
import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from scipy import ndimage
from common import *
from trees import tube, path, impostors, Spec, P, at
from rocks import boxuv, mesh, simplify
from gltf_to_bgm import parts, tx, fol, upnormals, lift

BK = lambda b, **k: dict(name='bark_' + b, albedo='nature/bark/%s_albedo.jpg' % b, normal='nature/bark/%s_normal.jpg' % b, orm='nature/bark/%s_orm.jpg' % b, rough=.9, **k)

def palm(A, kind, seed, H, lean, nf, fl):
    r = np.random.default_rng(seed); az = r.uniform(0, 6.28); n = 11; t = np.linspace(0, 1, n); x = lean * H * (t ** 1.7) * .9 + .12 * np.sin(t * 6 + seed); tr = np.stack([np.cos(az) * x, t * H, np.sin(az) * x], 1); tr = np.vstack([tr[0] - (0, .3, 0), tr]); rad = lambda y: .13 + .07 * np.exp(-max(y, 0) / .5) + .03 * (1 - y / H)
    wood = [tube(tr[::s] if (len(tr) - 1) % s == 0 else np.vstack([tr[:-1:s], tr[-1:]]), [rad(p[1]) for p in (tr[::s] if (len(tr) - 1) % s == 0 else np.vstack([tr[:-1:s], tr[-1:]]))], k, .8) for s, k in ((1, 11), (2, 7), (4, 5))]
    top = tr[-1]; L = []
    for seg, step in ((7, 1), (4, 1), (2, 2)):
        rr = np.random.default_rng(seed + 5); PP, N, U, C, F = [], [], [], [], []
        for i in range(nf):
            a = i * 2.39996 + rr.uniform(-.1, .1); q = i / nf; el = 1.35 - 1.75 * q + rr.uniform(-.1, .1); l = fl * rr.uniform(.85, 1.1); d0 = np.array([np.cos(a) * np.cos(el), np.sin(el), np.sin(a) * np.cos(el)]); bend = 1.15 + .5 * q; sh = .62 + .38 * (1 - q) if q > .35 else 1.0; dead = q > .93
            if i % step: continue
            p = top.copy(); d = d0; b = len(PP); w = l * .19 * (1.25 if step > 1 else 1)
            for k in range(seg + 1):
                v = k / seg; sd = norm(np.cross(d, (0, 1, 0)) if abs(d[1]) < .98 else np.array([-np.sin(a), 0, np.cos(a)])); up = np.cross(sd, d); hang = .35 + .25 * v; c = sh * (.72 + .28 * v) * np.array((1.35, .95, .75) if dead else (1, 1, 1))
                for e in (-1, 0, 1): PP.append(p + sd * e * w - up * abs(e) * w * hang); N.append(norm(up * .7 + sd * e * .35 + np.array([0, .35, 0]))); U.append((.5 + e * .295, 1 - v)); C.append(c)
                d = norm(d + np.array([0, -bend / seg, 0])); p = p + d * l / seg
            for k in range(seg):
                for e in range(2): j = b + k * 3 + e; F += [(j, j + 1, j + 4), (j, j + 4, j + 3)]
        L.append(M(PP, N, U, np.clip(C, 0, 1), F))
    return dict(H=H + 1.2, y0=H - 1.5), L, wood, tr

def palms(A):
    s = Spec(kind='palm', variants=3); b = img(A + '/nature/bark/palm_albedo.jpg'); tex = {'bark': np.dstack([b, np.ones(b.shape[:2])]), 'twig': img(A + '/nature/foliage/palm_frond_albedo.png', 'RGBA')}
    q = [palm(A, 'coconut', 500 + i, h, l, 24, 3.4) for i, (h, l) in enumerate(((9.5, .28), (8, .45), (11, .12)))]; imp = impostors(s, tex, [x[:3] for x in q], A + '/nature/models', 'palm')
    fr = dict(name='palm_frond', kind='foliage', albedo='nature/foliage/palm_frond_albedo.png', normal='nature/foliage/palm_frond_normal.png', cutoff=.36, wind=.12, rough=.5, double=True, transl=.5); im = dict(name='imp_palm', kind='foliage', albedo=P + 'imp_palm_albedo.png', normal=P + 'imp_palm_normal.jpg', cutoff=.33, rough=.85, double=True, transl=.25)
    for i, (g, leaf, wood, tr) in enumerate(q): write_bgm('%s/nature/models/palm_%s.bgm' % (A, 'abc'[i]), [BK('palm', parallax=.02), fr, im], [[(0, wood[k]), (1, leaf[k])] for k in range(3)] + [[(2, imp[i])]], (22, 50, 110, 9999), dict(tags=['tree', 'palm', 'tropical'], radius=4, height=g['H'], col_r=.2, col_h=g['H'] * .9, perches=[tr[-1] + (0, .25, 0)], nests=[tr[-1] + (0, .2, 0)]))
    small = palm(A, 'young', 520, .5, .1, 13, 1.7); write_bgm(A + '/nature/models/palm_young_a.bgm', [BK('palm'), fr], [[(0, small[2][k]), (1, small[1][k])] for k in range(3)], (12, 30, 90), dict(tags=['bush', 'palm', 'tropical'], radius=1.6, height=1.8))

def cactus_skin(A):
    """Waxy green skin; U = one rib (0 / 1 groove, .5 crest) with woolly areoles and spines on the crest."""
    r = np.random.default_rng(4); S = 512; y, x = np.mgrid[0:S, 0:S] / S; n = ndimage.gaussian_filter(r.normal(0, 1, (S, S)), 5, mode='wrap'); n /= n.std(); f = ndimage.gaussian_filter(r.normal(0, 1, (S, S)), 1, mode='wrap'); f /= f.std(); rib = np.sin(x * np.pi)
    c = np.array([.40, .47, .30]) * (.62 + .38 * rib)[..., None] * (1 + .05 * n + .03 * f)[..., None]; k = np.clip((n - 1.2) * .8, 0, .6)[..., None]; c = c * (1 - k) + np.array([.52, .46, .34]) * k; h = rib * .4
    for i in range(12):
        cy = (i + .5) / 12; dy = (y - cy + .5) % 1 - .5; d = np.hypot((x - .5) * .55, dy * 1.0); m = np.clip(1.6 - d / .008, 0, 1)[..., None]; c = c * (1 - m) + np.array([.78, .72, .60]) * m; h = np.maximum(h, m[..., 0] * .8)
        for a in np.linspace(0, 2 * np.pi, 11)[:-1] + .2 * i: L = .045; u, v = (x - .5) * .55, dy; q = np.clip(u * np.cos(a) + v * np.sin(a), 0, L); e = np.hypot(u - q * np.cos(a), v - q * np.sin(a)); m = np.clip(1.4 - e / .0016, 0, 1)[..., None] * .9; c = c * (1 - m) + np.array([.80, .74, .62]) * m; h = np.maximum(h, m[..., 0])
    g = np.gradient(ndimage.gaussian_filter(h, .8)); nn = norm(np.dstack([-g[1] * 9, g[0] * 9, np.ones((S, S))])); save(A + '/' + P + 'cactus_albedo.jpg', c, 92); save(A + '/' + P + 'cactus_normal.jpg', nn * .5 + .5, 90); save(A + '/' + P + 'cactus_orm.jpg', np.dstack([.55 + .45 * rib, np.full((S, S), .55), h]), 88)

def ribbed(pts, rad, ribs, sub, amp, tile=.55):
    """Tube with ribs; sub = vertices per rib (2 or 4), rounded end."""
    pts = np.asarray(pts, float); d = norm(np.vstack([pts[1] - pts[0], pts[2:] - pts[:-2], pts[-1] - pts[-2]])); u = norm(np.cross(d[0], (1, 0, .02) if abs(d[0][0]) < .8 else (0, 0, 1))); K = ribs * sub; PP, U, C, F = [], [], [], []; v = 0
    for i in range(len(pts)):
        u = norm(u - d[i] * np.dot(u, d[i])); w = np.cross(d[i], u); v += np.linalg.norm(pts[i] - pts[i - 1]) if i else 0
        for k in range(K + 1): a = 2 * np.pi * k / K; f = (k % sub) / sub; q = np.sin(f * np.pi); PP.append(pts[i] + (u * np.cos(a) + w * np.sin(a)) * rad[i] * (1 - amp + amp * q)); U.append((k / sub, -v / tile)); C.append((.62 + .38 * q,) * 3)
    for i in range(len(pts) - 1):
        for k in range(K): a = i * (K + 1) + k; F += [(a, a + K + 2, a + 1), (a, a + K + 1, a + K + 2)]
    m = M(PP, None, U, C, F); fn = np.cross(m.p[m.f[:, 1]] - m.p[m.f[:, 0]], m.p[m.f[:, 2]] - m.p[m.f[:, 0]]); mid = m.p[m.f].mean(1); ax = pts[np.argmin(((mid[:, None] - pts[None]) ** 2).sum(2), 1)]
    if (fn * (mid - ax)).sum() < 0: m.f = m.f[:, ::-1]; fn = -fn
    n = np.zeros_like(m.p); [np.add.at(n, m.f[:, k], fn) for k in range(3)]; m.n = norm(n); return m

def cacti(A):
    cactus_skin(A); mt = dict(name='cactus', albedo=P + 'cactus_albedo.jpg', normal=P + 'cactus_normal.jpg', orm=P + 'cactus_orm.jpg', rough=.6); dome = lambda r, L, n: ([(1 - np.exp(-(L - y) * 5.5 / max(r, .05) * .5)) for y in np.linspace(0, L, n)])
    for v, (H, arms) in enumerate(((5.2, 3), (4.0, 1), (6.2, 5))):
        lods = []
        for ribs, sub, n in ((16, 2, 16), (11, 2, 9), (7, 1, 5)):
            r = np.random.default_rng(600 + v); q = []; R = .24; y = np.concatenate([np.linspace(-.2, H - .3, n), H - np.array([.18, .08, .02, 0])]) if n > 5 else np.concatenate([np.linspace(-.2, H - .2, n), [H]]); rad = [R * (.86 + .14 * np.sin(min(1, max(t, 0) / H * 1.3) * np.pi)) * np.sqrt(max(.002, min(1, (H - t) / .3) * (2 - min(1, (H - t) / .3)))) for t in y]; q.append(ribbed(np.stack([.04 * np.sin(y), y, .04 * np.cos(y * .8)], 1), rad, ribs, sub, .20))
            for i in range(arms):
                a = i * 2.4 + r.uniform(0, 1); y0 = H * r.uniform(.32, .55); out = r.uniform(.45, .62); h = r.uniform(.9, 1.9); d = np.array([np.cos(a), 0, np.sin(a)]); s = np.linspace(0, 1, 6 if n > 9 else 4); bend = [d * out * np.sin(t * np.pi / 2) + np.array([0, y0 + .35 * (1 - np.cos(t * np.pi / 2)), 0]) for t in s]; up = np.concatenate([np.linspace(.2, h - .2, 5 if n > 9 else 2), h - np.array([.12, .05, .01])]) if n > 5 else np.array([h - .15, h]); pts = np.vstack([bend, [bend[-1] + (0, t, 0) for t in up]]); L = h; ra = [.145] * len(bend) + [.155 * np.sqrt(max(.003, min(1, (h - t) / .2) * (2 - min(1, (h - t) / .2)))) for t in up]; q.append(ribbed(pts, ra, max(5, ribs - 4), sub, .2))
            lods.append([(0, merge(q))])
        write_bgm('%s/nature/models/saguaro_%s.bgm' % (A, 'abc'[v]), [mt], lods, (16, 45, 9999), dict(tags=['cactus', 'saguaro', 'desert'], radius=H * .55, height=H, col_r=.3, col_h=H, perches=[(0.04 * np.sin(H), H + .01, .04 * np.cos(H * .8))]))
    for v in range(2):
        lods = []
        for ribs, sub, n in ((20, 2, 12), (14, 2, 7), (9, 1, 5)):
            r = np.random.default_rng(620 + v); q = []
            for i in range(1 if v == 0 else 4): R = .34 if v == 0 else r.uniform(.14, .24); hh = R * 2.1; t = np.linspace(-.6, 1.555, n); y = R * .5 + np.sin(t) * hh * .5; rad = np.maximum(.02, np.cos(t) * R); o = np.array([0, 0, 0]) if v == 0 else np.array([np.cos(i * 1.9) * .3, 0, np.sin(i * 1.9) * .3]); q.append(ribbed(np.stack([np.zeros(n), y, np.zeros(n)], 1) + o, rad, ribs, sub, .16, .45))
            lods.append([(0, merge(q))])
        write_bgm('%s/nature/models/barrel_%s.bgm' % (A, 'ab'[v]), [mt], lods, (9, 24, 70), dict(tags=['cactus', 'barrel', 'desert'], radius=.6, height=.75, col_r=.3, col_h=.7, perches=[(0, .74, 0)] if v == 0 else []))
    for v in range(2):
        lods = []
        for res in (6, 4, 3):
            r = np.random.default_rng(640 + v); q = []; todo = [(np.array([r.uniform(-.25, .25), 0, r.uniform(-.25, .25)]), np.array([0, 1., 0]), r.uniform(0, 3.14), 0) for _ in range(5)]
            while todo:
                b, d, a, lv = todo.pop(0); L = r.uniform(.22, .30) * (1 - .1 * lv); s = norm(np.cross(d, (np.cos(a), .1, np.sin(a)))); nn = np.cross(s, d); PP, N, U, C, F = [], [], [], [], []
                for i in range(res + 1):
                    for j in range(res * 2 + 1): t = np.pi * i / res; f = 2 * np.pi * j / (res * 2); w = np.sin(t); x, z = np.cos(f) * w * .42 * (1 - .18 * np.cos(t + .3)), np.sin(f) * w * .07; PP.append(b + d * L * (.5 - .5 * np.cos(t)) + s * x * L + nn * z * L); N.append(norm(nn * np.sin(f) * 3 + s * np.cos(f) * w * .6 - d * np.cos(t) * .5)); U.append((.5 + x * 2.2 + (0 if z >= 0 else 1), .5 * i / res * 1.1)); C.append(((.7 + .3 * min(1, lv / 1.5 + i / res * .5)),) * 3)
                k = res * 2 + 1
                for i in range(res):
                    for j in range(res * 2): e = i * k + j; F += [(e, e + 1, e + k + 1), (e, e + k + 1, e + k)]
                m = M(PP, N, U, C, F); fn = np.cross(m.p[m.f[:, 1]] - m.p[m.f[:, 0]], m.p[m.f[:, 2]] - m.p[m.f[:, 0]]); m.f = m.f[:, ::-1] if (fn * m.n[m.f[:, 0]]).sum() < 0 else m.f; q.append(m)
                if lv < 2:
                    for _ in range(1 if lv else 2): e = r.uniform(-.7, .7); todo.append((b + d * L * (.96 - .25 * abs(e)) + s * L * .33 * e, norm(d * .7 + s * e * 1.1 + nn * r.uniform(-.35, .35) + (0, .35, 0)), a + r.uniform(-.7, .7), lv + 1))
            lods.append([(0, merge(q))])
        write_bgm('%s/nature/models/prickly_pear_%s.bgm' % (A, 'ab'[v]), [mt], lods, (9, 26, 90), dict(tags=['cactus', 'prickly_pear', 'desert'], radius=.8, height=1.0, col_r=.35, col_h=.9))

def lavender(A):
    F_ = dict(name='lavender', kind='foliage', albedo='nature/foliage/lavender_albedo.png', normal='nature/foliage/lavender_normal.png', cutoff=.34, wind=.7, rough=.7, double=True, transl=.4, shadow=False)
    for v in range(2):   # a bush of a row: about 0.9 m long, 0.6 m high dome of stalk fans
        r = np.random.default_rng(700 + v); L0, L1 = [], []
        for i in range(26):
            a = r.uniform(0, 6.28); e = np.sqrt(r.uniform(0, 1)); o = np.array([np.cos(a) * e, 0, np.sin(a) * e]); b = o * np.array([.30, 0, .26]) + (0, -.03, 0); d = norm(o * .75 + np.array([0, 1, 0])); s = norm(np.cross(d, (r.normal(), .1, r.normal()))); h = r.uniform(.46, .62); w = h * .5; c = r.integers(4); u0, v0 = (c % 2) * .5, (c // 2) * .5; f = r.uniform(.8, 1.08); n = norm(o * .6 + np.array([0, .8, 0]))
            q = M([b - s * w * .8, b + s * w * .8, b + d * h + s * w, b + d * h - s * w], np.tile(n, (4, 1)), [(u0 + .01, v0 + .5), (u0 + .49, v0 + .5), (u0 + .49, v0 + .005), (u0 + .01, v0 + .005)], [(f * .5,) * 3] * 2 + [(f,) * 3] * 2, [(0, 1, 2), (0, 2, 3)]); L0.append(q)
            if i % 4 == 0: q = q.copy(); q.p = b + (q.p - b) * np.array([1.5, 1.05, 1.5]); L1.append(q)
        write_bgm('%s/nature/models/lavender_%s.bgm' % (A, 'ab'[v]), [F_], [[(0, merge(L0))], [(0, merge(L1))]], (16, 110), dict(tags=['flower', 'lavender', 'bush'], radius=.55, height=.6))

def dune(raw, A):
    g = parts(raw, 'grass_medium_02'); t = img(A + '/nature/foliage/grass_dune_albedo.png', 'RGBA'); n = tx(raw, 'grass_medium_02', 'nor_gl'); rng = np.random.default_rng(31); keys = list(g); C, Al, N = [], [], []
    for i in range(4):
        ms = []
        for j in range(26): q = upnormals(merge([m for _, m in g[keys[rng.integers(len(keys))]]]), .35); s = .95 * rng.uniform(.4, 1) / q.p[:, 1].max(); q.p = q.p * np.array([min(s, 1.15), s, min(s, 1.15)]); q.c *= rng.uniform(.65, 1.1); ms.append(transform(q, rot_y(rng.uniform(0, 6.28)), (rng.normal(0, .07), 0, rng.normal(0, .07))))
        m = merge(ms); m.c *= np.clip(.55 + .45 * m.p[:, 1:2] / .4, .5, 1); c, a, nn, _ = bake([(m, t, n)], np.eye(3), -.5, .5, 0, 1, 512, 512, 3, .4); C.append(c); Al.append(a); N.append(nn)
    save(A + '/' + P + 'dune_grass_albedo.png', np.dstack([np.hstack(C), np.clip(np.hstack(Al) * 1.5, 0, 1)])); save(A + '/' + P + 'dune_grass_normal.jpg', resize(np.hstack(N), 1024, 256), 88)
    for v in range(2):
        r = np.random.default_rng(720 + v); L0, L1 = [], []
        for i in range(7):
            o = np.array([r.uniform(-.45, .45), -.03, r.uniform(-.45, .45)]); a0 = r.uniform(0, 3.14); s = r.uniform(.65, 1.1)
            for e in range(3): a = a0 + e * 1.047; d = np.array([np.cos(a), 0, np.sin(a)]) * .5 * s; c = r.integers(4) / 4; f = r.uniform(.85, 1.05); q = M([o - d, o + d, o + d + (0, s, 0), o - d + (0, s, 0)], np.tile(norm(np.array([-d[2] * .5, 1, d[0] * .5])), (4, 1)), [(c + .003, .997), (c + .247, .997), (c + .247, .003), (c + .003, .003)], [(f * .8,) * 3] * 2 + [(f,) * 3] * 2, [(0, 1, 2), (0, 2, 3)]); L0.append(q); L1 += [q] if e == 0 else []
        write_bgm('%s/nature/models/dune_grass_%s.bgm' % (A, 'ab'[v]), [fol('dune_grass', .34, 1.2, .7, .5)], [[(0, merge(L0))], [(0, merge(L1))]], (18, 90), dict(tags=['grass', 'dune', 'coast'], radius=.9, height=1))

def windmill(A, raw):
    """Stone tower mill; the sails are a separate model with the hub at the origin (rotate about Z), mount at (0, 9.6, 3.05)."""
    st = dict(name='mill_stone', albedo=P + 'rocks_limestone_albedo', normal=P + 'rocks_limestone_normal', orm=P + 'rocks_limestone_orm', rough=.9, tint=(.95, .9, .82)); wd = dict(name='mill_wood', albedo=P + 'planks_albedo.jpg', normal=P + 'planks_normal.jpg', orm=P + 'planks_orm.jpg', rough=.85)
    for k, o in (('diff', 'albedo'), ('nor_gl', 'normal'), ('arm', 'orm')): save(A + '/' + P + 'planks_%s.jpg' % o, resize(img('%s/tex/weathered_planks_%s_2k.jpg' % (raw, k)), 1024), 88)
    def box(c, s, R=np.eye(3), shade=1.0):
        q = []
        for ax in range(3):
            for sg in (-1, 1):
                v = np.zeros((4, 3)); a, b = (ax + 1) % 3, (ax + 2) % 3; v[:, ax] = sg; v[:, a] = [-1, 1, 1, -1]; v[:, b] = [-1, -1, 1, 1]; n = np.zeros(3); n[ax] = sg; p = v * np.array(s) / 2; long = np.argmax(s); o = [i for i in range(3) if i != ax]; uu, vv = (o[0], o[1]) if o[1] == long else (o[1], o[0]); q.append(M(p @ R.T + c, np.tile(n @ R.T, (4, 1)), np.stack([p[:, uu] / 1.5, p[:, vv] / 1.5], 1), np.full((4, 3), shade), [(0, 1, 2), (0, 2, 3)] if sg > 0 else [(0, 2, 1), (0, 3, 2)]))
        return merge(q)
    lods, sl = [], []
    for sides in (28, 16, 9):
        t = tube(np.array([(0, y, 0) for y in (-.5, 0, 1.5, 3.5, 5.5, 7.5, 9.0)]), [3.05, 3.0, 2.85, 2.65, 2.45, 2.25, 2.1], sides, 1.8); t.c *= np.clip(.65 + .35 * np.maximum(t.p[:, 1:2], 0) / 1.2, .65, 1); cap = tube(np.array([(0, 9.0, 0), (0, 9.25, 0), (0, 10.2, 0), (0, 11.1, 0), (0, 11.5, 0)]), [2.45, 2.4, 1.75, .8, .05], sides, 1.5); w = [cap, box((0, 9.6, 2.2), (.35, .35, 2.0)), box((0, 1.15, 2.83), (1.15, 2.3, .22), shade=.7)] + [box((np.sin(a) * r, y, np.cos(a) * r), (.7, .95, .2), rot_y(a), .45) for a, y, r in ((1.6, 3.4, 2.62), (-1.4, 5.6, 2.42), (.4, 6.4, 2.34))]; lods.append([(0, t), (1, merge(w))])
    for lv in range(3):
        q = []
        for i in range(4):
            a = i * np.pi / 2 + .3; c, s = np.cos(a), np.sin(a); R = np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]]) @ np.array([[1, 0, 0], [0, 1, 0], [0, 0, 1.]]); q.append(box(R @ np.array([0, 2.9, 0]), (.17, 5.8, .14), R))
            if lv == 2: q.append(box(R @ np.array([.55, 3.4, .02]), (1.0, 4.4, .03), R)); continue
            q += [box(R @ np.array([x, 3.4, .02]), (.06, 4.5, .05), R) for x in (.38, .72, 1.05)] + [box(R @ np.array([.55, y, 0]), (1.1, .06, .05), R) for y in np.linspace(1.2, 5.6, 12 if lv == 0 else 7)]
        sl.append([(0, merge(q + [box((0, 0, .05), (.5, .5, .35))]))])
    write_bgm(A + '/nature/models/windmill.bgm', [st, wd], lods, (45, 110, 9999), dict(tags=['structure', 'windmill'], radius=6, height=11.5, col_r=2.9, col_h=11.3, perches=[(0, 11.52, 0)])); write_bgm(A + '/nature/models/windmill_sails.bgm', [wd], sl, (45, 110, 9999), dict(tags=['structure', 'windmill_part'], radius=5.9, height=5.8))

if __name__ == '__main__':
    raw, A, only = sys.argv[1], sys.argv[2], sys.argv[3:]; go = lambda n: not only or n in only
    if go('palm'): palms(A)
    if go('cactus'): cacti(A)
    if go('lavender'): lavender(A)
    if go('dune'): dune(raw, A)
    if go('windmill'): windmill(A, raw)
