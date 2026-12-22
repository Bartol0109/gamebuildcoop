"""The right half of the bar's work top: the beer tap with its mugs, and the place where the dishes are washed.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_beer.py -- <fbx_dir> <icon_dir> [preview_dir]
Fronts look to -Y. Heights of the dish station are from the floor, its top is at .9 like the rest of the bar.
"""
import os

_here = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_coffee.py")
with open(_here, encoding="utf-8") as fh:
    exec(compile(fh.read().split('\nfor name, make in (("EspressoMachine"')[0].replace("__file__", repr(_here)), _here, "exec"))

COLORS.update(Beer="F2A51C", Foam="FFF8E6", Stone="8F8C8A", StoneDark="767371", Tile="EAF3EF", TileTeal="5FB8AE", Rubber="2E3A40", China="FFFAEE", Tub="4F8F96", TubDark="3C747B",
              KetchupStain="C62F1D", MustardStain="DDA21E", GravyStain="6E3F1E", GravyEdge="8A5428")


def origin(o, at):
    bpy.context.scene.cursor.location = at
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return o


# ---------------------------------------------------------------- beer
MUG_R, MUG_H = .066, .19


def mug(loc=(0, 0, 0), color="Glass", grip="Glass"):
    """Ten flat sides, a thick foot, and a handle to the front (-Y)."""
    x, y, z = loc
    body = lathe([(.06, 0, color), (.067, .006, color), (.067, .026, color), (.0635, .032, color), (.0645, .165, color), (MUG_R, .18, color), (MUG_R, MUG_H, color), (.0585, MUG_H, color), (.0575, .03, color)], 10, loc=loc)
    bar = [box((x, y - .079, z + .148), (.02, .04, .02), grip, bevel=.005), box((x, y - .079, z + .052), (.02, .04, .02), grip, bevel=.005), box((x, y - .104, z + .1), (.022, .02, .116), grip, bevel=.007)]
    return [body] + bar


def foam():
    """One unit wide and high; it is stretched to fit the mug."""
    top = [lathe([(.97, 0, "Foam"), (1, .35, "Foam"), (.97, .72, "Foam"), (.8, .95, "Foam"), (.45, 1.0, "Foam")], 14, .02)]
    random.seed(2)
    for i in range(9):
        a, r = i * 2.4, .72 * math.sqrt((i + .5) / 9)
        top.append(ball((math.cos(a) * r, math.sin(a) * r, .92), .2 + random.uniform(0, .12), "Foam", (1, 1, 1.1), 1))
    return top


def mug_tray():
    solid = [box((0, 0, .012), (.42, .34, .024), "Board", bevel=.006)] + [box((x, 0, .033), (.016, .34, .026), "BoardDark") for x in (-.21, .21)]
    deco = []
    for i, x in enumerate((-.13, 0, .13)):
        for y in (-.045, .105):
            if (i, y) != (2, .105):
                deco += place(mug(), x, y, .025, (-14, 8, -4)[i] + (20 if y > 0 else 0))
    return solid, deco


def beer_tap():
    """A little barrel on a column. The mug stands on the grid at .036, the beer comes out at .268."""
    solid = [box((0, 0, .015), (.32, .4, .03), "Chrome", bevel=.008), lathe([(.07, .03, "Chrome"), (.05, .05, "Chrome"), (.045, .28, "Chrome"), (.06, .3, "Chrome")], 14, loc=(0, .07, 0))]
    staves = []
    n = 12
    rows = [(-.13, .066), (-.06, .08), (.04, .083), (.14, .08), (.2, .066)]
    v = [(math.cos(2 * math.pi * j / n) * r, y, .365 + math.sin(2 * math.pi * j / n) * r) for y, r in rows for j in range(n)]
    f, c = [], []
    for i in range(len(rows) - 1):
        for j in range(n):
            k = (j + 1) % n
            f.append((i * n + j, (i + 1) * n + j, (i + 1) * n + k, i * n + k))
            c.append("Wood" if j % 2 else "Board")
    f += [tuple(range(n)), tuple(reversed(range(len(v) - n, len(v))))]
    staves.append(mesh("barrel", v, f, c + ["Board", "Board"]))
    solid += staves
    deco = [cyl((0, y, .365), r, .018, "SteelDark", n=12, rot=(90, 0, 0)) for y, r in ((-.112, .0735), (-.045, .0845), (.12, .0845), (.182, .0735))]
    deco += [cyl((0, -.135, .365), .05, .012, "Cream", n=14, rot=(90, 0, 0))]
    # a mug of beer as the sign on the front
    deco += [box((0, -.143, .362), (.03, .006, .036), "Beer"), box((0, -.144, .384), (.036, .008, .014), "Foam", bevel=.003), box((.021, -.143, .362), (.008, .006, .024), "Beer")]
    # tap: out of the front, down to the spout
    deco += [cyl((0, -.135, .315), .016, .03, "Chrome", n=10, rot=(90, 0, 0)), box((0, -.12, .322), (.04, .05, .04), "Chrome", bevel=.008), cyl((0, -.13, .293), .013, .05, "Chrome", .017, 10)]
    deco += [box((0, -.09, .0325), (.25, .17, .006), "SteelDark")] + [box((x, -.09, .036), (.01, .15, .003), "Steel") for x in (-.1, -.06, -.02, .02, .06, .1)]
    # the lever turns where it meets the barrel
    lever = [cyl((0, -.085, .455), .009, .05, "Chrome", n=8), lathe([(.014, .475, "Cherry"), (.024, .5, "Cherry"), (.021, .565, "Cherry"), (.026, .585, "Cream"), (.017, .602, "Cream")], 10, loc=(0, -.085, 0)), ball((0, -.085, .438), .016, "Chrome", sub=1)]
    return solid, deco, lever


# ---------------------------------------------------------------- washing up
L, D, TOP = 2.3, .6, .9
BX, BY, BW, BD, DEEP = 0, -.03, .92, .42, .2


def dish_station():
    """Dirty plates on the left, the sink in the middle, clean ones on the right."""
    x0, x1, y0, y1 = BX - BW / 2, BX + BW / 2, BY - BD / 2, BY + BD / 2
    solid = [box((-(L / 2 + x0 * -1) / 2, 0, .42), (L / 2 + x0, .55, .84), "Wood"), box(((L / 2 + x1) / 2, 0, .42), (L / 2 - x1, .55, .84), "Wood"), box((0, 0, .31), (BW, .55, .62), "Wood"), box((0, -.261, .73), (BW, .028, .22), "Wood")]
    # the stone top leaves a hole for the sink
    solid += [box(((-L / 2 + x0) / 2, 0, .87), (x0 + L / 2, D, .06), "Stone"), box(((L / 2 + x1) / 2, 0, .87), (L / 2 - x1, D, .06), "Stone")]
    solid += [box((BX, (y0 - D / 2) / 2, .87), (BW, y0 + D / 2, .06), "Stone"), box((BX, (y1 + D / 2) / 2, .87), (BW, D / 2 - y1, .06), "Stone")]
    t = .016
    solid += [box((BX, BY, TOP - DEEP), (BW, BD, t), "Steel"), box((x0 + t / 2, BY, TOP - DEEP / 2), (t, BD, DEEP), "Steel"), box((x1 - t / 2, BY, TOP - DEEP / 2), (t, BD, DEEP), "Steel"),
              box((BX, y0 + t / 2, TOP - DEEP / 2), (BW, t, DEEP), "Steel"), box((BX, y1 - t / 2, TOP - DEEP / 2), (BW, t, DEEP), "Steel")]
    solid += [box((BX, y0 - .004, TOP + .006), (BW + .05, .034, .014), "Chrome", bevel=.004), box((BX, y1 + .004, TOP + .006), (BW + .05, .034, .014), "Chrome", bevel=.004)]
    solid += [box((x, BY, TOP + .006), (.034, BD, .014), "Chrome", bevel=.004) for x in (x0 - .004, x1 + .004)]
    # doors
    deco = [box((x, -.28, .42), (.5, .02, .7), "TubDark", bevel=.008) for x in (-.86, -.3, .3, .86)] + [box((x, -.296, .66), (.12, .02, .022), "Chrome", bevel=.005) for x in (-.86, -.3, .3, .86)]
    # tiles behind it
    random.seed(9)
    n = 14
    for i in range(n):
        for k in range(3):
            w = L / n
            deco.append(box((-L / 2 + w * (i + .5), .236, TOP + .07 + k * .125), (w - .008, .016, .117), "TileTeal" if (i + k * 2) % 5 == 0 else "Tile", bevel=.003))
    # left: a tub for what comes back from the tables
    solid += rounded_tray(-.83, -.02, TOP, .5, .44, .045, "Tub")
    # right: a wooden board with a rim, where the clean ones dry
    solid += [box((.83, -.02, TOP + .01), (.5, .44, .02), "Board", bevel=.005)] + [box((.83, -.02 + s * .205, TOP + .03), (.5, .016, .03), "BoardDark", bevel=.003) for s in (-1, 1)]
    # the post the hose hangs from, with a hook for the sprayer
    deco += [cyl((.38, .198, TOP + .012), .03, .024, "Chrome", n=12), cyl((.38, .198, TOP + .27), .014, .54, "Chrome", n=10), ball((.38, .198, TOP + .545), .022, "Chrome", sub=2), cyl((.38, .178, TOP + .06), .02, .05, "Cherry", n=8, rot=(90, 0, 0))]
    deco += [box((.38, .163, TOP + .34), (.016, .07, .012), "Chrome"), box((.38, .133, TOP + .355), (.016, .012, .03), "Chrome")]
    # soap and a brush at the back
    deco += [lathe([(.034, 0, "MayoCap"), (.036, .01, "MayoCap"), (.036, .09, "MayoCap"), (.02, .112, "MayoCap"), (.013, .118, "Cream"), (.013, .14, "Cream")], 10, loc=(-.525, .17, TOP)), box((-.525, .145, TOP + .148), (.014, .05, .012), "Cream")]
    deco += [box((-.28, .206, TOP + .026), (.11, .042, .022), "LeafDark", bevel=.004), box((-.28, .206, TOP + .046), (.11, .042, .02), "Mayo", bevel=.004)]
    return solid, deco


def suds():
    """Bubbles that swim in the sink."""
    random.seed(21)
    out = []
    for cx, cy, n in ((-.3, .06, 9), (.27, -.07, 8), (.05, .1, 5), (-.12, -.1, 5)):
        for i in range(n):
            a, r = random.uniform(0, 6.28), random.uniform(0, .08)
            out.append(ball((cx + math.cos(a) * r * 1.4, cy + math.sin(a) * r * .7, random.uniform(0, .012)), random.uniform(.014, .03), "Foam", sub=1))
    return out


def sprayer():
    """Origin in the middle of the nozzle; it sprays to -Y, the hose comes in at (0, .15, -.06)."""
    head = [lathe([(.03, 0, "Rubber"), (.034, .006, "Rubber"), (.034, .016, "Chrome"), (.028, .03, "Chrome"), (.016, .05, "Chrome"), (.015, .07, "Chrome")], 12)]
    for o in head:
        o.rotation_euler.x = math.radians(-90)
    bpy.context.view_layer.update()
    grip = [cyl((0, .108, -.026), .0185, .1, "Cherry", .0155, 10, (58, 0, 0)), cyl((0, .15, -.052), .013, .022, "Chrome", n=8, rot=(58, 0, 0)), box((0, .088, .022), (.013, .085, .009), "Chrome", (16, 0, 0), bevel=.003), box((0, .052, .004), (.02, .03, .03), "Chrome", bevel=.005)]
    return head + grip


def stain(kind):
    """Dried on food, one unit across its radius."""
    color, edge = (("KetchupStain", "Ketchup"), ("MustardStain", "MayoCap"), ("GravyStain", "GravyEdge"))[kind]
    random.seed(30 + kind)
    out = [lathe([(1, 0, color), (.96, .07, color), (.7, .13, edge), (.3, .15, edge)], 13, .16)]
    for i in range(4):
        a, r = random.uniform(0, 6.28), random.uniform(1.12, 1.4)
        s = random.uniform(.1, .2)
        out.append(lathe([(s, 0, color), (s * .8, .06, color)], 7, .12, (math.cos(a) * r, math.sin(a) * r, 0)))
    for i in range(3):
        a, r = random.uniform(0, 6.28), random.uniform(.1, .6)
        out.append(ball((math.cos(a) * r, math.sin(a) * r, .13), .1, ("Lettuce", "Cheese", "BunDark")[(i + kind) % 3], (1.5, 1, .6), 1, (0, 0, math.degrees(a))))
    return out


s, d, l = beer_tap()
export("BeerTap", [join("BeerTap", s), join("BeerTap_Deco", d), origin(join("Lever_Deco", l), (0, -.085, .438))])
export("BeerMug", [join("BeerMug", mug())])
export("BeerFoam", [join("BeerFoam", foam())])
s, d = mug_tray()
export("MugTray", [join("MugTray", s), join("MugTray_Deco", d)])
s, d = dish_station()
export("DishStation", [join("DishStation", s), join("DishStation_Deco", d)])
export("DishSuds", [join("DishSuds", suds())])
export("DishSprayer", [join("DishSprayer", sprayer())])
for k in range(3):
    export(f"DishStain{k + 1}", [join(f"DishStain{k + 1}", stain(k))])


# ---------------------------------------------------------------- empties under the front bar
def bottle_crate(color, dark, bottles=()):
    """.4 x .27 x .25, with a hole to grab at both ends and room for four times three bottles."""
    w, dp, h, t = .4, .27, .25, .014
    solid = [box((0, 0, .01), (w, dp, .02), dark)]
    for s in (-1, 1):
        solid += [box((0, s * (dp - t) / 2, .07), (w, t, .1), color), box((0, s * (dp - t) / 2, .225), (w, t, .05), color)]
        solid += [box((x, s * (dp - t) / 2, .16), (.03, t, .08), color) for x in (-.185, -.065, .065, .185)]
        solid += [box((s * (w - t) / 2, 0, .09), (t, dp - 2 * t, .14), color), box((s * (w - t) / 2, 0, .238), (t, dp - 2 * t, .024), color)]
        solid += [box((s * (w - t) / 2, q * .0905, .193), (t, .061, .066), color) for q in (-1, 1)]
    deco = [box((x, 0, .1), (.006, dp - 2 * t, .16), dark) for x in (-.093, 0, .093)] + [box((0, y, .098), (w - 2 * t, .006, .156), dark) for y in (-.0403, .0403)]
    deco += [box((0, s * (dp / 2 + .002), .07), (.13, .006, .055), "Cream") for s in (-1, 1)]
    for i, j in bottles:
        rows = [(.03, .02), (.031, .03), (.031, .15), (.013, .2), (.013, .238), (.009, .24)]
        deco.append(lathe([(r, z, "BottleBrown") for r, z in rows], 8, loc=((i - 1.5) * .093, (j - 1) * .0806, 0)))
    return solid, deco


def slat_crate():
    w, dp, h = .4, .27, .25
    solid = [box((x, y, h / 2), (.026, .026, h), "BoardDark") for x in (-.173, .173) for y in (-.109, .109)]
    solid += [box((0, s * .1285, z), (w, .013, .058), "Board", bevel=.003) for s in (-1, 1) for z in (.035, .125, .215)]
    solid += [box((s * .1925, 0, z), (.013, .244, .058), "Board", bevel=.003) for s in (-1, 1) for z in (.035, .125, .215)]
    solid += [box((0, y, .012), (.372, .052, .012), "Board") for y in (-.09, -.03, .03, .09)]
    return solid, []


COLORS.update(BottleBrown="6B3A22", CrateRed="D8433F", CrateRedDark="A52F2E")
CRATES = {"CrateRed": lambda: bottle_crate("CrateRed", "CrateRedDark"), "CrateTeal": lambda: bottle_crate("Tub", "TubDark", ((0, 2), (1, 1), (3, 0))), "CrateWood": slat_crate}
for name, make in CRATES.items():
    s, d = make()
    export(name, [join(name, s)] + ([join(name + "_Deco", d)] if d else []))


def full_mug():
    top = foam()
    for o in top:
        o.select_set(False)
    bpy.context.view_layer.update()
    from mathutils import Matrix
    for o in top:
        o.matrix_world = Matrix.Translation((0, 0, .158)) @ Matrix.Diagonal((.0575, .0575, .042, 1)) @ o.matrix_world
    return place(mug(color="Beer") + top, 0, 0, 0, 68)


icon("beer", full_mug())
extra = sys.argv[sys.argv.index("--") + 3:]
if extra:
    ICONS = os.path.abspath(extra[0])
    os.makedirs(ICONS, exist_ok=True)
    scene.render.resolution_x = scene.render.resolution_y = 640
    s, d, l = beer_tap()
    icon("p_tap", s + d + l + place(mug(), 0, -.11, .036))
    s, d = mug_tray()
    icon("p_mugs", s + d)
    s, d = dish_station()
    icon("p_sink", s + d + place(suds(), 0, -.03, .78) + place(sprayer(), .38, .1, 1.2, 0, 60))
    icon("p_sprayer", sprayer())
    for name, make in CRATES.items():
        s, d = make()
        icon("p_" + name, s + d)
    icon("p_stains", stain(0) + place(stain(1), 3, 0, 0) + place(stain(2), 1.5, 2.6, 0))
print("DONE")
