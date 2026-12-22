"""The office corner in the store room (desk, computer, chair), the cash register, the money icon and the pictures of the places on offer.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_office.py -- <fbx_dir> <icon_dir> [preview_dir]
Pictures of the places go to <icon_dir>/places. Fronts look to -Y; heights are from the floor, those of the register from the bar.
"""
import os

_here = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_coffee.py")
with open(_here, encoding="utf-8") as fh:
    exec(compile(fh.read().split('\nfor name, make in (("EspressoMachine"')[0].replace("__file__", repr(_here)), _here, "exec"))

COLORS.update(Desk="C98B52", DeskDark="9A6233", Leg="4A525C", Plastic="E9E4D8", PlasticDark="CFC8B8", Keys="F7F3EA", Bezel="2B3038", Seat="2E8C88", SeatDark="1F6663", Cork="C79A62",
              NoteY="FFE27A", NoteP="FF9FB0", NoteB="9AD3F0", Pot="C8603C", Plant="4FA052", PlantDark="3A8442", Bill="6FB56A", BillDark="4A8F4E", BillLight="BFE3B0", Coin="FFC823", CoinDark="DE8F0A",
              Till="C8372F", TillDark="8F2620", Display="1C3B34",
              Sky="9BDCF2", Grass="86C25A", GrassDark="6AA546", Sea="3DB5CC", SeaLight="7FD6E0", SandL="F6DC9E", Rock="9A948C", RockDark="7C766F", Snow="FBFBF7", Wall="F1D7A6", WallB="E8A990", WallC="F3E6C4",
              RoofR="C8603C", RoofB="3E6FA8", Door="7A4A2A", Win="BFE3EA", Street="A9A49A", Steelblue="6E8496", SteelLight="8FA6B8", Pine="3F7F4C")


# ---------------------------------------------------------------- the desk
def desk():
    """1.5 x .68, top at .74. The right hand side (+X) has the drawers."""
    s = [box((0, 0, .72), (1.5, .68, .04), "Desk", bevel=.008), box((0, .3, .48), (1.3, .02, .44), "DeskDark")]
    s += [box((.53, .02, .36), (.36, .58, .68), "Desk", bevel=.005)]
    s += [box((-.68, y, .35), (.05, .05, .7), "Leg") for y in (-.28, .28)] + [box((-.68, 0, .06), (.04, .52, .04), "Leg")]
    d = []
    for i in range(3):
        z = .145 + i * .215
        d += [box((.53, -.277, z), (.32, .018, .195), "DeskDark", bevel=.004), box((.53, -.292, z + .04), (.11, .016, .016), "Chrome", bevel=.003)]
    # a lamp on the left
    d += [cyl((-.6, .14, .75), .075, .02, "SeatDark", n=12), cyl((-.6, .14, .9), .01, .3, "SeatDark", n=6), cyl((-.555, .1, 1.085), .01, .15, "SeatDark", n=6, rot=(40, 50, 0))]
    d += [cyl((-.5, .06, 1.1), .075, .09, "Seat", .03, 10, (12, -14, 0)), cyl((-.491, .052, 1.056), .05, .006, "NoteY", n=10, rot=(12, -14, 0))]
    # pencils, a notebook, letters and a plant
    d += [lathe([(.034, .74, "Seat"), (.038, .83, "Seat"), (.034, .83, "SeatDark"), (.031, .76, "SeatDark")], 10, loc=(.45, .2, 0))]
    d += [cyl((.45 + x, .2 + y, .83), .005, .13, c, n=6, rot=(a, b, 0)) for x, y, c, a, b in ((.01, 0, "Gold", 6, 8), (-.012, .008, "Cherry", -5, -9), (0, -.014, "NoteB", 9, -3))]
    d += [box((.55, -.08, .752), (.2, .27, .022), "Cherry", (0, 0, -9), .003), box((.553, -.08, .7545), (.194, .25, .016), "Cream", (0, 0, -9))]
    d += [box((-.45, -.12 + i * .012, .7435 + i * .003), (.17, .24, .002), "Cream", (0, 0, 8 + i * 7)) for i in range(3)]
    d += [lathe([(.04, .74, "Pot"), (.056, .82, "Pot"), (.06, .83, "Pot"), (.05, .83, "BeanDark")], 10, loc=(.64, .2, 0))]
    for i in range(9):
        a = i * 2.4
        d.append(ball((.64 + math.cos(a) * .042, .2 + math.sin(a) * .042, .87 + .012 * (i % 4)), .03, "Plant" if i % 3 else "PlantDark", (.55, .55, 1.5), 1, (25 * math.sin(a), 25 * math.cos(a), 0)))
    return s, d


def computer():
    """The glass of the screen is the plane y = .07, .62 x .36 around z = 1.06."""
    s = [box((0, .1, 1.06), (.67, .05, .41), "Bezel", bevel=.008), box((0, .14, 1.06), (.44, .05, .28), "Bezel", bevel=.01)]
    s += [box((0, .16, .85), (.07, .03, .24), "Leg"), box((0, .13, .746), (.26, .2, .012), "Leg", bevel=.004)]
    s += [box((0, -.14, .75), (.44, .15, .016), "Plastic", (3, 0, 0), .004)]
    d = [box((.29, .0745, .868), (.012, .003, .006), "Leaf")]
    for r in range(4):
        n = 13 - (r == 3) * 8
        for i in range(n):
            wide = .15 if r == 3 and i == 2 else .026
            x = -.2 + i * .0333 if r < 3 else (-.19, -.15, -.02, .11, .15)[i]
            y = -.09 - r * .033
            d.append(box((x, y, .7605 + (y + .14) * .052), (wide, .026, .009), "Keys" if i % 12 or r == 3 else "PlasticDark", (3, 0, 0)))
    # the machine itself stands on the floor on the left
    s += [box((-.5, .06, .225), (.17, .42, .41), "Plastic", bevel=.008)]
    d += [box((-.5, -.153, .34), (.13, .008, .05), "PlasticDark"), box((-.5, -.155, .27), (.13, .006, .012), "Bezel"), cyl((-.5, -.155, .17), .016, .01, "Leaf", n=10, rot=(90, 0, 0))]
    d += [box((-.5 + i * .02, -.153, .08), (.008, .006, .07), "PlasticDark") for i in range(-2, 3)]
    return s, d


def mouse():
    return [ball((0, 0, .012), .034, "Plastic", (.85, 1.35, .6), 2), box((0, -.026, .028), (.004, .03, .012), "Bezel", (14, 0, 0))]


def cork_board():
    """Hangs on the wall; origin in its middle, its back at y = 0."""
    out = [box((0, -.012, 0), (.9, .024, .5), "DeskDark", bevel=.005), box((0, -.0255, 0), (.84, .005, .44), "Cork")]
    for x, z, w, h, c, a in ((-.3, .08, .16, .2, "Cream", 4), (-.1, .1, .1, .1, "NoteY", -6), (.03, .07, .1, .1, "NoteP", 5), (-.07, -.1, .18, .13, "NoteB", 2), (.17, -.09, .1, .1, "NoteY", 8), (.3, .05, .17, .22, "Cream", -3), (-.3, -.13, .1, .1, "NoteP", -5)):
        out += [box((x, -.0295, z), (w, .002, h), c, (0, a, 0)), ball((x, -.033, z + h * .42), .0085, "Red", sub=1)]
    for x, z, n in ((-.3, .08, 5), (.3, .05, 6)):
        out += [box((x - .01 * (i % 2), -.0312, z + .05 - i * .024), (.11 - .02 * (i % 2), .001, .006), "SteelDark", (0, 4 if x < 0 else -3, 0)) for i in range(n)]
    return out


def chair():
    """Looks to +Y, at the desk. Seat at .46."""
    out = [cyl((0, 0, .26), .025, .3, "Leg", n=8), cyl((0, 0, .12), .04, .06, "Leg", n=8)]
    for i in range(5):
        a = math.radians(90 + i * 72)
        out += [box((math.cos(a) * .14, math.sin(a) * .14, .085), (.28, .045, .03), "Leg", (0, 0, math.degrees(a)), .005), ball((math.cos(a) * .27, math.sin(a) * .27, .034), .034, "Bezel", (.8, .8, 1), 1)]
    out += [box((0, 0, .44), (.46, .45, .075), "Seat", bevel=.02), box((0, 0, .397), (.36, .34, .02), "SeatDark")]
    out += [box((0, -.235, .53), (.07, .025, .3), "Leg", (6, 0, 0)), box((0, -.255, .78), (.42, .06, .4), "Seat", (7, 0, 0), .022)]
    return out


# ---------------------------------------------------------------- the cash register
def register():
    """.34 wide, .32 deep; the front with the keys looks to -Y. The display is seen from both sides."""
    s = [box((0, .0, .0475), (.34, .32, .095), "TillDark", bevel=.006), box((0, .055, .155), (.32, .2, .13), "Till", bevel=.012)]
    s += [box((0, -.06, .125), (.3, .15, .045), "Till", (24, 0, 0), .006), box((0, .1, .255), (.035, .025, .09), "Chrome"), box((0, .1, .325), (.25, .05, .085), "TillDark", bevel=.008)]
    d = [box((0, y, .325), (.222, .003, .06), "Display") for y in (.0745, .1255)]
    for r in range(4):
        for i in range(5):
            c = ("Gold" if r < 3 else "Leaf") if i == 4 else "Ceramic"
            d.append(box((-.09 + i * .045, -.108 + r * .031, .131 + r * .0138), (.03, .02, .016), c, (24, 0, 0), .003))
    d += [box((.1, .06, .2225), (.07, .1, .006), "Chrome"), box((.1, .075, .243), (.055, .002, .05), "Cream", (-12, 0, 0))]
    d += [box((x, y, -.0), (.04, .04, .012), "Bezel") for x in (-.14, .14) for y in (-.13, .13)]
    # the drawer: its front closes the body, it comes out to -Y
    w = [box((0, -.165, .0475), (.32, .012, .078), "Till", bevel=.004), box((0, -.0, .014), (.3, .31, .008), "PlasticDark")]
    w += [box((x, 0, .036), (.006, .31, .04), "PlasticDark") for x in (-.147, -.075, 0, .075, .147)] + [box((0, y, .036), (.3, .006, .04), "PlasticDark") for y in (-.06, .15)]
    w += [cyl((0, -.173, .0475), .012, .008, "Chrome", n=10, rot=(90, 0, 0))]
    for i, x in enumerate((-.111, -.037, .037, .111)):
        w += [box((x, .045, .024 + k * .006), (.056, .15, .005), "Bill" if (i + k) % 2 else "BillDark", (0, 0, (k * 5 + i * 3) % 7 - 3)) for k in range(2 + i % 3)]
        for k in range(5):
            a = k * 2.4 + i
            w.append(cyl((x + math.cos(a) * .014, -.11 + math.sin(a) * .018, .022 + k * .004), .0125, .004, ("Coin", "Chrome", "CoinDark", "Coin")[i], n=10, rot=(6 * math.sin(a), 6, 0)))
    return s, d, w


def money():
    """A bundle of notes with a band, and coins before it."""
    out = []
    for i in range(6):
        out += [box((.006 * math.sin(i * 2.1), .004 * math.cos(i * 3), .02 + i * .036), (.62, .34, .032), "Bill" if i % 2 else "BillDark", (0, 0, 2 * math.sin(i * 1.7)))]
    out += [box((0, 0, .2185), (.53, .25, .004), "BillLight"), cyl((0, 0, .2225), .085, .006, "Bill", n=14), box((0, 0, .11), (.12, .355, .235), "Cream", bevel=.006)]
    for x, y, n in ((-.23, -.3, 3), (.02, -.34, 5), (.26, -.29, 2)):
        for i in range(n):
            z = .02 + i * .04
            out += [cyl((x + .008 * math.sin(i * 2), y, z), .105, .034, "Coin" if i % 2 == 0 else "CoinDark", n=16)]
        out += [cyl((x + .008 * math.sin((n - 1) * 2), y, n * .04 - .001), .075, .006, "NoteY", n=16)]
    return out


# ---------------------------------------------------------------- places one could move to some day
def ground(top, edge="RockDark", r=1.5):
    return [lathe([(r * .55, -.5, edge), (r * .9, -.25, edge), (r, -.08, top), (r, 0, top)], 18, .035)]


def tree(x, y, h=.5, color="Plant"):
    return [cyl((x, y, h * .2), .03, h * .4, "Door", n=6), ball((x, y, h * .65), h * .34, color, (1, 1, 1.15), 1)]


def pine(x, y, h=.7, snow=False):
    out = [cyl((x, y, h * .1), .03, h * .2, "Door", n=6)]
    for i in range(3):
        out.append(cyl((x, y, h * (.3 + i * .23)), h * (.27 - i * .06), h * .34, "Pine", 0, 7))
    return out + ([cyl((x, y, h * .88), h * .085, h * .17, "Snow", 0, 7)] if snow else [])


def hut(x, y, w, d, h, wall, roof, yaw=0, floors=1):
    """A small house with a pitched roof; its door is to the front."""
    p = [box((0, 0, h / 2), (w, d, h), wall)]
    v = [(-w * .58, -d * .62, h), (w * .58, -d * .62, h), (w * .58, d * .62, h), (-w * .58, d * .62, h), (-w * .58, 0, h + d * .5), (w * .58, 0, h + d * .5)]
    p += [mesh("roof", v, [(0, 1, 5, 4), (2, 3, 4, 5), (1, 2, 5), (3, 0, 4), (3, 2, 1, 0)], [roof] * 5)]
    p += [box((0, -d / 2 - .005, .14), (.14, .02, .28), "Door")]
    for f in range(floors):
        p += [box((sx * w * .31, -d / 2 - .004, .22 + f * .34), (w * .17, .014, .15), "Win") for sx in (-1, 1)]
    return place(p, x, y, 0, yaw)


def awning(x, y, z, w, c="Red"):
    n = 6
    return [box((x - w / 2 + w / n * (i + .5), y, z), (w / n, .24, .02), c if i % 2 else "Snow", (24, 0, 0)) for i in range(n)]


def parasol(x, y, c="Red", h=.42):
    return [cyl((x, y, h / 2), .01, h, "Door", n=6), cyl((x, y, h), .2, .1, c, 0, 8), cyl((x, y, .15), .09, .015, "Snow", n=8)]


def old_town():
    out = ground("Street") + hut(-.55, .35, .65, .6, .95, "Wall", "RoofR", 4, 2) + hut(.2, .5, .7, .6, 1.2, "WallB", "RoofR", 0, 3) + hut(.9, .25, .55, .6, .85, "WallC", "RoofR", -12, 2)
    out += awning(.2, .1, .42, .7) + parasol(-.45, -.45) + parasol(.15, -.6, "Seat") + parasol(.7, -.4)
    out += [lathe([(.17, 0, "Rock"), (.17, .09, "Rock"), (.14, .09, "SeaLight"), (.13, .07, "SeaLight")], 12, loc=(-.95, -.4, 0)), cyl((-.95, -.4, .13), .03, .2, "Rock", n=8)]
    return out + tree(-1.1, .15, .6) + tree(1.15, -.35, .5)


def pier():
    out = ground("Sea", "Sea") + [box((0, -.1, .1), (1.5, .62, .05), "Board")] + [box((x * .2, -.1, .128), (.012, .62, .006), "BoardDark") for x in range(-3, 4)]
    out += [cyl((x, y, .0), .04, .34, "DeskDark", n=7) for x in (-.68, 0, .68) for y in (-.38, .18)] + place(hut(0, 0, .75, .45, .42, "Snow", "RoofB"), .15, .0, .125)
    out += place(awning(0, 0, 0, .75, "RoofB"), .15, -.33, .44) + place(parasol(0, 0, "Red", .36), -.5, -.2, .125)
    for x, y, c, a in ((-.95, -.55, "Red", 25), (.95, -.7, "Gold", -30)):
        out += place([lathe([(.1, 0, c), (.16, .1, "Snow"), (.13, .1, "Door")], 10), cyl((0, 0, .3), .012, .45, "Door", n=6), mesh("sail", [(.02, 0, .12), (.02, 0, .52), (.24, 0, .12)], [(0, 1, 2), (2, 1, 0)], ["Snow"] * 2)], x, y, 0, a)
    return out


def rooftop():
    out = ground("Street")
    for x, y, w, h, c in ((-.85, .45, .42, 1.05, "Steelblue"), (.9, .45, .45, 1.35, "Steelblue"), (.1, .75, .5, 1.6, "SteelLight"), (-.35, .8, .35, 1.3, "Steelblue"), (1.05, -.3, .35, .7, "SteelLight")):
        out += [box((x, y, h / 2), (w, w, h), c)]
        out += [box((x - w * .3 + i * w * .3, y - w / 2 - .004, z * .2 + .15), (w * .16, .01, .1), "NoteY" if (i + z) % 3 else "Win") for i in range(3) for z in range(int(h / .2) - 1)]
    out += [box((-.05, -.25, .35), (1.1, .75, .7), "WallB"), box((-.05, -.25, .72), (1.2, .85, .05), "Snow")]
    out += [box((-.4 + i * .23, -.63, .3 + k * .25), (.12, .01, .14), "Win") for i in range(4) for k in range(2)]
    out += place(parasol(0, 0, "Red", .38), -.35, -.35, .74) + place(parasol(0, 0, "Gold", .38), .12, -.45, .74) + place(hut(0, 0, .34, .3, .25, "Snow", "Seat"), .3, -.05, .74)
    return out


def lodge():
    out = ground("Snow", "Rock")
    out += [cyl((-.5, .7, .75), .75, 1.5, "Rock", 0, 7), cyl((-.5, .7, 1.22), .285, .57, "Snow", 0, 7), cyl((.55, .85, .6), .65, 1.2, "RockDark", 0, 6), cyl((.55, .85, .98), .24, .45, "Snow", 0, 6)]
    out += hut(.1, -.15, .85, .6, .5, "Desk", "DeskDark", -8) + place([box((.28, .1, .85), (.1, .1, .3), "Rock")], .1, -.15, 0, -8)
    out += pine(-.75, -.2, .75, True) + pine(-1, .1, .6, True) + pine(.95, -.1, .8, True) + pine(.8, -.6, .5, True) + pine(-.5, -.75, .45, True)
    return out


def truck():
    out = ground("Grass", "Door") + [box((0, -.3, .008), (2.5, .5, .016), "Street")] + [box((x * .5, -.3, .018), (.22, .03, .006), "Snow") for x in range(-2, 3)]
    out += [box((-.1, -.05, .42), (1.05, .48, .55), "Red", bevel=.03), box((.57, -.05, .33), (.32, .46, .37), "Red", bevel=.04), box((.68, -.05, .43), (.12, .4, .15), "Win", (0, -18, 0)), box((-.1, -.05, .19), (1.1, .5, .05), "Snow")]
    out += [box((-.15, -.291, .47), (.6, .02, .24), "Bezel"), box((-.15, -.33, .34), (.64, .09, .02), "Chrome")] + awning(-.15, -.39, .63, .66, "Gold")
    out += [cyl((x, y, .13), .12, .08, "Bezel", n=12, rot=(90, 0, 0)) for x in (-.42, .5) for y in (-.28, .18)] + [cyl((x, -.325, .13), .05, .01, "Chrome", n=10, rot=(90, 0, 0)) for x in (-.42, .5)]
    out += place(whole(), -.1, -.05, .7) if False else [lathe([(.16, .7, "BunLight"), (.2, .76, "Bun"), (.2, .78, "Leaf"), (.19, .81, "BeanDark"), (.2, .85, "Bun"), (.12, .95, "Bun"), (.02, .97, "Bun")], 12, loc=(-.2, -.05, 0))]
    return out + tree(-1.05, .5, .8) + tree(-.5, .85, .65, "PlantDark") + tree(1, .55, .75) + tree(.3, .95, .6) + parasol(-.95, -.75, "Seat") + parasol(1, -.8)


def palm(x, y, h=.8, lean=12, yaw=0):
    p = [cyl((0, 0, h * (.125 + i * .25)), .035 - i * .004, h * .26, "Desk" if i % 2 else "DeskDark", n=6) for i in range(4)]
    for i in range(7):
        a = i * 360 / 7
        p += place([mesh("leaf", [(0, -.03, 0), (.2, -.075, .04), (.42, 0, -.12), (.2, .075, .04), (0, .03, 0)], [(0, 1, 2, 3, 4), (4, 3, 2, 1, 0)], ["Plant", "PlantDark"])], 0, 0, h, a)
    return place(p, x, y, 0, yaw, lean)


def island():
    out = ground("Sea", "Sea") + [lathe([(1.1, 0, "SandL"), (.95, .07, "SandL"), (.5, .12, "Grass"), (.2, .14, "Grass")], 16, .05)]
    out += place(hut(0, 0, .7, .5, .45, "Desk", "Cork", 0), .05, .1, .1) + place(awning(0, 0, 0, .66, "Seat"), .05, -.28, .5)
    out += place(palm(0, 0, .95, 10, 60), -.6, .15, .06) + place(palm(0, 0, .75, 14, -80), .7, .0, .06) + place(palm(0, 0, .65, 12, 150), -.35, .55, .08)
    out += place(parasol(0, 0, "Red", .36), -.45, -.45, .05) + place(parasol(0, 0, "Gold", .36), .45, -.5, .05)
    return out


def view(name, parts):
    """Like icon, but wide."""
    scene.render.resolution_x, scene.render.resolution_y = 640, 400
    bpy.context.view_layer.update()
    o = join("view", parts)
    centre = Vector((0, 0, .4))
    cam.location = centre + Vector((.5, -1.5, .72)).normalized() * 6
    cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()
    inv = cam.matrix_world.inverted()
    pts = [inv @ (o.matrix_world @ v.co) for v in o.data.vertices]
    x, y = [p.x for p in pts], [p.y for p in pts]
    cam.location += cam.matrix_world.to_3x3() @ Vector(((max(x) + min(x)) / 2, (max(y) + min(y)) / 2, 0))
    cam.data.ortho_scale = max(max(x) - min(x), (max(y) - min(y)) * 1.6) * 1.05
    scene.render.filepath = os.path.join(ICONS, "places", name + ".png")
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(o)


s, d = desk()
export("OfficeDesk", [join("OfficeDesk", s), join("OfficeDesk_Deco", d)])
s, d = computer()
export("Computer", [join("Computer", s), join("Computer_Deco", d)])
export("ComputerMouse", [join("ComputerMouse_Deco", mouse())])
export("CorkBoard", [join("CorkBoard_Deco", cork_board())])
export("OfficeChair", [join("OfficeChair", chair())])
s, d, w = register()
export("CashRegister", [join("CashRegister", s), join("CashRegister_Deco", d), join("Drawer_Deco", w)])

icon("money", money())
PLACES = {"old_town": old_town, "pier": pier, "rooftop": rooftop, "lodge": lodge, "truck": truck, "island": island}
for name, make in PLACES.items():
    random.seed(6)
    view(name, make())
extra = sys.argv[sys.argv.index("--") + 3:]
if extra:
    ICONS = os.path.abspath(extra[0])
    os.makedirs(ICONS, exist_ok=True)
    scene.render.resolution_x = scene.render.resolution_y = 640
    (s, d), (s2, d2) = desk(), computer()
    icon("p_office", s + d + s2 + d2 + place(mouse(), .3, -.14, .74) + place(chair(), 0, -.8, 0) + place(cork_board(), 0, .345, 1.62))
    s, d, w = register()
    icon("p_register", s + d + w)
    s, d, w = register()
    icon("p_register_open", s + d + place(w, 0, -.17, 0))
print("DONE")
