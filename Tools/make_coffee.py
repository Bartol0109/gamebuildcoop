"""The coffee corner of the bar (espresso machine, grinder, portafilter, small cups) and the two sauces for the burger table.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_coffee.py -- <fbx_dir> <icon_dir> [preview_dir]
"""
import os

_here = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_kitchen.py")
with open(_here, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nfor name, make in PARTS.items():\n    random.seed(3)\n    export")[0].replace("__file__", repr(_here)), _here, "exec"))

COLORS.update(Cherry="C8372F", CherryDark="8F2620", Chrome="D5DBE0", Bean="5A3320", BeanDark="3D2114", Grounds="4A2A18", Coffee="5A2F16", Crema="C98B4A",
              Ceramic="FBF6EA", Ketchup="D2301E", Mayo="FFF1C9", MayoCap="F2C94C")


def torus(loc, R, r, color, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=10, minor_segments=5, location=loc)
    return finish(color, rot)


def espresso_machine():
    """One group. The portafilter hangs under it with its rim at .30, the cup stands on the grid at .08. Front is -Y."""
    solid = [box((0, .0, .035), (.62, .46, .07), "Cherry", bevel=.012), box((0, .13, .28), (.6, .19, .46), "Cherry", bevel=.015), box((0, 0, .44), (.62, .45, .19), "Cherry", bevel=.022)]
    solid += [box((0, .01, .545), (.58, .4, .02), "Chrome", bevel=.004)]
    deco = [box((0, .03, .2), (.5, .02, .25), "Chrome"), box((0, -.11, .073), (.4, .21, .012), "SteelDark", bevel=.003)]
    deco += [box((x * .038, -.11, .08), (.012, .19, .004), "Steel") for x in range(-5, 6)]
    # group head
    deco += [cyl((0, -.13, .335), .062, .05, "Chrome", n=14), cyl((0, -.13, .309), .054, .014, "SteelDark", n=14), cyl((0, -.13, .365), .04, .04, "SteelDark", n=12)]
    # front panel: gauge, buttons, a rail round the top
    deco += [cyl((-.2, -.232, .445), .052, .02, "Chrome", n=14, rot=(90, 0, 0)), cyl((-.2, -.2425, .445), .043, .006, "Ceramic", n=14, rot=(90, 0, 0)), box((-.193, -.247, .455), (.006, .004, .036), "Red", (0, 28, 0))]
    deco += [cyl((x, -.23, .445), .02, .02, c, n=10, rot=(90, 0, 0)) for x, c in ((.0, "Ceramic"), (.07, "Ceramic"))]
    deco += [box((0, -.226, .36), (.56, .012, .012), "Chrome")]
    deco += [box((x, y, .58), (.012, .012, .05), "Chrome") for x in (-.28, .28) for y in (-.18, .2)]
    deco += [box((0, y, .607), (.575, .012, .012), "Chrome") for y in (-.18, .2)] + [box((x, .01, .607), (.012, .39, .012), "Chrome") for x in (-.28, .28)]
    # steam wand and its knob
    deco += [cyl((.25, -.2, .3), .009, .2, "Chrome", n=6, rot=(8, 0, 0)), cyl((.25, -.185, .196), .012, .03, "Chrome", .006, 6, (188, 0, 0)), ball((.25, -.205, .4), .02, "Chrome", sub=1), cyl((.2, -.24, .445), .03, .03, "Black", n=8, rot=(90, 0, 0))]
    # cups keeping warm on top
    for x, y, n in ((-.2, .06, 2), (-.1, .1, 1), (0, .05, 2), (.1, .1, 2), (.2, .04, 1)):
        deco += [lathe([(.038, .555 + i * .03, "Ceramic"), (.05, .6 + i * .03, "Ceramic"), (.05, .625 + i * .03, "Ceramic"), (.03, .628 + i * .03, "Ceramic")], 10, loc=(x, y, 0)) for i in range(n)]
    solid += [box((x, y, .0), (.06, .06, .02), "Black") for x in (-.26, .26) for y in (-.18, .18)]
    return solid, deco


def grinder():
    """The portafilter sits in the fork with its rim at .24; the coffee falls from the chute at .30."""
    solid = [box((0, 0, .018), (.2, .34, .036), "MetalDark", bevel=.008), box((0, .07, .19), (.17, .17, .33), "Cherry", bevel=.014), box((0, .01, .37), (.19, .29, .11), "Cherry", bevel=.018)]
    deco = [cyl((0, -.1, .308), .022, .03, "Chrome", .034, 10), cyl((0, 0, .43), .062, .02, "Chrome", n=12)]
    deco += [box((s * .06, -.07, .212), (.018, .12, .016), "Chrome", bevel=.003) for s in (-1, 1)] + [box((0, -.018, .212), (.138, .02, .05), "Chrome", bevel=.003)]
    deco += [cyl((0, -.14, .375), .026, .02, "Ceramic", n=12, rot=(90, 0, 0)), cyl((0, -.1, .038), .07, .006, "SteelDark", n=14)]
    # the hopper: beans inside, a lid on top (the glass is a separate object)
    deco += [lathe([(.05, .438, "Bean"), (.083, .5, "Bean"), (.083, .515, "BeanDark"), (.03, .53, "Bean")], 12, .02)]
    random.seed(5)
    for i in range(26):
        a, r = i * 2.4, .076 * math.sqrt((i + .5) / 26)
        deco.append(ball((math.cos(a) * r, math.sin(a) * r, .527 - r * .12), .014, "Bean" if i % 3 else "BeanDark", (1.35, .85, .6), 1, (random.uniform(-20, 20), 0, math.degrees(a) * 1.7)))
    deco += [lathe([(.1, .578, "Black"), (.104, .586, "Black"), (.09, .6, "Black"), (.02, .604, "Black")], 14), ball((0, 0, .608), .016, "Cherry", sub=1)]
    glass = [lathe([(.056, .436, "Glass"), (.096, .5, "Glass"), (.098, .578, "Glass"), (.094, .578, "Glass"), (.092, .502, "Glass"), (.052, .438, "Glass")], 14)]
    return solid, deco, glass


def portafilter():
    """Origin under the spouts, in the middle of the basket; rim at .07, the handle to the front (-Y)."""
    body = [lathe([(.03, .03, "Chrome"), (.047, .036, "Chrome"), (.05, .062, "Chrome"), (.053, .064, "Steel"), (.053, .07, "Steel"), (.044, .07, "SteelDark"), (.04, .05, "SteelDark")], 14)]
    body += [cyl((x * .012, 0, .018), .008, .032, "Chrome", n=6, rot=(0, x * -24, 0)) for x in (-1, 1)]
    body += [cyl((0, -.07, .052), .012, .06, "Chrome", n=8, rot=(90, 0, 0)), cyl((0, -.15, .05), .016, .12, "Black", .021, 8, (92, 0, 0)), ball((0, -.21, .048), .0215, "Black", (1, .7, 1), 1)]
    grounds = [lathe([(.043, 0, "Grounds"), (.043, .006, "Grounds"), (.032, .016, "Grounds"), (.012, .024, "Grounds"), (.003, .026, "Grounds")], 12, .05)]
    return body, grounds


def coffee_cup(loc=(0, 0, 0)):
    x, y, z = loc
    return [lathe([(.034, 0, "Ceramic"), (.037, .006, "Ceramic"), (.05, .035, "Ceramic"), (.056, .085, "Ceramic"), (.0565, .09, "Cherry"), (.0525, .09, "Cherry"), (.047, .04, "Ceramic"), (.036, .012, "Ceramic")], 14, loc=loc),
            torus((x + .0765, y, z + .05), .021, .0065, "Ceramic", (90, 0, 0))]


def cup_tray():
    solid = [box((0, 0, .01), (.24, .34, .02), "Board", bevel=.005)] + [box((x, 0, .026), (.012, .34, .02), "BoardDark") for x in (-.12, .12)]
    deco = []
    for x, y, n in ((-.05, -.1, 2), (.045, -.02, 3), (-.052, .06, 3), (.04, .115, 2)):
        for i in range(n):
            deco += place(coffee_cup(), x - .01, y, .02 + i * .042, 35 * i + 200 * (x > 0))
    return solid, deco


def sauce(color, seed):
    random.seed(seed)
    cu = bpy.data.curves.new("swirl", "CURVE")
    cu.dimensions, cu.bevel_depth, cu.bevel_resolution, cu.use_fill_caps = "3D", .0125, 1, True
    sp = cu.splines.new("POLY")
    n = 34
    sp.points.add(n - 1)
    for i in range(n):
        t = i / (n - 1)
        a, r = t * 2.7 * 2 * math.pi + seed, .008 + .094 * t ** .8 + random.uniform(-.004, .004)
        sp.points[i].co = (math.cos(a) * r, math.sin(a) * r, .0095, 1)
        sp.points[i].radius = .8 + .35 * math.sin(i * 1.7) * .5
    o = bpy.data.objects.new("swirl", cu)
    bpy.context.collection.objects.link(o)
    cu.materials.append(mat(color))
    o.scale.z = .8
    out = [o, lathe([(.088, 0, color), (.092, .004, color), (.08, .008, color)], 14, .09)]
    for a in (.6, 2.5, 4.4):            # it runs over the edge here and there
        out.append(ball((math.cos(a + seed) * .112, math.sin(a + seed) * .112, -.004), .016, color, (.9, .9, 1.5), 1))
    return out


def bottle(color, cap):
    return [lathe([(.04, 0, color), (.044, .008, color), (.044, .105, color), (.037, .125, color), (.03, .13, color)], 12), box((0, -.0425, .06), (.045, .008, .05), "Cream", bevel=.003),
            lathe([(.033, .13, cap), (.033, .145, cap), (.014, .152, cap), (.007, .195, cap), (.004, .2, cap)], 10), box((0, -.0475, .06), (.026, .002, .012), color)]


for name, make in (("EspressoMachine", espresso_machine), ("CoffeeCupTray", cup_tray)):
    s, d = make()
    export(name, [join(name, s), join(name + "_Deco", d)])
s, d, g = grinder()
export("CoffeeGrinder", [join("CoffeeGrinder", s), join("CoffeeGrinder_Deco", d), join("Hopper_Deco", g)])
b, g = portafilter()
export("Portafilter", [join("Portafilter", b), join("Grounds", g)])
export("CoffeeCup", [join("CoffeeCup", coffee_cup())])
for name, color, cap, seed in (("Ketchup", "Ketchup", "Ketchup", 1), ("Mayo", "Mayo", "MayoCap", 4)):
    export("Part" + name, [join("Part" + name, sauce(color, seed))])
    export("Bottle" + name, [join("Bottle" + name, bottle(color, cap))])

filled = coffee_cup() + [cyl((0, 0, .076), .0525, .004, "Crema", n=14), cyl((0, 0, .077), .04, .004, "Coffee", n=12)]
icon("coffee", filled)
icon("part_ketchup", bottle("Ketchup", "Ketchup"))
icon("part_mayo", bottle("Mayo", "MayoCap"))
extra = sys.argv[sys.argv.index("--") + 3:]
if extra:
    ICONS = os.path.abspath(extra[0])
    os.makedirs(ICONS, exist_ok=True)
    scene.render.resolution_x = scene.render.resolution_y = 512
    s, d = espresso_machine()
    icon("p_machine", s + d + place(portafilter()[0], 0, -.13, .23) + place(coffee_cup(), 0, -.13, .082))
    s, d, g = grinder()
    icon("p_grinder", s + d + place(portafilter()[0], 0, -.1, .17))
    icon("p_filter", portafilter()[0] + place(portafilter()[1], 0, 0, .052))
    s, d = cup_tray()
    icon("p_tray", s + d)
    stack, z = [], 0
    for n in ("BunBottom", "Patty", "Cheese", "k", "Lettuce", "Tomato", "m", "BunTop"):
        random.seed(3)
        if n in "km":
            stack += place(sauce("Ketchup" if n == "k" else "Mayo", 1 if n == "k" else 4), 0, 0, z)
            z += .012
        else:
            stack += PARTS[n](z)
            z += HEIGHTS[n]
    icon("p_burger", stack)
    icon("p_sauce", sauce("Ketchup", 1))
print("DONE")
