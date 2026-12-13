"""Shared DSP toolkit for BIRD GAME procedural audio (SFX, birds, ambience, music).

Everything is deterministic (explicit numpy Generator seeds) so assets are reproducible.
Requires: numpy, scipy, ffmpeg with libvorbis on PATH.
"""
import os
import subprocess
import tempfile
import wave

import numpy as np
from scipy import signal
from scipy.ndimage import maximum_filter1d, minimum_filter1d, uniform_filter1d

SR = 44100
TAU = 2 * np.pi


# ----------------------------------------------------------------------------- basics

def rng(seed):
    return np.random.default_rng(seed)


def secs(n):
    return int(round(n * SR))


def tvec(dur):
    return np.arange(secs(dur)) / SR


def db(x):
    return 10 ** (x / 20.0)


def to_db(x):
    return 20 * np.log10(max(1e-12, float(x)))


def midi_hz(m):
    return 440.0 * 2 ** ((np.asarray(m, dtype=float) - 69) / 12.0)


def pad(x, n):
    """Pad/trim along time axis (axis 0) to n samples."""
    if len(x) >= n:
        return x[:n]
    shape = (n - len(x),) + x.shape[1:]
    return np.concatenate([x, np.zeros(shape, dtype=x.dtype)])


def mix_into(dst, src, start):
    """Add src into dst at sample offset start (clipped to bounds). Works for mono or stereo arrays."""
    if start >= len(dst):
        return
    if start < 0:
        src = src[-start:]
        start = 0
    n = min(len(src), len(dst) - start)
    if n > 0:
        dst[start:start + n] += src[:n]


def stereo(x, pan=0.0, width=1.0):
    """Mono -> stereo with equal-power pan (-1..1). Stereo input: balance + width."""
    a = (pan + 1) * np.pi / 4
    gl, gr = np.cos(a) * np.sqrt(2), np.sin(a) * np.sqrt(2)
    gl, gr = min(gl, 1.0), min(gr, 1.0)
    if x.ndim == 1:
        return np.stack([x * gl, x * gr], axis=1)
    m = (x[:, 0] + x[:, 1]) * 0.5
    s = (x[:, 0] - x[:, 1]) * 0.5 * width
    return np.stack([(m + s) * gl, (m - s) * gr], axis=1)


def mono(x):
    return x if x.ndim == 1 else x.mean(axis=1)


# ----------------------------------------------------------------------------- envelopes

def env_ar(n, attack, release, curve=4.0):
    """Attack (linear-ish) then exponential release over n samples total."""
    a = max(1, secs(attack))
    out = np.zeros(n)
    a = min(a, n)
    out[:a] = np.linspace(0, 1, a, endpoint=False) ** 0.8
    r = n - a
    if r > 0:
        tt = np.arange(r) / max(1, secs(release))
        out[a:] = np.exp(-curve * tt)
    return out


def env_adsr(n, a, d, s, r, gate=None):
    """Classic ADSR. gate = sustain end time (s); total length n samples."""
    gate_n = n - secs(r) if gate is None else secs(gate)
    gate_n = max(1, min(gate_n, n))
    e = np.zeros(n)
    an, dn = max(1, secs(a)), max(1, secs(d))
    idx = np.arange(n)
    e = np.where(idx < an, idx / an, s + (1 - s) * np.exp(-5 * (idx - an) / dn))
    lvl = e[gate_n - 1]
    rel = np.arange(n - gate_n)
    e[gate_n:] = lvl * np.exp(-6 * rel / max(1, secs(r)))
    return e


def env_exp(n, decay, curve=1.0):
    """exp decay: decay = time to reach -60 dB."""
    tt = np.arange(n) / SR
    return np.exp(-6.9 * tt / max(1e-4, decay)) ** curve


def fade_edges(x, fin=0.002, fout=0.01):
    x = x.copy()
    a, b = max(1, secs(fin)), max(1, secs(fout))
    a, b = min(a, len(x)), min(b, len(x))
    ra = np.sin(np.linspace(0, np.pi / 2, a)) ** 2
    rb = np.cos(np.linspace(0, np.pi / 2, b)) ** 2
    if x.ndim == 2:
        ra, rb = ra[:, None], rb[:, None]
    x[:a] *= ra
    x[-b:] *= rb
    return x


def curve(points, n):
    """Piecewise-linear automation curve from [(t_seconds, value), ...] over n samples."""
    ts = np.array([p[0] for p in points]) * SR
    vs = np.array([p[1] for p in points], dtype=float)
    return np.interp(np.arange(n), ts, vs)


def curve_exp(points, n):
    """Like curve() but interpolates in log domain (for frequencies)."""
    ts = np.array([p[0] for p in points]) * SR
    vs = np.log(np.array([p[1] for p in points], dtype=float))
    return np.exp(np.interp(np.arange(n), ts, vs))


# ----------------------------------------------------------------------------- noise

def white(n, r):
    return r.standard_normal(n)


def pink(n, r):
    """Pink noise via FFT shaping (1/f power)."""
    w = r.standard_normal(n)
    f = np.fft.rfft(w)
    k = np.arange(len(f))
    k[0] = 1
    f /= np.sqrt(k)
    p = np.fft.irfft(f, n)
    return p / (np.std(p) + 1e-12)


def brown(n, r):
    w = r.standard_normal(n)
    f = np.fft.rfft(w)
    k = np.arange(len(f)).astype(float)
    k[0] = 1
    f /= k
    p = np.fft.irfft(f, n)
    return p / (np.std(p) + 1e-12)


def smooth_noise(n, rate_hz, r, lo=0.0, hi=1.0):
    """Slowly varying random control signal (cubic-interpolated random points)."""
    pts = max(4, int(n / SR * rate_hz) + 4)
    v = r.uniform(lo, hi, pts)
    xs = np.linspace(0, n, pts)
    from scipy.interpolate import CubicSpline
    cs = CubicSpline(xs, v, bc_type='natural')
    return np.clip(cs(np.arange(n)), min(lo, hi) - 0.1 * abs(hi - lo), max(lo, hi) + 0.1 * abs(hi - lo))


# ----------------------------------------------------------------------------- filters

def _sos(kind, f, order=2, q=None):
    nyq = SR / 2
    if kind in ('lp', 'hp'):
        f = np.clip(f, 10, nyq * 0.98)
        return signal.butter(order, f / nyq, btype='low' if kind == 'lp' else 'high', output='sos')
    lo, hi = f
    lo, hi = max(10, lo), min(nyq * 0.98, hi)
    return signal.butter(order, [lo / nyq, hi / nyq], btype='band', output='sos')


def lp(x, f, order=2):
    return signal.sosfilt(_sos('lp', f, order), x, axis=0)


def hp(x, f, order=2):
    return signal.sosfilt(_sos('hp', f, order), x, axis=0)


def bp(x, lo, hi, order=2):
    return signal.sosfilt(_sos('bp', (lo, hi), order), x, axis=0)


def biquad_coefs(kind, f0, q=0.707, gain_db=0.0):
    """RBJ cookbook biquad. kind: lp hp bp peak lowshelf highshelf notch."""
    f0 = float(np.clip(f0, 5, SR * 0.49))
    w0 = TAU * f0 / SR
    cw, sw = np.cos(w0), np.sin(w0)
    alpha = sw / (2 * q)
    A = 10 ** (gain_db / 40)
    if kind == 'lp':
        b = [(1 - cw) / 2, 1 - cw, (1 - cw) / 2]; a = [1 + alpha, -2 * cw, 1 - alpha]
    elif kind == 'hp':
        b = [(1 + cw) / 2, -(1 + cw), (1 + cw) / 2]; a = [1 + alpha, -2 * cw, 1 - alpha]
    elif kind == 'bp':
        b = [alpha, 0, -alpha]; a = [1 + alpha, -2 * cw, 1 - alpha]
    elif kind == 'notch':
        b = [1, -2 * cw, 1]; a = [1 + alpha, -2 * cw, 1 - alpha]
    elif kind == 'peak':
        b = [1 + alpha * A, -2 * cw, 1 - alpha * A]; a = [1 + alpha / A, -2 * cw, 1 - alpha / A]
    elif kind == 'lowshelf':
        sa = 2 * np.sqrt(A) * alpha
        b = [A * ((A + 1) - (A - 1) * cw + sa), 2 * A * ((A - 1) - (A + 1) * cw), A * ((A + 1) - (A - 1) * cw - sa)]
        a = [(A + 1) + (A - 1) * cw + sa, -2 * ((A - 1) + (A + 1) * cw), (A + 1) + (A - 1) * cw - sa]
    elif kind == 'highshelf':
        sa = 2 * np.sqrt(A) * alpha
        b = [A * ((A + 1) + (A - 1) * cw + sa), -2 * A * ((A - 1) + (A + 1) * cw), A * ((A + 1) + (A - 1) * cw - sa)]
        a = [(A + 1) - (A - 1) * cw + sa, 2 * ((A - 1) - (A + 1) * cw), (A + 1) - (A - 1) * cw - sa]
    else:
        raise ValueError(kind)
    b = np.array(b) / a[0]
    a = np.array(a) / a[0]
    return b, a


def eq(x, kind, f0, q=0.707, gain_db=0.0):
    b, a = biquad_coefs(kind, f0, q, gain_db)
    return signal.lfilter(b, a, x, axis=0)


def tv_filter(x, kind, freqs, q=0.707, block=64):
    """Time-varying biquad (filter sweeps). freqs: array (len(x)) or scalar. Mono or stereo."""
    n = len(x)
    freqs = np.broadcast_to(np.asarray(freqs, dtype=float), (n,))
    y = np.zeros_like(x)
    stereo_in = x.ndim == 2
    zi = np.zeros((2, 2)) if stereo_in else np.zeros(2)
    for s in range(0, n, block):
        e = min(n, s + block)
        b, a = biquad_coefs(kind, freqs[(s + e) // 2], q)
        if stereo_in:
            for c in range(2):
                y[s:e, c], zi[c] = signal.lfilter(b, a, x[s:e, c], zi=zi[c])
        else:
            y[s:e], zi = signal.lfilter(b, a, x[s:e], zi=zi)
    return y


def resonator(x, f0, q):
    """Narrow band-pass resonance (constant 0 dB peak gain)."""
    b, a = biquad_coefs('bp', f0, q)
    return signal.lfilter(b, a, x, axis=0)


def formant(x, formants):
    """Sum of parallel band-pass resonances [(freq, q, gain), ...]."""
    y = np.zeros_like(x)
    for f, q, g in formants:
        y += resonator(x, f, q) * g
    return y


def dc_block(x):
    return signal.lfilter([1, -1], [1, -0.9995], x, axis=0)


# ----------------------------------------------------------------------------- oscillators

def phase_from_freq(freq, phase0=0.0):
    """freq: array of Hz per sample -> phase (radians)."""
    return phase0 + TAU * np.cumsum(freq) / SR


def osc_harmonic(freq, amps, phase0=0.0):
    """Additive oscillator: harmonics k=1.. with amplitudes amps (list or 2D array [k, n]).
    Harmonics above Nyquist are muted (alias-free)."""
    freq = np.asarray(freq, dtype=float)
    ph = phase_from_freq(freq, phase0)
    y = np.zeros_like(ph)
    for k, a in enumerate(amps, start=1):
        mask = (freq * k) < SR * 0.45
        y += np.where(mask, a, 0.0) * np.sin(k * ph)
    return y


_TABLE_CACHE = {}


def _saw_table(nharm, size=2048):
    key = ('saw', nharm, size)
    if key not in _TABLE_CACHE:
        ph = np.arange(size) / size * TAU
        k = np.arange(1, nharm + 1)
        # Fejer-ish taper on the top harmonics keeps it alias-free and smooth
        taper = np.cos(np.linspace(0, np.pi / 2, nharm)) ** 0.5 if nharm > 8 else np.ones(nharm)
        tab = (np.sin(np.outer(k, ph)) * ((1.0 / k) * taper)[:, None]).sum(axis=0) * (2 / np.pi)
        _TABLE_CACHE[key] = np.append(tab, tab[0])
    return _TABLE_CACHE[key]


def _square_table(nharm, size=2048):
    key = ('sq', nharm, size)
    if key not in _TABLE_CACHE:
        ph = np.arange(size) / size * TAU
        k = np.arange(1, nharm + 1, 2)
        tab = (np.sin(np.outer(k, ph)) / k[:, None]).sum(axis=0) * (4 / np.pi)
        _TABLE_CACHE[key] = np.append(tab, tab[0])
    return _TABLE_CACHE[key]


def osc_table(freq, kind='saw', phase0=0.0):
    """Band-limited wavetable oscillator; freq scalar or per-sample array."""
    freq = np.asarray(freq, dtype=float)
    fmax = float(np.max(freq)) if freq.ndim else float(freq)
    nh = int(max(1, min(256, (SR * 0.45) // max(fmax, 1))))
    tab = _saw_table(nh) if kind == 'saw' else _square_table(nh)
    size = len(tab) - 1
    if freq.ndim == 0:
        raise ValueError('osc_table needs per-sample freq; use np.full')
    ph = (phase0 / TAU + np.cumsum(freq) / SR) % 1.0
    idx = ph * size
    i0 = idx.astype(int)
    fr = idx - i0
    return tab[i0] * (1 - fr) + tab[i0 + 1] * fr


# ----------------------------------------------------------------------------- effects

def make_ir(dur=2.0, decay=1.8, seed=1, damp_hz=6000, predelay=0.012, stereo_ir=True, early=True, bright_decay=0.6):
    """Synthetic room/hall impulse response: early reflections + exponentially decaying noise whose high
    frequencies decay faster (air absorption). Returned as (n, 2)."""
    r = rng(seed)
    n = secs(dur)
    out = np.zeros((n, 2))
    tt = np.arange(n) / SR
    for c in range(2):
        nz = r.standard_normal(n)
        lo = lp(nz, damp_hz * 0.35)
        hi = nz - lo
        env_lo = np.exp(-6.9 * tt / decay)
        env_hi = np.exp(-6.9 * tt / (decay * bright_decay))
        tail = lo * env_lo + hi * env_hi * 0.6
        tail = lp(tail, damp_hz)
        fade_in = np.clip(tt / 0.03, 0, 1)
        out[:, c] = tail * fade_in
        if early:
            for k in range(10):
                tk = predelay + r.uniform(0.002, 0.045)
                i = secs(tk)
                if i < n:
                    out[i, c] += r.uniform(0.3, 0.8) * (1 if r.random() < 0.5 else -1) * 3
    pd = secs(predelay)
    out = np.concatenate([np.zeros((pd, 2)), out])[:n]
    out /= np.sqrt(np.sum(out ** 2) / 2) + 1e-12
    return out


def convolve_reverb(x, ir, wet=0.25, dry=1.0):
    """x mono or stereo -> stereo (len(x) + len(ir) - 1 samples is trimmed to len(x) + len(ir))."""
    xs = stereo(x) if x.ndim == 1 else x
    n = len(xs) + len(ir) - 1
    y = np.zeros((n, 2))
    for c in range(2):
        y[:, c] = signal.fftconvolve(xs[:, c], ir[:, c])
    out = y * wet
    out[:len(xs)] += xs * dry
    return out


def feedback_delay(x, delay_s, feedback=0.35, taps=8, lp_hz=4500, pingpong=True, mix=0.25):
    """Tempo delay rendered as a sum of filtered taps (vectorised). Stereo out, same length + tail."""
    xs = stereo(x) if x.ndim == 1 else x
    d = secs(delay_s)
    n = len(xs) + d * taps
    out = np.zeros((n, 2))
    out[:len(xs)] += xs
    tap = mono(xs)
    for k in range(1, taps + 1):
        tap = lp(tap, lp_hz) * feedback if k > 1 else lp(tap, lp_hz) * feedback
        g = mix / max(feedback, 1e-6)
        ch = (k % 2) if pingpong else None
        seg = tap * g
        if ch is None:
            out[k * d:k * d + len(seg), 0] += seg
            out[k * d:k * d + len(seg), 1] += seg
        else:
            out[k * d:k * d + len(seg), ch] += seg
            out[k * d:k * d + len(seg), 1 - ch] += seg * 0.35
        if np.max(np.abs(seg)) < 1e-4:
            break
    return out


def env_follow(x, attack=0.005, release=0.12):
    """Peak-ish envelope follower (vectorised approximation: max filter + one-pole smoothing)."""
    a = np.abs(mono(x))
    w = max(1, secs(attack))
    pk = maximum_filter1d(a, size=w * 2 + 1)
    k = np.exp(-1.0 / max(1, secs(release)))
    return signal.lfilter([1 - k], [1, -k], pk)


def compress(x, threshold_db=-18, ratio=3.0, attack=0.01, release=0.15, makeup_db=0.0, knee_db=6.0):
    env = env_follow(x, attack, release)
    lvl = 20 * np.log10(np.maximum(env, 1e-9))
    over = lvl - threshold_db
    # soft knee
    gr = np.where(over <= -knee_db / 2, 0.0,
                  np.where(over >= knee_db / 2, over * (1 - 1 / ratio),
                           (1 - 1 / ratio) * (over + knee_db / 2) ** 2 / (2 * knee_db)))
    g = db(-gr + makeup_db)
    return x * (g[:, None] if x.ndim == 2 else g)


def limiter(x, ceiling_db=-1.0, lookahead=0.003, release=0.06):
    """Look-ahead brickwall limiter (vectorised): gain reduction is held for 'release' after a peak and
    smoothed, ramps down 'lookahead' before it. Output peak <= ceiling (final safety clip)."""
    c = db(ceiling_db)
    a = np.abs(x).max(axis=1) if x.ndim == 2 else np.abs(x)
    h = 1.0 - np.minimum(1.0, c / np.maximum(a, 1e-9))     # required gain reduction (0 = none)
    w, R = max(1, secs(lookahead)), max(2, secs(release))
    cm = maximum_filter1d(h, size=R + w + 1)              # centred window
    d = (w - R) // 2                                       # shift so window covers [n-R, n+w]
    hh = np.concatenate([np.full(-d, cm[0]), cm[:len(cm) + d]]) if d < 0 else cm
    hs = uniform_filter1d(hh, size=2 * w + 1)
    hs = np.maximum(hs, h)
    g = 1.0 - hs
    y = x * (g[:, None] if x.ndim == 2 else g)
    return np.clip(y, -c, c)


def soft_clip(x, drive=1.0):
    return np.tanh(x * drive) / np.tanh(drive)


def widen(x, amount=1.3):
    m = (x[:, 0] + x[:, 1]) * 0.5
    s = (x[:, 0] - x[:, 1]) * 0.5 * amount
    return np.stack([m + s, m - s], axis=1)


def haas(x, ms=12, pan=0.0):
    """Mono -> wide stereo by small inter-channel delay."""
    d = secs(ms / 1000)
    l = x
    r = np.concatenate([np.zeros(d), x[:-d]]) if d > 0 else x
    s = np.stack([l, r], axis=1)
    return stereo(s, pan)


# ----------------------------------------------------------------------------- loudness (ITU-R BS.1770-4)

def _k_weight(x):
    # pre-filter (high shelf) and RLB high-pass, coefficients derived for arbitrary SR (as in pyloudnorm)
    G, Q, fc = 3.999843853973347, 0.7071752369554196, 1681.974450955533
    K = np.tan(np.pi * fc / SR)
    Vh, Vb = 10 ** (G / 20), (10 ** (G / 20)) ** 0.4996667741545416
    a0 = 1 + K / Q + K * K
    b = [(Vh + Vb * K / Q + K * K) / a0, 2 * (K * K - Vh) / a0, (Vh - Vb * K / Q + K * K) / a0]
    a = [1, 2 * (K * K - 1) / a0, (1 - K / Q + K * K) / a0]
    y = signal.lfilter(b, a, x, axis=0)
    fc, Q = 38.13547087602444, 0.5003270373238773
    K = np.tan(np.pi * fc / SR)
    a = [1, 2 * (K * K - 1) / (1 + K / Q + K * K), (1 - K / Q + K * K) / (1 + K / Q + K * K)]
    b = [1, -2, 1]
    return signal.lfilter(b, a, y, axis=0)


def lufs(x):
    xs = x if x.ndim == 2 else x[:, None]
    y = _k_weight(xs)
    blk, hop = secs(0.4), secs(0.1)
    if len(y) < blk:
        ms = np.mean(np.sum(y ** 2, axis=1))
        return -0.691 + 10 * np.log10(max(ms, 1e-12))
    nb = 1 + (len(y) - blk) // hop
    cs = np.concatenate([np.zeros(1), np.cumsum(np.sum(y ** 2, axis=1))])
    starts = np.arange(nb) * hop
    z = (cs[starts + blk] - cs[starts]) / blk
    l = -0.691 + 10 * np.log10(np.maximum(z, 1e-12))
    z1 = z[l > -70]
    if len(z1) == 0:
        return -70.0
    rel = -0.691 + 10 * np.log10(np.mean(z1)) - 10
    z2 = z[(l > -70) & (l > rel)]
    return -0.691 + 10 * np.log10(np.mean(z2) if len(z2) else np.mean(z1))


def normalize_lufs(x, target=-16.0, peak_db=-1.0):
    g = db(target - lufs(x))
    y = x * g
    if np.max(np.abs(y)) > db(peak_db):
        y = limiter(y, peak_db)
    return y


def normalize_peak(x, peak_db=-1.0):
    p = np.max(np.abs(x))
    return x * (db(peak_db) / p) if p > 0 else x


# ----------------------------------------------------------------------------- loops

def make_loop(x, xfade):
    """x has len L + X samples (X = crossfade). Returns L samples that loop seamlessly: the tail beyond L
    (the natural continuation of the end) is crossfaded (equal power) into the head."""
    X = secs(xfade)
    L = len(x) - X
    y = x[:L].copy()
    t = np.linspace(0, np.pi / 2, X)
    fi, fo = np.sin(t), np.cos(t)
    if x.ndim == 2:
        fi, fo = fi[:, None], fo[:, None]
    y[:X] = x[:X] * fi + x[L:L + X] * fo
    return y


# ----------------------------------------------------------------------------- output

def finalize(x, remove_dc=True):
    x = np.nan_to_num(np.asarray(x, dtype=np.float64))
    if remove_dc:
        x = x - np.mean(x, axis=0)
        x = dc_block(x)
    return x


def write_wav(path, x):
    x = np.clip(x, -1, 1)
    ch = 1 if x.ndim == 1 else x.shape[1]
    # TPDF dither to 16-bit
    d = (np.random.default_rng(0).random(x.shape) - np.random.default_rng(1).random(x.shape)) / 32768.0
    pcm = np.clip(np.round((x + d) * 32767), -32768, 32767).astype('<i2')
    with wave.open(path, 'wb') as w:
        w.setnchannels(ch)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def write_ogg(path, x, quality=5, remove_dc=True):
    """Writes an Ogg Vorbis file (44.1 kHz, mono or stereo) through ffmpeg/libvorbis."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    x = finalize(x, remove_dc)
    fd, tmp = tempfile.mkstemp(suffix='.wav')
    os.close(fd)
    try:
        write_wav(tmp, x)
        subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', tmp, '-c:a', 'libvorbis', '-q:a', str(quality),
                        '-ar', str(SR), '-map_metadata', '-1', path], check=True)
    finally:
        os.remove(tmp)
    return path


def read_audio(path):
    """Decodes any file via ffmpeg -> float array (n, ch) at SR."""
    p = subprocess.run(['ffmpeg', '-loglevel', 'error', '-i', path, '-f', 'f32le', '-ar', str(SR), '-'],
                       capture_output=True, check=True)
    probe = subprocess.run(['ffprobe', '-loglevel', 'error', '-show_entries', 'stream=channels', '-of', 'csv=p=0', path],
                           capture_output=True, text=True, check=True)
    ch = int(probe.stdout.strip().split('\n')[0])
    a = np.frombuffer(p.stdout, dtype='<f4').astype(np.float64)
    return a.reshape(-1, ch)
