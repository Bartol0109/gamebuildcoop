"""One pack of fresh fish, as it stands in the fish shop and on the rack, and its icon.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_fish.py -- <fbx_dir> <icon_dir>
Made with the pieces of make_goods.py.
"""
import os

_here = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_goods.py")
with open(_here, encoding="utf-8") as fh:
    exec(compile(fh.read().split("\nfor name, make in PACKS.items():")[0].replace("__file__", repr(_here)), _here, "exec"))

COLORS.update(FishBlue="5F8FB0", FishRed="E8776A", FishBelly="DCE6EA", Ice="E6F4F8", IceDark="BFDDE6")


def one_fish(length, color, loc, yaw):
    """Head to +X, lying on its side."""
    L, rows = length, [(-.42, .035), (-.28, .075), (-.08, .13), (.14, .14), (.32, .1), (.43, .05), (.47, .012)]
    v, f, c = [], [], []
    for u, w in rows:
        up = .07 * L * (w / .14) ** .5
        v += [(u * L, w * L, 0), (u * L, w * L * .45, up), (u * L, -w * L * .45, up), (u * L, -w * L, 0)]
    for i in range(len(rows) - 1):
        for k, col in enumerate((color, color, "FishBelly")):
            f.append((i * 4 + k, i * 4 + k + 1, (i + 1) * 4 + k + 1, (i + 1) * 4 + k))
            c.append(col)
        f.append((i * 4 + 3, i * 4, (i + 1) * 4, (i + 1) * 4 + 3))
        c.append(color)
    n = len(v)
    v += [(-.4 * L, .02 * L, .02), (-.58 * L, .14 * L, .012), (-.52 * L, 0, .016), (-.58 * L, -.14 * L, .012), (-.4 * L, -.02 * L, .02)]
    f.append((n, n + 1, n + 2, n + 3, n + 4))
    c.append(color)
    o = mesh("fish", v, f, c)
    eye = ball((.35 * L, .02 * L, .06 * L), .016 * L + .001, "Black", (1, 1, .6), 1)
    return place([o, eye], *loc, yaw)


def pack():
    """A white box of ice with three fish that look over its edge."""
    random.seed(2)
    out = [box((0, 0, .012), (.24, .19, .024), "White", bevel=.004)]
    out += [box((s * .114, 0, .045), (.012, .19, .07), "White", bevel=.003) for s in (-1, 1)] + [box((0, s * .089, .045), (.24, .012, .07), "White", bevel=.003) for s in (-1, 1)]
    out += [box((0, 0, .045), (.215, .165, .05), "Ice")]
    for _ in range(26):
        r = random.uniform(.012, .022)
        out.append(box((random.uniform(-.095, .095), random.uniform(-.07, .07), .07), (r, r, r), random.choice(("Ice", "Ice", "IceDark")), (random.uniform(0, 40), random.uniform(0, 40), random.uniform(0, 90))))
    for i, (y, col) in enumerate(((-.046, "FishBlue"), (.004, "FishRed"), (.052, "FishBlue"))):
        out += one_fish(.2, col, (.004 * (-1) ** i, y, .078), 7 * (-1) ** i)
    out += [box((0, -.097, .045), (.13, .004, .035), "PackBlue"), box((0, -.1, .045), (.08, .003, .014), "Cream")]
    return out


export("PackFish", [join("PackFish", pack())])
icon("pack_fish", pack())
print("DONE")
