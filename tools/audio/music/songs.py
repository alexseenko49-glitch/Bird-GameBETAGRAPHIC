"""The BIRD GAME soundtrack: five original compositions rendered through a shared arrangement template.

Each song is a SPEC (tempo, swing, chord progressions, melodies, instrumentation, groove style, section order).
`arrange()` turns a spec into a fully arranged Song: intro / verse / build / drop / breakdown / B-section / outro
with evolving drums, fills, risers, impacts, filter sweeps and instrument changes. All melodies and progressions
below were written for this project.
"""
import numpy as np

import synth
from engine import Song, note

# ============================================================================ groove library

GROOVES = {
    # name: {level: {track: pattern}}
    'house': {
        1: {'hat': 'x.o.x.o.x.o.x.o.', 'shaker': '..x...x...x...x.'},
        2: {'kick': 'x...x...x...x...', 'clap': '....x.......x...', 'hat': 'x.o.x.o.x.o.x.o.', 'shaker': 'gxgxgxgxgxgxgxgx'},
        3: {'kick': 'x...x...x...x...', 'clap': '....x.......x...', 'ohat': '..x...x...x...x.',
            'hat': 'xgogxgogxgogxgog', 'shaker': 'gxgxgxgxgxgxgxgx', 'conga': '...o..g....o.g..'},
    },
    'shuffle': {
        1: {'shaker': 'xgogxgogxgogxgog', 'rim': '.......g........'},
        2: {'kick': 'x.....x...x.....', 'rim': '....x.......x..g', 'shaker': 'xgogxgogxgogxgog', 'hat': '..o...o...o...o.'},
        3: {'kick': 'x.....x...x...g.', 'snare': '....x.......x...', 'rim': '.g.....g.g......', 'shaker': 'xgogxgogxgogxgog',
            'hat': 'x.o.x.o.x.o.x.o.', 'ohat': '..............x.', 'conga': '..o..g....o..o..'},
    },
    'electro': {
        1: {'hat': 'x.x.x.x.x.x.x.x.'},
        2: {'kick': 'x...x...x...x...', 'clap': '....x.......x...', 'hat': 'x.x.x.x.x.x.x.x.', 'ohat': '..x...x...x...x.'},
        3: {'kick': 'x...x...x...x...', 'clap': '....x.......x...', 'snare': '....x..g....x.g.', 'hat': 'xoxoxoxoxoxoxoxo',
            'ohat': '..x...x...x...x.', 'tom': '..............o.'},
    },
    'funk': {
        1: {'hat': 'x.o.x.o.x.o.x.o.', 'conga': '..o...g...o..g..'},
        2: {'kick': 'x.....x...x.....', 'snare': '....x..g....x...', 'hat': 'xgogxgogxgogxgog', 'conga': '..o...g...o..g..'},
        3: {'kick': 'x.....x...x..x..', 'snare': '....x..g.g..x..g', 'clap': '....x.......x...', 'hat': 'xgogxgogxgogxgog',
            'ohat': '......x.......x.', 'conga': '..o..go...o..go.', 'shaker': 'gxgxgxgxgxgxgxgx'},
    },
}

GROOVES.update({
    'snow': {
        1: {'jingle': 'x.o.x.o.x.o.x.o.', 'shaker': '..g...g...g...g.'},
        2: {'kick': 'x.........x.....', 'snap': '....x.......x...', 'jingle': 'gxgxgxgxgxgxgxgx', 'hat': '..o...o...o...o.'},
        3: {'kick': 'x.....x...x.....', 'snare': '....x.......x...', 'clap': '....x.......x...', 'jingle': 'gxgxgxgxgxgxgxgx',
            'hat': 'xgogxgogxgogxgog', 'ohat': '..............x.', 'shaker': '..g...g...g...g.'},
    },
    'organic': {
        1: {'shaker': 'xgogxgogxgogxgog', 'conga': '..o..g.o..o...g.'},
        2: {'kick': 'x.....x...x.....', 'conga': '..o..g.o..o..xg.', 'djembe': 'x..o....x..o.o..', 'shaker': 'xgogxgogxgogxgog',
            'rim': '....x.......x...'},
        3: {'kick': 'x...x...x...x...', 'snare': '....x.......x...', 'conga': '..o..g.o..o..xg.', 'djembe': 'x..o..o.x..o.o.o',
            'shaker': 'xgogxgogxgogxgog', 'hat': 'x.o.x.o.x.o.x.o.', 'ohat': '..x.......x.....'},
    },
    'combat': {
        1: {'taiko': 'x.......x.......', 'hat': 'x.x.x.x.x.x.x.x.'},
        2: {'kick': 'x...x...x...x...', 'taiko': 'x..x..x.x..x..x.', 'snare': '....x.......x...', 'hat': 'xoxoxoxoxoxoxoxo'},
        3: {'kick': 'x...x...x...x.x.', 'taiko': 'x..x..x.x..x.xxx', 'snare': '....x..g....x.gg', 'clap': '....x.......x...',
            'hat': 'xoxoxoxoxoxoxoxo', 'ohat': '..x...x...x...x.'},
    },
    'lounge': {
        1: {'hat': 'x.o.x.o.x.o.x.o.', 'shaker': 'gxgxgxgxgxgxgxgx'},
        2: {'kick': 'x.....x...x.....', 'rim': '....x.......x...', 'hat': 'xgogxgogxgogxgog', 'shaker': 'gxgxgxgxgxgxgxgx'},
        3: {'kick': 'x...x...x...x...', 'clap': '....x.......x...', 'hat': 'xgogxgogxgogxgog', 'ohat': '..x...x...x...x.',
            'shaker': 'gxgxgxgxgxgxgxgx', 'conga': '...o..g....o.g..'},
    },
})

FILL_TRACK = {'electro': 'tom', 'funk': 'tom', 'combat': 'taiko', 'organic': 'djembe'}

FILLS = {
    'snare': 'x.x.xxxx',      # last 2 beats of a phrase
    'tom': 'x.o.x.ox',
    'taiko': 'x.x.xxxx',
    'djembe': 'x.oox.ox',
}


def groove(s, style, level, bar, bars, fill_every=8, skip_last_kick=False):
    if level <= 0:
        return
    pats = GROOVES[style][level]
    for b in range(bars):
        last_of_phrase = fill_every and (b + 1) % fill_every == 0
        for tr, pat in pats.items():
            if tr == 'kick' and skip_last_kick and b == bars - 1:
                s.drums(tr, bar + b, pat[:8] + '........')
                continue
            if last_of_phrase and level >= 3 and tr in ('snare', 'clap'):
                s.drums(tr, bar + b, pat[:8] + '........')
                continue
            s.drums(tr, bar + b, pat)
        if last_of_phrase and level >= 3:
            ftr = FILL_TRACK.get(style, 'snare')
            pat = '........' + FILLS[ftr]
            for i, c in enumerate(pat):
                if c != '.':
                    s.add(ftr, (bar + b) * 4 + i * 0.25, 0.25, 0, (0.55 + 0.4 * (i - 8) / 8) * (1.0 if c == 'x' else 0.75))


# ============================================================================ arrangement template

# mix balance: gated loudness per role (LUFS, before the master); spec 'mix' gain_db is an offset from this
TARGETS = {'taiko': -19, 'jingle': -29, 'snap': -24, 'djembe': -25, 'kick': -14, 'snare': -19, 'clap': -20, 'hat': -27, 'ohat': -27, 'shaker': -30, 'rim': -26, 'conga': -27, 'tom': -22, 'crash': -25, 'fx': -20, 'bass': -15, 'pad': -22, 'chords': -21, 'big': -18, 'verse': -17, 'hook': -15, 'hook2': -21, 'counter': -20, 'arp': -24}


def melody_blocks(s, track, bar, bars, blocks, transpose=0, vel=0.9):
    for k in range(bars // 4):
        blk = blocks[k % len(blocks)]
        tot = sum(int(t.split(':')[1]) for t in blk.split())
        assert tot == 64, 'melody block must be 4 bars (64 sixteenths), got %d: %s' % (tot, blk[:40])
        s.melody(track, bar + 4 * k, blk, transpose, vel)


def prog(p, bars, beats_each=4):
    n = int(bars * 4 / beats_each)
    return [p[i % len(p)] for i in range(n)]


def arrange(spec):
    sp = spec
    s = Song(sp['title'], sp['bpm'], sp.get('swing', 0.0), seed=sp.get('seed', 1))
    style = sp['style']
    mix = sp.get('mix', {})
    kickp = sp.get('kick', {})

    def T(name, inst, **kw):
        kw['gain_db'] = 0.0
        kw['target'] = TARGETS[name]
        if name in sp.get('drum_params', {}):
            kw['params'] = sp['drum_params'][name]
        kw.update(mix.get(name, {}))   # gain_db in a spec's mix = offset (dB) from the role target
        return s.track(name, inst, **kw)

    # drums
    T('kick', 'kick', drum=True, gain_db=-3, params=kickp)
    T('snare', 'snare', drum=True, gain_db=-9, rev=0.12, params=sp.get('snare', {}))
    T('clap', 'clap', drum=True, gain_db=-9, rev=0.18, pan=0.0)
    T('hat', 'hat', drum=True, gain_db=-15, pan=0.25, hp_hz=6000)
    T('ohat', 'ohat', drum=True, gain_db=-17, pan=-0.2, hp_hz=6000, rev=0.05)
    T('shaker', 'shaker', drum=True, gain_db=-19, pan=-0.35)
    T('rim', 'rim', drum=True, gain_db=-16, pan=0.3, rev=0.15)
    T('conga', 'conga', drum=True, gain_db=-15, pan=0.4, rev=0.1)
    T('tom', 'tom', drum=True, gain_db=-10, pan=-0.1, rev=0.1)
    T('crash', 'crash', drum=True, gain_db=-15, pan=0.1, rev=0.1)
    T('taiko', 'taiko', drum=True, rev=0.15)
    T('jingle', 'jingle', drum=True, pan=0.3, hp_hz=3000, rev=0.1)
    T('snap', 'snap', drum=True, pan=-0.1, rev=0.2)
    T('djembe', 'djembe', drum=True, pan=-0.3, rev=0.1)
    T('fx', 'pad', gain_db=-9, rev=0.25)  # holds pre-rendered risers/impacts
    # tonal
    T('bass', sp.get('bass_inst', 'bass'), gain_db=-5, sc=0.45, hp_hz=30, params=sp.get('bass_params', {}))
    T('pad', sp.get('pad_inst', 'pad'), gain_db=-15, rev=0.35, sc=0.35, width=1.2, params=sp.get('pad_params', {}))
    T('chords', sp.get('chord_inst', 'pluck'), gain_db=-12, rev=0.2, dly=0.12, sc=0.3, hp_hz=180,
      params=sp.get('chord_params', {}))
    T('big', sp.get('drop_chord_inst', 'supersaw'), gain_db=-13, rev=0.22, sc=0.65, hp_hz=200, width=1.3,
      params=sp.get('drop_chord_params', {}))
    T('verse', sp['verse_inst'], gain_db=-9, rev=0.22, dly=0.2, pan=0.0, params=sp.get('verse_params', {}))
    T('hook', sp['hook_inst'], gain_db=-8, rev=0.2, dly=0.18, params=sp.get('hook_params', {}))
    T('hook2', sp.get('hook2_inst', 'vox'), gain_db=-13, rev=0.25, dly=0.15, pan=0.0, params=sp.get('hook2_params', {}))
    T('counter', sp.get('counter_inst', 'bell'), gain_db=-14, rev=0.3, dly=0.2, pan=-0.2, params=sp.get('counter_params', {}))
    T('arp', sp.get('arp_inst', 'arp'), gain_db=-17, rev=0.15, dly=0.25, pan=0.25, sc=0.3, hp_hz=250,
      params=sp.get('arp_params', {}))

    P = sp['prog']
    M = sp['mel']
    arp_pat = sp.get('arp_pattern', '0123210321302312')
    h2t = sp.get('hook2_transpose', 0)

    def drop_fx(bar):
        s.fx('fx', bar * 4, synth.impact(seed=bar))
        s.add('crash', bar * 4, 1, 0, 1.0)

    def build_fx(bar, bars):
        s.fx('fx', bar * 4, synth.riser(bars * 4 * s.spb, seed=bar) * 0.9)
        rc = 2 * s.spb
        s.fx('fx', (bar + bars) * 4 - 2, synth.reverse_crash(rc, seed=bar) * 0.7)

    s.reverb.update(sp.get('reverb', {}))
    E = dict(ENERGY)
    E.update(sp.get('energy', {}))
    sections = list(sp['sections'])
    if sp.get('loop'):
        s.loop_bars = sum(b for _, b in sections)
        sections = sections * 2
    for (kind, bars) in sections:
        bar = s.section(kind, bars)
        b0, b1 = bar * 4, (bar + bars) * 4 - 0.25
        if kind == 'build':
            s.energy += [(b0, E['build0']), (b1, E['build'])]
        elif kind == 'outro':
            s.energy += [(b0, E['outro']), (b1, E['outro'] - 6)]
        else:
            s.energy += [(b0, E[kind]), (b1, E[kind])]
        if kind == 'intro':
            s.chords('pad', bar, prog(P['verse'], bars), 4, center=62)
            s.tracks['pad'].lp_auto += [(bar * 4, 350), ((bar + bars) * 4, 4000)]
            s.arp('arp', bar + bars // 2, prog(P['verse'], bars // 2), arp_pat, center=sp.get('arp_center', 69), vel=0.55)
            s.tracks['arp'].lp_auto += [((bar + bars // 2) * 4, 600), ((bar + bars) * 4, 9000)]
            groove(s, style, 1, bar + bars // 2, bars // 2, 0)
            if bars >= 8:
                melody_blocks(s, 'verse', bar + 4, 4, M['intro'] if 'intro' in M else M['verse'][:1], vel=0.7)
            s.fx('fx', (bar + bars - 2) * 4, synth.riser(2 * 4 * s.spb, seed=7) * 0.6)
        elif kind == 'verse':
            s.chords('chords', bar, prog(P['verse'], bars), 4, center=sp.get('chord_center', 64),
                     rhythm=sp.get('verse_rhythm', 'x..x..x...x..x..'), vel=0.75)
            s.chords('pad', bar, prog(P['verse'], bars), 4, center=60, vel=0.6)
            s.bassline('bass', bar, prog(P['verse'], bars), sp['bass_verse'], octave=sp.get('bass_oct', 2))
            groove(s, style, 2, bar, bars)
            melody_blocks(s, 'verse', bar, bars, M['verse'])
            s.add('crash', bar * 4, 1, 0, 0.7)
        elif kind == 'build':
            ch = prog(P['drop'], bars)
            s.chords('chords', bar, ch, 4, center=sp.get('chord_center', 64), rhythm='x.x.x.x.x.x.x.x.', vel=0.7)
            s.tracks['chords'].lp_auto += [(bar * 4, 500), ((bar + bars) * 4 - 0.5, 9000), ((bar + bars) * 4, 18000)]
            s.chords('pad', bar, ch, 4, center=60, vel=0.7)
            s.bassline('bass', bar, ch[:-1], 'R.......R.......', octave=sp.get('bass_oct', 2))
            for b in range(bars):
                pat = 'x...x...x...x...' if b < bars - 2 else 'x.x.x.x.x.x.x.x.'
                if b == bars - 1:
                    pat = 'x.x.x.x.x.x.....'
                s.drums('kick', bar + b, pat, vel=0.9)
                s.drums('hat', bar + b, 'x.x.x.x.x.x.x.x.' if b < bars / 2 else 'xxxxxxxxxxxxxxxx', vel=0.8)
            s.roll('snare', bar + bars // 2, bars - bars // 2)
            build_fx(bar + bars // 2, bars - bars // 2)
            if 'build' in M:
                melody_blocks(s, 'verse', bar, bars, M['build'], vel=0.8)
        elif kind in ('drop', 'drop2'):
            ch = prog(P['drop'], bars)
            drop_fx(bar)
            s.chords('big', bar, ch, 4, center=sp.get('big_center', 62), rhythm=sp.get('drop_rhythm'), vel=0.85, notes=4)
            s.bassline('bass', bar, ch, sp['bass_drop'], octave=sp.get('bass_oct', 2))
            groove(s, style, 3, bar, bars)
            melody_blocks(s, 'hook', bar, bars, M['hook'])
            melody_blocks(s, 'hook2', bar, bars, M['hook'], transpose=h2t, vel=0.8)
            s.arp('arp', bar, ch, arp_pat, center=sp.get('arp_center', 69), vel=0.6)
            if kind == 'drop2' and 'counter' in M:
                melody_blocks(s, 'counter', bar + bars // 2, bars // 2, M['counter'], vel=0.75)
            for k in range(0, bars, 8):
                if k:
                    s.add('crash', (bar + k) * 4, 1, 0, 0.8)
        elif kind == 'break':
            ch = prog(P['drop'], bars)
            s.fx('fx', bar * 4, synth.downlifter(2 * 4 * s.spb, seed=bar) * 0.6)
            s.add('crash', bar * 4, 1, 0, 0.8)
            s.chords('pad', bar, ch, 4, center=62, vel=0.85)
            s.tracks['pad'].lp_auto += [(bar * 4, 1200), ((bar + bars) * 4 - 4, 2500), ((bar + bars) * 4, 6000)]
            s.chords('chords', bar, ch, 4, center=sp.get('chord_center', 64), rhythm='x-------x-------', vel=0.55)
            melody_blocks(s, 'counter', bar, bars, M.get('break', M['hook']), vel=0.7)
            groove(s, style, 1, bar + bars // 2, bars // 2, 0)
            s.fx('fx', (bar + bars - 2) * 4, synth.riser(2 * 4 * s.spb, seed=bar + 1) * 0.7)
        elif kind == 'bsec':
            ch = prog(P['bsec'], bars)
            s.add('crash', bar * 4, 1, 0, 0.8)
            s.chords('chords', bar, ch, 4, center=sp.get('chord_center', 64), rhythm=sp.get('bsec_rhythm', '..x-..x-..x-..x-'), vel=0.7)
            s.chords('pad', bar, ch, 4, center=60, vel=0.7)
            s.bassline('bass', bar, ch, sp['bass_bsec'], octave=sp.get('bass_oct', 2))
            groove(s, style, 2 if bars <= 8 else 3, bar, bars)
            melody_blocks(s, sp.get('bsec_track', 'counter'), bar, bars, M['bsec'], vel=0.85)
            s.arp('arp', bar + bars // 2, prog(P['bsec'], bars // 2), arp_pat[::-1], center=sp.get('arp_center', 69), vel=0.5)
        elif kind == 'outro':
            ch = prog(P['verse'], bars - 2) + [P['verse'][0]] * 2
            s.chords('pad', bar, ch, 4, center=62, vel=0.75)
            s.tracks['pad'].lp_auto += [(bar * 4, 4000), ((bar + bars) * 4, 500)]
            s.chords('chords', bar, ch[:bars - 2], 4, center=sp.get('chord_center', 64),
                     rhythm=sp.get('verse_rhythm', 'x..x..x...x..x..'), vel=0.6)
            s.bassline('bass', bar, ch[:bars // 2], sp['bass_verse'], octave=sp.get('bass_oct', 2))
            groove(s, style, 2, bar, bars // 2, 0)
            groove(s, style, 1, bar + bars // 2, bars // 2 - 2, 0)
            melody_blocks(s, 'verse', bar, 4, M.get('outro', M['verse'][:1]), vel=0.7)
            s.add('crash', bar * 4, 1, 0, 0.6)
            last = voicing_root(P['verse'][0])
            s.add('counter', (bar + bars - 2) * 4, 4, last + 12, 0.6)
    return s


ENERGY = {'intro': -5, 'verse': -2.5, 'build0': -3.5, 'build': 0, 'drop': 0, 'drop2': 0.5, 'break': -6, 'bsec': -2,
          'outro': -3}


def voicing_root(sym):
    from engine import chord
    root, _, _ = chord(sym)
    return 60 + root


# ============================================================================ the songs

MAIN_MENU = dict(
    title='Wings of Morning (main menu)', bpm=120, swing=0.06, seed=101, style='house',
    prog={'verse': ['Bm7', 'G', 'D', 'A/C#'], 'drop': ['G', 'A', 'F#m', 'Bm'], 'bsec': ['Em7', 'G', 'D/F#', 'Asus4']},
    mel={
        'intro': ['r:16 r:16 r:4 F#5:2 A5:2 B5:6 A5:2 E5:8 r:8'],
        'verse': ['r:4 F#4:2 A4:2 B4:6 A4:2 G4:4 r:2 B4:2 D5:4 B4:4 A4:6 F#4:2 D4:4 E4:2 F#4:2 E4:8 r:4 C#4:2 E4:2',
                  'r:4 F#4:2 A4:2 B4:6 D5:2 D5:4 r:2 B4:2 G4:4 B4:4 A4:6 F#4:2 D4:4 E4:2 F#4:2 E4:4 F#4:2 A4:2 C#5:8'],
        'hook': ['B4:2 A4:2 B4:2 D5:4 B4:2 A4:2 G4:2 A4:2 C#5:2 E5:4 D5:2 C#5:2 A4:4 F#5:3 E5:3 C#5:2 A4:4 C#5:2 E5:2 D5:4 C#5:2 B4:6 r:4',
                 'B4:2 A4:2 B4:2 D5:4 B4:2 D5:2 E5:2 F#5:4 E5:2 C#5:2 E5:4 A5:4 F#5:2 E5:2 C#5:2 E5:2 F#5:4 E5:2 C#5:2 B4:8 r:4 A4:2 C#5:2'],
        'counter': ['D6:8 C#6:8 E6:8 D6:4 C#6:4 C#6:8 A5:8 B5:12 r:4'],
        'bsec': ['E5:2 G5:2 B5:4 A5:2 G5:2 F#5:4 G5:4 D5:2 B4:2 D5:8 F#5:2 A5:2 D6:4 C#6:2 A5:2 F#5:4 E5:8 r:2 E5:2 F#5:2 G5:2'],
        'break': ['B5:8 D6:8 C#6:8 E6:8 C#6:8 A5:8 B5:16'],
        'outro': ['r:4 F#5:2 A5:2 B5:6 A5:2 G5:4 r:2 B5:2 D6:4 B5:4 A5:12 F#5:4 D5:16'],
    },
    verse_inst='whistle', hook_inst='whistle', hook2_inst='vox', hook2_transpose=-12, counter_inst='bell',
    chord_inst='pluck', drop_chord_inst='supersaw', drop_rhythm=None,
    bass_verse='R..R..R.R..O..R.', bass_drop='R.RO.RO.R.RO.RO.', bass_bsec='R...R.F.R...R.O.',
    arp_pattern='0124210421042142', arp_center=66,
    mix={'hook': {'gain_db': 0.5}},
    sections=[('intro', 8), ('verse', 16), ('build', 8), ('drop', 16), ('break', 8), ('bsec', 16), ('build', 8),
              ('drop2', 16), ('outro', 8)],
)

FOREST_VALLEY_1 = dict(
    title='Canopy Run (gameplay 1)', bpm=124, swing=0.04, seed=202, style='house',
    prog={'verse': ['Am7', 'Dm7', 'Fmaj7', 'E7sus4'], 'drop': ['F', 'G', 'Em', 'Am'], 'bsec': ['Dm7', 'Em7', 'Fmaj7', 'G']},
    mel={
        'verse': ['E5:2 r:2 C5:2 D5:2 E5:4 G5:2 E5:2 D5:6 C5:2 A4:4 r:4 C5:2 E5:2 A5:4 G5:2 E5:2 C5:4 B4:8 G#4:4 r:4',
                  'E5:2 r:2 C5:2 D5:2 E5:4 A5:2 G5:2 F5:6 E5:2 D5:4 r:4 C5:2 E5:2 A5:4 B5:2 A5:2 E5:4 B4:4 D5:4 E5:8'],
        'hook': ['A4:2 C5:2 A4:2 F5:4 E5:2 C5:2 A4:2 B4:2 D5:2 G5:4 F5:2 E5:2 D5:4 E5:3 B4:3 E5:2 G5:4 B5:2 G5:2 A5:6 G5:2 E5:4 r:4',
                 'A4:2 C5:2 A4:2 F5:4 E5:2 C5:2 A4:2 B4:2 D5:2 G5:4 F5:2 E5:2 D5:4 E5:3 B4:3 E5:2 G5:4 B5:2 G5:2 A5:4 C6:2 B5:2 A5:8'],
        'counter': ['C6:4 A5:4 F5:8 D6:4 B5:4 G5:8 B5:4 G5:4 E5:8 E5:4 A5:4 C6:8'],
        'bsec': ['F5:4 A5:4 D5:8 G5:4 B5:4 E5:8 A5:4 C6:4 E6:4 C6:4 B5:8 D6:4 B5:4',
                 'F5:4 A5:4 D5:8 G5:4 B5:4 E5:8 A5:4 C6:4 E6:4 G6:4 F6:8 D6:4 B5:4'],
        'break': ['A5:8 C6:8 B5:8 D6:8 B5:8 G5:8 A5:16'],
    },
    verse_inst='pluck', verse_params={'bright': 0.7, 'decay': 1.2}, hook_inst='vox', hook_params={'vowel': 'ah'},
    hook2_inst='pluck', hook2_transpose=12, hook2_params={'bright': 0.8}, counter_inst='bell',
    chord_inst='epiano', chord_params={'index': 1.8}, drop_chord_inst='supersaw', drop_rhythm='..x-..x-..x-..x-',
    bass_verse='R.R..RO.R.R..FR.', bass_drop='ROROROROROROROFO', bass_bsec='R..R..R.R..R.FO.',
    arp_pattern='02130213', arp_center=69, verse_rhythm='x..x..x...x..x..',
    mix={'hook': {'gain_db': -1}, 'hook2': {'gain_db': -2}, 'big': {'gain_db': -1}},
    sections=[('intro', 8), ('verse', 16), ('build', 8), ('drop', 16), ('break', 8), ('bsec', 16), ('build', 4),
              ('drop2', 16), ('outro', 8)],
)

FOREST_VALLEY_2 = dict(
    title='Frozen Lake Shuffle (gameplay 2)', bpm=118, swing=0.16, seed=303, style='shuffle',
    prog={'verse': ['F#m9', 'Dmaj7', 'Bm7', 'C#7'], 'drop': ['D', 'E', 'C#m', 'F#m'], 'bsec': ['Bm7', 'E', 'Amaj7', 'C#7']},
    mel={
        'verse': ['C#5:2 E5:2 G#5:4 F#5:2 E5:2 C#5:4 A4:4 C#5:2 F#5:2 E5:8 D5:2 F#5:2 A5:4 G#5:2 F#5:2 D5:4 G#4:4 B4:2 C#5:2 F5:4 G#5:4',
                  'C#5:2 E5:2 G#5:4 F#5:2 E5:2 C#5:4 A4:4 C#5:2 E5:2 F#5:8 D5:2 F#5:2 B5:4 A5:2 F#5:2 D5:4 C#5:8 r:8'],
        'hook': ['F#5:2 A5:2 F#5:2 E5:2 D5:4 A4:4 G#4:2 B4:2 E5:4 D5:2 C#5:2 B4:4 C#5:3 E5:3 G#5:2 F#5:4 E5:4 F#5:8 r:4 C#5:2 E5:2',
                 'F#5:2 A5:2 F#5:2 E5:2 D5:4 A5:4 G#5:2 B5:2 G#5:4 E5:2 C#5:2 B4:4 C#5:3 E5:3 G#5:2 B5:4 A5:4 F#5:12 r:4'],
        'counter': ['A5:8 F#5:8 B5:8 G#5:8 G#5:8 E5:8 C#6:16'],
        'bsec': ['D5:4 F#5:4 A5:6 B5:2 G#5:8 E5:8 C#5:4 E5:4 G#5:6 A5:2 F5:8 G#5:8'],
        'break': ['F#5:16 E5:16 E5:8 G#5:8 F#5:16'],
    },
    verse_inst='bell', verse_params={'ratio': 3.5, 'index': 2.0, 'decay': 1.6}, hook_inst='whistle',
    hook2_inst='epiano', hook2_transpose=0, counter_inst='bell', counter_params={'ratio': 2.0, 'decay': 3.0},
    chord_inst='epiano', chord_params={'index': 1.5, 'decay': 2.2}, chord_center=62,
    drop_chord_inst='pad', drop_chord_params={'cutoff': 2600, 'attack': 0.05, 'detune': 0.1},
    drop_rhythm='x--x--x---x--x--', verse_rhythm='x-.x-.x--.x-.x-.', bsec_rhythm='x-.x-.x--.x-.x-.',
    bass_verse='R.....RO..R...F.', bass_drop='R..R..R...R..O..', bass_bsec='R.....R...F...O.',
    bass_params={'cutoff': 300, 'mid': 0.35}, kick={'decay': 0.5, 'hi': 140},
    arp_pattern='0.2.1.3.2.4.3.1.', arp_inst='pluck', arp_params={'bright': 0.5}, arp_center=73,
    mix={'hook2': {'gain_db': -2}, 'big': {'sc': 0.4}, 'pad': {'gain_db': 1}},
    sections=[('intro', 8), ('verse', 16), ('build', 4), ('drop', 16), ('break', 8), ('bsec', 16), ('drop2', 16),
              ('outro', 8)],
)

FOREST_VALLEY_3 = dict(
    title='Open Plains Groove (gameplay 3)', bpm=128, swing=0.0, seed=404, style='electro',
    prog={'verse': ['Em', 'C', 'G', 'D'], 'drop': ['C', 'D', 'Bm', 'Em'], 'bsec': ['Am7', 'Bm7', 'Cmaj7', 'D']},
    mel={
        'verse': ['E4:2 r:2 E4:2 G4:2 B4:2 r:2 A4:2 G4:2 E4:2 r:2 E4:2 G4:2 C5:4 B4:2 G4:2 D4:2 r:2 D4:2 G4:2 B4:2 r:2 D5:2 B4:2 A4:4 F#4:4 D4:4 F#4:4',
                  'E4:2 r:2 E4:2 G4:2 B4:2 r:2 A4:2 G4:2 E4:2 r:2 E4:2 G4:2 C5:4 E5:2 C5:2 D5:2 r:2 B4:2 G4:2 D5:4 E5:2 F#5:2 A5:4 F#5:4 D5:8'],
        'hook': ['E5:2 G5:2 E5:2 C5:2 G5:4 E5:2 G5:2 F#5:2 A5:2 F#5:2 D5:2 A5:4 F#5:2 A5:2 B5:4 A5:2 F#5:2 D5:4 F#5:2 A5:2 G5:6 F#5:2 E5:8',
                 'E5:2 G5:2 E5:2 C5:2 G5:4 E5:2 G5:2 F#5:2 A5:2 F#5:2 D5:2 A5:4 B5:2 C6:2 D6:4 B5:2 A5:2 F#5:4 D5:2 F#5:2 E5:16'],
        'counter': ['G5:8 E5:8 A5:8 F#5:8 F#5:8 D5:8 B4:16'],
        'bsec': ['C5:2 E5:2 A5:4 G5:4 E5:4 D5:2 F#5:2 B5:4 A5:4 F#5:4 E5:2 G5:2 C6:4 B5:4 G5:4 A5:8 F#5:4 D5:4'],
        'break': ['E5:8 G5:8 F#5:8 A5:8 F#5:8 D5:8 E5:16'],
    },
    verse_inst='arp', verse_params={'cutoff': 1200, 'decay': 0.15}, hook_inst='lead', hook_params={'cutoff': 4200},
    hook2_inst='supersaw', hook2_transpose=0, hook2_params={'voices': 5, 'cutoff': 3000, 'release': 0.15},
    counter_inst='bell', chord_inst='pluck', chord_params={'bright': 0.5}, drop_chord_inst='supersaw',
    drop_rhythm='x-.x-.x-.x-.x-x-', verse_rhythm='x.x...x.x...x.x.',
    bass_inst='reese', bass_verse='R.RR.RR.R.RR.RO.', bass_drop='.RRO.RRO.RRO.RRO', bass_bsec='R.R.R.R.R.R.R.O.',
    bass_params={'cutoff': 700}, kick={'hi': 180, 'decay': 0.38, 'drive': 2.0},
    arp_pattern='0124', arp_center=64,
    mix={'hook2': {'gain_db': -2}, 'bass': {'gain_db': 0.5}},
    sections=[('intro', 8), ('verse', 16), ('build', 8), ('drop', 16), ('break', 8), ('bsec', 16), ('build', 8),
              ('drop2', 16), ('outro', 8)],
)

SHOP = dict(
    title='Shiny Things (shop)', bpm=122, swing=0.12, seed=505, style='funk',
    prog={'verse': ['Cmaj7', 'Am7', 'Dm7', 'G7'], 'drop': ['F', 'G', 'Em7', 'Am7'], 'bsec': ['Fmaj7', 'Em7', 'Dm7', 'G7sus4']},
    mel={
        'verse': ['E5:2 G5:2 r:2 B5:2 A5:2 G5:2 E5:4 C5:2 E5:2 r:2 G5:2 A5:4 G5:4 F5:2 A5:2 r:2 C6:2 A5:2 F5:2 D5:4 B4:4 D5:2 F5:2 G5:8',
                  'E5:2 G5:2 r:2 B5:2 A5:2 G5:2 E5:4 C5:2 E5:2 r:2 A5:2 C6:4 A5:4 F5:2 A5:2 r:2 D6:2 C6:2 A5:2 F5:4 G5:4 B5:2 D6:2 C6:8'],
        'hook': ['C5:2 D5:2 F5:2 A5:4 G5:2 F5:2 D5:2 D5:2 E5:2 G5:2 B5:4 A5:2 G5:2 E5:2 E5:4 G5:2 B5:2 D6:4 B5:2 G5:2 A5:6 G5:2 E5:2 C5:2 A4:4'],
        'counter': ['A5:8 C6:8 B5:8 D6:8 G5:8 B5:8 C6:16'],
        'bsec': ['A5:4 C6:2 A5:2 F5:4 E5:4 G5:4 B5:2 G5:2 E5:8 F5:4 A5:2 F5:2 D5:4 C5:4 B4:4 D5:4 F5:4 G5:4'],
        'break': ['C6:16 B5:16 G5:16 A5:16'],
    },
    verse_inst='epiano', verse_params={'index': 2.6}, hook_inst='bell', hook_params={'ratio': 3.0, 'index': 2.0, 'decay': 1.2},
    hook2_inst='whistle', hook2_transpose=0, counter_inst='vox', counter_params={'vowel': 'oo'},
    chord_inst='organ', chord_center=60, drop_chord_inst='epiano', drop_chord_params={'index': 1.4},
    drop_rhythm='x..x..x...x.x...', verse_rhythm='x..x.x..x..x.x..', bsec_rhythm='x..x.x..x..x.x..',
    bass_verse='R..R.O.R..F.R.OR', bass_drop='R..RO..R.R.OR..F', bass_bsec='R.R..R.OR..RF.O.',
    bass_params={'kind': 'square', 'cutoff': 500, 'env_amt': 4.0}, kick={'decay': 0.35},
    arp_pattern='0213', arp_inst='bell', arp_params={'ratio': 4.0, 'index': 1.0, 'decay': 0.6}, arp_center=79,
    mix={'chords': {'gain_db': -2}, 'big': {'gain_db': 1, 'sc': 0.3}, 'hook2': {'gain_db': -1}, 'arp': {'gain_db': -2}},
    sections=[('intro', 4), ('verse', 16), ('drop', 16), ('break', 8), ('verse', 8), ('bsec', 8), ('drop2', 16),
              ('outro', 8)],
)

SONGS = {'main_menu': MAIN_MENU, 'forest_valley_1': FOREST_VALLEY_1, 'forest_valley_2': FOREST_VALLEY_2,
         'forest_valley_3': FOREST_VALLEY_3, 'shop': SHOP}


# ============================================================================ Phase 2 (0.2 BETA FULL)
# Snowy Fall: crisp, airy - celesta/glockenspiel, bright plucks, flute, choir, sleigh-bell jingles, big bright hall.
# Endless Forest: lush, organic - marimba, kalimba, flutes/clarinet, strings, hand percussion, warm wooden room.

SNOWY_FALL_1 = dict(
    title='Crystal Pines (Snowy Fall 1)', bpm=112, swing=0.08, seed=611, style='snow',
    prog={'verse': ['C#m7', 'A', 'E', 'B'], 'drop': ['A', 'B', 'G#m', 'C#m'], 'bsec': ['F#m7', 'A', 'E/G#', 'B']},
    mel={
        'verse': ['G#5:2 B5:2 C#6:4 B5:2 G#5:2 E5:4 C#5:4 E5:2 A5:2 G#5:8 B4:2 E5:2 G#5:4 F#5:2 E5:2 B4:4 D#5:6 F#5:2 B5:8',
                  'G#5:2 B5:2 C#6:4 B5:2 G#5:2 E5:4 C#5:4 E5:2 A5:2 G#5:8 B4:2 E5:2 G#5:4 B5:2 G#5:2 E5:4 F#5:8 r:4 D#5:2 F#5:2'],
        'hook': ['C#6:2 B5:2 A5:2 E5:2 A5:4 B5:2 C#6:2 D#6:4 C#6:2 B5:2 F#5:4 B5:4 B5:2 G#5:2 D#5:2 G#5:2 B5:4 C#6:2 D#6:2 E6:6 D#6:2 C#6:8',
                 'C#6:2 B5:2 A5:2 E5:2 A5:4 B5:2 C#6:2 D#6:4 C#6:2 B5:2 F#5:4 B5:4 B5:2 G#5:2 D#5:2 G#5:2 B5:4 E6:2 D#6:2 C#6:12 r:4'],
        'counter': ['E6:8 D#6:8 F#6:8 B5:8 D#6:8 B5:8 C#6:16'],
        'bsec': ['A5:4 F#5:4 C#5:4 E5:4 C#6:4 A5:4 E5:8 B5:4 G#5:4 E5:2 F#5:2 G#5:4 F#5:8 D#5:4 B4:4'],
        'break': ['C#6:16 B5:16 B5:8 D#6:8 C#6:16'],
    },
    verse_inst='celesta', hook_inst='pluck', hook_params={'bright': 0.9, 'decay': 1.4}, hook2_inst='flute',
    hook2_transpose=-12, counter_inst='choir', pad_inst='choir', arp_inst='celesta', arp_params={'decay': 0.8},
    chord_inst='pluck', chord_params={'bright': 0.75, 'decay': 1.0}, drop_chord_inst='strings',
    drop_chord_params={'cutoff': 4200, 'attack': 0.05}, drop_rhythm=None, verse_rhythm='x..x..x...x..x..',
    bass_verse='R.......R..O..R.', bass_drop='R..R..R.R..R..O.', bass_bsec='R.....R...F...O.',
    bass_params={'cutoff': 350, 'mid': 0.3}, kick={'decay': 0.45, 'hi': 150},
    arp_pattern='0.24.1.30.24.3.1', arp_center=81, reverb={'dur': 4.0, 'decay': 3.2, 'damp_hz': 9000, 'bright_decay': 0.7},
    mix={'hook2': {'gain_db': -1}, 'arp': {'gain_db': 1}, 'counter': {'gain_db': 1}},
    sections=[('intro', 8), ('verse', 16), ('build', 8), ('drop', 16), ('break', 8), ('bsec', 16), ('build', 4),
              ('drop2', 16), ('outro', 8)],
)

SNOWY_FALL_2 = dict(
    title='Frostlight (Snowy Fall 2)', bpm=120, swing=0.2, seed=622, style='snow',
    prog={'verse': ['Bm9', 'Gmaj7', 'Em7', 'F#sus4'], 'drop': ['G', 'D/F#', 'Em', 'F#'], 'bsec': ['D', 'A/C#', 'Bm', 'G']},
    mel={
        'verse': ['F#5:3 D5:3 C#5:2 B4:4 D5:4 F#5:3 D5:3 B4:2 A4:4 B4:4 G4:2 B4:2 D5:2 E5:2 G5:4 F#5:2 E5:2 C#5:8 B4:4 C#5:4',
                  'F#5:3 D5:3 C#5:2 B4:4 D5:4 F#5:3 D5:3 B4:2 A4:4 B4:4 G4:2 B4:2 D5:2 E5:2 G5:4 A5:2 B5:2 F#5:12 r:4'],
        'hook': ['B5:4 A5:2 G5:2 D5:4 G5:2 A5:2 A5:4 F#5:2 D5:2 A4:4 D5:2 F#5:2 G5:3 F#5:3 E5:2 B4:4 E5:2 G5:2 F#5:6 E5:2 C#5:4 A#4:4',
                 'B5:4 A5:2 G5:2 D5:4 G5:2 A5:2 A5:4 F#5:2 D5:2 A4:4 D5:2 F#5:2 G5:3 F#5:3 E5:2 B4:4 E5:2 G5:2 F#5:12 r:4'],
        'counter': ['D6:8 B5:8 C#6:8 A5:8 B5:8 G5:8 A#5:16'],
        'bsec': ['F#5:2 A5:2 D6:4 C#6:2 A5:2 F#5:4 E5:2 A5:2 C#6:4 B5:2 A5:2 E5:4 D5:2 F#5:2 B5:4 A5:2 F#5:2 D5:4 B4:4 D5:4 G5:8'],
        'break': ['B5:16 A5:16 G5:16 F#5:16'],
    },
    verse_inst='pluck', verse_params={'bright': 0.85, 'decay': 1.2}, hook_inst='flute', hook2_inst='celesta',
    hook2_transpose=12, counter_inst='celesta', pad_inst='strings', pad_params={'cutoff': 1800, 'attack': 0.4},
    chord_inst='felt_piano', chord_center=62, drop_chord_inst='pad', drop_chord_params={'cutoff': 3000, 'detune': 0.1},
    drop_rhythm='x--x--x---x--x--', verse_rhythm='x-.x-.x--.x-.x-.', bsec_rhythm='x..x..x...x..x..',
    bass_verse='R.....RO..R...F.', bass_drop='R..R..R...R..O..', bass_bsec='R.....R...F...O.',
    bass_params={'cutoff': 320, 'mid': 0.35}, kick={'decay': 0.5, 'hi': 140},
    arp_inst='celesta', arp_params={'decay': 0.6}, arp_pattern='0213', arp_center=78,
    reverb={'dur': 4.0, 'decay': 3.0, 'damp_hz': 9000, 'bright_decay': 0.7},
    mix={'hook2': {'gain_db': -3}, 'chords': {'gain_db': 1}},
    sections=[('intro', 8), ('verse', 16), ('build', 4), ('drop', 16), ('break', 8), ('bsec', 16), ('drop2', 16),
              ('outro', 8)],
)

ENDLESS_FOREST_1 = dict(
    title='Canopy of Ages (Endless Forest 1)', bpm=116, swing=0.1, seed=733, style='organic',
    prog={'verse': ['G', 'F', 'C', 'G'], 'drop': ['Em', 'C', 'G', 'D'], 'bsec': ['Am7', 'Bm7', 'C', 'D']},
    mel={
        'verse': ['D5:2 B4:2 G4:2 B4:2 D5:4 G5:4 F5:2 C5:2 A4:2 C5:2 F5:4 A5:4 G5:2 E5:2 C5:2 E5:2 G5:2 A5:2 G5:2 E5:2 D5:8 B4:4 G4:4',
                  'D5:2 B4:2 G4:2 B4:2 D5:4 G5:4 F5:2 C5:2 A4:2 C5:2 F5:4 A5:4 G5:2 E5:2 C5:2 E5:2 G5:2 A5:2 G5:2 E5:2 D5:4 E5:2 F5:2 G5:8'],
        'hook': ['B5:4 G5:2 E5:2 B5:4 C6:2 B5:2 A5:4 G5:2 E5:2 C5:4 E5:4 D5:2 G5:2 B5:4 A5:2 G5:2 D5:4 F#5:6 G5:2 A5:8',
                 'B5:4 G5:2 E5:2 B5:4 C6:2 B5:2 A5:4 G5:2 E5:2 C5:4 E5:4 D5:2 G5:2 B5:4 D6:2 B5:2 G5:4 A5:6 F#5:2 G5:8'],
        'counter': ['G4:8 E4:8 E4:8 G4:8 B4:8 G4:8 A4:16'],
        'bsec': ['C5:4 E5:4 A5:4 G5:4 D5:4 F#5:4 B5:4 A5:4 E5:4 G5:4 C6:4 B5:4 A5:8 F#5:4 D5:4'],
        'break': ['B5:16 C6:16 B5:8 G5:8 A5:16'],
    },
    verse_inst='marimba', hook_inst='flute', hook2_inst='kalimba', hook2_transpose=0, counter_inst='clarinet',
    pad_inst='strings', chord_inst='kalimba', chord_params={'decay': 1.0}, drop_chord_inst='strings',
    drop_chord_params={'cutoff': 3000, 'attack': 0.12}, drop_rhythm=None, verse_rhythm='x..x..x...x..x..',
    bass_verse='R..R..R.R...F...', bass_drop='R..R..RFR..R..O.', bass_bsec='R.....R.R...F.O.',
    bass_params={'cutoff': 380, 'mid': 0.35}, kick={'decay': 0.45, 'hi': 135}, drum_params={'conga': {'pitch': 1.1}},
    arp_inst='marimba', arp_params={'decay': 0.4}, arp_pattern='0.21.3.20.21.3.2', arp_center=72, bsec_track='counter',
    reverb={'dur': 2.6, 'decay': 1.7, 'damp_hz': 5500, 'bright_decay': 0.5},
    mix={'hook2': {'gain_db': -1}, 'counter': {'gain_db': 1}, 'pad': {'gain_db': 1}},
    sections=[('intro', 8), ('verse', 16), ('build', 8), ('drop', 16), ('break', 8), ('bsec', 16), ('build', 4),
              ('drop2', 16), ('outro', 8)],
)

ENDLESS_FOREST_2 = dict(
    title='Mosslight Run (Endless Forest 2)', bpm=122, swing=0.06, seed=744, style='organic',
    prog={'verse': ['Dm7', 'G7', 'Am7', 'G'], 'drop': ['Bb', 'C', 'Am', 'Dm'], 'bsec': ['Gm7', 'C', 'Fmaj7', 'A7']},
    mel={
        'verse': ['A4:2 C5:2 D5:2 F5:2 E5:4 D5:4 B4:4 D5:2 F5:2 G5:8 E5:2 C5:2 A4:2 C5:2 E5:4 G5:4 D5:6 B4:2 G4:8',
                  'A4:2 C5:2 D5:2 F5:2 E5:4 D5:4 B4:4 D5:2 F5:2 G5:8 E5:2 C5:2 A4:2 C5:2 E5:4 G5:4 D5:4 E5:4 F5:4 G5:4'],
        'hook': ['F5:2 D5:2 F5:2 A5:4 G5:2 F5:2 D5:2 E5:2 G5:2 C6:4 A5:2 G5:2 E5:4 A5:3 G5:3 E5:2 C5:4 E5:4 D5:8 F5:2 E5:2 D5:4',
                 'F5:2 D5:2 F5:2 A5:4 G5:2 F5:2 D5:2 E5:2 G5:2 C6:4 A5:2 G5:2 E5:4 A5:3 G5:3 E5:2 C5:4 E5:4 D5:12 r:4'],
        'counter': ['D6:8 C6:8 E6:8 C6:8 C6:8 A5:8 D6:16'],
        'bsec': ['Bb4:2 D5:2 G5:4 F5:2 D5:2 Bb4:4 C5:2 E5:2 G5:4 Bb5:4 G5:4 A5:4 F5:2 C5:2 E5:8 C#5:4 E5:4 G5:4 A5:4'],
        'break': ['A5:16 G5:16 E5:16 F5:16'],
    },
    verse_inst='clarinet', hook_inst='flute', hook_params={'breath': 0.2}, hook2_inst='marimba', hook2_transpose=0,
    counter_inst='strings', counter_params={'attack': 0.1}, pad_inst='strings', pad_params={'cutoff': 2000},
    chord_inst='marimba', chord_params={'decay': 0.5}, drop_chord_inst='stab_strings', drop_rhythm='x..x..x.x..x..x.',
    verse_rhythm='x..x..x...x.x...', bsec_rhythm='x..x..x...x..x..',
    bass_verse='R..R.O.R..R..FO.', bass_drop='R.RO.RO.R.RO.RFO', bass_bsec='R..R..R.R..R.O..',
    bass_params={'cutoff': 450, 'env_amt': 3.5}, kick={'decay': 0.4}, drum_params={'djembe': {'pitch': 1.15}},
    arp_inst='kalimba', arp_params={'decay': 0.7}, arp_pattern='02130213', arp_center=74,
    reverb={'dur': 2.6, 'decay': 1.8, 'damp_hz': 5500, 'bright_decay': 0.5},
    mix={'hook2': {'gain_db': -2}, 'big': {'gain_db': -1}},
    sections=[('intro', 8), ('verse', 16), ('build', 8), ('drop', 16), ('break', 8), ('bsec', 16), ('build', 4),
              ('drop2', 16), ('outro', 8)],
)

COMBAT = dict(
    title='Talons Out (combat loop)', bpm=140, swing=0.0, seed=855, style='combat', loop=True,
    prog={'verse': ['Dm', 'Bb', 'C', 'A'], 'drop': ['Dm', 'Bb', 'C', 'A'], 'bsec': ['Gm', 'Dm', 'Bb', 'A']},
    mel={
        'verse': ['r:16 r:16 r:16 r:8 A4:2 C#5:2 E5:4'],
        'hook': ['D5:2 F5:2 A5:4 G5:2 F5:2 E5:2 F5:2 D5:4 Bb4:2 D5:2 F5:4 D5:4 E5:2 G5:2 C6:4 Bb5:2 A5:2 G5:4 A5:8 C#5:4 E5:4',
                 'D5:2 F5:2 A5:4 G5:2 F5:2 E5:2 F5:2 D5:4 Bb4:2 D5:2 F5:4 D5:4 E5:2 G5:2 C6:4 Bb5:2 A5:2 G5:4 A5:4 G5:2 F5:2 E5:4 C#5:4'],
        'bsec': ['G5:4 Bb5:4 D6:4 C6:2 Bb5:2 A5:4 F5:4 D5:8 F5:4 Bb5:4 D6:4 F6:4 E6:8 C#6:4 A5:4'],
    },
    verse_inst='brass', hook_inst='lead', hook_params={'cutoff': 3800}, hook2_inst='brass', hook2_transpose=-12,
    counter_inst='lead', chord_inst='stab_strings', drop_chord_inst='stab_strings', drop_rhythm='x.xx.xx.x.xx.x.x',
    verse_rhythm='x.xx.xx.x.xx.x.x', bsec_rhythm='x.xx.xx.x.xx.x.x',
    bass_inst='reese', bass_verse='R.RR.RR.R.RR.RO.', bass_drop='RRORRORRRRORRORO', bass_bsec='R.RR.RR.R.RR.RO.',
    bass_params={'cutoff': 800}, kick={'hi': 175, 'decay': 0.35, 'drive': 2.2},
    arp_inst='stab_strings', arp_pattern='0101010101010101', arp_center=62, pad_inst='strings',
    energy={'verse': -1.5, 'drop': 0, 'bsec': -0.8}, reverb={'dur': 2.4, 'decay': 1.6},
    mix={'arp': {'gain_db': 4}, 'hook2': {'gain_db': 1}},
    sections=[('verse', 16), ('drop', 16), ('bsec', 16)],
)

MULTIPLAYER = dict(
    title='Lobby Lights (multiplayer)', bpm=112, swing=0.14, seed=966, style='lounge',
    prog={'verse': ['Fmaj7', 'Em7', 'Dm7', 'Cmaj7'], 'drop': ['Bbmaj7', 'C', 'Am7', 'Dm7'], 'bsec': ['Gm7', 'C', 'Fmaj7', 'Fmaj7']},
    mel={
        'verse': ['A4:2 C5:2 E5:4 F5:2 E5:2 C5:4 G4:2 B4:2 D5:4 E5:2 D5:2 B4:4 F4:2 A4:2 C5:4 D5:2 C5:2 A4:4 E5:8 G5:4 B5:4',
                  'A4:2 C5:2 E5:4 F5:2 E5:2 C5:4 G4:2 B4:2 D5:4 E5:2 D5:2 B4:4 F4:2 A4:2 C5:4 D5:2 C5:2 A4:4 E5:8 r:8'],
        'hook': ['D6:4 C6:2 A5:2 F5:4 A5:4 G5:4 E5:2 C5:2 E5:4 G5:4 C6:3 A5:3 E5:2 G5:8 F5:8 r:4 A5:2 C6:2'],
        'counter': ['F5:16 E5:16 C5:16 D5:16'],
        'bsec': ['F5:16 E5:16 C5:16 D5:16'],
    },
    verse_inst='epiano', verse_params={'index': 2.0}, hook_inst='bell', hook_params={'ratio': 3.0, 'index': 1.6, 'decay': 1.4},
    hook2_inst='vox', hook2_params={'vowel': 'oo'}, hook2_transpose=-12, counter_inst='choir', pad_inst='pad',
    chord_inst='felt_piano', chord_center=60, drop_chord_inst='epiano', drop_chord_params={'index': 1.3},
    drop_rhythm='x..x..x...x.x...', verse_rhythm='x-.x-...x-.x-...',
    bass_verse='R.....RO..R...F.', bass_drop='R..R..R...R..O..', bass_bsec='R.....R...F...O.',
    bass_params={'cutoff': 300, 'mid': 0.3}, kick={'decay': 0.4, 'hi': 140},
    arp_inst='kalimba', arp_pattern='0.2.1.3.', arp_center=76, energy={'drop': -0.5, 'drop2': 0},
    mix={'hook2': {'gain_db': -3}, 'arp': {'gain_db': -1}},
    sections=[('intro', 4), ('verse', 16), ('drop', 16), ('break', 8), ('verse', 8), ('drop2', 16), ('outro', 8)],
)

SONGS.update({'snowy_fall_1': SNOWY_FALL_1, 'snowy_fall_2': SNOWY_FALL_2, 'endless_forest_1': ENDLESS_FOREST_1,
              'endless_forest_2': ENDLESS_FOREST_2, 'combat': COMBAT, 'multiplayer': MULTIPLAYER})
