# BIRD GAME — Music production plan and track sheets

Owner: Sound agent. Files: `assets/audio/music/{main_menu,forest_valley_1,forest_valley_2,forest_valley_3,shop}.ogg`.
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

Engine side: music is streamed from disk on two crossfading decks. `PlayMusic("music/forest_valley")` (no suffix)
automatically rotates `forest_valley_1..3` with crossfades. `PlayMusicPlaylist(...)` does the same for any list.

## Track sheets

| id | Title | Key | BPM / swing | Bars | Length |
|---|---|---|---|---|---|
| main_menu | Wings of Morning | D major (Bm) | 120 / 6 % | 104 | 3:30 |
| forest_valley_1 | Canopy Run | A minor | 124 / 4 % | 100 | 3:16 |
| forest_valley_2 | Frozen Lake Shuffle | F# minor | 118 / 16 % (shuffle) | 92 | 3:10 |
| forest_valley_3 | Open Plains Groove | E minor | 128 / straight | 104 | 3:17 |
| shop | Shiny Things | C major | 122 / 12 % | 84 | 2:48 |

Total 16:01, 17 MB (Vorbis q5). Measured: every track -16.0 LUFS integrated, sample peaks -1.1 to -2.1 dBFS, no DC offset.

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
