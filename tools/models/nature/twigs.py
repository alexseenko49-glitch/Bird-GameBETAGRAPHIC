"""Twig atlases (2x2 cells) baked from scanned CC0 leaves / needle sprigs at real size, plus bark sets."""
import os, sys
import numpy as np
from scipy import ndimage
from common import *

def sprites(rgb, a, nor, turn=0, minpx=4000, boxes=None):
    """Cuts single leaves out of an atlas; turn = quarter turns that bring the stem to the bottom. Returns [(rgba, normal)]."""
    if turn:
        rgb = np.rot90(rgb, turn).copy(); a = np.rot90(a, turn).copy(); nor = np.rot90(nor, turn).copy()
        x, y = nor[..., 0] - .5, nor[..., 1] - .5
        for _ in range(turn % 4): x, y = -y, x
        nor = np.stack([x + .5, y + .5, nor[..., 2]], 2)
    out = []
    if boxes is None:
        l, n = ndimage.label(a > 0.5); sz = ndimage.sum(a > 0.5, l, range(1, n + 1)); ob = ndimage.find_objects(l)
        boxes = [(ob[i], l == i + 1) for i in range(n) if sz[i] > minpx]
    else:
        b2 = []
        for x0, y0, x1, y1 in boxes:   # largest part of the box that is not the filled background
            q = (slice(y0, y1), slice(x0, x1)); l, n = ndimage.label(a[q] > 0.5)
            h, w = l.shape; k = np.bincount(l[h // 5:-h // 5, w // 5:-w // 5].ravel(), minlength=n + 1)[1:].argmax() + 1
            full = np.zeros(a.shape, bool); full[q] = l == k; b2.append((q, full))
        boxes = b2
    for s, mask in boxes:
        q = a[s] * (ndimage.binary_dilation(mask[s], iterations=2) if mask is not None else 1)
        out.append((np.dstack([dilate(rgb[s], q), q]), nor[s]))
    return out

def leafset(raw, i, turn=0):
    d = '%s/acg/LeafSet%s/LeafSet%s_2K-PNG_' % (raw, i, i)
    return sprites(img(d + 'Color.png'), img(d + 'Opacity.png', 'L'), img(d + 'NormalGL.png'), turn)

class Sheet:
    """Leaf sprites packed on one texture so a twig can be rasterised in a single call."""
    def __init__(s, spr, size=512):
        n = len(spr); s.k = n; s.asp = []; T = np.zeros((size, size * n, 4), np.float32); N = np.zeros((size, size * n, 3), np.float32); N[...] = (.5, .5, 1)
        for i, (t, nn) in enumerate(spr):
            h, w = t.shape[:2]; f = (size - 8) / max(h, w); W, H = max(2, int(w * f)), max(2, int(h * f))
            T[:H, i * size:i * size + W] = resize(t, W, H); N[:H, i * size:i * size + W] = resize(nn, W, H); s.asp.append((W / size, H / size))
        s.t, s.n = T, N
    def quad(s, i, base, d, side, L, droop=0.15, c=1.0):
        """Leaf i with its stem at base, pointing along d; side = width direction; L = length. 2x2 bent grid."""
        w, h = s.asp[i]; n = norm(np.cross(side, d)); P, U, C, F = [], [], [], []
        for a in range(4):
            v = a / 3
            for b in (-1, 0, 1):
                x = b * 0.5 * w / h * L; P.append(base + d * v * L + side * x + n * (-droop * L * v * v + abs(b) * 0.10 * L * w / h)); U.append(((i + (b * .5 + .5) * w) / s.k, (1 - v) * h)); C.append((c, c, c))
        for a in range(3):
            for b in range(2): k = a * 3 + b; F += [(k, k + 1, k + 4), (k, k + 4, k + 3)]
        return M(P, np.tile(n, (12, 1)), U, C, F)

def stick(pts, r0, r1, c, sides=5):
    pts = np.array(pts, float); P, N, F = [], [], []
    for i, p in enumerate(pts):
        d = norm(pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]); u = norm(np.cross(d, (0.1, 0.05, 1))); v = np.cross(d, u); r = r0 + (r1 - r0) * i / (len(pts) - 1)
        for k in range(sides): a = 2 * np.pi * k / sides; q = u * np.cos(a) + v * np.sin(a); P.append(p + q * r); N.append(q)
    for i in range(len(pts) - 1):
        for k in range(sides): a, b = i * sides + k, i * sides + (k + 1) % sides; F += [(a, b, b + sides), (a, b + sides, a + sides)]
    return M(P, N, np.zeros((len(P), 2)), np.tile(c, (len(P), 1)), F)

WHITE = np.ones((2, 2, 4), np.float32)
def curve(p, d, L, bend, n=7):
    out = [np.array(p, float)]; d = np.array(d, float)
    for i in range(n - 1): d = norm(d + np.array(bend) / (n - 1)); out.append(out[-1] + d * L / (n - 1))
    return np.array(out)

def broadleaf_twig(rng, sh, L=0.6, leaf=0.09, shoots=7, spacing=0.035, angle=0.75, bark=(.30, .25, .19), tilt=0.6, droop=.2, petiole=.1, opposite=False):
    """A leafy branch end of length L growing up from the origin, in real size."""
    lv, st = [], []
    main = curve((0, 0, 0), (rng.uniform(-.1, .1), 1, 0), L * .84, (rng.uniform(-.5, .5), 0, rng.uniform(-.2, .2)), 9); st.append(stick(main, .0045, .0015, bark))
    axes = [(main, .25)]
    for i in range(shoots):
        t = .10 + .78 * i / shoots; k = t * 8; j = int(k); p = main[j] + (main[j + 1] - main[j]) * (k - j); d = norm(main[j + 1] - main[j]); s = 1 if i % 2 else -1
        a = s * angle * rng.uniform(.8, 1.2); dd = np.array([d[0] * np.cos(a) + d[1] * np.sin(a), -d[0] * np.sin(a) + d[1] * np.cos(a), rng.uniform(-.35, .35)])
        l = L * .52 * (1 - .55 * t) * rng.uniform(.8, 1.15); ax = curve(p, norm(dd), l, (-s * .35, .25, 0)); st.append(stick(ax, .0025, .001, bark)); axes.append((ax, .12))
    for ax, t0 in axes:
        seg = np.linalg.norm(np.diff(ax, axis=0), axis=1).sum(); n = max(2, int(seg * (1 - t0) / spacing))
        for i in range(n + 1):
            t = t0 + (1 - t0) * i / n; k = min(t * (len(ax) - 1), len(ax) - 1.001); j = int(k); p = ax[j] + (ax[j + 1] - ax[j]) * (k - j); d = norm(ax[j + 1] - ax[j])
            for s in ((1, -1) if opposite else ((1 if i % 2 else -1),)):
                a = s * rng.uniform(.55, 1.15) if i < n else rng.uniform(-.3, .3)
                dd = norm(np.array([d[0] * np.cos(a) + d[1] * np.sin(a), -d[0] * np.sin(a) + d[1] * np.cos(a), rng.uniform(-.3, .45)]))
                sd = norm(np.cross(dd, (0, 0, 1))); th = rng.normal(0, tilt); sd = norm(sd * np.cos(th) + np.cross(sd, dd) * np.sin(th))
                l = leaf * rng.uniform(.7, 1.12); q = p + dd * l * petiole; q[2] += rng.uniform(-.03, .05)
                lv.append((q[2], sh.quad(rng.integers(sh.k), q, dd, sd, l, droop * rng.uniform(.4, 1.6), 1.0)))
    # leaves below others are darker (occlusion inside the twig)
    z = np.array([q for q, _ in lv]); r = (z - z.min()) / max(np.ptp(z), 1e-6)
    for (q, m), v in zip(lv, r): m.c *= (.55 + .45 * v) * rng.uniform(.86, 1.08) * np.array([rng.uniform(.94, 1.10), 1, rng.uniform(.9, 1.05)])
    return [(merge([m for _, m in lv]), sh.t, sh.n), (merge(st), WHITE, None)]

def berries(rng, tw):
    """Adds clusters of red berries on short stalks to a twig."""
    st = tw[1][0]; out = []; ico = np.array([(np.cos(a) * np.sin(b), np.sin(a) * np.sin(b), np.cos(b)) for b in np.linspace(0, np.pi, 7) for a in np.linspace(0, 2 * np.pi, 11)[:-1]]); F = [(i * 10 + j, i * 10 + (j + 1) % 10, (i + 1) * 10 + (j + 1) % 10) for i in range(6) for j in range(10)] + [(i * 10 + j, (i + 1) * 10 + (j + 1) % 10, (i + 1) * 10 + j) for i in range(6) for j in range(10)]
    c = st.p[rng.integers(len(st.p), size=60)]; c = c[c[:, 1] > .15][:11]
    for q in c:
        for _ in range(rng.integers(4, 9)):
            r = rng.uniform(.0045, .0065); p = q + rng.normal(0, .014, 3) + np.array([0, -.02, .05]); k = rng.uniform(.7, 1.15); out.append(M(p + ico * r, ico, np.zeros((70, 2)), np.tile(np.array([.62, .07, .05]) * k, (70, 1)) * (.6 + .4 * (ico[:, 1:2] * .5 + .5)), F))
    return tw + [(merge(out), WHITE, None)]

def sprig_branch(rng, sh, L, n, size, angle=.8, bark=(.26, .2, .15), z=.05, fan=False):
    """Conifer branch: needle sprigs along a woody axis (spruce / fir: flat frond, pine: shoots in all directions near the tips)."""
    lv = []; main = curve((0, 0, 0), (0, 1, 0), L * .8, (rng.uniform(-.25, .25), 0, 0), 9); st = [stick(main, .006, .002, bark)]
    for i in range(n + 1):
        t = (.05 + .95 * i / n) if not fan else (.25 + .75 * i / n); k = min(t * 8, 7.999); j = int(k); p = main[j] + (main[j + 1] - main[j]) * (k - j); s = 1 if i % 2 else -1
        a = s * angle * rng.uniform(.8, 1.15) * (1 - .25 * t) if i < n else 0.0
        dd = norm(np.array([np.sin(a), np.cos(a), rng.uniform(-.25, .35) * (2 if fan else 1)]))
        l = size * (1.05 - .5 * t if not fan else rng.uniform(.8, 1.15)); q = p.copy(); q[2] += rng.uniform(-z, z)
        if fan and i < n:
            e = curve(p, dd, l * .9, (-.4 * s, .3, 0), 4); st.append(stick(e, .003, .0015, bark)); q = e[-1]; dd = norm(e[-1] - e[-2])
            for _ in range(2):
                b = rng.uniform(-.9, .9); d2 = norm(np.array([dd[0] * np.cos(b) + dd[1] * np.sin(b), -dd[0] * np.sin(b) + dd[1] * np.cos(b), rng.uniform(-.4, .4)])); e2 = e[rng.integers(1, 3)]
                lv.append((e2[2] - .02, sh.quad(rng.integers(sh.k), e2, d2, norm(np.cross(d2, (0, rng.uniform(-.4, .4), 1))), l * .8, .05)))
        lv.append((q[2], sh.quad(rng.integers(sh.k), q, dd, norm(np.cross(dd, (rng.uniform(-.3, .3), 0, 1))), l, .08)))
    z_ = np.array([q for q, _ in lv]); r = (z_ - z_.min()) / max(np.ptp(z_), 1e-6)
    for (q, m), v in zip(lv, r): m.c *= (.6 + .4 * v) * rng.uniform(.9, 1.08)
    return [(merge([m for _, m in lv]), sh.t, sh.n), (merge(st), WHITE, None)]

def atlas(out, name, make, size, target, sat=1.0, cell=1024, extent=1.0, snow=False, boost=1.35, nsize=None):
    """Bakes 4 twigs into a 2x2 atlas. A cell spans size metres; the twig base sits at the bottom centre."""
    A = np.zeros((cell * 2, cell * 2)); C = np.zeros((cell * 2, cell * 2, 3)); N = np.zeros_like(C)
    for i in range(4):
        rgb, a, n, _ = bake(make(i), np.eye(3), -size / 2, size / 2, -.01 * size, .99 * size, cell, cell, 2)
        if snow:
            # snow lies on the upper side of the sprays: noise-broken white cover, thicker towards the axis
            rg = np.random.default_rng(i); e = ndimage.gaussian_filter(rg.normal(0, 1, (cell, cell)), 9); e /= e.std(); b = ndimage.gaussian_filter(a, 10)
            k = np.clip((b - .38 + e * .16) * 5, 0, 1); a = np.maximum(a, np.clip(k * (b > .42) * 1.5, 0, 1)); rgb = rgb * (1 - k[..., None]) + np.array([.80, .84, .90]) * (.9 + .1 * np.clip(e, -1, 1))[..., None] * k[..., None]
        y, x = (i // 2) * cell, (i % 2) * cell; A[y:y + cell, x:x + cell] = a; C[y:y + cell, x:x + cell] = rgb; N[y:y + cell, x:x + cell] = n
    if target is not None: C = tone(C, A, target, sat)
    A2 = np.clip(A * boost, 0, 1); A2[:2] = 0; A2[:, :2] = 0; A2[:, -2:] = 0; A2[cell - 1:cell + 1] = 0; A2[:, cell - 1:cell + 1] = 0
    save(out + '/%s_albedo.png' % name, np.dstack([C, A2])); ns = nsize or cell; save(out + '/%s_normal.jpg' % name, resize(N, ns), 88)
    print('atlas', name, 'coverage %.2f' % A2.mean()); return C, A2

def build(raw, out, only=None):
    R = np.random.default_rng
    def go(n): return only is None or n in only
    if go('oak'):
        sh = Sheet(leafset(raw, '016')); atlas(out, 'twig_oak', lambda i: broadleaf_twig(R(10 + i), sh, .6, .115, 7, .040, .8, tilt=.65), .66, (90, 110, 54), .95)
    if go('beech'):
        sh = Sheet(leafset(raw, '024')); atlas(out, 'twig_beech', lambda i: broadleaf_twig(R(20 + i), sh, .6, .085, 9, .034, .8, tilt=.5, bark=(.33, .30, .27)), .66, (88, 113, 52), .95)
    if go('berry'):
        sh = Sheet(leafset(raw, '014')); atlas(out, 'twig_berry', lambda i: berries(R(35 + i), broadleaf_twig(R(35 + i), sh, .6, .052, 10, .030, .85, tilt=.7, bark=(.28, .20, .15))), .66, (84, 106, 50), .95)
    if go('bramble'):
        sh = Sheet(leafset(raw, '014')); atlas(out, 'twig_bramble', lambda i: broadleaf_twig(R(38 + i), sh, .6, .078, 6, .036, .9, tilt=.55, bark=(.34, .20, .17), droop=.25), .66, (78, 100, 52), .85)
    if go('birch'):
        sh = Sheet(leafset(raw, '014')); atlas(out, 'twig_birch', lambda i: broadleaf_twig(R(30 + i), sh, .6, .058, 11, .026, .85, tilt=.8, bark=(.25, .17, .13), droop=.1, petiole=.35), .66, (102, 121, 58), .95)
    if go('maple'):
        sh = Sheet(leafset(raw, '010')); atlas(out, 'twig_maple', lambda i: broadleaf_twig(R(40 + i), sh, .6, .15, 6, .055, .75, tilt=.5, opposite=True), .68, (92, 116, 50), .95)
    if go('maple_autumn'):
        sh = Sheet(leafset(raw, '027')); atlas(out, 'twig_maple_autumn', lambda i: broadleaf_twig(R(50 + i), sh, .6, .15, 6, .055, .75, tilt=.5, opposite=True), .68, (178, 104, 42), .95)
    if go('spruce') or go('spruce_snow'):
        d = img(raw + '/m/fir_tree_01/2k/fir_tree_01_twig_diff_2k.jpg'); a = img(raw + '/alpha/fir_tree_01_twig_alpha.png', 'L'); n = img(raw + '/m/fir_tree_01/2k/fir_tree_01_twig_nor_gl_2k.jpg')
        a = a.copy(); a[:, :330] = 0; a[1480:] = 0
        sh = Sheet([s for s in sprites(d, a, n, 0, 12000)], 640)
        mk = lambda i: sprig_branch(R(60 + i), sh, 1.0, 13, .46, .85)
        if go('spruce'): atlas(out, 'twig_spruce', mk, 1.06, (64, 80, 50), 1.0)
        if go('spruce_snow'): atlas(out, 'twig_spruce_snow', mk, 1.06, None, 1.0, snow=True)
    if go('pine') or go('pine_snow'):
        d = img(raw + '/m/pine_tree_01/2k/pine_tree_01_twig_diff_2k.jpg'); a = img(raw + '/alpha/pine_tree_01_twig_alpha.png', 'L'); n = img(raw + '/m/pine_tree_01/2k/pine_tree_01_twig_nor_gl_2k.jpg')
        s1 = sprites(d, a, n, 0, boxes=[(60, 90, 430, 905)]); s2 = sprites(d, a, n, 1, boxes=[(660, 130, 1080, 720)])
        sh = Sheet(s1 + s2, 640); mk = lambda i: sprig_branch(R(70 + i), sh, .72, 9, .24, 1.0, fan=True, z=.03)
        if go('pine'): atlas(out, 'twig_pine', mk, .96, (78, 92, 54), 1.0)
        if go('pine_snow'): atlas(out, 'twig_pine_snow', mk, .96, None, 1.0, snow=True)
    if go('birch_autumn'):
        sh = Sheet(leafset(raw, '014')); atlas(out, 'twig_birch_autumn', lambda i: broadleaf_twig(R(33 + i), sh, .6, .058, 11, .028, .85, tilt=.8, bark=(.25, .17, .13), droop=.1, petiole=.35), .66, (196, 152, 52), .85)
    if go('coast'):
        sh = Sheet(leafset(raw, '020')); atlas(out, 'twig_coast', lambda i: broadleaf_twig(R(36 + i), sh, .6, .05, 11, .022, .8, tilt=.6, bark=(.33, .28, .23), droop=.05), .66, (104, 116, 78), .75)
    if go('dry'):
        sh = Sheet(leafset(raw, '020')); atlas(out, 'twig_dry', lambda i: broadleaf_twig(R(80 + i), sh, .6, .026, 15, .06, .7, tilt=.8, bark=(.44, .37, .29), droop=.05), .66, (142, 128, 92), .8)
    if go('cypress'):
        d = img(raw + '/m/fir_tree_01/2k/fir_tree_01_twig_diff_2k.jpg'); a = img(raw + '/alpha/fir_tree_01_twig_alpha.png', 'L').copy(); n = img(raw + '/m/fir_tree_01/2k/fir_tree_01_twig_nor_gl_2k.jpg'); a[:, :330] = 0; a[1480:] = 0
        sh = Sheet(sprites(d, a, n, 0, 12000), 640); atlas(out, 'twig_cypress', lambda i: sprig_branch(R(90 + i), sh, 1.0, 24, .30, .5), 1.06, (62, 76, 46), .9)
    if go('acacia'):
        d = img(raw + '/m/jacaranda_tree/2k/jacaranda_tree_leaves_diff_2k.jpg'); a = img(raw + '/alpha/jacaranda_tree_leaves_alpha.png', 'L'); n = img(raw + '/m/jacaranda_tree/2k/jacaranda_tree_leaves_nor_gl_2k.jpg'); sp = sprites(d, a, n, 1, 20000); sp.sort(key=lambda q: -q[0][..., 3].sum())
        sh = Sheet(sp[:1], 768); atlas(out, 'twig_acacia', lambda i: broadleaf_twig(R(95 + i), sh, .6, .16, 7, .038, .9, tilt=.5, bark=(.34, .28, .22), droop=.2, petiole=0), .7, (98, 112, 62), .9)
    if go('ivy'):
        sh = Sheet(leafset(raw, '017')); atlas(out, 'twig_ivy', lambda i: broadleaf_twig(R(98 + i), sh, .6, .075, 8, .036, .8, tilt=.35, bark=(.24, .19, .14), droop=.1, petiole=.2), .66, (64, 84, 46), .9)
    if go('jacaranda'):
        d = img(raw + '/m/jacaranda_tree/2k/jacaranda_tree_leaves_diff_2k.jpg'); a = img(raw + '/alpha/jacaranda_tree_leaves_alpha.png', 'L'); n = img(raw + '/m/jacaranda_tree/2k/jacaranda_tree_leaves_nor_gl_2k.jpg')
        save(out + '/_jac.png', np.dstack([d, a]))

BARKS = {  # name: (source, metres the texture spans is set in trees.py, target colour, saturation)
    'beech': ('ph', 'tree_small_02', 'tree_small_02_branch', (128, 122, 112), .45), 'birch': ('ph', 'tree_small_02', 'tree_small_02_branch', (206, 202, 192), .25) }
def barks(raw, out, only=None):
    for k, b in BARKS.items():
        if only and k not in only: continue
        d = '%s/m/%s/2k/%s_%%s_2k.jpg' % (raw, b[1], b[2]) if b[0] == 'ph' else '%s/tex/%s_%%s_2k.jpg' % (raw, b[1])
        c, n, o = img(d % 'diff'), img(d % 'nor_gl'), img(d % 'arm'); one = np.ones(c.shape[:2]); c = tone(c, one, b[-2], b[-1], .8 if k == 'birch' else 1)
        h = 1 - ndimage.gaussian_filter(1 - o[..., 0], 2) * 1.5
        if k == 'birch':
            # Betula pendula: white papery bark, dark horizontal lenticels, black fissured patches
            r = np.random.default_rng(5); H, W = one.shape; m = np.zeros((H, W)); yy, xx = np.mgrid[0:H, 0:W]
            for i in range(420):
                y, x, l, t = r.integers(H), r.integers(W), r.uniform(14, 120), r.uniform(1.5, 5); dx = np.abs((xx[0] - x + W / 2) % W - W / 2); s = np.where(dx < l, np.sqrt(np.maximum(0, 1 - (dx / l) ** 2)), 0) * t
                ys = np.arange(int(y - 6), int(y + 7)) % H; m[ys] = np.maximum(m[ys], np.clip(s[None] - np.abs(np.arange(-6, 7))[:, None] + .5, 0, 1) * r.uniform(.4, .9))
            nz = ndimage.gaussian_filter(r.normal(0, 1, (H, W)), 7, mode='wrap'); nz /= nz.std()
            for i in range(9):
                y, x, a, bb = r.integers(H), r.integers(W), r.uniform(50, 170), r.uniform(40, 150); dx = (xx - x + W / 2) % W - W / 2; dy = (yy - y + H / 2) % H - H / 2
                e = 1.0 - np.hypot(dx / a, dy / bb) + nz * .16; m = np.maximum(m, np.clip(e * 5, 0, 1) * .93)
            c = c * (1 - m[..., None]) + np.array([.13, .115, .10]) * (.8 + .5 * o[..., 1:2]) * m[..., None]; h = h * (1 - .5 * m)
        s = 1024; save(out + '/bark_%s_albedo.jpg' % k, resize(c, s), 88); save(out + '/bark_%s_normal.jpg' % k, resize(n, s), 88); save(out + '/bark_%s_orm.jpg' % k, resize(np.dstack([o[..., 0], np.clip(o[..., 1], .6, 1), np.clip(h, 0, 1)]), s // 2), 85)
        print('bark', k)

if __name__ == '__main__': build(sys.argv[1], sys.argv[2], set(sys.argv[3:]) or None); barks(sys.argv[1], sys.argv[2], set(sys.argv[3:]) or None)
