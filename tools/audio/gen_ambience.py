#!/usr/bin/env python3
"""Seamless stereo ambience loops for BIRD GAME (assets/audio/ambience/*.ogg).

Each bed is rendered for LOOP + XFADE seconds and the tail is crossfaded into the head (equal power), so the
file loops without a seam. Loudness-normalised to -18 LUFS (beds sit under gameplay SFX and music).
Usage: python3 tools/audio/gen_ambience.py [name ...]
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import birds  # noqa: E402
from dsp import (SR, TAU, bp, brown, convolve_reverb, db, hp, lp, make_ir, make_loop, mix_into, normalize_lufs,  # noqa: E402
                 pink, rng, secs, smooth_noise, stereo, tv_filter, white, write_ogg, phase_from_freq)

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', 'assets', 'audio', 'ambience'))
LOOP, XF = 40.0, 4.0
N = secs(LOOP + XF)
TARGET_LUFS = -18.0
_OUTDOOR = None


def outdoor():
    global _OUTDOOR
    if _OUTDOOR is None:
        _OUTDOOR = make_ir(dur=3.0, decay=2.4, seed=77, damp_hz=4000, predelay=0.03, bright_decay=0.4)
    return _OUTDOOR


def st_noise(fn, r, corr=0.5):
    """Partially correlated stereo noise."""
    a, b, c = fn(N, r), fn(N, r), fn(N, r)
    k = np.sqrt(corr)
    return np.stack([a * k + b * np.sqrt(1 - corr), a * k + c * np.sqrt(1 - corr)], axis=1)


def wind_bed(r, lo=200, hi=1200, gust_rate=0.12, depth=0.6, level=1.0, q=0.7):
    out = np.zeros((N, 2))
    gust = smooth_noise(N, gust_rate, r, 1 - depth, 1.0) ** 2
    for c in range(2):
        fc = smooth_noise(N, gust_rate * 2, r, lo, hi) * (0.7 + 0.5 * gust)
        out[:, c] = tv_filter(pink(N, r), 'bp', fc, q=q, block=256) * gust
    return out * level, gust


def leaves(r, gust, level=0.3):
    out = np.zeros((N, 2))
    for c in range(2):
        nz = hp(white(N, r), 2500)
        grains = (r.random(N) < 0.004 * (0.3 + gust)) * r.standard_normal(N)
        g = bp(grains, 2000, 9000) * 3
        out[:, c] = (lp(nz, 9000) * 0.5 + g) * (gust ** 1.5)
    return out * level


def place_calls(out, calls, r, count, gain_db=(-26, -16), lp_hz=(2500, 6000), wet=0.5):
    """Scatters distant bird calls through the bed with random pan, distance filtering and big reverb."""
    ir = outdoor()
    for i in range(count):
        fn = calls[r.integers(len(calls))]
        x = fn(int(r.integers(1, 100000)))
        x = lp(x, r.uniform(*lp_hz)) * db(r.uniform(*gain_db))
        y = convolve_reverb(stereo(x, r.uniform(-0.9, 0.9)), ir, wet=wet, dry=1.0)
        start = secs(r.uniform(0, LOOP + XF - 1))
        mix_into(out, y, start)


def crickets(r, n_insects=6, level=0.06, day=False):
    out = np.zeros((N, 2))
    tt = np.arange(N) / SR
    for k in range(n_insects):
        f = r.uniform(3800, 5200) if not day else r.uniform(5500, 8000)
        pulses = int(r.integers(2, 5))
        prate = r.uniform(25, 40)
        period = r.uniform(0.45, 0.9)
        on = np.zeros(N)
        t0 = r.uniform(0, period)
        pl = secs(0.5 / prate)
        win = np.sin(np.linspace(0, np.pi, pl)) ** 2
        t = t0
        while t < LOOP + XF:
            if r.random() < 0.9:
                for p in range(pulses):
                    s = secs(t + p / prate)
                    if s + pl < N:
                        on[s:s + pl] += win
            t += period * r.uniform(0.95, 1.05)
        if day:
            on = lp(r.standard_normal(N) * 0.3 + 1, 30) * (smooth_noise(N, 0.2, r, 0, 1) > 0.45)
        tone = np.sin(TAU * f * tt + r.uniform(0, TAU)) + 0.2 * np.sin(TAU * 2 * f * tt)
        g = r.uniform(0.4, 1.0) * level
        out += stereo(tone * on * g, r.uniform(-0.8, 0.8))
    return out


def bubbles(r, rate, f_lo, f_hi, level, dur=(0.01, 0.05)):
    out = np.zeros(N)
    n = int(rate * N / SR)
    for i in range(n):
        d = r.uniform(*dur)
        m = secs(d)
        t = np.arange(m) / SR
        f0 = np.exp(r.uniform(np.log(f_lo), np.log(f_hi)))
        b = np.sin(phase_from_freq(f0 * (1 + 0.8 * t / d))) * np.exp(-t / (d * 0.3))
        mix_into(out, b * r.uniform(0.2, 1.0), int(r.integers(0, N - m)))
    return out * level


# ============================================================================ beds

def forest_day(r):
    wind, gust = wind_bed(r, 250, 900, 0.1, 0.5, 0.5)
    out = wind + leaves(r, gust, 0.25)
    out += crickets(r, 3, 0.012, day=True)
    place_calls(out, [birds.robin, birds.robin, birds.blue_jay, birds.woodpecker_drum, birds.pigeon, birds.magpie,
                      birds.hummingbird], r, 30, (-22, -9))
    return out


def forest_night(r):
    wind, gust = wind_bed(r, 200, 600, 0.06, 0.6, 0.3)
    out = wind + leaves(r, gust, 0.08) + crickets(r, 9, 0.09)
    place_calls(out, [birds.owl], r, 4, (-24, -16), (1200, 2500), wet=0.7)
    return out


def winter_wind(r):
    out, gust = wind_bed(r, 250, 900, 0.15, 0.75, 0.8, q=0.9)
    howl = np.zeros((N, 2))
    for c in range(2):
        fc = smooth_noise(N, 0.15, r, 320, 850) * (0.8 + 0.4 * gust)
        howl[:, c] = tv_filter(white(N, r), 'bp', fc, q=14, block=256) * gust ** 1.5
    whistle = np.zeros((N, 2))
    for c in range(2):
        fc = smooth_noise(N, 0.1, r, 1400, 2400)
        whistle[:, c] = tv_filter(white(N, r), 'bp', fc, q=30, block=256) * (gust ** 3)
    rumble = st_noise(brown, r, 0.8)
    rumble = lp(rumble, 120) * 0.6 * (0.5 + gust[:, None])
    snow = hp(st_noise(white, r, 0.2), 4000) * 0.04 * gust[:, None]
    return out + howl * 1.6 + whistle * 0.5 + rumble + snow


def plains_day(r):
    wind, gust = wind_bed(r, 400, 2000, 0.12, 0.55, 0.45, q=0.5)
    grass = hp(st_noise(white, r, 0.3), 3000) * (gust ** 1.2)[:, None] * 0.12
    out = wind + grass + crickets(r, 5, 0.03, day=True)

    def lark(seed):
        rr = rng(seed)
        parts, t = [], 0.0
        for i in range(int(rr.integers(14, 26))):
            d = rr.uniform(0.04, 0.12)
            f = rr.uniform(2800, 5000)
            parts.append((t, birds.syllable(d, [(0, f), (0.5, f * rr.uniform(0.8, 1.25)), (1, f * rr.uniform(0.85, 1.2))],
                                            harm=(1, .1), seed=seed + i)))
            t += d + rr.uniform(0.01, 0.05)
        return birds.place(parts)
    place_calls(out, [lark, lark, birds.alarm, birds.wild_goose], r, 16, (-24, -12), (3000, 7000))
    return out


def lake_water(r):
    out = np.zeros((N, 2))
    for c in range(2):
        laps = np.zeros(N)
        t = r.uniform(0, 1)
        while t < LOOP + XF:
            d = r.uniform(0.5, 1.4)
            m = secs(d)
            tt = np.arange(m) / SR
            e = np.sin(np.pi * tt / d) ** 3
            seg = bp(white(m, r), r.uniform(150, 300), r.uniform(900, 1800)) * e * r.uniform(0.3, 1.0)
            mix_into(laps, seg, secs(t))
            t += r.uniform(0.6, 1.8)
        out[:, c] = laps + bubbles(r, 6, 400, 1500, 0.08) + hp(white(N, r), 4000) * 0.01
    wind, _ = wind_bed(r, 200, 700, 0.08, 0.5, 0.15)
    out += wind
    place_calls(out, [birds.wild_goose, birds.robin], r, 4, (-34, -26), (2000, 4000))
    return out


def stream(r):
    out = np.zeros((N, 2))
    for c in range(2):
        body = tv_filter(pink(N, r), 'bp', smooth_noise(N, 3, r, 400, 1200), q=0.8, block=256) * 0.5
        hiss = hp(white(N, r), 3000) * 0.08 * smooth_noise(N, 6, r, 0.6, 1.0)
        out[:, c] = body + hiss + bubbles(r, 220, 500, 3500, 0.12)
    return out


def rain(r):
    out = np.zeros((N, 2))
    gust = smooth_noise(N, 0.08, r, 0.75, 1.0)
    for c in range(2):
        bed = hp(lp(pink(N, r), 9000), 400) * 0.25 + hp(white(N, r), 4000) * 0.12
        drops = (r.random(N) < 0.012) * r.standard_normal(N)
        drops = bp(drops, 1500, 9000) * 1.2
        patter = (r.random(N) < 0.0015) * r.standard_normal(N)
        patter = bp(patter, 600, 3000) * 3
        out[:, c] = (bed + drops + patter) * gust
    near = bubbles(r, 3, 1500, 4000, 0.15, (0.005, 0.02))
    out += stereo(near, 0.3) * 0.5
    rumble = lp(st_noise(brown, r, 0.9), 150) * 0.04
    return out + rumble


# ---------------------------------------------------------------------------- Phase 2 beds

def creaks(r, count, level=0.15):
    """Cold tree-trunk creaks: slow stick-slip friction pulses through a narrow wooden resonance."""
    out = np.zeros((N, 2))
    for i in range(count):
        d = r.uniform(0.6, 1.6)
        m = secs(d)
        t = np.arange(m) / SR
        rate = np.cumsum(np.interp(t, [0, d], [r.uniform(15, 30), r.uniform(35, 70)])) / SR
        pulses = (np.sin(TAU * rate) > 0.95).astype(float) * r.standard_normal(m) * 0.2
        f0 = r.uniform(180, 420)
        y = bp(pulses, f0 * 0.9, f0 * 1.1) * 25 + bp(pulses, f0 * 2.4, f0 * 2.6) * 8
        y *= np.sin(np.pi * t / d)
        mix_into(out, stereo(lp(y, 2500) * level, r.uniform(-0.8, 0.8)), secs(r.uniform(0, LOOP + XF - d)))
    return out


def snow_slumps(r, count, level=0.25):
    out = np.zeros((N, 2))
    for i in range(count):
        d = r.uniform(0.3, 0.7)
        m = secs(d)
        t = np.arange(m) / SR
        y = lp(white(m, r), r.uniform(500, 900)) * np.exp(-t / (d * 0.35)) * np.minimum(1, t / 0.02)
        y = convolve_reverb(stereo(y * level, r.uniform(-0.9, 0.9)), outdoor(), wet=0.4)
        mix_into(out, y, secs(r.uniform(0, LOOP + XF - 1)))
    return out


def insects_buzz(r, level=0.02):
    out = np.zeros((N, 2))
    for c in range(2):
        band = bp(white(N, r), 4500, 7500)
        am = 0.5 + 0.5 * np.sin(TAU * r.uniform(30, 60) * np.arange(N) / SR)
        out[:, c] = band * am * smooth_noise(N, 0.1, r, 0.2, 1.0) * level * 4
    return out


def frogs(r, count, level=0.06):
    out = np.zeros((N, 2))
    for k in range(count):
        f0 = r.uniform(300, 600)
        pan = r.uniform(-0.9, 0.9)
        t0 = r.uniform(0, 2)
        period = r.uniform(1.5, 4.0)
        while t0 < LOOP + XF - 0.5:
            for p in range(int(r.integers(1, 4))):
                d = r.uniform(0.08, 0.15)
                m = secs(d)
                t = np.arange(m) / SR
                y = np.sin(TAU * f0 * t) * (0.5 + 0.5 * np.sin(TAU * r.uniform(40, 70) * t)) ** 2
                y = y * np.sin(np.pi * t / d) + 0.3 * np.sin(TAU * f0 * 2 * t) * np.sin(np.pi * t / d)
                mix_into(out, stereo(y * level, pan), secs(t0 + p * 0.18))
            t0 += period * r.uniform(0.8, 1.2)
    return out


def snowy_forest_day(r):
    wind, gust = wind_bed(r, 220, 700, 0.08, 0.55, 0.35)
    needles = hp(st_noise(white, r, 0.3), 3500) * (gust ** 1.5)[:, None] * 0.05
    out = wind + needles + snow_slumps(r, 6) + creaks(r, 3, 0.1)
    place_calls(out, [birds.snow_bunting, birds.snow_bunting, birds.crow, birds.woodpecker_drum], r, 16, (-24, -12), (3000, 7000))
    return out


def snowy_forest_night(r):
    wind, gust = wind_bed(r, 180, 500, 0.05, 0.6, 0.25)
    out = wind + creaks(r, 5, 0.14) + snow_slumps(r, 3, 0.15)
    place_calls(out, [birds.snowy_owl, birds.snowy_owl, birds.owl], r, 4, (-22, -14), (1200, 2500), wet=0.75)
    import gen_sfx
    for i in range(2):
        ic = lp(gen_sfx.ice_crack(900 + i), 3000) * db(-26)
        mix_into(out, convolve_reverb(stereo(ic, r.uniform(-0.8, 0.8)), outdoor(), wet=0.7), secs(r.uniform(2, LOOP)))
    return out


def blizzard(r):
    out = winter_wind(r) * 1.1
    gust = smooth_noise(N, 0.3, r, 0.5, 1.0) ** 2
    hiss = hp(st_noise(white, r, 0.15), 2500) * 0.25 * gust[:, None]
    gr = np.zeros((N, 2))
    for c in range(2):
        g = (r.random(N) < 0.02 * gust) * r.standard_normal(N)
        gr[:, c] = bp(g, 3000, 10000) * 0.6
    roar = lp(st_noise(pink, r, 0.6), 400) * 0.5 * gust[:, None]
    return out + hiss + gr + roar


def deep_forest_day(r):
    wind, gust = wind_bed(r, 200, 700, 0.07, 0.5, 0.3)
    out = wind + leaves(r, gust, 0.18) + insects_buzz(r, 0.012) + crickets(r, 4, 0.012, day=True)
    place_calls(out, [birds.robin, birds.toucan, birds.toucan, birds.woodpecker_drum, birds.woodpecker_call, birds.magpie,
                      birds.pigeon, birds.parrot, birds.hummingbird], r, 34, (-27, -14), (2500, 7000), wet=0.6)
    trickle = np.zeros((N, 2))
    trickle[:, 0] = bubbles(r, 40, 600, 2500, 0.05)
    trickle[:, 1] = bubbles(r, 40, 600, 2500, 0.05)
    return out + lp(trickle, 3000)


def deep_forest_night(r):
    wind, gust = wind_bed(r, 180, 500, 0.05, 0.6, 0.2)
    out = wind + leaves(r, gust, 0.06) + crickets(r, 12, 0.08) + frogs(r, 5, 0.04)
    place_calls(out, [birds.owl, birds.owl, birds.snowy_owl], r, 5, (-25, -17), (1200, 2500), wet=0.7)
    return out


BEDS = {'forest_day': forest_day, 'forest_night': forest_night, 'winter_wind': winter_wind,
        'plains_day': plains_day, 'lake_water': lake_water, 'stream': stream, 'rain': rain,
        'snowy_forest_day': snowy_forest_day, 'snowy_forest_night': snowy_forest_night, 'blizzard': blizzard,
        'deep_forest_day': deep_forest_day, 'deep_forest_night': deep_forest_night}


def main():
    names = sys.argv[1:] or list(BEDS)
    for i, name in enumerate(names):
        r = rng(4000 + sum(map(ord, name)))
        x = BEDS[name](r)
        x = hp(x, 30)
        x = make_loop(x, XF)
        x = normalize_lufs(x, TARGET_LUFS, peak_db=-1.0)
        p = write_ogg(os.path.join(ROOT, name + '.ogg'), x, quality=4)
        print('%-14s %.1fs -> %s (%.0f KB)' % (name, len(x) / SR, os.path.relpath(p), os.path.getsize(p) / 1024))


if __name__ == '__main__':
    main()
