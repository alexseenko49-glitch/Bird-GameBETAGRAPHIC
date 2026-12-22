#!/usr/bin/env python3
"""Contact sheet of every processed nature set -> screenshots/nature_sets_sheet.png.

Surface sets: albedo tiled 2x2 (seam check), normal, ORM, and a Lambert-lit preview (albedo x normal x AO).
Foliage: albedo over a mid-grey background, normal, transmission.
"""
import json
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
NAT = os.path.join(ROOT, 'assets', 'nature')
OUT = os.path.join(ROOT, 'screenshots', 'nature_sets_sheet.png')
FONT = os.path.join(ROOT, 'assets', 'fonts', 'DejaVuSans.ttf')
T = 160


def img(p, mode='RGB'):
    return Image.open(p).convert(mode)


def lit(alb, nrm, orm):
    a = np.asarray(alb.resize((T, T), Image.LANCZOS), np.float32) / 255
    n = np.asarray(nrm.resize((T, T), Image.LANCZOS), np.float32) / 255 * 2 - 1
    o = np.asarray(orm.resize((T, T), Image.LANCZOS), np.float32) / 255
    L = np.array([-0.5, 0.6, 0.62], np.float32)
    L /= np.linalg.norm(L)
    d = np.clip((n * L).sum(-1), 0, 1) * o[..., 0]
    c = (a ** 2.2) * (0.25 + 1.3 * d)[..., None]
    return Image.fromarray((np.clip(c, 0, 1) ** (1 / 2.2) * 255).astype(np.uint8))


def main():
    src = json.load(open(os.path.join(NAT, 'SOURCES.json')))['sets']
    names = sorted(src, key=lambda k: (src[k]['kind'], k))
    f = ImageFont.truetype(FONT, 12)
    ft = ImageFont.truetype(FONT, 18)
    cw, ch = 4 * T + 24, T + 34
    cols = 3
    rows = (len(names) + cols - 1) // cols
    sheet = Image.new('RGB', (cols * cw + 10, rows * ch + 50), (18, 20, 24))
    d = ImageDraw.Draw(sheet)
    d.text((10, 14), f'BIRD GAME nature sets ({len(names)}), CC0 scans from Poly Haven / ambientCG, processed by '
           'tools/textures/fetch_nature.py', font=ft, fill=(230, 230, 230))
    for i, k in enumerate(names):
        r, c = divmod(i, cols)
        x, y = 10 + c * cw, 50 + r * ch
        e = src[k]
        fs = [os.path.join(NAT, p) for p in e['files']]
        if e['kind'] == 'foliage':
            al = img(fs[0], 'RGBA').resize((T, T), Image.LANCZOS)
            bg = Image.new('RGBA', (T, T), (118, 124, 128, 255))
            bg.alpha_composite(al)
            ims = [bg.convert('RGB'), img(fs[1]).resize((T, T)), img(fs[2]).resize((T, T))]
        else:
            alb, nrm, orm = img(fs[0]), img(fs[1]), img(fs[2])
            t = alb.resize((T // 2, T // 2), Image.LANCZOS)
            tile = Image.new('RGB', (T, T))
            for oy in (0, T // 2):
                for ox in (0, T // 2):
                    tile.paste(t, (ox, oy))
            ims = [tile, nrm.resize((T, T)), orm.resize((T, T)), lit(alb, nrm, orm)]
        for j, im in enumerate(ims):
            sheet.paste(im, (x + j * (T + 2), y))
        kb = sum(os.path.getsize(p) for p in fs) // 1024
        d.text((x, y + T + 3), f"{e['kind']}/{k}  {e.get('resolution')}px  {kb} KB  <- {e['source']} {e['asset']}"[:95],
               font=f, fill=(220, 220, 220))
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    sheet.save(OUT, quality=88) if OUT.endswith('.jpg') else sheet.save(OUT, optimize=True)
    print('wrote', OUT)


if __name__ == '__main__':
    main()
