"""What stands on the bar for the bartender: the mat for the waiter's tray, coasters, a service bell and a cloth.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_bar.py -- <fbx_dir> <unused_dir>
The waiter's side is -Y.
"""
import os

__file__ = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_service.py")
with open(__file__, encoding="utf-8") as fh:
    exec(compile(fh.read().split('\nCOLORS["JuiceTop"]')[0], __file__, "exec"))

COLORS.update(Rubber="1F5F63", RubberLight="2B7F83", Cloth="F4EBD6", ClothStripe="E5484D", Brass="FFC93C", BrassDark="C98F22")


def tray_mat():
    """Where the tray belongs. The word is hidden under the tray once it stands there."""
    parts = [lathe([(.335, 0, "Rubber"), (.345, .004, "Rubber"), (.345, .01, "Cream"), (.325, .011, "Rubber"), (.318, .008, "Rubber")], 28)]
    for i in range(20):
        a = 2 * math.pi * i / 20
        parts.append(cyl((math.cos(a) * .285, math.sin(a) * .285, .008), .013, .004, "RubberLight", n=6))
    bpy.ops.object.text_add()
    o = bpy.context.object
    o.data.body, o.data.size, o.data.extrude, o.data.align_x, o.data.align_y, o.data.resolution_u, o.data.offset = "TRAY", .19, .0012, "CENTER", "CENTER", 2, .004
    o.data.materials.append(mat("Cream"))
    o.location = (0, 0, .0095)
    bpy.ops.object.convert(target="MESH")
    parts.append(bpy.context.object)
    return parts


def coaster():
    return [lathe([(.082, 0, "CorkDark"), (.086, .003, "Cork"), (.084, .007, "Cork"), (.066, .0072, "CorkDark"), (.062, .006, "CorkDark")], 16)]


def bell():
    base = [lathe([(.062, 0, "WoodDark"), (.064, .006, "WoodDark"), (.058, .016, "WoodDark")], 14)]
    base += [lathe([(.056, .02, "BrassDark"), (.057, .026, "Brass"), (.049, .05, "Brass"), (.03, .067, "Brass"), (.01, .073, "Brass")], 16)]
    return base + [cyl((0, 0, .08), .006, .018, "BrassDark", n=8), ball((0, 0, .092), .012, "Brass", (1, 1, .7), 2)]


def cloth():
    """A folded cloth; its edges are never quite straight."""
    random.seed(5)
    n, m, v, f, c = 7, 5, [], [], []
    for k in (0, 1):
        for i in range(n + 1):
            for j in range(m + 1):
                rim = i in (0, n) or j in (0, m)
                x, y = (i / n - .5) * .27 + (random.uniform(-.006, .006) if rim else 0), (j / m - .5) * .2 + (random.uniform(-.006, .006) if rim else 0)
                v.append((x, y, 0 if k == 0 else .016 + random.uniform(-.004, .005) - (.008 if rim else 0)))
    s = (n + 1) * (m + 1)
    q = lambda i, j, k: k * s + i * (m + 1) + j
    for i in range(n):
        for j in range(m):
            f += [(q(i, j, 1), q(i + 1, j, 1), q(i + 1, j + 1, 1), q(i, j + 1, 1)), (q(i, j, 0), q(i, j + 1, 0), q(i + 1, j + 1, 0), q(i + 1, j, 0))]
            c += ["ClothStripe" if i in (1, n - 2) else "Cloth"] * 2
    for i in range(n):
        f += [(q(i, 0, 0), q(i + 1, 0, 0), q(i + 1, 0, 1), q(i, 0, 1)), (q(i + 1, m, 0), q(i, m, 0), q(i, m, 1), q(i + 1, m, 1))]
        c += ["Cloth"] * 2
    for j in range(m):
        f += [(q(0, j + 1, 0), q(0, j, 0), q(0, j, 1), q(0, j + 1, 1)), (q(n, j, 0), q(n, j + 1, 0), q(n, j + 1, 1), q(n, j, 1))]
        c += ["Cloth"] * 2
    return [mesh("cloth", v, f, c)]


for name, make in (("TrayMat", tray_mat), ("Coaster", coaster), ("ServiceBell", bell), ("BarCloth", cloth)):
    export(name, [origin(join(name, make()), (0, 0, 0))])
print("DONE")
