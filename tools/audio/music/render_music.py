#!/usr/bin/env python3
"""Renders the BIRD GAME soundtrack to assets/audio/music/<id>.ogg (stereo 44.1 kHz Vorbis q4, -16 LUFS).

Usage: python3 tools/audio/music/render_music.py [song_id ...]   (default: all five)
Song ids: main_menu forest_valley_1 forest_valley_2 forest_valley_3 shop
"""
import os
import sys
import time
from multiprocessing import Pool

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, '..'))

from dsp import SR, lufs, write_ogg  # noqa: E402
import songs  # noqa: E402
from songs import arrange  # noqa: E402

OUT = os.path.abspath(os.path.join(HERE, '..', '..', '..', 'assets', 'audio', 'music'))


def render(sid):
    t0 = time.time()
    s = arrange(songs.SONGS[sid])
    print('[%s] %s: %d bars @ %d BPM, sections: %s' % (sid, s.title, s.bars, s.bpm,
                                                     ' '.join('%s(%d)' % (n, b) for n, _, b in s.sections)), flush=True)
    mix = s.render(-16.0, verbose=True)
    path = write_ogg(os.path.join(OUT, sid + '.ogg'), mix, quality=songs.SONGS[sid].get('quality', 4))
    dur = len(mix) / SR
    msg = '[%s] %d:%02d  %.1f LUFS  peak %.2f  %.0f KB  (%.0f s render)' % (
        sid, int(dur // 60), int(dur % 60), lufs(mix), abs(mix).max(), os.path.getsize(path) / 1024, time.time() - t0)
    print(msg, flush=True)
    return msg


def main():
    ids = sys.argv[1:] or list(songs.SONGS)
    # each worker can need ~3-4 GB RAM for a 3-minute track; JOBS=1 renders sequentially
    with Pool(min(len(ids), int(os.environ.get('JOBS', '2')))) as p:
        res = p.map(render, ids)
    print('\n'.join(res))


if __name__ == '__main__':
    main()
