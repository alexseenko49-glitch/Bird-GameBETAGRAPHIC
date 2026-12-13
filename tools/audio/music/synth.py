"""Instrument models for the BIRD GAME music pipeline. Every instrument renders one note to a numpy array
(mono 1-D or stereo (n, 2)) and is deterministic. Notes are cached by their parameters."""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
from dsp import (SR, TAU, bp, curve_exp, formant, hp, lp, midi_hz, osc_harmonic, osc_table, phase_from_freq,  # noqa: E402
                 rng, secs, tv_filter, white, eq)


def _t(n):
    return np.arange(n) / SR


def _amp_env(n, attack, decay_to, decay_t, gate_n, release):
    """ADS + release after gate (samples)."""
    t = _t(n)
    a = np.minimum(1.0, t / max(attack, 1e-4))
    ds = decay_to + (1 - decay_to) * np.exp(-np.maximum(0, t - attack) / max(decay_t, 1e-4))
    e = a * ds
    if gate_n < n:
        lvl = e[gate_n - 1] if gate_n > 0 else 0
        rt = np.arange(n - gate_n) / SR
        e[gate_n:] = lvl * np.exp(-rt / max(release, 1e-4) * 4.6)
    return e


# ============================================================================ drums

def kick(vel=1.0, hi=165.0, lo=47.0, decay=0.42, click=1.0, drive=1.6, seed=1):
    r = rng(seed)
    n = secs(decay + 0.08)
    t = _t(n)
    f = lo + (hi - lo) * np.exp(-t / 0.032) + 600 * np.exp(-t / 0.0025)
    body = np.sin(phase_from_freq(f)) * np.minimum(1, t / 0.0015) * np.exp(-t * 6.9 / decay) ** 0.8
    clk = hp(white(n, r), 2500) * np.exp(-t / 0.0025) * 0.25 * click
    y = np.tanh(drive * (body + clk)) / np.tanh(drive)
    return y * vel


def snare(vel=1.0, tune=1.0, snap=1.0, decay=0.16, seed=2):
    r = rng(seed)
    n = secs(decay * 2.2)
    t = _t(n)
    body = (np.sin(phase_from_freq(185 * tune * (1 + 0.25 * np.exp(-t / 0.01)))) * np.exp(-t / 0.05) * 0.8 +
            np.sin(phase_from_freq(330 * tune + 0 * t)) * np.exp(-t / 0.035) * 0.35)
    nz = bp(white(n, r), 1500, 9500) * np.exp(-t / (decay * 0.55)) * 0.9 * snap
    y = np.tanh(1.4 * (body + nz))
    return y * vel


def clap(vel=1.0, seed=3):
    r = rng(seed)
    n = secs(0.35)
    t = _t(n)
    nz = bp(white(n, r), 900, 4200)
    env = np.zeros(n)
    for k, d in enumerate([0.0, 0.009, 0.018]):
        tt = np.maximum(0, t - d)
        env += (t >= d) * np.exp(-tt / 0.0035) * (0.8 + 0.1 * k)
    tt = np.maximum(0, t - 0.026)
    env += (t >= 0.026) * np.exp(-tt / 0.09)
    return np.tanh(1.5 * nz * env) * vel


_HAT_F = [205.3, 304.4, 369.6, 522.7, 540.0, 800.0]


def hat(vel=1.0, decay=0.04, tone=1.0, seed=4):
    r = rng(seed)
    n = secs(decay * 5 + 0.01)
    t = _t(n)
    metal = sum(np.sign(np.sin(TAU * f * 1.6 * tone * t + r.uniform(0, TAU))) for f in _HAT_F) / 6
    nz = white(n, r)
    x = hp(metal * 0.6 + nz * 0.5, 7000, 2)
    x = bp(x, 7000, 16000)
    return x * np.exp(-t / decay) * vel * 1.4


def shaker(vel=1.0, seed=5):
    r = rng(seed)
    n = secs(0.12)
    t = _t(n)
    env = np.minimum(1, t / 0.012) ** 2 * np.exp(-t / 0.035)
    return bp(white(n, r), 4500, 12000) * env * vel


def crash(vel=1.0, decay=1.8, seed=6):
    r = rng(seed)
    n = secs(decay * 1.5)
    t = _t(n)
    metal = sum(np.sign(np.sin(TAU * f * 2.3 * t + r.uniform(0, TAU))) for f in _HAT_F) / 6
    x = hp(white(n, r) * 0.8 + metal * 0.3, 3500)
    bright = tv_filter(x, 'lp', 16000 * np.exp(-t / (decay * 0.6)) + 4000, 0.7, 256)
    return bright * np.exp(-t * 4.6 / decay) * np.minimum(1, t / 0.002) * vel * 0.9


def rim(vel=1.0, seed=7):
    r = rng(seed)
    n = secs(0.08)
    t = _t(n)
    x = np.sin(TAU * 1700 * t) * np.exp(-t / 0.008) + bp(white(n, r), 2000, 6000) * np.exp(-t / 0.004) * 0.6 + \
        np.sin(TAU * 480 * t) * np.exp(-t / 0.015) * 0.5
    return x * vel


def conga(vel=1.0, pitch=1.0, seed=8):
    r = rng(seed)
    n = secs(0.35)
    t = _t(n)
    f = 230 * pitch * (1 + 0.3 * np.exp(-t / 0.008))
    x = np.sin(phase_from_freq(f)) * np.exp(-t / 0.12) + bp(white(n, r), 1000, 4000) * np.exp(-t / 0.004) * 0.4
    return x * vel


def tom(vel=1.0, pitch=1.0, seed=9):
    n = secs(0.5)
    t = _t(n)
    f = 110 * pitch * (1 + 0.6 * np.exp(-t / 0.02))
    return np.tanh(1.5 * np.sin(phase_from_freq(f)) * np.exp(-t / 0.18)) * vel


DRUMS = {'kick': kick, 'snare': snare, 'clap': clap, 'hat': hat, 'ohat': lambda vel=1.0, **k: hat(vel, 0.22, **k),
         'shaker': shaker, 'crash': crash, 'rim': rim, 'conga': conga, 'tom': tom}


# ============================================================================ tonal instruments
# signature: fn(midi, dur_s, vel, **params) -> array (release tail included)

def supersaw(midi, dur, vel=1.0, voices=7, detune=0.18, cutoff=4500, attack=0.02, release=0.35, decay_to=0.85,
             env_amt=1.5, env_t=0.25, res=0.8, seed=10, width=1.0):
    """JP-8000 style supersaw: detuned band-limited saws spread across the stereo field, resonant low-pass with envelope."""
    r = rng(seed + int(midi))
    n = secs(dur + release)
    f0 = float(midi_hz(midi))
    out = np.zeros((n, 2))
    spread = np.linspace(-1, 1, voices)
    for i, s in enumerate(spread):
        cents = s * detune * 100 * (0.7 + 0.3 * abs(s))
        f = f0 * 2 ** (cents / 1200)
        y = osc_table(np.full(n, f), 'saw', r.uniform(0, TAU))
        g = 1.0 if i == voices // 2 else 0.6
        pan = s * 0.9 * width
        a = (pan + 1) * np.pi / 4
        out[:, 0] += y * g * np.cos(a)
        out[:, 1] += y * g * np.sin(a)
    out /= voices ** 0.5
    t = _t(n)
    fc = cutoff * (1 + env_amt * np.exp(-t / env_t)) * (0.6 + 0.4 * vel)
    out = tv_filter(out, 'lp', np.minimum(fc, 18000), q=res, block=128)
    env = _amp_env(n, attack, decay_to, 0.3, secs(dur), release)
    return out * env[:, None] * vel


def pad(midi, dur, vel=1.0, **kw):
    p = dict(voices=5, detune=0.12, cutoff=1800, attack=0.35, release=1.2, decay_to=0.9, env_amt=0.5, env_t=1.0, res=0.7)
    p.update(kw)
    return supersaw(midi, dur, vel, **p)


_KS_CACHE = {}


def pluck(midi, dur, vel=1.0, bright=0.6, decay=0.9, body=1.0, seed=11):
    """Karplus-Strong plucked string, exactly tuned by resampling; plus a soft body resonance."""
    f = float(midi_hz(midi))
    n = secs(min(dur + 0.3, decay * 2.5 + 0.1))
    N = max(2, int(round(SR / f - 0.5)))
    f_ks = SR / (N + 0.5)
    m = int(n * f / f_ks) + 8
    r = rng(seed + int(midi))
    init = r.uniform(-1, 1, N)
    init = lp(init, 800 + 9000 * bright * vel)
    y = np.zeros(m + N + 1)
    y[:N] = init
    loss = 10 ** (-3 / (decay * f_ks))  # -60 dB after `decay` seconds
    i = N
    while i < len(y):
        e = min(len(y), i + N)
        k = np.arange(i, e)
        y[i:e] = loss * 0.5 * (y[k - N] + y[k - N - 1])
        i = e
    # resample to exact pitch
    src = np.arange(len(y))
    out = np.interp(np.arange(n) * (f / f_ks), src, y)
    t = _t(n)
    gate = np.where(t < dur, 1.0, np.exp(-(t - dur) / 0.06))
    out = out * gate
    out = out + body * 0.15 * bp(out, f * 0.9, f * 3)
    return out * vel * 0.9


def epiano(midi, dur, vel=1.0, index=2.2, tine=0.12, decay=1.6, release=0.15, seed=12):
    """2-operator FM electric piano (ratio 1:1 body + 14:1 tine click), velocity-sensitive brightness."""
    f = float(midi_hz(midi))
    n = secs(dur + release + 0.05)
    t = _t(n)
    I = index * vel * (0.35 + 0.65 * np.exp(-t / 0.35))
    mod = np.sin(TAU * f * t)
    body = np.sin(TAU * f * t + I * mod)
    tn = np.sin(TAU * f * 14 * t) * np.exp(-t / 0.015) * tine * vel
    amp = np.exp(-t * 4.6 / (decay * (1.4 - 0.4 * min(1, f / 1000))))
    amp *= np.minimum(1, t / 0.002)
    gate = np.where(t < dur, 1.0, np.exp(-(t - dur) / release))
    return (body + tn) * amp * gate * vel * 0.8


def bell(midi, dur, vel=1.0, ratio=3.5, index=3.0, decay=2.2, seed=13):
    f = float(midi_hz(midi))
    n = secs(max(dur, decay) + 0.2)
    t = _t(n)
    I = index * np.exp(-t / 0.6) * vel
    y = np.sin(TAU * f * t + I * np.sin(TAU * f * ratio * t))
    y += 0.3 * np.sin(TAU * f * 2.01 * t) * np.exp(-t / 0.4)
    return y * np.exp(-t * 4.6 / decay) * np.minimum(1, t / 0.001) * vel * 0.6


def bass(midi, dur, vel=1.0, sub=1.0, mid=0.55, cutoff=400, env_amt=3.0, env_t=0.08, drive=1.4, release=0.05,
         kind='saw', seed=14):
    """Sub sine + filtered saw/square mid layer with a pluck envelope, gently driven."""
    f = float(midi_hz(midi))
    n = secs(dur + release)
    t = _t(n)
    ph0 = 0.0
    s = np.sin(TAU * f * t + ph0)
    m = osc_table(np.full(n, f), 'saw' if kind == 'saw' else 'square')
    fc = cutoff * (1 + env_amt * vel * np.exp(-t / env_t))
    m = tv_filter(m, 'lp', np.minimum(fc, 12000), q=1.1, block=64)
    x = np.tanh(drive * (s * sub + m * mid)) / np.tanh(drive)
    env = np.minimum(1, t / 0.003) * np.where(t < dur, 1.0, np.exp(-(t - dur) / release * 4.6))
    return x * env * vel


def reese(midi, dur, vel=1.0, cutoff=900, seed=15):
    f = float(midi_hz(midi))
    n = secs(dur + 0.06)
    t = _t(n)
    a = osc_table(np.full(n, f * 1.006), 'saw') + osc_table(np.full(n, f / 1.006), 'saw', 1.3)
    a = tv_filter(a, 'lp', cutoff * (1 + 0.5 * np.sin(TAU * 0.5 * t)), q=1.5, block=128)
    s = np.sin(TAU * f * t)
    x = np.tanh(1.5 * (a * 0.45 + s))
    env = np.minimum(1, t / 0.005) * np.where(t < dur, 1.0, np.exp(-(t - dur) / 0.02))
    return x * env * vel


def lead(midi, dur, vel=1.0, prev=None, glide=0.06, vib_rate=5.5, vib_depth=0.012, cutoff=3500, attack=0.008,
         release=0.18, square=0.4, seed=16):
    """Two detuned saws + square, delayed vibrato, portamento from the previous legato note."""
    f = float(midi_hz(midi))
    n = secs(dur + release)
    t = _t(n)
    if prev is not None:
        fp = float(midi_hz(prev))
        g = np.minimum(1, t / glide)
        freq = np.exp(np.log(fp) * (1 - g) + np.log(f) * g)
    else:
        freq = np.full(n, f)
    vib = 1 + vib_depth * np.minimum(1, np.maximum(0, t - 0.18) / 0.25) * np.sin(TAU * vib_rate * t)
    freq = freq * vib
    y = osc_table(freq * 1.004, 'saw') * 0.5 + osc_table(freq / 1.004, 'saw', 2.0) * 0.5 + \
        osc_table(freq * 0.5, 'square', 1.0) * square * 0.5
    y = tv_filter(y, 'lp', cutoff * (1 + 1.2 * np.exp(-t / 0.15)), q=1.0, block=128)
    env = _amp_env(n, attack, 0.8, 0.2, secs(dur), release)
    return y * env * vel * 0.7


def whistle(midi, dur, vel=1.0, prev=None, vib_rate=5.8, vib_depth=0.008, breath=0.06, release=0.12, seed=17):
    """Bird-like whistle lead: near-sine with breath noise, pitch scoop and delayed vibrato."""
    r = rng(seed + int(midi))
    f = float(midi_hz(midi))
    n = secs(dur + release)
    t = _t(n)
    start = float(midi_hz(prev)) if prev is not None else f * 2 ** (-1.2 / 12)
    g = np.minimum(1, t / (0.05 if prev is not None else 0.035))
    freq = np.exp(np.log(start) * (1 - g) + np.log(f) * g)
    freq *= 1 + vib_depth * np.minimum(1, np.maximum(0, t - 0.15) / 0.2) * np.sin(TAU * vib_rate * t)
    y = osc_harmonic(freq, [1, 0.08, 0.02])
    nz = bp(white(n, r), f * 0.8, f * 1.6) * breath * 3
    env = _amp_env(n, 0.02, 0.85, 0.3, secs(dur), release)
    return (y + nz) * env * vel * 0.8


_VOWELS = {'ah': [(800, 6, 1.0), (1150, 8, 0.5), (2900, 10, 0.25), (3900, 10, 0.1)],
           'oh': [(450, 6, 1.0), (800, 8, 0.45), (2830, 10, 0.15)],
           'ee': [(300, 6, 1.0), (2300, 9, 0.5), (3000, 10, 0.35)],
           'oo': [(330, 6, 1.0), (700, 8, 0.3), (2400, 10, 0.08)]}


def vox(midi, dur, vel=1.0, vowel='ah', bend=1.0, release=0.08, seed=18):
    """Synthetic 'vocal chop': buzzy source through vowel formants with a short pitch bend into the note."""
    f = float(midi_hz(midi))
    n = secs(dur + release)
    t = _t(n)
    freq = f * 2 ** ((bend * np.exp(-t / 0.03)) / 12) * (1 + 0.006 * np.sin(TAU * 5.2 * t))
    src = osc_table(freq, 'saw') + osc_table(freq * 1.003, 'saw', 1.0)
    y = formant(src, _VOWELS[vowel]) * 2.2
    y = y + lp(src, 400) * 0.15
    env = _amp_env(n, 0.006, 0.8, 0.12, secs(dur), release)
    return y * env * vel


def arp_synth(midi, dur, vel=1.0, cutoff=1500, env_amt=4.0, decay=0.12, seed=19):
    f = float(midi_hz(midi))
    n = secs(dur + 0.08)
    t = _t(n)
    y = osc_table(np.full(n, f), 'square') * 0.5 + osc_table(np.full(n, f * 1.005), 'saw', 1.0) * 0.5
    y = tv_filter(y, 'lp', cutoff * (1 + env_amt * np.exp(-t / decay)), q=1.4, block=64)
    env = np.minimum(1, t / 0.002) * np.exp(-t / (decay * 2.5)) * np.where(t < dur, 1.0, np.exp(-(t - dur) / 0.02))
    return y * env * vel * 0.8


def organ(midi, dur, vel=1.0, release=0.08, seed=20):
    f = float(midi_hz(midi))
    n = secs(dur + release)
    t = _t(n)
    y = osc_harmonic(np.full(n, f) * (1 + 0.002 * np.sin(TAU * 6 * t)), [1, .6, .3, .25, 0, .12, 0, .1])
    env = np.minimum(1, t / 0.01) * np.where(t < dur, 1.0, np.exp(-(t - dur) / release * 4.6))
    return y * env * vel * 0.5


INSTRUMENTS = {'supersaw': supersaw, 'pad': pad, 'pluck': pluck, 'epiano': epiano, 'bell': bell, 'bass': bass,
               'reese': reese, 'lead': lead, 'whistle': whistle, 'vox': vox, 'arp': arp_synth, 'organ': organ}
GLIDE = {'lead', 'whistle'}


# ============================================================================ transition FX

def riser(dur, seed=30):
    r = rng(seed)
    n = secs(dur)
    t = _t(n)
    f = curve_exp([(0, 300), (dur, 9000)], n)
    nz = tv_filter(white(n, r), 'bp', f, q=1.5, block=128)
    tone = osc_table(curve_exp([(0, 110), (dur, 880)], n), 'saw') * 0.15
    tone = lp(tone, 3000)
    e = (t / dur) ** 2
    return np.stack([nz * e + tone * e, np.roll(nz, 300) * e + tone * e], axis=1) * 0.8


def downlifter(dur, seed=31):
    x = riser(dur, seed)[::-1]
    return x * np.linspace(1, 0.6, len(x))[:, None]


def impact(seed=32):
    r = rng(seed)
    n = secs(2.5)
    t = _t(n)
    boom = np.sin(phase_from_freq(38 + 90 * np.exp(-t / 0.08))) * np.exp(-t / 0.6)
    c = crash(1.0, 2.2, seed)
    c = np.pad(c, (0, max(0, n - len(c))))[:n]
    x = np.tanh(1.3 * boom) * 0.9 + c * 0.6
    return np.stack([x, x], axis=1)


def reverse_crash(dur, seed=33):
    c = crash(1.0, dur * 1.2, seed)[:secs(dur)]
    c = c[::-1] * np.linspace(0.2, 1, len(c)) ** 2
    return np.stack([c, np.roll(c, 200)], axis=1) * 0.8


# ============================================================================ Phase 2 instruments (map identities, combat)

def _partials(f, n, parts, attack=0.001):
    """Modal synthesis: [(ratio, amp, decay_s)] -> struck/plucked tone."""
    t = _t(n)
    y = np.zeros(n)
    for ratio, amp, dk in parts:
        if f * ratio < SR * 0.45:
            y += amp * np.sin(TAU * f * ratio * t) * np.exp(-t * 6.9 / dk)
    return y * np.minimum(1, t / attack)


def celesta(midi, dur, vel=1.0, decay=1.8, seed=40):
    """Glockenspiel/celesta: bright inharmonic bar partials, hard mallet."""
    f = float(midi_hz(midi))
    n = secs(max(dur, decay) + 0.1)
    y = _partials(f, n, [(1, 1, decay), (2.0, 0.25, decay * 0.4), (2.76, 0.3, decay * 0.25), (5.4, 0.12, decay * 0.1)])
    r = rng(seed + int(midi))
    y[:secs(0.004)] += hp(white(secs(0.004), r), 4000) * 0.15
    return y * vel * 0.6


def marimba(midi, dur, vel=1.0, decay=0.7, seed=41):
    """Marimba: tuned wooden bar (1 : 3.93 : 9.2 partials) with soft mallet thump and resonator warmth."""
    f = float(midi_hz(midi))
    n = secs(decay + 0.1)
    y = _partials(f, n, [(1, 1, decay), (3.93, 0.35 * vel, decay * 0.18), (9.2, 0.08 * vel, decay * 0.06)], 0.002)
    r = rng(seed + int(midi))
    m = secs(0.01)
    y[:m] += lp(white(m, r), 1500) * np.hanning(m) * 0.3
    return y * vel * 0.8


def kalimba(midi, dur, vel=1.0, decay=1.3, seed=42):
    f = float(midi_hz(midi))
    n = secs(decay + 0.1)
    y = _partials(f, n, [(1, 1, decay), (5.4, 0.25, decay * 0.12), (2.0, 0.05, decay * 0.5)], 0.0015)
    y = y + 0.2 * bp(y, f * 0.9, f * 1.3)
    return y * vel * 0.7


def flute(midi, dur, vel=1.0, prev=None, breath=0.12, vib_depth=0.006, release=0.12, seed=43):
    """Flute / pan flute: soft harmonics, breath noise, attack chiff, delayed vibrato, legato slur."""
    r = rng(seed + int(midi))
    f = float(midi_hz(midi))
    n = secs(dur + release)
    t = _t(n)
    if prev is not None:
        g = np.minimum(1, t / 0.04)
        freq = np.exp(np.log(float(midi_hz(prev))) * (1 - g) + np.log(f) * g)
    else:
        freq = np.full(n, f)
    freq = freq * (1 + vib_depth * np.minimum(1, np.maximum(0, t - 0.2) / 0.3) * np.sin(TAU * 5.0 * t))
    y = osc_harmonic(freq, [1, 0.32, 0.12, 0.05, 0.02])
    nz = bp(white(n, r), f * 0.7, f * 2.5) * breath * 2.5
    chiff = hp(white(n, r), 2000) * np.exp(-t / 0.02) * 0.25 * (prev is None)
    env = _amp_env(n, 0.04 if prev is None else 0.01, 0.85, 0.4, secs(dur), release)
    return (y + nz * (0.6 + 0.4 * np.exp(-t / 0.2)) + chiff) * env * vel * 0.8


def clarinet(midi, dur, vel=1.0, prev=None, release=0.08, seed=44):
    f = float(midi_hz(midi))
    n = secs(dur + release)
    t = _t(n)
    freq = np.full(n, f) * (1 + 0.004 * np.minimum(1, np.maximum(0, t - 0.25) / 0.3) * np.sin(TAU * 4.8 * t))
    y = osc_harmonic(freq, [1, 0.04, 0.45, 0.03, 0.22, 0.02, 0.1, 0.01, 0.05])
    y = lp(y, 2600)
    env = _amp_env(n, 0.03, 0.9, 0.5, secs(dur), release)
    return y * env * vel * 0.8


def strings(midi, dur, vel=1.0, **kw):
    """String ensemble: detuned saws, slow bow attack, gentle low-pass, no filter envelope."""
    p = dict(voices=6, detune=0.09, cutoff=2600, attack=0.18, release=0.6, decay_to=0.95, env_amt=0.15, env_t=0.5, res=0.6)
    p.update(kw)
    return supersaw(midi, dur, vel, **p)


def stab_strings(midi, dur, vel=1.0, **kw):
    p = dict(voices=5, detune=0.08, cutoff=3200, attack=0.004, release=0.08, decay_to=0.6, env_amt=1.0, env_t=0.06, res=0.8)
    p.update(kw)
    return supersaw(midi, min(dur, 0.18), vel, **p)


def brass(midi, dur, vel=1.0, seed=45):
    """Synth brass: saws through a low-pass that opens with velocity, slight pitch scoop."""
    f = float(midi_hz(midi))
    n = secs(dur + 0.12)
    t = _t(n)
    freq = f * (1 - 0.02 * np.exp(-t / 0.03))
    y = osc_table(freq * 1.003, 'saw') + osc_table(freq / 1.003, 'saw', 1.7)
    fc = 600 + 3500 * vel * (1 - np.exp(-t / 0.05)) * (0.6 + 0.4 * np.exp(-t / 0.4))
    y = tv_filter(y, 'lp', fc, q=0.9, block=64)
    env = _amp_env(n, 0.02, 0.8, 0.3, secs(dur), 0.1)
    return y * env * vel * 0.6


def choir(midi, dur, vel=1.0, vowel='oo', seed=46):
    """Airy synthetic choir: two detuned formant voices with a slow swell."""
    a = vox(midi, dur, vel, vowel=vowel, bend=0.0, release=0.5)
    b = vox(midi, dur, vel, vowel='ah' if vowel == 'oo' else 'oo', bend=0.0, release=0.5)
    n = len(a)
    t = _t(n)
    sw = np.minimum(1, t / 0.35)
    l = (a * 0.7 + b * 0.3) * sw
    r = (np.roll(a, 220) * 0.3 + np.roll(b, 150) * 0.7) * sw
    return np.stack([l, r], axis=1) * 0.6


def felt_piano(midi, dur, vel=1.0, seed=47):
    """Soft felt piano: slightly inharmonic partials, muted hammer, quick high-partial decay."""
    f = float(midi_hz(midi))
    dk = 2.5 * (1.3 - 0.4 * min(1.0, f / 1000))
    n = secs(min(dur + 0.4, dk) + 0.1)
    parts = [(k * np.sqrt(1 + 0.0004 * k * k), (0.8 / k) * (vel ** (0.5 * k)), dk / (1 + 0.6 * k)) for k in range(1, 9)]
    y = _partials(f, n, parts, 0.003)
    t = _t(n)
    y *= np.where(t < dur + 0.05, 1.0, np.exp(-(t - dur - 0.05) / 0.15))
    return lp(y, 3500) * vel * 0.9


def taiko(vel=1.0, pitch=1.0, seed=48):
    r = rng(seed)
    n = secs(0.9)
    t = _t(n)
    f = 62 * pitch * (1 + 0.5 * np.exp(-t / 0.03))
    body = np.sin(phase_from_freq(f)) * np.exp(-t / 0.28)
    skin = lp(white(n, r), 900) * np.exp(-t / 0.05) * 0.6
    return np.tanh(1.8 * (body + skin)) * vel


def jingle(vel=1.0, seed=49):
    """Sleigh-bell cluster: several tiny metallic jingles in quick succession."""
    r = rng(seed)
    n = secs(0.18)
    y = np.zeros(n)
    for k in range(6):
        st = secs(r.uniform(0, 0.03))
        m = n - st
        t = _t(m)
        f = r.uniform(5000, 9000)
        y[st:] += (np.sin(TAU * f * t) + 0.6 * np.sin(TAU * f * 1.47 * t)) * np.exp(-t / r.uniform(0.02, 0.05)) * r.uniform(0.3, 1)
    return hp(y, 3000) * vel * 0.5


def snap(vel=1.0, seed=50):
    r = rng(seed)
    n = secs(0.12)
    t = _t(n)
    return bp(white(n, r), 1800, 5000) * np.exp(-t / 0.012) * vel * 1.5


def djembe(vel=1.0, pitch=1.0, seed=51):
    r = rng(seed)
    n = secs(0.4)
    t = _t(n)
    f = 180 * pitch * (1 + 0.4 * np.exp(-t / 0.01))
    x = np.sin(phase_from_freq(f)) * np.exp(-t / 0.1) + bp(white(n, r), 700, 5000) * np.exp(-t / 0.006) * 0.7
    return np.tanh(1.3 * x) * vel


DRUMS.update({'taiko': taiko, 'jingle': jingle, 'snap': snap, 'djembe': djembe})
INSTRUMENTS.update({'celesta': celesta, 'marimba': marimba, 'kalimba': kalimba, 'flute': flute, 'clarinet': clarinet,
                    'strings': strings, 'stab_strings': stab_strings, 'brass': brass, 'choir': choir,
                    'felt_piano': felt_piano})
GLIDE.update({'flute', 'clarinet'})
