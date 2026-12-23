"""View-dependent tree impostors for Super and Extreme, baked from the finished LOD0 of the .bgm trees (works on the repo assets alone).
One sheet per species: 8 columns = views every 45 degrees around the tree, two rows per variant = seen from 12 and from 42 degrees above.
sheet_<species>_albedo.btx: colour with crown occlusion, alpha. sheet_<species>_normal.btx (half size): view-space normal xy, blue = light that gets
into the gap between the branches (1 = open). The game draws them on one quad per tree that turns to the camera (wind.glsl).
Usage: impostors.py <repo assets dir> [species ...]"""
import glob, os, struct, sys, zlib
import numpy as np
from PIL import Image
from scipy import ndimage
from common import M, bake
import pack

VIEWS, ELEV = 8, (12.0, 42.0)
# cell width x sheet height per variant row pair; small trees get small cells
SMALL = ('spruce_young', 'sapling', 'thin_dead', 'dead', 'burnt', 'cypress', 'palm', 'bush', 'bramble', 'berry', 'bush_snow', 'coast_shrub', 'dry_shrub')

def read_btx(path, maxside=1024):
    """Unpacks a BC1 / BC3 .btx (first mip that fits) to float RGBA 0..1."""
    b = open(path, 'rb').read(); w, h, f, n = struct.unpack('<HHBB', b[4:10]); L = struct.unpack('<%dI' % n, b[10:10 + 4 * n]); o = 10 + 4 * n; m = 0
    while max(w, h) > maxside: o += L[m]; m += 1; w, h = max(1, w // 2), max(1, h // 2)
    d = np.frombuffer(zlib.decompress(b[o:o + L[m]], -15), np.uint8).reshape(-1, 16 if f == 3 else 8); k = len(d); r = np.arange(k); q = np.full((k, 16, 4), 255, np.float32)
    if f == 3:
        a = np.zeros((k, 8), np.float32); a0, a1 = d[:, 0].astype(float), d[:, 1].astype(float); a[:, 0], a[:, 1] = a0, a1; big = a0 > a1
        for i in range(1, 7): a[:, i + 1] = np.where(big, ((7 - i) * a0 + i * a1) / 7, ((5 - i) * a0 + i * a1) / 5 if i < 5 else (0 if i == 5 else 255))
        bits = np.zeros(k, np.uint64)
        for i in range(6): bits |= d[:, 2 + i].astype(np.uint64) << np.uint64(8 * i)
        for i in range(16): q[:, i, 3] = a[r, ((bits >> np.uint64(3 * i)) & np.uint64(7)).astype(int)]
        d = d[:, 8:]
    c = np.zeros((k, 4, 3), np.float32)
    for e in range(2): v = d[:, 2 * e].astype(int) | d[:, 2 * e + 1].astype(int) << 8; c[:, e] = np.stack([(v >> 11 & 31) * 255 / 31, (v >> 5 & 63) * 255 / 63, (v & 31) * 255 / 31], 1)
    c[:, 2] = (2 * c[:, 0] + c[:, 1]) / 3; c[:, 3] = (c[:, 0] + 2 * c[:, 1]) / 3
    for i in range(16): q[:, i, :3] = c[r, d[:, 4 + i // 4] >> (2 * (i % 4)) & 3]
    bw, bh = max(1, (w + 3) // 4), max(1, (h + 3) // 4)
    return q.reshape(bh, bw, 4, 4, 4).transpose(0, 2, 1, 3, 4).reshape(bh * 4, bw * 4, 4)[:h, :w] / 255

def read_bgm(path):
    """Returns materials [dict] and LOD0 parts [(material index, M)]."""
    b = open(path, 'rb').read(); p = 4
    def U(f):
        nonlocal p
        v = struct.unpack_from('<' + f, b, p); p += struct.calcsize('<' + f); return v if len(v) > 1 else v[0]
    def S():
        nonlocal p
        n = U('H'); s = b[p:p + n].decode(); p += n; return s
    S(); U('4f'); U('B')
    for _ in range(2): k = U('H'); p += k * 12
    mats = []
    for _ in range(U('B')): m = dict(name=S(), foliage=U('B')); m.update(albedo=S(), normal=S(), orm=S()); U('5f'); m['tint'] = U('3f'); U('B'); mats.append(m)
    n = U('B'); U('%df' % n); parts = []
    for _ in range(U('B')):
        mi = U('B'); nv, ni = U('2I'); lo, ex, ul, ue = np.array(U('3f')), np.array(U('3f')), np.array(U('2f')), np.array(U('2f'))
        def A(t, k): nonlocal p; a = np.frombuffer(b, t, k, p); p += a.nbytes; return a
        P = A('<u2', nv * 3).reshape(-1, 3) / 65535 * ex + lo; N = A('i1', nv * 3).reshape(-1, 3) / 127.; T = A('<u2', nv * 2).reshape(-1, 2) / 65535 * ue + ul
        C = A('u1', nv * 3).reshape(-1, 3) / 255.; parts.append((mi, M(P, N, T, C, A('<u2' if nv < 65536 else '<u4', ni).reshape(-1, 3).astype(int))))
    return mats, parts

def halve(a, side):
    while max(a.shape[:2]) > side: a = a[:a.shape[0] // 2 * 2, :a.shape[1] // 2 * 2]; h, w = a.shape[0] // 2, a.shape[1] // 2; a = a.reshape(h, 2, w, 2, -1).mean((1, 3))
    return a

def sheet(assets, name):
    files = sorted(glob.glob('%s/nature/models/%s_[a-d].bgm' % (assets, name))); small = name in SMALL; cw = 128 if small else 256; rows = 2 * len(files)
    H0 = (1024 if len(files) > 1 else 512) if small else (2048 if len(files) > 2 else 1024); ch = H0 / rows; pad = 4; W0 = cw * VIEWS; ss = 3
    C, A, N = np.zeros((H0, W0, 3), np.float32), np.zeros((H0, W0), np.float32), np.zeros((H0, W0, 3), np.float32); N[...] = (.5, .5, 1); tex = {}
    for v, f in enumerate(files):
        mats, parts = read_bgm(f); use, wood = [], []
        for mi, m in parts:
            t = mats[mi]
            if t['albedo'] not in tex: tex[t['albedo']] = halve(read_btx('%s/%s.btx' % (assets, t['albedo'])), 512 if t['foliage'] else 128)
            use.append((m, np.dstack([tex[t['albedo']][..., :3] * np.array(t['tint'], np.float32), tex[t['albedo']][..., 3]]), None)); wood.append(not t['foliage'])
        P = np.vstack([m.p for _, m in parts]); H = P[:, 1].max() * 1.01; R = np.hypot(P[:, 0], P[:, 2]).max() * 1.02
        for r, el in enumerate(np.radians(ELEV)):
            V = (H * np.cos(el) + 2 * R * np.sin(el)) / 2; y0 = int(round((v * 2 + r) * ch)); h = int(round((v * 2 + r + 1) * ch)) - y0
            for k in range(VIEWS):
                a = 2 * np.pi * k / VIEWS; d = np.array([np.cos(el) * np.cos(a), np.sin(el), np.cos(el) * np.sin(a)]); rt = np.array([np.sin(a), 0, -np.cos(a)]); up = np.cross(d, rt); cy = up[1] * H / 2
                w, hh = cw - 2 * pad, h - 2 * pad; c, al, nn, dep = bake(use, np.array([rt, up, d]), -R, R, cy - V, cy + V, w, hh, ss, .36)
                # gaps between the branches: how far a texel lies behind the leaves around it, in shares of the crown. Wood inside the crown sits in their shade
                px = w * ss / (2 * R); m = (dep > -1e8).astype(np.float32); z = np.where(m > 0, dep, 0).astype(np.float32) / px; g = np.ones_like(z)
                dw = bake([u for u, x in zip(use, wood) if x], np.array([rt, up, d]), -R, R, cy - V, cy + V, w, hh, ss, .36)[3]; iw = (m > 0) & (dep - dw < .02 * px); lf = m * ~iw
                for s, reach in ((.05, .10), (.16, .30)):
                    q = lambda x: ndimage.zoom(ndimage.gaussian_filter(x[:hh * ss // ss * ss, :].reshape(hh, ss, w, ss).mean((1, 3)), s * R * px / ss), ss, order=1)
                    dn = q(lf); b = q(z * lf) / np.maximum(dn, 1e-3); g *= np.where(dn > .02, np.exp(-np.maximum(b - z, 0) / (reach * R)), 1)
                inside = np.where(iw, np.clip(dn * 1.6, 0, 1), 0); g *= 1 - .8 * inside
                al2 = np.maximum(m.reshape(hh, ss, w, ss).mean((1, 3)), 1e-3); g = (g * m).reshape(hh, ss, w, ss).mean((1, 3)) / al2; g[al < .02] = .5
                c = c * (1 - .62 * (inside * m).reshape(hh, ss, w, ss).mean((1, 3)) / al2)[..., None]
                nn[..., 2] = ndimage.gaussian_filter(np.clip(g, .1, 1), .6); y, x = y0 + pad, k * cw + pad; C[y:y + hh, x:x + w] = c; A[y:y + hh, x:x + w] = al; N[y:y + hh, x:x + w] = nn
        print('  %s variant %d: H %.1f R %.1f' % (name, v, H, R), flush=True)
    out = '%s/nature/models/tex/sheet_%s_' % (assets, name); tmp = os.environ.get('TMPDIR', '/tmp') + '/sheet_%s_' % name
    Image.fromarray((np.clip(np.dstack([C, np.minimum(1, A * 1.25)]), 0, 1) * 255 + .5).astype(np.uint8)).save(tmp + 'albedo.png'); Image.fromarray((np.clip(halve(N, max(H0, W0) // 2), 0, 1) * 255 + .5).astype(np.uint8)).save(tmp + 'packed.png')
    pack.btx(tmp + 'albedo.png', out + 'albedo.btx'); pack.btx(tmp + 'packed.png', out + 'normal.btx')

if __name__ == '__main__':
    a = sys.argv[1]; todo = sys.argv[2:]
    if not todo:   # every tree and bush that ends in a baked impostor
        for f in sorted(glob.glob(a + '/nature/models/*_a.bgm')):
            b = open(f, 'rb').read(); n = struct.unpack_from('<H', b, 4)[0]
            if {'tree', 'bush'} & set(b[6:6 + n].decode().split(',')) and b'/imp_' in b: todo.append(os.path.basename(f)[:-6])
    for n in todo: sheet(a, n)
