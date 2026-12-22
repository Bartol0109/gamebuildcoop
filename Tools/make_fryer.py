"""The fry station: fryer with two open vats and a rail above them, the table beside it, a basket, the bag, the carton, one fry.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_fryer.py -- <fbx_dir> <icon_dir> [preview_dir]
The cook stands at -Y. OIL, VAT_X and the rest are repeated in GameplayBuilder.BuildFryer.
"""
import os

_me = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_kitchen.py")
with open(_me, encoding="utf-8") as fh:
    exec(compile(fh.read().split('\nfor name, make in PARTS.items():\n    random.seed(3)\n    export("Part"')[0].replace("__file__", repr(_me)), _me, "exec"))

COLORS.update(Fry="FFD257", FryDark="F0B63A", BagRed="D8392F", BagCream="FFF1CF", BagDark="A82A24", VatDark="4A515A", Wire="D5DBE0", Grip="2E2E36")
VAT_X, VAT_W, VAT_D, VAT_Y = .215, .34, .44, -.03
FRY = (.0165, .11)


def origin(o, at):
    bpy.context.scene.cursor.location = at
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return o


def rod(a, b, r, color, n=6):
    a, b = Vector(a), Vector(b)
    o = cyl(tuple((a + b) / 2), r, (b - a).length, color, n=n)
    o.rotation_euler = (b - a).to_track_quat("Z", "Y").to_euler()
    return o


def fryer_body(cx):
    """Cabinet with two open vats, controls in front, the rail the baskets hang on at the back."""
    w = .96
    p = [box((cx, 0, .06), (w - .08, .66, .12), "MetalDark"), box((cx, 0, .41), (w, .74, .62), "Steel", bevel=.01)]
    # the top, with two holes
    y0, y1 = VAT_Y - VAT_D / 2, VAT_Y + VAT_D / 2
    top, h = .83, .22
    p += [box((cx, (y0 - .37) / 2, top), (w, y0 + .37, h), "Steel"), box((cx, (y1 + .37) / 2, top), (w, .37 - y1, h), "Steel")]
    side = w / 2 - VAT_X - VAT_W / 2
    p += [box((cx + s * (w / 2 - side / 2), VAT_Y, top), (side, VAT_D, h), "Steel") for s in (-1, 1)]
    p += [box((cx, VAT_Y, top), (2 * VAT_X - VAT_W, VAT_D, h), "Steel")]
    for s in (-1, 1):
        x = cx + s * VAT_X
        p += [box((x, VAT_Y, .725), (VAT_W, VAT_D, .01), "VatDark")]
        for dx, dy, sx, sy in ((VAT_W / 2 - .003, 0, .006, VAT_D), (-VAT_W / 2 + .003, 0, .006, VAT_D), (0, VAT_D / 2 - .003, VAT_W, .006), (0, -VAT_D / 2 + .003, VAT_W, .006)):
            p.append(box((x + dx, VAT_Y + dy, .825), (sx, sy, .2), "VatDark"))
        # a raised lip keeps the oil in
        for dx, dy, sx, sy in ((VAT_W / 2 + .01, 0, .02, VAT_D + .04), (-VAT_W / 2 - .01, 0, .02, VAT_D + .04), (0, VAT_D / 2 + .01, VAT_W, .02), (0, -VAT_D / 2 - .01, VAT_W, .02)):
            p.append(box((x + dx, VAT_Y + dy, .948), (sx, sy, .018), "SteelDark", bevel=.004))
        # door, dial and lamps
        p += [box((x, -.374, .36), (.4, .012, .44), "SteelDark", bevel=.004), box((x, -.392, .53), (.2, .022, .022), "Wire", bevel=.004)]
        p += [cyl((x - .07, -.38, .66), .036, .03, "Black", n=12, rot=(90, 0, 0)), box((x - .07, -.398, .672), (.008, .008, .03), "Cream"),
              cyl((x + .05, -.378, .66), .013, .02, "Ember", n=8, rot=(90, 0, 0)), cyl((x + .095, -.378, .66), .013, .02, "Leaf", n=8, rot=(90, 0, 0))]
    p += [box((cx, -.362, .66), (w, .02, .1), "Red", bevel=.004)]
    # splash wall, and the rail
    p += [box((cx, .355, 1.12), (w, .03, .4), "Steel", bevel=.006), box((cx, .355, 1.325), (w + .02, .045, .025), "Red", bevel=.005)]
    p += [rod((cx - .44, .262, RAIL), (cx + .44, .262, RAIL), .0095, "Wire", 8)]
    p += [rod((cx + x, .262, RAIL), (cx + x, .345, RAIL + .03), .011, "SteelDark") for x in (-.43, 0, .43)]
    return p


RAIL = 1.165


def table_body(cx):
    w = .98
    p = [box((cx, 0, .92), (w, .75, .05), "Steel", bevel=.006), box((cx, 0, .28), (w - .1, .62, .03), "SteelDark")]
    p += [box((cx + x, y, .45), (.045, .045, .9), "SteelDark") for x in (-.44, .44) for y in (-.33, .33)]
    p += [box((cx, .365, 1.0), (w, .02, .12), "Steel", bevel=.004)]
    # a board for the bag, a low tray for the cartons, boxes underneath
    p += [box((cx + .25, .05, .951), (.38, .4, .014), "Board", bevel=.004), box((cx + .25, .05, .9585), (.34, .36, .002), "BoardDark")]
    p += rounded_tray(cx - .22, .13, .945, .34, .3, .035)
    for x, c, d in ((-.26, "BagCream", "Red"), (.1, "Board", "BoardDark")):
        p += [box((cx + x, .02, .425), (.3, .4, .25), c, bevel=.006), box((cx + x, -.183, .43), (.16, .006, .1), d)]
    return p


def station():
    """One piece of furniture, 1.96 m wide, its middle between fryer and table."""
    return fryer_body(-.5) + table_body(.48)


def fry(x=0, y=0, z=0, rot=(0, 0, 0), color="Fry", length=None):
    return box((x, y, z), (FRY[0], FRY[0], length or FRY[1]), color, rot)


def basket():
    """Wire all round. Origin in the middle of its floor; the handle reaches over the front edge, the hook looks back."""
    w, d, h, r = .28, .37, .16, .0042
    p = []
    x, y = w / 2, d / 2
    for z, rr in ((0, r), (h * .5, r * .8), (h, .0065)):
        p += [rod((-x, -y, z), (x, -y, z), rr, "Wire"), rod((-x, y, z), (x, y, z), rr, "Wire"), rod((-x, -y, z), (-x, y, z), rr, "Wire"), rod((x, -y, z), (x, y, z), rr, "Wire")]
    for i in range(8):
        u = -x + w * i / 7
        p += [rod((u, -y, 0), (u, -y, h), r * .75, "Wire", 4), rod((u, y, 0), (u, y, h), r * .75, "Wire", 4), rod((u, -y, 0), (u, y, 0), r * .75, "Wire", 4)]
    for i in range(1, 10):
        v = -y + d * i / 10
        p += [rod((-x, v, 0), (-x, v, h), r * .75, "Wire", 4), rod((x, v, 0), (x, v, h), r * .75, "Wire", 4)]
        if i % 2:
            p.append(rod((-x, v, 0), (x, v, 0), r * .75, "Wire", 4))
    # handle: two rods that meet in a grip
    for s in (-1, 1):
        p.append(rod((s * .05, -y, h), (s * .014, -y - .12, h + .045), .006, "Steel"))
    p += [rod((0, -y - .11, h + .042), (0, -y - .27, h + .075), .0185, "Grip", 8), rod((0, -y - .262, h + .073), (0, -y - .285, h + .078), .021, "Red", 8)]
    # hook
    p += [box((0, y + .018, h + .004), (.09, .036, .008), "Steel"), box((0, y + .036, h - .012), (.09, .008, .04), "Steel")]
    return p


BAG_W, BAG_D, BAG_H = .25, .17, .31


def bag():
    """A paper sack, open at the top. Origin in the middle of its bottom."""
    def ring(z, w, d, wob, seed):
        random.seed(seed)
        pts = [(-1, -1), (-.35, -1.06), (.35, -1.06), (1, -1), (1.04, 0), (1, 1), (.35, 1.06), (-.35, 1.06), (-1, 1), (-1.04, 0)]
        return [(px * w / 2 + random.uniform(-wob, wob), py * d / 2 + random.uniform(-wob, wob), z + random.uniform(-wob, wob) * (1 if z > .02 else 0)) for px, py in pts]
    w, d = BAG_W, BAG_D
    rings = [ring(0, w * .94, d * .94, 0, 1), ring(.02, w * 1.02, d * 1.04, .002, 2), ring(.09, w * 1.06, d * 1.12, .005, 3), ring(.2, w * 1.02, d * 1.05, .005, 4), ring(.275, w * .97, d * .9, .004, 5), ring(BAG_H, w * 1.02, d, .006, 6),
             ring(BAG_H - .006, w * .95, d * .9, .003, 6), ring(.21, w * .9, d * .84, 0, 8)]
    n, v, f, c = 10, sum(rings, []), [], []
    bands = ["BagRed", "BagRed", "BagCream", "BagRed", "BagRed", "BagDark", "BagDark"]
    for i in range(len(rings) - 1):
        for j in range(n):
            k = (j + 1) % n
            f.append((i * n + j, i * n + k, (i + 1) * n + k, (i + 1) * n + j))
            c.append(bands[i])
    f += [tuple(reversed(range(n))), tuple(range(len(v) - n, len(v)))]
    p = [mesh("bag", v, f, c + ["BagRed", "BagDark"])]
    # a picture of what is inside, on both faces, and fries looking out
    for s in (-1, 1):
        for i, (x, z, a) in enumerate(((-.045, .145, -14), (-.015, .152, -4), (.016, .153, 5), (.046, .144, 15))):
            p.append(box((x, s * .1, z), (.017, .006, .062), "FryDark" if i % 2 else "Fry", (0, a, 0)))
    random.seed(21)
    for i in range(16):
        p.append(fry(random.uniform(-.085, .085), random.uniform(-.045, .045), .235 + random.uniform(0, .04), (random.uniform(-38, 38), random.uniform(-38, 38), random.uniform(0, 90)), "FryDark" if i % 3 == 0 else "Fry"))
    return p


def carton():
    """Flat red box, the back higher than the front. Origin at the bottom."""
    def outline(w, d, front, back, z0):
        return [(-w[0], -d[0], z0), (w[0], -d[0], z0), (w[0], d[0], z0), (-w[0], d[0], z0), (-w[1], -d[1], front), (0, -d[1] * 1.25, front - .022), (w[1], -d[1], front), (w[1], d[1], back), (0, d[1] * 1.15, back + .018), (-w[1], d[1], back)]
    outer, inner = outline((.04, .062), (.026, .037), .105, .135, 0), outline((.037, .059), (.023, .034), .104, .134, .004)
    v, f, c = outer + inner, [], []
    for base, col, flip in ((0, "Red", False), (10, "BagDark", True)):
        faces = [(3, 2, 1, 0), (0, 1, 5), (1, 6, 5), (0, 5, 4), (1, 2, 7, 6), (2, 3, 8), (3, 9, 8), (2, 8, 7), (3, 0, 4, 9)]
        for q in faces:
            q = tuple(base + i for i in q)
            f.append(tuple(reversed(q)) if flip else q)
            c.append(col)
    rim = (4, 5, 6, 7, 8, 9)
    for i in range(6):
        a, b = rim[i], rim[(i + 1) % 6]
        f.append((a, b, 10 + b, 10 + a))
        c.append("BagCream")
    p = [mesh("carton", v, f, c)]
    # a cream sun on the front
    p += [cyl((0, -.0355, .041), .0165, .004, "BagCream", n=10, rot=(103.5, 0, 0))]
    return p


def portion():
    random.seed(9)
    p = []
    for i in range(18):
        row, x = i % 3, ((i // 3) - 2.5) / 2.5
        p.append(fry(x * .042 + random.uniform(-.004, .004), (row - 1) * .0165, .101 + (.017 if row == 2 else 0) + random.uniform(-.014, .018), (random.uniform(-3, 3), x * 15 + random.uniform(-4, 4), random.uniform(-25, 25)), "Fry"))
    return p


export("FryStation", [join("FryStation", station())])
export("FryBasket", [join("FryBasket", basket())])
export("FryBag", [join("FryBag", bag())])
c, s = join("Carton", carton()), join("Sticks", portion())
export("FriesBox", [origin(c, (0, 0, 0)), origin(s, (0, 0, .02))])
one = join("Fry", [fry(rot=(90, 0, 0))])
export("Fry", [one])

icon("fries", carton() + portion())
icon("part_fries", [fry(x * .03, 0, .06 + abs(x) * -.006, (0, x * 14, 0), "FryDark" if x else "Fry") for x in (-1, 0, 1)] + [fry(.015, -.02, .05, (0, -8, 10)), fry(-.015, -.02, .052, (0, 6, -12), "FryDark")])
extra = sys.argv[sys.argv.index("--") + 3:]
if extra:
    ICONS = os.path.abspath(extra[0])
    os.makedirs(ICONS, exist_ok=True)
    scene.render.resolution_x = scene.render.resolution_y = 640
    icon("p_station", station() + place(basket(), -.715, VAT_Y, .80) + place(basket(), -.285, .062, 1.0) + place(bag(), .73, .05, .96) + place(carton() + portion(), .26, .1, .955))
    icon("p_basket", basket())
    icon("p_bag", bag())
    icon("p_fries", carton() + portion())
print("DONE")
