"""Ground sets for the 0.5 maps, derived from the CC0 sets already in assets/nature (no new downloads).
lavender: grey foliage detail for the lavender rows; golden_grass, jungle: ground covers; canopy_autumn: closed autumn wood seen from the air (tile 48 m). Usage: map_grounds.py <assets dir>"""
import sys, numpy as np
from PIL import Image
A = sys.argv[1]; G = A + '/nature/models/ground/'
def img(p): return np.asarray(Image.open(p).convert('RGB'), np.float32) / 255
def save(p, a, q): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(p, quality=q)
def noise(n, f, rng):  # tileable value noise
    g = rng.random((f, f)); x = np.arange(n) / n * f; i = x.astype(int); t = x - i; t = t * t * (3 - 2 * t); j = (i + 1) % f; a = g[np.ix_(i, i)]; b = g[np.ix_(i, j)]; c = g[np.ix_(j, i)]; d = g[np.ix_(j, j)]; u = t[None, :]; v = t[:, None]
    return (a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v
def normal(h, k): dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k; dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * k; n = np.dstack([-dx, dy, np.ones_like(h)]); return n / np.linalg.norm(n, axis=2, keepdims=True) * .5 + .5
rng = np.random.default_rng(5)
# lavender: tufts of the meadow bake recoloured by height, green between the flower heads
a, o, nr = img(G + 'meadow_albedo.jpg'), img(G + 'meadow_orm.jpg'), img(G + 'meadow_normal.jpg'); n = a.shape[0]; L = a.mean(2, keepdims=True); h = o[..., 2:3]; v = np.clip((h - .30) / .30 + .8 * (noise(n, 40, rng) - .45)[..., None], 0, 1)
lum = np.clip(L / L.mean() * .62, 0, 1); save(G + 'lavender_albedo.jpg', np.repeat(lum * (.8 + .4 * noise(n, 60, rng)[..., None]), 3, 2), 90); save(G + 'lavender_normal.jpg', nr, 88); save(G + 'lavender_orm.jpg', o, 85)
# golden savanna grass and jungle floor, recoloured plant bakes
gold = np.array([.50, .42, .25]) / a.mean((0, 1)); mix = noise(n, 14, rng)[..., None]; g1 = a * gold * (.85 + .3 * mix) * np.where(noise(n, 70, rng)[..., None] > .72, [.80, .92, .75], [1, 1, 1]); gr = np.maximum(g1[..., 1], g1[..., 0] * .80); g1 = np.dstack([g1[..., 0], gr, np.minimum(g1[..., 2], gr * .68)]); save(G + 'golden_grass_albedo.jpg', g1, 90)  # no pink: the meadow's violet flowers turn pink under the gold tint
save(G + 'golden_grass_normal.jpg', nr, 88); save(G + 'golden_grass_orm.jpg', o, 85)
u, un, uo = img(G + 'undergrowth_albedo.jpg'), img(G + 'undergrowth_normal.jpg'), img(G + 'undergrowth_orm.jpg'); k = np.clip((noise(n, 10, rng) * .6 + noise(n, 44, rng) * .4 - .40) / .14, 0, 1)[..., None]; save(G + 'jungle_albedo.jpg', (a * [.62, .82, .75] * (1 - k) + u * [.66, .84, .80] * k), 90); save(G + 'jungle_normal.jpg', nr * (1 - k) + un * k, 88); save(G + 'jungle_orm.jpg', o * (1 - k) + uo * k, 85)
# autumn canopy: ~150 tree crowns
N = 1024; H = np.zeros((N, N)); C = np.zeros((N, N, 3)); y, x = np.mgrid[0:N, 0:N]; pal = np.array([[.62, .16, .07], [.74, .30, .08], [.80, .48, .12], [.78, .62, .20], [.36, .38, .14], [.16, .24, .12], [.52, .10, .08]]); lob = noise(N, 64, rng) * .5 + noise(N, 150, rng) * .5
for k in range(900):
    cx, cy = rng.random(2) * N; r = rng.uniform(20, 44); dx = (x - cx + N / 2) % N - N / 2; dy = (y - cy + N / 2) % N - N / 2; q = np.sqrt(dx * dx + dy * dy) / r * (.80 + .45 * lob); hh = np.sqrt(np.clip(1 - q * q, 0, 1)) * rng.uniform(.65, 1); m = hh > H; H[m] = hh[m]; C[m] = (pal[rng.choice(7, p=[.17, .22, .17, .12, .10, .14, .08])] * .85 + .05) * rng.uniform(.8, 1.15)
C = C * .45 + np.array([.42, .24, .11]) * .55
d = np.clip(H + .35 * (lob - .5), 0, 1); C = np.where(C.sum(2, keepdims=True) == 0, np.array([.30, .20, .11]), C) * (.30 + .85 * d)[..., None] * (.75 + .5 * noise(N, 230, rng))[..., None]
save(G + 'canopy_autumn_albedo.jpg', C, 90); save(G + 'canopy_autumn_normal.jpg', normal(d, 9), 88); save(G + 'canopy_autumn_orm.jpg', np.dstack([.35 + .65 * d, np.full((N, N), .9), d]), 85)
# the same crowns as a summer wood and as a snowed-in one (hills beyond the view distance of the trees)
sh = (.35 + .8 * d)[..., None]; v = (.8 + .4 * noise(N, 40, rng))[..., None]; green = np.array([.20, .25, .11]) * sh * v
save(G + 'canopy_green_albedo.jpg', green, 90); save(G + 'canopy_green_normal.jpg', normal(d, 9), 88); save(G + 'canopy_green_orm.jpg', np.dstack([.35 + .65 * d, np.full((N, N), .9), d]), 85)
cap = np.clip((d - .55) / .25 + .7 * (noise(N, 190, rng) - .5), 0, 1)[..., None]; save(G + 'canopy_snow_albedo.jpg', np.array([.17, .20, .18]) * sh * (1 - cap) + np.array([.74, .78, .82]) * (.8 + .2 * d)[..., None] * cap, 90)
save(G + 'canopy_snow_normal.jpg', normal(d, 9), 88); save(G + 'canopy_snow_orm.jpg', np.dstack([.45 + .55 * d, np.full((N, N), .85), d]), 85)
