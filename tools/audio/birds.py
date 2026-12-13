"""Physically-inspired bird vocalisation synthesis for BIRD GAME.

Model: the syrinx is treated as one or two independent sound sources ("two-voice" effect), each a harmonic
oscillator whose fundamental and amplitude follow smooth contours (frequency/amplitude-modulated chirps), with
optional roughness (sub-harmonic AM, jitter), breath noise, and a vocal-tract/beak formant filter. Short reverb tails
place the call in a forest. Every function takes a seed so variations are reproducible.
"""
import numpy as np

from dsp import (SR, TAU, curve, curve_exp, env_ar, fade_edges, formant, hp, lp, bp, make_ir, convolve_reverb,
                 mix_into, mono, osc_harmonic, pad, resonator, rng, secs, smooth_noise, tv_filter, white)

_FOREST_IR = None


def forest_ir():
    global _FOREST_IR
    if _FOREST_IR is None:
        _FOREST_IR = make_ir(dur=1.4, decay=0.9, seed=11, damp_hz=5000, predelay=0.02, bright_decay=0.5)
    return _FOREST_IR


def tail(x, wet=0.12):
    """Adds a short forest reverb tail (mono in -> mono out)."""
    y = convolve_reverb(x, forest_ir(), wet=wet, dry=1.0)
    return mono(y)


def syllable(dur, f_pts, a_pts=None, harm=(1.0, 0.2, 0.06), vib=(0.0, 0.0), am=(0.0, 0.0), jitter=0.0,
             noise=0.0, noise_bw=0.5, sub=0.0, formants=None, seed=0):
    """One continuous vocal gesture.
    f_pts: [(t_norm 0..1, Hz)], a_pts: [(t_norm, amp)] (default smooth bell). vib = (rate Hz, depth ratio),
    am = (rate Hz, depth 0..1) tremolo/rasp, jitter = random pitch wobble ratio, noise = breath noise level,
    sub = period-doubling roughness (AM at f0/2), formants = [(Hz, Q, gain)]."""
    r = rng(seed)
    n = max(8, secs(dur))
    f = curve_exp([(t * dur, v) for t, v in f_pts], n)
    tt = np.arange(n) / SR
    if vib[1] > 0:
        f = f * (1 + vib[1] * np.sin(TAU * vib[0] * tt + r.uniform(0, TAU)))
    if jitter > 0:
        f = f * (1 + jitter * smooth_noise(n, 120, r, -1, 1))
    if a_pts is None:
        a = np.sin(np.pi * np.clip(tt / dur, 0, 1)) ** 1.5
    else:
        a = curve([(t * dur, v) for t, v in a_pts], n)
    ph_amps = list(harm)
    y = osc_harmonic(f, ph_amps, r.uniform(0, TAU))
    if sub > 0:
        ph = np.cumsum(f) / SR * TAU
        y *= 1 - sub * (0.5 + 0.5 * np.sin(ph * 0.5))
    if am[1] > 0:
        y *= 1 - am[1] * (0.5 + 0.5 * np.sin(TAU * am[0] * tt + r.uniform(0, TAU)))
    if noise > 0:
        nz = white(n, r)
        nz = tv_filter(nz, 'bp', f * 1.2, q=1.0 / max(0.05, noise_bw), block=128)
        y = y + noise * nz * 2.0
    if formants:
        y = formant(y, formants)
    return fade_edges(y * a, 0.001, 0.004)


def place(parts, total=None):
    """parts: [(start_s, signal)] -> summed mono."""
    end = max(s + len(x) / SR for s, x in parts)
    n = secs(total if total else end + 0.02)
    out = np.zeros(n)
    for s, x in parts:
        mix_into(out, x, secs(s))
    return out


def finish(x, wet=0.12, hp_hz=None, lp_hz=None, tail_s=0.5):
    x = pad(x, len(x) + secs(tail_s))
    if hp_hz:
        x = hp(x, hp_hz)
    if lp_hz:
        x = lp(x, lp_hz)
    x = tail(x, wet)
    x = x[:len(x) - 0] if True else x
    # trim the convolution tail to where it is inaudible
    e = np.abs(x)
    thr = e.max() * 10 ** (-60 / 20)
    idx = np.nonzero(e > thr)[0]
    end = min(len(x), (idx[-1] + secs(0.02)) if len(idx) else len(x))
    return fade_edges(x[:end], 0.001, 0.05)


# ============================================================================ species

def robin(seed):
    """Melodic, whistled warble: phrases of 2-4 rich carolling syllables (cheerily, cheer-up...)."""
    r = rng(seed)
    parts, t = [], 0.0
    nsyl = r.integers(4, 7)
    base = r.uniform(2300, 2700)
    for i in range(nsyl):
        d = r.uniform(0.12, 0.22)
        shape = r.integers(0, 4)
        lo, hi = base * r.uniform(0.8, 0.95), base * r.uniform(1.15, 1.45)
        if shape == 0:
            fp = [(0, lo), (0.35, hi), (1, lo * 0.95)]
        elif shape == 1:
            fp = [(0, hi), (0.5, lo), (0.8, hi * 0.95), (1, hi * 0.9)]
        elif shape == 2:
            fp = [(0, lo * 1.1), (0.25, hi), (0.6, hi * 1.03), (1, lo)]
        else:
            fp = [(0, hi * 1.05), (1, lo * 0.85)]
        s = syllable(d, fp, harm=(1.0, 0.12, 0.03), vib=(r.uniform(30, 60), r.uniform(0.004, 0.015)), jitter=0.004,
                     noise=0.02, seed=seed * 31 + i)
        # second syrinx voice adds a soft, non-harmonic companion tone on some syllables
        if r.random() < 0.45:
            fp2 = [(tn, v * r.uniform(1.18, 1.32)) for tn, v in fp]
            s += 0.35 * syllable(d, fp2, harm=(1.0, 0.05), seed=seed * 97 + i)
        parts.append((t, s * r.uniform(0.75, 1.0)))
        t += d + (r.uniform(0.04, 0.08) if r.random() < 0.6 else r.uniform(0.15, 0.25))
    return finish(place(parts), wet=0.14, hp_hz=900)


def blue_jay(seed):
    """Harsh, buzzy descending 'jay! jay!' screams."""
    r = rng(seed)
    parts, t = [], 0.0
    for i in range(r.integers(2, 4)):
        d = r.uniform(0.28, 0.38)
        f0 = r.uniform(2400, 2900)
        fp = [(0, f0 * 0.9), (0.15, f0), (0.7, f0 * 0.72), (1, f0 * 0.62)]
        s = syllable(d, fp, a_pts=[(0, 0), (0.08, 1), (0.6, 0.85), (1, 0)],
                     harm=(1, .75, .55, .42, .3, .22, .15, .1), am=(r.uniform(280, 360), 0.65), jitter=0.01,
                     noise=0.25, noise_bw=0.8, formants=[(2800, 2.5, 1.0), (4600, 3, 0.6), (1500, 2, 0.4)],
                     seed=seed * 13 + i)
        parts.append((t, s))
        t += d + r.uniform(0.1, 0.18)
    return finish(place(parts), wet=0.12, hp_hz=700)


def owl(seed):
    """Low, soft hoots (great-horned style rhythm: hoo, h'hoo-hoo, hoo, hoo)."""
    r = rng(seed)
    f0 = r.uniform(300, 360)
    pattern = [(0.0, 0.32), (0.55, 0.13), (0.72, 0.26), (1.35, 0.42), (2.05, 0.42)]
    if seed % 2:
        pattern = [(0.0, 0.4), (0.6, 0.15), (0.8, 0.3), (1.5, 0.5)]
    parts = []
    for i, (st, d) in enumerate(pattern):
        fp = [(0, f0 * 0.93), (0.3, f0 * 1.04), (1, f0 * 0.9)]
        s = syllable(d, fp, a_pts=[(0, 0), (0.25, 1), (0.7, 0.8), (1, 0)], harm=(1, 0.28, 0.08, 0.02),
                     jitter=0.004, noise=0.06, noise_bw=0.6, seed=seed * 7 + i)
        parts.append((st, s * (0.7 if d < 0.2 else 1.0)))
    return finish(place(parts), wet=0.22, hp_hz=120, lp_hz=2500, tail_s=0.9)


def wild_goose(seed):
    """Nasal honks ('ha-ronk') with rich harmonics through nasal formants."""
    r = rng(seed)
    parts, t = [], 0.0
    k = np.arange(1, 25)
    harm = list(1.0 / k ** 0.75)
    for i in range(r.integers(2, 4)):
        d = r.uniform(0.2, 0.3)
        f0 = r.uniform(290, 340)
        fp = [(0, f0 * 0.85), (0.25, f0 * 1.35), (0.6, f0 * 1.28), (1, f0 * 0.95)]
        s = syllable(d, fp, a_pts=[(0, 0), (0.1, 0.8), (0.3, 1), (0.85, 0.7), (1, 0)], harm=harm, jitter=0.012,
                     sub=0.35, noise=0.08, formants=[(1050, 3.5, 1.0), (2400, 5, 0.8), (3500, 6, 0.35), (600, 2, 0.4)],
                     seed=seed * 17 + i)
        parts.append((t, s))
        t += d + r.uniform(0.12, 0.3)
    return finish(place(parts), wet=0.15, hp_hz=200)


def magpie(seed):
    """Rattling 'chak-chak-chak' chatter: fast noisy syllables."""
    r = rng(seed)
    parts, t = [], 0.0
    n = r.integers(8, 14)
    rate = r.uniform(10, 13)
    for i in range(n):
        d = r.uniform(0.045, 0.065)
        f0 = r.uniform(1300, 1600)
        s = syllable(d, [(0, f0 * 1.15), (1, f0 * 0.85)], a_pts=[(0, 0), (0.1, 1), (0.5, 0.6), (1, 0)],
                     harm=(1, .8, .6, .5, .4, .3, .2), am=(r.uniform(180, 260), 0.5), noise=0.6, noise_bw=1.2,
                     formants=[(2600, 2, 1.0), (4200, 3, 0.7), (1400, 2, 0.4)], seed=seed * 19 + i)
        parts.append((t, s * (1.0 - 0.3 * i / n)))
        t += 1.0 / rate * r.uniform(0.9, 1.1)
    return finish(place(parts), wet=0.12, hp_hz=600)


def woodpecker_call(seed):
    """Sharp 'pik!' notes or a rapid laughing 'kek-kek-kek'."""
    r = rng(seed)
    parts, t = [], 0.0
    if seed % 2 == 0:
        for i in range(r.integers(1, 3)):
            s = syllable(0.035, [(0, 2700), (1, 1900)], a_pts=[(0, 0), (0.1, 1), (1, 0)], harm=(1, .5, .3, .15),
                         noise=0.1, formants=[(2500, 2, 1.0), (4000, 3, .5)], seed=seed + i)
            parts.append((t, s))
            t += r.uniform(0.35, 0.6)
    else:
        n = r.integers(7, 12)
        for i in range(n):
            f0 = 1350 * (1 - 0.08 * i / n)
            s = syllable(0.06, [(0, f0 * 1.1), (0.4, f0), (1, f0 * 0.9)], harm=(1, .6, .4, .2, .1), noise=0.08,
                         formants=[(1500, 2, 1), (3000, 3, .6)], seed=seed * 3 + i)
            parts.append((t, s))
            t += 0.105 * r.uniform(0.95, 1.05)
    return finish(place(parts), wet=0.15, hp_hz=500)


def woodpecker_drum(seed):
    """Rapid beak impulses on a resonant dead branch (bandpass-resonator bank excited by clicks)."""
    r = rng(seed)
    n_hits = r.integers(16, 24)
    rate = r.uniform(16, 21)
    modes = [(r.uniform(420, 520), 40, 1.0), (r.uniform(780, 900), 45, 0.7), (r.uniform(1250, 1450), 50, 0.5),
             (r.uniform(2000, 2300), 55, 0.3), (r.uniform(3100, 3500), 60, 0.15)]
    total = n_hits / rate + 0.6
    exc = np.zeros(secs(total))
    t = 0.0
    for i in range(n_hits):
        amp = (0.6 + 0.4 * np.sin(np.pi * min(1, i / (n_hits * 0.35)))) * (1 - 0.5 * (i / n_hits) ** 2) * r.uniform(0.85, 1.0)
        k = secs(t)
        click = white(secs(0.0025), r) * np.hanning(secs(0.0025))
        mix_into(exc, click * amp, k)
        t += (1.0 / rate) * (1 - 0.12 * i / n_hits)
    body = formant(exc, modes) * 14
    thump = lp(exc, 250) * 4
    x = body + thump + hp(exc, 3000) * 0.05
    return finish(x, wet=0.2, hp_hz=120, tail_s=0.4)


def raven(seed):
    """Deep, rough croaks ('gronk', 'kraa'): pulse-like source with jitter + period doubling + formants."""
    r = rng(seed)
    parts, t = [], 0.0
    k = np.arange(1, 40)
    harm = list(1.0 / k ** 0.6)
    deep = seed % 2 == 0
    for i in range(r.integers(1, 4)):
        d = r.uniform(0.3, 0.45)
        f0 = r.uniform(210, 260) if deep else r.uniform(330, 420)
        fp = [(0, f0 * 0.9), (0.3, f0 * 1.1), (1, f0 * 0.85)]
        s = syllable(d, fp, a_pts=[(0, 0), (0.12, 1), (0.7, 0.8), (1, 0)], harm=harm, jitter=0.04, sub=0.6,
                     am=(f0 * 0.25, 0.3), noise=0.15,
                     formants=[(750, 3, 1.0), (1350, 4, 0.8), (2500, 5, 0.4)] if deep else
                     [(950, 3, 1.0), (1700, 4, 0.8), (2900, 5, 0.45)], seed=seed * 23 + i)
        parts.append((t, s))
        t += d + r.uniform(0.18, 0.35)
    return finish(place(parts), wet=0.18, hp_hz=150)


def parrot(seed):
    """Loud harsh squawks with heavy FM roughness."""
    r = rng(seed)
    parts, t = [], 0.0
    for i in range(r.integers(1, 3)):
        d = r.uniform(0.3, 0.5)
        f0 = r.uniform(750, 950)
        fp = [(0, f0 * 0.8), (0.25, f0 * 1.25), (0.7, f0 * 1.1), (1, f0 * 0.75)]
        s = syllable(d, fp, a_pts=[(0, 0), (0.06, 1), (0.8, 0.9), (1, 0)], harm=(1, .9, .8, .7, .6, .5, .4, .3, .2),
                     vib=(r.uniform(70, 110), 0.12), am=(r.uniform(140, 200), 0.5), jitter=0.03, noise=0.4,
                     noise_bw=1.0, formants=[(1600, 2, 1.0), (3100, 2.5, 0.8), (4500, 3, 0.4)], seed=seed * 29 + i)
        parts.append((t, s))
        t += d + r.uniform(0.12, 0.25)
    return finish(place(parts), wet=0.1, hp_hz=400)


def eagle(seed):
    """High, thin raptor scream with rasp (variation A) or piping whistles 'kleek-kik-ik-ik' (variation B)."""
    r = rng(seed)
    if seed % 2 == 0:
        d = r.uniform(1.1, 1.5)
        f0 = r.uniform(2600, 3000)
        fp = [(0, f0 * 0.85), (0.12, f0 * 1.12), (0.35, f0 * 1.05), (1, f0 * 0.68)]
        s = syllable(d, fp, a_pts=[(0, 0), (0.06, 1), (0.5, 0.85), (0.85, 0.5), (1, 0)], harm=(1, .3, .15, .05),
                     vib=(r.uniform(25, 35), 0.01), am=(r.uniform(55, 75), 0.45), jitter=0.01, noise=0.2,
                     noise_bw=0.4, seed=seed)
        x = place([(0, s)])
    else:
        parts, t = [], 0.0
        parts.append((t, syllable(0.22, [(0, 3000), (0.4, 3600), (1, 3200)], harm=(1, .15), vib=(30, 0.01),
                                  noise=0.05, seed=seed)))
        t += 0.3
        for i in range(r.integers(4, 7)):
            parts.append((t, 0.8 * syllable(0.07, [(0, 3500), (0.5, 3800), (1, 3300)], harm=(1, .15), noise=0.05,
                                            seed=seed * 5 + i)))
            t += 0.095
        x = place(parts)
    return finish(x, wet=0.18, hp_hz=800, tail_s=0.7)


def pigeon(seed):
    """Soft, rolling 'oo-ROO-oo' coos with a throaty resonance."""
    r = rng(seed)
    parts, t = [], 0.0
    f0 = r.uniform(430, 500)
    for i in range(r.integers(2, 4)):
        d = r.uniform(0.25, 0.5) if i != 1 else r.uniform(0.5, 0.7)
        fp = [(0, f0 * 0.92), (0.4, f0 * 1.12), (1, f0 * 0.9)]
        s = syllable(d, fp, a_pts=[(0, 0), (0.2, 1), (0.8, 0.8), (1, 0)], harm=(1, .35, .1), am=(r.uniform(18, 26), 0.35),
                     jitter=0.006, noise=0.05, formants=[(520, 3, 1.0), (1100, 4, 0.3)], seed=seed * 3 + i)
        parts.append((t, s))
        t += d + r.uniform(0.05, 0.15)
    return finish(place(parts), wet=0.12, hp_hz=180, lp_hz=2200)


def hummingbird(seed):
    """High, short 'tsip' chips (5-7 kHz)."""
    r = rng(seed)
    parts, t = [], 0.0
    for i in range(r.integers(3, 8)):
        f0 = r.uniform(5200, 7000)
        d = r.uniform(0.015, 0.03)
        s = syllable(d, [(0, f0 * 1.15), (1, f0 * 0.8)], a_pts=[(0, 0), (0.2, 1), (1, 0)], harm=(1, .1), noise=0.05,
                     seed=seed * 11 + i)
        parts.append((t, s * r.uniform(0.6, 1)))
        t += r.uniform(0.06, 0.16)
    return finish(place(parts), wet=0.1, hp_hz=2500)


def ostrich(seed):
    """Low closed-mouth booming: 'boom-boom hoooo'."""
    r = rng(seed)
    f0 = r.uniform(48, 60)
    parts = []
    k = np.arange(1, 16)
    harm = list(1.0 / k ** 1.1)
    for i, (st, d) in enumerate([(0.0, 0.35), (0.55, 0.35), (1.15, 1.5)]):
        fp = [(0, f0 * 0.95), (0.3, f0 * 1.05), (1, f0 * 0.92)]
        s = syllable(d, fp, a_pts=[(0, 0), (0.15, 1), (0.8, 0.8), (1, 0)], harm=harm, jitter=0.01, noise=0.04,
                     formants=[(140, 2, 1.0), (300, 3, 0.6), (90, 1.5, 0.8)], seed=seed * 2 + i)
        parts.append((st, s * (0.8 if i < 2 else 1.0)))
    return finish(place(parts), wet=0.1, hp_hz=30, lp_hz=900, tail_s=0.6)


def alarm(seed):
    """Generic alarm: rapid sharp 'chip!' notes (A) or a thin high 'seeet' (B)."""
    r = rng(seed)
    if seed % 3 == 2:
        s = syllable(0.5, [(0, 7400), (0.5, 7700), (1, 7200)], a_pts=[(0, 0), (0.15, 1), (0.85, 1), (1, 0)],
                     harm=(1, .05), vib=(40, 0.004), seed=seed)
        return finish(place([(0, s)]), wet=0.1, hp_hz=3000)
    parts, t = [], 0.0
    for i in range(r.integers(3, 6)):
        f0 = r.uniform(3800, 4500)
        s = syllable(0.045, [(0, f0 * 1.2), (0.3, f0), (1, f0 * 0.7)], a_pts=[(0, 0), (0.1, 1), (1, 0)],
                     harm=(1, .35, .1), noise=0.05, seed=seed * 7 + i)
        parts.append((t, s))
        t += r.uniform(0.09, 0.13)
    return finish(place(parts), wet=0.1, hp_hz=1500)


# ============================================================================ wings (shared with sfx)

def flap(seed, size=1.0, strength=1.0):
    """One wing beat: filtered-noise air push + feather flutter (AM grains) + low 'whump'."""
    r = rng(seed)
    d = 0.16 * size ** 0.6 * r.uniform(0.9, 1.1)
    n = secs(d + 0.08)
    tt = np.arange(n) / SR
    env = np.clip(tt / (0.025 * size ** 0.5), 0, 1) ** 1.5 * np.exp(-np.maximum(0, tt - 0.03 * size) / (0.05 * size ** 0.7))
    nz = white(n, r)
    lo, hi = 350 / size ** 0.5, 3200 / size ** 0.3
    air = bp(nz, lo, hi, 2)
    flutter_f = r.uniform(55, 90) / size ** 0.4
    fl = 1 + 0.6 * np.sin(TAU * flutter_f * tt + r.uniform(0, TAU)) * smooth_noise(n, 30, r, 0.4, 1.0)
    grains = hp(nz, 2500) * (r.random(n) < 0.02) * 2
    whump = lp(white(n, r), 180 / size ** 0.5) * 2.5
    x = (air * fl + grains * 0.25) * env + whump * env ** 2
    return fade_edges(x * strength, 0.001, 0.02)


def hum_buzz(seed, dur=0.9, beat=52.0):
    """Hummingbird wing hum: very fast wingbeat (~50 Hz) -> buzzing tone + modulated air noise."""
    r = rng(seed)
    n = secs(dur)
    tt = np.arange(n) / SR
    f = beat * (1 + 0.03 * smooth_noise(n, 4, r, -1, 1))
    tone = osc_harmonic(f, [1, .7, .5, .3, .2, .12, .08])
    ph = np.cumsum(f) / SR * TAU
    am = (0.5 + 0.5 * np.sin(ph)) ** 3
    air = bp(white(n, r), 200, 2500) * am
    env = np.clip(tt / 0.08, 0, 1) * np.clip((dur - tt) / 0.2, 0, 1)
    x = (tone * 0.5 + air * 0.8) * env
    return fade_edges(hp(x, 60), 0.005, 0.05)


def flock_takeoff(seed):
    r = rng(seed)
    out = np.zeros(secs(2.4))
    for b in range(r.integers(8, 13)):
        t = r.uniform(0, 0.5)
        size = r.uniform(0.7, 1.1)
        beat = r.uniform(0.07, 0.1)
        for k in range(r.integers(5, 9)):
            mix_into(out, flap(seed * 100 + b * 10 + k, size, r.uniform(0.4, 0.8) * (1 - 0.06 * k)), secs(t))
            t += beat * (1 + 0.08 * k)
    for i in range(3):
        mix_into(out, alarm(seed * 7 + i * 3) * 0.25, secs(r.uniform(0.1, 1.0)))
    return finish(out, wet=0.15, hp_hz=80, tail_s=0.3)


SPECIES = {
    'parrot': parrot, 'hummingbird': hummingbird, 'eagle': eagle, 'raven': raven, 'ostrich': ostrich,
    'pigeon': pigeon, 'blue_jay': blue_jay, 'woodpecker': woodpecker_call, 'woodpecker_drum': woodpecker_drum,
    'owl': owl, 'robin': robin, 'wild_goose': wild_goose, 'magpie': magpie, 'alarm': alarm,
}


# ============================================================================ Phase 2 species

def falcon(seed):
    """Peregrine: harsh, rapid 'kak-kak-kak-kak' cackle."""
    r = rng(seed)
    parts, t = [], 0.0
    n = r.integers(6, 11)
    for i in range(n):
        f0 = r.uniform(1900, 2300)
        s = syllable(0.075, [(0, f0 * 0.85), (0.3, f0 * 1.05), (1, f0 * 0.8)], a_pts=[(0, 0), (0.12, 1), (0.6, 0.7), (1, 0)],
                     harm=(1, .7, .5, .35, .2, .1), am=(r.uniform(150, 220), 0.5), noise=0.3, jitter=0.02,
                     formants=[(2200, 2, 1.0), (3800, 3, 0.6)], seed=seed * 3 + i)
        parts.append((t, s * (0.8 + 0.2 * np.sin(np.pi * i / n))))
        t += r.uniform(0.11, 0.13)
    return finish(place(parts), wet=0.15, hp_hz=600)


def snowy_owl(seed):
    """Snowy owl: deep, gruff 'hoo' (slower and lower than the forest owl) or a harsh barking 'krek-krek'."""
    r = rng(seed)
    parts = []
    if seed % 2 == 0:
        f0 = r.uniform(210, 250)
        for i, st in enumerate([0.0, 0.75, 1.5]):
            d = r.uniform(0.45, 0.6)
            s = syllable(d, [(0, f0 * 0.92), (0.35, f0 * 1.05), (1, f0 * 0.88)], a_pts=[(0, 0), (0.3, 1), (0.75, 0.8), (1, 0)],
                         harm=(1, .35, .12, .04), jitter=0.006, sub=0.15, noise=0.08, noise_bw=0.6, seed=seed * 5 + i)
            parts.append((st, s))
        return finish(place(parts), wet=0.25, hp_hz=90, lp_hz=2000, tail_s=1.0)
    t = 0.0
    for i in range(r.integers(3, 6)):
        f0 = r.uniform(800, 950)
        s = syllable(0.12, [(0, f0), (0.4, f0 * 1.1), (1, f0 * 0.8)], harm=(1, .8, .6, .4, .3, .2), am=(130, 0.55),
                     noise=0.35, formants=[(1300, 2, 1.0), (2600, 3, 0.5)], seed=seed * 7 + i)
        parts.append((t, s))
        t += r.uniform(0.2, 0.28)
    return finish(place(parts), wet=0.2, hp_hz=300)


def penguin(seed):
    """Braying penguin call: alternating in/out breaths 'haw-hee-haw' with rich nasal harmonics."""
    r = rng(seed)
    parts, t = [], 0.0
    k = np.arange(1, 30)
    harm = list(1.0 / k ** 0.7)
    n = r.integers(3, 6)
    for i in range(n):
        inhale = i % 2 == 1
        d = r.uniform(0.18, 0.26) if inhale else r.uniform(0.3, 0.45)
        f0 = r.uniform(380, 450) * (1.35 if inhale else 1.0)
        s = syllable(d, [(0, f0 * 0.9), (0.4, f0 * 1.08), (1, f0 * 0.85)], a_pts=[(0, 0), (0.1, 1), (0.8, 0.8), (1, 0)],
                     harm=harm, jitter=0.02, sub=0.3, noise=0.12,
                     formants=[(900, 3, 1.0), (1700, 4, 0.6), (2700, 5, 0.3)], seed=seed * 11 + i)
        parts.append((t, s * (0.75 if inhale else 1.0)))
        t += d + r.uniform(0.02, 0.06)
    return finish(place(parts), wet=0.12, hp_hz=200)


def toucan(seed):
    """Toucan: low, frog-like croaking 'rrek-rrek' grunts (pulsed, resonant bill)."""
    r = rng(seed)
    parts, t = [], 0.0
    for i in range(r.integers(3, 6)):
        d = r.uniform(0.12, 0.18)
        f0 = r.uniform(380, 480)
        s = syllable(d, [(0, f0 * 1.1), (1, f0 * 0.85)], a_pts=[(0, 0), (0.15, 1), (0.7, 0.8), (1, 0)],
                     harm=(1, .8, .6, .5, .35, .25, .15), am=(r.uniform(45, 60), 0.85), jitter=0.02, noise=0.1,
                     formants=[(700, 3, 1.0), (1400, 4, 0.6), (2300, 5, 0.25)], seed=seed * 13 + i)
        parts.append((t, s))
        t += d + r.uniform(0.08, 0.16)
    return finish(place(parts), wet=0.15, hp_hz=150)


def hawk(seed):
    """Red-tailed hawk style hoarse descending 'kee-eeer' scream."""
    r = rng(seed)
    d = r.uniform(1.4, 1.9)
    f0 = r.uniform(2300, 2700)
    s = syllable(d, [(0, f0 * 0.8), (0.08, f0 * 1.15), (0.3, f0 * 1.05), (1, f0 * 0.55)],
                 a_pts=[(0, 0), (0.05, 1), (0.4, 0.9), (0.85, 0.45), (1, 0)], harm=(1, .4, .2, .08),
                 vib=(r.uniform(20, 30), 0.012), am=(r.uniform(60, 80), 0.55), jitter=0.015, noise=0.45, noise_bw=0.5, seed=seed)
    return finish(place([(0, s)]), wet=0.22, hp_hz=700, tail_s=0.9)


def hawk_screech(seed):
    """Aggressive attack screech: shorter, louder, harsher, two overlapping screams."""
    r = rng(seed)
    parts = []
    for i in range(2):
        d = r.uniform(0.6, 0.9)
        f0 = r.uniform(2700, 3200)
        s = syllable(d, [(0, f0 * 0.9), (0.1, f0 * 1.15), (1, f0 * 0.6)], a_pts=[(0, 0), (0.04, 1), (0.7, 0.8), (1, 0)],
                     harm=(1, .6, .4, .25, .12), am=(r.uniform(90, 120), 0.6), jitter=0.03, noise=0.6, noise_bw=0.6,
                     formants=[(2800, 2, 1.0), (4500, 2.5, 0.6)], seed=seed * 3 + i)
        parts.append((i * r.uniform(0.35, 0.5), s * (1.0 if i == 0 else 0.8)))
    return finish(place(parts), wet=0.18, hp_hz=800, tail_s=0.7)


def crow(seed):
    """Carrion crow: harsh nasal 'caaw caaw caaw'."""
    r = rng(seed)
    parts, t = [], 0.0
    k = np.arange(1, 30)
    harm = list(1.0 / k ** 0.65)
    for i in range(r.integers(2, 5)):
        d = r.uniform(0.28, 0.4)
        f0 = r.uniform(520, 650)
        s = syllable(d, [(0, f0 * 0.9), (0.25, f0 * 1.08), (1, f0 * 0.8)], a_pts=[(0, 0), (0.1, 1), (0.7, 0.85), (1, 0)],
                     harm=harm, jitter=0.03, sub=0.45, am=(f0 * 0.25, 0.25), noise=0.2,
                     formants=[(1200, 3, 1.0), (1900, 4, 0.8), (3000, 5, 0.35)], seed=seed * 17 + i)
        parts.append((t, s))
        t += d + r.uniform(0.2, 0.35)
    return finish(place(parts), wet=0.18, hp_hz=250)


def snow_bunting(seed):
    """Snow bunting: sweet rippling twitter / short musical warble (3-5 kHz)."""
    r = rng(seed)
    parts, t = [], 0.0
    for i in range(r.integers(6, 12)):
        d = r.uniform(0.05, 0.11)
        f0 = r.uniform(3000, 4800)
        shape = r.integers(0, 3)
        fp = [(0, f0), (1, f0 * r.uniform(1.15, 1.4))] if shape == 0 else \
             [(0, f0 * 1.2), (1, f0 * 0.85)] if shape == 1 else [(0, f0), (0.5, f0 * 1.3), (1, f0)]
        s = syllable(d, fp, harm=(1, .1), vib=(r.uniform(40, 80), 0.01), noise=0.03, seed=seed * 19 + i)
        parts.append((t, s * r.uniform(0.6, 1.0)))
        t += d + r.uniform(0.02, 0.07)
    return finish(place(parts), wet=0.12, hp_hz=1800)


def angry(seed):
    """Generic aggressive scolding: buzzy rattle + harsh squawk (used for hostile NPCs about to attack)."""
    r = rng(seed)
    parts, t = [], 0.0
    for i in range(r.integers(4, 8)):
        f0 = r.uniform(1700, 2200)
        s = syllable(0.06, [(0, f0 * 1.1), (1, f0 * 0.85)], harm=(1, .8, .6, .5, .3), am=(r.uniform(200, 280), 0.6),
                     noise=0.5, noise_bw=1.0, formants=[(2400, 2, 1.0), (4000, 3, 0.5)], seed=seed * 23 + i)
        parts.append((t, s * 0.8))
        t += 0.075
    f0 = r.uniform(1300, 1600)
    sq = syllable(0.35, [(0, f0 * 0.8), (0.2, f0 * 1.3), (1, f0 * 0.75)], a_pts=[(0, 0), (0.05, 1), (0.8, 0.9), (1, 0)],
                  harm=(1, .9, .8, .6, .5, .4, .3, .2), am=(170, 0.5), jitter=0.04, noise=0.4,
                  formants=[(1800, 2, 1.0), (3300, 2.5, 0.7)], seed=seed * 29)
    parts.append((t + 0.05, sq))
    return finish(place(parts), wet=0.12, hp_hz=500)


SPECIES.update({'falcon': falcon, 'snowy_owl': snowy_owl, 'penguin': penguin, 'toucan': toucan, 'hawk': hawk,
                'hawk_screech': hawk_screech, 'crow': crow, 'snow_bunting': snow_bunting, 'angry': angry})
