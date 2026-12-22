"""The third island, out to sea from the rental beach and as far from the main island as the fishing islet: its land, the little wooden
bar with its covered terrace, and the sea that now has three islands in it (this script makes Sea.fbx from now on).

Usage: blender -b --factory-startup --python-exit-code 1 -P make_cove.py -- <fbx_dir>
In metres round the middle of the island; its jetty is toward +Y, which is the direction an object faces in Unity and looks at the main island.
Where it lies and its shore are also in Scripts/Sea/SeaSurface.cs (Cove, CoveYaw, covePoints).
"""
import os

_beach = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_beach.py")
with open(_beach, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nsand()\ntwo_islands()")[0].replace("__file__", repr(_beach)), _beach, "exec"))

COLORS.update(Pine="C99A62", PineDark="A97B4B", Board="8B6A4A", BoardDark="6E5038", Beam="5A3F2B", Reed="CDB27C", ReedDark="A98D5A", Straw="CFAE6E",
              Plastic="E8592B", Steel="B9C1C8", TableTop="CFD2D0", Bulb="FFE9A8", Cable="2B2B2B", Shell="F3E6DA", ShellPink="EBC3B8", Sign="F4EBD6")
COVE_CENTRE = Vector((-137.7, 71.6))     # out to sea from the rental beach, a little to the left as one looks out from there
COVE_TURN = 112                          # its jetty looks at the rental beach
COVE = [(25, 2), (23, 10), (16, 17), (6, 21), (-5, 21), (-15, 17), (-23, 10), (-26, 1), (-23, -9), (-15, -16), (-5, -20), (6, -20), (16, -16), (23, -8)]
FLOOR = .36                              # the deck of the terrace above the sand
DX, DY0, DY1 = 5.0, 2.2, 12.0            # deck: half its width, back and front
HX, HY0, HY1, HH = 2.3, 2.2, 5.2, 2.55   # the hut at the back of the deck


def cove_turned(p):
    a = math.radians(COVE_TURN)
    return Vector((p.x * math.cos(a) + p.y * math.sin(a), p.y * math.cos(a) - p.x * math.sin(a)))


def cove_shore():
    return ccw(smooth([Vector(p) for p in COVE]))


def cove_land():
    shore = cove_shore()
    s, d = Shape(), Shape()
    s.prism(shore, -1.2, -.03, "Sand")
    s.prism([p * (.72 + .05 * math.sin(i * .7) + .03 * math.sin(i * 2.1)) + Vector((0, -2.2)) for i, p in enumerate(shore)], -.5, 0, "Grass")
    out, deep = offset(shore, -4.5), offset(shore, -9)
    for i in range(len(shore)):
        j = (i + 1) % len(shore)
        s.prism([shore[i], shore[j], out[j], out[i]], -1.2, [-.03, -.03, -.7, -.7], "WetSand")
        s.prism([out[i], out[j], deep[j], deep[i]], -6, [-.7, -.7, -5, -5], "WetSand")
    # no stepping stones here: the sand and the grass are enough
    export("Cove", s, d)


POSTS = set()      # where a railing already has a post: two railings meeting at a corner share one
END = .2           # the posts at the ends of a railing and those of the roof


def railing(s, d, a, b, z, out):
    """Wide planks between posts, like at the beach in Nin. The posts at both ends are thicker, with a cap; every board ends
    flat against them, and the two boards below lie against the outer side of the posts in between."""
    a, b, out = Vector(a), Vector(b), Vector(out)
    n = max(1, round((b - a).length / 1.6))
    along = (b - a).normalized()
    for i in range(n + 1):
        p = a.lerp(b, i / n)
        key = (round(p.x, 2), round(p.y, 2))
        if key in POSTS:
            continue
        POSTS.add(key)
        if i in (0, n):
            s.box((p.x, p.y, z + .52), (END, END, 1.04), "Beam")
            d.box((p.x, p.y, z + 1.055), (END + .04, END + .04, .03), "BoardDark")
        else:
            s.box((p.x, p.y, z + .47), (.12, .12, .94), "Beam")
    mid, length, yaw = (a + b) / 2, (b - a).length - END, math.degrees(math.atan2(along.y, along.x))
    s.box((mid.x, mid.y, z + .965), (length, .2, .05), "Board", (0, 0, yaw))       # the top board, wide enough for a glass
    side = mid + out * (.06 + .02)
    for h in (.62, .3):
        d.box((side.x, side.y, z + h), (length, .04, .16), "BoardDark", (0, 0, yaw))


def cove_bar():
    s, d = Shape(), Shape()
    # ---- the deck on short posts, steps down toward the jetty
    # it reaches a little behind the hut, so that the hut stands on it; boards side by side without gaps, a board round the edge
    B0 = DY0 - .1
    s.box((0, (B0 + DY1) / 2, FLOOR / 2 - .1), (2 * DX, DY1 - B0, FLOOR + .2), "BoardDark")
    for k in range(round(2 * DX / .2)):
        x = -DX + .1 + k * .2
        d.box((x, (B0 + DY1) / 2, FLOOR + .006), (.2, DY1 - B0, .016), random.choice(("Board", "BoardDark", "Board", "Pine")))
    for y in (B0 - .015, DY1 + .015):
        d.box((0, y, FLOOR / 2 - .033), (2 * DX + .06, .03, FLOOR + .094), "Beam")
    for x in (-DX - .015, DX + .015):
        d.box((x, (B0 + DY1) / 2, FLOOR / 2 - .033), (.03, DY1 - B0, FLOOR + .094), "Beam")
    for k, w in enumerate((2.2, 2.0, 1.8)):
        z = FLOOR - (k + 1) * FLOOR / 3.5
        s.box((0, DY1 + .2 + k * .32, z / 2 - .05), (w, .34 + k * .0, z + .1), "Board")
        d.box((0, DY1 + .2 + k * .32 + .14, z + .005), (w - .06, .06, .012), "BoardDark")
    # ---- railings round it, open at the steps and at the door of the hut; where a post of the roof stands, the railing uses that one
    for x in (-DX + .06, DX - .06):
        for y in (HY1, (HY1 + DY1) / 2, DY1 - .06):
            POSTS.add((round(x, 2), round(y, 2)))
    gap, R = 1.2, DX - .06
    railing(s, d, (-R, DY1 - .06), (-gap, DY1 - .06), FLOOR, (0, 1))
    railing(s, d, (gap, DY1 - .06), (R, DY1 - .06), FLOOR, (0, 1))
    for q in (-1, 1):       # the sides run from roof post to roof post
        stops = [DY0 + .06, HY1, (HY1 + DY1) / 2, DY1 - .06]
        for y0, y1 in zip(stops, stops[1:]):
            railing(s, d, (q * R, y0), (q * R, y1), FLOOR, (q, 0))
    railing(s, d, (-R, DY0 + .06), (-HX - .17, DY0 + .06), FLOOR, (0, -1))
    railing(s, d, (HX + .17, DY0 + .06), (R, DY0 + .06), FLOOR, (0, -1))

    # ---- posts and the reed roof over the terrace: a gable, its ridge from the hut to the steps
    TOP, RIDGE, R0, R1 = FLOOR + 2.45, FLOOR + 3.35, HY1 - .1, DY1 + .55
    for x in (-DX + .06, DX - .06):
        for y in (HY1, (HY1 + DY1) / 2, DY1 - .06):
            s.box((x, y, (FLOOR + TOP) / 2), (END, END, TOP - FLOOR), "Beam")
    for x in (-DX + .06, DX - .06):
        d.box((x, (R0 + R1) / 2, TOP + .08), (.16, R1 - R0, .18), "Beam")
    for y in (HY1, DY1 - .06):
        d.box((0, y, TOP + .08), (2 * DX + .2, .16, .16), "Beam")
        d.box((0, y, (TOP + .16 + RIDGE - .09) / 2), (.12, .12, RIDGE - .09 - TOP - .16), "Beam")      # from the cross beam up to the ridge, not into them
    d.box((0, (R0 + R1) / 2, RIDGE), (.18, R1 - R0 + .2, .18), "Beam")
    half = DX + .7
    slope = math.degrees(math.atan2(RIDGE - TOP + .05, half))
    width = math.hypot(half, RIDGE - TOP + .05)
    a = math.radians(slope)
    for q in (-1, 1):
        # everything on one slope is placed along it: down the slope and away from its surface
        centre = Vector((q * half / 2, 0, (TOP + RIDGE) / 2 + .06))
        down, up = Vector((q * math.cos(a), 0, -math.sin(a))), Vector((q * math.sin(a), 0, math.cos(a)))

        def on(u, off, y):
            p = centre + down * u + up * off
            return (p.x, y, p.z)
        # rafters seen from below, then the reed on them, rows of darker reed on top, and its ragged edge
        for k in range(9):
            d.box(on(0, -.05 - .01 - .045, R0 + k * (R1 - R0) / 8), (width - .1, .07, .09), "Beam", (0, q * slope, 0))
        s.box(on(0, 0, (R0 + R1) / 2), (width + .1, R1 - R0 + .5, .1), "Reed", (0, q * slope, 0))
        for k in range(6):
            d.box(on(width / 2 - .3 - k * .9, .05 + .02 + .004, (R0 + R1) / 2), (.1, R1 - R0 + .45, .04), random.choice(("ReedDark", "Straw")), (0, q * slope, 0))
        for k in range(100):         # close together, so that their shadow is whole and doesn't flicker in stripes over the deck
            d.box(on(width / 2 + .12 + random.uniform(-.04, .08), -.07 + random.uniform(-.03, .03), R0 - .2 + k * (R1 - R0 + .4) / 100), (.42, .095, .05),
                  random.choice(("Reed", "ReedDark", "Straw")), (0, q * slope, 0))

    # ---- the hut: pale pine planks, a lean-to roof, the bar in its front
    SILL, LINTEL = FLOOR + 1.0, FLOOR + 2.05
    # the side walls run the whole length, the back and front walls fit between them: pieces meet but never lie in one another
    T, IN = .1, HX - .05
    tilt = math.atan2(.3, HY1 - HY0 + 1)
    def under(y):           # the underside of the lean-to roof
        return FLOOR + HH + .17 - .04 / math.cos(tilt) + (y - ((HY0 + HY1) / 2 + .15)) * math.tan(tilt)
    top = lambda y: under(y) + .03          # the walls go up into it, so that no light comes in between

    def wall(a, b, z0, z1, color="Pine"):
        a, b = Vector(a), Vector(b)
        dv = (b - a).normalized()
        n = Vector((-dv.y, dv.x)) * T / 2
        pts = [a - n, b - n, b + n, a + n]
        s.prism(pts, z0, [z1(p.y) if callable(z1) else z1 for p in pts], color)
    wall((-HX, HY0 - .05), (-HX, HY1 + .05), FLOOR, top)
    wall((HX, HY0 - .05), (HX, HY0 + .25), FLOOR, top)               # the door is in the right wall
    wall((HX, HY0 + 1.25), (HX, HY1 + .05), FLOOR, top)
    wall((HX, HY0 + .25), (HX, HY0 + 1.25), FLOOR + 2.1, top)
    wall((-IN, HY0), (IN, HY0), FLOOR, top)
    wall((-IN, HY1), (-1.75, HY1), FLOOR, top)
    wall((1.75, HY1), (IN, HY1), FLOOR, top)
    wall((-1.75, HY1), (1.75, HY1), LINTEL, top)
    wall((-1.75, HY1), (1.75, HY1), FLOOR, SILL - .06, "PineDark")
    # a frame round the door
    for y in (HY0 + .25, HY0 + 1.25):
        d.box((HX + .065, y, FLOOR + 1.05), (.03, .08, 2.1), "PineDark")
    d.box((HX + .065, HY0 + .75, FLOOR + 2.13), (.03, 1.08, .08), "PineDark")
    # the vertical boards outside, with dark gaps between them
    for face, (a, b) in enumerate((((-HX - .06, HY0), (-HX - .06, HY1)), ((-HX, HY0 - .06), (HX, HY0 - .06)), ((-HX, HY1 + .06), (HX, HY1 + .06)))):
        a, b = Vector(a), Vector(b)
        n = round((b - a).length / .26)
        for i in range(1, n):
            p = a.lerp(b, i / n)
            z0, z1 = FLOOR, under(p.y)
            if face == 2 and abs(p.x) < 1.75:
                z1 = SILL - .06
            d.box((p.x, p.y, (z0 + z1) / 2), (.02 if face == 0 else .025, .02 if face else .025, z1 - z0), "PineDark")
    # the lean-to roof, a little higher at the front
    d.box((0, HY1 + .05, LINTEL + .1), (2 * HX + .1, .1, .16), "PineDark")
    roof_tilt = math.degrees(math.atan2(.3, HY1 - HY0 + 1))
    s.box((0, (HY0 + HY1) / 2 + .15, FLOOR + HH + .17), (2 * HX + .6, HY1 - HY0 + 1.1, .08), "Board", (roof_tilt, 0, 0))
    for k in range(10):
        t = math.radians(roof_tilt)
        d.box((-HX - .25 + k * (2 * HX + .5) / 9, (HY0 + HY1) / 2 + .15 - math.sin(t) * .065, FLOOR + HH + .17 + math.cos(t) * .065), (.1, HY1 - HY0 + 1.06, .04), "BoardDark", (roof_tilt, 0, 0))
    d.box((0, HY1 + .62, FLOOR + HH + .1), (2 * HX + .62, .05, .22), "Pine")
    # the bar: its top reaches out over the deck; a ship's wheel on the planks below it
    s.box((0, HY1 + .02, SILL - .03), (3.6, .62, .06), "Board")
    d.box((0, HY1 + .32, SILL - .07), (3.62, .04, .04), "BoardDark")
    # a real wheel: a rim of short pieces, a hub, eight spokes that go through the rim into the handles
    d.T = Matrix.Translation((0, HY1 + .13, FLOOR + .48)) @ Matrix.Rotation(math.pi / 2, 4, "X")
    for k in range(16):
        a = (k + .5) * math.tau / 16
        d.box((math.cos(a) * .25, math.sin(a) * .25, 0), (.042, .1, .04), "BoardDark", (0, 0, math.degrees(a)))
    d.cyl((0, 0, 0), .065, .07, "Beam", n=6)
    for k in range(8):
        a = k * math.pi / 4
        d.box((math.cos(a) * .19, math.sin(a) * .19, 0), (.27, .026, .026), "Board", (0, 0, math.degrees(a)))
        d.box((math.cos(a) * .37, math.sin(a) * .37, 0), (.14, .036, .036), "Beam", (0, 0, math.degrees(a)))
    d.T = Matrix()
    # inside: the shelf under the bar, the back counter with room for the coffee machine, and two empty bays for fridges
    s.box((0, HY1 - .25, FLOOR + .55), (3.3, .32, .03), "PineDark")
    s.box((-1.37, HY0 + .36, FLOOR + .45), (1.66, .62, .9), "PineDark")
    s.box((-1.37, HY0 + .37, FLOOR + .915), (1.74, .66, .04), "Board")
    d.box((-1.62, HY0 + .42, FLOOR + .94), (.5, .36, .012), "Cable")             # a rubber mat where the coffee machine goes
    for x in (-.02, .92):            # the fridge bays: a socket on the wall and a worn patch on the floor
        d.box((x + .43, HY0 + .06, FLOOR + .32), (.1, .03, .07), "Sign")
        d.box((x + .43, HY0 + .45, FLOOR + .017), (.74, .7, .006), "Cable")
    d.box((1.85, HY0 + .07, FLOOR + 1.5), (.03, .03, 1.15), "Cable")
    s.box((-1.4, HY0 + .12, FLOOR + 1.55), (1.7, .22, .03), "Pine")             # a shelf over the counter, empty for now
    for x in (-2.0, -.8):
        d.box((x, HY0 + .12, FLOOR + 1.47), (.03, .2, .14), "PineDark")
    # the board with the name above the bar
    d.box((0, HY1 + .12, LINTEL + .38), (1.9, .05, .42), "Sign")
    d.box((0, HY1 + .1, LINTEL + .38), (2.0, .04, .5), "BoardDark")
    d.T = Matrix.Translation((0, HY1 + .15, LINTEL + .38)) @ Matrix.Rotation(math.pi, 4, "Z")
    d.text("COVE BAR", .26, "Beam", .02)
    d.T = Matrix()
    # a string of bulbs along the front of the hut and round the beams of the terrace
    def bulbs(a, b, sag, n):
        a, b = Vector(a), Vector(b)
        for i in range(n + 1):
            t = i / n
            p = a.lerp(b, t)
            p.z -= sag * 4 * t * (1 - t)
            d.ball(tuple(p), .035, "Bulb", (1, 1, 1.3), 1)
            if i < n:
                q = a.lerp(b, (i + 1) / n)
                q.z -= sag * 4 * ((i + 1) / n) * (1 - (i + 1) / n)
                m, dv = (p + q) / 2, q - p
                d.box(tuple(m + Vector((0, 0, .04))), (dv.length, .008, .008), "Cable",
                      (0, -math.degrees(math.atan2(dv.z, math.hypot(dv.x, dv.y))), math.degrees(math.atan2(dv.y, dv.x))))
    bulbs((-HX - .2, HY1 + .72, FLOOR + HH - .06), (HX + .2, HY1 + .72, FLOOR + HH - .06), .14, 9)
    for q in (-1, 1):       # inside the posts, not through them
        bulbs((q * (DX - .3), HY1 + .3, TOP - .04), (q * (DX - .3), DY1 - .3, TOP - .04), .28, 10)
    bulbs((-DX + .3, DY1 - .3, TOP - .04), (DX - .3, DY1 - .3, TOP - .04), .3, 12)
    # shells on a string, hanging by the bar
    for k in range(7):
        d.ball((HX + .35, HY1 + .5, FLOOR + 2.1 - k * .11), .028, random.choice(("Shell", "ShellPink")), (1, .6, 1.2), 1)
    d.box((HX + .35, HY1 + .5, FLOOR + 1.8), (.006, .006, .75), "Cable")
    export("CoveBar", s, d)


def stool(s, d):
    s.cyl((0, 0, .74), .17, .05, "Pine", n=10)
    for a in (45, 135, 225, 315):
        r = math.radians(a)
        s.box((math.cos(r) * .12, math.sin(r) * .12, .36), (.04, .04, .74), "PineDark", (math.sin(r) * 5, -math.cos(r) * 5, 0))
    for a in (0, 90, 180, 270):          # a footrest from leg to leg
        r = math.radians(a)
        d.box((math.cos(r) * .092, math.sin(r) * .092, .28), (.026, .17, .026), "PineDark", (0, 0, a))


def three_islands():
    """two_islands() with the cove as well, and smooth water as far as the boat may go now (FarOut in MotorBoat)."""
    main = smooth(PS(COAST))
    small = [CENTRE + turned(p) for p in ccw(islet_shore())]
    cove = [COVE_CENTRE + cove_turned(p) for p in cove_shore()]
    shores = [main, small, cove]

    def loop(shore):
        out = []
        for a, b in zip(shore, shore[1:] + shore[:1]):
            out += [a, a.lerp(b, .5)]
        return out
    loops = [loop(x) for x in shores]
    if sum(a.x * b.y - b.x * a.y for a, b in zip(main, main[1:] + main[:1])) < 0:
        raise SystemExit("SHORE runs the other way round")
    segs = [(a, b - a, (b - a).length_squared) for x in shores for a, b in zip(x, x[1:] + x[:1])]

    def away(p, only=None):
        best = 1e18
        for a, ab, l2 in (segs if only is None else [(a, b - a, (b - a).length_squared) for a, b in zip(only, only[1:] + only[:1])]):
            t = max(0, min(1, (p - a).dot(ab) / l2))
            best = min(best, (p - a - ab * t).length_squared)
        return math.sqrt(best)

    def on_land(p):
        return any(inside(p, x) for x in shores)

    points, edges, rr = [], [], random.Random(12)
    for k, lp in enumerate(loops):
        n, first = len(lp), len(points)
        points += lp
        edges += [(first + i, first + (i + 1) % n) for i in range(n)]
        others = [x for i, x in enumerate(shores) if i != k]
        for r in (.35, .7, 1.05, 1.45, 1.95, 2.6, 3.4, 4.4, 5.6, 7):
            for p in offset(lp, -r):
                if r > 2:
                    p = p + Vector((rr.uniform(-.1, .1), rr.uniform(-.1, .1))) * r * .3
                if all(away(p, o) > 7.5 for o in others):
                    points.append(p)

    def scatter(step, near, far, box):
        x = box[0]
        while x < box[2]:
            y = box[1]
            while y < box[3]:
                p = Vector((x + rr.uniform(-.3, .3) * step, y + rr.uniform(-.3, .3) * step))
                if near < away(p) <= far and not on_land(p):
                    points.append(p)
                y += step
            x += step
    xs, ys = [p.x for x in shores for p in x], [p.y for x in shores for p in x]
    scatter(2.1, 8, 48, (min(xs) - 50, min(ys) - 50, max(xs) + 50, max(ys) + 50))
    scatter(3.0, 48, 112, (min(xs) - 114, min(ys) - 114, max(xs) + 114, max(ys) + 114))
    far = (-330, -340, 330, 340)
    scatter(9, 115, 160, far)
    scatter(24, 165, 600, far)
    for t in range(17):
        for p in ((far[0] + (far[2] - far[0]) * t / 16, far[1]), (far[0] + (far[2] - far[0]) * t / 16, far[3]), (far[0], far[1] + (far[3] - far[1]) * t / 16), (far[2], far[1] + (far[3] - far[1]) * t / 16)):
            points.append(Vector(p))
    v, _, f, *_ = delaunay_2d_cdt(points, edges, [], 0, 1e-4)
    keep = []
    for t in f:
        m = sum((v[i] for i in t), Vector((0, 0))) / 3
        if not any(inside(m, lp) for lp in loops):
            keep.append(tuple(t))
    d = Shape()
    d.uv = []
    for p in v:
        r = away(p)
        d.uv.append((r, -.03 - min(r, 4.5) * .1489 - max(0, r - 4.5)))
    d.add([(p.x, p.y, -.15) for p in v], keep, "Sea")
    print("SEA", len(v), "points", len(keep), "triangles")
    export("Sea", None, d)


WORN.update({n: () for n in ("CoveBar", "BarStool")})
for n in "Pine PineDark Board BoardDark Beam".split():
    surfaces.KIND[n] = "wood"
for n in "Reed ReedDark Straw".split():
    surfaces.KIND.setdefault(n, "cloth")
random.seed(17)
cove_land()
random.seed(17)
cove_bar()
random.seed(17)
a, b = Shape(), Shape()
stool(a, b)
export("BarStool", a, b)
if "--no-sea" not in sys.argv:
    three_islands()
print("DONE")
