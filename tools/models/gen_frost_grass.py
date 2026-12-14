"""Generates assets/models/textures/frost_grass_albedo.png (original, derived from our own grass_blades_albedo.png):
dry straw blades with frosted pale tips, same layout/alpha as grass_blades so it drops into the grass materials.
Usage: python3 tools/models/gen_frost_grass.py  (from the repo root)"""
from PIL import Image
src = Image.open('assets/textures/nature/grass_blades_albedo.png').convert('RGBA')
w, h = src.size
out = Image.new('RGBA', (w, h))
sp, op = src.load(), out.load()
for y in range(h):
    tip = 1.0 - y / (h - 1)            # blades grow upward: row 0 = tips
    for x in range(w):
        r, g, b, a = sp[x, y]
        lum = (0.3 * r + 0.59 * g + 0.11 * b) / 255.0
        k = 0.55 + 0.75 * lum
        straw = (0.78 * k, 0.68 * k, 0.48 * k)
        frost = (0.9, 0.93, 0.97)
        f = max(0.0, min(1.0, (tip - 0.45) / 0.5)) * 0.75
        c = [straw[i] * (1 - f) + frost[i] * f for i in range(3)]
        op[x, y] = (int(min(1, c[0]) * 255), int(min(1, c[1]) * 255), int(min(1, c[2]) * 255), a)
out.save('assets/models/textures/frost_grass_albedo.png')
print('ok', w, h)
