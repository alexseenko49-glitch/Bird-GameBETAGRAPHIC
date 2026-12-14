"""Supersampled, optionally torus-wrapped PIL canvases for stamping strokes/shapes.

A WrapCanvas holds several parallel layers (e.g. colour + height + mask) that receive the
same geometry, so a blade/needle/pebble drawn once lands consistently in every map.
"""
import math

import numpy as np
from PIL import Image, ImageDraw

from . import core
from .core import wrapped_offsets


class WrapCanvas:
    def __init__(self, w, h, ss=2, layers=None, wrap=True):
        """layers: dict name -> (mode, fill). Coordinates passed to draw calls are in
        final-image pixels; they are scaled by `ss` internally."""
        self.w, self.h, self.ss, self.wrap = w, h, ss * core.K, wrap
        ss = self.ss
        layers = layers or {'rgb': ('RGB', (0, 0, 0))}
        self.img = {k: Image.new(m, (w * ss, h * ss), f) for k, (m, f) in layers.items()}
        self.drw = {k: ImageDraw.Draw(v) for k, v in self.img.items()}

    # ---------------------------------------------------------------- primitives
    def _offsets(self, xs, ys, pad):
        if not self.wrap:
            return [(0, 0)]
        return wrapped_offsets(min(xs) - pad, min(ys) - pad, max(xs) + pad, max(ys) + pad, self.w, self.h)

    def polyline(self, pts, width, values, joint=True):
        """pts: list of (x,y); values: dict layer -> colour (or list per segment)."""
        s = self.ss
        xs = [p[0] for p in pts]
        ys = [p[1] for p in pts]
        pad = (max(width) if isinstance(width, (list, tuple)) else width) + 2
        for ox, oy in self._offsets(xs, ys, pad):
            sp = [((x + ox) * s, (y + oy) * s) for x, y in pts]
            for k, v in values.items():
                d = self.drw[k]
                if isinstance(v, list):
                    for i in range(len(sp) - 1):
                        wv = width[i] if isinstance(width, (list, tuple)) else width
                        d.line([sp[i], sp[i + 1]], fill=v[i], width=max(1, int(round(wv * s))))
                else:
                    wv = width if not isinstance(width, (list, tuple)) else max(width)
                    d.line(sp, fill=v, width=max(1, int(round(wv * s))), joint='curve' if joint else None)

    def polygon(self, pts, values):
        s = self.ss
        xs = [p[0] for p in pts]
        ys = [p[1] for p in pts]
        for ox, oy in self._offsets(xs, ys, 2):
            sp = [((x + ox) * s, (y + oy) * s) for x, y in pts]
            for k, v in values.items():
                self.drw[k].polygon(sp, fill=v)

    def ellipse(self, cx, cy, rx, ry, values, angle=0.0, n=20):
        if angle == 0.0:
            s = self.ss
            for ox, oy in self._offsets([cx - rx, cx + rx], [cy - ry, cy + ry], 2):
                bb = [(cx - rx + ox) * s, (cy - ry + oy) * s, (cx + rx + ox) * s, (cy + ry + oy) * s]
                for k, v in values.items():
                    self.drw[k].ellipse(bb, fill=v)
        else:
            ca, sa = math.cos(angle), math.sin(angle)
            pts = []
            for i in range(n):
                t = 2 * math.pi * i / n
                x, y = rx * math.cos(t), ry * math.sin(t)
                pts.append((cx + x * ca - y * sa, cy + x * sa + y * ca))
            self.polygon(pts, values)

    # ---------------------------------------------------------------- output
    def get(self, name, resample=Image.LANCZOS):
        im = self.img[name]
        ow, oh = self.w * core.K, self.h * core.K
        if im.size != (ow, oh):
            im = im.resize((ow, oh), Image.BOX)
        return np.asarray(im, dtype=np.float32) / 255.0

    def get_ss(self, name):
        return np.asarray(self.img[name], dtype=np.float32) / 255.0


def bezier(p0, p1, p2, n=6):
    """Quadratic bezier points."""
    out = []
    for i in range(n + 1):
        t = i / n
        a = (1 - t) ** 2
        b = 2 * (1 - t) * t
        c = t * t
        out.append((a * p0[0] + b * p1[0] + c * p2[0], a * p0[1] + b * p1[1] + c * p2[1]))
    return out


def tapered_blade(p0, p1, p2, w0, w1=0.0, n=8):
    """Polygon of a tapered curved blade along a quadratic bezier."""
    pts = bezier(p0, p1, p2, n)
    left, right = [], []
    for i, (x, y) in enumerate(pts):
        j0, j1 = max(i - 1, 0), min(i + 1, n)
        dx = pts[j1][0] - pts[j0][0]
        dy = pts[j1][1] - pts[j0][1]
        l = math.hypot(dx, dy) or 1.0
        nx, ny = -dy / l, dx / l
        t = i / n
        wd = (w0 + (w1 - w0) * t) * 0.5
        left.append((x + nx * wd, y + ny * wd))
        right.append((x - nx * wd, y - ny * wd))
    return left + right[::-1]
