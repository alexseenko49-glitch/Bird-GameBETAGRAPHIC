#!/usr/bin/env python3
"""Contact sheets for every generated texture.

  screenshots/textures_contact_sheet.png  every PNG under assets/textures + assets/icons, labelled
                                          (RGBA shown over a checkerboard).
  screenshots/textures_lit_preview.png    each albedo+normal pair tiled 2x2 and lit with a Lambert
                                          light from the upper left (checks seams and normal sign).
Usage: python3 tools/textures/preview_sheet.py
"""
import glob
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
from texgen.core import srgb_to_linear, linear_to_srgb, lambert_preview  # noqa: E402

TEX = os.path.join(ROOT, 'assets', 'textures')
ICONS = os.path.join(ROOT, 'assets', 'icons')
OUT = os.path.join(ROOT, 'screenshots')
FONT = os.path.join(ROOT, 'assets', 'fonts', 'DejaVuSans.ttf')


def checker(w, h, s=8):
    y, x = np.mgrid[0:h, 0:w]
    c = (((x // s) + (y // s)) % 2) * 40 + 90
    return Image.fromarray(np.dstack([c, c, c + 10]).astype(np.uint8), 'RGB').convert('RGBA')


def thumb(path, box):
    im = Image.open(path).convert('RGBA')
    sc = min(box / im.width, box / im.height)
    im = im.resize((max(1, int(im.width * sc)), max(1, int(im.height * sc))), Image.LANCZOS)
    bg = checker(im.width, im.height)
    bg.alpha_composite(im)
    return bg.convert('RGB'), Image.open(path)


def contact_sheet():
    files = sorted(glob.glob(os.path.join(TEX, '**', '*.png'), recursive=True))
    files += sorted(glob.glob(os.path.join(ICONS, '*.png')))
    box, pad, lab = 170, 8, 30
    cols = 11
    rows = (len(files) + cols - 1) // cols
    W = cols * (box + pad) + pad
    H = rows * (box + pad + lab) + pad + 40
    sheet = Image.new('RGB', (W, H), (24, 26, 30))
    d = ImageDraw.Draw(sheet)
    f = ImageFont.truetype(FONT, 11)
    ft = ImageFont.truetype(FONT, 18)
    d.text((pad, 10), f'BIRD GAME textures — {len(files)} files (procedural, tools/textures/generate_textures.py)', font=ft, fill=(230, 230, 230))
    for i, p in enumerate(files):
        r, c = divmod(i, cols)
        x = pad + c * (box + pad)
        y = 40 + pad + r * (box + pad + lab)
        t, orig = thumb(p, box)
        sheet.paste(t, (x + (box - t.width) // 2, y + (box - t.height) // 2))
        rel = os.path.relpath(p, TEX if p.startswith(TEX) else ICONS)
        d.text((x, y + box + 2), rel, font=f, fill=(220, 220, 220))
        d.text((x, y + box + 15), f'{orig.width}x{orig.height} {orig.mode}  {os.path.getsize(p) // 1024} KB', font=f, fill=(150, 150, 150))
    os.makedirs(OUT, exist_ok=True)
    sheet.save(os.path.join(OUT, 'textures_contact_sheet.png'), optimize=True)


def lit_preview():
    pairs = []
    for a in sorted(glob.glob(os.path.join(TEX, '**', '*_albedo.png'), recursive=True)):
        n = a.replace('_albedo.png', '_normal.png')
        if os.path.exists(n):
            pairs.append((a, n))
    extra = [('birds/feather_detail.png', 'birds/feather_normal.png'), ('birds/feather_detail_hi.png', 'birds/feather_normal_hi.png'), ('birds/wing_feathers.png', 'birds/wing_feathers_normal.png')]
    for a, n in extra:
        if os.path.exists(os.path.join(TEX, a)):
            pairs.append((os.path.join(TEX, a), os.path.join(TEX, n)))
    box, pad = 300, 10
    cols = 6
    rows = (len(pairs) + cols - 1) // cols
    sheet = Image.new('RGB', (cols * (box + pad) + pad, rows * (box + pad + 18) + pad), (24, 26, 30))
    d = ImageDraw.Draw(sheet)
    f = ImageFont.truetype(FONT, 12)
    for i, (a, n) in enumerate(pairs):
        al = np.asarray(Image.open(a).convert('RGB'), np.float32) / 255
        nm = np.asarray(Image.open(n).convert('RGB'), np.float32) / 255
        lit = linear_to_srgb(lambert_preview(srgb_to_linear(al), nm, (-0.55, 0.55, 0.62)))
        tiled = np.tile(lit, (2, 2, 1))
        im = Image.fromarray((tiled * 255 + 0.5).astype(np.uint8))
        sc = box / max(im.width, im.height)
        im = im.resize((int(im.width * sc), int(im.height * sc)), Image.LANCZOS)
        r, c = divmod(i, cols)
        x, y = pad + c * (box + pad), pad + r * (box + pad + 18)
        sheet.paste(im, (x, y))
        d.text((x, y + box + 2), os.path.relpath(a, TEX) + '  (2x2 tiled, lit from upper-left)', font=f, fill=(220, 220, 220))
    sheet.save(os.path.join(OUT, 'textures_lit_preview.png'), optimize=True)


if __name__ == '__main__':
    contact_sheet()
    lit_preview()
    print('wrote', os.path.join(OUT, 'textures_contact_sheet.png'), 'and textures_lit_preview.png')
