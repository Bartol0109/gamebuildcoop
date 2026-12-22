"""Builds every low-poly model, exports one FBX each, and renders a contact sheet.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_models.py -- <fbx_dir> <preview.png>
Units are metres. Characters live in make_characters.py.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from surfaces import dress  # noqa: E402

OUT, PREVIEW = [os.path.abspath(p) for p in sys.argv[sys.argv.index("--") + 1:][:2]]
os.makedirs(OUT, exist_ok=True)
os.makedirs(os.path.dirname(PREVIEW), exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
random.seed(7)

COLORS = {
    "Skin": "F2B48C", "SkinTan": "B97A50", "SkinDark": "7A4B32", "SkinBurnt": "F0705A",
    "White": "F7F3E8", "Black": "2A2A33", "Red": "E5484D", "Yellow": "FFC83D",
    "Teal": "2BB3A3", "Blue": "3E7BD6", "Pink": "FF7FA8", "Orange": "FF8C3B",
    "Wood": "B9794A", "WoodDark": "7C4C2E", "Straw": "E0B860", "Leaf": "4FB05A",
    "LeafDark": "35894A", "Metal": "AEB8C2", "MetalDark": "5B6570", "Bun": "E39A45",
    "Patty": "6B3A22", "Lettuce": "7CCB4B", "Cheese": "FFB82E", "Tomato": "E0402F",
    "Rock": "8F8A86", "Hair": "4A2C1A", "HairBlond": "E8B84A", "Ember": "FF5A1F",
}
MATS = {}


def mat(name):
    if name not in MATS:
        rgb = [int(COLORS[name][i:i + 2], 16) / 255 for i in (0, 2, 4)]
        lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb]
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        m.diffuse_color = (*lin, 1)
        shader = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        shader.inputs["Base Color"].default_value = (*lin, 1)
        shader.inputs["Roughness"].default_value = 0.85
        MATS[name] = m
    return MATS[name]


def finish(color, rot=(0, 0, 0), scale=None):
    o = bpy.context.object
    if scale:
        o.scale = scale
    o.rotation_euler = [math.radians(a) for a in rot]
    o.data.materials.clear()
    o.data.materials.append(mat(color))
    return o


def box(loc, size, color, rot=(0, 0, 0), bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = finish(color, rot, size)
    if bevel:
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        b = o.modifiers.new("Bevel", "BEVEL")
        b.width, b.segments = bevel, 1
    return o


def cyl(loc, r, h, color, r2=None, n=8, rot=(0, 0, 0)):
    n = n * 2 if 4 < n < 13 else n
    bpy.ops.mesh.primitive_cone_add(vertices=n, radius1=r, radius2=r if r2 is None else r2,
                                    depth=h, location=loc)
    return finish(color, rot)


def ball(loc, r, color, scale=(1, 1, 1), sub=2, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=r, location=loc)
    return finish(color, rot, scale)


def join(name, parts, origin=(0, 0, 0)):
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.convert(target="MESH")
    if len(parts) > 1:
        bpy.ops.object.join()
    o = bpy.context.object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.context.scene.cursor.location = origin
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    o.name = o.data.name = name
    return o


# ---------------------------------------------------------------- food
def bun_stack(z=0.0, s=1.0):
    return [cyl((0, 0, z + 0.03 * s), 0.15 * s, 0.06 * s, "Bun", n=10),
            cyl((0, 0, z + 0.08 * s), 0.165 * s, 0.05 * s, "Patty", n=10),
            box((0, 0, z + 0.112 * s), (0.27 * s, 0.27 * s, 0.015 * s), "Cheese", (0, 0, 20)),
            cyl((0, 0, z + 0.13 * s), 0.18 * s, 0.025 * s, "Lettuce", n=7),
            cyl((0, 0, z + 0.153 * s), 0.14 * s, 0.025 * s, "Tomato", n=10),
            ball((0, 0, z + 0.165 * s), 0.16 * s, "Bun", (1, 1, 0.62))]


def fries():
    p = [cyl((0, 0, 0.09), 0.07, 0.18, "Red", 0.11, 4, (0, 0, 45))]
    for i in range(12):
        p.append(box((random.uniform(-0.055, 0.055), random.uniform(-0.055, 0.055),
                      0.2 + random.uniform(0, 0.05)), (0.022, 0.022, 0.16), "Yellow",
                     (random.uniform(-12, 12), random.uniform(-12, 12), 0)))
    return p


def cola():
    return [cyl((0, 0, 0.12), 0.065, 0.24, "Red", 0.09, 10), cyl((0, 0, 0.135), 0.08, 0.06, "White", 0.086, 10),
            cyl((0, 0, 0.25), 0.098, 0.025, "White", n=10),
            cyl((0.02, 0, 0.33), 0.012, 0.18, "Yellow", n=6, rot=(0, 12, 0))]


# ---------------------------------------------------------------- furniture and kitchen
def table():
    return [cyl((0, 0, 0.74), 0.62, 0.07, "Wood", n=10), cyl((0, 0, 0.785), 0.5, 0.02, "Yellow", n=10),
            cyl((0, 0, 0.37), 0.08, 0.7, "WoodDark"), cyl((0, 0, 0.03), 0.32, 0.06, "WoodDark", 0.25)]


def stool():
    p = [cyl((0, 0, 0.46), 0.22, 0.08, "Teal", n=10)]
    for a in (45, 135, 225, 315):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        p.append(cyl((c * 0.15, s * 0.15, 0.21), 0.03, 0.43, "WoodDark", n=6))
    return p


def umbrella():
    p = [cyl((0, 0, 1.3), 0.04, 2.6, "White")]
    n = 10
    for i in range(n):
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        me = bpy.data.meshes.new("seg")
        tip, v1, v2 = (0, 0, 2.75), (1.5 * math.cos(a), 1.5 * math.sin(a), 2.1), (1.5 * math.cos(b), 1.5 * math.sin(b), 2.1)
        low = (0, 0, 2.66)
        me.from_pydata([tip, v1, v2, low], [], [(0, 1, 2), (3, 2, 1), (0, 2, 3), (0, 3, 1)])
        me.materials.append(mat("Red" if i % 2 else "White"))
        o = bpy.data.objects.new("seg", me)
        bpy.context.collection.objects.link(o)
        p.append(o)
    return p + [ball((0, 0, 2.78), 0.06, "Yellow", sub=1)]


def counter():
    p = [box((0, 0, 0.45), (2, 0.7, 0.9), "Teal"), box((0, 0, 0.95), (2.1, 0.85, 0.1), "Wood", bevel=0.02)]
    p += [box((x, -0.36, 0.45), (0.18, 0.04, 0.8), "White") for x in (-0.8, -0.4, 0, 0.4, 0.8)]
    return p


def grill():
    p = [box((0, 0, 0.45), (1.3, 0.75, 0.9), "MetalDark", bevel=0.03), box((0, 0, 0.91), (1.15, 0.6, 0.04), "Ember")]
    p += [box((-0.5 + i * 0.125, 0, 0.95), (0.035, 0.62, 0.03), "Black") for i in range(9)]
    p += [cyl((x, -0.39, 0.7), 0.05, 0.05, "Red", rot=(90, 0, 0)) for x in (-0.4, 0, 0.4)]
    return p + [box((0, 0.36, 1.1), (1.3, 0.05, 0.35), "Metal")]


def fryer():
    return [box((0, 0, 0.45), (0.9, 0.75, 0.9), "Metal", bevel=0.03), box((0, 0, 0.905), (0.75, 0.55, 0.03), "Cheese"),
            box((-0.18, 0, 0.96), (0.28, 0.42, 0.12), "MetalDark"), box((0.18, 0, 0.96), (0.28, 0.42, 0.12), "MetalDark"),
            box((-0.18, -0.4, 1.02), (0.05, 0.4, 0.04), "Black"), box((0.18, -0.4, 1.02), (0.05, 0.4, 0.04), "Black"),
            box((0, 0.36, 1.15), (0.9, 0.06, 0.5), "Metal")]


def drinks():
    p = [box((0, 0, 0.45), (0.9, 0.7, 0.9), "White", bevel=0.03), box((0, 0.1, 1.35), (0.85, 0.5, 0.9), "Red", bevel=0.04),
         box((0, -0.16, 1.6), (0.65, 0.05, 0.25), "White"), box((0, -0.2, 0.92), (0.7, 0.3, 0.04), "MetalDark")]
    for x, c in ((-0.22, "Orange"), (0, "Black"), (0.22, "Leaf")):
        p += [cyl((x, -0.2, 1.3), 0.035, 0.14, "Metal"), box((x, -0.19, 1.42), (0.12, 0.08, 0.08), c)]
    return p


def assembly():
    p = [box((0, 0, 0.45), (1.3, 0.75, 0.9), "Wood"), box((0, 0, 0.93), (1.35, 0.8, 0.06), "White")]
    for x, c in ((-0.45, "Lettuce"), (-0.15, "Tomato"), (0.15, "Cheese"), (0.45, "Bun")):
        p += [box((x, 0.2, 1.0), (0.26, 0.3, 0.1), "Metal"), ball((x, 0.2, 1.03), 0.12, c, (1, 1.1, 0.5), 1)]
    return p


def trash():
    return [cyl((0, 0, 0.35), 0.22, 0.7, "LeafDark", 0.27, 10), cyl((0, 0, 0.73), 0.3, 0.06, "MetalDark", n=10)]


def tray():
    return [cyl((0, 0, 0.015), 0.28, 0.03, "Metal", n=12), cyl((0, 0, 0.035), 0.25, 0.01, "MetalDark", n=12)]


# ---------------------------------------------------------------- building and beach
def shack():
    """8 x 5 m open kitchen. Front (guest side) is -Y."""
    p = [box((0, 0, 0.05), (8.4, 5.4, 0.1), "Wood")]
    p += [box((0, y, 0.105), (8.4, 0.03, 0.02), "WoodDark") for y in (-2, -1.2, -0.4, 0.4, 1.2, 2)]
    p += [cyl((x, y, 1.6), 0.13, 3.2, "WoodDark") for x in (-4, 4) for y in (-2.5, 2.5)]
    p += [box((0, 2.5, 1.5), (8, 0.12, 2.8), "Teal")]
    p += [box((-3.6 + i * 0.8, 2.42, 1.5), (0.3, 0.06, 2.8), "White") for i in range(10)]
    p += [box((x, 1.2, 1.1), (0.12, 2.6, 2.0), "Teal") for x in (-4, 4)]
    for s in (-1, 1):
        for k in range(4):
            p.append(box((0, s * (0.45 + k * 0.82), 4.35 - k * 0.36), (9.4, 1.1, 0.16),
                         "Straw" if k % 2 else "Bun", (-s * 24, 0, 0)))
    p += [box((0, -2.95, 3.55), (4.6, 0.15, 0.9), "Red", bevel=0.05),
          box((0, -3.04, 3.55), (4.2, 0.04, 0.6), "Yellow")]
    return p + [o for o in giant_burger()]


def giant_burger():
    parts = bun_stack(0, 6)
    for o in parts:
        o.location = Vector(o.location) + Vector((0, -0.2, 4.45))
    return parts + [ball((s * 0.35, -1.1, 5.65), 0.2, "White") for s in (-1, 1)] + \
        [ball((s * 0.33, -1.27, 5.65), 0.085, "Black", sub=1) for s in (-1, 1)]


def palm():
    p, x = [], 0.0
    for i in range(7):
        p.append(cyl((x, 0, 0.35 + i * 0.62), 0.2 - i * 0.012, 0.68, "Wood" if i % 2 else "WoodDark", 0.15 - i * 0.01, 7, (0, 5 + i * 2, 0)))
        x += 0.06 + i * 0.025
    top = Vector((x, 0, 4.6))
    for i in range(8):
        a = i * 45 + random.uniform(-8, 8)
        d = Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
        for k, (r, z, tilt, size) in enumerate(((0.55, 0.12, -5, 1.1), (1.4, -0.12, 28, 0.9), (2.05, -0.62, 50, 0.65))):
            p.append(box(top + d * r + Vector((0, 0, z)), (size, 0.5 - k * 0.12, 0.05),
                         "Leaf" if i % 2 else "LeafDark", (0, tilt, a)))
    return p + [ball(top + Vector((math.cos(a) * 0.22, math.sin(a) * 0.22, -0.15)), 0.14, "Patty", sub=1) for a in (0, 2.1, 4.2)]


def lounger():
    p = [box((0, -0.3, 0.3), (0.7, 1.3, 0.08), "Blue"), box((0, 0.6, 0.55), (0.7, 0.75, 0.08), "Blue", (45, 0, 0)),
         box((0, -0.3, 0.345), (0.3, 1.3, 0.02), "White")]
    return p + [box((x, y, 0.14), (0.07, 0.07, 0.28), "White") for x in (-0.3, 0.3) for y in (-0.85, 0.3)]


def crab():
    p = [ball((0, 0, 0.16), 0.2, "Red", (1.3, 0.9, 0.6), 1)]
    for s in (-1, 1):
        p += [cyl((s * 0.08, -0.12, 0.31), 0.015, 0.14, "Red", n=5), ball((s * 0.08, -0.13, 0.4), 0.05, "White", sub=1),
              ball((s * 0.08, -0.175, 0.4), 0.02, "Black", sub=1), ball((s * 0.34, -0.2, 0.2), 0.1, "Orange", (1, 1.2, 0.7), 1)]
        p += [box((s * 0.3, y, 0.08), (0.2, 0.035, 0.035), "Red", (0, s * 35, 0)) for y in (-0.05, 0.05, 0.15)]
    return p


def beach_ball():
    o = ball((0, 0, 0.3), 0.3, "White")
    for c in ("Red", "Yellow", "Blue"):
        o.data.materials.append(mat(c))
    for f in o.data.polygons:
        f.material_index = int((math.atan2(f.center.y, f.center.x) + math.pi) / (2 * math.pi) * 8) % 4
    return [o]


def rock():
    o = ball((0, 0, 0.25), 0.55, "Rock", (1.2, 0.9, 0.65), 1)
    for v in o.data.vertices:
        v.co *= random.uniform(0.82, 1.15)
    return [o]


ASSETS = {
}
for _name, _fn in {
    "Burger": bun_stack, "Fries": fries, "Cola": cola, "Table": table, "Stool": stool, "Umbrella": umbrella,
    "Counter": counter, "Grill": grill, "Fryer": fryer, "DrinkMachine": drinks, "AssemblyTable": assembly,
    "Trash": trash, "Tray": tray, "Shack": shack, "Palm": palm, "Lounger": lounger, "Crab": crab,
    "BeachBall": beach_ball, "Rock": rock, "RawPatty": lambda: [cyl((0, 0, 0.03), 0.15, 0.06, "Pink", n=10)],
}.items():
    ASSETS[_name] = lambda n=_name, f=_fn: [join(n, f())]

built = {}
for name, make in ASSETS.items():
    objs = make()
    built[name] = objs
    if name in ("Counter", "Grill", "AssemblyTable", "Umbrella"):       # what stands in the restaurant
        dress(objs, green=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True,
                             object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="FACE", bake_anim=False)
    tris = sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)
    print(f"MODEL {name}: {len(objs)} objects, {tris} tris")

# ---------------------------------------------------------------- contact sheet
ROWS = [(["Crab", "BeachBall", "Rock"], 0, 1.7),
        (["Grill", "Fryer", "DrinkMachine", "AssemblyTable", "Counter", "Trash", "Table", "Stool"], 3.2, 1.9),
        (["Lounger", "Umbrella"], 6.5, 3.0)]
for names, y, step in ROWS:
    for i, n in enumerate(names):
        built[n][0].location = ((i - (len(names) - 1) / 2) * step, y, 0)
built["Shack"][0].location = (0, 12, 0)
built["Palm"][0].location = (-7, 10, 0)
for i, n in enumerate(["Burger", "Fries", "Cola", "Tray", "RawPatty"]):
    built[n][0].location = ((i - 2) * 1.3, -2, 0)
    built[n][0].scale = (2.5, 2.5, 2.5)

scene = bpy.context.scene
bpy.ops.mesh.primitive_plane_add(size=200)
finish("Straw")
world = bpy.data.worlds.new("World")
scene.world = world
world.use_nodes = True
bg = next((n for n in world.node_tree.nodes if n.type == "BACKGROUND"), None)
if bg:
    bg.inputs[0].default_value, bg.inputs[1].default_value = (0.5, 0.75, 1, 1), 0.7
bpy.ops.object.light_add(type="SUN", rotation=(math.radians(45), 0, math.radians(-30)))
bpy.context.object.data.energy = 3
bpy.ops.object.camera_add(location=(0, -15, 9))
cam = bpy.context.object
cam.rotation_euler = (Vector((0, 4.5, 1.4)) - cam.location).to_track_quat("-Z", "Y").to_euler()
cam.data.lens = 38
scene.camera = cam
scene.render.engine = "CYCLES"
scene.cycles.samples = 24
scene.cycles.device = "CPU"
scene.render.threads_mode = "FIXED"
scene.render.threads = max(1, (os.cpu_count() or 4) // 2)
scene.view_settings.view_transform = "Standard"
scene.render.resolution_x, scene.render.resolution_y = 1600, 900
scene.render.filepath = PREVIEW
bpy.ops.render.render(write_still=True)
print("DONE", len(built), "models")
