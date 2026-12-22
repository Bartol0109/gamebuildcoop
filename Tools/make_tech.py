"""The Tech Market in the village (hollow, one can walk in) and what stands in it. Scooters and robots are sold there.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_tech.py -- <fbx_dir>
Takes the place of one pink house, so it is as big as that: 8 by 7. Fronts look to +Y, which is the direction an object faces in Unity.
"""
import os

_market = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_market.py")
with open(_market, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nWORN.update(ShopShelf")[0], _market, "exec"))

COLORS.update(TechWall="E6ECEE", TechDark="2C3641", TechCyan="35C4DC", TechFloor="C9CED1", TechFloor2="AEB6BB", TechGrey="9FAAB2", TechViolet="7D63D6", TechScreen="14222F", TechLime="A8DB4E", TechCoral="FF7A66")
W, D = 8.0, 7.0
DOOR, DOORTOP = 1.8, 2.3
WX0, WX1, SILL, TOP = 1.3, 3.45, .35, 2.35      # the show windows: from, to, sill, top


def chip(d, x, y, z, r):
    """A computer chip, seen from +Y."""
    for i in range(4):
        o = (i - 1.5) * r * .42
        d.box((x + o, y, z), (r * .14, .05, r * 2.5), "TechGrey")
        d.box((x, y, z + o), (r * 2.5, .05, r * .14), "TechGrey")
    d.box((x, y + .01, z), (r * 1.9, .08, r * 1.9), "TechCyan")
    d.box((x, y + .035, z), (r * 1.1, .08, r * 1.1), "TechDark")


def words(d, what, size, c, y, z, x=0):
    d.T = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.pi, 4, "Z")
    d.text(what, size, c, .04)
    d.T = Matrix()


def store(s, d):
    hw, hd = W / 2, D / 2
    s.box((0, 0, FLOOR / 2 - .1), (W - .02, D - .02, FLOOR + .2), "TechFloor")
    for i in range(-3, 4):           # big tiles
        d.box((i * 1.05, 0, FLOOR + .001), (.02, D - 2 * T, .004), "TechFloor2")
        if abs(i) < 3:
            d.box((0, i * 1.05, FLOOR + .0015), (W - 2 * T, .02, .004), "TechFloor2")
    s.box((0, -hd + T / 2, H / 2), (W, T, H), "PlasterIn")
    for x in (-1, 1):
        s.box((x * (hw - T / 2), 0, H / 2), (T, D - 2 * T, H), "PlasterIn")
    # clean white panels inside
    d.box((0, -hd + T + .006, 1.5), (W - 2 * T, .012, CEIL - FLOOR), "TechWall")
    for x in (-1, 1):
        d.box((x * (hw - T - .006), 0, 1.5), (.012, D - 2 * T, CEIL - FLOOR), "TechWall")
    d.box((0, -hd + T + .016, FLOOR + .06), (W - 2 * T, .02, .12), "TechDark")
    for x in (-1, 1):
        d.box((x * (hw - T - .016), 0, FLOOR + .06), (.02, D - 2 * T, .12), "TechDark")
    y = hd - T / 2
    for q in (-1, 1):
        s.box((q * (hw + WX1) / 2, y, H / 2), (hw - WX1, T, H), "PlasterIn")
        s.box((q * (DOOR / 2 + WX0) / 2, y, TOP / 2), (WX0 - DOOR / 2, T, TOP), "PlasterIn")
        s.box((q * (WX0 + WX1) / 2, y, SILL / 2), (WX1 - WX0, T, SILL), "PlasterIn")
        for x in (WX0, WX1):
            d.box((q * x, y, (SILL + TOP) / 2), (.08, T + .08, TOP - SILL), "TechDark")
        for z in (SILL, TOP):
            d.box((q * (WX0 + WX1) / 2, y, z), (WX1 - WX0 + .14, T + .12, .08), "TechDark")
        d.box((q * (DOOR / 2 + .02), y, DOORTOP / 2), (.08, T + .08, DOORTOP), "TechDark")
        d.box((q * (hw + DOOR / 2 + .1) / 2, hd + .035, .15), (hw - DOOR / 2 - .1, .07, .3), "TechDark")
    s.box((0, y, (TOP + H) / 2), (2 * WX1, T, H - TOP), "PlasterIn")
    s.box((0, y, (DOORTOP + TOP) / 2), (DOOR, T, TOP - DOORTOP), "PlasterIn")
    d.box((0, y, DOORTOP + .01), (DOOR + .12, T + .06, .1), "TechDark")
    for c, size in (((0, -hd - .035, .2), (W + .14, .07, .4)), ((-hw - .035, 0, .2), (.07, D, .4)), ((hw + .035, 0, .2), (.07, D, .4))):
        d.box(c, size, "Stone2")
    s.box((0, 0, CEIL + .05), (W - 2 * T, D - 2 * T, .1), "Ceiling")
    for i in range(4):               # steel beams and long lamps
        d.box((0, -2.4 + i * 1.6, CEIL - .06), (W - 2 * T, .1, .12), "TechDark")
    for x in (-2.3, 0, 2.3):
        for yy in (-1.6, 1.6):
            d.box((x, yy, CEIL - .16), (1.3, .2, .07), "White")
            d.box((x, yy, CEIL - .2), (1.2, .14, .02), "Light")
    # step and mat
    s.box((0, hd + .45, .02), (2.4, .9, .05), "Paving")
    d.box((0, hd + .42, .05), (1.4, .6, .02), "TechCyan")
    # a short awning over the door only: a street lamp stands right beside it
    n, w, y0, y1, z0, z1 = 9, 2.5, hd, hd + .9, 2.86, 2.56
    for i in range(n):
        x, c = -w / 2 + (i + .5) * w / n, "TechCyan" if i % 2 == 0 else "White"
        a, b = x - w / n / 2, x + w / n / 2
        d.add([(a, y0, z0), (b, y0, z0), (b, y1, z1), (a, y1, z1), (a, y0, z0 + .04), (b, y0, z0 + .04), (b, y1, z1 + .04), (a, y1, z1 + .04)],
              [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], c)
        d.box((x, y1, z1 - .06), (w / n, .03, .16), c)
    # what there is to buy, over the awning
    d.box((0, hd + .05, 3.22), (3.1, .1, .44), "TechDark")
    words(d, "SCOOTERS & ROBOTS", .235, "White", hd + .11, 3.21)
    # upstairs
    for face in range(4):
        d.T = Matrix.Rotation(math.radians(90 * face), 4, "Z")
        half, width = (hd, W) if face % 2 == 0 else (hw, D)
        for x in (-width * .31, 0, width * .31):
            z = 4.4
            d.box((x, half, z), (.98, .12, 1.12), "White")
            d.box((x, half, z), (.82, .15, .96), "Glass")
            d.box((x, half, z), (.06, .18, .96), "White")
            d.box((x, half + .06, z - .6), (1.12, .2, .08), "White")
            for q in (-.73, .73):
                d.box((x + q, half + .02, z), (.44, .12, 1.12), "TechDark")
                for r in range(4):
                    d.box((x + q, half + .085, z - .36 + r * .24), (.34, .02, .05), "TechCyan")
    d.T = Matrix()
    # the roof of the other houses
    ax, ay = hw + .45, hd + .45
    m, sq = min(ax, ay), ((-1, -1), (1, -1), (1, 1), (-1, 1))
    for k in range(7):
        i0, i1 = m * k / 7, m * (k + 1) / 7
        z0, z1 = H + 1.9 * k / 7, H + 1.9 * (k + 1) / 7
        lx, ly, tx, ty = ax - i0, ay - i0, max(.02, ax - .05 - i1), max(.02, ay - .05 - i1)
        d.add([(a * lx, b * ly, z0 - .08) for a, b in sq] + [(a * lx, b * ly, z0) for a, b in sq] + [(a * tx, b * ty, z1) for a, b in sq],
              [(3, 2, 1, 0), (8, 9, 10, 11)] + [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)] + [(4 + i, 4 + (i + 1) % 4, 8 + (i + 1) % 4, 8 + i) for i in range(4)], "Tile1" if k % 2 else "Tile2")
    # the big sign stands on the edge of the roof
    sy = hd + .28
    for x in (-2.1, 2.1):
        d.box((x, sy - .1, 5.75), (.09, .09, .9), "MetalDark")
        d.box((x, sy - .48, 5.85), (.06, .9, .06), "MetalDark", (-18, 0, 0))
    d.box((0, sy, 6.0), (6.5, .14, .96), "TechCyan")
    d.box((0, sy + .04, 6.0), (6.3, .1, .78), "TechDark")
    words(d, "TECH MARKET", .62, "White", sy + .1, 5.99)
    for q in (-1, 1):
        chip(d, q * 2.72, sy + .1, 6.0, .22)


# ---------------------------------------------------------------- inside
def pad(s, d, w, l):
    """A low step that something for sale stands on."""
    s.box((0, 0, .05), (w, l, .1), "TechDark")
    d.box((0, 0, .105), (w - .1, l - .1, .012), "TechGrey")
    for q in (-1, 1):
        d.box((0, q * (l / 2 + .004), .06), (w - .04, .012, .05), "TechCyan")
        d.box((q * (w / 2 + .004), 0, .06), (.012, l - .04, .05), "TechCyan")


BRIGHT = ("TechCyan", "TechViolet", "TechLime", "TechCoral")


def picture(d, x, y, z, w, h, kind):
    """What a screen shows, seen from +Y: a chart, a sunset, or tiles."""
    d.box((x, y, z), (w, .01, h), "TechScreen")
    y += .008
    if kind == 0:
        for i in range(5):
            k = h * (.2 + .13 * ((i * 3) % 5))
            d.box((x - w * .34 + i * w * .17, y, z - h * .38 + k / 2), (w * .1, .008, k), BRIGHT[i % 4])
    elif kind == 1:
        d.box((x, y, z), (w * .94, .006, h * .9), "TechViolet")
        d.box((x, y + .002, z - h * .28), (w * .94, .008, h * .34), "TechCyan")
        d.cyl((x + w * .12, y + .002, z + h * .02), h * .2, .01, "TechCoral", n=14, rot=(90, 0, 0))
    else:
        for i in range(3):
            for j in range(2):
                d.box((x + (i - 1) * w * .3, y, z + (j - .5) * h * .42), (w * .25, .008, h * .34), BRIGHT[(i + j * 2) % 4])


def screen_wall(s, d):
    """Televisions on a dark board, 3.2 wide; it hangs with its back at y = 0, its middle at the origin."""
    d.box((0, .02, 0), (3.2, .04, 1.36), "TechDark")
    for z in (-.69, .69):
        d.box((0, .03, z), (3.24, .06, .03), "TechCyan")
    for x, z, w, h, kind in ((-.82, 0, 1.42, .84, 1), (.5, .32, .92, .54, 0), (.5, -.32, .92, .54, 2), (1.28, .32, .5, .54, 2), (1.28, -.32, .5, .54, 0)):
        d.box((x, .06, z), (w, .05, h), "TechGrey")
        picture(d, x, .088, z, w - .05, h - .05, kind)


def phone(d, x, y, z, c):
    d.box((x, y, z + .075), (.075, .014, .15), "TechDark", (-12, 0, 0))
    d.box((x, y + .009, z + .077), (.062, .006, .13), c, (-12, 0, 0))
    d.box((x, y - .02, z + .012), (.06, .06, .024), "TechGrey")


def speaker(d, x, y, z, c, h=.26):
    d.box((x, y, z + h / 2), (.15, .15, h), c)
    d.cyl((x, y + .077, z + h * .34), .052, .012, "TechDark", n=12, rot=(90, 0, 0))
    d.cyl((x, y + .077, z + h * .74), .03, .012, "TechDark", n=10, rot=(90, 0, 0))


def headphones(d, x, y, z, c):
    d.cyl((x, y, z + .01), .05, .02, "TechGrey", n=10)
    d.cyl((x, y, z + .12), .009, .24, "TechGrey", n=5)
    for i in range(7):
        t = math.pi * i / 6
        d.box((x + math.cos(t) * .08, y, z + .17 + math.sin(t) * .08), (.045, .03, .02), c, (0, 90 - math.degrees(t), 0))
    for q in (-1, 1):
        d.cyl((x + q * .08, y, z + .14), .04, .035, "TechDark", n=9, rot=(0, 90, 0))


def laptop(s, d):
    d.box((0, 0, .011), (.36, .25, .022), "TechGrey")
    d.box((0, -.02, .0235), (.3, .12, .004), "TechDark")
    d.box((0, .085, .0235), (.1, .05, .003), "TechFloor")
    d.T = d.T @ Matrix.Translation((0, -.125, .02)) @ Matrix.Rotation(math.radians(14), 4, "X")
    d.box((0, 0, .12), (.36, .014, .24), "TechGrey")
    picture(d, 0, .009, .122, .33, .205, 1)


def parcel(d, x, y, z, w, h, c):
    d.box((x, y, z + h / 2), (w, .24, h), "White")
    d.box((x, y + .122, z + h / 2), (w * .8, .006, h * .5), c)
    d.box((x, y + .122, z + h * .9), (w, .006, h * .1), "TechDark")


def tech_shelf(s, d):
    """Phones, headphones, speakers and boxes. Just to look at."""
    s.box((0, -.2, 1.0), (BAY, .04, 2.0), "TechWall")
    for x in (-BAY / 2 + .02, BAY / 2 - .02):
        s.box((x, 0, 1.0), (.04, .44, 2.0), "TechDark")
    for z in (.1, .55, 1.0, 1.45):
        s.box((0, 0, z - .02), (BAY - .08, .42, .04), "TechWall")
        d.box((0, .215, z - .03), (BAY - .08, .015, .035), "TechCyan")
    s.box((0, 0, 1.99), (BAY, .46, .05), "TechDark")
    for i in range(5):
        phone(d, -.4 + i * .2, .08, 1.45, BRIGHT[i % 4])
    for i in range(4):
        headphones(d, -.375 + i * .25, .05, 1.0, BRIGHT[(i + 1) % 4])
    for i, c in enumerate(("TechWall", "TechViolet", "TechCoral", "TechCyan")):
        speaker(d, -.375 + i * .25, .04, .55, c, .3 if i % 2 else .24)
    for i in range(3):
        parcel(d, -.34 + i * .34, .04, .1, .28, .3 - i % 2 * .08, BRIGHT[(i + 2) % 4])


def tech_table(s, d):
    """1.7 by .75, its top at .88: things one may try out."""
    s.box((0, 0, .855), (1.7, .75, .05), "TechWall")
    d.box((0, 0, .822), (1.6, .65, .02), "TechCyan")
    for x in (-.62, .62):
        s.box((x, 0, .41), (.1, .6, .82), "TechDark")
    s.box((0, 0, .015), (1.5, .62, .03), "TechDark")
    z = .88
    for x, y, turn in ((-.55, .14, 0), (.05, .14, 0), (.45, -.18, 180)):
        d.T = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(turn), 4, "Z")
        laptop(d, d)
    d.T = Matrix.Translation((0, -.16, 0)) @ Matrix.Rotation(math.pi, 4, "Z")
    for i in range(3):
        phone(d, .1 + i * .2, .02, z, BRIGHT[i])
    d.T = Matrix()
    headphones(d, .42, .18, z, "TechCoral")
    speaker(d, .68, .12, z, "TechViolet", .22)


def tech_counter(s, d):
    """2.2 long, its top at .95. The customer stands at +Y."""
    s.box((0, 0, .46), (2.2, .66, .92), "TechWall")
    s.box((0, 0, .925), (2.3, .76, .05), "TechDark")
    d.box((0, .335, .06), (2.22, .02, .12), "TechDark")
    d.box((0, .336, .8), (2.22, .02, .035), "TechCyan")
    for x in (-.74, 0, .74):
        d.box((x, .333, .44), (.62, .014, .5), "TechFloor")
    chip(d, 0, .35, .44, .13)


NEW = {"TechMarket": store, "TechCounter": tech_counter, "ScooterPad": lambda s, d: pad(s, d, 1.0, 1.5), "RobotPad": lambda s, d: pad(s, d, 1.0, 1.0), "ScreenWall": screen_wall, "TechShelf": tech_shelf,
       "TechTable": tech_table, "Laptop": laptop}
WORN.update({n: () for n in NEW if n not in ("ScreenWall", "Laptop")})
KIND_ADD = {"paint": "TechDark TechGrey"}
import surfaces  # noqa: E402
for k, names in KIND_ADD.items():
    for n in names.split():
        surfaces.KIND.setdefault(n, k)
for name, make in NEW.items():
    random.seed(31)
    a, b = Shape(), Shape()
    make(a, b)
    export(name, a, b)
print("DONE")
