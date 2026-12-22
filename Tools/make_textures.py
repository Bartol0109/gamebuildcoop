"""Paints the surfaces: grass, plaster, floor tiles and a fine grain for sand and stone.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_textures.py -- <png_dir>
All of them repeat without a seam. They only lighten and darken: the colour itself is in the material (RestaurantBuilder, Surface),
so one picture serves every wall. Row 0 is the bottom. make_map.py gives every face its coordinates in metres.
"""
import os
import sys

import bpy
import numpy as np

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)


def save(name, c):
    h, w, _ = c.shape
    px = np.ones((h, w, 4), np.float32)
    px[..., :3] = np.clip(c, 0, 1)
    img = bpy.data.images.new(name, w, h)
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw, img.file_format = os.path.join(OUT, name + ".png"), "PNG"
    img.save()
    print("TEXTURE", name, w, h, "mean", np.round(c.mean((0, 1)), 3))


def noise(w, h, nx, ny):
    """Smooth, repeating, -1 to 1: nx x ny random values with soft steps in between."""
    g = rng.uniform(-1, 1, (ny, nx))
    x, y = np.arange(w) / w * nx, np.arange(h) / h * ny
    i, j = x.astype(int), y.astype(int)
    f = lambda t: t * t * t * (t * (t * 6 - 15) + 10)
    u, v = f(x - i)[None, :], f(y - j)[:, None]
    a, b = g[np.ix_(j, i)], g[np.ix_(j, (i + 1) % nx)]
    c, d = g[np.ix_((j + 1) % ny, i)], g[np.ix_((j + 1) % ny, (i + 1) % nx)]
    return (a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v


def cloud(w, h, nx, ny, octaves=4):
    out, k, total = 0, 1.0, 0
    for o in range(octaves):
        out = out + noise(w, h, nx * 2 ** o, ny * 2 ** o) * k
        total += k
        k *= .5
    return out / total


step = lambda x, at, soft: np.clip((x - at) / soft + .5, 0, 1)


def blend(c, color, a):
    return c * (1 - a[..., None]) + c * np.array(color) * a[..., None]


def stroke(c, px, py, dx, dy, r0, r1, color, a):
    """A short tapering line; runs on over the edges of the picture."""
    h, w, _ = c.shape
    m = int(max(r0, r1) + 2)
    x0, x1, y0, y1 = int(min(px, px + dx)) - m, int(max(px, px + dx)) + m, int(min(py, py + dy)) - m, int(max(py, py + dy)) + m
    X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
    t = np.clip(((X - px) * dx + (Y - py) * dy) / max(1e-6, dx * dx + dy * dy), 0, 1)
    d = np.hypot(X - px - dx * t, Y - py - dy * t) - (r0 + (r1 - r0) * t)
    k = (np.clip(.5 - d, 0, 1) * a)[..., None]
    i = np.ix_(np.arange(y0, y1 + 1) % h, np.arange(x0, x1 + 1) % w)
    c[i] = c[i] * (1 - k) + c[i] * np.array(color) * k


def crack(c, x, y, length, angle, r=1.5, color=(.72, .68, .64), a=.8):
    while length > 0:
        s = rng.uniform(14, 34)
        angle += rng.uniform(-.7, .7)
        dx, dy = np.cos(angle) * s, np.sin(angle) * s
        stroke(c, x, y, dx, dy, r, max(.6, r - .15), color, a)
        if rng.random() < .16 and length > 80:
            crack(c, x, y, length * .4, angle + rng.choice((-1, 1)) * rng.uniform(.6, 1.1), r * .7, color, a)
        x, y, r, length = x + dx, y + dy, max(.6, r - .1), length - s


def grass(n=2048):
    """12 x 12 metres."""
    c = np.full((n, n, 3), .9)
    big, mid = cloud(n, n, 5, 5), cloud(n, n, 13, 13, 3)
    c = blend(c, (1.09, 1.06, .86), step(big + mid * .25, .12, .05) * .75)       # sunny patches
    c = blend(c, (1.06, 1.02, .8), step(big + mid * .25, .34, .05) * .6)
    c = blend(c, (.84, .91, .88), step(-big + mid * .3, .13, .05) * .75)        # lush ones
    c = blend(c, (.87, .92, .9), step(-big + mid * .3, .33, .05) * .7)
    c = blend(c, (1.2, 1.0, .85), step(cloud(n, n, 9, 9, 3), .42, .06) * .55)     # dry spots
    for _ in range(15000):
        a, l = rng.normal(np.pi / 2, .6), rng.uniform(9, 22)
        dark = rng.random() < .55
        stroke(c, rng.uniform(0, n), rng.uniform(0, n), np.cos(a) * l, np.sin(a) * l, rng.uniform(.8, 1.6), .3, (.8, .86, .82) if dark else (1.15, 1.12, .95), rng.uniform(.4, .85))
    save("Grass", c)


def plaster(w=4096, h=1024):
    """12 metres long and exactly as high as a wall, 3 metres."""
    c = np.full((h, w, 3), .94)
    z = (np.arange(h) / h * 3)[:, None]
    c = blend(c, (1.045, 1.04, 1.02), step(cloud(w, h, 14, 4), .13, .07) * .9)
    c = blend(c, (.945, .935, .92), step(cloud(w, h, 11, 3), .16, .06) * .95)
    c = blend(c, (.95, .94, .925), step(cloud(w, h, 17, 5), .27, .05) * .9)
    c *= (1 + noise(w, h, 90, 160) * .012 + noise(w, h, 500, 90) * .01)[..., None]        # the trowel
    # dirt climbs up from the floor, and a little comes down from the roof
    edge = cloud(w, h, 40, 8) * .2 + cloud(w, h, 9, 2, 2) * .16
    c = blend(c, (.95, .93, .89), step(edge - z, -.42, .05))
    c = blend(c, (.93, .895, .84), step(edge - z, -.2, .04))
    c = blend(c, (.95, .96, .86), step(cloud(w, h, 24, 6) * .35 - z, -.16, .05) * .8)
    c = blend(c, (.94, .92, .89), step(edge + z, 2.86, .06))
    for _ in range(30):          # where rain ran down
        x, l, r = rng.uniform(0, w), rng.uniform(.25, 1.15) * h / 3, rng.uniform(5, 15)
        Y = np.arange(h - int(l), h)
        for k in range(-int(r), int(r) + 1):
            fall = (Y - (h - l)) / l
            a = np.clip(1.15 - np.abs(k + np.sin(Y * .03 + x) * 2.5) / (r * (.35 + .65 * fall)), 0, 1) * fall ** .6 * .11
            c[Y, int(x + k) % w] *= (1 - a)[:, None] * np.array([1, .99, .97])
    for _ in range(26):          # chips: the lighter coat shows, its upper edge throws a shadow
        x0, y0, r = int(rng.uniform(0, w)), int(rng.uniform(.12, .9) * h), rng.uniform(14, 58)
        m = int(r * 1.5)
        Y, X = np.mgrid[-m:m, -m:m]
        phase, a = rng.uniform(0, 6.3, 4), np.arctan2(Y, X)
        d = np.hypot(X / 1.25, Y) - r * (.75 + .16 * np.sin(2 * a + phase[0]) + .12 * np.sin(3 * a + phase[1]) + .08 * np.sin(7 * a + phase[2]))
        lit = np.hypot(X / 1.25, Y + 4) - r * (.75 + .16 * np.sin(2 * a + phase[0]) + .12 * np.sin(3 * a + phase[1]) + .08 * np.sin(7 * a + phase[2]))
        ok = (y0 + Y[:, 0] >= 0) & (y0 + Y[:, 0] < h)
        i = np.ix_((y0 + Y[:, 0])[ok], (x0 + X[0]) % w)
        hole, inner = np.clip(.5 - d, 0, 1)[ok][..., None], np.clip(.5 - lit, 0, 1)[ok][..., None]
        c[i] = c[i] * (1 - hole) + c[i] * (np.array([.78, .76, .73]) * (1 - inner) + np.array([1.05, 1.06, 1.07]) * inner) * hole
    for _ in range(15):
        crack(c, rng.uniform(0, w), rng.uniform(.15, .95) * h, rng.uniform(90, 330), rng.choice((-1.2, -1.9, 1.3, .3)))
    save("Plaster", c)


def plain(n=1024):
    """Plaster without a top and a bottom, 6 x 6 metres, for the houses."""
    c = np.full((n, n, 3), .94)
    c = blend(c, (1.045, 1.04, 1.02), step(cloud(n, n, 6, 6), .13, .08) * .9)
    c = blend(c, (.94, .93, .915), step(cloud(n, n, 5, 5), .15, .07) * .95)
    c *= (1 + noise(n, n, 60, 110) * .014)[..., None]
    for _ in range(6):
        crack(c, rng.uniform(0, n), rng.uniform(0, n), rng.uniform(60, 180), rng.choice((-1.2, 1.3, .3)), 1.1)
    save("PlasterPlain", c)


def tiles(n=2048, count=16):
    """16 x 16 tiles, 7.2 metres."""
    c, s = np.ones((n, n, 3)), n // count
    Y, X = np.mgrid[0:s, 0:s] + .5
    grout = 3.2
    for j in range(count):
        for i in range(count):
            tone = .9 + rng.normal(0, .028)
            warm = rng.normal(0, .014)
            if rng.random() < .09:
                tone -= .07
            corner = 7
            dx, dy = np.maximum(0, corner + grout - np.minimum(X, s - X)), np.maximum(0, corner + grout - np.minimum(Y, s - Y))
            edge = np.where((dx > 0) & (dy > 0), corner - np.hypot(dx, dy), np.minimum(np.minimum(X, s - X), np.minimum(Y, s - Y)) - grout)
            if rng.random() < .07:          # a corner is missing
                cx, cy, r = rng.choice((0, s)), rng.choice((0, s)), rng.uniform(13, 26)
                edge = np.minimum(edge, np.abs(X - cx) + np.abs(Y - cy) * 1.3 - r)
            t = np.full((s, s, 3), tone) * np.array([1 + warm, 1, 1 - warm])
            rim = np.clip(1 - np.abs(edge - 2) / 2.4, 0, 1)
            light = np.where((Y > s - 13) | (X < 13), 1.05, .94)       # a soft edge, lit from one side
            t *= (1 + rim * (light - 1))[..., None]
            k = np.clip(edge + .5, 0, 1)[..., None]
            c[j * s:(j + 1) * s, i * s:(i + 1) * s] = t * k + np.array([.66, .64, .6]) * (1 - k)
    c *= (1 + noise(n, n, 300, 300) * .016)[..., None]
    c = blend(c, (.94, .925, .9), step(cloud(n, n, 6, 6), .2, .1) * .8)        # where people walk
    c = blend(c, (1.03, 1.03, 1.03), step(cloud(n, n, 5, 5), .22, .12) * .8)
    for _ in range(7):
        crack(c, rng.uniform(0, n), rng.uniform(0, n), rng.uniform(50, 130), rng.uniform(0, 6.3), 1, (.74, .72, .7))
    save("Tiles", c)


def grain(n=1024):
    """Sand, gravel, asphalt and paving: 5 x 5 metres."""
    c = np.full((n, n, 3), .94)
    c = blend(c, (1.05, 1.045, 1.03), step(cloud(n, n, 5, 5), .12, .1) * .8)
    c = blend(c, (.95, .94, .92), step(cloud(n, n, 6, 6), .14, .1) * .9)
    for _ in range(5200):
        stroke(c, rng.uniform(0, n), rng.uniform(0, n), rng.uniform(-2, 2), rng.uniform(-2, 2), rng.uniform(.7, 2.2), rng.uniform(.7, 1.6), (.86, .84, .8) if rng.random() < .6 else (1.1, 1.1, 1.08), rng.uniform(.4, .9))
    save("Grain", c)


grass()
plaster()
plain()
tiles()
grain()
print("DONE")
