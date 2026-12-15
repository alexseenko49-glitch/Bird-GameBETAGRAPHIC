#!/usr/bin/env python3
"""Contact sheets for every generated texture.

  screenshots/textures_contact_sheet.png  every PNG under assets/textures + assets/icons, labelled
                                          (RGBA shown over a checkerboard).
  screenshots/textures_lit_preview.png    each albedo+normal pair tiled 2x2 and lit with a Lambert
                                          light from the upper left (checks seams and normal sign).
  screenshots/textures_hd_contact_sheet.png  Extreme set: each <name>.png next to <name>@hd.png, the same
                                          texture region shown at the same on-screen scale (base crop
                                          upscaled 2x bicubic vs. native @hd pixels).
  screenshots/ranked_assets_sheet.png     rank emblems (256 + 48 px), mode cards and HUD icons (--ranked).
  screenshots/cases_skins_sheet.png       loot cases, case-opening UI, reward icons, skin patterns (2x2 tiled)
                                          and the case-update ability icons (--cases).
Usage: python3 tools/textures/preview_sheet.py [--hd-only | --ranked | --cases]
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
    files = sorted(p for p in glob.glob(os.path.join(TEX, '**', '*.png'), recursive=True) if '@hd' not in p)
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


def hd_sheet():
    hds = sorted(glob.glob(os.path.join(TEX, '**', '*@hd.*'), recursive=True))
    pairs = [(h[:h.index('@hd')] + '.png', h) for h in hds]
    pairs = [(b, h) for b, h in pairs if os.path.exists(b)]
    box, pad, lab, cols = 300, 10, 32, 3
    pw = 2 * box + 4
    rows = (len(pairs) + cols - 1) // cols
    sheet = Image.new('RGB', (cols * (pw + pad) + pad, 44 + rows * (box + pad + lab) + pad), (24, 26, 30))
    d = ImageDraw.Draw(sheet)
    f = ImageFont.truetype(FONT, 12)
    ft = ImageFont.truetype(FONT, 18)
    tot = sum(os.path.getsize(h) for _, h in pairs)
    d.text((pad, 12), f'Extreme (@hd) set: {len(pairs)} files, {tot / 1e6:.1f} MB.  Each pair: normal (left, upscaled 2x) vs @hd (right), same region, same scale.',
           font=ft, fill=(230, 230, 230))
    for i, (b, h) in enumerate(pairs):
        ib, ih = Image.open(b).convert('RGBA'), Image.open(h).convert('RGBA')
        cb = box // 2
        x0, y0 = int(ib.width * 0.3), int(ib.height * 0.3)
        x0, y0 = min(x0, ib.width - cb), min(y0, ib.height - cb)
        if Image.open(b).mode == 'RGBA':  # cards: crop where the foliage is, not empty atlas space
            a = np.asarray(ib)[..., 3].astype(np.float32)
            best = -1
            for yy in range(0, ib.height - cb + 1, max(1, cb // 4)):
                for xx in range(0, ib.width - cb + 1, max(1, cb // 4)):
                    m = a[yy:yy + cb, xx:xx + cb].mean()
                    if m > best:
                        best, x0, y0 = m, xx, yy
        sb = ib.crop((x0, y0, x0 + cb, y0 + cb)).resize((box, box), Image.BICUBIC)
        kx, ky = ih.width / ib.width, ih.height / ib.height
        sh = ih.crop((int(x0 * kx), int(y0 * ky), int((x0 + cb) * kx), int((y0 + cb) * ky)))
        if sh.size != (box, box):
            sh = sh.resize((box, box), Image.LANCZOS)
        r, c = divmod(i, cols)
        x, y = pad + c * (pw + pad), 44 + pad + r * (box + pad + lab)
        for k, im in enumerate((sb, sh)):
            bg = checker(box, box)
            bg.alpha_composite(im)
            sheet.paste(bg.convert('RGB'), (x + k * (box + 4), y))
        d.text((x, y + box + 2), os.path.relpath(h, TEX), font=f, fill=(220, 220, 220))
        d.text((x, y + box + 16), f'{ib.width}x{ib.height} -> {ih.width}x{ih.height} {Image.open(h).mode} {os.path.splitext(h)[1][1:].upper()}  {os.path.getsize(h) // 1024} KB',
               font=f, fill=(150, 150, 150))
    sheet.save(os.path.join(OUT, 'textures_hd_contact_sheet.png'), optimize=True)


def ranked_sheet():
    """screenshots/ranked_assets_sheet.png: 16 rank emblems at 256 and 48 px, mode cards, HUD icons."""
    ids = ['novice_1', 'novice_2', 'novice_3', 'silver_1', 'silver_2', 'silver_3', 'gold_1', 'gold_2', 'gold_3',
           'pro_1', 'pro_2', 'pro_3', 'grandmaster_1', 'grandmaster_2', 'grandmaster_3', 'elite']
    cols, cw, ch = 8, 270, 350
    W = cols * cw + 20
    sheet = Image.new('RGB', (W, 2 * ch + 60 + 400 + 140), (16, 18, 24))
    d = ImageDraw.Draw(sheet)
    f = ImageFont.truetype(FONT, 13)
    ft = ImageFont.truetype(FONT, 18)
    d.text((10, 12), 'Ranked / Duel UI art (procedural, tools/textures/texgen/ui_ranked.py): emblems at 256 px and 48 px',
           font=ft, fill=(230, 230, 230))
    for i, rid in enumerate(ids):
        r, c = divmod(i, cols)
        x, y = 10 + c * cw, 50 + r * ch
        im = Image.open(os.path.join(TEX, 'ui', 'ranks', rid + '.png')).convert('RGBA')
        sheet.paste(im, (x, y), im)
        sm = im.resize((48, 48), Image.LANCZOS)
        sheet.paste(sm, (x + 10, y + 262), sm)
        sm2 = im.resize((96, 96), Image.LANCZOS)
        sheet.paste(sm2, (x + 80, y + 250 - 10), sm2)
        d.text((x + 140, y + 290), rid, font=f, fill=(220, 220, 220))
    y0 = 50 + 2 * ch + 10
    x = 10
    for name in ('ranked5v5.jpg', 'duel.jpg'):
        im = Image.open(os.path.join(TEX, 'ui', 'modes', name)).convert('RGB')
        sheet.paste(im, (x, y0))
        d.text((x, y0 + 362), f'ui/modes/{name}  640x360  {os.path.getsize(os.path.join(TEX, "ui", "modes", name)) // 1024} KB',
               font=f, fill=(220, 220, 220))
        x += 660
    icons = ['icon_ranked', 'icon_duel', 'elo', 'team_blue', 'team_red', 'crown', 'round_win', 'round_empty']
    for j, name in enumerate(icons):
        im = Image.open(os.path.join(TEX, 'ui', 'modes', name + '.png')).convert('RGBA')
        xx, yy = 1340 + (j % 4) * 200, y0 + (j // 4) * 190
        sheet.paste(im, (xx, yy), im)
        big = im.resize((128, 128), Image.NEAREST if im.width < 64 else Image.LANCZOS)
        sheet.paste(big, (xx + 68, yy), big)
        d.text((xx, yy + 134), f'{name} {im.width}px', font=f, fill=(220, 220, 220))
    os.makedirs(OUT, exist_ok=True)
    sheet.save(os.path.join(OUT, 'ranked_assets_sheet.png'), optimize=True)


def cases_sheet():
    """screenshots/cases_skins_sheet.png: everything made by texgen/ui_cases.py."""
    cd = os.path.join(TEX, 'ui', 'cases')
    cases = ['case_common', 'case_uncommon', 'case_epic', 'case_mythic', 'case_legendary', 'case_newyear', 'case_halloween']
    skins = ['skin_hummingbird_galaxy', 'skin_hummingbird_bee', 'skin_hummingbird_rainbow', 'skin_hummingbird_santa',
             'skin_eagle_acid', 'skin_eagle_newyear', 'skin_penguin_newyear', 'skin_eagle_pumpkin',
             'skin_woodpecker_robot', 'skin_pigeon_ghost', 'skin_raven_zombie', 'skin_crow_zombie']
    cw = 290
    W = 7 * cw + 20
    sheet = Image.new('RGB', (W, 50 + 330 + 330 + 2 * 300 + 20), (16, 18, 24))
    d = ImageDraw.Draw(sheet)
    f = ImageFont.truetype(FONT, 13)
    ft = ImageFont.truetype(FONT, 18)
    d.text((10, 12), 'Cases / skins (procedural, tools/textures/texgen/ui_cases.py): cases at 280 px (512 src) + 64 px; '
           'skins tiled 2x2', font=ft, fill=(230, 230, 230))
    for i, cid in enumerate(cases):
        x, y = 10 + i * cw, 50
        im = Image.open(os.path.join(cd, cid + '.png')).convert('RGBA')
        sheet.paste(im.resize((280, 280), Image.LANCZOS), (x, y), im.resize((280, 280), Image.LANCZOS))
        sm = im.resize((64, 64), Image.LANCZOS)
        sheet.paste(sm, (x, y + 262), sm)
        d.text((x + 72, y + 290), cid, font=f, fill=(220, 220, 220))
    y = 380
    x = 10
    for name in ('rays', 'rarity_glow', 'reel_frame', 'reward_diamonds', 'reward_skin', 'reward_bird'):
        im = Image.open(os.path.join(cd, name + '.png')).convert('RGBA')
        box = 256
        t = im.resize((box, box), Image.LANCZOS)
        if name in ('rays', 'rarity_glow', 'reel_frame'):     # tintable white art: show it tinted over a checker
            bg = checker(box, box)
            tint = Image.new('RGBA', (box, box), (255, 200, 80, 255) if name != 'reel_frame' else (180, 90, 255, 255))
            tint.putalpha(t.getchannel('A'))
            bg.alpha_composite(tint)
            sheet.paste(bg.convert('RGB'), (x, y))
        else:
            sheet.paste(t, (x, y), t)
        d.text((x, y + 262), f'{name} {im.width}px', font=f, fill=(220, 220, 220))
        x += 290
    for j, name in enumerate(('vampire_drain', 'fire_nova')):
        im = Image.open(os.path.join(TEX, 'ui', 'abilities', name + '.png')).convert('RGBA')
        xx = 10 + 6 * 290 + j * 140
        sheet.paste(im, (xx, y), im)
        sm = im.resize((48, 48), Image.LANCZOS)
        sheet.paste(sm, (xx + 40, y + 140), sm)
        d.text((xx, y + 200), name, font=f, fill=(220, 220, 220))
    y0 = 710
    for i, sid in enumerate(skins):
        r, c = divmod(i, 7)
        im = Image.open(os.path.join(TEX, 'birds', 'skins', sid + '.png')).convert('RGBA')
        t = im.resize((128, 128), Image.LANCZOS)
        tile = Image.new('RGBA', (256, 256))
        for oy in (0, 128):
            for ox in (0, 128):
                tile.paste(t, (ox, oy))
        bg = checker(256, 256)
        bg.alpha_composite(tile)
        x, y = 10 + c * cw, y0 + r * 300
        sheet.paste(bg.convert('RGB'), (x, y))
        d.text((x, y + 262), sid, font=f, fill=(220, 220, 220))
    os.makedirs(OUT, exist_ok=True)
    sheet.save(os.path.join(OUT, 'cases_skins_sheet.png'), optimize=True)


if __name__ == '__main__':
    if '--cases' in sys.argv:
        cases_sheet()
        print('wrote', os.path.join(OUT, 'cases_skins_sheet.png'))
        sys.exit(0)
    if '--ranked' in sys.argv:
        ranked_sheet()
        print('wrote', os.path.join(OUT, 'ranked_assets_sheet.png'))
        sys.exit(0)
    hd_sheet()
    if '--hd-only' in sys.argv:
        print('wrote', os.path.join(OUT, 'textures_hd_contact_sheet.png'))
        sys.exit(0)
    contact_sheet()
    lit_preview()
    print('wrote', os.path.join(OUT, 'textures_contact_sheet.png'), 'and textures_lit_preview.png')
