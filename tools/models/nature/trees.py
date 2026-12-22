"""Procedural trees from real parts: tapered, flared, bark-textured branching and twig cards (twigs.py). Writes .bgm with LOD0-2 and a
baked 3-plane + top impostor (LOD3). Usage: trees.py <repo assets dir> [names]"""
import os, sys
import numpy as np
from common import *

G = 2.399963
class Spec:
    """h height, cb crown base (fraction), cr crown radius, r trunk radius at breast height (metres)."""
    def __init__(s, **k):
        s.h, s.cb, s.cr, s.r, s.kind = 12, .3, 3.5, .2, 'broad'; s.flare = 1.0; s.wob = .25; s.tile = 1.0; s.n1 = 14; s.n2 = 7; s.card = .62; s.dens = 1.0; s.pitch = (1.2, .45); s.up = .5
        s.shape = lambda t: np.sqrt(max(0, 1 - (1.35 * t - .35) ** 2)); s.droop = 0; s.snow = False; s.leader = .85; s.dead = False; s.tags = ['tree']; s.variants = 3; s.tint = (1, 1, 1); s.wind = .3; s.lobes = 5
        s.bark = s.twig = None; s.hvar = .08; s.stubs = 0; s.dist = (15, 36, 78); s.branch_tint = (1, 1, 1); s.upper = None; s.parallax = .03; s.el = 0.0; s.ivy = 0
        s.__dict__.update(k)

def tube(pts, rad, sides, tile, lobes=0, flare=0.0, tint=None, seed=0):
    pts = np.asarray(pts); n = len(pts); d = norm(np.vstack([pts[1] - pts[0], pts[2:] - pts[:-2], pts[-1] - pts[-2]])) if n > 2 else norm(np.repeat((pts[1] - pts[0])[None], 2, 0))
    u = norm(np.cross(d[0], (1, 0, .01) if abs(d[0][0]) < .8 else (0, 0, 1))); rep = max(1, int(round(2 * np.pi * rad[min(1, n - 1)] / tile)))
    P, N, U, C, F = [], [], [], [], []; v = 0.0
    for i in range(n):
        u = norm(u - d[i] * np.dot(u, d[i])); w = np.cross(d[i], u)
        if i: v += np.linalg.norm(pts[i] - pts[i - 1])
        for k in range(sides + 1):
            a = 2 * np.pi * (k % sides) / sides; q = u * np.cos(a) + w * np.sin(a); r = rad[i]
            if lobes:
                e = np.exp(-max(0, pts[i][1]) / .38); r = r * (1 + flare * e * (.55 + .6 * max(0, np.cos(a * lobes + seed + .8 * np.sin(a * 2 + seed))) ** 2)) * (1 + .06 * np.sin(3 * a + seed + pts[i][1] * .7))
            P.append(pts[i] + q * r); N.append(q); U.append((k / sides * rep, -v / tile)); c = .55 + .45 * min(1, max(0, pts[i][1]) / .5) if lobes else 1.0
            C.append(np.array(tint(pts[i][1]) if tint else (1, 1, 1)) * c)
    s = sides + 1
    for i in range(n - 1):
        for k in range(sides): a, b = i * s + k, i * s + k + 1; F += [(a, b + s, b), (a, a + s, b + s)]
    m = M(P, N, U, C, F)
    if lobes: m.n = smooth(m)
    # outward winding
    fn = np.cross(m.p[m.f[:, 1]] - m.p[m.f[:, 0]], m.p[m.f[:, 2]] - m.p[m.f[:, 0]])
    if (fn * m.n[m.f[:, 0]]).sum() < 0: m.f = m.f[:, ::-1]
    return m

def smooth(m):
    fn = np.cross(m.p[m.f[:, 1]] - m.p[m.f[:, 0]], m.p[m.f[:, 2]] - m.p[m.f[:, 0]]); _, inv = np.unique(np.round(m.p, 4), axis=0, return_inverse=True); inv = inv.reshape(-1); n = np.zeros((inv.max() + 1, 3))
    for k in range(3): np.add.at(n, inv[m.f[:, k]], fn)
    n = norm(n)[inv]; s = np.sign((n * m.n).sum(1)); return n * np.where(s == 0, 1, s)[:, None]

def at(pts, t):
    k = min(max(t, 0) * (len(pts) - 1), len(pts) - 1.001); j = int(k); return pts[j] + (pts[j + 1] - pts[j]) * (k - j), norm(pts[j + 1] - pts[j])

def path(p, d, L, bend, n, rng, wob):
    out = [np.array(p, float)]; d = norm(d)
    for i in range(n): d = norm(d + np.array(bend) / n + rng.normal(0, wob, 3) / n); out.append(out[-1] + d * L / n)
    return np.array(out)

class Card:  # base, direction, width axis, length, atlas cell, droop, priority
    __slots__ = ('b', 'd', 's', 'l', 'c', 'k', 'pr')
    def __init__(s, b, d, w, l, c, k, pr): s.b, s.d, s.s, s.l, s.c, s.k, s.pr = b, d, w, l, c, k, pr

def cards_mesh(cs, center, scale, segs, cw=1.0, radial=.65, ao=None):
    """Bent strips; normals lean to the outside of the crown, colour carries the crown occlusion."""
    P, N, U, C, F = [], [], [], [], []
    for c in cs:
        l = c.l * scale; hw = l * .5 * cw; n0 = norm(np.cross(c.s, c.d)); mid = c.b + c.d * l * .5; o = norm((mid - center) * np.array([1, .8, 1]))
        if np.dot(n0, o) < 0: sd = -c.s; n0 = -n0
        else: sd = c.s
        u0, v0 = (c.c % 2) * .5, (c.c // 2) * .5; b = len(P); sh = ao(mid)
        for i in range(segs + 1):
            t = i / segs; p = c.b + c.d * l * t + np.array([0, -1, 0]) * c.k * l * t * t
            for e in (-1, 1):
                P.append(p + sd * hw * e); N.append(norm(o * radial + n0 * (1 - radial) + np.array([0, .15, 0]))); U.append((u0 + .25 + e * .25 * cw, v0 + .5 - .5 * t)); C.append((sh * (.8 + .2 * t),) * 3)
        for i in range(segs): a = b + i * 2; F += [(a, a + 1, a + 3), (a, a + 3, a + 2)]
    return M(P, N, U, C, F)

def grow(s, seed):
    rng = np.random.default_rng(seed); H = s.h * rng.uniform(1 - s.hvar, 1 + s.hvar); con = s.kind == 'spruce'; n = 14
    trunk = np.zeros((n + 1, 3)); trunk[:, 1] = np.linspace(0, H * (1 if con or s.kind == 'pine' else s.leader), n + 1); ph = rng.uniform(0, 6.28, 4)
    t = np.linspace(0, 1, n + 1); amp = s.wob * H / 12
    trunk[:, 0] += amp * (np.sin(t * 5 + ph[0]) - np.sin(ph[0])) * t ** .7 + amp * .3 * np.sin(t * 13 + ph[1]) * t; trunk[:, 2] += amp * (np.sin(t * 4.3 + ph[2]) - np.sin(ph[2])) * t ** .7
    # denser rings near the ground for the root flare
    trunk = np.vstack([trunk[0] - (0, .3, 0)] + [at(trunk, y / trunk[-1][1])[0] for y in (0.02, .15, .32, .6, 1.1)] + [p for p in trunk if p[1] > 1.6])
    top = trunk[-1][1]; rt = lambda y: max(.012, s.r * (1.06 - .94 * (max(y, 0) / top) ** (.95 if con else .8)))
    on = lambda y: np.array([np.interp(y, trunk[:, 1], trunk[:, 0]), y, np.interp(y, trunk[:, 1], trunk[:, 2])])
    L1, L2, cards, perches, nests = [], [], [], [], []; y0 = H * s.cb
    def crown(y): return s.cr * s.shape(min(1, max(0, (y - y0) / (H - y0))))
    if con:
        y = y0; az = rng.uniform(0, 6.28)
        while y < H - .25:
            tt = (y - y0) / (H - y0); nb = int(round((6 - 2 * tt) * s.dens)); az += .55
            for k in range(nb):
                a = az + 6.283 * k / nb + rng.normal(0, .2); L = max(.22, crown(y) * rng.uniform(.62, 1.12) * (1 + .12 * np.sin(a * 2 + seed))); p = on(y + rng.uniform(-.17, .17))
                el = s.el - .18 + .95 * tt ** 1.6 + rng.normal(0, .06); d = np.array([np.cos(a) * np.cos(el), np.sin(el), np.sin(a) * np.cos(el)]); b = path(p, d, L, (0, .32 - .5 * tt - (.12 if s.snow else 0), 0), 4, rng, .06); L1.append((b, .012 + .011 * L, .004))
                side = norm(np.cross(d, (0, 1, 0))); e0 = at(b, max(0, 1 - 1.15 / L))[0]
                cards.append(Card(e0, norm(b[-1] - e0), norm(side + np.array([0, rng.uniform(-.25, .25), 0])), min(1.2, L * 1.12), rng.integers(4), .10, 0))
                m = int(max(0, (L - .5) / .36))
                for q in range(m):
                    f = (q + .55) / (m + .5); bp, bd = at(b, .12 + .8 * f)
                    for sg in (1, -1):
                        an = sg * rng.uniform(.75, 1.05); dd = norm(bd * np.cos(an) + side * np.sin(an) + np.array([0, rng.uniform(-.55, -.02), 0])); sd = norm(np.cross(dd, (0, 1, 0)) + np.array([0, rng.uniform(-1.1, 1.1), 0]))
                        cards.append(Card(bp, dd, sd, min(1.0, (.42 + .34 * L * (1 - f * .75))) * rng.uniform(.85, 1.1), rng.integers(4), .34, 1 + (q + (sg > 0)) % 2))
                if .3 < tt < .8 and L > 1.0 and rng.random() < .15: perches.append(at(b, .5)[0] + (0, .03, 0))
                if .25 < tt < .6 and k == 0 and L > 1.0: nests.append(at(b, .16)[0] + (0, .06, 0))
            y += (.40 - .12 * tt) / s.dens ** .5
        for k, sd in ((0, (1., 0, 0)), (1, (0, 0, 1.))): cards.append(Card(trunk[-1] - (0, .5, 0), np.array([0, 1., 0]), np.array(sd), .8, k, 0, 0))
        perches.append(trunk[-1] + (0, .1, 0))
    else:
        for i in range(s.stubs):   # dead stubs on the bare trunk
            a = rng.uniform(0, 6.28); L1.append((path(on(H * rng.uniform(.12, max(.13, s.cb))), (np.cos(a), rng.uniform(-.2, .25), np.sin(a)), rng.uniform(.25, .9), (0, .1, 0), 3, rng, .4), .018, .006))
        az = rng.uniform(0, 6.28)
        for i in range(s.n1):
            tt = (i + rng.uniform(.1, .9)) / s.n1; y = y0 + (top - y0) * tt ** .9 * .99; az += G + rng.normal(0, .25); p = on(y)
            po = s.pitch[0] + (s.pitch[1] - s.pitch[0]) * tt; d = np.array([np.cos(az) * np.sin(po), np.cos(po), np.sin(az) * np.sin(po)]); r1 = min(rt(y) * .62, .02 + s.r * .42 * (1 - .75 * tt))
            # length so that the tip reaches the crown envelope
            yt = min(H, y + .45 * s.cr * np.cos(po)); L = max(.5, crown(yt) / max(.35, np.sin(po)) * rng.uniform(.78, 1.1)); L = min(L, (H - y) / max(.25, np.cos(po)) * 1.02 + .4)
            b = path(p, d, L, (0, s.up - s.droop, 0), 6, rng, .55 if not s.dead else 1.0); L1.append((b, r1, .010))
            if L > 1.2 and r1 > .03 and rng.random() < .8: perches.append(at(b, .45)[0] + (0, r1 * .6, 0))
            if .1 < tt < .75 and r1 > .035: nests.append(at(b, .10)[0] + (0, r1 + .03, 0))
            m = max(2, int(s.n2 * L / s.cr * 1.1))
            for q in range(m + 1):
                f = min(.97, .16 + .82 * (q + rng.uniform(.2, .8)) / (m + .4)); bp, bd = at(b, f); o = norm(np.cross(bd, (.2, 1, .1))); o2 = np.cross(bd, o); an = rng.uniform(.6, 1.1)
                sgn = 1 if q % 2 else -1; dd = norm(bd * np.cos(an) + (o * sgn * .9 + o2 * rng.uniform(-.6, .6)) * np.sin(an) + np.array([0, .12 - s.droop * .8, 0])); l2 = max(.35, L * .42 * (1.1 - .65 * f)) * rng.uniform(.75, 1.2)
                if q == m: dd = bd; bp = b[-2]; l2 = max(.4, l2)
                c = path(bp, dd, l2, (0, .25 - s.droop * 1.6, 0), 3, rng, .7); L2.append((c, max(.007, (r1 * (1 - f) + .010) * .55), .004))
                if s.dead:
                    for _ in range(2): e, ed = at(c, rng.uniform(.3, .9)); L2.append((path(e, norm(ed + rng.normal(0, .6, 3)), l2 * .45, (0, .2, 0), 2, rng, .6), .006, .002))
                    continue
                w = max(2, int(round(l2 / .17 * s.dens)))
                for g in range(w + 1):
                    e, ed = at(c, min(1, .22 + .78 * g / w)); an = rng.uniform(.35, 1.0) * (1 if g % 2 else -1) if g < w else 0
                    sd = norm(np.cross(ed, (rng.uniform(-.5, .5), 1, rng.uniform(-.5, .5)))); dt = norm(ed * np.cos(an) + sd * np.sin(an) + np.array([0, .1 - s.droop * 1.5, 0]) + rng.normal(0, .22, 3))
                    wd = norm(np.cross(dt, (0, 1, 0)) + rng.normal(0, .8, 3)); wd = norm(wd - dt * np.dot(wd, dt)); cards.append(Card(e - dt * .06, dt, wd, s.card * rng.uniform(.8, 1.15), rng.integers(4), .10 + s.droop * .3, g % 4))
    if not nests: nests = [np.array([s.r + .2, H * .45, 0])]
    return dict(H=H, trunk=trunk, rt=rt, on=on, L1=L1, L2=L2, cards=cards, perches=perches, nests=nests, y0=y0)

def build(s, seed):
    g = grow(s, seed); H, rt, tr, on = g['H'], g['rt'], g['trunk'], g['on']; con = s.kind == 'spruce'; ct = np.array([tr[-1][0] * .5, g['y0'] + (H - g['y0']) * .42, tr[-1][2] * .5]); half = max(H - ct[1], ct[1] - g['y0'])
    def ao(p):
        y = p[1]; w = max(.3, s.cr * s.shape(min(1, max(0, (y - g['y0']) / (H - g['y0']))))); ax = on(y); r = np.hypot(p[0] - ax[0], p[2] - ax[2]) / w
        q = max(r, ((y - g['y0']) / (H - g['y0'])) ** 3) if con else min(1.2, np.sqrt(r * r + ((y - ct[1]) / half) ** 2)); return float(np.clip(.38 + .62 * q ** 1.5, .38, 1)) * (.86 + .14 * np.clip((y - g['y0']) / (H - g['y0']), 0, 1))
    def tint(y):
        k = 0 if s.upper is None else np.clip((y / H - .3) * 3, 0, 1); return np.array(s.upper or (1, 1, 1)) * k + 1 - k
    def T(sides, step):
        q = np.vstack([tr[:-1:step], tr[-1:]]); return tube(q, [rt(p[1]) for p in q], sides, s.tile, s.lobes, s.flare, tint, seed)
    def B(bs, sides, step=1, minr=0.0):
        out = []
        for b, r0, r1 in bs:
            if r0 < minr: continue
            q = np.vstack([b[:-1:step], b[-1:]]); m = tube(q, np.linspace(r0, r1, len(q)), sides, s.tile, 0, 0, tint); m.c = m.c * np.array([[.75 + .25 * ao(p)] for p in m.p]) * np.array(s.branch_tint); out.append(m)
        return merge(out)
    cs = g['cards']; order = np.random.default_rng(seed + 9).permutation(len(cs)); asp = .84
    W = lambda a, sc, seg, cw=asp: cards_mesh(a, ct, sc, seg, cw, .55 if con else .7, ao)
    if con:
        l1 = [c for i, c in enumerate(cs) if c.pr == 0 or (i % 5 < 2 and c.l > .45)]; l2 = [c for i, c in enumerate(c for c in cs if c.pr == 0) if i % 2 == 0]
        leaf = [W(cs, 1.0, 2), W(l1, 1.45, 1), W(l2, 2.0, 1, 1.0)]
    elif s.dead: leaf = [M(), M(), M()]
    else: leaf = [W(cs, 1.0, 1), W([cs[i] for i in order[:int(len(cs) * .42)]], 1.45, 1), W([cs[i] for i in order[:int(len(cs) * .13)]], 2.35, 1)]
    wood = [merge([T(12, 1), B(g['L1'], 3 if con else 5, 2 if con else 1), B(g['L2'], 3, 1)]), merge([T(8, 2), B(g['L1'], 3, 3 if con else 2, (.024 if con else .015) if H > 4 else 0)] + ([B(g['L2'], 3, 3, 0)] if s.dead else [])), merge([T(5, 4)] + ([] if con else [B(g['L1'], 3, 6, .03)]))]
    if s.ivy:   # ivy climbs the shaded side of the trunk
        r = np.random.default_rng(seed + 33); iv = []
        for i in range(s.ivy):
            t = r.uniform(0, 1) ** 1.2; y = .1 + H * .62 * t; a = r.normal(1.0, 1.5 - .8 * t); q = np.array([np.cos(a), 0, np.sin(a)]); b = on(y) + q * (rt(y) * (1 + s.flare * np.exp(-y / .38) * .7) + .03); d = norm(np.array([-q[2] * r.uniform(-.6, .6), 1, q[0] * r.uniform(-.6, .6)]) + q * .10); iv.append(Card(b, d, norm(np.cross(d, q) + r.normal(0, .12, 3)), .62 * r.uniform(.7, 1.2), r.integers(4), -.02, 0))
        g['ivy'] = [cards_mesh(iv, ct * np.array([1, 0, 1]) + (0, H * .3, 0), 1, 1, asp, .9, lambda p: .85), cards_mesh(iv[::3], ct * np.array([1, 0, 1]) + (0, H * .3, 0), 1.6, 1, asp, .9, lambda p: .85), M()]
    return g, leaf, wood

def impostors(s, tex, builds, out, name, cell=256):
    """Atlas: one row per variant, columns = views at 0, 60, 120 degrees and from above."""
    n = len(builds); C = np.zeros((cell * n, cell * 4, 3)); A = np.zeros((cell * n, cell * 4)); N = np.zeros_like(C); N[...] = (.5, .5, 1); meshes = []
    small = {k: resize(v, 256 if k == 'twig' else 128) for k, v in tex.items()}
    for v, (g, leaf, wood) in enumerate(builds):
        allp = np.vstack([m.p for m in (leaf[0], wood[0]) if len(m.p)]); H = allp[:, 1].max() * 1.01; R = np.abs(allp[:, [0, 2]]).max() * 1.03; W = max(R * 2, H * .4); x0 = -W / 2; ms = []
        parts = [(wood[0], small['bark'], None)] + ([(leaf[0], small['twig'], None)] if leaf[0].tris else [])
        for k in range(4):
            if k < 3: Rm = rot_y(k * np.pi / 3); a = (x0, -x0, 0, H)
            else: Rm = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]], float); a = (x0, -x0, x0, -x0)
            c, al, nn, _ = bake(parts, Rm, *a, cell - 4, cell - 4, 4, .35); y, x = v * cell + 2, k * cell + 2
            C[y:y + cell - 4, x:x + cell - 4] = c; A[y:y + cell - 4, x:x + cell - 4] = al; N[y:y + cell - 4, x:x + cell - 4] = nn
            u0, u1, v0, v1 = x / (cell * 4), (x + cell - 4) / (cell * 4), y / (cell * n), (y + cell - 4) / (cell * n)
            if k < 3: q = np.array([(x0, 0, 0), (-x0, 0, 0), (-x0, H, 0), (x0, H, 0)]) @ Rm; nz = np.array([0, 0, 1.]) @ Rm
            if k < 3: ms.append(M(q, np.tile(nz, (4, 1)), [(u0, v1), (u1, v1), (u1, v0), (u0, v0)], None, [(0, 1, 2), (0, 2, 3)])); continue
            # view from above on a shallow dome: a flat card would show as a line across the crown when seen from the side
            top = H * (.86 if s.kind == 'spruce' else .90); low = g['y0'] + (H - g['y0']) * (.12 if s.kind == 'spruce' else .30); dp, dn, du = [np.array([0, top, 0])], [np.array([0, 1., 0])], [((u0 + u1) / 2, (v0 + v1) / 2)]
            for j in range(6): a = j * np.pi / 3; e = np.array([np.cos(a), 0, np.sin(a)]); rr = R * (.42 if s.kind == 'spruce' else .72); dp.append(e * rr + (0, low, 0)); dn.append(norm(e + (0, .8, 0))); du.append(((u0 + u1) / 2 + e[0] * rr / W * (u1 - u0), (v0 + v1) / 2 + e[2] * rr / W * (v1 - v0)))
            ms.append(M(dp, dn, du, None, [(0, 1 + (j + 1) % 6, 1 + j) for j in range(6)]))
        meshes.append(merge(ms))
    A = np.clip(A * 1.5, 0, 1); save(out + '/tex/imp_%s_albedo.png' % name, np.dstack([C, A])); save(out + '/tex/imp_%s_normal.jpg' % name, N, 88); return meshes

P = 'nature/models/tex/'
def spruce_shape(t): return (1 - t) ** .85 * min(1, .72 + t * 1.6) + .03
def pine_shape(t): return np.sqrt(max(0, 1 - (1.25 * t - .45) ** 2)) * (1 if t < .75 else max(.35, 1 - (t - .75) * 1.6))
def birch_shape(t): return max(.12, np.sin(np.pi * min(1, .16 + t * .84)) ** .7)
SPECS = {
    'spruce': Spec(kind='spruce', h=17, cb=.07, cr=2.5, r=.21, bark='spruce', twig='spruce', shape=spruce_shape, wob=.05, flare=.8, wind=.12, tags=['tree', 'conifer', 'temperate']),
    'spruce_young': Spec(kind='spruce', h=5.5, cb=.03, cr=1.25, r=.07, bark='spruce', twig='spruce', shape=spruce_shape, wob=.04, flare=.4, wind=.2, tags=['tree', 'conifer', 'young', 'temperate'], variants=2, dist=(14, 32, 70)),
    'spruce_snow': Spec(kind='spruce', h=15, cb=.06, cr=2.4, r=.2, bark='spruce', twig='spruce_snow', shape=spruce_shape, wob=.05, flare=.8, wind=.06, snow=True, tags=['tree', 'conifer', 'snow'], variants=3),
    'pine': Spec(kind='pine', h=17, cb=.55, cr=3.0, r=.21, bark='pine', twig='pine', shape=pine_shape, wob=.15, flare=.6, n1=21, n2=7, card=.85, dens=.7, pitch=(1.45, .75), up=.55, stubs=9, wind=.14, upper=(1.25, .92, .68), tags=['tree', 'conifer', 'temperate']),
    'oak': Spec(h=13.5, cb=.24, cr=5.0, r=.36, bark='oak', twig='oak', wob=.45, flare=1.0, n1=19, n2=9, card=.74, dens=.85, pitch=(1.3, .35), up=.45, leader=.86, wind=.2, tags=['tree', 'broadleaf', 'temperate'], tile=1.4),
    'beech': Spec(tint=(.78, .77, .73), h=16, cb=.30, cr=4.2, r=.28, bark='beech', twig='beech', wob=.25, flare=1.1, n1=18, n2=8, card=.72, dens=.75, pitch=(1.15, .3), up=.45, leader=.88, wind=.2, parallax=0, tags=['tree', 'broadleaf', 'temperate']),
    'beech_forest': Spec(tint=(.78, .77, .73), h=19, cb=.42, cr=5.8, r=.33, bark='beech', twig='beech', wob=.3, flare=1.2, n1=20, n2=10, card=.9, dens=.66, pitch=(1.2, .35), up=.4, leader=.88, wind=.18, parallax=0, tags=['tree', 'broadleaf', 'temperate', 'tall'], variants=2),
    'birch': Spec(h=14.5, cb=.32, cr=2.7, r=.13, bark='birch', twig='birch', wob=.25, flare=.5, n1=24, n2=8, card=.74, dens=.8, pitch=(.85, .25), up=.25, droop=.42, leader=.93, shape=birch_shape, wind=.35, parallax=0, branch_tint=(.42, .36, .32), tags=['tree', 'broadleaf', 'temperate']),
    'bush': Spec(h=1.9, cb=.05, cr=1.15, r=.028, bark='beech', twig='beech', wob=.5, flare=.2, lobes=3, n1=15, n2=4, card=.60, dens=.75, pitch=(1.15, .35), up=.6, leader=.8, wind=.7, parallax=0, tags=['bush', 'temperate'], dist=(10, 26, 60), hvar=.12),
    'bramble': Spec(h=1.0, cb=.02, cr=1.35, r=.016, bark='beech', twig='bramble', wob=.6, flare=0, lobes=3, n1=20, n2=5, card=.50, dens=.8, pitch=(1.25, .55), up=-.55, leader=.8, wind=.5, parallax=0, tags=['bush', 'bramble', 'temperate'], dist=(8, 20, 48), variants=2),
    'sapling': Spec(h=4.4, cb=.16, cr=1.15, r=.024, bark='beech', twig='beech', wob=.5, flare=.2, lobes=3, n1=15, n2=4, card=.6, dens=.65, pitch=(1.0, .4), up=.35, leader=.94, wind=.45, parallax=0, tags=['tree', 'young', 'broadleaf', 'temperate'], dist=(10, 26, 60), variants=2),
    'thin_dead': Spec(h=3.6, cb=.15, cr=1.0, r=.03, bark='spruce', dead=True, wob=.6, flare=.2, n1=12, n2=2, pitch=(1.35, .7), up=.1, leader=.97, tags=['tree', 'dead', 'young', 'temperate'], variants=1, wind=0, dist=(10, 26, 60)),
    'berry': Spec(h=1.5, cb=.05, cr=1.0, r=.024, bark='beech', twig='berry', wob=.5, flare=.2, lobes=3, n1=14, n2=4, card=.58, dens=.75, pitch=(1.2, .35), up=.5, leader=.8, wind=.7, parallax=0, tags=['bush', 'berry', 'temperate'], dist=(12, 28, 60), variants=2),
    'bush_snow': Spec(h=1.2, cb=.05, cr=1.0, r=.024, bark='spruce', twig='spruce_snow', wob=.4, flare=.2, lobes=3, n1=11, n2=3, card=.62, dens=.6, pitch=(1.3, .4), up=.4, leader=.8, wind=.2, parallax=0, tags=['bush', 'snow'], dist=(10, 26, 60), variants=2),
    'maple': Spec(h=13, cb=.26, cr=4.2, r=.27, bark='maple', twig='maple', wob=.35, flare=.9, n1=18, n2=8, card=.78, dens=.75, pitch=(1.15, .3), up=.45, leader=.87, wind=.22, tags=['tree', 'broadleaf', 'maple']),
    'maple_autumn': Spec(h=13, cb=.26, cr=4.2, r=.27, bark='maple', twig='maple_autumn', wob=.35, flare=.9, n1=18, n2=8, card=.78, dens=.72, pitch=(1.15, .3), up=.45, leader=.87, wind=.22, tags=['tree', 'broadleaf', 'maple', 'autumn']),
    'birch_autumn': Spec(h=14, cb=.32, cr=2.6, r=.13, bark='birch', twig='birch_autumn', wob=.25, flare=.5, n1=22, n2=8, card=.74, dens=.72, pitch=(.85, .25), up=.25, droop=.42, leader=.93, shape=birch_shape, wind=.35, parallax=0, branch_tint=(.42, .36, .32), tags=['tree', 'broadleaf', 'autumn'], variants=2),
    'acacia': Spec(h=8.5, cb=.52, cr=5.6, r=.24, bark='acacia', twig='acacia', wob=.8, flare=.5, n1=15, n2=10, card=.8, dens=.72, pitch=(1.05, .75), up=-.15, leader=.93, shape=lambda t: .70 + .30 * min(1, t * 1.6), wind=.2, tags=['tree', 'acacia', 'savanna'], variants=3),
    'cypress': Spec(kind='spruce', h=11.5, cb=.02, cr=1.35, r=.15, bark='spruce', twig='cypress', shape=lambda t: max(.30 * (1 - t) ** .5 + .04, np.sin(np.pi * min(1, .25 + t * .75)) ** .75), wob=.05, flare=.4, el=.95, dens=1.5, wind=.08, tags=['tree', 'conifer', 'cypress'], variants=2),
    'burnt': Spec(h=11, cb=.32, cr=1.9, r=.21, bark='burnt', dead=True, wob=.35, flare=.8, n1=8, n2=3, pitch=(1.25, .6), up=.25, leader=.96, tags=['tree', 'dead', 'burnt'], variants=3, wind=0),
    'dry_shrub': Spec(h=1.2, cb=.04, cr=.95, r=.022, bark='acacia', twig='dry', wob=.5, flare=.2, lobes=3, n1=15, n2=4, card=.6, dens=.75, pitch=(1.2, .35), up=.5, leader=.8, wind=.35, parallax=0, tags=['bush', 'dry', 'desert'], dist=(10, 26, 60), variants=2),
    'coast_shrub': Spec(h=1.0, cb=.03, cr=1.35, r=.026, bark='acacia', twig='coast', wob=.6, flare=.2, lobes=3, n1=18, n2=5, card=.52, dens=.85, pitch=(1.35, .4), up=.4, leader=.8, wind=.4, parallax=0, tags=['bush', 'coast'], dist=(10, 26, 60), variants=2),
    'pine_snow': Spec(kind='pine', h=15, cb=.5, cr=2.8, r=.2, bark='pine', twig='pine_snow', shape=pine_shape, wob=.15, flare=.6, n1=21, n2=7, card=.85, dens=.7, pitch=(1.45, .85), up=.35, stubs=9, wind=.07, upper=(1.25, .92, .68), tags=['tree', 'conifer', 'snow'], variants=2),
    'giant_beech': Spec(tint=(.78, .77, .73), h=27, cb=.30, cr=8.6, r=.95, bark='beech', twig='beech', wob=.5, flare=1.5, lobes=6, tile=1.8, n1=26, n2=12, card=1.05, dens=.52, pitch=(1.25, .3), up=.45, leader=.88, wind=.12, parallax=0, tags=['tree', 'broadleaf', 'giant'], variants=2, dist=(26, 62, 140)),
    'giant_oak': Spec(h=23, cb=.24, cr=10, r=1.25, bark='oak', twig='oak', wob=.9, flare=1.3, lobes=7, tile=2.2, n1=26, n2=13, card=1.1, dens=.52, pitch=(1.4, .4), up=.35, leader=.85, wind=.12, ivy=170, tags=['tree', 'broadleaf', 'giant'], variants=2, dist=(26, 62, 140)),
    'giant_spruce': Spec(kind='spruce', h=34, cb=.24, cr=4.6, r=.62, bark='spruce', twig='spruce', shape=spruce_shape, wob=.08, flare=1.2, tile=1.6, dens=.62, wind=.08, tags=['tree', 'conifer', 'giant'], variants=1, dist=(24, 58, 130)),
    'ivy_oak': Spec(h=14, cb=.28, cr=4.6, r=.34, bark='oak', twig='oak', wob=.45, flare=1.0, n1=18, n2=8, card=.76, dens=.78, pitch=(1.25, .35), up=.45, leader=.86, wind=.2, ivy=110, tags=['tree', 'broadleaf', 'ivy'], variants=1, tile=1.4),
    'dead': Spec(h=10, cb=.35, cr=2.6, r=.2, bark='oak', dead=True, wob=.4, flare=.9, n1=11, n2=5, pitch=(1.3, .5), up=.3, leader=.95, tags=['tree', 'dead', 'temperate'], variants=2, wind=0),
}
def bark_path(assets, b):
    """Own bark (models/tex) first, else the shared bark sets."""
    return P + 'bark_%s_' % b if os.path.exists(assets + '/' + P + 'bark_%s_albedo.jpg' % b) else 'nature/bark/%s_' % b

def main(assets, names):
    out = assets + '/nature/models'
    for nm in names or SPECS:
        s = SPECS[nm]; bp = bark_path(assets, s.bark); b = img(assets + '/' + bp + 'albedo.jpg'); tex = {'bark': np.dstack([b * np.array(s.tint), np.ones(b.shape[:2])])}
        if s.twig: tex['twig'] = img('%s/%stwig_%s_albedo.png' % (assets, P, s.twig), 'RGBA')
        builds = [build(s, 100 * (1 + list(SPECS).index(nm)) + i) for i in range(s.variants)]; imp = impostors(s, tex, builds, out, nm)
        mats = [dict(name='bark_' + s.bark, albedo=bp + 'albedo.jpg', normal=bp + 'normal.jpg', orm=bp + 'orm.jpg', rough=.9, tint=s.tint, parallax=s.parallax),
                dict(name='twig_%s' % s.twig, kind='foliage', albedo=P + 'twig_%s_albedo.png' % s.twig, normal=P + 'twig_%s_normal.jpg' % s.twig, cutoff=.36, wind=s.wind, rough=.62, double=True, transl=.55),
                dict(name='imp_' + nm, kind='foliage', albedo=P + 'imp_%s_albedo.png' % nm, normal=P + 'imp_%s_normal.jpg' % nm, cutoff=.33, wind=0, rough=.85, double=True, transl=.25)]
        if s.ivy: mats.append(dict(mats[1], name='twig_ivy', albedo=P + 'twig_ivy_albedo.png', normal=P + 'twig_ivy_normal.jpg', wind=.03))
        for i, (g, leaf, wood) in enumerate(builds):
            lods = [[(0, wood[k])] + ([(3, g['ivy'][k])] if s.ivy and g['ivy'][k].tris else []) + ([(1, leaf[k])] if leaf[k].tris else []) for k in range(3)] + [[(2, imp[i])]]
            write_bgm('%s/%s_%s.bgm' % (out, nm, 'abcd'[i]), mats, lods, list(s.dist) + [9999], dict(tags=s.tags, radius=s.cr * 1.2, height=g['H'], col_r=s.r * 1.15, col_h=g['H'] * .92, perches=g['perches'][:12], nests=g['nests'][:6]))

if __name__ == '__main__': main(sys.argv[1], sys.argv[2:])
