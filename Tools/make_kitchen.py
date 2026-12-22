"""Everything the cooking and serving needs: burger parts, the bitten burger, the cup, the stations, table numbers and icons.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_kitchen.py -- <fbx_dir> <icon_dir>
Parts of the burger have their origin at the bottom, so they stack by adding up heights (HEIGHTS).
"""
import os

_src = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_models.py")
with open(_src, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nASSETS = {")[0], _src, "exec"))

import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from surfaces import dress  # noqa: E402

COLORS.update(BunLight="F7D79A", BunDark="C97A2C", Sesame="FFF0C4", LettuceDark="5BAA38", TomatoLight="F47A5E", Raw="E8857F", Cooked="7A4323",
              Glass="DDF1F5", Juice="FFA01F", Steel="C3CAD1", SteelDark="8B949E", Board="D9A05B", BoardDark="A96A30", Cream="FFF3D6", Gold="FFC823", Ink="4A2A16")
HEIGHTS = {"BunBottom": .048, "Patty": .04, "Cheese": .012, "Lettuce": .018, "Tomato": .02, "BunTop": .085}


def mesh(name, verts, faces, colors):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    used = list(dict.fromkeys(colors))
    for c in used:
        me.materials.append(mat(c))
    for p, c in zip(me.polygons, colors):
        p.material_index = used.index(c)
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return o


def lathe(rows, n=14, wave=0.0, loc=(0, 0, 0), bottom=None):
    """Turned shape from (radius, height, colour of the band above) rows."""
    rnd = [1 + random.uniform(-wave, wave) for _ in range(n)]
    if 4 < n < 17:       # rounder; what is uneven stays as uneven as before
        rnd = [w for a, b in zip(rnd, rnd[1:] + rnd[:1]) for w in (a, (a + b) / 2)]
        n *= 2
    v = [(loc[0] + math.cos(2 * math.pi * j / n) * r * rnd[j], loc[1] + math.sin(2 * math.pi * j / n) * r * rnd[j], loc[2] + z) for r, z, _ in rows for j in range(n)]
    f, names = [], []
    for i in range(len(rows) - 1):
        for j in range(n):
            k = (j + 1) % n
            f.append((i * n + j, i * n + k, (i + 1) * n + k, (i + 1) * n + j))
            names.append(rows[i][2])
    f += [tuple(reversed(range(n))), tuple(range(len(v) - n, len(v)))]
    return mesh("lathe", v, f, names + [bottom or rows[0][2], rows[-1][2]])


# ---------------------------------------------------------------- burger parts
def bun_bottom(z=0.0):
    return [lathe([(.106, 0, "BunDark"), (.122, .012, "Bun"), (.125, .034, "BunLight"), (.119, .048, "BunLight")], loc=(0, 0, z))]


def patty(z=0.0, color="Cooked"):
    return [lathe([(.118, 0, color), (.13, .01, color), (.131, .03, color), (.12, .04, color)], 15, .035, (0, 0, z))]


def cheese(z=0.0):
    n, h, t = 6, .108, .012
    v, f = [], []
    for k in (0, 1):
        for i in range(n + 1):
            for j in range(n + 1):
                x, y = (i / n * 2 - 1) * h, (j / n * 2 - 1) * h
                over = max(0, math.hypot(x, y) - .112)          # the corners melt down over the patty
                v.append((x, y, t * k - over * 1.05))
    s = (n + 1) ** 2
    q = lambda i, j, k: k * s + i * (n + 1) + j
    for i in range(n):
        for j in range(n):
            f += [(q(i, j, 1), q(i + 1, j, 1), q(i + 1, j + 1, 1), q(i, j + 1, 1)), (q(i, j, 0), q(i, j + 1, 0), q(i + 1, j + 1, 0), q(i + 1, j, 0))]
    for i in range(n):
        f += [(q(i, 0, 0), q(i + 1, 0, 0), q(i + 1, 0, 1), q(i, 0, 1)), (q(i + 1, n, 0), q(i, n, 0), q(i, n, 1), q(i + 1, n, 1)),
              (q(0, i + 1, 0), q(0, i, 0), q(0, i, 1), q(0, i + 1, 1)), (q(n, i, 0), q(n, i + 1, 0), q(n, i + 1, 1), q(n, i, 1))]
    o = mesh("cheese", v, f, ["Cheese"] * len(f))
    o.rotation_euler.z, o.location.z = math.radians(22), z
    return [o]


def lettuce(z=0.0):
    n = 26
    rows = [(.0, .006, 0), (.1, .006, 0), (.135, .008, .006), (.15, .004, .014)]
    v, f, c = [], [], []
    for k, t in ((0, 0), (1, .007)):
        for r, up, frill in rows[1:]:
            for j in range(n):
                a = 2 * math.pi * j / n
                v.append((math.cos(a) * r, math.sin(a) * r, up + t + (frill if j % 2 else -frill * .7)))
    ring = lambda k, r, j: (k * 3 + r) * n + j % n
    for j in range(n):
        for r in (0, 1):
            col = "LettuceDark" if j % 2 and r else "Lettuce"
            f += [(ring(1, r, j), ring(1, r + 1, j), ring(1, r + 1, j + 1), ring(1, r, j + 1)), (ring(0, r, j), ring(0, r, j + 1), ring(0, r + 1, j + 1), ring(0, r + 1, j))]
            c += [col, "LettuceDark"]
        f.append((ring(0, 2, j), ring(0, 2, j + 1), ring(1, 2, j + 1), ring(1, 2, j)))
        c.append("Lettuce")
    f += [tuple(ring(1, 0, j) for j in range(n)), tuple(ring(0, 0, j) for j in reversed(range(n)))]
    o = mesh("lettuce", v, f, c + ["Lettuce", "LettuceDark"])
    o.location.z = z
    return [o]


def tomato(z=0.0):
    out = []
    for k, (x, y) in enumerate(((-.05, .028), (.052, .03), (.0, -.054))):
        dz = z + k * .0012
        out.append(lathe([(.066, 0, "Tomato"), (.069, .009, "Tomato"), (.066, .0165, "Tomato"), (.056, .0175, "TomatoLight")], 12, 0, (x, y, dz)))
        for i in range(5):
            a = i * 2 * math.pi / 5 + k
            out.append(box((x + math.cos(a) * .032, y + math.sin(a) * .032, dz + .0178), (.026, .012, .002), "Tomato", (0, 0, math.degrees(a))))
    return out


def bun_top(z=0.0):
    out = [lathe([(.116, 0, "BunLight"), (.126, .006, "Bun"), (.129, .022, "Bun"), (.118, .047, "Bun"), (.092, .068, "BunDark"), (.05, .081, "BunDark"), (.014, .085, "BunDark")],
                 loc=(0, 0, z), bottom="BunLight")]
    random.seed(4)
    for i in range(17):
        a, r = i * 2.399, .022 + .078 * math.sqrt((i + .5) / 17)
        top = float(__import__("numpy").interp(r, [.014, .05, .092, .118], [.085, .081, .068, .047]))
        out.append(ball((math.cos(a) * r, math.sin(a) * r, z + top + .0015), .0075, "Sesame", (1.3, .75, .6), 1, (0, 0, math.degrees(a) + 40)))
    return out


PARTS = {"BunBottom": bun_bottom, "Patty": patty, "Cheese": cheese, "Lettuce": lettuce, "Tomato": tomato, "BunTop": bun_top}


def whole():
    out, z = [], 0.0
    for name, make in PARTS.items():
        random.seed(3)
        out += make(z)
        z += HEIGHTS[name]
    return out


def bitten(stage):
    """The whole burger with that many mouthfuls gone from the -Y side."""
    parts = whole()
    bites = [(-.035, -.135, .062)], [(.055, -.105, .064), (-.09, -.085, .06)], [(0, -.03, .075), (.095, -.03, .066), (-.085, -.01, .066)]
    for group in bites[:stage]:
        for i, (x, y, r) in enumerate(group):
            cut = ball((x, y, .11), r, "Bun", (1, 1, 2.6), 2, (0, 0, i * 31))
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
            for o in parts:
                m = o.modifiers.new("bite", "BOOLEAN")
                m.object, m.operation, m.solver = cut, "DIFFERENCE", "EXACT"
                bpy.ops.object.select_all(action="DESELECT")
                o.select_set(True)
                bpy.context.view_layer.objects.active = o
                bpy.ops.object.convert(target="MESH")
            bpy.data.objects.remove(cut)
            parts = [o for o in parts if len(o.data.polygons)]
    return parts


# ---------------------------------------------------------------- cup and stations
def cup_shell(loc=(0, 0, 0), color="Glass", over=False):
    rows = [(.05, 0, color), (.0535, .012, color), (.0735, .19, color), (.0765, .198, color), (.073, .204, color), (.0695, .198, color), (.049, .014, color)]
    if over:
        rows = [(r, .204 - z, c) for r, z, c in rows[:5]][::-1]
    return lathe(rows, 14, loc=loc)


def rounded_tray(x, y, z, w, d, h, color="Steel"):
    t = .012
    return [box((x, y, z + t / 2), (w, d, t), color), box((x - w / 2 + t / 2, y, z + h / 2), (t, d, h), color), box((x + w / 2 - t / 2, y, z + h / 2), (t, d, h), color),
            box((x, y - d / 2 + t / 2, z + h / 2), (w, t, h), color), box((x, y + d / 2 - t / 2, z + h / 2), (w, t, h), color)]


def place(parts, x, y, z, yaw=0, tilt=0):
    from mathutils import Matrix
    bpy.context.view_layer.update()
    m = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(tilt), 4, "X")
    for o in parts:
        o.matrix_world = m @ o.matrix_world
    return parts


BINS = (("BunBottom", -.52), ("Cheese", -.26), ("Lettuce", 0), ("Tomato", .26), ("BunTop", .52))


def burger_station():
    """Same size and place as the old assembly table; the front half is free for work."""
    solid = [box((0, 0, .45), (1.3, .75, .9), "Wood"), box((0, 0, .93), (1.35, .8, .06), "Cream", bevel=.008)]
    solid += [box((x, -.378, .45), (.018, .012, .86), "WoodDark") for x in (-.43, 0, .43)]
    solid += [box((x, -.39, .62), (.14, .02, .025), "SteelDark") for x in (-.53, -.1, .1, .53)]
    deco = []
    for name, x in BINS:
        solid += rounded_tray(x, .235, .96, .25, .28, .06)
        for i in range(4):
            random.seed(i + 5)
            spread = {"BunBottom": .02, "BunTop": .02}.get(name, .012)
            px, py = x + random.uniform(-spread, spread), .235 + random.uniform(-spread, spread)
            lift = {"BunBottom": .05, "BunTop": .0, "Cheese": .014, "Lettuce": .018, "Tomato": .02}[name]
            if name == "BunTop" and i:
                continue
            if name == "BunBottom" and i > 1:
                continue
            deco += place(PARTS[name](), px, py, .974 + i * lift, random.uniform(0, 360), random.uniform(-3, 3) if i else 0)
    solid += [cyl((0, -.17, .967), .2, .014, "Board", n=18), cyl((.43, -.18, .966), .155, .012, "Cream", .165, 18)]
    deco += [cyl((0, -.17, .9745), .165, .002, "BoardDark", n=18), cyl((0, -.17, .9755), .158, .002, "Board", n=18), cyl((.43, -.18, .9725), .125, .002, "SteelDark", n=18)]
    return solid, deco


def patty_table():
    """Between the grill and the burger table: raw meat at the back, a board for what is done."""
    solid = [box((0, 0, .9), (.64, .75, .06), "Steel", bevel=.006), box((0, 0, .3), (.56, .62, .03), "SteelDark")]
    solid += [box((x, y, .44), (.045, .045, .88), "SteelDark") for x in (-.28, .28) for y in (-.33, .33)]
    solid += rounded_tray(0, .19, .93, .54, .3, .07)
    solid += [box((0, -.17, .938), (.56, .32, .016), "Board", bevel=.004)]
    deco = []
    random.seed(8)
    for layer in range(2):
        for x in (-.13, .13):
            deco += place(patty(0, "Raw"), x + random.uniform(-.01, .01), .19, .943 + layer * .041, random.uniform(0, 360))
    deco += [cyl((x, .05, .36 + .06), .09, .2, c, n=10) for x, c in ((-.15, "Cream"), (.1, "Red"))]
    for x in (-.135, .135):         # where the two stacks go
        deco += [cyl((x, -.17, .9465), .134, .002, "BoardDark", n=20), cyl((x, -.17, .9475), .126, .002, "Board", n=20)]
    return solid, deco


def cup_stand():
    solid = [box((0, 0, .45), (.3, .5, .9), "Teal"), box((0, 0, .92), (.33, .54, .04), "Cream", bevel=.006)]
    deco = []
    for x, y, n in ((-.075, -.1, 4), (.075, -.06, 5), (0, .09, 3)):
        deco += [cup_shell((x, y, .94 + i * .034), "Glass", True) for i in range(n)]
    return solid, deco


def numbers():
    """One little wooden stand per table, the number on both faces."""
    out = []
    for n in range(1, 18):
        p = [box((0, 0, .012), (.12, .07, .024), "BoardDark", bevel=.004), box((0, 0, .075), (.125, .016, .115), "Board", bevel=.004),
             box((0, 0, .134), (.135, .022, .014), "BoardDark")]
        for flip in (0, 180):
            bpy.ops.object.text_add()
            o = bpy.context.object
            o.data.body, o.data.size, o.data.extrude, o.data.align_x, o.data.align_y = str(n), .105, .003, "CENTER", "CENTER"
            o.data.resolution_u = 2
            o.data.offset = .0035
            o.data.materials.append(mat("Ink"))
            o.rotation_euler = (math.radians(90), 0, math.radians(flip))
            o.location = (0, -.0085 if not flip else .0085, .075)
            bpy.ops.object.convert(target="MESH")
            p.append(bpy.context.object)
        out.append(join(f"Number{n}", p))
    return out


def gate_sign():
    """Hangs from the rope across the entrance. Origin at the top, where it hangs."""
    def board(word, color, name):
        p = [box((0, 0, -.14 - k * .085), (.66 - .03 * k, .03, .082), c, bevel=.006) for k, c in enumerate(("Board", "Wood", "Board"))]
        p += [box((x, 0, -.06), (.012, .012, .14), "Blue") for x in (-.24, .24)]
        for flip in (0, 180):
            bpy.ops.object.text_add()
            o = bpy.context.object
            o.data.body, o.data.size, o.data.extrude, o.data.align_x, o.data.align_y = word, .15, .004, "CENTER", "CENTER"
            o.data.resolution_u, o.data.offset = 2, .004
            o.data.materials.append(mat(color))
            o.rotation_euler = (math.radians(90), 0, math.radians(flip))
            o.location = (0, -.018 if not flip else .018, -.225)
            bpy.ops.object.convert(target="MESH")
            p.append(bpy.context.object)
        return join(name, p)
    return [board("CLOSED", "Red", "SignClosed"), board("OPEN", "LeafDark", "SignOpen")]


# ---------------------------------------------------------------- export
def export(name, objs):
    dress(objs, green=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE", bake_anim=False)
    print(f"MODEL {name}: {len(objs)} objects, {sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)} tris")
    for o in objs:
        o.hide_render = True
        o.hide_viewport = True


ICONS = PREVIEW
os.makedirs(ICONS, exist_ok=True)
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples, scene.cycles.device = 48, "CPU"
scene.render.threads_mode, scene.render.threads = "FIXED", 8
scene.render.film_transparent = True
scene.view_settings.view_transform = "Standard"
scene.render.resolution_x = scene.render.resolution_y = 256
scene.render.image_settings.file_format, scene.render.image_settings.color_mode = "PNG", "RGBA"
world = bpy.data.worlds.new("World")
scene.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value, bg.inputs[1].default_value = (1, .95, .88, 1), .75
bpy.ops.object.light_add(type="SUN", rotation=(math.radians(38), 0, math.radians(-35)))
bpy.context.object.data.energy = 3.2
bpy.ops.object.camera_add()
cam = bpy.context.object
cam.data.type = "ORTHO"
scene.camera = cam


def icon(name, parts):
    bpy.context.view_layer.update()
    o = join("icon", parts)
    corners = [o.matrix_world @ Vector(c) for c in o.bound_box]
    centre = sum(corners, Vector()) / 8
    cam.location = centre + Vector((.45, -1.3, .62)).normalized() * 3
    cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()
    inv = cam.matrix_world.inverted()
    pts = [inv @ (o.matrix_world @ v.co) for v in o.data.vertices]
    x, y = [p.x for p in pts], [p.y for p in pts]
    cam.location += cam.matrix_world.to_3x3() @ Vector(((max(x) + min(x)) / 2, (max(y) + min(y)) / 2, 0))
    cam.data.ortho_scale = max(max(x) - min(x), max(y) - min(y)) * 1.06
    scene.render.filepath = os.path.join(ICONS, name + ".png")
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(o)


for name, make in PARTS.items():
    random.seed(3)
    export("Part" + name, [join("Part" + name, make())])
export("ClassicBurger", [join(f"Bite{k}", bitten(k)) for k in range(4)])
export("Cup", [join("Cup", [cup_shell()])])
for name, make in (("BurgerStation", burger_station), ("PattyTable", patty_table), ("CupStand", cup_stand)):
    solid, deco = make()
    export(name, [join(name, solid), join(name + "_Deco", deco)])
export("TableNumbers", numbers())
export("GateSign", gate_sign())

icon("burger", whole())
icon("juice", [cup_shell(color="Glass"), lathe([(.0565, .016, "Juice"), (.0742, .172, "Juice")], 14), cyl((.02, 0, .2), .008, .2, "Red", n=6, rot=(0, 14, 0))])
for name, make in PARTS.items():
    random.seed(3)
    icon("part_" + name.lower(), make())
icon("patty_raw", patty(0, "Raw"))
print("DONE")
