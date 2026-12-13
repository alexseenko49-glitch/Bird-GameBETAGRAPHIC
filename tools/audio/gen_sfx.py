#!/usr/bin/env python3
"""Generates every sound effect, bird call and UI sound of BIRD GAME into assets/audio/{sfx,birds,ui}.

Usage: python3 tools/audio/gen_sfx.py [--only PREFIX]
All sounds are 100 % original procedural synthesis (fixed seeds => reproducible).
"""
import argparse
import glob
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import birds  # noqa: E402
from dsp import (SR, TAU, bp, convolve_reverb, curve, curve_exp, db, env_ar, env_exp, fade_edges, feedback_delay,  # noqa: E402
                 formant, hp, lp, make_ir, mix_into, mono, normalize_peak, osc_harmonic, osc_table, pad, phase_from_freq,
                 rng, secs, smooth_noise, soft_clip, stereo, tv_filter, white, pink, write_ogg)

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', 'assets', 'audio'))
_ROOM = None


def room():
    global _ROOM
    if _ROOM is None:
        _ROOM = make_ir(dur=1.2, decay=0.7, seed=5, damp_hz=7000, predelay=0.008)
    return _ROOM


def verb(x, wet=0.15, ir=None):
    return mono(convolve_reverb(x, ir if ir is not None else room(), wet=wet))


def sumpad(*xs):
    """Sum arrays of different lengths (zero-padded)."""
    n = max(len(x) for x in xs)
    out = np.zeros(n)
    for x in xs:
        out[:len(x)] += x
    return out


def trim_silence(x, thr_db=-62):
    e = np.abs(x) if x.ndim == 1 else np.abs(x).max(axis=1)
    idx = np.nonzero(e > e.max() * db(thr_db))[0]
    if len(idx) == 0:
        return x
    return x[:min(len(x), idx[-1] + secs(0.01))]


# ============================================================================ UI

def tone(freq, dur, harm=(1, .3, .1), decay=None, attack=0.002, fm=None):
    n = secs(dur)
    f = np.full(n, float(freq))
    if fm:
        ratio, index, idecay = fm
        tt = np.arange(n) / SR
        f = f + freq * ratio * index * np.exp(-tt / idecay) * np.cos(TAU * freq * ratio * tt)
    y = osc_harmonic(f, harm)
    tt = np.arange(n) / SR
    e = np.clip(tt / attack, 0, 1) * (np.exp(-6.9 * tt / decay) if decay else 1)
    return y * e


def glass(freq, dur=0.5, decay=0.35, seed=0):
    """Glassy partials (slightly inharmonic) with soft attack."""
    r = rng(seed)
    n = secs(dur)
    tt = np.arange(n) / SR
    y = np.zeros(n)
    for k, (ratio, amp, dk) in enumerate([(1, 1, 1), (2.76, 0.35, 0.5), (5.40, 0.15, 0.3), (8.93, 0.06, 0.2)]):
        y += amp * np.sin(TAU * freq * ratio * r.uniform(0.998, 1.002) * tt) * np.exp(-6.9 * tt / (decay * dk))
    return y * np.clip(tt / 0.003, 0, 1)


def ui_hover(seed):
    x = sumpad(glass(2350, 0.25, 0.12, seed) * 0.6, glass(3520, 0.2, 0.08, seed + 1) * 0.25)
    return verb(x, 0.12)


def ui_click(seed):
    r = rng(seed)
    n = secs(0.25)
    tt = np.arange(n) / SR
    thump = np.sin(TAU * (180 * np.exp(-tt / 0.02) + 90) * tt) * np.exp(-tt / 0.03)
    tick = hp(white(n, r), 3000) * np.exp(-tt / 0.0025)
    body = sumpad(tone(1320, 0.25, (1, .25), decay=0.09) * 0.5, tone(1980, 0.2, (1,), decay=0.06) * 0.2)
    return verb(sumpad(thump * 0.7 + tick * 0.4, body), 0.1)


def ui_back(seed):
    a = glass(1760, 0.3, 0.14, seed)
    b = glass(1318.5, 0.4, 0.2, seed + 1)
    x = np.zeros(secs(0.5))
    mix_into(x, a * 0.6, 0)
    mix_into(x, b * 0.6, secs(0.07))
    return verb(x, 0.15)


def ui_purchase(seed):
    r = rng(seed)
    x = np.zeros(secs(1.3))
    # coin clinks: inharmonic metallic partials, quick
    for i in range(5):
        f = r.uniform(3000, 4200)
        n = secs(0.3)
        tt = np.arange(n) / SR
        c = sum(a * np.sin(TAU * f * k * tt) * np.exp(-tt / d) for k, a, d in [(1, 1, .08), (1.48, .6, .05), (2.33, .4, .03), (3.1, .2, .02)])
        mix_into(x, c * r.uniform(0.25, 0.4), secs(i * 0.055 + r.uniform(0, 0.01)))
    # gem sparkle arpeggio (E major-ish, rising)
    for i, m in enumerate([76, 80, 83, 88, 92]):
        f = 440 * 2 ** ((m - 69) / 12)
        mix_into(x, glass(f, 0.7, 0.45, seed + i) * 0.35, secs(0.18 + i * 0.06))
    y = mono(feedback_delay(x, 0.12, feedback=0.3, taps=4, lp_hz=6000, pingpong=False, mix=0.15))
    return verb(y, 0.2)


def ui_error(seed):
    x = np.zeros(secs(0.45))
    for i, f in enumerate([311, 233]):
        n = secs(0.16)
        tt = np.arange(n) / SR
        y = osc_harmonic(np.full(n, f), [1, .5, .3, .15, .08]) * np.clip(tt / 0.005, 0, 1) * np.exp(-tt / 0.08)
        mix_into(x, lp(y, 1800) * 0.7, secs(i * 0.13))
    return verb(x, 0.08)


def whoosh(dur, f0, f1, seed, q=1.2, shape='up'):
    r = rng(seed)
    n = secs(dur)
    tt = np.arange(n) / SR
    f = curve_exp([(0, f0), (dur, f1)], n)
    nz = pink(n, r)
    y = tv_filter(nz, 'bp', f, q=q)
    e = np.sin(np.pi * np.clip(tt / dur, 0, 1)) ** (1.5 if shape == 'up' else 1.0)
    if shape == 'up':
        e = e * np.clip(tt / dur * 1.5, 0, 1)
    return y * e


def ui_open(seed):
    x = whoosh(0.35, 400, 3500, seed, 1.5) * 0.6
    x = pad(x, secs(0.7))
    mix_into(x, glass(1568, 0.4, 0.25, seed) * 0.35, secs(0.22))
    mix_into(x, glass(2349, 0.35, 0.2, seed + 1) * 0.2, secs(0.25))
    return verb(x, 0.15)


def ui_close(seed):
    x = whoosh(0.3, 3000, 350, seed, 1.5, shape='down') * 0.6
    x = pad(x, secs(0.6))
    mix_into(x, glass(1174.7, 0.35, 0.2, seed) * 0.3, secs(0.2))
    return verb(x, 0.15)


def ui_chat_message(seed):
    x = np.zeros(secs(0.7))
    mix_into(x, glass(1318.5, 0.5, 0.3, seed) * 0.5, 0)
    mix_into(x, glass(1975.5, 0.5, 0.35, seed + 1) * 0.5, secs(0.09))
    return verb(x, 0.18)


# ============================================================================ player SFX

def wing_flap(seed):
    return verb(birds.flap(seed, 1.0), 0.06)


def wing_flap_small(seed):
    return birds.hum_buzz(seed, 0.8, 46 + (seed % 5) * 3)


def wing_flap_large(seed):
    r = rng(seed)
    x = birds.flap(seed, 2.4, 1.0)
    # deep air displacement
    n = len(x)
    tt = np.arange(n) / SR
    x += lp(white(n, r), 90) * 3 * np.exp(-((tt - 0.12) / 0.07) ** 2)
    return verb(x, 0.08)


def takeoff(seed):
    r = rng(seed)
    out = np.zeros(secs(1.1))
    t = 0.0
    for k in range(4):
        mix_into(out, birds.flap(seed * 10 + k, 1.1 - 0.05 * k, 1.0 - 0.1 * k), secs(t))
        t += 0.13 - 0.01 * k
    out += whoosh(1.1, 300, 1200, seed, 1.0) * 0.25
    # leaves/ground push-off rustle
    n = secs(0.12)
    mix_into(out, hp(white(n, r), 2000) * np.exp(-np.arange(n) / SR / 0.03) * 0.3, 0)
    return verb(out, 0.08)


def land(seed):
    r = rng(seed)
    out = np.zeros(secs(0.6))
    mix_into(out, birds.flap(seed, 1.0, 0.7), 0)
    mix_into(out, birds.flap(seed + 1, 0.9, 0.5), secs(0.1))
    n = secs(0.1)
    tt = np.arange(n) / SR
    thump = lp(white(n, r), 300) * np.exp(-tt / 0.02) * 1.5
    rustle = bp(white(secs(0.25), r), 1500, 6000) * np.exp(-np.arange(secs(0.25)) / SR / 0.06) * 0.3
    mix_into(out, thump, secs(0.2))
    mix_into(out, rustle, secs(0.2))
    return verb(out, 0.06)


def grains(n, r, density, lo, hi, decay, amp=1.0):
    """Sparse crackle grains (granular contact sounds)."""
    out = np.zeros(n)
    k = int(density * n / SR)
    g = secs(decay * 6)
    tt = np.arange(g) / SR
    for i in range(k):
        st = r.integers(0, max(1, n - g))
        f = r.uniform(lo, hi)
        grain = bp(white(g, r), f * 0.7, min(f * 1.4, 20000)) * np.exp(-tt / decay) * r.uniform(0.3, 1.0)
        mix_into(out, grain * amp, st)
    return out


def footstep_grass(seed):
    r = rng(seed)
    n = secs(0.22)
    tt = np.arange(n) / SR
    env = np.clip(tt / 0.01, 0, 1) * np.exp(-tt / 0.05)
    swish = bp(white(n, r), 1800, 7000) * env * 0.5
    crk = grains(n, r, 260, 2500, 7000, 0.0015, 0.6) * env
    thud = lp(white(n, r), 200) * np.exp(-tt / 0.015) * 0.8
    return swish + crk + thud


def footstep_snow(seed):
    r = rng(seed)
    n = secs(0.3)
    tt = np.arange(n) / SR
    env = np.clip(tt / 0.04, 0, 1) ** 0.7 * np.exp(-np.maximum(0, tt - 0.06) / 0.05)
    crunch = grains(n, r, 1800, 900, 5500, 0.0012, 1.0) * env
    body = lp(white(n, r), 500) * env * 0.4
    return soft_clip(crunch + body, 1.5)


def footstep_dirt(seed):
    r = rng(seed)
    n = secs(0.2)
    tt = np.arange(n) / SR
    thud = lp(white(n, r), 250) * np.exp(-tt / 0.02) * 1.4
    grit = grains(n, r, 500, 1500, 6000, 0.001, 0.5) * np.exp(-tt / 0.04)
    scuff = bp(white(n, r), 800, 3000) * np.exp(-tt / 0.03) * 0.25
    return thud + grit + scuff


def footstep_ostrich(seed):
    r = rng(seed)
    n = secs(0.5)
    tt = np.arange(n) / SR
    f = 55 + 70 * np.exp(-tt / 0.03)
    boom = np.sin(phase_from_freq(f)) * np.exp(-tt / 0.09) * 1.2
    thud = lp(white(n, r), 300) * np.exp(-tt / 0.03) * 1.2
    grit = grains(n, r, 700, 1200, 5000, 0.0012, 0.5) * np.exp(-tt / 0.06)
    return verb(soft_clip(boom + thud, 1.2) + grit, 0.06)


def wind_rush(seed):
    """Seamless stereo loop of fast-flight air rush (4 s)."""
    r = rng(seed)
    L, X = 4.0, 0.5
    n = secs(L + X)
    out = np.zeros((n, 2))
    for c in range(2):
        nz = pink(n, r)
        fc = smooth_noise(n, 1.5, r, 500, 1400)
        body = tv_filter(nz, 'bp', fc, q=0.8)
        hiss = hp(white(n, r), 3000) * 0.15
        rumble = lp(brown_noise(n, r), 150) * 0.5
        gust = smooth_noise(n, 0.8, r, 0.7, 1.0)
        whistle = tv_filter(white(n, r), 'bp', smooth_noise(n, 0.5, r, 1800, 2600), q=12) * 0.25
        out[:, c] = (body + hiss + rumble + whistle) * gust
    from dsp import make_loop
    return make_loop(out, X)


def brown_noise(n, r):
    from dsp import brown
    return brown(n, r)


def eat(seed):
    r = rng(seed)
    out = np.zeros(secs(0.45))
    t = 0.0
    for i in range(r.integers(2, 4)):
        n = secs(0.08)
        tt = np.arange(n) / SR
        peck = bp(white(n, r), 1500, 5000) * np.exp(-tt / 0.004) * 0.8
        crunch = grains(n, r, 1400, 1200, 6000, 0.001, 0.8) * np.exp(-tt / 0.025)
        mix_into(out, peck + crunch, secs(t))
        t += r.uniform(0.09, 0.14)
    return verb(out, 0.05)


def bubble(f0, dur, r, rise=1.6):
    """Minnaert bubble: damped sine whose pitch rises as the bubble surfaces."""
    n = secs(dur)
    tt = np.arange(n) / SR
    f = f0 * (1 + (rise - 1) * tt / dur)
    return np.sin(phase_from_freq(f)) * np.exp(-tt / (dur * 0.3)) * np.clip(tt / 0.001, 0, 1)


def drink(seed):
    r = rng(seed)
    out = np.zeros(secs(0.7))
    t = 0.0
    for i in range(r.integers(2, 4)):
        for k in range(r.integers(2, 5)):
            mix_into(out, bubble(r.uniform(500, 1100), r.uniform(0.03, 0.07), r) * r.uniform(0.3, 0.7), secs(t + r.uniform(0, 0.05)))
        n = secs(0.08)
        mix_into(out, bp(white(n, r), 600, 2500) * np.exp(-np.arange(n) / SR / 0.02) * 0.15, secs(t))
        t += r.uniform(0.15, 0.22)
    return verb(lp(out, 5000), 0.1)


def splash(seed):
    r = rng(seed)
    n = secs(1.3)
    tt = np.arange(n) / SR
    impact = bp(white(n, r), 300, 6000) * np.exp(-tt / 0.08) * np.clip(tt / 0.005, 0, 1)
    spray = hp(white(n, r), 2500) * np.exp(-tt / 0.25) * 0.4 * smooth_noise(n, 30, r, 0.3, 1)
    out = impact + spray
    for k in range(40):
        st = abs(r.normal(0.15, 0.2))
        mix_into(out, bubble(r.uniform(400, 2200), r.uniform(0.02, 0.08), r) * r.uniform(0.1, 0.4) * np.exp(-st / 0.4), secs(st))
    out += lp(white(n, r), 200) * np.exp(-tt / 0.06) * 0.8
    return verb(out, 0.12)


def ice_crack(seed):
    """Sharp crack + dispersive 'pew' chirps travelling through the ice sheet + creak."""
    r = rng(seed)
    n = secs(1.4)
    tt = np.arange(n) / SR
    out = np.zeros(n)
    crack = hp(white(secs(0.03), r), 1000) * np.exp(-np.arange(secs(0.03)) / SR / 0.004) * 2
    mix_into(out, crack, 0)
    for k in range(r.integers(3, 6)):
        st = r.uniform(0.0, 0.5)
        d = r.uniform(0.15, 0.4)
        m = secs(d)
        t2 = np.arange(m) / SR
        f = curve_exp([(0, r.uniform(5000, 8000)), (d, r.uniform(300, 700))], m)
        pew = np.sin(phase_from_freq(f)) * np.exp(-t2 / (d * 0.4)) * r.uniform(0.2, 0.5)
        mix_into(out, pew, secs(st))
    creak_n = secs(0.5)
    creak = bp(white(creak_n, r), 200, 900) * (r.random(creak_n) < 0.004) * 8
    creak = lp(creak, 1200) * np.sin(np.linspace(0, np.pi, creak_n))
    mix_into(out, creak * 0.4, secs(0.25))
    return verb(out, 0.25, make_ir(1.8, 1.4, 9, 6000))


def pickup(seed):
    x = np.zeros(secs(0.9))
    for i, m in enumerate([79, 84, 88]):
        f = 440 * 2 ** ((m - 69) / 12)
        mix_into(x, glass(f, 0.6, 0.35, seed + i) * 0.45, secs(i * 0.06))
    return verb(x, 0.2)


def hurt(seed):
    r = rng(seed)
    n = secs(0.6)
    tt = np.arange(n) / SR
    thump = lp(white(n, r), 400) * np.exp(-tt / 0.03) * 1.2 + np.sin(phase_from_freq(60 + 80 * np.exp(-tt / 0.02))) * np.exp(-tt / 0.06)
    squeak = birds.syllable(0.22, [(0, 2600), (0.3, 3300), (1, 2000)], harm=(1, .5, .3, .2), am=(220, 0.5), noise=0.2,
                            jitter=0.02, seed=seed)
    out = thump
    mix_into(out, squeak * 0.6, secs(0.03))
    feathers = np.zeros(n)
    mix_into(feathers, birds.flap(seed + 3, 0.7, 0.35), secs(0.05))
    return verb(out + feathers, 0.08)


def death(seed):
    r = rng(seed)
    out = np.zeros(secs(2.2))
    cry = birds.syllable(0.8, [(0, 2800), (0.2, 3000), (1, 900)], a_pts=[(0, 0), (0.1, 1), (0.7, 0.6), (1, 0)],
                         harm=(1, .5, .3, .2), vib=(7, 0.03), noise=0.15, seed=seed)
    mix_into(out, cry * 0.7, 0)
    t = 0.3
    for k in range(6):
        mix_into(out, birds.flap(seed * 3 + k, 0.8, 0.5 * (1 - k / 7)), secs(t))
        t += 0.09 + 0.03 * k
    n = secs(0.4)
    tt = np.arange(n) / SR
    thud = lp(white(n, r), 250) * np.exp(-tt / 0.04) * 1.5 + np.sin(phase_from_freq(50 + 60 * np.exp(-tt / 0.03))) * np.exp(-tt / 0.1)
    mix_into(out, thud, secs(1.2))
    return verb(out, 0.18, make_ir(1.8, 1.3, 13, 5000))


# ============================================================================ abilities

def ability_echo_call(seed):
    call = birds.syllable(0.35, [(0, 1800), (0.3, 2600), (1, 2100)], harm=(1, .3, .1), vib=(20, 0.02), noise=0.05, seed=seed)
    x = pad(call, secs(2.0))
    y = mono(feedback_delay(x, 0.28, feedback=0.55, taps=7, lp_hz=3000, pingpong=False, mix=0.55))
    return verb(y[:secs(2.6)], 0.3, make_ir(2.5, 2.2, 21, 4000))


def ability_quick_dash(seed):
    r = rng(seed)
    x = whoosh(0.5, 300, 4000, seed, 1.4) * 0.9
    n = len(x)
    tt = np.arange(n) / SR
    x += np.sin(phase_from_freq(curve_exp([(0, 200), (0.5, 900)], n))) * np.sin(np.pi * tt / 0.5) ** 2 * 0.2
    return verb(x, 0.12)


def ability_sky_dive(seed):
    r = rng(seed)
    d = 1.6
    n = secs(d)
    tt = np.arange(n) / SR
    wind = tv_filter(pink(n, r), 'bp', curve_exp([(0, 500), (d, 2500)], n), q=1.0) * np.clip(tt / 0.8, 0, 1)
    whistle = np.sin(phase_from_freq(curve_exp([(0, 1800), (d, 600)], n))) * 0.15 * np.sin(np.pi * tt / d)
    env = np.clip((d - tt) / 0.2, 0, 1)
    return verb((wind + whistle) * env, 0.12)


def ability_shadow_flight(seed):
    r = rng(seed)
    d = 1.8
    n = secs(d)
    tt = np.arange(n) / SR
    swell = tv_filter(pink(n, r), 'lp', curve_exp([(0, 300), (0.9, 3000), (d, 400)], n), q=2.0)
    env = np.sin(np.pi * np.clip(tt / d, 0, 1)) ** 2
    drone = osc_harmonic(np.full(n, 55.0) * (1 + 0.01 * np.sin(TAU * 0.5 * tt)), [1, .5, .3, .2]) * 0.4
    shimmer = sum(np.sin(TAU * f * tt) * 0.05 for f in (880, 1318.5, 1661))
    x = (swell * 0.8 + drone + shimmer) * env
    # reverse-reverb style: reverb the reversed sound and flip back
    rev = mono(convolve_reverb(x[::-1], make_ir(1.5, 1.2, 33, 5000), wet=0.6))[::-1]
    return rev[-secs(d + 0.3):]


def ability_power_sprint(seed):
    r = rng(seed)
    n = secs(0.9)
    tt = np.arange(n) / SR
    kick = np.sin(phase_from_freq(50 + 150 * np.exp(-tt / 0.03))) * np.exp(-tt / 0.15)
    rise = whoosh(0.9, 200, 3000, seed, 1.2) * 0.7
    zap = osc_table(curve_exp([(0, 110), (0.9, 440)], n), 'saw') * np.exp(-tt / 0.4) * 0.15
    return verb(soft_clip(kick * 0.9 + rise + lp(zap, 2500), 1.3), 0.1)


def ability_air_brake(seed):
    r = rng(seed)
    out = np.zeros(secs(0.9))
    for k in range(3):
        mix_into(out, birds.flap(seed * 4 + k, 1.6, 0.9 - 0.2 * k), secs(k * 0.09))
    n = secs(0.8)
    out[:n] += whoosh(0.8, 2500, 300, seed, 1.0, shape='down') * 0.4
    return verb(out, 0.1)


def ability_ready(seed):
    x = np.zeros(secs(0.9))
    mix_into(x, glass(1046.5, 0.6, 0.35, seed) * 0.45, 0)
    mix_into(x, glass(1568, 0.7, 0.45, seed + 1) * 0.45, secs(0.08))
    mix_into(x, glass(2093, 0.6, 0.4, seed + 2) * 0.25, secs(0.16))
    return verb(x, 0.2)


# ============================================================================ registry
# id: (generator, variations, peak dBFS). variations > 1 => files id_01..id_NN

SOUNDS = {
    'ui/hover': (ui_hover, 1, -14), 'ui/click': (ui_click, 1, -7), 'ui/back': (ui_back, 1, -9),
    'ui/purchase': (ui_purchase, 1, -5), 'ui/error': (ui_error, 1, -8), 'ui/open': (ui_open, 1, -9),
    'ui/close': (ui_close, 1, -10), 'ui/chat_message': (ui_chat_message, 1, -9),

    'sfx/wing_flap': (wing_flap, 6, -4), 'sfx/wing_flap_small': (wing_flap_small, 3, -8),
    'sfx/wing_flap_large': (wing_flap_large, 4, -3), 'sfx/takeoff': (takeoff, 3, -3), 'sfx/land': (land, 3, -4),
    'sfx/footstep_grass': (footstep_grass, 6, -9), 'sfx/footstep_snow': (footstep_snow, 6, -8),
    'sfx/footstep_dirt': (footstep_dirt, 6, -9), 'sfx/footstep_ostrich': (footstep_ostrich, 4, -3),
    'sfx/wind_rush': (wind_rush, 1, -6), 'sfx/eat': (eat, 4, -6), 'sfx/drink': (drink, 3, -6),
    'sfx/pickup': (pickup, 1, -6), 'sfx/hurt': (hurt, 3, -2), 'sfx/death': (death, 1, -2),
    'sfx/splash': (splash, 3, -3), 'sfx/ice_crack': (ice_crack, 3, -2),

    'sfx/ability_echo_call': (ability_echo_call, 1, -3), 'sfx/ability_quick_dash': (ability_quick_dash, 1, -3),
    'sfx/ability_sky_dive': (ability_sky_dive, 1, -3), 'sfx/ability_shadow_flight': (ability_shadow_flight, 1, -3),
    'sfx/ability_power_sprint': (ability_power_sprint, 1, -2), 'sfx/ability_air_brake': (ability_air_brake, 1, -3),
    'sfx/ability_ready': (ability_ready, 1, -8),

    'birds/parrot': (birds.parrot, 4, -2), 'birds/hummingbird': (birds.hummingbird, 4, -6),
    'birds/eagle': (birds.eagle, 4, -2), 'birds/raven': (birds.raven, 4, -2), 'birds/ostrich': (birds.ostrich, 3, -2),
    'birds/pigeon': (birds.pigeon, 4, -4), 'birds/blue_jay': (birds.blue_jay, 4, -2),
    'birds/woodpecker': (birds.woodpecker_call, 4, -3), 'birds/woodpecker_drum': (birds.woodpecker_drum, 3, -2),
    'birds/owl': (birds.owl, 4, -3), 'birds/robin': (birds.robin, 5, -3), 'birds/wild_goose': (birds.wild_goose, 4, -2),
    'birds/magpie': (birds.magpie, 4, -3), 'birds/alarm': (birds.alarm, 3, -3),
    'birds/flock_takeoff': (birds.flock_takeoff, 3, -2),
}

STEREO = {'sfx/wind_rush'}
LUFS_CAP = -12.0


def render(sid, fn, nvar, peak):
    for old in glob.glob(os.path.join(ROOT, sid + '.ogg')) + glob.glob(os.path.join(ROOT, sid + '_[0-9][0-9].ogg')):
        os.remove(old)
    out = []
    for v in range(nvar):
        seed = 1000 + v * 7 + sum(map(ord, sid))
        x = fn(seed)
        x = np.nan_to_num(np.asarray(x, dtype=float))
        if sid not in STEREO:
            x = trim_silence(mono(x))
            x = hp(x, 25)
        x = fade_edges(x, 0.0005, 0.01)
        x = normalize_peak(x, peak)
        # loudness cap: bright/tonal sounds can be very loud at a normal peak level
        from dsp import lufs
        if len(x) > SR * 0.45:
            l = lufs(x)
            if l > LUFS_CAP:
                x = x * db(LUFS_CAP - l)
        name = sid + ('_%02d' % (v + 1) if nvar > 1 else '')
        path = os.path.join(ROOT, name + '.ogg')
        write_ogg(path, x, quality=5)
        out.append((path, len(x) / SR))
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--only', default='', help='only ids starting with this prefix')
    a = ap.parse_args()
    total = 0
    for sid, (fn, nvar, peak) in SOUNDS.items():
        if a.only and not sid.startswith(a.only):
            continue
        files = render(sid, fn, nvar, peak)
        total += len(files)
        print('%-30s %d file(s) %s' % (sid, len(files), ', '.join('%.2fs' % d for _, d in files)))
    print('wrote', total, 'files')


if __name__ == '__main__':
    main()
