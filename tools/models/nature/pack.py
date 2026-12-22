"""Last step of the nature pipeline: copies .bgm files and packs the textures they use into block-compressed .btx files with a finished
mip chain. Cut-out textures keep their alpha coverage in every mip, so distant foliage does not thin out.
Usage: pack.py <work assets dir> <repo assets dir> [name filter]
.btx: 'BTX1', u16 width, u16 height, u8 format (1 = BC1, 3 = BC3), u8 mips, u32 packed size per mip, raw-deflate data per mip (largest first)."""
import glob, os, shutil, struct, sys, zlib
import numpy as np
import numba as nb
from common import img

@nb.njit(cache=True)
def _bc(px, w, h, alpha):
    bw, bh = max(1, (w + 3) // 4), max(1, (h + 3) // 4); sz = 16 if alpha else 8; out = np.zeros(bw * bh * sz, np.uint8); c = np.zeros((16, 4))
    for by in range(bh):
        for bx in range(bw):
            for i in range(16):
                y, x = min(h - 1, by * 4 + i // 4), min(w - 1, bx * 4 + i % 4)
                for k in range(4): c[i, k] = px[y, x, k]
            o = (by * bw + bx) * sz
            if alpha:
                a1, a0 = c[:, 3].min(), c[:, 3].max(); a0, a1 = int(round(a0)), int(round(a1)); out[o] = a0; out[o + 1] = a1; bits = 0
                if a0 > a1:
                    for i in range(16):
                        q = int(round((a0 - c[i, 3]) * 7 / (a0 - a1))); q = min(7, max(0, q)); idx = 0 if q == 0 else 1 if q == 7 else q + 1; bits |= idx << (3 * i)
                for k in range(6): out[o + 2 + k] = (bits >> (8 * k)) & 255
                o += 8
            m = np.zeros(3)
            for k in range(3): m[k] = c[:, k].mean()
            # principal axis by power iteration
            cv = np.zeros((3, 3))
            for i in range(16):
                for a in range(3):
                    for b in range(3): cv[a, b] += (c[i, a] - m[a]) * (c[i, b] - m[b])
            v = np.array([.6, .7, .5])
            for _ in range(5):
                n = np.zeros(3)
                for a in range(3): n[a] = cv[a, 0] * v[0] + cv[a, 1] * v[1] + cv[a, 2] * v[2]
                l = np.sqrt((n * n).sum())
                if l < 1e-6: break
                v = n / l
            lo, hi = 1e9, -1e9
            for i in range(16):
                t = (c[i, 0] - m[0]) * v[0] + (c[i, 1] - m[1]) * v[1] + (c[i, 2] - m[2]) * v[2]; lo = min(lo, t); hi = max(hi, t)
            ins = (hi - lo) / 32; lo += ins; hi -= ins; e = np.zeros(2, np.int64); d = np.zeros((2, 3))
            for s in range(2):
                t = hi if s == 0 else lo; r = int(round(min(255.0, max(0.0, m[0] + v[0] * t)) * 31 / 255)); g = int(round(min(255.0, max(0.0, m[1] + v[1] * t)) * 63 / 255)); b = int(round(min(255.0, max(0.0, m[2] + v[2] * t)) * 31 / 255)); e[s] = (r << 11) | (g << 5) | b
            if e[0] < e[1]: e[0], e[1] = e[1], e[0]
            for s in range(2): d[s, 0] = ((e[s] >> 11) & 31) * 255 / 31; d[s, 1] = ((e[s] >> 5) & 63) * 255 / 63; d[s, 2] = (e[s] & 31) * 255 / 31
            bits = 0
            if e[0] != e[1]:
                ax = d[1] - d[0]; ll = (ax * ax).sum()
                for i in range(16):
                    t = ((c[i, 0] - d[0, 0]) * ax[0] + (c[i, 1] - d[0, 1]) * ax[1] + (c[i, 2] - d[0, 2]) * ax[2]) / ll; q = min(3, max(0, int(round(t * 3)))); idx = 0 if q == 0 else 2 if q == 1 else 3 if q == 2 else 1; bits |= idx << (2 * i)
            out[o] = e[0] & 255; out[o + 1] = e[0] >> 8; out[o + 2] = e[1] & 255; out[o + 3] = e[1] >> 8
            for k in range(4): out[o + 4 + k] = (bits >> (8 * k)) & 255
    return out

def btx(src, dst, cutoff=.36):
    from PIL import Image
    alpha = src.endswith('.png') and 'albedo' in src; a = np.asarray(Image.open(src).convert('RGBA')).astype(np.float32); h, w = a.shape[:2]
    if w & (w - 1) or h & (h - 1):   # power-of-two sides keep mips and wrap simple
        W, H = [1 << int(round(np.log2(q))) for q in (w, h)]; a = np.asarray(Image.open(src).convert('RGBA').resize((W, H), Image.LANCZOS)).astype(np.float32); h, w = H, W
    normal = 'normal' in src; cov = (a[..., 3] > cutoff * 255).mean(); mips = []
    while True:
        q = a.copy()
        if alpha and mips and .001 < cov < .999:
            lo, hi = .5, 6.0
            for _ in range(14): s = (lo + hi) / 2; lo, hi = (s, hi) if (a[..., 3] * s > cutoff * 255).mean() < cov else (lo, s)
            q[..., 3] = np.minimum(255, a[..., 3] * lo)
        mips.append(zlib.compress(_bc(q, w, h, alpha).tobytes(), 9)[2:-4])
        if w == 1 and h == 1: break
        W, H = max(1, w // 2), max(1, h // 2); a = a[:H * (h // H), :W * (w // W)].reshape(H, h // H, W, w // W, 4).mean((1, 3)); w, h = W, H
        if normal: n = a[..., :3] / 127.5 - 1; n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-4); a[..., :3] = (n + 1) * 127.5
    top = np.asarray(Image.open(src)).shape; W0, H0 = [1 << int(round(np.log2(q))) for q in (top[1], top[0])]
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    with open(dst, 'wb') as f: f.write(b'BTX1' + struct.pack('<HHBB', W0, H0, 3 if alpha else 1, len(mips)) + struct.pack('<%dI' % len(mips), *map(len, mips)) + b''.join(mips))

def textures(path):
    """Texture names referenced by a .bgm file."""
    b = open(path, 'rb').read(); import re
    return set(m.decode() for m in re.findall(rb'nature/models/tex/([A-Za-z0-9_]+)', b))

def main(work, assets, filt=''):
    from PIL import Image
    used = set()
    for f in sorted(glob.glob(work + '/nature/models/*.bgm')):
        used |= textures(f)
        if filt in f: shutil.copy(f, assets + '/nature/models/')
    if os.path.isdir(work + '/nature/models/ground'): shutil.copytree(work + '/nature/models/ground', assets + '/nature/models/ground', dirs_exist_ok=True)
    # transmitted light of leaves: brighter, more yellow-green than the reflected colour (chlorophyll), kept small
    leafy = ('twig_', 'grass_', 'reeds', 'dune_', 'fern_', 'nettle', 'weed', 'celan', 'dandel', 'periw', 'shrub', 'fol_palm', 'anthur', 'calath')
    for t in sorted(used):
        if not t.endswith('_albedo') or not t.startswith(leafy) or 'snow' in t: continue
        s = [p for p in ('%s/nature/models/tex/%s.png' % (work, t), '%s/nature/foliage/%s.png' % (work, t.replace('fol_', '', 1))) if os.path.exists(p)]
        o = '%s/nature/models/tex/%s.jpg' % (work, t.replace('_albedo', '_trans')); used = used | {t.replace('_albedo', '_trans')}
        if s and (not os.path.exists(o) or os.path.getmtime(o) < os.path.getmtime(s[0])):
            a = Image.open(s[0]).convert('RGB'); a = a.resize((max(4, a.size[0] // 4), max(4, a.size[1] // 4)), Image.BOX); l = (np.asarray(a).astype(np.float32) / 255) ** 2.2; l = np.clip(l * np.array([1.05, 1.35, .45]), 0, 1); Image.fromarray((l ** (1 / 2.2) * 255).astype(np.uint8)).save(o, quality=92)
    for t in sorted(used):
        c = [p for p in ('%s/nature/models/tex/%s.png' % (work, t), '%s/nature/models/tex/%s.jpg' % (work, t), '%s/nature/bark/%s.jpg' % (work, t.replace('bark_', '', 1)), '%s/nature/rock/%s.jpg' % (work, t.replace('rocks_', '', 1)), '%s/nature/foliage/%s.png' % (work, t.replace('fol_', '', 1)), '%s/nature/ground/%s.jpg' % (work, t.replace('ground_', '', 1))) if os.path.exists(p)]
        if not c: print('missing', t); continue
        d = '%s/nature/models/tex/%s.btx' % (assets, t)
        if not os.path.exists(d) or os.path.getmtime(d) < os.path.getmtime(c[0]): btx(c[0], d)
    # 1K copies of the ground / rock sets: machines that cap textures at 1K decode a quarter of the pixels
    from PIL import Image
    for f in sorted(glob.glob(assets + '/nature/ground/*.jpg') + glob.glob(assets + '/nature/rock/*.jpg')):
        d = assets + '/nature/models/ground/lo/' + os.path.basename(f); im = Image.open(f)
        if im.size[0] <= 1024 or (os.path.exists(d) and os.path.getmtime(d) >= os.path.getmtime(f)): continue
        os.makedirs(os.path.dirname(d), exist_ok=True); im.resize((1024, 1024), Image.LANCZOS).save(d, quality=88)
    for f in glob.glob(assets + '/nature/models/tex/*.btx'):
        if os.path.basename(f)[:-4] not in used: os.remove(f)

if __name__ == '__main__': main(*sys.argv[1:])
