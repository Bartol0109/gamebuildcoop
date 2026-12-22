"""The little fishing island: its land, two houses, the fish shop, the jetties, the boat, and the sea that now has two islands in it.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_islet.py -- <fbx_dir>
Made with the pieces of make_map.py. Fronts look to +Y, which is the direction an object faces in Unity.
The shoreline of the islet and where it lies are also in Scripts/World/SeaSurface.cs.
"""
import os

_here = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_map.py")
with open(_here, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nland()\nbuilding()")[0].replace("__file__", repr(_here)), _here, "exec"))
from mathutils.geometry import delaunay_2d_cdt  # noqa: E402

COLORS.update(Crate="C98B52", CrateDark="9A6233", Ice="E6F4F8", IceDark="BFDDE6", FishBlue="5F8FB0", FishBelly="DCE6EA", FishRed="E8776A", Net="3F7F6B", Rope="D9C08C",
              SeaWall="A9D3DF", Hull="F7F3E8", HullStripe="2BB3A3", Deck="D9A05B", DeckDark="A96A30", Light="FFF6D8", Awning="F7F3E8", AwningBlue="2F6DB5", Engine="2E3A40")
CENTRE = Vector((70, 104.7))     # where the islet lies, in metres
TURN = 215                       # and how it is turned, in degrees clockwise like in Unity; its jetty looks at the main island
# counter-clockwise round its middle, like SHORE
ISLET = [(17.5, 1), (15.5, 7.5), (9, 12.5), (1.5, 14), (-7, 13), (-14, 9), (-17.5, 2), (-16, -6), (-10, -12), (-2, -14), (7, -13), (14, -8)]


# SHORE of make_map.py with the big rental beach in the west, which is a model of its own (make_beach.py). Also in SeaSurface.cs
COAST = SHORE[SHORE.index((-690, 680)):SHORE.index((200, -830))] + [(150, -1030), (-300, -1080), (-800, -1120), (-1250, -1010), (-1530, -720), (-1570, -380), (-1400, -80), (-1080, 110), (-780, 290), (-680, 480)]


def turned(p):
    a = math.radians(TURN)
    return Vector((p.x * math.cos(a) + p.y * math.sin(a), p.y * math.cos(a) - p.x * math.sin(a)))


def islet_shore():
    return smooth([Vector(p) for p in ISLET])


def ccw(loop):
    return loop if sum(a.x * b.y - b.x * a.y for a, b in zip(loop, loop[1:] + loop[:1])) > 0 else loop[::-1]


def islet():
    shore = ccw(islet_shore())
    s, d = Shape(), Shape()
    s.prism(shore, -1.2, -.03, "Sand")
    s.prism([p * (.74 + .05 * math.sin(i * .9) + .03 * math.sin(i * 2.3)) + Vector((0, -1.2)) for i, p in enumerate(shore)], -.5, 0, "Grass")
    out, deep = offset(shore, -4.5), offset(shore, -9)
    for i in range(len(shore)):
        j = (i + 1) % len(shore)
        s.prism([shore[i], shore[j], out[j], out[i]], -1.2, [-.03, -.03, -.7, -.7], "WetSand")
        s.prism([out[i], out[j], deep[j], deep[i]], -6, [-.7, -.7, -5, -5], "WetSand")
    # flat stones from the jetty to the shop and the two doors
    rnd.seed(5)
    for a, b in (((1.5, 12), (1.5, 5.2)), ((-.6, 4.8), (-6.2, 1.8)), ((3.4, 4.8), (8.6, 1.5))):
        a, b = Vector(a), Vector(b)
        n = round((b - a).length / .78)
        for i in range(n + 1):
            p = a.lerp(b, i / n)
            for q in (-.36, .36):
                side = Vector((-(b - a).normalized().y, (b - a).normalized().x)) * q
                r, turn = rnd.uniform(.3, .37), rnd.uniform(0, 1)
                d.prism([p + side + Vector((math.cos(turn + k * math.tau / 7), math.sin(turn + k * math.tau / 7))) * r * rnd.uniform(.88, 1.08) for k in range(7)], -.1, rnd.uniform(.018, .03), "Paving")
    export("Islet", s, d)


def jetty(s, d):
    """Starts on the beach at the origin and goes out to +Y; its planks lie at .42."""
    length, w, top = 14.5, 2.2, .42
    s.prism([(-w / 2, 0), (w / 2, 0), (w / 2, 2.4), (-w / 2, 2.4)], -.3, [-.02, -.02, top, top], "Deck")
    s.box((0, (2.4 + length) / 2, top - .06), (w, length - 2.4, .12), "Deck")
    random.seed(4)
    y = .1
    while y < length - .1:
        step = .24
        z = top if y > 2.4 else top * y / 2.4 - .02 * (1 - y / 2.4)
        tilt = math.degrees(math.atan2(top + .02, 2.4)) if y < 2.3 else 0
        d.box((random.uniform(-.02, .02), y + step / 2, z + .012), (w + .08 + random.uniform(-.03, .03), step - .025, .03), random.choice(("Deck", "Deck", "DeckDark")), (tilt, 0, 0))
        y += step
    for x in (-.8, .8):
        s.box((x, (2 + length) / 2, top - .2), (.14, length - 2, .18), "DeckDark")
    for i in range(5):
        y = 3 + i * (length - 3.4) / 4
        for q in (-1, 1):
            high = 1.12 if i in (0, 4) or q < 0 else .62
            s.cyl((q * (w / 2 + .02), y, (high - 2.6) / 2), .1, high + 2.6, "WoodDark", n=7)
            d.cyl((q * (w / 2 + .02), y, high + .02), .115, .05, "White", n=7)
            d.cyl((q * (w / 2 + .02), y, top + .16), .118, .1, "Rope", n=7)
    # a rope along the side where no boat lies
    for i in range(4):
        a, b = 3 + i * (length - 3.4) / 4, 3 + (i + 1) * (length - 3.4) / 4
        for k in range(8):
            t0, t1 = k / 8, (k + 1) / 8
            z0, z1 = (1.02 - .26 * 4 * t * (1 - t) for t in (t0, t1))
            dy, dz = (b - a) / 8, z1 - z0
            d.box((-(w / 2 + .02), a + (t0 + t1) / 2 * (b - a), (z0 + z1) / 2), (.035, math.hypot(dy, dz) + .01, .035), "Rope", (math.degrees(math.atan2(dz, dy)), 0, 0))
    # a ladder and two old tyres on the other side
    for x in (w / 2 + .1,):
        for y in (length - 1.6, length - 1.15):
            d.box((x, y, .1), (.06, .06, 1.5), "Metal")
        for z in (-.4, -.1, .2, .5, .8):
            d.box((x, length - 1.375, z), (.05, .45, .04), "Metal")
    for y in (6.3, 9.3):
        n = 10
        for k in range(n):
            a = math.tau * k / n
            d.box((w / 2 + .12, y + math.cos(a) * .22, .12 + math.sin(a) * .22), (.13, .15, .11), "Black", (math.degrees(a) + 90, 0, 0))
    # a lantern at the end
    d.box((-w / 2 + .12, length - .35, 1.5), (.07, .07, 2.2), "WoodDark")
    d.box((-w / 2 + .3, length - .35, 2.5), (.42, .05, .05), "WoodDark")
    d.box((-w / 2 + .45, length - .35, 2.3), (.16, .16, .22), "Light")
    d.cyl((-w / 2 + .45, length - .35, 2.45), .15, .1, "MetalDark", .03, 4, (0, 0, 45))


# ---------------------------------------------------------------- the boat: the waterline is z = 0, its floor lies at .14
def hull_ring(y, grow=0.0, floor=None):
    """Half width at the rail, at the waterline, and the depth of the keel, y metres from the middle."""
    t = max(0, min(1, (y - .2) / 2.2))
    narrow = math.sqrt(max(0, 1 - t ** 2.3))
    rail, water = (.9 + grow) * max(.04, narrow), (.74 + grow) * max(.02, narrow ** 1.25)
    top = .52 + .2 * max(0, t) ** 1.6
    keel = -.34 + .42 * t ** 2.6
    return rail, water, top, keel


def boat(s, d):
    ys = [-2.05, -1.4, -.7, 0, .5, .95, 1.35, 1.7, 2.0, 2.22, 2.38]
    outer, inner = [], []
    for y in ys:
        r, w, t, k = hull_ring(y)
        outer.append([(-r, y, t), (-(r * .55 + w * .45), y, .16), (-w, y, -.04), (0, y, k), (w, y, -.04), (r * .55 + w * .45, y, .16), (r, y, t)])
        r, w, t, k = hull_ring(y, -.08)
        inner.append([(-r, y, t), (-max(.02, w * .98), y, .1), (max(.02, w * .98), y, .1), (r, y, t)])
    v = [p for ring in outer for p in ring]
    f, c = [], []
    for i in range(len(ys) - 1):
        for k in range(6):
            f.append((i * 7 + k, i * 7 + k + 1, (i + 1) * 7 + k + 1, (i + 1) * 7 + k))
            c.append("HullStripe" if k in (1, 4) else "Hull")
    base = len(v)
    v += [p for ring in inner for p in ring]
    for i in range(len(ys) - 1):
        for k in range(3):
            f.append((base + i * 4 + k, base + (i + 1) * 4 + k, base + (i + 1) * 4 + k + 1, base + i * 4 + k + 1))
            c.append("Deck")
        for a, b in ((0, 0), (6, 3)):       # the rail closes the gap between the two skins
            f.append((i * 7 + a, (i + 1) * 7 + a, base + (i + 1) * 4 + b, base + i * 4 + b))
            c.append("DeckDark")
    e = len(ys) - 1
    f += [(0, 6, 5, 4, 3, 2, 1), (base, base + 1, base + 2, base + 3), (e * 7, e * 7 + 1, e * 7 + 2, e * 7 + 3, e * 7 + 4, e * 7 + 5, e * 7 + 6)]
    c += ["Hull", "Deck", "Hull"]
    s.add(v, f, c)
    # transom
    r, w, t, k = hull_ring(-2.05)
    s.box((0, -2.05, .3), (r * 2 - .02, .1, .44), "DeckDark")
    # a rail that is thick enough to sit on
    for i in range(len(ys) - 1):
        for q in (-1, 1):
            r0, _, t0, _ = hull_ring(ys[i])
            r1, _, t1, _ = hull_ring(ys[i + 1])
            a, b = Vector((q * (r0 - .04), ys[i], t0)), Vector((q * (r1 - .04), ys[i + 1], t1))
            e1 = (b - a).normalized()
            n = Vector((e1.y, -e1.x, 0)).normalized() * .065
            up = Vector((0, 0, .05))
            ring = [a - n, a + n, a + n + up, a - n + up, b - n, b + n, b + n + up, b - n + up]
            d.add(ring, [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], "DeckDark")
    # planks of the floor, the bow deck, a bench at the stern
    s.box((0, -.35, .115), (1.3, 3.3, .05), "Deck")
    for i in range(-4, 5):
        d.box((i * .15, -.35, .142), (.012, 3.28, .006), "DeckDark")
    r, _, t, _ = hull_ring(1.55, -.08)
    s.prism([(-r, 1.55), (r, 1.55), (hull_ring(1.85, -.08)[0], 1.85), (hull_ring(2.15, -.08)[0], 2.15), (0, 2.33), (-hull_ring(2.15, -.08)[0], 2.15), (-hull_ring(1.85, -.08)[0], 1.85)], .44, .56, "Deck")
    d.cyl((0, 1.92, .62), .05, .14, "Metal", n=8)
    d.box((0, 1.92, .68), (.24, .04, .035), "Metal")
    s.box((0, -1.72, .34), (1.5, .4, .06), "DeckDark")
    d.box((0, -1.72, .385), (1.36, .36, .05), "Cushion")
    for x in (-.6, .6):
        s.box((x, -1.72, .22), (.06, .34, .2), "DeckDark")
    # the steering stand, with a little windscreen
    s.box((0, -.2, .5), (.62, .3, .74), "Hull")
    d.box((0, -.2, .89), (.7, .4, .05), "DeckDark")
    d.box((0, -.355, .62), (.5, .02, .2), "HullStripe")
    d.box((0, -.04, 1.06), (.66, .025, .3), "Glass", (14, 0, 0))
    for x in (-.34, .34):
        d.box((x, -.04, 1.06), (.03, .035, .32), "Metal", (14, 0, 0))
    d.cyl((.2, -.22, .925), .05, .03, "Black", n=8)
    d.box((.27, -.36, .86), (.03, .05, .13), "Metal")
    d.ball((.27, -.38, .94), .03, "Red")
    # fenders, a coiled rope and a lifebuoy
    for q in (-1, 1):
        for y in (-1.1, .6):
            r = hull_ring(y)[0]
            d.cyl((q * (r + .05), y, .22), .065, .3, "White", n=8)
            d.box((q * (r + .0), y, .46), (.02, .02, .22), "Rope")
    for k in range(3):
        for i in range(10):
            a = math.tau * i / 10
            d.box((.42 + math.cos(a) * (.13 - k * .015), 1.68 + math.sin(a) * (.13 - k * .015), .585 + k * .03), (.03, .095, .03), "Rope", (0, 0, math.degrees(a)))
    for i in range(12):
        a = math.tau * i / 12
        d.box((math.cos(a) * .21, -2.12, .34 + math.sin(a) * .0 + math.sin(a) * .21), (.12, .075, .085), "Red" if i // 3 % 2 else "White", (0, -math.degrees(a) + 90, 0))


def boat_wheel(s, d):
    """Looks along Y; the origin is its hub."""
    n = 14
    for i in range(n):
        a = math.tau * i / n
        d.box((math.cos(a) * .17, 0, math.sin(a) * .17), (.03, .032, .084), "DeckDark", (0, -math.degrees(a), 0))
    for k in range(3):
        a = math.radians(90 + k * 120)
        d.box((math.cos(a) * .085, 0, math.sin(a) * .085), (.17, .018, .022), "Metal", (0, -math.degrees(a), 0))
    d.cyl((0, 0, 0), .035, .05, "Metal", n=8, rot=(90, 0, 0))


def boat_motor(s, d):
    """Turns round Z at the origin, which is the top of the transom."""
    d.box((0, -.02, -.02), (.2, .2, .14), "MetalDark")
    d.box((0, -.2, .18), (.26, .38, .28), "Engine")
    d.box((0, -.2, .34), (.22, .32, .06), "HullStripe")
    d.box((0, -.395, .18), (.2, .02, .07), "White")
    d.box((0, -.2, -.22), (.09, .17, .56), "MetalDark")
    d.box((0, -.22, -.5), (.2, .26, .025), "MetalDark")
    d.cyl((0, -.2, -.58), .055, .28, "MetalDark", .035, 8, (90, 0, 0))
    for k in range(3):
        d.box((math.cos(k * 2.094) * .08, -.36, -.58 + math.sin(k * 2.094) * .08), (.13, .02, .06), "Metal", (0, -math.degrees(k * 2.094), 0))


# ---------------------------------------------------------------- the shop
def fish(d, x, y, z, length, color, yaw=0, tilt=(0, 0, 0)):
    """Lies on its side: a fat middle, a tail, an eye."""
    old = d.T
    m = old @ Matrix.Translation(Vector((x, y, z))) @ Matrix.Rotation(math.radians(yaw), 4, "Z")
    for axis, a in zip("XYZ", tilt):
        m = m @ Matrix.Rotation(math.radians(a), 4, axis)
    d.T = m
    L = length
    rows = [(-.42, .03), (-.3, .07), (-.1, .125), (.12, .14), (.3, .1), (.42, .045), (.46, .012)]
    v, f, c = [], [], []
    for u, w in rows:
        v += [(u * L, w * L, 0), (u * L, w * L * .45, .055 * L * (w / .14) ** .5), (u * L, -w * L * .45, .055 * L * (w / .14) ** .5), (u * L, -w * L, 0)]
    for i in range(len(rows) - 1):
        for k, col in enumerate((color, color, "FishBelly")):
            f.append((i * 4 + k, (i + 1) * 4 + k, (i + 1) * 4 + k + 1, i * 4 + k + 1))
            c.append(col)
        f.append((i * 4 + 3, (i + 1) * 4 + 3, (i + 1) * 4, i * 4))
        c.append(color)
    e = (len(rows) - 1) * 4
    f += [(0, 1, 2, 3), (e + 3, e + 2, e + 1, e)]
    c += [color, color]
    d.add(v, f, c)
    d.add([(-.4 * L, .02 * L, .008), (-.56 * L, .13 * L, .004), (-.5 * L, 0, .006), (-.56 * L, -.13 * L, .004), (-.4 * L, -.02 * L, .008),
           (-.4 * L, .02 * L, .02), (-.56 * L, .13 * L, .016), (-.5 * L, 0, .018), (-.56 * L, -.13 * L, .016), (-.4 * L, -.02 * L, .02)],
          [(4, 3, 2, 1, 0), (5, 6, 7, 8, 9)] + [(i, (i + 1) % 5, 5 + (i + 1) % 5, 5 + i) for i in range(5)], color)
    d.ball((.34 * L, .015 * L, .045 * L), .014 * L + .002, "Black")
    d.T = old


def fish_shop(s, d):
    """A wooden hut, open to +Y. 6 wide, 3.6 deep, its floor at .06."""
    w, dp, h = 6.0, 3.6, 2.7
    hw, hd = w / 2, dp / 2
    s.box((0, 0, -.1), (w, dp, .32), "Deck")
    for i in range(1, 12):
        d.box((-hw + i * .5, 0, .061), (.015, dp - .05, .004), "DeckDark")
    random.seed(8)

    def planks(a, b, out):
        a, b = Vector(a), Vector(b)
        n = round((b - a).length / .3)
        for i in range(n):
            p = a.lerp(b, (i + .5) / n)
            size = (abs((b - a).x) / n - .012 or .05, .05, h - .1) if abs((b - a).x) > .1 else (.05, abs((b - a).y) / n - .012, h - .1)
            d.box((p.x + out[0] * .05, p.y + out[1] * .05, h / 2 + .06 + random.uniform(-.015, .015)), size, random.choice(("SeaWall", "SeaWall", "SeaWall", "IceDark")))
    s.box((0, -hd + .05, h / 2), (w, .1, h), "White")
    planks((-hw, -hd, 0), (hw, -hd, 0), (0, -1))
    for q in (-1, 1):
        s.box((q * (hw - .05), -.35, h / 2), (.1, dp - .7, h), "White")
        planks((q * hw, -hd, 0), (q * hw, hd - .7, 0), (q, 0))
        s.box((q * (hw - .07), hd - .1, h / 2), (.14, .14, h + .1), "WoodDark")
        s.box((q * (hw - .05), hd - .7, h / 2), (.14, .14, h), "WoodDark")
    s.box((0, hd - .1, h - .02), (w, .14, .2), "WoodDark")
    # roof: two slopes of tiles
    for q in (-1, 1):
        slope = math.degrees(math.atan2(1.05, hd + .45))
        for k in range(7):
            y0, t = (hd + .5) * (1 - (k + .5) / 7), (k + .5) / 7
            d.box((0, q * y0, h + .16 + 1.05 * t), (w + .7, (hd + .5) / 7 / math.cos(math.radians(slope)) + .05, .07), "Tile1" if k % 2 else "Tile2", (-q * slope - 3 * q, 0, 0))
        s.prism([(-hw, 0), (hw, 0), (hw, q * hd), (-hw, q * hd)], h + .02, [h + 1.1, h + 1.1, h + .08, h + .08] if q > 0 else [h + 1.1, h + 1.1, h + .08, h + .08], "White")
    d.box((0, 0, h + 1.24), (w + .74, .24, .1), "Tile2")
    # striped awning
    n = 14
    for i in range(n):
        x = -hw - .1 + (i + .5) * (w + .2) / n
        c = "Awning" if i % 2 else "AwningBlue"
        d.box((x, hd + .52, h - .2), ((w + .2) / n, 1.16, .03), c, (-17, 0, 0))
        d.box((x, hd + 1.08, h - .47), ((w + .2) / n, .025, .2), c)
    # the sign with a fish on it
    d.box((0, hd + .16, h + .62), (3.3, .09, .72), "WoodDark")
    d.box((0, hd + .2, h + .62), (3.14, .06, .58), "AwningBlue")
    old = d.T
    d.T = Matrix.Translation((.62, hd + .25, h + .6)) @ Matrix.Rotation(math.pi, 4, "Z")
    d.text("FISH", .5, "White", .05)
    d.T = Matrix.Translation((-.85, hd + .235, h + .62)) @ Matrix.Rotation(math.radians(-90), 4, "X") @ Matrix.Rotation(math.pi, 4, "X")
    fish(d, 0, 0, 0, 1.15, "Yellow")
    d.T = old
    # inside: boards on the back wall with nets, floats and tins, and a lamp
    for z in (1.35, 1.85):
        s.box((0, -hd + .26, z), (5.2, .32, .05), "CrateDark")
    x = -2.45
    while x < 2.4:
        kind = random.randrange(4)
        z = random.choice((1.375, 1.875))
        if kind == 0:
            d.ball((x, -hd + .26, z + .1), .1, random.choice(("Orange", "Yellow", "Red")))
        elif kind == 1:
            d.cyl((x, -hd + .26, z + .09), .08, .18, random.choice(("Teal", "Blue", "White")), n=7)
        elif kind == 2:
            d.box((x, -hd + .26, z + .1), (.18, .2, .2), random.choice(("Crate", "Red", "Yellow")))
        else:
            d.cyl((x, -hd + .26, z + .05), .12, .1, "Rope", n=8)
        x += .27
    for i in range(9):
        for k in range(3):
            d.box((-2.2 + i * .22, -hd + .115, 2.28 + k * .1 - .04 * math.sin(i * .8)), (.23, .012, .012), "Net")
        d.box((-2.2 + i * .22, -hd + .115, 2.36 - .04 * math.sin(i * .8)), (.012, .012, .24), "Net")
    d.cyl((0, .1, h - .3), .2, .16, "MetalDark", .06, 8)
    d.ball((0, .1, h - .4), .08, "Light")


def fish_stand(s, d):
    """Ice that leans towards the customer; the packs stand on it. The same slope as ShopStand, twice as wide."""
    w = 2.1
    s.box((0, 0, .3), (w - .1, .7, .6), "White")
    for z in (.14, .3, .46):
        d.box((0, .355, z), (w - .1, .02, .12), "Teal" if z == .3 else "IceDark")
    s.box((0, 0, .76), (w - .06, .86, .05), "IceDark", (-22, 0, 0))
    for x in (-w / 2 + .03, w / 2 - .03):
        s.box((x, 0, .82), (.05, .9, .22), "White", (-22, 0, 0))
    s.box((0, .42, .67), (w, .05, .2), "White", (-22, 0, 0))
    s.box((0, -.43, 1.01), (w, .05, .24), "White", (-22, 0, 0))
    random.seed(6)
    old = d.T
    d.T = Matrix.Translation((0, 0, .79)) @ Matrix.Rotation(math.radians(-22), 4, "X")
    for _ in range(150):
        x, y, r = random.uniform(-w / 2 + .09, w / 2 - .09), random.uniform(-.37, .36), random.uniform(.025, .05)
        d.box((x, y, r * .3), (r * 1.6, r * 1.4, r), random.choice(("Ice", "Ice", "IceDark")), (random.uniform(-30, 30), random.uniform(-30, 30), random.uniform(0, 90)))
    for i in range(5):          # loose ones to the right of the packs
        fish(d, .52 + (i % 2) * .22, -.28 + i * .14, .035, .36, "FishRed" if i % 2 else "FishBlue", 6 * (-1) ** i)
    d.T = old


def barrel(s, d):
    for z0, z1, r0, r1 in ((0, .24, .24, .3), (.24, .5, .3, .3), (.5, .74, .3, .24)):
        s.cyl((0, 0, (z0 + z1) / 2), r0, z1 - z0, "Crate", r1, 8)
    for z, r in ((.1, .272), (.3, .312), (.46, .312), (.66, .268)):
        d.cyl((0, 0, z), r, .05, "MetalDark", n=8)
    d.cyl((0, 0, .735), .215, .02, "CrateDark", n=8)


def fish_crates(s, d):
    """Two crates of today's catch, one on the other."""
    for k, (x, y, yaw) in enumerate(((0, 0, 0), (.05, .02, 8))):
        old = d.T
        s.T = d.T = Matrix.Translation((x, y, k * .28)) @ Matrix.Rotation(math.radians(yaw), 4, "Z")
        s.box((0, 0, .02), (.8, .5, .04), "CrateDark")
        for q in (-1, 1):
            s.box((q * .385, 0, .13), (.03, .5, .22), "Crate")
            for z in (.07, .19):
                s.box((0, q * .235, z), (.8, .03, .09), "Crate")
        if k:
            d.box((0, 0, .1), (.72, .42, .12), "Ice")
            for i in range(6):
                fish(d, -.02 + .04 * (i % 2), -.16 + i * .065, .165 + .012 * (i % 3), .5, "FishBlue" if i % 3 else "FishRed", 8 * (-1) ** i)
        s.T = d.T = old


def net_rack(s, d):
    """Nets hung up to dry between two poles."""
    for x in (-1.3, 1.3):
        s.cyl((x, 0, .9), .05, 1.8, "WoodDark", n=7)
    s.cyl((0, 0, 1.72), .035, 2.8, "Wood", n=7, rot=(0, 90, 0))
    n, m = 16, 8
    def at(i, k):
        t = i / n
        return Vector((-1.2 + t * 2.4, .06 * math.sin(i * .9) * (k / m), 1.7 - (k / m) * (1.15 + .2 * math.sin(i * 1.7) + .15 * math.sin(i * .6))))
    for i in range(n + 1):
        for k in range(m + 1):
            for a, b in (((i, k), (i + 1, k)), ((i, k), (i, k + 1))):
                if b[0] > n or b[1] > m:
                    continue
                p, q = at(*a), at(*b)
                side = (Vector((0, 0, 1)) if b[1] == a[1] else Vector((1, 0, 0))) * .007
                d.add([p - side, q - side, q + side, p + side, p - side + Vector((0, .008, 0)), q - side + Vector((0, .008, 0)), q + side + Vector((0, .008, 0)), p + side + Vector((0, .008, 0))],
                      [(3, 2, 1, 0), (4, 5, 6, 7)], "Net")
    for i in range(1, n, 2):
        d.ball(at(i, m), .045, "Orange" if i % 4 == 1 else "White")


# ---------------------------------------------------------------- the sea
def two_islands():
    """Like sea() in make_map.py, but evenly fine as far as a boat goes, and it knows the beach of the islet too."""
    main, small = smooth(PS(COAST)), [CENTRE + turned(p) for p in ccw(islet_shore())]
    def loop(shore):
        out = []
        for a, b in zip(shore, shore[1:] + shore[:1]):
            out += [a, a.lerp(b, .5)]
        return out
    loops = [loop(main), loop(small)]
    if sum(a.x * b.y - b.x * a.y for a, b in zip(main, main[1:] + main[:1])) < 0:
        raise SystemExit("SHORE runs the other way round")

    def away(p, shore):
        best = 1e9
        for a, b in zip(shore, shore[1:] + shore[:1]):
            ab = b - a
            best = min(best, (p - a - ab * max(0, min(1, (p - a).dot(ab) / ab.length_squared))).length)
        return best
    points, edges, rr = [], [], random.Random(12)
    for k, lp in enumerate(loops):
        n, first = len(lp), len(points)
        points += lp
        edges += [(first + i, first + (i + 1) % n) for i in range(n)]
        for r in (.35, .7, 1.05, 1.45, 1.95, 2.6, 3.4, 4.4, 5.6, 7):
            for p in offset(lp, -r):
                if r > 2:
                    p = p + Vector((rr.uniform(-.1, .1), rr.uniform(-.1, .1))) * r * .3
                if away(p, main if k else small) > 7.5:
                    points.append(p)
    # a jittered grid, coarser far away where nobody gets to
    def scatter(step, near, far, box):
        x = box[0]
        while x < box[2]:
            y = box[1]
            while y < box[3]:
                p = Vector((x + rr.uniform(-.3, .3) * step, y + rr.uniform(-.3, .3) * step))
                r = min(away(p, main), away(p, small))
                if near < r <= far and not inside(p, main) and not inside(p, small):
                    points.append(p)
                y += step
            x += step
    xs, ys = [p.x for p in main + small], [p.y for p in main + small]
    edge = (min(xs) - 50, min(ys) - 50, max(xs) + 50, max(ys) + 50)
    scatter(2.1, 8, 48, edge)
    far = (-256, -260, 310, 320)
    scatter(9, 50, 90, far)
    scatter(24, 94, 400, far)
    for t in range(13):
        for p in ((far[0] + (far[2] - far[0]) * t / 12, far[1]), (far[0] + (far[2] - far[0]) * t / 12, far[3]), (far[0], far[1] + (far[3] - far[1]) * t / 12), (far[2], far[1] + (far[3] - far[1]) * t / 12)):
            points.append(Vector(p))
    v, _, f, *_ = delaunay_2d_cdt(points, edges, [], 0, 1e-4)
    keep = []
    for t in f:
        m = sum((v[i] for i in t), Vector((0, 0))) / 3
        if not inside(m, loops[0]) and not inside(m, loops[1]):
            keep.append(tuple(t))
    d = Shape()
    d.uv = []
    for p in v:
        r = min(away(p, main), away(p, small))
        d.uv.append((r, -.03 - min(r, 4.5) * .1489 - max(0, r - 4.5)))
    d.add([(p.x, p.y, -.15) for p in v], keep, "Sea")
    print("SEA", len(v), "points", len(keep), "triangles")
    export("Sea", None, d)


WORN.update({n: () for n in ("Jetty", "Boat", "BoatWheel", "BoatMotor", "FishShop", "FishStand", "Barrel", "FishCrates")})
KIND_ADD = {"wood": "Deck DeckDark Crate CrateDark", "paint": "SeaWall Hull HullStripe Awning AwningBlue Engine IceDark", "cloth": "Rope"}
import surfaces  # noqa: E402
for k, names in KIND_ADD.items():
    for n in names.split():
        surfaces.KIND.setdefault(n, k)
islet()
two_islands()
for name, make in {
    "Jetty": jetty, "Boat": boat, "BoatWheel": boat_wheel, "BoatMotor": boat_motor, "FishShop": fish_shop, "FishStand": fish_stand, "Barrel": barrel, "FishCrates": fish_crates, "NetRack": net_rack,
    # HouseF and HouseG are made by make_houses.py
}.items():
    random.seed(31)
    a, b = Shape(), Shape()
    make(a, b)
    export(name, a, b)
print("DONE")
