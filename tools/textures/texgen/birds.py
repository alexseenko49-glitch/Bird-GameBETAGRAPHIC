"""Bird surface detail: contour-feather tile, flight-feather strip, eye."""
import math

import numpy as np

from .core import (hexcol, srgb_to_linear, lerp, smoothstep, normalize01, rng, spectral_noise,
                   band_noise, blur, height_to_normal, save_gray, save_normal, save_srgb, dilate_color)


def _scale_rows(W, H, cols, rows, seed, a_fac=0.62, b_fac=0.95, jitter=2.0):
    """Analytic overlapping 'shingle' feathers on a torus.

    Rows r = 0..rows-1 have tips at y_r (pointing DOWN in the image); feathers of row r are on
    top of row r+1 (head-ward feathers overlap tail-ward ones).  Returns per-pixel:
    t   0 at the visible feather's own tip edge -> ~1 under the edge of the feather above
    dx  signed horizontal offset from the feather's rachis (normalised to half-width)
    fid unique feather id
    """
    r = rng(seed)
    colW, rowH = W / cols, H / rows
    a = colW * a_fac
    b = rowH * b_fac
    Y, X = np.mgrid[0:H, 0:W].astype(np.float32)
    t = np.full((H, W), 9.0, np.float32)
    dxo = np.zeros((H, W), np.float32)
    fid = np.zeros((H, W), np.int32)
    jx = r.normal(0, jitter, (rows, cols)).astype(np.float32)
    jy = r.normal(0, jitter, (rows, cols)).astype(np.float32)
    ws = (1 + r.normal(0, 0.06, (rows, cols))).astype(np.float32)
    # paint bottom rows first so that upper rows end up on top
    for row in range(rows - 1, -1, -1):
        off = 0.5 * colW if row % 2 else 0.0
        ty = (row + 0.5) * rowH
        # nearest column of this row
        c = np.floor((X - off) / colW + 0.5).astype(np.int32)
        best_cov = None
        for dc in (-1, 0, 1):
            cc = c + dc
            ci = cc % cols
            cx = cc * colW + off + jx[row, ci]
            tyc = ty + jy[row, ci]
            ddx = X - cx
            ddy = Y - tyc
            ddy = (ddy + H / 2) % H - H / 2           # wrap vertically
            aa = a * ws[row, ci]
            u = np.clip(ddx / aa, -1.5, 1.5)
            edge = b * np.sqrt(np.clip(1 - u * u, 0, 1))  # tip edge (rounded) below the centre line
            cov = (np.abs(ddx) < aa) & (ddy <= edge) & (ddy > edge - rowH * 2.2)
            # distance up from the tip edge, normalised by row height
            tt = (edge - ddy) / rowH
            if best_cov is None:
                best_cov, best_t, best_dx, best_id = cov, tt, ddx / aa, row * cols + ci
            else:
                take = cov & (~best_cov | (tt < best_t))
                best_t = np.where(take, tt, best_t)
                best_dx = np.where(take, ddx / aa, best_dx)
                best_id = np.where(take, row * cols + ci, best_id)
                best_cov = best_cov | cov
        # visible feather = the one whose tip edge is nearest below the pixel (smallest t)
        win = best_cov & (best_t < t)
        t = np.where(win, best_t, t)
        dxo = np.where(win, best_dx, dxo)
        fid = np.where(win, best_id, fid)
    return t, dxo, fid


def feather_detail(out, S=512):
    """Small body contour feathers, overlapping scale-like rows. Tips point toward the image
    bottom. Grey 0.70..1.0 (multiplied with plumage vertex colour). Tiles in U and V."""
    seed = 6001
    cols, rows = 16, 22
    t, dx, fid = _scale_rows(S, S, cols, rows, seed, a_fac=0.66, b_fac=0.9, jitter=2.6)
    rnd = rng(seed + 1).random(cols * rows).astype(np.float32)
    tn = np.clip(t, 0, 1.6)
    # barbs: chevrons running from the rachis toward the tip
    rowH = S / rows
    barb = 0.5 + 0.5 * np.sin((tn * rowH * 1.15 + np.abs(dx) * 9.0) * 1.9)
    fine = band_noise(S, S, seed + 2, 120, 260)
    rachis = 0.4 * np.exp(-(dx / 0.04) ** 2) * smoothstep(0.15, 0.6, tn)
    # shading: bright at own tip, shadowed under the overlapping feather above
    shade = 1.0 - 0.22 * smoothstep(0.25, 1.15, tn)
    rim = smoothstep(0.0, 0.07, tn)                           # thin dark outline at the tip edge
    v = shade * (0.93 + 0.07 * rim) - 0.035 * barb - 0.012 * fine + 0.03 * rachis
    v += 0.03 * (rnd[fid] - 0.5)
    v = blur(v, 0.5)
    v = 0.70 + 0.30 * normalize01(v, 0.2, 99.8)
    # height: thick rounded tip edge, sinking under the feather above
    h = smoothstep(0.0, 0.22, tn) * (1.0 - 0.55 * smoothstep(0.2, 1.2, tn)) + 0.04 * barb + 0.03 * rachis
    h = blur(h, 0.8)
    save_gray(f'{out}/birds/feather_detail.png', v, as_rgb=True)
    save_normal(f'{out}/birds/feather_normal.png', height_to_normal(h, 4.0))


def wing_feathers(out, W=1024, H=256):
    """Flight feathers along U (tileable in U). V=0 (top) = wing bone / coverts, V=1 (bottom) =
    trailing-edge tips. RGBA grey; alpha cuts the gaps between feather tips (optional cut-out)."""
    seed = 6101
    r = rng(seed)
    n = 12
    sp = W / n
    Y, X = np.mgrid[0:H, 0:W].astype(np.float32)
    val = np.full((H, W), 0.55, np.float32)
    alpha = np.zeros((H, W), np.float32)
    hgt = np.zeros((H, W), np.float32)
    tip_y = H * 0.93
    # flight feathers: draw right-to-left so each feather's trailing vane sits under its neighbour
    for i in range(n - 1, -1, -1):
        cx = (i + 0.5) * sp + r.normal(0, 2)
        ty = tip_y + r.normal(0, 4)
        wl = sp * 0.38      # leading (narrow) vane width
        wt = sp * 0.80      # trailing (wide) vane width
        lean = 0.10         # feathers lean slightly toward +U along their length
        ddx = X - cx
        ddx = (ddx + W / 2) % W - W / 2
        ddx = ddx - (Y - H * 0.25) * lean
        s = np.clip(Y / ty, 0, 1)                      # 0 at base, 1 at tip
        tipround = np.clip(1 - ((Y - (ty - 70)) / 70.0) ** 2, 0, 1) ** 0.7
        tipround = np.where(Y < ty - 70, 1.0, tipround)
        wl_y = wl * tipround
        wt_y = wt * tipround
        inside = ((ddx >= -wl_y) & (ddx <= wt_y)) & (Y <= ty)
        u = np.where(ddx < 0, ddx / np.maximum(wl_y, 1e-3), ddx / np.maximum(wt_y, 1e-3))   # -1..1
        # barbs angled toward the tip, both vanes
        barb_phase = (Y - np.abs(ddx) * 1.6) * 0.75
        barb = 0.5 + 0.5 * np.sin(barb_phase)
        split = (smoothstep(0.985, 1.0, np.sin(barb_phase * 0.11 + 7.0 * i)) * (np.abs(u) > 0.3)
                 * smoothstep(0.4, 1.0, band_noise(H, W, seed + i, 3, 8)))
        rachis = np.exp(-(ddx / 1.6) ** 2) * (Y < ty - 6)
        edge_shadow = smoothstep(0.55, 1.0, u)          # trailing edge darkens (under next feather)
        v = (0.86 - 0.06 * barb - 0.16 * edge_shadow + 0.14 * rachis - 0.10 * split
             - 0.10 * smoothstep(0.6, 1.0, s) * (np.abs(u) > 0.8))
        v += 0.03 * (r.random() - 0.5)
        h = 0.6 - 0.25 * np.abs(u) + 0.15 * rachis - 0.04 * barb
        val = np.where(inside, v, val)
        hgt = np.where(inside, h, hgt)
        alpha = np.where(inside, 1.0, alpha)
    # coverts: two rows of rounded small feathers over the base of the flights
    for row, (ry, cw, ch) in enumerate([(H * 0.30, sp * 0.5, H * 0.22), (H * 0.16, sp * 0.33, H * 0.15)]):
        nc = int(round(W / cw))
        cw = W / nc
        for j in range(nc - 1, -1, -1):
            cx = (j + 0.5 * (row % 2) + 0.5) * cw + r.normal(0, 1.5)
            ddx = (X - cx + W / 2) % W - W / 2
            a = cw * 0.62
            edge = ry + ch * 0.35 * np.sqrt(np.clip(1 - (ddx / a) ** 2, 0, 1))
            inside = (np.abs(ddx) < a) & (Y <= edge)
            tt = (edge - Y) / ch
            v = 0.97 - 0.2 * smoothstep(0.2, 1.0, tt) - 0.04 * (0.5 + 0.5 * np.sin((tt * ch + np.abs(ddx) * 1.2) * 1.3))
            v += 0.03 * (r.random() - 0.5)
            h = 0.9 - 0.4 * smoothstep(0.1, 1.0, tt)
            val = np.where(inside, v, val)
            hgt = np.where(inside, h, hgt)
            alpha = np.where(inside, 1.0, alpha)
    alpha = np.maximum(alpha, (Y < H * 0.5).astype(np.float32))
    val = np.clip(blur(val, 0.5), 0, 1)
    a = np.clip(blur(alpha, 0.6), 0, 1)
    val = 0.55 + 0.45 * normalize01(val, 0.5, 99.9)
    save_gray(f'{out}/birds/wing_feathers.png', val, alpha=a)
    save_normal(f'{out}/birds/wing_feathers_normal.png', height_to_normal(blur(hgt, 0.8), 3.0))


def eye(out, S=128):
    """Glossy bird eye: amber-brown iris with radial fibres, black pupil, catch-lights.
    Transparent outside the eyeball disc."""
    ss = 4
    N = S * ss
    Y, X = np.mgrid[0:N, 0:N].astype(np.float32)
    c = (N - 1) / 2
    dx, dy = (X - c) / (N / 2), (Y - c) / (N / 2)
    rr = np.sqrt(dx * dx + dy * dy)
    ang = np.arctan2(dy, dx)
    R_ball, R_iris, R_pupil = 0.97, 0.90, 0.42
    rg = rng(6201)
    fib = np.zeros_like(rr)
    for k, amp in ((23, 0.5), (41, 0.3), (67, 0.2)):
        ph = rg.random() * 6.28
        fib += amp * np.sin(ang * k + ph + 3 * rr)
    fib = normalize01(fib)
    t = np.clip((rr - R_pupil) / (R_iris - R_pupil), 0, 1)
    inner = hexcol('#c98a2a')
    mid = hexcol('#7a4a1a')
    outer = hexcol('#2a170a')
    iris = lerp(inner, mid, smoothstep(0.0, 0.55, t))
    iris = lerp(iris, outer, smoothstep(0.6, 1.0, t))
    iris = iris * (0.75 + 0.45 * fib)[..., None]
    col = np.where((rr < R_pupil)[..., None], hexcol('#020202'), iris)
    col = np.where((rr > R_iris)[..., None], hexcol('#0e0a08'), col)
    # spherical shading (darker toward the rim, lower-right)
    shade = 1.0 - 0.45 * smoothstep(0.5, 1.0, rr) - 0.15 * np.clip(dx + dy, 0, 1)
    col = col * shade[..., None]
    # specular catch-lights
    hl = np.exp(-(((dx + 0.32) / 0.20) ** 2 + ((dy + 0.36) / 0.14) ** 2) ** 1.5)
    hl2 = np.exp(-(((dx - 0.38) / 0.09) ** 2 + ((dy - 0.40) / 0.07) ** 2) ** 1.5) * 0.55
    gloss = 0.035 * smoothstep(0.9, 0.2, np.sqrt((dx + 0.2) ** 2 + (dy + 0.25) ** 2))
    gloss = gloss * np.where(rr < R_pupil, 0.25, 1.0)
    col = col + (hl + hl2 + gloss)[..., None] * np.array([0.95, 0.97, 1.0], np.float32)
    col = np.clip(col, 0, 1)
    a = smoothstep(R_ball, R_ball - 0.02, rr)
    # downsample
    col = col.reshape(S, ss, S, ss, 3).mean((1, 3))
    a = a.reshape(S, ss, S, ss).mean((1, 3))
    col = dilate_color(col, a)
    save_srgb(f'{out}/birds/eye.png', col, alpha=a)


TEXTURES = {
    'feather_detail': feather_detail,
    'wing_feathers': wing_feathers,
    'eye': eye,
}
