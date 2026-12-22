"""The shop in the village (a hollow building one can walk into), what stands in it, the delivery van and the empty racks of the store room.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_market.py -- <fbx_dir>
Made with the pieces of make_map.py. Fronts look to +Y, which is the direction an object faces in Unity.
"""
import os

_here = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_map.py")
with open(_here, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nland()\nbuilding()")[0].replace("__file__", repr(_here)), _here, "exec"))

COLORS.update(VanBody="F7F3E8", VanStripe="2BB3A3", Crate="C98B52", CrateDark="9A6233", ShopFloor="E4D8BE", ShopFloor2="D3C3A2", Ceiling="F4ECDC", Cool="DDEEF2", CoolDark="9FB9C2", Tag="FFE27A", Light="FFF6D8",
              Chips="FF8C3B", Soda="3E7BD6", Cereal="F2C14E", Sun="FFB238", Soap="9AD3F0", Towel="FF7FA8")
random.seed(23)
W, D, T = 8.6, 8.0, .24          # outside, and how thick the walls are
H = 5.3                          # up to the roof
FLOOR, CEIL = .06, 2.95
DOORW, DOORH = 1.8, 2.3
WIN = (1.35, 3.65, .62, 2.3)     # shop windows on both sides of the door: from, to, sill, top


COLORS.update(
    FB_Terra="C8603C", FB_TerraLight="DB7A4E", FB_TerraDark="9E4A2E", FB_Soil="4A3226",
    FB_Stem="4E8A3C", FB_Forest="2F6B3A", FB_Olive="6E9A3E", FB_Leaf="5FAE52", FB_Sage="A3C47E",
    FB_Coral="F0503F", FB_Magenta="D94A8C", FB_Blush="F7A1B8", FB_Lavender="9A7FD1",
    FB_LavDark="6F55B0", FB_Petal="FFF8EC", FB_Peach="FFA65C", FB_Gold="FFC62E",
)


def shop_flower_box(d, cx, cy, cz, seed=11):
    """Lush Mediterranean low-poly flower box (1.9 x 0.28 x 0.30 m body, bottom-centre at (cx,cy,cz), front +Y)."""
    rng = random.Random(seed)
    O = Vector((cx, cy, cz))
    GR = ("FB_Forest", "FB_Olive", "FB_Leaf", "FB_Leaf", "FB_Sage")

    def add(vs, fs, col, T=Matrix()):
        d.add([O + (T @ Vector(p)) for p in vs], fs, col)

    def tbox(c, sz, col, taper=(1, 1)):
        x, y, z = sz[0] / 2, sz[1] / 2, sz[2] / 2
        tx, ty = taper
        vs = [(-x, -y, -z), (x, -y, -z), (x, y, -z), (-x, y, -z),
              (-x * tx, -y * ty, z), (x * tx, -y * ty, z), (x * tx, y * ty, z), (-x * tx, y * ty, z)]
        add([(a + c[0], b + c[1], k + c[2]) for a, b, k in vs],
            [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], col)

    def stem(a, b, r, col):
        a, b = Vector(a), Vector(b)
        z = (b - a).normalized()
        x = z.orthogonal().normalized()
        y = z.cross(x)
        vs = []
        for p in (a, b):
            for k in range(3):
                t = k * 2 * math.pi / 3
                vs.append(tuple(p + (x * math.cos(t) + y * math.sin(t)) * r))
        add(vs, [(0, 1, 4, 3), (1, 2, 5, 4), (2, 0, 3, 5), (0, 2, 1), (3, 4, 5)], col)

    def path(pts, r, col):
        for a, b in zip(pts, pts[1:]):
            stem(a, b, r, col)

    def frame(pos, direction):
        z = Vector(direction).normalized()
        x = z.orthogonal().normalized()
        y = z.cross(x)
        return Matrix(((x[0], y[0], z[0], pos[0]), (x[1], y[1], z[1], pos[1]), (x[2], y[2], z[2], pos[2]), (0, 0, 0, 1)))

    def leaf(base, yaw, pitch, L, W, col, cup=.35):
        # Closed 3D cupped leaf so recalc_face_normals always points outward & visible from both sides
        T = Matrix.Translation(base) @ Matrix.Rotation(yaw, 4, "Z") @ Matrix.Rotation(-pitch, 4, "Y")
        vs = [(0, 0, 0), (L * .4, -W / 2, W * cup), (L * .75, -W * .3, W * cup * .6),
              (L, 0, -L * .15), (L * .75, W * .3, W * cup * .6), (L * .4, W / 2, W * cup),
              (L * .5, 0, .003), (L * .5, 0, -.005)]
        top = [(0, 1, 6), (1, 2, 6), (2, 3, 6), (3, 4, 6), (4, 5, 6), (5, 0, 6)]
        bot = [(1, 0, 7), (2, 1, 7), (3, 2, 7), (4, 3, 7), (5, 4, 7), (0, 5, 7)]
        add(vs, top + bot, col, T)

    def gem(c, direction, r, h, col, n=5):
        T = frame(c, direction)
        vs = [(math.cos(i * 2 * math.pi / n) * r, math.sin(i * 2 * math.pi / n) * r, h * .35) for i in range(n)] + [(0, 0, -h * .5), (0, 0, h * .1)]
        fs = [(i, (i + 1) % n, n + 1) for i in range(n)] + [((i + 1) % n, i, n) for i in range(n)]
        add(vs, fs, col, T)

    def ball(c, r, col, sq=1):
        vs = [(0, 0, r * sq), (0, 0, -r * sq)] + [(math.cos(i * math.pi / 3) * r, math.sin(i * math.pi / 3) * r, 0) for i in range(6)]
        add([(a + c[0], b + c[1], k + c[2]) for a, b, k in vs],
            [(0, 2 + i, 2 + (i + 1) % 6) for i in range(6)] + [(1, 2 + (i + 1) % 6, 2 + i) for i in range(6)], col)

    # Planter body, 3 cm lipped rim (non-overlapping corners), base band, front panels, brackets
    tbox((0, 0, .125), (1.82, .24, .25), "FB_Terra", taper=(1.9 / 1.82, .28 / .24))
    RZ, t = .272, .03
    tbox((0, .14 - t / 2 + .008, RZ), (1.96, t + .016, .045), "FB_TerraLight")
    tbox((0, -.14 + t / 2 - .008, RZ), (1.96, t + .016, .045), "FB_TerraLight")
    for sx in (-1, 1):
        tbox((sx * (.98 - t / 2), 0, RZ), (t, .22, .045), "FB_TerraLight")
    tbox((0, 0, .02), (1.8, .23, .04), "FB_TerraDark")
    for px in (-.6, 0, .6):
        tbox((px, .135, .13), (.5, .018, .15), "FB_TerraLight", taper=(1.04, 1))
    for bx in (-.7, .7):
        tbox((bx, -.085, -.05), (.06, .1, .1), "FB_TerraDark", taper=(1, 1.8))

    # Closed mounded soil bed (top surface + bottom cap so normals stay outward)
    nx, ny = 14, 4
    vs, fs = [], []
    for j in range(ny + 1):
        for i in range(nx + 1):
            x = -.92 + 1.84 * i / nx
            y = -.11 + .22 * j / ny
            e = (0 < i < nx and 0 < j < ny)
            vs.append((x, y, .262 + (.028 * math.sin(math.pi * j / ny) + rng.uniform(0, .015) if e else 0)))
    for j in range(ny):
        for i in range(nx):
            a = j * (nx + 1) + i
            fs.append((a, a + 1, a + nx + 2, a + nx + 1))
    # Close underside of soil bed
    b0 = len(vs)
    vs += [(-.92, -.11, .21), (.92, -.11, .21), (.92, .11, .21), (-.92, .11, .21)]
    fs.append((b0 + 3, b0 + 2, b0 + 1, b0))
    for i in range(nx):
        fs.append((i + 1, i, b0, b0 + 1))
        a = ny * (nx + 1) + i
        fs.append((a, a + 1, b0 + 2, b0 + 3))
    for j in range(ny):
        fs.append((j * (nx + 1), (j + 1) * (nx + 1), b0 + 3, b0))
        a = j * (nx + 1) + nx
        fs.append(((j + 1) * (nx + 1) + nx, a, b0 + 1, b0 + 2))
    add(vs, fs, "FB_Soil")

    SOIL = .28

    def rosette(x, y, n, L, h=SOIL, pmin=.15, pmax=.55):
        o = rng.uniform(0, 6)
        for k in range(n):
            leaf((x, y, h), o + k * 2 * math.pi / n + rng.uniform(-.25, .25), rng.uniform(pmin, pmax),
                 L * rng.uniform(.8, 1.15), L * .55, rng.choice(GR))

    for i in range(13):
        x = -.88 + i * 1.76 / 12
        rosette(x + rng.uniform(-.02, .02), -.05, 5, .14, pmin=.35, pmax=.8)
        rosette(x + .07 + rng.uniform(-.02, .02), .06, 4, .13)
    for i in range(6):
        x = -.8 + i * .32
        rosette(x, rng.uniform(-.03, .03), 5, .1, h=SOIL + .05, pmin=.2, pmax=.6)
        stem((x, 0, SOIL), (x, 0, SOIL + .055), .008, "FB_Stem")

    # Geranium / bougainvillea domes
    def dome(c, col):
        c = Vector(c)
        stem((c.x, c.y - .01, SOIL), c, .009, "FB_Stem")
        ball(c, .032, col, .8)
        dirs = [Vector((0, 0, 1))] + [Vector((math.cos(a), math.sin(a), .75)) for a in [i * 2 * math.pi / 6 + rng.uniform(-.2, .2) for i in range(6)]]
        for dr in dirs:
            dr = dr.normalized()
            gem(c + dr * .028, dr, .026, .028, col)
        rosette(c.x, c.y, 5, .09, h=c.z - .03, pmin=.1, pmax=.35)

    for x, y, z, col in ((-.78, -.01, .41, "FB_Coral"), (-.48, -.02, .43, "FB_Magenta"), (-.1, .04, .39, "FB_Blush"),
                         (.23, -.02, .42, "FB_Coral"), (.64, .02, .41, "FB_Magenta"), (.86, -.01, .41, "FB_Blush"),
                         (-.28, -.01, .40, "FB_Coral"), (.39, .01, .39, "FB_Blush")):
        dome((x, y, z), col)

    # Bushy lavender tufts
    def lav(x0, y0):
        for k in range(5):
            a = k * 2 * math.pi / 5 + rng.uniform(-.3, .3)
            lean = rng.uniform(.05, .12)
            h = rng.uniform(.26, .34)
            b = Vector((x0, y0, SOIL))
            mid = b + Vector((math.cos(a) * lean * .3, math.sin(a) * lean * .3 - .01, h * .5))
            tip = b + Vector((math.cos(a) * lean, math.sin(a) * lean * .6, h))
            path([b, mid, tip], .005, "FB_Stem")
            for q in range(4):
                p = mid.lerp(tip, .4 + q * .2) if q < 3 else tip
                r = .016 - q * .002
                gem(p, tip - mid, r, r * 2.6, "FB_Lavender" if q % 2 else "FB_LavDark", n=4)
        rosette(x0, y0, 6, .1, pmin=.3, pmax=.7)

    for x in (-.66, .08, .74):
        lav(x, -.07)

    # Cupped daisies & marigolds (closed 3D petals)
    def daisy(c, col, n):
        c = Vector(c)
        dr = Vector((rng.uniform(-.25, .25), .8, 1)).normalized()
        path([Vector((c.x, c.y - .03, SOIL)), Vector((c.x, c.y - .02, (SOIL + c.z) / 2)), c], .005, "FB_Stem")
        T = frame(c, dr)
        for i in range(n):
            a = i * 2 * math.pi / n
            ca, sa = math.cos(a), math.sin(a)
            r = .055
            pts = [(ca * .012, sa * .012, 0),
                   (math.cos(a - .22) * r * .55, math.sin(a - .22) * r * .55, .012),
                   (ca * r, sa * r, .02),
                   (math.cos(a + .22) * r * .55, math.sin(a + .22) * r * .55, .012),
                   (ca * r * .5, sa * r * .5, .008),
                   (ca * r * .5, sa * r * .5, -.003)]
            add(pts, [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4),
                      (1, 0, 5), (2, 1, 5), (3, 2, 5), (0, 3, 5)], col, T)
        add([(math.cos(i * 2 * math.pi / 6) * .02, math.sin(i * 2 * math.pi / 6) * .02, .005) for i in range(6)] + [(0, 0, .022), (0, 0, -.012)],
            [(i, (i + 1) % 6, 6) for i in range(6)] + [((i + 1) % 6, i, 7) for i in range(6)], "FB_Gold", T)

    for x, col in ((-.66, "FB_Petal"), (-.36, "FB_Peach"), (.06, "FB_Petal"), (.52, "FB_Peach"),
                   (.76, "FB_Petal"), (-.88, "FB_Peach"), (.19, "FB_Petal")):
        daisy((x + rng.uniform(-.02, .02), .08, SOIL + rng.uniform(.08, .12)), col, 9 if col == "FB_Petal" else 10)

    # Cascading ivy over the front rim
    for x0, Ln, sw in ((-.86, 5, .05), (-.52, 4, -.04), (-.2, 6, .06), (.14, 4, -.05), (.5, 5, .04), (.8, 6, -.06)):
        pts = [Vector((x0, .08, SOIL)), Vector((x0 + sw * .2, .16, .305))]
        for k in range(Ln):
            pts.append(Vector((x0 + sw * (k + 1) * .35 + math.sin(k * 1.7) * .015, .172 + .004 * k, .27 - k * .055)))
        path(pts, .005, "FB_Stem")
        for k, p in enumerate(pts[1:]):
            for sgn in (-1, 1):
                if k == 0 and sgn < 0:
                    continue
                leaf(p, math.pi / 2 + sgn * rng.uniform(.5, 1.1), rng.uniform(-.6, .2), .05, .045,
                     rng.choice(("FB_Forest", "FB_Olive", "FB_Leaf")), cup=.2)
        if Ln >= 5:
            gem(pts[-1] + Vector((0, .008, 0)), Vector((0, 1, -.3)), .018, .02, rng.choice(("FB_Magenta", "FB_Blush")))


def market(s, d):
    hw, hd = W / 2, D / 2
    s.box((0, 0, FLOOR / 2 - .1), (W - .02, D - .02, FLOOR + .2), "ShopFloor")
    for i in range(-5, 6):           # boards of the floor
        d.box((i * .74, 0, FLOOR + .001), (.02, D - 2 * T, .004), "ShopFloor2")
    # back and sides
    s.box((0, -hd + T / 2, H / 2), (W, T, H), "PlasterIn")
    for x in (-1, 1):
        s.box((x * (hw - T / 2), 0, H / 2), (T, D - 2 * T, H), "PlasterIn")
    # the front, round the door and the two windows
    y = hd - T / 2
    x0, x1, sill, top = WIN
    for q in (-1, 1):
        s.box((q * (hw + x1) / 2, y, H / 2), (hw - x1, T, H), "PlasterIn")
        s.box((q * (DOORW / 2 + x0) / 2, y, DOORH / 2), (x0 - DOORW / 2, T, DOORH), "PlasterIn")
        s.box((q * (x0 + x1) / 2, y, sill / 2), (x1 - x0, T, sill), "PlasterIn")
        # frames and sills
        for x in (x0, x1):
            d.box((q * x, y, (sill + top) / 2), (.07, T + .08, top - sill), "Shutter")
        d.box((q * (x0 + x1) / 2, y, sill), (x1 - x0 + .16, T + .16, .07), "White")
        d.box((q * (x0 + x1) / 2, y, (sill + top) / 2), (.05, .06, top - sill), "Shutter")
        d.box((q * (DOORW / 2 + .02), y, DOORH / 2), (.08, T + .08, DOORH), "Shutter")
        # a flower box under each window
        shop_flower_box(d, q * (x0 + x1) / 2, hd + .16, .19, seed=11 if q < 0 else 17)
    s.box((0, y, (DOORH + H) / 2), (2 * x1, T, H - DOORH), "PlasterIn")
    d.box((0, y, DOORH + .01), (2 * x1, T + .06, .1), "Shutter")
    s.box((0, 0, CEIL + .05), (W - 2 * T, D - 2 * T, .1), "Ceiling")
    for i in range(5):               # beams
        d.box((0, -3 + i * 1.5, CEIL - .06), (W - 2 * T, .14, .12), "WoodDark")
    for x, yy in ((-2.2, .7), (2.2, .7), (-2.2, -2), (2.2, -2)):
        d.box((x, yy, CEIL - .16), (1.2, .22, .07), "White")
        d.box((x, yy, CEIL - .2), (1.1, .16, .02), "Light")
    # base, outside only
    for c, size in (((0, -hd - .035, .2), (W + .14, .07, .4)), ((-hw - .035, 0, .2), (.07, D, .4)), ((hw + .035, 0, .2), (.07, D, .4))):
        d.box(c, size, "Stone2")
    for q in (-1, 1):
        d.box((q * (hw + DOORW / 2 + .1) / 2, hd + .035, .2), (hw - DOORW / 2 - .1, .07, .4), "Stone2")
    # a low step with a mat
    s.box((0, hd + .55, .02), (2.6, 1.1, .05), "Paving")
    d.box((0, hd + .5, .05), (1.4, .7, .02), "Shutter")
    # awning: stripes that fall forward, with a scalloped edge
    n, w = 19, W - .5
    for i in range(n):
        x = -w / 2 + (i + .5) * w / n
        c = "Red" if i % 2 == 0 else "White"
        z0, z1, y0, y1 = 2.94, 2.52, hd, hd + 1.15
        a, b = x - w / n / 2, x + w / n / 2
        d.add([(a, y0, z0), (b, y0, z0), (b, y1, z1), (a, y1, z1), (a, y0, z0 + .04), (b, y0, z0 + .04), (b, y1, z1 + .04), (a, y1, z1 + .04)],
              [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], c)
        d.box((x, y1, z1 - .07), (w / n, .03, .17), c)
        d.cyl((x, y1, z1 - .155), w / n / 2, .03, c, n=7, rot=(90, 0, 0))
    for x in (-w / 2 + .15, w / 2 - .15):
        d.cyl((x, hd + .58, 2.5), .02, 1.22, "MetalDark", n=5, rot=(72, 0, 0))
    # the sign
    d.box((0, hd + .07, 3.36), (5.3, .12, .66), "Shutter")
    d.box((0, hd + .12, 3.36), (5.12, .06, .5), "White")
    d.T = Matrix.Translation((0, hd + .155, 3.35)) @ Matrix.Rotation(math.pi, 4, "Z")
    d.text("BEACH MARKET", .46, "Red", .04)
    d.T = Matrix()
    for q in (-1, 1):                # an orange and a tomato beside the words
        d.ball((q * 2.33, hd + .17, 3.36), .15, "Orange" if q < 0 else "Red", (1, .4, 1), 2)
        d.ball((q * 2.33, hd + .19, 3.5), .05, "Leaf", (1.5, .5, .6))
    # upstairs: somebody lives there
    for face in range(4):
        d.T = Matrix.Rotation(math.radians(90 * face), 4, "Z")
        half, width = (hd, W) if face % 2 == 0 else (hw, D)
        for x in (-width * .3, 0, width * .3):
            z = 4.4
            d.box((x, half, z), (.98, .12, 1.12), "White")
            d.box((x, half, z), (.82, .15, .96), "Glass")
            d.box((x, half, z), (.06, .18, .96), "White")
            d.box((x, half + .06, z - .6), (1.12, .2, .08), "White")
            for q in (-.73, .73):
                d.box((x + q, half + .02, z), (.44, .12, 1.12), "Shutter")
                for r in range(4):
                    d.box((x + q, half + .085, z - .36 + r * .24), (.34, .02, .05), "LeafDark")
    d.T = Matrix()
    # the roof of the other houses
    ax, ay = hw + .4, hd + .4
    m, sq = min(ax, ay), ((-1, -1), (1, -1), (1, 1), (-1, 1))
    for k in range(7):
        i0, i1 = m * k / 7, m * (k + 1) / 7
        z0, z1 = H + 1.9 * k / 7, H + 1.9 * (k + 1) / 7
        lx, ly, tx, ty = ax - i0, ay - i0, max(.02, ax - .05 - i1), max(.02, ay - .05 - i1)
        d.add([(a * lx, b * ly, z0 - .08) for a, b in sq] + [(a * lx, b * ly, z0) for a, b in sq] + [(a * tx, b * ty, z1) for a, b in sq],
              [(3, 2, 1, 0), (8, 9, 10, 11)] + [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)] + [(4 + i, 4 + (i + 1) % 4, 8 + (i + 1) % 4, 8 + i) for i in range(4)], "Tile1" if k % 2 else "Tile2")
    d.box((2, -1, H + 1.2), (.55, .55, 1.7), "PlasterIn")
    d.box((2, -1, H + 2.08), (.72, .72, .1), "Tile2")


def market_door(s, d):
    """One sliding half, its middle at the origin; the glass is added in Unity."""
    w, h = .92, 2.2
    for x in (-w / 2 + .04, w / 2 - .04):
        s.box((x, 0, h / 2), (.08, .05, h), "Shutter")
    for z in (.06, h - .05):
        s.box((0, 0, z), (w, .05, .12 if z < 1 else .1), "Shutter")
    d.box((0, 0, 1.05), (w - .1, .03, .05), "Shutter")


# ---------------------------------------------------------------- inside: everything is one bay wide and shows the goods to +Y
BAY = 1.1


def shop_shelf(s, d):
    """Three boards at .42, .86 and 1.3 for what is sold, the price rail in front of each."""
    s.box((0, -.2, 1.0), (BAY, .04, 2.0), "Crate")
    for x in (-BAY / 2 + .02, BAY / 2 - .02):
        s.box((x, 0, 1.0), (.04, .44, 2.0), "CrateDark")
    for z in (.1, .42, .86, 1.3, 1.74):
        s.box((0, 0, z - .02), (BAY - .08, .42, .04), "Crate")
        d.box((0, .215, z - .03), (BAY - .08, .015, .07), "White")
    s.box((0, 0, 1.99), (BAY, .46, .05), "CrateDark")
    d.box((0, 0, .04), (BAY - .08, .38, .08), "CrateDark")


def shop_cooler(s, d):
    """Boards at the same heights, white and lit, open at the front."""
    s.box((0, -.25, 1.05), (BAY, .06, 2.1), "Cool")
    for x in (-BAY / 2 + .03, BAY / 2 - .03):
        s.box((x, .02, 1.05), (.06, .56, 2.1), "White")
    s.box((0, .02, .15), (BAY, .56, .3), "White")
    d.box((0, .305, .15), (BAY - .2, .012, .16), "CoolDark")
    for i in range(7):
        d.box((0, .313, .09 + i * .02), (BAY - .24, .006, .008), "MetalDark")
    for z in (.42, .86, 1.3, 1.74):
        s.box((0, .0, z - .015), (BAY - .12, .44, .03), "CoolDark")
        d.box((0, .225, z - .02), (BAY - .12, .015, .07), "White")
    s.box((0, .03, 2.06), (BAY, .62, .2), "Teal")
    d.box((0, .2, 1.945), (BAY - .16, .12, .03), "Light")


def shop_stand(s, d):
    """For fruit and vegetables: a crate that leans towards the customer, its bottom from .62 at the front to .9 at the back."""
    s.box((0, 0, .3), (BAY - .1, .7, .6), "Crate")
    for z in (.14, .3, .46):
        d.box((0, .355, z), (BAY - .1, .02, .12), "CrateDark")
    tilt = 22
    s.box((0, 0, .76), (BAY - .06, .86, .05), "CrateDark", (-tilt, 0, 0))
    for x in (-BAY / 2 + .04, BAY / 2 - .04):
        s.box((x, 0, .84), (.04, .88, .18), "Crate", (-tilt, 0, 0))
    s.box((0, .4, .69), (BAY - .04, .04, .18), "Crate", (-tilt, 0, 0))
    s.box((0, -.42, 1.01), (BAY - .04, .04, .2), "Crate", (-tilt, 0, 0))


def shop_snacks(s, d):
    """Things from the holiday shelf. Just to look at."""
    shop_shelf(s, d)
    rnd_ = random.Random(9)
    for k, z in enumerate((.1, .42, .86, 1.3)):
        x = -.46
        while x < .4:
            c = rnd_.choice(("Chips", "Soda", "Cereal", "Sun", "Soap", "Towel", "Teal", "Red"))
            kind, w = (k + int(x * 7)) % 3, rnd_.uniform(.12, .2)
            h = rnd_.uniform(.18, .27)
            if kind == 0:
                d.box((x + w / 2, .03, z + h / 2), (w, .2, h), c)
                d.box((x + w / 2, .132, z + h * .55), (w * .75, .006, h * .4), "White")
            elif kind == 1:
                d.cyl((x + w / 2, .05, z + h * .42), w * .42, h * .84, c, n=8)
                d.cyl((x + w / 2, .05, z + h * .9), w * .22, h * .14, "White", n=6)
                d.cyl((x + w / 2, .05, z + h * .42), w * .43, h * .3, "White", n=8)
            else:
                d.cyl((x + w / 2, .04, z + h * .45), w * .5, h * .9, c, w * .44, 4, (0, 0, 45))
                d.box((x + w / 2, .04, z + h * .93), (w * .9, .03, .02), "White")
            x += w + .025


def shop_counter(s, d):
    """2.2 long, its top at .95. The customer stands at +Y."""
    s.box((0, 0, .45), (2.2, .66, .9), "Crate")
    s.box((0, 0, .925), (2.3, .76, .05), "CrateDark")
    for i in range(11):
        d.box((-1 + i * .2, .335, .45), (.17, .02, .8), "Crate" if i % 2 else "CrateDark")
    d.box((0, .35, .82), (2.22, .02, .08), "Teal")
    d.box((0, .35, .06), (2.22, .02, .12), "MetalDark")
    # a little rack with sweets beside the till
    for i in range(3):
        d.box((-.95, .1 - i * .08, .99 + i * .07), (.3, .1, .06), "White")
        for j in range(4):
            d.box((-1.06 + j * .075, .1 - i * .08, 1.035 + i * .07), (.055, .07, .05), ("Red", "Yellow", "Teal", "Pink", "Orange")[(i * 2 + j) % 5])


def store_rack(s, d):
    """The rack of the store room, empty. Boards at .22, .77, 1.32 and 1.87."""
    for x in (-.78, .78):
        for y in (-.2, .2):
            s.box((x, y, 1.0), (.04, .04, 2.0), "MetalDark")
    for z in (.2, .75, 1.3, 1.85):
        s.box((0, 0, z), (1.6, .46, .04), "Metal")
        d.box((0, .235, z), (1.52, .012, .07), "White")


def pallet(s, d):
    for x in (-.5, 0, .5):
        s.box((x, 0, .04), (.1, .95, .08), "CrateDark")
    for i in range(6):
        s.box((0, -.4 + i * .16, .095), (1.15, .12, .03), "Crate", (0, 0, (-1) ** i * .4))


def delivery_sign(s, d):
    s.box((0, 0, .55), (.07, .07, 1.1), "WoodDark")
    s.box((0, .04, 1.0), (.95, .05, .36), "Wood")
    d.T = Matrix.Translation((0, .072, 1.0)) @ Matrix.Rotation(math.pi, 4, "Z")
    d.text("DELIVERIES", .155, "White", .02)
    d.T = Matrix()


# ---------------------------------------------------------------- the van: 1.9 wide, 4.5 long, the load door at the back (-Y)
def van(s, d):
    half = .9
    side = [(-2.2, .36), (2.15, .36), (2.22, .95), (1.5, 1.1), (.95, 1.86), (.75, 2.06), (-2.12, 2.1), (-2.2, 1.95)]
    s.add([(-half, y, z) for y, z in side] + [(half, y, z) for y, z in side], [tuple(reversed(range(8))), tuple(range(8, 16))] + [(i, (i + 1) % 8, 8 + (i + 1) % 8, 8 + i) for i in range(8)], "VanBody")
    for x in (-1, 1):
        d.box((x * (half + .005), -.62, .98), (.02, 3.1, .16), "VanStripe")
        d.box((x * (half + .005), .0, .5), (.02, 4.1, .07), "MetalDark")
        # side window
        d.add([(x * (half + .012), y, z) for y, z in ((.18, 1.2), (1.32, 1.2), (.92, 1.82), (.18, 1.82))] + [(x * (half - .02), y, z) for y, z in ((.18, 1.2), (1.32, 1.2), (.92, 1.82), (.18, 1.82))],
              [(0, 1, 2, 3), (7, 6, 5, 4)] + [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)], "Black")
        d.box((x * (half + .1), 1.28, 1.26), (.18, .06, .16), "MetalDark")
        d.box((x * (half + .012), .1, 1.0), (.02, .02, 1.1), "Grout")
        d.box((x * (half + .02), .32, 1.08), (.02, .14, .035), "MetalDark")
        d.T = Matrix.Translation((x * (half + .012), -.98, 1.5)) @ Matrix.Rotation(math.radians(90 * x), 4, "Z")
        d.text("BEACH MARKET", .235, "Red", .02)
        d.T = Matrix()
        for y in (-1.42, 1.38):      # wheel arches
            d.cyl((x * (half - .02), y, .38), .42, .06, "Black", n=12, rot=(0, 90, 0))
        d.box((x * .62, 2.2, .78), (.34, .08, .17), "White")
        d.box((x * .62, 2.235, .78), (.28, .03, .12), "Light")
        d.box((x * .8, -2.21, .85), (.14, .03, .3), "Red")
    # windscreen
    a, b = (1.47, 1.14), (.98, 1.82)
    d.add([(-.76, a[0] + .02, a[1]), (.76, a[0] + .02, a[1]), (.7, b[0] + .02, b[1]), (-.7, b[0] + .02, b[1]), (-.76, a[0] - .05, a[1]), (.76, a[0] - .05, a[1]), (.7, b[0] - .05, b[1]), (-.7, b[0] - .05, b[1])],
          [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], "Black")
    d.box((0, 2.2, .5), (1.75, .12, .2), "MetalDark")
    d.box((0, -2.22, .42), (1.75, .12, .16), "MetalDark")
    d.box((0, 2.265, .5), (.45, .02, .11), "White")
    d.box((0, 2.2, .78), (.7, .05, .12), "MetalDark")
    # the opening at the back, dark inside; the doors hang in front of it
    d.box((0, -2.205, 1.22), (1.56, .02, 1.36), "Black")
    # a giant orange on the roof
    d.ball((0, -.75, 2.38), .34, "Orange", (1, 1, .94), 2)
    d.ball((.08, -.75, 2.72), .12, "Leaf", (1.7, .7, .3))
    d.cyl((0, -.75, 2.09), .2, .06, "VanStripe", n=10)


def van_door(s, d):
    """The right one; its hinge is the origin, it reaches .78 to -X."""
    s.box((-.39, 0, 1.22), (.77, .05, 1.36), "VanBody")
    d.box((-.39, -.03, 1.55), (.5, .012, .42), "Black")
    d.box((-.39, -.03, .98), (.77, .012, .16), "VanStripe")
    d.box((-.7, -.045, 1.15), (.04, .03, .2), "MetalDark")


def van_wheel(s, d):
    s.cyl((0, 0, 0), .35, .22, "Black", n=12, rot=(0, 90, 0))
    for x in (-.115, .115):
        s.cyl((x, 0, 0), .2, .012, "Metal", n=10, rot=(0, 90, 0))
        for k in range(5):
            a = k * 2 * math.pi / 5
            s.cyl((x * 1.07, math.cos(a) * .12, math.sin(a) * .12), .028, .012, "MetalDark", n=6, rot=(0, 90, 0))


WORN.update(ShopShelf=(), ShopCooler=(), ShopStand=(), ShopSnacks=(), ShopCounter=(), StoreRack=(), Pallet=(), DeliverySign=())
for name, make in {
    "Market": market, "MarketDoor": market_door, "ShopShelf": shop_shelf, "ShopCooler": shop_cooler, "ShopStand": shop_stand, "ShopSnacks": shop_snacks, "ShopCounter": shop_counter,
    "StoreRack": store_rack, "Pallet": pallet, "DeliverySign": delivery_sign, "DeliveryVan": van, "VanDoor": van_door, "VanWheel": van_wheel,
}.items():
    random.seed(31)
    a, b = Shape(), Shape()
    make(a, b)
    export(name, a, b)
print("DONE")
