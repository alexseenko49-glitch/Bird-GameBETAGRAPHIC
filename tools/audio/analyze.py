#!/usr/bin/env python3
"""Visual + numeric QA for generated audio (we cannot listen, so we look).

  python3 tools/audio/analyze.py GROUP_NAME file1.ogg file2.ogg ...   -> screenshots/audio_GROUP_NAME.png
  python3 tools/audio/analyze.py --all                                -> one sheet per assets/audio sub-folder

Each panel: log-frequency spectrogram (30 Hz - 20 kHz, dB colour) over a waveform min/max overview
(red = samples above -0.1 dBFS). Label: duration, peak dBFS, integrated LUFS, DC offset.
Also prints a stats table (and flags clipping, DC offset, silence, missing low end).
"""
import glob
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from dsp import SR, lufs, read_audio  # noqa: E402

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(REPO, 'screenshots')

_CMAP = np.array([[0, 0, 4], [40, 11, 84], [101, 21, 110], [159, 42, 99], [212, 72, 66], [245, 125, 21],
                  [250, 193, 39], [252, 255, 164]], dtype=float)


def cmap(v):
    v = np.clip(v, 0, 1) * (len(_CMAP) - 1)
    i = np.minimum(v.astype(int), len(_CMAP) - 2)
    f = (v - i)[..., None]
    return (_CMAP[i] * (1 - f) + _CMAP[i + 1] * f).astype(np.uint8)


def spectrogram(x, width, height, fmin=30, fmax=20000, nfft=2048):
    m = x.mean(axis=1) if x.ndim == 2 else x
    if len(m) < nfft:
        m = np.pad(m, (0, nfft - len(m)))
    hop = max(64, (len(m) - nfft) // width)
    frames = 1 + (len(m) - nfft) // hop
    win = np.hanning(nfft)
    idx = np.arange(nfft)[None, :] + hop * np.arange(frames)[:, None]
    spec = np.abs(np.fft.rfft(m[idx] * win, axis=1)) / (nfft / 4)
    sdb = 20 * np.log10(np.maximum(spec, 1e-7))
    freqs = np.fft.rfftfreq(nfft, 1 / SR)
    rows = fmin * (fmax / fmin) ** (np.arange(height)[::-1] / (height - 1))
    img = np.empty((height, frames))
    for j in range(frames):
        img[:, j] = np.interp(rows, freqs, sdb[j])
    # resample columns to width
    cols = np.linspace(0, frames - 1, width).astype(int)
    img = img[:, cols]
    v = (img + 100) / 100  # -100 dB .. 0 dB
    return cmap(v)


def waveform(x, width, height):
    m = x if x.ndim == 1 else x.max(axis=1) * 0 + x[:, 0]
    a = np.zeros((height, width, 3), np.uint8) + 18
    n = len(m)
    edges = np.linspace(0, n, width + 1).astype(int)
    mid = height // 2
    for c in range(width):
        seg = (x[edges[c]:max(edges[c] + 1, edges[c + 1])])
        if seg.size == 0:
            continue
        lo, hi = seg.min(), seg.max()
        y0, y1 = int(mid - hi * (mid - 1)), int(mid - lo * (mid - 1))
        clip = np.abs(seg).max() >= 0.9886  # -0.1 dBFS
        a[max(0, y0):min(height, y1 + 1), c] = (230, 60, 60) if clip else (90, 200, 255)
    a[mid, :] = (60, 60, 60)
    return a


def stats(path):
    x = read_audio(path)
    peak = float(np.abs(x).max()) if x.size else 0
    dur = len(x) / SR
    loud = lufs(x) if dur > 0.45 else float('nan')
    dc = float(np.abs(x.mean(axis=0)).max()) if x.size else 0
    m = x.mean(axis=1)
    spec = np.abs(np.fft.rfft(m[:SR * 30])) if len(m) else np.zeros(1)
    f = np.fft.rfftfreq(min(len(m), SR * 30), 1 / SR)
    tot = spec.sum() + 1e-12
    low = spec[f < 150].sum() / tot
    high = spec[f > 6000].sum() / tot
    return x, dict(dur=dur, peak_db=20 * np.log10(max(peak, 1e-9)), lufs=loud, dc=dc, low=low, high=high,
                   ch=x.shape[1])


def sheet(name, files, cols=None, pw=420, sh=150, wh=46):
    files = list(files)
    if not files:
        return None
    cols = cols or (3 if len(files) > 4 else len(files))
    rows = (len(files) + cols - 1) // cols
    ph = sh + wh + 30
    img = Image.new('RGB', (cols * (pw + 10) + 10, rows * (ph + 10) + 40), (10, 10, 14))
    d = ImageDraw.Draw(img)
    try:
        font = ImageFont.truetype(os.path.join(REPO, 'assets', 'fonts', 'DejaVuSans.ttf'), 12)
        big = ImageFont.truetype(os.path.join(REPO, 'assets', 'fonts', 'DejaVuSans-Bold.ttf'), 16)
    except Exception:
        font = big = ImageFont.load_default()
    d.text((10, 10), 'BIRD GAME audio QA: ' + name + '   (spectrogram 30 Hz-20 kHz log, -100..0 dB; waveform red = >-0.1 dBFS)', fill=(230, 230, 230), font=big)
    print('\n== %s ==' % name)
    print('%-44s %6s %4s %8s %7s %7s %5s %5s  flags' % ('file', 'dur', 'ch', 'peak', 'LUFS', 'DC', 'low', 'high'))
    for i, f in enumerate(files):
        x, s = stats(f)
        flags = []
        if s['peak_db'] > -0.1:
            flags.append('CLIP?')
        if s['dc'] > 0.005:
            flags.append('DC')
        if s['peak_db'] < -40:
            flags.append('SILENT?')
        rel = os.path.relpath(f, os.path.join(REPO, 'assets', 'audio'))
        print('%-44s %6.2f %4d %8.2f %7.2f %7.4f %5.2f %5.2f  %s' % (rel, s['dur'], s['ch'], s['peak_db'], s['lufs'], s['dc'],
                                                                    s['low'], s['high'], ' '.join(flags)))
        cx, cy = 10 + (i % cols) * (pw + 10), 40 + (i // cols) * (ph + 10)
        img.paste(Image.fromarray(spectrogram(x, pw, sh)), (cx, cy + 24))
        wf = x if x.ndim == 1 else x[:, 0]
        img.paste(Image.fromarray(waveform(wf, pw, wh)), (cx, cy + 24 + sh))
        label = '%s  %.1fs  pk %.1f dB  %s LUFS%s' % (rel, s['dur'], s['peak_db'],
                                                    ('%.1f' % s['lufs']) if s['lufs'] == s['lufs'] else '-',
                                                    '  ' + ' '.join(flags) if flags else '')
        d.text((cx, cy + 5), label, fill=(255, 120, 120) if flags else (210, 210, 210), font=font)
        # frequency gridlines labels
        for fr in (100, 1000, 10000):
            yy = cy + 24 + int((1 - np.log(fr / 30) / np.log(20000 / 30)) * (sh - 1))
            d.line([(cx, yy), (cx + 6, yy)], fill=(255, 255, 255))
            d.text((cx + 8, yy - 7), ('%dk' % (fr // 1000)) if fr >= 1000 else str(fr), fill=(200, 200, 200), font=font)
    os.makedirs(OUT, exist_ok=True)
    out = os.path.join(OUT, 'audio_%s.png' % name)
    img.save(out)
    print('->', out)
    return out


def main():
    if len(sys.argv) >= 2 and sys.argv[1] == '--all':
        base = os.path.join(REPO, 'assets', 'audio')
        groups = {
            'ui': sorted(glob.glob(os.path.join(base, 'ui', '*.ogg'))),
            'sfx': sorted(f for f in glob.glob(os.path.join(base, 'sfx', '*.ogg')) if not f.endswith(('_02.ogg', '_03.ogg', '_04.ogg', '_05.ogg', '_06.ogg'))),
            'birds': sorted(f for f in glob.glob(os.path.join(base, 'birds', '*.ogg')) if not f.endswith(('_03.ogg', '_04.ogg', '_05.ogg'))),
            'ambience': sorted(glob.glob(os.path.join(base, 'ambience', '*.ogg'))),
            'music': sorted(glob.glob(os.path.join(base, 'music', '*.ogg'))),
        }
        for g, fl in groups.items():
            if g == 'music':
                sheet(g, fl, cols=1, pw=1400, sh=220, wh=70)
            else:
                sheet(g, fl, cols=4)
    elif len(sys.argv) >= 3:
        sheet(sys.argv[1], sys.argv[2:])
    else:
        print(__doc__)


if __name__ == '__main__':
    main()
