"""The bait and tackle shop of the fishing island, the rods and the bait it sells.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_tackle.py -- <fbx_dir>
Made with the pieces of make_islet.py. Fronts look to +Y, which is the direction an object faces in Unity.
"""
import os

_islet = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_islet.py")
with open(_islet, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nislet()\ntwo_islands()")[0].replace("__file__", repr(_islet)), _islet, "exec"))

COLORS.update(TackleWall="F2C879", TackleWall2="EBBB66", TackleInside="FFE6D6", RoofTeal="2F8F83", RoofTeal2="287B71", Bamboo="DDB25E", BambooDark="A97A35", Soil="5A3D2B", Worm="E8909A", Shrimp="F59A78",
              RodBlue="2F6DB5", RodRed="B8323A", Gold="D9A63A", Line="EDEBE2")
for k, names in {"paint": "TackleWall TackleWall2 TackleInside RodBlue RodRed", "wood": "RoofTeal RoofTeal2 Bamboo BambooDark"}.items():
    for n in names.split():
        surfaces.KIND[n] = k


def turned_solid(d, at, rows, n=10):
    """Rows of (height, radius, colour of the ring that ends here), one on the other."""
    for (z0, r0, _), (z1, r1, c) in zip(rows, rows[1:]):
        d.cyl((at[0], at[1], at[2] + (z0 + z1) / 2), r0, z1 - z0, c, r1, n)


def bobber(d, at, r):
    rows = [(math.sin(math.radians(a)) * r, max(.01, math.cos(math.radians(a)) * r), "White" if a <= 0 else "Red") for a in range(-90, 91, 18)]
    turned_solid(d, at, rows, 12)
    d.cyl((at[0], at[1], at[2] + r * 1.25), r * .09, r * .6, "WoodDark", n=6)
    d.cyl((at[0], at[1], at[2]), r * 1.012, r * .1, "MetalDark", n=12)


def landing_net(d, at, tilt):
    old = d.T
    d.T = old @ Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(tilt[0]), 4, "X") @ Matrix.Rotation(math.radians(tilt[1]), 4, "Y")
    d.cyl((0, 0, .6), .018, 1.2, "Wood", n=6)
    n, r = 12, .2
    for i in range(n):
        a = math.tau * i / n
        d.box((math.cos(a) * r, 0, 1.4 + math.sin(a) * r), (.028, .028, .112), "Metal", (0, -math.degrees(a), 0))
    for i in range(-3, 4):
        w = math.sqrt(max(0, r * r - (i * .055) ** 2)) * 2
        d.box((i * .055, 0, 1.4), (.008, .008, w), "Net")
        d.box((0, 0, 1.4 + i * .055), (w, .008, .008), "Net")
    d.T = old


def tackle_shop(s, d):
    """A hut with its gable to the front, open to +Y. 5.2 wide, 4 deep, its floor at .06."""
    w, dp, h, rise = 5.2, 4.0, 2.7, 1.35
    hw, hd = w / 2, dp / 2
    s.box((0, 0, -.1), (w, dp, .32), "Deck")
    for i in range(1, 11):
        d.box((-hw + i * w / 11, 0, .061), (.015, dp - .05, .004), "DeckDark")
    s.box((0, hd + .3, -.06), (4.1, .6, .16), "DeckDark")
    random.seed(21)

    def planks(a, b, out):
        a, b = Vector(a), Vector(b)
        n = max(1, round((b - a).length / .3))
        along = abs((b - a).x) > .1
        for i in range(n):
            p = a.lerp(b, (i + .5) / n)
            wide = (b - a).length / n - .012
            d.box((p.x + out[0] * .03, p.y + out[1] * .03, h / 2 + .06 + random.uniform(-.015, .015)), (wide, .06, h - .1) if along else (.06, wide, h - .1), random.choice(("TackleWall", "TackleWall", "TackleWall2")))
    s.box((0, -hd + .05, h / 2), (w, .1, h), "TackleInside")
    planks((-hw, -hd, 0), (hw, -hd, 0), (0, -1))
    for q in (-1, 1):
        s.box((q * (hw - .05), 0, h / 2), (.1, dp, h), "TackleInside")
        planks((q * hw, -hd, 0), (q * hw, hd, 0), (q, 0))
        s.box((q * (hw - .3), hd - .05, h / 2), (.6, .1, h), "White")
        planks((q * hw, hd, 0), (q * (hw - .6), hd, 0), (0, 1))
        for x, y in ((hw, hd), (hw, -hd), (hw - .6, hd)):
            s.box((q * x, y, h / 2), (.16, .16, h), "White")
        # a small window with a frame in each side
        d.box((q * (hw + .05), -.1, 1.6), (.06, 1.1, .9), "White")
        d.box((q * (hw + .06), -.1, 1.6), (.07, .94, .74), "Glass")
        d.box((q * (hw + .07), -.1, 1.6), (.08, .05, .74), "White")
        d.box((q * (hw + .1), -.1, 1.12), (.2, 1.2, .06), "White")
    s.box((0, hd - .05, h - .1), (w, .16, .2), "White")
    # the gables and the roof
    for y in (-hd + .05, hd - .05):
        v = [(a, y + b, z) for b in (-.05, .05) for a, z in ((-hw, h), (hw, h), (0, h + rise))]
        s.add(v, [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], "TackleWall")
    over = hw + .42
    up = rise * over / hw
    slope, n = math.degrees(math.atan2(rise, hw)), 7
    for q in (-1, 1):
        for k in range(n):
            t = (k + .5) / n
            d.box((q * over * (1 - t), 0, h + rise + .1 - up * (1 - t)), (math.hypot(over, up) / n + .05, dp + .95, .07), "RoofTeal" if k % 2 else "RoofTeal2", (0, q * (slope - 4), 0))
        for y in (-hd - .44, hd + .44):         # white boards along the edge
            d.box((q * over / 2, y, h + rise + .03 - up / 2), (math.hypot(over, up) + .04, .06, .18), "White", (0, q * slope, 0))
        # what keeps the rain out from below
        s.add([(q * a, b, z) for z0 in (0, .04) for a, b, z in ((0, -hd, h + rise + z0), (hw, -hd, h + z0), (hw, hd, h + z0), (0, hd, h + rise + z0))],
              [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], "TackleInside")
    d.box((0, 0, h + rise + .17), (.26, dp + 1, .1), "RoofTeal2")
    # the sign, and a float as big as a pumpkin on the ridge
    d.box((0, hd + .12, h + .1), (3.5, .08, .66), "WoodDark")
    d.box((0, hd + .16, h + .1), (3.34, .06, .52), "RodBlue")
    old = d.T
    d.T = Matrix.Translation((0, hd + .2, h + .1)) @ Matrix.Rotation(math.pi, 4, "Z")
    d.text("BAIT & TACKLE", .4, "White", .05)
    d.T = old
    d.cyl((0, hd + .1, h + rise + .28), .06, .3, "WoodDark", n=7)
    bobber(d, (0, hd + .1, h + rise + .78), .4)
    # inside: the rail where the rods stand
    for z in (.3, 1.2):
        s.box((-.75, -hd + .16, z), (3.3, .12, .12), "WoodDark")
    s.box((-.75, -hd + .24, .1), (3.3, .28, .1), "CrateDark")
    # shelves behind the counter with tins, floats and line
    for z in (1.25, 1.75):
        s.box((1.7, -hd + .22, z), (1.45, .24, .05), "CrateDark")
        x = 1.1
        while x < 2.4:
            kind = random.randrange(4)
            if kind == 0:
                bobber(d, (x, -hd + .22, z + .105), .08)
            elif kind == 1:
                d.cyl((x, -hd + .22, z + .1), .07, .15, random.choice(("Teal", "Blue", "Yellow")), n=7)
            elif kind == 2:
                d.box((x, -hd + .22, z + .11), (.16, .16, .17), random.choice(("Crate", "Red", "Yellow")))
            else:
                d.cyl((x, -hd + .22, z + .07), .085, .09, "Line", n=8)
                for q in (-1, 1):
                    d.cyl((x, -hd + .22, z + .07 + q * .045), .1, .015, "RodBlue", n=8)
            x += .23
    # the catch of his life
    d.box((-.9, -hd + .12, 2.42), (1.15, .05, .4), "WoodDark")
    d.T = Matrix.Translation((-.9, -hd + .16, 2.42)) @ Matrix.Rotation(math.radians(-90), 4, "X") @ Matrix.Rotation(math.pi, 4, "Z")
    fish(d, 0, 0, 0, 1, "FishBlue")
    d.T = old
    # a net with floats on the side wall, a lifebuoy on the other
    for i in range(9):
        for k in range(6):
            d.box((-hw + .115, -1.0 + i * .2, 1.25 + k * .18 - .05 * math.sin(i * .8)), (.01, .21, .01), "Net")
        d.box((-hw + .115, -1.0 + i * .2, 1.7 - .05 * math.sin(i * .8)), (.01, .01, .92), "Net")
        if i % 2:
            bobber(d, (-hw + .16, -1.0 + i * .2, 1.24), .05)
    for i in range(12):
        a = math.tau * i / 12
        d.box((hw - .15, -.1 + math.cos(a) * .25, 2.0 + math.sin(a) * .25), (.09, .14, .09), "Red" if i // 3 % 2 else "White", (math.degrees(a) + 90, 0, 0))
    d.cyl((0, .1, h - .02), .2, .16, "MetalDark", .06, 8)
    d.cyl((0, .1, h + .6), .012, 1.2, "MetalDark", n=5)
    d.ball((0, .1, h - .12), .08, "Light")
    # nets to take along, in a barrel beside the entrance
    s.T = d.T = Matrix.Translation((-2.2, hd + .5, 0))
    barrel(s, d)
    landing_net(d, (.04, .02, .25), (4, 9))
    landing_net(d, (-.06, -.03, .22), (-5, -12))
    s.T = d.T = Matrix()


def tackle_counter(s, d):
    """1.9 long, its top at .95. The customer stands at +Y."""
    s.box((0, 0, .45), (1.8, .6, .9), "White")
    s.box((0, 0, .925), (1.9, .7, .05), "CrateDark")
    for i in range(9):
        d.box((-.8 + i * .2, .305, .45), (.185, .02, .84), "TackleWall" if i % 2 else "TackleWall2")
    d.box((0, .32, .06), (1.82, .02, .12), "RodBlue")


def rod(length, pole, joint, grip, reel, trim):
    """Stands on its end; the reel and the eyes are on the +Y side."""
    def make(s, d):
        d.cyl((0, 0, .02), .021, .04, trim, n=8)
        d.cyl((0, 0, .25), .017, .42, grip, n=8)
        d.cyl((0, 0, .47), .02, .03, trim, n=8)
        n = 9
        for i in range(n):
            z0, z1 = .48 + (length - .48) * i / n, .48 + (length - .48) * (i + 1) / n
            r0, r1 = .0125 - .009 * i / n, .0125 - .009 * (i + 1) / n
            d.cyl((0, 0, (z0 + z1) / 2), r0, z1 - z0, pole, r1, 6)
            if i:
                d.cyl((0, 0, z0), r0 + .003, .022, joint, n=6)
            if i in (2, 4, 6, 8):
                r = .026 - i * .002
                for k in range(8):
                    a = math.tau * k / 8
                    d.box((math.cos(a) * r, .012 + r + math.sin(a) * r, z0), (.005, r * .85, .005), "Metal", (0, 0, math.degrees(a)))
        # reel: a foot, a drum with line, a crank
        d.box((0, .035, .4), (.016, .05, .05), "MetalDark")
        d.cyl((0, .085, .4), .042, .05, "Line", n=10, rot=(0, 90, 0))
        for q in (-1, 1):
            d.cyl((q * .03, .085, .4), .055, .012, reel, n=10, rot=(0, 90, 0))
        d.box((.055, .085, .4), (.04, .012, .012), "Metal")
        d.box((.075, .085, .375), (.01, .014, .07), "Metal")
        d.cyl((.092, .085, .345), .012, .034, trim, n=7, rot=(0, 90, 0))
        # the line through the eyes down to a float that hangs on the rod
        d.box((0, .05, .42 + (length - .42) / 2), (.0035, .0035, length - .42), "Line", (math.degrees(math.atan2(.03, length)), 0, 0))
        bobber(d, (0, .045, length * .6), .028)
    return make


def worms(s, d):
    """An open tin of soil."""
    d.cyl((0, 0, .04), .075, .08, "Metal", n=10)
    d.cyl((0, 0, .04), .077, .045, "Red", n=10)
    d.cyl((0, 0, .076), .068, .012, "Soil", n=10)
    for _ in range(14):
        a, r = random.uniform(0, math.tau), random.uniform(0, .05)
        d.ball((math.cos(a) * r, math.sin(a) * r, .083), random.uniform(.008, .014), "Soil")
    for k in range(5):
        a, x, y = random.uniform(0, math.tau), random.uniform(-.03, .03), random.uniform(-.03, .03)
        for i in range(6):
            t = a + math.sin(i * .9 + k) * .8
            x, y = x + math.cos(t) * .011, y + math.sin(t) * .011
            d.ball((x, y, .092 + .01 * math.sin(i * math.pi / 5)), .0085, "Worm")


def shrimp(s, d):
    """A tub of ice with shrimps."""
    d.box((0, 0, .03), (.17, .13, .06), "White")
    d.box((0, 0, .058), (.182, .142, .012), "RodBlue")
    d.box((0, 0, .062), (.16, .12, .014), "Ice")
    for _ in range(12):
        r = random.uniform(.012, .02)
        d.box((random.uniform(-.065, .065), random.uniform(-.045, .045), .07), (r, r, r), random.choice(("Ice", "IceDark")), (random.uniform(0, 60), random.uniform(0, 60), 0))
    for k, (x, y, yaw) in enumerate(((-.045, .02, 10), (.005, -.022, 160), (.048, .02, 60), (-.04, -.035, 250), (.04, -.035, 320))):
        for i in range(6):
            a = math.radians(yaw + i * 32)
            d.ball((x + math.cos(a) * .022, y + math.sin(a) * .022, .083), .0115 - i * .0012, "Shrimp")


def lures(s, d):
    """A flat box with three shiny little fish with hooks."""
    d.box((0, 0, .012), (.2, .15, .024), "Crate")
    for q in (-1, 1):
        d.box((q * .097, 0, .025), (.008, .15, .05), "CrateDark")
        d.box((0, q * .072, .025), (.2, .008, .05), "CrateDark")
    for i, c in enumerate(("Yellow", "Teal", "RodRed")):
        y = -.045 + i * .045
        fish(d, 0, y, .027, .13, c, 5 * (-1) ** i)
        for x in (-.02, .045):
            d.box((x, y - .018, .034), (.003, .014, .003), "Metal")
            d.box((x + .005, y - .025, .034), (.012, .003, .003), "Metal")


def swimmer(s, d):
    """The float that lies in the water; the waterline is z = 0."""
    bobber(d, (0, 0, 0), .06)


NEW = {"FishingFloat": swimmer, "TackleShop": tackle_shop, "TackleCounter": tackle_counter,
       "RodBamboo": rod(1.9, "Bamboo", "BambooDark", "Rope", "CrateDark", "WoodDark"), "RodSea": rod(2.05, "RodBlue", "White", "Black", "Metal", "RodBlue"), "RodCaptain": rod(2.2, "RodRed", "Gold", "WoodDark", "Gold", "Gold"),
       "BaitWorms": worms, "BaitShrimp": shrimp, "BaitLures": lures}
WORN.update({n: () for n in NEW})
for name, make in NEW.items():
    random.seed(31)
    a, b = Shape(), Shape()
    make(a, b)
    export(name, a, b)
print("DONE")
