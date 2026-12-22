"""What the kitchen and the bar share: the juice machine and cups for the bar top, the order board with its cards, the pass, the bin.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_service.py -- <fbx_dir> <unused_dir>
"""
import os

_here = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_kitchen.py")
with open(_here, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nICONS = PREVIEW")[0].replace("__file__", repr(_here)), _here, "exec"))

COLORS.update(Cork="C99A63", CorkDark="B5854F", Paper="FFF8E4", Copper="D9814A", Warm="FFD98A")


def origin(o, at):
    bpy.context.scene.cursor.location = at
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return o


def juice_machine():
    """Stands on the bar top. The cup goes under the tap in front (-Y)."""
    solid = [box((0, 0, .03), (.52, .42, .06), "Red", bevel=.012), box((0, .13, .3), (.46, .15, .5), "Red", bevel=.012), box((0, -.01, .5), (.5, .4, .14), "Red", bevel=.02)]
    solid += [box((0, -.04, .575), (.44, .32, .014), "Cream")]
    deco = [box((0, -.11, .066), (.34, .19, .014), "SteelDark", bevel=.004)]
    deco += [box((x, -.11, .0745), (.012, .16, .004), "Steel") for x in (-.12, -.08, -.04, 0, .04, .08, .12)]
    deco += [cyl((0, -.11, .405), .022, .07, "Steel", n=10), cyl((0, -.11, .435), .036, .03, "SteelDark", n=10), box((0, -.225, .5), (.2, .02, .075), "Cream", bevel=.006)]
    deco += [ball((0, -.238, .5), .03, "Orange", (1, .4, 1), 2), box((.012, -.25, .533), (.03, .01, .012), "LeafDark", (0, -30, 0))]
    deco += [box((.17, -.215, .5), (.045, .02, .045), "LeafDark", bevel=.006), box((-.17, -.215, .5), (.045, .02, .045), "Gold", bevel=.006)]
    # the tank: juice inside, a lid on top, oranges waiting beside it
    deco += [lathe([(.13, .582, "Juice"), (.145, .6, "Juice"), (.15, .73, "Juice"), (.146, .734, "JuiceTop")], 16, loc=(-.05, -.03, 0)),
             lathe([(.152, .775, "Cream"), (.158, .785, "Cream"), (.12, .806, "Cream"), (.03, .812, "Cream")], 16, loc=(-.05, -.03, 0)), ball((-.05, -.03, .822), .02, "Red", sub=1)]
    for k in range(4):
        a = k * math.pi / 2 + .6
        deco.append(box((-.05 + math.cos(a) * .15, -.03 + math.sin(a) * .15, .68), (.014, .014, .2), "Steel", (0, 0, math.degrees(a))))
    deco += [ball((x, y, z), .038, "Orange", (1, 1, .94), 2) for x, y, z in ((.165, -.12, .618), (.17, -.035, .618), (.165, .05, .618), (.168, -.078, .677), (.168, .008, .677))]
    return solid, deco


def cup_tray():
    solid = [box((0, 0, .012), (.4, .34, .024), "Board", bevel=.006)]
    solid += [box((x, 0, .035), (.016, .34, .03), "BoardDark") for x in (-.2, .2)]
    deco = []
    for x, y, n in ((-.1, -.07, 4), (.09, -.08, 5), (-.09, .09, 3), (.1, .085, 2)):
        deco += [cup_shell((x, y, .025 + i * .034), "Glass", True) for i in range(n)]
    return solid, deco


def trash_bin():
    """Body and lid apart; the lid turns on the hinge at the back (+Y)."""
    body = [lathe([(.215, 0, "MetalDark"), (.22, .05, "LeafDark"), (.262, .66, "LeafDark"), (.275, .67, "MetalDark"), (.275, .7, "MetalDark"), (.235, .7, "Black"), (.2, .3, "Black")], 14)]
    body += [box((0, -.262, .4), (.15, .012, .15), "Cream", (-4, 0, 0), bevel=.004), box((0, -.235, .03), (.13, .1, .025), "Steel", bevel=.005), cyl((0, .27, .69), .02, .16, "Steel", n=8, rot=(0, 90, 0))]
    body += [box((x, -.271, .4), (.02, .008, .08), "LeafDark", (-4, 0, 0)) for x in (-.03, 0, .03)] + [box((0, -.272, .45), (.11, .008, .016), "LeafDark", (-4, 0, 0))]
    lid = [lathe([(.28, .7, "Steel"), (.28, .722, "Steel"), (.24, .765, "Steel"), (.12, .79, "Steel"), (.03, .795, "Steel")], 14), box((0, 0, .81), (.12, .025, .025), "MetalDark", bevel=.006)]
    b, l = join("Bin", body), origin(join("Lid", lid), (0, .27, .7))
    return [origin(b, (0, 0, 0)), l]


BOARD_W, BOARD_H = 2.96, 1.06


def order_board():
    """Origin in the middle, against the wall; the front is -Y."""
    w, h = BOARD_W, BOARD_H
    solid = [box((0, -.02, 0), (w, .04, h), "Cork"), box((0, -.035, h / 2 + .01), (w + .1, .07, .07), "Wood", bevel=.008), box((0, -.035, -h / 2 - .01), (w + .1, .07, .07), "Wood", bevel=.008)]
    solid += [box((s * (w / 2 + .01), -.035, 0), (.07, .07, h), "WoodDark", bevel=.008) for s in (-1, 1)]
    random.seed(12)
    deco = [box((random.uniform(-w / 2 + .1, w / 2 - .1), -.0405, random.uniform(-h / 2 + .08, h / 2 - .1)), (random.uniform(.02, .06), .002, .012), "CorkDark", (0, random.uniform(0, 180), 0)) for _ in range(60)]
    deco += [box((0, -.065, h / 2 + .03), (.86, .05, .19), "Board", (0, 1.2, 0), bevel=.01)]
    deco += [ball((x, -.095, h / 2 + .03), .014, "Steel", (1, .5, 1), 1) for x in (-.39, .39)]
    bpy.ops.object.text_add()
    o = bpy.context.object
    o.data.body, o.data.size, o.data.extrude, o.data.align_x, o.data.align_y, o.data.resolution_u, o.data.offset = "ORDERS", .15, .004, "CENTER", "CENTER", 2, .004
    o.data.materials.append(mat("Ink"))
    o.rotation_euler, o.location = (math.radians(90), math.radians(1.2), 0), (0, -.092, h / 2 + .028)
    bpy.ops.object.convert(target="MESH")
    deco.append(bpy.context.object)
    return solid, deco


def order_card():
    """A sheet of paper, .46 x .9, that curls away from the board at the bottom. Origin at the pin."""
    w, n, top = .46, 6, .03
    v, f, c = [], [], []
    for k, t in ((0, 0), (1, -.004)):
        for i in range(n + 1):
            z = top - i * (.93 - .03) / n
            y = t - .006 - .02 * max(0, (i - 3) / 3) ** 2
            v += [(-w / 2, y, z), (w / 2, y, z)]
    m = (n + 1) * 2
    for i in range(n):
        a = i * 2
        f += [(m + a, m + a + 2, m + a + 3, m + a + 1), (a, a + 1, a + 3, a + 2), (a, a + 2, m + a + 2, m + a), (a + 1, m + a + 1, m + a + 3, a + 3)]
        c += ["Paper"] * 4
    f += [(0, m, m + 1, 1), (m - 2, m - 1, 2 * m - 1, 2 * m - 2)]
    c += ["Paper"] * 2
    return [mesh("paper", v, f, c), cyl((0, -.016, .012), .006, .02, "Steel", n=6, rot=(90, 0, 0)), ball((0, -.03, .012), .017, "Red", (1, .8, 1), 2)]


def kitchen_pass():
    """Finished food waits here. The side to work from is -Y; plates and number cards are added in Unity."""
    L = 2.02
    solid = [box((0, 0, .44), (L - .06, .5, .88), "Teal"), box((0, 0, .91), (L, .62, .06), "Wood", bevel=.012)]
    solid += [box((x, -.255, .44), (.16, .02, .8), "Cream") for x in (-.8, -.4, 0, .4, .8)]
    deco = [box((0, .285, .965), (L - .04, .03, .05), "WoodDark", bevel=.005)]
    solid += [box((s * (L / 2 - .06), .24, 1.32), (.04, .04, .78), "Copper") for s in (-1, 1)] + [box((0, .24, 1.7), (L - .08, .045, .045), "Copper")]
    for x in (-.66, 0, .66):
        deco += [box((x, .1, 1.7), (.02, .3, .02), "Copper"), cyl((x, -.04, 1.64), .008, .13, "MetalDark", n=6), lathe([(.13, 1.46, "Red"), (.125, 1.475, "Red"), (.045, 1.575, "Red"), (.03, 1.59, "Red")], 12, loc=(x, -.04, 0)),
                 ball((x, -.04, 1.475), .05, "Warm", sub=2)]
    return solid, deco


def plate():
    return [lathe([(.11, 0, "Cream"), (.145, .008, "Cream"), (.15, .012, "Cream"), (.115, .007, "Cream")], 18)]


COLORS["JuiceTop"] = "FFB647"
for name, make in (("JuiceMachine", juice_machine), ("CupTray", cup_tray), ("OrderBoard", order_board), ("KitchenPass", kitchen_pass), ("PattyTable", patty_table)):
    solid, deco = make()
    export(name, [join(name, solid), join(name + "_Deco", deco)])
export("TrashBin", trash_bin())
export("OrderCard", [origin(join("OrderCard", order_card()), (0, 0, 0))])
export("PassPlate", [join("PassPlate", plate())])
print("DONE")
