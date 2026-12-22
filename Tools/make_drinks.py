"""The bottled drinks: closed and opened bottles, six in a small crate, the big crate they are delivered in, the bucket with the wine, the fridges and the icons.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_drinks.py -- <fbx_dir> <icon_dir>
Made with the pieces of make_goods.py. The front is -Y.
"""
import os

_here = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_goods.py")
with open(_here, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nfor name, make in PACKS.items():")[0].replace("__file__", repr(_here)), _here, "exec"))
from mathutils import Matrix  # noqa: E402

COLORS.update(SodaGreen="3FB552", SodaCola="3B1A12", SodaOrange="FF8A1E", WineGreen="1E4A2D", LabelYellow="FFE24A", LabelRed="E0332B", LabelBlue="2E62C0", LabelCream="FFF4DC", LabelGold="E2B23A", CapWine="8A1F38",
              Cooler="2E343D", CoolerLight="475160", Liner="EDF4F7", Board="D6E0E7", Wine="8A1230", Ice="E6F4F8", CrateRedD="C23A2C", CrateTealD="1F8F86")

# glass, label, stripe on the label, cap
KINDS = {
    "Spunkin": ("SodaGreen", "LabelYellow", "White", "LabelYellow"),
    "Cunka": ("SodaCola", "LabelRed", "LabelCream", "LabelRed"),
    "Fentnana": ("SodaOrange", "LabelBlue", "LabelCream", "LabelBlue"),
    "Vino": ("WineGreen", "LabelCream", "LabelGold", "CapWine"),
}


# how big the bottles are; DrinksBuilder.cs has the same numbers
SODA, WINE = 1.5, 1.42


def size(kind):
    return WINE if kind == "Vino" else SODA


def scaled(rows, k):
    return [(r * k, z * k, c) for r, z, c in rows]


def closed(kind, n=10):
    """As it stands in the fridge, .33 high."""
    g, l, s, c = KINDS[kind]
    if kind == "Vino":
        rows = [(.001, 0, g), (.028, 0, g), (.031, .008, g), (.031, .045, l), (.031, .07, s), (.031, .08, l), (.031, .11, g), (.029, .135, g), (.0135, .165, g), (.0125, .185, c), (.0135, .187, c), (.0135, .24, c), (.001, .24, c)]
    else:
        rows = [(.001, 0, g), (.027, 0, g), (.033, .008, g), (.033, .05, l), (.033, .075, s), (.033, .09, l), (.033, .115, g), (.031, .135, g), (.017, .178, g), (.0125, .192, c), (.0155, .194, c), (.0155, .215, c), (.001, .217, c)]
    return lathe(scaled(rows, size(kind)), n)


def six(kind):
    """Three by two, side by side on a shelf."""
    out = []
    for i in range(6):
        out += place([closed(kind, 8)], -.105 + i % 3 * .105, -.0525 + i // 3 * .105, 0)
    return out


def pack(kind):
    """Six in a small crate, as it is sold."""
    c, dark = ("CrateTealD", "PackTeal") if kind in ("Spunkin", "Vino") else ("CrateRedD", "PackRed")
    k = SODA
    out = [box((0, 0, .008 * k), (.236 * k, .166 * k, .016 * k), dark)]
    for q in (-1, 1):
        out += [box((q * .113 * k, 0, .045 * k), (.01 * k, .166 * k, .09 * k), c), box((0, q * .078 * k, .03 * k), (.236 * k, .01 * k, .05 * k), c), box((0, q * .078 * k, .08 * k), (.236 * k, .01 * k, .02 * k), c)]
    out += [box((0, -.084 * k, .05 * k), (.12 * k, .003 * k, .045 * k), KINDS[kind][1]), box((0, -.0855 * k, .05 * k), (.09 * k, .003 * k, .016 * k), KINDS[kind][2])]
    return out + place(six(kind), 0, 0, .016 * k)


def crate():
    """The big one that comes with the van; its bottles are put in by the game."""
    out = [box((0, 0, .01), (.5, .38, .02), "PackRed")]
    for q in (-1, 1):
        for z, h in ((.045, .05), (.115, .035), (.18, .04)):
            out += [box((q * .242, 0, z), (.016, .38, h), "CrateRedD"), box((0, q * .182, z), (.5, .016, h), "CrateRedD")]
        for p in (-1, 1):
            out.append(box((q * .24, p * .18, .1), (.024, .024, .2), "PackRed"))
    out += [box((0, -.192, .11), (.26, .004, .07), "LabelCream"), box((0, -.195, .11), (.2, .004, .02), "LabelRed")]
    return out


def opened(kind):
    """What the guest gets: see-through glass without a cap, and the label around it."""
    g, l, s, _ = KINDS[kind]
    glass = lathe(scaled([(.001, 0, g), (.027, 0, g), (.033, .008, g), (.033, .135, g), (.017, .178, g), (.0125, .195, g), (.0148, .197, g), (.0148, .205, g), (.011, .205, g), (.011, .19, g)], SODA), 12)
    label = lathe(scaled([(.0332, .049, l), (.0336, .05, l), (.0336, .07, s), (.0336, .085, l), (.0336, .105, l), (.0332, .106, l)], SODA), 12)
    return [join("Glass", [glass]), join("Label", [label])]


def tilted(parts, m):
    bpy.context.view_layer.update()
    for o in parts:
        o.matrix_world = m @ o.matrix_world
    return parts


def wine_set():
    """A bucket with ice and the bottle on a small round board; the two glasses come from the game."""
    out = [cyl((0, 0, .006), .152, .012, "Wood", n=20), cyl((0, 0, .0125), .139, .003, "CrateDark", n=20)]
    bucket = lathe([(.001, 0, "Steel"), (.05, 0, "Steel"), (.052, .006, "Steel"), (.064, .105, "Chrome"), (.067, .107, "Chrome"), (.067, .118, "Chrome"), (.06, .118, "Steel"), (.056, .085, "Steel")], 16)
    cold = [bucket]
    for q in (-1, 1):
        cold += [box((q * .072, 0, .108), (.016, .03, .008), "Chrome")]
    random.seed(5)
    for _ in range(22):
        a, r = random.uniform(0, math.tau), random.uniform(.0, .046)
        cold.append(box((math.cos(a) * r, math.sin(a) * r, .108 + random.uniform(-.004, .006)), (.022, .02, .018), "Ice", (random.uniform(0, 60), random.uniform(0, 60), random.uniform(0, 90))))
    out += tilted(cold, Matrix.Translation((0, .048, .014)) @ Matrix.Scale(1.25, 4))
    out += tilted([closed("Vino", 12)], Matrix.Translation((-.014, .048, .06)) @ Matrix.Rotation(math.radians(9), 4, "Y"))
    return out


def wine_glass():
    return [lathe([(.001, 0, "White"), (.026, 0, "White"), (.026, .003, "White"), (.004, .007, "White"), (.004, .05, "White"), (.02, .062, "White"), (.03, .085, "White"), (.027, .12, "White"), (.0255, .12, "White"), (.028, .085, "White"), (.018, .066, "White")], 14)]


def wine_fill():
    """Its bottom is at 0, so the game can make it lower."""
    return [lathe([(.001, 0, "Wine"), (.017, 0, "Wine"), (.0272, .02, "Wine"), (.0266, .034, "Wine"), (.001, .034, "Wine")], 14)]


def cooler(w, d, h, base, head, shelves, color):
    """Open at the front; w, d, h outside, the boards at 'shelves', the coloured band for the name on top."""
    t = .03 if w < .6 else .05
    solid = [box((0, 0, base / 2), (w, d - .02, base), "Cooler"), box((0, d / 2 - t / 2, h / 2), (w, t, h), "Cooler"), box((0, 0, h - head / 2), (w, d, head), "Cooler")]
    solid += [box((q * (w / 2 - t / 2), 0, h / 2), (t, d, h), "Cooler") for q in (-1, 1)]
    inside = w - 2 * t
    z0, z1 = base, h - head
    deco = [box((0, d / 2 - t - .004, (z0 + z1) / 2), (inside, .008, z1 - z0), "Liner"), box((0, 0, z1 - .004), (inside, d - .05, .008), "Liner")]
    deco += [box((q * (inside / 2 - .003), 0, (z0 + z1) / 2), (.006, d - .04, z1 - z0), "Liner") for q in (-1, 1)]
    deco += [box((0, -d / 2 + .03, z1 - .012), (inside * .9, .02, .012), "White")]
    for z in shelves:
        deco += [box((0, .004, z - .006), (inside - .012, d - t - .05, .012), "Board"), box((0, -d / 2 + .03, z - .004), (inside - .012, .008, .022), "Chrome")]
    deco += [box((0, -d / 2 - .002, h - head / 2), (w - .04, .008, head - .03), color)]
    n = 4 if w < .6 else 6
    for i in range(n):
        deco.append(box((0, -d / 2 + .006, base * (i + .8) / (n + .6)), (w - .1, .012, base / n * .35), "CoolerLight"))
    return solid, deco


def cooler_door(w, h, rim):
    """Hangs at the origin and reaches to +X. The glass comes from the game."""
    out = [box((x, 0, h / 2), (rim, .022, h), "Chrome") for x in (rim / 2, w - rim / 2)] + [box((w / 2, 0, z), (w, .022, rim), "Chrome") for z in (rim / 2, h - rim / 2)]
    out += [box((w - rim / 2, -.032, h / 2), (.014, .014, h * .4), "Cooler")]
    return out + [box((w - rim / 2, -.018, h / 2 + q * h * .17), (.012, .03, .014), "Cooler") for q in (-1, 1)]


for name in KINDS:
    export("Bottle" + name, [join("Bottle" + name, [closed(name)])])
    export("Six" + name, [join("Six" + name, six(name))])
    export("Pack" + name, [join("Pack" + name, pack(name))])
    if name != "Vino":
        export("Open" + name, opened(name))
export("DrinkCrate", [join("DrinkCrate", crate())])
export("WineSet", [join("WineSet", wine_set())])
export("WineGlass", [join("WineGlass", wine_glass())])
export("WineFill", [join("WineFill", wine_fill())])
for name, color in (("Spunkin", "SodaGreen"), ("Cunka", "LabelRed"), ("Fentnana", "SodaOrange"), ("Vino", "CapWine")):
    a, b = cooler(.46, .22, .95, .09, .12, (.1, .465), color)
    export("MiniFridge" + name, [join("MiniFridge" + name, a), join("MiniFridge" + name + "_Deco", b)])
    if name != "Vino":
        a, b = cooler(.85, .7, 2, .28, .28, (.295, .675, 1.02, 1.365), color)
        export("DrinksFridge" + name, [join("DrinksFridge" + name, a), join("DrinksFridge" + name + "_Deco", b)])
export("MiniFridgeDoor", [join("MiniFridgeDoor", cooler_door(.456, .74, .026))])
export("DrinksFridgeDoor", [join("DrinksFridgeDoor", cooler_door(.846, 1.44, .045))])
for name in KINDS:
    icon("drink_" + name.lower(), wine_set() + place(wine_glass() + place(wine_fill(), 0, 0, .065), .06, -.07, .012) if name == "Vino" else [closed(name, 14)])
    icon("pack_" + name.lower(), pack(name))
print("DONE")
