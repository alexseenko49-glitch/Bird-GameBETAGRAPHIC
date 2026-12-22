"""Shared helpers of the nature asset pipeline: mesh container, .bgm writer, glTF reader, decimation, texture tools and a small
orthographic software rasteriser that bakes twigs, grass cards and tree impostors from scanned geometry.
Needs numpy, pillow, scipy, numba, fast_simplification (build machine only; the game reads the finished files)."""
import json, os, struct
import numpy as np
from PIL import Image
from scipy import ndimage
import numba as nb

# ------------------------------------------------------------------ mesh
class M:
    """Triangle soup with shared vertices: p, n (n,3), uv (n,2), c (n,3) 0..1, f (m,3)."""
    def __init__(s, p=None, n=None, uv=None, c=None, f=None):
        s.p = np.zeros((0, 3)) if p is None else np.asarray(p, float)
        k = len(s.p)
        s.n = np.zeros((k, 3)) if n is None else np.asarray(n, float)
        s.uv = np.zeros((k, 2)) if uv is None else np.asarray(uv, float)
        s.c = np.ones((k, 3)) if c is None else np.asarray(c, float)
        s.f = np.zeros((0, 3), int) if f is None else np.asarray(f, int)
    @property
    def tris(s): return len(s.f)
    def copy(s): return M(s.p.copy(), s.n.copy(), s.uv.copy(), s.c.copy(), s.f.copy())

def merge(ms):
    ms = [m for m in ms if len(m.p)]
    if not ms: return M()
    o = np.cumsum([0] + [len(m.p) for m in ms])
    return M(np.vstack([m.p for m in ms]), np.vstack([m.n for m in ms]), np.vstack([m.uv for m in ms]), np.vstack([m.c for m in ms]),
             np.vstack([m.f + o[i] for i, m in enumerate(ms)]))

def norm(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)

def compact(m):
    used = np.unique(m.f); r = np.full(len(m.p), -1); r[used] = np.arange(len(used))
    return M(m.p[used], m.n[used], m.uv[used], m.c[used], r[m.f])

def transform(m, R=None, t=(0, 0, 0), s=1.0):
    q = m.copy()
    q.p = q.p * s
    if R is not None: q.p = q.p @ np.asarray(R).T; q.n = q.n @ np.asarray(R).T
    q.p = q.p + np.asarray(t, float)
    return q

def rot_y(a): c, s = np.cos(a), np.sin(a); return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
def rot_x(a): c, s = np.cos(a), np.sin(a); return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])

def decimate(m, target, boundary=True):
    """Quadric decimation. Works on position-welded topology so UV seams do not tear; UVs, normals and colours are
    transferred from the nearest point of the source chart."""
    if m.tris <= target: return m.copy()
    import fast_simplification
    # weld on position only when that does not destroy UVs: seams keep both vertices (uv is part of the key)
    key = np.round(np.hstack([m.p * 2e4, m.uv * 4096])).astype(np.int64)
    _, idx, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    inv = inv.reshape(-1)
    w = M(m.p[idx], m.n[idx], m.uv[idx], m.c[idx], inv[m.f])
    ok = (w.f[:, 0] != w.f[:, 1]) & (w.f[:, 1] != w.f[:, 2]) & (w.f[:, 0] != w.f[:, 2]); w.f = w.f[ok]
    p2, f2 = fast_simplification.simplify(w.p.astype(np.float32), w.f.astype(np.int32), target_reduction=float(max(0.0, min(0.9999, 1 - target / len(w.f)))), agg=5)
    from scipy.spatial import cKDTree
    # attribute transfer per corner: nearest source vertices among those in the same UV chart (majority of the triangle)
    lab = charts(w)
    vl = np.zeros(len(w.p), int); vl[w.f.reshape(-1)] = np.repeat(lab, 3)
    tree = cKDTree(w.p)
    d, near = tree.query(p2, k=8)
    P, N, U, C, F = [], [], [], [], []; cache = {}
    for t in f2:
        cand = [set(vl[near[v]]) for v in t]
        common = cand[0] & cand[1] & cand[2]
        L = min(common, key=lambda q: sum(min(d[v][vl[near[v]] == q]) for v in t)) if common else None
        out = []
        for v in t:
            sel = near[v][vl[near[v]] == L] if L is not None else near[v]
            s = sel[0]; k = (v, s)
            if k not in cache:
                cache[k] = len(P); P.append(p2[v]); N.append(w.n[s]); U.append(w.uv[s]); C.append(w.c[s])
            out.append(cache[k])
        F.append(out)
    return M(np.array(P), np.array(N), np.array(U), np.array(C), np.array(F))

def charts(m):
    """Connected component label per triangle (vertices are split at UV seams)."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    n = len(m.p); a = np.concatenate([m.f[:, 0], m.f[:, 1]]); b = np.concatenate([m.f[:, 1], m.f[:, 2]])
    _, l = connected_components(coo_matrix((np.ones(len(a)), (a, b)), shape=(n, n)), directed=False)
    return l[m.f[:, 0]]

# ------------------------------------------------------------------ glTF
def load_gltf(path):
    """Returns {node name: [(material name, M)]} in node-local space (node rotation / scale applied, translation dropped)."""
    g = json.load(open(path)); base = os.path.dirname(path)
    bufs = [np.fromfile(os.path.join(base, b['uri']), np.uint8) for b in g['buffers']]
    T = {5126: np.float32, 5123: np.uint16, 5125: np.uint32, 5121: np.uint8, 5122: np.int16, 5120: np.int8}; K = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}
    def acc(i):
        a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]; t = np.dtype(T[a['componentType']]); k = K[a['type']]
        o = v.get('byteOffset', 0) + a.get('byteOffset', 0); st = v.get('byteStride', 0)
        if st and st != t.itemsize * k:
            raw = np.lib.stride_tricks.as_strided(bufs[v['buffer']][o:], (a['count'], t.itemsize * k), (st, 1)); return raw.copy().view(t).reshape(-1, k)
        return bufs[v['buffer']][o:o + a['count'] * k * t.itemsize].view(t).reshape(-1, k)
    out = {}
    for nd in g['nodes']:
        if 'mesh' not in nd: continue
        parts = []
        for pr in g['meshes'][nd['mesh']]['primitives']:
            at = pr['attributes']; m = M(acc(at['POSITION']), acc(at['NORMAL']), acc(at['TEXCOORD_0']), None, acc(pr['indices']).reshape(-1, 3).astype(int))
            if 'rotation' in nd:
                x, y, z, w = nd['rotation']
                R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
            else: R = np.eye(3)
            sc = np.array(nd.get('scale', [1, 1, 1]), float)
            m.p = (m.p * sc) @ R.T; m.n = norm(m.n @ R.T)
            parts.append((g['materials'][pr['material']]['name'], m))
        out[nd['name']] = parts
    return out

# ------------------------------------------------------------------ textures (float 0..1, sRGB values)
def img(path, mode='RGB'):
    im = Image.open(path)
    if im.mode.startswith('I'): return (np.asarray(im).astype(np.float32) / 65535.0) if mode == 'L' else np.repeat((np.asarray(im).astype(np.float32) / 65535.0)[..., None], 3, 2)
    return np.asarray(im.convert(mode)).astype(np.float32) / 255.0

def resize(a, w, h=None):
    h = h or w
    if a.ndim == 2: return np.asarray(Image.fromarray(a.astype(np.float32), 'F').resize((w, h), Image.BOX if a.shape[1] >= w else Image.BICUBIC))
    return np.stack([resize(a[..., i], w, h) for i in range(a.shape[2])], 2)

def dilate(rgb, a, thr=0.4):
    """Fills colour under transparent texels from the nearest opaque one (no dark mip fringes)."""
    i = ndimage.distance_transform_edt(a < thr, return_distances=False, return_indices=True)
    return rgb[i[0], i[1]]

def save(path, a, q=90):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im = Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8))
    if path.endswith('.png'): im.save(path, optimize=True)
    else: im.save(path, quality=q, subsampling=0)

def tone(rgb, a, target, sat=1.0, contrast=1.0):
    """Shifts the mean sRGB colour of the opaque texels to target (0..255)."""
    m = rgb[a > 0.5].mean(0); t = np.array(target) / 255.0
    r = rgb * (t / np.maximum(m, 1e-3)); g = r.mean(2, keepdims=True); r = g + (r - g) * sat
    return np.clip(t + (r - t) * contrast, 0, 1)

# ------------------------------------------------------------------ rasteriser
@nb.njit(cache=True)
def _raster(P, UV, N, C, F, tex, texn, hasn, W, H, col, nrm, dep, cut):
    th, tw = tex.shape[0], tex.shape[1]
    for t in range(F.shape[0]):
        a, b, c = F[t]
        x0, y0, x1, y1, x2, y2 = P[a, 0], P[a, 1], P[b, 0], P[b, 1], P[c, 0], P[c, 1]
        d = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(d) < 1e-9: continue
        lx, hx = max(0, int(np.floor(min(x0, x1, x2)))), min(W - 1, int(np.ceil(max(x0, x1, x2))))
        ly, hy = max(0, int(np.floor(min(y0, y1, y2)))), min(H - 1, int(np.ceil(max(y0, y1, y2))))
        # tangent frame in view space for the normal map
        du1, dv1 = UV[b, 0] - UV[a, 0], UV[b, 1] - UV[a, 1]; du2, dv2 = UV[c, 0] - UV[a, 0], UV[c, 1] - UV[a, 1]
        dt = du1 * dv2 - du2 * dv1
        T = np.zeros(3); B = np.zeros(3)
        if hasn and abs(dt) > 1e-14:
            for k in range(3):
                s = -1.0 if k == 1 else 1.0
                e1, e2 = (P[b, k] - P[a, k]) * s, (P[c, k] - P[a, k]) * s
                T[k] = (e1 * dv2 - e2 * dv1) / dt; B[k] = -(e2 * du1 - e1 * du2) / dt
            lt, lb = np.sqrt((T * T).sum()), np.sqrt((B * B).sum())
            if lt > 0: T /= lt
            if lb > 0: B /= lb
        for y in range(ly, hy + 1):
            for x in range(lx, hx + 1):
                px, py = x + 0.5, y + 0.5
                w1 = ((px - x0) * (y2 - y0) - (x2 - x0) * (py - y0)) / d; w2 = ((x1 - x0) * (py - y0) - (px - x0) * (y1 - y0)) / d; w0 = 1 - w1 - w2
                if w0 < 0 or w1 < 0 or w2 < 0: continue
                z = w0 * P[a, 2] + w1 * P[b, 2] + w2 * P[c, 2]
                if z <= dep[y, x]: continue
                u = w0 * UV[a, 0] + w1 * UV[b, 0] + w2 * UV[c, 0]; v = w0 * UV[a, 1] + w1 * UV[b, 1] + w2 * UV[c, 1]
                i = int(np.floor(u * tw)) % tw; j = int(np.floor(v * th)) % th
                if tex[j, i, 3] < cut: continue
                dep[y, x] = z
                n0 = w0 * N[a, 0] + w1 * N[b, 0] + w2 * N[c, 0]; n1 = w0 * N[a, 1] + w1 * N[b, 1] + w2 * N[c, 1]; n2 = w0 * N[a, 2] + w1 * N[b, 2] + w2 * N[c, 2]
                if hasn:
                    q0, q1, q2 = texn[j, i, 0] * 2 - 1, texn[j, i, 1] * 2 - 1, texn[j, i, 2] * 2 - 1
                    n0, n1, n2 = T[0] * q0 + B[0] * q1 + n0 * q2, T[1] * q0 + B[1] * q1 + n1 * q2, T[2] * q0 + B[2] * q1 + n2 * q2
                if n2 < 0: n0, n1, n2 = -n0, -n1, -n2
                l = np.sqrt(n0 * n0 + n1 * n1 + n2 * n2) + 1e-9
                nrm[y, x, 0] = n0 / l; nrm[y, x, 1] = n1 / l; nrm[y, x, 2] = n2 / l
                for k in range(3): col[y, x, k] = tex[j, i, k] * (w0 * C[a, k] + w1 * C[b, k] + w2 * C[c, k])

def bake(parts, R, x0, x1, y0, y1, W, H, ss=3, cut=0.4):
    """Orthographic bake. parts = [(M, rgba tex, normal tex or None)]; R rotates world -> view (x right, y up, z towards the eye).
    Returns albedo rgb (dilated), alpha, normal map (0..1, OpenGL y up), depth."""
    w, h = W * ss, H * ss
    col = np.zeros((h, w, 3), np.float32); nrm = np.zeros((h, w, 3), np.float32); dep = np.full((h, w), -1e9)
    for m, tex, tn in parts:
        if not len(m.f): continue
        v = m.p @ R.T; P = np.stack([(v[:, 0] - x0) / (x1 - x0) * w, (y1 - v[:, 1]) / (y1 - y0) * h, v[:, 2] * w / (x1 - x0)], 1)
        n = m.n @ R.T
        _raster(P, m.uv, n, m.c, m.f.astype(np.int64), tex.astype(np.float32), (tn if tn is not None else tex[:1, :1]).astype(np.float32), tn is not None, w, h, col, nrm, dep, cut)
    a = (dep > -1e8).astype(np.float32)
    rs = lambda q: q.reshape(H, ss, W, ss, -1).mean((1, 3))
    A = rs(a[..., None])[..., 0]; rgb = rs(col * a[..., None]) / np.maximum(A, 1e-4)[..., None]; n = rs(nrm * a[..., None]); n[A < 1e-4] = (0, 0, 1)
    if A.max() > 0: rgb = dilate(rgb, A, min(0.4, A.max() * 0.9)); n = dilate(n, A, min(0.4, A.max() * 0.9))
    return rgb, A, norm(n) * 0.5 + 0.5, dep

# ------------------------------------------------------------------ .bgm
def write_bgm(path, mats, lods, dist, info):
    """mats: [dict(name, kind 'lit'|'foliage', albedo, normal, orm, cutoff, wind, rough, double, shadow, tint, transl)],
    lods: [[(material index, M)]], dist: metres per LOD, info: dict(tags, radius, height, col_r, col_h, sphere, perches, nests)."""
    b = bytearray(b'BGM1')
    def S(s): e = (s or '').encode('ascii'); b.extend(struct.pack('<H', len(e))); b.extend(e)
    def T(s): S('' if not s or '_None_' in s else os.path.splitext(s)[0].replace('nature/bark/', 'nature/models/tex/bark_').replace('nature/foliage/', 'nature/models/tex/fol_'))
    def V(a): b.extend(struct.pack('<%df' % len(a), *[float(x) for x in a]))
    S(','.join(info['tags'])); V([info['radius'], info['height'], info.get('col_r', 0), info.get('col_h', 0)]); b.append(1 if info.get('sphere') else 0)
    for k in ('perches', 'nests'):
        q = info.get(k, []); b.extend(struct.pack('<H', len(q)))
        for p in q: V(p)
    b.append(len(mats))
    for m in mats:
        S(m['name']); b.append(1 if m.get('kind') == 'foliage' else 0)
        for k in ('albedo', 'normal', 'orm'): T(m.get(k))
        V([m.get('cutoff', 0), m.get('wind', 0), m.get('rough', 0.85), m.get('transl', 0.6)] + [m.get('parallax', 0)] + list(m.get('tint', (1, 1, 1))))
        b.append((1 if m.get('double') else 0) | (2 if m.get('shadow', True) else 0))
    b.append(len(lods)); V(dist)
    for lod in lods:
        lod = [(i, m) for i, m in lod if len(m.f)]
        b.append(len(lod))
        for i, m in lod:
            m = compact(m); lo, hi = m.p.min(0), m.p.max(0); ex = np.maximum(hi - lo, 1e-6)
            ul, uh = m.uv.min(0), m.uv.max(0); ue = np.maximum(uh - ul, 1e-6)
            b.append(i); b.extend(struct.pack('<II', len(m.p), len(m.f) * 3)); V(lo); V(ex); V(ul); V(ue)
            b.extend(np.round((m.p - lo) / ex * 65535).astype('<u2').tobytes()); b.extend(np.round(norm(m.n) * 127).astype(np.int8).tobytes())
            b.extend(np.round((m.uv - ul) / ue * 65535).astype('<u2').tobytes()); b.extend((np.clip(m.c, 0, 1) * 255 + 0.5).astype(np.uint8).tobytes())
            b.extend(m.f.astype('<u2' if len(m.p) < 65536 else '<u4').tobytes())
    os.makedirs(os.path.dirname(path), exist_ok=True); open(path, 'wb').write(b)
    print('%-22s %7.0f KB  lods %s  dist %s' % (os.path.basename(path), len(b) / 1024, [sum(m.tris for _, m in l) for l in lods], [round(d) for d in dist]))
