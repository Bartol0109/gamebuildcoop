"""The plate food is served on, what is left of it on the floor, and the mats on the pass.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_plates.py -- <fbx_dir> <icon_dir>
The food stands .009 above the bottom (Dish.PlateTop).
"""
import os

_me = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_kitchen.py")
with open(_me, encoding="utf-8") as fh:
    exec(compile(fh.read().split('\nfor name, make in PARTS.items():\n    random.seed(3)\n    export("Part"')[0].replace("__file__", repr(_me)), _me, "exec"))

COLORS.update(China="FFFAEE", ChinaDark="EBE2CF", Band="2E9C95")
R = .162


def plate():
    return [lathe([(.09, 0, "ChinaDark"), (.147, .011, "ChinaDark"), (R, .0185, "ChinaDark"), (R - .003, .0205, "China"), (.151, .0185, "Band"), (.144, .0165, "China"), (.108, .009, "China")], 22)]


def shards():
    """Six uneven pieces, each with a bit of the band."""
    random.seed(5)
    cuts = [0, 48, 118, 171, 236, 300]
    middle = (.012, -.008)
    out = []
    for i, a in enumerate(cuts):
        b = cuts[(i + 1) % 6] + (360 if i == 5 else 0)
        angles = [a, a + (b - a) * .33, a + (b - a) * .67, b]
        top = [(middle[0], middle[1], .009)] + [(math.cos(math.radians(t)) * r, math.sin(math.radians(t)) * r, z) for r, z in ((.112, .009), (.147, .0175), (R, .0205)) for t in angles]
        n = len(top)
        v = top + [(x, y, z - .0085) for x, y, z in top]
        f, c = [], []
        for base, flip in ((0, False), (n, True)):
            faces = [((0, 1 + k, 2 + k), "China") for k in range(3)] + [((1 + r * 4 + k, 5 + r * 4 + k, 6 + r * 4 + k, 2 + r * 4 + k), "Band" if r else "China") for r in range(2) for k in range(3)]
            for q, color in faces:
                q = tuple(base + j for j in q)
                f.append(tuple(reversed(q)) if flip else q)
                c.append("ChinaDark" if flip else color)
        edge = [0, 1, 5, 9, 10, 11, 12, 8, 4]
        for k in range(len(edge)):
            p, q = edge[k], edge[(k + 1) % len(edge)]
            f.append((q, p, n + p, n + q))
            c.append("China")
        out.append(join(f"Shard{i}", [mesh(f"shard{i}", v, f, c)]))
    return out


def mat_round():
    return [lathe([(.138, 0, "Board"), (.142, .003, "Board"), (.138, .006, "Board"), (.124, .006, "BoardDark"), (.12, .0055, "BoardDark")], 22)]


export("DishPlate", [join("DishPlate", plate())])
export("DishPlateBroken", shards())
export("PassMat", [join("PassMat", mat_round())])
print("DONE")
