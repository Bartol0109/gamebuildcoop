"""The beach café scene: the sand with the sea in the west, the sandy pine wood, the long boardwalk over the salt marsh,
the café under its reed roof with the fast-food cabin and the bar, and what stands on its deck.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_cafe.py -- <fbx_dir>
Made with the pieces of make_map.py. In metres: x to the east, y to the north (Unity's z). The land, the sea and the café lie
where they belong; tables, chairs, pines and parasols front to +Y, which is the direction an object faces in Unity.
The shoreline is also in Editor/CafeBuilder.cs (Shore).
"""
import os

_map = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_map.py")
with open(_map, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nland()\nbuilding()")[0].replace("__file__", repr(_map)), _map, "exec"))

COLORS.update(ForestSand="D8BF8C", Needles="A98C5C", Marsh="7E9A4C", MarshDark="5F7E3B", Mud="77705A", Lagoon="5FA3A6",
              Plank="8E7D6A", PlankDark="6E5E4E", Deck="6B4E37", DeckDark="563E2B", Post="4A3424", Reed="CDB27C", ReedDark="A98D5A",
              Cabin="F1EBDD", CabinTrim="2F6DB5", Steel="B9C1C8", Plastic="E0532A", TableTop="CFD2D0", Straw="CFAE6E", StrawDark="A8864C",
              Mountain="93A9BF", MountainFar="A9BCCF", Bark="6E513A", Needle="4E7C3C", NeedleDark="3A6530", Roof="B65233", Cushion="F1E6D0", Rubber="2B2826")
random.seed(5)


def shore(y):
    """x of the waterline at this y. Same as Shore() in CafeBuilder.cs."""
    return -22 + 3 * math.sin(y / 23) + 2 * math.sin(y / 57 + 1)


def ground(x, y):
    s = x - shore(y)
    h = 0 if s > 3 else max(-2.5, (s - 3) * .05 if s > -12 else -.75 + (s + 12) * .02)
    if x > 50:              # down into the lagoon behind the wood
        h = min(h, -(x - 50) * .1)
    return max(h, -.6) if x > 50 else h


def land():
    s, d = Shape(), Shape()
    xs = [-90 + i * 2 for i in range(76)]          # to x = 60
    ys = [-160 + j * 3 for j in range(107)]        # to y = 158
    nx = len(xs)
    v = [(x, y, ground(x, y)) for y in ys for x in xs]
    f, c = [], []
    for j in range(len(ys) - 1):
        for i in range(nx - 1):
            f.append((j * nx + i, j * nx + i + 1, (j + 1) * nx + i + 1, (j + 1) * nx + i))
            x, y = xs[i] + 1, ys[j] + 1.5
            h = ground(x, y)
            c.append("WetSand" if h < -.1 else "ForestSand" if x > 13 and abs(y) > 3 else "Sand")
    # closed underneath, so that every face knows which way is up
    low = len(v)
    rim = [(i, 0) for i in range(nx - 1)] + [(nx - 1, j) for j in range(len(ys) - 1)] + [(i, len(ys) - 1) for i in range(nx - 1, 0, -1)] + [(0, j) for j in range(len(ys) - 1, 0, -1)]
    v += [(xs[i], ys[j], -4) for i, j in rim]
    for k, (i, j) in enumerate(rim):
        a, b = rim[(k + 1) % len(rim)]
        f.append((j * nx + i, low + k, low + (k + 1) % len(rim), b * nx + a))
        c.append("Mud")
    f.append(tuple(reversed(range(low, len(v)))))
    c.append("Mud")
    s.add(v, f, c)

    # needles and cones under the pines
    for _ in range(900):
        x, y = random.uniform(14, 50), random.choice((-1, 1)) * random.uniform(4.5, 158)
        d.box((x, y, .006), (random.uniform(.3, .9), random.uniform(.3, .9), .012), "Needles", (0, 0, random.uniform(0, 90)))

    # the salt marsh: low green islands in shallow water, as in the photo
    d.box((180, 0, -.13), (260, 340, .02), "Lagoon")
    random.seed(9)
    for _ in range(420):
        x, y = random.uniform(54, 300), random.uniform(-165, 165)
        if abs(y) < 2.2 and random.random() < .5:
            continue
        r = random.uniform(2.5, 9)
        ring = [(x + math.cos(a) * r * random.uniform(.6, 1.2) * 1.6, y + math.sin(a) * r * random.uniform(.6, 1.2)) for a in [k * math.tau / 9 for k in range(9)]]
        d.prism(ring, -.35, random.uniform(-.06, -.02), random.choice(("Marsh", "Marsh", "MarshDark")), "Mud")
    export("CafeLand", s, d)


def sea():
    """Rings out from the waterline, westward. Like sea() in make_map.py: the coordinates are the distance from the beach and the ground there."""
    d = Shape()
    d.uv = []
    ys = [-400 + i * 4 for i in range(201)]
    away = (-3, -1.5, 0, .35, .7, 1.05, 1.45, 1.95, 2.6, 3.4, 4.4, 5.6, 7, 8.7, 10.7, 13, 15.7, 19, 23, 28, 34, 42, 52, 66, 86, 115, 160, 220, 320, 480, 700, 1000)
    n = len(ys)
    for k, r in enumerate(away):
        for y in ys:
            x = shore(y) - r
            if 2 < r < 400:
                w = (away[k + 1] - away[k - 1]) * .13
                x, y = x + rnd.uniform(-w, w), y + rnd.uniform(-w, w)
            d.v.append(Vector((x, y, -.15)))
            d.uv.append((max(r, 0), ground(x, y) if r < 30 else -2.5))
    for k in range(len(away) - 1):
        for i in range(n - 1):
            a, b, c, e = k * n + i, k * n + i + 1, (k + 1) * n + i + 1, (k + 1) * n + i
            d.f += [(a, e, c), (a, c, b)]
            d.c += ["Sea", "Sea"]
    export("CafeSea", None, d)


def far():
    """Mountains over the sea and behind the lagoon, and a village with a church tower down the coast."""
    d = Shape()
    random.seed(3)
    for x0, ys, height, color in ((-900, range(-1500, 1600, 160), 120, "Mountain"), (-1300, range(-1800, 1900, 230), 200, "MountainFar"), (1100, range(-1400, 1500, 170), 150, "MountainFar")):
        for y in ys:
            d.ball((x0 + random.uniform(-80, 80), y + random.uniform(-40, 40), -10), 1, color, (random.uniform(150, 260), random.uniform(120, 200), height * random.uniform(.6, 1.2)), 2, .08)
    for k in range(9):                  # houses round the church, down the coast in the south
        x, y = random.uniform(-14, 8), -175 - random.uniform(0, 40)
        w, l, h = random.uniform(5, 8), random.uniform(5, 9), random.uniform(4, 7)
        d.box((x, y, h / 2), (w, l, h), random.choice(("Plaster", "Lemon", "White", "Rose")))
        d.prism([(x - w / 2 - .3, y - l / 2 - .3), (x + w / 2 + .3, y - l / 2 - .3), (x + w / 2 + .3, y + l / 2 + .3), (x - w / 2 - .3, y + l / 2 + .3)], h, [h + 1.6, h + 1.6, h + 1.6, h + 1.6], "Roof")
    d.box((-2, -196, 9), (3.2, 3.2, 18), "Stone1")
    d.cyl((-2, -196, 20), 2.3, 4, "Roof", .05, 4, (0, 0, 45))
    export("CafeFar", None, d)


def promenade():
    """The boardwalk from the end of the wood to the back of the bar: cross planks on two beams, on posts over the marsh."""
    s, d = Shape(), Shape()
    x0, x1, w = 7, 140, 2.6
    s.box(((x0 + x1) / 2, 0, .03), (x1 - x0, w, .18), "PlankDark")
    k = round((x1 - x0) / .32)
    for i in range(k):
        x = x0 + (i + .5) * (x1 - x0) / k
        d.box((x, random.uniform(-.04, .04), .132), ((x1 - x0) / k - .03, w + random.uniform(.0, .14), .03), random.choice(("Plank", "Plank", "PlankDark")), (0, 0, random.uniform(-.5, .5)))
    for x in range(52, x1, 3):
        for y in (-1.1, 1.1):
            d.box((x, y, -.3), (.16, .16, .6), "Post")
    export("CafePromenade", s, d)


def cafe():
    """Deck, posts, reed roof, the fast-food cabin with its window, and the long bar."""
    s, d = Shape(), Shape()
    X0, X1, Y0, Y1, TOP = -13, 7, -9, 8, 2.75
    s.box(((X0 + X1) / 2, (Y0 + Y1) / 2, .06), (X1 - X0, Y1 - Y0, .12), "DeckDark")
    for k in range(round((Y1 - Y0) / .22)):            # dark planks along x
        y = Y0 + .11 + k * .22
        d.box(((X0 + X1) / 2, y, .127), (X1 - X0 - .04, .19, .014), random.choice(("Deck", "DeckDark", "Deck")))
    # posts round the edge, and the frame and reed roof they carry
    for x in (-12.8, -9.4, -6, -2.6, .8, 3.9, 6.8):
        for y in (-8.8,):
            s.box((x, y, TOP / 2), (.15, .15, TOP), "Post")
    for y in (-5.4, -2, 1.4, 4.8, 7.8):
        s.box((-12.8, y, TOP / 2), (.15, .15, TOP), "Post")
        if y > -5:
            s.box((6.8, y, TOP / 2), (.15, .15, TOP), "Post") if abs(y) > 2 else None
    for y in (-8.8, 7.9):
        d.box(((X0 + X1) / 2, y, TOP + .1), (X1 - X0 + .3, .14, .2), "Post")
    for x in (-12.8, 6.8):
        d.box((x, (Y0 + Y1) / 2, TOP + .1), (.14, Y1 - Y0 + .3, .2), "Post")
    for k in range(18):
        d.box((X0 + .6 + k * 1.15, (Y0 + Y1) / 2, TOP + .25), (.09, Y1 - Y0 + .6, .1), "Post")
    d.box(((X0 + X1) / 2, (Y0 + Y1) / 2 + .2, TOP + .36), (X1 - X0 + 1.2, Y1 - Y0 + 1.6, .08), "Reed")
    for k in range(150):                # the reeds seen from below, and their ragged edge
        y = Y0 - .5 + k * (Y1 - Y0 + 1.4) / 150
        d.box(((X0 + X1) / 2 + random.uniform(-.3, .3), y, TOP + .31), (X1 - X0 + 1.1 + random.uniform(0, .5), .06, .02), random.choice(("Reed", "ReedDark", "Straw")))

    # the fast-food cabin, its serving window toward the deck
    C0, C1, D0, D1, H = -4, 5, 8, 12, 2.7
    s.box(((C0 + C1) / 2, (D0 + D1) / 2, .06), (C1 - C0, D1 - D0, .12), "DeckDark")
    for a, b in (((C0, D0), (C0, D1)), ((C0, D1), (C1, D1)), ((C1, D1), (C1, D0))):
        s.wall(Vector(a), Vector(b), .12, 0, H, "Cabin")
    W0, W1, SILL, LINTEL = -2.6, 3.6, 1.0, 2.05
    s.wall(Vector((C0, D0)), Vector((C1, D0)), .12, 0, SILL, "Cabin")
    s.wall(Vector((C0, D0)), Vector((C1, D0)), .12, LINTEL, H, "Cabin")
    s.wall(Vector((C0, D0)), Vector((W0, D0)), .12, SILL, LINTEL, "Cabin")
    s.wall(Vector((W1, D0)), Vector((C1, D0)), .12, SILL, LINTEL, "Cabin")
    s.box(((W0 + W1) / 2, D0 + .05, SILL + .02), (W1 - W0, .5, .04), "Steel")             # the sill: food comes out here
    s.box(((C0 + C1) / 2, (D0 + D1) / 2, H + .05), (C1 - C0 + .3, D1 - D0 + .3, .1), "Cabin")
    d.box(((C0 + C1) / 2, D0 - .1, H - .12), (C1 - C0 + .2, .06, .22), "CabinTrim")
    d.box(((W0 + W1) / 2, D0 - .35, LINTEL + .32), (W1 - W0 + .4, .75, .04), "CabinTrim", (-14, 0, 0))     # a little awning
    d.box((C0 + .7, D0 - .08, 1.6), (.95, .04, 1.25), "CabinTrim")                                        # the menu board, filled in by CafeBuilder
    d.T = Matrix.Translation(((C0 + C1) / 2, D0 - .14, H - .12)) @ Matrix.Rotation(math.pi, 4, "Z")
    d.text("FAST FOOD  -  BEACH CAFE", .17, "White", .02)
    d.T = Matrix()

    # the long bar under the right half of the cabin; its back toward the boardwalk
    B0, B1, E0, E1, TOPB = 2.0, 3.1, -6, 8, 1.08
    s.box(((B0 + B1) / 2, (E0 + E1) / 2, TOPB / 2), (B1 - B0 - .1, E1 - E0, TOPB - .04), "Post")
    s.box(((B0 + B1) / 2 - .06, (E0 + E1) / 2, TOPB - .02), (B1 - B0 + .14, E1 - E0 + .1, .05), "Deck")
    for k in range(round((E1 - E0) / .09)):          # wattle on the guests' side
        d.box((B0 + .03, E0 + .045 + k * .09, .52), (.03, .07, .96), random.choice(("Reed", "ReedDark", "Straw")))
    d.box((B0 + .02, (E0 + E1) / 2, 1.0), (.04, E1 - E0, .05), "Post")
    s.box((6.15, 4.9, .47), (.8, 5.4, .94), "Post")                 # the back counter, along the boardwalk side
    s.box((6.1, 4.9, .955), (.95, 5.5, .04), "Steel")
    export("CafeBar", s, d)


def table(s, d):
    s.cyl((0, 0, .735), .45, .034, "TableTop", n=16)
    s.cyl((0, 0, .37), .035, .7, "Steel")
    for a in (45, 135, 225, 315):
        r = math.radians(a)
        s.box((math.cos(r) * .2, math.sin(r) * .2, .02), (.42, .05, .03), "Steel", (0, 0, a))


def chair(s, d):
    """The terracotta café armchair: splayed brushed-steel legs with rubber feet, a cream cushion,
    a curved slatted back and flared armrests. The seat cushion tops out at ~.43 (Seat.Cushion = .42)."""
    def rod(a, b, r, c, r2=None, n=6):
        a, b = Vector(a), Vector(b)
        v = b - a
        rx = -math.degrees(math.atan2(v.y, v.z))
        ry = math.degrees(math.atan2(v.x, math.hypot(v.y, v.z)))
        s.cyl((a + b) / 2, r, v.length, c, r2 if r2 is not None else r, n, (rx, ry, 0))
    for sx in (-1, 1):
        for fy, ty in ((.215, .175), (-.225, -.185)):
            rod((sx * .235, fy, .025), (sx * .205, ty, .37), .016, "Steel")
            s.cyl((sx * .236, fy, .013), .017, .026, "Rubber", .017, 8)
        rod((sx * .225, .2, .15), (sx * .225, -.21, .15), .009, "Steel")
        rod((sx * .21, .19, .372), (sx * .21, -.2, .372), .012, "Steel")
        rod((sx * .215, -.19, .37), (sx * .227, -.268, .845), .016, "Plastic")       # back upright
        rod((sx * .225, .17, .39), (sx * .235, .155, .63), .016, "Plastic")          # arm post
        s.box((sx * .231, -.018, .64), (.05, .42, .022), "Plastic", (0, 0, -sx * 2.5))  # flared armrest
    rod((-.22, -.205, .17), (.22, -.205, .17), .009, "Steel")
    for y in (.18, -.19):
        rod((-.21, y, .372), (.21, y, .372), .012, "Steel")
    s.box((0, 0, .392), (.48, .45, .03), "Plastic", (-3, 0, 0))
    s.box((0, .01, .418), (.42, .38, .03), "Cushion", (-3, 0, 0))
    R, n = .55, 8
    for z0, z1 in ((.70, .85), (.52, .58)):                        # curved top band and lower rail
        z = (z0 + z1) / 2
        for k in range(n):
            t = (-n / 2 + k + .5) * (.46 / R) / n
            y = -.19 - (z - .37) * .163 - .046 + R * (1 - math.cos(t))
            s.box((R * math.sin(t), y, z), (.46 / n + .004, .025, z1 - z0), "Plastic", (-9, 0, -math.degrees(t)))
    for k in range(5):                                             # slats
        t = (k - 2) * .09 / R
        y = -.19 - (.64 - .37) * .163 - .046 + R * (1 - math.cos(t))
        s.box((R * math.sin(t), y, .64), (.022, .02, .14), "Plastic", (-9, 0, 0))


def parasol(s, d):
    s.cyl((0, 0, 1.25), .04, 2.5, "Bark")
    d.cyl((0, 0, 2.4), 1.45, .35, "Straw", .06, 12)
    for k in range(24):
        a = k * math.tau / 24
        d.box((math.cos(a) * 1.38, math.sin(a) * 1.38, 2.17), (.12, .05, .16), random.choice(("Straw", "StrawDark")), (0, 0, math.degrees(a) + 90))


def pine(lean):
    def make(s, d):
        h = random.uniform(7, 10)
        top = Vector((lean * h * .12, lean * h * .04, h))
        n = 5
        for k in range(n):         # a crooked trunk
            a, b = top * (k / n), top * ((k + 1) / n)
            m = (a + b) / 2
            (s if k < 2 else d).cyl(m, .2 - k * .028, (b - a).length + .05, "Bark", .17 - k * .028, 6, (0, math.degrees(math.atan2((b - a).x, (b - a).z)), 0))
        balls = []
        for k in range(14):        # a flat umbrella crown
            a, r = random.uniform(0, math.tau), random.uniform(0, 2.4)
            balls.append((top.x + math.cos(a) * r, top.y + math.sin(a) * r, top.z + random.uniform(-.4, .5) - r * .15, random.uniform(.8, 1.2)))
        foliage(d, balls, .2, .35, 420, .26)
        for i in range(len(d.c)):
            d.c[i] = {"Leaf": "Needle", "Hedge": "NeedleDark", "LeafDark": "NeedleDark"}.get(d.c[i], d.c[i])
    return make


land()
sea()
far()
promenade()
cafe()
for name, make in {"CafeTable": table, "CafeChair": chair, "StrawParasol": parasol, "PineA": pine(1), "PineB": pine(-.6), "PineC": pine(.3)}.items():
    random.seed(len(name))
    a, b = Shape(), Shape()
    make(a, b)
    export(name, a, b)
print("DONE")
