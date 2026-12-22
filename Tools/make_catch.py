"""The six fish one can catch, whole and on a plate, the fish grill of the kitchen, the fish fridge of the store room, the cool box of the boat, the buoy of a hot zone, and their icons.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_catch.py -- <fbx_dir> <icon_dir>
Made with the pieces of make_goods.py. A whole fish swims towards +X with its back up and its middle on the origin, at its real size.
"""
import os

_here = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_goods.py")
with open(_here, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nfor name, make in PACKS.items():")[0].replace("__file__", repr(_here)), _here, "exec"))
import bmesh  # noqa: E402

COLORS.update(SardineBack="4F7F9E", SardineSide="9DB9C6", Belly="E9F0F1", SnapperBack="D9503F", SnapperSide="F08A6C", SnapperBelly="FBD9C6", TunaBack="27406B", TunaSide="5E7FA6", TunaFin="F2C230",
              JewelBack="1FA7A0", JewelSide="38D0C0", JewelStripe="FF8A2B", MarlinBack="4B3B8F", MarlinSide="8C7FD0", MarlinBelly="DCD8F5", MarlinFin="2E2463", EmperorBack="E8A21C", EmperorSide="FFCB45",
              EmperorBelly="FFF0B8", EmperorFin="F0622D", Ice="E6F4F8", IceDark="BFDDE6", Char="3B2A20", Lemon="FFE04A", LemonRind="F2B91D", Coal="33302F", Ember="FF6A2A", Buoy="F0622D", Flag="E5484D", FishWhite="FFF8EC")


def body(L, rows, thick, colors, stripes=(), stripe=None):
    """rows: (place along it, half height, how high its middle is) as shares of the length."""
    n, v, f, c = 12, [], [], []
    for u, h, up in rows:
        for k in range(n):
            a = math.tau * k / n
            v.append((u * L, math.cos(a) * h * thick * L, (up + math.sin(a) * h) * L))
    for i in range(len(rows) - 1):
        for k in range(n):
            a = math.sin(math.tau * (k + .5) / n)
            f.append((i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k))
            c.append(stripe if i in stripes and a > -.6 else colors[0] if a > .35 else colors[2] if a < -.35 else colors[1])
    f += [tuple(range(n)), tuple(range((len(rows) - 1) * n, len(rows) * n))]
    c += [colors[1]] * 2
    o = mesh("body", v, f, c)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(o.data)
    bm.free()
    return o


def fin(L, points, color, t=.012, side=0, lean=0):
    """A flat piece seen from the side, as shares of the length; 'side' moves it out, 'lean' spreads it."""
    n, v = len(points), []
    for q in (-.5, .5):
        v += [(x * L, side * L + q * t * L + lean * (points[0][1] - z) * L, z * L) for x, z in points]
    o = mesh("fin", v, [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], [color] * (n + 2))
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(o.data)
    bm.free()
    return o


def eyes(L, x, z, y, r):
    return [p for q in (-1, 1) for p in (ball((x * L, q * y * L, z * L), r * L, "FishWhite", (1, .5, 1), 2), ball(((x + .006) * L, q * (y + r * .34) * L, z * L), r * .6 * L, "Black", (1, .5, 1), 2))]


SLIM = [(-.4, .022, 0), (-.28, .055, 0), (-.1, .1, 0), (.1, .115, 0), (.28, .095, 0), (.4, .055, -.004), (.46, .018, -.008)]
TALL = [(-.36, .035, 0), (-.26, .08, 0), (-.1, .15, .01), (.08, .175, .012), (.24, .145, .004), (.36, .09, -.008), (.44, .03, -.018)]
DISC = [(-.3, .045, 0), (-.22, .12, 0), (-.1, .215, 0), (.04, .25, 0), (.17, .22, 0), (.28, .14, 0), (.37, .06, -.005), (.42, .025, -.008)]


def both(L, points, color, side, lean):
    return [fin(L, points, color, side=side, lean=lean), fin(L, points, color, side=-side, lean=-lean)]


def common(L=.32):
    return [body(L, SLIM, .55, ("SardineBack", "SardineSide", "Belly")), fin(L, [(-.38, .015), (-.55, .13), (-.49, 0), (-.55, -.13), (-.38, -.015)], "SardineBack"),
            fin(L, [(-.06, .09), (.0, .17), (.1, .11)], "SardineBack"), fin(L, [(-.14, -.085), (-.14, -.13), (-.04, -.1)], "SardineSide")] + both(L, [(.2, -.02), (.06, -.08), (.12, -.01)], "SardineBack", .055, .5) + eyes(L, .35, .018, .035, .022)


def rare(L=.42):
    return [body(L, TALL, .48, ("SnapperBack", "SnapperSide", "SnapperBelly")), fin(L, [(-.33, .025), (-.53, .16), (-.45, 0), (-.53, -.15), (-.33, -.025)], "SnapperBack"),
            fin(L, [(-.22, .09), (-.2, .17), (-.08, .24), (.06, .26), (.17, .23), (.2, .16)], "SnapperBack"), fin(L, [(-.2, -.08), (-.18, -.17), (-.06, -.15)], "SnapperBack")] \
        + both(L, [(.18, -.02), (-.0, -.11), (.07, .01)], "SnapperBack", .075, .5) + eyes(L, .29, .03, .05, .026)


def big(L=.8):
    rows = [(-.4, .014, 0), (-.3, .045, 0), (-.14, .105, 0), (.05, .14, 0), (.23, .125, 0), (.37, .075, -.004), (.46, .02, -.01)]
    out = [body(L, rows, .7, ("TunaBack", "TunaSide", "Belly")), fin(L, [(-.38, .01), (-.52, .17), (-.46, .02), (-.46, -.02), (-.52, -.17), (-.38, -.01)], "TunaBack"),
           fin(L, [(.02, .13), (.0, .22), (.12, .13)], "TunaBack"), fin(L, [(-.08, .11), (-.14, .22), (-.02, .125)], "TunaFin"), fin(L, [(-.08, -.11), (-.14, -.22), (-.02, -.125)], "TunaFin")]
    out += [fin(L, [(x, q * .075), (x - .03, q * (.1 - (-.16 - x) * .15)), (x + .02, q * .085)], "TunaFin") for x in (-.17, -.22, -.27) for q in (-1, 1)]
    return out + both(L, [(.2, -.01), (-.03, -.06), (.1, .02)], "TunaBack", .09, .4) + eyes(L, .34, .015, .052, .018)


def jewel(L=.36):
    return [body(L, DISC, .34, ("JewelBack", "JewelSide", "JewelSide"), (1, 3, 5), "JewelStripe"), fin(L, [(-.28, .03), (-.5, .16), (-.46, 0), (-.5, -.16), (-.28, -.03)], "JewelStripe"),
            fin(L, [(-.2, .12), (-.34, .34), (-.02, .36), (.12, .22)], "JewelBack"), fin(L, [(-.2, -.12), (-.34, -.34), (-.02, -.36), (.12, -.22)], "JewelBack")] \
        + both(L, [(.16, -.03), (.0, -.12), (.06, .01)], "JewelStripe", .07, .6) + eyes(L, .28, .04, .04, .032)


def marlin(L=1.0):
    rows = [(-.4, .012, 0), (-.28, .035, 0), (-.1, .07, 0), (.08, .09, 0), (.2, .078, 0), (.28, .045, -.004), (.34, .014, 0), (.56, .003, .006)]
    return [body(L, rows, .62, ("MarlinBack", "MarlinSide", "MarlinBelly"), (2, 4), "MarlinBack"), fin(L, [(-.38, .008), (-.52, .17), (-.45, .0), (-.52, -.17), (-.38, -.008)], "MarlinFin"),
            fin(L, [(-.16, .05), (-.12, .1), (-.02, .15), (.07, .2), (.14, .24), (.18, .08)], "MarlinFin"), fin(L, [(-.16, -.05), (-.17, -.12), (-.08, -.07)], "MarlinFin")] \
        + both(L, [(.14, -.03), (-.04, -.1), (.06, -.01)], "MarlinFin", .045, .5) + eyes(L, .24, .012, .026, .013)


def emperor(L=.62):
    out = [body(L, TALL, .55, ("EmperorBack", "EmperorSide", "EmperorBelly"), (3,), "EmperorFin"), fin(L, [(-.32, .02), (-.56, .25), (-.72, .24), (-.55, .05), (-.75, -.05), (-.58, -.1), (-.66, -.24), (-.45, -.17), (-.32, -.02)], "EmperorFin"),
           fin(L, [(-.22, .09), (-.4, .26), (-.16, .26), (-.04, .34), (.06, .27), (.18, .27), (.2, .15)], "EmperorFin"), fin(L, [(-.2, -.08), (-.36, -.27), (-.04, -.15)], "EmperorFin")]
    # a little crown
    out += [fin(L, [(.2, .13), (.17, .24), (.215, .19), (.25, .25), (.275, .18), (.32, .21), (.3, .1)], "EmperorSide", .05)]
    return out + both(L, [(.18, -.03), (-.1, -.2), (.06, .0)], "EmperorFin", .085, .7) + eyes(L, .3, .03, .055, .028)


def tilt(parts, m):
    bpy.context.view_layer.update()
    for o in parts:
        o.matrix_world = m @ o.matrix_world
    return parts


def served(make, size):
    """Grilled, on its side, with lemon and greens; as it lies on a plate. Its bottom is at 0."""
    from mathutils import Matrix
    out = tilt(make(size), Matrix.Translation((0, .012, .022)) @ Matrix.Rotation(math.radians(90), 4, "X"))
    random.seed(4)
    for i in range(4):        # marks of the bars
        out.append(box((-.035 + i * .026, .012, .0415), (.006, .04, .004), "Char", (0, 0, 24)))
    for i in range(7):
        a = random.uniform(0, math.tau)
        out.append(ball((-.05 + i * .015 + random.uniform(-.006, .006), -.062 + random.uniform(-.01, .01), .008), .014, random.choice(("Lettuce", "LettuceDark")), (1.2, .8, .5), 1, (0, 0, math.degrees(a))))
    for x, y, yaw in ((.05, -.055, 20), (.072, -.035, -30)):
        out += [cyl((x, y, .01), .019, .006, "LemonRind", n=10, rot=(18, 0, yaw)), cyl((x, y, .012), .016, .006, "Lemon", n=10, rot=(18, 0, yaw))]
    return out


def grill():
    """1.9 wide, .74 deep, its top at .92, as one stands before it (the front is -Y): ice on the left, the bars in the middle, a board for the plate and a bin on the right."""
    solid = [box((0, 0, .42), (1.84, .68, .84), "Steel"), box((0, 0, .87), (1.9, .74, .1), "SteelDark", bevel=.006), box((0, .355, 1.12), (1.9, .03, .42), "Steel")]
    deco = [box((x, -.342, .4), (.58, .012, .66), "SteelDark", bevel=.003) for x in (-.62, 0, .62)] + [box((x, -.355, .62), (.26, .02, .022), "Chrome") for x in (-.62, 0, .62)]
    deco += [box((-.62, 0, .922), (.6, .62, .02), "White"), box((-.62, 0, .935), (.56, .58, .02), "Ice")]
    for q in (-1, 1):
        deco += [box((-.62 + q * .3, 0, .945), (.02, .64, .06), "White"), box((-.62, q * .31, .945), (.62, .02, .06), "White")]
    random.seed(3)
    for _ in range(80):
        r = random.uniform(.016, .032)
        deco.append(box((-.62 + random.uniform(-.26, .26), random.uniform(-.27, .27), .946), (r * 1.5, r * 1.3, r), random.choice(("Ice", "Ice", "IceDark")), (random.uniform(0, 40), random.uniform(0, 40), random.uniform(0, 90))))
    deco += [box((0, 0, .921), (.58, .62, .01), "Black")]
    for _ in range(48):
        deco.append(box((random.uniform(-.25, .25), random.uniform(-.27, .27), .93), (.045, .04, .03), random.choice(("Coal", "Coal", "Ember")), (random.uniform(0, 40), random.uniform(0, 40), random.uniform(0, 90))))
    for q in (-1, 1):
        deco += [box((q * .29, 0, .95), (.02, .64, .07), "Steel"), box((0, q * .31, .95), (.6, .02, .07), "Steel")]
    for i in range(13):
        deco.append(cyl((-.264 + i * .044, 0, .975), .006, .62, "Chrome", n=6, rot=(90, 0, 0)))
    for i in range(3):
        deco += [cyl((-.16 + i * .16, -.38, .865), .026, .03, "Black", n=10, rot=(90, 0, 0)), box((-.16 + i * .16, -.398, .872), (.006, .008, .026), "White")]
    # the plate waits on a wooden board, the bin is let into the top behind it
    deco += [box((.62, -.13, .93), (.46, .36, .024), "Wood", bevel=.005)]
    deco += [lathe([(.075, .942, "White"), (.085, .944, "White"), (.135, .957, "White"), (.139, .96, "PackTeal"), (.135, .962, "PackTeal"), (.126, .96, "White"), (.08, .948, "White"), (.001, .947, "White")], 20)]
    deco[-1].location.x += .62
    deco[-1].location.y -= .13
    deco += [cyl((.62, .2, .935), .105, .03, "Chrome", n=18), cyl((.62, .2, .946), .088, .014, "Black", n=18)]
    return solid, deco


def fillets():
    """Two grilled fillets of the fish one buys, on a plate like the others."""
    out = []
    for x, y, yaw in ((-.03, .03, 8), (.015, -.012, -6)):
        out.append(tilt([ball((0, 0, 0), .07, "Belly", (1.15, .42, .22), 2)], __import__("mathutils").Matrix.Translation((x, y, .016)) @ __import__("mathutils").Matrix.Rotation(math.radians(yaw), 4, "Z"))[0])
        out += [box((x - .036 + i * .024, y, .0315), (.006, .036, .004), "Char", (0, 0, 24 + yaw)) for i in range(4)]
    random.seed(9)
    out += [ball((-.06 + i * .015, -.07 + random.uniform(-.01, .01), .008), .014, random.choice(("Lettuce", "LettuceDark")), (1.2, .8, .5), 1, (0, 0, i * 50)) for i in range(6)]
    for x, y, yaw in ((.06, -.055, 20), (.08, -.03, -30)):
        out += [cyl((x, y, .01), .019, .006, "LemonRind", n=10, rot=(18, 0, yaw)), cyl((x, y, .012), .016, .006, "Lemon", n=10, rot=(18, 0, yaw))]
    return out


SHELVES = (.2, .57, .94, 1.31)


def fridge():
    """1.5 wide, .7 deep, 2.1 high, open at the front (-Y) where the two doors go; a board for each kind of fish at SHELVES."""
    solid = [box((0, .33, 1.02), (1.5, .04, 2.04), "Steel"), box((0, 0, .08), (1.5, .7, .16), "SteelDark"), box((0, 0, 1.9), (1.5, .7, .36), "PackTeal", bevel=.008)]
    solid += [box((q * .73, 0, .95), (.04, .7, 1.6), "Steel") for q in (-1, 1)]
    deco = [box((0, .305, .95), (1.42, .01, 1.54), "Frost"), box((0, -.02, 1.715), (1.3, .1, .012), "White")]
    for z in SHELVES:
        deco += [box((0, .01, z - .012), (1.42, .58, .024), "White"), box((0, -.285, z - .02), (1.42, .012, .06), "Chrome")]
        random.seed(int(z * 100))
        for _ in range(46):
            r = random.uniform(.014, .026)
            deco.append(box((random.uniform(-.67, .67), random.uniform(-.24, .27), z + .004), (r * 1.5, r * 1.3, r), random.choice(("Ice", "Ice", "IceDark")), (random.uniform(0, 40), random.uniform(0, 40), random.uniform(0, 90))))
    deco += [box((-.55 + i * .1, -.352, .08), (.06, .006, .06), "Black") for i in range(12)]
    return solid, deco


def fridge_door():
    """Hangs at the origin and reaches to +X: .74 wide, 1.56 high. The glass comes from the game."""
    out = [box((x, 0, .78), (.045, .035, 1.56), "Chrome") for x in (.0225, .7175)] + [box((.37, 0, z), (.74, .035, .045), "Chrome") for z in (.0225, 1.5375)]
    return out + [box((.7, -.05, .8), (.022, .022, .42), "SteelDark", bevel=.004)] + [box((.7, -.03, z), (.02, .04, .02), "SteelDark") for z in (.62, .98)]


def catch_box():
    """An open cool box for the boat: .56 wide, .4 deep, the ice at .2."""
    out = [box((0, 0, .02), (.56, .4, .04), "PackBlue", bevel=.006)]
    for q in (-1, 1):
        out += [box((q * .265, 0, .14), (.03, .4, .24), "PackBlue"), box((0, q * .185, .14), (.56, .03, .24), "PackBlue")]
        out += [box((q * .265, 0, .265), (.04, .42, .02), "White"), box((0, q * .185, .265), (.57, .04, .02), "White"), box((q * .29, 0, .2), (.02, .14, .03), "White")]
    out.append(box((0, 0, .17), (.5, .35, .04), "Ice"))
    random.seed(6)
    for _ in range(34):
        r = random.uniform(.016, .03)
        out.append(box((random.uniform(-.22, .22), random.uniform(-.14, .14), .19), (r * 1.5, r * 1.3, r), random.choice(("Ice", "Ice", "IceDark")), (random.uniform(0, 40), random.uniform(0, 40), random.uniform(0, 90))))
    return out


def buoy():
    """Floats; the waterline is at 0."""
    out = [lathe([(.1, -.35, "Black"), (.3, -.18, "Buoy"), (.36, .02, "FishWhite"), (.33, .14, "Buoy"), (.16, .3, "Buoy"), (.06, .36, "Black")], 12)]
    out += [cyl((0, 0, .95), .022, 1.3, "FishWhite", n=8), ball((0, 0, 1.62), .05, "Lemon", (1, 1, 1), 2)]
    out += [fin(1, [(.02, 1.56), (.02, 1.1), (.72, 1.2), (.58, 1.36), (.72, 1.52)], "Flag", .02)]
    small = tilt(common(.36), __import__("mathutils").Matrix.Translation((.3, 0, 1.34)))
    for o in small:
        o.scale = (1, .45, 1)
        for i in range(len(o.data.materials)):
            o.data.materials[i] = mat("FishWhite")
    return out + small


ALL = {"Common": (common, .2), "Rare": (rare, .19), "Big": (big, .22), "Jewel": (jewel, 0), "Marlin": (marlin, 0), "Emperor": (emperor, 0)}
for name, (make, plate) in ALL.items():
    export("Fish" + name, [join("Fish" + name, make())])
    if plate:
        export("Served" + name, [join("Served" + name, served(make, plate))])
a, b = grill()
export("FishGrill", [join("FishGrill", a), join("FishGrill_Deco", b)])
export("ServedFillet", [join("ServedFillet", fillets())])
a, b = fridge()
export("FishFridge", [join("FishFridge", a), join("FishFridge_Deco", b)])
export("FishFridgeDoor", [join("FishFridgeDoor", fridge_door())])
export("CatchBox", [join("CatchBox", catch_box())])
export("HotBuoy", [join("HotBuoy", buoy())])
for name, (make, _) in ALL.items():
    icon("fish_" + name.lower(), make())
icon("hot_zone", buoy())
icon("fish_fillet", fillets())
print("DONE")
