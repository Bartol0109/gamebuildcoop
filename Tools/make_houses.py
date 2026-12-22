"""The houses of both big islands and the fishing islet: HouseA to HouseG.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_houses.py -- <fbx_dir>
Made with the pieces of make_map.py. Front doors look to +Y, which is the direction an object faces in Unity.
The scenes put their own plaster on the first colour of the walls and on the fourth of the _Deco part (the chimney): keep that order.
Behind the front door is a small room, and the leaf of that door is a part of its own (_Door): Scripts/World/HouseDoor.cs opens it.
"""
import os

_here = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_map.py")
with open(_here, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nland()\nbuilding()")[0].replace("__file__", repr(_here)), _here, "exec"))
import surfaces  # noqa: E402

COLORS.update(SeaWall="A9D3DF", Pane="5E97AD", PaneLight="A8D3DF", Drape="F2BE8C", Trim="FBF7EC", Lamp="FFDF9A", Brass="D9A63A",
              Green="4E947C", GreenDeep="35705D", Navy="3E72AE", NavyDeep="2A5285", Berry="A85A72", BerryDeep="7C3F53", Aqua="35A39A", AquaDeep="237A74",
              DoorBrown="8A5530", DoorBrownDeep="6B3F22", DoorTeal="3A8C8C", DoorTealDeep="276868", DoorRed="B4513F", DoorRedDeep="8A3A2D")
for kind, names in {"paint": "SeaWall Green GreenDeep Navy NavyDeep Berry BerryDeep Aqua AquaDeep DoorTeal DoorTealDeep DoorRed DoorRedDeep",
                    "wood": "DoorBrown DoorBrownDeep", "cloth": "Drape", "china": "Trim"}.items():
    for n in names.split():
        surfaces.KIND.setdefault(n, kind)


def house(wall, shutter, door, w=8.0, dp=7.0, floors=2, stone=False, seed=5):
    pick = random.Random(seed)

    def make(s, d, leaf_of):
        h = 2.7 * floors - .1
        chimney = "Stone1" if stone else wall
        F, RW, RD, RT, DW, DT, body = dp / 2, 1.0, 2.3, 2.32, .47, 2.25, "Mortar" if stone else wall      # half the depth; the room behind the door; the hole for the door

        def part(to, x0, x1, y0, y1, z0, z1, c):
            to.box(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), c)
        for k in (-1, 1):
            part(s, *sorted((k * w / 2, k * RW)), -F, F, 0, h, body)
            part(s, *sorted((k * RW, k * DW)), F - .14, F, 0, RT, body)
        part(s, -RW, RW, -F, F - RD, 0, h, body)
        part(s, -RW, RW, F - RD, F, RT, h, body)
        part(s, -DW, DW, F - .14, F, DT, RT, body)
        part(s, -RW, RW, F - RD, F - .14, 0, .2, "Wood")
        part(s, -DW, DW, F - .14, F, 0, .2, "Wood")

        def belt(out, z0, z1, gap, c):
            """Round the house, but not across its doors."""
            for k in (-1, 1):
                part(d, *sorted((k * (w / 2 - .1), k * (w / 2 + out))), -F + .1, F - .1, z0, z1, c)
                part(d, *sorted((k * gap, k * (w / 2 + out))), F - .1, F + out, z0, z1, c)
                if w >= 6.6:
                    part(d, *sorted((k * gap, k * (w / 2 + out))), -F - out, -F + .1, z0, z1, c)
            if w < 6.6:
                part(d, -w / 2 - out, w / 2 + out, -F - out, -F + .1, z0, z1, c)
        belt(.07, 0, .4, DW, "Stone2")
        # ---- the tiled roof, step by step
        ax, ay = w / 2 + .45, dp / 2 + .45
        m = min(ax, ay)
        sq = ((-1, -1), (1, -1), (1, 1), (-1, 1))
        ring = [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)] + [(4 + i, 4 + (i + 1) % 4, 8 + (i + 1) % 4, 8 + i) for i in range(4)]
        for k in range(7):
            i0, i1 = m * k / 7, m * (k + 1) / 7
            z0, z1 = h + .05 + 1.9 * k / 7, h + .05 + 1.9 * (k + 1) / 7      # just over the smooth roof below, so that the rows show
            lx, ly, tx, ty = ax - i0 + .015, ay - i0 + .015, max(.02, ax - .05 - i1), max(.02, ay - .05 - i1)
            d.add([(a * lx, b * ly, z0 - .08) for a, b in sq] + [(a * lx, b * ly, z0) for a, b in sq] + [(a * tx, b * ty, z1) for a, b in sq],
                  [(3, 2, 1, 0), (8, 9, 10, 11)] + ring, "Tile1" if k % 2 else "Tile2")
        # one smooth closed roof for the colliders, flush with the outer edges of the tiles: balls roll off it instead of the tile steps
        rx, ry = max(.02, ax - .05 - m), max(.02, ay - .05 - m)
        s.add([(a * ax, b * ay, h - .08) for a, b in sq] + [(a * ax, b * ay, h) for a, b in sq] + [(a * rx, b * ry, h + 1.9) for a, b in sq], [(3, 2, 1, 0), (8, 9, 10, 11)] + ring, "Tile2")
        cx, cy = w * .24, -dp * .12
        s.box((cx, cy, h + 1.35), (.55, .55, 1.7), chimney)
        d.box((cx, cy, h + 1.355), (.57, .57, 1.7), chimney)
        d.box((cx, cy, h + 2.24), (.74, .74, .09), "Tile2")
        for x in (-.2, .2):
            d.box((cx + x, cy, h + 2.37), (.1, .5, .17), chimney)
        d.box((cx, cy, h + 2.49), (.66, .66, .07), "Tile1")
        # ---- a ledge on the plinth and a board under the eaves
        belt(.1, .4, .46, .6, "Stone1")
        d.box((0, 0, h - .17), (w + .13, dp + .13, .18), "Trim")

        # ---- in the little room: a rug, a table with a plant, a picture
        part(d, -.5, .5, F - 1.85, F - .6, .195, .215, shutter)
        part(d, -.42, .42, F - 1.77, F - .68, .2, .22, "Drape")
        back = F - RD
        part(d, -.45, .45, back, back + .3, .86, .92, "WoodDark")
        for k in (-1, 1):
            part(d, *sorted((k * .42, k * .36)), back + .03, back + .27, .2, .86, "WoodDark")
        d.cyl((.2, back + .15, .99), .06, .14, "Tile1", r2=.085)
        for i in range(5):
            d.ball((.2 + pick.uniform(-.07, .07), back + .16 + pick.uniform(-.04, .05), 1.14 + pick.uniform(-.03, .1)), pick.uniform(.06, .085), "Hedge" if i % 2 else "Leaf")
        part(d, -.42, .02, back, back + .03, 1.3, 1.78, "WoodDark")
        part(d, -.37, -.03, back, back + .04, 1.35, 1.73, "PaneLight")
        part(d, -.37, -.03, back, back + .045, 1.35, 1.5, "Hedge")

        for face in range(4):
            turn = Matrix.Rotation(math.radians(90 * face), 4, "Z")
            half, width = (dp / 2, w) if face % 2 == 0 else (w / 2, dp)
            small = width < 6.6
            if stone:
                d.T = turn
                d.stones((width / 2, half, .46), (-1, 0, 0), (0, 0, 1), width, h - .72, .72)
            off = .035 if stone else 0          # the stones stand out of the wall
            at = lambda x, z: turn @ Matrix.Translation((x, half + off, z))

            def window(x, z, flowers=False):
                W, H, leaf = (.8, 1.16, .4) if small else (.88, 1.2, .43)
                d.T = at(x, z)
                box = lambda bx, bz, bw, bh, o0, o1, c: d.box((bx, (o0 + o1) / 2, bz), (bw, o1 - o0, bh), c)
                box(0, 0, W, H, -.05, .015, "Pane")
                for k in (-1, 1):           # curtains, tied to the side
                    t, b, y0, y1 = W * .34, W * .13, .01, .03
                    out = [(k * W / 2, H / 2), (k * (W / 2 - t), H / 2), (k * (W / 2 - b), -H * .12), (k * (W / 2 - b * 1.7), -H / 2), (k * W / 2, -H / 2)]
                    d.add([(p, y0, q) for p, q in out] + [(p, y1, q) for p, q in out], [(0, 1, 2, 3, 4), (9, 8, 7, 6, 5)] + [(i, (i + 1) % 5, 5 + (i + 1) % 5, 5 + i) for i in range(5)], "Drape")
                # the light on the glass
                d.add([(p, y, q) for y in (.012, .02) for p, q in ((-.13, -.2), (-.03, -.2), (.13, .1), (.03, .1))], [(3, 2, 1, 0), (4, 5, 6, 7)] + [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)], "PaneLight")
                box(0, 0, .045, H, .0, .055, "Trim")
                box(0, H * .17, W, .04, .0, .05, "Trim")
                f = .085
                for k in (-1, 1):
                    box(k * (W + f) / 2, 0, f, H, -.05, .085, "Trim")
                box(0, (H + f) / 2, W + 2 * f, f, -.05, .085, "Trim")
                box(0, H / 2 + f + .035, W + 2 * f + .12, .07, -.05, .125, "Stone1")
                box(0, -H / 2 - .04, W + 2 * f + .14, .08, -.05, .17, "Stone1")
                box(0, -H / 2 - .1, W + 2 * f - .02, .05, -.05, .09, "Stone1")
                # shutters: a frame with slanting slats, not quite flat on the wall
                L, deep = H + .06, shutter + "Deep"
                for k in (-1, 1):
                    d.T = at(x + k * (W / 2 + f + .012), z) @ Matrix.Translation((0, .035, 0)) @ Matrix.Rotation(math.radians(k * pick.uniform(7, 13)), 4, "Z")
                    mid = k * leaf / 2
                    d.box((mid, .004, 0), (leaf - .03, .012, L - .03), deep)
                    for e in (k * .028, k * (leaf - .028)):
                        d.box((e, .022, 0), (.056, .044, L), shutter)
                    for e in (L / 2 - .04, -.03, -L / 2 + .045):
                        d.box((mid, .021, e), (leaf - .11, .04, .08 if e < 0 or e > .1 else .07), shutter)
                    for lo, hi in ((-L / 2 + .085, -.065), (.005, L / 2 - .08)):
                        n = 4
                        for i in range(n):
                            d.box((mid, .02, lo + (hi - lo) * (i + .5) / n), (leaf - .11, .012, (hi - lo) / n * .94), shutter, (-20, 0, 0))
                    for e in (-L * .33, L * .33):
                        d.box((k * .05, .05, e), (.12, .012, .035), "MetalDark")
                if flowers:
                    d.T = at(x, z)
                    box(0, -H / 2 - .19, W + .1, .2, .02, .27, "WoodDark")
                    box(0, -H / 2 - .1, W + .14, .04, .01, .29, "Wood")
                    for i in range(7):
                        u = -W / 2 + .02 + i * (W - .04) / 6
                        d.ball((u, .15 + pick.uniform(-.03, .03), -H / 2 - .03 + pick.uniform(0, .03)), pick.uniform(.085, .115), "Hedge" if i % 2 else "Leaf")
                        d.ball((u + pick.uniform(-.05, .05), .2 + pick.uniform(-.02, .05), -H / 2 + .045 + pick.uniform(-.02, .05)), pick.uniform(.038, .055), pick.choice(("Pink", "Pink", "Red", "Yellow")))

            def front_door(leaf, knob=1):
                """Planks in a frame, with a small window to look out of. Stands on the step, .2 above the ground."""
                W, z0, H = .93, .21, 2.035
                leaf.T = d.T = at(0, 0)
                box = lambda bx, z, bw, bh, o0, o1, c: leaf.box((bx, (o0 + o1) / 2, z), (bw, o1 - o0, bh), c)
                deep = door + "Deep"
                box(0, z0 + H / 2, W, H, -.05, .03, deep)
                for i in range(5):
                    box(-W / 2 + W * (i + .5) / 5, z0 + H / 2, W / 5 - .016, H - .02, .0, .05, door)
                for z in (z0 + .3, z0 + 1.12):
                    box(0, z, W - .04, .13, .03, .075, deep)
                box(0, z0 + 1.6, .5, .5, .03, .08, "Trim")
                box(0, z0 + 1.6, .38, .38, .03, .09, "Pane")
                box(0, z0 + 1.6, .035, .4, .03, .1, "Trim")
                box(0, z0 + 1.6, .4, .035, .03, .099, "Trim")
                box(knob * .37, z0 + 1.0, .07, .2, .03, .085, "Brass")
                leaf.ball((knob * .37, .13, z0 + 1.02), .042, "Brass")
                if leaf is not d:
                    leaf.T = Matrix()
                W, z0, H, f = .94, .2, 2.05, .13
                box = lambda bx, z, bw, bh, o0, o1, c: d.box((bx, (o0 + o1) / 2, z), (bw, o1 - o0, bh), c)
                for k in (-1, 1):
                    box(k * (W + f) / 2, z0 + H / 2 - .1, f, H + .2, -.05, .12, "Trim")
                    box(k * (W + f) / 2, z0 + .1, f + .04, .24, -.05, .15, "Stone1")
                box(0, z0 + H + f / 2, W + 2 * f, f, -.05, .12, "Trim")
                box(0, z0 + H + f + .04, W + 2 * f + .14, .08, -.05, .17, "Stone1")
                box(0, z0 + .012, W, .03, .055, .16, "Stone1")

            def lantern(x, z):
                d.T = at(x, z)
                d.box((0, .03, .02), (.09, .1, .22), "MetalDark")
                d.box((0, .1, .13), (.03, .14, .03), "MetalDark")
                d.box((0, .16, 0), (.11, .11, .17), "Lamp")
                d.box((0, .16, .1), (.17, .17, .04), "MetalDark")
                d.box((0, .16, -.1), (.14, .14, .03), "MetalDark")

            def balcony_door(z0):
                d.T = at(0, 0)
                box = lambda bx, z, bw, bh, o0, o1, c: d.box((bx, (o0 + o1) / 2, z), (bw, o1 - o0, bh), c)
                W, H, f = 1.1, 2.0, .09
                for k in (-1, 1):
                    box(k * W / 4, z0 + H / 2, W / 2 - .01, H, -.05, .03, "Trim")
                    box(k * W / 4, z0 + H * .6, W / 2 - .15, H * .68, .0, .04, "Pane")
                    box(k * W / 4, z0 + H * .6, W / 2 - .14, .035, .0, .055, "Trim")
                    box(k * W / 4, z0 + H * .13, W / 2 - .16, H * .14, .0, .045, "Stone1")
                    box(k * (W + f) / 2, z0 + H / 2, f, H, -.05, .1, "Trim")
                    d.ball((k * .05, .065, z0 + H * .47), .026, "Brass")
                box(0, z0 + H + f / 2, W + 2 * f, f, -.05, .1, "Trim")
                box(0, z0 + H + f + .035, W + 2 * f + .14, .07, -.05, .15, "Stone1")

            # ---- what is where. A window with its shutters reaches about .95 to each side: well away from the door and the corners
            doors = face == 0 or face == 2 and not small
            xs = [-width * .325, width * .325] if doors else [-width * .24, width * .24] if small else [-width * .32, 0, width * .32]
            for level in range(floors):
                z = 1.55 + 2.65 * level
                for x in xs:
                    window(x, z, flowers=face == 0 and (level == 0 or floors == 1))
                if not doors:
                    continue
                if level == 0:
                    front_door(leaf_of if face == 0 else d)
                    lantern(-.86, 1.95 if floors > 1 else 1.62)
                elif face == 0:
                    balcony_door(2.8)
                else:
                    window(0, z)
            d.T = s.T = turn
            if doors:
                s.box((0, half + .35, .1), (1.7, .7, .2), "Paving")
                s.box((0, half + .55, .05), (2.1, 1.1, .1), "Paving")
            if face == 0 and floors > 1:      # balcony over the door
                d.box((0, half + .55, 2.72), (2.7, 1.1, .14), "Trim")
                d.box((0, half + .57, 2.655), (2.56, 1.0, .06), "Stone1")
                for x in (-1.1, 1.1):         # on two stone brackets
                    d.add([(x + e, half + q, p) for e in (-.08, .08) for q, p in ((-.02, 2.66), (.75, 2.66), (.75, 2.56), (.12, 2.2), (-.02, 2.2))],
                          [(0, 1, 2, 3, 4), (9, 8, 7, 6, 5)] + [(i, (i + 1) % 5, 5 + (i + 1) % 5, 5 + i) for i in range(5)], "Stone1")
                for x in [-1.3 + i * .2 for i in range(14)]:
                    d.box((x, half + 1.05, 3.2), (.035, .035, .85), "MetalDark")
                for x in (-1.3, 1.3):
                    for y in (.1, .33, .56, .8):
                        d.box((x, half + y, 3.2), (.035, .035, .85), "MetalDark")
                    d.box((x, half + .5, 3.64), (.06, 1.02, .05), "MetalDark")
                d.box((0, half + 1.05, 3.64), (2.66, .07, .052), "MetalDark")
                for x in (-.9, -.3, .3, .9):
                    d.box((x, half + 1.16, 3.1), (.44, .16, .16), "Tile1")
                    for i in range(6):
                        d.ball((x + pick.uniform(-.18, .18), half + 1.16 + pick.uniform(-.04, .06), 3.2 + pick.uniform(0, .1)), pick.uniform(.05, .085), ("Pink", "Leaf", "Red", "Hedge", "Pink", "Leaf")[i])
            elif face == 0:                   # a porch: two posts, a beam, rafters and three rows of tiles
                px, py, slope = 1.02, half + 1.12, math.radians(15)
                for x in (-px, px):
                    s.box((x, py, 1.1), (.13, .13, 2.2), "WoodDark")
                    d.box((x, py, .1), (.24, .24, .22), "Stone1")
                    d.box((x, py, 2.13), (.2, .2, .05), "WoodDark")
                    k = math.copysign(1, x)          # a brace from the post up to the beam
                    d.add([(x - k * q, py + e, p) for e in (-.035, .035) for q, p in ((.04, 1.72), (.04, 1.82), (.4, 2.18), (.5, 2.18))],
                          [(0, 1, 2, 3), (7, 6, 5, 4)] + [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)], "Wood")
                d.box((0, py, 2.22), (2 * px + .5, .14, .14), "Wood")
                tilt = lambda y: 2.33 + (py - y) * math.tan(slope)      # the underside of the roof
                for x in (-1.12, -.56, 0, .56, 1.12):
                    my = half + .66
                    d.box((x, my, tilt(my) - .02), (.08, 1.36, .09), "WoodDark", (-15, 0, 0))
                for k in range(3):
                    y = half + 1.22 - k * .46
                    d.box((0, y, tilt(y) + .065 + (0 if k % 2 else .012)), (2.72, .52, .07), "Tile1" if k % 2 else "Tile2", (-15 + 3, 0, 0))
            d.T = s.T = Matrix()
    return make


ALL = {
    "HouseA": (house("PlasterIn", "Green", "DoorBrown"), "PlasterIn"),
    "HouseB": (house("Plaster", "Navy", "DoorTeal", seed=6), "Plaster"),
    "HouseC": (house("Lemon", "Green", "DoorRed", 6, 5.5, 1, seed=7), "Lemon"),
    "HouseD": (house("Rose", "Berry", "DoorBrown", seed=8), "Rose"),
    "HouseE": (house("Stone1", "Navy", "DoorBrown", 8, 6.6, 2, True, seed=9), ""),
    "HouseF": (house("SeaWall", "Navy", "DoorBrown", 6, 5.5, 1, seed=10), ""),
    "HouseG": (house("PlasterIn", "Aqua", "DoorTeal", 5.6, 5.2, 1, seed=11), "PlasterIn"),
}
_dress = dress
dress = lambda objs, skip, edge, green: _dress(objs, skip, edge=0, green=False)      # many small boards: their edges stay as they are
for name, (make, own) in ALL.items():
    WORN[name] = (own,)
    a, b, c = Shape(), Shape(), Shape()
    make(a, b, c)
    export(name, a, b, c)
print("DONE")
