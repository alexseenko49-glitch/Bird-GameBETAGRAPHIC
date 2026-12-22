"""Ground sets for the 0.5 maps, derived from the CC0 sets already in assets/nature (no new downloads).
lavender: flowering lavender seen from above; canopy_autumn: closed autumn wood seen from the air (tile 48 m). Usage: map_grounds.py <assets dir>"""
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
yy = (np.arange(n) / n * 4)[:, None]; wob = .05 * (noise(n, 12, rng) - .5); f = np.abs((yy + wob) % 1 - .5); row = np.clip((.34 - f) / .07 + 2.2 * (noise(n, 150, rng) - .5), 0, 1)[..., None]  # plants on the row centres
pur = np.array([.37, .30, .55]) * (.45 + 1.8 * L) * (.8 + .4 * noise(n, 60, rng)[..., None]); soil = np.array([.36, .31, .24]) * (.55 + 1.2 * L); gr = a * np.array([.85, .86, .9]); green = np.clip(1.4 - 2.5 * noise(n, 90, rng), 0, 1)[..., None] * .4
plant = pur * (1 - green) + gr * green; hh = row[..., 0] * (.55 + .45 * noise(n, 120, rng)); sh = 1 - .45 * np.clip(1 - np.abs(f - .36) / .06, 0, 1)[..., None]
save(G + 'lavender_albedo.jpg', (soil * (1 - row) + plant * row) * sh, 90); save(G + 'lavender_normal.jpg', normal(hh, 12), 88); save(G + 'lavender_orm.jpg', np.dstack([.55 + .45 * hh, np.full((n, n), .92), hh]), 85)
# autumn canopy: ~150 tree crowns
N = 1024; H = np.zeros((N, N)); C = np.zeros((N, N, 3)); y, x = np.mgrid[0:N, 0:N]; pal = np.array([[.62, .16, .07], [.74, .30, .08], [.80, .48, .12], [.78, .62, .20], [.36, .38, .14], [.16, .24, .12], [.52, .10, .08]]); lob = noise(N, 64, rng) * .5 + noise(N, 150, rng) * .5
for k in range(900):
    cx, cy = rng.random(2) * N; r = rng.uniform(20, 44); dx = (x - cx + N / 2) % N - N / 2; dy = (y - cy + N / 2) % N - N / 2; q = np.sqrt(dx * dx + dy * dy) / r * (.80 + .45 * lob); hh = np.sqrt(np.clip(1 - q * q, 0, 1)) * rng.uniform(.65, 1); m = hh > H; H[m] = hh[m]; C[m] = (pal[rng.choice(7, p=[.17, .22, .17, .12, .10, .14, .08])] * .85 + .05) * rng.uniform(.8, 1.15)
C = C * .72 + C.mean(2, keepdims=True) * .28 * np.array([1.15, .95, .75])
d = np.clip(H + .35 * (lob - .5), 0, 1); C = np.where(C.sum(2, keepdims=True) == 0, np.array([.30, .20, .11]), C) * (.30 + .85 * d)[..., None] * (.75 + .5 * noise(N, 230, rng))[..., None]
save(G + 'canopy_autumn_albedo.jpg', C, 90); save(G + 'canopy_autumn_normal.jpg', normal(d, 9), 88); save(G + 'canopy_autumn_orm.jpg', np.dstack([.35 + .65 * d, np.full((N, N), .9), d]), 85)
