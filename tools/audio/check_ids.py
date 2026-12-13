#!/usr/bin/env python3
"""Checks that every required sound id listed in docs/TEAM.md resolves to a file, using the same rules as
BirdEngine.Audio (id.ogg | id.wav | id_01..id_NN variations). Exit code 1 if anything is missing.
Also reports the total size of assets/audio."""
import os
import re
import sys

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
AUDIO = os.path.join(REPO, 'assets', 'audio')


def resolve(sid):
    base = os.path.join(AUDIO, *sid.split('/'))
    for ext in ('.ogg', '.wav'):
        if os.path.isfile(base + ext):
            return [base + ext]
    out = []
    for i in range(1, 100):
        f = next((base + '_%02d' % i + e for e in ('.ogg', '.wav') if os.path.isfile(base + '_%02d' % i + e)), None)
        if not f:
            break
        out.append(f)
    return out


def required_ids():
    team = open(os.path.join(REPO, 'docs', 'TEAM.md'), encoding='utf-8').read()
    start = team.index('**Required sound ids**')
    end = team.index('### Textures', start)
    return re.findall(r'`((?:ui|sfx|birds|ambience|music)/[a-z0-9_]+)`', team[start:end])


def main():
    ids = required_ids()
    missing = []
    for sid in ids:
        files = resolve(sid)
        if not files:
            missing.append(sid)
        print('%-30s %s' % (sid, ('%d file(s)' % len(files)) if files else 'MISSING'))
    total, count = 0, 0
    for root, _, fs in os.walk(AUDIO):
        for f in fs:
            if f.endswith(('.ogg', '.wav')):
                total += os.path.getsize(os.path.join(root, f))
                count += 1
    print('\n%d required ids, %d missing; assets/audio: %d files, %.1f MB' % (len(ids), len(missing), count, total / 1e6))
    if missing:
        print('MISSING:', ', '.join(missing))
        sys.exit(1)


if __name__ == '__main__':
    main()
