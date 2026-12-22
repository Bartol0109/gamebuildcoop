"""What an AI waiter writes orders with: a small pad, and a pencil whose tip is the origin.

Usage: blender -b --factory-startup --python-exit-code 1 -P make_waiter.py -- <fbx_dir> <unused_dir>
"""
import os

__file__ = os.path.join(os.path.dirname(os.path.abspath(__file__)), "make_service.py")
with open(__file__, encoding="utf-8") as fh:
    exec(compile(fh.read().split('\nCOLORS["JuiceTop"]')[0], __file__, "exec"))

COLORS.update(Paper="FFF6DF", PaperEdge="E4D5B0", Ink="6B5B4B", Cover="E5484D", Wire="B9BEC4", Pencil="FFC93C", PencilWood="E8C493", Lead="3A3431", Rubber="F08A8A", Band="B9BEC4")


def pad():
    parts = [box((0, 0, .004), (.13, .18, .006), "Cover"), box((0, -.004, .012), (.122, .168, .012), "PaperEdge"), box((0, -.004, .0185), (.122, .168, .002), "Paper")]
    for i, w in enumerate((.085, .07, .09, .055)):
        parts.append(box((-.05 + w / 2, .045 - i * .027, .0202), (w, .006, .0012), "Ink"))
    for i in range(6):
        parts.append(cyl((-.05 + i * .02, .083, .013), .009, .005, "Wire", n=8, rot=(0, math.pi / 2, 0)))
    return parts


def pencil():
    """Stands on its tip."""
    return [lathe([(.0005, 0, "Lead"), (.0025, .006, "Lead"), (.0075, .022, "PencilWood"), (.0078, .0225, "Pencil"), (.0078, .13, "Pencil"), (.0082, .131, "Band"), (.0082, .141, "Band"), (.0075, .142, "Rubber"), (.006, .155, "Rubber")], 7)]


for name, make in (("OrderPad", pad), ("Pencil", pencil)):
    export(name, [origin(join(name, make()), (0, 0, 0))])
print("DONE")
