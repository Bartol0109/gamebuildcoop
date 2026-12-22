"""The rental beach in the west: its sand, the boardwalk, the stand, the board beside it, and the sea that goes round it (COAST in make_islet.py).

Usage: blender -b --factory-startup --python-exit-code 1 -P make_beach.py -- <fbx_dir>
Sand and boardwalk lie where they belong on the map; the rest fronts to +Y, which is the direction an object faces in Unity.
"""
import os

_islet = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_islet.py")
with open(_islet, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nislet()\ntwo_islands()")[0].replace("__file__", repr(_islet)), _islet, "exec"))

WORN.update({n: () for n in ("BeachHut", "BeachWalk", "BeachSign")})
WALK = 23.0         # the boardwalk runs along this line, from the road to the last loungers


def gap(p, loop):
    return min((p - a - (b - a) * max(0, min(1, (p - a).dot(b - a) / (b - a).length_squared))).length for a, b in zip(loop, loop[1:] + loop[:1]))


def sand():
    old, new = smooth(PS(SHORE)), smooth(PS(COAST))
    n, m = len(new), len(old)
    out = [gap(p, old) > .12 and not inside(p, old) for p in new]
    runs, first = [], next(i for i in range(n) if not out[i])
    for k in range(n):
        i = (first + k) % n
        if out[i]:
            if not out[i - 1]:
                runs.append([])
            runs[-1].append(i)
    run = max(runs, key=len)
    run = [(run[0] - 1) % n] + run + [(run[-1] + 1) % n]
    near = lambda p: min(range(m), key=lambda i: (old[i] - p).length)
    a, b = near(new[run[0]]), near(new[run[-1]])
    back = [(a + k) % m for k in range((b - a) % m + 1)]
    s = Shape()
    s.prism([new[i] for i in run] + [old[i] for i in reversed(back)], -1.2, -.032, "Sand")
    inner, deep = offset(old, 1.6), offset(new, -4.5)
    for i, j in zip(back, back[1:]):        # under the old beach, so that people find their way across
        s.prism([old[i], old[j], inner[j], inner[i]], -1.2, [-.032, -.032, -.06, -.06], "Sand")
    for i, j in zip(run, run[1:]):
        s.prism([new[i], new[j], deep[j], deep[i]], -1.2, [-.032, -.032, -.7, -.7], "WetSand")
    print("BEACH", len(run), "points,", round(min(new[i].x for i in run), 1), "is its far end")
    export("BeachSand", s, None)


def walk(s, d):
    def way(x0, x1, y0, y1, along):
        s.box(((x0 + x1) / 2, (y0 + y1) / 2, -.06), (x1 - x0, y1 - y0, .16), "DeckDark")
        a, b = (x0, x1) if along else (y0, y1)
        k = round((b - a) / .3)
        for i in range(k):
            c, w = a + (i + .5) * (b - a) / k, (b - a) / k - .035
            long = (y1 - y0 if along else x1 - x0) + random.uniform(.02, .14)
            at = (c, (y0 + y1) / 2) if along else ((x0 + x1) / 2, c)
            d.box((*at, .024), (w, long, .03) if along else (long, w, .03), random.choice(("Deck", "Deck", "Pine")), (0, 0, random.uniform(-.6, .6)))
    way(-49.5, -14, WALK - .8, WALK + .8, True)
    way(-30.6, -27.4, WALK + .88, WALK + 2.95, False)


def title(d, what, size, c, x, y, z):
    d.T = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.pi, 4, "Z")
    d.text(what, size, c, .04)
    d.T = Matrix()


def hut(s, d):
    s.box((0, 0, 0), (3, 2, .12), "Deck")
    s.box((0, -.95, 1.2), (2.9, .08, 2.3), "Deck")
    for i in range(11):
        d.box((-1.45 + i * .29, -.9, 1.2), (.02, .03, 2.28), "DeckDark")
    for q in (-1, 1):
        s.box((q * 1.43, 0, .55), (.07, 1.9, 1), "Deck")
        d.box((q * 1.43, 0, 1.07), (.12, 1.95, .05), "DeckDark")
        for y in (-.9, .9):
            s.box((q * 1.43, y, 1.3), (.1, .1, 2.5), "DeckDark")
    s.box((0, .85, .53), (2.8, .07, .95), "White")
    for i in range(7):
        if i % 2 == 0:
            d.box((-1.2 + i * .4, .895, .53), (.4, .025, .95), "AwningBlue")
    s.box((0, .9, 1.03), (3.1, .56, .06), "Deck")
    for i in range(10):         # the striped roof, lower in front
        x, c = -1.62 + i * .36, ("Awning", "AwningBlue")[i % 2]
        s.box((x, .12, 2.58), (.36, 2.75, .05), c, (-9, 0, 0))
        d.box((x, 1.475, 2.26), (.36, .03, .22), c)
        d.cyl((x, 1.475, 2.15), .18, .03, c, n=12, rot=(90, 0, 0))
    for q in (-1, 1):
        d.box((q * 1.05, .95, 2.75), (.07, .07, .55), "DeckDark")
    d.box((0, 1.0, 3.03), (2.75, .07, .56), "White")
    d.box((0, 1.0, 3.33), (2.85, .1, .06), "AwningBlue")
    d.box((0, 1.0, 2.73), (2.85, .1, .06), "AwningBlue")
    title(d, "SUN LOUNGERS", .33, "AwningBlue", 0, 1.045, 3.02)
    for i, c in enumerate(("Orange", "Teal", "White", "Yellow")):       # rolled towels
        d.cyl((.72 + i * .17, .82, 1.135), .075, .32, c, n=10, rot=(90, 0, 0))
    for i in range(12):         # a lifebuoy on the front
        a = i * math.tau / 12
        d.box((math.cos(a) * .25, .925, .53 + math.sin(a) * .25), (.14, .07, .11), "Red" if i % 3 == 0 else "White", (0, -math.degrees(a) - 90, 0))
    for i in range(5):          # loungers that are not out, folded on a pile
        s.box((2.15, -.15, .1 + i * .13), (.72, 1.75, .08), "Blue", (0, 0, (i * 37 % 7) - 3))
        d.box((2.15, -.15, .145 + i * .13), (.28, 1.7, .02), "White", (0, 0, (i * 37 % 7) - 3))
    for x, c, e, lean in ((-1.72, "Yellow", "Orange", 8), (-1.8, "Teal", "White", 12)):       # surfboards lean on the side
        y = -.45 if c == "Yellow" else .3
        d.ball((x, y, 1.02), 1, c, (.035, .25, 1.02), 3)
        d.ball((x - .006, y, 1.02), 1, e, (.035, .05, .98), 2)


def board(s, d):
    for q in (-1, 1):
        s.box((q * .78, 0, .85), (.09, .09, 1.95), "DeckDark")
    s.box((0, 0, 1.2), (1.6, .05, 1.1), "Deck")
    d.box((0, 0, 1.79), (1.8, .12, .07), "AwningBlue")
    d.box((0, 0, .62), (1.7, .08, .06), "DeckDark")


sand()
two_islands()
for name, make in {"BeachWalk": walk, "BeachHut": hut, "BeachSign": board}.items():
    random.seed(8)
    a, b = Shape(), Shape()
    make(a, b)
    export(name, a, b)
print("DONE")
