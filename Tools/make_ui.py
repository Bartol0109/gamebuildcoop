"""Paints the panels, buttons and small icons of the interface.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_ui.py -- <png_dir>
Everything is drawn from formulas, twice as large as needed and then halved, so edges are smooth.
Coordinates are pixels from the top left corner.
"""
import os
import sys

import bpy
import numpy as np

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
os.makedirs(OUT, exist_ok=True)
SS = 2

rgb = lambda h: np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.Y, self.X = np.mgrid[0:h * SS, 0:w * SS].astype(np.float64)
        self.X, self.Y = (self.X + .5) / SS, (self.Y + .5) / SS
        self.c = np.zeros((h * SS, w * SS, 3))
        self.a = np.zeros((h * SS, w * SS))

    def over(self, color, alpha):
        alpha = np.clip(alpha, 0, 1)
        out = alpha + self.a * (1 - alpha)
        color = np.broadcast_to(color, self.c.shape)
        k = np.divide(alpha, out, out=np.zeros_like(out), where=out > 0)[..., None]
        self.c = color * k + self.c * (1 - k)
        self.a = out

    def save(self, name):
        pre = self.c * self.a[..., None]
        half = lambda q: (q[0::2, 0::2] + q[1::2, 0::2] + q[0::2, 1::2] + q[1::2, 1::2]) / 4
        a = half(self.a)
        c = np.stack([half(pre[..., i]) for i in range(3)], -1)
        c = np.divide(c, a[..., None], out=np.zeros_like(c), where=a[..., None] > 0)
        # colour bleeds into the empty pixels, so scaling never shows a dark fringe
        for _ in range(3):
            empty = a <= 0.003
            near = sum(np.roll(c * (a > .003)[..., None], s, ax) for s, ax in ((1, 0), (-1, 0), (1, 1), (-1, 1)))
            count = sum(np.roll((a > .003).astype(float), s, ax) for s, ax in ((1, 0), (-1, 0), (1, 1), (-1, 1)))
            c = np.where((empty & (count > 0))[..., None], near / np.maximum(count, 1)[..., None], c)
            a = np.where(empty & (count > 0), .0031, a)
        a = np.where(a < .0035, 0, a)
        px = np.ones((self.h, self.w, 4), np.float32)
        px[..., :3], px[..., 3] = np.clip(c, 0, 1), a
        img = bpy.data.images.new(name, self.w, self.h, alpha=True)
        img.alpha_mode = "STRAIGHT"
        img.pixels.foreach_set(px[::-1].ravel())
        img.filepath_raw, img.file_format = os.path.join(OUT, name + ".png"), "PNG"
        img.save()
        print("UI", name, self.w, self.h)


cover = lambda d: np.clip(.5 - d * SS, 0, 1)                       # distance to coverage
mix = lambda a, b, t: a + (b - a) * np.clip(t, 0, 1)[..., None]


def rbox(X, Y, x0, y0, x1, y1, r):
    cx, cy, hw, hh = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2, (y1 - y0) / 2
    qx, qy = np.abs(X - cx) - hw + r, np.abs(Y - cy) - hh + r
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


def polyline(X, Y, pts):
    d = np.full(X.shape, 1e9)
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        dx, dy = x1 - x0, y1 - y0
        t = np.clip(((X - x0) * dx + (Y - y0) * dy) / (dx * dx + dy * dy + 1e-9), 0, 1)
        d = np.minimum(d, np.hypot(X - x0 - t * dx, Y - y0 - t * dy))
    return d


def curve(p0, p1, p2, p3, n=24):
    t = np.linspace(0, 1, n)[:, None]
    p0, p1, p2, p3 = map(np.array, (p0, p1, p2, p3))
    q = (1 - t) ** 3 * p0 + 3 * (1 - t) ** 2 * t * p1 + 3 * (1 - t) * t ** 2 * p2 + t ** 3 * p3
    return [tuple(v) for v in q]


def shadow(c, d, soft=10, strength=.35):
    c.over(rgb("1E0E06"), np.clip(1 - d / soft, 0, 1) ** 2 * strength)


# ---------------------------------------------------------------- the look: dark brown bars, cream cards, golden accents
BROWN = dict(base=rgb("5B3222"), dark=rgb("43241A"), line=rgb("33190F"), shine=rgb("7A4A32"))
CREAM = dict(base=rgb("FBEACB"), dark=rgb("EBCB9B"), line=rgb("6B3E22"), shine=rgb("FFF8E6"))
YELLOW = dict(base=rgb("FFC93A"), dark=rgb("F29F16"), line=rgb("7A430F"), shine=rgb("FFE88F"))
GREEN = dict(base=rgb("74C33A"), dark=rgb("4C9A26"), line=rgb("2C5A17"), shine=rgb("B3E673"))
RED = dict(base=rgb("F2624A"), dark=rgb("CF3D2C"), line=rgb("7A1D12"), shine=rgb("FFA58F"))
TAN = rgb("E0A968")


def soft(c, d, pal, y0, y1, rim=TAN, edge=2.4, band=3.2):
    """A flat rounded shape: outline, a thin warm rim, a gentle fade from top to bottom and a light line under the rim."""
    v = (c.Y - y0) / (y1 - y0)
    col = mix(np.broadcast_to(pal["base"], c.c.shape), pal["dark"], np.clip((v - .45) / .55, 0, 1) ** 1.5 * .75)
    col = mix(col, pal["shine"], np.clip(1 - v / .4, 0, 1) * .5)
    c.over(pal["line"], cover(d))
    if rim is not None:
        c.over(mix(np.broadcast_to(rim, c.c.shape), rgb("B97A3E"), v), cover(d + edge))
        d = d + band
        c.over(pal["line"], cover(d + edge) * .55)
        edge += 1
    c.over(col, cover(d + edge))
    c.over(pal["shine"], cover(np.abs(d + edge + 2.6) - .9) * np.clip(1 - v / .35, 0, 1) * .85)


def slab(name, w, h, pal, r, rim=TAN, drop=4):
    c = Canvas(w, h)
    shadow(c, rbox(c.X, c.Y - 3, 5, 4, w - 5, h - 7, r), 6, .3)
    soft(c, rbox(c.X, c.Y, 3, 2, w - 3, h - drop - 2, r), pal, 2, h - drop - 2, rim)
    c.save(name)


def panel():
    """A cream sheet in a thick brown frame. Stretched to any size, so nothing is drawn in its middle."""
    n = 200
    c = Canvas(n, n)
    shadow(c, rbox(c.X, c.Y - 5, 8, 6, n - 8, n - 10, 44), 9, .35)
    soft(c, rbox(c.X, c.Y, 4, 4, n - 4, n - 9, 44), dict(BROWN, dark=BROWN["base"], shine=BROWN["base"]), 4, n - 9)
    inner = rbox(c.X, c.Y, 22, 22, n - 22, n - 27, 30)
    c.over(BROWN["line"], cover(inner - 2))
    c.over(CREAM["base"], cover(inner))
    c.over(CREAM["dark"], np.clip(1 + inner / 7, 0, 1) * cover(inner) * .8)
    c.over(CREAM["shine"], cover(np.abs(inner + 3.2) - 1) * (c.Y < 60) * .8)
    c.save("panel")


def banner(name, w, h):
    """A golden ribbon with folded ends."""
    c = Canvas(w, h)
    straight = c.Y
    c.Y = straight - h * .12 * ((c.X - w / 2) / (w / 2)) ** 2
    t, b, side = h * .06, h * .74, w * .1
    for s in (0, 1):
        X = c.X if s == 0 else w - c.X
        tail = np.maximum(np.maximum(t + h * .13 - c.Y, c.Y - (b + h * .1)), np.maximum(6 + h * .16 * (1 - np.abs(c.Y - (t + b) / 2 - h * .115) / (h * .36)) - X, X - side * 1.5))
        soft(c, tail * .9, dict(YELLOW, base=rgb("F2A51F"), shine=rgb("FFC93A"), dark=rgb("D98310")), t, b + h * .1, None, 3.4)
        c.over(rgb("8A4B0C"), cover(np.maximum(np.maximum(side - X, X - side * 1.5), np.maximum(b - 4 - c.Y, c.Y - b - (X - side) / (side * .5) * h * .1))))
    body = rbox(c.X, c.Y, side, t, w - side, b, 22)
    shadow(c, rbox(c.X, c.Y - 5, side, t, w - side, b, 22), 8, .3)
    soft(c, body, YELLOW, t, b, None, 3.6)
    c.Y = straight
    c.save(name)


def badge(name, pal, strokes):
    c = Canvas(64, 64)
    soft(c, np.hypot(c.X - 32, c.Y - 32) - 29, pal, 3, 61, None, 3)
    d = np.minimum.reduce([polyline(c.X, c.Y, p) for p in strokes])
    c.over(pal["line"], cover(d - 5.6) * .45)
    c.over(rgb("FFFDF4"), cover(d - 4.6))
    c.save(name)


def simple():
    for name, w, h, r in (("bar", 64, 32, 15), ("round", 64, 64, 31)):
        c = Canvas(w, h)
        c.over(np.ones(3), cover(rbox(c.X, c.Y, 1, 1, w - 1, h - 1, r)))
        c.save(name)
    c = Canvas(64, 64)
    c.over(np.ones(3), cover(np.abs(np.hypot(c.X - 32, c.Y - 32) - 24) - 5))
    c.save("ring")
    c = Canvas(80, 32)          # groove of a slider
    c.over(BROWN["line"], cover(rbox(c.X, c.Y, 1, 2, 79, 30, 14)))
    c.over(rgb("4A271A"), cover(rbox(c.X, c.Y, 4, 6, 76, 28, 11)))
    c.save("groove")
    c = Canvas(56, 56)
    soft(c, np.hypot(c.X - 28, c.Y - 28) - 25, YELLOW, 3, 53, None, 3)
    c.save("knob")
    c = Canvas(60, 60)
    soft(c, rbox(c.X, c.Y, 2, 2, 58, 58, 15), CREAM, 2, 58, None, 2.8)
    c.save("key")


def faces():
    """The mood over a guest's head."""
    ink = rgb("3A1E0E")
    for name, pal in (("happy", GREEN), ("neutral", YELLOW), ("angry", RED)):
        c = Canvas(72, 72)
        soft(c, np.hypot(c.X - 36, c.Y - 36) - 33, pal, 3, 69, None, 3.4)
        for s in (-1, 1):
            x, y = 36 + s * 11, 34 if name == "angry" else 30
            c.over(ink, cover((np.hypot((c.X - x) / 4.4, (c.Y - y) / 6) - 1) * 4.4))
            if name == "angry":
                c.over(ink, cover(polyline(c.X, c.Y, [(36 + s * 5, 27.5), (36 + s * 20, 20)]) - 2.9))
        if name == "happy":
            c.over(ink, cover(polyline(c.X, c.Y, curve((20, 42), (26, 58), (46, 58), (52, 42), 16)) - 2.8))
        elif name == "neutral":
            c.over(ink, cover(polyline(c.X, c.Y, [(26, 48), (46, 48)]) - 2.7))
        else:
            c.over(ink, cover(polyline(c.X, c.Y, curve((24, 53), (29, 43), (43, 43), (48, 53), 12)) - 2.8))
        c.save("face_" + name)


def star(X, Y, cx, cy, size):
    """Distance to a star with soft points."""
    a, r = np.arctan2(X - cx, cy - Y), np.hypot(X - cx, Y - cy)
    k = np.abs((a / (2 * np.pi / 5) + .5) % 1 - .5) * 2 * np.pi / 5           # angle from the nearest point
    tip, dent = np.array((size, 0.)), np.array((.5 * size * np.cos(np.pi / 5), .5 * size * np.sin(np.pi / 5)))
    e = dent - tip
    n = np.array((e[1], -e[0])) / np.hypot(*e)
    return (r * np.cos(k) - tip[0]) * n[0] + (r * np.sin(k) - tip[1]) * n[1]


def icons():
    c = Canvas(128, 128)
    soft(c, star(c.X, c.Y, 64, 69, 45) - 9, YELLOW, 8, 118, None, 5)
    c.save("star")
    c = Canvas(128, 128)        # the coin
    soft(c, np.hypot(c.X - 64, c.Y - 64) - 59, YELLOW, 6, 122, None, 5)
    c.over(rgb("D98310"), cover(np.abs(np.hypot(c.X - 64, c.Y - 64) - 43) - 2))
    arc = [(70 + 22 * np.cos(t), 64 + 24 * np.sin(t)) for t in np.linspace(.85, 2 * np.pi - .85, 24)]
    d = np.minimum.reduce([polyline(c.X, c.Y, p) for p in (arc, [(38, 57), (68, 57)], [(38, 71), (66, 71)])])
    c.over(rgb("7A430F"), cover(d - 5))
    c.save("coin")


panel()
banner("title", 1100, 270)
slab("plank", 420, 76, BROWN, 27)
slab("button", 420, 80, CREAM, 26, None)
slab("button_gold", 340, 84, YELLOW, 26, None)
slab("button_green", 340, 84, GREEN, 26, None)
slab("button_red", 340, 84, RED, 26, None)
slab("card", 120, 100, CREAM, 22, None)
badge("check", GREEN, [[(18, 33), (28, 43), (46, 22)]])
badge("cross", RED, [[(21, 21), (43, 43)], [(43, 21), (21, 43)]])
simple()
faces()
icons()
print("DONE")
