"""Mini DAW for the BIRD GAME soundtrack: pattern/arrangement sequencer, per-track mixing (EQ, filter automation,
sidechain ducking, panning, sends), reverb/delay buses and a mastering chain (glue compression, EQ, loudness
normalisation, look-ahead limiter)."""
import os
import re
import sys

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import synth  # noqa: E402
from dsp import (SR, compress, convolve_reverb, curve_exp, db, eq, feedback_delay, hp, limiter, lp, lufs, make_ir,  # noqa: E402
                 normalize_lufs, rng, secs, stereo, tv_filter, widen)

NOTE_RE = re.compile(r'^([A-Ga-g])([#b]?)(-?\d)$')
PC = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}


def note(name):
    m = NOTE_RE.match(name)
    if not m:
        raise ValueError('bad note ' + name)
    n = PC[m.group(1).upper()] + (1 if m.group(2) == '#' else -1 if m.group(2) == 'b' else 0)
    return n + 12 * (int(m.group(3)) + 1)


QUAL = {'': [0, 4, 7], 'm': [0, 3, 7], '7': [0, 4, 7, 10], 'maj7': [0, 4, 7, 11], 'm7': [0, 3, 7, 10],
        'sus2': [0, 2, 7], 'sus4': [0, 5, 7], 'add9': [0, 4, 7, 14], 'm9': [0, 3, 7, 10, 14], 'maj9': [0, 4, 7, 11, 14],
        '6': [0, 4, 7, 9], 'm6': [0, 3, 7, 9], '7sus4': [0, 5, 7, 10], 'dim': [0, 3, 6], 'm7b5': [0, 3, 6, 10]}


def chord(sym):
    """'F#m7/C#' -> (root pitch class, intervals, bass pitch class)."""
    bass = None
    if '/' in sym:
        sym, b = sym.split('/')
        bass = PC[b[0]] + (1 if b[1:] == '#' else -1 if b[1:] == 'b' else 0)
    root = PC[sym[0]]
    rest = sym[1:]
    if rest[:1] in ('#', 'b'):
        root += 1 if rest[0] == '#' else -1
        rest = rest[1:]
    return root % 12, QUAL[rest], (bass if bass is not None else root) % 12


def voicing(sym, center=60, prev=None, notes=4):
    root, iv, _ = chord(sym)
    pcs = [(root + i) % 12 for i in iv]
    best, best_cost = None, 1e9
    for base in range(center - 12, center + 1):
        cand = []
        for pc in pcs:
            m = base + ((pc - base) % 12)
            cand.append(m)
        cand = sorted(cand)
        while len(cand) < notes:
            cand.append(cand[len(cand) - len(pcs)] + 12)
        cand = cand[:max(notes, len(pcs))]
        if prev:
            cost = sum(min(abs(c - p) for p in prev) for c in cand)
        else:
            cost = abs(np.mean(cand) - center) * 2
        cost += abs(np.mean(cand) - center) * 0.5
        if cost < best_cost:
            best, best_cost = cand, cost
    return best


class Track:
    def __init__(self, name, inst, gain_db=0.0, pan=0.0, rev=0.0, dly=0.0, sc=0.0, hp_hz=None, lp_hz=None, width=1.0,
                 params=None, drum=False, eq_bands=None, target=None):
        self.name, self.inst, self.gain_db, self.pan = name, inst, gain_db, pan
        self.rev, self.dly, self.sc, self.hp_hz, self.lp_hz, self.width = rev, dly, sc, hp_hz, lp_hz, width
        self.params = params or {}
        self.drum = drum
        self.eq_bands = eq_bands or []
        self.target = target     # auto-balance: gated stem loudness (LUFS) before gain_db offset
        self.notes = []          # (beat, dur_beats, midi, vel, prev)
        self.lp_auto = []        # [(beat, hz)]
        self.vol_auto = []       # [(beat, gain)]
        self.fx = []             # (beat, array) pre-rendered audio events


class Song:
    def __init__(self, title, bpm, swing=0.0, seed=1):
        self.title, self.bpm, self.swing = title, bpm, swing
        self.spb = 60.0 / bpm
        self.tracks = {}
        self.r = rng(seed)
        self.bars = 0
        self.sections = []
        self.energy = []         # [(beat, gain_db)] master dynamics curve between sections
        self.reverb = dict(dur=3.2, decay=2.3, damp_hz=7500, bright_decay=0.55)
        self.loop_bars = 0       # >0: arrangement was written twice; render() returns the 2nd cycle (seamless loop)

    # ------------------------------------------------------------- structure

    def track(self, name, inst, **kw):
        t = Track(name, inst, **kw)
        self.tracks[name] = t
        return t

    def section(self, name, bars):
        start = self.bars
        self.sections.append((name, start, bars))
        self.bars += bars
        return start

    def t(self, beat, humanize=0.0):
        """beat -> seconds with swing on odd 16ths."""
        step = beat * 4
        k = int(np.floor(step + 1e-6))
        frac = step - k
        if k % 2 == 1 and frac < 0.01:
            beat = beat + self.swing * 0.25
        s = beat * self.spb
        if humanize:
            s += self.r.normal(0, humanize)
        return max(0.0, s)

    # ------------------------------------------------------------- note entry

    def add(self, tr, beat, dur, midi, vel=1.0, prev=None):
        self.tracks[tr].notes.append((beat, dur, midi, vel, prev))

    def drums(self, tr, bar, pattern, bars=1, vel=1.0, midi=0, every=1):
        """pattern: 16 chars per bar ('x' 1.0, 'o' .7, 'g' .4, '.' rest); a shorter pattern repeats."""
        p = pattern.replace(' ', '')
        steps = 16 * bars
        for i in range(steps):
            c = p[i % len(p)]
            if c == '.':
                continue
            v = {'x': 1.0, 'X': 1.15, 'o': 0.7, 'g': 0.4}.get(c, 1.0)
            self.add(tr, bar * 4 + i * 0.25, 0.25, midi, vel * v * self.r.uniform(0.93, 1.0))

    def melody(self, tr, bar, text, transpose=0, vel=0.9, legato=True):
        """'A4:4 C5:2 r:2 !E5:8' - durations in 16ths, '!' = accent. Legato notes glide on GLIDE instruments."""
        beat = bar * 4.0
        prev = None
        for tok in text.split():
            name, l = tok.split(':')
            d = int(l) * 0.25
            if name == 'r':
                prev = None
                beat += d
                continue
            acc = name.startswith('!')
            name = name.lstrip('!')
            m = note(name) + transpose
            self.add(tr, beat, d * (0.98 if legato else 0.6), m, min(1.0, vel * (1.12 if acc else 1.0)), prev if legato else None)
            prev = m
            beat += d
        return beat

    def chords(self, tr, bar, syms, beats_each=4, center=60, rhythm=None, vel=0.8, notes=4, length=None):
        """Chord track. rhythm = 16-char string per chord span ('x' hit, '-' sustain, '.' rest); None = sustained."""
        prev = None
        beat = bar * 4.0
        for sym in syms:
            v = voicing(sym, center, prev, notes)
            prev = v
            if rhythm is None:
                for m in v:
                    self.add(tr, beat, beats_each * (length or 1.0), m, vel)
            else:
                steps = int(beats_each * 4)
                pat = (rhythm * 8)[:steps]
                i = 0
                while i < steps:
                    if pat[i] in 'xo':
                        j = i + 1
                        while j < steps and pat[j] == '-':
                            j += 1
                        vv = vel * (1.0 if pat[i] == 'x' else 0.7)
                        for m in v:
                            self.add(tr, beat + i * 0.25, (j - i) * 0.25 * 0.9, m, vv)
                        i = j
                    else:
                        i += 1
            beat += beats_each

    def bassline(self, tr, bar, syms, pattern, beats_each=4, octave=2, vel=1.0):
        """pattern chars per 16th: R root, O octave, F fifth, L fifth below, T third, '-' hold, '.' rest."""
        beat = bar * 4.0
        for sym in syms:
            root, iv, bpc = chord(sym)
            base = 12 * (octave + 1) + bpc
            third = 12 * (octave + 1) + (root + iv[1]) % 12
            if third < base:
                third += 12
            fifth = base + 7 if bpc == root else 12 * (octave + 1) + (root + 7) % 12
            steps = int(beats_each * 4)
            pat = (pattern * 8)[:steps]
            i = 0
            while i < steps:
                c = pat[i]
                if c in 'ROFLT':
                    j = i + 1
                    while j < steps and pat[j] == '-':
                        j += 1
                    m = {'R': base, 'O': base + 12, 'F': fifth, 'L': fifth - 12, 'T': third}[c]
                    self.add(tr, beat + i * 0.25, (j - i) * 0.25 * 0.92, m, vel * (1.0 if i % 4 == 0 else 0.85))
                    i = j
                else:
                    i += 1
            beat += beats_each

    def arp(self, tr, bar, syms, pattern, beats_each=4, center=67, vel=0.7, step=0.25, gate=0.8):
        """pattern: chord-tone indices per step (0-9, '.' rest) over a 2-octave chord ladder."""
        beat = bar * 4.0
        prev = None
        for sym in syms:
            v = voicing(sym, center, prev, 3)
            prev = v
            ladder = sorted(set(v + [x + 12 for x in v]))
            steps = int(beats_each / step)
            for i in range(steps):
                c = pattern[i % len(pattern)]
                if c == '.':
                    continue
                m = ladder[int(c) % len(ladder)]
                self.add(tr, beat + i * step, step * gate, m, vel * (1.0 if i % 4 == 0 else 0.8))
            beat += beats_each

    def fx(self, tr, beat, audio):
        self.tracks[tr].fx.append((beat, audio))

    def roll(self, tr, bar, bars=2, vel0=0.3, vel1=1.0):
        """Snare build-up: quarter -> eighth -> sixteenth -> 32nd notes with rising velocity."""
        total = bars * 4
        beat = 0.0
        while beat < total - 1e-6:
            frac = beat / total
            stepb = 1.0 if frac < 0.25 else 0.5 if frac < 0.5 else 0.25 if frac < 0.85 else 0.125
            self.add(tr, bar * 4 + beat, stepb, 0, vel0 + (vel1 - vel0) * frac)
            beat += stepb

    # ------------------------------------------------------------- rendering

    def length_s(self):
        return self.bars * 4 * self.spb

    def render_track(self, tr, n):
        out = np.zeros((n, 2))
        cache = {}
        fn = synth.DRUMS.get(tr.inst) if tr.drum else synth.INSTRUMENTS[tr.inst]
        for (beat, dur, midi, vel, prev) in tr.notes:
            start = secs(self.t(beat, 0.0015 if not tr.drum else 0.001))
            dur_s = dur * self.spb
            vq = round(vel, 2)
            key = (midi, round(dur_s, 3), vq, prev)
            if key not in cache:
                if tr.drum:
                    x = fn(vel=vq, **tr.params)
                elif tr.inst in synth.GLIDE:
                    x = fn(midi, dur_s, vq, prev=prev, **tr.params)
                else:
                    x = fn(midi, dur_s, vq, **tr.params)
                cache[key] = x if x.ndim == 2 else stereo(x, 0.0)
            x = cache[key]
            e = min(n, start + len(x))
            if e > start:
                out[start:e] += x[:e - start]
        for beat, audio in tr.fx:
            start = secs(self.t(beat))
            a = audio if audio.ndim == 2 else stereo(audio)
            e = min(n, start + len(a))
            if e > start:
                out[start:e] += a[:e - start]
        if tr.hp_hz:
            out = hp(out, tr.hp_hz)
        for kind, f0, q, g in tr.eq_bands:
            out = eq(out, kind, f0, q, g)
        if tr.lp_hz:
            out = lp(out, tr.lp_hz)
        if tr.lp_auto:
            pts = [(self.t(b), hz) for b, hz in tr.lp_auto]
            pts = [(0, pts[0][1])] + pts + [(n / SR, pts[-1][1])]
            fc = curve_exp(pts, n)
            if fc.min() < 17000:
                out = tv_filter(out, 'lp', np.minimum(fc, 19000), q=0.9, block=256)
        if tr.vol_auto:
            pts = [(self.t(b), g) for b, g in tr.vol_auto]
            pts = [(0, pts[0][1])] + pts + [(n / SR, pts[-1][1])]
            ts = np.array([p[0] for p in pts]) * SR
            out *= np.interp(np.arange(n), ts, [p[1] for p in pts])[:, None]
        out = stereo(out, tr.pan, tr.width) if (tr.pan or tr.width != 1.0) else out
        if tr.target is not None and np.abs(out).max() > 1e-6:
            out = out * db(tr.target - lufs(out))
        return out * db(tr.gain_db)

    def duck_env(self, n, depth, release_beats=0.5):
        k = self.tracks.get('kick')
        g = np.ones(n)
        if k is None or depth <= 0:
            return g
        R = secs(release_beats * self.spb)
        a = secs(0.004)
        shape = np.concatenate([np.linspace(1, 0, a, endpoint=False) * 0 + 1, (1 - np.linspace(0, 1, R)) ** 2])
        shape = 1 - depth * shape
        for (beat, dur, midi, vel, prev) in k.notes:
            s = secs(self.t(beat)) - a
            e = min(n, s + len(shape))
            if s < 0 or e <= s:
                continue
            g[s:e] = np.minimum(g[s:e], shape[:e - s])
        # smooth the attack edge to avoid clicks
        from scipy.ndimage import uniform_filter1d
        return uniform_filter1d(g, size=secs(0.003))

    def render(self, target_lufs=-16.0, verbose=True):
        tail = 3.0
        n = secs(self.length_s() + tail)
        mix = np.zeros((n, 2))
        drum_bus = np.zeros((n, 2))
        rev_bus = np.zeros((n, 2))
        dly_bus = np.zeros((n, 2))
        stems = {}
        for name, tr in self.tracks.items():
            if not tr.notes and not tr.fx:
                continue
            x = self.render_track(tr, n)
            if tr.sc > 0:
                x *= self.duck_env(n, tr.sc)[:, None]
            stems[name] = x
            if tr.drum:
                drum_bus += x
            else:
                mix += x
            if tr.rev:
                rev_bus += x * tr.rev
            if tr.dly:
                dly_bus += x * tr.dly
        if verbose:
            for name, x in stems.items():
                print('   %-12s %6.1f LUFS' % (name, lufs(x[:secs(self.length_s())]) if np.abs(x).max() > 0 else -99))
        # drum bus: parallel ("New York") compression for punch + a short room for glue
        crushed = compress(drum_bus, threshold_db=-26, ratio=5.0, attack=0.003, release=0.08, makeup_db=8)
        room = convolve_reverb(hp(drum_bus, 200), make_ir(dur=0.8, decay=0.45, seed=55, damp_hz=6000, predelay=0.006),
                               wet=1.0, dry=0.0)[:n]
        mix += drum_bus + crushed * 0.3 + room * 0.12
        rp = self.reverb
        ir = make_ir(dur=rp['dur'], decay=rp['decay'], seed=101, damp_hz=rp['damp_hz'], predelay=0.025,
                     bright_decay=rp['bright_decay'])
        rv = convolve_reverb(hp(rev_bus, 250), ir, wet=1.0, dry=0.0)[:n]
        dsend = hp(dly_bus, 300)
        dl = feedback_delay(dsend, 0.75 * self.spb, feedback=0.38, taps=6, lp_hz=5000, pingpong=True, mix=1.0)[:n] - dsend
        mix = mix + rv * 0.9 + dl * 0.8
        # section dynamics (applied before the master so drops really are louder than verses/breakdowns)
        if self.energy:
            pts = sorted(self.energy)
            ts = np.array([self.t(b) for b, _ in pts]) * SR
            g = np.interp(np.arange(n), ts, [db(v) for _, v in pts])
            mix *= g[:, None]
        # mastering
        mix = hp(mix, 28, 2)
        mix = compress(mix, threshold_db=-12, ratio=1.6, attack=0.015, release=0.2)
        mix = eq(mix, 'lowshelf', 90, 0.7, 1.0)
        mix = eq(mix, 'highshelf', 10000, 0.7, 1.5)
        mix = widen(mix, 1.1)
        if self.loop_bars:
            L = secs(self.loop_bars * 4 * self.spb)
            # normalise/limit the whole render first so the limiter's gain is continuous across the cut,
            # then take the 2nd cycle: reverb/delay tails of the end already flow into the start
            mix = limiter(normalize_lufs(mix[:2 * L], target_lufs, peak_db=-1.3), -1.3)
            mix = mix[L:2 * L].copy()
            # remove any residual step at the wrap point (end -> start) with a 2 ms split ramp
            step = mix[0] - (2 * mix[-1] - mix[-2])
            r = np.linspace(0.0, 1.0, 88)[:, None]
            mix[-88:] += step * 0.5 * r
            mix[:88] -= step * 0.5 * r[::-1]
            return mix
        mix = normalize_lufs(mix, target_lufs, peak_db=-1.3)
        mix = limiter(mix, -1.3)
        e = np.abs(mix).max(axis=1)
        idx = np.nonzero(e > db(-70))[0]
        end = min(n, idx[-1] + secs(0.2)) if len(idx) else n
        mix = mix[:end]
        fo = secs(0.5)
        mix[-fo:] *= np.linspace(1, 0, fo)[:, None]
        return mix
