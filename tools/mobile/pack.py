"""Asset pack of the phone version: smaller pictures, ETC2 instead of BC blocks (phones cannot read those), nothing that only the
Super / Extreme presets use. Everything else is copied. The game unpacks the archive at its first start.
Usage: pip install pillow numpy etcpak;  python tools/mobile/pack.py [output.zip]
.btx for phones: same layout as tools/models/nature/pack.py, format 4 = ETC2 RGB, 5 = ETC2 RGBA."""
import concurrent.futures, hashlib, io, os, struct, sys, zipfile, zlib
import etcpak
import numpy as np
from PIL import Image

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
SRC = os.path.join(ROOT, 'assets')
CUT = 0.36      # alpha test of the leaves, see tools/models/nature/pack.py

def skip(rel):
    name = os.path.basename(rel)
    return '@hd' in name or name.startswith('sheet_') or '/ground/lo/' in rel or name.endswith(('.json', '.md', '.py', '.ico')) or rel.startswith('nature/models/ground/lo')

def limit(rel):
    """Largest side in pixels, 0 = leave the file alone."""
    if rel.startswith(('textures/ui/', 'textures/sky/', 'icons/', 'fonts/')): return 0
    if rel.startswith('textures/birds/'): return 1024
    if rel.startswith('nature/foliage/'): return 1024 if 'albedo' in rel else 512
    return 512

def unpack(raw, W, H, bc3):
    """BC1 / BC3 to RGBA, the same rules as BtxImage.Unpack (always four colours, no BC1 transparency)."""
    b = np.frombuffer(raw, np.uint8).reshape(-1, 16 if bc3 else 8); n = len(b); c = b[:, -8:].astype(np.int32); pal = np.zeros((n, 4, 3), np.int32)
    for e in (0, 1):
        v = c[:, e * 2] | c[:, e * 2 + 1] << 8
        pal[:, e, 0] = (v >> 11 & 31) * 255 // 31; pal[:, e, 1] = (v >> 5 & 63) * 255 // 63; pal[:, e, 2] = (v & 31) * 255 // 31
    pal[:, 2] = (2 * pal[:, 0] + pal[:, 1]) // 3; pal[:, 3] = (pal[:, 0] + 2 * pal[:, 1]) // 3
    bits = c[:, 4] | c[:, 5] << 8 | c[:, 6] << 16 | c[:, 7].astype(np.int64) << 24; idx = (bits[:, None] >> (2 * np.arange(16))) & 3
    px = np.full((n, 16, 4), 255, np.uint8); px[..., :3] = np.take_along_axis(pal, idx[..., None].repeat(3, 2), 1)
    if bc3:
        a0, a1 = b[:, 0].astype(np.int32), b[:, 1].astype(np.int32); k = np.arange(1, 7)[None]; ap = np.zeros((n, 8), np.int32); ap[:, 0], ap[:, 1] = a0, a1
        eight = ((7 - k) * a0[:, None] + k * a1[:, None]) // 7; k = np.arange(1, 5)[None]; six = np.concatenate([((5 - k) * a0[:, None] + k * a1[:, None]) // 5, np.zeros((n, 1), int), np.full((n, 1), 255)], 1)
        ap[:, 2:] = np.where((a0 > a1)[:, None], eight, six); ab = sum(b[:, 2 + i].astype(np.uint64) << np.uint64(8 * i) for i in range(6))
        px[..., 3] = np.take_along_axis(ap, ((ab[:, None] >> (np.uint64(3) * np.arange(16, dtype=np.uint64))) & np.uint64(7)).astype(np.int64), 1)
    return px.reshape(H // 4, W // 4, 4, 4, 4).transpose(0, 2, 1, 3, 4).reshape(H, W, 4)

def blocks(px, w, h, alpha):
    """ETC2 of one mip; sides are padded to whole 4x4 blocks by repeating the edge."""
    W, H = (w + 3) // 4 * 4, (h + 3) // 4 * 4
    px = np.pad(px, ((0, H - h), (0, W - w), (0, 0)), 'edge')
    data = np.ascontiguousarray(px).tobytes()
    return etcpak.compress_etc2_rgba(data, W, H) if alpha else etcpak.compress_etc2_rgb(data, W, H)

def btx(b):
    _, w, h, fmt, n = struct.unpack_from('<IHHBB', b); lens = struct.unpack_from('<%dI' % n, b, 10); pos = 10 + 4 * n; out = []; alpha = fmt == 3; first = 1 if max(w, h) >= 1024 and n > 1 else 0
    W0, H0 = max(1, w >> first), max(1, h >> first)
    for i in range(n):
        raw = zlib.decompress(b[pos:pos + lens[i]], -15); pos += lens[i]
        if i >= first:
            W, H = (w + 3) // 4 * 4, (h + 3) // 4 * 4
            px = unpack(raw, W, H, alpha)[:h, :w]
            out.append(zlib.compress(blocks(px, w, h, alpha), 9)[2:-4])
        w, h = max(1, w // 2), max(1, h // 2)
    return b'BTX1' + struct.pack('<HHBB', W0, H0, 5 if alpha else 4, len(out)) + struct.pack('<%dI' % len(out), *map(len, out)) + b''.join(out)

def picture(b, rel, side):
    im = Image.open(io.BytesIO(b)); im = im.convert('RGBA') if im.mode in ('RGBA', 'LA', 'P') else im.convert('RGB')
    a = np.asarray(im); clear = im.mode == 'RGBA' and (a[..., 3] < 250).any(); w, h = im.size; k = side / max(w, h)
    if k < 1:
        size = (max(1, round(w * k)), max(1, round(h * k)))
        if clear:
            # colour weighted by alpha (no dark rims) and the same share of leaf after the alpha test
            f = a.astype(np.float32) / 255; al = f[..., 3:]; pre = np.concatenate([f[..., :3] * al, al], 2)
            small = np.stack([np.asarray(Image.fromarray(pre[..., c]).resize(size, Image.BOX)) for c in range(4)], 2); sa = small[..., 3:]
            plain = np.asarray(im.convert('RGB').resize(size, Image.LANCZOS)).astype(np.float32) / 255
            rgb = np.where(sa > .02, small[..., :3] / np.maximum(sa, .02), plain)
            want = (al > CUT).mean(); lo, hi = .5, 4.0
            if 'albedo' in rel and .001 < want < .999:
                for _ in range(14): s = (lo + hi) / 2; lo, hi = (s, hi) if (sa * s > CUT).mean() < want else (lo, s)
                sa = np.minimum(1, sa * lo)
            im = Image.fromarray((np.clip(np.concatenate([rgb, sa], 2), 0, 1) * 255 + .5).astype(np.uint8), 'RGBA')
        else: im = im.resize(size, Image.LANCZOS)
    o = io.BytesIO()
    if clear: im.save(o, 'PNG', optimize=True)
    else: im.convert('RGB').save(o, 'JPEG', quality=92 if 'normal' in rel else 86, subsampling=0 if 'normal' in rel else 2)   # the game looks at the content, not at the file name
    return o.getvalue() if k < 1 or len(o.getvalue()) < len(b) else b

def one(rel):
    b = open(os.path.join(SRC, rel), 'rb').read()
    if rel.endswith('.btx'): return rel, btx(b)
    if rel.endswith(('.png', '.jpg')) and limit(rel): return rel, picture(b, rel, limit(rel))
    return rel, b

def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, 'src', 'BirdGame.Android', 'Assets', 'pack.zip')
    files = sorted(os.path.relpath(os.path.join(d, f), SRC).replace(os.sep, '/') for d, _, fs in os.walk(SRC) for f in fs)
    files = [f for f in files if not skip(f)]; os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True); sizes = {}; digest = hashlib.sha256()
    with concurrent.futures.ProcessPoolExecutor() as ex, zipfile.ZipFile(out + '.tmp', 'w') as z:
        for rel, b in ex.map(one, files, chunksize=4):
            i = zipfile.ZipInfo(rel, (2024, 1, 1, 0, 0, 0)); i.compress_type = zipfile.ZIP_DEFLATED if rel.endswith(('.bgm', '.ttf', '.frag', '.vert', '.glsl')) else zipfile.ZIP_STORED
            z.writestr(i, b); digest.update(rel.encode() + b'\0' + b); k = '/'.join(rel.split('/')[:2]); sizes[k] = sizes.get(k, 0) + len(b)
    os.replace(out + '.tmp', out)
    # the game unpacks again when this line changes: <digest> <files> <bytes>
    open(os.path.splitext(out)[0] + '.txt', 'w').write('%s %d %d' % (digest.hexdigest()[:16], len(files), sum(sizes.values())))
    for k, v in sorted(sizes.items(), key=lambda q: -q[1])[:14]: print('%7.1f MB  %s' % (v / 1e6, k))
    print('%d files, %.1f MB unpacked, %.1f MB archive' % (len(files), sum(sizes.values()) / 1e6, os.path.getsize(out) / 1e6))

if __name__ == '__main__': main()
