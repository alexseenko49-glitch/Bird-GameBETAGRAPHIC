# BIRD GAME — Music production plan and track sheets

Owner: Sound agent. Files: `assets/audio/music/{main_menu,forest_valley_1,forest_valley_2,forest_valley_3,shop}.ogg`
(0.1) and `{snowy_fall_1,snowy_fall_2,endless_forest_1,endless_forest_2,combat,multiplayer}.ogg` (0.2 BETA FULL).
Source: `tools/audio/music/` (`synth.py` instruments, `engine.py` sequencer/mixer/master, `songs.py` compositions,
`render_music.py`). Run `python3 tools/audio/music/render_music.py` to regenerate. Filenames are stable, so the Lead can
drop in higher-fidelity replacements later without code changes.

## Honest quality statement

These tracks are **programmatically synthesised** in Python/numpy. No DAW, no sample libraries, no human
performance, and nobody has listened to them: the author could only check them numerically and through spectrograms
(`screenshots/audio_music.png`). What that means in practice:

* **What is solid.** Tempo, swing and arrangement are correct. Chord voicing uses voice-leading. The melodies are
  composed (below) and rhythmically tight. The mix structure is real: sidechain pumping, reverb and delay buses,
  per-role loudness balance. Mastering is technically clean: about -16 LUFS integrated, peaks at or below -1 dBFS,
  no clipping, no DC offset. Every section is different (intro, verse, build, drop, breakdown, B-section, second
  drop with a counter-melody, outro), with risers, impacts, fills and filter sweeps.
* **What is limited.** The sound is plain next to commercial production:
  * The instruments are simple models: wavetable saws, 2-operator FM, Karplus–Strong, formant "vox" chops.
  * The reverb is a synthetic convolution IR.
  * No hand-tuned automation, modulation or ear-based mix decisions.
  * Drums are synthesised (808/909-style), not sampled.
  * The "vocal" and "whistle" leads are recognisably synthetic.

  Expect a decent **chiptune-plus / demo-quality electronic** sound, not a polished release. The levels were
  balanced by loudness measurement, not by listening, so some parts may be too loud or too quiet to a human ear.
* **0.2 update.** The six 0.2 tracks use a richer instrument set and mix chain (see "0.2 production upgrades"):
  physically-flavoured mallets (celesta, marimba, kalimba), breathy flute and clarinet with glides, ensemble strings
  and string stabs, brass, a stereo choir pad, felt piano, taiko/djembe/jingle/snap percussion, a drum bus with
  parallel compression, per-map reverb, and real section dynamics. On spectrograms and loudness curves they are
  clearly fuller and more dynamic than the 0.1 tracks. They are still synthesised, though: the woodwinds, strings,
  brass and choir are additive and filtered-noise models, and to a trained ear they will read as "good synth
  mock-up", not as recorded players. The 0.1 tracks were **not** re-rendered with the new chain, so the 0.1 maps
  (menu, Forest Valley, shop) still sound a step simpler than Snowy Fall and Endless Forest.
* **Recommendation.** Treat these as functional beta tracks. For release, have a musician re-produce the same
  compositions in a DAW, using the track sheets below as the brief, and keep the filenames.

## Production pipeline

1. **Composition data** (`songs.py`). Each song is a spec: tempo, swing, groove style, chord progressions for each
   section type, melodies written in a compact note language (`A4:4` means A4 for four sixteenth notes), bass and arp
   pattern strings, instrument choices and mix offsets.
2. **Arrangement template** (`arrange()`). Turns a spec into timed note events for about 20 tracks:
   * **intro:** filtered pad opening, arp and first motif;
   * **verse/A:** pluck or e-piano stabs, bass, light groove, verse melody;
   * **build:** 16th-note chords with a rising low-pass, snare roll, riser, reverse crash, kick doubling to 8ths;
   * **drop/chorus:** impact and crash, big chords pumping against the kick, hook doubled by a second instrument, arp, full groove with fills every 8 bars;
   * **breakdown:** downlifter, no kick, pad and counter-melody, riser back in;
   * **B-section:** new progression and melody, arp reversed;
   * **second drop:** adds a counter-melody;
   * **outro:** groove thins out, filter closes, tonic chord rings.
3. **Synthesis** (`synth.py`). The instrument models:
   * kick with pitch envelope and click;
   * snare as body plus noise;
   * 3-burst clap;
   * metallic 6-oscillator hats;
   * supersaw and pad with resonant filter envelope;
   * Karplus–Strong pluck, exactly tuned by resampling;
   * FM e-piano with tine;
   * FM bells;
   * sub plus filtered-saw bass, and a reese bass;
   * saw lead with glide and delayed vibrato;
   * bird-whistle lead;
   * formant vox chops;
   * risers, impacts and reverse crashes.
4. **Mixing** (`engine.py`):
   * each stem is auto-balanced to a role loudness target (for example kick -14, bass -15, hook -15, hats -27 LUFS);
   * high-pass and EQ, automated low-pass sweeps;
   * sidechain ducking driven by the kick events;
   * pan and width;
   * sends to a convolution hall (2.3 s) and a dotted-8th ping-pong delay.
5. **Mastering:** glue compressor (2:1), low/high shelf EQ, slight widening, -16 LUFS normalisation (BS.1770),
   look-ahead limiter at -1.3 dBFS, Vorbis q5 stereo at 44.1 kHz.

### 0.2 production upgrades (`engine.py`, `synth.py`, `songs.py`)
* **New instruments:** `celesta`, `marimba`, `kalimba` (modal partial models with strike noise), `flute` and `clarinet`
  (band-limited harmonic models with breath noise, legato glide and delayed vibrato; the clarinet favours odd
  harmonics), `strings` (detuned ensemble with slow attack), `stab_strings`, `brass` (filter opens with velocity),
  `choir` (stereo formant "aah"), `felt_piano`; percussion `taiko`, `djembe`, `jingle` (sleigh-bell cluster), `snap`.
* **Drum bus:** all drum stems are summed, parallel-compressed (30 % blend) and given a short room, so the kit sounds
  like one kit instead of separate samples.
* **Section dynamics:** a per-section energy curve (intro -5 dB, verse -2.5, build ramps -3.5 to 0, drops 0/+0.5,
  breakdown -6, B-section -2, outro fades -3 to -9) is applied before mastering. Mastering compression is gentler
  (1.6:1 from -12 dB) so these dynamics survive at -16 LUFS integrated.
* **Per-map reverb:** each song chooses its hall: Snowy Fall gets a long, bright 4 s space (cold, open air),
  Endless Forest a shorter, darker 2.6 s space (damped by foliage).
* **Seamless loop rendering:** a spec with `loop: True` is arranged twice; the renderer returns the second cycle,
  so reverb and delay tails from the end already ring into the start. Normalisation and limiting run on the whole
  render before the cut, and a 2 ms split ramp removes any residual step at the wrap point.

Engine side: music is streamed from disk on two crossfading decks. `PlayMusic("music/forest_valley")` (no suffix)
automatically rotates `forest_valley_1..3` with crossfades; `PlayMusic("music/snowy_fall")` and
`PlayMusic("music/endless_forest")` rotate `_1.._2` the same way. `PlayMusicPlaylist(...)` does the same for any list.

**Combat music** is a separate layer on top of the map music:
`audio.SetCombatMusic(true)` fades `music/combat` in (default 1.5 s) and fades the map music down to silence (or to
`mapMusicLevel`, e.g. 0.25 to let it bleed through). The map track keeps playing underneath, so
`SetCombatMusic(false)` crossfades straight back to where the map music has got to, not to its start. The combat
file is a seamless 48-bar loop, so it can run for any length of fight. `audio.DuckMusic(0.5f, 0.25f)` dips the music
bus (and half as much the environment bus) for heavy hits and knockouts, with a 15 ms attack and a 400 ms release.
Combat SFX (`sfx/hit_*`, `sfx/attack_*`, `sfx/knockout`, `sfx/stun`, `sfx/dodge`, `sfx/charge_up`, `sfx/ability_*`)
get a higher voice priority, so ambience and birds are stolen first when all 48 voices are busy.

## Track sheets

| id | Title | Key | BPM / swing | Bars | Length |
|---|---|---|---|---|---|
| main_menu | Wings of Morning | D major (Bm) | 120 / 6 % | 104 | 3:30 |
| forest_valley_1 | Canopy Run | A minor | 124 / 4 % | 100 | 3:16 |
| forest_valley_2 | Frozen Lake Shuffle | F# minor | 118 / 16 % (shuffle) | 92 | 3:10 |
| forest_valley_3 | Open Plains Groove | E minor | 128 / straight | 104 | 3:17 |
| shop | Shiny Things | C major | 122 / 12 % | 84 | 2:48 |
| snowy_fall_1 | Crystal Pines | C# minor / E major | 112 / 8 % | 100 | 3:37 |
| snowy_fall_2 | Frostlight | B minor | 120 / 20 % | 92 | 3:06 |
| endless_forest_1 | Canopy of Ages | G mixolydian / E minor | 116 / 10 % | 100 | 3:28 |
| endless_forest_2 | Mosslight Run | D dorian | 122 / 6 % | 100 | 3:18 |
| combat | Talons Out (seamless loop) | D minor | 140 / straight | 48 | 1:22 (loop) |
| multiplayer | Lobby Lights | F major (lydian colour) | 112 / 14 % | 76 | 2:45 |

0.1 tracks: total 16:01, 17 MB (Vorbis q5). 0.2 tracks: total 17:16, 15.2 MB (Vorbis q4); each is -16.0 LUFS integrated, with decoded sample peaks of -0.7 to -2.7 dBFS. The limiter sits at -1.3 dBFS, and Vorbis encoding overshoots it by a few tenths of a dB. The combat loop wrap step is 0.008, against a typical sample-to-sample step of 0.02, so it has no click. All audio: 235 files, 43.6 MB. Measured: every track -16.0 LUFS integrated, sample peaks -1.1 to -2.1 dBFS, no DC offset.

### main_menu — "Wings of Morning"
* **Mood:** hopeful, airy, uplifting house. The bird-whistle lead is the game's identity sound.
* **Structure:** intro 8 · verse 16 · build 8 · drop 16 · breakdown 8 · B 16 · build 8 · drop 2 16 · outro 8.
* **Chords:**
  * verse: Bm7 – G – D – A/C#
  * drop: G – A – F#m – Bm
  * B: Em7 – G – D/F# – Asus4
* **Instruments:** whistle lead (verse and hook), vox chops an octave below doubling the hook, Karplus–Strong pluck stabs, supersaw drop chords, FM bell counter-melody, sub+saw bass (`R.RO.RO.R.RO.RO.` in the drop), house groove with conga.
* **Hook motif** (drop, bar 1): B A B D' – B A G, an up-turn to the 3rd, then a fall. Answered by A C# E – D C# A, then F#' E C# A rising back to D C# B.
* **Verse motif:** a rest, then F# A B (held), falling G … B D' B.

### forest_valley_1 — "Canopy Run"
* **Mood:** driving nu-disco/deep-house groove for exploring the forest.
* **Structure:** intro 8 · verse 16 · build 8 · drop 16 · break 8 · B 16 · build 4 · drop 2 16 · outro 8.
* **Chords:**
  * verse: Am7 – Dm7 – Fmaj7 – E7sus4
  * drop: F – G – Em – Am
  * B: Dm7 – Em7 – Fmaj7 – G
* **Instruments:** pluck verse riff (E · C D E G E), "ah" vox-chop hook doubled by a pluck an octave up, FM e-piano stabs, offbeat supersaw chords (`..x-..x-`), octave disco bass (`ROROROROROROROFO`), bell counter-melody.
* **Hook motif:** A C A F' E C A, a leap up a sixth and a fall. The sequence repeats on G and Em, resolving to A' G E.

### forest_valley_2 — "Frozen Lake Shuffle"
* **Mood:** cooler, glassy and swung, for the winter centre of the map.
* **Structure:** intro 8 · verse 16 · build 4 · drop 16 · break 8 · B 16 · drop 2 16 · outro 8.
* **Chords:**
  * verse: F#m9 – Dmaj7 – Bm7 – C#7
  * drop: D – E – C#m – F#m
  * B: Bm7 – E – Amaj7 – C#7
* **Instruments:** FM bell verse melody, whistle hook with e-piano doubling, swung e-piano comping (`x-.x-.x--.x-.x-.`), soft detuned pad chords, pluck arpeggio high up, round sub bass, shuffle groove (rim, shaker, broken kick).
* **Hook motif:** F# A F# E D – A, then G# B E D C# B. Climbs C# E G# to F#, ending on a held F#.

### forest_valley_3 — "Open Plains Groove"
* **Mood:** the most energetic track (electro house) for the open plains and chases.
* **Structure:** intro 8 · verse 16 · build 8 · drop 16 · break 8 · B 16 · build 8 · drop 2 16 · outro 8.
* **Chords:**
  * verse: Em – C – G – D
  * drop: C – D – Bm – Em
  * B: Am7 – Bm7 – Cmaj7 – D
* **Instruments:** square/saw arp riff in the verse (E · E G B · A G), saw lead hook with glide doubled by a supersaw, reese bass (`.RRO.RRO…`), pumping supersaw chords, electro drums with tom fills.
* **Hook motif:** E G E C G … E G, repeated a step higher on D (F# A F# D A). Peaks on B A F# D and resolves G F# E.

### shop — "Shiny Things"
* **Mood:** playful, bouncy funk for the shop. It is meant to loop while browsing; the `sfx` purchase sparkle shares its bell timbre.
* **Structure:** intro 4 · verse 16 · chorus 16 · break 8 · verse 8 · B 8 · chorus 2 16 · outro 8.
* **Chords:**
  * verse: Cmaj7 – Am7 – Dm7 – G7
  * chorus: F – G – Em7 – Am7
  * B: Fmaj7 – Em7 – Dm7 – G7sus4
* **Instruments:** FM e-piano verse riff (E G · B A G E), bell hook doubled by the whistle, organ stabs, e-piano chorus chords, square-wave funk bass (`R..RO..R.R.OR..F`), "oo" vox counter-melody, high bell arpeggio, funk groove with ghost notes and congas.
* **Hook motif:** C D F A' G F D, repeated a step up (D E G B' A G E), then E G B D'' and a fall to A.

All melodies, progressions and arrangements were written for this project. None quote existing songs. The chord
progressions are common functional-harmony patterns, which are not protected material.

## 0.2 track sheets

The two maps get deliberately different identities, so a player can tell where they are from the music alone:

* **Snowy Fall** is crisp, airy and glassy: celesta, plucked strings, flute, a choir pad and sleigh-bell jingles
  over a light "snow" groove (soft kick, snaps instead of claps, jingles on the off-beats). It sits in high
  registers with a long, bright reverb and very little low-mid energy.
* **Endless Forest** is lush, organic and woody: marimba, kalimba, flute and clarinet over ensemble strings, with
  an "organic" groove of congas, djembe and shaker around a rounder kick. It uses a shorter, darker reverb and
  warmer bass.

### snowy_fall_1 — "Crystal Pines"
* intro(8) verse(16) build(8) drop(16) break(8) bsec(16) build(4) drop2(16) outro(8).
* The verse is a celesta melody over plucked C#m7–A–E–B. The drop hook is a bright pluck doubled an octave down by
  flute, with sustained strings and choir behind it.
* The breakdown is choir alone with a celesta arp. In the B-section the choir carries the counter-line, over
  F#m7–A–….

### snowy_fall_2 — "Frostlight"
* Swung (20 %) and gentler. A felt-piano comp and a plucked verse line sit over Bm9–Gmaj7–Em7–F#sus4.
* The drop hook is a flute with a celesta shadow an octave up.
* The breakdown is a strings pad. The second drop adds a celesta counter-melody.

### endless_forest_1 — "Canopy of Ages"
* The verse is marimba over kalimba chords on G–F–C–G (mixolydian, "old forest").
* The drop moves to Em–C–G–D, with a flute hook doubled by kalimba, a string bed, and a clarinet counter-melody
  in the B-section.
* Congas are tuned up for a lighter, canopy-like feel.

### endless_forest_2 — "Mosslight Run"
* Faster, with a syncopated bass.
* The verse is a clarinet line over Dm7–G7–Am7–G (dorian). The drop hook is flute plus marimba with string stabs
  on Bb–C–Am–Dm.
* Djembe drives the groove, and a strings counter-melody comes in for the second drop.

### combat — "Talons Out"
* A 48-bar seamless loop: verse(16) drop(16) bsec(16), with internal dynamics -1.5 / 0 / -0.8 dB.
* Driving taiko-and-kick groove at 140 BPM, with 16th-note string ostinato stabs and a reese bass over
  Dm–Bb–C–A (the major V adds tension).
* The drop hook is a saw lead doubled by brass an octave down. The B-section moves to Gm–Dm–Bb….
* Designed to sit over a faded map track.
* **Known weakness:** the "verse" third is mostly ostinato with only a short brass pickup, so it is less melodic
  than the other two thirds.

### multiplayer — "Lobby Lights"
* A relaxed lounge groove for the server browser. Felt piano and FM e-piano play on Fmaj7–Em7–Dm7–Cmaj7.
* The hook is an FM bell with an "oo" vox shadow, over a kalimba arp and a choir counter-melody.
* It is quieter in feel (drop -0.5 dB), so it doesn't tire listeners who leave the browser open for minutes.
