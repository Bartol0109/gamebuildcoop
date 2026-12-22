"""What the restaurant buys: one pack of every supply, the cardboard box it travels in, the shopping basket, the steel lid for an empty box, and their icons.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_goods.py -- <fbx_dir> <icon_dir> [preview_dir]
A pack is at most .24 wide, .24 deep and .26 high, stands on the origin and looks to -Y. The keg is as big as a keg.
"""
import os

_here = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_coffee.py")
with open(_here, encoding="utf-8") as fh:
    exec(compile(fh.read().split('\nfor name, make in (("EspressoMachine"')[0].replace("__file__", repr(_here)), _here, "exec"))

COLORS.update(Film="EAF4F6", PackRed="D2301E", PackBlue="2F6DB5", PackGreen="4C9440", PackTeal="2BB3A3", PackBrown="5B3522", Crate="C98B52", CrateDark="9A6233", OrangeF="FF9A2E", OrangeD="F0801A", Net="E5484D",
              Carton="C99A63", CartonDark="A87B49", CartonIn="8E6439", Tape="E8D3A0", Basket="E5484D", BasketDark="B5333A", Frost="DDEFF6", Barrel="B4BDC6", BarrelDark="8A949E", Amber="F0A020")


def buns():
    random.seed(3)
    out = [box((0, 0, .012), (.23, .2, .024), "Cream", bevel=.006)]
    for i, (x, y, z) in enumerate(((-.056, -.047, .024), (.056, -.047, .024), (-.056, .05, .024), (.056, .05, .024), (0, 0, .098))):
        out += [lathe([(.04, 0, "BunLight"), (.052, .012, "Bun"), (.05, .038, "Bun"), (.034, .058, "BunDark"), (.008, .066, "BunDark")], 10, loc=(x, y, z))]
    out += [box((0, -.102, .05), (.17, .006, .055), "PackRed", (-6, 0, 0), .002), box((0, -.106, .05), (.1, .004, .022), "Cream", (-6, 0, 0))]
    return out


def patties():
    out = [box((0, 0, .012), (.23, .2, .024), "White", bevel=.005)]
    out += [box((x, 0, .024), (.012, .2, .03), "White") for x in (-.109, .109)] + [box((0, y, .024), (.23, .012, .03), "White") for y in (-.094, .094)]
    for x in (-.052, .052):
        for i in range(4):
            out.append(lathe([(.044, 0, "Raw"), (.049, .006, "Raw"), (.049, .02, "Raw"), (.044, .026, "Raw")], 10, .03, (x, 0, .026 + i * .029)))
    out += [box((0, -.04, .146), (.13, .07, .004), "PackRed", (0, 0, 8)), box((0, -.04, .149), (.08, .03, .003), "Cream", (0, 0, 8))]
    return out


def cheese():
    out = [box((0, 0, .05), (.2, .15, .1), "Cheese", bevel=.008)]
    out += [box((0, 0, .106 + i * .0095), (.17, .13, .007), "Cheese", (0, 0, (-1) ** i * 3)) for i in range(3)]
    out += [box((0, 0, .05), (.205, .06, .104), "PackBlue"), box((0, -.077, .05), (.12, .004, .05), "Cream")]
    return out


def lettuce_head():
    random.seed(8)
    out = [ball((0, 0, .085), .07, "Lettuce", (1, 1, 1), 2)]
    for ring, n, r, z, size in ((0, 6, .062, .05, .062), (1, 6, .05, .085, .055), (2, 4, .03, .12, .045)):
        for i in range(n):
            a = i * 2 * math.pi / n + ring * .5
            out.append(ball((math.cos(a) * r, math.sin(a) * r, z), size, "LettuceDark" if (i + ring) % 3 == 0 else "Lettuce", (.45, 1.05, 1), 1, (0, -18 - ring * 9, math.degrees(a))))
    return out


def punnet(color="Crate"):
    return [box((0, 0, .01), (.22, .18, .02), color)] + [box((x, 0, .04), (.01, .18, .07), color) for x in (-.11, .11)] + [box((0, y, .04), (.22, .01, .07), color) for y in (-.09, .09)]


def tomatoes():
    out = punnet("PackGreen")
    for x, y, z in ((-.06, -.04, .055), (.01, -.045, .06), (.07, -.03, .055), (-.055, .04, .058), (.015, .035, .055), (.072, .045, .06), (-.02, -.005, .105), (.045, .005, .108)):
        out += [ball((x, y, z), .04, "Tomato", (1, 1, .86), 2), cyl((x, y, z + .035), .016, .006, "Leaf", .003, 5)]
    return out


def ketchup():
    return [o for x in (-.052, .052) for o in place([lathe([(.04, 0, "Ketchup"), (.046, .01, "Ketchup"), (.046, .14, "Ketchup"), (.03, .172, "Ketchup")], 12), lathe([(.03, .172, "Cream"), (.03, .19, "Cream"), (.01, .225, "Cream")], 10),
                                                                box((0, -.044, .08), (.05, .01, .07), "Cream", bevel=.003), ball((0, -.05, .085), .016, "Tomato", (1, .4, 1), 1)], x, 0, 0)] + [box((0, 0, .03), (.206, .096, .05), "PackRed")]


def mayo():
    return [lathe([(.07, 0, "Mayo"), (.078, .012, "Mayo"), (.078, .13, "Mayo"), (.064, .15, "Mayo")], 14), lathe([(.07, .15, "MayoCap"), (.07, .185, "MayoCap"), (.062, .192, "MayoCap")], 14),
            lathe([(.0795, .04, "PackBlue"), (.0795, .11, "PackBlue")], 14), box((0, -.08, .076), (.06, .006, .04), "Cream")]


def bag(color, label, deco):
    """A pillow bag with crimped ends."""
    body = mesh("bag", [(x * w, y * t, z) for z, w, t in ((0, .1, .035), (.03, .108, .062), (.12, .11, .07), (.2, .104, .05), (.225, .1, .008), (.245, .1, .008)) for x, y in ((-1, -.45), (-.6, -1), (.6, -1), (1, -.45), (1, .45), (.6, 1), (-.6, 1), (-1, .45))],
                [tuple(reversed(range(8)))] + [(k * 8 + i, k * 8 + (i + 1) % 8, (k + 1) * 8 + (i + 1) % 8, (k + 1) * 8 + i) for k in range(5) for i in range(8)] + [tuple(range(40, 48))], [color] * 42)
    return [body, box((0, -.071, .11), (.14, .006, .1), label, (2, 0, 0), .003)] + deco


def fries():
    random.seed(2)
    sticks = [box((-.04 + i * .0135, -.078, .105 + random.uniform(-.008, .012)), (.009, .006, .06), "Yellow", (2, random.uniform(-14, 14), 0)) for i in range(7)]
    return bag("PackBlue", "Frost", sticks)


def oranges():
    random.seed(4)
    out = punnet()
    for x, y, z in ((-.06, -.04, .06), (.015, -.042, .064), (.072, -.02, .06), (-.05, .042, .062), (.03, .04, .06), (-.018, 0, .115), (.05, .004, .112)):
        out += [ball((x, y, z), .042, "OrangeF", (1, 1, .95), 2), cyl((x, y, z + .038), .007, .006, "Leaf", n=5)]
    out += [ball((.02, -.03, .155), .02, "Leaf", (1.5, .6, .25), 1, (0, 20, 30))]
    return out


def coffee():
    return bag("PackBrown", "Cream", [ball((-.02, -.076, .112), .02, "Bean", (.8, .3, 1.2), 1, (0, 25, 0)), ball((.024, -.076, .105), .02, "Bean", (.8, .3, 1.2), 1, (0, -25, 0)), box((0, 0, .23), (.21, .022, .02), "Gold")])


def keg():
    out = [lathe([(.17, 0, "BarrelDark"), (.2, .02, "Barrel"), (.2, .06, "Barrel"), (.188, .075, "Barrel"), (.2, .16, "Barrel"), (.206, .17, "Amber"), (.206, .4, "Amber"), (.2, .41, "Barrel"), (.188, .5, "Barrel"), (.2, .515, "Barrel"), (.2, .57, "Barrel"),
                  (.185, .57, "BarrelDark"), (.185, .53, "BarrelDark"), (.04, .53, "BarrelDark"), (.04, .555, "Chrome"), (.015, .555, "Chrome")], 16)]
    out += [box((0, -.206, .285), (.2, .02, .16), "Cream", bevel=.004), lathe([(.035, .23, "Amber"), (.035, .3, "Amber"), (.04, .302, "White"), (.036, .325, "White")], 10, loc=(0, -.206, 0))]
    return out


PACKS = {"Buns": buns, "Patties": patties, "Cheese": cheese, "Lettuce": lettuce_head, "Tomatoes": tomatoes, "Ketchup": ketchup, "Mayo": mayo, "Fries": fries, "Oranges": oranges, "Coffee": coffee, "Keg": keg}


# ---------------------------------------------------------------- .5 wide, .38 deep, .34 high
def carton():
    w, dp, h, t = .5, .38, .34, .012
    out = [box((0, 0, t / 2), (w, dp, t), "CartonDark")]
    out += [box((s * (w / 2 - t / 2), 0, h / 2), (t, dp, h), "Carton") for s in (-1, 1)] + [box((0, s * (dp / 2 - t / 2), h / 2), (w - 2 * t, t, h), "Carton") for s in (-1, 1)]
    for s in (-1, 1):                # handles and a stamp
        out += [box((s * (w / 2 + .001), 0, .23), (.004, .1, .03), "CartonIn")]
        out += [box((s * .1, -dp / 2 - .001, .12), (.07, .003, .09), "CartonIn"), box((s * .1, -dp / 2 - .002, .12), (.05, .003, .07), "Carton")]
    out += [box((0, -dp / 2 - .002, .25), (.26, .003, .05), "PackTeal")]
    return out


def flaps():
    """Closed: four flaps and a strip of tape, hinged by the game as one lid."""
    return [box((-.125, 0, .006), (.25, .38, .01), "Carton"), box((.125, 0, .006), (.249, .38, .01), "Carton"), box((0, 0, .0125), (.07, .384, .003), "Tape"), box((0, -.191, -.03), (.07, .003, .075), "Tape"), box((0, .191, -.03), (.07, .003, .075), "Tape")]


def basket():
    """.42 x .28, the grip of the handle at .38."""
    w, dp, h = .42, .28, .2
    out = [box((0, 0, .012), (w - .05, dp - .04, .02), "BasketDark", bevel=.004)]
    for z, k in ((.05, .9), (.1, .94), (.15, .97)):
        out += [box((s * w / 2 * k, 0, z), (.012, dp * k, .022), "Basket") for s in (-1, 1)] + [box((0, s * dp / 2 * k, z), (w * k, .012, .022), "Basket") for s in (-1, 1)]
    for i in range(6):
        x = -.18 + i * .072
        out += [box((x * .97, s * (dp / 2 - .012), .1), (.016, .012, .18), "BasketDark", (s * -4, 0, 0)) for s in (-1, 1)]
    for i in range(4):
        y = -.1 + i * .067
        out += [box((s * (w / 2 - .016), y, .1), (.012, .016, .18), "BasketDark", (0, s * 4, 0)) for s in (-1, 1)]
    out += [box((s * w / 2, 0, h), (.022, dp + .02, .022), "Basket", bevel=.004) for s in (-1, 1)] + [box((0, s * dp / 2, h), (w + .02, .022, .022), "Basket", bevel=.004) for s in (-1, 1)]
    out += [box((s * .185, 0, .29), (.014, .02, .19), "BasketDark", (0, s * -14, 0)) for s in (-1, 1)] + [box((0, 0, .38), (.33, .018, .014), "BasketDark"), cyl((0, 0, .38), .014, .15, "Basket", n=10, rot=(0, 90, 0))]
    return out


def bin_lid():
    """1 x 1, to be stretched over a box of ingredients; the knob is its own object."""
    return [box((0, 0, .006), (1, 1, .012), "Steel"), box((0, 0, .015), (.9, .9, .008), "SteelDark")] + [box((s * .49, 0, -.022), (.02, 1, .05), "Steel") for s in (-1, 1)] + [box((0, s * .49, -.022), (1, .02, .05), "Steel") for s in (-1, 1)], [cyl((0, 0, .03), .012, .03, "SteelDark", n=8), ball((0, 0, .047), .018, "Black", (1, 1, .7), 1)]


for name, make in PACKS.items():
    export("Pack" + name, [join("Pack" + name, make())])
export("Carton", [join("Carton", carton()), join("Flaps", flaps())])
export("Basket", [join("Basket", basket())])
a, b = bin_lid()
export("BinLid", [join("BinLid", a), join("Knob", b)])
for name, make in PACKS.items():
    icon("pack_" + name.lower(), make())
extra = sys.argv[sys.argv.index("--") + 3:]
if extra:
    ICONS = os.path.abspath(extra[0])
    os.makedirs(ICONS, exist_ok=True)
    icon("p_carton", carton() + place(flaps(), 0, 0, .34))
    icon("p_basket", basket())
print("DONE")
