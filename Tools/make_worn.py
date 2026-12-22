"""Paints the worn surfaces of everything that stands in the restaurant, one picture per kind, each with its bumps.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_worn.py -- <png_dir>
Like make_textures.py: they repeat and only lighten or darken. Which thing gets which: Tools/surfaces.py. How large: Editor/WornSurfaces.cs.
"""
import os

_src = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_textures.py")
with open(_src, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\ngrass()\n")[0], _src, "exec"))
rng = np.random.default_rng(21)


def bumps(name, height, strength):
    """Light and shade for small unevenness, made out of a height per pixel."""
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strength
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * strength
    n = np.stack([-dx, -dy, np.ones_like(dx)], -1)
    save(name + "_N", n / np.linalg.norm(n, axis=-1, keepdims=True) * .5 + .5)


def blots(w, h, nx, ny, at, soft):
    """Irregular spots, harder at the rim like something that has dried."""
    return step(cloud(w, h, nx, ny), at, soft)


def ring(c, x, y, r, a):
    """Left behind by a wet glass."""
    h, w, _ = c.shape
    m = int(r + 8)
    Y, X = np.mgrid[-m:m, -m:m]
    d, t = np.abs(np.hypot(X, Y) - r), np.arctan2(Y, X)
    k = np.clip(1 - d / 4.5, 0, 1) * (.55 + .45 * np.sin(t * 1.5 + rng.uniform(0, 6))) * a
    i = np.ix_((int(y) + Y[:, 0]) % h, (int(x) + X[0]) % w)
    c[i] *= 1 - k[..., None] * np.array([.6, .75, .9])


def scratches(c, count, long, color, a, spread=6.3, around=0):
    h, w, _ = c.shape
    for _ in range(count):
        l, t = rng.uniform(*long), around + rng.uniform(-spread / 2, spread / 2)
        stroke(c, rng.uniform(0, w), rng.uniform(0, h), np.cos(t) * l, np.sin(t) * l, rng.uniform(.5, 1.1), .3, color, rng.uniform(.3, 1) * a)


def wood(n=1024):
    """1.6 metres along the grain, 0.8 across."""
    c = np.full((n, n, 3), .9)
    wave = noise(n, n, 3, 5) * .035 + noise(n, n, 7, 9) * .012
    y = (np.arange(n) / n)[:, None] + wave
    line = np.interp(y % 1, np.arange(257) / 256, np.append(g := rng.uniform(-1, 1, 256), g[0]))
    broad = np.interp(y % 1, np.arange(41) / 40, np.append(g := rng.uniform(-1, 1, 40), g[0]))
    grain_ = line * .5 + broad * .5
    c *= (1 + grain_ * .085)[..., None] * np.array([1, .99, .975])
    c = blend(c, (.8, .76, .7), step(grain_, .52, .25) * .55)
    for _ in range(1500):       # pores
        x, l = rng.uniform(0, n), rng.uniform(8, 46)
        stroke(c, x, rng.uniform(0, n), l, rng.uniform(-1, 1), .9, .3, (.8, .76, .7), rng.uniform(.2, .7))
    c = blend(c, (.88, .85, .8), blots(n, n, 4, 4, .16, .09) * .8)
    c = blend(c, (1.07, 1.06, 1.04), blots(n, n, 5, 4, .18, .1) * .8)
    c = blend(c, (.88, .85, .8), blots(n, n, 8, 7, .42, .07) * .5)
    scratches(c, 60, (20, 120), (1.12, 1.11, 1.08), .6, 1.2)
    scratches(c, 40, (15, 70), (.78, .75, .7), .6, 1.6)
    ring(c, 300, 260, 42, .22)
    ring(c, 720, 700, 38, .17)
    save("WornWood", c)
    bumps("WornWood", grain_ + c.mean(-1) * 4, 1.1)


def paint(n=2048):
    """2 x 2 metres; the bottom of the picture is the floor."""
    c = np.full((n, n, 3), .93)
    z = (np.arange(n) / n * 2)[:, None]
    c = blend(c, (1.05, 1.05, 1.04), blots(n, n, 6, 6, .12, .12) * .9)
    c = blend(c, (.945, .94, .925), blots(n, n, 5, 5, .1, .16) * .9)
    c = blend(c, (.95, .945, .93), blots(n, n, 11, 11, .24, .12) * .7)
    c = blend(c, (.92, .905, .88), blots(n, n, 18, 18, .46, .05) * .5)
    c *= (1 + noise(n, n, 260, 260) * .012 + noise(n, n, 60, 60) * .012)[..., None]
    edge = cloud(n, n, 22, 6) * .12 + cloud(n, n, 6, 2, 2) * .06        # splashed and kicked from below
    c = blend(c, (.94, .92, .88), step(edge - z, -.3, .16) * .8)
    c = blend(c, (.9, .87, .81), step(edge - z, -.13, .08) * .85)
    c = blend(c, (.86, .82, .76), step(edge - z, -.035, .04) * .8)
    for _ in range(46):         # something ran down here
        x, y0, l, r = rng.uniform(0, n), rng.uniform(.25, .98) * n, rng.uniform(.06, .4) * n / 2, rng.uniform(2, 6)
        Y = np.arange(max(0, int(y0 - l)), int(y0))
        for k in range(-int(r) - 1, int(r) + 2):
            t = (y0 - Y) / l
            a = np.clip(1.1 - np.abs(k + np.sin(Y * .021 + x) * 1.6) / r, 0, 1) * (1 - t) ** .5 * .13
            c[Y, int(x + k) % n] *= (1 - a)[:, None] * np.array([1, .99, .96])
    for _ in range(26):         # fingers and cloths
        x, y0, t = rng.uniform(0, n), rng.uniform(.3, 1) * n, rng.uniform(-.5, .5)
        for k in range(rng.integers(3, 6)):
            l = rng.uniform(40, 130)
            stroke(c, x, y0 + k * rng.uniform(13, 20), np.cos(t) * l, np.sin(t) * l, rng.uniform(4, 8), 2, (.93, .92, .9) if rng.random() < .6 else (1.05, 1.05, 1.05), .5)
    scratches(c, 260, (14, 110), (1.12, 1.12, 1.11), .7)
    scratches(c, 170, (10, 80), (.78, .76, .73), .6)
    flat = np.zeros((n, n))
    for _ in range(90):         # chipped off
        x, y0, r = rng.uniform(0, n), rng.beta(.8, 1.6) * n, rng.uniform(2, 8.5)
        m = int(r * 2)
        Y, X = np.mgrid[-m:m, -m:m]
        p, a = rng.uniform(0, 6.3, 3), np.arctan2(Y, X)
        d = np.hypot(X, Y) - r * (.8 + .22 * np.sin(2 * a + p[0]) + .18 * np.sin(5 * a + p[1]))
        i = np.ix_((int(y0) + Y[:, 0]) % n, (int(x) + X[0]) % n)
        k = np.clip(.5 - d, 0, 1)
        c[i] *= 1 - k[..., None] * np.array([.3, .33, .36])
        flat[i] -= k
    save("WornPaint", c)
    bumps("WornPaint", noise(n, n, 130, 130) * .25 + cloud(n, n, 9, 9) * 2 + flat * .8, .55)


def metal(n=1024):
    """1 x 1 metre, brushed sideways."""
    c = np.full((n, n, 3), .9)
    brush = noise(n, n, 5, 512) * .5 + noise(n, n, 11, 340) * .5
    c *= (1 + brush * .035)[..., None]
    c = blend(c, (1.09, 1.09, 1.09), blots(n, n, 4, 4, .12, .16) * .8)
    c = blend(c, (.93, .93, .92), blots(n, n, 4, 5, .1, .22) * .85)
    c = blend(c, (.93, .915, .89), blots(n, n, 9, 9, .4, .1) * .5)
    c = blend(c, (1.05, 1.05, 1.06), blots(n, n, 16, 14, .4, .06) * .5)         # dried drops
    for _ in range(30):         # wiped in arcs
        x, y0, r, a0 = rng.uniform(0, n), rng.uniform(0, n), rng.uniform(70, 190), rng.uniform(0, 6.3)
        for k in range(9):
            a = a0 + k * .13
            stroke(c, x + np.cos(a) * r, y0 + np.sin(a) * r, -np.sin(a) * r * .13, np.cos(a) * r * .13, 7, 7, (.97, .97, .965), .6)
    scratches(c, 330, (12, 130), (1.13, 1.13, 1.13), .7)
    scratches(c, 190, (8, 70), (.8, .8, .81), .6)
    for _ in range(45):
        stroke(c, rng.uniform(0, n), rng.uniform(0, n), 1, 1, rng.uniform(1, 4), 1, (.78, .74, .68), .6)
    save("WornMetal", c)
    bumps("WornMetal", brush * .3 + cloud(n, n, 6, 6) * 1.2, .6)


def stone(n=1024):
    """1 x 1 metre."""
    c = np.full((n, n, 3), .9)
    rough = cloud(n, n, 9, 9, 6)
    c = blend(c, (1.08, 1.07, 1.05), step(rough, .1, .2) * .9)
    c = blend(c, (.87, .86, .85), step(-rough, .12, .3) * .7)
    c = blend(c, (.93, .92, .89), blots(n, n, 3, 3, .14, .16) * .8)
    for _ in range(9000):
        stroke(c, rng.uniform(0, n), rng.uniform(0, n), rng.uniform(-2, 2), rng.uniform(-2, 2), rng.uniform(.6, 2.4), .6, (.74, .73, .72) if rng.random() < .55 else (1.16, 1.15, 1.13), rng.uniform(.25, .8))
    for _ in range(5):
        crack(c, rng.uniform(0, n), rng.uniform(0, n), rng.uniform(60, 200), rng.uniform(0, 6.3), 1.1, (.72, .7, .68), .7)
    save("WornStone", c)
    bumps("WornStone", rough * 5 + c.mean(-1) * 2.5, 1.0)


def cloth(n=512):
    """0.4 x 0.4 metres."""
    c = np.full((n, n, 3), .91)
    Y, X = np.mgrid[0:n, 0:n]
    k = 2 * np.pi * 64 / n
    over = np.sin(X * k) * np.sin(Y * k) > 0
    weave = np.where(over, np.abs(np.sin(X * k)), np.abs(np.sin(Y * k)))
    c *= (1 + (weave - .6) * .13 + noise(n, n, 5, 200) * .03 + noise(n, n, 200, 5) * .03)[..., None]
    c = blend(c, (.945, .94, .92), blots(n, n, 3, 3, .12, .16) * .9)
    c = blend(c, (1.06, 1.06, 1.05), blots(n, n, 3, 3, .16, .12) * .8)
    c = blend(c, (.92, .9, .87), blots(n, n, 5, 5, .4, .08) * .4)
    save("WornCloth", c)
    bumps("WornCloth", weave + cloud(n, n, 4, 4) * 2, .9)


def food(n=512):
    """0.3 x 0.3 metres."""
    c = np.full((n, n, 3), .93)
    c = blend(c, (1.07, 1.06, 1.02), blots(n, n, 7, 7, .12, .12) * .9)
    c = blend(c, (.94, .91, .86), blots(n, n, 6, 6, .12, .25) * .8)
    c = blend(c, (.9, .85, .78), blots(n, n, 14, 14, .42, .12) * .4)
    pits = noise(n, n, 90, 90)
    c *= (1 + pits * .045)[..., None]
    save("WornFood", c)
    bumps("WornFood", pits * .8 + cloud(n, n, 12, 12) * 3, .9)


def china(n=512):
    """0.5 x 0.5 metres: clean, but used."""
    c = np.full((n, n, 3), .96)
    c = blend(c, (1.03, 1.03, 1.03), blots(n, n, 4, 4, .12, .15) * .8)
    c = blend(c, (.95, .945, .93), blots(n, n, 5, 5, .13, .1) * .8)
    scratches(c, 70, (8, 60), (.88, .87, .86), .5)
    for _ in range(40):
        stroke(c, rng.uniform(0, n), rng.uniform(0, n), 1, 0, rng.uniform(.6, 1.8), .6, (.82, .79, .74), .5)
    save("WornChina", c)
    bumps("WornChina", cloud(n, n, 5, 5) * 2, .4)


def skin(n=512):
    """0.4 x 0.4 metres of fish: rows of small scales, blotches and freckles."""
    c = np.full((n, n, 3), .93)
    Y, X = np.mgrid[0:n, 0:n] + .5
    s, best, rim = n / 16, np.full((n, n), -1.0), np.zeros((n, n))
    for row in range(-1, 34):       # every row lies over the one above it
        cy = row * s / 2
        cx = (np.floor(X / s - .5 * (row % 2)) + .5 + .5 * (row % 2)) * s
        d = np.hypot((X - cx) / .98, (Y - cy) / .95) / (s * .56)
        on = (d < 1) & (Y <= cy + s * .5) & (best < 0)
        best[on], rim[on] = 1, d[on]
    c *= (1 + (.5 - rim ** 4) * .075)[..., None]
    c = blend(c, (1.07, 1.06, 1.03), blots(n, n, 4, 4, .12, .14) * .9)
    c = blend(c, (.94, .93, .925), blots(n, n, 4, 4, .12, .2) * .8)
    c = blend(c, (.9, .885, .87), blots(n, n, 14, 14, .5, .08) * .5)
    save("WornSkin", c)
    bumps("WornSkin", -rim ** 3 * .9 + cloud(n, n, 5, 5) * 1.5, 1.0)


wood()
paint()
metal()
stone()
cloth()
food()
china()
skin()
print("DONE")
