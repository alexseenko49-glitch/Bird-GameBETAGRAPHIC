#!/usr/bin/env python3
"""BIRD GAME — procedural texture generator.

Writes every texture of the game deterministically (fixed seeds) using only numpy + Pillow.
All content is 100 % original procedural output (no external images).

Usage:
    python3 tools/textures/generate_textures.py              # everything
    python3 tools/textures/generate_textures.py --only grass # every job whose name contains 'grass'
    python3 tools/textures/generate_textures.py --list
    python3 tools/textures/generate_textures.py --hd         # Extreme set: <name>@hd.png at 2x resolution
"""
import argparse
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)

from texgen import core  # noqa: E402
from texgen import terrain, nature, birds, water_sky, ui_icons, phase2, ui_phase2, ui_ranked, ui_cases  # noqa: E402


# Jobs re-rendered for the Extreme preset (TextureQuality 3) by --hd: same generator, same seeds,
# raster scale core.K = 2 (finer octaves added on top of the base spectrum). Output: <name>@hd.png.
HD_JOBS = (
    'terrain/grass', 'terrain/snow', 'terrain/rock', 'terrain/dirt',
    'terrain/moss', 'terrain/leaf_litter', 'terrain/snow_fresh', 'terrain/frozen_dirt',
    'nature/bark', 'nature/birch_bark', 'nature/frost_bark', 'nature/moss_bark', 'nature/ancient_bark',
    'nature/pine_needles', 'nature/snowy_needles', 'nature/leaves', 'nature/fern', 'nature/ivy',
    'nature/grass_blades', 'nature/bush', 'nature/rock_detail', 'nature/snow_cover',
    'birds/feather_detail_hi',
    'water/water_normal', 'water/ice', 'sky/clouds',
)


def jobs():
    j = {}
    for mod, prefix in ((terrain, 'terrain/'), (nature, 'nature/'), (birds, 'birds/'),
                        (water_sky, ''), (ui_icons, ''), (phase2, ''), (ui_phase2, ''), (ui_ranked, ''), (ui_cases, '')):
        for k, f in mod.TEXTURES.items():
            j[prefix + k] = f
    return j


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--only', action='append', help='substring of job name (repeatable)')
    ap.add_argument('--list', action='store_true')
    ap.add_argument('--hd', action='store_true', help='Extreme set: 2x resolution, writes <name>@hd.png')
    ap.add_argument('--out', default=os.path.join(ROOT, 'assets', 'textures'))
    ap.add_argument('--icons', default=os.path.join(ROOT, 'assets', 'icons'))
    ap.add_argument('--font', default=os.path.join(ROOT, 'assets', 'fonts', 'DejaVuSans-Bold.ttf'))
    a = ap.parse_args()
    all_jobs = jobs()
    if a.hd:
        core.K = 2
        all_jobs = {k: all_jobs[k] for k in HD_JOBS}
    if a.list:
        print('\n'.join(all_jobs))
        return
    ui_icons.FONT = a.font
    ui_phase2.FONT = a.font
    ui_icons.ICON_DIR = a.icons
    sel = [k for k in all_jobs if not a.only or any(o in k for o in a.only)]
    if not sel:
        print('no job matches', a.only)
        sys.exit(1)
    t0 = time.time()
    for k in sel:
        t = time.time()
        all_jobs[k](a.out)
        print(f'{k:32s} {time.time() - t:6.1f}s', flush=True)
    print(f'done: {len(sel)} jobs in {time.time() - t0:.1f}s -> {a.out}')


if __name__ == '__main__':
    main()
