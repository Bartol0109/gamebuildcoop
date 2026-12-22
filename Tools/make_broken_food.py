"""Loose pieces of each food, in the same place they have in the whole model.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_broken_food.py -- <fbx_dir> <unused.png>
Every piece is its own object with its origin in its middle, so the game can give each one a rigidbody.
"""
import os

_src = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_models.py")
with open(_src, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nASSETS = {")[0], _src, "exec"))

COLORS.update(Ice="CFEFF7", ColaDark="3B1710")


def lathe(rows, n=10):
    """Turned shape from (radius, height, colour of the band above) rows."""
    v = [(math.cos(2 * math.pi * j / n) * r, math.sin(2 * math.pi * j / n) * r, z) for r, z, _ in rows for j in range(n)]
    f, names = [], []
    for i in range(len(rows) - 1):
        for j in range(n):
            k = (j + 1) % n
            f.append((i * n + j, i * n + k, (i + 1) * n + k, (i + 1) * n + j))
            names.append(rows[i][2])
    f += [tuple(reversed(range(n))), tuple(range(len(v) - n, len(v)))]
    names += [rows[0][2], rows[-1][2]]
    me = bpy.data.meshes.new("lathe")
    me.from_pydata(v, [], f)
    used = list(dict.fromkeys(names))
    for c in used:
        me.materials.append(mat(c))
    for p, c in zip(me.polygons, names):
        p.material_index = used.index(c)
    o = bpy.data.objects.new("lathe", me)
    bpy.context.collection.objects.link(o)
    return o


def piece(name, parts):
    o = join(name, parts)
    centre = sum((Vector(c) for c in o.bound_box), Vector()) / 8
    bpy.context.scene.cursor.location = centre
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return o


def burger():
    names = ["BunBottom", "Patty", "Cheese", "Lettuce", "Tomato", "BunTop"]
    return [piece("Burger_" + n, [o]) for n, o in zip(names, bun_stack())]


def drink():
    # an open cup with an inside, unlike the solid one used while it is whole
    cup = lathe([(.065, 0, "Red"), (.0759, .105, "White"), (.0822, .165, "Red"), (.09, .24, "White"), (.083, .24, "White"),
                 (.062, .03, "ColaDark")])
    lid = [cyl((0, 0, .25), .098, .025, "White", n=10), cyl((0, 0, .266), .07, .012, "White", n=10)]
    r = [piece("Cola_Cup", [cup]), piece("Cola_Lid", lid),
         piece("Cola_Straw", [cyl((.02, 0, .3), .012, .26, "Yellow", n=6, rot=(0, 12, 0))])]
    for i, (x, y, z) in enumerate(((.02, .02, .19), (-.025, .01, .2), (.0, -.028, .18))):
        r.append(piece(f"Cola_Ice{i + 1}", [box((x, y, z), (.034, .034, .034), "Ice", (20 * i, 30, 15))]))
    return r


def chips():
    parts = fries()
    return [piece("Fries_Box", parts[:1])] + [piece(f"Fries_Stick{i + 1}", [p]) for i, p in enumerate(parts[1:])]


for name, make in (("BrokenBurger", burger), ("BrokenCola", drink), ("BrokenFries", chips)):
    objs = make()
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="FACE", bake_anim=False)
    print(f"MODEL {name}: {len(objs)} pieces")
